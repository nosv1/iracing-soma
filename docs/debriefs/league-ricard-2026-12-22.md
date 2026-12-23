# Debrief: league race, Paul Ricard

2026-12-22, league 8158 (hosted, not official), multiclass (GTP and GT3), Circuit Paul Ricard GP (track 606), Mercedes GT3
(car 156), 70 min, dry. **Class P7 to P9 (P16 overall), 45 laps, 14x.** Recording `20261222-191902` (practice, qualifying
and race in one), now in the archive (`OneDrive\Soma shares\road\mercedes-amg-gt3-2020-hosted\`, `frames.txt.gz`). Release
build of 12-21 20:09.

**His** = what he asked for after the race. **Recording** = what the data shows (Claude's read). **Open** = his to decide.
Each fix starts as a test from the recording. Tick an item here when it's merged.

## The race

Session time in seconds, race session. Positions are class positions at the line.

| Lap | Time (s) | What |
| --- | --- | --- |
| 1 | 317 | Green, class P7 (qualified P7, 1.5 s off P1). Full tanks, 84.8 L; plan "one stop, lap 23, fuel only" |
| 6 | 1006 | Off track, 1x |
| 11 | 1581 | Loss of control, 3x; the lap about 7 s slow, P7 to P11 |
| 17 | 2348 | Off track, 4x; the lap about 7 s slow |
| 21 | 2828 | "Fuel window open, box by lap 23". iRacing's autofill had 71 L set (since lap 6) |
| 21 | 2928 | He sets 73 L himself and boxes to undercut the car ahead, class P10 |
| 21 to 22 | 2941 to 3012 | Stop: 29.5 s in the box, fuel only, filled to 84.8 L. Out P18 |
| 24 to 39 | 3343 to 5246 | 10 of his 14x: off tracks, one or two a lap at times |
| 27 | 3637 | Back to P10 as the others stop; P9 from lap 36 |
| 44 | 5826 | The GTP leader takes the checkered; his time remaining jumps from 0 to 174.6 s |
| 44 | 5891 | "Box this lap, fuel only, add 9 litres", past pit entry, on his last lap |
| 45 | 5901 | Flag, class P9 (P16 overall), 2.8 L left |

## A. Bugs: the fix is clear

- [ ] **A1. "Box this lap" on the last lap.** Recording: he started lap 44 with 6.3 L, and a lap burns 3.55 L; he finished
  with 2.8 L. When the overall leader took the checkered (5826 s), iRacing's `SessionState` went to Checkered and
  `SessionTimeRemain` jumped from 0 to 174.6 s, then counted down: iRacing's own clock for the end of the race, not race
  time. `Session.LeaderLaps` read it as 174 s of racing still to go, so "Short, box" with 9 L. `BoxAhead` only checks his own
  checkered flag (`SessionFlags.Checkered`), which came 0.3 s after the call. Fix: once the session's state is Checkered,
  the lap he's on is his last, and `SessionTimeRemain` isn't race time. Where else: four more places read that clock
  (`Session.cs:232`, `Incidents.cs:188`, `GridWatch`, the race milestones in `Player`); check each.
- [ ] **A2. "Off track" late.** His: "off track needs to be cached? idk sometimes seems delayed". Recording: 3.3 s from
  iRacing's count to the voice, every one checked (laps 6, 17, 24, 31). iRacing isn't slow: the count moves within 0.5 s
  of the wheels leaving the track. Soma waits 2.0 s for the count to settle (`IncidentWatch.SettleS`: a 4x can arrive as 1,
  then 2, then 4; 12-08), then takes 1.4 s to render the line, which isn't rendered ahead like the countdowns and rejoin
  lines. Fix: render "Off track / Loss of control / Contact, you're at Nx" ahead (about 1.4 s back).
  **Open:** the 2.0 s wait. Shorter risks "Off track" and then "Loss of control" for one moment. Tonight's 3x came in one
  step; the recordings could say how far apart the steps of one incident come. If it changes, it's a setting.

## B. The fuel window sets the service (his)

- [ ] **B1. Every lap of the window, the stop ready.** His: "when fuel window opens, every one of those laps needs to have
  the fuel service ready to go, expect driver to come in, do not have to say box tho, just fuel window open and set the
  fuel service as if i was going to pit". Recording: Soma set nothing at the window (only a box call sets the service,
  `Pipeline.SetService`). Autofill had 71 L set. With 9.8 L in the tank that's 80.8 L for the 23 laps he had left; at
  3.55 L a lap they need about 81.7 L, so about 1 L short, before any reserve. He set 73 L, got a full tank, and finished
  with 2.8 L: his call was right.
  Build: from the window's line to the box-by lap, each line sets what the box call would set that lap (the stop's fill
  and the plan's tyres), silently; the window call is said as now.
  **Open:** (1) is that the fill he wants (the box call's: to the end plus his reserve, capped by the tank)? (2) If he
  changes the fuel himself in the window, does Soma leave it alone from then on (Claude's lean: yes, or it fights him every
  lap)? (3) A human test: autofill on, does Soma's fill win each lap (it did at a box call, 12-19)?

## C. Qualifying: how much time he's safe by (his)

- [ ] **C1.** His: "for qualifying need to know how much time im safe by when leaving the pits and on spot 2 call and maybe
  on the line if it's changed from expected significantly". Builds on the 12-14 backlog item ("clear by 30 seconds": the
  time to spare to start his last lap, each lap of the run). Places: leaving the pits, at radio call 2, and at the line only
  when it moved.
  **Open:** safe by what (time left at the line when his planned laps are done, or before the flag for his last lap), and
  how much is "significantly" (a setting either way).

## D. Later (his, not designed)

- [ ] **D1. Who's pitting, who took tyres, who he's racing.** His: "eventually we need to be smart about making me aware of
  who's pitting or if anyone's taking tires, or who im racing". The backlog has reading who took tyres and positions in a
  pit cycle; these join them.
- [ ] **D2. The grid gets talkative.** His: "the grid gets talkative sometimes like with race briefing for the league, and
  then also soma, not sure yet how to handle that". Tonight on the grid Soma said the plan, the field, the iRating line and
  the gridding countdown (14 lines in 2 minutes). **Open:** how to handle it (his "not sure yet").

## E. From the recording (Claude's read, for him to look at)

- **The second stint.** At the same fuel, his laps were about 1.5 s slower after the stop: laps 4 to 6 (72 to 65 L)
  123.9 to 124.4 s, laps 26 to 28 (71 to 63 L) 125.0 to 126.0 s. The stop was fuel only, so the tyres were 22 laps old at
  the stop and 45 at the flag; 10 of his 14x came in that stint. Whether 4 tyres would have paid (23 laps at about 1.5 s
  against the tyre change) is open; tyre falloff isn't measured yet (backlog).
- **iRating in a league race.** The grid said "P16 or better gains iRating", and the passing calls said "plus 80 iRating
  available". iRacing doesn't change iRating in a hosted or league race. The expected-position goal (rank by iRating) still
  means something there; the word "iRating" in the calls doesn't. **Open:** his call on wording for league races.
- **Three gap calls on the last lap** (21:41:38 to 21:41:59, "Gap to the P6 to P7 group ahead", then P5 to P6, then P4 to
  P5), after the leader's checkered. Probably A1's cause (the session's state changed); not looked into.
- **Practice and qualifying:** practice best 2:03.87, 5x; qualifying 2:02.88, P7, 1.5 s off P1, 4x and two invalid laps,
  down to P17 before his last run brought him back to P6, then P7. Race best 2:03.56.
