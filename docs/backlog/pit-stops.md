# Pit stops

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Pit loss, measured on purpose**: a pit test in practice
- **Pit exit timing from the exits on record**: for Leave or lose a lap
- **Getaway time from his own stops**: 2.1 s today; learn it per car
- **Where his box is in the pit lane**: "your box is 10 seconds in"
- **Box call buried**: a box call should outrank the rest
- **One countdown in the stall**: the leave count replaces the repair count
- **Pit road**: "limiter" when you enter without it
- **Cold tyres until it's clean**: keep warning every corner after a stop
- **Repair calls, clearer**: what "spare 13 of 43 seconds" means, and repair costs
- **Box call before the braking on a road course**: measured from his stops, as ovals got spot 2
- **Damage from the dash light**: call it while driving, as FGR's Paige does

## Full text

### Pit loss, measured on purpose

- **Pit loss, measured on purpose** (12-10, his: race stops are sloppier than a clean measurement). A formal
  number per track and car wins over the race database's average. Claude's suggestion: a "pit test" in practice
  (a clean lap, then a lap through pit lane at the limit without stopping; Soma times the difference = the
  drive-through) or typed in by hand. Race stops stay as the fallback and a check.

### Pit exit timing from the exits on record

- **Pit exit timing from the exits on record**: store iRacing's estimated-time clock at each exit in races.db's stops
  (his and every car's), rebuild races.db (his OK), seed `PitExitEstS` for Leave or lose a lap. Pit exit's position is
  already seeded (12-14); the clock adds the corners.

### Getaway time from his own stops

- **Getaway time from his own stops** (12-23, Claude, Talladega): the leave-the-pits count adds a fixed 2.1 s to get going
  (Pocono and Bugatti); his Talladega stops took 2.1 to 3.3 s. Learn it per car from races.db, 2.1 until there are stops.

### Where his box is in the pit lane

- **Where his box is in the pit lane** (12-20, his: "dre would tell me before the race where the box was in the pit lane").
  iRacing gives his stall, races.db pit entry and exit; e.g. "Your box is 10 seconds in". On his sheet first, then when it's said.

### Box call buried

- **Box call buried** (12-12 Charlotte): "Box. Fuel to the end, 4 tyres" came 2 s after "5 laps to go" and 10 s after
  "Pace car is rolling"; he didn't hear it. A box call likely outranks the rest (first, or alone).

### One countdown in the stall

- **One countdown in the stall** (12-09, his, not built): once "Leave or lose a lap" runs, it replaces the repair
  countdown (Pocono caution 10 interleaved them).

### Pit road

- **Pit road** (Claude): "limiter" if he enters without it (`OnPitRoad` + `EngineWarnings` bit);
  "traffic coming" at pit exit.

### Cold tyres until it's clean

- **Cold tyres until it's clean** (12-27, his, after Road America 12-27 (`20261227-110447`, 180 min, P27 of 60): "we spun on pit exit again. I hit the curb in turn 1 and spun
  ... We need to make it annoying. It's like it needs to be a punishment. Like the cold tires needs to be like every turn
  until I stop making errors like that"). The cold tyres call (before pit exit) once is too little: a short line before
  every corner on the out lap, until the tyres are up to temperature or he's done a clean out lap (his to pick). Again
  after a spin on cold tyres. Read the spin in the recording first: where, how many seconds after pit exit.

### Repair calls, clearer

- **Repair calls, clearer** (12-27, his, after Road America 12-27 (`20261227-110447`, 180 min, P27 of 60): "I get confused with a leader lapping me pit call, and if that is
  still in line with the strategy. I need to watch that back"). What Soma said: lap 18, "To not get lapped, spare 13 of 43
  seconds of optional repair", then "Optional repairs 43 seconds"; lap 27, "To stay ahead of P31 Zhou in the McLaren, spare
  2 minutes 58 of 3 minutes optional repair". He did all of both (41.8 s and 179.4 s). "Spare" is unclear: skip that much,
  or that much to spend? His to word, after he watches it back; and whether it fits the strategy.
  - **Repair times, his question** ("front bumper repairs on the merc take 40 seconds, idk if that's a static thing"): not
    fixed. His Merc's optional repairs on record: 24, 34, 42, 124, 179, 218, 309 s; they scale with the damage. The small
    ones (34 at the Glen, 42 here) were front-end knocks.
  - **What the damage cost**: from lap 1's contacts to the lap-18 stop he ran 124.7 s a lap at the same fuel as his
    123.8 later, the field 0.3 s quicker then than later: about 0.8 to 1.1 s a lap, 12 to 17 s over 15 laps. The 42 s
    repair paid back over the 66 laps after it.

### Box call before the braking on a road course

- **Box call before the braking on a road course** (01-01, the rest of Chicagoland's bug, built for ovals: spot 2). On a road course
  "Box, box" still goes at the start of the call window before pit entry. Where he brakes for pit entry, measured from his stops on
  record at the track, would place it before his braking, not the entry line. Nothing seen wrong on a road course yet.

### Damage from the dash light

- **Damage from the dash light** (01-01, his: "yeah backlog it", after the FGR comparison). Soma sees damage only through
  `PitRepairLeft`, which stays 0 until he's in the stall. iRacing's `EngineWarnings` has the dash repair lights while
  driving: 0x80 required, 0x100 optional. It's in every recording's frames, and Soma doesn't read it.
  - **How FGR's Paige does it** (`Engineer.cs` DamageLight, FGR `16a7bb6`): either bit on for 0.75 s = new damage, "We've got
    damage." (+ "You've got a fast repair."). After 2 clean laps (3 on an oval) she compares his median lap before and
    since, the damage lap left out: under 0.15 s a lap "Pace looks fine", else the seconds to the end and whether a stop
    pays. Their caveat: the light doesn't say how bad; at Talladega 12-23 the repair flag came with only the optional bit on.
  - **First case:** Motegi 12-29 (`20261229-190919`), race: 0x100 on 27:37.0 to 29:17.1, 0.2 s before the 7x contact
    (27:37.2), off when the fast repair was used in the stall. 0x80 never on; `PitRepairLeft` and `PitOptRepairLeft` 0 in
    every frame, the black flag stall included. Stint 2's incidents (9x to 13x) were off tracks, both lights off. Paige
    called it at 27:38 (0.75 s hold).
  - **The case he meant:** Motegi 01-01 (`20270101-200252`, session 2). 0x100 came on at 1:06:32.07 **with no incident**:
    the car on his right (spotter "Car right" 3989.95 s to "Clear" 3992.68 s), no points given; his last incidents were
    1:01:29 (the pit-exit spin) and 1:04:17. It stayed on to the end of the session (2:43:28). At the second stop
    `PitOptRepairLeft` showed 13.7 s as he stopped (7002.1 s) and held there through the fuel and tyres (19 s); it counted
    down from 7020.9 s and read **4.2 s at 7034.1 s when he left**, then 0: iRacing clears it as the car leaves the box, so
    0 at the exit doesn't mean done. He left about 4 s undone (his: "i did not do all of them"), and the light stayed on
    through the third stint. 0x80 never on.
  - **So the light:** can come on with no incident (Soma's incident calls can't see it), and stays on while any optional
    repair is left.
  - **Noted, one stop only:** the counter ran slower than the clock, 13.6 to 4.2 in 13.2 s (about 0.7 s a second). If
    that holds, a countdown that treats repair seconds as clock seconds (PitLeave, "Leave or lose a lap") sends him out
    early. Measure on more stops before building on it.
  - **His to design:** what it says and where on track (it can wait for a straight), and the fix the call carries
    (stop, fast repair at the next stop, or nothing).
