# Debrief: ARCA at Chicagoland, 100 laps

2026-12-30, Chicagoland Speedway (track 123), ARCA Chevrolet SS (car 198), hosted, 100 laps, 20 cars, SOF 1745. Release build of
12-30 18:50 (`0f0b035`: Motegi A1 to A3). Recordings `20261230-190827` (a short practice) and `20261230-191349` (practice,
qualifying, race), archived in `Soma shares/big-ovals/arca-chevrolet-ss-hosted/`.

**His** = what he said (after the race, 12-30, by typing). **Recording** = what the log and races.db show (Claude's read).
**Open** = his to decide. Each fix starts as a test from the recording. Tick an item here when it's merged.

## The race

**P13 to P7 of 20**, 4x, 100 of 100 laps (96 green, 4 under caution), iRating about +35 (from 1764). Best lap 30.497 s. His
stops (car 4): lap 8 under the caution, 5.6 s, 10.4 L, no tyres ("Box. Fill it, another stop to come, keep the tyres, 5 of 32
green laps"); lap 35, 13.9 s, 33.7 L, 4 tyres (after the missed pit entry, A2); lap 60, 8.9 s, 33.7 L, fuel only; lap 77,
13.6 s, 19.0 L, 4 tyres. **His:** "no strategy stress", an oval race.

**His one clip** (19:54:56, heard by Soma's Whisper, the branch's small.en): "Too late to box ahead of the leader?", 13 s
after Soma said "Too late to box ahead of the leader. Stay out till they're by" (19:54:43).

## A. Bugs

- [ ] **A1. The pit window, leaving the box.** His: "exiting box said i could pit early by 14 laps then never got the call
  that the pit window changed". **Recording:** after the caution stop, two lines 5 s apart that disagree: 19:44:59 "This stint
  will be 17 laps, no room to box early", then 19:45:04 "This stint will be 26 laps, box up to 8 laps early". The grid plan
  (19:36:46) had said "You can box up to 15 laps early". The next window line was 19:55:48 "Fuel window open, box by lap 34".
  To check in the recording: why two stint lines, which numbers each came from, and whether a "window moved" line should have
  come between (his: he expected one).
- [ ] **A2. The box call too late for the pit entry.** His: "i missed the bloody pit entry, box call came too late compared to
  when i needed to brake for pit entry". **Recording:** "Box this lap / Fuel only, add 33 litres" 19:59:26, "Box, box"
  19:59:50; he went past; "Box this lap / Fuel only, add 35 litres" 19:59:57, "Box, box" 20:00:23, stopped on lap 35. To check:
  where on the lap "Box, box" was said against where he has to brake for Chicagoland's pit entry (his calls-have-a-place rule:
  the call is placed on track, and earlier than the braking point).
- [ ] **A3. The car-coming thread didn't stop** when Soma switched recordings (19:13:34, `20261230-190827`: "car coming
  thread did not stop in 5 s"), and "engineer line dropped after 5000 ms waiting: 1 second" just before. New with tonight's
  build (Motegi A3's thread). Check the thread's shutdown.

## C. His design (for later)

- **C1. Tyres at the first green stop.** His: "i needed to take tires on first green flag stop given it was close enough to green
  flag pit and tire age (design decision for later)". The lap 35 stop did take 4 tyres; the lap 8 caution stop kept them.
- **C2. Consistency through a stint.** His: "sheesh bailey was fast, tigther lap times through the stint compared to most the
  other folks". A Debrief or pit wall view of each car's lap time spread over a stint.
- **C3. Left and right tyres.** His: "discovered left side tires change one second faster than right side tires in the
  practice before". **Recording** (races.db, practice): lap 14, left side, 8.2 s stopped, no fuel; lap 15, right side and
  19.2 L, 8.4 s. Not yet a clean comparison (the second had fuel); a test of each side alone would settle it, then a pit stop
  time per side.
- **C4. The tank in the briefing.** His: "show the car's usual tank size in the briefing tab next to tank size as a
  percentage and as a full tank".
