# Bugs and debt

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Replays don't have the track's call windows**: calls land elsewhere than live
- **Lone qualifying counts cars that aren't on his track**: rejoin, pit exit and yellow calls
- **"Hot lap behind" can come late**: after a car sat in its box
- **Fastest lap misses each car's first timed laps**: before it has a place
- **A fastest lap can be one iRacing threw out**: rare
- **A repeated passing call keeps its old gap and group**: "P4 to P6 group ahead"
- **Methods over 60 lines, and nothing checks**: five, the longest 179
- **Tags that link twins across sessions**: Claude's map of where else a thing lives, kept in the code
- **Mutation testing's holes**: changes no test catches, off track next
- **Tests that fail under load**: the archiver's clip copy, two of four full runs; a briefing and a render test once

Parked:

- **Stop cost leftovers**: long practice stops read short

## Full text

### Replays don't have the track's call windows

- **Replays don't have the track's call windows** (12-25, Claude, from the sweep after the races.db numbers). Live, a call waits for a calm stretch
  worked out from his laps there (`RecordedBins`); the golden transcripts have none, so they can't test when a call is said. The same fix as
  `tests/priors.json` would move the time of many lines at once: do it alone, and read that diff by itself. The same gap (12-28, Claude): replays get
  no turns either, so the turn numbers and minimum speeds never show in a golden; their own tests feed `tests/turns.json`.

### Lone qualifying counts cars that aren't on his track

- **Lone qualifying counts cars that aren't on his track** (12-25, found with the cars without a timed lap): Safe to rejoin, Car exiting the pits and the
  yellow's cause still count the cars with a place there. They're iRacing's ghosts of the others' own runs, not on his track.

### "Hot lap behind" can come late

- **"Hot lap behind" can come late** (12-25, same work): it times a car at its last lap, even when that lap had minutes in its box. The class's usual
  lap when the last one is far off it.

### Fastest lap misses each car's first timed laps

- **Fastest lap misses each car's first timed laps** (12-25, same work): a car's laps before it has a place aren't kept, so "Fastest lap" and a race's
  opening pace miss them. Using them changes race lines (six recordings), so on its own, with that diff read.

### A fastest lap can be one iRacing threw out

- **A fastest lap can be one iRacing threw out** (12-25, the sweep after the qualifying lap at Langley): "Fastest lap" and "Personal best" go by the
  line and don't take a lap back. Rare: in races.db's practices and races, 14 laps of other cars' beat that car's best and weren't kept, and none
  of his. Its mark also stands, so a slower real best isn't said.

### A repeated passing call keeps its old gap and group

- **A repeated passing call keeps its old gap and group** (12-25, the sweep after "Catching P7 Seams"): cut off and said again, a gap call is
  measured afresh, but "P4 to P6 group ahead" and its gap are as they were at the pass (Langley: three tries over 11 s).

### Methods over 60 lines, and nothing checks

- **Methods over 60 lines, and nothing checks** (12-25, his: "make sure we're still following coding standard"): rule 4 is 60 lines a method, and the
  C# analyzers don't measure it. Over: `Pipeline.Handle` 179, `Handler.OnFrame` 171, `Pipeline.ApplyTuning` 92, `Player.HandleFrame` 80,
  `Session.FromFrame` 75. A test that measures every method, with these five as a list that only shrinks, then split them one at a time, the
  golden transcripts unchanged.

### Tags that link twins across sessions

- **Tags that link twins across sessions** (12-27, his idea, worked out with Claude). A human feels where code was reused; Claude starts
  each session cold and rediscovers it by search, which finds names, not ideas. While building or fixing, Claude knows the twins it just
  read; a tag written then keeps that for the next session. The code is for Claude now, not for people, so it can look different for this.
  - One exact spelling per concept, the same tag in every place it lives: C#, the page's JavaScript, the wiki formula, the human test, a
    panel hint. Twins that can share code share it instead; the compiler links those.
  - A list (`docs/tags.md`): each tag, one line on what it means, where it's defined. A new feature starts at the list.
  - Reuse a tag only if a change to one place would have to change the other; similar isn't enough, a wrong merge carries one fix into
    the other.
  - A test keeps it honest: every tag used is on the list, every listed tag is used in two places or more.
  - Trial on one concept first (fuel per lap or the pit window), then see if the sweeps get better.

### Mutation testing's holes

- **Mutation testing's holes** (12-28, his idea "find all the holes", the run 12-27 to 12-28). Stryker.NET changed Soma.Core one small
  thing at a time (13,787 changes) and ran every test but the golden transcripts against each: 79% caught, about 1,700 real holes left
  (null checks and log text aside; the spotter's level car, the caution's moments, tyres or not, the pace car's pack, leaving the pits, the fuel calls and the fuel math done 12-28, in the [archive](../backlog-done.md)). Report: `logs/mutation/2026-12-28/` (gitignored; `mutation-report.html` line by line, `holes.txt`
  per file). The goldens weren't in it (recordings are local), so a hole may be one they catch; check before writing its test. On track
  first, each a test from a recording:
  - Leaving the pits, what's left: who's due to pit (`PitLeave.DueToPit`, untested by his call until it's scored: Strategy, Pit window traffic), and too late for the pace car under caution, which says "Let the leader by" for the pace car and the field (never said in a recording; his, 12-28: "ignoring this for now, if i don't exit before pace car it's on purpose").
  - **The report's scores are high where it timed out** (found 12-28): 14 workers on a loaded PC timed 1,350 changes out, and Stryker
    counts a timeout as caught. `Fuel.cs` read 86% with 84 timeouts; run alone it's 145 of 200. Rerun a file alone before trusting its score.
  - Off track: the races.db builders, the Briefing, the call queue hold the most by count. **The Briefing, 01-02:** run alone,
    74.4 % (the overnight score held: few timeouts there); 15 tests later 78.9 %. Caught now: the stop count's every term (the
    over-burn, the laps before the green, the reserve, a missing tank), Save a stop's burn (a formation lap, a middle tank),
    three-stop fills and windows, tyres before a short last stint at three stops, a leader exactly on the extra lap, the tyre life
    alone. Left, 114: about half can't change an answer (an early return's edge, a null check, a sort before a symmetric trim), most
    of the rest can't happen in `Compare` (a tank of 0); still open, the costed lines' total time and a tyre stop's price, which
    want a costed line worked by hand. **The call queue, 01-02:** 58.1 % alone, the same as overnight; its own tests now (`WindowQueueTests`, 13),
    76.2 %: one line at a time, four held, a new session, one chance, the lap share, a best lap at the line, the longest window,
    a stale pit call, the flag's flicker. Left: null checks, edges on a continuous clock, wraps that can't differ, and a went-off
    car's relevance (it wants a car with gaps set up). Next by count: the races.db builders (`CarTrack`, `Sections`, `RaceLogBuilder`).
    **`CarTrack`, 01-02:** 39.1 % alone (its tests were the goldens, which Stryker can't run); its own `CarTrackTests` (17,
    synthetic frames, every number worked by hand) 70 %+: laps from the crossings and iRacing's time, a stop's times, a missed box,
    a caution, a car appearing in its stall, a blip and a tow, the exit clock, his stop replaced, a lap's flags, a stop's loss over
    the pit stretch, the frame reader's defaults. Left: edges on continuous values and wraps that can't differ.
    **`Sections`, 01-02:** 57.7 % alone; `SectionCutsTests` and `SectionFinderTests` (18) 78.9 %+: a group's most used line, a rare
    end, half his laps, the 50 m group edge, one place, the braking before the end, a group across the line, a 4 s run, one
    braking, caution and pit road, laps on track. Left: null checks and edges at a threshold's exact value.
    **`RaceLogBuilder`, 01-02:** 22.9 % alone; `RaceLogBuilderTests` (5, from the committed cuts in tests/recordings) 50.5 %: the
    event row and its start, his black flag, a drive-through driven in, the caution bits, a parked pace car, his incidents by lap.
    Cut from the archive (his OK, 01-02): `motegi_green_minute`, his frames into the section marks. Not cut: a session switch (a
    switch with laps on both sides is minutes of frames, about 50 MB, and the goldens cross real switches); the pace car out with
    no caution bits (scanned Charlotte 12-11 with the right pace car: it's out only while the bits are on; none in the cuts
    either, so that fallback has no real case). Left: the pit limit's km/h, the straights (none in a minute). Found on the way:
    four telemetry names read as literal strings, two missing from `IrsdkVars`, so every cut lost iRacing's lap times and the
    declared-wet flag; now one place, and `IrsdkVarsTests` fails on a literal. Next by count: `RaceLogParts`.
  How it runs (flags, the slowness, his cores): Claude's memory, `mutation-testing-setup`.

### Tests that fail under load

- **Tests that fail under load** (12-28, Claude; his: "I'm curious about the archive test, we'll take a look at it later").
  `RecordingArchiveTests.QuestionClipsGoWithTheirRecording` (12-27) failed in two of four full runs on `claude/lappers-grouped`
  and passed every time alone or in the fast run. Not from that branch's change (no archiver code touched). Find what it shares
  with the tests running beside it (a folder, a clock-named file) before trusting the archive's clip copy. A second, 12-28:
  `BriefingDbTests.TsukubaBeforeGreenHasItsSource` failed once the same way (full run, passes alone); maybe one cause.
  A third, 12-28 night: `RenderAheadTests.TheRepairCountIsQuietWhileTheLeaveCountRuns` failed once in a full run (18 s there,
  0.8 s and passing three times alone) on a tests-only branch; its sibling `TheLeaveCountIsPreparedInTheStall` flaked under
  load 12-27. Both wait on a render, so likely a timeout under load rather than the archiver's cause.

### Stop cost leftovers

- **Stop cost leftovers** (parked by him 12-25, "saved for later"; 12-19, Claude's flag from the Ricard pit test; the main fix, timing the loss between braking
  points, is in the [archive](../backlog-done.md)): stops he sat in for minutes in practice read short (the Glen 12-15, 189 s
  stopped, 4.8 s lane). Check whether it still happens and whether it moves the briefing's lane time. (The two oval stops
  that read 0.0 s are gone, checked 12-23.)
