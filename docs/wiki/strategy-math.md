# Strategy math: every number Soma works out

Written 12-10 for Chris: the plan is his only if he knows the math and agrees to it. Each section: what Soma
says, the formula, where it lives, and the questions to answer before relying on it. **?** marks a choice
Claude made that he hasn't signed off on.

## The goal of a race (his, 12-10, pinned; expected position added 12-18, order 12-19)

1. **Finish.** His DNFs are crashing out or reaching the incident DQ limit (track limits add up), not fuel.
   So the incident calls (section 5) are the main tools for priority 1.
2. **Beat the expected position:** his rank in the field by iRating. Beat who he's supposed to beat first.
3. **Beat the iRating line** (the break-even finishing position, section 6), when it's ahead of the expected position.
4. **Minimize race time.**

Every strategy call is judged in that order: a call that saves time (4) never risks the finish (1), and
time only matters where it moves him against the expected position (2) or the iRating line (3). The strategist's
fuller list, with keeping and gaining places, is in [mission](mission.md#who-speaks-his-12-18).

## 1. Fuel to the end (`Fuel.cs`)

**Says:** "fuel to the end" or "short by N laps", at the line when it flips and when a caution comes out.

- **Burn:** kept only from *clean green laps*: no caution, no pit road, and a fuel drop between 0 and 20 L.
  The last 5 such laps are kept; at least 2 are needed before Soma says anything.
- **Rate in L/min, not L/lap** (his call, 12-09): `L/min = sum(litres) / sum(seconds) × 60` over the 5 laps.
  **Changing (his call, 12-10, not built yet):** use the rate in the unit the race is fixed in. A **lap race** uses
  `L/lap = sum(litres) / laps` (its length in laps is fixed, apart from cautions and green-white-checkered
  overtime); a **timed race** keeps L/min (its length in time is fixed, but the number of laps changes with pace).
  Why: in the draft on ovals the lap time drops while the fuel per lap stays about the same. From races.db, clean
  green laps, "draft" = a car < 1 s ahead at the line: Daytona (flat out) 2.12 L a lap in the draft and alone,
  2.105–2.170 L over lap times of 48.6–51.3 s; Pocono (not flat out) 0.85 s faster *and* 0.1 L (5 %) less in the
  draft, because the tow lets him lift. Small samples (4 drafted laps at Daytona, 3 alone at Pocono).
- **Lap time used:** the median of the same 5 laps.
- **Laps left** (his, 12-11): those he drives until the leader finishes (section 4), the lap he's on included. A timed
  race uses section 4's estimate. A lap race starts from iRacing's `SessionLapsRemainEx`, the leader's count with its
  lap included; for fuel (12-18) his laps are where he'll be when the leader finishes, as in a timed race, because
  just before his own line, with the leader already across, the leader's count is one short for him.
- **Laps of fuel:** `fuel ÷ L/lap + how far into the lap he is`, where `L/lap = L/min × median lap ÷ 60`: the fuel
  counted from the start of the lap, as the laps left are (12-18 Monza: a box call 98% through a lap counted that lap
  whole and asked 40 L, not 36).
- **Short means short** (his, 12-18): enough when laps of fuel ≥ laps left; no reserve off. "We're short when that
  number is below the number we need."
- **Reserve** (his, 12-11; 12-18: only in the fill): **0.3 laps**, a setting ("just the 0.3 to make sure my car doesn't stutter",
  12-25), **and a whole lap only when one more may come**: a timed road race where his laps left would be one more with the leader or him
  quicker by the extra-lap setting (0.5 s a lap), or the leader on its best lap every lap, a leader a lap short of skipping
  its last stop, or no leader's pace yet; and an oval, for overtime. Until 12-25 the lap was always in it (1.1, then 1.3). Road America
  12-25, his call on lap 11: 1020 s left, 45 of them the leader's stop, 8.83 laps to its last line: 110.4 s a lap for one more, against
  its 123.0, and the race's fastest was 122.3. He took 35 L, had 5.1 left at the flag and came out half a second behind the car that undercut
  him; at 0.3 it's 31 L, 1.5 s less in the box; with the 3 % below, 32 L, 1.2 s.
  **And the laps after the stop at 3 % over the measured litres a lap** (his, 12-25; a setting). His ten road race stops, the mean lap after
  against the median of the last five before: Motegi +2.7 % (3 laps), **Ricard +2.2 (22)**, the Glen 12-20 -3.7 (6), +0.7 (27), +1.0 (15), the
  Glen 12-15 +0.1 (3), -0.4 (20), Road America +0.9 (8), +0.3 (7), Monza +0.1 (9). With 0.3 alone Ricard was 1.2 L short of the flag. The
  briefing's fuel has the 0.3 only: its burn is from whole races. The litres to add at a stop are `(laps left − laps of fuel + reserve) × L/lap`, up to the tank's space.
- **The fill counts the stop's own time** (12-20, his, the Glen: "not sure why I had > 1 lap spare"), timed races: his
  laps left are counted with the stop's fixed part (drive-through, box, launch; races.db) taken off his driving time:
  `ceil(progress this lap + (leader's time to finish − fixed part) ÷ his pace)`. Not the fill or the tyres: any error is
  then extra fuel. There: 43.5 s off, 85 laps counted (86 without, 85 driven), 54 L instead of 57. A lap race takes nothing
  off, as the leader's own stops move its end too. **Signed off, his, 12-20**, over his 12-11 "ignore the stop loss" (the
  loop came from the fill's time, which stays out), as long as the 43.5 s is measured: it is, per track and car, from
  races.db (the track's drive-through, his box-in, launch and fill start in that car); none there, nothing comes off.
- **With a plan said** (his, 12-20, the Glen: "Short 53 laps on fuel" on lap 3 after the grid plan: "yeah no shit"): the
  first line is silent if the fuel keeps to the plan's next stop, else "52 minutes to your stop" (laps in a lap race);
  leaving the box, "This stint will be 55 minutes"; the last stint, "Fueled to the end". Minutes = the stint's laps (to the
  box with the margin) × his typical lap. Without a plan, as below.
- **Cutting it close** (his, 12-18): within **half a lap** of running out or not (a setting). Said in litres: "Fuel
  to the end, cutting it close, 1.1 litres spare"; short: "Cutting it close on fuel, 0.8 litres short, save 0.1
  litres a lap" (the litres over the laps left). Wording placeholder.
- **The leader's extra lap** (his, 12-18: "how unlikely it will be that the leader causes another lap"), timed races:
  the leader's last line now comes after the clock runs out; at `time left ÷ (its laps left − how far into its lap)` a
  lap it would come before, and it would drive one more. The difference from its typical lap is how much quicker it
  must be. When that's at most **0.5 s a lap** (a setting, Claude's default), and his fuel covers the laps left but
  not one more, the fuel call adds "If the leader's 0.3 a lap quicker, it's one more lap, and you're short".
- **Said** at the line when the band (short, close short, close spare, enough) or the extra lap changes, leaving the
  box, and when a caution comes out.
- **Box this lap for fuel, by distance** (his, 12-18: "we need to know if we're going to make it to the pit box, or
  the finish line with the current fuel load and rate"): just past pit entry (the line until pit entry is known),
  short of the finish, and the fuel (`fuel ÷ L/lap`, laps of distance) won't reach his pit box the time after next:
  to the next pit entry, on to his stall (`DriverPitTrkPct`), and a lap more. **Road courses** box to reach the box
  with 0.0 (his: "the intent is to enter the pits or finish the race with 0.0"). **Ovals** keep **1.1 laps** more (a
  setting, Claude's default; his: "> 1 lap because the pits close on that first caution lap"). Monza 12-18: 2.29 laps
  just before the lap-12 line reaches the box after next (2.03), so the call comes a lap later, at 1.29 laps,
  reaching the box with 0.26 laps (about 1 L). **Practice and test drives** (his, 01-02): the same rule, the finish the
  session's clock (`time left ÷ his last lap + 1`; a test drive's clock is a week, so none), "Box this lap or you run out next lap"
  (his wording, 12-19), no service (he sets the fill for his run). The burn there is practice's own: the race's first line starts the race's.
- **One stop or more** (12-15, the Glen: "more than one stop" when one did): `whole laps of fuel in the car + a full
  tank's laps ≥ laps left`. It used to ask a full tank alone to cover the whole race left.
- **Under caution:** whether a full tank (`FuelMaxL`) would reach the end, i.e. whether a stop now would be the last
  one; its litres carry the reserve. Green burn throughout (his, 12-11: for safety, assume a green run to the end).

Parked (his, 12-11, until the proper strategy math):
- The call says the problem, not the fix (his rule from 10-11: every call carries what to do). Save vs
  stop vs wait needs the saving he can do at this track and the pit loss (backlog: "Every call carries its fix").
- **Closed 12-12 (his):** the burn starts from his races.db burn for this track, car and dry / wet (the briefing's
  Fuel line: the median of his green burns there) until this race has 2 clean green laps; then this race's own.
  Charlotte 12-12: a caution on lap 1 and another a lap after the restart left the call silent twice.

## 2. Leave or lose a lap (`PitLeave.cs`)

**Says:** a countdown in the stall while repairing: 30, 10, 5, 3, 2, 1, then "go".

- `margin = threat to pit exit − drive out − launch`; under green (his, 12-20, the Glen: lapped at pit exit "when I
  thought I left on time") also `− cushion (2 s, Soma's error) − out lap loss (4 % of his typical lap, his: "some percent of the lap time for the
  moment" until it's measured per track) − the car's gain on him a lap`, so he
  stays ahead through his out lap; just the cushion when the car is within 2 laps of its longest stint this race (it'll
  pit behind him). Both are settings.
- **Under caution** (his, 12-23, Talladega: "a small little cushion"): `− 3 s` against the pace car, a setting of its own.
  Without it "Go now" would have had him out 0.7 s behind the pace car: stall to pit exit took 8.7 s against the 8.0 assumed
  (three stops there: 8.0, 8.7, 9.2). It covers a slow getaway and his reaction. No out lap loss: he pulls away from the pace car.
- **One count at a time** (his, 12-23): while this one runs, from its first mark to "Go now", the repair countdown is quiet, then
  it's back. "Repairs done" is still said: he can go.
- **Threats** (his order): the pace car under caution; otherwise his class leader, then the car behind him on his lap
  ("Leave in 30 to stay ahead of P7"). The count runs to the earliest one he can still make. Too late (3 s past zero) with
  repairs left: "Let the leader by, 5 seconds", the leader and any cars within 2 s behind it, once a stop. Once a count
  has run out (his: "if I've let P1 go and the position ... I'm going to let everybody else go too. Until the leader or the
  position comes back around"), only the cars he let go count, each lap they come round ("or lose a lap to P7").
- **Threat:** the pace car under caution, otherwise the race leader.
  - Pace car: its speed is measured from its last two positions (laps per second). Time to pit exit =
    distance to exit ÷ that speed.
  - Leader: iRacing's estimated-time clock to pit exit, scaled by the leader's *last lap* ÷ iRacing's
    reference lap. When the estimate isn't there: distance ÷ (1 / last lap).
- **Drive out:** stall to pit exit distance (track fraction × track length) ÷ the pit speed limit.
- **Launch:** 2.5 s, the extra for getting going from a standstill. Measured on his Pocono stops: 12 s
  real against 9.5 s at the limit.
- **Silent when the required repairs alone run past the margin:** the lap is gone whatever he does.
- Checked: at Pocono he left with 18 s of margin and was out about 15 s ahead of the pace car.

- **Optional repair given up** (his, 12-11): once, on stopping, when the repairs won't all fit: "To not get lapped,
  spare N of M seconds of optional repair", `N = ceil(required + optional − margin)`, at most the optional; M = all
  the optional (N = M: none of it gets done). Over 2 minutes of optional it's in minutes (his, 12-15): "spare 3 minutes
  40 of 5 minutes 20 optional repair". How iRacing spends repair seconds on damaged parts is unknown. Assumes the
  repairs run one after the other with nothing after them (unchecked).

**Measured 12-11** (his stops in the recordings, read-only; 8 clean stops, 7 at Pocono, 1 at Bugatti): **launch out of
the box 2.1 s** (median; the setting is still 2.5, from one Pocono stop: his call), **braking into the box 1.8 s**,
both beyond the same distance at the limit. Left out: three Pocono stops where he stopped twice; two were misses he
backed up from (2.9 m at 743 s, 5.4 m at 3462 s, the 4-tyre stop), one rolled back 0.9 m.

## 3. Catch projection (`Handler.cs` CatchesBeforeFlag / Project, `Pace.cs`, `PaceWindow.cs`)

**Says:** "Faster than P5 by 0.4 seconds / Gap to P5 is 2.5 seconds / You'll be within 1 second in 3 laps", and
"P9 gained 0.4, 5.3 behind / They'll be within 0.7 seconds in 10 laps".

- **A car's typical lap** (his, 12-10): its last 5 green laps, the fastest and slowest dropped, the middle 3
  averaged. Both counts are settings ("Pace: laps looked at", "Pace: dropped at each end"). Needs 3 green laps;
  with 3 it's the median, with 4 the middle 2.
- **Car ahead, at the line:** his last lap against its typical lap ("Faster than P5 by 0.4": how this lap sat
  against their usual pace). **For what comes next** (whether he reaches them, laps to catch): his typical
  against theirs, so one lap doesn't make the projection jump. A car ahead is "caught" only if he gained this
  lap *and* reaches it before the flag on typical pace.
- **Car behind:** typical against typical for both the number and the projection (his call: it's about pace,
  not his last lap).
- **Before both have a typical lap** (the first laps): the gap change over the last lap both completed, as before.
- **Worth saying only if it closes before the flag:** `|gap| ≤ gain × laps left`. His rule from 12-09: 0.1 s
  faster but no catch by the end means silence; 0.05 s with a catch means it's said.
- **Laps to catch:** `ceil((gap − within) ÷ gain)`. "Within" is a setting: road courses and ovals apart (12-10:
  ovals run closer; 0.7 s there).
- **Fastest behind:** among cars within the range behind, the one gaining the most, if it passes the rule above.
- **Slowest ahead:** only when that car was quicker than him by at most 1 % of his lap, a setting (his, 12-11);
  the page shows what the percent is on a 90 s lap.
- **Gaps:** `CarIdxEstTime`, iRacing's own estimate, the same number as the relative.
- **After a pass** (`Passes.cs`): typical against typical ("you're 0.3 a lap quicker"); no gap within sight (3 s,
  a setting); nothing in a pack (car ahead within 0.3 s).

## 4. Laps left in a timed race (`Session.cs` EstimateLapsLeft)

His design (12-10): the leader ends the race.
- **Leader's laps left:** `floor((clock left + leader's progress this lap × pace) ÷ pace) + 1`, where pace is the
  leader's **typical lap** (middle 3 of its last 5 green laps; its best lap before it has one).
- **His laps left** (12-15, his fix): the laps he drives until the leader is done, at his own pace:
  `ceil(his progress this lap + leader's time to finish ÷ his pace)`, never past the leader's lap count. Behind 90.3 s
  GTPs on 103 s laps with 40 minutes left that's 24; it said 28. The briefing already counted this way (12-14).
- **Laps he's down don't come off** (it did until 12-15): they're behind him, and he still drives until the leader is
  done. Out of the Glen pits with 30 minutes left and laps down, taking them off said "Fuel to the end" on 15 laps of fuel
  with 19 to go.
- Before he has a lap time: the leader's pace (more laps, the safe side).
- **The leader's stops still to come** (12-25, Motegi; **his OK, 12-25**: a leader a lap short can save it and skip the
  stop, a lap more to race; no lap in the laps left for that, one in the reserve, 12-25): a timed road race, a leader of his class. Laps it's
  short = `its laps left − (laps in a tank − laps since its last stop)`, his own tank and burn; its time in the pits =
  `stops × the fixed part + laps short × L/lap ÷ fill rate`, taken off the clock it has to drive in and added to when it finishes. Fuel
  only, so it's the least it can be. There: 4 laps short, 22.9 + 4 × 3.19 ÷ 2.60 = 27.8 s; the race counted 11 laps (12 without,
  11 driven), 13 L instead of 16 (11 since the reserve lost its lap). Seven other road races: no lap count changed.
- Not yet counted: his own stops still to come, except the one he's about to make, in its own fill (12-20, section 1); a leader of
  another class.
- **The "+ 1" finish rule, measured 12-11:** in all 6 timed races whose recording covers the clock reaching zero
  (Tsukuba, Spa, Bugatti ×3, 12-08 night), the leader crossed the line once after zero and that crossing ended the
  race. The 5 older recordings stop short of it.
- **Once the leader takes the checkered** (12-22, Ricard): the lap he's on is his last, in a timed race or a lap race.
  iRacing's state goes to Checkered and its clock jumps to the time it gives the rest to finish (0 to 174.6 s there),
  counting that down; it isn't race time, so nothing reads it from then on. No fuel, fuel window or box calls either: his
  own checkered flag only comes near his line (65 s later there), and Soma read 110 s left and said "Box this lap".
- Everything above that says "laps left" in a timed race inherits this.

## 5. Incidents (`Incidents.cs`, `SafetyRating.cs`, `EventFacts.cs`)

**Says:** every incident with its kind and his count, "Off track, you're at 6x" (12-09). Then, in races, when his rate
is over the one he wants (his, 12-18): "You're over your incident rate, 3 clean laps to get it back". Within 4 of a
penalty or the DQ: "3 to the penalty". No "1 every N minutes" (his, 12-18: he needs the calls, not the rate).

- **The rate he wants:**
  - **Official races** (YAML `WeekendInfo.Official`): the corners per incident (CPI) that hold his safety rating,
    from his chart (12-18, "iRacing: Required CPI For License Level", a community estimate; iRacing doesn't publish
    the formula) at the licence he holds now (`LicString` of his driver entry, for this car's category). The race's
    allowance is `laps × turns ÷ CPI`, rounded down, for the rating he wants (his setting, 3.00 by default): 23 on a C, 33
    on a B, 48 on an A. **Below that rating, what gets him there** (his, 12-24: "the goal safety rating is a 3, but the
    goal corners per incident is about 65"): the need just under the last whole number on the way, 64 on an A for 3.00, or
    what holds the wanted rating if that's more. The rate line below goes by the same number.
    **Why 3.00 takes less than 2.85** (his question, 12-24): iRacing moves the rating about 0.4 extra when it crosses a whole number,
    up or down, so 3.00 is where a rating falls to from above, not where a climb lands. Climbing past it takes 64 on an A and
    lands near 3.40, which needs 66. In his races: D 2.77 to 3.36 and A 1.98 to 2.59 in one race each, where a clean oval race
    without a crossing gave 0.1 to 0.25.
    **Checked 12-24** on his official races since 12-08, the rating before and after each: the chart called up or down right on
    all 33 changes it could be checked on (races only, same licence class; incidents as Soma counted them). A chart without
    the drop at each whole number gets the same 33, so they don't prove the drop; Okayama 12-24 does (209 corners, 4x = 52
    each: 59 needed with the drop, 46 without; his rating went down), one race.
    A lap allows
    `corners per lap (TrackNumTurns) ÷ CPI` incidents. Example: A 3.00 needs 48, so at the Glen (11) 0.23 a lap.
  - **Hosted races:** the first penalty spread over the race: `line ÷ race laps` a lap, or in a timed race
    `line × his typical lap ÷ race clock` (his best before he has a typical lap).
- **Over:** official `count − laps done × allowed a lap`; hosted `count − line × share of race done` (the budget).
- **Laps to get it back:** `over ÷ allowed a lap`, rounded up: the clean laps that bring him back within it.
- **The chart as a table:** within each whole SR the CPI climbs in a straight line and drops back at the next whole
  number; each class sits one SR step above the one below. CPI at the start / end of a step, on the Rookie's scale
  (class k starts k places along): 5/10, 8/14, 11/20, 16/30, 23/44, 33/64, 48/93, 71/136, 103/198. Read to the
  chart's grid. **?** iRacing's own corner count for SR is assumed to be `TrackNumTurns`; not checked.

## 6. iRating (`IRating.cs`), the community's estimate, not iRacing's code

- **Chance he beats one driver:** Elo-style with scale `1600 / ln 2`.
  `a = e^(−mine/s)`, `b = e^(−theirs/s)`, `P = (1−a)·b ÷ ((1−b)·a + (1−a)·b)`.
- **Expected score:** the sum of P against everyone in his class.
- **Change if he finishes Pth of N:** `(N − P − expected − (N/2 − P)/100) × 200 / N`.
- **Strength of field:** `s · ln(N ÷ Σ e^(−r/s))`.
- **Break-even ("iRating line"):** the worst finish that still gains.
- **"Plus N iRating available" after a pass:** the *total* estimated change if he finished one place
  higher, not the extra over his current place (his, 12-11: the total is the reminder he wants).
- Everyone counts as a starter; DNFs aren't modelled.

## 7. Pit box and pit service (`PitBox.cs`, `PitStop.cs`)

Distance counts only, no strategy: "Box in 5…1" from his distance to the stall, and on entering pit road
the service he's set ("4 tyres, fuel and tearoff"). Under caution: fuel and tyres in one line.

## 8. Box ahead of the leader (`BoxAhead.cs`, the briefing's plan)

From his old endurance spreadsheet (his, 12-13): the biggest gap to class P1 that still lets him stop and come out
ahead of the leader on the road, so the stop doesn't drop him into the leader's traffic and blue flags.

- `limit = leader's lap − stop − margin` (briefing: "Trail P1 by under X s"). Live, the same in road terms:
  `cushion = leader's time to reach him on the road − stop − margin`.
- **Stop** = drive-through (his green stops at the track, none with repairs; every car's until he has 3, as their
  repairs aren't known: 12-15, damaged cars took the Glen's 29 s to 49) + box in + launch (his, in the
  car) + fill (fixed + litres ÷ rate, his fuel-only stops in the car) + **tyres** (a setting, 21 s from his one Glen
  tyre stop; the league's service is sequential). Litres: what's still needed to the end with the reserve, up to the
  tank's space.
- **Pit rules** (his, 12-15; built 12-23): iRacing's default fuels, then changes tyres (fill + tyres, above). IMSA, NEC
  and DTM do both at once (the series' `AltAssetTag` in the session info, read live; a switch in the briefing): the
  stop is fixed + **the longer of the fill and the tyres**, tyres 11.7 s by default (a setting: the Merc's two IMSA
  stops at the Glen, 12-20). Under those rules **tyres are taken whenever the fill outlasts them** (his, 12-23: "change
  tires when they're free"; at 2.6 L/s that's from 30.4 L), else by the set's life as below. Cheap but not free waits
  for the tyres' cost per lap. Every stop's cost and tyre choice goes through these (box call, briefing strategies,
  Stints row, box-ahead row, grid plan).
- **Margin:** 3 s, as the blue-flag mark (setting).
- **Leader:** his class leader (places are in class since 12-13); gaining at typical against typical pace.
- **Only if it doesn't add a stop** (his, 12-20, the Glen: "we only pit ahead of someone if the number of stops does not
  increase"): stops = `ceil((laps left − laps before the stop) ÷ a tank's laps)`, boxing at the next pit entry against
  running this fuel out. More: none of the calls below, and no service set. With a stop still to make, the lapping call
  answers instead: "The leader will lap you in 2 laps. Boxing now adds a stop, stay out, planned stop in 31 laps".
- **Says** (at the line, at once: strategy can cut in any time before the pit, his 12-13; a call window is a setting): while a stop is due, every lap once the cushion runs out
  within 3 laps (setting): "Box within 3 laps to stay ahead of the leader, no extra stop", "Box this lap…". Once it's gone: "Too
  late to box ahead of the leader. Stay out till they're by", then, at the pit entry before the lap the leader
  catches him: "The leader will catch you this lap. Box this lap" (his: in the pits as they come by; "Leader's by. Box
  this lap" if they get by sooner than the pace said). Each "box this lap" arms "Box, box" in the call window before pit
  entry (a setting, 1 or 2 back); on an oval at spot 2 (01-01, his: at Chicagoland that window ran into his braking for the pits). Decided 30 m past pit entry, on track, his pit-road flag off; pit entry learned from
  the cars that use it. Tyres when they're free (they go on with the fuel and the fill takes as long, 12-20) or the set would pass
  1.5 of the car's tank as built in the next stint (his, 12-14; the Merc's 106 L: 159 L), else fuel only. The set's life counts
  **green running only** (his, 12-28: "160% should be based on green flag running only"): its green laps × burn and the next
  stint's, never the formation, a caution, the reserve or fuel left at the flag; live, the burn on the set under green. **A short last stint**
  (his, 12-28: "if the final stop is going to be a splash and dash or a shorter stint, that tyre switch should go to the stop
  before it"; his old sheet's flex stint): at the stop before the last, when the last stint is no longer in whole laps (an even one too, his 12-28), the set
  won't reach the flag and a new set from there will, the tyres go on there and the last stop is fuel only. The box call, the
  briefing's strategies and the grid plan share it (`BoxAheadWatch.TyresBeforeShortLast`). **Ovals:** tyres by the
  caution call's even share of the green laps (his, 12-28: "we can have that call for a green flag pit stop too ... it'll be
  on me for now to manage the risk"); fuel only without a set limit. Silent when fuel brings him in first (the fuel call's), under caution, or
  without a drive-through and fill rate at this track and car.
- **The Glen, Merc, 12-13 test drive:** lane 29 s, box 1.0 s, launch 1.4 s, fill 1.3 s + litres ÷ 2.6 L/s; his typical
  lap 1:42.6, burn 3.4 L, tank 84.8 L (106 × 0.8 BoP). 90 min ≈ 54 laps ≈ 188 L: two stops, the first a full tank.
  That stop is about 65 s fuel only, 86 s with tyres; at a 1:41.6 leader (his lap less his road gap): trail by under
  about 33 s, or about 12 s with tyres.
- **Signed off (his, 12-13):** the gap limit, the stop's cost, tyres after the fuel (sequential: one Glen stop measured,
  21 s), the wording.

## 9. Strategies and one stop fewer (`Briefing.cs` Stints / OneStopFewer, `BoxAhead.cs` Fill)

His endurance sheet's strategies (his, 12-13; signed off the same night), picked in the briefing:

- **Full tanks + a splash** (his "conservative with refuel"): start full, every stop fills, the last tops up.
- **Aggressive** (minimum fuel per stint): the race's fuel in equal parts, start and every stop. Live: what's still
  needed ÷ the stops still needed (each at most a tank). The Glen: 62.7 L each.
- **Full, then even** (12-14): start full, then each stop the even part of what's still needed; no spare.
- **Full, then even with spare** (the default since 12-27, his: "full then even with margin"; its own bar since the same
  morning, his five: Full tanks, Full, then even, with spare, Even stints, Save a stop): start full, then each stop the even
  part of what's still needed, **plus a spare** at every stop but the last, up to a tank; the last takes what's left. The
  spare is minutes of fuel (a setting, 10 by default: his, "a nice round number to start out with while covering weather
  concerns"; minutes, not laps or a percent, as rain and a pit window move on a clock), litres = minutes × his burn a
  minute. It costs no pit time if he stops as planned (it comes off the last fill), only the weight: at the Merc's
  0.005 to 0.012 s a lap per kg, about 1 to 2 s at the Glen. Why: the risk of even stints is "losing the ability to go
  longer in case there is weather on the way or traffic in the pit window" (his). Measured for it (backlog, Strategy,
  Equal stints): 2 of his 74 races had 2 green stops; a drying Glen wanted about 10 min. The grid plan (none saved) and
  the live fill follow it; his saved strategy, if Full tanks, stays Full tanks.
- **One stop fewer**: full tanks, one stop fewer, on a saving burn = (stops × tank) ÷ the same laps (before green, race,
  reserve). Its time budget: the dropped stop (lane, box, launch, fill fixed) + the litres no longer added ÷ the fill
  rate, spread over the race's laps; target lap = his typical + that; target burn a minute = burn a lap ÷ target lap.
  The Glen: 3.07 L a lap by the litres, 3.03 in whole laps (since 12-27): 1.76 L/min at 1:43.3 or faster (pushing: 1.99), a 12 % cut, 40 s to spend.
  **Whole laps** (12-27, his: "if the formula is wrong, let's fix it"): the burn is then lowered (0.05 % steps) until every
  stint runs whole laps to the box with the margin and the last tank reaches the flag; it was 5.1 L short at Road America.
  Never "best" on the bars (his: the saving isn't tested): its time says "if you can save that much (untested)".
- **Stops in whole laps, fills that fit** (12-27, his screenshots): a plan's stops are counted as its stints run (a tank
  runs the whole laps that still reach the box with the margin, so 88 laps on 53 L tanks is 7 stops, not the 6 its litres
  say). The best strategy's "best" is boxed; each stop's line under the bars has its own row.
- **Each stop fills as the box call sets it** (his, 12-29: "the briefing's fill should match what is actually performed in
  race if all goes to plan"): the laps of fuel still to run with the box call's reserve (the spare, 3 % over on the laps
  after the stop, an oval's lap), less what he arrives with, split by the strategy, up to the space in the tank, in whole
  litres (`BoxAheadWatch.StopLitres`; the briefing's lines, its Stints row and the grid plan all use it). Was: the plan's
  litres split in advance, the leftover carried to the next stop; Motegi's splash read 2.4 L where the box call sets 3.
  The strategy's split counts the stops on what the tank must hold, his arrival fuel too (12-29: 84.3 L needed on 1.9 L fit
  a tank but not its space, so Full, then even brimmed it and left a lap's splash).
- **Stints run as the box call does** (his, 12-19: the briefing stopped Ricard on lap 22, the box call would say 23):
  the formation burns its laps (his Formation box, else Soma's), each stint runs the whole laps its fuel covers while
  still reaching the box with the margin (road 1 L, ovals their laps), the last runs to the flag; a stop fills to the
  tank at most. Was: the laps split in proportion to each stint's fuel, which spread the reserve over every stint.
  Each strategy shows its fuel at the green, arriving at each stop, and at the flag.
  **The fuel window, hatched** (his, 12-27: "a crossing pattern laps before the stint is due to end"): each stint's last
  laps, from the lap its stop's window opens to the stop. The live call's rule (`FuelWindowWatch`): boxing at the end of
  lap L adds no stop when the stops from this one on, a tank each at most, cover the laps after L; the earlier stops as
  planned (`Briefing.WindowOpens`). The Glen's 54 laps on 24 lap tanks: laps 6 and 30 whatever the strategy, so even
  stints show the shortest windows (their stops come earliest).
- **Sets the service** (his, 12-18 after Monza: "if it says box, it should set the services for me"): every box call
  with a service sets the stop's fuel and tyres in iRacing (the SDK's pit command, as DRE does); live only, logged. It
  used to wait for a confirmed strategy (a tick in the briefing, or a saved race plan, for that track and car); at
  Monza it said 40 L and iRacing's autofill put in 34.

## 10. Tyre cost per lap, in the Debrief (`Debrief.cs` Runs) **? awaiting his sign-off**

**The run plans** (his, 12-19, `RunPlans.cs`) use these same runs, so a run means one thing everywhere. Fuel plan: in
one session, heavy, light, heavy runs (2 used laps each, the light one 30 kg or more under both): fuel cost = (mean of
the heavy runs' median laps − the light run's) ÷ (their kg difference); the heavy runs either side cancel steady drift.
Its median over every set replaces the placeholder below, in the Debrief and the briefing. Tyre plan: the tyre cost of
each run with 8 used laps or more, a race stint included. Each shows in the briefing's checklist, Thin after one, Known
after two.


His ask (12-18): a fuel placeholder so the tyres' cost can be tested. Per run (his laps between visits to pit road):

- **Used lap:** timed, off pit road, green, not the run's first lap, and within 2 % of the run's median (a setting; a
  slower lap is a mistake, not pace). **Incident laps stay in** (his, 12-18: pushing for the limit in practice, a
  track-limits lap is about as quick, just not a race lap); the Runs table counts the used laps with no incident as
  race laps.
- **Lap time = base + fuel kg × fuel cost + run lap × tyre cost.** Fuel kg = the lap's average tank (start and end at
  the line) × 0.75 kg/L (iRacing's GT3 density; not yet kept per car). Fuel cost is the panel's, 0.01 s a lap per kg
  since 12-27 (the Merc measured 0.005 to 0.012: the Ricard race's fuel-only stop and the 12-19 test's runs agree; was
  0.035, his from Gemini, unverified, 3 to 4 times too high). Tyre cost = the least-squares slope of (lap time − fuel kg ×
  fuel cost) on the run's lap number, over 4 used laps or more.
- **The Glen practice, 12-15:** run 1 laps 1–14, 13 used (8 race laps), median 1:43.193; run 2 laps 16–19, 4 used.
  Paul Ricard test drive 12-18 (21x in 15 laps) is why incidents can't drop a lap.
- **?** Whether a straight line is the shape (tyres often fall off late, not evenly); the 4-lap minimum; the 2 %.

## 11. Fuel window and boxing early (`FuelWindow.cs`), his rules 12-20

His ask after the Glen: "I need to know I'm now able to stop for fuel without increasing the number of total stops",
and "i can technically stop a couple laps early every stint if the last stint still has enough fuel": the laps spare
are one pot for the race, and "on the grid it could say how big that pot is".

- **The pot**: from the start of the lap he's on, F = whole laps the fuel in the car runs (reaching the box with the
  margin), T = the same for a full tank, L = his laps left. The fewest stops S = ⌈(L − F) ÷ T⌉; spare = F + S × T − L.
  Nothing when F ≥ L. The Glen (106 L, 3.26 L a lap, 1 L margin: T = 32; 85 laps): on the grid 32 + 64 − 85 = 11; after
  stop 1 on lap 29, 32 + 32 − 56 = 8; after the spin stop on 37 filled him again, 32 + 32 − 48 = 16.
- **The window** opens on the first lap where boxing at its end adds no stop: spare ≥ F − 1 (the same rule as the box
  call's "boxing now adds a stop", a test holds them together). Box by lap = laps done + F. Spending the pot early
  moves the next window's close in, not its open: stop 1 at the Glen on lap 20 would have left none for stop 2.
- **Error bars** ("we're using burn from last 5 laps in a changing race ... need to put error bars on the observed burn
  rate"): the counts are made at his highest and lowest burn of his last 5 clean green laps (the Glen: 3.14 to 3.40 L
  against a 3.26 median, 2 to 3 laps of spare). In a timed race the highest-burn end also counts the leader's extra lap
  when it's within the fuel call's border. **Said is the least** ("read the minimum, can't hope there's more laps to
  spare"), worded his way (12-20: "spare" sounded like too much fuel on board): "box up to 8 laps early". The window opens and "box by" counts at the highest burn.
- **When it's said**: with the plan on the grid; leaving the box with the stint ("This stint will be 59 minutes, box up
  to 7 laps early"); the window once a stint ("Fuel window open, box by lap 30"), not when the stint starts open; at the
  line when the error bar no longer overlaps the last one he heard, a lap apart counting as overlap (whole laps,
  rounded down: rounding alone moves one by a lap), "Box up to 9 laps early now, was 11"; when even the lowest burn needs
  another stop count, "One stop now, box up to 5 laps early"; none left, "No room to box early, box on lap 61". No change is said
  until he has 5 clean green laps of his own.

## 12. Where a pitting car comes out (`CarPits.cs`), his design 12-24

- **Out of the pits at** = when it went in + the pit lane + its stop.
  - **Pit lane**: the middle one of the cars seen through it this race, less the time they stood still.
  - **Its stop, fuel only** = the seconds before and after the fuel + laps of fuel × L a lap ÷ fill rate, all from **his own
    stop this race**: the level rising in his box (2.65 L/s in the Merc). A wait or a repair isn't fuel: over 3 s either
    side counts as 1.
  - **Laps of fuel it needs**, the least: laps to the flag − laps left in its tank (the class's full tank at his burn, less the laps since
    it last stopped), never more than it has used.
  - **Four tyres**: his own tyre times (settings): 21 s more after the fuel; with the fuel under IMSA rules, 11.7 s in all.
- **He's at pit exit at** = now + the laps to there × his typical lap, the rest of an out lap slower. **The gap** is the difference,
  worked out again as it's said.
- **Not placed at all**: a car with a black flag or damage to fix, until it leaves its box; its time there isn't fuel and tyres (12-25).
- **What the stop was**, as it leaves: within 4 s of the fuel, no tyres; within 5 s of fuel + tyres, four; under the fuel by more
  than 4 s, it stops again; anything else isn't named.
- **Worked example** (`CarPitsTests`): 40 laps, 30-lap tank, 0.8 s of filling a lap, 4 s around it. A car in at the end of lap 13 has
  17 laps left and 27 to go: 10 laps, 8 s, a 12 s stop. With 25 s of pit lane it's out 37 s after it went in.

## 13. Costed strategies (`CostedTyres.cs`, `Briefing.cs` Costed, `BoxAhead.cs` PricedTyres), his design 12-29 **? awaiting his sign-off**

His ask (12-28, after Motegi practice): "use the fuel and tyre costs in the strategies"; then (12-29) "list them below the existing
strategies so that when i click race this it's not confusing to soma which strat we're using".

- **The same strategies again, below the plain ones:** the same stints and fuel, each its own Race this.
- **A lap = the typical lap + (kg aboard − baseline kg) × fuel cost + (laps on the set − mid-stint) × falloff.** Baseline (his,
  12-29: "half tank, mid stint as a baseline"): half the tank as filled this week (the Merc at Motegi, 106 L × 0.8 BoP = 84.8 L,
  so 42.4 L × 0.75 kg/L) and half the laps a full tank runs (Motegi 25, so 12.5). Moving the baseline moves every costed total
  by the same amount, so it never changes their order; it keeps a costed row next to its plain twin. A stint from s litres over n
  laps averages s − burn × n ÷ 2 aboard; a set is new at the race's start and at a stop that takes tyres. Fuel cost: the
  briefing's (measured, else the setting); falloff: the median of the tyre plan's runs here, below zero read as none.
- **Tyres by price** (his: "if we show that the tires cost more than a stop, then we choose to not or to change tires"): every
  combination of tyres or not at each stop, priced as the wear (falloff × the ages summed over each stint's laps) plus what
  tyres add to each stop under the race's rule (all of their time one after the other; together, only what outlasts the
  fill). The cheapest wins; a tie goes to the fresher set (free tyres are taken). A set past its life (green litres against
  the life setting's share of the car's tank) is never a choice; with none possible, tyres at every stop. 6 stops at most
  (64 combinations); past that, the life rule. Checked against his old sheet (`scratch.gs`): the same shape, every
  combination with the impossible dropped and the best kept; its tyres were a rule, never a gain.
- **Live** (his: "we should try and rework the optimal strat"): with a costed plan saved, the box call prices the tyres again
  at each road stop from the race as it stands: the set's green laps and litres at pit entry, the next stint the whole laps
  this stop's tank covers to the box with the margin, the rest in even stints of a tank at most. The falloff is the one the
  plan was saved with. Ovals keep the caution call's share.
- **Motegi, his 90 min plan:** a set 25 laps old with 26 to go at 0.05 s a lap per lap: kept, 48.75 s of wear; changed,
  21 + 16.25 = 37.25 s. At his falloff after practice (about zero), no tyres unless the set's life needs them.
- **?** The straight-line falloff (tyres often fall off late); the 0.75 kg/L for every car; a costed plan in a timed race
  that saves enough pit time for another lap (his sheet ranked most laps first), not seen.

## Not modelled yet (strategy he might expect)

- **Pit loss:** time lost to a stop (lane time − the same distance at racing speed + service time). Needed
  for "pit now or stay out" and undercut calls. **Parts measured 12-11:** a stop = drive-through (per track in
  races.db, 23–55 s) + 1.8 s into the box + service + 2.1 s out. **Fill rate, first estimate:** time stopped ≈ 3.4 s
  + litres ÷ 7.8 L/s (ARCA at Pocono, five fuel-only stops of 4.8–18.1 L). No sports-car refuelling recorded yet.
- **Tyre wear vs lap time:** a straight line per lap on the set (section 10), used by the costed strategies (section 13);
  the caution call still spreads the sets evenly.
- **Box or stay out under caution: priced in places** (his design, 12-12, to build). Today's tyre rule only spreads
  the sets evenly (any unused set with few laps left says box), so it could send him in three times in a 40-lap
  race. His model:
  - **Stay out costs** the places the fresh-tyre cars take over the laps left: fresh-tyre gain = (his lap now −
    his lap on fresh tyres, both measured this run) × green laps left.
  - **Box costs** the cars ahead that stay out ("if I see the people stay out ahead of me, I'm not pitting").
  - **Worked example, Charlotte trucks 12-12** (20261212-170158): 30.2 s on fresh tyres, 32.3 s after 24 green laps
    (+2.1 s, about 0.09 s a lap a lap, steeper later). Caution with 5 to go; everyone around him boxed, the leader
    too, and he stayed out: P1 on the caution laps, restart with 2 to go. His estimate: about 3 places on pace (P1 to
    P4); he finished P12, most of it from getting loose out of turn 2 and being hit. Boxing would have cost about 0.
  - **The call** (his OK, 12-12): on the caution lap, as the cars ahead reach pit entry, who's in: "Leader's boxing,
    5 of the 6 ahead are in", then box or stay out before his own pit entry. "Box" / "Stay out" pre-rendered like
    the spotter's phrases (renders take 1-2 s). To measure first: seconds between the cars ahead reaching pit entry
    and him, under caution; pit entry per track (learned like pit exit).
- **Fuel to add:** "add 23 L to finish" (`laps left × L/lap − fuel + margin`) is one step from what
  exists.
