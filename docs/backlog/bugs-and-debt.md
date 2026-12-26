# Bugs and debt

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Replays don't have the track's call windows**: calls land elsewhere than live
- **Lone qualifying counts cars that aren't on his track**: rejoin, pit exit and yellow calls
- **"Hot lap behind" can come late**: after a car sat in its box
- **Fastest lap misses each car's first timed laps**: before it has a place

Parked:

- **Stop cost leftovers**: long practice stops read short

## Full text

### Replays don't have the track's call windows

- **Replays don't have the track's call windows** (12-25, Claude, from the sweep after the races.db numbers). Live, a call waits for a calm stretch
  worked out from his laps there (`RecordedBins`); the golden transcripts have none, so they can't test when a call is said. The same fix as
  `tests/priors.json` would move the time of many lines at once: do it alone, and read that diff by itself.

### Lone qualifying counts cars that aren't on his track

- **Lone qualifying counts cars that aren't on his track** (12-25, found with the cars without a timed lap): Safe to rejoin, Car exiting the pits and the
  yellow's cause still count the cars with a place there. They're iRacing's ghosts of the others' own runs, not on his track.

### "Hot lap behind" can come late

- **"Hot lap behind" can come late** (12-25, same work): it times a car at its last lap, even when that lap had minutes in its box. The class's usual
  lap when the last one is far off it.

### Fastest lap misses each car's first timed laps

- **Fastest lap misses each car's first timed laps** (12-25, same work): a car's laps before it has a place aren't kept, so "Fastest lap" and a race's
  opening pace miss them. Using them changes race lines (six recordings), so on its own, with that diff read.

### Stop cost leftovers

- **Stop cost leftovers** (parked by him 12-25, "saved for later"; 12-19, Claude's flag from the Ricard pit test; the main fix, timing the loss between braking
  points, is in the [archive](../backlog-done.md)): stops he sat in for minutes in practice read short (the Glen 12-15, 189 s
  stopped, 4.8 s lane). Check whether it still happens and whether it moves the briefing's lane time. (The two oval stops
  that read 0.0 s are gone, checked 12-23.)
