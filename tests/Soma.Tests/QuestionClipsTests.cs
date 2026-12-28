namespace Soma.Tests;

/// <summary>The question key on the wheel and its clips (his, 12-27: a first race that only records what he asks).</summary>
public sealed class QuestionClipsTests
{
    private const string Wheel = "54022650-ca8a-11f0-8003-444553540000";

    private static WheelButton B(int button) => new(Wheel, button);

    private static WheelButton[] Done(WheelButton[]? key)
    {
        Assert.NotNull(key);
        return key;
    }

    private static byte[] Bytes(byte value, int count) => Enumerable.Repeat(value, count).ToArray();

    [Fact]
    public void AKeyOfTwoButtonsCountsOnlyWithBothHeld()
    {
        WheelButton[] key = [B(12), B(14)];

        Assert.False(Chord.IsHeld(key, [B(12)]));
        Assert.True(Chord.IsHeld(key, [B(14), B(12), B(3)]));
        Assert.False(Chord.IsHeld([], [B(12)]));
    }

    [Fact]
    public void AButtonIsTheSameWhateverItsNameOrTheCaseOfItsDevice()
    {
        Assert.Equal(new WheelButton(Wheel.ToUpperInvariant(), 5) { Name = "MOZA R12 Base" }, B(5));
        Assert.True(Chord.IsHeld([B(5) with { Name = "MOZA R12 Base" }], [new WheelButton(Wheel.ToUpperInvariant(), 5)]));
    }

    [Fact]
    public void ASavedKeyKeepsRealButtonsOnceAndAtMostFour()
    {
        WheelButton[] saved = Chord.Checked([B(1), B(1), B(0), B(129), new WheelButton(" ", 3), B(2), B(3), B(4), B(5)]);

        Assert.Equal([B(1), B(2), B(3), B(4)], saved);
        Assert.Empty(Chord.Checked(null));
    }

    [Fact]
    public void SettingTheKeyTakesTheMostButtonsHeldAtOnce()
    {
        var capture = new ChordCapture();

        Assert.Null(capture.Update([]));
        Assert.Null(capture.Update([B(14)]));
        Assert.Null(capture.Update([B(14), B(12)]));
        Assert.Null(capture.Update([B(12)])); // let go one at a time
        Assert.Equal([B(12), B(14)], Done(capture.Update([])));
    }

    [Fact]
    public void SettingTheKeyIgnoresMoreButtonsThanAKeyHolds()
    {
        var capture = new ChordCapture();

        Assert.Null(capture.Update([B(1), B(2)]));
        Assert.Null(capture.Update([B(1), B(2), B(3), B(4), B(5)]));
        Assert.Equal([B(1), B(2)], Done(capture.Update([])));
    }

    /// <summary>The chat (12-27): his lines and Soma's written answers have no session time, and the page reads them as JSON.</summary>
    [Fact]
    public void AChatLineWithoutASessionTimeReachesThePage()
    {
        var said = new Soma.App.CallLog();
        said.Add(Soma.App.CallLog.You, "what's my gap to Kirk", null);
        said.Add(Soma.App.CallLog.Soma, Soma.App.CallLog.NotYet, null);
        said.Add("engineer", "Gap to P4 ahead is 0.9 seconds", 3009.234);

        using var json = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(said.Recent(), Soma.App.SettingsStore.Json));
        System.Text.Json.JsonElement[] lines = [.. json.RootElement.EnumerateArray()];

        Assert.Equal(["you", "soma", "engineer"], lines.Select(l => l.GetProperty("who").GetString()));
        Assert.Equal(System.Text.Json.JsonValueKind.Null, lines[0].GetProperty("sessionS").ValueKind);
        Assert.Equal(3009.2, lines[2].GetProperty("sessionS").GetDouble());
    }

    [Fact]
    public void AClipStartsWithTheAudioBeforeTheKeyAndEndsAfterTheTail()
    {
        var clip = new ClipBuffer(prerollBytes: 4, maxClipBytes: 100, tailBytes: 3);
        Assert.Null(clip.Write(Bytes(1, 6))); // only the last 4 are kept
        Assert.Null(clip.Write(Bytes(2, 2)));

        clip.Start();
        Assert.Null(clip.Write(Bytes(3, 5)));
        clip.Release();
        byte[]? done = clip.Write(Bytes(4, 5));

        Assert.Equal([1, 1, 2, 2, 3, 3, 3, 3, 3, 4, 4, 4], done);
        Assert.False(clip.Recording);
    }

    [Fact]
    public void AClipRightAfterStartingHasOnlyTheAudioThereWas()
    {
        var clip = new ClipBuffer(prerollBytes: 8, maxClipBytes: 100, tailBytes: 0);
        Assert.Null(clip.Write(Bytes(7, 2)));

        clip.Start();
        clip.Release();

        Assert.Equal([7, 7], clip.Write(Bytes(9, 2)));
    }

    [Fact]
    public void AKeyHeldPastTheLongestClipEndsItThere()
    {
        var clip = new ClipBuffer(prerollBytes: 2, maxClipBytes: 6, tailBytes: 2);
        clip.Start();

        Assert.Null(clip.Write(Bytes(5, 4)));
        Assert.Equal([5, 5, 5, 5, 6, 6], clip.Write(Bytes(6, 4)));
        clip.Release(); // after the clip ended: nothing more
        Assert.Null(clip.Write(Bytes(6, 4)));
    }

    [Fact]
    public void TheRingWrapsInOrder()
    {
        var clip = new ClipBuffer(prerollBytes: 4, maxClipBytes: 100, tailBytes: 0);
        Assert.Null(clip.Write([1, 2, 3]));
        Assert.Null(clip.Write([4, 5]));

        clip.Start();
        clip.Release();

        Assert.Equal([2, 3, 4, 5], clip.Write([6]));
    }
}
