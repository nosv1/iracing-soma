# Test recordings

Fixtures in the recorder's format (`frames.txt` + `yaml_history/`), read with `Loader`.

| Fixture | What | Made by |
| --- | --- | --- |
| `valid` | small recording, cp1252 driver name, YAML switch at tick 630 | hand |
| `yaml_tick_without_frame` | a YAML tick with no matching frame (loader must raise) | hand |
| `laps` | 2 cars at constant speed, 4 s laps, known crossings and deltas | hand |
| `laps_p2` | `laps` with the player at P2 | hand |
| `laps_p3` | 3 cars, player P3, sorted delta order differs from position order | hand |
| `rolling_start` | 10-20 race, 70–230 s: rolling start through the end of lap 2 | `trim_recording.py` |
| `split_crossing` | 10-20 race 1, 550–690 s: car 3 flickers not-in-world across its lap 8 crossing; wrap and count arrive 1.6 s apart | `trim_recording.py` |
| `yellow_cause` | 12-08 19:03 race, 268–284 s: his local yellow on at 276.4 s for a car crawling ~170 m ahead (P20 on track), off at 280.6 s | `trim_recording.py` |
| `wet_on_slicks` | 12-09 practice, 85–110 s: track moderately wet, declared wet; he gets in on dry tyres at 96 s | `trim_recording.py` |
| `pit_stop_in` | 12-09 race, 265–272 s: his meatball stop, in the stall at 267.9 s with 393 s required and 132 s optional repair | `trim_recording.py` |
| `pit_box_in` | 12-09 race, 236–268.5 s: onto pit road at 241.2 s with 4 tyres ticked (`PitSvFlags` 0xf), from before the line at Bugatti, stall 0.069374 past it, 60 kph; braking at 265.8 s, stopped 267.9 s | `trim_recording.py` |
| `daytona_lap1_passes` | 12-09 Daytona oval race, 255–345 s: lap 1 through a wreck, nine pass calls with no timer | `trim_recording.py` |
| `out_lap_no_position` | 12-09 South Boston practice, 104–145 s: out of the stall, on track at 127.5 s, no iRacing position until his first timed lap | `trim_recording.py` |
| `pit_repairs_done` | 12-09 race, 660–668 s: required repairs reach 0 at 664.2 s, still in the stall | `trim_recording.py` |
| `black_flag_from_pits` | 12-24 race at Road America, 1555–1576 s: off pit road at 1560.2 s, black flag at 1574.1 s (an unsafe exit) | `trim_recording.py`, then every 3rd frame |
| `black_flag_served` | the same race, 1677–1719 s: a drive-through, onto pit road 1681.5 s, off it 1713.5 s, flag off 1714.7 s | the same |
| `car_serves_black_flag` | 12-09 trucks at Pocono, 6641–6648 s, under a caution: P22, right behind him, goes into the pits at 6644.4 s with its flag already on | `trim_recording.py` |
| `black_flag_held` | 12-11 truck race, 556–684 s: in his box 584.3 s, service over 592.7 s, held to 677.7 s, flag off 679.1 s | `trim_recording.py`, every 6th frame, the first YAML only |
| `setup_high_downforce` | 12-24 40 min race at Road America, 2800–2875 s, a frame a second, only the vars the Setups tab reads: driving on brake bias 51 %, ABS 9, TC 8 while the YAML says 53, 10, 10; the YAML follows once he's out, then goes back | scratch script, from the archive |
| `setup_fixed` | 12-24 20 min race at Road America on iRacing's fixed setup, 100–130 s, the same | the same |
| `road_america_wind` | the same race, 225–385 s, a frame a second, only the vars the Debrief's weather reads: the grid, lap 1 and into the pits, wind from the north at 13 to 17 km/h on the lap; its YAML is `setup_fixed`'s | scratch script, from the archive |
| `michigan_catches_pack` | 12-12 Michigan truck race, 228–300 s: caution, the pace car out at 234 s, he drives round at 217 to 279 km/h and is in line from about 290 s | `trim_recording.py` |
| `michigan_restart` | same race, 507–525 s: green held 510.0 s, pace car in 517.8, green 523.2 | `trim_recording.py` |
| `lanier_rolling_start` | 12-10 Lanier race, 95–200 s: parade laps (state 3, everyone iRacing position 0) to the green at 163 s; a pass was said under the pace car at 123 s | `trim_recording.py` |
| `pace_car_parked` | 12-10 Charlotte race, 170–260 s: green at 185 s; the pace car off pit road but parked at pit exit ("approaching pits") from 203 s on, read as rolling all race | `trim_recording.py` |
| `went_off` | 10-20 race, 300–420 s: P6 (car 6) off at 384.1 s about 380 m ahead of him (P10), inside the yellow range; back up to speed at 395 s | `trim_recording.py` |
| `quali_wrap` | 12-09 lone qualifying, 415–485 s: his checkered at 419.4 s, his result P6 in the YAML ~13 s later, then dropped to P7 | `trim_recording.py` |
| `quali_off_track` | 12-11 Charlotte trucks lone qualifying, 60–140 s: lap 1 30.566 at 103.0 s (P2, then P4 as others post); lap 2 four wheels off at 131.7 s, an incident, the line at 133.3 s; iRacing threw the lap out | `trim_recording.py` |
| `quali_out_lap_off` | 10-20 lone qualifying, 55–160 s: off on the out lap at 65.6 s (incidents 0 to 1), out lap ends at 92.9 s, a clean first timed lap to 155.9 s (iRacing 63.021) | `trim_recording.py` |
| `quali_wall_lap` | 12-25 Langley lone qualifying, 69–110 s: lap 1 17.518 at 88.4 s; lap 2 16.985 at 105.4 s, he touched the wall, no incident, and `LapLastLapTime` reads -1 at 106.9 s | `trim_recording.py` |
| `langley_passed_seams` | 12-25 Langley race, 206–219 s: he passes car 2 (P7 to P6) | `trim_recording.py` |
| `snmp_spin` | 12-13 Southern National race, 412–472 s: contact at 444 s spins him on the track (P4); stopped facing backwards, turns round from 460 s, pulls away at 463.5 s; the field streaming past | `trim_recording.py` |
| `ring_out_lap_off` | 12-09 practice at the Red Bull Ring, 110–132 s: off on his out lap at 127 s; nobody has a timed lap yet (every position 0), the cars coming are 0.8, 3.1 and 9.3 s back | the same as `glen_practice_spin` |
| `glen_practice_spin` | 12-20 IMSA practice at the Glen, 1338–1360 s: he spins at 1355 s and stands on the track until he resets at 1358.6 s; the fourth car coming, 9.6 s back at 1356.5 s, has no timed lap (position 0) | `trim_recording.py`, the first YAML only, drivers' names and ids replaced |
| `michigan_incidents_unposted` | 12-26 Michigan ARCA race, 676–736 s: his incident count 2 at the start, 6 from 680.1 s (lap 13), into the pits; iRacing's results say 0 for every car throughout | `trim_recording.py`, every 3rd frame, the first YAML only, drivers' names and ids replaced |
| `road_america_out_lap_spin` | 12-27 Road America 180 min race, 2630–2690 s: off pit road at 2644 s after a repair, spins at turn 1 on cold tyres (incidents 10 to 12 at 2655 s), stopped off the track 2659 to 2667 s with cars lapping him, back on at 2672 s | `trim_recording.py` from the unpacked recording, the first YAML only, drivers' names and ids replaced |
| `road_america_lappers_rejoin` | the same race, 6040–6110 s, every 2nd frame: off pit road at 6060 s after the lap-43 stop with lappers already 3 s back (cars 40 and 1, 0.3 s apart, by him at 6066 s), then car 10 1 to 2 s behind him | scratch script from the archive (`frames.txt.gz`), the trim tool's keys, the first YAML only, drivers' names and ids replaced |
| `pocono_caution` | 12-09 ARCA race at Pocono, 600–975 s, every 5th frame: caution 613.7 s, his first line 632.9, pits open 705.7, he pits 726.6 to 761.9, first line after a whole lap with them open 852.1, green 964.6 | scratch script from the archive, the trim tool's keys, the first YAML only, drivers' names and ids replaced |
| `pocono_strung_out` | 12-09 ARCA race at Pocono, 3345–3520 s, every 5th frame: caution 3360.3 s, at 3369.1 he's 108 m behind a car slowing for it with the pace car 3,354 m on; the pace car rolls 3375.1; he pits 3444.6 to 3492.1; the line from him reaches the pace car from 3492.1 (203 m, 3 cars between) | the same scratch script as `pocono_caution` |
| `glen_long_repair` | 12-20 IMSA race at the Glen, 4080–4930 s, every 6th frame (five laps of history first): his 4-minute optional repair under green, armed 4703.5 s, "Go now" 4716.1, the class leader (car 7) by pit exit 4738.3, "Let the leader by" 4719.1, the leader counted again as it comes round (4791.1, 4896.1); pit exit 0.0408 from races.db | the same scratch script as `pocono_caution` |
| `bugatti_let_by` | 12-09 Super Formula Lights race at Bugatti, the start to 750 s, every 6th frame: in for repairs, the leader and P2 by pit exit together at 650.7 s, counted again from 707.1, "Go now" 737.7, "Let the leader and 1 more by" 740.7; pit exit 0.0897 (36 cars leaving pit road in practice and qualifying, set by hand: races.db has none) | the same |
| `blue_behind_p1` | 12-13 Southern National race, 612–653 s: him P2; at 651.2 s P1 1.9 s up the road, a lapped car 1.05 s beyond it (past the 1 s group gap) | `trim_recording.py` |
| `motegi_green_minute` | 01-01 Motegi 160 min race, 2000–2060 s: green running, no caution all race; his flat-out runs and braking for the section marks (3 ends, 9 brakings) | `trim_recording.py` |

## Cutting a fixture from a real recording

Full recordings live in `recordings/` (gitignored, hundreds of MB). `trim_recording.py`
keeps one session's frames within a time window, and only the frame variables that
`src/soma` reads, so the fixture stays a few MB.

```
uv run python tests/recordings/trim_recording.py <full recording> <fixture dir> \
    --session <SessionNum> --start <SessionTime s> --end <SessionTime s>
```

`rolling_start` was made with:

```
uv run python tests/recordings/trim_recording.py \
    recordings/20261020-120232 tests/recordings/rolling_start \
    --session 2 --start 70 --end 230
```

`split_crossing`:

```
uv run python tests/recordings/trim_recording.py \
    recordings/20261020-112829 tests/recordings/split_crossing \
    --session 2 --start 550 --end 690
```

**Placeholder, regenerate on the PC:** `rolling_start` and `split_crossing` carry
`SessionUniqueID: -1` on every frame, added by hand on the laptop (full recordings not
there). The real value is constant within each window (one `SessionNum`) but unknown.
Hand fixtures use `SessionUniqueID: 1`.

**Regenerate when code reads a new variable** (a `KeyError` in a test on this fixture).
The fixture dir must not exist; delete it first. Then check the laps still match (they
should: only columns are added).
