namespace Soma.Tests;

/// <summary>The fuel window sets the service, silently (his, the Ricard debrief B1, 12-22).</summary>
public class WindowServiceTests
{
    /// <summary>The Ricard league race, 12-22 (this PC only: the full recording). "Fuel window open, box by lap 23" at
    /// 2826.1 s; autofill had 71 L in iRacing's pit fuel and flickered 70 / 71 on its own; he set 73 at 2927.9 s and
    /// stopped on lap 21 for fuel only. Worked at the window's line: 13.08 L in the tank, 3.452 L a lap, pit entry 0.992 of
    /// a lap away, so 9.66 L there and 75.1 L of tank space; 24 laps left less the 3.79 in the tank plus the 0.3 spare is
    /// 20.51 laps, 70.8 L, 71 up (74 until 12-25, with a lap in the reserve that couldn't come). Set once (one line in the window before his stop); his from 2927.9 s (71 to 73).</summary>
    [Fact]
    public void RicardSetsTheWindowsServiceUntilHeChangesIt()
    {
        if (!Recordings.Full().TryGetValue("20261222-191902", out string? ricard))
        {
            return; // full recordings are local only
        }
        var player = new Player(new PlayerConstants([]));
        player.BoxAhead.Prior = new StopPrior(32.9, 2.59); // races.db before that race; without it one more lap is on the border
        Session? session = null;
        var set = new List<string>();
        double? hisAt = null;
        foreach (Frame frame in new RecordingLoader(ricard).Frames())
        {
            session = Handler.OnFrame(session, frame, player).Session;
            if (player.NewWindowService is { } service)
            {
                set.Add($"{frame.SessionTime:F1} {service.Say()}");
            }
            if (player.WindowService.His && hisAt is null)
            {
                hisAt = frame.SessionTime;
            }
        }
        Assert.Equal(["2826.1 Fuel only, add 71 litres"], set);
        Assert.Equal(2927.9, hisAt ?? 0, 0.05);
    }
}
