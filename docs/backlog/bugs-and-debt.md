# Bugs and debt

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Cars with no timed lap are missing**: practice and qualifying: "Safe to rejoin" can't see them
- **Stop cost leftovers**: long practice stops read short
- **Closing any copy of the page can end Soma**
- **Replays start without races.db**: short runs never get a fuel call
- **A second event in one run gets no soma.log**
- **Session YAML lags at an event start**: harmless; counted as errors
- **Recorder tests**: one is skipped for an old reason; one can't run
- **The old Python**: delete it, or fix its lint

## Full text

### Cars with no timed lap are missing

- **Cars with no timed lap are missing in practice and qualifying** (12-24, Claude, from the Glen practice of 12-20). iRacing gives a car
  no position there until it has a timed lap, and Soma only takes in cars with one (`Car.CarsFromFrame`; races were fixed 12-09).
  So Safe to rejoin, Hot lap behind, Faster car approaching and Car exiting the pits don't know about a car on its first laps.
  "Safe to rejoin" is the one that matters. The calls as he leaves the pits do see them (`Session.Unplaced`). The fix: take them
  in everywhere, with every call checked for a "P0"; the transcripts will show what changes.

### Stop cost leftovers

- **Stop cost leftovers** (12-19, Claude's flag from the Ricard pit test; the main fix, timing the loss between braking
  points, is in the [archive](../backlog-done.md)): stops he sat in for minutes in practice read short (the Glen 12-15, 189 s
  stopped, 4.8 s lane). Check whether it still happens and whether it moves the briefing's lane time. (The two oval stops
  that read 0.0 s are gone, checked 12-23.)

### Closing any copy of the page can end Soma

- **Closing any copy of the page can end Soma** (12-09): the close beacon stops Soma unless a page
  polls within 5 s; a minimized window's timers are throttled, so a second page (a reload, a headless
  screenshot) closing ended it at 08:26. Count open pages, or have only the app window send it.

### Replays start without races.db

- **Replays start without races.db** (12-14): live, the fuel call starts from his races.db burn; a replay of a short run
  (the Glen AI race, 3 laps) never has a burn, so no fuel or box call, and its golden can't test them. Give the replay
  the same lookup.

### A second event in one run gets no soma.log

- **A second event in one run gets no soma.log** of its own (one log mirror per run).

### Session YAML lags at an event start

- **Session YAML lags telemetry ~0.8 s at an event start**: those frames are skipped and counted as
  frame errors (12-08 race 2); harmless, could be expected rather than an error.

### Recorder tests

- **Stale skipped test:** `RecorderTests.EveryYamlTickIsAFrameTick` says the C# recorder isn't written; it is.
- **Tests can't run the recorder** (needs IRSDKSharper data): the per-event folder switch is
  checked by review and the split tool, not a test.

### The old Python

- **Ruff over baseline in the old Python** (12-09): `src/soma/player.py` SIM102, `src/soma/session.py`
  PLR0911 + SIM102 (his WIP `f9a10f5`), so CI's ruff step fails. His code; or delete `src/soma`
  (reference only since C#).
- **Python version** (`src/soma`, `tests/*.py`): reference only since the C# switch; delete when
  nothing needs it. `trim_recording.py` and `split_events.py` stay (tooling).
