using System.Text.Json;
using Soma.App;

namespace Soma.Tests;

/// <summary>manifest.json at the archive's root (his, 12-16): every archived recording, and what it is.</summary>
public sealed class ArchiveManifestTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "soma-manifest-" + Guid.NewGuid().ToString("N"));
    private readonly string _archive;

    public ArchiveManifestTests() => _archive = Directory.CreateDirectory(Path.Combine(_root, "Soma shares")).FullName;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void EveryArchivedRecordingIsListedNewestFirstWithWhatItIs()
    {
        string read = Archive("20261213-090000");
        using var db = new RaceDb(Path.Combine(_root, "races.db"));
        Assert.Equal(1, db.ImportAll([read]));
        db.Run("INSERT INTO sessions (recording, subsession_id, session_num, type, best_lap_s, finish_position) "
            + "VALUES ('20261213-090000', 2001, 2, 'Race', 102.05341, 30)"); // the recording is too short to hold one
        Archive("20261214-090000"); // the race database hasn't read this one

        Assert.Equal(2, ArchiveManifest.Write(_archive, db));

        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(Path.Combine(_archive, ArchiveManifest.FileName)));
        JsonElement[] list = [.. json.RootElement.GetProperty("recordings").EnumerateArray()];
        Assert.Equal(2, json.RootElement.GetProperty("count").GetInt32());
        Assert.Equal(["2026-12-14T09:00:00", "2026-12-13T09:00:00"], list.Select(r => r.GetProperty("started_local").GetString()));
        Assert.Empty(list[0].GetProperty("events").EnumerateArray());
        Assert.Equal(Path.GetRelativePath(_archive, read).Replace('\\', '/'), list[1].GetProperty("path").GetString());
        Assert.True(list[1].GetProperty("frames_bytes").GetInt64() > 0);
        JsonElement recorded = Assert.Single(list[1].GetProperty("events").EnumerateArray());
        Assert.Equal(db.Rows("SELECT subsession_id FROM events")[0][0], recorded.GetProperty("subsession_id").GetInt64());
        JsonElement race = Assert.Single(recorded.GetProperty("sessions").EnumerateArray());
        Assert.Equal("Race", race.GetProperty("type").GetString());
        Assert.Equal(102.053, race.GetProperty("best_lap_s").GetDouble());
        Assert.Equal(30, race.GetProperty("finish_position").GetInt64());
        Assert.Equal(JsonValueKind.Null, race.GetProperty("start_position").ValueKind);
    }

    [Fact]
    public void AnUnchangedManifestIsLeftAlone()
    {
        Archive("20261213-090000");
        using var db = new RaceDb(Path.Combine(_root, "races.db"));

        Assert.Equal(1, ArchiveManifest.Write(_archive, db));
        Assert.Equal(-1, ArchiveManifest.Write(_archive, db));
        Assert.Equal([ArchiveManifest.FileName], Directory.GetFiles(_archive).Select(Path.GetFileName));
    }

    private string Archive(string name)
    {
        string raw = Path.Combine(_root, "recordings", name), from = Path.Combine(Recordings.Root, "valid");
        Directory.CreateDirectory(Path.Combine(raw, RecordingFiles.YamlDir));
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(raw, Path.GetRelativePath(from, file)));
        }
        File.WriteAllText(Path.Combine(raw, Recorder.FinishedFile), "");
        return RecordingArchiver.Archive(raw, _archive);
    }
}
