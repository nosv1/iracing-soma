# Setup brief: Mercedes-AMG GT3, and the Glen

Started 12-15 (the profile's "Becoming the expert" protocol). What Claude knows about setups and where it comes from.
**Covers the Mercedes-AMG GT3 2020 only** (iRacing folder `mercedesamgevogt3`). Labels: **[manual]** is iRacing's
manual for this car, **[measured]** is from his recordings, **[inferred]** is Claude's reasoning and can be wrong.

## The answer for the Glen

- **The car does understeer, and not only at high speed.** It's worst in T10 (191 km/h) and T6 (138 km/h), then T5
  (177 km/h). The fastest corners, T2 to T4 (215 to 245 km/h, flat out), show none. Turn-in is fine almost everywhere;
  the problem is the middle of the corner, as he comes off the brake and back to throttle.
- **First change: front anti-roll bar D4 to D3.** One setting, and it should act at both speeds.
- **Second, if T5 and T10 still push: raise the rear about 3.6 mm**, which moves downforce forward.
- **For tonight's race:** race what he knows unless D3 gets its laps in practice first. Either way, **check the fuel**:
  the setup still held 12 L from the pit test on 12-14.

## Symptom, then change

Understeer: the front slides and the car won't turn as much as the wheel asks. Oversteer: the rear slides. The manual
says what each part does; which corner phase it suits is partly inferred.

| Symptom | Change | Side effects |
| --- | --- | --- |
| **Understeer mid-corner, any speed** | Softer front anti-roll bar (the bar that resists body roll; D1 soft to D6 stiff) [manual] | More roll, lazier steering, less control of ride height in fast corners [manual] |
| | Stiffer rear bar (D1 to D7) [manual] | Less rear grip; the car takes a set faster at turn-in [manual] |
| **Understeer in fast corners** | Raise the rear: downforce moves forward, and the total goes up to a point [manual] | More weight transfer at the rear in slow corners; less stable under braking if it goes past the target height [manual] |
| | Lower the front: more front and total downforce [manual] | Below about 40 mm at speed, total downforce falls again [manual] |
| | Less rear wing: less drag too [manual] | Less downforce, lower cornering speed [manual] |
| | More negative front camber (tyre leaned in at the top) [manual] | Worse braking, more tyre wear; move brake bias rearward [manual] |
| **Understeer fast, oversteer slow** | Stiffer rear springs, with a lower static rear height [manual] | Less traction, worse on bumps [manual] |
| **Understeer off throttle, on entry** | Fewer diff friction faces, or less preload (locking that is always there) [manual] | Less preload: more lift-off oversteer, less entry stability. Fewer faces: more inside wheelspin over kerbs [manual] |
| | Front toe-out (fronts of the wheels pointing apart): sharper turn-in [manual] | Less straight-line stability [manual] |
| **Understeer on throttle, at exit** | Less front low-speed rebound (how slowly the damper extends), or less rear low-speed compression [manual] | Nose and splitter lift more [manual] |
| **Oversteer** | The same changes the other way; for lift-off oversteer, more preload [manual] | More preload: more off-throttle understeer, and snappier on hard throttle [manual] |

**Keeping the balance when the wing changes [manual]:** +1° of rear wing is matched by the front 1.2 mm lower or the
rear 3.6 mm higher. So 3.6 mm of rear height is worth about 1° of wing in balance.

**Heights at speed for the most downforce [manual]:** wing 9°, front 40 mm, rear 67.5 mm, each ±2.5 mm.

**Bump rubbers** (stops the suspension lands on): a smaller gap means earlier contact, so better stability in fast
corners and less grip in slow ones and on rough surfaces [manual].

**Fuel:** as it burns off, weight moves forward and the car tends towards understeer [manual].

## His situation

**The setup is iRacing's own `medium_downforce_sprint`, apart from fuel.** Loaded from iRacing's folder on 12-13 and again
on 12-14, it gave identical values both times; on 12-14 only the fuel was then changed, 53 to 12 L [measured]. The
"modified" flag doesn't mean he tuned it. The car is confirmed as the Mercedes-AMG GT3 2020.

| Aero | | Chassis | |
| --- | --- | --- | --- |
| Wing | 5° | Anti-roll bars, front / rear | D4 / D5 |
| Aero calculator | front 42, rear 56 mm, 45.6 % front | Springs, front / rear | 300 / 275 N/mm |
| Static height, front / rear | 50.1 / 72.8 mm | Bump rubber gap | 12 / 26 mm |
| Camber | -4.0° / -3.0° | Diff | 8 faces, 100 Nm preload |
| Toe | -3.0 mm total front, +1.5 mm each rear | Dampers, front | 5 / 5 / 6 / 4 |
| Cold pressures | 159 kPa | Dampers, rear | 5 / 5 / 6 / 5 |
| Brake bias | 52 % | Fuel | 12 L |

Dampers: low-speed compression, high-speed compression, low-speed rebound, high-speed rebound.

- The calculator's heights are typed-in references [manual], so 45.6 % isn't a measurement of the car on track.
- On track he ran TC 9 and ABS 11, not the setup's 10 and 10, and brake bias 52 to 54 % [measured].
- **Downforce level:** the manual lists the Glen as High/Medium, and medium for top speeds of 250 to 270 km/h. He reaches
  about 265, so the medium setup fits.
- **League:** GT3 fuel is capped at 80 %, 84.8 L ([league brief](league-brief.md)). Our notes don't say whether setups
  are open.

## First case: "doesn't rotate, needs high-speed rotation" (his, 12-13)

### What was measured

**Number:** steering angle used, divided by the angle the car needs for the same speed and yaw rate (how fast it turns)
when driven gently. 1.0 means it answers normally; 2.0 means twice the wheel for the same turning.

**Data:** two test drives on 12-13 (`20261213-141941`, `20261213-144308`), the medium setup, 11 full laps without a pit
stop (102.3 to 103.6 s, 85 to 40 L). The ± is the spread from lap to lap. Six of the 11 have an incident; the five
without one give the same picture (T10 2.11, T6 2.16, T5 1.83).

| Corner | Speed, middle | Entry | **Middle** | Exit |
| --- | --- | --- | --- | --- |
| T10, left | 191 km/h | 1.37 | **2.18** ±0.28 | 1.76 |
| T6, left | 138 | 0.94 | **2.14** ±0.14 | 1.90 |
| T5, right | 177 | 0.90 | **1.92** ±0.24 | 1.47 |
| T7, right | 126 | 1.05 | **1.66** ±0.08 | 1.25 |
| T11, right | 162 | 0.86 | **1.59** ±0.23 | 1.40 |
| T1, right | 133 | 0.92 | **1.56** ±0.14 | 1.11 |
| T9, left | 105 | 0.98 | **1.54** ±0.11 | 0.71 |
| T8, right | 112 | 0.95 | **1.38** ±0.13 | 0.96 |
| T2 to T4 | 217 to 244 | 0.93 to 1.08 | **0.84 to 0.96** | 0.80 to 0.93 |

Turns are numbered in driving order. The slowest is about 105 km/h, so this says nothing about hairpins.

- **The extra wheel does nothing in T5:** it goes from 31° to 61° while the car's path stays about as tight (112 m
  radius, then 118 m). The front is already at its limit.
- **More downforce at the back makes the fast corners worse.** Four laps on `high_downforce_sprint` (12-14, 4 to 20 L)
  against four on the medium setup with similar fuel: T11 2.14 against 1.69, T10 2.44 against 2.17, T5 2.10 against
  1.79; T6 and T9 the same. That fits the manual. Only T11 is clear of the lap spread, the medium laps were in AI traffic,
  and the setups also differ in bars, diff and rear camber.
- **The outside front rides on its bump rubber** [inferred]: its travel stops at the same point in corner after corner,
  about 65.5 mm. With the high-downforce setup, whose gap is 2 mm smaller, it stops about 2 mm sooner. That makes the
  front stiff just where he wants grip.

**Method limits:** 10 samples a second. The steering ratio (17:1) is fitted from his gentle driving, not published; at
15:1 or 19:1 the corner order barely changes. This shows the front giving up, not whether setup or driving causes it.

### Test plan

Same fuel, no traffic, about **8 clean laps per setting**: the lap spread is about 0.25, so fewer laps can't show a
change of 0.3. Keep a change only if it helps, and go back before trying the next. Targets are inferred.

| # | Change | Why | He should feel | Telemetry should show | Cost |
| --- | --- | --- | --- | --- | --- |
| 0 | None. In T5 and T10, stop adding wheel at about 45° | Free; tests the driving first | The same line with less wheel | Lower ratio, same speed | None |
| 1 | **Front bar D4 to D3** | The push is there at 138 and at 191 km/h | Nose holds on mid-corner | T5, T6 and T10 down about 0.3 | Slower response, more roll in the esses |
| 2 | **Rear up 3.6 mm** | Balance like 1° less wing, without giving up wing | Fast corners turn; rear lighter on the brakes | T5, T10, T11 down, T6 less so | Less stable braking and entry |
| 3 | Front bump rubber gap 12 to 15 mm | Delays the stiff stop | More front grip in long corners | Outside front travel goes past 65.5 mm | Nose runs lower: watch for bottoming |
| 4 | Wing 5° to 4° | Last resort for the fast corners | Looser when fast, quicker on the straight | T5 and T10 down, top speed up | Grip in every fast corner |

**Recommendation:** step 1, then step 2. **Confidence:** high that the front gives up mid-corner (measured); high on the
direction of each change (manual); medium that step 1 is enough, because the bump rubber may be doing more than the bar.
**What would change it:** if step 0 fixes it, it's driving. If D3 helps T6 but not T5 and T10, go to step 2. If the rear
steps out at turn-in, stop: entry has no understeer to spare.

## Sources

| Source | What it gave | Checked |
| --- | --- | --- |
| [iRacing Mercedes-AMG GT3 2020 manual, V10](https://s100.iracing.com/wp-content/uploads/2026/09/Mercedes-AMG-GT3-2020-Manual_V10.pdf) (the link is filed under 2026/09) | Everything marked [manual] | 12-15, setup sections in full |
| [2026 Season 4 release notes](https://support.iracing.com/support/solutions/articles/31000179517-2026-season-4-initial-release-notes-2026-09-09-01-) | The Mercedes' own entry is only about the low fuel warning | 12-15, GT3 entries |
| [2027 Season 1 overview](https://www.iracing.com/iracing-2027-season-1-is-here/) | New tyre model for GT4; no Mercedes GT3 change mentioned | 12-15, the overview only |
| His recordings | Everything marked [measured]; iRacing build 2026.12.08.01 | 12-15 |

**Depends on the build:** downforce targets, the wing and height trade, and the downforce level per track. Check for a
newer manual each season. No independent engineering reference was read, so nothing here cross-checks iRacing's manual.

## Open questions

For him:
1. Are BWRL setups open?
2. Where did he feel it: T5 and T10, or T6 as well?
3. Is the rear comfortable at T10 entry? Steps 2 and 4 spend that margin.

Not found or not done:
- The detailed 2027 Season 1 release notes, so a Mercedes change in this build isn't ruled out.
- Where this tyre's grip peaks (slip angle), which would say how much wheel is too much.
- Real ride heights at speed: the live data has damper travel, not height.
- **Cars left out:** Porsche 911 Cup, Mercedes GT4, Super Formula Lights, FIA F4, and his oval cars (Street Stock,
  Trucks, Mini Stock, ARCA). Don't carry this page over to them.

**For Soma later (his design):** the steering ratio per corner can be computed from the variables Soma already records,
and the session YAML says which setup each lap was on, so two setups could be compared corner by corner.
