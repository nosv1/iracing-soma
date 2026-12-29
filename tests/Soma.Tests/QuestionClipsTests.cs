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

    /// <summary>A question asked on the key is a line of his in What Soma said (12-27), with no session time; the page reads
    /// it as JSON. Notes and the Debrief read these lines too (12-28).</summary>
    [Fact]
    public void AnAskedLineWithoutASessionTimeReachesThePage()
    {
        var said = new Soma.App.CallLog();
        said.Add(Soma.App.CallLog.You, "(asked aloud, 2.1 s; not heard yet: the clips are read after the race)", null);
        said.Add("spotter", "Car left", 3008.5);
        said.Add("engineer", "Gap to P4 ahead is 0.9 seconds", 3009.234);

        using var json = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(said.Recent(), Soma.App.SettingsStore.Json));
        System.Text.Json.JsonElement[] lines = [.. json.RootElement.EnumerateArray()];

        Assert.Equal(["you", "spotter", "engineer"], lines.Select(l => l.GetProperty("who").GetString()));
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

/// <summary>A replay from a set time (his, 12-27), to try the chat and the mic button at a moment of a race.</summary>
public sealed class ReplayStartTests
{
    [Theory]
    [InlineData("2655", null, 2655.0)]
    [InlineData("2:2655.5", 2, 2655.5)]
    [InlineData("0:0", 0, 0.0)]
    public void AStartIsSecondsWithASessionIfWanted(string text, int? session, double seconds) =>
        Assert.Equal(new ReplayStart(session, seconds), ReplayStart.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("1:2:3")]
    [InlineData("x:20")]
    [InlineData("NaN")]
    public void AnythingElseIsNoStart(string text) => Assert.Null(ReplayStart.Parse(text));

    [Fact]
    public void TheStartIsReachedInItsSessionOrAnyLaterOne()
    {
        var start = new ReplayStart(2, 2655);

        Assert.False(start.Reached(1, 3000)); // qualifying ran past 2655 s: not it
        Assert.False(start.Reached(2, 2654.9));
        Assert.True(start.Reached(2, 2655));
        Assert.True(start.Reached(3, 10));
        Assert.True(new ReplayStart(null, 100).Reached(0, 100));
    }
}

/// <summary>The Ask tab's answers now (12-28): one for each of his requests, in their order, from the frames as they come.</summary>
public sealed class AskAnswersTests
{
    [Fact]
    public void EachRequestIsAnsweredFromTheRace()
    {
        var pipeline = new Soma.App.Pipeline(new Player(new PlayerConstants([])), null, (_, _) => { }, (_, _) => { });
        Assert.Null(pipeline.AnswersNow);
        foreach (Frame frame in Recordings.Loader("laps_p2").Frames())
        {
            pipeline.Handle(frame);
        }

        IReadOnlyList<string> now = pipeline.AnswersNow ?? throw new InvalidOperationException("no answers");
        Assert.Equal(AskRequests.Starting.Count, now.Count);
        Assert.All(now, a => Assert.EndsWith(".", a, StringComparison.Ordinal));
        int race = AskRequests.Starting.ToList().FindIndex(r => r.About == AskSubject.Race);
        Assert.StartsWith("You're P", now[race], StringComparison.Ordinal);
    }
}
