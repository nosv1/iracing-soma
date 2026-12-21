using Soma.App;

namespace Soma.Tests;

/// <summary>One Soma, one event after another (12-20: the Nashville race, then Lime Rock; Nashville's laps and burn said
/// "Short 16 laps on fuel, one stop does it" with fuel for 12 spare). A recording says the same after another event as on
/// its own, after "session changed" for the switch (his sheet: said on a server switch). The full recordings check it on
/// his PC (<see cref="GoldenTranscriptTests.NothingCarriesIntoTheNextEvent"/>); these trimmed ones, from other events,
/// everywhere.</summary>
public class NextEventTests
{
    [Theory]
    [InlineData("daytona_lap1_passes", "glen_stale_estimate")]
    [InlineData("daytona_lap1_passes", "pit_stop_in")]
    public void NothingCarriesIntoTheNextEvent(string first, string next)
    {
        string nextDir = Path.Combine(Recordings.Root, next);
        List<string> together = Transcript.OfRun([Path.Combine(Recordings.Root, first), nextDir], Program.Constants);
        Frame start = new RecordingLoader(nextDir).Frames().First();
        List<string> alone = PastTheHold(start, Transcript.Of(nextDir, Program.Constants));
        Assert.Equal(alone, AfterTheSwitch(PastTheHold(start, together), next, alone.Count));
    }

    /// <summary>A new server's first second is held (<see cref="Session.SwitchHoldTicks"/>, a glitch guard), so what falls
    /// in it isn't said after a switch; a frame of slack.</summary>
    internal const double SwitchHeldS = (Session.SwitchHoldTicks + 6) / 60.0;

    /// <summary>The lines of <paramref name="next"/> in a run. The switch says "session changed" (his sheet); a recording
    /// that opens on a stale server says it on its own too (Lime Rock, 12-20), so it's left out only when it's the one
    /// line more than <paramref name="aloneCount"/>.</summary>
    internal static List<string> AfterTheSwitch(List<string> together, string next, int aloneCount)
    {
        List<string> after = [.. together.SkipWhile(line => line != $"recording: {next}").Skip(1)];
        if (after.Count == aloneCount + 1)
        {
            int switched = after.FindIndex(line => line.EndsWith("engineer  session changed", StringComparison.Ordinal));
            Assert.True(switched >= 0, $"one line more after the switch to {next}, and it isn't \"session changed\"");
            after.RemoveAt(switched);
        }
        return after;
    }

    /// <summary>The lines without those said in the hold: in the recording's first session, before its first frame's time
    /// plus <see cref="SwitchHeldS"/>. Each line is "S{session} {time} ..."; the last, frame errors, is kept.</summary>
    internal static List<string> PastTheHold(Frame start, List<string> lines)
    {
        ArgumentNullException.ThrowIfNull(start);
        string firstSession = $"S{start.SessionNum}";
        return [.. lines.Where(line =>
        {
            string[] fields = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
            return fields.Length < 3 || fields[0] != firstSession
                || double.Parse(fields[1], System.Globalization.CultureInfo.InvariantCulture) >= start.SessionTime + SwitchHeldS;
        })];
    }
}
