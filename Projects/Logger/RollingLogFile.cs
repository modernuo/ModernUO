/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: RollingLogFile.cs                                               *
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
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Server.Logging;

/// <summary>
/// A log file that continues in <c>name_001.ext</c>, <c>name_002.ext</c> and so on once it reaches its
/// size limit, keeping only the newest few. A restart carries on with the newest file.
/// </summary>
internal sealed class RollingLogFile : IDisposable
{
    private const int MaxOpenAttempts = 3;

    private readonly string _directory;
    private readonly string _name;
    private readonly string _extension;
    private readonly long _sizeLimit;
    private readonly int _retained;

    private FileStream _stream;
    private StreamWriter _writer;

    // 0 is the file without a number
    private int _sequence;

    public RollingLogFile(string path, long sizeLimit, int retained)
    {
        path = Path.GetFullPath(path);
        _directory = Path.GetDirectoryName(path)!;
        _name = Path.GetFileNameWithoutExtension(path);
        _extension = Path.GetExtension(path);
        _sizeLimit = sizeLimit;
        _retained = retained;
    }

    public long LastUsed { get; set; }

    /// <summary>The writer for one entry. The size is checked first, so an entry is never split.</summary>
    public TextWriter BeginEntry()
    {
        if (_writer == null)
        {
            Directory.CreateDirectory(_directory);
            Open(FindNewest());
        }

        while (_stream.Position >= _sizeLimit)
        {
            Dispose();
            Open(_sequence + 1);
        }

        return _writer;
    }

    public void EndEntry() => _writer.Flush();

    public void Dispose()
    {
        var writer = _writer;
        _writer = null;

        try
        {
            writer?.Dispose();
        }
        catch
        {
            // Entries are flushed as they are written, so only one that already failed is lost
        }
    }

    private void Open(int sequence)
    {
        for (var attempt = 1;; attempt++, sequence++)
        {
            try
            {
                _stream = new FileStream(GetPath(sequence), FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
                break;
            }
            catch (IOException) when (attempt < MaxOpenAttempts)
            {
                // Another program holds it; go on in the next file
            }
        }

        _stream.Seek(0, SeekOrigin.End);
        _writer = new StreamWriter(_stream, new UTF8Encoding(false));
        _sequence = sequence;
        DeleteOldest();
    }

    private string GetPath(int sequence) =>
        Path.Combine(
            _directory,
            sequence == 0
                ? $"{_name}{_extension}"
                : string.Create(CultureInfo.InvariantCulture, $"{_name}_{sequence:000}{_extension}")
        );

    private int FindNewest()
    {
        var newest = 0;
        foreach (var sequence in FindSequences())
        {
            newest = Math.Max(newest, sequence);
        }

        return newest;
    }

    private void DeleteOldest()
    {
        var sequences = FindSequences();
        sequences.Remove(_sequence);
        sequences.Sort();

        for (var i = 0; i < sequences.Count - (_retained - 1); i++)
        {
            try
            {
                File.Delete(GetPath(sequences[i]));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // In use; tried again at the next roll
            }
        }
    }

    private List<int> FindSequences()
    {
        var sequences = new List<int>();
        foreach (var path in Directory.EnumerateFiles(_directory))
        {
            if (TryGetSequence(Path.GetFileName(path.AsSpan()), out var sequence))
            {
                sequences.Add(sequence);
            }
        }

        return sequences;
    }

    private bool TryGetSequence(ReadOnlySpan<char> fileName, out int sequence)
    {
        sequence = 0;
        if (fileName.Length < _name.Length + _extension.Length ||
            !fileName.StartsWith(_name, StringComparison.OrdinalIgnoreCase) ||
            !fileName.EndsWith(_extension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var number = fileName[_name.Length..^_extension.Length];
        return number.IsEmpty ||
               number.Length >= 4 && number[0] == '_' &&
               int.TryParse(number[1..], NumberStyles.None, CultureInfo.InvariantCulture, out sequence);
    }
}
