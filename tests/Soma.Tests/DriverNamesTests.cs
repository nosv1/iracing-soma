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
    public void TheCarOnlyTheFirstTime()
    {
        var names = new DriverNames();
        Session session = Field();
        EventFact gap = DriverNames.About(new GapFact(2, 2, CarIdx: 2), session);
        Assert.Equal("Gap to Jones in the Aston Martin ahead is 2.0 seconds", names.Name(gap, session, said: false).ToSpeech());
        Assert.Equal("Gap to Jones in the Aston Martin ahead is 2.0 seconds", names.Name(gap, session, said: true).ToSpeech());
        Assert.Equal("Gap to Jones ahead is 2.0 seconds", names.Name(gap, session, said: true).ToSpeech());
        Assert.Equal("Gap to Jones in the Aston Martin ahead is 2.0 seconds", names.Name(gap, Field(subSession: 2), said: true).ToSpeech());
    }

    [Fact]
    public void AOneCarClassHasNoCars() =>
        Assert.Equal("Smith lapping you, 3 seconds back", Said(new BlueFact(1, 3, First: true, CarIdx: 1), Field(mixed: false)));

    [Fact]
    public void TwoWithOneNameAreSaidInFull() =>
        Assert.Equal("You're pulling away from Carl Lee", Said(new PullingAwayFact(3, 3), Field(mixed: false)));

    [Fact]
    public void ACaughtCallNamesTheCarOnce() =>
        Assert.Equal("Faster than Smith in the McLaren by 0.4 seconds\nGap to Smith ahead is 1.5 seconds",
            Said(new CaughtFact(1, 0.4, new GapFact(1, 1.5, 1)), Field()));

    [Fact]
    public void ACallByPositionKeepsTheCarItWasMadeAbout()
    {
        Session session = Field(mixed: false);
        EventFact made = DriverNames.About(new SlowestAheadFact(1, 0.3), session);
        (session.Positions[1], session.Positions[2]) = (2, 1); // they swap before it's said
        Assert.Equal("Slowest ahead is Smith, 0.3 quicker", new DriverNames().Name(DriverNames.About(made, session), session, said: true).ToSpeech());
    }

    [Fact]
    public void WhoIsAroundHimByName()
    {
        Session session = Field(mixed: false);
        var around = new AroundFact(6, new Neighbour("P2", 4, LapsUp: 1, CarIdx: 2), new Neighbour("a lapped car", 2, LapsUp: -1, CarIdx: 3), 10);
        Assert.Equal("You're P6, Jones, a lap up, 4 seconds ahead, a lapped car 2 seconds behind", Said(around, session));
    }

    [Fact]
    public void GroupsStayByPosition()
    {
        Session session = Field(mixed: false);
        Assert.Equal("Gap to the P1 to P2 group ahead is 2.0 seconds, you're 0.3 a lap quicker than Jones", Said(new PassFact(2, 1, 2, 0.3), session));
        Assert.Equal("Blue flag ahead of Smith and Jones, 3 seconds", Said(new LappedAheadFact(1, 3, [1, 2]), session));
        Assert.Equal("Blue flag ahead of P1 to P3, 3 seconds", Said(new LappedAheadFact(1, 3, [1, 2, 3]), session));
    }

    [Fact]
    public void WithoutANameItIsThePosition() =>
        Assert.Equal("P9 went off, now 3.0 ahead", Said(new WentOffFact(9, 40, 0, 3, false), Field()));

    private static string Said(EventFact fact, Session session) =>
        new DriverNames().Name(DriverNames.About(fact, session), session, said: true).ToSpeech();
}
