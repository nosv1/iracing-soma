# Bugs and debt

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Replays don't have the track's call windows**: calls land elsewhere than live
- **Lone qualifying counts cars that aren't on his track**: rejoin, pit exit and yellow calls
- **"Hot lap behind" can come late**: after a car sat in its box
- **Fastest lap misses each car's first timed laps**: before it has a place
- **A fastest lap can be one iRacing threw out**: rare
- **A repeated passing call keeps its old gap and group**: "P4 to P6 group ahead"
- **Methods over 60 lines, and nothing checks**: five, the longest 179
- **The Debrief's Incidents from the session's count**: the last total in `incidents` misses a count he started with
- **Tags that link twins across sessions**: Claude's map of where else a thing lives, kept in the code
- **Mutation testing's holes**: changes no test catches, off track next
- **Tests that fail under load**: the archiver's clip copy, two of four full runs; a briefing and a render test once
- **Test drives aren't practice**: no best-lap call, the box call unchecked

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

### The Debrief's Incidents from the session's count

- **The Debrief's Incidents from the session's count** (12-26, left from the incidents fix): the Debrief's Incidents tile and its count
  against the field take the last total in `incidents`, which misses a count he already had when the recording began (the Glen practice
  12-15: 7, the table has none). `sessions.incidents` is right for every session since the repair (12-26): read that instead. Also noted:
  `reason_out` says "Running" for him in all 79 races, because he always leaves before iRacing posts how a race ended (the Debrief works out
  "Stopped" itself); `drivers.incidents` is 0 for every car until the results post, which the Debrief already reads as "not known".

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
  - Off track: the races.db builders, the Briefing, the call queue hold the most by count.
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

### Test drives aren't practice

- **Test drives aren't practice** (12-28, his voice notes 17:46 "No new PB call?" and 17:52 "No box this lap call?", Motegi
  test drive `20261228-170539`). iRacing's test drive isn't a Practice session (Soma reads it as Unknown); the best-lap call
  takes practice and races only, so no personal best was said. The turn numbers and minimum speeds take Unknown as practice.
  The box call: not checked (it works from a race's length). Sweep every `SessionType.Practice` gate for the same.

### Stop cost leftovers

- **Stop cost leftovers** (parked by him 12-25, "saved for later"; 12-19, Claude's flag from the Ricard pit test; the main fix, timing the loss between braking
  points, is in the [archive](../backlog-done.md)): stops he sat in for minutes in practice read short (the Glen 12-15, 189 s
  stopped, 4.8 s lane). Check whether it still happens and whether it moves the briefing's lane time. (The two oval stops
  that read 0.0 s are gone, checked 12-23.)
