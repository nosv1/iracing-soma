namespace Soma.Tests;

/// <summary>Requests he builds on the Ask tab (his, 12-28): whole phrases, pieces from one list, answers from the race.</summary>
public class AskRequestsTests
{
    private static AskRequest Starting(string phrase) => AskRequests.Starting.Single(r => r.Phrases.Contains(phrase));

    /// <summary>His words, as he says them: the whole phrase, its words in order, anywhere in the question.</summary>
    [Theory]
    [InlineData("gap behind", "gap behind")]
    [InlineData("Gap behind?", "gap behind")]
    [InlineData("what's the gap ahead", "gap ahead")]
    [InlineData("car ahead", "car ahead")]
    [InlineData("give me a race update please", "race update")]
    [InlineData("Fuel update.", "fuel update")]
    public void HisPhraseAsksForItsRequest(string said, string phrase) =>
        Assert.Same(Starting(phrase), AskRequests.Match(said, AskRequests.Starting));

    /// <summary>A word alone isn't a phrase (12-28: "gap behind" went to the gap ahead when single words asked), nor the
    /// words out of order.</summary>
    [Theory]
    [InlineData("gap")]
    [InlineData("behind gap")]
    [InlineData("fuel status")]
    [InlineData("pace difference behind")]
    [InlineData("")]
    public void OtherWordsAskForNothing(string said) => Assert.Null(AskRequests.Match(said, AskRequests.Starting));

    /// <summary>The longer phrase wins; two of one length on different requests is no answer, not a guess.</summary>
    [Fact]
    public void TheLongerPhraseWinsAndATieIsNone()
    {
        AskRequest gap = new(["gap"], AskSubject.CarAhead, [Piece.CarGap]), behind = Starting("gap behind");
        Assert.Same(behind, AskRequests.Match("gap behind", [gap, behind]));
        Assert.Same(gap, AskRequests.Match("gap please", [gap, behind]));
        AskRequest fuel = new(["fuel"], AskSubject.You, [Piece.YourFuel]);
        Assert.Null(AskRequests.Match("fuel gap", [gap, fuel]));
    }

    /// <summary>Every piece has one entry, and its label is unique in its group: the Ask tab lists them from here.</summary>
    [Fact]
    public void EveryPieceHasOneEntry()
    {
        Assert.Equal(Enum.GetValues<Piece>().Order(), AskPieces.All.Select(e => e.Piece).Order());
        Assert.All(AskPieces.All.GroupBy(e => e.Group), g => Assert.Equal(g.Count(), g.Select(e => e.Label).Distinct().Count()));
        Assert.All(AskPieces.All, e => Assert.False(string.IsNullOrWhiteSpace(e.Example), $"{e.Piece} has no example")); // 01-01, his: hints out of a race
        Assert.All(AskRequests.Starting, r => Assert.All(r.Pieces, p => Assert.Equal(AskPieces.GroupOf(r.About), AskPieces.Of(p).Group)));
    }

    /// <summary>From a recording: each starting request answers in whole sentences; the car ones name the car.</summary>
    [Fact]
    public void TheStartingRequestsAnswerFromARace()
    {
        var player = new Player(new PlayerConstants([]));
        Session? session = null;
        foreach (Frame frame in Recordings.Loader("laps_p2").Frames())
        {
            session = Handler.OnFrame(session, frame, player).Session;
        }

        Session race = session ?? throw new InvalidOperationException("no frames");
        Dictionary<string, string> said = AskRequests.Starting.ToDictionary(r => r.Phrases[0], r => AskRequests.Answer(r, race, player, ("Lap 5 · 12:34 left", 2.0)));
        Assert.All(said.Values, a => Assert.EndsWith(".", a, StringComparison.Ordinal));
        Assert.Matches(@"^(\w[\w' .-]*, )?P1\. [0-9.]+ ahead", said["gap ahead"]);
        Assert.StartsWith(said["gap ahead"].TrimEnd('.'), said["car ahead"], StringComparison.Ordinal);
        Assert.Contains("Lap 5 · 12:34 left", said["race update"], StringComparison.Ordinal);
    }

    /// <summary>The iRating and Incidents subjects (01-01, his: "I need iRating facts, as well as incident allowance facts"),
    /// from a recorded race: in the words of the calls that say them on the grid and at an incident.</summary>
    [Fact]
    public void IRatingAndIncidentsAnswerFromARace()
    {
        var player = new Player(new PlayerConstants([]));
        Session? session = null;
        foreach (Frame frame in Recordings.Loader("michigan_incidents_unposted").Frames())
        {
            session = Handler.OnFrame(session, frame, player).Session;
        }
        Session race = session ?? throw new InvalidOperationException("no frames");
        int place = race.PlayerCar!.Position;
        var rating = new AskRequest(["irating update"], AskSubject.IRating, [Piece.IRatingPlace, Piece.IRatingPlaceUp, Piece.IRatingLine, Piece.IRatingField]);
        var incidents = new AskRequest(["incidents"], AskSubject.Incidents, [Piece.IncidentsCount, Piece.IncidentsAllowance, Piece.IncidentsPenalty]);
        var ahead = new AskRequest(["irating ahead"], AskSubject.CarAhead, [Piece.CarIRating]);

        string ir = AskRequests.Answer(rating, race, player, ("", 2.0));
        string inc = AskRequests.Answer(incidents, race, player, ("", 2.0));
        string car = AskRequests.Answer(ahead, race, player, ("", 2.0));

        Assert.Matches($@"^P{place}, (plus|minus) \d+ iRating\. P{place - 1}, (plus|minus) \d+ iRating\. (P\d+ or better gains iRating|Any finish gains iRating|Even a win loses iRating here)\. Strength of field \d+\. You're \d+(st|nd|rd|th) of \d+ by iRating\.$", ir);
        Assert.Matches(@"^You're at \d+x", inc);
        Assert.Matches(@"^\d+ iRating\.$", car);
        string fastest = AskRequests.Answer(new AskRequest(["fastest lap"], AskSubject.Race, [Piece.RaceFastestLap]), race, player, ("", 2.0));
        Assert.Matches(@"^Fastest lap( of the session)?, (P\d+[^,]*, )?(\d:)?\d\d\.\d\d\.$", fastest); // 01-01, his: asked, not called
    }

    /// <summary>A place he says (01-01, his: "P1 update or P3 update ... one request that hears a number"): "p# update" hears
    /// the number however Whisper writes it, and the request comes back with it as its place.</summary>
    [Theory]
    [InlineData("P3 update.", "3")]
    [InlineData("p 3 update", "3")]
    [InlineData("P three update", "3")]
    [InlineData("P12 update?", "12")]
    [InlineData("P twenty one update", "21")]
    [InlineData("okay, P1 update please", "1")]
    public void APlaceHeardInThePhrase(string said, string place)
    {
        AskRequest[] asks = [new(["p# update"], AskSubject.Place, [Piece.CarName, Piece.CarGap]), Starting("race update")];

        AskRequest? heard = AskRequests.Match(said, asks);

        Assert.Equal((AskSubject.Place, place), (heard?.About, heard?.Who));
    }

    [Theory]
    [InlineData("P update")]
    [InlineData("P 99 update")]
    [InlineData("race update")]
    public void NoPlaceNoPlaceRequest(string said) =>
        Assert.NotEqual(AskSubject.Place, AskRequests.Match(said, [new(["p# update"], AskSubject.Place, [Piece.CarName]), Starting("race update")])?.About);

    /// <summary>The Michigan race: "P1 update" names P1 and its gap; a place no car holds says so.</summary>
    [Fact]
    public void APlaceAnswersForItsCar()
    {
        var player = new Player(new PlayerConstants([]));
        Session? session = null;
        foreach (Frame frame in Recordings.Loader("michigan_incidents_unposted").Frames())
        {
            session = Handler.OnFrame(session, frame, player).Session;
        }
        Session race = session ?? throw new InvalidOperationException("no frames");
        AskRequest[] asks = [new(["p# update"], AskSubject.Place, [Piece.CarName, Piece.CarGap])];

        string first = AskRequests.Answer(AskRequests.Match("P1 update", asks)!, race, player, ("", 2.0));
        string none = AskRequests.Answer(AskRequests.Match("P63 update", asks)!, race, player, ("", 2.0));

        Assert.Matches(@"(^|, )P1\. [0-9.]+ (ahead|behind)\.$", first);
        Assert.Equal("No car in P63.", none);
    }

    /// <summary>The admin command (01-01, his: "throw caution"): heard, it fires the request's chat macro and says so; live
    /// only, never in an official race (he isn't the admin there, and the chat is everyone's).</summary>
    [Fact]
    public void ThrowCautionFiresItsChatMacro()
    {
        AskRequest caution = Starting("throw caution");
        List<int> fired = [];
        bool Send(int slot)
        {
            fired.Add(slot);
            return true;
        }
        Session official = SessionFlagTests.SessionWith(SessionFlags.None);
        official.Info = new SessionInfo(new WeekendInfo(1, 2, IsOfficial: true), [], [], DriverCarIdx: 0);

        Assert.Equal(caution, AskRequests.Match("okay, throw a caution", AskRequests.Starting)! with { Phrases = caution.Phrases });
        Assert.Equal("Caution thrown.", AdminCommands.Run(caution, null, Send));
        Assert.Equal("Not in an official race.", AdminCommands.Run(caution, official, Send));
        Assert.Equal("Not live, nothing sent.", AdminCommands.Run(caution, null, null));
        Assert.Equal("Caution not sent.", AdminCommands.Run(caution with { Who = "3" }, null, _ => false));
        Assert.Equal([15], fired);
    }

    /// <summary>A macro outside iRacing's 1 to 15 is put back to 15 when the requests are read.</summary>
    [Theory]
    [InlineData("0", "15")]
    [InlineData("16", "15")]
    [InlineData("7", "7")]
    public void TheMacroIsOneOfIRacings(string given, string kept) =>
        Assert.Equal(kept, AskRequests.Checked([Starting("throw caution") with { Who = given }])[0].Who);

    /// <summary>A car by its painted number, a driver's name or its model; a model several cars share names none.</summary>
    [Fact]
    public void ACarByNumberNameOrModel()
    {
        Session? session = null;
        foreach (Frame frame in Recordings.Loader("black_flag_from_pits").Frames())
        {
            session = Handler.OnFrame(session, frame, null).Session;
        }

        Session s = session ?? throw new InvalidOperationException("no frames");
        DriverEntry george = s.Info!.Drivers.Single(d => d.UserName == "George Sample");
        Assert.Equal(george.CarIdx, AskRequests.Named("1", s)?.Idx);
        Assert.Equal(george.CarIdx, AskRequests.Named("sample", s)?.Idx);
        Assert.Null(AskRequests.Named("nobody here", s));
        Assert.Null(AskRequests.Named("mclaren", s)); // two 720S here: which one isn't a guess
    }

    /// <summary>The checks as he types (his, 12-28): the same phrase is refused; one inside another, or a couple of letters
    /// off one, is said; a driver, number or make in the session is said too.</summary>
    [Fact]
    public void APhraseIsCheckedAgainstTheRest()
    {
        IReadOnlyList<AskRequest> asks = AskRequests.Starting;
        DriverEntry[] drivers = [new(3, "George Sample", UserId: 1, CarName: "McLaren 720S GT3 EVO", CarNumber: "27")];
        Assert.True(AskChecks.Refuses(AskChecks.Of("Fuel update", 0, asks, drivers)));
        Assert.Contains(AskChecks.Of("gap", 0, asks, drivers), c => c.Kind == AskCheckKind.Inside && c.Text.Contains("gap behind", StringComparison.Ordinal));
        Assert.Contains(AskChecks.Of("lap ahead", 0, asks, drivers), c => c.Kind == AskCheckKind.SoundsLike && c.Text.Contains("gap ahead", StringComparison.Ordinal));
        Assert.Contains(AskChecks.Of("mclaren gap", 0, asks, drivers), c => c.Kind == AskCheckKind.SoundsLike);
        Assert.Contains(AskChecks.Of("car 27", 0, asks, drivers), c => c.Kind == AskCheckKind.SoundsLike);
        Assert.Empty(AskChecks.Of("tyre wear", 0, asks, drivers));
        Assert.Empty(AskChecks.Of("", 0, asks, drivers));
    }

    /// <summary>The starting requests pass their own checks: no phrase refused or close to another's.</summary>
    [Fact]
    public void TheStartingRequestsDontClash()
    {
        IReadOnlyList<AskRequest> asks = AskRequests.Starting;
        for (int i = 0; i < asks.Count; i++)
        {
            AskRequest[] others = [.. asks.Where((_, j) => j != i)];
            Assert.All(asks[i].Phrases, p => Assert.Empty(AskChecks.Of(p, -1, others, [])));
        }
    }

    /// <summary>Rule 5: what the page or a hand-edited file sends is cleaned: phrases made normal and unique, pieces kept to
    /// the subject's own, a car's name only on a named-car request; none at all is the starting ones.</summary>
    [Fact]
    public void SavedRequestsAreCleaned()
    {
        AskRequest messy = new([" Gap  Behind? ", "gap behind", ""], AskSubject.CarBehind, [Piece.CarGap, Piece.YourFuel, Piece.CarGap], "Kirk");
        AskRequest clean = Assert.Single(AskRequests.Checked([messy, null]));
        Assert.Equal(["gap behind"], clean.Phrases);
        Assert.Equal([Piece.CarGap], clean.Pieces);
        Assert.Equal("", clean.Who);
        Assert.Equal(AskRequests.Starting.Count, AskRequests.Checked(null).Length);
    }

    /// <summary>His words for a car's last stop (12-28): "pit x laps before/after you, probably took tires", in his laps; before
    /// his own stop, how long ago. The kind is a guess from how long it stood, so "probably".</summary>
    [Theory]
    [InlineData(8, StopKind.FourTyres, 8, 20, "pit the same lap as you, probably took tires")]
    [InlineData(5, StopKind.FuelOnly, 8, 20, "pit 3 laps before you, probably fuel only")]
    [InlineData(7, StopKind.StopsAgain, 8, 20, "pit 1 lap before you, probably stops again")]
    [InlineData(9, StopKind.Unknown, 8, 20, "pit 1 lap after you")]
    [InlineData(12, StopKind.Unknown, 8, 20, "pit 4 laps after you")]
    [InlineData(8, StopKind.FourTyres, -1, 12, "pit 4 laps ago, probably took tires")]
    [InlineData(12, StopKind.Unknown, -1, 12, "pit this lap")]
    public void ACarsLastStopAgainstHis(int hisLapsThen, object kind, int hisStop, int hisLapsNow, string said) =>
        Assert.Equal(said, CarSaid.Stop(new CarLastStop(hisLapsThen, hisLapsThen, (StopKind)kind), hisStop < 0 ? null : new CarLastStop(hisStop, hisStop, StopKind.Unknown), hisLapsNow));

    [Theory]
    [InlineData(9, 10, "1 lap since its stop")]
    [InlineData(8, 10, "2 laps since its stop")]
    [InlineData(10, 10, null)] // "pit this lap" says it
    public void LapsSinceItsStop(int laps, int now, string? said) =>
        Assert.Equal(said, CarSaid.LapsSince(new CarLastStop(laps, laps, StopKind.Unknown), now));
}
