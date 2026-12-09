# Backlog

Chris's ideas, captured raw. Not prioritized, not specced; expand when picked up.

- **Spotter**: car left / right / clear calls.
- **Flag announcements**: speak flag changes.
  - **Time until intercept on a local yellow**: how long until I reach the yellow.
- **Line report**: gap ahead, gap behind, time left, in one line at the start/finish line. These
  are what I looked for first after zoning out during a race (11-11).
  - Open: every lap, or on request? Soma can't tell when I've zoned out.
  - Time left gets said as laps, the same number the race-distance milestones use. In a timed
    race that's laps computed from time left (11-11).
- **Which split am I in**: answer on request.
- **Race-distance milestones**: call out when laps left halves: halfway, quarter to go, and so
  on.
  - **Trap, timed races**: laps left is an estimate from the leader's pace, so it can move. A
    milestone could fire twice or get skipped; needs a rule.
- **Repair time**: how long the repair will take, before committing to the pit. Already on the
  question list in [notes.md](notes.md) with the vars to check (`PitRepairLeft`,
  `PitOptRepairLeft`, fast repair). `EngineWarnings` also has repairs-needed bits (`0x0080`
  mandatory, `0x0100` optional): may say "damaged" on track even if the times don't fill in yet.
- **Oil pressure warning**: speak it when the warning light comes on. `EngineWarnings & 0x0004`
  (pyirsdk `EngineWarnings.oil_pressure_warning`); `OilPress` (bar) is there for the trend.
  Needs a "what to do" (short shift? box?), and a check that it doesn't fire falsely on session
  start (OblivionsPeak hit that with its engine warnings).
- **Water temp in the draft (ovals)**: bump drafting blocks the radiator, temp climbs fast. Call
  it from the rate of rise, before the light: "temps climbing, get some air", maybe with time to
  the warning at the current rate. `WaterTemp` (C); light is `EngineWarnings & 0x0001`. Unknown:
  the threshold per car, and how fast it cools in clean air.
- **Start reaction time**: green flag → my reaction, for standing and rolling starts.
  - Green: the `SessionFlags` green bit, or `SessionState` changing to racing (check which is
    first). Reaction: `Throttle` onset is probably cleaner than a jump in `Speed`, which lags.
  - The 10 Hz recordings are too coarse (100 ms steps against a ~200–500 ms reaction). Live
    60 Hz is 17 ms. Or record at 60 Hz around the start (ties into the fps config below).
- **Braking smoothness**: a reading on how smooth my braking is.
  - Open: smooth how? Spiky application, a ragged release (trail braking), or pumping mid-zone.
    Each is a different measure; pick one first.
  - `Brake` / `BrakeRaw` (0–1), `BrakeABSactive`, `LongAccel` (`LongAccel_ST` is 360 Hz). Pedal
    traces need more than 10 Hz: live 60 Hz, or record faster (fps config below).
  - Needs a "what to do", and when to say it (after the corner? end of lap? on request?).
- **Watch my splits**: running alone, chasing or managing, I want to know how my laps look
  without a dash that shows a projected lap.
  - Projected lap ≈ reference lap + live delta: `LapDeltaToBestLap`,
    `LapDeltaToSessionBestLap`, `LapDeltaToOptimalLap`, `LapDeltaToSessionLastlLap` (sic), each
    with an `_OK` valid flag and a `_DD` rate. `LapCurrentLapTime` is the F3-box estimate.
  - Open: which reference (my best, last lap, session best), and what it says: projected lap,
    up/down vs reference, trend over the last few laps.
- **"Keep me posted on X"**: tell Soma to watch something more or less often, by voice.
  - Shape: a watch list, topic → how often (every lap, every sector, only on change, stop).
    Splits above would be the first topic.
  - Fits the router: "keep me posted on lap times" → a function call with topic + cadence.
  - Ties to per-key cooldowns on callouts (OblivionsPeak's `CalloutManager`, in notes.md).
- **Radio effects**: make Soma sound like team radio, not a clean TTS voice.
  - Usual recipe: band-pass (roughly 300–3000 Hz), a little distortion/compression, light
    static, a click or squelch at the start and end of each line.
  - Lives in `Speaker`, between `synthesize` and `play`: Piper chunks are NumPy arrays, so the
    filter is array in, array out (SciPy has the filters). Pre-render the click once.
  - Watch for added latency (spotter calls later), and readability: radio filtering makes
    speech harder to understand, so keep it mild or make it switchable.
- **Voice personalities**: build a voice from personality traits (calm/excitable, terse/chatty,
  accent), maybe randomized per session.
  - Piper can't take a description; a trait has to map to something it can do: which voice
    model, `SynthesisConfig` (`length_scale` = speed, `noise_scale` / `noise_w_scale` =
    variation, `volume`), and which wording the templates use. All installed voices are
    single-speaker, so `speaker_id` adds nothing yet.
  - Wording is the larger part: terse vs chatty means a second set of templates, or LLM phrasing.
  - Engines that take a text description of the voice exist (e.g. Parler-TTS); heavier, GPU.
  - Ties to the race-control voice (`en_US-norman-medium`) and radio effects.
- **Tester warnings**: when Soma sees something it doesn't handle, I need to know, even in VR.
  First case: an unknown `SessionType` (enum `_missing_` → `UNKNOWN` + warning).
  - All three: log file (WARNING+, in the run's recording folder so it replays), spoken once,
    and a list at shutdown ("2 unknown session types: Warmup, Heat").
  - Speak once per value (set of already-announced), not per frame. Short, distinct prefix
    ("Debug: ..."), maybe its own voice.
  - One general path, not a special case per unknown: pit-lane start lap counts, `-1` flicker,
    server switch are next candidates.
  - Switchable (`--debug-voice`); off by default if it ever ships.
- **Config file**: settings out of `main.py`, starting with recorded fps.
- **Ruff N802 on `iRacing` names** (`recorder.py`): keep the casing and silence ruff. Either a
  per-line `# noqa: N802`, or once in `pyproject.toml` under `[tool.ruff.lint.pep8-naming]`.
  A noqa comment above the line didn't work; ask why.
- **Other cars' flags** (`CarIdxSessionFlags`): per-car flags for every car: meatball
  (`repair`), black flag warning (`furled`), pit service open (`servicible`). Never holds track
  flags (green, yellow, ...); those are only in `SessionFlags`. The player's per-car bits match
  `SessionFlags` every frame (10-20 race: 11 other cars flagged at some point).
  - Context for the caught call: "P5 has the meatball", damaged and slow, catchable.
  - May explain outlier catches (the 7 s one): check the caught car's flags on that lap.
- **Fast car coming through** (12-08): when the fastest car, or a very fast one, is behind on
  track, know that someone is making their way through the field, or the estimated time until
  they catch me. Design open, his to figure out later. Likely the caught call in reverse
  (laps to catch, from the 10-13 notes) applied to cars behind.
- **Split on joining** (12-08): say which split we're in when joining the race. The session
  YAML has no split number (checked a 10-20 recording: SeriesID, SeasonID, Official, each
  driver's IRating; no split). Split N of M needs iRacing's data API (clients paused as of
  12-01). What the YAML can give now: strength of field and his iRating rank in the field.
- **iRating line** (12-08): the break-even position ("finish P8 or better to gain"). The
  broadcast project already does the math (`claude-broadcasts-iracing/src/broadcast/irating.py`,
  `break_even_position`, community formula); port it. Inputs are the drivers' IRating in
  the session YAML.
- **When each fact is said, set by him** (12-08): per fact, pick the moments it's said
  (joining, race start, his line crossing, on change, when asked, never). His ideas: drag
  and drop, a dropdown, or radio buttons. Claude's suggestion: a grid, facts as rows and
  moments as columns, a checkbox in each cell (a fact can want more than one moment, which
  rules out radio buttons; a grid beats drag and drop for a short fixed list). Code side:
  facts get computed without knowing when they're said; a scheduler picks by moment from
  the settings. Comes with the UI (voice picker too).
- **Session timing calls, DRE-style quality of life** (12-08, his, next up after the 12-08 race):
  "time to grid up", "1 minute until gridding closes", "N minutes left in practice", and the like.
  Much of what made DRE useful. Facts from SessionTimeRemain, SessionState and the session
  YAML; each gets a row in the when-it's-said grid.
  **Claude's ideas in the same vein (12-08, unranked, his to pick or cut):**
  - *Session clock:* qualifying "time for one more lap?" (time left vs your lap time: start it
    before the clock runs out or not); "one lap to green" on pace laps; "green, green, green".
  - *Incidents:* "that's a 4x, you're at 12 of 17" (`PlayerCarMyIncidentCount`, the limit from
    the session YAML); a warning one incident before the DQ limit.
  - *Fuel:* "fuel to the end" or "short by about 2 laps" (`FuelLevel`, use per lap measured
    by Soma); a reminder in practice to check fuel before qualifying.
  - *Pit road:* "limiter" if you enter pit road without it (`OnPitRoad` + the pit-limiter bit
    in `EngineWarnings`); "traffic coming" at pit exit when a car is near on track.
  - *Safety:* a car slow or stopped ahead (`CarIdxTrackSurface`, speed near you). Spotter-adjacent,
    maybe the most useful of these.
  - *Joining:* series, track, field size and strength (folds into the split/SoF note above).
  - *Session end:* finishing position, positions gained, best lap; iRating change once the
    iRating line exists.
  - *Weather:* "rain starting" or track getting wetter (`TrackWetness`, declared-wet flag).
- **Facts per session type, and their order** (12-08, his, said during qualifying):
  - *Qualifying* wants: no green / white / checkered (checkered maybe, after the line); yellow
    only for multi-car qualifying. At the line: **lap time, delta to my optimal lap, position**,
    and maybe **P1's time**.
  - The general shape: every fact is reportable; he picks **which** facts, **when**, and **in what
    order**, per session type (practice / qualifying / race). Settings-page consequence: the grid
    gets a session-type choice, and the line report becomes an ordered list he arranges.
  - "Optimal lap": his best sectors combined. iRacing gives `LapBestLap`/`LapDeltaToOptimalLap`
    live; check what the delta-to-optimal vars hold before building.
- **Track-position calls** (12-08 after the race, his):
  - **New-lap call** at lap distance 0.0. Carries the "caught the cars ahead" facts (as the
    caught call does now).
  - **Back-straight call** at a distance set per track. Carries facts about the cars behind
    ("the cars behind are lapping this fast").
  - **Per-track map** to show and set where calls are made; maps come as each track gets driven.
    (iRacing has no X/Y; build the outline from a recorded lap: speed + yaw, or lat/lon if the
    recording has it.)
  - **Laps with no catch:** the slowest lap time among the cars ahead and his gap to it, e.g.
    P6: of P1–P5 this lap, the slowest time and how much slower he was. Open: all cars ahead or
    a set number; whether a lap with an off counts as "slowest" (same question as the 7.4 s call).
- **Flags through the spotter** (12-08, his, mid-race): flag calls in the spotter's voice, with a
  setting for which voice says them (and the spotter's cut-in priority?). Wording: "yellow", not
  "YellowWaving flag" (one phrase per flag, the enum name never spoken). Human-sounding phrases
  later.
  Later idea (his): time until you reach the yellow, e.g. a yellow 8 seconds ahead. A common
  spotter feature; our own wording. Needs where the incident is (slow/stopped car ahead, see the
  safety idea above) and your speed.
- **Kokoro dials on the settings page** (12-08, his): expose what Kokoro can tune per voice:
  speed (the 1.2x "Soma ready." showed it matters), maybe voice blends. Lives on Voices & sound.
- **Mini sectors** (12-08, his): timestamp every car at N fixed points around the lap (e.g. 100).
  Gap between two cars = time difference at the same point, true at any moment (not only at the
  line). Builds on the on-track order (12-08). Telemetry is 60 Hz: at ~70 m/s a car covers
  ~1.2 m per tick, so crossing times need interpolation between ticks, as the line crossing does.
- **No spotter on the run to turn 1** (12-08, his report): iRacing reports CarLeftRight "clear"
  for ~12 s after green in all three 12-08 starts while a car was 0-2 m alongside (race 1:
  +3.9 to +10.9 s). Soma can see a car alongside from lap distance (no side): a "car alongside"
  call until CarLeftRight comes on? His design call.
- **Next car ahead, after a pass** (12-08, his): once an overtake has held for a few seconds (his
  number; a pass that's undone doesn't count), a call about the new car ahead: name, iRating
  (vs his), gap, and whether he's faster (their last few laps vs his). Claude's additions, his to
  keep or cut: same lap or a lap down/up (don't chase a lapped car); have they pitted / when
  (needs pit-stop tracking: CarIdxOnPitRoad, now recorded); their incidents if visible; raced
  them before (race history, 12-08). Endurance context: no long races recorded yet (all 12-20
  minute timed races), so pit strategy facts need one recorded first.
