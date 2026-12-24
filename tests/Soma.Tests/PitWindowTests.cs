namespace Soma.Tests;

/// <summary>The pit window on races small enough to work out by hand: 100 s laps, pit exit at 5% of the lap, pit lane
/// costs 20 s plus the stop, the out lap 4% (4 s) slow.</summary>
public class PitWindowTests
{
    private const int Me = 1;
    private const int Other = 2;
    private const int GtClass = 7;

    private static readonly PitLane Lane = new(CostS: 20, DriveS: 30, OutLapShare: 0.04, ExitPct: 0.05, Stops: 5);
    private static readonly PaceWindow Window = new();

    /// <summary>A car lapping in <paramref name="lapS"/>, crossing the line <paramref name="offsetS"/> after the leader.</summary>
    private static CarRace Running(int idx, double offsetS, int laps = 10, double lapS = 100, int classId = GtClass) =>
        new(idx, classId, [.. Enumerable.Range(1, laps).Select(n => new CarLine(n, offsetS + (n * lapS), lapS, true, false))], []);

    /// <summary>He's at the line of lap 10 at 1000 s; boxing this lap for 30 s: out at 1000 + 105 + 20 + 30 = 1155.</summary>
    private static PitWindowCall? Box(CarRace other, int? tankLaps = 50, int raceLaps = 40) =>
        PitWindow.Predict([Running(Me, 0), other], new BoxPlan(Me, 1000, 30, tankLaps, raceLaps), Lane, Window);

    [Fact]
    public void HeComesOutBetweenTheCarsHalfAMinuteBack()
    {
        // 55 s back at the line: passes pit exit at 955 + 5 + 200 = 1160 (its line of lap 9 is the last one seen).
        PitWindowCall call = Box(Running(Other, 55, laps: 9))!;
        Assert.Equal(1155, call.ExitAtS, 3);
        WindowCar car = Assert.Single(call.Cars);
        Assert.Equal(5, car.GapS, 3);
        Assert.Equal(WindowCarState.Sure, car.State);
    }

    [Theory]
    [InlineData(48.5, true)] // 1.5 s ahead
    [InlineData(47, false)] // 3 s ahead
    [InlineData(60, true)] // 10 s behind
    [InlineData(61, false)]
    public void TheWindowIsTwoAheadToTenBehind(double offsetS, bool named) =>
        Assert.Equal(named, Box(Running(Other, offsetS, laps: 9))!.Cars.Count == 1);

    [Fact]
    public void ASlowerCarIsPlacedAtItsOwnPace()
    {
        // 102 s laps, last line at 950: pit exit at 950 + 5.1 + 204 = 1159.1.
        Assert.Equal(4.1, Assert.Single(Box(Running(Other, 950 - (9 * 102), laps: 9, lapS: 102))!.Cars).GapS, 3);
    }

    [Fact]
    public void AnotherClassIsntNamed() => Assert.Empty(Box(Running(Other, 55, laps: 9, classId: GtClass + 1))!.Cars);

    [Fact]
    public void NothingAfterNowIsSeen()
    {
        // The same car, with laps and a stop still to come: the same answer.
        CarRace later = Running(Other, 55, laps: 30) with { Stops = [new CarStop(1050, 1100, 0.05, 30, true, false)] };
        Assert.Equal(Box(Running(Other, 55, laps: 9))!.Cars, Box(later)!.Cars);
    }

    [Fact]
    public void ACarDueToStopIsThereOnlyIfItStaysOut()
    {
        CarRace other = Running(Other, 55, laps: 9);
        Assert.Equal(WindowCarState.IfItStaysOut, Assert.Single(Box(other, tankLaps: 12)!.Cars).State);
        Assert.Equal(WindowCarState.Sure, Assert.Single(Box(other, tankLaps: 13)!.Cars).State);
        // A tank that reaches the flag: no stop to come.
        Assert.Equal(WindowCarState.Sure, Assert.Single(Box(other, tankLaps: 12, raceLaps: 12)!.Cars).State);
        // His burn isn't known: nobody is promised.
        Assert.Equal(WindowCarState.IfItStaysOut, Assert.Single(Box(other, tankLaps: null)!.Cars).State);
    }

    [Fact]
    public void ACarThatFilledUpIsSureAgain()
    {
        CarRace other = Running(Other, 55, laps: 9) with { Stops = [new CarStop(640, 700, 0.05, 30, true, false)] };
        Assert.Equal(WindowCarState.Sure, Assert.Single(Box(other, tankLaps: 12)!.Cars).State);
        CarRace driveThrough = other with { Stops = [new CarStop(640, 665, 0.05, 0, true, false)] };
        Assert.Equal(WindowCarState.IfItStaysOut, Assert.Single(Box(driveThrough, tankLaps: 12)!.Cars).State);
    }

    [Fact]
    public void ACarJustOutOfThePitsIsPlacedFromItsExitWithASlowOutLap()
    {
        // Left the pits at 990, after its line: back at pit exit at 990 + 104 = 1094, and 1194 a lap later.
        CarRace other = Running(Other, 55, laps: 9) with { Stops = [new CarStop(940, 990, 0.05, 30, true, false)] };
        Assert.Empty(Box(other)!.Cars);
        // Out at 953: 1057, then 1157, 2 s behind him.
        CarRace near = Running(Other, 50, laps: 9) with { Stops = [new CarStop(900, 953, 0.05, 30, true, false)] };
        Assert.Equal(2, Assert.Single(Box(near)!.Cars).GapS, 3);
    }

    [Fact]
    public void AGoneCarIsntPlaced() =>
        Assert.Empty(Box(Running(Other, 55, laps: 7))!.Cars); // last seen at 755, over a lap and a half ago

    /// <summary>A car that went in at <paramref name="inAtS"/> and is still there at 1000 s.</summary>
    private static CarRace Inside(double inAtS, bool fromTrack = true) =>
        Running(Other, 55, laps: 9) with { Stops = [new CarStop(inAtS, 1130, 0.05, 80, fromTrack, false)] };

    [Fact]
    public void ACarInThePitsIsPlacedByAUsualStop()
    {
        // In at 996, 30 s of lane and 30 s stopped (as his, no other stops yet): out at 1056, a 104 s out lap: 1160, 5 s back.
        // What it really did (out at 1130) isn't known yet.
        WindowCar car = Assert.Single(Box(Inside(996))!.Cars);
        Assert.Equal(5, car.GapS, 3);
        Assert.Equal(WindowCarState.InThePits, car.State);
    }

    [Fact]
    public void AUsualStopIsWhatHisClassHasTaken()
    {
        // Three rivals stopped for 34 s this race, not his 30: 4 s later.
        IEnumerable<CarRace> stopped = Enumerable.Range(3, 3).Select(i => Running(i, 0) with { Stops = [new CarStop(500, 564, 0.05, 34, true, false)] });
        PitWindowCall call = PitWindow.Predict([Running(Me, 0), Inside(996), .. stopped], new BoxPlan(Me, 1000, 30, 50, 40), Lane, Window)!;
        Assert.Equal(9, call.Cars.Single(c => c.CarIdx == Other).GapS, 3);
    }

    [Fact]
    public void AnOverdueCarIsOutAnyMomentThenNotPlaced()
    {
        // Everyone stops for 75 s: he's out at 1200. In at 880, due out at 985 and still there: out now at the earliest, past
        // pit exit at 1104 and 1204.
        var plan = new BoxPlan(Me, 1000, 75, 50, 40);
        Assert.Equal(4, Assert.Single(PitWindow.Predict([Running(Me, 0), Inside(880)], plan, Lane, Window)!.Cars).GapS, 3);
        // 25 s late, or towed there: not placed.
        Assert.Empty(PitWindow.Predict([Running(Me, 0), Inside(870)], plan, Lane, Window)!.Cars);
        Assert.Empty(Box(Inside(996, fromTrack: false))!.Cars);
    }

    [Fact]
    public void WithoutHisPaceThereIsNoCall() =>
        Assert.Null(PitWindow.Predict([Running(Me, 0, laps: 2), Running(Other, 55)], new BoxPlan(Me, 200, 30, 50, 40), Lane, Window));

    /// <summary>A car that stopped once: in on lap 6, pit exit 20 s plus the stop late, then a 4 s slow out lap.</summary>
    private static CarRace Stopped(int idx, double stoppedS, bool caution = false)
    {
        double outAt = 605 + 20 + stoppedS;
        CarRace before = Running(idx, 0, laps: 5);
        double line6 = 600 + 12;
        double line7 = outAt + 95 + 4;
        return before with
        {
            Lines = [.. before.Lines, new CarLine(6, line6, 112, false, true), new CarLine(7, line7, line7 - line6, false, false)],
            Stops = [new CarStop(595, outAt, 0.05, stoppedS, true, caution)],
        };
    }

    [Fact]
    public void PitLaneIsLearnedFromCleanStops()
    {
        PitLane lane = PitLane.Learn([Stopped(1, 30), Stopped(2, 25), Stopped(3, 40), Stopped(4, 30, caution: true)], Window)!;
        Assert.Equal(3, lane.Stops);
        Assert.Equal(20, lane.CostS, 3);
        Assert.Equal(30, lane.DriveS, 3);
        Assert.Equal(0.04, lane.OutLapShare, 3);
        Assert.Equal(0.05, lane.ExitPct, 3);
        Assert.Null(PitLane.Learn([Stopped(1, 30), Stopped(2, 25)], Window));
    }

    [Fact]
    public void BeforeAnOutLapIsFinishedTheUsualOneIsUsed()
    {
        // At 660 all three are out (by 650), none has reached the line again.
        CarRace[] cars = [Stopped(1, 15), Stopped(2, 20), Stopped(3, 25)];
        Assert.Equal(PitLane.UsualOutLapShare, PitLane.Learn(cars.Select(c => c.Until(660)), Window)!.OutLapShare);
    }

    [Fact]
    public void TheScoreLooksWhereTheCarReallyWas()
    {
        // At his exit, 1155: a car 55 s back passes pit exit at 1160.
        CarRace other = Running(Other, 55, laps: 15);
        Assert.Equal(new Outcome(Found.OnTrack, 5), PitWindowScore.Look(other, 0.05, 1000, 1155));
        // It went in after the prediction: still in there at his exit, or out long before it.
        CarRace inside = other with { Stops = [new CarStop(1140, 1190, 0.05, 30, true, false)] };
        Assert.Equal(Found.Pitted, PitWindowScore.Look(inside, 0.05, 1000, 1155).Found);
        CarRace early = other with { Lines = [.. other.Lines.Select(l => l.AtS > 1050 ? l with { AtS = l.AtS + 40 } : l)], Stops = [new CarStop(1050, 1110, 0.05, 30, true, false)] };
        Assert.Equal(Found.Pitted, PitWindowScore.Look(early, 0.05, 1000, 1155).Found);
        Assert.Equal(Found.Gone, PitWindowScore.Look(Running(Other, 55, laps: 8), 0.05, 1000, 1155).Found);
    }

    [Fact]
    public void ACarThatStoppedAndCameOutNearHimIsThere()
    {
        // Out of the pits 3 s before him.
        CarRace other = Running(Other, 55, laps: 15) with { Stops = [new CarStop(1050, 1152, 0.05, 30, true, false)] };
        Outcome was = PitWindowScore.Look(other, 0.05, 1000, 1155);
        Assert.Equal(Found.OnTrack, was.Found);
        Assert.True(PitWindowScore.There(was));
    }
}
