namespace Soma.Tests;

/// <summary>His rule, 12-19 (reads in the car caused lag): races.db reads the recording being written only when he settles,
/// never on a timer. In the car: once he's stopped in his pit box. Out of the car: once he's out. Never at a race stop.</summary>
public class ReadMomentTests
{
    [Fact]
    public void DrivingThenStoppingInTheBoxReadsOnce()
    {
        var moment = new ReadMoment();
        Assert.False(moment.Update(0, onTrack: true, inStall: false, SessionType.Practice, SessionState.Racing));
        Assert.False(moment.Update(30, onTrack: true, inStall: false, SessionType.Practice, SessionState.Racing));
        Assert.True(moment.Update(31, onTrack: true, inStall: true, SessionType.Practice, SessionState.Racing));
        Assert.False(moment.Update(32, onTrack: true, inStall: true, SessionType.Practice, SessionState.Racing)); // once
    }

    [Fact]
    public void GettingOutOfTheCarReads()
    {
        var moment = new ReadMoment();
        _ = moment.Update(0, onTrack: true, inStall: false, SessionType.OpenQualify, SessionState.Racing);
        Assert.True(moment.Update(60, onTrack: false, inStall: false, SessionType.OpenQualify, SessionState.Racing));
    }

    /// <summary>Joining out of the car, or sitting in the box at the start, isn't a moment: nothing was driven.</summary>
    [Fact]
    public void NothingDrivenNoRead()
    {
        var moment = new ReadMoment();
        Assert.False(moment.Update(0, onTrack: false, inStall: false, SessionType.Practice, SessionState.Racing));
        Assert.False(moment.Update(5, onTrack: true, inStall: true, SessionType.Practice, SessionState.Racing));
    }

    /// <summary>Leaving the stall and stopping in it again within seconds (a flicker, a nudge) reads only the first time.</summary>
    [Fact]
    public void ABriefMoveOutOfTheBoxDoesNotReadAgain()
    {
        var moment = new ReadMoment();
        _ = moment.Update(0, onTrack: true, inStall: false, SessionType.Practice, SessionState.Racing);
        Assert.True(moment.Update(40, onTrack: true, inStall: true, SessionType.Practice, SessionState.Racing));
        _ = moment.Update(41, onTrack: true, inStall: false, SessionType.Practice, SessionState.Racing);
        Assert.False(moment.Update(44, onTrack: true, inStall: true, SessionType.Practice, SessionState.Racing));
    }

    /// <summary>A race stop: no read while he's about to leave the box. After the flag, getting out of the car reads.</summary>
    [Fact]
    public void ARaceStopDoesNotReadButTheEndDoes()
    {
        var moment = new ReadMoment();
        _ = moment.Update(0, onTrack: true, inStall: false, SessionType.Race, SessionState.Racing);
        Assert.False(moment.Update(600, onTrack: true, inStall: true, SessionType.Race, SessionState.Racing));
        _ = moment.Update(630, onTrack: true, inStall: false, SessionType.Race, SessionState.Racing);
        Assert.True(moment.Update(1500, onTrack: false, inStall: false, SessionType.Race, SessionState.CoolDown));
    }
}
