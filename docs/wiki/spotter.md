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
