namespace Soma;

internal sealed record FrameResult(Session Session, Player? Player, IReadOnlyList<EventFact> EventFacts);

/// <summary>Frame in, facts out. The same path runs live and on recordings.</summary>
internal static class Handler
{
    public static FrameResult OnFrame(Session? oldSession, Frame frame, Player? player)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (oldSession is not null && frame.SessionTick == oldSession.SessionTick)
        {
            // Live, the loop can see the same tick twice: nothing new happened.
            return new FrameResult(oldSession, player, []);
        }
        if (oldSession is not null && oldSession.SwitchPending(frame))
        {
            return new FrameResult(oldSession, player, []); // not yet held: may be a glitch
        }
        Session session = HandleFrame(oldSession, player, frame);
        var facts = new List<EventFact>();
        facts.AddRange(HandleSessionEvents(session));
        if (player is not null)
        {
            // "Debris" once per section (01-01, his): the flag blinks while he passes the debris, each lap it's there.
            int debris = facts.FindIndex(f => f is FlagsChangedFact { NewFlag: SessionFlags.Debris });
            if (!player.Debris.Update(session, cameOn: debris >= 0) && debris >= 0)
            {
                facts.RemoveAt(debris);
            }
        }
        if (player?.ClassStart.NewGreen == true)
        {
            facts.Add(new FlagsChangedFact(SessionFlags.Green)); // his class went (split start, 12-13)
        }
        if (player?.NewGridAlarm is { } alarm)
        {
            facts.RemoveAll(f => f is TimeLeftFact { Gridding: true }); // the alarm instead of the spoken countdown
            facts.Add(alarm);
        }
        else if (player?.NewGridMark is { } mark)
        {
            facts.Add(mark);
        }
        if (player is not null)
        {
            if (!session.Flags.HasFlag(SessionFlags.Checkered)) // race over: nothing left to count down
            {
                facts.AddRange(player.Events
                    .Select(reached => MilestoneFact.From(reached.Milestone, session.DurationType, reached.TimeRemaining, session.LapsRemaining))
                    .OfType<MilestoneFact>());
            }
            if (player.LastLapGreen) // a lap with a caution in it says nothing about pace (12-09)
            {
                facts.AddRange(HandlePlayerEvents(session, player.Pace, player.Offs)
                    .Select(f => f is LappedFact lapped ? lapped with { Box = player.BoxAhead.Now(session, player.Fuel) } : f));
            }
            if (player.NewIncidents is { } incidents)
            {
                facts.Add(incidents);
            }
            if (player.NewIncidentAllowance is { } allowance)
            {
                facts.Add(allowance);
            }
            if (player.Incidents.Back is { } back)
            {
                facts.Add(back);
            }
            if (player.NewColdTyres is { } cold)
            {
                facts.Add(cold);
            }
            if (player.NewTyres is { } tyres)
            {
                facts.Insert(0, tyres); // first: it outranks everything (Chris, 12-09)
            }
            if (player.NewRain is { } rain)
            {
                facts.Add(rain);
            }
            if (player.NewQualifying is { } qualifying)
            {
                facts.Add(qualifying);
            }
            if (player.NewBlue is { } blue)
            {
                facts.Add(blue);
            }
            if (player.NewApproach is { } approach)
            {
                facts.Add(approach);
            }
            if (player.NewBoxAhead is { } boxAhead)
            {
                facts.Add(boxAhead);
            }
            if (player.NewBoxReminder is { } boxBox)
            {
                facts.Add(boxBox);
            }
            if (player.NewLappedAhead is { } lappedAhead)
            {
                facts.Add(lappedAhead);
            }
            if (player.NewHotLap is { } hotLap)
            {
                facts.Add(hotLap);
            }
            if (player.NewRejoin is { } rejoin)
            {
                facts.Add(rejoin);
            }
            if (player.NewPitExit is { } pitExit)
            {
                facts.Add(pitExit);
            }
            if (player.NewPitOut is { } pitOut)
            {
                facts.Add(pitOut);
            }
            if (player.NewAround is { } around)
            {
                facts.Add(around);
            }
            if (player.NewCarPits is { } carPits)
            {
                facts.Add(carPits);
            }
            if (player.NewCarPenalty is { } carPenalty)
            {
                facts.Add(carPenalty);
            }
            if (player.NewBestLap is { } bestLap)
            {
                facts.Add(bestLap);
            }
            if (player.NewStrategy is { } strategy)
            {
                facts.Add(strategy);
            }
            if (player.NewLeave is { } leave)
            {
                facts.Add(leave);
            }
            if (player.NewQualiExit is { } qualiExit)
            {
                facts.Add(qualiExit);
            }
            if (player.NewRacePlan is { } racePlan)
            {
                facts.Add(racePlan);
            }
            if (player.NewFuel is { } fuel)
            {
                facts.Add(fuel);
            }
            if (player.NewFuelWindow is { } window)
            {
                facts.Add(window);
            }
            if (player.NewPenalty is { } penalty)
            {
                facts.Add(penalty);
            }
            if (player.NewPitService is { } service)
            {
                facts.Add(service);
            }
            if (player.NewPitBox is { } box)
            {
                facts.Add(box);
            }
            if (player.NewPit is { } pit)
            {
                facts.Add(pit);
            }
            if (player.NewPass is { } pass)
            {
                facts.Add(pass);
            }
            if (player.NewWentOff is { } off)
            {
                facts.Add(off);
            }
        }
        return new FrameResult(session, player, facts);
    }

    public static Session HandleFrame(Session? oldSession, Player? player, Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        Session newSession = Session.FromFrame(frame);
        Session session = oldSession ?? newSession;
        session.HandleFrame(newSession);
        player?.HandleFrame(session);
        return session;
    }

    /// <summary>Qualifying (Chris, 12-08): only yellows, in case other cars are out, and his own
    /// black and meatball; green, white and checkered are noise there. Every other session says
    /// every flag but white (his, 12-13: "Last lap" says it, every race that had one said both) and blue (his, 12-28: "we're
    /// already tracking blue flags", the lapping count says who and how far).</summary>
    public static bool IsSpokenIn(SessionType type, SessionFlags flag) =>
        flag is not (SessionFlags.White or SessionFlags.Blue)
        && (type is not (SessionType.LoneQualify or SessionType.OpenQualify)
            || flag is SessionFlags.Yellow or SessionFlags.YellowWaving or SessionFlags.Black or SessionFlags.Meatball);

    /// <summary>New flags, one phrase each; a yellow names its cause when one fits; the last
    /// yellow going off is said too (Chris, 12-09).</summary>
    private static List<EventFact> FlagFacts(Session session, FlagsChanged flags)
    {
        YellowCause? cause = (flags.CurFlags & ~flags.OldFlags & Yellows.Mask) != 0 ? Yellows.Find(session) : null;
        List<EventFact> facts = [.. flags.NewFlags
            .Where(flag => IsSpokenIn(session.SessionType, flag)
                && !(flag == SessionFlags.Green && !session.ClassStarted) // his class's green comes later (12-13)
                && !(flag == SessionFlags.Black && session.IsRace)) // PenaltyWatch says it, with what's known (12-24)
            .Select(flag => new FlagsChangedFact(flag, (flag & Yellows.Mask) != 0 ? cause : null))
            .DistinctBy(fact => fact.ToSpeech())]; // both yellows on one frame: one "Yellow"
        if ((flags.OldFlags & Yellows.Mask) != 0 && (flags.CurFlags & Yellows.Mask) == 0)
        {
            facts.Add(new YellowClearedFact());
        }
        return facts;
    }

    public static List<EventFact> HandleSessionEvents(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var facts = new List<EventFact>();
        foreach (SessionEvent sessionEvent in session.Events)
        {
            switch (sessionEvent)
            {
                case FlagsChanged flags:
                    facts.AddRange(FlagFacts(session, flags));
                    break;
                case SessionChanged:
                    facts.Add(new SessionChangedFact());
                    break;
                case PaceCarMoved pace:
                    facts.Add(new PaceCarFact(pace.Rolling, pace.Rolling ? PaceCarAwayS(session) : null));
                    break;
                case GriddingOpened:
                    facts.Add(new GridUpFact());
                    break;
                case GriddingClosed:
                    facts.Add(new GriddingClosedFact());
                    break;
                case TimeLeftPassed left:
                    facts.Add(new TimeLeftFact(left.Seconds, left.Type, left.Gridding));
                    break;
                default:
                    throw new InvalidOperationException($"unhandled session event {sessionEvent}");
            }
        }
        return facts;
    }

    /// <summary>A call the spotter cut off, said again (his, 12-13: "repeat it with the gap measured again"; a blue flag
    /// countdown repeated as it was said "3 seconds" 3.5 s late). The countdowns get the car's gap now, null once the
    /// car is past him or about to be (nothing left to warn of); the rest as <see cref="AtSayTime"/>.</summary>
    public static EventFact? Again(EventFact fact, Session session)
    {
        ArgumentNullException.ThrowIfNull(fact);
        ArgumentNullException.ThrowIfNull(session);
        if (OnOtherSide(fact, session))
        {
            return null;
        }
        Car? me = session.PlayerCar;
        return fact switch
        {
            BlueFact { CarIdx: >= 0 } blue => Coming(session, me, blue.CarIdx) is { } s ? blue with { SecondsBack = s } : null,
            ApproachFact { CarIdx: >= 0 } coming => Coming(session, me, coming.CarIdx) is { } s ? coming with { SecondsBack = s } : null,
            HotLapFact { CarIdx: >= 0 } hot => HotLap(session, me, hot.CarIdx) is { } s ? hot with { SecondsBack = s } : null,
            LappedAheadFact { CarIdx: >= 0 } lapped => Ahead(session, me, lapped.CarIdx) is { } s ? lapped with { SecondsAhead = s } : null,
            _ => AtSayTime(fact, session),
        };
    }

    /// <summary>A call about a car ahead that he has passed since, or one behind that has passed him: nothing left to say (12-25,
    /// Langley: "Catching P6 Seams" cut off, and said again as "Catching P7 Seams" once Seams was behind him).</summary>
    public static bool OnOtherSide(EventFact fact, Session session)
    {
        ArgumentNullException.ThrowIfNull(fact);
        ArgumentNullException.ThrowIfNull(session);
        bool ahead = fact is CaughtFact or GapFact or SlowestAheadFact or WentOffFact or PassFact;
        if ((!ahead && fact is not (BehindFact or PullingAwayFact)) || session.PlayerCar is not { Position: > 0 } me
            || !session.Cars.TryGetValue(DriverNames.About(fact, session).CarAbout, out Car? car) || car.Position <= 0)
        {
            return false;
        }
        return ahead ? car.Position > me.Position : car.Position < me.Position;
    }

    /// <summary>A countdown behind him that another call came in on says what it's counting (his, 12-20: "3 seconds to
    /// approaching prototype", a bare number only "when nothing was said in between"): the lapping car's and the hot lap's
    /// say their whole line again. <paramref name="last"/>: the last call said, null after the spotter.</summary>
    public static EventFact NamedIfInterrupted(EventFact fact, EventFact? last)
    {
        ArgumentNullException.ThrowIfNull(fact);
        return fact switch
        {
            ApproachFact { First: false } coming when last is not ApproachFact => coming with { Interrupted = true },
            BlueFact { First: false } blue when last is not BlueFact => blue with { First = true },
            HotLapFact { First: false } hot when last is not HotLapFact => hot with { First = true },
            _ => fact,
        };
    }

    /// <summary>Whole seconds a car lapping him or approaching is behind him, as <see cref="ClosingCount"/> measures; null when it
    /// isn't within half a lap behind or is under half a second away.</summary>
    private static int? Coming(Session session, Car? me, int carIdx) =>
        me is not null && session.CarOf(carIdx) is { } car && ClosingCount.BackS(session, me, car) is >= 0.5 and { } s
            ? (int)Math.Round(s, MidpointRounding.AwayFromZero) : null;

    /// <summary>Whole seconds a car on a hot lap is behind him, as <see cref="HotLapWatch"/> measures; null when it isn't within half a lap behind
    /// or is under <see cref="MinRepeatS"/> away.</summary>
    private static int? HotLap(Session session, Car? me, int carIdx) =>
        me is not null && session.CarOf(carIdx) is { } car && HotLapWatch.BehindS(session, me, car) is >= MinRepeatS and { } s
            ? Math.Max(1, (int)Math.Round(s, MidpointRounding.AwayFromZero)) : null;

    /// <summary>Whole seconds a car is ahead of him on the road at his pace; null when it isn't within half a lap ahead or is
    /// under <see cref="MinRepeatS"/> away.</summary>
    private static int? Ahead(Session session, Car? me, int carIdx)
    {
        if (me is null || !session.Cars.TryGetValue(carIdx, out Car? car) || me.LapDist < 0 || car.LapDist < 0)
        {
            return null;
        }
        double laps = (((car.LapDist - me.LapDist) % 1) + 1) % 1;
        return Seconds(laps, BlueFlagWatch.Pace(session, me));
    }

    private static int? Seconds(double laps, double? paceS)
    {
        double s = laps * (paceS ?? 0);
        return laps >= 0.5 || paceS is null || s < MinRepeatS ? null : Math.Max(1, (int)Math.Round(s, MidpointRounding.AwayFromZero));
    }

    /// <summary>Closer than this, a countdown repeat is too late to help.</summary>
    private const double MinRepeatS = 0.5;

    /// <summary>A gap is said as it is when it's said (12-09: measured at the line, said at spot 1
    /// halfway round, it was 0.4 s stale). Gap and caught calls get the car's position and live gap
    /// now; anything else, or a gap that can't be measured, is said as it was.</summary>
    public static EventFact AtSayTime(EventFact fact, Session session)
    {
        ArgumentNullException.ThrowIfNull(fact);
        ArgumentNullException.ThrowIfNull(session);
        return fact switch
        {
            CaughtFact caught when AtSayTime(caught.Gap, session) is GapFact now => caught with
            {
                Gap = now,
                Position = now.Position,
                Projection = caught.Projection is { } p ? Project(now.GapSAsPositive, caught.RateSAsPositive ?? caught.GainSAsPositive, session.LapsRemaining, p.SettingS) : null,
            },
            WentOffFact off when session.PlayerCar is { } me && session.Cars.TryGetValue(off.CarIdx, out Car? car)
                && car.Position < me.Position && Gaps.LiveS(session, car, me) is { } now
                => off with { Position = car.Position, GapS = now },
            OffGainFact => session.PlayerCar is { } me ? new OffGainFact(me.Position, PassWatch.IRatingAt(session, me.Position - 1)) : fact,
            TowedFact towed when session.PlayerCar is { } me && session.Cars.TryGetValue(towed.CarIdx, out Car? car)
                && car.Position > me.Position
                => towed with { MyPosition = me.Position, IRatingAvailable = PassWatch.IRatingAt(session, me.Position - 1) },
            GapFact gap when session.PlayerCar is { } me && session.Cars.TryGetValue(gap.CarIdx, out Car? car)
                && Gaps.LiveS(session, car, me) is { } live && live > 0
                => gap with { Position = car.Position, GapSAsPositive = live },
            BehindFact behind when session.PlayerCar is { } me && session.Cars.TryGetValue(behind.CarIdx, out Car? car)
                && Gaps.LiveS(session, me, car) is { } live && live > 0
                => behind with
                {
                    Position = car.Position,
                    GapS = live,
                    Projection = behind.Projection is { } p ? Project(live, behind.RateS ?? behind.GainedS, session.LapsRemaining, p.SettingS) : null,
                },
            SlowestAheadFact slowest when session.Cars.TryGetValue(slowest.CarAbout, out Car? car) => slowest with { Position = car.Position },
            PullingAwayFact away when session.Cars.TryGetValue(away.CarIdx, out Car? car) => away with { Position = car.Position },
            AroundFact around => AroundFact.Now(session, around.RangeS) ?? fact,
            CarPitsFact pits => pits.Exit.AheadOfHimS(session) is { } ahead
                ? pits with { AheadS = ahead, Position = session.Cars.TryGetValue(pits.CarIdx, out Car? car) ? car.Position : pits.Position }
                : fact,
            CarPenaltyFact penalty when session.Cars.TryGetValue(penalty.CarIdx, out Car? car) => penalty with { Position = car.Position },
            _ => fact,
        };
    }

    /// <summary>The caught call: at the player's crossing, the car ahead gained on most.</summary>
    /// <summary>Lap calls at his crossing: the cars ahead (caught, slowest ahead, gap ahead) and the
    /// fastest car behind. <paramref name="pace"/> carries catching vs managing across laps; without
    /// it every lap is said.</summary>
    public static List<EventFact> HandlePlayerEvents(Session session, PaceWatch? pace = null, OffWatch? offs = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        var facts = new List<EventFact>();
        Car? player = session.PlayerCar;
        if (!session.IsRace || player is null || !player.NewLapDetected || !player.IsPastLapOne)
        {
            return facts;
        }
        if (session.Flags.HasFlag(SessionFlags.Checkered))
        {
            return facts; // race over (Chris, 12-08): no caught calls or gaps after the checkered flag
        }
        pace ??= new PaceWatch { QuietAfterLaps = int.MaxValue };
        if (!player.IsP1)
        {
            facts.AddRange(AheadFacts(session, player, pace, offs));
        }
        if (pace.Behind(session, player) is { } behind)
        {
            facts.Add(behind);
        }
        if (pace.Lapping(session, player) is { } lapped)
        {
            facts.Add(lapped);
        }
        return facts;
    }

    /// <summary>Seconds the pace car is ahead (+, within half a lap) or behind (-) of him, at his
    /// last lap's pace, else iRacing's estimated lap; null when either car or a pace is unknown.</summary>
    public static double? PaceCarAwayS(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.PaceCarLapDist is not { } pace || session.PlayerCar is not { LapDist: >= 0 } me)
        {
            return null;
        }
        double? lapS = me.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps) && laps.Count > 0
            ? laps[laps.Keys.Max()].LapTimeS
            : null;
        lapS = lapS is > 0 ? lapS : session.Info?.EstLapTimeS is > 0 ? session.Info.EstLapTimeS : null;
        if (lapS is not { } lap)
        {
            return null;
        }
        double ahead = ((pace - me.LapDist) % 1 + 1) % 1;
        return (ahead <= 0.5 ? ahead : ahead - 1) * lap;
    }

    /// <summary>A gain is worth saying only if, kept up, it closes the gap before the flag (Chris,
    /// 12-09: "0.1 faster but I won't catch them by the end: not said; 0.05 and I will: said").
    /// Ahead and behind alike. Laps left unknown: any gain counts.</summary>
    public static bool CatchesBeforeFlag(double gapS, double gainPerLapS, int? lapsLeft) =>
        gainPerLapS > 0 && (lapsLeft is not { } laps || Math.Abs(gapS) <= gainPerLapS * laps);

    /// <summary>Laps until the gap is down to <paramref name="withinS"/> (or to nothing, if
    /// it's already that close) at this gain per lap; null when laps left aren't known or no gain.</summary>
    public static CatchProjection? Project(double gapS, double gainPerLapS, int? lapsLeft, double withinS)
    {
        if (lapsLeft is not { } left || gainPerLapS <= 0 || !double.IsFinite(gapS))
        {
            return null;
        }
        double gap = Math.Abs(gapS), target = gap > withinS ? Math.Max(withinS, 0) : 0;
        int laps = (int)Math.Ceiling((gap - target) / gainPerLapS);
        return laps <= left ? new CatchProjection(Math.Max(1, laps), target, withinS) : null;
    }

    /// <summary>The car ahead that was quickest by least this lap, if within <paramref name="percent"/>
    /// of his last lap; null when every car ahead was further off or he has no lap time.</summary>
    private static SlowestAheadFact? SlowestAhead(Session session, Car player, List<CarDeltaGap> deltaGaps, double percent)
    {
        CarDeltaGap? slowest = deltaGaps.FirstOrDefault(d => d.DeltaGap >= 0);
        double? lapS = player.Laps.TryGetValue(session.SessionNum, out Dictionary<int, Lap>? laps) && laps.Count > 0
            ? laps[laps.Keys.Max()].LapTimeS
            : null;
        return slowest is not null && lapS is > 0 && slowest.DeltaGap <= lapS.Value * percent / 100
            ? new SlowestAheadFact(session.Cars[slowest.CarIdx].Position, slowest.DeltaGap)
            : null;
    }

    /// <summary>He gained on this car this lap, isn't already on it (<see cref="PaceWatch.SeeS"/>), and reaches it before the flag at
    /// his typical gain.</summary>
    private static bool Catches(Session session, Car player, CarDeltaGap d, PaceWatch pace, int? lapsLeft) =>
        d.DeltaGap < 0 && player.GetGapTo(session.Cars[d.CarIdx]) is { } gap && Math.Abs(gap) >= pace.SeeS && CatchesBeforeFlag(gap, -d.RateS, lapsLeft);

    private static List<EventFact> AheadFacts(Session session, Car player, PaceWatch pace, OffWatch? offs)
    {
        var facts = new List<EventFact>();
        List<CarDeltaGap> deltaGaps = player.GetDeltaGapsAhead(session.Cars, session.Positions, pace.Window);
        if (deltaGaps.Count == 0)
        {
            return facts;
        }
        int? lapsLeft = session.LapsRemaining;
        // Sorted biggest gain first; only cars he'll reach at this rate count as caught.
        // Not a car he can see or is battling (Chris, 12-09: within SeeS, nothing to tell him), nor one
        // that went off this lap: that gain is the went-off call's (Chris, 12-10).
        // Gained on this lap (his last against their typical), and catching them before the flag on typical pace (12-10).
        CarDeltaGap? catching = deltaGaps.FirstOrDefault(d => offs?.Affects(d.CarIdx, session.SessionTime) != true && Catches(session, player, d, pace, lapsLeft));
        if (catching is null && offs is not null && deltaGaps.Any(d => offs.Affects(d.CarIdx, session.SessionTime) && Catches(session, player, d, pace, lapsLeft)))
        {
            // Only a car that went off is caught (12-29 Motegi): its catch isn't said, but the lap is still one he was catching on,
            // so the cars ahead go on as they would have (catching vs managing, 12-09); nothing else is said at this line.
            pace.Caught();
            return facts;
        }
        if (catching is null)
        {
            pace.NoCatchAhead();
            if (!pace.StillCatching())
            {
                return facts; // managing, not catching (Chris, 12-09): nothing about the cars ahead
            }
            // Slowest ahead (12-08), back on his rule (12-09): how far off the pace he is, said only
            // when the slowest car ahead was quicker by at most SlowestAheadPercent of his lap ("close
            // to the pace: push a little"). Cars he gained on but won't reach don't count.
            if (SlowestAhead(session, player, deltaGaps, pace.SlowestAheadPercent) is { } slowest)
            {
                facts.Add(slowest);
            }
            // The gap ahead: the car-ahead fallback when slowest ahead is off or not said.
            if (session.Positions.TryGetValue(player.Position - 1, out int nextIdx)
                && player.GetGapTo(session.Cars[nextIdx]) is { } gapNext && Math.Abs(gapNext) >= pace.SeeS)
            {
                facts.Add(new GapFact(player.Position - 1, Math.Abs(gapNext), nextIdx));
            }
            return facts;
        }

        pace.Caught();
        Car caught = session.Cars[catching.CarIdx];
        CatchProjection? projection = player.GetGapTo(caught) is { } g ? Project(g, -catching.RateS, lapsLeft, pace.CatchWithinS) : null;
        if (!pace.NewAhead(session.SessionNum, caught.Idx, projection is { } pr ? player.EventLapsCompleted + pr.Laps : null))
        {
            return facts; // same car, same catch lap: he knows (12-10, his)
        }
        if (player.GetGapTo(caught) is { } gapToCaught)
        {
            facts.Add(new CaughtFact(
                Position: caught.Position,
                GainSAsPositive: Math.Abs(catching.DeltaGap),
                Gap: new GapFact(caught.Position, Math.Abs(gapToCaught), caught.Idx),
                Projection: projection,
                RateSAsPositive: -catching.RateS));
        }
        if (session.Positions.TryGetValue(player.Position - 1, out int aheadIdx)
            && aheadIdx != caught.Idx
            && player.GetGapTo(session.Cars[aheadIdx]) is { } gapAhead && Math.Abs(gapAhead) >= pace.SeeS)
        {
            facts.Add(new GapFact(player.Position - 1, Math.Abs(gapAhead), aheadIdx));
        }
        return facts;
    }
}
