namespace Soma;

/// <summary>
/// The corners per incident (CPI) that hold a safety rating, by licence class (his chart, 12-18: "iRacing: Required CPI
/// For License Level", a community estimate; iRacing doesn't publish the formula). Within each whole step of SR the need
/// climbs in a straight line, and drops back at the next whole number. The classes are one sequence a step apart: a D at
/// 2.0 needs what a Rookie needs at 3.0. Values read off the chart to its grid.
/// </summary>
internal static class SafetyRating
{
    /// <summary>CPI at each whole SR from 1 to 5 (the start of each step) and just under the next one (its end), on the
    /// Rookie's scale. Class k starts k places along: <c>Start[k + sr - 1]</c>, <c>End[k + sr - 1]</c>.</summary>
    private static readonly double[] Start = [5, 8, 11, 16, 23, 33, 48, 71, 103];

    private static readonly double[] End = [10, 14, 20, 30, 44, 64, 93, 136, 198];

    /// <summary>Licence letters in iRacing's LicString, lowest first; the index is the class's place on the scale.</summary>
    private const string Classes = "RDCBAP";

    /// <summary>The CPI that holds his rating, from iRacing's LicString ("A 3.45"); null when it can't be read.</summary>
    public static double? RequiredCpi(string licString)
    {
        return Rating(licString) is { } sr ? RequiredCpi(licString, sr) : null;
    }

    /// <summary>His rating from iRacing's LicString ("A 3.45" is 3.45); null when it can't be read.</summary>
    public static double? Rating(string licString)
    {
        ArgumentNullException.ThrowIfNull(licString);
        string[] parts = licString.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || parts[0].Length != 1)
        {
            return null;
        }
        bool hasSr = double.TryParse(
            parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sr);
        return hasSr && double.IsFinite(sr) ? sr : null;
    }

    /// <summary>A driver's licence as the page shows it ("A 2.85"); null when there's none to show: AI and guests have
    /// "R 0.00", and some hosted sessions "R 0.01" for him (12-15, the Glen AI race).</summary>
    public static string? Shown(string licString) =>
        Rating(licString) is > NoLicence && Classes.Contains(licString.Trim()[0], StringComparison.Ordinal) ? licString.Trim() : null;

    /// <summary>The highest rating iRacing gives a driver without a licence there.</summary>
    private const double NoLicence = 0.01;

    /// <summary>The CPI that holds <paramref name="sr"/> in his licence class from iRacing's LicString ("B 1.47"): the
    /// rate that pulls his rating toward the one he wants (his, 12-23: "the call needs to be based on desired safety
    /// rating"); null when the class can't be read.</summary>
    public static double? RequiredCpi(string licString, double sr)
    {
        ArgumentNullException.ThrowIfNull(licString);
        string trimmed = licString.Trim();
        int cls = trimmed.Length > 0 ? Classes.IndexOf(trimmed[0], StringComparison.Ordinal) : -1;
        return cls >= 0 && double.IsFinite(sr) ? RequiredCpi(cls, sr) : null;
    }

    /// <summary>The CPI to race at with a rating he wants (his, 12-24, after an A 2.85 kept to the 4x that holds 3.00 and still
    /// went down). At or above it, what holds it: an A 3.00 takes 48. Below it, what gets him there: "the goal safety rating is a
    /// 3, but the goal corners per incident is about 65", as the need climbs to 64 just under 3.00 and only then drops. Null when
    /// the licence can't be read.</summary>
    public static double? CpiToward(string licString, double wantedSr)
    {
        if (RequiredCpi(licString, wantedSr) is not { } holds)
        {
            return null;
        }
        double wholeBelow = Math.Floor(wantedSr); // the last whole number to cross on the way up
        bool crosses = Rating(licString) is { } has && has < wholeBelow && wholeBelow > 1;
        return crosses && RequiredCpi(licString, wholeBelow - JustUnder) is { } climbs ? Math.Max(holds, climbs) : holds;
    }

    /// <summary>A rating's smallest step: 2.99 is just under 3.00.</summary>
    private const double JustUnder = 0.01;

    /// <summary>CPI for class <paramref name="cls"/> (0 Rookie to 5 Pro) at <paramref name="sr"/>, clamped to 1.00-4.99.</summary>
    public static double RequiredCpi(int cls, double sr)
    {
        if (cls < 0 || cls >= Classes.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(cls), cls, "a licence class, 0 to 5");
        }
        double clamped = Math.Clamp(sr, 1.0, 4.99);
        int step = (int)Math.Floor(clamped);
        int at = cls + step - 1;
        return Start[at] + ((clamped - step) * (End[at] - Start[at]));
    }
}
