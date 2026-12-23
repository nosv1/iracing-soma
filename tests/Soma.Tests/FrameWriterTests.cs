using System.Collections.Concurrent;
using Soma.App;

namespace Soma.Tests;

/// <summary>A recording ends when iRacing disconnects, not when Soma closes (his, 12-16).</summary>
public sealed class FrameWriterTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private readonly string _root = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), "soma-writer-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void AnEndedRecordingIsWrittenMarkedAndFreeToMoveWhileSomaRuns()
    {
        using var ended = new BlockingCollection<string>();
        using var writer = new FrameWriter(ended.Add);
        string first = Folder("20261216-180000"), second = Folder("20261216-190000");
        writer.Start(first);
        Assert.True(writer.TryWrite("{\"a\":1}"));

        writer.End();

        Assert.True(ended.TryTake(out string? folder, Wait), "told about the ended recording");
        Assert.Equal(first, folder);
        Assert.Equal(["{\"a\":1}"], File.ReadAllLines(Path.Combine(first, RecordingFiles.Frames)));
        Assert.True(File.Exists(Path.Combine(first, FrameWriter.FinishedFile)));
        Directory.Move(first, first + ".moved"); // what the archiver does: fails while a file in it is open
        writer.Start(second); // iRacing came back
        Assert.True(writer.TryWrite("{\"b\":2}"));
        writer.End();
        Assert.True(ended.TryTake(out folder, Wait));
        Assert.Equal(second, folder);
    }

    [Fact]
    public void ClosingMarksTheRecordingWithoutTellingAnyone()
    {
        var ended = new ConcurrentQueue<string>();
        string folder = Folder("20261216-180000");
        using (var writer = new FrameWriter(ended.Enqueue))
        {
            writer.Start(folder);
            Assert.True(writer.TryWrite("{}"));
        }

        Assert.True(File.Exists(Path.Combine(folder, FrameWriter.FinishedFile)));
        Assert.Empty(ended);
    }

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(_root, name)).FullName;

    /// <summary>12-13, 12-19: the iRacing loop's last frame came after the writer closed, an ObjectDisposedException in the
    /// log at shutdown. A closed writer drops it.</summary>
    [Fact]
    public void AFrameAfterClosingIsDroppedNotAnError()
    {
        var writer = new FrameWriter(_ => { });
        writer.Start(Folder("20261223-090000"));
        writer.Dispose();
        Assert.False(writer.TryWrite("{}"));
    }
}
