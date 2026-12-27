# Bugs and debt

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Replays don't have the track's call windows**: calls land elsewhere than live
- **Lone qualifying counts cars that aren't on his track**: rejoin, pit exit and yellow calls
- **"Hot lap behind" can come late**: after a car sat in its box
- **Fastest lap misses each car's first timed laps**: before it has a place
- **A fastest lap can be one iRacing threw out**: rare
- **A repeated passing call keeps its old gap and group**: "P4 to P6 group ahead"
- **Methods over 60 lines, and nothing checks**: five, the longest 179
- **races.db's rows before 12-26 say 0 incidents**: a rebuild or the repair, your call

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

### races.db's rows before 12-26 say 0 incidents

- **races.db's rows before 12-26 say 0 incidents** (12-26, the fix for his Michigan race's 0): new recordings get his count, but the sessions
  already read keep iRacing's 0 (30 races, 18 practices, 5 lone qualifyings, 9 test drives), and so do the manifest and anything that reads them.
  Either a builder version bump (every recording read again: exact, slow) or a one-off SQL repair from the `incidents` table and his laps' counts
  (raises only; it can't give the 0 for a practice he drove in with no result, which stays empty). Tried on a copy of races.db: every session
  then agrees with its `incidents` table. Left with it, for later: `reason_out` says "Running" for him in all 79 races, because he always leaves
  before iRacing posts how a race ended; the Debrief's "Stopped" is worked out instead. And `drivers.incidents` is 0 for every car until the
  results post, which the Debrief already reads as "not known". Once the old rows are right, the Debrief's Incidents tile and its count against
  the field can read `sessions.incidents` too: they take the last total in `incidents`, which misses a count he already had when the recording
  began (the Glen practice 12-15: 7, the table has none). The repair, with Soma closed (then `--build-db` rewrites the manifest):

  ```sql
  -- races.db, 12-26: sessions.incidents from the count Soma saw. Raises only, so a posted result that says more stays.
  -- His count: the last total in `incidents`, or his laps' count at the line when it never rose in the recording.
  WITH counted AS (
    SELECT s.recording, s.subsession_id, s.session_num, MAX(
      COALESCE((SELECT MAX(i.total) FROM incidents i WHERE i.recording = s.recording AND i.subsession_id = s.subsession_id
        AND i.session_num = s.session_num), -1),
      COALESCE((SELECT MAX(l.incidents) FROM laps l JOIN events e ON e.recording = l.recording AND e.subsession_id = l.subsession_id
        WHERE l.recording = s.recording AND l.subsession_id = s.subsession_id AND l.session_num = s.session_num
        AND l.car_idx = e.my_car_idx), -1)) AS n
    FROM sessions s)
  UPDATE sessions AS s SET incidents = c.n
  FROM counted c
  WHERE c.recording = s.recording AND c.subsession_id = s.subsession_id AND c.session_num = s.session_num
    AND c.n >= 0 AND (s.incidents IS NULL OR s.incidents < c.n);
  ```

### Stop cost leftovers

- **Stop cost leftovers** (parked by him 12-25, "saved for later"; 12-19, Claude's flag from the Ricard pit test; the main fix, timing the loss between braking
  points, is in the [archive](../backlog-done.md)): stops he sat in for minutes in practice read short (the Glen 12-15, 189 s
  stopped, 4.8 s lane). Check whether it still happens and whether it moves the briefing's lane time. (The two oval stops
  that read 0.0 s are gone, checked 12-23.)
