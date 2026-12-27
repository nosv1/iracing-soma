# Debrief and recordings

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Practice debrief**: where the time is, corner by corner
- **Where the time goes, across the week**: the same corners over every session
- **Facts view after a session**: what Soma said, what it held, and why
- **Class leaderboard and cars that didn't run the race**: retirements skew your rank
- **Name races by what they were**: "IMSA 2 h 40", not the date
- **Recordings a person can read**: folders that say what they are; CSV export
- **IMSA 2 h 40 at the Glen**: its own list
- **Proximity per lap**: a traffic lap from a clean one
- **A rebuild of races.db in about a minute**: 5.6 minutes now
- **A People tab**: everyone you've raced
- **Rating history**: everyone's iRating and licence, every session, so questions like "can I reach 2000?" are a query

Parked:

- **A race view in the Debrief**: what everyone else did

## Full text

### Practice debrief

- **Practice debrief** (12-13, his, "something to explore later"): after practice, his telemetry laid out against his
  best laps (speed, braking, throttle, line by corner; sectors), to see where the time is. Pairs with the mechanic.
  **12-18, his:** a practice session breakdown too: fuel, tyres, laps and so on (what the session gave: laps run and
  which were clean, pace, fuel per lap, tyre sets and wear, stops), to see in one place. Content and layout his to design.
  **12-18, his, after a one-off page for the Glen practice** (https://claude.ai/artifact/9pLxCANEA5L2isRWwJ3egs): not a
  written-up page, a **Debrief tab that fills in from races.db, with a session picker** (any session, practice first).
  **Test drives included** (his: league races give the session details, but practising for them is a test drive).
  **12-19, his:** "the motivation to practice is believing there is time on the table; practice debrief should show
  hints of life in areas to improve." First try, a scratch script on his two Ricard test drives (12-17, 12-18): his best
  lap against his best of each corner, from any lap. 24 equal segments said 1.4 s, but neighbours trade time; summed per
  corner it's 0.66 s, mostly three corners. Brake points matched within about 10 m on every lap; the quicker corners
  carried 5 to 7 km/h more minimum speed. So a corner's line could read: time behind his own best there, and what that
  lap did differently (minimum speed, brake point, throttle). **His, same day:** name sections by turn number (his
  saved turns), and cut them at the end of long flat-out runs, since a corner's exit sets the straight after it. Tried:
  flat out = throttle ≥ 95 % for ≥ 4 s, cut 30 m before the earliest braking of any lap (my picks, settings later).
  Ricard: T1-T2, T3-T7, T8-T9, T10-T11, T12-T13, T14-T15; gains 0.12, 0.17, 0.13, 0.12, 0.07, 0.00 = 2:02.04.
  **Built 12-19/12-20:** sections per track (his edited on the Track tab, else Soma's picks from every session there),
  never cut at the line, timed from his line crossings (25 m apart); the Debrief's Sections table with each run's 2 %
  windows. Not built yet: the corner line (time behind his best there, and what that lap did differently), and a
  theoretical best from the sections.
  **12-19, his:** the Debrief's Incidents panel names where each place is by turn number or straight (his saved turns),
  not metres from the line (`incidentsTable` in `debrief.js`, the "From the line" column and the strip's tooltips).
  In a turn: "T3". On a straight, by the nearer end (his): "exit of T3" if closer to T3, else "entry to T4". **Built 12-23:** a
  turn is within 100 m of its marker (Claude's number).

### Where the time goes, across the week

- **Where the time goes, across the week** (12-23, his: "visualize where im slowest and what to focus on driving and setup
  wise as we go through the week and notice what's losing me the most time"). His thought: the slowest corners likely
  have the most spread, since the time through them is large. The Debrief has sections per track and his time in each;
  this is the same sections across every session at the track, his best and typical in each, and which one gives the
  most back. Pairs with the practice debrief's corner line (this page).

### Facts view after a session

- **Facts view after a session** (12-18, his: "need a post session view of the facts generated, then need to see what
  the strategist filters out with reason"; proof, every hat; decision: does Soma's picture match the session he drove,
  and is the strategist's filter right). In the Debrief: every fact Soma produced on a timeline, and for each one said
  or held, and why. First version before the strategist exists: the scheduler's reasons are already in the log ("cut
  off by the spotter", "queue full, dropped", "dropped after 5000 ms waiting"). The strategist's filter then adds its
  own reason ("held: P4 out of reach before the flag"). This makes the Debrief the page where Soma shows its work.

### Class leaderboard and cars that didn't run the race

- **Class leaderboard and cars that didn't run the race** (12-23, his: "my pace was P14 based on this, but minus 4 for the
  folks that didn't do the whole race"): his typical ranks among every car with laps, retirements included. Mark or set
  apart the cars with far fewer laps; his call which.

### Name races by what they were

- **Name races by what they were** (12-20, his: "we need to start naming these races based off the actual, like, what was
  the race, not the date ... It was an IMSA 2 hour 40 race, man"). Series and length first, then track, then date: "IMSA
  2 h 40 · Watkins Glen Classic Boot · Sun, Dec 20". In the Debrief's session picker (today "Sun, Dec 20, 08:03 AM · Race ·
  Watkins Glen ..."), the Briefing, the archive's folders (`mercedes-amg-gt3-2020-series-419`) and debrief docs. iRacing
  gives only the series' number (419), not its name, so a name is typed once per series and kept in the settings; until
  then "Series 419". The length is already in races.db. races.db holds about 17 series. A league race has series 0: its name
  comes from him too. His to decide: does Soma ask for the name when it sees a new series, or is it a list he fills in?

### Recordings a person can read

- **Recordings a person can read** (12-18, his; the data, see [mission](../wiki/mission.md#the-data)): decision: which
  session to open, here or in a spreadsheet. A recording's folder (or the manifest) says what it was: date, kind (race,
  practice, qualifying, test drive, offline), event, track, car, laps. Folders are start times only now. Then a plain
  export (CSV) of a session's laps and stops. Naming and fields his to pick.

### IMSA 2 h 40 at the Glen

- **IMSA 2 h 40 at the Glen, 12-20: its own list**, his asks and what the recording shows, in
  [debriefs/imsa-2h40-glen-2026-12-20.md](../debriefs/imsa-2h40-glen-2026-12-20.md). Work from there and tick items off there.

### Proximity per lap

- **Proximity per lap in the race database** (12-10, his: to tell a traffic lap from a clean one when reading
  fuel burn). Per lap of every car: share of the lap spent within 0.5 s of a car ahead and of a car behind (from
  `CarIdxEstTime` gaps each frame), so the draft and traffic separate from mistakes. Today only the gap at the
  line exists (fuel report: https://claude.ai/artifact/3LmnPj3guhfpAA8cjeBWi2).
  His refinement (12-10): direction matters. Close cars **ahead** = traffic (saving forced on him, or the draft);
  close cars **behind** with no one ahead = any saving was his choice. Keep the gap signed (+ ahead, - behind)
  or as two columns, so a slow lap can be read as traffic, chosen saving, or a mistake.
  His column (12-10): **share of the lap spent behind a driver** (0–1, by lap distance), and the same for a driver
  close behind. A share reads the same at every track and lap length, where seconds don't. Per frame (10 Hz),
  for every car: is a car within the gap ahead (by `CarIdxEstTime`), and how far did the lap advance. Gap a
  setting: **attacking range, 0.5 s** (his, 12-10: inside it the car ahead changes his inputs, on a road course
  or an oval; at 1 s on a road course he is still pushing, and on the tail is about 0.3 s). A car in the pits
  doesn't count.
  On ovals a car ahead is also the **draft** (12-10, his): faster at the same fuel when flat out, and less fuel
  where he can lift (Pocono: 0.1 L a lap less). A slow lap at the same fuel there means the tow was lost, not saved.

### A rebuild of races.db in about a minute

- **A rebuild of races.db in about a minute** (12-19, his: "17 minutes is insane"): recordings now read in parallel
  (5.6 min for 91). Next: read only the fields the builder uses from each frame (UTF-8 bytes straight to the JSON reader,
  not a string per line), likely several times faster again.

### A People tab

- **A People tab** (Claude, 12-08): everyone he's raced, how often, how he finished against them.

### Rating history

- **Rating history** (12-27, his: "can I reach 2000?" should be easy to answer next time, and future proof; store everyone's,
  not just his). races.db has each session's category (events.category) and everyone's iRating, but no licence and no real
  iRating after a race. Store, every session of any type: his and every driver's licence (iRacing's LicString for that
  session's category, "A 3.45"), beside the iRating already there. Every race: his iRating before and after, "after" being
  the estimate until his next start in that category shows the real number (which also checks the estimator). Questions
  then become queries: can I reach 2000, is my oval safety rating sliding, which car gains most, how has a rival moved. One
  saved view per category (races, first / peak / now, how often he finished at or ahead of the iRating line, latest
  licence) as the first of them. Builder 12→13 is a full re-read: rebuild a copy, warn him first, never while he races.
  Limit: only races Soma recorded; iRacing's data service has the full history but isn't available now (his, 12-27), so
  it's parked. Found on the way: Talladega 12-25 recordings 111653 and 120245 are the same race (identical rows); 5 races
  have no results (WG 12-14 x2, Ricard 12-19 and 12-22, Motegi 12-25).

### A race view in the Debrief

- **Partly built 12-25:** his laps against any one driver of his class. Left: everyone at once, stops, tyres, traffic.
- **A race view in the Debrief** (12-23, his: "this debrief page is mainly a personal view of the race, but im curious on a
  race view too, like what did everyone else do, when did they pit, time lost with traffic, anyone take tires? etc";
  thoughts for later). races.db already has every car's laps and stops; "did they take tyres" ([Tyres](tyres.md)) is
  worked out on the 12-15 Glen race, and positions in a pit cycle is in the same place. Time lost in traffic needs a rule
  (a lap within some gap of the car ahead against the car's own clear laps). Content and layout his.
