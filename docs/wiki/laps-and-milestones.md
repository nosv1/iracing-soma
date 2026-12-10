# Positions, laps, milestones

## Position = the order on track (12-08)

In a race, Soma ranks cars itself: laps completed + distance into the lap, cars not in the world
last. iRacing's `CarIdxPosition` (kept as `OfficialPosition`) lags passes by up to ~3 s after the
line: in race 2 it was right at only 11 of 24 crossings, and calls named a car that was behind
him ("Gap to P7" while he was P7). Checked on every recording: 0 of 160 position calls name a car
not ahead of him (the old way: 9 of 123). A lap distance a hair below zero at the line (-0.00001)
counts as the line; iRacing's "none" is -1.

## Laps left

- Lap race: iRacing's `SessionLapsRemainEx`, exact.
- Timed race: estimated from the leader: (time left + the leader's time into this lap) / the
  leader's best lap, + 1; 1 if the clock runs out before the leader finishes the lap. Known
  weak: best lap runs a lap high; leader's laps, not his; none before the leader has a timed lap.
  His design, open (backlog).

## Milestones

His to set on the page (12-09): laps left (default 10 / 5 / 3 / 1) and percent of the race left
(default 50 / 25), checked at his crossing; a change arms at the next session, never mid-race.
- **Never as a percentage** (12-08): a percentage milestone is the time left in a timed race
  ("15 minutes left") or the laps left in a lap race ("25 laps to go"). 1 lap: "Last lap".
- **Halfway is its own call** (his, 12-09): "Halfway home, 20 laps to go", "Halfway home, 15 minutes
  left" (the 50 percent milestone).
- At a crossing every reached milestone is dropped and only the most current is said (fewest laps,
  else smallest share), with the laps actually left (12-09; the late "10 laps to go" at Spa).
- **Always at the line** (his, 12-09), whatever the spots; not in the lap-call priority. A settings
  file with them on a spot keeps them on.
- None after the checkered flag.
