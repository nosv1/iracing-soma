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
- **Where your iRating settles**: each category's level from your own finishes
- **Strategies in the race**: your plan against what you did; what the field ran, pace-adjusted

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

### Where your iRating settles

- **Where your iRating settles** (12-27, his: "how can we project a peak?"; not yet, idea noted). A category's level is the
  rating at which his recorded official finishes would net zero change, using iRacing's formula (IRating.ChangeAt with his
  rating swapped for a trial one, then a bounded search for the zero). It's where his rating heads, and a peak is a good
  run above it. Explainer with his races and a simulation (artifact "Where iRating settles",
  claude.ai/artifact/5vtVX5BwpBJZC9GMYcYLJo). First numbers, 71 official races, unweighted: sports car level 1872 (now
  ~1905, peak 1994): his 2000 needs fewer bad races, not more pace, though he finishes ahead of 1850-2150 drivers 53% of
  the time and is within 0.06 s on best lap. Oval 1778 (now ~1681), still climbing. Formula 2529 (now ~1793), only 14
  races, mostly strong F4 fields. Simulated wander around the level is about ±65. Open, his: whether recent races count
  more (his skill changes); finish-based level or head-to-head against drivers near the target; whether Soma keeps it as a
  saved view beside irating_by_category, or says it somewhere.

### Strategies in the race

- **What the field ran** (12-29, his: "the debrief should show the best times for each strategy ... what were the
  unique strategies?"; "those strategy breakdowns from a race should be shown in Soma debrief page"). Every car of his class
  grouped by its stops: how many, each one **green or caution** (his pick over lap bands). Each strategy's time **pace-adjusted
  (his)**: what it gives at his own median green lap; the best two real finishers in it under that. races.db has the other
  cars' stop laps and stop lengths only, no litres or tyres. Motegi 12-29 (`20261229-190919`): 19 of 23 one caution stop (lap
  26), Holland and him green + caution, Woodmansee two caution stops (25, 30).
  **His sign-off (12-29):** strategy time = the race's laps at his median green lap + each stop's loss. A green stop: the car's in
  and out laps (races.db's pit laps) minus two of its own median green laps. A caution stop: against the caution laps of the cars
  that didn't stop. **Found trying it on Motegi, so not built:** caution laps of one number are far apart in time (lap 27 ran
  114 to 288 s across the field), so the comparison has to be by the clock (the 2 laps from its in lap's start against the cars
  that stayed out over the same 2 laps). And under the lap 26 caution **every car of his class stopped**: 21 of 22 caution stops
  have no car to price against. What did price: his green stop 49.4 s, Holland's 64.2 s; Woodmansee's second caution stop
  -9.4 s against 21 cars (bunching behind the pace car, not a gain). **Open, his:** a caution stop that nobody stayed out for.
  Claude's lean: price it by its time in the pit lane against the class's median at that caution (a stop everyone made costs
  nothing; a slow stop or one made alone costs its extra).

- **Planned strategy against what you did** (12-27, his: "debrief page should have planned strat and performed strat"; his
  pick, option 1 of 3). The Debrief shows the plan at the green beside the stops he made, with each re-plan marked at the stop
  that caused it. Road America 12-27: planned "Full tanks, 3 stops, laps 25, 50 and 75, tyres at 25 and 50"; made 4: lap 18
  (74 L, tyres, 42 s repair), lap 27 (tyres, 179 s repair), lap 43 (fuel), lap 68 (fuel); re-plans after each ("This stint
  will be 52 minutes, box up to 6 laps early"). The Stops table already has what he did. The plan isn't stored: only its
  spoken line in the log ("strategy: FullThenEvenSpare, confirmed" and "Plan: ..."). Store it in races.db from the next race
  (the plan and each re-plan, with the lap), saved against that race's session as Soma says it, so the Debrief knows the
  race's plan with nothing to pick (his, 12-27: "the debrief should know the race plan"). No backfill of older races (his,
  12-27: "not too worried about old races right now"). Layout (his, 12-27): "we might
  need to see both": a planned column in the Stops table, and the done strategy laid over the briefing's planned bars ("cool,
  but I'm not sure how that's going to look"). Decided on the mockup (his and Claude's pick, 12-27):
  one bar with the plan faded behind, his stops as solid marks (repairs amber), Soma's re-plans dashed with their spoken
  line; under it the Stops table with a Planned column and laps off the plan. Labels stack a row each: with many stops,
  shorter labels and the rest in a hover tip. Mockup: https://claude.ai/artifact/KE893TKqafanwUHFJYM6FG

### A race view in the Debrief

- **Partly built 12-25:** his laps against any one driver of his class. Left: everyone at once, stops, tyres, traffic.
- **A race view in the Debrief** (12-23, his: "this debrief page is mainly a personal view of the race, but im curious on a
  race view too, like what did everyone else do, when did they pit, time lost with traffic, anyone take tires? etc";
  thoughts for later). races.db already has every car's laps and stops; "did they take tyres" ([Tyres](tyres.md)) is
  worked out on the 12-15 Glen race, and positions in a pit cycle is in the same place. Time lost in traffic needs a rule
  (a lap within some gap of the car ahead against the car's own clear laps). Content and layout his.
