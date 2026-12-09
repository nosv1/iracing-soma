# Engineer calls

Facts are worked out when their data is ready; a scheduler says them at the moments ticked in the
**When it's said** grid (fact rows × moments). Code: `Soma.Core/Handler.cs`, `Calls.cs`,
`EventFacts.cs`; settings rows in `Soma.App/WebUi.cs`.

| Fact | Moment(s) | Notes |
| --- | --- | --- |
| Caught call | Spot 1 / 2 | the car ahead he gained on most this lap, and the gap |
| Slowest car ahead | Spot 1 / 2 | laps he caught nobody: "Slowest ahead is P3, 0.2 quicker"; a tie is "Even with P3" |
| Gap to the car ahead | Spot 1 / 2 | when it isn't the caught car |
| Race milestones | Spot 1 / 2 | see [laps and milestones](laps-and-milestones.md) |
| Flags | On change | rules below |
| Pace car | On change | "Pace car is rolling" (leaves pit road), "Pace car in the pits" |
| Session changed | On change | |
| Drivers raced before, SoF, iRating line | Joining | [people and iRating](people-and-irating.md) |
| Soma ready, Connected | On change | switchable |

## Track spots (12-08)

Two places per track (fractions of the lap, saved per iRacing TrackID; default the line and
halfway). Lap facts are worked out at his line crossing and said when he passes the spot ticked
for them; ticking both says them twice. A spot just before the line: the old lap's facts go out
there, the new lap's wait a full lap. A tow or reset drops facts never said. Set on the **Track
spots** tab: a traced map of the track (from a recorded lap) with both spots, drag or slide.

**Track maps**: iRacing sends no position live; a lap is traced from his heading (`YawNorth`,
compass) stepped by lap distance, the clean lap that closes best kept. Spa closes within 4 m of
6.9 km, drawn clockwise, La Source a right hairpin. Cached in `%LOCALAPPDATA%\soma\trackmaps`.

## Flags

- Spoken: checkered, white, green, red, yellow, yellow waving, debris, blue, black, meatball.
  Debris and red (12-08: 20 debris flags all night, never said), black and meatball (12-08: his
  oval crash) were added after he noticed silence.
- **Qualifying**: only yellows, black, meatball (12-08: green / white / checkered are noise there).
- **After the checkered flag**: no caught calls, gaps or milestones (12-08).
- Wording is still the flag's code name ("YellowWaving flag"); phrases are open (backlog).
