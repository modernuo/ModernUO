using System.Threading;
using Xunit;

namespace Server.Tests;

[Collection("Sequential Server Tests")]
public class EventLoopContextCopyTests
{
    [Fact]
    public void WorkPostedToACopyRunsOnTheLoop()
    {
        var context = new EventLoopContext();
        var copy = context.CreateCopy();
        var ran = false;

        copy.Post(_ => ran = true, null);
        context.ExecuteTasks();

        Assert.True(ran);
    }
}
