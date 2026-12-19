/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: ReadOnlyMappedFile.cs                                           *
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
using System.IO;
using System.IO.MemoryMappedFiles;

namespace Server;

/// <summary>
/// A read-only file mapped into memory for the life of the process. Reads go through a pointer acquired once, so a
/// read costs what a heap read costs apart from first-touch page faults, and the pages are the OS file cache's
/// (shared and reclaimable) rather than a managed copy.
/// </summary>
internal sealed unsafe class ReadOnlyMappedFile : IDisposable
{
    private readonly MemoryMappedFile _file;
    private readonly MemoryMappedViewAccessor _view;

    public string Path { get; }
    public byte* Pointer { get; private set; }
    public long Length { get; }

    private ReadOnlyMappedFile(string path, long length, MemoryMappedFile file, MemoryMappedViewAccessor view, byte* pointer)
    {
        Path = path;
        Length = length;
        _file = file;
        _view = view;
        Pointer = pointer;
    }

    /// <summary>Maps <paramref name="path"/>, or returns null for an empty file (which cannot be mapped).</summary>
    public static ReadOnlyMappedFile Open(string path)
    {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var length = stream.Length;
        if (length == 0)
        {
            stream.Dispose();
            return null;
        }

        MemoryMappedFile file = null;
        MemoryMappedViewAccessor view = null;
        try
        {
            file = MemoryMappedFile.CreateFromFile(
                stream,
                null,
                0,
                MemoryMappedFileAccess.Read,
                HandleInheritability.None,
                false
            );
            view = file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            byte* pointer = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref pointer);
            return new ReadOnlyMappedFile(path, length, file, view, pointer + view.PointerOffset);
        }
        catch
        {
            view?.Dispose();
            file?.Dispose();
            stream.Dispose();
            throw;
        }
    }

    public ReadOnlySpan<byte> Span(long offset, int length) =>
        offset >= 0 && length >= 0 && offset <= Length - length
            ? new ReadOnlySpan<byte>(Pointer + offset, length)
            : throw new ArgumentOutOfRangeException(nameof(offset));

    public void Dispose()
    {
        if (Pointer == null)
        {
            return;
        }

        Pointer = null;
        _view.SafeMemoryMappedViewHandle.ReleasePointer();
        _view.Dispose();
        _file.Dispose();
    }
}
