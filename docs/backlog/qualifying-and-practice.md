# Qualifying and practice

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Qualifying, his flags from the Glen AI run**: leave ahead of the first car; the setup's fuel cap
- **Qualifying pack**: when to leave the box to miss it
- **Qualifying with no valid lap**: say something at the end
- **Practice calls**: every lap, best lap, best sector
- **Sectors and theoretical best**: races.db needs sectors first
- **Practice programme**: a race to work toward, set up ahead
- **Run plan display**: one line that opens to its steps
- **Minimum speeds, next**: by section, and which lap they're against

Parked:

- **A new plan when the out lap goes wrong**: new window, fuel and laps after a spin
- **Last chance to pit in qualifying**: a thought, not to build
- **Race prep and practice**: what Soma does outside the race

## Full text

### Qualifying, his flags from the Glen AI run

- **Qualifying, his flags from the Glen AI run (12-14):** "clear by 30 seconds" (spare time to start his last lap) each lap of the run; leaving ahead of the first car beats the
  leave-by time (old league: no overtaking in qualifying, so the biggest gap and always on a hot lap); quali fuel can be
  capped by the setup (17 L failed tech, the splitter too low). The out lap's 20 s was his start at the end of pit lane
  (AI qualifying), not the model: keep it.

### Qualifying pack

- **Qualifying pack** (his sheet's rows, his cell notes): pack length = drivers × 3 s. "Exit no earlier than" =
  the session's start − the pack's length: red means leave after it, or run fewer laps. Pack interference +0 = when
  the leader starts the lap he exits on; −1 = the leader's next lap after he exits; red risks catching the pack but
  avoids being passed by its leader, green is after the pack. Optimal box exit: the pack's time when the pack would be
  going through at the last possible moment (come out ahead of them), else exit-before; + pit DT + buffer. Field
  size from the session live.

### Qualifying with no valid lap

- **Qualifying with no valid lap** (12-13, his "backlog it"): when every timed lap had an incident, iRacing posts no time
  and Soma now says no "Qualified P…" at the end (12-08 19:47, three invalid laps). Say something there ("No time, you
  start from the back")? Also his to word: "Invalid lap, still P4" (my placeholder) on branch `claude/project-thread-v54ibx`.

### Practice calls

- **Practice calls** (12-13, his): every lap's time; best lap; best sector. Sectors aren't in iRacing's telemetry:
  split by lap distance (his choice of split points, per track, or iRacing's own `SplitTimeInfo` from the session info).
  Goal (his): replace the HUD's optimal-sectors box, and ideally the delta bar (less immersive). A new best lap that
  was slow in a sector says so: "Personal best, 2 tenths slow in sector 1" (margin a setting), so he knows the
  theoretical best. Test drives can have a reference car: its sector times are a target too. Unchecked: the 12-13 test drive `20261213-144308` has only his car in telemetry and the session info; record a run with the reference car on to see if iRacing exposes it.

### Sectors and theoretical best

- **Theoretical best** in "Lap pace" (his ask; again 12-29 at Motegi: "we need a theoretical best in the debrief"): the sum of his best sectors on valid green laps. Needs sectors in
  races.db: iRacing's split points (`SplitTimeInfo`, my lean) or his per track (his call, open), crossing times
  interpolated between 10 Hz frames; a rebuild of races.db. Same data as the practice calls' best sector (Practice calls).
- **Sectors** (12-11, from the Nordschleife paper; his: "we're not tracking sectors yet"): lap times per sector,
  for the lap-time model per sector (fuel and tyre effects differ by sector) and maybe sector calls.

### Practice programme

- **Practice programme** (12-12): a race coming up, created ahead of the session (track, car, lengths), that practice at
  that track and car works toward, since an official practice doesn't carry the race's length. The briefing tab and
  "Practice: what's known" are most of it already.

### Run plan display

- **Run plan display** (12-19, his: "a chunk of text"; not built): Claude's pick, one line that opens to its steps
  (as the evidence rows do), then later a live checklist
  that ticks runs off as Soma sees them ("Run 1 ✓ 85 L, 3 laps · Run 2: waiting for about 22 L").

### Minimum speeds, next

- **Minimum speeds, next** (12-28, his, after the first drive with them: Motegi test drive `20261228-170539`, 225 lines in
  75 min). "Useful"; "encouraging to hear turn whatever faster"; with the ghost car and iRacing's sector delta, "all of it
  combined helped me get a picture in my head". Not too late at most exits (lines took 1.2 s to render, median; up to 2.5).
  **Open, his:** by section instead of by turn (his voice note 17:19: how would it sound?; at the merge, 12-28: by turn
  merges "with expectation to change it to per section later"). Which lap it's against: his best
  green lap this session, but he couldn't tell, nor why a turn was silent (within 3 km/h, an off, or the out lap); and the
  ghost car (iRacing's best) was ahead on a "faster" exit: another reference lap, or time lost before the turn. How it works:
  [wiki](../wiki/engineer-calls.md#minimum-speeds-in-practice-12-28).

### A new plan when the out lap goes wrong

- **Qualifying, a new plan when the out lap goes wrong (12-25, his, Motegi AI qualifying `20261225-091150`; for later):** "if I
  need to go back to pits, I need to know the new window, the new fuel rate, or the new fuel level". What happened: a plan of 5
  laps, window end 5:00 on the clock; "Go now", "Safe by 17 seconds", then a spin and back to the box. Out again, Soma still
  held him to the 5 laps: "One lap short: push, or drop a lap", three times. Open, his: does it drop to the laps that still
  fit by itself, or offer them; is it said in the box; the fuel for the shorter run, or leave what's in.

### Last chance to pit in qualifying

- **Last chance to pit in qualifying** (12-23, his; "an extravagant scenario"). Lap-count qualifying gets "safe by" too, or
  instead: when he can no longer pit and still get a lap in. His case: out on track he finds it's wet; past some time it's
  too late to come in and change tyres. That moment = the rest of the out lap + the stop + pit exit, before the last lap
  must start; a lap-count qualifying must finish its lap before the clock ends, so the timed lap counts too.

### Race prep and practice

- **Race prep / practice** (12-09, later): what Soma does outside the race; his officials serve as
  practice for the endurance races.
