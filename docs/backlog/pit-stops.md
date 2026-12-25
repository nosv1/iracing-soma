# Pit stops

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Pit loss, measured on purpose**: a pit test in practice
- **Pit exit timing from the exits on record**: for Leave or lose a lap
- **Getaway time from his own stops**: 2.1 s today; learn it per car
- **Where his box is in the pit lane**: "your box is 10 seconds in"
- **Box call buried**: a box call should outrank the rest
- **One countdown in the stall**: the leave count replaces the repair count
- **Pit road**: "limiter" when you enter without it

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
