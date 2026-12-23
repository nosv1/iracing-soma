# Backlog: done

Bugs from the [backlog](backlog.md) once fixed (his, 12-23: "if bugs get fixed, lets move them out of the backlog into an
archive of some sort so backlog stays lean and relevant"). Newest first; each says when and how it was fixed, then the
entry as it stood. How the code works now is in the [wiki](wiki/README.md).

## Fixed 12-23

- **Fixed 12-23:** sub-session 0 and the clock back more than 5 s in the same session starts fresh, as a new server does
  (his OK); tests in SessionTests. **A restarted AI race carries the last one over** (12-22, his flag from the Ricard pit test: "on the grid, it didn't say
  the plan"; `20261222-182234` then `20261222-182728`, one Soma): an AI race is sub-session 0, session 0 every time, so
  a restart reads as the same session going on: no `StartEvent`, no session change. The plan stayed said (no plan on the
  second grid), and the first plan's stops (laps 3 and 6) stayed armed, so the fuel call kept silent ("the fuel keeps to
  the plan"). Also carried, unchecked: laps, burns, incidents. Hosted sessions have real ids, so not tonight's race.
  **His call:** what marks a new run (the reconnect itself while the id is 0? the session clock going back?). A rejoin
  to a hosted race mid-race must keep its state. Test from the two recordings back to back first.

- **Fixed 12-23:** Preview plays at the set speed, and the speed pop-ups have their own Preview (his: "i can set the
  speed, but can't preview the change": the only Preview, on the voice picker, always played at 1.0). **Voice speed sliders don't seem to work** (12-11, live at Langley): changing a voice's speed on the page made no
  audible difference. Unchecked: whether the setting reaches the synthesizer, and when (new calls only, or after a
  restart).

- **Fixed 12-23:** after the leader's flag iRacing's order (finished cars keep their place) and no pass calls; fixture
  `ricard_after_flag` (Ricard 12-22 had three more). **Passes that aren't, on the last lap** (12-15, his: "what was the influx of calls at the end of the race?"): from 5775 to
  5837 s, "Gap to P19 / P18 / P13 / P12 ahead" while iRacing had him P21 to the line. Cars that had taken the flag left the
  session, dropped out of `Session.PositionsOf`, and each looked like a place gained. Also wrong then: any position or iRating said.
  Fix: a car that has finished keeps its place, and no pass calls once the class leader has the flag. Test first: the
  recording 20261215-193922, 5735-5850 s.

- **Fixed 12-23:** went-off calls stop at the leader's flag too (the sweep after the passes fix: a car that went off
  on the last lap, then finished into the garage, would have read "towed", a place gained).

- **(1) fixed 12-23:** the rejoin watch starts only within 5 s of his own off, spin (yaw over 1.0 rad/s) or incident,
  both settings; fixture `glen_wreck_ahead`; five false rejoin lines left the goldens, three "Wait"s now start at the
  real trouble. **A wreck ahead, part 1** (12-15, the Glen's lap 1): "Wait, After P37" was said while he braked for
  two stopped GT3s: the rejoin watch took slowing for a wreck as an off of his own. Only watch when he's the one in
  trouble. Part 2 is still open in the backlog.

- **Fixed 12-23:** a closed frame writer drops the frame, a page request as Soma stops is no error. **Shutdown error** (12-13): closing Soma logged `ObjectDisposedException` on the recorder's BlockingCollection after
  "recording saved". The recording was fine; shutdown order.
  Also 12-23: the engineer's queue, the same mistake (a line from the frame loop as Soma closed).

## Fixed 12-20

- **Fixed by builder 9** (12-20, tyres by odometer; checked 12-23: the test drive's laps 8 and 9 read 4). **Tyre stops in a test drive count as no tyres** (12-13, his OK to fix): the race database reads `TiresUsed`, which
  never moved in the 12-13 Glen test drive (`20261213-141941`, laps 8 and 9: 4 tyres + tearoff, `tyres_changed` 0).
  Races are fine (11 four-tyre stops on record). Fix: read the tyre bits of `PitSvFlags` at service start, and
  `PlayerCarPitSvStatus` reaching done (2).

## Fixed 12-19

- **Stop cost from broken test-drive laps** (12-19, Claude's flag from the Ricard pit test): fixed on
  `claude/race-plan-picker` by his rule, the loss timed from his last braking point before pit road to his first after
  it (Ricard 150 s became 29 s of lane, the Glen about 23 s). The leftovers are still in the backlog.

## Fixed 12-18

- **Fixed 12-18** (checked 12-23: the fuel and laps left count from the start of the lap). **The box call asks a lap too much fuel when said late in a lap** (12-18 Monza, `20261218-201254`, 1533 s): "Box this
  lap, add 40 litres" was said just before the line (Monza's pit entry is before it). The fill counts the lap he's on as a
  whole lap when he's 98% through it: 4 L too many. Right: 36 L (10 laps after the stop at 3.65 L, the 1.1-lap reserve, less
  the 4.76 L he arrived with). The laps left were right at every line (replayed), and so was the burn. Fix: count from
  where he is in the lap (the fuel as if at the line), for the fuel call too. Test first from this recording.
- **Fixed 12-18** (checked 12-23). **Short means short, not under the reserve** (12-18, his, after Monza: "the reserve is just for the safety net of if
  we're wrong by a whole lap, mainly how many laps we think are in the race; we're short when that number is below the
  number we need"). Today the 1.1-lap reserve comes off his fuel before every comparison, so Monza said "Short 1 lap" after
  the stop (38.6 L: 10.6 laps for 10) and "Box this lap, add 6 litres" with 3 to go (9.3 L: 2.6 laps for 2); he took the
  flag with 2.05 L. Fix: short, one stop, and box-for-fuel compare his laps of fuel without the reserve against the laps
  he needs; the reserve goes only into the fill at a stop. Monza replayed that way: "Fuel to the end, just" after the stop,
  nothing near the end, 36 L at the box.
- **Fixed 12-18**; autofill checked 12-19 (Soma's 26 L won). **A box call sets the service** (12-18, his, after Monza: "if it says box, it should set the services for me"). It
  only sets them once a race plan is saved or the briefing confirms the strategy (12-13), so at Monza it said 40 L and
  iRacing's autofill put in 34. His new rule: every box call with a service sets it. Check with autofill on: which one
  wins.
