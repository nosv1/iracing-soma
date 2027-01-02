using Soma.App;

namespace Soma.Tests;

/// <summary>The X closes Soma, but closing one of two windows doesn't (12-09: a second copy's close ended it under a minimised window).</summary>
public class OpenPagesTests
{
    private const long Now = 1_000_000;

    [Fact]
    public void TheLastPageClosingLeavesNone()
    {
        var pages = new OpenPages();
        pages.Seen("window", Now);
        pages.Closed("window");
        Assert.False(pages.Any(Now + OpenPages.CloseGraceMs));
    }

    /// <summary>12-09 08:26: the window minimised, heard from once a minute, and a second page opened and closed.</summary>
    [Fact]
    public void AMinimisedWindowIsStillOpen()
    {
        var pages = new OpenPages();
        pages.Seen("window", Now - 60_000);
        pages.Seen("copy", Now);
        pages.Closed("copy");
        Assert.True(pages.Any(Now + OpenPages.CloseGraceMs));
    }

    [Fact]
    public void AReloadComesBackAsANewPage()
    {
        var pages = new OpenPages();
        pages.Seen("before", Now);
        pages.Closed("before");
        pages.Seen("after", Now + 800);
        Assert.True(pages.Any(Now + OpenPages.CloseGraceMs));
    }

    /// <summary>A page that crashed never says it closed; it doesn't hold Soma open for good.</summary>
    [Fact]
    public void AVanishedPageIsForgotten()
    {
        var pages = new OpenPages();
        pages.Seen("crashed", Now);
        Assert.True(pages.Any(Now + OpenPages.GoneMs - 1));
        Assert.False(pages.Any(Now + OpenPages.GoneMs));
    }

    [Fact]
    public void AScriptAskingForTheStateIsNoPage()
    {
        var pages = new OpenPages();
        pages.Seen(null, Now);
        pages.Seen(new string('x', 65), Now);
        Assert.False(pages.Any(Now));
        for (int i = 0; i < OpenPages.MaxPages + 5; i++)
        {
            pages.Seen($"p{i}", Now + i);
        }
        pages.Closed(null); // a page from before this: nothing to forget
        Assert.True(pages.Any(Now));
    }

    /// <summary>01-01: with the release Soma on the port, every dotnet watch restart opened its window again (11 by 19:08). Only a
    /// plain start or watch's first opens one.</summary>
    [Theory]
    [InlineData(null, false)]
    [InlineData("1", false)]
    [InlineData("2", true)]
    [InlineData("14", true)]
    public void AWatchRestartOpensNoWindow(string? iteration, bool restart) => Assert.Equal(restart, Program.IsWatchRestart(iteration));
}
