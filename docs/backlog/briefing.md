# Briefing

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **Event presets**: pick BWRL Glen and its rules fill in
- **Stint timer and fuel cap**: two open questions
- **Wind on a track map**: an arrow at each corner, before the race
- **Pre-race readiness**: the engineer says what's missing for this track
- **App grows past settings**: Prep, Live, Calls; the briefing's rules are in here
- **"Soma learned it" confirmations**: "pit loss is now 41 s"
- **Fuel weight from the car, not the track**: the Merc's measured cost reads as a guess
- **Use the fuel and tyre costs in the strategies**: the same strategies again, priced with both, listed below
- **Tank size beside the car's usual**: the race's tank as a % and as a full tank

## Full text

### Event presets

- **Event presets** (his: "whole format"): a named event (BWRL Glen) holding race length, stint timer, qualifying
  length, qualifying's last-lap rule (league: a lap started finishes; official: the flag ends it), tyre sets, fuel cap
  %. Picking one fills the briefing's inputs; track and car stay their own pick.

### Stint timer and fuel cap

- **Open, his:** the stint timer (my question: cap each stint at floor(timer ÷ lap) laps, one more stop when a
  strategy's stint runs past it?); the fuel cap (% of the tank as built, for the strategies' tank).

### Wind on a track map

- **Wind on a track map** (12-25, his, after Michigan, `20261225-184723`: "it's crazy how much the wind matters ... it turned Michigan into a very
  different track"; 3 and 4 were flat out, 1 and 2 weren't). The wind arrow next to each turn number on the track map, on the Race briefing more
  than the Debrief: "you're in preparation instead of after the fact". The briefing has no track map yet, so that comes first. For later.
  - **What the numbers said:** 37 km/h from the north, against 25 from the west the race before. T1-T2 0.22 s slower, T3-T4 0.55 quicker (his typical
    laps); qualifying had the same half second in T3-T4.
  - **The wind that matters is at the corner's entry** (Claude): head wind there, slower in and more air on the car; tail wind, the other way. The
    Debrief's sections average the corner with the straight after it, so T1-T2 read "head 19" with the wind behind him into turn 1.
  - **Also suggested** (Claude): said before the race, "Wind 37 from the north. Tailwind into 1, headwind into 3."

### Pre-race readiness

- **Pre-race readiness** (12-10, his idea on a drive): before a race, the engineer says what's missing for
  this track: no clean lap (no track map), pit exit not learned, no fuel burn. Needs per-track memory: today
  the burn and pit exit restart every session; only maps persist. Then "carry practice burn into the race".

### App grows past settings

- **App grows past settings** (12-10, his: strategy + race prep join the settings app; UI is Claude's call).
  Claude's plan: split by *when* it's used. **Prep** (before: pick track + car, the briefing: what's known,
  what's missing, pit loss, fuel, lap times by conditions), **Live** (during: what Soma said, the numbers
  behind the next call), **Calls** (setup: today's settings). Prep opens on the track iRacing has loaded.
  Mock it before building; he reviews.
  **Race briefing (12-10):** mock https://claude.ai/artifact/GwK7gvjxsiFY5yZs2jmdB1 (Daytona 6 of 8, Brands 2 of 8: map
  with call windows and incident spots, Known / Thin / Missing checklist, "In practice today"). His calls:
  **opened by hand** (often before he's in the sim), and **on joining a session only if it isn't open**. **Race
  details** read from the session when there is one, **editable** otherwise or when wrong (laps or time, fuel), so
  the math runs before he joins: **fuel needed, expected stops**. **Known after 5 clean laps; the value is the
  middle 3 of those 5** (drop the best and the worst). Still his: what else the checklist needs (tyres, track
  temperature, a goal); he's looking at the mock more.
  **Fuel to take (12-11, his):** for qualifying and for the race, from his green burn at this track and car. Counts
  the **laps before green**, measured per track from races.db (start fuel − lap 1 fuel − one green lap): short ovals
  1.7–2.8 laps (South Boston, Lanier, Langley), big ovals 0.8–0.9 (Daytona, Pocono, Charlotte), road 0–0.3; a new
  track falls back to its kind. Claude's proposal, awaiting his answer: race = (laps before green + race laps) ×
  green burn + the reserve, all green; over a tank, "fill it, N stops". Qualifying not worked through yet.
  **Opened from the Soma settings page** (his, 12-11). **Fixed setups:** at Langley (Mini Stock) he couldn't change
  the fuel; the session info says `IsFixedSetup: 1` and setup load type "fixed". Unconfirmed whether a fixed setup
  always locks the fuel; if so the briefing says the fuel is set for him instead of a number to take.
  **Race length (his, 12-11):** a lap race from the session. A timed race: `floor(minutes × 60 ÷ leaders' lap) + 1`,
  the leaders' lap = P1–P3's typical lap at this track and car from races.db; with no field data, his typical lap ÷
  (1 + his usual gap to the winner), learned as races are recorded (12-11: median 1.2 %, 19 races, 0.6–2.8 %; ovals
  1.2, road 1.0). The + 1 is the unmeasured finish rule.
  **The extra lap (his method, 12-11, a starting point):** with N laps predicted, the leader runs N + 1 only at
  `T ÷ N` a lap or faster. Possible if a leader has held that pace here: the fastest race leader's typical lap at this
  track and car in races.db (no data: his best lap ÷ 1.012). If possible, fuel for N + 1 ("20 laps, 21 if the leader
  averages 1:29.9; the fastest here averaged 1:29.6. Fuel for 21").
  **Pit stops (his, 12-11):** a race that needs a fuel stop takes the stop time off the race time for the laps shown.
  (12-20, his: live, the fill now takes the stop's fixed part off; strategy math, section 1.) The fuel to take ignores the stop loss (his: fuel sets the stops, the stops set the laps, the laps set the fuel; a
  loop, and more laps is the safe side). Leader's stops = `ceil(race fuel ÷ tank) − 1`. A stop = `drive-through + braking into the box + service
  + launch out of the box`; service = litres ÷ fill rate (+ tyres). Drive-through per track from races.db (23–55 s);
  measured 12-11: into the box 1.8 s, out 2.1 s; fill ≈ 3.4 s + litres ÷ 7.8 L/s (ARCA, Pocono only; other cars
  unmeasured). See wiki/strategy-math.md.
  **Fuel to take (his, 12-11):** `(laps before green + race laps) × green L/lap + reserve`, the reserve the same
  slider as the live fuel call (1.1 laps); all green.
  **From his old strategy sheet (12-11, scratch.gs + screenshots; ACC, SRO GT3 rules, not iRacing: the method
  carries over, the pit numbers don't):** race pace =
  quali × 1.013 (cf. his measured 1.2 % gap to the winner); fuel by L/s × stint time, padding 0.5 lap at quali pace,
  formation lap = L/lap × 1.05; pit: 1 L stop 8 s (box included), refuel 0.2 s/L, tyres 30 s + 5 s into the box,
  drive-through per track (Laguna 21 s); "pit gap to avoid blue flag". Endurance: stint timer, drivers and max stint
  blocks, tyre sets, Aggressive vs Conservative-with-refuel schedules (laps, fuel to add, stint time, pit, stop, start
  and pit lap per stint). Qualifying: fuel for the session, the pack (drivers × gap), when to leave the pits to miss
  it (optimal pit exit, pack interference). Next team event: Production Car Challenge, VIR, 4 h, 1–4 drivers, open
  setup, 12-18/19.
  **When a stop is unavoidable (his thought, later):** start lighter, e.g. ¾ tank. Any start fuel from (need − one
  fill) to a full tank is one stop; less = lighter early, longer stop. Needs the fill rate (s per litre) and what
  weight costs in lap time first.

### "Soma learned it" confirmations

- **"Soma learned it" confirmations** (12-13, his): when a briefing number that was missing or thin gets new data, say
  so. "That stop was 20.3 s in the box. Pit loss is now 41 s." Fill rate, tyre change, box in and launch, pit loss,
  burn. Only on new information.

### Fuel weight from the car, not the track

- **Fuel weight from the car, not the track** (12-28, Claude, from his question after Motegi practice: is the briefing up to
  date?). The fuel cost, 0.01 s a lap per kg, was measured in the Merc on 12-27 (Ricard's fuel-only stop and the 12-19
  test's heavy-light-heavy runs agree) and is the default; but the briefing counts only heavy-light-heavy runs at this
  track, so at Motegi it says "a guess", and Tyre falloff can't be Known without one. **Open, his:** does the car's measured
  cost count at a new track (perhaps scaled by lap length), so a heavy-light-heavy run isn't needed at each one.

### Use the fuel and tyre costs in the strategies

- **Use the fuel and tyre costs in the strategies** (12-28, his, after Motegi practice; "comes after the strategy bugs",
  which are built: the tyre mismatch in Save a stop, the splash-and-dash tyres). First a tick box; then (his, 12-29) "list
  them below the existing strategies so that when i click race this it's not confusing to soma which strat we're using".
  So: the existing strategies stay as they are; below them, the same strategies again with each stint's laps also carrying
  the fuel cost (kg aboard × s a lap per kg) and the tyre cost (laps on the set × s a lap), so a heavy stint or an old set
  shows in the total. Each row is its own pick for Race this. The costs are the ones the briefing already shows (Fuel cost,
  Tyre falloff).
  - **The baseline** (his, 12-29: "half tank, mid stint as a baseline"): the typical lap is a lap on half the tank as filled
    this week (the Merc at Motegi, 106 L × 0.8 BoP = 84.8, so 42.4 L) and mid-stint, half the laps a full tank runs on the
    set (about 13 at Motegi). A set's age counts from its first green lap, green running only. The reference moves every
    costed total by the same amount, so it never changes their order; it keeps a costed row comparable to its plain twin.
  - **The costs choose the tyres** (his, 12-29: "if we show that the tires cost more than a stop, then we choose to not or
    to change tires"). Every combination of tyres or not at each stop is priced (laps × age on the set × falloff, plus each
    stop's tyre seconds under the race's pit rule) and the cheapest wins; a set past its life (his 160 %, green running only)
    is never a choice. Not stop by stop: a set fitted at stop 1 also pays in stint 3. 6 stops is 64 combinations. So a costed
    row can differ from its twin: Race this saves it as its own pick, and the live box call takes the tyres it chose.
  - **Live, re-priced at each stop** (his, 12-29: "we should try and rework the optimal strat"): with a costed row picked, the
    box call prices the combinations again at each stop from the race as it stands (laps left, the set's real age, the stops
    still to come), as the fill already follows his real burn. The set's life stays a hard limit.
  - **Checked against his old sheet** (`scratch.gs`, his Apps Script): the same shape, every combination (`cartesianProduct`,
    there for driver orders), the impossible ones dropped, the best kept. Its tyres were a rule, not a price: Aggressive
    every stop, Conservative every stop but the last short one (the flex stint, built 12-28); a fresh set never gained
    anything there. It ranks a timed race by most laps first, then the shortest time; the costed rows keep the briefing's
    laps and rank by time.

### Tank size beside the car's usual

- **Tank size beside the car's usual** (12-30, his: "show the car's usual tank size in the briefing tab next to tank size as a
  percentage and as a full tank"). Beside the briefing's tank size: the car's full tank in litres, and the race's tank as a % of it.
