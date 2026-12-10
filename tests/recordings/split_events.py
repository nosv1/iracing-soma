"""Split a recording that spans several events into one recording per event.

Before 12-08 the recorder kept writing one folder when iRacing moved to a new event, so two
events' session YAML shared one tick index and replay mixed them. Events are where SessionTick
drops; YAML files go by their write time (the index lost overwritten ticks); blip frames with
SessionUniqueID 0 are dropped. The source is left untouched.

    python tests/recordings/split_events.py recordings/20261208-190349 OUT_PARENT
"""

import argparse
import datetime
import json
import shutil
from pathlib import Path

MAX_EVENTS = 20


def yaml_tick(p: Path) -> int:
    return int(p.stem.split("-", 1)[0])


def split_yaml(src: Path) -> list[list[Path]]:
    """YAML files by write time, a new event where the tick drops; the blip's YAML is dropped."""
    # The blip frame's tick: YAML saved with it belongs to no event (dropped with the frame).
    blip_ticks: set[int] = set()
    with open(src / "frames.txt", encoding="utf-8") as f:
        for line in f:
            frame = json.loads(line)
            if frame["SessionUniqueID"] == 0:
                blip_ticks.add(frame["SessionTick"])
    yamls = sorted(
        (p for p in (src / "yaml_history").glob("*.yaml") if yaml_tick(p) not in blip_ticks),
        key=lambda p: float(p.stem.split("-", 1)[1]),
    )
    yaml_events: list[list[Path]] = [[]]
    prev_tick = -1
    for p in yamls:
        if yaml_tick(p) < prev_tick:
            yaml_events.append([])
        yaml_events[-1].append(p)
        prev_tick = yaml_tick(p)
    return yaml_events


def split_frames(src: Path) -> tuple[list[list[str]], list[set[int]]]:
    """Frame lines and their ticks, a new event where the tick drops; blip frames dropped."""
    frame_events: list[list[str]] = [[]]
    frame_ticks: list[set[int]] = [set()]
    prev_tick = -1
    with open(src / "frames.txt", encoding="utf-8") as f:
        for line in f:
            frame = json.loads(line)
            if frame["SessionUniqueID"] == 0:
                continue
            tick = frame["SessionTick"]
            if tick < prev_tick:
                frame_events.append([])
                frame_ticks.append(set())
            frame_events[-1].append(line)
            frame_ticks[-1].add(tick)
            prev_tick = tick
    return frame_events, frame_ticks


def write_event(dst: Path, lines: list[str], files: list[Path]) -> None:
    (dst / "yaml_history").mkdir(parents=True, exist_ok=False)
    (dst / "frames.txt").write_text("".join(lines), encoding="utf-8")
    for p in files:
        shutil.copy(p, dst / "yaml_history" / p.name)
    index = {str(yaml_tick(p)): p.name for p in files}  # unpadded, as the recorder writes
    (dst / "yaml_history" / "index.json").write_text(json.dumps(index, indent=4))
    print(f"{dst}: {len(lines)} frames, {len(files)} YAML")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("src", type=Path)
    parser.add_argument("out_parent", type=Path)
    args = parser.parse_args()

    yaml_events = split_yaml(args.src)
    frame_events, frame_ticks = split_frames(args.src)
    if len(frame_events) != len(yaml_events) or len(frame_events) > MAX_EVENTS:
        raise SystemExit(f"{len(frame_events)} frame events but {len(yaml_events)} YAML events: not split")
    for i, (event_lines, ticks, files) in enumerate(zip(frame_events, frame_ticks, yaml_events, strict=True)):
        # A recording opens with its YAML: frames before the event's first YAML leaned on the
        # previous event's (the merge), and are dropped.
        first_yaml = min(yaml_tick(p) for p in files)
        lines = [ln for ln in event_lines if json.loads(ln)["SessionTick"] >= first_yaml]
        stray = [p.name for p in files if yaml_tick(p) not in ticks]
        if stray:
            raise SystemExit(f"event {i}: YAML with no frame at its tick: {stray[:5]}")
        first_unix = float(files[0].stem.split("-", 1)[1])
        local = datetime.datetime.fromtimestamp(first_unix, tz=datetime.UTC).astimezone()
        name = args.src.name if i == 0 else local.strftime("%Y%m%d-%H%M%S")
        write_event(args.out_parent / name, lines, files)


if __name__ == "__main__":
    main()
