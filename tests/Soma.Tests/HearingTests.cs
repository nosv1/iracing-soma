using Soma.App;

namespace Soma.Tests;

/// <summary>His words off the question key, once heard (his design, 12-30): notes, the mishearings put right, the prompt Whisper
/// is primed with, what What Soma said shows, and the answer said at once or at a call window.</summary>
public sealed class HearingTests : IDisposable
{
    private readonly string _settingsPath = Path.Combine(Path.GetTempPath(), $"soma-hearing-{Guid.NewGuid():N}.json");

    public void Dispose() => File.Delete(_settingsPath);

    private static readonly AskRequest[] Asks = [.. AskRequests.Starting];

    [Theory]
    [InlineData("Note, TC 9 felt better.", "TC 9 felt better.")]
    [InlineData("note: the exit of 8 is bumpy", "The exit of 8 is bumpy")]
    [InlineData("Note.", "")]
    public void ANoteStartsWithTheNoteWord(string text, string note)
    {
        Heard heard = Hearing.Read(text, Asks, "note");
        Assert.Equal(HeardKind.Note, heard.Kind);
        Assert.Equal(note, heard.Note);
        Assert.Null(heard.Request);
    }

    /// <summary>A note is never a request, even with a request's words in it; and another word for notes works the same.</summary>
    [Fact]
    public void ANoteWithARequestsWordsIsStillANote()
    {
        Assert.Equal(HeardKind.Note, Hearing.Read("Note, the race update came late.", Asks, "note").Kind);
        Assert.Equal(HeardKind.Note, Hearing.Read("Memo, the race update came late.", Asks, "Memo").Kind);
        Assert.Equal(HeardKind.Request, Hearing.Read("Memo, the race update came late.", Asks, "note").Kind);
        Assert.Equal(HeardKind.NoMatch, Hearing.Read("Notes on the car: loose.", Asks, "note").Kind); // "notes" isn't "note"
    }

    [Theory]
    [InlineData(null, "note")]
    [InlineData("", "note")]
    [InlineData("  Memo! ", "memo")]
    [InlineData("radio note", "radio note")]
    [InlineData("one two three", "note")] // more than two words
    [InlineData("averyveryverylongnoteword", "note")]
    public void TheNoteWordIsCheckedAsItLoads(string? word, string kept) => Assert.Equal(kept, Hearing.NoteWordOf(word));

    /// <summary>voice-trials.md, run 1: every model heard "fuel" as "dual"; the small ones "Carbine", "Labs", "Get behind".</summary>
    [Theory]
    [InlineData("Dual update.", "fuel update")]
    [InlineData("Carbine.", "car behind")]
    [InlineData("Get behind.", "gap behind")]
    [InlineData("Race up there.", "race update")]
    [InlineData("Paste difference behind", "pace difference behind")]
    public void KnownMishearingsArePutRight(string heard, string meant)
    {
        Assert.Equal(meant, Hearing.Fixed(AskRequests.Normal(heard)));
        AskRequest[] his = [.. Asks, new(["car behind"], AskSubject.CarBehind, [Piece.CarName]), new(["pace difference behind"], AskSubject.CarBehind, [Piece.CarPace])];
        Assert.Equal(meant, Hearing.Read(heard, his, "note").Request is { } r ? Hearing.RequestName(r) : null);
    }

    [Fact]
    public void AMishearingIsPutRightOnlyAsAWholeWord()
    {
        Assert.Equal("fuel fuel", Hearing.Fixed("dual dual"));
        Assert.Equal("dualities", Hearing.Fixed("dualities"));
        Assert.Equal("gap behind the car behind", Hearing.Fixed("get behind the carbine"));
    }

    /// <summary>Whisper wrote his "laps left" as "Lap's left." (12-30): an apostrophe joins its word.</summary>
    [Fact]
    public void AnApostropheJoinsItsWord()
    {
        Assert.Equal("laps left", AskRequests.Normal("Lap's left."));
        Assert.Equal("whats the gap", AskRequests.Normal("What’s the gap?"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("[BLANK_AUDIO]")]
    [InlineData("(wind blowing)")]
    public void NoWordsIsNothing(string text)
    {
        Heard heard = Hearing.Read(text, Asks, "note");
        Assert.Equal(HeardKind.Nothing, heard.Kind);
        Assert.Equal("(asked aloud; no words heard)", Hearing.Line(heard));
    }

    [Fact]
    public void WhatSomaSaidShowsWhatItHeard()
    {
        Assert.Equal("\"Gap behind.\" → gap behind", Hearing.Line(Hearing.Read("Gap behind.", Asks, "note")));
        Assert.Equal("Note: TC 9 felt better.", Hearing.Line(Hearing.Read("Note, TC 9 felt better.", Asks, "note")));
        Assert.Equal("\"Where's Soto?\" → no request has those words", Hearing.Line(Hearing.Read("Where's Soto?", Asks, "note")));
        Assert.Equal("Note: (nothing after the note word)", Hearing.Line(Hearing.Read("Note.", Asks, "note")));
    }

    [Fact]
    public void TheWordsAreSavedBesideTheClip()
    {
        string wav = Path.Combine(Path.GetTempPath(), $"soma-clip-{Guid.NewGuid():N}.wav");
        string txt = Path.ChangeExtension(wav, ".txt");
        try
        {
            Heard heard = Hearing.Read("Note, TC 9 felt better.", Asks, "note");
            AskedAloud.SaveText(wav, heard, Hearing.Line(heard));
            Assert.Equal("Note, TC 9 felt better.\nNote: TC 9 felt better.\n", File.ReadAllText(txt));
        }
        finally
        {
            File.Delete(txt);
        }
    }

    /// <summary>His phrases first, then the note word and the words his mishearings stand for, then the session's cars; once each.</summary>
    [Fact]
    public void ThePromptHasHisPhrasesFirst()
    {
        DriverEntry[] drivers =
        [
            new(0, "Pace Car", IsPaceCar: true, UserId: 0),
            new(1, "Michael Soto", UserId: 11, CarName: "BMW M4 GT3", CarNumber: "7"),
            new(2, "Jan Woodmansee", UserId: 12, CarName: "Mercedes-AMG GT3 2020", CarNumber: "42"),
            new(3, "Sam Soto", UserId: 13, CarName: "BMW M4 GT3", CarNumber: "8"),
        ];
        string prompt = WhisperPrompt.Build(Asks, "memo", drivers);
        Assert.StartsWith("Car ahead. Gap ahead. Gap behind. Race update. Fuel update. Strategy update. Throw caution. Throw a caution. Full course yellow. Memo. Fuel. Pace. Car behind. Laps.", prompt, StringComparison.Ordinal);
        Assert.Contains("BMW M4 GT3. Mercedes-AMG GT3 2020. Soto. Woodmansee. Numbers 7, 42, 8.", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Pace Car", prompt, StringComparison.Ordinal);
    }

    /// <summary>Whisper keeps a prompt's end and drops its start past 224 tokens: a full grid is cut, his phrases kept.</summary>
    [Fact]
    public void ThePromptIsCutAtItsCapAndKeepsHisPhrases()
    {
        DriverEntry[] grid = [.. Enumerable.Range(0, IrsdkVars.CarSlots).Select(i =>
            new DriverEntry(i, $"Driver Longsurnamenumber{i}", UserId: 100 + i, CarName: $"Car model {i}", CarNumber: $"{i}"))];
        string prompt = WhisperPrompt.Build(Asks, "note", grid);
        Assert.InRange(prompt.Length, WhisperPrompt.MaxChars - 40, WhisperPrompt.MaxChars);
        Assert.StartsWith("Car ahead. Gap ahead.", prompt, StringComparison.Ordinal);
        Assert.EndsWith(".", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void TheStartingRequestsSoundUnlikeTheNoteWord()
    {
        Assert.Empty(AskChecks.OfNoteWord("note", Asks));
        AskRequest[] clash = [.. Asks, new(["note update"], AskSubject.Race, [Piece.RaceClock]), new(["not ahead"], AskSubject.Race, [Piece.RaceClock])];
        List<AskCheck> checks = AskChecks.OfNoteWord("note", clash);
        Assert.Equal([AskCheckKind.Inside, AskCheckKind.SoundsLike], checks.Select(c => c.Kind));
        Assert.Contains("kept as a note", checks[0].Text, StringComparison.Ordinal);
    }

    /// <summary>A phrase typed on the Ask tab that starts with the note word is warned about there too.</summary>
    [Fact]
    public void APhraseStartingWithTheNoteWordIsWarned()
    {
        List<AskCheck> checks = AskChecks.Of("note the gap", 0, Asks, [], "note");
        Assert.Contains(checks, c => c.Kind == AskCheckKind.Inside && c.Text.Contains("kept as a note", StringComparison.Ordinal));
        Assert.DoesNotContain(AskChecks.Of("gap to the leader", 0, Asks, [], "note"), c => c.Text.Contains("note", StringComparison.Ordinal));
    }

    [Fact]
    public void AnAnswerHasItsOwnRowAndSayAgainAnother()
    {
        Assert.Equal(FactKind.Answer, CallScheduler.KindOf(new AnswerFact(Asks[0], "P3 Smith.")));
        Assert.Equal(FactKind.SayAgain, CallScheduler.KindOf(new AnswerFact(null, AnswerFact.SayAgain)));
        Assert.Equal(Moment.WhenAsked, CallScheduler.SaidAt(new AnswerFact(Asks[0], "")));
        Assert.Equal([Moment.WhenAsked], new SomaSettings().MomentsOf(FactKind.Answer));
        Assert.Equal([Moment.WhenAsked], new SomaSettings().MomentsOf(FactKind.SayAgain));
    }

    /// <summary>"When asked": the scheduler says it on the frame it comes; "Call window" alone: not the scheduler's to say.</summary>
    [Fact]
    public void WhenAskedIsSaidAtOnce()
    {
        var answer = new AnswerFact(Asks[0], "P3 Smith.");
        Assert.Equal([answer], new CallScheduler().Due([answer], 0.3, _ => [Moment.WhenAsked], new TrackSpots()));
        Assert.Empty(new CallScheduler().Due([answer], 0.3, _ => [Moment.Straight], new TrackSpots()));
        Assert.Empty(new CallScheduler().Due([answer], 0.3, _ => [], new TrackSpots()));
    }

    /// <summary>blue_behind_p1 (him P2): asked "gap ahead" mid-race, answered on the next frame from the race then; "Say again"
    /// for words that ask for nothing; a note, nothing.</summary>
    [Fact]
    public void AQuestionIsAnsweredOnTheNextFrame()
    {
        List<(double Time, EventFact Fact)> said = Replayed(null, 40, [Hearing.Read("Gap ahead.", Asks, "note"), Hearing.Read("Where's Soto?", Asks, "note"),
            Hearing.Read("Note, a note.", Asks, "note")]);
        AnswerFact[] answers = [.. said.Select(s => s.Fact).OfType<AnswerFact>()];
        Assert.Equal(2, answers.Length);
        Assert.Same(Asks[1], answers[0].Request);
        Assert.Matches(@"^\w.*, P1\.", answers[0].Text); // the name and place; the gap once iRacing has one
        Assert.Equal(AnswerFact.SayAgain, answers[1].Text);
        Assert.Single(said.Where(s => s.Fact is AnswerFact).Select(s => s.Time).Distinct()); // both on the one frame
    }

    [Fact]
    public void SayAgainCanBeOff()
    {
        var settings = new SettingsStore(_settingsPath);
        SomaSettings now = settings.Current;
        settings.Update(now with { Facts = new Dictionary<FactKind, Moment[]>(now.Facts) { [FactKind.SayAgain] = [] } });
        List<(double Time, EventFact Fact)> said = Replayed(settings, 40, [Hearing.Read("Where's Soto?", Asks, "note"), Hearing.Read("Gap ahead.", Asks, "note")]);
        Assert.Equal([Asks[1]], said.Select(s => s.Fact).OfType<AnswerFact>().Select(a => a.Request));
    }

    /// <summary>"Call window": held in the window queue and said there; a replay has no windows, so at once (the queue's rule).</summary>
    [Fact]
    public void AtTheCallWindowItGoesThroughTheWindowQueue()
    {
        var settings = new SettingsStore(_settingsPath);
        SomaSettings now = settings.Current;
        settings.Update(now with { Facts = new Dictionary<FactKind, Moment[]>(now.Facts) { [FactKind.Answer] = [Moment.Straight] } });
        List<(double Time, EventFact Fact)> said = Replayed(settings, 40, [Hearing.Read("Gap ahead.", Asks, "note")]);
        Assert.Single(said.Select(s => s.Fact).OfType<AnswerFact>());
    }

    /// <summary>The fixture replayed, the questions asked on frame <paramref name="askAt"/>; what was said after.</summary>
    private static List<(double Time, EventFact Fact)> Replayed(SettingsStore? settings, int askAt, Heard[] questions)
    {
        var said = new List<(double Time, EventFact Fact)>();
        var pipeline = new Pipeline(new Player(new PlayerConstants([])), settings, (_, _) => { }, (fact, t) => said.Add((t, fact))) { NameDrivers = false };
        int n = 0;
        foreach (Frame frame in Recordings.Loader("blue_behind_p1").Frames())
        {
            pipeline.Handle(frame);
            if (++n == askAt)
            {
                said.Clear();
                Assert.All(questions, q => Assert.Equal(q.Kind is HeardKind.Request or HeardKind.NoMatch, pipeline.Ask(q)));
            }
        }
        return said;
    }
}
