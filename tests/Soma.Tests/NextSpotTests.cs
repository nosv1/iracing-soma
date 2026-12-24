namespace Soma.Tests;

/// <summary>Three pit exits before a spot are one reminder at it (the Glen practice, 12-20: "Remember, cold tyres" three times
/// at 1414.4 s).</summary>
public class NextSpotTests
{
    [Fact]
    public void AReminderHeldThreeTimesIsSaidOnce()
    {
        var scheduler = new CallScheduler();
        List<EventFact> Due(double at, params EventFact[] facts) => scheduler.Due(facts, at, _ => [Moment.OnChange], new TrackSpots(0, 0.5));
        for (int i = 0; i < 3; i++)
        {
            Assert.Empty(Due(0.1, new ColdTyresFact(Reminder: true)));
        }
        Assert.Equal("Remember, cold tyres", Assert.Single(Due(0.51)).ToSpeech());
    }
}
