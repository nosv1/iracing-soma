using Soma.App;

namespace Soma.Tests;

/// <summary>Recordings compressed into the archive after writing (his, 12-13): they read back exactly as recorded,
/// and the raw copy goes only once they do.</summary>
public sealed class RecordingArchiveTests : IDisposable
{
    private const string Name = "20261213-090000";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "soma-archive-" + Guid.NewGuid().ToString("N"));
    private readonly string _raw;
    private readonly string _archive;

    public RecordingArchiveTests()
    {
        _raw = Path.Combine(_root, "recordings", Name);
        _archive = Path.Combine(_root, "Soma shares");
        CopyRecording(Path.Combine(Recordings.Root, "valid"), _raw);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void AnArchivedRecordingReadsBackAsRecorded()
    {
        File.WriteAllText(Path.Combine(_raw, Recorder.FinishedFile), "");

        string archived = RecordingArchiver.Archive(_raw, _archive);

        Assert.False(Directory.Exists(_raw), "the raw copy goes once the archived one checks out");
        Assert.Empty(Directory.GetDirectories(Path.Combine(_root, "recordings")));
        Assert.True(File.Exists(Path.Combine(archived, RecordingFiles.FramesGz)));
        Assert.Equal(Raw(Path.Combine(Recordings.Root, "valid")), Raw(archived));
        Assert.Equal(
            new RecordingLoader(Path.Combine(Recordings.Root, "valid")).Frames().Select(f => f.SessionTick),
            new RecordingLoader(archived).Frames().Select(f => f.SessionTick));
    }

    /// <summary>12-27: the raw copy is deleted once archived, so anything not copied is lost; question clips are copied.</summary>
    [Fact]
    public void QuestionClipsGoWithTheirRecording()
    {
        File.WriteAllText(Path.Combine(_raw, Recorder.FinishedFile), "");
        string clips = Directory.CreateDirectory(Path.Combine(_raw, QuestionMic.Folder)).FullName;
        File.WriteAllBytes(Path.Combine(clips, "20261227-193000.000.wav"), [1, 2, 3]);

        string archived = RecordingArchiver.Archive(_raw, _archive);

        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(archived, QuestionMic.Folder, "20261227-193000.000.wav")));
    }

    /// <summary>12-13: a startup scan held a file open while the first archive run deleted raw copies, and three were
    /// left half deleted (archived and checked, so nothing was lost, but they couldn't be read or archived again).</summary>
    [Fact]
    public void AFileHeldOpenKeepsTheWholeRawCopyUntilTheNextTry()
    {
        File.WriteAllText(Path.Combine(_raw, Recorder.FinishedFile), "");
        int files = Directory.GetFiles(_raw, "*", SearchOption.AllDirectories).Length;

        using (new FileStream(Path.Combine(_raw, RecordingFiles.Frames), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Equal(0, RecordingArchiver.ArchiveFinished(Path.Combine(_root, "recordings"), _archive));
        }

        Assert.Equal(files, Directory.GetFiles(_raw, "*", SearchOption.AllDirectories).Length);
        Assert.Equal(1, RecordingArchiver.ArchiveFinished(Path.Combine(_root, "recordings"), _archive));
        Assert.Empty(Directory.GetDirectories(Path.Combine(_root, "recordings")));
    }

    [Fact]
    public void ARecordingStillBeingWrittenStaysRaw()
    {
        File.SetLastWriteTimeUtc(Path.Combine(_raw, RecordingFiles.Frames), DateTime.UtcNow); // fresh, no finished mark

        Assert.Equal(0, RecordingArchiver.ArchiveFinished(Path.Combine(_root, "recordings"), _archive));
        Assert.True(Directory.Exists(_raw));
    }

    [Fact]
    public void TheArchivedCopyWinsAndAHalfWrittenOneIsIgnored()
    {
        File.WriteAllText(Path.Combine(_raw, Recorder.FinishedFile), "");
        CopyRecording(_raw, Path.Combine(_root, "recordings", "20261213-100000"));
        string archived = RecordingArchiver.Archive(_raw, _archive);
        CopyRecording(Path.Combine(Recordings.Root, "valid"), _raw); // its raw copy back, as if the delete hadn't happened
        Directory.CreateDirectory(Path.Combine(_archive, "road", "x-series-1", "20261213-110000" + RecordingFiles.PartialSuffix));
        File.WriteAllText(Path.Combine(_archive, "road", "x-series-1", "20261213-110000" + RecordingFiles.PartialSuffix, RecordingFiles.FramesGz), "");

        List<string> found = RecordingFiles.Find(Path.Combine(_root, "recordings"), _archive);

        Assert.Equal([archived, Path.Combine(_root, "recordings", "20261213-100000")], found);
    }

    [Fact]
    public void AnArchiveReadsAnEarlierYamlAfterALaterOne()
    {
        File.WriteAllText(Path.Combine(_raw, Recorder.FinishedFile), "");
        string archived = RecordingArchiver.Archive(_raw, _archive);
        using var yaml = new YamlFiles(archived);
        List<string> files = [.. yaml.ReadIndex().OrderBy(e => e.Key).Select(e => e.Value)];

        string later = yaml.Read(files[^1]);
        string earlier = yaml.Read(files[0]);

        Assert.Equal(File.ReadAllText(Path.Combine(Recordings.Root, "valid", "yaml_history", files[0]), RecordingLoader.Cp1252), earlier);
        Assert.NotEqual(earlier, later);
    }

    [Theory]
    [InlineData("road course", "Race", 611, "Super Formula Lights 324", "road/super-formula-lights-324-series-611")]
    [InlineData("short oval", "Race", 604, "Mini Stock", "short-ovals/mini-stock-series-604")]
    [InlineData("long oval", "Race", 0, "ARCA Chevrolet SS", "big-ovals/arca-chevrolet-ss-hosted")]
    [InlineData("super speedway", "Test", 0, "Mercedes-AMG GT3 2020", "other/mercedes-amg-gt3-2020-test")]
    [InlineData("dirt oval", "Race", 7, "", "other/unknown-car-series-7")]
    public void ARecordingIsFiledByKindAndSeries(string trackType, string eventType, int series, string car, string expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        var info = new SessionInfo(
            new WeekendInfo(1, 1, SeriesId: series, TrackType: trackType, EventType: eventType), [],
            [new DriverEntry(3, "Chris", CarName: car)], DriverCarIdx: 3);

        Assert.Equal(expected.Replace('/', Path.DirectorySeparatorChar), RecordingArchiver.Place(info));
    }

    /// <summary>Every frame's JSON and the YAML that came with it.</summary>
    private static List<string> Raw(string dir) =>
        [.. new RecordingLoader(dir).RawFrames().Select(f => f.Root.GetRawText() + "|" + f.YamlFile + "|" + f.Yaml)];

    private static void CopyRecording(string from, string to)
    {
        Directory.CreateDirectory(Path.Combine(to, RecordingFiles.YamlDir));
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)));
        }
    }
}
