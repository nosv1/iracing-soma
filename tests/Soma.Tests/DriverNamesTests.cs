namespace Soma.Tests;

/// <summary>Drivers by name (his rule, 12-24). Made-up names only: this repo is public.</summary>
public class DriverNamesTests
{
    [Theory]
    [InlineData("John Smith", "Smith")]
    [InlineData("John Smith7", "Smith")]
    [InlineData("John Ryan I", "Ryan")]
    [InlineData("John Smith Jr.", "Smith")]
    [InlineData("John Q. Smith III", "Smith")]
    [InlineData("J. Smith", "Smith")]
    [InlineData("Juan de la Cruz2", "de la Cruz")]
    [InlineData("Søren Müller-Łoś", "Muller-Los")]
    [InlineData("Kieran O'Neil", "O'Neil")]
    [InlineData("Smith", "Smith")]
    [InlineData("J", "J")]
    [InlineData("", "")]
    public void TheNameWithoutTheFirstName(string userName, string said) => Assert.Equal(said, DriverNames.Short(userName));

    /// <summary>Cars 1 to 5 at P1 to P5 in one class, him P6; car 5 is another class's.</summary>
    private static Session Field(bool mixed = true, int subSession = 1)
    {
        DriverEntry Entry(int idx, string name, int car, string carName, int cls = 1) =>
            new(idx, name, UserId: 100 + idx, CarClassId: cls, CarId: car, CarName: carName, CarClassName: cls == 1 ? "GT3" : "GTP");
        Session session = SessionFlagTests.SessionWith(SessionFlags.None, type: SessionType.Race);
        session.SubSessionId = subSession;
        session.Info = new SessionInfo(new WeekendInfo(0, 0), [],
        [
            Entry(1, "Adam Smith", 10, "McLaren 720S GT3 EVO"), Entry(2, "Ben Jones3", mixed ? 11 : 10, mixed ? "Aston Martin Vantage GT3 EVO" : "McLaren 720S GT3 EVO"),
            Entry(3, "Carl Lee", 10, "McLaren 720S GT3 EVO"), Entry(4, "Dan Lee", 10, "McLaren 720S GT3 EVO"),
            Entry(5, "Ed Stone", 20, "Porsche 963 GTP", cls: 2), Entry(6, "Fred Own", 10, "McLaren 720S GT3 EVO"),
        ], 0);
        for (int position = 1; position <= 4; position++)
        {
            session.Positions[position] = position;
        }
        return session;
    }

    [Fact]
    public void TheCarAndPlaceOnlyTheFirstTime()
    {
        var names = new DriverNames();
        Session session = Field();
        EventFact gap = DriverNames.About(new GapFact(2, 2, CarIdx: 2), session);
        Assert.Equal("Gap to P2 Jones in the Aston Martin ahead is 2.0 seconds", names.Name(gap, session, said: false).ToSpeech());
        Assert.Equal("Gap to P2 Jones in the Aston Martin ahead is 2.0 seconds", names.Name(gap, session, said: true).ToSpeech());
        Assert.Equal("Gap to Jones ahead is 2.0 seconds", names.Name(gap, session, said: true).ToSpeech());
        Assert.Equal("Gap to P2 Jones in the Aston Martin ahead is 2.0 seconds", names.Name(gap, Field(subSession: 2), said: true).ToSpeech());
    }

    /// <summary>The place again when it isn't the one he last heard (his, 12-24: "there's no reference").</summary>
    [Fact]
    public void TheNewPlaceWhenItHasChanged()
    {
        var names = new DriverNames();
        Session session = Field(mixed: false);
        string Gap() => names.Name(new GapFact(1, 2, CarIdx: 1) { CarAbout = 1 }, session, said: true).ToSpeech();
        Assert.Equal("Gap to P1 Smith ahead is 2.0 seconds", Gap());
        Assert.Equal("Gap to Smith ahead is 2.0 seconds", Gap());
        (session.Positions[1], session.Positions[3]) = (3, 1);
        Assert.Equal("Gap to P3 Smith ahead is 2.0 seconds", Gap());
        Assert.Equal("Gap to Smith ahead is 2.0 seconds", Gap());
    }

    /// <summary>Cut off by the spotter: he may not have heard it, so the place and car come again.</summary>
    [Fact]
    public void ACallCutOffSaysThePlaceAgain()
    {
        var names = new DriverNames();
        Session session = Field();
        EventFact gap = DriverNames.About(new GapFact(2, 2, CarIdx: 2), session);
        string first = names.Name(gap, session, said: true).ToSpeech();
        names.Forget(gap);
        Assert.Equal(first, names.Name(gap, session, said: true).ToSpeech());
    }

    /// <summary>A car with no place in his class (another class's, or before there are any) is the name alone.</summary>
    [Fact]
    public void WithoutAPlaceItIsTheName() =>
        Assert.Equal("Stone lapping you, 3 seconds back", Said(new BlueFact(1, 3, First: true, CarIdx: 5), Field()));

    [Fact]
    public void AOneCarClassHasNoCars() =>
        Assert.Equal("P1 Smith lapping you, 3 seconds back", Said(new BlueFact(1, 3, First: true, CarIdx: 1), Field(mixed: false)));

    [Fact]
    public void TwoWithOneNameAreSaidInFull() =>
        Assert.Equal("You're pulling away from P3 Carl Lee", Said(new PullingAwayFact(3, 3), Field(mixed: false)));

    [Fact]
    public void ACaughtCallNamesTheCarOnce() =>
        Assert.Equal("Faster than P1 Smith in the McLaren by 0.4 seconds\nGap to Smith ahead is 1.5 seconds",
            Said(new CaughtFact(1, 0.4, new GapFact(1, 1.5, 1)), Field()));

    [Fact]
    public void ACallByPositionKeepsTheCarItWasMadeAbout()
    {
        Session session = Field(mixed: false);
        EventFact made = DriverNames.About(new SlowestAheadFact(1, 0.3), session);
        (session.Positions[1], session.Positions[2]) = (2, 1); // they swap before it's said
        Assert.Equal("Slowest ahead is P2 Smith, 0.3 quicker", new DriverNames().Name(DriverNames.About(made, session), session, said: true).ToSpeech());
    }

    [Fact]
    public void WhoIsAroundHimByName()
    {
        Session session = Field(mixed: false);
        var around = new AroundFact(6, new Neighbour("P2", 4, LapsUp: 1, CarIdx: 2), new Neighbour("a lapped car", 2, LapsUp: -1, CarIdx: 3), 10);
        Assert.Equal("You're P6, P2 Jones, a lap up, 4 seconds ahead, a lapped car 2 seconds behind", Said(around, session));
    }

    [Fact]
    public void GroupsStayByPosition()
    {
        Session session = Field(mixed: false);
        Assert.Equal("Gap to the P1 to P2 group ahead is 2.0 seconds, you're 0.3 a lap quicker than P2 Jones", Said(new PassFact(2, 1, 2, 0.3), session));
        Assert.Equal("Blue flag ahead of P1 Smith and P2 Jones, 3 seconds", Said(new LappedAheadFact(1, 3, [1, 2]), session));
        Assert.Equal("Blue flag ahead of P1 to P3, 3 seconds", Said(new LappedAheadFact(1, 3, [1, 2, 3]), session));
    }

    /// <summary>Langley 12-25 (`20261225-151753`, 15:27:38): "P1 to P5 group ahead", then "Slowest ahead is Christensen": the group was
    /// about him without his name, so his place wasn't told.</summary>
    [Fact]
    public void AGroupWithoutTheNameLeavesThePlaceToTell()
    {
        var names = new DriverNames();
        Session session = Field(mixed: false);
        string Say(EventFact fact) => names.Name(DriverNames.About(fact, session), session, said: true).ToSpeech();
        Assert.Equal("P1 to P2 group ahead", Say(new PassFact(2, 1, null, null)));
        Assert.Equal("Slowest ahead is P2 Jones, 0.1 quicker", Say(new SlowestAheadFact(2, 0.1)));
        Assert.Equal("Slowest ahead is Jones, 0.1 quicker", Say(new SlowestAheadFact(2, 0.1)));
    }

    /// <summary>His own place with a call about a car near him, only when it's news (his, 12-25: "I have no idea what position I'm in"):
    /// the first time, after it changes, and again when the line was cut off.</summary>
    [Fact]
    public void HisOwnPlaceWhenItsNews()
    {
        var names = new DriverNames();
        Session session = Field(mixed: false);
        (session.PlayerCarIdx, session.Positions[5]) = (6, 6);
        EventFact Say(EventFact fact) => names.Name(DriverNames.About(fact, session), session, said: true);
        Assert.Equal("You're P5\nSlowest ahead is P2 Jones, 0.1 quicker", Say(new SlowestAheadFact(2, 0.1)).ToSpeech());
        EventFact gap = Say(new GapFact(4, 2, CarIdx: 1));
        Assert.DoesNotContain("You're", gap.ToSpeech(), StringComparison.Ordinal);
        names.Forget(gap);
        Assert.StartsWith("You're P5\n", Say(new BehindFact(3, 0.4, 1.8, 3)).ToSpeech(), StringComparison.Ordinal);
        (session.Positions[4], session.Positions[5]) = (6, 4);
        Assert.StartsWith("You're P4\n", Say(new PassFact(3, 3, null, 0.3)).ToSpeech(), StringComparison.Ordinal);
    }

    /// <summary>With a car alongside (his OK, 12-25, Michigan: "You're P11. Catching P3 Miller in 3 laps"): the place every time, no car, and
    /// the whole call after it still has both, as if he'd heard neither.</summary>
    [Fact]
    public void InTrafficTheCallIsShort()
    {
        var names = new DriverNames();
        Session session = Field();
        (session.PlayerCarIdx, session.Positions[5]) = (6, 6);
        string Say(EventFact fact) => names.Name(DriverNames.About(fact, session), session, said: true).ToSpeech();
        var caught = new CaughtFact(2, 0.1, new GapFact(2, 0.8, CarIdx: 2), new CatchProjection(3, 0));
        Assert.Equal("You're P5\nCatching P2 Jones in 3 laps", Say(caught with { Brief = true }));
        Assert.Equal("Catching P2 Jones next lap", Say(caught with { Brief = true, Projection = new CatchProjection(1, 0) }));
        Assert.Equal("P2 Jones ahead, 0.8 seconds", Say(new GapFact(2, 0.8, CarIdx: 2) { Brief = true }));
        Assert.Equal("P2 Jones ahead, 0.2 quicker", Say(new SlowestAheadFact(2, 0.2) { Brief = true }));
        Assert.Equal("Even with P2 Jones", Say(new SlowestAheadFact(2, 0.01) { Brief = true }));
        Assert.Equal("P3 Lee catching you in 6 laps".Replace("Lee", "Carl Lee", StringComparison.Ordinal),
            Say(new BehindFact(3, 0.9, 2, 3, new CatchProjection(6, 0)) { Brief = true }));
        Assert.Equal("Faster than P2 Jones in the Aston Martin by 0.1 seconds\nGap to Jones ahead is 0.8 seconds\nYou'll catch them in 3 laps", Say(caught));
    }

    [Fact]
    public void WithoutANameItIsThePosition() =>
        Assert.Equal("P9 went off, now 3.0 ahead", Said(new WentOffFact(9, 40, 0, 3, false), Field()));

    private static string Said(EventFact fact, Session session) =>
        new DriverNames().Name(DriverNames.About(fact, session), session, said: true).ToSpeech();
}
