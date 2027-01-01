"""How loaded the PC was during one load-watch run (his ask, 2027-01-01): tools/load-watch.ps1 writes the CSV.

    python tools/load-report.py logs/load/20270101-190000.csv

Prints each logical processor's use, the processes that took the most CPU, iRacing's busiest threads, the GPU by
process and its memory: the mean, the 95th percentile and how often it was nearly full.
"""

import csv
import statistics
import sys
from collections import defaultdict
from pathlib import Path

MAX_ROWS = 5_000_000  # rule 3: twelve hours of samples is about 300,000
SIM = "iracingsim64dx11"
NEARLY_FULL = 90.0
TOP = 12


def read(path: Path) -> dict[str, dict[str, dict[str, float]]]:
    """Kind -> name -> time -> value, rows of one name at one time summed (several chrome processes, 3D engines)."""
    data: dict[str, dict[str, dict[str, float]]] = defaultdict(lambda: defaultdict(lambda: defaultdict(float)))
    with path.open(encoding="utf-8", newline="") as f:
        for i, row in enumerate(csv.DictReader(f)):
            if i >= MAX_ROWS:
                raise ValueError(f"{path}: over {MAX_ROWS} rows")
            value = float(row["value"])
            series = data[row["kind"]][row["name"]]
            if row["kind"] == "vram":
                series[row["time"]] = max(series[row["time"]], value)  # the discrete card, not the CPU's
            else:
                series[row["time"]] += value
    return data


def p95(values: list[float]) -> float:
    ordered = sorted(values)
    return ordered[min(len(ordered) - 1, int(0.95 * len(ordered)))]


def line(name: str, values: list[float], scale: float = 1.0, *, full_share: bool = True) -> str:
    """Mean, p95 and max over the samples, divided by scale; for a percent, how often it was nearly full."""
    if not values:
        raise ValueError(f"{name}: no values")
    text = (f"  {name:<28} mean {statistics.fmean(values) / scale:6.2f}   p95 {p95(values) / scale:6.2f}"
            f"   max {max(values) / scale:6.2f}")
    if not full_share:
        return text
    full = sum(v >= NEARLY_FULL for v in values) / len(values)
    return f"{text}   {full:5.1%} of samples at {NEARLY_FULL:.0f} %+"


def padded(series: dict[str, float], times: list[str]) -> list[float]:
    """A name's values at every sample, 0 where it wasn't written (it used under half a percent)."""
    return [series.get(t, 0.0) for t in times]


def cores(data: dict[str, dict[str, dict[str, float]]], times: list[str]) -> None:
    print("Logical processors (% busy; Soma's voice work is on the last ones):")
    for name in sorted(data["core"], key=int):
        print(line(f"CPU {name}", padded(data["core"][name], times)))


def processes(data: dict[str, dict[str, dict[str, float]]], times: list[str]) -> None:
    print(f"\nProcesses, in cores (1.00 = one logical processor flat out), top {TOP} by mean:")
    ranked = sorted(data["proc"].items(), key=lambda kv: -sum(kv[1].values()))
    for name, series in ranked[:TOP]:
        print(line(name, padded(series, times), scale=100.0, full_share=False))


def threads(data: dict[str, dict[str, dict[str, float]]], times: list[str]) -> None:
    print(f"\niRacing's threads (% of one logical processor), top {TOP} by mean:")
    ranked = sorted(data["thread"].items(), key=lambda kv: -sum(kv[1].values()))
    for name, series in ranked[:TOP]:
        print(line(f"thread {name}", padded(series, times)))
    busy = [sum(1 for s in data["thread"].values() if s.get(t, 0.0) >= 50.0) for t in times]
    print(f"  threads over half a core at once: median {statistics.median(busy):.0f}, most {max(busy)}")


def gpu(data: dict[str, dict[str, dict[str, float]]], times: list[str]) -> None:
    print(f"\nGPU 3D (% busy), top {TOP} by mean:")
    ranked = sorted(data["gpu"].items(), key=lambda kv: -sum(kv[1].values()))
    for name, series in ranked[:TOP]:
        print(line(name, padded(series, times)))
    vram = list(data["vram"]["total"].values())
    if vram:
        print(f"  video memory in use: mean {statistics.fmean(vram) / 1024:.1f} GB, peak {max(vram) / 1024:.1f} GB")


def main(argv: list[str]) -> int:
    if len(argv) != 2 or not Path(argv[1]).is_file():
        print(__doc__)
        return 2
    data = read(Path(argv[1]))
    times = sorted(data["core"].get("0", {}))
    if not times:
        print(f"{argv[1]}: no samples")
        return 1
    sim = data["proc"].get(SIM, {})
    print(f"{len(times)} samples, {times[0]} to {times[-1]}; iRacing in {len(sim)} of them\n")
    cores(data, times)
    processes(data, times)
    threads(data, times)
    gpu(data, times)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
