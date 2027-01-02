# Engineer calls

Facts are worked out when their data is ready; a scheduler says them at the moments set on the
**panel** (each call's "Said at" places). Code: `Soma.Core/Handler.cs`, `Calls.cs`,
`EventFacts.cs`; settings rows in `Soma.App/WebUi.cs`.

| Fact | Moment(s) | Notes |
| --- | --- | --- |
| Caught call | Spot 1 / 2 | the car ahead he gained on most this lap that he'll reach before the flag at that rate, and the gap; not a car within 10 s that went off in the last lap; in the yellow's range, one that went off and crawled (under 15 m/s) (12-29 Motegi: Woodmansee spun off 200 m ahead and the next line was "you'll catch them next lap" on the 4.5 s he lost; a kerb cut at speed, as Monza's chicanes every lap, still counts) |
| Slowest car ahead | Spot 1 / 2 | laps he caught nobody: "Slowest ahead is P3, 0.2 quicker", only when that car was quicker by at most 1 % of his lap (a setting, 12-09: how far off the pace; push a little); a tie is "Even with P3" |
| Gap to the car ahead | Spot 1 / 2 | when it isn't the caught car |
| Race milestones | At the line | always at the line (12-09); see [laps and milestones](laps-and-milestones.md) |
| Flags | On change | rules below |
| Pace car | On change | "Pace car is rolling" (leaves pit road), "Pace car in the pits" |
| Where the pace car is | On change | ovals, race cautions, while you catch the pack: "Pace car in turn 2", "Pace car on the back straight", "Pace car entering turn 3" ([below](#ovals-under-caution-12-25)) |
| Get ready for the green | On change | ovals, races: "Get ready", before the pace car pits ([below](#ovals-under-caution-12-25)) |
| Session changed | On change | |
| Drivers raced before, SoF, iRating line | Joining | [people and iRating](people-and-irating.md) |
| Soma ready, Connected | On change | switchable |
| Answers to your requests | When asked / Call window | his request asked on the question key, worked out from the race as it's said: when asked, as soon as Whisper has heard it (his, 12-30: "immediate responses as soon as it gets it"); at the call window, held and rendered in the next one, at his next line if none opens. [How the code works](how-the-code-works.md), Asking aloud |
| Say again | When asked / Call window | a question on the key whose words ask for none of his requests; switch it off on its row. A note (his note word first) never gets it |

## Drivers by name (12-24, his)

A call about a car names its driver, not just its position ("I don't know who the hell P8 is"); quotes on these pages with a "P5" for
another car are from before. Code: `Soma.Core/DriverNames.cs`, applied in `Pipeline` as a line is said or rendered ahead.

- **The name:** without the first name, digits, initials, Jr / I / II; accents off for the voice. Two here with one name: in full.
- **Said right** (12-25): iRacing's names are read in both its encodings ("Díaz" was "DA az"), and the words Kokoro gets wrong (McLaren and every
  Mc name, Aston, Renault, Ligier) are put right in `Soma.App/Pronunciation.cs`. A new one is a line in its table.
- **A place's number** (12-25): "P15 Moose behind" was said "P Moose behind". Kokoro's word reader often loses digits joined to a letter,
  by the words around them; the voice gets "P 15" (`Pronunciation.cs`), which it reads the same and never drops.
- **The car, the first time in an event**, when his class has more than one: "Smith in the McLaren", then "Smith".
- **The place with the name** ("Gap to P8 Smith ahead is 2.0 seconds") the first time, and again whenever it isn't the one he last
  heard (his, 12-24: "I don't know what position that name is in, so there's no reference"); otherwise the name alone. After a call
  the spotter cuts off, the place and car come again, as he may not have heard them. Only a line that says the name counts as heard: "P1 to P5
  group ahead" is about P5's car without naming it (12-25, Langley: the next call was "Slowest ahead is Christensen", no place).
- **His own place** (his, 12-25: "half the time when I get a position call, like P4 ahead or P8 behind, I have no idea what position I'm
  in"): races, at the start of a call about a car ahead or behind, or after a pass, when it isn't the one he last heard: "You're P8". At the
  end of the call it was cut off eight times out of eight at Michigan.
- **Whose name** is fixed when the call is made, so a place changed while it waits doesn't change the driver.
- **Passed since:** a call about a car ahead isn't said once he has passed it, nor one about a car behind once it has passed him, waiting for
  its spot or cut off by the spotter (12-25, Langley: "Catching P6 Seams" came back as "Catching P7 Seams" with Seams behind him).
- **Quiet times** (a car just said isn't said again for 60 s; the pit exit 30 s) start over with each session (`QuietCars.cs`).
- **Still by position:** a run of cars ("the P2 to P4 group"), qualifying (P1, the iRating line), his own place, "After P5" in Safe
  to rejoin (clips rendered ahead), and any car iRacing gives no name for. Another class is "a prototype", a lapped car that.
- **Replays for the golden transcripts** say positions: they're in a public repo.

## In traffic (12-25)

His, after Michigan: "the spotter is consistently informing me on my surroundings, but the engineer can never get through". Of 16 calls the
spotter cut off there, 8 were cut by "Still there".

- **"Still there" waits for the engineer** (`AudioOut.TryPlaySpotter`): not said over him, and next 4 s later if the car is still there. A new
  car, three wide and clear still cut him off.
- **Short lap calls** with a car alongside and for 4 s after (`TrafficS`, a setting): "You're P11. Catching P3 Miller in 3 laps", "P10 Fertig
  ahead, 0.1 quicker", "P12 Moose catching you in 6 laps". The place every time, no car.
- **Cut off, a lap call moves to the next spot once**, then it's dropped. The next lap has its own.
- **On time at the spot** (`Pipeline.AsSaidNow`): a call is worked out at the line and rendered then, but the gap was measured again at the
  spot, so the whole line was rendered again there: at Michigan 8 of 11 lap calls started 1.2 to 7.5 s after their spot. Now the gap as
  rendered stands while it's within 0.2 s, a line whose numbers moved is rendered again on the way (at most every 5 s), and "You're P11" is a clip.
  A lap call doesn't check that it fits before the next corner or spot; only the calls in the call windows do.

## Track spots (12-08)

Two places per track (fractions of the lap, saved per iRacing TrackID; default the line and
halfway). Lap facts are worked out at his line crossing and said when he passes the spot ticked
for them. A spot just before the line: the old lap's facts go out
there, the new lap's wait a full lap. A tow or reset drops facts never said. Set on the **Track
spots** tab: a traced map of the track (from a recorded lap) with both spots, drag or slide.

**One call per spot, by priority (12-09).** Lap calls sit in slots, his order on the page
(default: car ahead, then fastest behind). Race milestones aren't in it: always said at the
line, whatever the spots (his, 12-09). Spot 1 takes the highest slot ticked for it; spot 2 the next
(bumped from spot 1, or ticked for spot 2); the rest are dropped for the lap. A call is said once a
lap; ticking both spots means either. **Car ahead** is one slot: caught call, else slowest ahead,
else gap ahead (his (b): the gap is the fallback when slowest ahead is off).

**Track maps**: iRacing sends no position live; a lap is traced from his heading (`YawNorth`,
compass) stepped by lap distance, the clean lap that closes best kept, from the first recording at the track with one. Spa
closes within 4 m of 6.9 km, drawn clockwise, La Source a right hairpin. Cached in `%LOCALAPPDATA%\soma\trackmaps`.
"Redraw from my best lap" (01-01, his) traces it again from his fastest clean lap in races.db (the next fastest, up to 5,
if it misses its start by over 2 % of the lap); the Nordschleife went from 131 m to 9.9 m. Each map says the lap it came from.

## Flags

- Spoken: checkered, white, green, red, yellow, yellow waving, debris, blue, black, meatball.
  Debris and red (12-08: 20 debris flags all night, never said), black and meatball (12-08: his
  oval crash) were added after he noticed silence.
- **Qualifying**: only yellows, black, meatball (12-08: green / white / checkered are noise there).
- **After the checkered flag**: no caught calls, gaps or milestones (12-08).
- One phrase per flag (12-09): "Yellow", "Green", "Debris", "Meatball", "White flag"...
- **Debris once per section** (01-01, his: "there can be debris in multiple corners"): the flag has no place but is shown
  near the debris, so it's said once for the section he's in (his, else Soma's), again there after 1.5 laps with no debris
  flag in it (`DebrisWatch`, `SectionCuts`). Motegi 01-01 had "Debris" five times in two minutes as it blinked past.
- **Yellow cause and clear** (12-09): his yellow bit is local, on approaching the incident and off a
  few seconds past it. When it comes on, the nearest car ahead within 600 m that's off track or
  under 15 m/s is named by on-track position ("Yellow. P20 caused it", ", lapped car" when lapped); with more than one car
  like that within the 600 m, how many (his, 12-20: "Yellow, 3 cars. P20 caused it", a best estimate);
  a car iRacing hasn't placed yet (practice, no timed lap) is just "Yellow";
  "Yellow cleared" when it goes off. Out of the car no cause is named: there's no "ahead of him" (12-25). Fixture `yellow_cause`. Wording is a placeholder.

## Session timing (12-09)

From `SessionState` (in a race, GetInCar = gridding, ~2 min) and `SessionTimeRemain`, which counts
gridding down only in timed races (lap races hold 604800). Out of the car: "Gridding has started",
then 1 minute, 30, 15, 10, 5 seconds, 3, 2, 1; "Gridding has ended" in or out of the car. Practice and qualifying: 10, 5, 1 minutes left; timed qualifying with a saved plan, to his window's end (12-25).

## Incidents (12-09; the rate since 12-18)

`PlayerCarMyIncidentCount` (resets every session), said 2 s after it stops climbing (rendered during those 2 s, 12-23), in every session: what it was and
his count, "Off track, you're at 2x". In races, when his rate is over the one he wants (his, 12-18), the clean laps to
get it back: "...You're over your incident rate, 1 clean lap to get it back". Official races go by the corners per
incident that hold his safety rating, hosted races by the first penalty spread over the race
([strategy math](strategy-math.md) §5). Within 4 of a penalty or the DQ (YAML `WeekendOptions`: `IncidentLimit` = DQ,
`IncidentWarningInitialLimit` = first penalty, `IncidentWarningSubsequentLimit` = every N after): "3 to the penalty".
His laps are stamped `Clean`. Other cars' counts are hidden live (`-1`); the 12-15 league race's final YAML showed 0
for everyone, so they may not arrive at all in hosted races. First heard live 12-18 at VIR (official, A 2.34: one 1x on
lap 2, "1 lap to get it back"; his: "useful", "add 'clean'").

**Back inside the rate** (D3, his, 12-21: "when I finish that clean stint, I want to be made aware that I'm back on
budget"): after a call that said he was over, the crossing that brings him back holds "Incident rate is back on track"
for the next spot he passes (spot 1 or 2, whichever comes first; it takes no lap call's slot). Once; a call that didn't
say over leaves nothing to come back from. The Glen 12-20: over from lap 37, back on lap 49.

## Cold tyres (D1, his, 12-21)

After new tyres (iRacing's set count changing, or the last ticked tyre clearing in the box: the same rule the box-ahead
call uses for a set's age) or getting in the car in the pits: "Cold tyres" right before the pit exit line, where the
limiter comes off (his place), 3 s out at the pit speed limit (a setting in its tap panel); "Remember, cold tyres" as he
leaves pit road, held for the next spot (spot 1 or 2, whichever comes first, outside the lap calls' slots). Until Soma has
learned where pit road ends, the first line is said as he leaves it. Not after a stop without tyres (his call). A race
puts him straight on the grid on a new set (the Glen: set count 0 to 1 as he appears): no "Cold tyres" for clicking to the
grid (his, 12-21), only the reminder. Before a race's green, out of the pits or onto the grid, the reminder goes with the
start instead of a spot (his, 12-21): after "Pace car in the pits" on a road course the pace car leads (out on track
ahead of the grid as gridding ends: the Glen, 12-15, 12-18), else after "Gridding has ended" (ovals, and standing starts,
where the pace car stays on pit road: 10-14, 12-09; iRacing's StandingStart option read 1 at the Glen too, so it can't
tell); at the green if that cue had gone by. Nothing is said until the car is placed in the world (12-09: a frame in the car at surface -1
had said it twice), and a set count changing out on track, unless he's just got in, is bookkeeping. Why (the Glen IMSA race, 12-20): all three pit exits were followed by an off within two minutes;
iRacing gives no live tyre temperatures on track for his car, so it goes by the place.

## After a pass (12-09)

When he takes a position and gets more than 0.5 s clear of the car he passed (a setting), the car
ahead: "Gap to P4 is 2.0 seconds, their last lap was a 1:30.2"; cars ahead within 1 s of each other
(a setting; 0 = never) are one group, "Gap to the P2 to P4 group ...". A pass undone first is never
said; lost positions aren't said. Live gap: distance apart at his last lap's pace. Every pass
restarts a timer (5 s, a setting) and nothing is said until it runs out, so a run of passes is one
call about the last car passed (his rule after Daytona, 12-09: seven calls for seven cars through a
lap-1 wreck; replayed, three calls instead of twelve in the first lap and a half). A place gained with the
same car still ahead is no pass (his, Motegi 12-29: "I don't need an update on the car ahead if the car ahead didn't switch
... somebody ahead disconnected, I gain a position"): a car ahead of them both dropping out, pitting or falling back says
nothing, his place included. Fixture `daytona_lap1_passes`; Motegi `20261229-190919`. All three numbers are on the page: tap
**After a pass**.

## Tyres vs track (12-09)

`TrackWetness` (1 dry ... 7 extremely wet) against `PlayerTireCompound`; which compounds are wets
comes from the YAML `DriverTires` ("Wet"). His levels (12-20, the SDK's table): very lightly wet (3) and below is a
dry track, lightly wet (4) the crossover where either tyre is right, so slicks are wrong from moderately wet (5) and
wets at 3 or drier; both levels are settings in the call's panel. (Until 12-20 the code still had slicks wrong from 3,
though this page said 4: the Glen called "box for wet tyres" 21 times on a dry-enough track.) At very lightly wet itself
the rain decides (his, 12-24): raining, wets; not raining, dry tyres. **On track it states the track and the weather, no order** ("Track is very lightly
wet, no rain"; his, 12-24: "it's giving me an action without the proof behind it"): "box" waits for lap times that prove a
stop is faster (backlog: Wets or drys, proved by lap times). **Said once** (his, 12-24: "I only need to hear it when it changes"), ahead of other calls: again only after the track has
asked for the tyre he's on and then changed back, after he changes tyres, or in a new session. The crossover isn't a change
back, and a change must hold 30 s, since the rain comes and goes round a drizzle. Out of the car or in the pits, where
changing costs no extra stop, it suggests the tyre ("Consider setting to wet tyres, track is moderately wet, light rain"): both his 12-09 warnings came in the garage, and he switched. Fixture `wet_on_slicks` (12-09 practice).

## Pit repairs (12-09)

In the stall: "Repairs 6 minutes 33, optional 2 minutes 13" (`PitRepairLeft`, `PitOptRepairLeft`;
iRacing counts the optional only after the required). The required time counts down (5..1 minutes,
30, 15, 10, 5, 3, 2, 1), then "Required repairs done, optional ... left"; if he stays, the optional
counts down to "Optional repairs done". Only when it ran down in the stall: iRacing zeroes what's left as he pulls
away (12-20, the Glen: "done" with 35 s to go). Fixtures `pit_stop_in`, `pit_repairs_done`, `glen_leaves_repairs`.

## Pit box countdown (12-09)

His idea: time to the box on pit road, from the limiter speed and the distance to the box; "start at
5, then 3, 2, 1". "Box in 5", "3", "2", "1". iRacing gives his stall in the session YAML
(`DriverInfo.DriverPitTrkPct`, same scale as lap distance) and the limit (`WeekendInfo.TrackPitSpeedLimit`),
so nothing is learned at load-in: at Bugatti his stall was where he stopped to 6 cm. Time = distance
ahead (across the line if the stall is past it) ÷ the limit. Marks are passed on distance, so a car
held up behind another still gets its count in the right place; a mark is said once. The first frame on
pit road only arms (a stall close to the entry starts at the next mark). Leaving the stall, or past it,
says nothing. On "1" he's about 1 s out at the limit, which at Bugatti was where he started braking.
The marks are a setting (tap the row). Fixture `pit_box_in` (12-09 race, 250–268.5 s).

Every pit lane visit counts down, drive-throughs too (his call, 12-09). The count goes through the
engineer queue, so a long line already playing delays it; he's watching how close it gets before
moving it.

**Black flag** (12-24, his: "any information regarding the black flag that Soma can get, it should speak"), races:
- **What iRacing doesn't say:** drive-through or stop, how long, or how long is left. No field changes with the flag but its bit (21
  recordings with a black flag, 12-24). He keeps the HUD piece on for the type.
- **Out**: "Black flag. 3 laps to serve it" (sporting code 7.6.6.2, June 2025); "from the pits" within 20 s of leaving them (a setting; an unsafe exit at
  Road America came 14 s after); "drive-through" when his count reached the race's incident line, the one kind that's certain (3.5.5).
- **At each line**, green laps only: "2 laps left to serve it", "last lap to serve it", "not served, box now".
- **Going in**, in place of "Stopping for ...": "Serving the black flag. Drive through, or stop in the box if it's a stop and go", and "Clear
  your pit service" if anything is still ticked. The count to the box stays.
- **In the box**: "Hold" when the stop goes on 2 s with no service in progress (`PitstopActive`, `PlayerCarPitSvStatus`), "Go" when it ends.
  From one stop, 12-11, 85 s of hold.
- **After**: "Black flag cleared", or "Black flag still on" 3 s back on track.
- **His pit service comes off** as the flag comes out and goes back on once it's cleared (his: "untake all the service elements and then
  retake them"): service adds time to a stop-and-go or a hold (7.6.6). A service the fuel window or a box call would set meanwhile waits,
  and goes on instead. What he ticks himself in between is left alone. Live only.
- Practice and qualifying: "Black flag". Code: `Soma.Core/Penalty.cs`; fixtures `black_flag_from_pits`, `black_flag_served`, `black_flag_held`.

**Pit service** (12-09, as DRE did): on entering pit road from the track, what's ticked
(`PitSvFlags`, `PitSvFuel`): "Stopping for 4 tyres, 76 litres of fuel and tearoff"; side / front /
rear pairs by name; "No service ticked" when nothing is. Getting in the car at the stall or at pit
exit says nothing. Entering under 0.8 of the pit limit, it waits until he's back above that, or 2 s on pit road (12-20, the Glen: he
touched pit road at 26 kph and drove on; fixture `glen_pit_road_touch`). Bits checked in his stops: tyres 0x1-0x8, fuel 0x10, tearoff 0x20, fast repair 0x40.

## Car lapping you (12-09)

His ask: a blue flag warning with the gap counting down. The nearest car behind him on track (within
half a lap) that's at least half a lap ahead in the race: "P1 lapping you, 5 seconds back", "3
seconds", "1 second" (the gap at the lapping car's typical lap, else its class's). Each mark once per approach; a car counted
in stays quiet for 60 s (after his long repair, P14 and he swapped places three times).

Since 12-28 (his, after Road America) it's counted as the faster cars are, one shared count (`ClosingCount.cs`):
- **Only the nearest lapper** is counted; one farther back waits until it's the nearest. Road America: two lappers sat 1 to 2 s
  behind him while one 5 s back was named, "I thought would be lapping me before him".
- **A bunch is one call:** lappers each within 2 s of the next (a setting): "P5 and 1 more lapping you, 5 seconds back".
- **Each mark once, until the car drops out of the 8 s window** ("once per car, until that number changes"): Ruiz hovering about
  5 s back was "lapping you, 5 seconds back" three times in two minutes.
- **First seen inside the window**, a car isn't counted until it drops out (12-09 Pocono, restarting beside the leaders),
  **except one out of the pits in the last 30 s**: counted at once, at its gap (01-01 Motegi: two prototypes left the pits 2 s
  behind him and passed a lap later, never said). **Off pit road**, the cars already close are counted at once: at Road
  America they caught him in the lane and were never counted.
- **Not while he's told to wait** (his, 12-28: "I'm in a don't get killed by rejoin state"): from the trouble until he sets off
  again or drives on (not until he's up to speed: in the 12-20 race he drove on slowly for 100 s with prototypes passing); then
  the cars already close are counted at once, as off pit road.
- **A car first counted inside the marks** is said at its gap now, whole seconds ("3 seconds back" at 3.2 s), then the marks
  below it (his, 12-28: not "5 seconds" at 3 s and "3 seconds" 0.2 s later).
- **Not a car stopped or crawling** (under 15 m/s, the yellow cause's number; 12-29 Motegi: a prototype stopped off track was "approaching, 1
  second" as he drove past it). Back over 15 m/s it counts again. The same for the faster cars and the hot lap behind.

Since 12-20 this is his own class only; another class is "approaching" (next). iRacing's own "Blue flag" isn't said since
12-28 (his: "we're already tracking blue flags ... I'm ignoring the flag itself"; at Road America it was 58 bare calls, a
median 68 s apart). Before, with more than one class, it was said only for a car of his class a lap up within 3 s.

## Rain (12-20)

His ask: "I want to know when rain starts and stops to give me a hint of where the wetness could go ... let's be specific.
I know we don't have a forecast." From iRacing's Precipitation (0 to 1), in the tiers overlays use (SimHub,
RaceLab; his source, 12-20, in the [brief](../brief.md)): drizzle 0.01 to 0.15, light 0.16 to 0.35, moderate 0.36 to 0.65, heavy
from 0.66. His wettest race, the Glen, peaked at 0.168: light for three laps, drizzle after. A change holds 30 s before it's said; what it is when
he gets in isn't. "Rain starting, light. Track is moderately wet, it'll get wetter", "Rain getting heavier, now moderate",
"Rain easing, now drizzle", "Rain stopped. Track is moderately wet, it'll start drying". In the car, any session.
`Rain.cs`. The Glen IMSA race: 7 calls in 2 h 40.

## Faster car approaching (12-20)

His ask after the Glen IMSA race: "just say faster class approaching (regardless if they're lapping)", "cluster the lapping
cars", and in practice "in any case of a faster car approaching (same class or not) i need that heads up, use their typical
paces against mine". `Approach.cs`.
- **Race:** cars of other classes. **Practice:** any car.
- **Faster:** its typical lap against his; before both have one, the classes' estimated laps, or in his class best against
  best. Said only when it gains enough a lap to reach him within a lap (gap ≤ gain).
- **Counted** at 5, 3 and 1 s (a setting): "Prototype approaching, 5 seconds", "3 seconds", "1 second". Several classes
  together, or his own: "Faster car approaching".
- **A string is one call:** cars each within 2 s of the next (his 1.5 to 2; a setting): "3 prototypes approaching, 5 seconds".
  A car counted in stays quiet for 60 s. Pit road counts nothing: the lane can read as on track.
- **After another call** the count says what it's counting (his): "3 seconds to approaching prototype". The lapping car's and
  the hot lap's countdown say their whole line again.
- Counted as the lapping car is (12-28, one shared count): only the nearest; each mark once until it drops out of the watch
  window; first seen inside the window, not counted until it drops out, unless it left the pits in the last 30 s (01-01); off
  pit road and after the
  rejoin call, counted at once; first counted inside the marks, said at its gap.
- On his out lap in practice "Hot lap behind" speaks instead.
- A car on its first laps counts too (12-25): another class at once, his own class once Soma has timed a lap of it.
- Not a car stopped or crawling (under 15 m/s, 12-29), as the lapping car.
- **Before the engineer** (12-30, his, Motegi 12-29: "Lapping cars got delayed until after the radio call"): this count, the
  lapping car's and the hot lap's go on a line of their own (`CallScheduler.IsCarComing`, `Engineer`): they wait for no engineer line
  queued or rendering, and cut off one playing, which then moves to its next spot (a lap call) or is said again after, as when the
  spotter cuts it. The spotter still cuts off anything; a count waits for the spotter and for the count before it (a line of its
  own voice before it doesn't count against the 5 s it waits, 01-01). At Motegi
  "2 prototypes approaching, 4 seconds" and "3 seconds" waited behind four strategy lines, 6.5 and 7.8 s late.
- **Rendered ahead:** a string of up to 8, of prototypes or of faster cars, and "Hot lap behind" at each second, are clips made at
  start-up (12-30: at Motegi "6 prototypes approaching" took 1.9 s to render, and the spotter cut it as the first of them came by).

## Best laps (12-12)

His ask: "overall session best, and personal session best when they happen", races and practice (test drives too since 01-02). The session's fastest
lap when anyone beats it ("Fastest lap, P3, 29.98"; his own: "Fastest lap of the session, 29.98") and his best this
session ("Personal best, 30.12"; alone in the session, a test drive, every best is a personal best, 01-02). Green laps only (no pit road or caution in the lap: a 45.25 "fastest" against a 52.49
best was a lap through the pits), none under 80 % of iRacing's estimated lap. A lap after iRacing takes a lap back isn't green either (a leader's count once
went 87, 88, back to 87, and the next lap was timed from the wrong crossing). Lap 1 never counts (his, 12-12: "allow the best lap calls after lap 1"); the
first timed lap after it only sets the mark. Cars in a draft improve together (his rule): a best is said once the chunk of cars crossing the line is across,
the newest only (a chunk: cars within After a pass's group gap of the line). Position in a race is the order on track; in practice it's iRacing's (by best lap).

## Hot lap behind (12-12)

His ask: "a heads up in practice when a car is on a hot lap and I'm on an outlap". Practice and open qualifying (in lone qualifying the others aren't on
his track, 12-25), while he's on his out lap (out of the pits, not yet across the line). A hot lap, his rule: any car on track on a lap after its own
out lap. The nearest such car behind him (within half a lap), its gap at its pace, counted at 5, 3 and 1 s (setting) as
it closes: "Hot lap behind, 5 seconds", "3 seconds", "1 second" (my wording, the blue flag's shape). A car already inside
5 s when he comes out is said at once, at its gap in whole seconds (12-28; before, the mark above it); a car counted in stays quiet for 60 s. A car with no timed lap yet counts
(12-25), its gap at its class's estimated lap; so does any car before Soma has timed a lap, its or his. Not a car stopped or crawling (under 15 m/s, 12-29).

## Grid alarm (12-12)

His ask after missing the grid at Charlotte (12-11): "if we get to sub 10 seconds and I've still not gridded, we need
some kind of alarm to play, I've likely spaced out and am ignoring the calls." Out of the car while gridding is open,
from its first second (his, 01-01; it was from 10 s left until then): three 1 kHz beeps every second, through the
spotter's channel but behind the voice (01-01, his: "Engineer should have priority": a beep isn't played over a line, the
next one tries again), until he's in the car or gridding ends. The spoken countdown steps
aside while it sounds. Why from the first second: the Nordschleife grid on 01-01 (`20270101-080148`, a lap race) closed
at 60 s, 2 s after "1 minute until gridding closes", with him out of the car, so the alarm at 10 s left of the assumed
120 never came. His: "if we don't know the time, then we need to get in as soon as possible. But even on the timed ones,
you don't know": gridding ends once the last car is in, so no clock says when it will.

That race was a lap race, and it had no countdown at all: a lap race holds 604800 (its total) on `SessionTimeRemain`
through gridding, and nothing else counts down (every variable checked against that recording). Gridding there is taken
as 120 s from the session start (setting; 33 recorded races never ran past 120 s, and it ends about 4 s after the last
car grids; a session can set it shorter: his call, assume 120; 01-01's closed at 60). The lap-race countdown (60, 30, 15, 10, 5, 3, 2, 1) runs
on that clock; a timed race keeps iRacing's.

## Lapped car ahead (12-12)

His ask: "if I'm catching a guy that isn't for position, I need that heads up" at 3 s, and a clump as one call, like the
P4 to P6 group: "next 3 cars are blue flags". The nearest car ahead of him on track (within half a lap) that's at least
half a lap behind him in the race, said once as its gap (at his pace) closes past the mark: "Blue flag car ahead, 3
seconds" (one car, my wording) or "Next 3 cars are blue flags, 3 seconds". The clump is the lapped cars straight after
it on the road, each within After a pass's group gap (1 s) of the one before, both ways from it (up to him). A car
he's racing behind a blue flag car in the clump, which it may hold up, is named; the clump ends at the last lapped car
(12-12 Charlotte, him P2: the leader beside the first lapped car was left out; his call): "3 blue flags ahead of P1, 3
seconds", "Blue flag ahead of P3 to P5, 3 seconds". A car first seen
inside the mark after a restart isn't said; off pit road it is, at once (12-28, his: "if I come out of pits and there's a lapped
car within 3 seconds, I need that call"); a car said stays quiet for 60 s. Not under caution or before the
green. The mark is a setting (1 to 10 s).

## Qualifying result (12-09)

After his checkered in qualifying, once his result reaches the YAML (`ResultsPositions`, ~13 s
later in a lone qualifying): "P6, 3.5 off P1" ("P1, 0.7 clear of P2" when on pole), plus "0.5 off
P15 for iRating" when the iRating line (break-even position) is ahead of him. Then, until the session
ends, places lost as later runners post times, "Down to P7": on track only at spot 1 or spot 2 (12-25), in the pits as they come. Fixture `quali_wrap`.

A lap with an incident is "Invalid lap" at the line. Any other lap waits for iRacing's time, posted 1.4 to 2.0 s after the line
(his, 12-26), and his place is by that time, as everyone else's is: Soma's own clock is iRacing's to 0.001 s on most laps, but one
lap in 8 in qualifying is a 60 Hz tick off (0.017 s; 40 recordings, 12-26), and at Michigan that had his 38.084 at 38.101, behind
two cars within 0.013 s: "Qualified P12" for P10. Fixture `quali_posted_time`. One iRacing throws out without an incident (a
touch of the wall) is "Invalid lap, still P8", and the lap before it stands (12-25). The wrap-up waits for iRacing's time too.
Fixture `quali_wall_lap`.

## Catching or managing; fastest behind (12-09)

**The catch rule** (his, 12-09): a gain is said only if, kept up, it closes the gap before the flag:
gap ≤ gain per lap × laps left (laps left unknown: any gain). "0.1 faster but I won't catch them by
the end: not said; 0.05 and I will: said." Forward and backward. Replayed over his races: 20
fastest-behind and 9 "gained" lines gone, 23 fewer caught calls. **Projection** (12-09): the caught and
fastest-behind calls add when the gap will be down to 1 s (a setting; 0 = caught) at that rate:
"You'll be within 1 second with 3 to go", "They'll catch you with 5 to go", "... at the flag";
worked out from the gap measured when it's said.

At his crossing: after `QuietAfterLaps` (3, a setting) laps without catching anyone, the gap ahead
falls silent; a caught call brings it back. The fastest car behind (within 10 s, the car that gained
most over the last lap both completed, and reaching him before the flag) is its own lap call, Spot 2
by default: "P5 gained 0.4, 1.8 behind". Nobody gaining: nothing. Gap measured when said.

## Radio calls on the first lap (12-09)

First lap of each practice and qualifying session: "Radio call 1", "Radio call 2" as he passes the
spots, on track only, once per session.

## Minimum speeds in practice (12-28)

His, before Motegi practice: "that's actually useful" (the ACC Soma had live minimum speeds, jumpy there; iRacing's speed comes
60 times a second). On the way out of each turn (the Track tab's, his else Soma's picks): his slowest speed there against his
best green lap's, "Turn 5, 4 slower" / "Turn 8, 3 faster", in km/h. A turn's stretch runs halfway back to the turn before (at
most 300 m) and halfway on to the next (at most 150 m: said on the way out, not down the straight). Said from 3 km/h off up to
25 (a spin isn't a corner speed), both settings in the call's panel. Not on the out lap, not after going off or onto pit road in
the stretch, nothing until he has a green lap after lap 1. Code: `Soma.Core/MinSpeed.cs`. Wording and numbers are Claude's
placeholders.

Incidents are said by kind and total (12-09): "Off track, you're at 2x" (1x off track, 2x loss of
control, 4x contact). Strength of field and the iRating line: on joining and at Race start (the grid),
races only.

## Ovals under caution (12-25)

His, before Michigan: "as it goes through the different turns, and while I'm not in the pack, it should say, oh, it's on turn 2".

- **Where the pace car is** (`PaceCarWatch.cs`): said as it comes to each turn and straight, at least 6 s apart (a setting: short tracks go
  by every 3 to 5 s), the first one 6 s after "Pace car is rolling". Quiet on pit road, where the leave count is about the pace car already.
- **In the pack, it stops:** an unbroken line of cars from him up to the pace car, every one within 150 m of the next, and he's down to
  1.3 times the pace car's speed, for 2 s (both settings). Out of it again: on pit road, a gap in the line twice as wide, or a good deal
  quicker. Michigan 12-12: 217 to 279 km/h catching it, 115 in line. His, 12-28: "as soon as it's all one clump". Until then only the car
  ahead counted: at Pocono 12-09 (3369 s) a car slowing for the caution put him "in the pack" with the pace car 3,354 m on, and nothing more
  was said. Over 17 cautions (Pocono, Talladega) he sat 7 to 330 m behind the pace car in line, up to 21 cars between, and the line
  stretches and closes up to 1.3 times its speed: every car within 5 % of its speed held at Talladega's short lines, rarely at Pocono's.
- **The turns** (`OvalPlaces.cs`) come from the traced map, not the Track tab's: those go by a corner's radius, and Talladega's are too wide
  to count. A bend is where the track turns more than its average over the lap; under 50 degrees it's a dogleg or the tri-oval. Two bends
  are turns 1 to 4, each split half way round; three (Pocono) are a turn each. No map yet, nothing said. Your edited turns aren't used here.
- **Get ready** (`GetReadyWatch`): iRacing's green-held flag. In 18 starts and restarts it came 13 to 15 s before the green at Michigan and
  Nashville, 24 to 25 s at Talladega, and 6 to 12 s before "Pace car in the pits". The same for every car: his cue for second gear.

## Fuel, cautions and the pits (12-09, Pocono)

- **Fuel to the end**: burn in L/min over his last 5 clean green laps (no caution, no pit road);
  minutes of fuel against minutes to the end (the clock plus a lap in a timed race, else laps left at
  his green lap time), said in laps. Tank = `DriverCarFuelMaxLtr` × `DriverCarMaxFuelPct` (Pocono's 50 %
  cap: 35.4 L). Checked against fuel left at the flag (Daytona, Spa, Oschersleben), errs short. Since 12-18 (his,
  after Monza): short means short of the laps left (the spare only goes into a stop's fill), within half a
  lap is "cutting it close" in litres, and in a timed race the leader's extra lap is said when it would leave him
  short. The math: [Strategy math](strategy-math.md).
- **Fuel window** (12-20, his): "Fuel window open, box by lap 30" once a stint, when boxing that lap adds no stop even at
  his highest burn of the last 5 laps; the least laps he can stop early over the race ("You can box up to 11 laps early") with the
  plan on the grid and leaving the box, and at the line when it changes by more than his burn's spread explains
  ([strategy math](strategy-math.md), section 11).
- **Cautions**: iRacing sets caution waving (0x8000) then caution (0x4000), never the yellow bits;
  the pace car rolling is a second trigger. Two grid moments: **Caution: first line** (his first
  crossing behind the pace car, pits closed) and **Caution: after the pits** (his first crossing after
  a whole lap with `PitsOpen`). Fuel under caution is ticked for the first line.
- **Tyres under caution** (12-09, ovals with a set limit; `TyreStints.cs`): the green laps left shared evenly over the sets left
  (his plan's "tyre sets to use" caps them): take them once this set has run its share. Green laps left = laps left less the
  laps this caution still runs (his, 12-28; no guess at later cautions): a caution runs the same at a track (Pocono: 13 of them,
  3 of his crossings each), so the race's last one says how long, its first the "Caution length" setting (3). The green
  stop on an oval goes by the same share (12-28).
- **Under caution, nothing about pace**: lap calls skip a lap with a caution in it; after-pass and
  car-lapping-you are off; only green laps (no pit road, no caution, for both cars) are compared.
- **Leave or lose a lap**: in the stall with repairs running, threat (pace car under caution, else
  the leader on iRacing's estimated clock) to pit exit, less the drive out at the limit + 2.5 s launch. Since 12-20 zero
  keeps him ahead through his out lap, counts for the car behind him too, and "Let the leader by" when it's too late
  ([strategy math](strategy-math.md), section 2).
  Pit exit is learned from cars leaving pit road.
- **Who's around you after a stop** (12-24, his: "after that's all handled, saying, here's the situation, with the cars on track at
  least"): races, road courses. Armed as he passes the first turn after pit exit, said in the next call window with nobody
  alongside: "You're P13, a prototype 1 second ahead, Smith, 2 laps up, 2 seconds behind". The nearest car each way **on the road**
  within 10 s (a setting), not by position; gaps measured as it's said. Dropped if no window fits in 20 % of a lap.
  Code: `Soma.Core/Around.cs`.
- **A car you're racing pits** (12-24, his: "then I can push a little harder if I need to for position on track"): races, road
  courses, green, cars of his class, and only once he has made his own stop ("less relevant if I have not pit yet"). On the next straight:
  - **Going in**, if fuel only brings it out within 3 s of him either way (his, a setting): "Smith has entered pits. He will exit 2
    seconds ahead of you if he doesn't take tires".
  - **Still stopped 4 s after its fuel is in** (Claude's number, a setting): a car he was warned about is "Smith is taking tires, we'll
    keep an eye on him", only if he took none himself; if he did, "our strats are equal and he's a non threat" (his), so nothing.
  - **Still stopped 14 s after it** (Claude's number, a setting), it's four tyres: a car they bring out near him is "Smith is taking
    tires. He will exit 1 second ahead of you" (Claude's words). Not sooner: 7 of 19 longer stops were only 10 to 12 s longer.
  - **Leaving its box** within the 3 s: "Smith is leaving his box. He will exit 1 second behind you, no new tires" / "on fresh tires" /
    "and he stops again" (Claude's words); a stop between fuel and four tyres isn't named.
  - **With a black flag, or damage it must fix** (12-25): nothing of its fuel or tyres, only "is leaving his box", without what the stop was. At
    Road America Ahsan stood 138 s on a black flag and was called "taking tires".
  - **Where tyres go on with the fuel** (IMSA) the length of the stop hides them, so nothing is said of tyres.
  - Dropped if no straight comes before the car is back on track. The math: [Strategy math](strategy-math.md), section 12.
    Code: `Soma.Core/CarPits.cs`.
- **A car near you serves a black flag** (12-25, his): "P19 Ahsan is in the pits, serving a black flag". Races, the car one place ahead of him or behind
  (a setting) in his class, once as it goes in, on the next straight if it's still in there. Only a flag already on before pit entry: one that comes on just
  inside is a new penalty. Never how long or where it comes out: iRacing's data doesn't say. Code: `Soma.Core/CarPenalty.cs`.
- **Car lapping you** and **Faster car approaching**: after a start or caution, only cars Soma saw beyond the 8 s window first;
  off pit road, every car behind (12-28).
- **Close enough to see** (1 s): no caught, gap or fastest-behind call about such a car.
