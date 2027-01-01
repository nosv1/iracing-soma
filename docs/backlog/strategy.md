# Strategy

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Race outlook for every car**: who you're really racing, and where you finish
- **Pit window traffic**: piece 1: who's around you if you box now
- **Pit to get out from behind a slower car**: piece 2: the draft rules
- **Pit margin**: if you stopped now, who gets by
- **Push, manage or defend**: the field's trend, out of reach, defend or let go
- **Push or bring it home**: iRating against safety rating
- **Priority reminder**: the iRating line against the DQ
- **Even tyre stints**: tyres at the stop that splits the sets evenly
- **Safety cars and road-course cautions**: when a stop under one is worth it
- **Strategy dial**: pick the strategy from the wheel
- **Heads-up: a car that stopped may get by you**: before your own stop
- **Road courses: defend or undercut**: the pit window by other cars' positions

Parked:

- **Following or not, strategy-wise**: what the draft is worth; needs data first

## Full text

### Race outlook for every car

- **Race outlook for every car** (12-24, his, by voice on the road; strategist). Every car's race to the flag, which gives
  him his own: who he's really racing, and where he finishes. His order: (1) pit window traffic, (2) the reason to pit, (3)
  the outlook: every car's pace and the stops it still has to make, as a projected finishing position (his, the Glen
  debrief D2). **How it's checked** (his worry: "I can't figure out a way to verify our math"): races.db has every car's laps
  and stops, so predict from lap N of a finished race and compare with what happened. First try, 54 races, gap now + 5 laps
  of typical-lap difference, cars within 30 s: ovals with no stop or caution 0.8 s off (median), road 3.4 s (assuming the
  gap stays the same: 4.2 s); with a stop by either car, 30 to 45 s off. Stops are the part to solve.
  **Net position, the base for piece 3** (his, from the ACC Soma): every car's gap with the pit time it still owes baked in, so
  the position doesn't jump as cars stop. The ACC league's stop was fixed; here he sees the flexible fuel and tyres as the
  hard part. Claude's answer (?): dry, the fuel a car still needs doesn't depend on when or in how many stops, so what it owes
  is its stops left x the lane + that fuel; tyres (about 20 s) are the unknown. Keep the best guess and give a range that
  narrows as cars stop. Tried on cars with one stop, during the stops, against the order once all had stopped: off by 1.3
  places at Ricard (road order 1.6), 1.4 at Monza (2.2), 2.2 at the Glen 12-15 (2.4). His own at Ricard, of 21 one-stop cars:
  lap 22 18th on the road, 10th net, 10th in the end; the range 6 to 16 on lap 20, 9 to 11 on lap 22, 10 on lap 23. Fix: a
  car that crosses the line in pit lane owes less than a whole stop (his lap 21 jumped to 13th).

### Pit window traffic

- **Pit window traffic** (12-24, his; strategist; decision: box this lap or wait). Each lap of the fuel window: if he boxes
  now, who is around him on the out lap?
  - **His definition of clear:** racing for position, 1 second ahead. A car ahead that's as quick or quicker doesn't count
    ("they're going to be faster than me"), though clean air is still preferred. It only has to hold for the out lap.
    **Units:** a gap to a driver is in seconds; time lost or gained per lap is a percent of the lap, as tracks differ.
  - **Claude's additions, not signed off (?):** the 1 s is measured at the end of the out lap, not at pit exit (a car
    already up to speed takes the out lap loss out of him; one that still has to stop has its own slow out lap); a slower
    car within 1 s ahead by then is traffic; within 2 s of the mark it's "tight", neither clear nor traffic; the percent is of
    his typical lap.
  - **Measured, 167 green road stops:** the lap from pit exit to the line is 4.7 % slower than typical (Glen 3.7 and 3.5,
    Monza 5.4, Ricard 5.6), so learned per track; the next lap about 0.5 s. The pit exit time is 1.0 s off (median), 79 %
    within 2 s, once corrected from the race's other stops. Warm against cold tyres: not measurable yet (tyres are known
    only for his own stops, six).
  - **Score, the stop's length given:** corrected from the race's other stops (160 stops, 77 % of them really clear):
    "clear" right 87 % of 83, "tight" clear 62 % of 47, "traffic" wrong 73 % of 30. Corrected from other races at the track
    only, as it would be live (105 stops, 77 % clear): "clear" right 81 % of 53, "traffic" wrong 55 % of 20. **Barely better
    than always saying clear: not to be said in the car.** About half the wrong clears were cars that stopped too.
  - **Gaps, not a verdict** (his, 12-24, after the score): "it's probably safer to hear the gaps". A pit window 10 s long,
    looking behind him, as a stop rarely goes quicker than expected (160 stops: 5 % over 2 s quicker, 16 % over 2 s slower):
    who's in it and how far back the closest is ("Smith and Thompson in your pit window, clear by 3 seconds"). Claude's, not
    signed off (?): start it 2 s ahead of his expected exit; say who will catch him on the out lap (3 s back at pit exit isn't
    safe where the out lap costs 7); a slower car within 2 s ahead is said too; cars that have stopped running are left out.
  - **Both gaps** (his, 12-27, asked pit exit or the end of the out lap): one car, say both, "5 back on pit exit, even after
    the out lap(s)"; a group, Claude decides from that. Claude's (?): one car's after-gap says what happens ("1 back after
    the out lap", "by you on the out lap"); a group gives its count, the closest car's pit-exit gap and the group's end
    ("3 cars, the closest 2 back at pit exit, all by you on the out lap"), or names the one that matters when they split;
    "after" is two laps on (the lap after the out lap is still about 0.5 s slow).
  - **A car serving a black flag** (12-25, Claude): the math places it by its fuel, as the live call did with Ahsan at Road America (115 s out).
    Before any of this is spoken, leave out a car with a black flag or damage to fix.
  - **Fuel only against tyres** (his, 12-24): the window for each service, side by side. Ricard, from the line before his stop:
    fuel only, no GT3 in it (true); with tyres (+21 s), three faster GT3s 1 to 4 s back, about to lap him (really 2 to 5 s).
    What tyres gain there: 12 fuel-only cars ran 1.2 s a lap slower after the stop than early on, the 2 that clearly took
    tyres (about 20 s longer stopped) 0.2: about 1 s a lap, near break-even over 23 laps. Two cars: thin.
  - **Guessing other cars' stops** (his: assume full tanks, then update when they stop). First stops within a lap of a full
    tank's range: Ricard 80 %, Monza 61 %, Glen 12-15 53 %, the wet Glen 12-20 12 %. **It didn't improve the names** (3 dry
    races, 40 % right with or without): a lap out is a minute out. Split by where each car is in its stops: due within 3 laps
    19 % right of 109; not due yet or done stopping about 72 % of 72. Of the wrong names, 77 of 108 stopped in the meantime.
    So (?): name the settled cars with their gaps, and the ones due as "if they stay out".
    **Due to pit in the leave count (his, 12-28):** the green leave-the-pits count (`PitLeave.DueToPit`) drops a car's out-lap
    allowance when it's "due": within 2 laps of its longest stint so far, never before its first stop. No test reached it (mutation
    run 12-28). His model: "everybody starts off with a full tank ... my burn rate ... a no later than", then "when people do pit,
    we just track their fuel ... a walking number of everybody's fuel level and their must pit by". The fill at a stop from its
    time stood, as `PitWindow` places cars in the pits. To do: score both rules against races.db (each car's stints as bars, the
    laps called due shaded, its real stops marked, a hit rate per race) and show him the page before either goes into tests. The bad Ricard
    misses were cars just out of the pits (placed from the wrong moment, and their slow out lap left out), retired cars, and
    cars stopping as he came out: all handled in the scoring below.
  - **Built: the math and its score, nothing spoken** (12-24, `PitWindow.cs`, `tests/scores/pit-window.txt`; how it's marked is
    in the wiki, recordings-and-tests). 101 stops in 4 races, the stop's length given:
    - pit exit 1.2 s off (median), 2.1 s at 80 %; the gap to a car that's there 1.3 s off, 3.0 s at 80 %;
    - named without an "if": right 73 % of 154. By race: Monza 83, Glen 12-15 79, Glen 12-20 71 (wet, then dry), Ricard 53 (15 names);
    - named "if he stays out": 77 of 106 stopped; of the 29 that didn't, 25 were there;
    - of the cars really there, 66 % were named. First 60 %: of the 69 missed, 32 never stopped, their gap was just further off than the
      window allows (17 of them at Glen 12-20, wet then dry); 22 were in the pits when asked; 13 stopped after; 2 had just left;
    - **cars in the pits when asked** (his, 12-24: "we need an estimate for where that car is going to end up"): placed by when
      they went in, the lane, the least fuel they need (to the flag or a full tank; his own car's fill rate and burn) and a slow
      out lap. There 19 times of 28. **No tyres assumed** (his: "it's okay if our strategy expects optimal to be no tire
      changes"); first tried with the class's middle stop time, 24 of 43, dropped (his: "irrelevant": it falls between fuel only
      and tyres). Eight of the 9 misses are longer stops: tyres (+20 s at Glen 12-15) or repairs. No fuel numbers for his car: not
      placed, and that's fine (his: the math is for high-stakes races, where the numbers are in).
    - **Known gaps, his:** in the middle of a race a rival's tyre stop doesn't cancel out yet; "1 out of the 3 stops or 2 stops is
      going to be a tire change", so with several stops each needs both, fuel only and tyres. Claude's (?): once a car has
      stood longer than its fuel takes, it's on tyres; ask again just before pit entry, not measured;
    - the simple guess (today's gaps less the stop): right 32 %, found 48 %. At Monza alone it found as many (17 of 35 against 18).
    - **Good enough to say in the car: 8 in 10** of the names said without an "if" (his, 12-24, down from Claude's 9: "just so
      we have some awareness of what might happen and we'll firm up the wording as we get more confident"). So the first
      wording is a careful one, firmer as the score climbs.
  - **Options, and he picks** (his, 12-24): "that's the point of the driver, is what do they want to feel when they're in
    their car too. Would you rather? ... both near optimal strategies. What would make me feel better? And sometimes you
    don't know that until the day of". Unsure who will pit, staying put is his safe option: a couple more laps behind a car
    he knows beats a pack he doesn't, more so with prototypes about to reach that pack. "If he stays out" stays in the call.
    Claude's reading (?): near equal, Soma gives the options and what each costs; clearly better, it says which; the last lap
    of the window, "Box this lap". He answers by driving: past pit entry, it works the next lap out again. Ricard had three
    chances (laps 21 to 23).
  - **Steady over chaotic** (his, 12-24): a pack that's fighting, its lap times up and down, against following one car at even
    laps: he'd stay out a couple more laps for safety. **The recordings don't show the risk** (22 dry road races, from lap 5, at
    the line only): a lap 3 % slow or a car gone in the next 3 laps came 10 % of the time alone, 10 % behind one car, 7 to 11 %
    behind a pack, swapping places or not (40 cases of 3 swaps or more). Not tested: joining one out of the pits on cold tyres,
    prototypes arriving, how bad the trouble was. So it's his preference, said as a fact ("they're fighting"), not a cost.
  - **Predictability** (his, 12-24): "it's not necessarily trouble or trust. It's the predictability of a situation." Over 3
    laps, time against expected spread the same behind a swapping pack as behind one steady car; places changed 68 % against 56 %.
    Judging each option by its bad end (Claude's) **waits for a tyre model** (his: "surely you'll gain from new tires").
  - **Next:** his OK on the ? items, then the scoring built into the repo's tests. The old ACC Soma's call (cars within 5 s of the pit gap, and how
    much faster or slower the first is: strategist `Car.py`, `villans_in_pit_gap`) gave the gap, not a verdict. The scoring
    was a scratch script, not in the repo; it comes in with the build.

### Pit to get out from behind a slower car

- **Pit to get out from behind a slower car** (12-24, his; strategist; decision: box now or stay behind). From Ricard 12-22:
  he caught a McLaren, couldn't pass, heard "Fuel window open" (2828 s) and pitted that lap (2941 s) "to get around him without
  risking tires". Draft rules, "looks pretty good" (his); all four true, Soma suggests it:
  1. He's shown he's faster than the car ahead, in clear track or in qualifying (his: dropped into a pack there's no
     catching to go by). 0.2 % a lap to start (?).
  2. He's been on its bumper about a lap without getting by.
  3. The fuel window is open, so the stop adds none.
  4. He comes out clear (the entry above), counting where that car comes out after its own stop.
  - **Stuck, not following:** pace while behind says nothing (both do the same laps), so each car's pace is kept from laps
    with clear track ahead. Behind another car on laps 4 to 7 he did his quickest laps (123.9 s): following. Behind the
    McLaren, 125.1 s after 124.2 s while catching it: stuck. His: a car alongside (the spotter's data) that doesn't end in a
    place gained is a fight he's not winning; same class, he came from behind, judged a few seconds after it's clear. Also
    his run out of T7: 5 to 8 kph quicker than it at the same spot with room (laps 18, 19), 6 to 10 slower on its bumper (20, 21).
  - **Not stuck:** a lap with an incident or a slowdown (lap 17: a missed braking point at T3, 1x, furled, about 7 s lost).
    That's also the price of forcing a pass, against under 1 s a lap behind it.
  - **Which pace to trust** (12 road races, same-class pairs, who is quicker over the next 12 laps): race pace so far right
    84 to 100 %, qualifying's best lap 80 to 91 %, the two averaged no better. So race pace, and qualifying until about 5
    race laps. Pace counts only from a track about as wet as now (the Glen 12-20 ran wet, then dried: qualifying 65 %).
  - **Other cars' speed:** from their track position, 0.5 kph off (median) checked on his own car.

### Pit margin

- **Pit margin** (12-10, his; F1's "safety car margin"): if he had to stop now, who behind gets by?
  Margin to a car = gap − stop loss (drive-through or a stop; cheaper under caution); with that car's gain
  per lap, laps until the margin is gone. "P13 is 40 back, gaining 0.5 a lap: your drive-through cushion
  is gone in 30 laps." Catch projection + pit loss; also the basis for "pit now or stay out".

### Push, manage or defend

- **Strategist on the car-ahead and car-behind calls: the field's trend** (12-18, his, while waiting to race; strategist,
  action; decision: push or manage). The engineer's catch and slowest-ahead calls are proof; what to do with them is the
  strategist's and his. Is the field speeding up or slowing down, against his own trend? Field quicker and him slower:
  unlikely to catch, "manage your pace". His pace proven faster: encouragement to go and catch them. To discuss before
  building (his: discussion before more development choices).
  **Out of reach (his, 12-18):** behind his target and the car ahead can't be caught before the flag: say it once with
  the reason, the typical pace against his ("P4 is out of reach, their typical lap is 0.3 quicker than yours"), then
  quiet. If it becomes catchable (their pace drops, they pit), the strategist speaks again: push. The goals it works to
  are in [mission](../wiki/mission.md#who-speaks-his-12-18).
  **Defending (his, 12-18 after Monza):** how hard depends on how soon the faster car behind catches him. Catching
  him with 2 to go: defend with everything. Catching him with half the race left and faster: don't fight it much;
  defending costs race time, and risks losing more later. Safe from the rest of the field (nobody else catches him before
  the flag): give him the pace to keep hitting. Next step, his: project everyone's race to the flag from their pace. How
  hard a pass is at each track isn't known; a car much faster than the one it's behind gets by more easily. Open: where
  "defend" turns into "let them go" (laps left at the catch, the pace gap, or both).
  **12-30, his, after Motegi 12-29:** defending costs time and pressure: he had an off with a car behind that felt
  faster. How fast is the car behind really: its qualifying time, its theoretical best, faster but less consistent?
  Passing difficulty is per track: Motegi was easy to defend (straights too short, no high-downforce corners to
  spread the skill). To measure (?): his lap time and off rate with a car within 1 s behind against free air (races.db).
  **The Motegi off, from the recording:** lap 11, class P7, Jesse Olsen 4 to 8 m behind (0.1 to 0.2 s) for the 15 s
  before; next lap P12, 12 m behind Soto (5 places). Olsen was also 0.3 s behind at his lap-2 off (no places lost).
  Olsen was not faster: best laps practice 1:49.47 vs his 1:48.72, race 1:49.07 vs 1:48.76; only qualifying was
  Olsen's (1:48.80 vs 1:48.96). The pressure came from a car slower on pace. Idea (?): Soma says the real pace gap
  of a car glued behind ("Olsen behind, your best is 0.3 quicker").
  **His, 12-30: not best laps, theoretical bests** ("in traffic, those fluctuate all the time"): each car's best time in each
  of his sections, summed, against his own. Today races.db keeps line crossings for his car only (lap_lines: 1 car_idx
  per session; laps has every car's lap times); the recordings have every car's lap distance, so other cars' section
  times need computing, and storing (?) every car's crossings at the section lines only (about 8 a lap, not 190).
  Open (?): the plain sum is optimistic (a tow helps one section); a "best 3 average" per section is steadier.
  **Decided 12-30 (his):** best-3 average per section, from the same session and probably the same stint; if the
  current session or stint has none yet, the most recent data; the current best 3 replace the earlier ones as they
  come. Only compared in the same track condition (dry or wet at least; grip still his to work out).
  **Defend or let go (his, 12-30):** by his stated goals. Beating his expected position and/or the iRating line: no need
  to keep the car behind, especially early or late in the race. Claude's reading (?): defend only when losing the place
  costs a goal (drops him under the line or his expected position).
  **His, 12-30, on "early":** early in the race reads as early in the stint, and only for a car on the same strategy
  (same stops). A car on a different strategy (his, 12-30): judge by where it will be after the stops, so this waits on
  the race outlook (top of this file).
  **Passing difficulty (his, 12-30):** score it from straight lengths and corner exit speeds, but track width matters
  and isn't in the session info. Claude's idea (?): count green-flag passes per lap at each track from the recordings.
  **Pace gap to pass (his question, 12-30: "how much tyre delta I need to get past somebody"):** measurable, not
  theory (?): in the recordings, every time a car sat within 1 s behind another for 2+ laps, did it pass, and what was
  the pace gap (best-3 section averages) at the time; per track, that gives the gap a pass usually needs.
  **Positions in a pit cycle (12-18 Monza):** between his stop and the leaders' (1651-1790 s), the order on the road had
  him P15 while he was really about P11. No call used it, but the strategist will need the order as it will be once
  everyone has stopped. iRacing's relative lags the other way: it kept him P13 for a lap after he passed three cars
  leaving the pits (Soma's P9 was right).

### Push or bring it home

- **Push or bring it home: iRating against safety rating** (12-23, his: "to gain irating one must push, but pushing
  risks irating"). No official formula ties the two; the link is risk. At a level of push: expected iRating change =
  Σ P(outcome | push) × the iRating change of that outcome (gain places, hold, lose places, crash out); the SR cost beside
  it is his incidents per corner at that push. The piece only his data gives: how his incident rate rises as his laps
  get closer to his best (races.db has laps and incidents by lap). The strategist's hat; his goal order (finish, then
  the expected position) decides which wins. Measure first, then the call.

### Priority reminder

- **Priority reminder** (12-10, his): when catching the iRating line and close to the DQ, say both, e.g.
  "Catching P10 for the line. 2 from the DQ, don't get DQ'd." Remind him of his race goals (finish, then the
  line, then time; [wiki/strategy-math.md](../wiki/strategy-math.md)), not a decision made for him.
  Trigger: the catch projection on the car at the line position + incidents within N of the DQ (N his).
  Wording his.
  The two lines differ (his, 12-10; e.g. 17x drive-through, 32x DQ): the DQ costs the finish (priority 1);
  the drive-through only costs time, so pushing past it can be worth it when the cushion behind is
  bigger than a drive-through. The call then says the cushion: "a drive-through costs 25 s, P13 is 40 s
  back". Needs pit loss (drive-through time per track), not modelled yet.

### Even tyre stints

- **Even tyre stints** (12-27, his, after Full, then even became the default: "if we have to do a tire change in the second
  stint, or the second and third stints ... we may as well make the tire stints be even as well. I haven't looked too hard
  at how the fuel tanks match up with the usual tire changes"). Now the tyre rule (a set lasts 150 % of the tank as built)
  picks the stop: the Glen 12-15 grid plan went from tyres at 24 (24 laps, then 30) to tyres at 44 (44, then 10). His to
  design: tyres at the stop that splits the sets most evenly, within the set's life; then whether the fuel split follows
  the tyre split. Needs: how the tanks line up with the usual tyre changes (races.db has his tyre stops, builder 9).

### Safety cars and road-course cautions

- **Road-course cautions** (12-13, his: "we cannot use oval caution code for road courses"): the caution strategy
  call is ovals only now (on `claude/lead-lap-box`); what Soma says under a road-course caution is his to design.
- **Safety cars in the strategy** (12-13): a stop under caution is cheap and caution laps save fuel; whether the BWRL
  safety car is an iRacing caution is unknown until the 12-15 recording. Then: a shaded window on the race trace where
  boxing wins.
- **Safety car window** (his, 12-20, next to the fuel window: "idk the science yet for safety car windows"): when a
  stop under the safety car is worth taking (the field slowed, pit loss smaller, pits maybe closed). The science first.
  **12-30, his, after Motegi 12-29 (a hosted race; the cautions were run by a person, so timings may not be iRacing's
  own):** the pits stayed closed until the field was bunched, so nobody gains by boxing first; box under the caution
  only if you'd have to fuel again anyway (his: "once the fuel window opens for that stint"; **signed off 12-30 (his): box under a road-course caution only
  if it leaves fewer green-flag stops than staying out; same count = stay out** (his: "if the number of green flag stops does not change, we should not pit under caution in a road course situation"); the fuel window is the case where the count drops to zero). Staying out wins when the count is the same:
  the cars that stay out keep their track position when the field bunches (lap-3 caution, 60 laps, 25-lap tank: 2 green stops either way). Tyres in the bunch are worth less than in free air; with a penalty already costing the places,
  tyres come free. **Tyre call parked (his).**
  **Caution length (his, 12-30):** count the green stops assuming the minimum caution, never longer (his: iRacing
  mandates at least 2 laps under caution; unchecked whether that is a rule or a host setting; Motegi 12-29 ran 4 and 2).
  But if staying out and saving fuel under the caution would save a stop, Soma says so. **Needs fuel per caution lap,
  not measured yet: a pre-race procedure step (his), drive a caution-pace lap and measure the burn.** Until it is
  measured, Soma makes no caution stop calls.
  **Measured 12-30 from recordings (FuelUsePerHour + Gear; density fitted 0.749 kg/L; scratch script, not in the repo):**
  pace speed is per track in the session info (`TrackPaceSpeed`: Motegi 64 kph, Glen 97, others 72 to 97). Motegi
  caution lap 30 (pace line, avg 74 kph): 2.65 L against 3.23 green, only 18% saved; he spent most of it in 1st.
  Fuel per km under caution, by gear (Merc GT3): 50-70 kph 1st 0.53 / 2nd 0.28 (Motegi), 2nd 0.31 (Glen 12-15);
  70-90 kph 1st 0.67 / 2nd 0.35 (Motegi), 2nd 0.33 (Glen); 90-120 kph 2nd 0.57 / 3rd 0.36 (Motegi), 3rd 0.30 (Glen).
  The same gear and speed burn about the same per km at both tracks, so per km (his idea) carries across tracks;
  the gear matters far more than the track (one gear up about halves it). Not controlled for throttle (1st gear
  samples include pulling away). Glen 12-15 had one whole caution lap, a catch-up at 130 kph (2.25 L, green 3.36);
  Glen 12-20 (series) had no caution.
  **Measured 01-01 (his caution test, `20270101-121640`, `tools/caution-burn.py` on `claude/load-tools`):** Canadian Tire, Merc, pace
  speed 96.55 kph, his caution on the AI formation lap held the field in parade laps 11 min: caution laps 0.87, 1.03, 0.93 L against
  2.34 L green (5 laps in races.db), about 0.4 of a green lap; per km at 80-100 kph 2nd 0.34, 3rd 0.22, 4th 0.21 (most of it in 4th).
  2nd matches Motegi and the Glen, so per km by gear holds; Motegi's 0.82 of a green lap was 1st gear. A caution lap could count as
  track length x about 0.22 L/km in a tall gear, or his measured burn per track: his call (A4).
  **The recording (`20261229-190919`, `PitsOpen` and `CarIdxPaceFlags`):** caution 1 at 2805.5 s (lap 24), pits closed
  0.1 s later, 2 cars flagged waved-around on lap 25, pits open 3127.6 s (lap 26, 322 s closed), one to green 3162 s
  (10 cars flagged waved-around, cleared one by one), he entered the pits 3168.6 s, green 3681.5 s. Pits closed again
  3341.8 to 3428.5 s (under the same caution; "one to green" went off and came back at the same instants, so likely the caution extended; when they shut the pack was at 0.40-0.68 of the lap, about half a lap past pit entry at ~0.93, and they reopened as it reached the entry). Caution 2 came 34 s after that green (3715.4 s, lap 29):
  pits closed 296 s, no cars waved around, green 4298.2 s. Pits shut at once both times; they opened before most waved
  cars were flagged in caution 1 (2 before, 10 after). Needs an official-race caution to know iRacing's own timings.
  **His penalty there (passing under yellow, black flag at 3169.8 s, 1.2 s after he reached pit road at 3168.6 s):** in
  the 6 s before, car idx 27 (pace flag end-of-line, staying out) swapped places with him three times by lap distance
  (3162.9, 3165.4, 3167.8 s) on the run to pit entry; his, 12-30: single file in the pit entry, nobody beside him, the two cars on track out of sight, so 27 was on the track while he was on the pit approach (lap distance can't tell the two roads apart); the cars ahead of him were flagged waved-around (they were
  pitting too). His own lap distance jumped about 80 m in 0.8 s at 3164.6 to 3165.4 s (car 32 jumped about 90 m at the
  same spot): the pit approach seems to remap lap distance, which put him "ahead" of 27 on paper. Unproven whether
  iRacing judges by it. Backlog idea (?): under caution, a car alongside that is staying out at pit entry = "let 27 go
  before the pits".

### Strategy dial

- **Strategy dial** (12-13, his): the Moza KS's unused engine-map encoder (a click per turn, turns forever) picks the
  strategy. Each click steps to the next (wrapping), and Soma says it ("Aggressive"); 3 s with no click (a setting) and
  it's chosen and counts as confirmed, then Soma gives the plan ("Aggressive. Box in 4 laps, add 51 litres, 4 tyres").
  VR: he can't see the dial, only hears it. Soma reads the wheel's buttons directly (two per encoder, one per
  direction), learned by a turn on the settings page; unbound in iRacing so the car's map isn't touched. Also the
  answer to "switch to plan B?": Soma suggests, he turns. Other inputs considered: the windscreen tear-off box as a
  yes/no (his idea; `PitSvFlags` shows it, but it's real pit service and needs a macro); his voice-chat mute button
  (press = change the plan; it would also toggle his mute).

### Heads-up: a car that stopped may get by you

- **Heads-up: a car that stopped may get by you** (saved for later, his, 12-25; designed and scored, not built. Road America `20261225-200243`: "I was passed immediately on pit exit, by a car I was
  not aware of"). Lazarte, 1.8 s behind him, stopped on lap 8 of 20; he stopped on 12 and Lazarte got by before turn 1. "A heads up would have been
  nice ... this is for the proof, not for the action" (an exception to every call carrying its fix). His math: a driver pits; is his pace from before
  that stop quicker than mine; if he might pass me, say so, "especially if there's only one car in the window". Whether to answer the stop or stay
  with his pack is for later (his).
  - **Tried on races.db** (Claude): 26 road races, 8 times a car within 10 s behind him in his class stopped first. Its gap less what his own stop
    cost, asked at his last line before the stop, was 1.1 s off (median), 1.7 s at 80 %; at the first line after its stop, 1.6 and 2.8. Said when
    it comes out less than 2 s behind him or ahead: 3 warnings, 1 passed him (Lazarte), the others came out 1.2 and 2.8 s behind, none missed.
    His stop's cost was the real one here; live it's the one from races.db.
  - **By his sections** (his, 12-25: "compare the sector times to see if his clean air sector times are quicker than my current sector times ... on
    his out lap we can see before I get to the pits, if he's going to pass me while I'm in the pits. Then we can make that box call"). Tried on
    every pair of cars in one class in 7 road races, one stopping first from within 10 s behind: about 107 cases, 20 got by. Warned when it comes
    out less than 2 s behind or ahead, each car's real stop length known, sections a tenth of a lap:

    | Asked | By the gap less the stop | With his sections against mine since his stop |
    | --- | --- | --- |
    | 0.3 lap after his exit | 34 warnings, 19 of 20 caught | 21 warnings, 14 of 20 |
    | a lap after his exit | 22, 13 of 13 | 18, 12 of 13 |
    | the last chance to box | 31, 19 of 20; 0.5 s off | 32, 20 of 20; 0.4 s off |

    So the gap warns first; the sections say more once there's a lap of them. **The stop's length matters most:** on the class's middle stop instead,
    3 or 4 of 20 are missed. Use his own fill. In the call, the sections of his track map, not tenths (his question).
    **Nothing to store** (his question, 12-25): live, Soma sees every car's place on track each frame, so it needs the last two laps in memory, and
    old races are scored from the recordings, 4 s a race. In races.db it'd be 42 MB for 12 sections (races.db is 33 MB now), and a re-read of every
    recording. Lazarte: level by the gap
    0.3 into his out lap, with that lap's box still to come; his sections 0.2 s quicker over lap 10, even over lap 11.
  - **Open (his):** the words, and once or again when it changes. Claude's: once, at his first line where it's within 2 s, only with his own stop to
    come: "Lazarte has stopped, he may come out ahead of you". And at the pit exit, the car that's for position by name ("2 cars coming, at turn 1
    with you" didn't say one was).
  - **Same race:** "who's around you" after the stop waits until nobody is within 0.5 s, so with Lazarte right there it was dropped.

### Road courses: defend or undercut

- **Road courses, next on the plate** (12-12, his, when week 13 ends and the GT3 series are back): the pit window in
  terms of other cars' positions (box to defend, box to undercut); predicting other drivers' pace, their races, and
  their strategies.

### Following or not, strategy-wise

- **Following or not, strategy-wise** (12-12, his): needs science first. Real-world data if it can be found (not
  tonight), and his recordings: the draft's effect on lap time and fuel per track (12-10's fuel report started this).
