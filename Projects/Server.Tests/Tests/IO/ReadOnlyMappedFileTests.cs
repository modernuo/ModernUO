using System;
using System.IO;
using Xunit;

namespace Server.Tests;

public class ReadOnlyMappedFileTests
{
    private static string TempFile() => Path.Combine(Path.GetTempPath(), $"muo-romf-{Guid.NewGuid():N}.bin");

    [Fact]
    public void SpansAreBoundedByTheFileLengthNotThePage()
    {
        var path = TempFile();

        try
        {
            // 4099 bytes: not a page multiple, so a page-rounded view would leave readable padding.
            var bytes = new byte[4099];
            bytes[0] = 0xA5;
            bytes[^1] = 0x5A;
            File.WriteAllBytes(path, bytes);

            using var file = ReadOnlyMappedFile.Open(path);
            Assert.Equal(4099, file.Length);
            Assert.Equal(0xA5, file.Span(0, 1)[0]);
            Assert.Equal(0x5A, file.Span(4098, 1)[0]);
            Assert.Equal(4099, file.Span(0, 4099).Length);

            Assert.Throws<ArgumentOutOfRangeException>(() => file.Span(4098, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => file.Span(-1, 1));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void EmptyFileIsNotMapped()
    {
        var path = TempFile();

        try
        {
            File.WriteAllBytes(path, []);
            Assert.Null(ReadOnlyMappedFile.Open(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
