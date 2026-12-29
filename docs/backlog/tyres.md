# Tyres

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **What a worn tyre and a litre cost**: lap time per lap of tyre age and per kg of fuel, measured
- **Tyres when they're cheap, not only free**: at a green stop, when the falloff costs more than the change
- **Tyre life by green laps**: how long a set lasts; stop using tank size for it
- **Tyre options in the race strategies**: 4, 2 or none, per stop
- **Tyre change time per car**: from your own stops, not the 21 s setting
- **Did they take tyres**: read from how long a car stood in its box
- **Other cars' tyre times and tanks**: what their stops really take
- **Wets or drys, proved by lap times**: say it once, when one is proved quicker
- **Tyres on ovals in the grid plan**: the race plan still says fuel only
- **Tyres at the stop before a short last stint**: not four tyres for one or two laps

Parked:

- **Tyres or not, decided in the box**: wear read out while the fuel goes in

## Full text

### What a worn tyre and a litre cost

- **Tyre and pace falloff from history, as it happens** (12-12, his): practice should give it, but he doesn't do
  dedicated practice anymore, so observe it live: lap time against laps on the set, this stint and past stints at the
  track (Charlotte 12-12: +2.1 s a lap after 24 green laps). Feeds box-or-stay-out ([strategy-math](../wiki/strategy-math.md)).
- **Fuel weight and tyre falloff from races.db** (12-13, his: backlog; he's not consistent enough for a test, so a
  regression over many green laps: lap time against fuel load and tyre age, untangled by laps after stops and different
  starting loads). Prices aggressive's lighter car (22 L less at the start, 8.5 s more filling) and curves the race
  trace.
- **Fuel and tyre test** (12-11, his idea: a long stint and a short stint, both on fresh tyres; Claude drafts the
  details, his sign-off pending). Measures lap time per kg of fuel and per lap of tyre age, per car (and
  conditions), which one stint can't separate. Draft: stint A, fresh tyres and a full tank, about 20 clean laps;
  pit for **tyres only, no fuel**; stint B, fresh tyres on what fuel is left, about 5 laps. A's early laps against
  B's early laps (same tyre age) = the fuel effect; A's last laps against B's first (same fuel) = the tyre effect.
  Fit `lap = base + a × fuel kg + b × tyre age` over both stints (fuel kg = litres × `DriverCarFuelKgPerLtr`).
  Drop out-laps and laps with a car close ahead; keep the track temperature. Lap counts are set by his lap-to-lap
  spread (to measure from races.db first). See [brief.md](../brief.md), open questions 1 and 2.

### Tyres when they're cheap, not only free

- **Tyres when they're cheap, not only free** (12-23, his: "change tires when they're free (or minimally expensive - need to
  know tire wear cost for that tho)"). Free (the fill outlasts the change) is being built with pit rules; cheap needs the
  tyre cost per lap (What a worn tyre and a litre cost) against the seconds they add. The rule, from his link (the [brief](../brief.md)): tyres pay
  when the drop-off over the stint is more than the change costs (24 s over 40 laps: 0.6 s a lap).
  **Road America 12-27** (`20261227-110447`, his: "I think I did a full 120 minutes on that tire set ... not sure how much total
  time we lost"): the set from his lap-27 stop ran 57 laps, about 118 min. With fuel (0.01 s a kg) and the field's pace
  taken out, it lost 0.03 s a lap for each lap of age; by the last 16 laps, 1.3 s a lap against the set new. Tread at his
  stops: 89 to 96 % on lap 43, 69 to 90 % on lap 68 (LF worst). Fresh tyres at either fuel stop would have gained about
  20 s, a 21 s change: about even.
  **The green-flag stop call** (12-28, his: "if we're on a green flag stop, we can probably go a bit further on the tires,
  and we want to minimize the time lost in the pits ... we would need to measure the tire cost"): fuel only by default; tyres
  when what the old set costs over the laps left beats what the change adds in the box. Measure before advising: first show
  "tyre cost here" in the Briefing and the Debrief (s a lap after N laps on a set, the change's seconds, and how many stints
  it's from) so he can check it against his feel; then the live call at a green stop, saying "no tyre data here" for a car
  and track not measured yet. The caution call's even share of green laps stays as it is (his, same day: "sounds good-ish").
  Answers the debrief's B6 tyre question at Road America too.

### Tyre life by green laps

- **Tyre life by green laps** (12-13, his): a set lasts about a standard tank (green laps; caution laps barely wear).
  The half-tank rule stands in. Reheating after a caution: measure from the stops table's wear columns, not theory.
  **12-20, his:** "we will stop changing tires based on fuel tank size and base it off tyre time loss": take tyres when
  the time a worn set loses over the laps still to run is more than the tyre change costs. The case that showed it:
  the Glen 2 h 40 briefing's Full tanks stops on lap 92 of 94 and takes 4 tyres (117 s) for 2 laps. Needs the
  falloff measured (the warm-up filter first: Ricard reads -0.091). Touches the strategies, the grid plan and box ahead.
  **12-28, his** (Motegi 90 min, "noted for now"): "160% should be based on green flag running only". Today the check is
  the litres burnt on the set, the formation lap's included, plus the tank after the stop (`BoxAheadWatch.Tyres`, the
  briefing's `Costs` and the live `ServiceFor`), so fuel the set never runs on counts as wear. Motegi: 51 laps × 3.316 L =
  169.1 L of green running against 169.6 L of life (160 % of 106), but the check read 171.0 (0.9 L formation, 1 L left at
  the flag), so every strategy took tyres at its last stop. To build: a set's age and the next stint in green laps × burn
  only, in the briefing and the live box call alike.

### Tyre options in the race strategies

- **Tyre options in the race strategies** (12-18, his): no tyres and 2-tyre stops, a switch per strategy (Claude: set per
  stop, 4 / 2 / none; every combination is 27 rows at 3 stops). **The 2-tyre stop time is a gap filled from his own data**
  (Missing until he does one; the Glen's other cars said about 44 s against 33 none and 53 four, Did they take tyres).
  **Tyre wear cost** per lap, measured from his stints once fuel weight is taken out: lap = base + fuel kg × fuel cost +
  tyre laps × tyre cost. **Fuel cost is a placeholder setting for now** (his, from Gemini: 0.03–0.04 s per kg per lap,
  unverified; brief.md has 0.027 s/kg for F1 at Monza). Density per car from iRacing (`DriverCarFuelKgPerLtr`, 0.750).
  Worked check, the Glen practice 12-15: the second run was 0.35 s quicker with about 35 kg less fuel; at 0.035 s/kg
  fuel alone is 1.2 s, so tyres (and a cooler track) would be about 0.9 s over about 17 laps. Formula to strategy-math
  for his sign-off before it's built.

### Tyre change time per car

- **Tyre change time per car** (his, 12-14): measured from his tyre stops in races.db (stopped − the fill at that car's
  rate); the 21 s setting only as the fallback, the panel saying which.
- **Tyre change time in the briefing** (12-13, his yes): a row like the fill rate, measured from his tyre stops in this
  car. First data: Glen test drive, 4 tyres + tearoff, stall 20.3 s and 20.2 s (service 19.6 s and 19.4 s); iRacing's
  estimate was about 20 s. Needs the `PitSvFlags` tyre fix (Bugs) for test-drive stops.

### Did they take tyres

- **Did they take tyres** (12-15, his: "save that logic for Soma too, that'll be useful later"): iRacing doesn't report other
  cars' tyre changes, so read it from how long they stood in the box. Worked out on the 12-15 Glen GT3 race:
  1. Stopped = `CarIdxTrackSurface` in the stall and `CarIdxLapDistPct` not moving; time it. Ignore under 2 s.
  2. Compare stops in the same pit window (fuel to the end, so similar litres). They fell in three groups: **31-34 s no
     tyres** (12 cars), **44-45 s unclear** (5: his read is damage repairs; Claude's was two tyres, as all five are within 1 s), **51-55 s four** (8, his own 52.5 s with 80 L among them). So four tyres
     cost about 20 s on top of the fuel there; service is sequential. Groups, not a fixed time: fuel, car and rules move them.
  3. Not decided (say nothing): between groups (one at 47.9 s), or far over (71 s and 213 s: repairs). A short fill with
     tyres can look like a long fill without: allow for laps since the last stop when stops are out of step.
  - **Falloff, same race:** each car's lap pace after the stop less its own before it, green laps within 1.8 s of its median,
    medians by group. Laps 2-8 after the stop: none +0.26 s, four +0.16. Laps 15-24: none +0.63 (10 cars), unclear +0.35 (4),
    four -0.13 (6). So old tyres cost about 0.1 s a lap at first, about 0.7 by the end of the stint: roughly 10-12 s over
    25 laps against 20 s in the box. 8 of the first 10 took none, the winner included. One race, tyres inferred.
  - **Checked against the drivers** (12-16, his screenshot of the league's Discord): car 38 says he took none (33.0 s
    stopped), car 9 says all four (52.9 s). Both groups confirmed by one car each. **44-45 s is probably two tyres:** car
    38 says left sides only looked the best option, halfway between 33 and 53 is 43, and that group's late falloff
    (+0.35) also sits between none and four. Nobody in that group has said so yet.
  - Left sides don't look best on these numbers: about 11 s more in the box, about 0.3 s a lap back late in the stint. The
    probable two-tyre cars finished P3, P11, P13 and P14 in GT3 (car 38 P5, car 9 P6). Four cars, so weak.

### Other cars' tyre times and tanks

- **Other cars' tyre times and tanks** (12-23, his): 11.7 s for 4 tyres under IMSA rules is one car (the Merc, the Glen
  12-20), "i honestly don't know if that's the same for every car"; other cars' tank sizes aren't in the session info
  either, but are in iRacing's car manuals. Both matter once Soma models other cars' stops. **The GT3 tanks, his, 12-23:** in
  the [brief](../brief.md) (Facts).

### Wets or drys, proved by lap times

- **Wets or drys, proved by lap times** (12-24, his: "I only need to hear it when it changes. Until we have proof that coming in
  would be faster than staying out"; "we can rely on [other drivers] if we know the difference. Like, hey, wets are faster").
  Not what the field picks: how much quicker one tyre laps. The other half, said once, is built (12-24, done list).
  **Measured (12-24), his class, each car's latest clean lap in the last 5 minutes, 3 cars or more on each tyre, medians 2 s
  or more apart:**
  - Glen 12-20 race: drys proved quicker at 3376 s, by 5.1 s a lap (3 cars against 24), about 6 minutes before his stop at
    3740 s. The track had turned very lightly wet at 2738 s, and the only car on drys then was no quicker for the first few
    minutes: the level turns before the lap times do.
  - Okayama 12-24 practice, very lightly wet with rain: wets quicker by 7.9 s (3 cars on drys, 5 on wets; thin).
  - Okayama 12-24 race: nobody in his class ran drys, so no proof: silent. Most wet recordings are like that.

  Claude's shape (?): one line when it's proved ("Dry tyres are 5 seconds a lap faster"), and "box" only if that gain over the
  laps left beats the stop. His to decide: how many cars, how big a gap, the words. Later: his "discover over time", the
  crossover per car and track from these recordings.
  **The stop it should have called (his question, mid-race: "when that moment came ... if that would have still allowed
  me to have one stop at the end, then we should have pit then"):** 4 to 3 came on lap 21 (2738 s, 7210 s left). He
  stayed on wets to the end of lap 29, at about 114 s a lap; on drys he then ran 104 to 106 s. At 3.19 L a lap on drys a
  tank runs 33 laps, so a stop at the end of lap 22 left one more just possible, lap 23 with a lap spare. So the dry
  tyre call is the strategist's too: the first lap the stop doesn't add one later.
  **Warning and cost (12-27, an agent, from the frames):** no forecast to read (the YAML's weather is one snapshot, never
  updated); the only lead was the rain stopping, its last shower 14 min before wetness 3 and about 19 min before drys were the
  faster tyre. Drys went from about 5 % slower to 7 % quicker in 10 to 15 min, at one wetness level (4 to 3). He ran about
  11 min on wets after drys were faster by class medians, roughly 30 to 35 s lost. Four cars that stopped on wets at 25 to 39
  min stopped again for drys at 45 to 55; 10 min more fuel would have saved most of them that stop (their stops look like
  repairs too; not proven). This set the 10 min spare in Strategy, Equal stints.

### Tyres on ovals in the grid plan

- **Tyres on ovals in the grid plan** (12-28, what's left of "Tyres on ovals", 12-13; the green stop built 12-28, in the
  [archive](../backlog-done.md)): the race plan said on the grid still never has tyres on an oval. The live box call goes by
  the caution call's even share of green laps; the plan could share the race's laps over the sets the same way.

### Tyres at the stop before a short last stint

- **Tyres at the stop before a short last stint** (12-28, his voice notes 18:07): "The amount of not optimal it is to take
  four tyres on a one or two lap stint, we got to fix that. The full tank strategy goes full tank, full tank, splash and
  dash, the four tyre stop, the last stop." "If the final stop is going to be a splash and dash or a shorter stint, that tyre
  switch should go to the stop before it." Today a set lasts 1.5 of the car's tank (his, 12-14) and goes on at the stop where
  it runs out.

### Tyres or not, decided in the box

- **Tyres or not, decided in the box** (12-16, from the same chat, a league driver's tip): where service is sequential the
  fuel goes in first, so there's time to read the tyre percentages once stopped and untick them. Car 9 expected 50s or
  60s, saw 77, 83, 85, 85, and was already in the air. His own were the same: LF 77, RF 83, LR 86, RR 89 after 24 laps.
  Suggested, not agreed: Soma reads the wear when he stops and says it while the fuel goes in ("Tyres are good, 77 at
  worst. Skip them?"). His to design: the threshold, the wording, and whether Soma unticks them. Not for IMSA rules.
  **Parked, his (12-16):** nobody knows the limit yet, so research first, with practice at Paul Ricard this week: pace
  against tyre % over a long run, and one side only (left or right) as an option, which he had not considered.
