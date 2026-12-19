using System;
using System.IO;
using System.Text;

namespace Server.Tests;

/// <summary>
/// A raw client <c>cliloc.&lt;language&gt;</c> file in its own data directory, registered until disposed. Use a
/// language code no client ships, so the lookups cannot reach real client files.
/// </summary>
internal sealed class TestClilocFile : IDisposable
{
    private readonly string _directory;

    public TestClilocFile(string language, params (int Number, string Text)[] entries)
    {
        _directory = Path.Combine(Path.GetTempPath(), $"muo-cliloc-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        Write(Path.Combine(_directory, $"cliloc.{language}"), entries);

        ServerConfiguration.DataDirectories.Add(_directory);
        Localization.Clear();
    }

    /// <summary>Writes the uncompressed client layout: int 2, short 1, then number i32, flag u8, length u16, UTF-8.</summary>
    public static void Write(string path, ReadOnlySpan<(int Number, string Text)> entries)
    {
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write(2);
        writer.Write((short)1);
        foreach (var (number, text) in entries)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            writer.Write(number);
            writer.Write((byte)0);
            writer.Write((ushort)bytes.Length);
            writer.Write(bytes);
        }
    }

    public void Dispose()
    {
        ServerConfiguration.DataDirectories.Remove(_directory);
        Localization.Clear();
        Directory.Delete(_directory, true);
    }
}
