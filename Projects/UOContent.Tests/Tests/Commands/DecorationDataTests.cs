using System.IO;
using Server;
using Server.Commands;
using Xunit;

namespace UOContent.Tests.Commands;

[Collection("Sequential UOContent Tests")]
public class DecorationDataTests
{
    [Fact]
    public void EveryDecorationFile_Parses()
    {
        var root = Path.Combine(Core.BaseDirectory, "Data", "Decoration");
        // Data/ is copied into the test output by the build; a missing folder means nothing would be checked.
        Assert.True(Directory.Exists(root), root);

        var files = Directory.GetFiles(root, "*.cfg", SearchOption.AllDirectories);
        Assert.NotEmpty(files);

        foreach (var file in files)
        {
            // An unknown type name throws, so a typo fails here rather than mid-[Decorate.
            Assert.NotEmpty(DecorationList.ReadAll(file));
        }
    }
}
