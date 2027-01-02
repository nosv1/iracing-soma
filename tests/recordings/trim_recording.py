"""Cut a test fixture out of a full recording.

Keeps frames of one session within [start, end] seconds of SessionTime, and only the
frame keys that Soma reads (the string constants in src/Soma.Core/IrsdkVars.cs), so
fixtures stay small. YAML snapshots inside the window are copied;
the one in effect at the window's first frame is re-keyed to that frame's tick, since
the loader requires every YAML tick to be a frame tick.

If code starts reading a new var, the fixture won't have it: re-run this on the full
recording (kept in the gitignored recordings/).

    python tests/recordings/trim_recording.py \
        recordings/20261020-120232 tests/recordings/rolling_start \
        --session 2 --start 70 --end 230

Without --session, every session in the tick range (--min-tick, --max-tick) is kept, across a session change (01-02:
SessionTime starts over at a new session, so only ticks can window one).
"""

import argparse
import json
import re
import shutil
from pathlib import Path

VARS_FILE = Path(__file__).parents[2] / "src" / "Soma.Core" / "IrsdkVars.cs"
SESSION_TICK = "SessionTick"
SESSION_NUM = "SessionNum"
SESSION_TIME = "SessionTime"


def used_keys() -> set[str]:
    code = VARS_FILE.read_text(encoding="utf-8")
    return set(re.findall(r'public const string \w+ = "(\w+)";', code))


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("src", type=Path)
    parser.add_argument("dst", type=Path)
    parser.add_argument("--session", type=int, default=None)
    parser.add_argument("--start", type=float, default=float("-inf"))
    parser.add_argument("--end", type=float, default=float("inf"))
    # A recording can hold two events with the same session number and times (Soma left
    # running across races): a tick range picks one.
    parser.add_argument("--min-tick", type=int, default=0)
    parser.add_argument("--max-tick", type=int, default=2**31)
    args = parser.parse_args()

    # sorted: a set's order changes run to run, which makes re-cut fixtures diff noisily
    keys = sorted(used_keys())
    index: dict[str, str] = json.loads(
        (args.src / "yaml_history" / "index.json").read_text()
    )
    yaml_ticks = sorted(int(t) for t in index)

    kept_ticks: list[int] = []
    event_ticks: set[int] = set()  # every frame tick of the chosen session and tick range
    (args.dst / "yaml_history").mkdir(parents=True, exist_ok=False)
    with (
        open(args.src / "frames.txt", encoding="utf-8") as f_in,
        open(args.dst / "frames.txt", "w", encoding="utf-8") as f_out,
    ):
        for line in f_in:
            try:
                frame = json.loads(line)
            except json.JSONDecodeError:
                break  # a recording still being written ends in a half-written line
            if args.session is not None and frame[SESSION_NUM] != args.session:
                continue
            tick = frame[SESSION_TICK]
            if args.session is None and tick <= args.max_tick:
                event_ticks.add(tick)  # by ticks alone: the YAML in effect can come before the window
            if not args.min_tick <= tick <= args.max_tick:
                continue
            event_ticks.add(tick)
            if not args.start <= frame[SESSION_TIME] <= args.end:
                continue
            f_out.write(json.dumps({k: frame[k] for k in keys if k in frame}) + "\n")
            kept_ticks.append(frame[SESSION_TICK])

    first, last = kept_ticks[0], kept_ticks[-1]
    new_index: dict[str, str] = {}
    # (source tick, tick in the fixture): the YAML in effect moves to the first frame
    # YAML only from this event's own frame ticks: another event in the same recording can
    # have YAML at the same ticks (12-08 race 2).
    kept = set(kept_ticks)
    in_effect = max(t for t in yaml_ticks if t <= first and t in event_ticks)
    pairs = [(in_effect, first)] + [(t, t) for t in yaml_ticks if first < t <= last and t in kept]
    for src_tick, dst_tick in pairs:
        src_name = index[str(src_tick)]
        dst_name = f"{dst_tick:07d}-{src_name.split('-', 1)[1]}"
        shutil.copy(
            args.src / "yaml_history" / src_name, args.dst / "yaml_history" / dst_name
        )
        new_index[str(dst_tick)] = dst_name
    (args.dst / "yaml_history" / "index.json").write_text(
        json.dumps(new_index, indent=4)
    )

    print(f"{len(kept_ticks)} frames, ticks {first}..{last}, {len(new_index)} YAML")
    print(f"{len(keys)} keys: {sorted(keys)}")


if __name__ == "__main__":
    main()
