# Driving and setups

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Mechanic**: setup help from telemetry; first the Merc at the Glen
- **Balance map**: push and loose by corner, drawn on the track map
- **Wind on the straights**: headwind per straight beside the trap speeds
- **Setups over a race week**: burn, pace and falloff per setup
- **Spot reminders**: your own words at your own points on track
- **Watch my splits**: projected lap from the live delta
- **Braking smoothness**: pick one measure first
- **Start reaction time**: needs 60 Hz at the start
- **Top speed against the leaders**: match theirs, then set the car up from it
- **Consistency over a stint**: your lap spread against the fast cars'

## Full text

### Mechanic

- **Mechanic** (12-13, his): help with car setups. First case: Merc GT3 at the Glen doesn't rotate, needs high-speed
  rotation. Measure understeer from telemetry (steering angle against yaw rate and speed, by corner, low against high
  speed) before advising; then the change and why.
  **Claude as the setup expert** (12-15, his: "at some time, that'd be handy"). Start with a setup brief (the hub's
  "Becoming the expert"): sources for what each change does, per car, dated. The numbers are already recorded: session
  YAML `CarSetup` has the whole setup and `DriverSetupName` its name, so a change can be set against his laps. First
  baseline: the Glen Classic Boot, 12-14 18:19, `medium_downforce_sprint.sto` modified.
  From a video he shared (12-15, "Pro iRacing Teams Have Engineers, I Have Python", YouTube; a 911 GT3 R at Daytona):
  16 setups didn't beat the baseline and the driver found 0.4 s himself, so it must be able to say **"change nothing"**
  (no change worth less than his lap spread); go back to the baseline between changes; ask what the tyres are being
  asked to do, not which setup is fastest. **First check, no driving needed:** how fast he builds brake pressure in each
  big stop (T6 on the 12-15 crash lap: about 0.7 s to the peak, ABS from 60 to 67 % pedal).

### Balance map

- **Balance map** (12-27, his: "a pretty wicked visual... we could probably put that in Soma"): the track outline
  coloured by the car's balance in each corner, push blue, neutral gray, loose red, from a session's recordings; the
  slide on the throttle labelled at the slow exits. Made by hand for Road America (both Merc races, 12-24 and 12-25):
  steering against the yaw the speed needs (wheelbase 2.63 m, steering ratio fitted on light-cornering frames, 22.6),
  folded so left and right read alike, median of every frame over 0.8 g per 1/400 of the lap; body slip from
  `VelocityX/Y`. It found the rear stepping out flat out in second gear at T5, T6 and T8 (slip 2.1 to 2.7°, 3.2 to
  3.9° at worst), worse the slower the corner, and a push in the Carousel and the Kink. Open: split the colour by
  phase (braking, coast, throttle), since braking rotation and power oversteer both read red; 10 Hz frames make a
  quick steering unwind read loose (check with the steering held still, as the hand-made one did); two setups side
  by side, for the Setups tab. Scripts were throwaway (scratchpad); the Mechanic entry is its home.

### Wind on the straights

- **Wind on the straights** (12-27, his: "might need to start controlling for wind"): the headwind on each straight
  (wind from `WindVel`/`WindDir` against the straight's heading on the track map) beside each car's trap speed
  (speed from `CarIdxLapDistPct` over 0.5 s; checked against his own `Speed`: 0.15 km/h median off). Road America,
  the field's median top speed, 12-24 (wind 2.5 km/h) to 12-25 (16 km/h from 15°): into T5 -3.2 km/h with 16 of
  headwind, into T12 -2.8 with 15.7, the main straight +1.4 with 15.4 of tailwind. Fitted: about 0.14 km/h of top
  speed per km/h of headwind, plus 0.9 km/h slower everywhere that day. So compare a setup against the field in the same
  session (his gap to the other Mercs into T12 held at -1.1 in both), or correct by the wind. Two races only: refit
  on more. Home: the Debrief and the Setups tab.

### Setups over a race week

- **Setups over a race week** (12-19, his thought experiment): fuel cost is the car's (the ruler, measured first);
  burn, pace and tyre falloff are each setup's. Tag every run with its setup (the session info carries it), measure
  per setup, and the briefing uses the race setup's numbers. A week's programme: baseline, fuel plan, setup work one
  change at a time, lock, long run on the race setup. Kin to the practice programme.

### Spot reminders

- **Spot reminders** (12-09, design): his own points on the track map with a word to say there, as in
  the ACC Soma ("TC" where he needed min TC at x). The map and spot picking become part of the
  design, not just the two lap-call spots. Related: corner reminders (11-14 notes).

### Watch my splits

- **Watch my splits**: projected lap ≈ reference + live delta (`LapDeltaToBestLap` and siblings,
  each with `_OK`); which reference, and what to say.

### Braking smoothness

- **Braking smoothness**: pick one measure first (spiky application, ragged release, pumping);
  pedal traces need more than 10 Hz.

### Start reaction time

- **Start reaction time**: green to throttle onset; needs 60 Hz around the start (recordings are
  10 Hz).

### Top speed against the leaders

- **Top speed against the leaders** (12-27, his, after Road America 12-27 (`20261227-110447`, 180 min, P27 of 60); Wood "had what felt like a higher top speed car setup
  than me"): "match the top speed of the leaders and then develop a setting or a setup off of that to make sure I have
  enough top speed for the track". Soma has every car's place on track each frame, so each car's speed at the end of each
  straight (0.5 kph off on his own car, the pit window work). First: his top speed against the leaders' and the cars he
  races, per straight, in the Debrief; then the Mechanic's setup step. Wood finished P25 (two ahead).
  **Measured by hand, 12-27** (Road America debrief, C5): 40th to 45th of 56 GT3s at the straights' ends, about 1.5 km/h of
  it the damage; after the repair, 0.39 s a lap to Wood, lap by lap: about 0.22 on the straights (1 to 2 km/h all
  along), T14 0.10 and T1 0.08; he gains at T5, T12 and T13. Time from the line at each point of each lap is the measure. So the Debrief wants speed **along** the lap against a car, in 0.2 s steps:
  0.5 s blurs the braking and made a later braking point read as a slower corner (12-27, corrected).

### Consistency over a stint

- **Consistency over a stint** (12-30, his, ARCA Chicagoland `20261230-191349`: "sheesh bailey was fast, tigther lap times through the
  stint compared to most the other folks"). Each driver's spread of green lap times over a stint, fuel and tyre age taken out, his beside
  the fastest cars', in the Debrief. His to design.
