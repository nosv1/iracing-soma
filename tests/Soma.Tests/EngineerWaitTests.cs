using Soma.App;

namespace Soma.Tests;

/// <summary>When a line waiting for the air is given up (01-01, his: "requests need to never get thrown away").</summary>
public class EngineerWaitTests
{
    /// <summary>01-01 21:17 (`logs/20270101-191552.log`): "Gap to P11 Jackson ahead is 9.0 seconds, they're 0.3 a lap quicker, plus 47
    /// iRating available" played from 21:17:05 and the "Say again" after it was dropped at 21:17:12, "after 5000 ms waiting". The
    /// engineer's own line playing doesn't count against the next one.</summary>
    [Fact]
    public void ItsOwnVoicesLineBeforeItDoesntCount()
    {
        int blocked = Wait(0, ownVoice: true, ms: 7000);
        Assert.Equal(0, blocked);
        Assert.False(Engineer.GivesUp(asked: false, blocked));
    }

    [Fact]
    public void AnotherVoiceHoldingItFiveSecondsDropsALine()
    {
        int blocked = Wait(0, ownVoice: false, ms: 5000);
        Assert.True(Engineer.GivesUp(asked: false, blocked));
        Assert.False(Engineer.GivesUp(asked: false, Wait(0, ownVoice: false, ms: 4900)));
    }

    [Fact]
    public void AnAnswerIsNeverGivenUp() => Assert.False(Engineer.GivesUp(asked: true, Wait(0, ownVoice: false, ms: 60_000)));

    private static int Wait(int blocked, bool ownVoice, int ms)
    {
        for (int t = 0; t < ms; t += Engineer.PollMs)
        {
            blocked = Engineer.Held(blocked, ownVoice);
        }
        return blocked;
    }
}
