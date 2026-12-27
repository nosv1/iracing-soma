# Race database

**What:** every recorded race, kept for future strategy (his rule, 12-10: "any data we get from a race, we need to
try to save that data to use in future races"). One SQLite file, `history/races.db` (gitignored, like the
recordings). Open it with any SQLite tool, or `python -c "import sqlite3; ..."`.

**How it fills:** from the recordings, so the history goes back to the first one (10-14).

- **Every start of Soma:** recordings not yet read are read in the background. The one being written is skipped,
  as is anything written in the last 2 minutes. Tonight's race goes in the next time Soma starts.
- **By hand:** `dotnet run --project src/Soma.App -c Release -- --build-db` reads what's new and prints the
  counts.

When the builder changes what it writes, `RaceDb.BuilderVersion` goes up and every recording is read again.
Every insert names its columns (`RaceDbSchema`'s `RowTable` lists, checked against a new database by a test), so an
older Soma still writes to a database with a column more (12-27: the builder-13 copy, swapped in before its code was
published, failed every write of the builder-12 Soma). Still: put a rebuilt copy in only with its build published.

**Code:** `Soma.Core/RaceDb/`, which is pure: frames in, rows out.

- `RaceLogBuilder` handles sessions and events.
- `CarTrack` handles one car's laps and stops.
- `RaceLogParts` handles his stop details and the conditions.
- `RaceLogSummary` handles results and iRating.
- `RaceDbYaml` reads the YAML.

`Soma.App/RaceDb*.cs` writes the SQLite. Tests are in `RaceDbTests.cs`.

## Tables

Times are in seconds, temperatures in °C and fuel in litres. NULL means not known. Every table has `recording`,
`subsession_id` (the server) and `session_num`. A session is all three: one recording can hold two servers with the same
session number (20261208-213203 raced two, both session 2; the briefing mixed their laps until 12-27). `session_time_s` style times are iRacing's `SessionTime`, which
restarts each session.

| Table | One row per | Holds |
| --- | --- | --- |
| `events` | server (practice, qualifying and race share one) | track, config, category, car, his car index, fuel tank size, when, whether it was official (iRating and safety rating count; builder 13); `offline` = 1 for an offline test drive (no server, `subsession_id` 0): leave it out of race questions, keep it for driving ones like the call windows |
| `sessions` | session he was in | type, length, weather type and skies, air and track temperature (start and end), wetness, declared wet, his fuel start and end, grid, finish (overall and class), laps, best lap, the class's best lap, his incidents (the count Soma saw; iRacing's results only when they say more, 12-26), how it ended (iRacing's, so "Running" when he left before the results posted), green and caution laps, field size, SoF, his iRating, the iRating line, the estimated change |
| `drivers` | driver per session | who, iRating, licence (iRacing's for the event's category, "A 3.45"; builder 13), class, car, grid, finish, laps, best lap, incidents, how it ended: iRacing's results as they were, so incidents are 0 for every car, his too, until iRacing posts them, mostly after the recording ends |
| `laps` | lap of **every** car | lap time (iRacing's, or Soma's from the crossings), position, caution, pit road, stint lap (laps since leaving pit road), conditions; his fuel and incidents at the line, and whether he's on wet tyres (builder 9) |
| `stops` | trip down pit road, every car | lap, lane time, time stopped, caution, driven in or towed; **loss** and **drive-through** (green stops); his fuel added, tyres changed (a set count rising or an odometer reset, builder 9), repair and optional repair time on offer and optional done before he left (9), tread left per tyre as reported in the box (none for a drive-through, 9) |
| `incidents` | time his count went up | when, lap, where on the lap (0–1), how many |
| `flags` | per-car flag turning on | black (a penalty), disqualify, meatball, furled |
| `track_bins` | 1/400 of the lap, per session | his clean laps through it, and how many were calm there at each flat-out yaw limit (`calm_10` … `calm_17`, °/s): the call windows ([backlog](../backlog.md), straights) |
| `section_marks` | timing line used, per session | his laps on track that session, and on this line how many of his long flat-out runs (4 s or more at 95 % throttle) ended and how many times his brake went on: a track's sections are found from these summed over all its sessions (builder 8, 12-20) |
| `lap_lines` | timing line crossed, his car | when he crossed it, the lap (the out lap is 0), and whether under caution or on pit road: any stretch of the lap is timed from these, so moving a section never reads the recordings again (builder 8) |

The view `track_sessions` is `sessions` with the track and car attached.

**His rating history** (12-27, his: "can I reach 2000?" should be a query). The view `rating_history` has one row per event he
drove on a server, in order: category, track, car, official, his iRating and licence (safety rating split out) as it began,
the race's line, his class finish and the estimated change (official races only), and `irating_next`, his iRating at the next
event in that category: the real result when nothing in between went unrecorded. An event read from two recordings (Soma
restarted mid-event) is one row. `irating_by_category` sums it per category: events, official races, how many at or ahead of
the line, first, peak and now (the last event plus its estimate), latest licence. Only what Soma recorded.

## The numbers that need his eye

- **Timing lines** (his, 12-20: "braking markers are spaced every 50 meters, so plus or minus 50 meters is ideal, so then
  your lines can be every 25 meters"): every 25 m round the lap (Ricard 230, Lanier 20, the Nürburgring 24h 1,007), line
  0 at the line. A crossing is timed between frames, so the spacing sets where a cut or braking point can sit, not how
  exact a time is. Faster than 150 m/s between frames is a tow, not driving.
- **Sections** (his, 12-19 and 12-20): one set per track, his edited on the Track tab or Soma's picks. Soma cuts a line
  before the earliest braking within 50 m back and 150 m on from where his long flat-out runs end, where they end on half
  his laps at the track (ends within 50 m are one place); never at the line. The Debrief times them from `lap_lines`.

- **Loss** (his rule, 12-19, builder version 5) = the time through the **pit stretch**, from his last braking point
  before pit road to his first braking point after it, minus the car's median green pass through the same stretch.
  Braking points are where his brake goes on, used 3 times or more that session; the stretch always holds all of pit
  road. Was: the laps a stop touched against median green laps, which a broken in or out lap ruined (Ricard read 150 s;
  now 29 s of lane). That includes braking for pit entry and getting back up to speed. **Drive-through** = loss − time
  stopped.
  - Green stops only. Under caution a stop costs places, not seconds.
  - Pocono 12-09, 9 green stops across the field: loss about 36 s, drive-through about 28 s. Does that match
    what he's seen?
- **Lap times:** 94 % are iRacing's own; the rest come from the line crossings. iRacing's times include laps it
  later invalidates (off track), so a best lap here can beat the official best (Bugatti 12-08: 89.22 here, 89.58
  official).
- **A few junk laps:** partial laps from a crossing in pit lane (notes 10-18: a pit-lane start ticks the lap
  count), e.g. a 6.6 s lap at South Boston. Filter laps under about 60 % of the session's median.
- **Road-course losses are mostly repair stops** (Tsukuba 282 s); the drive-through column is the cleaner number
  there. Most tracks have 1–4 stops so far, Pocono has 10.
- **Wear:** iRacing reports tread only in the pit stall, and not at every stop (Pocono 12-09: the lap-75 stop
  shows the lap-70 numbers).
- **Caution laps:** iRacing's caution bits, or the pace car on track while racing. Pocono 12-09: 52 of 87 laps,
  8 cautions of about 340 s each in the transcript.
- **Grid:** positions at the first racing frame.

## Questions it can answer now

```sql
-- What a stop costs at a track (green stops, driven in)
SELECT e.track, COUNT(*), ROUND(AVG(s.loss_s),1) loss, ROUND(AVG(s.drive_through_s),1) drive_through
FROM stops s JOIN events e USING (recording, subsession_id)
WHERE s.from_track = 1 AND s.loss_s IS NOT NULL GROUP BY e.track;

-- His fuel per green lap, by track and car
SELECT e.track, e.car, ROUND(AVG(a.fuel_l - b.fuel_l),2) per_lap
FROM laps a JOIN laps b ON b.recording = a.recording AND b.subsession_id = a.subsession_id
  AND b.session_num = a.session_num AND b.car_idx = a.car_idx AND b.lap = a.lap + 1
JOIN events e ON e.recording = a.recording AND e.subsession_id = a.subsession_id
WHERE a.car_idx = e.my_car_idx AND b.caution = 0 AND b.pit_road = 0 GROUP BY e.track, e.car;

-- Can he reach 2000? Where each category stands
SELECT * FROM irating_by_category;

-- Has a rival moved? Anyone's iRating and licence over time (user_id from drivers)
SELECT e.started_utc, e.category, d.name, d.irating, d.licence FROM drivers d JOIN events e USING (recording, subsession_id)
WHERE d.user_id = 123456 GROUP BY e.subsession_id ORDER BY e.recording;

-- Where his incidents happen
SELECT e.track, ROUND(i.lap_pct, 2) spot, SUM(i.added) FROM incidents i JOIN events e USING (recording, subsession_id)
GROUP BY e.track, spot ORDER BY 3 DESC;
```

Not in it yet: practice burn carried into a race (that's the pre-race readiness item), the pit exit Soma learns
live, and a page to see it in the app (Prep, after his review).
