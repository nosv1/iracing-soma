# Bugs and debt

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Cars with no timed lap are missing**: practice and qualifying: "Safe to rejoin" can't see them
- **Replays don't have the track's call windows**: calls land elsewhere than live

Parked:

- **Stop cost leftovers**: long practice stops read short

## Full text

### Cars with no timed lap are missing

- **Cars with no timed lap are missing in practice and qualifying** (12-24, Claude, from the Glen practice of 12-20). iRacing gives a car
  no position there until it has a timed lap, and Soma only takes in cars with one (`Car.CarsFromFrame`; races were fixed 12-09).
  So Safe to rejoin, Hot lap behind, Faster car approaching and Car exiting the pits don't know about a car on its first laps.
  "Safe to rejoin" is the one that matters. The calls as he leaves the pits do see them (`Session.Unplaced`). The fix: take them
  in everywhere, with every call checked for a "P0"; the transcripts will show what changes.

### Replays don't have the track's call windows

- **Replays don't have the track's call windows** (12-25, Claude, from the sweep after the races.db numbers). Live, a call waits for a calm stretch
  worked out from his laps there (`RecordedBins`); the golden transcripts have none, so they can't test when a call is said. The same fix as
  `tests/priors.json` would move the time of many lines at once: do it alone, and read that diff by itself.

### Stop cost leftovers

- **Stop cost leftovers** (parked by him 12-25, "saved for later"; 12-19, Claude's flag from the Ricard pit test; the main fix, timing the loss between braking
  points, is in the [archive](../backlog-done.md)): stops he sat in for minutes in practice read short (the Glen 12-15, 189 s
  stopped, 4.8 s lane). Check whether it still happens and whether it moves the briefing's lane time. (The two oval stops
  that read 0.0 s are gone, checked 12-23.)
