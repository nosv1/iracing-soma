namespace Soma.Tests;

/// <summary>A car ahead went off (Chris, 12-10): said once it's back up to speed, through the call
/// windows; passing it first is the gain, not an overtake.</summary>
public class WentOffTests
{
    private static List<(double Time, EventFact Fact)> Facts(string fixture)
    {
        Session? session = null;
        var player = new Player(new PlayerConstants([]));
        var said = new List<(double, EventFact)>();
        foreach (Frame frame in Recordings.Loader(fixture).Frames())
        {
            FrameResult packet = Handler.OnFrame(session, frame, player);
            session = packet.Session;
            said.AddRange(packet.EventFacts.Select(f => (frame.SessionTime, f)));
        }
        return said;
    }

    /// <summary>went_off: 10-20 race, 300-420 s. P6 (car 6) went off at 384.1 s about 380 m ahead of
    /// him (P10), inside the yellow call's 600 m: the yellow says it, so no went-off call.</summary>
    [Fact]
    public void AnOffTheYellowCoversIsNotAWentOffCall()
    {
        List<(double Time, EventFact Fact)> facts = Facts("went_off");
        Assert.Contains(facts, f => f.Fact is FlagsChangedFact { Cause: not null });
        Assert.DoesNotContain(facts, f => f.Fact is WentOffFact);
    }

    [Theory]
    [InlineData(5.8, 0.9, false, "P6 went off, lost 6 seconds, now 0.9 ahead")]
    [InlineData(6.1, 2.4, true, "P6 went off with damage, lost 6 seconds, now 2.4 ahead")]
    [InlineData(0.3, 3.0, false, "P6 went off, now 3.0 ahead")]
    public void ItSaysWhoTheLossAndTheGap(double lost, double gap, bool damage, string said) =>
        Assert.Equal(said, new WentOffFact(6, 0, lost, gap, damage).ToSpeech());

    [Fact]
    public void PassingAWreckIsYourPlaceATowIsWhoWasTowed()
    {
        Assert.Equal("Up to P13", new OffGainFact(13).ToSpeech());
        Assert.Equal("Up to P13, plus 40 iRating available", new OffGainFact(13, 39.6).ToSpeech());
        Assert.Equal("P9 towed", new TowedFact(9, 0).ToSpeech());
        Assert.Equal("P9 towed. Up to P12, still minus 4 iRating there", new TowedFact(9, 0, 12, -4.2).ToSpeech());
    }

    [Fact]
    public void TheWindowLeftIsFromWhereHeIsToItsEnd()
    {
        StraightWindow[] windows = [new(0.2, 0.3), new(0.9, 0.05)];
        Assert.Equal(5, WindowQueue.TimeLeftS(windows, 0.25, 100), 9);   // halfway along the first
        Assert.Equal(10, WindowQueue.TimeLeftS(windows, 0.95, 100), 9);  // across the line
        Assert.Equal(0, WindowQueue.TimeLeftS(windows, 0.5, 100));       // between windows
        Assert.Equal(0, WindowQueue.TimeLeftS(windows, 0.25, null));     // no lap time yet
    }

    /// <summary>Daytona at 14 °/s is one window round the whole lap (12-10): just before the line a call still
    /// fits, instead of waiting for the line and landing on spot 1's lap call.</summary>
    [Fact]
    public void AWholeLapWindowAlwaysHasALapLeft()
    {
        StraightWindow[] wholeLap = [new(0, 1)];
        Assert.Equal(49, WindowQueue.TimeLeftS(wholeLap, 0.95, 49), 9);
        Assert.Equal(49, WindowQueue.TimeLeftS(wholeLap, 0.0, 49), 9);
    }

    /// <summary>Lanier (12-10, a 15 s lap): windows of 1.3 and 1.5 s. A 3.2 s call never fits one, so it goes
    /// at the start of the longer; a 1.1 s call fits either; a call that would fit just waits for room.</summary>
    [Fact]
    public void ACallLongerThanEveryWindowGoesInTheLongest()
    {
        Assert.True(WindowQueue.Fits(3.2, timeLeftS: 1.5, inLongest: true, longestS: 1.5));
        Assert.False(WindowQueue.Fits(3.2, timeLeftS: 1.3, inLongest: false, longestS: 1.5));
        Assert.True(WindowQueue.Fits(1.1, timeLeftS: 1.3, inLongest: false, longestS: 1.5));
        Assert.False(WindowQueue.Fits(1.1, timeLeftS: 0.4, inLongest: true, longestS: 1.5));
        StraightWindow[] lanier = [new(0.393, 0.537), new(0.9, 0.033)];
        Assert.Equal(new StraightWindow(0.9, 0.033), WindowQueue.Containing(lanier, 0.95));
        Assert.Null(WindowQueue.Containing(lanier, 0.2));
    }

    /// <summary>12-12, his: in a pack a call window rarely opens and best laps were dropped (all 12 of an endurance race's).
    /// Past its age (30 s with no lap time yet) a best lap is said at his next line crossing instead, a car alongside or not.</summary>
    [Fact]
    public void ABestLapThatWaitedTooLongIsSaidAtTheLine()
    {
        static Session At(double time, double lapDist, bool atLine)
        {
            Session session = SessionFlagTests.SessionWith(SessionFlags.None);
            session.SessionTime = time;
            var me = new Car(0, 4, 0, time, TrackSurface.OnTrack, lapDist, 6);
            if (atLine)
            {
                me.Events.Add(CarEvent.NewLap);
            }
            session.Cars[0] = me;
            return session;
        }
        StraightWindow[] windows = [new(0.2, 0.3)];
        var queue = new WindowQueue();
        queue.Hold(new BestLapFact(30.12, null, Mine: true, SessionBest: false), 0);
        Assert.Null(queue.Due(At(1, 0.25, atLine: false), windows, alongside: true));  // a window, but a car beside him
        Assert.Null(queue.Due(At(31, 0.6, atLine: false), windows, alongside: true));  // too old: not dropped, waits
        Assert.Equal("Personal best, 30.12", queue.Due(At(40, 0.0, atLine: true), windows, alongside: true)?.ToSpeech());
    }

    [Fact]
    public void ACallIsTimedByItsWords()
    {
        var fact = new WentOffFact(6, 0, 5.8, 0.9, false); // "P6 went off, lost 6 seconds, now 0.9 ahead": 9 words
        Assert.Equal(9 * WindowQueue.SecondsPerWord, WindowQueue.LengthS(fact), 9);
    }
}
