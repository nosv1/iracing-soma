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

/// <summary>The chat's updates (his, 12-27: "gap to car ahead, race update, strategy update ... fuel update"): his words to a
/// call he already has, answered from the race as it stands.</summary>
public sealed class RequestsTests
{
    [Theory]
    [InlineData("gap to car ahead", "GapAhead")]
    [InlineData("who's in front", "GapAhead")]
    [InlineData("race update", "Race")]
    [InlineData("where am I", "Race")]
    [InlineData("fuel update", "Fuel")]
    [InlineData("Strategy update?", "Strategy")]
    [InlineData("when do I box", "Strategy")]
    public void HisWordsAskForACall(string text, string expected) => Assert.Equal(Enum.Parse<Request>(expected), Requests.Match(text));

    [Theory]
    [InlineData("lap time around sebring")]
    [InlineData("")]
    [InlineData("fuelish")]
    public void OtherWordsAreNoted(string text) => Assert.Null(Requests.Match(text));

    /// <summary>Asked all through a race (the hand-made one with him P2, steady laps): each answer comes with the next frame, as
    /// written calls, and once the gap is measured the gap answer is the gap call.</summary>
    [Fact]
    public void EachUpdateIsAnsweredFromTheNextFrame()
    {
        var pipeline = new Soma.App.Pipeline(new Player(new PlayerConstants([])), null, (_, _) => { }, (_, _) => { });
        var answers = new Dictionary<Request, List<string>>();
        int frames = 0;
        foreach (Frame frame in Recordings.Loader("laps_p2").Frames())
        {
            pipeline.Handle(frame);
            if (++frames % 10 == 0)
            {
                foreach (Request request in Enum.GetValues<Request>())
                {
                    List<string> heard = answers.TryGetValue(request, out List<string>? list) ? list : answers[request] = [];
                    pipeline.Ask(request, heard.Add);
                }
            }
        }

        int asked = answers[Request.Race].Count;
        Assert.True(asked > 0, "no answers");
        Assert.All(answers.Values, heard => Assert.Equal(asked, heard.Count));
        Assert.Contains(answers[Request.GapAhead], a => a.Contains("Gap to P1", StringComparison.Ordinal)); // his place may go first, as on the calls
        Assert.All(answers[Request.Race], a => Assert.StartsWith("You're P", a, StringComparison.Ordinal));
        Assert.All(answers.Values.SelectMany(a => a), a => Assert.EndsWith(".", a, StringComparison.Ordinal));
    }

    /// <summary>The page's list of what he can ask (his, 12-28): every request is on it, with its words, and the chat's
    /// answer to words it doesn't know names them all.</summary>
    [Fact]
    public void EveryRequestIsListedWithItsWords()
    {
        Assert.Equal(Enum.GetValues<Request>().Order(), Requests.Known.Select(k => k.Request).Order());
        Assert.All(Requests.Known, k => Assert.All(k.Words, w => Assert.Equal(k.Request, Requests.Match(w))));
        Assert.All(Requests.Known, k => Assert.Contains(k.Name.ToLowerInvariant(), Soma.App.CallLog.NotYet, StringComparison.Ordinal));
    }

    /// <summary>The list's answers now: one for each request, in its order, worked out from the frames as they come.</summary>
    [Fact]
    public void TheListAnswersEachRequestFromTheRace()
    {
        var pipeline = new Soma.App.Pipeline(new Player(new PlayerConstants([])), null, (_, _) => { }, (_, _) => { });
        Assert.Null(pipeline.AnswersNow);
        foreach (Frame frame in Recordings.Loader("laps_p2").Frames())
        {
            pipeline.Handle(frame);
        }

        IReadOnlyList<string> now = pipeline.AnswersNow ?? throw new InvalidOperationException("no answers");
        Assert.Equal(Requests.Known.Count, now.Count);
        Assert.StartsWith("You're P", now[Requests.Known.ToList().FindIndex(k => k.Request == Request.Race)], StringComparison.Ordinal);
        Assert.All(now, a => Assert.EndsWith(".", a, StringComparison.Ordinal));
    }
}
