using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Soma.App;

/// <summary>
/// Compresses finished recordings into the archive, by kind and series (his, 12-13: "compress after writing, keep it
/// organized by series", into the OneDrive "Soma shares" folder he shares with a friend). Each one is written to a
/// .partial folder, read back and compared byte for byte with the raw files, renamed into place, and only then is the
/// raw copy deleted (his call, 12-13). About 13 times smaller (12-13: 17 GB of recordings packed to 1.3 GB).
/// </summary>
internal static class RecordingArchiver
{
    /// <summary>Kinds (his, 12-13: "the short ovals don't need to be with the big ovals, the road courses separate").</summary>
    private static readonly HashSet<string> BigOvals = new(StringComparer.Ordinal) { "medium oval", "long oval", "super speedway" };

    /// <summary>Every finished raw recording in <paramref name="localDir"/> (marked finished, or not written to for
    /// <see cref="RaceDb.StillWriting"/>) goes into the archive. Returns how many did; a failure is logged and the raw
    /// copy stays for the next try.</summary>
    public static int ArchiveFinished(string localDir, string archiveDir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localDir);
        ArgumentException.ThrowIfNullOrWhiteSpace(archiveDir);
        if (!Directory.Exists(localDir))
        {
            return 0;
        }
        FinishDeletes(localDir);
        int done = 0;
        foreach (string dir in Directory.GetDirectories(localDir).Order(StringComparer.Ordinal).Take(RecordingFiles.MaxRecordings))
        {
            if (!RecordingFiles.IsRecording(dir) || !IsFinished(dir))
            {
                continue;
            }
            try
            {
                Log.Info($"archived: {Archive(dir, archiveDir)}");
                done++;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or CorruptRecordingException
                or InvalidDataException or System.Text.Json.JsonException)
            {
                Log.Error($"recording not archived, raw copy kept: {dir}", e);
            }
        }
        return done;
    }

    /// <summary>Whether a finished raw recording is still waiting (the last run couldn't move it).</summary>
    public static bool AnyFinished(string localDir) =>
        Directory.Exists(localDir)
        && Directory.GetDirectories(localDir).Take(RecordingFiles.MaxRecordings).Any(d => RecordingFiles.IsRecording(d) && IsFinished(d));

    /// <summary>A raw recording nobody is writing: marked finished, or its frames untouched for a while (a crash).</summary>
    public static bool IsFinished(string dir)
    {
        string frames = Path.Combine(dir, RecordingFiles.Frames);
        return File.Exists(frames) && Directory.Exists(Path.Combine(dir, RecordingFiles.YamlDir))
            && (File.Exists(Path.Combine(dir, Recorder.FinishedFile)) || DateTime.UtcNow - File.GetLastWriteTimeUtc(frames) >= RaceDb.StillWriting);
    }

    /// <summary>One raw recording into the archive; its archived folder. The raw copy is deleted once the archived
    /// one reads back the same.</summary>
    public static string Archive(string rawDir, string archiveDir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawDir);
        if (!IsFinished(rawDir))
        {
            throw new IOException($"not a finished raw recording: {rawDir}");
        }
        using var yaml = new YamlFiles(rawDir);
        Dictionary<int, string> index = yaml.ReadIndex();
        if (index.Count == 0)
        {
            throw new CorruptRecordingException($"no session YAML in {rawDir}");
        }
        SessionInfo info = SessionInfoYaml.Parse(yaml.Read(index[index.Keys.Max()]));
        string final = Path.Combine(archiveDir, Place(info), Path.GetFileName(rawDir));
        if (!Directory.Exists(final))
        {
            Write(rawDir, final, index);
        }
        Verify(rawDir, final, index); // also when a run before was cut off between the rename and the delete
        string deleting = rawDir + RecordingFiles.DeletingSuffix;
        MoveWhenFree(rawDir, deleting); // fails, nothing deleted, while any file in it is open (12-13: a scan had one)
        Directory.Delete(deleting, recursive: true);
        return final;
    }

    private const int MoveTries = 5;
    private static readonly TimeSpan MoveWait = TimeSpan.FromMilliseconds(300);

    /// <summary>Windows refuses the move for a moment after the files were written (a scan of them, seen in the tests 12-13,
    /// 12-16 and 12-28), so a few tries; the last one throws. Every folder move here goes through it.</summary>
    private static void MoveWhenFree(string from, string to)
    {
        for (int i = 1; i < MoveTries; i++)
        {
            try
            {
                Directory.Move(from, to);
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(MoveWait);
            }
        }
        Directory.Move(from, to);
    }

    /// <summary>Raw copies a run before renamed for deleting (archived and checked) but didn't finish deleting.</summary>
    private static void FinishDeletes(string localDir)
    {
        foreach (string dir in Directory.GetDirectories(localDir, "*" + RecordingFiles.DeletingSuffix).Take(RecordingFiles.MaxRecordings))
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Error($"archived recording's raw copy not deleted yet: {dir}", e);
            }
        }
    }

    /// <summary>&lt;kind&gt;/&lt;car&gt;-series-&lt;id&gt; ("hosted" for a race outside a series, "test" for a test drive).</summary>
    public static string Place(SessionInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        string car = Slug(info.Me?.CarName is { Length: > 0 } name ? name : "unknown-car");
        WeekendInfo w = info.Weekend;
        if (w.EventType == "Test")
        {
            return Path.Combine("other", $"{car}-test");
        }
        string kind = w.TrackType == "road course" ? "road"
            : w.TrackType == "short oval" ? "short-ovals"
            : BigOvals.Contains(w.TrackType) ? "big-ovals"
            : "other";
        return Path.Combine(kind, w.SeriesId == 0 ? $"{car}-hosted" : $"{car}-series-{w.SeriesId}");
    }

    /// <summary>"Super Formula Lights 324" -> "super-formula-lights-324".</summary>
    private static string Slug(string text)
    {
        var slug = new StringBuilder(text.Length);
        foreach (char c in text.ToLowerInvariant())
        {
            bool keep = char.IsAsciiLetterOrDigit(c);
            if (keep || (slug.Length > 0 && slug[^1] != '-'))
            {
                slug.Append(keep ? c : '-');
            }
        }
        return slug.ToString().TrimEnd('-');
    }

    /// <summary>The compressed copy into a .partial folder, renamed into place once complete.</summary>
    private static void Write(string rawDir, string final, Dictionary<int, string> index)
    {
        string partial = final + RecordingFiles.PartialSuffix;
        if (Directory.Exists(partial))
        {
            Directory.Delete(partial, recursive: true); // a run cut off before
        }
        Directory.CreateDirectory(partial);
        using (FileStream raw = File.OpenRead(Path.Combine(rawDir, RecordingFiles.Frames)))
        using (var gz = new GZipStream(File.Create(Path.Combine(partial, RecordingFiles.FramesGz)), CompressionLevel.Optimal))
        {
            raw.CopyTo(gz);
        }
        using (var gz = new GZipStream(File.Create(Path.Combine(partial, RecordingFiles.YamlTarGz)), CompressionLevel.Optimal))
        using (var tar = new TarWriter(gz))
        {
            foreach (string name in YamlOrder(index))
            {
                tar.WriteEntry(Path.Combine(rawDir, RecordingFiles.YamlDir, name), name);
            }
        }
        foreach (string extra in new[] { "soma.log", Recorder.FinishedFile })
        {
            string from = Path.Combine(rawDir, extra);
            if (File.Exists(from))
            {
                File.Copy(from, Path.Combine(partial, extra));
            }
        }
        CopyQuestionClips(rawDir, partial);
        MoveWhenFree(partial, final); // just written, so scanned too (12-28: two tests refused once in about 12 runs)
    }

    /// <summary>Most question clips one recording keeps; past it the recording stays raw rather than lose any.</summary>
    public const int MaxQuestionClips = 10_000;

    /// <summary>The question clips go with their recording (12-27): the raw copy is deleted after this.</summary>
    private static void CopyQuestionClips(string rawDir, string partial)
    {
        string from = Path.Combine(rawDir, QuestionMic.Folder);
        if (!Directory.Exists(from))
        {
            return;
        }
        string[] clips = Directory.GetFiles(from);
        if (clips.Length > MaxQuestionClips)
        {
            throw new IOException($"{clips.Length} question clips, over {MaxQuestionClips}: kept raw");
        }
        string to = Directory.CreateDirectory(Path.Combine(partial, QuestionMic.Folder)).FullName;
        foreach (string clip in clips)
        {
            File.Copy(clip, Path.Combine(to, Path.GetFileName(clip)));
        }
    }

    /// <summary>index.json first, then each YAML in tick order: the order frames ask for them.</summary>
    private static List<string> YamlOrder(Dictionary<int, string> index) =>
        [RecordingFiles.Index, .. index.OrderBy(e => e.Key).Select(e => e.Value)];

    /// <summary>The archived frames and every YAML file the same, byte for byte, as the raw ones.</summary>
    private static void Verify(string rawDir, string final, Dictionary<int, string> index)
    {
        using (FileStream raw = File.OpenRead(Path.Combine(rawDir, RecordingFiles.Frames)))
        using (var gz = new GZipStream(File.OpenRead(Path.Combine(final, RecordingFiles.FramesGz)), CompressionMode.Decompress))
        {
            if (!Same(raw, gz))
            {
                throw new IOException($"archived frames differ from the raw ones: {final}");
            }
        }
        VerifyYaml(Path.Combine(rawDir, RecordingFiles.YamlDir), final, YamlOrder(index));
    }

    /// <summary>The archive holds exactly <paramref name="expected"/>, in order, each the same as its raw file.</summary>
    private static void VerifyYaml(string rawYamlDir, string final, List<string> expected)
    {
        int seen = 0;
        using (var gz = new GZipStream(File.OpenRead(Path.Combine(final, RecordingFiles.YamlTarGz)), CompressionMode.Decompress))
        using (var tar = new TarReader(gz))
        {
            for (; seen <= expected.Count && tar.GetNextEntry() is { } entry; seen++)
            {
                if (seen == expected.Count || entry.Name != expected[seen] || entry.DataStream is null)
                {
                    throw new IOException($"archived YAML out of order at {entry.Name}: {final}");
                }
                using FileStream raw = File.OpenRead(Path.Combine(rawYamlDir, entry.Name));
                if (!Same(raw, entry.DataStream))
                {
                    throw new IOException($"archived YAML differs from the raw file {entry.Name}: {final}");
                }
            }
        }
        if (seen != expected.Count)
        {
            throw new IOException($"archived YAML has {seen} files, the raw recording {expected.Count}: {final}");
        }
    }

    private static bool Same(Stream a, Stream b) => SHA256.HashData(a).AsSpan().SequenceEqual(SHA256.HashData(b));
}
