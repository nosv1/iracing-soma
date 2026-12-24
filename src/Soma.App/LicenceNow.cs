namespace Soma.App;

/// <summary>His licence in this session and what the incident allowance races at with it, for the safety rating setting's note
/// (his, 12-24: "make sure that it's aware of my current license ... put those notes in the tooltip so that I know").</summary>
/// <param name="Text">As iRacing has it, for this car's category: "A 2.85".</param>
/// <param name="Wanted">The safety rating he wants, the setting.</param>
/// <param name="Climbing">He's below it.</param>
/// <param name="Cpi">Corners per incident the allowance goes by now.</param>
/// <param name="Holds">Corners per incident that hold the wanted rating once he's there.</param>
/// <param name="LapsPerIncident">Laps here for one incident at <paramref name="Cpi"/>; null without the track's turns.</param>
internal sealed record LicenceNow(string Text, double Wanted, bool Climbing, double Cpi, double Holds, double? LapsPerIncident)
{
    /// <summary>Null outside an official session (iRacing gives "R 0.01" in many hosted ones, and only official races have the
    /// allowance) or when the licence can't be read.</summary>
    public static LicenceNow? From(SessionInfo? info, double wantedSr)
    {
        if (info is not { Weekend.IsOfficial: true, Me.LicString: { } lic } || SafetyRating.Rating(lic) is not { } has
            || SafetyRating.CpiToward(lic, wantedSr) is not { } cpi || SafetyRating.RequiredCpi(lic, wantedSr) is not { } holds)
        {
            return null;
        }
        int turns = info.Weekend.Turns;
        return new LicenceNow(lic.Trim(), wantedSr, has < wantedSr, cpi, holds, turns > 0 ? cpi / turns : null);
    }
}
