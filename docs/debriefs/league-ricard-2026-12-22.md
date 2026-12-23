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

- [x] **A1. "Box this lap" on the last lap.** Recording: he started lap 44 with 6.3 L, and a lap burns 3.55 L; he finished
  with 2.8 L. When the overall leader took the checkered (5826 s), iRacing's `SessionState` went to Checkered and
  `SessionTimeRemain` jumped from 0 to 174.6 s, then counted down: iRacing's own clock for the end of the race, not race
  time. `Session.LeaderLaps` read it as 174 s of racing still to go, so "Short, box" with 9 L. `BoxAhead` only checks his own
  checkered flag (`SessionFlags.Checkered`), which came 0.3 s after the call. Fix: once the session's state is Checkered,
  the lap he's on is his last, and `SessionTimeRemain` isn't race time. Where else: four more places read that clock
  (`Session.cs:232`, `Incidents.cs:188`, `GridWatch`, the race milestones in `Player`); check each.
  **Built 12-23:** `Session.LeaderFinished` (the state Checkered or CoolDown in a race): his laps left are 1, the percent
  left 0; the box, fuel window and fuel calls stop; the incident budget counts the race done; What Soma said shows 0:00.
  Checked in the recording first: his own checkered flag came at 5891.1 s, so every guard on it was 65 s late. Untouched:
  `GridWatch` (gridding only); the milestones fire at his line, and the line in that window is already under his flag.
  Not looked into yet: the three gap calls on the last lap (E).
- [x] **A2. "Off track" late.** His: "off track needs to be cached? idk sometimes seems delayed". Recording: 3.3 s from
  iRacing's count to the voice, every one checked (laps 6, 17, 24, 31). iRacing isn't slow: the count moves within 0.5 s
  of the wheels leaving the track. Soma waits 2.0 s for the count to settle (`IncidentWatch.SettleS`: a 4x can arrive as 1,
  then 2, then 4; 12-08), then takes 1.4 s to render the line, which isn't rendered ahead like the countdowns and rejoin
  lines. Fix: render "Off track / Loss of control / Contact, you're at Nx" ahead (about 1.4 s back).
  **Open:** the 2.0 s wait. Shorter risks "Off track" and then "Loss of control" for one moment. Tonight's 3x came in one
  step; the recordings could say how far apart the steps of one incident come. If it changes, it's a setting.
  **Built 12-23:** the line renders from the moment the count moves, during the 2.0 s settle (`VoiceBank.Prepare`, below
  normal priority), so it's ready when the settle ends: about 2.0 s from the count to the voice, was 3.3. The settle is
  unchanged. **To hear:** the log's "rendered in" for an incident line should be near 0 ms.

- [ ] **A3. Frame drops: mostly Soma's voice rendering.** His: "some laggy moments during the race, mainly start/finish and
  back straight ... def got down to 30 frames a couple times, from 72 expected". Recording (iRacing's own `FrameRate`,
  `CpuUsageFG`, `GpuUsage`, race on track): median 72 fps, under 50 for 6.7 % of the race. The drops sit at 36 (VR
  reprojection at half rate), with iRacing's main thread over its frame budget (`CpuUsageFG` about 1.66, median 0.83) and
  the GPU not full (0.55 to 0.85): CPU-bound, not GPU, and the network was clean (channel quality 1.00 throughout).
  **56 % of Soma's renders over 300 ms came with a drop under 50 fps** (during, or 1.5 s after), against 6.4 % of random
  moments the same length. 31 of 48 drops under 45 fps after the green overlap a Soma line; most of the other 17 are laps 1
  to 3 (the field bunched up) and laps 9 to 12. They cluster just after the line (a lap's calls are rendered there) and
  around 25 % and 50 % of the lap. Kokoro runs on the CPU (`KokoroSharp.CPU`) at ONNX's default threads, which is every
  physical core (16 logical here); the clip threads are BelowNormal, the live render isn't.
  Fix to try: cap Kokoro's threads (the library references `IntraOpNumThreads`; check it takes `SessionOptions`), render at
  below-normal priority, and render more lines ahead when nothing's being said. Renders get slower, so measure both: fps
  from a recording, render times from the log. Not his call unless the renders get too slow; a human test after.

## B. The fuel window sets the service (his)

- [x] **B1. Every lap of the window, the stop ready.** His: "when fuel window opens, every one of those laps needs to have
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
  **Built 12-23** (`claude/fuel-window-service`, merged): (1) yes, the box call's fill; (2) yes, his once iRacing's pit fuel
  moves more than 1.5 L (a setting) from what it showed 2 s after Soma's set, until his stop. This race's recording showed
  autofill flickers 1 L on its own (67 / 68, 70 / 71); his change was 71 to 73. Replayed: set once, "Fuel only, add 74
  litres" at 2826.1 s (worked by hand), his from 2927.9 s. (3) is two new rows in the human test "Pit stop, end to end".

## C. Qualifying: how much time he's safe by (his)

- [x] **C1.** (built 12-23, `claude/quali-safe-by`) His: "for qualifying need to know how much time im safe by when leaving the pits and on spot 2 call and maybe
  on the line if it's changed from expected significantly". Builds on the 12-14 backlog item ("clear by 30 seconds": the
  time to spare to start his last lap, each lap of the run). Places: leaving the pits, at radio call 2, and at the line only
  when it moved.
  **His answers (12-23):** timed qualifying only: the spare to the briefing's window end (the 10:00 line), so he can build a
  gap with confidence. Safe by = clock left − window end − the time to start his last planned lap (typical lap); with
  "last lap finishes" off, to finish it. **No buffer** in safe by; leave-by keeps its buffer. Worked: lap 1:42.6, line
  10:00, starting timed lap 3 of 5 at 14:00 left: lap 5 starts at 10:34.8, "Safe by 35 seconds". At the line only when
  it moved more than a setting (5 s, Claude's default). Below zero, the fix: "One lap short: push, or drop a lap". All
  his OK ("all sounds good").

## D. Later (his, not designed)

- [ ] **D1. Who's pitting, who took tyres, who he's racing.** His: "eventually we need to be smart about making me aware of
  who's pitting or if anyone's taking tires, or who im racing". The backlog has reading who took tyres and positions in a
  pit cycle; these join them.
- [ ] **D2. The grid gets talkative.** His: "the grid gets talkative sometimes like with race briefing for the league, and
  then also soma, not sure yet how to handle that". Tonight on the grid Soma said the plan, the field, the iRating line and
  the gridding countdown (14 lines in 2 minutes). **Open:** how to handle it (his "not sure yet").

## D2. Faster class approaching, near spotter level (his)

- [ ] **D2.** His (reading this debrief): "faster class approaching needs to be a priority call, like almost spotter level".
  Today it's an engineer call said on change (`FactKind.FasterApproaching`, `Moment.OnChange`), in the engineer's queue: it
  waits behind his other lines, and when the spotter cuts it off it's said again at the next spot. Tonight's log:
  - 20:30:22.952 "Prototype approaching, 5 seconds" cut off by the spotter's "Wait"; "Loss of control, you're at 3x" went
    first, and the approach came 4.8 s later as "4 seconds".
  - 20:41:40.867 cut off by "Still there"; said again 2.6 s later as "4 seconds".
  - Said again after a cut-off, the line takes the gap at that moment ("4 seconds"), which isn't one of the marks rendered
    ahead (5, 3, 1): 1.6 to 1.7 s to render each time.
  - It does work when nothing's in the way: 20:25:28.987 cut off, said again 0.7 s later.

  What "priority" could mean (each his call): (1) ahead of any other engineer line waiting; (2) cut off by the spotter, said
  straight after it, before anything else; (3) every count rendered ahead, 1 to 5 seconds and the cluster lines; (4) it
  interrupts a long engineer line the way the spotter does; (5) in the spotter's voice. Claude's lean: (1) to (3) together.
  (4) and (5) change who talks when.

## E. From the recording (Claude's read, for him to look at)

- **The second stint.** At the same fuel, his laps were about 1.5 s slower after the stop: laps 4 to 6 (72 to 65 L)
  123.9 to 124.4 s, laps 26 to 28 (71 to 63 L) 125.0 to 126.0 s. The stop was fuel only, so the tyres were 22 laps old at
  the stop and 45 at the flag; 10 of his 14x came in that stint. Whether 4 tyres would have paid (23 laps at about 1.5 s
  against the tyre change) is open; tyre falloff isn't measured yet (backlog).
  **Tread, one set all race** (his question, 12-23: "do we not have the tire wear data from end of race?"; iRacing updates
  it only in the stall and when the car leaves the track, so twice: his lap 21 stop and 5912 s, after the flag). Percent
  left, inner / middle / outer:

  | | Lap 21 stop (22 laps on the set) | Flag (45 laps) |
  | --- | --- | --- |
  | LF | 76 / 77 / 84 | **46** / 48 / 65 |
  | RF | 79 / 81 / 87 | 53 / 57 / 75 |
  | LR | 79 / 79 / 84 | 59 / 59 / 68 |
  | RR | 81 / 81 / 89 | 64 / 64 / 78 |

  The fronts wore faster than the rears, inner edges first (front camber). The worst, LF inner, lost 24 points in stint 1
  (about 1.1 a lap) and 30 in stint 2 (about 1.3): wear sped up as the laps slowed.
- **iRating in a league race.** The grid said "P16 or better gains iRating", and the passing calls said "plus 80 iRating
  available". iRacing doesn't change iRating in a hosted or league race. The expected-position goal (rank by iRating) still
  means something there; the word "iRating" in the calls doesn't. **His call (12-23):** keep it as is: "i still like
  knowing the number regardless if no irating is at risk or to gain". No change.
- **Three gap calls on the last lap** (21:41:38 to 21:41:59, "Gap to the P6 to P7 group ahead", then P5 to P6, then P4 to
  P5), after the leader's checkered. Probably A1's cause (the session's state changed); not looked into.
  **12-23, from the new golden (this race, replayed with A1 fixed):** still there, at 5852, 5860 and 5872 s, each one
  place higher, while he finished P9: Soma's order on track moves him up as the cars ahead take the flag, so they
  likely drop out of it. Not A1's cause. A bug to fix: a finished car keeps its place. **Fixed 12-23** (`claude/bugs-12-23`:
  after the leader's flag, iRacing's order, finished cars keep their place).
- **Practice and qualifying:** practice best 2:03.87, 5x; qualifying 2:02.88, P7, 1.5 s off P1, 4x and two invalid laps,
  down to P17 before his last run brought him back to P6, then P7. Race best 2:03.56.
