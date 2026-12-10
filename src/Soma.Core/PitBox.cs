namespace Soma;

/// <summary>Counts him into his pit box (Chris, 12-09: "time to pit box while in pit lane from pit
/// limiter speed and distance to pit box"; "start at 5, then 3, 2, 1"). Time = distance to his stall
/// (YAML DriverPitTrkPct) at the pit speed limit. Marks are passed on distance, so the count keeps
/// its spacing when he's slower than the limit. At Bugatti (12-09) his stall was where he stopped to
/// 6 cm, and he started braking about 1 s out, at "1".</summary>
internal sealed class PitBoxWatch
{
    /// <summary>Marks in seconds to the box (Chris, 12-09).</summary>
    public static readonly IReadOnlyList<int> DefaultMarksS = [5, 3, 2, 1];

    /// <summary>The box more than this far ahead is behind him (just left it, or drove past).</summary>
    private const double MaxAheadLaps = 0.5;

    private const double KphToMps = 1 / 3.6;

    /// <summary>Seconds to the box at which a count is said; set from the page.</summary>
    public IReadOnlyList<int> MarksS { get; set; } = DefaultMarksS;

    /// <summary>Time to the box last frame; null when not heading to it.</summary>
    private double? _timeS;

    /// <summary>The lowest mark said this approach: stopping short at a mark says it once.</summary>
    private int _lowestSaid = int.MaxValue;

    public PitBoxFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (TimeToBox(session) is not { } timeS)
        {
            _timeS = null;
            _lowestSaid = int.MaxValue;
            return null;
        }
        double? before = _timeS;
        _timeS = timeS;
        // The first frame on pit road only arms: a mark already passed is not said late.
        int? mark = before is { } b ? MarksS.Where(m => b > m && timeS <= m).Select(m => (int?)m).Min() : null;
        if (mark is not { } passed || passed >= _lowestSaid)
        {
            return null;
        }
        bool first = _lowestSaid == int.MaxValue;
        _lowestSaid = passed;
        return new PitBoxFact(passed, first);
    }

    /// <summary>Seconds to his stall at the pit speed limit; null when he's not on pit road heading
    /// to it, or the YAML lacks the stall, the limit or the track length.</summary>
    public static double? TimeToBox(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.PlayerOnPitRoad || session.InPitStall || session.PlayerCar is not { LapDist: >= 0 } me
            || session.Info is not { PitStallPct: >= 0 } info || info.Weekend.PitSpeedLimitKph <= 0 || session.TrackLengthM <= 0)
        {
            return null;
        }
        // The stall can be past the line from where he enters (Bugatti: in at 0.967, stall 0.069).
        double aheadLaps = ((info.PitStallPct - me.LapDist) % 1 + 1) % 1;
        return aheadLaps > MaxAheadLaps ? null : aheadLaps * session.TrackLengthM / (info.Weekend.PitSpeedLimitKph * KphToMps);
    }
}

/// <summary>What the stop is for, said as he enters pit road (Chris, 12-09, as DRE did): every visit,
/// a drive-through too ("No service ticked"). Only coming in from the track: getting in the car at
/// the stall or at pit exit says nothing.</summary>
internal sealed class PitServiceWatch
{
    private bool _onPitRoad;

    /// <summary>Driving on track since he last got in the car or left the stall.</summary>
    private bool _fromTrack;

    public PitServiceFact? Update(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        bool entered = session.PlayerOnPitRoad && !_onPitRoad && _fromTrack && !session.InPitStall;
        _onPitRoad = session.PlayerOnPitRoad;
        TrackSurface? surface = session.PlayerCar?.TrackSurface;
        if (!session.PlayerInCar || session.InPitStall || surface is null or TrackSurface.NotInWorld)
        {
            _fromTrack = false;
        }
        else if (surface is TrackSurface.OnTrack or TrackSurface.OffTrack && !session.PlayerOnPitRoad)
        {
            _fromTrack = true;
        }
        if (entered)
        {
            _fromTrack = false;
        }
        return entered ? new PitServiceFact(session.PitService, session.PitFuelL) : null;
    }
}
