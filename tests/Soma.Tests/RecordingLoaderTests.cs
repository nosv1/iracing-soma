namespace Soma.Tests;

/// <summary>Reading a recording for replay.</summary>
public class RecordingLoaderTests
{
    /// <summary>12-12 Michigan (20261212-180154): the recorder wrote empty frames (tick 0) before iRacing had sent the
    /// session info, and the replay refused the whole race. They're skipped, as races.db's reader already did (12-09);
    /// a real frame with no session info before it is still a broken recording.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(5, false)]
    public void AnEmptyFrameBeforeTheSessionInfoIsSkipped(int tick, bool replays)
    {
        string dir = Path.Combine(Path.GetTempPath(), "soma-early-" + Guid.NewGuid().ToString("N"));
        try
        {
            string from = Path.Combine(Recordings.Root, "laps");
            Directory.CreateDirectory(Path.Combine(dir, "yaml_history"));
            File.WriteAllText(Path.Combine(dir, "frames.txt"), $"{{\"SessionTick\": {tick}}}\n" + File.ReadAllText(Path.Combine(from, "frames.txt")));
            foreach (string file in Directory.GetFiles(Path.Combine(from, "yaml_history")))
            {
                File.Copy(file, Path.Combine(dir, "yaml_history", Path.GetFileName(file)));
            }
            int expected = Recordings.Frames("laps").Count;
            if (replays)
            {
                Assert.Equal(expected, new RecordingLoader(dir).Frames().Count());
            }
            else
            {
                Assert.Throws<CorruptRecordingException>(() => new RecordingLoader(dir).Frames().Count());
            }
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
