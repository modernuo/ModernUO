/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: PackClilocs.cs                                                *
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
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Server.Logging;

namespace Server.ClientPacks;

/// <summary>A client pack's <c>text/cliloc.bin</c>: a record per language and at most one record of shard overrides.</summary>
internal static class PackClilocs
{
    private const ushort KindLanguage = 0;
    private const ushort KindOverrides = 1;

    private static bool _opened;
    private static PackRecordStore _store;
    private static readonly Dictionary<string, int> _languages = new(StringComparer.Ordinal);
    private static int _overrides = -1;
    private static ClilocTable _overridesTable;
    private static bool _overridesLoaded;

    public static bool TryLoadLanguage(string lang, out ClilocTable table)
    {
        Open();
        table = null;
        return _store != null && _languages.TryGetValue(lang, out var record) && TryRead(record, out table);
    }

    /// <summary>The shard's own strings folded into the pack (its Clilocs.txt), or null.</summary>
    public static ClilocTable Overrides
    {
        get
        {
            Open();
            if (!_overridesLoaded)
            {
                _overridesLoaded = true;
                if (_overrides >= 0)
                {
                    TryRead(_overrides, out _overridesTable);
                }
            }

            return _overridesTable;
        }
    }

    internal static void Reset()
    {
        _store?.Dispose();
        _store = null;
        _opened = false;
        _languages.Clear();
        _overrides = -1;
        _overridesTable = null;
        _overridesLoaded = false;
    }

    private static void Open()
    {
        if (_opened)
        {
            return;
        }

        _opened = true;
        var path = ClientPack.GetFile("text/cliloc.bin");
        if (path == null)
        {
            return;
        }

        try
        {
            var store = PackRecordStore.Open(path, PackFormat.MagicCliloc);
            var seen = new bool[store.Records.Length];
            foreach (var slot in store.Slots)
            {
                if (slot.Record == 0)
                {
                    continue;
                }

                var index = (int)slot.Record - 1;
                if (seen[index])
                {
                    throw new InvalidDataException($"{path}: record {index} is reached by two slots");
                }

                seen[index] = true;
                ref readonly var r = ref store.Records[index];
                if ((r.Meta2 & ~0xFF) != 0)
                {
                    throw new InvalidDataException($"{path}: record {index} has unsupported meta2 0x{r.Meta2:X4}");
                }

                switch (r.Meta2 & 0xFF)
                {
                    case KindLanguage:
                        {
                            var lang = UnpackLanguage(r.Meta0, r.Meta1) ??
                                       throw new InvalidDataException($"{path}: record {index} has no valid language code");
                            if (!_languages.TryAdd(lang, index))
                            {
                                throw new InvalidDataException($"{path}: language '{lang}' appears twice");
                            }

                            break;
                        }
                    case KindOverrides:
                        {
                            if (_overrides >= 0)
                            {
                                throw new InvalidDataException($"{path}: two overrides records");
                            }

                            _overrides = index;
                            break;
                        }
                    default:
                        {
                            throw new InvalidDataException($"{path}: record {index} has unknown kind {r.Meta2 & 0xFF}");
                        }
                }
            }

            _store = store;
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            _languages.Clear();
            _overrides = -1;
            LogFactory.GetLogger(typeof(PackClilocs)).Error(e, "Client pack cliloc store {Path} is invalid; using the Cliloc.* files", path);
        }
    }

    private static bool TryRead(int record, out ClilocTable table)
    {
        ref readonly var r = ref _store.Records[record];
        table = null;
        if (r.RawBytes > Array.MaxLength)
        {
            return false;
        }

        var data = GC.AllocateUninitializedArray<byte>((int)r.RawBytes);
        _store.Read(r, data);
        table = ClilocTable.TryParse(data);
        return table != null;
    }

    // meta0 and meta1 carry the code as 4 bytes, NUL-padded.
    private static string UnpackLanguage(ushort meta0, ushort meta1)
    {
        Span<byte> code = stackalloc byte[4];
        BinaryPrimitives.WriteUInt16LittleEndian(code, meta0);
        BinaryPrimitives.WriteUInt16LittleEndian(code[2..], meta1);

        var length = code.IndexOf((byte)0);
        return length == 0 ? null : Encoding.ASCII.GetString(length < 0 ? code : code[..length]);
    }
}
