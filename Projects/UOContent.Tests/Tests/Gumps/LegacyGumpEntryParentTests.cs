using Server.Gumps;
using Xunit;

namespace Server.Tests.Gumps;

public class LegacyGumpEntryParentTests
{
    [Fact]
    public void AddingTwiceKeepsOneEntry()
    {
        var gump = new Gump(0, 0);
        var entry = new GumpPage(0);

        gump.Add(entry);
        gump.Add(entry);

        Assert.Single(gump.Entries);
        Assert.Same(gump, entry.Parent);
    }

    [Fact]
    public void AddingToAnotherGumpMovesEntry()
    {
        var first = new Gump(0, 0);
        var second = new Gump(0, 0);
        var entry = new GumpPage(0);

        first.Add(entry);
        second.Add(entry);

        Assert.Empty(first.Entries);
        Assert.Single(second.Entries);
        Assert.Same(second, entry.Parent);
    }

    [Fact]
    public void SettingParentMovesEntry()
    {
        var first = new Gump(0, 0);
        var second = new Gump(0, 0);
        var entry = new GumpPage(0);

        entry.Parent = first;
        entry.Parent = second;

        Assert.Empty(first.Entries);
        Assert.Single(second.Entries);

        entry.Parent = null;

        Assert.Empty(second.Entries);
    }

    [Fact]
    public void RemoveClearsParent()
    {
        var gump = new Gump(0, 0);
        var entry = new GumpPage(0);

        gump.Add(entry);
        gump.Remove(entry);

        Assert.Empty(gump.Entries);
        Assert.Null(entry.Parent);
    }

    [Fact]
    public void EntryRemovedThroughListCanBeAddedAgain()
    {
        var gump = new Gump(0, 0);
        var entry = new GumpPage(0);

        gump.Add(entry);
        gump.Entries.Clear();
        gump.Add(entry);

        Assert.Single(gump.Entries);
    }
}
