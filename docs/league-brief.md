# League brief

Started 12-13. The leagues he races, their standing rules and each round, kept apart from the strategy
[brief](brief.md) (his call, 12-13). Same protocol: every fact with its source and the date read; his situation; what
it means for Soma; open questions. He feeds it: briefings and rule docs he hands over go here, dated.

## BWRL (BWEC series)

Multiclass endurance-style series: GTP and GT3. **He drives the Mercedes-AMG GT3** (12-13).

### Sources

| Source | Read |
| --- | --- |
| [Season 9, Round 1 drivers briefing](https://docs.google.com/document/d/1e6T0EvUZM_4OgBrD7M63lhc327nQUSyQkIHiuV2_6OA/edit) (Google Doc, his link) | 12-13, full text; the weather card is an image, he sent it |
| [BWRL Safety Car Procedures](https://docs.google.com/document/d/1PssQ56qwdQAV9VGn4e5xMorKyifxvMtLivOETSzaIhw/edit) (linked from the briefing) | 12-13, full text |

### Standing rules (read 12-13)

**Starts (briefing):**
- **GTP:** the pole sitter controls the field and may go any time from the pace car entering pit road to the green
  flag; must go at the green. iRacing's jump-start black flag applies.
- **GT3: no iRacing green.** "GT3s will not go on green from iRacing." The GT3 pole sitter may go any time after the
  **pit entry barrels**; if they haven't by the **S/F line**, the race is started anyway and passing may begin.
- iRacing's green is for GTP, so it comes many seconds before the GT3 start (his, 12-13).

**Safety car (SC procedures doc):**
- A third-party Safety Car Generator (SCG), written by BWRL drivers; stewards direct on the RaceControl voice chat.
- Throws one when 2 cars are stopped on track and/or 4 are off at once (briefing). At most 2 a race, only from minute
  0 to 70; three laps under SC, wave-arounds, single-file restarts; queue on the **pit lane side** (right at the Glen).
- **Lap 0:** catch the SC at a safe speed, no passing. Cars ahead of their class leader get waved around; everyone
  paces on the pit lane side.
- **Lap 1 (typically):** pits open. Pitting may cost a wave-around.
- **Lap 2: class split.** After the field has crossed the line from the pits, slower classes get an **End of Line
  penalty** in position order to re-sort behind the faster class (GTP > GT3). GT3s drop back on the non-pit side and
  follow the black box "to avoid a black flag". Nobody passes the SC.
- **Lap 3: green.** One-to-green announced; delayed if the field isn't sorted by the final complex.
- **Restarts follow the split start**, so a GT3 restart is the GT3 leader's call too, not iRacing's green.
- Stewards add **+3 incidents** to the at-fault driver for a protested incident under SC and on the first lap after
  one. These are steward points, not iRacing's count.
- No weaving in the queue.

**Watkins Glen (briefing, track-specific):** entering the pits in traffic, hold the inside line through the corner,
right of the yellow line. A protest for running wide at pit entry puts the pitting car at fault automatically.

**Qualifying (briefing):** no chat, spoken or text. A lap started before the session ends may be finished; then
leave the track by a reset. Qualifying time penalties are served by the driver.

### Season 9, Round 1: Watkins Glen, Tuesday 12-15

| | |
| --- | --- |
| Track | Watkins Glen, Classic Boot |
| Practice | server from 7:30 pm EST |
| Qualifying | 10 min a class: GT3 8:40-8:50, GTP 8:50-9:00 EST |
| Race | about 9:05 pm EDT, **90 minutes**, rolling start |
| Sim date | warm-up April 4, 2026 2:00 pm; qualifying 4:00 pm; race April 5, 3:00 pm |
| Fuel limit | **GT3 80 %**, GTP 82 % |
| Incidents | 25 = drive-through, another every 5 after (no DQ stated) |
| Repairs | 1 fast repair |
| Tyres / fuel | iRacing global rules, sequential |
| Weather | dynamic weather, surface and sky; forecast card (his image): 24 to 22 °C, partly cloudy, cloud 0-54 %, rain none, humidity 9-24 %, wind 8-11 kph SE. Dry. The card is dated April 4 2:00 pm; check race-day conditions on the server |
| Qualifying bans | listed by team in the briefing; none named in the text |

### Season 9, Round 2: Paul Ricard, Tuesday 12-22 (his link, read 12-18)

Source: the drivers' briefing, <https://docs.google.com/document/d/1IvSHNdOs-55EM6mowvF7JiVLtluSqKuKVdVnLEJ2OMc>. Same as
Round 1 except where marked **new**.

| | |
| --- | --- |
| Track | **Circuit Paul Ricard, Grand Prix** (new to iRacing, "easy to use the wrong chicane"; miles of run-off) |
| Practice | server from 7:30 pm EST |
| Qualifying | 10 min a class: GT3 8:40-8:50, GTP 8:50-9:00 EST; a lap started may be finished, then reset off track |
| Race | about 9:05 pm EDT, **90 minutes**, rolling start |
| Sim date | **warm-up March 6, 2027 10:00 am; qualifying 1:00 pm; race March 7, 11:00 am** |
| Fuel limit | **GT3 80 %**, GTP 82 % (the Merc: 84.8 of 106 L) |
| Incidents | 25 = drive-through, another every 5 after |
| Repairs | 1 fast repair |
| Tyres / fuel | iRacing global rules, sequential |
| Weather | dynamic weather, surface and sky; forecast was an image, not in the text |
| Safety car | **the league's own generator**: 2 cars stopped and/or 4 off at once; at most 2, only minutes 0-70; 3 laps behind it, wave-arounds, single-file restarts, the queue on the right |
| GT3 start | iRacing's green isn't theirs: the class pole goes from the orange marshal post on the pit wall; by the S/F line the race is on |

### What it means for Soma (12-13, to check, not yet measured)

1. **The GT3 start isn't iRacing's green.** Soma's race-start logic keys on iRacing's green and
   `SessionState.Racing` (passes, went-off, rejoin, lapped car ahead, the spotter's start window, the flag call). Those
   switch on when GTP goes, many seconds before the GT3 pole does. The same at every SC restart. Design is his: what
   marks the GT3 start (the class pole speeding up, the class pole at the S/F line, whichever comes first).
2. **The class split's End of Line penalty.** Unknown how an EOL shows in telemetry (`CarIdxSessionFlags`,
   `SessionFlags`). If it sets a black flag bit, Soma may say "Black flag" during an ordinary class split.
3. **Is the SCG's caution an iRacing caution?** Soma's caution calls (the pit call under caution, fuel to the flag,
   "Caution: first line / after the pits") need iRacing's caution bits. If the SCG throws a real full-course
   caution, they fire; if not, they stay silent. Unknown.
4. **Multiclass traffic:** GTPs lap him all race (blue flag, lapping-car countdown). Pace and fuel compare his class
   only (his rule, 12-09).
5. **Fuel at 80 %** sets the stint length and whether a 90-minute race needs a stop; the briefing tab shows the plan
   once he's loaded in at the Glen in the Merc.

### Open questions

- No BWRL or multiclass recording exists (archive checked 12-13; the only Merc GT3 one is a test drive, 12-09). Points
  1 to 3 can't be settled from data before Tuesday: record the race, replay it after, and build from that. A hosted
  multiclass session with a held class could stand in, if he wants one.
- Does Soma need the league's +3 steward points? (Not in iRacing's count; probably not.)
