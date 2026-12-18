/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: Localization.cs                                                 *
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
using System.Runtime.CompilerServices;
using Server.Buffers;
using Server.Logging;

namespace Server;

public static class Localization
{
    public const string FallbackLanguage = "enu";

    private static readonly ILogger logger = LogFactory.GetLogger(typeof(Localization));

    // A language's strings: its cliloc table (from the Cliloc.* file, loaded on first lookup), the
    // entries made so far and added at runtime, and the numbers removed at runtime.
    private sealed class Language
    {
        public readonly string Code;
        public ClilocTable Table;
        public bool Loaded;
        public readonly Dictionary<int, LocalizationEntry> Entries = new();
        public HashSet<int> Removed;

        public Language(string code) => Code = code;
    }

    private static readonly Dictionary<string, Language> _languages = new(StringComparer.OrdinalIgnoreCase);

    private static Language GetLanguage(string lang)
    {
        lang ??= FallbackLanguage;
        if (!_languages.TryGetValue(lang, out var language))
        {
            language = new Language(lang.ToLowerInvariant());
            _languages[language.Code] = language;
        }

        return language;
    }

    private static void EnsureLoaded(Language language)
    {
        if (language.Loaded)
        {
            return;
        }

        language.Loaded = true;
        var file = Core.FindDataFile($"cliloc.{language.Code}", false);
        if (file != null)
        {
            language.Table = ClilocTable.FromClientFile(file);
        }
    }

    public static void Add(string lang, int number, string text)
    {
        var language = GetLanguage(lang);
        language.Entries.Add(number, new LocalizationEntry(language.Code, number, text));
        language.Removed?.Remove(number);
    }

    public static bool Remove(string lang, int number)
    {
        var language = GetLanguage(lang);
        EnsureLoaded(language);

        var removed = language.Entries.Remove(number);
        if (language.Table?.Contains(number) == true)
        {
            removed |= (language.Removed ??= []).Add(number);
        }

        return removed;
    }

    /// <summary>Forgets every language; the next lookup loads the tables again.</summary>
    public static void Clear()
    {
        _languages.Clear();
    }

    // The entry for number in this language alone: runtime entries, then the table.
    private static bool TryGetOwn(Language language, int number, out LocalizationEntry entry)
    {
        if (language.Entries.TryGetValue(number, out entry))
        {
            return true;
        }

        if (language.Removed?.Contains(number) == true)
        {
            return false;
        }

        EnsureLoaded(language);

        string text = null;
        if (language.Table?.TryGetText(number, out text) != true)
        {
            return false;
        }

        entry = new LocalizationEntry(language.Code, number, text);
        language.Entries[number] = entry;
        return true;
    }

    /// <summary>
    /// Returns the original text for a localization entry.
    /// </summary>
    /// <param name="number">Localization number</param>
    /// <param name="lang">Language in ISO 639‑2 format</param>
    /// <returns>Original text for the localization entry</returns>
    public static string GetText(int number, string lang = FallbackLanguage) =>
        TryGetLocalization(lang, number, out var entry) ? entry.Text : null;

    /// <summary>
    /// Gets a localization entry using the <see cref="FallbackLanguage" />.
    /// </summary>
    /// <param name="number">Localization number</param>
    /// <param name="entry">Localization entry retrieved</param>
    /// <returns>True if the entry exists, otherwise false.</returns>
    public static bool TryGetLocalization(int number, out LocalizationEntry entry) =>
        TryGetLocalization(FallbackLanguage, number, out entry);

    /// <summary>
    /// Gets a localization entry.
    /// </summary>
    /// <param name="lang">Language in ISO 639-2 format</param>
    /// <param name="number">Localization number</param>
    /// <param name="entry">Localization entry retrieved</param>
    /// <returns>True if the entry exists, otherwise false.</returns>
    public static bool TryGetLocalization(string lang, int number, out LocalizationEntry entry)
    {
        lang ??= FallbackLanguage;
        if (!lang.Equals(FallbackLanguage, StringComparison.OrdinalIgnoreCase) && TryGetOwn(GetLanguage(lang), number, out entry))
        {
            return true;
        }

        return TryGetOwn(GetLanguage(FallbackLanguage), number, out entry);
    }

    /// <summary>
    /// Creates a formatted string of the localization entry using the specified language.
    /// Uses string interpolation under the hood. This method is preferably relative to the object array method signature.
    /// Example:
    /// Localization.Format(1073841, "jpn", $"{totalItems}{maxItems}{totalWeight}");
    /// </summary>
    /// <param name="lang">Language in ISO 639-2 format</param>
    /// <param name="number">Localization number</param>
    /// <param name="handler">interpolated string handler used by the compiler as a string builder during compilation</param>
    /// <returns>A copy of the localization text where the placeholder arguments have been replaced with string representations of the provided interpolation arguments</returns>
    public static PooledArraySpanFormattable Format(
        int number, string lang,
        [InterpolatedStringHandlerArgument("number", "lang")]
        ref LocalizationEntry.LocalizationInterpolationHandler handler
    )
    {
        var chars = handler.ToPooledArray(out var length);
        handler = default; // Defensive clear
        return new PooledArraySpanFormattable(chars, length);
    }

    /// <summary>
    /// Creates a formatted string of the localization entry using the <see cref="FallbackLanguage" />.
    /// Uses string interpolation under the hood. This method is preferably relative to the object array method signature.
    /// Example:
    /// Localization.Format(1073841, $"{totalItems}{maxItems}{totalWeight}");
    /// </summary>
    /// <param name="number">Localization number</param>
    /// <param name="handler">interpolated string handler used by the compiler as a string builder during compilation</param>
    /// <returns>A copy of the localization text where the placeholder arguments have been replaced with string representations of the provided interpolation arguments</returns>
    public static PooledArraySpanFormattable Format(
        int number,
        [InterpolatedStringHandlerArgument("number")]
        ref LocalizationEntry.LocalizationInterpolationHandler handler
    )
    {
        var chars = handler.ToPooledArray(out var length);
        handler = default; // Defensive clear
        return new PooledArraySpanFormattable(chars, length);
    }
}
