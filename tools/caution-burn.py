"""Fuel under caution against green, from one recording (01-01, his: caution laps for the fuel plan, A4).

    python tools/caution-burn.py 20270101-121640 [--session N]

Finds the recording by its stamp: recordings/<stamp> in the repo, else the archive (%OneDrive%/Soma shares, through its
manifest.json). Reads frames.txt or frames.txt.gz. Laps are split where LapDistPct wraps (iRacing's lap counter stays at 0
through parade laps). Caution = iRacing's caution flags, or the session still in parade laps (state 3): a caution thrown on
the formation lap (01-01) keeps the field there. Off track and pit road are left out. Prints each lap (litres, km, L/km)
and litres per km by kind, gear and 20 km/h band, from FuelUsePerHour (kg/h) at 0.749 kg/L (fitted 12-30).
"""

from __future__ import annotations

import argparse
import gzip
import json
import os
import sys
from collections import defaultdict
from dataclasses import dataclass, field
from pathlib import Path
from typing import IO, TYPE_CHECKING, Any

if TYPE_CHECKING:
    from collections.abc import Iterator

CAUTION_FLAGS = 0x4000 | 0x8000  # caution, caution waving
PARADE, RACING = 3, 4
DENSITY_KG_L = 0.749
MAX_LINES = 5_000_000  # rule 2: a recording of several hours at 10 Hz is under 1 M lines
MAX_STEP_S = 1.0
MIN_LAP_FRAMES = 50
MAX_SESSIONS = 8  # rule 3: an event is practice, qualifying, warm-up, race
REPO = Path(__file__).resolve().parent.parent


@dataclass
class Lap:
    """One lap from line to line: fuel at each end, distance, and how much of it was under caution."""

    start_s: float
    fuel_start: float
    end_s: float = 0.0
    fuel_end: float = 0.0
    km: float = 0.0
    frames: int = 0
    caution_frames: int = 0


@dataclass
class Burn:
    """Litres, km and seconds added up for one kind, gear and speed band."""

    litres: float = 0.0
    km: float = 0.0
    seconds: float = 0.0


@dataclass
class Reading:
    """What one pass over the frames adds up."""

    laps: list[Lap] = field(default_factory=list)
    burns: dict[tuple[str, int, int], Burn] = field(default_factory=lambda: defaultdict(Burn))
    last_t: float | None = None
    last_pct: float | None = None


def find_recording(stamp: str) -> Path:
    """The recording's folder: the repo's recordings/, else the archive's path from its manifest."""
    local = REPO / "recordings" / stamp
    if local.is_dir():
        return local
    shares = Path(os.environ.get("ONEDRIVE", "")) / "Soma shares"
    manifest = shares / "manifest.json"
    if not manifest.is_file():
        raise FileNotFoundError(f"{stamp}: not in recordings/ and no archive manifest at {manifest}")
    with manifest.open(encoding="utf-8") as f:
        listed = json.load(f).get("recordings", [])
    for entry in listed:
        if str(entry.get("path", "")).endswith(stamp):
            return shares / str(entry["path"])
    raise FileNotFoundError(f"{stamp}: not in recordings/ or the archive manifest")


def open_frames(folder: Path) -> IO[str]:
    """frames.txt, or the archive's frames.txt.gz."""
    plain = folder / "frames.txt"
    if plain.is_file():
        return plain.open(encoding="utf-8")
    packed = folder / "frames.txt.gz"
    if packed.is_file():
        return gzip.open(packed, "rt", encoding="utf-8")
    raise FileNotFoundError(f"no frames in {folder}")


def rows_of(f: IO[str]) -> Iterator[dict[str, Any]]:
    """Every whole frame, in order, one at a time; a half-written last line ends it."""
    for n, line in enumerate(f):
        if n >= MAX_LINES:
            return
        try:
            yield json.loads(line)
        except json.JSONDecodeError:
            return


def counts(row: dict[str, Any]) -> bool:
    """On track, off pit road, parading or racing."""
    return row.get("SessionState") in (PARADE, RACING) and bool(row.get("IsOnTrack")) and not row.get("OnPitRoad")


def is_caution(row: dict[str, Any]) -> bool:
    """Caution flags, or still in parade laps."""
    return bool(int(row.get("SessionFlags", 0)) & CAUTION_FLAGS) or row.get("SessionState") == PARADE


def add_burn(reading: Reading, row: dict[str, Any], dt: float) -> None:
    """This frame's fuel and distance into its kind, gear and band."""
    speed = float(row.get("Speed", 0))
    band = int(speed * 3.6 // 20) * 20
    burn = reading.burns["caution" if is_caution(row) else "green", int(row.get("Gear", 0)), band]
    burn.litres += float(row.get("FuelUsePerHour", 0)) / DENSITY_KG_L * dt / 3600
    burn.km += speed * dt / 1000
    burn.seconds += dt


def step(reading: Reading, row: dict[str, Any]) -> None:
    """One frame into its session's reading: a new lap where the lap distance wraps."""
    t, pct, fuel = float(row["SessionTime"]), float(row.get("LapDistPct", 0)), float(row.get("FuelLevel", -1))
    if not reading.laps or (reading.last_pct is not None and reading.last_pct > 0.9 and pct < 0.1):
        reading.laps.append(Lap(start_s=t, fuel_start=fuel))
    lap = reading.laps[-1]
    lap.end_s, lap.fuel_end, lap.frames = t, fuel, lap.frames + 1
    lap.caution_frames += is_caution(row)
    if reading.last_t is not None and 0 < t - reading.last_t < MAX_STEP_S:
        lap.km += float(row.get("Speed", 0)) * (t - reading.last_t) / 1000
        add_burn(reading, row, t - reading.last_t)
    reading.last_t, reading.last_pct = t, pct


def read(folder: Path) -> tuple[dict[int, Reading], int]:
    """Every session that paraded or raced, read in one pass; and the frames read."""
    readings: dict[int, Reading] = {}
    n = 0
    with open_frames(folder) as f:
        for row in rows_of(f):
            n += 1
            session = int(row.get("SessionNum", -1))
            if not counts(row):
                if session in readings:
                    readings[session].last_t = readings[session].last_pct = None
                continue
            if session not in readings and len(readings) >= MAX_SESSIONS:
                continue
            step(readings.setdefault(session, Reading()), row)
    return readings, n


def report(reading: Reading) -> None:
    """Each lap, then litres per km by kind, gear and band."""
    print("lap   time s  litres    km   L/km  caution %")
    for n, lap in enumerate(reading.laps):
        if lap.frames < MIN_LAP_FRAMES or lap.km <= 0:
            continue
        used = lap.fuel_start - lap.fuel_end
        caution = 100 * lap.caution_frames / lap.frames
        if used < 0:  # fuel went in: a stop
            print(f"{n:3d} {lap.end_s - lap.start_s:8.1f}    stop {lap.km:5.2f}        {caution:9.0f}")
            continue
        print(f"{n:3d} {lap.end_s - lap.start_s:8.1f} {used:7.2f} {lap.km:5.2f} {used / lap.km:6.3f} {caution:9.0f}")
    print("\nkind     gear   km/h     L/km     km      s")
    for (kind, gear, band), burn in sorted(reading.burns.items()):
        if burn.km > 0.3:
            print(f"{kind:8s} {gear:4d} {band:3d}-{band + 20:<3d} {burn.litres / burn.km:7.3f} {burn.km:6.2f} {burn.seconds:6.0f}")


def main() -> int:
    """Reads one recording and prints the burn of its race (the last session that paraded or raced)."""
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("stamp", help="the recording's start stamp, like 20270101-121640")
    parser.add_argument("--session", type=int, help="session number (default: the last that reached parade laps or racing)")
    args = parser.parse_args()
    folder = find_recording(args.stamp)
    readings, n = read(folder)
    if not readings:
        print(f"{folder}: no session reached parade laps or racing ({n} frames)")
        return 1
    session = args.session if args.session is not None else max(readings)
    if session not in readings:
        print(f"session {session} never paraded or raced; these did: {sorted(readings)}")
        return 1
    print(f"{folder}, session {session}, {n} frames")
    report(readings[session])
    return 0


if __name__ == "__main__":
    sys.exit(main())
