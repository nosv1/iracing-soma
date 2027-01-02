"""How well each way of reading recent laps predicts what comes next, from races.db (01-01, his: the pace and fuel
comparisons with FGR's Paige; the pace one was a scratch script first).

    python tools/predictors.py pace [--db history/races.db]
    python tools/predictors.py fuel [--db history/races.db] [--ahead 10]
    python tools/predictors.py practice [--db history/races.db]

Dry race sessions only. A green lap: no caution, not on pit road, not lap 1, not an out lap, no wet track or tyres.
Each prediction uses the laps before it in the same race, and needs 3 green laps (pace) or 6 (fuel).

pace: every car's next green lap against its last green laps: Soma's typical lap (middle 3 of the last 5), the last lap,
and others. Prints each one's typical miss, the share within 0.5 and 1 s, the 90th percentile, and its lean.

fuel: his own burn (the laps table has fuel for his car only): the litres a lap over the next --ahead green laps
(a stint's worth) against Soma's (the median of the last 5 in litres a minute, at their median lap) and the box
window's (the highest of the 5), Paige's (the mean of the last 6, the highest dropped) and a trimmed mean. Lean > 0:
the burn came out higher than predicted, the way that runs short.

practice (01-02, his: "practice should continue to inform the race, maybe until first pit?"): each lap of his stint 1
in races with practice or a test drive at the same track and car in the 12 h before, against the next 10 green laps of
the stint: Soma now (the prior from every earlier session until 2 race laps, then the race's own), the prior held to the
stop, the weekend's practice held to the stop, and practice and race laps pooled.
"""

from __future__ import annotations

import argparse
import sqlite3
import statistics as st
from collections import defaultdict
from pathlib import Path
from typing import TYPE_CHECKING

if TYPE_CHECKING:
    from collections.abc import Callable, Sequence

MAX_ROWS = 2_000_000  # rule 2: races.db held 58 k laps on 01-01
WET_FROM = 2  # iRacing's wetness: 1 dry, 2 very lightly wet (Soma's slicks-wrong default is moderately wet)
MIN_PACE_LAPS, MIN_FUEL_LAPS = 3, 6
# A lap's burn outside this share of the stint's median is a refuel, a tow or a reset, not a lap of fuel.
BURN_SANE = (0.5, 1.5)

Lap = tuple[int, float, float | None]  # lap number, lap time, litres at the line


def race_laps(db: Path) -> dict[tuple[str, int, int], list[tuple[int, float, float | None, bool]]]:
    """Every race car's laps, in order, with whether each is green."""
    if not db.is_file():
        raise SystemExit(f"no races.db at {db}")
    c = sqlite3.connect(db)
    rows = c.execute(
        """select l.recording, l.session_num, l.car_idx, l.lap, l.lap_time_s, l.fuel_l, l.caution, l.pit_road,
                  coalesce(l.wetness, 0), coalesce(l.wet_tyres, 0)
           from laps l join sessions s using(recording, subsession_id, session_num)
           where s.type = 'Race' order by l.recording, l.session_num, l.car_idx, l.lap limit ?""",
        (MAX_ROWS,),
    ).fetchall()
    cars: dict[tuple[str, int, int], list[tuple[int, float, float | None, bool]]] = defaultdict(list)
    prev_pit: dict[tuple[str, int, int], bool] = {}
    for rec, sn, idx, lap, t, fuel, caution, pit, wet, wet_tyres in rows:
        key = (rec, sn, idx)
        green = bool(t and t > 0 and not caution and not pit and not prev_pit.get(key, True) and lap > 1
                     and wet < WET_FROM and not wet_tyres)
        prev_pit[key] = bool(pit)
        cars[key].append((lap, t or 0.0, fuel, green))
    return cars


def my_cars(db: Path) -> set[tuple[str, int]]:
    c = sqlite3.connect(db)
    return {(rec, idx) for rec, idx in c.execute("select recording, my_car_idx from events")}


def trimmed(xs: Sequence[float]) -> float:
    """Soma's typical lap: sorted, one dropped at each end (at least one kept)."""
    s = sorted(xs)
    t = min(1, (len(s) - 1) // 2)
    kept = s[t:len(s) - t]
    return sum(kept) / len(kept)


def q(xs: Sequence[float], p: float) -> float:
    s = sorted(xs)
    return s[min(len(s) - 1, int(p * len(s)))]


def report(title: str, errors: dict[str, list[float]], unit: str, bands: tuple[float, float]) -> None:
    n = len(next(iter(errors.values())))
    print(f"\n== {title}: {n} predictions ==")
    print(f"{'predictor':28} {'typical miss':>12} {'within ' + str(bands[0]):>11} {'within ' + str(bands[1]):>11} "
          f"{'p90 miss':>9} {'lean':>8}")
    for name, e in errors.items():
        a = [abs(x) for x in e]
        print(f"{name:28} {st.median(a):12.3f} {sum(x <= bands[0] for x in a) / n:11.1%} "
              f"{sum(x <= bands[1] for x in a) / n:11.1%} {q(a, 0.9):9.3f} {st.median(e):+8.3f}  {unit}")


PACE: dict[str, Callable[[list[float]], float]] = {
    "typical (middle 3 of 5)": lambda h: trimmed(h[-5:]),
    "last lap": lambda h: h[-1],
    "median of 5": lambda h: st.median(h[-5:]),
    "mean of 5": lambda h: st.mean(h[-5:]),
    "best 3 of 5": lambda h: st.mean(sorted(h[-5:])[:3]),
    "best so far": min,
}


def pace(db: Path) -> None:
    mine = my_cars(db)
    errors: dict[str, dict[str, list[float]]] = {"his": defaultdict(list), "all": defaultdict(list)}
    for (rec, _sn, idx), laps in race_laps(db).items():
        history: list[float] = []
        for _lap, t, _fuel, green in laps:
            if not green:
                continue
            if len(history) >= MIN_PACE_LAPS:
                for who in ("all", "his") if (rec, idx) in mine else ("all",):
                    for name, f in PACE.items():
                        errors[who][name].append(t - f(history))
            history.append(t)
    report("his laps, s", errors["his"], "s", (0.5, 1.0))
    report("every car, s", errors["all"], "s", (0.5, 1.0))


def soma_burn(burns: list[float], times: list[float]) -> float:
    """Soma's: the median of the last 5 in litres a minute, at the median of their laps."""
    per_min = [b / t * 60 for b, t in zip(burns[-5:], times[-5:], strict=True)]
    return st.median(per_min) * st.median(times[-5:]) / 60


FUEL: dict[str, Callable[[list[float], list[float]], float]] = {
    "Soma (median L/min of 5)": soma_burn,
    "median L a lap of 5": lambda b, _t: st.median(b[-5:]),
    "Soma window (highest of 5)": lambda b, _t: max(b[-5:]),
    "Paige (mean of 6, top out)": lambda b, _t: (sum(b[-6:]) - max(b[-6:])) / 5,
    "trimmed mean of 6": lambda b, _t: trimmed(b[-6:]),
    "median of 6": lambda b, _t: st.median(b[-6:]),
    "mean of 6": lambda b, _t: st.mean(b[-6:]),
}


def green_burns(laps: list[tuple[int, float, float | None, bool]]) -> list[tuple[float, float]]:
    """(litres, lap time) of each green lap with a fuel reading at both lines, refuels and resets left out."""
    out: list[tuple[float, float]] = []
    for (_, _, f0, _), (_, t, f1, green) in zip(laps, laps[1:], strict=False):
        if green and f0 is not None and f1 is not None and f0 > f1:
            out.append((f0 - f1, t))
    if len(out) < MIN_FUEL_LAPS:
        return []
    mid = st.median(b for b, _ in out)
    return [(b, t) for b, t in out if BURN_SANE[0] * mid <= b <= BURN_SANE[1] * mid]


def fuel(db: Path, ahead: int) -> None:
    if ahead < 1:
        raise SystemExit("--ahead must be 1 or more")
    mine = my_cars(db)
    errors: dict[str, list[float]] = defaultdict(list)
    share: dict[str, list[float]] = defaultdict(list)
    for (rec, _sn, idx), laps in race_laps(db).items():
        if (rec, idx) not in mine:
            continue
        burns = green_burns(laps)
        for i in range(MIN_FUEL_LAPS, len(burns) - ahead + 1):
            b = [x for x, _ in burns[:i]]
            t = [x for _, x in burns[:i]]
            actual = st.mean(x for x, _ in burns[i:i + ahead])
            for name, f in FUEL.items():
                guess = f(b, t)
                errors[name].append(actual - guess)
                share[name].append((actual - guess) / guess * 100)
    if not errors:
        raise SystemExit("no races with enough green laps of fuel")
    report(f"his burn over the next {ahead} green laps, L a lap", errors, "L", (0.02, 0.05))
    report(f"the same, % of the burn (over 52 laps, 1 % is about half a lap of fuel)", share, "%", (0.5, 1.0))


WEEKEND_S = 12 * 3600  # practice counts as this race's weekend within this long before the race's recording started
STINT_AHEAD = 10  # the target: the next green laps of stint 1, up to this many
MIN_AHEAD = 3


def my_sessions(db: Path) -> list[tuple[str, int, int, float, str, list[tuple[float, float]]]]:
    """His dry sessions at each track and car: (track, car, session start as a unix time, type, green burns in order).
    A race's burns stop at his first stop (stint 1 only)."""
    if not db.is_file():
        raise SystemExit(f"no races.db at {db}")
    c = sqlite3.connect(db)
    rows = c.execute(
        """select e.track_id, e.car_id, strftime('%s', e.started_utc), s.type, l.recording, l.session_num, l.lap,
                  l.lap_time_s, l.fuel_l, l.caution, l.pit_road, coalesce(l.wetness, 0), coalesce(l.wet_tyres, 0)
           from laps l join events e on e.recording = l.recording and e.subsession_id = l.subsession_id
           join sessions s on s.recording = l.recording and s.subsession_id = l.subsession_id and s.session_num = l.session_num
           where l.car_idx = e.my_car_idx and s.type in ('Race', 'Practice', 'Offline Testing')
           order by l.recording, l.session_num, l.lap limit ?""",
        (MAX_ROWS,),
    ).fetchall()
    out: dict[tuple[str, int], tuple[str, int, int, float, str, list[tuple[float, float]]]] = {}
    prev: dict[tuple[str, int], tuple[float | None, bool]] = {}
    stopped: set[tuple[str, int]] = set()
    for track, car, start, kind, rec, sn, lap, t, fuel_l, caution, pit, wet, wet_tyres in rows:
        key = (rec, sn)
        row = out.setdefault(key, (rec, track, car, float(start or 0), kind, []))
        f0, was_pit = prev.get(key, (None, True))
        prev[key] = (fuel_l, bool(pit))
        if kind == "Race" and pit and lap > 1:
            stopped.add(key)
        green = bool(t and t > 0 and not caution and not pit and not was_pit and lap > 1 and wet < WET_FROM and not wet_tyres)
        if green and key not in stopped and f0 is not None and fuel_l is not None and 0 < f0 - fuel_l < 20:
            row[5].append((f0 - fuel_l, t))
    return [(r[0], r[1], r[2], r[3], r[4], sane(r[5])) for r in out.values()]


def sane(burns: list[tuple[float, float]]) -> list[tuple[float, float]]:
    """Refuels, tows and resets out: burns outside BURN_SANE of the session's median."""
    if not burns:
        return []
    mid = st.median(b for b, _ in burns)
    return [(b, t) for b, t in burns if BURN_SANE[0] * mid <= b <= BURN_SANE[1] * mid]


def practice(db: Path) -> None:
    """Does practice predict a race's stint 1 burn? Each race lap of stint 1 against the next green laps of it."""
    sessions = my_sessions(db)
    errors: dict[str, list[float]] = defaultdict(list)
    races = 0
    for rec, track, car, start, kind, burns in sessions:
        if kind != "Race" or len(burns) < MIN_AHEAD + 1:
            continue
        before = [x for r, tr, ca, s0, _k, bs in sessions if tr == track and ca == car and s0 < start and r != rec for x in bs]
        weekend = [x for r, tr, ca, s0, k, bs in sessions
                   if tr == track and ca == car and k != "Race" and 0 <= start - s0 <= WEEKEND_S and r != rec for x in bs]
        if len(weekend) < 2 or len(before) < 2:
            continue
        races += 1
        prior = st.median(b for b, _ in before)
        prac = st.median(b for b, _ in weekend)
        for i in range(len(burns) - MIN_AHEAD + 1):
            actual = st.mean(b for b, _ in burns[i:i + STINT_AHEAD])
            own = burns[:i]
            guesses = {
                "Soma now (prior, then race)": prior if len(own) < 2 else soma_burn([b for b, _ in own], [t for _, t in own]),
                "prior to the stop": prior,
                "weekend practice to the stop": prac,
                "practice + race pooled": st.median([b for b, _ in weekend] + [b for b, _ in own]),
            }
            for name, g in guesses.items():
                errors[name].append((actual - g) / g * 100)
    if not errors:
        raise SystemExit("no dry races with weekend practice and stint 1 laps")
    print(f"{races} dry races with practice in the {WEEKEND_S // 3600} h before")
    report(f"his stint 1 burn over the next {STINT_AHEAD} green laps, % of the guess", errors, "%", (1.0, 2.0))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("what", choices=["pace", "fuel", "practice"])
    parser.add_argument("--db", type=Path, default=Path(__file__).parents[1] / "history" / "races.db")
    parser.add_argument("--ahead", type=int, default=10)
    args = parser.parse_args()
    if args.what == "pace":
        pace(args.db)
    elif args.what == "practice":
        practice(args.db)
    else:
        fuel(args.db, args.ahead)


if __name__ == "__main__":
    main()
