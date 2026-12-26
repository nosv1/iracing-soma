namespace Soma.App;

/// <summary>What Soma knows from earlier races as a session starts, by track and car: his burn, his typical lap, what a stop costs, and
/// where the pit lane is. Together, so a replay can't be given one and miss the others (12-25: it had none).</summary>
internal sealed record RacePriors(Func<int, int, bool, double?> GreenBurn, Func<int, int, bool, double?> TypicalLap,
    Func<int, int, StopPrior?> StopCost, Func<int, PitPrior> PitPositions)
{
    public static RacePriors From(string raceDbPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(raceDbPath);
        return new RacePriors(
            (track, car, wet) => new BriefingSource(raceDbPath).LitresPerLap(track, car, wet),
            (track, car, wet) => new BriefingSource(raceDbPath).TypicalLapS(track, car, wet),
            (track, car) => new BriefingSource(raceDbPath).Stop(track, car),
            track => new BriefingSource(raceDbPath).PitPositions(track));
    }
}
