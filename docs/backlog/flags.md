# Flags and warnings

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **A wreck ahead**: "Yellow in T5, 2 cars", and seconds until you reach it
- **Which flags**: furled, one to green and caution flags are still silent
- **Yellow wording**: your phrasing for the placeholder
- **Flags through the spotter**: which voice, and does it cut the engineer off
- **GT3 restart line at the Glen**: the league's split start
- **Oil pressure warning**
- **Water temp in the draft**: ovals: call the rise before the light

## Full text

### A wreck ahead

- **A wreck ahead, part 2** (12-15, the Glen's lap 1: two GT3s stopped in the esses, he had to stop to miss one, P28 to
  P35): nothing said the track was blocked. iRacing's caution waving flag came at 403.8 s as he was slowing, and "Pace car
  is rolling, 46 seconds behind you" 40 s later. A short spotter call, "cars stopped ahead"; wording and distance are his.
  **His (12-23):** a spotter call, as it's an emergency: "Yellow in T5, 2 cars" (his turn numbers). **Open, his:** which
  goes first, a car alongside or the yellow; and the wording on a straight (Claude's: "Yellow before T5", the turn he's
  heading into). Test: 20261215-193922, 395-450 s. Part 1 is in the [archive](../backlog-done.md).
- **Time until the yellow** (12-08): "yellow in 8 seconds". Needs where the incident is (a slow or
  stopped car ahead) and his speed. Our own wording (a common spotter feature).
- **Slow or stopped car ahead** (Claude, 12-08): `CarIdxTrackSurface`, speed near him. Safety.

### Which flags

- **Which flags**: black, meatball, debris, red are spoken; still silent: furled (black flag
  warning), one lap to green, caution flags, crossed. One phrase per flag since 12-09 ("Yellow");
  human phrases later.

### Yellow wording

- **Yellow wording** (12-09): placeholder "Yellow. P4 caused it[, lapped car]" and "Yellow cleared";
  his phrasing. Check the named cars against what he saw.

### Flags through the spotter

- **Flags through the spotter** (12-08): a setting for which voice says flags; does a flag cut the
  engineer off like a spotter call?

### GT3 restart line at the Glen

- **GT3 restart line at the Glen** (12-13): he stopped level with the pit-entry barrels on his out lap, lap distance
  0.9567 (pit road starts at 0.9533). For the split start: his class may go after this point, and has started by the
  S/F line (league rule). Also kept (his, 12-13): fuel-only stops still exclude any stop with optional repairs on offer
  (the Glen lap 7 fill, 24.8 L in 11.0 s, stays out).

### Oil pressure warning

- **Oil pressure warning** (`EngineWarnings & 0x0004`, `OilPress`); check it doesn't fire on start.

### Water temp in the draft

- **Water temp in the draft (ovals)**: call the rate of rise before the light (`WaterTemp`,
  `EngineWarnings & 0x0001`). Threshold per car unknown.
