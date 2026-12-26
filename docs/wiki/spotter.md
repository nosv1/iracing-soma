# Spotter

Turns iRacing's `CarLeftRight` into calls: car left / right, three wide, two left / right, clear
left / right, clear, still there. Code: `Soma.Core/Spotter.cs`, `Proximity.cs`, `StartWindow.cs`.

- **Clear hold** (0.3 s, slider): the side must stay clear this long before "clear"; a car back
  inside it gets no new call. Recordings: clears under 0.5 s happen (2 of 22 overlaps, 10-19).
- **Fewer cars hold** (0.3 s, slider): two left becoming one waits this long; more cars is called
  at once. From the 12-08 oval: "car left" / "two left" swapped within 0.1 s at a three-wide edge.
- **Still there** every 4 s (slider; 0 = never) during one long overlap.
- **Silent off track**: `IsOnTrack` false (garage, pit stall) resets the spotter (10-19: it talked
  in the garage).

## Car alongside at starts (12-08)

iRacing says clear for ~12 s after every road-course green while cars are alongside (race 1:
a car 0-2 m alongside from +3.9 to +10.9 s). From green until iRacing's first overlap (max
30 s), a car whose centre is within 2 m of his along the track is called **"Car alongside"**, no
side ("I can guess the side"). Then iRacing's own calls take over.

- 2 m, not 4: a 4 m cut-off caught MX-5s (3.9 m long) nose to tail.
- Start window only, not any time: mid-race iRacing knows the sideways distance Soma doesn't
  (a lapped car he swept past at 16 m/s, iRacing rightly clear). Any-time gave 91 calls across
  the recordings; the window gives 7, all 2-14 s after green.
- Not on pace laps: two-by-two, the car beside him is there throughout.

## Car exiting the pits (12-24, his)

Road courses only (his: on ovals pit exit "varies by track"). A car leaving the pits that he'd meet, in any session, of any class: "Car exiting pits, ahead of you" / "you're closing fast" /
"beside you"; several at once are one call ("2 cars exiting pits, ..."). Safety, so the spotter says it, from clips rendered
ahead. Code: `Soma.Core/PitExit.cs`.

- **Timed to the first turn after pit exit** (his: DRE's was timed so "I would never see them"), where the two would meet. Said
  when the car comes out in front of him, or up to 0.5 s behind, **and** by the turn he's past it, level, or within 2 s behind
  (a setting). At most 5 s before he reaches pit exit (a setting), later when the car sets off later.
- **How it's timed:** the car by the pit limit, pulling out of its box included, then what cars leaving here have taken to the turn
  (3 needed; before that, a steady pull from the limit). Him by how long he took over each bit of track last time.
- **Where pit exit is** (his question, 12-24): iRacing gives no place for it, so Soma learns two. The one it uses everywhere is the
  **limiter line**, where a car's `OnPitRoad` goes off (the middle of the last 32 cars). A second fixed line comes after it, where
  the car's surface goes from "approaching pits" to "on track", the same for every car within a few metres: Ricard 6 m on, Tsukuba
  25, the Glen 40, Monza 72; ovals: Daytona 38, Pocono 300. That's the **blend line** (his, 12-24: "the line where
  I have to stay in the pit exit area before I get on the track"; Pocono's 300 m "sounds right"). The place timed to is the first
  turn or the blend line, whichever is later: at Spa and the Red Bull Ring the blend line is at or past turn 1.
- **Quiet:** under a caution, on his own out lap, for a car still on its way to its box (a drive-through is said once it's out),
  and once a car. A car leaving for its first laps counts (12-25), but the pit's times are learned from cars with a timed lap.
- **Turns** are the Track tab's (his, else Soma's picks). No map yet: within 2 s in front of him at the exit line.

## Cars coming as he leaves the pits (12-24, his)

The mirror image: "hey, 2 cars are about to reach turn 1 right when you get there". "Car coming, at turn 1 with you" / "just behind
you" / "just ahead of you"; several are "2 cars coming, at turn 1 with you". Code: `Soma.Core/PitOut.cs`.

- **When:** once a stop, from 3 s before pit exit (a setting), for cars that reach the turn up to 1 s before him or 2 s after
  (a setting). Road courses; races, practice and open qualifying, not lone (nobody else is on his track), not under a caution.
- **How it's timed:** him by the rest of pit road at the limit, then what cars leaving here have taken to the turn; the others by
  iRacing's estimated clock at their own typical lap (their class's, when theirs is more than 15 % off it). That clock runs to each class's own lap, so it's compared as a share of the lap.
- **Nobody there: the engineer says "Pit exit clear"** (his: the spotter talking "means there's danger"). 5 s before pit exit, ahead of
  "Cold tyres", when nobody is within a second of being called; a closer one waits for the spotter's 3 s. A car that turns up
  after it is still called.
- **Not counted:** cars just out of the pits themselves, and more than a second gone by.
- **Then the engineer** says who he has come out with: [engineer calls](engineer-calls.md), Who's around you after a stop.
