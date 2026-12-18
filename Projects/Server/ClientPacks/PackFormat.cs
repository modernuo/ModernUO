/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: PackFormat.cs                                                   *
 *                                                                       *
 * This program is free software: you can redistribute it and/or modify  *
 * it under the terms of the GNU General Public License as published by  *
 * the Free Software Foundation, either version 3 of the License, or     *
 * (at your option) any later version.                                   *
 *                                                                       *
 * You should have received a copy of the GNU General Public License     *
 * along with this program.  If not, see <http://www.gnu.org/licenses/>. *
 *************************************************************************/

using System;
using System.Buffers;
using Server.Buffers;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Server.ClientPacks;

/// <summary>Every pack binary file starts with this 16-byte header. Pack format 1.x.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct PackFileHeader
{
    public uint Magic;
    public ushort Version;
    public ushort Kind;
    public ulong Reserved;
}

/// <summary>The kind 3 (chunked zstd) body header, right after the file header; then u32 CompressedSize[ChunkCount].</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct PackChunkedHeader
{
    public uint ChunkBytes;
    public ulong LogicalBytes;
    public uint ChunkCount;
}

public static class PackFormat
{
    public const uint MagicRegion = 0x47524F55;   // "UORG"
    public const uint MagicTileData = 0x454C4954; // "TILE"
    public const uint MagicMultis = 0x49544C4D;   // "MLTI"
    public const uint MagicCliloc = 0x4C494C43;   // "CLIL"

    public const ushort MaxVersion = 1;

    public const ushort KindRaw = 0;
    public const ushort KindChunkedZstd = 3;

    /// <summary>The largest zstd window a reader accepts (2^23), so a forged frame cannot ask for a large buffer.</summary>
    public const int ZstdMaxWindowLog = 23;

    public static readonly int HeaderSize = Marshal.SizeOf<PackFileHeader>();
    public static readonly int ChunkedHeaderSize = Marshal.SizeOf<PackChunkedHeader>();

    public static PackFileHeader ReadHeader(ReadOnlySpan<byte> file, uint magic, string source)
    {
        if (file.Length < HeaderSize)
        {
            throw new InvalidDataException($"{source}: too short for a pack file");
        }

        var header = MemoryMarshal.Read<PackFileHeader>(file);
        if (header.Magic != magic)
        {
            throw new InvalidDataException($"{source}: bad magic 0x{header.Magic:X8}, expected 0x{magic:X8}");
        }

        if (header.Version > MaxVersion)
        {
            throw new InvalidDataException($"{source}: pack version {header.Version} is newer than this server reads");
        }

        return header;
    }

    /// <summary>
    /// The logical bytes of <paramref name="file"/> (everything a raw file has, its header included, so offsets stored in
    /// the file stay file-relative) in a buffer rented from <see cref="STArrayPool{T}.Shared"/>; the caller returns it.
    /// </summary>
    public static byte[] RentLogical(ReadOnlySpan<byte> file, uint magic, string source, out int length)
    {
        var header = ReadHeader(file, magic, source);
        byte[] dest;

        if (header.Kind == KindRaw)
        {
            length = file.Length;
            dest = STArrayPool<byte>.Shared.Rent(length);
            file.CopyTo(dest);
            return dest;
        }

        if (header.Kind != KindChunkedZstd)
        {
            throw new InvalidDataException(
                $"{source}: compression kind {header.Kind} is not supported (pack revisions before 1.6); convert the client again"
            );
        }

        var body = file[HeaderSize..];
        if (body.Length < ChunkedHeaderSize)
        {
            throw new InvalidDataException($"{source}: chunked body too short");
        }

        var chunked = MemoryMarshal.Read<PackChunkedHeader>(body);
        if (chunked.ChunkBytes == 0 || chunked.ChunkBytes > 1u << 30 || chunked.LogicalBytes > int.MaxValue - (ulong)HeaderSize ||
            chunked.ChunkCount != (chunked.LogicalBytes + chunked.ChunkBytes - 1) / chunked.ChunkBytes ||
            (long)chunked.ChunkCount * 4 > body.Length - ChunkedHeaderSize)
        {
            throw new InvalidDataException($"{source}: bad chunked header");
        }

        length = HeaderSize + (int)chunked.LogicalBytes;
        dest = STArrayPool<byte>.Shared.Rent(length);
        try
        {
            file[..HeaderSize].CopyTo(dest);
            // The result is a valid raw file.
            dest[6] = 0;
            dest[7] = 0;

            var sizes = MemoryMarshal.Cast<byte, uint>(body.Slice(ChunkedHeaderSize, (int)chunked.ChunkCount * 4));
            long at = ChunkedHeaderSize + (long)chunked.ChunkCount * 4;
            var outAt = HeaderSize;
            for (var i = 0; i < sizes.Length; i++)
            {
                if (sizes[i] > body.Length - at)
                {
                    throw new InvalidDataException($"{source}: chunk runs past the end of the file");
                }

                var chunkLength = (int)Math.Min(chunked.ChunkBytes, chunked.LogicalBytes - (ulong)i * chunked.ChunkBytes);
                DecodeZstd(body.Slice((int)at, (int)sizes[i]), dest.AsSpan(outAt, chunkLength), source);
                at += sizes[i];
                outAt += chunkLength;
            }
        }
        catch
        {
            STArrayPool<byte>.Shared.Return(dest);
            throw;
        }

        return dest;
    }

    [ThreadStatic]
    private static ZstandardDecoder _decoder;

    /// <summary>Decodes one zstd frame into exactly <paramref name="dst"/>.</summary>
    public static void DecodeZstd(ReadOnlySpan<byte> src, Span<byte> dst, string source)
    {
        if (dst.IsEmpty)
        {
            if (!ZstandardDecoder.TryDecompress(src, dst, out var n) || n != 0)
            {
                throw new InvalidDataException($"{source}: corrupt zstd frame");
            }

            return;
        }

        var decoder = _decoder ??= new ZstandardDecoder(ZstdMaxWindowLog);
        decoder.Reset();

        OperationStatus status;
        int consumed, written;
        try
        {
            status = decoder.Decompress(src, dst, out consumed, out written);
        }
        catch (IOException e)
        {
            throw new InvalidDataException($"{source}: corrupt zstd frame", e);
        }

        if (status != OperationStatus.Done || written != dst.Length || consumed != src.Length)
        {
            throw new InvalidDataException($"{source}: corrupt zstd frame ({status}, {written} of {dst.Length} bytes)");
        }
    }
}
