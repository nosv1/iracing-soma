using Soma.App;

namespace Soma.Tests;

/// <summary>The Ask tab's Heard list (01-01, his: "need a cleaner way to see requests that didn't get triggered").</summary>
public class HeardLogTests
{
    private static readonly AskRequest CarAhead = new(["car ahead", "driver ahead"], AskSubject.CarAhead, []);

    /// <summary>01-01 21:16:56 (`logs/20270101-191552.log`): "Car behind." matched none of his requests; 21:18:09 "Car ahead." did.</summary>
    [Fact]
    public void MissesAndAnswersWithTheirWords()
    {
        var log = new HeardLog();
        log.Add(new Heard("Car behind.", HeardKind.NoMatch), @"C:\r\questions\20270101-211652.604.wav", null);
        log.Add(new Heard("Car ahead.", HeardKind.Request, CarAhead), @"C:\r\questions\20270101-211805.964.wav", null);

        HeardEntry[] all = log.Recent();

        Assert.Equal(("noMatch", "car behind", (string?)null), (all[0].Kind, all[0].Words, all[0].Matched));
        Assert.Equal(("request", "car ahead"), (all[1].Kind, all[1].Matched));
        Assert.Equal(@"C:\r\questions\20270101-211652.604.wav", log.ClipOf(all[0].Seq));
        Assert.Null(log.ClipOf(99));
    }

    [Fact]
    public void KeepsTheLatest()
    {
        var log = new HeardLog();
        for (int i = 0; i < HeardLog.MaxHeard + 3; i++)
        {
            log.Add(new Heard($"clip {i}", HeardKind.NoMatch), $@"C:\q\{i}.wav", null);
        }

        HeardEntry[] all = log.Recent();

        Assert.Equal(HeardLog.MaxHeard, all.Length);
        Assert.Equal(4, all[0].Seq);
        Assert.Null(log.ClipOf(1)); // gone from the list: no clip by its number
    }
}
