using Soma.App;

namespace Soma.Tests;

/// <summary>Saving laps leave the briefing's pace and burn (his, 12-29): his lift-and-coast test at Motegi moved his typical lap
/// 1:48.65 to 1:49.14 and his burn 3.32 to 3.30.</summary>
public class SavingLapsTests
{
    /// <summary>One session's laps, each at its fuel at the line: the burns and times given, one more lap so the last has a burn.</summary>
    private static List<DbLap> Session(string recording, double fuelL, (double Burn, double TimeS)[] laps)
    {
        var list = new List<DbLap>(laps.Length + 1);
        for (int i = 0; i <= laps.Length; i++)
        {
            double? time = i < laps.Length ? laps[i].TimeS : 109;
            list.Add(new DbLap(recording, 2, 0, i + 1, time, fuelL, Green: true, Position: 1, Wetness: 1));
            fuelL -= i < laps.Length ? laps[i].Burn : 0;
        }
        return list;
    }

    /// <summary>The 12-28 practice at his push burn (3.316 L at 1:48.65, 1.83 a minute) and the 12-29 test's settled laps
    /// (20261229-181516, laps 4 to 8: 3.20 to 3.24 L at 1:48.74 to 1:49.24, 1.76 to 1.78 a minute). At 2 % the line is 1.79 a
    /// minute: every test lap is a saving lap, no push lap is.</summary>
    [Fact]
    public void HisLiftAndCoastLapsAreSavingLaps()
    {
        List<DbLap> push = Session("20261228-170539", 84, [.. Enumerable.Repeat((3.316, 108.65), 6)]);
        List<DbLap> test = Session("20261229-181516", 70, [(3.200, 109.20), (3.236, 109.08), (3.214, 108.74), (3.203, 109.24), (3.207, 109.15)]);
        HashSet<DbLap> saving = BriefingSource.SavingLaps([.. push, .. test], wet: false, 2);
        Assert.Equal(5, saving.Count);
        Assert.All(saving, l => Assert.Equal("20261229-181516", l.Recording));
        Assert.Empty(BriefingSource.SavingLaps([.. push, .. test], wet: false, 5)); // 4 % under at most: none past 5 %
    }
}
