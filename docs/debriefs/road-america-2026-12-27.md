# Debrief: official race, Road America

2026-12-27, official, multiclass, Road America Full Course, Mercedes GT3 (car 156), 180 min, dry, 60 cars.
**P27 of 60 (qualified P26), 84 laps, 20x.** Recording `20261227-110447` (qualifying and race), subsession 91056453. Release
build of 12-27 10:41.

**His** = what he said after the race. **Recording** = what the data shows (Claude's read; races.db and `soma.log`).
**Open** = his to decide. Each fix starts as a test from the recording. Tick an item here when it's merged.

## The race

Race session time in seconds. Positions overall.

| Lap | Time (s) | What |
| --- | --- | --- |
| 1 | 276, 370 | Two contacts, 4x each (8x on lap 1): the front bumper |
| 2 to 17 | | 124.7 s a lap, about 1 s off his pace later at the same fuel; P24 on lap 17 |
| 18 | 2524 | Stop: 74.2 L, 4 tyres, optional repair 41.8 s; 85.5 s in the box. "To not get lapped, spare 13 of 43 seconds of optional repair" |
| 19 | 2655, 2670 | Spin on the out lap, turn 1 curb on cold tyres, 2x + 1x |
| 27 | 3695 | Contact, 4x: right front wheel. Boxes the same lap |
| 27 to 28 | 3779 | Stop: 4 tyres, no fuel, optional repair 179.4 s; 196.1 s in the box. "To stay ahead of P31 Zhou in the McLaren, spare 2 minutes 58 of 3 minutes optional repair". Out P35 |
| 28 to 34 | 4022 to 4801 | Kirk, the overall leader, 1 to 7 s behind him for 13 minutes; "Kirk lapping you" 7 times |
| 43 | 5985 | Stop: 102.2 L, fuel only, 39.9 s |
| 45 to 46 | 6252, 6331 | "P8 Kirk in the McLaren lapping you, 5 seconds back", "P6 Kirk lapping you": 2 and 3 cars between them |
| 68 | 9154 | Stop: 69.8 L, fuel only, 28.0 s |
| 84 | 10800 | Flag, P27, 9.4 L left |

## A. Bugs: the fix is clear

- [x] **A1. "Lapping you" names a car with cars between** (his: "it said kirk was lapping me after one my pit stops but there
  were cars between me and him"). Recording, every car placed between its line crossings, the clock from the spotter's
  session time: at 12:56:34 Kirk was 3.4 % of a lap behind (about 4 s) with Bourdon and Jordaan between; at 12:57:53, 5.5 %
  with Bourdon, Tripode and Ciao. Right after Kirk's own stop (out at 5697 s). The call should go to the car that's next
  behind, or wait until the lapping car is. (Laps 28 to 34 were right: nobody between, Kirk 1 to 7 s back.)
  Merged 12-28: the cars between were lappers too (40 and 1, then 10), caught in the lane and never counted; only the
  nearest is counted now, and off pit road at once (`claude/lappers-grouped`).
- [x] **A2. The practice watch missed a read at each start** ("view irating_by_category already exists", 10:41 and 11:00): two
  opens of races.db at once both remade the rating views. Fixed on `claude/rating-views-race` (`472b4dd`): opening is one
  write; a failed open no longer locks the file. Not merged yet.

## B. Design: his to decide

- **B1. Blue flags said too often** (his: "what was the repeated blue flag calls"). Recording: 116 blue flag lines and 74
  "lapping you" in 3 hours. 58 were a bare "Blue flag" (iRacing's flag on him), at a median 68 s apart, 12 of them within
  30 s of the one before (12:02:44 and 12:02:49, say); 19 "Blue flag car ahead" (a car he was lapping). Kirk alone was "lapping
  you" 7 times over laps 28 to 34 while he sat behind. Decided 12-28 (his), merged 12-28: each mark
  once per car until it leaves the window; the bare flag is gone; no lapping calls while the rejoin call runs.
- **B2. Repair calls, clearer** (his: "I get confused with a leader lapping me pit call, and if that is still in line with the
  strategy. I need to watch that back"). "Spare 13 of 43 seconds" reads two ways (skip 13, or 13 to spend). He did both
  repairs in full. In the backlog (Pit stops, Repair calls, clearer).
- **B3. Cold tyres until it's clean** (his: "we spun on pit exit again ... the cold tires needs to be like every turn until I
  stop making errors like that"). Lap 19, 2x + 1x at 12 and 13 % of the lap, just after pit exit. In the backlog (Pit stops).
- **B4. The new car ahead** (his: "I want to know if they're on fresh tires, how much fuel they have ... their last lap, their
  typical lap ... so I know if I'm supposed to be faster than him or not"). In the backlog (Cars around you, Next car ahead).
- **B5. Top speed against the leaders** (his: Wood "had what felt like a higher top speed car setup than me ... match the top
  speed of the leaders and then develop a setting or a setup off of that"). In the backlog (Driving and setups).
- **B6. Damage, repairs and the last tyres, worked out live** (his, 12-27 night: "the big question in today's race, was how
  much time was i losing with the damage and was it going to be worth repairing ... do i pit super early and repair it at a
  stop cost, or wait til fuel window ... was tyres going to be worth it on the last stop ... confusion with putting tires on
  or not while getting lapped or preventing lapped"). Not in the backlog yet: waiting on his answer to the open question below.
  - **iRacing hides the repair seconds on track.** `PitOptRepairLeft` and `PitRepairLeft` read 0 on every frame of the race
    off pit road; the 42 s first showed at 2544.6 s, 21 s after pit entry (2523.7), short of the stall. The real cost is
    known only once he's committed to the stop.
  - **Contact shows live in the incident count:** lap 1, 0 to 4 (276 s) and 4 to 8 (370 s); lap 27, 13 to 17 (3695 s, the
    wheel, boxed the same lap). A 4x jump is a trigger; a light touch can bend the car at 0x.
  - **Repairs add on top of service:** lap 27, 4 tyres + 179.4 s repair = 196.1 s in the box. Repairing at the fuel stop saves
    the extra stop, not the repair seconds.
  - **His three questions, the sums:** (1) pit early or wait: about 1 s a lap to the lap-18 window is about 17 s, under an
    extra stop, so waiting was right; early pays only when the loss a lap beats an extra stop's cost over the laps to the
    window. (2) Repair or run it: 42 s against about 1 s a lap for 66 laps, repair was right; Soma can say this on pit road,
    when the real seconds show. (3) Tyres at lap 68: about even (C, tyres: about 20 s gained, a 21 s change).
  - **Lapping (Claude's read, his call):** on a road course under green, a lap down to the leader doesn't change where he
    finishes against the cars he races; only total time does. Being lapped while in the box is the cheapest way to be lapped
    (no yielding). "To not get lapped, spare 13 of 43 seconds" may chase a goal worth nothing. Goes with B2.
  - **The live shape (proposed):** start watching at a 4x **or when he says so on the question key** ("I've got damage":
    measure the loss from now; "boxing this lap": re-plan from this stop: fuel, tyres, and the repair when its seconds show).
    Loss measured lap by lap; top speed against the same cars is the cleaner sign (-2.9 km/h on the main straight with the
    bumper off). On track: the pit-early sum. On pit road: repair or not, with the real seconds. Timing catch: his rule is a
    spoken answer waits for the next call window; "boxing" needs its answer before pit entry.
  - **Open, his:** what the loss is measured against. Here the contact was on lap 1, so no clean laps of his own before it.
    Claude's pick: the median lap of the same cars in the race (as with Wood), his own clean laps from before the contact
    when he has them.

## C. His questions, answered from the recording

- **Where did Wood end up?** P25, two ahead, 84 laps, 20x. He stopped on laps 1 (106.5 s), 28 (40.7 s), 47 (217.8 s) and 73
  (17.2 s). His own stop on lap 27 for the wheel took 196 s; Wood's on lap 28 took 41, so Wood was gone. Wood lost 218 s to
  a repair on lap 47 and still finished ahead.
- **Is a front bumper repair 40 s on the Merc?** Not fixed: his Merc's optional repairs on record are 24, 34, 42, 124, 179,
  218 and 309 s, scaled to the damage; the small front-end ones were 34 (the Glen) and 42 (here).
- **What did the missing bumper cost?** About 0.8 to 1.1 s a lap from lap 2 to 17 (124.7 s against 123.8 at the same fuel
  later, the field 0.3 s quicker early): 12 to 17 s over the stint. The 42 s repair paid back over the 66 laps after it.
- **What did the tyres cost?** One set from his lap-27 stop to the flag, 57 laps, about 118 min. With fuel (0.01 s a kg) and the
  field's pace taken out, 0.03 s a lap for each lap of age: 1.3 s a lap by the last 16. Tread at his stops: 89 to 96 % on lap
  43, 69 to 90 % on lap 68 (LF worst); the end isn't recorded. A change at either fuel stop would have gained about 20 s,
  a 21 s change: about even. In the backlog (Tyres when they're cheap).
- **Slow on the straights?** (his, after the race: "setup felt good, maybe too good, was slow as hell on the straights";
  B5.) Every GT3's speed from its track position over 0.5 s (his own within 0.15 km/h of `Speed`), the medians of each car's
  passes, the 56 GT3s. Setup: wing 8 (9 in the 12-24 and 12-25 races), `road america endur.sto`.
  - **At the end of the straights he was 40th to 45th of 56.** Main straight 253.8 km/h (the other six Mercs 255.3, the top 5,
    three McLarens and two Corvettes, 256.1, Wood's Merc 256.1); into T5 256.7 (257.4, 258.3); into T12 262.5 (263.6, 264.8).
    The Merc is mid-field by model (BoP): McLaren and Corvette 0.5 to 1.2 km/h quicker than the Mercs, every straight.
  - **The damage cost about 1.5 km/h.** Against the other Mercs, into T12: -1.8 with the bumper off (laps 2 to 17), -1.4 to
    lap 27, -0.3 to -1.0 after the lap-28 repair. Main straight -2.9, then -1.3 to -1.8.
  - **Where the lap goes** (corrected the same evening: an earlier read here, from 0.5 s speeds, said he braked later and
    ran 3 to 10 km/h slower at the slowest point of five corners; on the brakes a 0.5 s average blurs, and braking later
    read as a deficit). Measured lap by lap instead, from track position (no speeds): his time from the line at every
    6 m of each of his 50 clean laps after the lap-28 repair, against Wood's median lap (41 laps; Merc, P25). His median
    lap 123.91 s, Wood's 123.52: 0.39 s. Per stretch, his median lap, and the share of his laps that lose there:
    - **The straights, about 0.22 s:** the Kink to T12 +0.10 (88 % of laps), S/F to T1 +0.06 (88 %), T3 to T5 +0.06 (84 %).
      1 to 2 km/h all the way along: drag, power or the tow.
    - **T14 +0.10 (84 % of laps)** and **T1 +0.08 (70 %**; 148 km/h at the slowest against Wood's 154), T6 +0.04, T3 +0.02.
    - **Where he gains:** T5 -0.09 (80 % of laps), T13 -0.06, T12 -0.05 (braking later), T7 and T8 -0.02.
    Drawing: the track coloured by where the time goes, and a bar per stretch (made by hand; Balance map in the backlog).
  - **Open, his:** the straights (setup: less drag, or the tow), and T14 and T1 (technique: he thinks he over-slows; the
    laps agree there, and he gains at T5, T12 and T13).

## Method

Track positions: his from his own line crossings (`lap_lines`, 256 a lap); every other car's interpolated between its lap
crossings (constant speed within a lap: a few % of a lap off). Wall clock to session time from the spotter's lines in
`soma.log` (12:02:31.517 = 3009.23 s). Blue flag counts from `soma.log`, every engineer line with "blue flag".
