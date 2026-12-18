/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: PackRecordStore.cs                                              *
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
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Server.ClientPacks;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct PackStoreHeader
{
    public uint SlotCount;
    public uint RecordCount;
    public uint Flags;
    public uint Reserved;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct PackStoreSlot
{
    /// <summary>Record index + 1; 0 = no such id.</summary>
    public uint Record;
    public ushort Arg;
    public ushort Reserved;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct PackStoreRecord
{
    public ulong Offset;
    public uint StoredBytes;
    public uint RawBytes;
    public ushort Codec;
    public ushort Meta0, Meta1, Meta2;
}

/// <summary>
/// A pack record store: header, slot table, record table, then payloads each compressed on its own (codec 0 raw,
/// 2 zstd). The tables are read once; a record is one positional read plus its decode.
/// </summary>
public sealed class PackRecordStore : IDisposable
{
    public const ushort CodecRaw = 0;
    public const ushort CodecZstd = 2;
    public const uint MaxSlots = 1 << 24;

    private readonly SafeFileHandle _file;
    private readonly string _path;

    public PackStoreHeader Header { get; }
    public PackStoreSlot[] Slots { get; }
    public PackStoreRecord[] Records { get; }

    private PackRecordStore(SafeFileHandle file, string path, PackStoreHeader header, PackStoreSlot[] slots, PackStoreRecord[] records)
    {
        _file = file;
        _path = path;
        Header = header;
        Slots = slots;
        Records = records;
    }

    public static PackRecordStore Open(string path, uint magic)
    {
        var fh = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read, FileOptions.RandomAccess);
        try
        {
            var length = RandomAccess.GetLength(fh);
            var headerSize = PackFormat.HeaderSize + Marshal.SizeOf<PackStoreHeader>();
            if (length < headerSize)
            {
                throw new InvalidDataException($"{path}: too short to be a record store");
            }

            Span<byte> head = stackalloc byte[headerSize];
            ReadExactly(fh, head, 0);
            var fileHeader = PackFormat.ReadHeader(head, magic, path);
            if (fileHeader.Kind != PackFormat.KindRaw)
            {
                throw new InvalidDataException($"{path}: a record store must be kind 0, not {fileHeader.Kind}");
            }

            var header = MemoryMarshal.Read<PackStoreHeader>(head[PackFormat.HeaderSize..]);
            if (header.SlotCount > MaxSlots || header.RecordCount > header.SlotCount)
            {
                throw new InvalidDataException($"{path}: bad store header");
            }

            long pos = headerSize;
            var payloadStart = pos + (long)header.SlotCount * Marshal.SizeOf<PackStoreSlot>() +
                               (long)header.RecordCount * Marshal.SizeOf<PackStoreRecord>();
            if (payloadStart > length)
            {
                throw new InvalidDataException($"{path}: the slot and record tables run past the end of the file");
            }

            var slots = new PackStoreSlot[header.SlotCount];
            ReadExactly(fh, MemoryMarshal.AsBytes(slots.AsSpan()), pos);
            pos += (long)slots.Length * Marshal.SizeOf<PackStoreSlot>();
            var records = new PackStoreRecord[header.RecordCount];
            ReadExactly(fh, MemoryMarshal.AsBytes(records.AsSpan()), pos);

            for (var i = 0; i < slots.Length; i++)
            {
                if (slots[i].Record > records.Length)
                {
                    throw new InvalidDataException($"{path}: slot points past the record table");
                }
            }

            for (var i = 0; i < records.Length; i++)
            {
                ref readonly var r = ref records[i];
                if (r.Offset < (ulong)payloadStart || r.Offset > (ulong)length || r.StoredBytes > (ulong)length - r.Offset)
                {
                    throw new InvalidDataException($"{path}: record {i} lies outside the payload area");
                }

                if (r.Codec is not (CodecRaw or CodecZstd) || r.Codec == CodecRaw && r.StoredBytes != r.RawBytes)
                {
                    throw new InvalidDataException($"{path}: record {i} has a bad codec or size");
                }
            }

            return new PackRecordStore(fh, path, header, slots, records);
        }
        catch
        {
            fh.Dispose();
            throw;
        }
    }

    /// <summary>Decodes <paramref name="record"/>'s payload into <paramref name="dst"/> (exactly RawBytes long).</summary>
    public void Read(in PackStoreRecord record, Span<byte> dst)
    {
        if (dst.Length != record.RawBytes)
        {
            throw new ArgumentException("destination is not the record's raw size", nameof(dst));
        }

        if (record.Codec == CodecRaw)
        {
            ReadExactly(_file, dst, (long)record.Offset);
            return;
        }

        var compressed = STArrayPool<byte>.Shared.Rent((int)record.StoredBytes);
        try
        {
            var src = compressed.AsSpan(0, (int)record.StoredBytes);
            ReadExactly(_file, src, (long)record.Offset);
            PackFormat.DecodeZstd(src, dst, _path);
        }
        finally
        {
            STArrayPool<byte>.Shared.Return(compressed);
        }
    }

    private static void ReadExactly(SafeFileHandle fh, Span<byte> dst, long offset)
    {
        while (!dst.IsEmpty)
        {
            var n = RandomAccess.Read(fh, dst, offset);
            if (n <= 0)
            {
                throw new EndOfStreamException();
            }

            dst = dst[n..];
            offset += n;
        }
    }

    public void Dispose() => _file.Dispose();
}
