# Session notes

Claude's notes for this repo. Cross-project context lives in the hub:
[nosv1/nosv1](https://github.com/nosv1/nosv1).

## Where things stand

**2026-10-10:** repo created (scaffolding only: this file, CLAUDE.md, README, .gitignore). No code.

**2026-10-11:**

- Stack decided: all Python. C++ SDK was cloned, read, then removed (C++ practice goes elsewhere,
  e.g. otto). pyirsdk in `env/` venv (Python 3.10). pyirsdk tutorials + vars table in
  [docs/irsdk/](irsdk/).
- TTS: Piper (CPU), voice `en_GB-southern_english_female-low` in `voices/` (gitignored).
- LLM: Ollama 0.40.3, `llama3.2:3b` and `llama3.1:8b` pulled.
- **GPU contention test done** ([bench/gpu_contention.py](../bench/gpu_contention.py), run
  `bench/runs/20261011-190912`, untracked). VR on Quest via Link at 72 Hz, big AI grid:
  - iRacing held 72 fps in every phase, incl. nonstop 8B generation.
  - Headroom (Oculus HUD): ~70% baseline, ~60% 3B continuous, ~50% 8B continuous.
    Occasional 72→70 dips also occur at baseline.
  - VRAM is the limit: 8.7 GB baseline, 11.4 GB with 3B, 14.0 GB with 8B (of 16).
  - TTFT ~0.03–0.05 s, 3B ~190 tok/s, 8B ~100 tok/s. One 15 s cold first request in the dry run,
    not reproduced; may need a warm-up call at session start.
  - With a one-line prompt, 3B invents facts badly; 8B mostly faithful but still embellishes.
- Project setup: Python 3.14 `.venv`, uv (`uv sync` / `uv add`, `uv.lock` committed), package at
  `src/soma/` installed editable. Ruff + mypy as dev deps. Ollama context default is 4096
  (models support 128K); ~8K fits either model in VRAM.
- Prompt playground: [bench/prompt_play.py](../bench/prompt_play.py) (`ollama.chat`, examples as
  prior turns). Learned: small models copy surface text of examples (quotes, numbers), so vary
  example values and keep each example's reply consistent with its facts; ambiguous keys
  (`position`, `driver`) get misread.

### Recorded data drives development (2026-12-08, pinned, his rule)

> "For efficiency and accuracy a priority of this development needs to be recording data and testing it,
> this is literally the epitome of mission-critical code development."

The loop, every session he drives:

1. **Record every live run.** A recording plus its log, same timestamp. A run that never connects leaves
   nothing behind.
2. **Replay it the same night.** Soma's call transcript (every call, session time, why) next to the log;
   he flags wrong, late, missing or extra calls.
3. **Each flag becomes a test first:** trim the moment into a fixture (`tests/recordings/trim_recording.py`),
   write the failing test, then fix. No fix without the test that caught it.
4. **Golden transcripts:** every full recording's transcript is kept in the repo; a test replays them all and
   diffs. Any behavior change shows up as a diff he approves or rejects. Full recordings stay local
   (100s of MB, gitignored); trimmed fixtures and transcripts are committed.

### Design direction (2026-10-11, pinned)

- Fixed-shape reports (caught call) start as **templates**: LLM phrasing needs examples + check +
  template fallback anyway, so templates are less work. Add LLM phrasing only if it feels robotic.
- Every fact handed to the voice carries **what to do about it** (fuel short → save X% or box by
  lap N), computed in code. No problem-without-a-solution messages.
- (Superseded 10-13 by the router role below; kept as a later option.) The LLM's real job: an
  engineer who **wants to succeed**. Inputs = goal + code-computed
  projections (laps to catch, catchable before flag, position if passed); LLM picks what matters
  and the tone. Open: where the goal comes from (driver-set vs inferred), first projection
  (laps-to-catch), how it resets targets when the goal slips.
- Example pool: keyed by event, only relevant examples per call, stored as data so it doubles as
  the eval set.

### LLM role narrowed (2026-10-13, brainstorm, pinned)

He doesn't trust 3B/8B to write code, and he's right: live code generation can't be checked
mid-race. Rule: an LLM job is OK only if code can cheaply check its output.

- **No live code fallback.** Unknown question → "don't have that" + log it. He writes the new
  built-in from the log between sessions (promotion loop kept, minus generated code). Hub spec
  still describes the fallback; update it there.
- **LLM = router.** Spoken question → `{"fn", "args"}`, `none`, or `{"clarify": [candidates]}`.
  Code validates fn/args. On `clarify`, code (not the LLM) asks "fuel or race?" from the
  candidate list; one pending question is the only cross-turn state. Prefer answering both when
  they fit in one line ("12 to go, fuel for 14") over asking; asking costs a second exchange.
- **Functions return facts + action** (pinned rule above); each ships a template sentence. LLM
  phrasing is an optional layer behind the numbers check, deferred.
- **Parameterize by car**: `gap_to(car)`, `best_lap(car)`; "leader"/"ahead"/"behind"/name are
  args. Hard part is arg resolution (names, car numbers, Whisper mishearing) — open whether the
  LLM resolves or passes the raw phrase to code matching against the driver list.

His first questions: gap to leader; best lap; leader best lap; expected finish position;
expected laps left; expected laps of fuel; am I being caught; **how long to repair** (added
10-14: know the cost before committing to the pit entry). Notes from discussion:

- Every "expected" is a modeling choice that's his: fuel = fuel ÷ avg burn over which laps
  (exclude pit/out/yellow?); laps left in a timed race follows the leader's pace (check
  `SessionLapsRemainEx` first); finish position needs everyone's pace + pending stops — do last.
  Each states its method ("on last 5 laps' burn").
- "Am I being caught?" is the caught-call projection reversed; pure laps-to-catch gets both.
- "Laps left" vs "fuel laps" is a real ambiguity → candidate for a combined fuel-vs-race
  function: "12 to go, fuel for 11. Save 10%, or box lap 8." Templates suffice.
- Repair time: `PitRepairLeft` (mandatory, s) and `PitOptRepairLeft` (optional, s), plus
  `FastRepairAvailable` (255 = unlimited) / `FastRepairUsed`. Unverified: whether they're
  populated on track before pitting (OblivionsPeak's engineer reads `PitRepairLeft` on track to
  detect damage, which suggests yes) and how repair time stacks with fuel/tyre service. Check
  both in a recording with damage. The action is his call: mandatory-only vs + optional vs fast
  repair, priced against pit lane loss and laps left ("45 s required, 30 more optional; fast
  repair available").

### 2026-10-13 (evening): recorder first, started

Reordered: the recorder jumped to the front; everything else (caught call, projections, router
eval) needs real race data to test against.

- `check_iracing()` (tutorial copy) axed; `iRacing` now has bare `connect()` / `disconnect()`.
- [docs/irsdk/irsdk_vars.md](irsdk/irsdk_vars.md) gained a session-info (YAML) section, built
  from a live dump, plus observed facts: `CarIdx*` arrays are **72** wide, pace car idx 64;
  `CarIdxPosition` 0 = empty slot / unscored, -1 = slots 64–71; YAML `ClassPosition` looks
  0-based (verify multiclass). `ir[key]` falls back from telemetry vars to YAML sections.
- His recorder (uncommitted, WIP): `main.py -r [DIR]` (default `./recordings`, gitignored),
  `Recorder` = queue + one non-daemon writer thread + sentinel, stopped in `finally`. Per tick it
  freezes and queues `{name: ir[name] for all vars}`; saves raw YAML bytes on
  `session_info_update` change. Also WIP: `Session`, `Driver` (`@classmethod` constructors).
- He thinks it records; not yet verified or tested.

### 2026-10-14 (morning): first race recorded

- Recorder fixed up and committed (`be8ad51`): 10 Hz via `SessionTick` delta (60 Hz confirmed:
  header `tick_rate` 60, 60 ticks/s measured), JSON lines, freeze/unfreeze once per loop in
  `main`, `Driver` constructors fixed. Uncommitted: STOP-file shutdown in `main.py` (mine, at his
  request: create `<record dir>/STOP`, checked ~1 Hz, loop breaks so `finally` flushes), his
  latest `recorder.py` (tick-reset handling, `exist_ok=False`).
- **First recording** (online, practice → qualify → 12-min race, `recordings/`, gitignored):
  15,674 frames, all valid JSON, 326 MB raw (~20.8 KB/frame; gzip measured ~10–12x on track).
  Final `session.yaml` has official race results. He moved it to
  `recordings/20261014-110000/`. I also snapshotted every YAML version externally (his recorder
  overwrites one file): `yaml_history/`, 172 files, renamed `<SessionTick>-<hash>.yaml` (tick
  the YAML took effect, estimated from wall-clock snapshot time, ~1 s; aligned to the frames'
  `SessionNum` changes) + `index.json` with original names. Loader rule: newest YAML with
  tick <= frame tick.
- Seen: `SessionTime` **resets per session** (139 → 1014 s over ~26 min wall). Timeline across
  sessions needs `SessionNum` + `SessionTime` or `SessionTick`. **`SessionTick` is continuous**
  across all three sessions: every frame gap exactly 6, no resets, no drops.
- `SessionInfoUpdate` is a shared-memory header counter (`ir.session_info_update`), **not** a
  telemetry var, so it is not in the frames. Record it into each frame to pair YAML exactly.
- I ran it in the background while he raced in VR, with spoken status via Piper
  (`en_GB-alan-medium`, now in `voices/`): only on session/flag change, stall, crash. He liked
  it. Lessons for Soma: silence = OK; short templates were enough; load the voice once (per-line
  model load cost ~9 s).

### 2026-10-14 (midday): loader design, his

He's building replay (`src/soma/loader.py`, started). Where he landed (his reasoning, coached):
the **frame dict is the interface**. `Session`/`Car`/`Driver` take a frame instead of `ir.ir`,
so nothing downstream knows live vs replay, and the `ir.ir` leak goes away. Loader reads
`frames.txt` one line at a time (generator + `yield`, `json.loads` per line), never the whole
file. Open, his call:

- Frames lack YAML sections (`DriverInfo`). Option A: a `Snapshot(frame, yaml)` with
  `__getitem__` that mirrors pyirsdk's lookup (frame first, then YAML), so `x[KEY]` code stays.
  Option B: pass frame and YAML separately; explicit, more signature churn.
- Live mode must build the same frame; only when `SessionTick` moves, as the recorder does.

### 2026-10-14 (evening): prior art, open source

- He's considering making Soma open source. Googling turned up
  [OblivionsPeak/ai-race-engineer](https://github.com/OblivionsPeak/ai-race-engineer): one
  6.5K-line file, 61 of 66 commits Claude co-authored, cloud LLM through the author's backend
  (login, 50 queries/day), no license, no record/replay. Its fix log ("false meatball/engine
  warning on session start", "CarLeftRight shifted by one") shows bugs a replay would catch.
  Worth borrowing as ideas, not code: its callout list (meatball `SessionFlags & 0x40000`, new
  `EngineWarnings` bits, `PitRepairLeft` rising, sector deltas from
  `LapDeltaToSessionBestLap`), absorbing flags present on connect / first on-track, and per-key
  cooldowns on callouts (`CalloutManager`).
- Open: the license (MIT vs GPL), his call, no rush.

### 2026-10-14 (evening): connection, loader done, tests

- **Connection:** `connect()` retries `startup()` with backoff capped at 30 s (he flipped
  max/min once); main loop does `disconnect()` → `connect()` on drop, so pyirsdk's cached var
  headers reset. `startup()` = one attempt (HTTP sim-status + 32 ms data-valid wait), not a
  background process. Known: STOP can't fire while `connect()` blocks (Ctrl+C still flushes).
- **Recorder:** per-run timestamped folder, YAML history `yaml_history/<tick>-<ts>.yaml` +
  `index.json`. **Requirement (his): every YAML tick is a recorded frame tick**; YAML is checked
  only on ticks a frame is recorded (`handle_new_tick`). First recording's `index.json` rewritten
  to his flat `{tick: file}` (string keys); `recorder.py` should write the same.
- **YAML is cp1252**: raw `yaml.safe_load` fails on all 172 files (`Å` byte), `.decode("cp1252")`
  first parses all. pyirsdk `_parse_yaml` (irsdk.py:647) does more sanitizing (quotes in names,
  leading commas); look there if a lobby breaks parsing.
- **Loader done:** `snapshots()` generator, exact-tick YAML pairing, raises
  `CorruptRecordingsError` if index ticks are left unmatched; `Snapshot.__getitem__` frame then
  YAML. Real recording: 15,674 snapshots (his run; temp count code since removed).
- **Tests:** pytest, fixture recordings in `tests/recordings/` (`valid`, `yaml_tick_without_frame`;
  cp1252 name; YAML switch at 630). 4 green. Taught: generator body runs only when consumed;
  asserts behind `if` pass vacuously → consume in a fixture, flat asserts.
- **mypy clean** on `main.py src tests` (stubs for yaml, `irsdk`/`sounddevice` ignored). It found
  4 real bugs. `possibly-undefined` is opt-in; enabling it would have caught the replay `ir` crash.
- Ideas go in [backlog.md](backlog.md) (his, raw, unprioritized).

### 2026-10-15: live/replay split, shared fixtures

- His: `main` split into two loops (record vs live stream, `13d1efc`); cars/drivers now dicts
  keyed by car idx (`1bd03bd`). Not checked by me whether replay runs end to end.
- Fixtures moved to `tests/conftest.py` (`a9540d0`): `recordings_path`, `valid_loader`,
  `valid_snapshots_dict`, `valid_driver_dict`. Taught: don't import fixtures from test modules
  (dependency chain isn't visible, couples files); conftest is auto-discovered.
- State at sign-off: 5 tests green, `uv run mypy main.py src tests` clean, ruff 6 left
  (E501 ×2 `loader.py:59-60`, N802 ×2 `recorder.py` `iRacing` names, 2 unsafe-fix). Run checks
  via `uv run`; bare `python -m mypy` hit another env and gave false `import-untyped`.

### 2026-10-16: second recording, caught call started

- **Second recording** `recordings/20261016-164405/` (gitignored): 3 sessions, race green
  16:59, checkered 17:14 (~15 min). 17,466 frames, all valid JSON, 218 YAML, 375 MB. Ran via a
  scratchpad watcher (spoken status, northern male voice); STOP file shut it down clean (exit 0).
  Live `Session.from_frame` survived 30 min without throwing (says nothing about its values).
- **Line-crossing math, his,** worked on paper first:
  `t_cross = t1 − p1 · (t1 − t0) / (p1 + 1 − p0)` (linear interpolation across the wrap; same
  answer from either side). He tried to skip it ("frames have `SessionTime`"); worked through
  why not: frame time is 0–100 ms late per car at 10 Hz, so on the fixture the un-interpolated
  delta gap is 0.100 vs a true 0.154 (35% off). Live 60 Hz is ≤17 ms late, but one code path.
- **`CarIdxLastLapTime` is official per-car timing** (seen populated for the whole field, `-1`
  for some laps, e.g. car 4 with a best but no last; cause unverified). Delta gap over a lap =
  difference of the two lap times, no interpolation needed. Absolute gap (laps-to-catch) still
  needs interpolated crossing times. Use lap times as the check on his crossings in real data.
- **Fixture `tests/recordings/crossings/`** (mine, uncommitted): 2 cars at constant speed,
  4 s laps, 50 frames. Car 0 crosses 0.388 / 4.388, car 1 0.769231 / 4.615385; gap 0.381231 →
  0.227385, **delta 0.153846**; `CarIdxLastLapTime` 4.0 / 3.846154 from the frame after each
  car's 2nd crossing, `-1` before. Generator lives in the session scratchpad only (will be lost;
  regenerate or move into `tests/` if the fixture needs to change).
- Added to `irsdk_vars.py`: `CAR_IDX_LAP_COMPLETED`, `CAR_IDX_LAP_DIST_PCT`,
  `CAR_IDX_ON_PIT_ROAD`, `CAR_IDX_TRACK_SURFACE`, `CAR_IDX_LAST_LAP_TIME`.
- Taught: `from_<source>` alternative constructors are idiomatic (keep plain `__init__` for
  tests); redundancy is the smell (`from_car_idx_frame(car_idx, frame)`, `Lap.create_lap`).
  `typing.Protocol` for `IRSDK | Snapshot`; he moved `Snapshot` to `snapshot.py`. Ticks = frame
  ID (int, unique, continuous); `SessionTime` = the math (float, resets per session).
- **His WIP (uncommitted), state at sign-off:** `Lap`, `Car.get_delta_gap_after_lap`,
  `Session.update_session`, tick dedupe in `handle_frame`. Untested (`test_crossings.py` is a
  `pass`). mypy 4 errors (`Lap.from_frame` missing `@classmethod`, `field(default=list)`,
  `update_car` missing `frame`, `Lap | None` append). Reviewed, fix now: laps don't survive
  frames (new `Car` each frame), crossing time not interpolated, guard on `laps_completed`
  not `len(laps)`. Noted: `laps[-2]` pairs by list position (mismatch between the two cars'
  crossings, lapped cars), any backwards pct counts as a lap (garage `-1`, tows), sign
  convention (+0.154 for self=0, other=1) undocumented.
- **His redesign, landed at sign-off:** one persistent `Car` per idx owning its laps, updated in
  place; previous frame kept as cheap scalars (`prev_lap_dist`, `prev_session_time`), no
  `old_car` chain.

### 2026-10-17: backlog, oval priorities

- Backlog grew (all in [backlog.md](backlog.md)): laps-left milestones (timed-race trap noted),
  repair time, start reaction time, oil pressure warning, water temp in the draft. Pyirsdk
  `EngineWarnings` bits checked: `0x0001` water temp, `0x0004` oil pressure, `0x0080` / `0x0100`
  mandatory / optional repairs needed (possible on-track damage signal).
- Both recordings: repair vars present, always 0.0 (no damage taken). Still unverified whether
  they populate before the pit box.
- **Priority signal (his):** he races ovals a fair amount; caught call matters less there.
  Repair time + spotter would let him use Soma in oval races sooner. He runs DRE now and wants
  to switch: plan is to note which DRE calls he'd miss and build those first.
- **Open, his call (parked, he was tired):** reorder Next around that. My suggestion: crossing
  test green → damage recording → live loop + repair-time call (first in-race feature, forces
  the live + voice pipeline) → spotter (latency; pre-render clips; ask what it beats iRacing's
  built-in on) → caught call for road. And a `docs/dre-calls.md` list (call, trigger, oval/road,
  would-miss), offered, not made.
- His plan for next session: test the function from 10-16 (`get_delta_gap_after_lap`) before
  the persistent-`Car` refactor. Low-energy path: build `Car`s with hand-made `laps` directly
  (plain `__init__`), no update loop needed.
- **Reminder (his ask):** when he's tired or hits a checkpoint, remind him to consider starting
  [otto](https://github.com/nosv1/otto-the-robot). Reminded at the delta checkpoint; he chose
  the voice line first. Still open.

### 2026-10-17 (evening): lap detection + delta tested (`7d7cc60`)

- His: persistent-`Car` redesign landed. `soma/handler.py` `handle_frame(session, frame)` builds
  a throwaway `Session.from_frame`, skips duplicate ticks, then
  `Session.handle_frame` → `Car.handle_frame` updates persistent cars in place
  ("handle_frame → update_x" is his template). Lap = `laps_completed` up **and** pct wraps.
  `estimate_lap_timestamp` takes prev/cur scalars (no `old_car`). `main` calls the same handler.
- Bug he found via fixture: crossing denominator written `p1 − (1 − p0)` instead of
  `p1 + (1 − p0)`; gave 0.4158 vs 0.388, plausible-looking, lap-count test passed anyway. Only
  known-answer asserts caught it. Also found the `laps[lap_to_compare]` off-by-one himself.
- Tests: fixture `tests/recordings/laps/` (his; same numbers as the old scratch `crossings`,
  which is gone). Module-scoped `laps_session` fixture, parametrized timestamp test, delta test.
  8 green, mypy clean, ruff 10 (6 auto-fixable unused imports, incl. `PiperVoice` in
  `handler.py`, `IRSDK` in `session.py`).
- Taught: `pp`, `pp locals()`, `display`, `interact`, `pytest --pdb`; `approx` goes on the
  expected side (bool raises); `zip` truncates silently; rounded expected values vs default
  `rel=1e-6` (use `2/13`, `10/13`, `60/13`, or `abs=`); parametrize reruns fixtures → module
  scope + ScopeMismatch.
- Delta = self lap time − other lap time (= `CarIdxLastLapTime` difference): `+` means self
  was slower, consistent whoever leads. He keeps it caller-relative, favors "relative to the
  leading car" later. His docstring still says "+ = further apart", false when self leads
  (his own test: +0.154 while closing). Noted, not fixed.
- Open, fix now (before voice): 0 laps → index −1 → `laps[-2]` `IndexError`; guard misses it.
  Edge tests (0/0, 1/1, unequal counts; a `car_with_laps(idx, timestamps)` helper makes each one
  line) parked in a TODO by him; the guard fix itself is not optional before voice.
- His loop is copied 3× (live, replay, test fixture); he dislikes it. Root is the parked
  live/replay unification (live as a generator yielding snapshots). He can't picture it yet;
  parked, not a priority.

### 2026-10-18 (morning): events, delta gaps ahead

- Backlog: braking smoothness, watch my splits (projected lap from `LapDeltaTo*`), "keep me
  posted on X" (topic → cadence watch list, a router call). `irsdk_vars.py` gained the vars the
  backlog names (`e43a74b`, mine).
- **Design problem (his):** a lap-based announcement needs "player + new lap", but
  `Car.handle_frame` detected the lap and returned `None`, so the fact was lost. Car shouldn't
  know it's the player (session owns `player_car_idx`). He rejected ACC's global queue (hidden
  coupling, breaks "snapshots in, event out") and chose **events stored on the car**:
  `car.events: list[Event]` (`soma/event.py`, `Enum`, `CAR_NEW_LAP`), cleared in
  `Car.handle_frame`; `handler.handle_events(session)` reads them per car after
  `Session.handle_frame`.
- Known hole, his call to leave: cars missing from the new frame skip `handle_frame`, so their
  events are never cleared → stale `NEW_LAP` re-read every frame. He wants proof of what a
  disconnect looks like first. Check: a car with `CarIdxPosition` > 0 → 0 mid-race in either
  recording. Clearing all cars' events before the loop fixes it regardless.
- His WIP (uncommitted): `CarDeltaGap`, `Car.get_delta_gaps_ahead(cars, positions)` (cars in
  positions 1..P−1, sorted by delta), `handle_events` with a `breakpoint()`,
  `test_sorted_delta_gaps` (no assert yet). Fixture `tests/recordings/laps_p2/` (mine): `laps`
  with `PlayerCarIdx` 1 (P2). Result at sign-off: `[CarDeltaGap(car_idx=0, delta_gap=-0.15385)]`,
  the expected −2/13. Noted: `get_delta_gaps_ahead` has no return type; `update_session` never
  refreshes `player_car_idx`.
- Taught: module-scoped generator fixtures are consumed once (`snapshots_with_laps_iterator`
  is empty after `laps_session`); he switched to a fresh `loader.snapshots()`. Single test:
  `uv run pytest tests/test_laps.py::name`, `-k`, `-s`, `-x`.

### 2026-10-18 (evening): Soma speaks; caught call checked on a real race

- **First spoken output** (his): `Speaker` (queue + thread, Piper), `handle_events` builds the
  caught call ("Caught P5 by 0.2 seconds / Gap is 1.3 seconds..."). Tests: `laps_p3` fixture
  (mine; 3 cars, player P3, sorted order ≠ position order), sorted-gaps and caught-call tests.
  Backlog: radio effects.
- **Live run aborted, replay instead.** Started live with a watcher; he stopped it. A silent replay
  of `20261016-164405` crashed in qualifying (`KeyError`, stale `session.positions` from the first
  frame). He fixed positions, then laps carrying over between sessions (`SessionTime` resets →
  312 s deltas). Lesson (his): replay the recordings before going live.
- **Checked against official times:** all 4 race calls match `CarIdxLastLapTime` differences keyed
  by lap number (−0.238, −0.367, −0.276, −0.070 → said 0.2, 0.4, 0.3, 0.1). I first said calls 2–4
  were wrong; that check read a stale value (below).
- **`CarIdxLastLapTime` posts late:** 1.1 s min, ~1.8 s median after the crossing, every car,
  both recordings; on the crossing frame it still holds the previous lap. `LapLastLapTime`,
  `LapCurrentLapTime` reset and `CarIdxLastLapTime` change on the same frame (player, 11/11
  laps); reset value = time since the real crossing (728.133 − 2.182 = 725.951 vs his
  interpolated 725.969). Posted value = his crossing diff (median 0.0000, ~85% within 10 ms).
  So `Lap.lap_time_s` (read at crossing) is one lap stale; timestamps are right.
- **Edge cases found in recordings, not handled:** pit-lane start makes `CarIdxLapCompleted` go
  0→1→0→1 with a pct wrap in pit lane (10-14 car 9; likely double-counted lap); car not in world
  flickers laps/pct/last to −1 and back (10-16 car 4); pct slightly < 0 at the line (4 frames).
- Open: lap pairing by list index vs lap number (late joiners, lapped cars); "Gap is 8.3 s" in
  the last call unverified; whether a 0.07 s/lap gain on a car 8 s up is worth calling; fake
  speaker for tests (`test_caught_call` speaks aloud, needs gitignored `voices/`, no assert).
- Scratch tools (session scratchpad, will be lost): `replay_dry.py` (prints calls per tick),
  `replay_check2.py` (calls vs official lap-keyed deltas), `lastlap_lag.py`. Empty folder
  `recordings/20261018-174349/` left from the aborted live run.
- His WIP uncommitted at sign-off: `main.py`, `car.py`, `handler.py`, `lap.py`, `session.py`,
  `test_laps.py` (incl. a `breakpoint()` in `handle_events`).

### 2026-10-19: first live race, silent; server switch found

- **Live run** with recording, `recordings/20261019-175649/` (gitignored, 437 MB, 210 YAML, all
  valid JSON): practice server → race server → full race at Oulton, P20 → P7. Ran under a
  scratchpad crash watcher (speaks only on non-zero exit); no crash, STOP exit 0. Short false
  start `recordings/20261019-175431/` (6 MB) left for him to keep or delete. I removed the
  `breakpoint()` from `handle_events` at his request (in his uncommitted `handler.py`).
- **Soma never spoke** past "Speaker initialized". Two bugs, both his, both fix now:
  1. iRacing moved him to the race server while connected: `SessionTick` reset (83673 → 59711)
     and **`PlayerCarIdx` 35 → 18**. `update_session` never refreshed `player_car_idx`, so Soma
     watched an empty slot all race. He has since added the refresh (uncommitted).
  2. `len(car.laps) <= 1` counted sessions once `laps` became `{session_num: [Lap]}`; race-only
     driving = 1 forever. Diagnostic replay with the idx forced to 18: all 11 race laps blocked
     there, 9 of them had a gain to call. He changed it to `len(car.laps[car.session_num])`.
- **Server identity** (in [irsdk_vars.md](irsdk/irsdk_vars.md)): `WeekendInfo.SessionID`,
  `SubSessionID`, `EventType` all change on the switch. `EventType` is the server's event, not
  the current session (race server says Race during its practice); current session =
  `Sessions[SessionNum].SessionType`. Lineup is per event (practice server: 0 Practice; race
  server: 0 Practice, 1 Lone Qualify, 2 Race). YAML lagged the telemetry switch by 54 ticks.
- Constants added to `irsdk_vars.py` (mine); lap fixtures `laps`, `laps_p2`, `laps_p3` gained
  `WeekendInfo` + `SessionInfo` (one Race session, SessionNum 0) so `Session.from_frame` can
  read them.
- **His WIP at sign-off (uncommitted):** `SessionType(StrEnum)` with `is_practice` /
  `is_qualifying` / `is_race` (taught: value lookup `SessionType("Race")`, `_missing_` →
  `UNKNOWN`; `@dataclass` on an enum makes it unhashable; `!r` = repr, `{v:!r}` is a format
  spec and raised inside `_missing_`, fixed). `Session.from_frame` reads `WeekendInfo` and
  `Sessions[SessionNum].SessionType`. At sign-off: 10 green, mypy clean, ruff 8 (old). Still no
  test for an unknown type → `UNKNOWN`. `CURRENT_SESSION_NUM` added (`71797d4`).
- Noted, not fixed: cars from the old server persist in `session.cars` (idx reuse across
  servers); recorder `index.json` keyed by tick alone collides across a tick reset (today's two
  servers didn't collide only because their ticks fell on different steps of the 6-tick spacing).
- Ideas: race-control voice for session/flag changes (`en_US-norman-medium`, downloaded to
  `voices/`; heartbeat that Soma is alive; absorb flags present on connect; `sounddevice.play`
  is one global stream, two `Speaker` threads cut each other off). Backlog: voice
  personalities, tester warnings (log file + spoken once + shutdown list).
- pytest warnings (57): `sounddevice` uses `.shape =`, deprecated in NumPy 2.5. Not ours; gone
  once tests use a fake speaker.

### 2026-10-20: event facts, red test stubs

- **Workflow (his):** a red `pytest.fail("TODO: input -> expected")` stub left at sign-off gives
  next session an immediate start without blocking the sign-off. I create stub files when a test
  is identified; he writes the bodies. `5df0e2d` (mine): `test_car.py` (delta gap: no laps either
  car, self has no laps, unequal counts), server-switch `player_car_idx`, YAML tick ⊂ frame ticks.
  Real bug behind one: `get_last_shared_completed_lap` checks only `other` has laps this session;
  self without → `KeyError`.
- **Facts, his:** `handle_events(session)` returns `list[EventFact]` (`event_fact.py`:
  `GapFact`, `CaughtFact` with nested `GapFact`, `event: ClassVar[str]`, `to_json`, `to_str`);
  speaking moved to `handle_event_facts(facts, speaker)`. No speaker in tests now. Shared loop
  steps pulled into `do_stuff()` (live + replay). He dropped subject/verb/object/adjunct for one
  dataclass per event: named typed fields, raw numbers (round when spoken), car resolved to a
  position for the line. Taught: dataclass inheritance (parent fields first, default-ordering
  `TypeError`, `kw_only`), `ClassVar`.
- Ruff: `extend-ignore-names = ["*iRacing*"]` (his commit `1244752`); 4 E501 left.
- Morning WIP landed (`b1cd935`): `test_caught_call` asserts per field with approx. Noted, open:
  `do_stuff` `session` param vs mypy; `Packet` wraps only `Session`; possible duplicate
  car-ahead `GapFact` when the car ahead is the caught car.
- Open: hub spec ([ideas/iracing-race-engineer.md](https://github.com/nosv1/nosv1/blob/main/ideas/iracing-race-engineer.md))
  still describes the live code fallback (dropped 10-13); offered to fix, no answer yet.

### 2026-10-20 (midday): Soma speaks live; race start, lap times

- **Two live races, Soma speaking** (recording on): `recordings/20261020-112829/` (14,830 frames)
  and `recordings/20261020-120232/` (9,058 frames, wheel came off; also the source of the
  `rolling_start` fixture). Both all valid JSON, STOP exit 0. He liked the speed after the
  line ("fast beats slow"). STOP file is `recordings/STOP` (`main.py` logs the path), not the run
  folder.
- **Bad calls heard:** "Caught P8 by 60.9 s", "Caught P9 by 7.4 s" (race 1; cause unknown, stubs
  in `test_caught_outliers.py`), "Caught P2 by 1.9 s" (race 2, cause found: the rolling-start
  crossing counted as a lap).
- **Race start, his fix:** `CarIdxLapCompleted` is −1 until the car first crosses; at the green
  it goes −1 → 0 with a pct wrap. He guarded on the old count ≥ 0 (renamed to "did finish lap").
  Also ignores tows / not-in-world flicker (−1 → n). `CarIdxLapCompleted` **resets per session**
  (checked in 3 recordings); his `event_laps_completed` name is misleading.
- **Lap times, his:** from his own crossings (this − previous timestamp); lap 1 = `None`.
  `CarIdxLastLapTime` was read at the crossing and was one lap stale (posts 1–2 s late, 10-18).
  His timings match official: median 0.0000 s, ~85% within 10 ms **at 10 Hz** (his comment said
  60 Hz; check it was fixed). Official lap 1 of a rolling start (72.01) ≠ his crossing diff
  (65.2): iRacing seems to time it from about the green; unverified.
- **Fixture `rolling_start`** (mine, `4d2adec`): race session 70–230 s, only the frame keys
  `src/soma` reads, 3.5 MB from 184 MB; laps match the full recording for all 12 cars.
  `tests/recordings/trim_recording.py` regenerates it; [tests/recordings/README.md](../tests/recordings/README.md)
  lists fixtures + the command. Rerun it when code reads a new var (e.g. `SessionFlags`).
- **Damage, answered:** on-track damage shows as `EngineWarnings` 0x80 / 0x100 (mandatory /
  optional repair), ~3 s before the incident count rose. `PitRepairLeft` / `PitOptRepairLeft`
  stayed 0.0 on track and on pit road; maybe only in the box (recording stopped before it).
- **HUD goal (his):** remove the whole HUD; each element is a call that speaks up or is asked.
  [hud.md](hud.md) (mine) lists them with source vars; priority + done are his. Vars added to
  `irsdk_vars.py`, all checked present in a real frame.
- **Flags, started (his):** `SessionFlags` is a bitfield; test bits with `&`, "turned on" =
  `new & ~old`. His plan: a `SessionFlag(IntFlag)` from the `irsdk.Flags` values (unknown bits
  are kept, no `_missing_` needed). `CarIdxSessionFlags` holds only per-car flags (meatball,
  black-flag warning, servicible) for every car, never track flags; player's bits mirror
  `SessionFlags` (backlog).
- Tests: stubs for delta-gap edges, server switch, YAML ticks, race start, outliers. Safety
  rating 2.36: sports car races, survive lap 1. Audio: set the headset as default output
  before starting Soma; switching mid-run untested (mine to test).
- Otto: Gazebo Fuel back; Depot model cached in WSL, setup gotcha committed there (`e015156`).

### 2026-11-11: SR planning (no code)

- Goal (his): formula SR to 4.00 by Thursday 11-12 → fast-track promotion to C. Fast track needs
  4.00 **and** completed MPR (count not stated in iRacing's support article; check).
- Facts looked up: SR is per license (oval / sports car / formula / dirt split), so corners only
  count in the license being raised. Session multipliers scale corners **and** incidents: race 1.0,
  time trial 0.35 (iRacing support); lone qual / warm-up ~0.35, qual 0.5 per secondary sources,
  conflicting; open practice doesn't count. Full table is in the Sporting Code, not found online.
- His incidents come from contact, mostly lap 1. Choice: FF1600 Rookie (12 min, every 30 min,
  makes every slot) over F4 (15 min, but ~45 min cycle), starting from pit lane to skip lap 1.
- Soma tie-in, unasked: incidents by lap from `PlayerCarMyIncidentCount` in his recordings would
  answer "is lap 1 where my SR goes".

### 2026-11-11 (evening): what he looks for at the line

- From a race tonight (not recorded): he'd zoned out while lapping. When he came back and crossed
  the line, his first look was **gap ahead, gap behind, time left**. Those three, together, are
  what he wants first when his attention comes back to the race.
- Logged in [hud.md](hud.md) and [backlog.md](backlog.md) ("line report"). Overlap: the caught
  call already speaks at the line, but only about the delta, not the gap itself or the time.
- Open, his call: every lap, or only when asked ("where am I")? Soma can't tell when he zones out.
- Time vs laps, his answer: the race-distance milestones (half, quarter, 5 to go, ...) are said
  in laps, and in a timed race those laps come from time left, so it needs math. His to model.
  The traps are already in the backlog: the estimate moves, so a milestone can fire twice or get
  skipped. Check what `SessionLapsRemainEx` already gives first.

### 2026-11-12: flags done, laps left started

- **Flags landed** (his, `4688f38`, `cfb3ac2`): `SessionFlag.from_frame` → `set[SessionFlag]`,
  `Session.events` with `FlagsChanged`, `handle_session_events` → `FlagsChangedFact` for newly-on
  flags only; flags present on connect are absorbed (first frame builds the session, no event).
  4 flag tests green on `rolling_start`. `do_stuff` takes `speaker: Speaker | None` (tests pass
  `None`, silent).
- **pytest hang, cause:** `Speaker`'s non-daemon thread blocks on `q.get()`; a fixture that never
  called `stop()` kept the process alive after the summary. He made `speaker` a yield fixture.
  `rolling_start_iterator` → `rolling_start_snapshots` (a `list`, so module scope isn't consumed
  once).
- **All recorded races are timed:** YAML `SessionLaps: unlimited`, `SessionLapsRemainEx` 32767
  (`0x7FFF`, the unlimited value) throughout. No lap-count race recorded yet (ovals likely are;
  record one). Lone Qualify has `SessionLaps: 2`.
- **His design for laps left:** far from the end, approximate (or time) is fine; the **last 2
  laps must be exact**. 1 to go = WHITE flag; 2 to go = where is the leader when time hits 0.
  Pace: leader's best lap (his old rule of thumb: 1.02× best). Fuel: time-based (burn/s × time
  left, own pace cancels) + 1 lap buffer; later.
- **Pushed at pause (`f5b225e`): the suite doesn't import.** `Car.race_distance_milestones` has a
  list default → dataclass `ValueError` (needs `default_factory`). mypy is clean; pytest dies at
  collection. Fix first.
- **His WIP (pushed at pause):** `Car.best_laps` + `update_best_lap`; `Session.estimate_laps_left`
  = `int((SessionTimeRemain + leader lap_dist × best) / best) + 1`; `SessionTimeTotal` /
  `SessionTimeRemain` on `Session`; race-distance milestones on `Car` (`f5b225e`).
  Earlier version crashed every multi-lap test (`float < None` on lap 1's `None` time); check
  `uv run pytest` before anything else.
- **Open, his:** the `+ 1` is the finish rule, **not measured**: find `SessionTimeRemain` → 0 vs
  WHITE / CHECKERED vs leader crossings in a race recording. Does the race clock include the
  pace lap (green was at 83.88 s race `SessionTime`)? Milestones = a named constant now, config
  later (two drivers would choose differently; measured iRacing facts are constants, not
  config). Spoken count rising when the leader's best improves: rule not decided.
- **Vars:** no per-car current lap time in iRacing; his crossings give it (now − last crossing).
  `CarIdxEstTime` (reference-pace time to the car's current spot) may turn lap pct into seconds;
  unverified. `CarIdxBestLapTime` / `CarIdxBestLapNum` are in the full recordings: ground truth
  for his best laps. `SESSION_TIME_TOTAL` added (`c9807a5`, mine).
- **Stubs (mine, uncommitted, awaiting his OK):** `tests/test_laps_left.py` (5) and best-lap
  stubs in `tests/test_car.py` (7). A `race_finish` fixture can be cut once `src/soma` reads
  `SessionTimeRemain` (it does now in WIP) and he names the window.

### 2026-11-12 (night): side task, livery (no Soma work)

- Built a Blue Angels livery for the Super Formula Lights on request ("just build it" for
  this; not the skill he's building here). Lives outside the repo:
  `C:\Users\chris\iracing\paints\superformulalights324\blue_angels.py` → `car_1471389.tga`
  (also copied to `Documents\iRacing\paint\superformulalights324\`). His iRacing cust ID
  1471389 came from `DriverUserID` in a recording's session YAML.
- Method worth reusing: a labelled UV grid (`--grid`) painted onto the car, read in the
  iRacing paint preview, maps template pixels to the 3D car. Guessing from the flat template
  was wrong about as often as right.
- Soma state unchanged from the 11-12 entry above.

### 2026-11-14: idea, corner reminders (no code)

- **His idea:** a "rally mode" that says corner names as he approaches them, for learning long
  tracks (the Nordschleife: ~8 min, 70+ corners). He already knows the track and wants to be
  **reminded**. So it's names only, no pace notes, and radius and speed aren't needed.
- Ideas I gave, none decided: get corner start/end `LapDist` from his own lap (curvature
  `YawRate / Speed` spikes; radius `Speed / YawRate`, apex = min `Speed`, if ever wanted). Call
  **sections**, not corners: Nordschleife names cover strings of corners, maybe 20–30 calls.
  Match an ordered name list ([oversteer48](https://oversteer48.com/nurburgring-corner-names/))
  to the detected corners by order. Prior art: Crew Chief "track landmarks" use the same shape
  (name + start/end lap distance, recorded by driving, renamed by hand). Auto-detection gives
  "turn 1..n" on any track.
- Design points raised: trigger by time to the corner (distance ÷ `Speed` vs how long the line
  takes to say), not distance. Pre-rendered clips. It conflicts with "never talk in a braking
  zone", so other calls need a priority order. Risk of a crutch (fade the calls out). The
  corner map is the same data the "hold messages for a straight" timing needs.
- Open, his: layout (Nordschleife / 24h combined / GP), names typed by hand vs detected from a
  recording. Needs a Nordschleife recording first (none yet). Offered: a throwaway plot of
  curvature vs lap distance once one exists. Not logged in his backlog.
- Suite still fails at collection (11-12 push); untouched.

### 2026-11-16 (morning): review against NASA/JPL Power of 10 (no code)

New hub standard (PROFILE.md, 11-16). I reviewed `def4840` as pushed; his local WIP may differ.
Measured: ruff 1, mypy clean, `mypy --strict` 42 (src + main) + 34 (tests). pytest dies at
collection; with the milestone default patched (temporarily, then reverted) it's 14 passed,
13 TODO stubs, 11 real failures + 6 errors, all `KeyError: 'SessionTimeTotal'`.
Passes already: no recursion (1), every function ≤ 60 lines (4), no metaprogramming (8).

**Fix now** (his):
1. `car.py:53` mutable list default → suite won't import. Also rule 6: his 11-12 note says
   milestones are a named constant. Is it per-car state at all?
2. Test recordings lack `SessionTimeTotal` / `SessionTimeRemain`; `Session.from_frame`
   (`session.py:70-71`) requires them. All 7 fixtures. See `trim_recording.py`.
3. Rule 10: ruff `tests/conftest.py:1`; `mypy --strict` (mostly missing return types;
   `Snapshot` imported from `soma.loader` in `car.py:13`, `driver.py:4`, `session.py:20`).
4. Rule 5: `car.py:72` `assert` in `__eq__` (stripped by `-O`; what should `__eq__` give for a
   non-Car?).
5. Rule 7: `loader.py:44-52` error message: adjacent literals join before `.join()`, so the
   preamble becomes the separator; and it lists all ticks, not the missing ones.
6. Rule 7: `main.py:41-45` `--speaker type=bool`: `-s False` is `True`.
7. Rule 5: `lap.py:38-49` no checks on inputs. What range can `lap_dist` take, and what does
   iRacing send for a car not in the world? The checks may point at the 60.9 s / 7.4 s catches.
8. Rule 5/7: unchecked lookups that can end Soma mid-race: `car.py:159`, `handler.py:24-26`,
   `session.py:94`; `main.py` has no handler around `do_stuff`. His design: crash, or skip the
   frame and log?

**Noted:**
- Rule 3: `speaker.py:14` queue unbounded; a caught call spoken a lap late is wrong info. Needs
  a rule (cap / drop stale / priority). `recorder.py:26` same, lower risk.
- Rule 7: speaker and recorder threads die silently on an exception (Soma goes mute, no log).
- Rule 2: `main.py:86` never waits, so it rebuilds `Session.from_frame` every spin
  (`handler.py:107` builds before the tick check). Matters next to the local LLM.
  `reconnect_timer` never resets (`main.py:110`); STOP isn't checked during the sleep.
- `main.py:67` replay passes `0.0` every frame, so the 1 s throttle never applies;
  `bool | float` return is a muddy contract.
- `STOP = "STOP"` compared with `is` (speaker, recorder): use a unique sentinel.
- `event_fact.py:11-15` base `to_json` / `to_str` return `None` silently.
- Rule 9: `recorder.py:61-63` reads pyirsdk privates (`_header`, `_shared_mem`).
- Bounds to write down: `Car.laps` grows with race length, cars ≤ 64 slots.

### 2026-11-16 (evening, laptop): Power of 10 fixes, Player design

His work, on branch `player_constants` (19 commits, `35f8563`; not merged). At 19:14:
pytest 25 passed, 1 xfail, 18 failed (all TODO stubs, no real failures); `mypy --strict` clean
on his code; ruff 1.

- **Done:** (1) milestones out of `Car` into `player_constants.py`; (3) mostly: `Snapshot`
  imported from `soma.snapshot`, dicts typed (`dict[str, Any]` only where JSON/YAML comes in),
  recorder lambda became a typed method that raises on a non-int tick.
- **Design he reached (Player):** milestones are per player, not per car. `Player` holds the
  constants and which milestones have fired (the state that earns it an object). Built once in
  `main()` like `Speaker`, passed to `do_stuff`; Session never knows it exists. Starts as
  `handle_frame(frame)`; takes the session (read only) when the milestone check needs laps left.
  Laps left is per car and lives on Car/Session: you finish on your first crossing after the
  leader's, so laps down mostly drop out. His formula: leader time left + on-road gap.
  Order: laps-left estimate first, then Player on top.
- `handler.py`: guards became `is_x()` predicates. Check next review: the `CAR_NEW_LAP` gate
  still exists somewhere, and where the `laps[session_num]` lookup went.
- Open, his: does `PlayerCarIdx` change mid-run? Stub `test_player_car_idx_follows_server_switch`.
- Correction to the morning review: the recorder tick check raises on the **main** thread
  (`handle_new_tick`), not the writer thread; uncaught, it ends Soma. That's item 8.

**Still open from the review:** ruff F401 `tests/test_laps.py:6`; (4) `assert` in
`Car.__eq__`; (6) `--speaker type=bool` (he knows why now; `store_true` vs
`BooleanOptionalAction` depends on the default); (5) and (7) touched, not reviewed; (8) crash
or skip-and-log, his design. Mine: `trim_recording.py:23` mypy `attr-defined`.

### 2026-11-17 (laptop): Player, session reset, milestone design

His work on `player_constants`, pushed at `d7efeae`; my stubs on top (`9260eb2`). Closed from
the 11-16 review: (4) `assert` in `Car.__eq__`, `trim_recording` mypy, ruff clean, mypy
config now `files` + `strict` (bare `uv run mypy` checks main, src, tests; `bench/` excluded).

- **Player:** built once in `main()`, holds `PlayerConstants` (frozen) and a `deepcopy` per
  session (`player_constants_for_session`). `__init__` arms the first session (the first frame
  never fires `SessionChanged`). `Player.handle_frame(session)` runs after Session and Car
  inside `handle_frame`, so it reads a finished session.
- **Pattern he reached** ("feels gross" → fixed): detection and mutation happen in
  `X.handle_frame` and append to `X.events`; `handle_x_events` only turns events into facts.
  Milestones go in `Player.handle_frame`, not `handle_player_events`.
- **Milestone design:** types stay separate (Lap, Percent), each list sorted, check the heads.
  Percent can come from `SessionTimeRemain / SessionTimeTotal` directly (measured, no laps
  estimate). On a crossing, pop **every** milestone reached, add **one** fact (his: set logic
  or similar). Popped never fires again (that's the rule for the count rising). Which one is
  said when two hit, and whether a passed one (connect at 4 to go) is said: his calls, open.
- **Session change:** `SessionUniqueID` → `Session.session_uid`, `SessionChanged` event and a
  spoken `SessionChangedFact` (he knows it speaks). The value looks like a small counter
  (`SessionNum` 2 → `SessionUniqueID` 3 in one frame). **Unverified on the PC:** does it change
  at the server switch in `20261019-175649` and at every `SessionNum` change? If not, key on
  `(SubSessionID, SessionNum)` (YAML lags ~1 s at a switch).
- **Fixtures:** `rolling_start` / `split_crossing` carry `SessionUniqueID: -1`, a placeholder
  (`1028cb9`; full recordings weren't on the laptop). **Regenerate both on the PC** with
  `trim_recording.py` (commands in `tests/recordings/README.md`).

**Review (Power of 10, on `6c09a8b`; tip didn't parse mid-edit):**

- **Fix now, his, live crash:** `player.py:33` `race_milestones[0]` on an empty list.
  `test_caught_call` fails with `IndexError` at `d7efeae` (19 failed = 18 stubs + this). The
  same crash hits live once every milestone has popped.
- **Fix now, his:** a repeated tick re-emits event facts. `handle_frame` returns the old
  session early without clearing `events`, and `do_stuff` still reads them; checked:
  green frame twice → `GREEN flag` both times. The live loop calls `do_stuff` every spin, no
  wait. His plan: return early where the tick is identified. Not measured how often live.
- **Noted:** rule 6, `PlayerConstants` is frozen but the list inside can still be popped
  (tuple would make it impossible); `deepcopy` guards the copy. Rule 9, `Player` is mutated in
  place and also returned through `FramePacket` and `StuffPacket` (same object).
- **Stubs (mine, `tests/test_player.py`, 11):** first session armed, copy ≠ constants, reset
  on session change, empty milestones / all popped no crash, fires once, two on one lap → one
  event, passed not said late, percent from time, race only, repeated tick no repeat.

### 2026-11-18 (morning, PC): `SessionUniqueID` checked (no code)

State on `player_constants` (`9260eb2`): pytest 24 passed, 1 xfail, 30 failed (29 stubs +
`test_caught_call` `IndexError`, the 11-17 empty-milestones crash). mypy strict and ruff clean.

- **`SessionUniqueID` = `SessionNum + 1`** in all 5 full recordings (1 → 2 → 3, same frame as
  `SessionNum`). It's a per-event counter that adds nothing over `SessionNum`.
- **It misses the server switch.** `20261019-175649` frame 2806: tick 83691 → 59711,
  `PlayerCarIdx` 35 → 18, `SessionNum` 0 → 0, UID 1 → 1. Session type doesn't change either
  (Practice → Practice). YAML `SubSessionID` 89493421 → 89494186 arrives 54 ticks later.
- **Ticks stall before the switch:** about 31 s with no new tick (old server's last tick ~:890,
  race server's first YAML :921.7; estimated from YAML file names, frames have no wall clock).
  Unknown whether pyirsdk stayed connected through it.
- **His call:** key on `SessionNum` for now; the known hole is a server switch between
  same-numbered sessions. Maybe detect a server exit later by ticks stopping. Raised: replay
  can't test a wall-clock stall (frames have no wall time, only moved ticks are recorded); a
  tick going backwards is visible in recordings (frame 2806 is a real test case).
- If `SessionUniqueID` is dropped, the `-1` fixtures (`rolling_start`, `split_crossing`) don't
  need regenerating.
- Seen again: `yaml_history` names are tick-only, so the two servers' files overlap in ticks
  66867–83691; sorting by tick mixes servers (my first scan did). His loader pairs by exact
  tick and gets away with it.
- He parked Soma for the morning after this.

### 2026-11-22 (Sunday, PC): warm-ups, session change on SubSessionID, first Player tests

**Merge bar (his):** `player_constants` lands on `main` as a finished feature (milestones
working), not as inert wiring. At 21:05 on `251e812` + his uncommitted `tests/test_player.py`:
pytest 29 passed, 1 xfail, 29 failed (all TODO stubs, no real failures); mypy 3 and ruff 1,
all in that uncommitted file.

- **Since 11-17, checked:** empty-milestones crash fixed (`8c261c2`). Repeated tick fixed by
  dropping the early return (`082d3c0`): every `rolling_start` frame through `do_stuff` twice →
  GREEN and BLUE once each (throwaway script, mine).
- **Warm-ups, his:** loader missing-ticks message (`6594d18`): adjacent literals had made the
  preamble the `.join` separator (one missing tick → preamble gone), list now from the local
  index; test asserts `missing: 633`. Not asserted: the preamble; `loaded.There` lacks a space.
  `--speaker` (`ddb0ac0`, inverted, then `40bfe2d`): right now (`-s False` off, default on) via
  `type=str` + a set of two spellings; `-s 0` / `no` still mean on. `BooleanOptionalAction`
  would drop the parsing.
- **Session change (his, `d53db76`):** `SessionChanged` on `SessionNum` **or** `SubSessionID`
  (`WeekendInfo.SubSessionID`), overriding 11-18's "SessionNum for now". The server switch is
  now covered, ~1 s late (YAML lags 54 ticks). Review caught AND-instead-of-OR (fired in no
  recording), `frame[SUB_SESSION_ID]` at top level (`KeyError`, every fixture), and
  `update_session` not updating `session_num`; all three fixed before the push.
- **Player (his, `251e812`):** milestones now in `Player.race_milestones` (a deepcopy per
  session), so `PlayerConstants` is never popped. `ReachedRaceDistanceMilestone` event added;
  `check_for_lap_milestones` emits it with `0.0` placeholders on every new lap when the head is
  a `Lap` milestone, nothing popped yet (WIP). 4 Player tests green, uncommitted: first session
  armed, copy ≠ constants, reset on session change, no milestones no crash.
- **Review of those tests (fix now):** import `PlayerConstants` and the milestone types from
  `soma.player_constants`, not `soma.player` (mypy `attr-defined` ×3); unused import (ruff
  F401). `test_session_copy_is_not_the_constants` can't fail: `race_milestones[1:]` rebinds
  to a new list, so it passes without the deepcopy. Mutate in place (`pop`) to test the copy.
  Noted: commented-out `pytest.fail` lines left in.
- **Mine:** fixtures `rolling_start` / `split_crossing` regenerated with the real
  `SessionUniqueID` (3; `a5491be`; data diff: only that key). `trim_recording.py` now writes
  keys sorted (a set's order changed per run). Session-change stubs, 4 (`bef3dd8`).
- **My miss:** I read local `main` (behind `origin/main`) and redid 11-18's `SessionUniqueID`
  check; same result. I also told him the switch tick went 66867 → 59711; it's 83691 → 59711
  (11-18 is right). Fetch before reading notes.
- **Stub pile:** 33 red at peak, mostly mine. Proposed parking ~21 not on this branch's path
  (best lap 7, laps left 5, caught outliers 2, race start 2, recorder 1, server-switch
  `PlayerCarIdx`, two-on-one-lap, passed-not-said-late) as one-line backlog specs. **Awaiting
  his OK**; untouched.
- Also seen: `recordings/20261018-174349` has no `yaml_history/index.json` (can't replay).
  `estimate_laps_left` does `positions[1]` (`session.py`): `KeyError` before anyone is P1;
  hits once lap milestones call it.

### 2026-11-23 evening to 11-24 06:17 CST (cloud): coding standard tooling

- The hub's [CODING.md](https://github.com/nosv1/nosv1/blob/main/CODING.md) is now the one standard, strictest
  settings (his call). On `player_constants` (fast-forwarded to `0223125`, his OK): strict Ruff + mypy settings in
  pyproject.toml (his `files` + `strict` kept), `tools/check_baseline.py`, `checks-baseline.json` (114 Ruff, 3 mypy),
  and `.github/workflows/check.yml` running both on every push (green). No source changes. Commands: CLAUDE.md, Check.
- Tests on `player_constants` (Linux, with PortAudio): 29 passed, 29 failed, 1 xfailed. All 29 failures are his
  `pytest.fail("TODO")` stubs. CI doesn't run pytest yet; **his call: add `uv run pytest` to CI once the stubs are
  written** (a check that's always red teaches you to ignore it).
- `main` fails test collection at `src/soma/car.py:53` (mutable dataclass default). `player_constants` collects
  fine, so it goes away when that branch merges to `main`.

### 2026-11-24 afternoon (local): laps left by duration type, test cleanup

- His design: laps left extrapolates from the leader's **last line crossing** (not lap_dist), pace = best lap.
  `Session.laps_left` picks by `DurationType` (from YAML `SessionLaps`: `"unlimited"` → TIMED, int → LAPS, else
  UNKNOWN): TIMED → `estimate_laps_left()`, LAPS → `SessionLapsRemainEx` (32767 in timed sessions). WIP in `f9a10f5`.
- Found: rolling_start's Lone Qualify is `SessionLaps: 2` **and** 480 sec (both limits can coexist). No recording
  has a lap-limited race. Unmeasured: finish rule (white or checkered at first crossing after 0; decides the `+ 1`),
  what `SessionLapsRemainEx` counts (leader or player, current lap or not). `SessionLapsTotal` exists, not added.
- **Red until fixed:** fixtures (laps, laps_p2, laps_p3, valid, yaml_tick_without_frame) lack `SessionLaps` in YAML
  and all lack `SessionLapsRemainEx` in frames → KeyError (41 failed, 6 errors). Full recordings aren't in the
  repo folder on his machine; **ask where they are**, else patch fixtures (his OK needed).
- Ruff on `player_constants` (`b505822`): tests/ clean, 26 fixed (not yet `--update`d: his src has 3 new, SIM102 in
  player.py, PLR0911 + SIM102 in session.py). mypy baseline 0. Stub comments now `# Recording used:` (old form
  parsed as code, ERA001); his intent lines kept as `# Expect:`. Laps-left + unknown-duration stubs added (`221c56e`).
- Local VS Code: Ruff extension + `.vscode/settings.json` (fixAll + organizeImports on save, Black formats).
- Rule 5 policy for Soma, proposed, his call: log and return a safe value, never crash mid-race; log once on
  change, not per frame. Not yet in CLAUDE.md.
- He's finding strict mode tiring; most friction today was baseline cleanup and fixture data, not new code.
### 2026-12-08: Soma rewritten in C#, Claude builds, he designs

New arrangement (his, 12-08): Claude develops on `claude/soma-build`, he designs. C# / .NET 10
(he reads C#; SimHub and IRSDKSharper are .NET). One evening: every Python behaviour ported with
tests, then the spotter (DRE replaced), Kokoro voice, settings app, and a run of features from two
live races (Tsukuba, Spa) and an oval. How it all works and why: [wiki](wiki/README.md); open
items: [backlog](backlog.md). 120 tests, 10 recordings with golden transcripts, CI green.

Found from his reports, each pinned by a test from the recording: positions lagged passes (now
the order on track), no debris / meatball calls, no spotter to turn 1 (iRacing's start window),
a multi-event recording mixing two tracks, an older build wiping his settings. Last commit
f9753c4 + docs d68c523. `main` is still the Python version: merging the branch is his call.

### 2026-12-09: QoL, race-day calls, three races (Claude builds, he designs)

Morning session, ~5% of his weekly budget by 08:20 (70% → 75%), then "use as many as we need".
Built and pinned by tests and golden transcripts (212 tests; 14 recordings, 11 transcripts):

- Milestones say only the most current (the late "10 laps to go"); set on the page (laps, percent).
- Flags as one phrase ("Yellow"); yellow names the car that caused it and says when it clears.
- Session timing: gridding started / countdown 1 min .. 1 / ended; minutes left in practice, quali.
- Lap calls by priority, one per spot; caught / slowest ahead / gap ahead are one "Car ahead" slot.
- Incidents: settled count, then a feel far from a line ("1 every 45 minutes from here"), specifics
  within 4 ("3 to the penalty"). Other cars' counts are hidden live (-1), shown after the flag.
- After a pass: gap to the car or group ahead once 0.5 s clear (both numbers settings).
- Tyres vs track (wetness 3+ on slicks, 2- on wets), pit repairs countdown, lapping-car countdown,
  qualifying result (position, off P1, off the iRating line; drops after).
- Gaps from `CarIdxEstTime` (matches the relative), measured when said; lap-1 field and passes.
- Page: tap a call for its fields, What Soma said tab, Look for new tracks, build chip.
- Hub: `UI.md` (WCAG 2.2 AA + Nielsen + voice), read only for UI work.

**Lesson (mine):** his 09:20 race ran on the 12-08 22:47 release build; I knew it was stale and said
so mid-race. Publish (`dotnet publish src/Soma.App -c Release -o publish/working`, Soma closed)
after every batch; the build chip now shows it. Also: a headless screenshot of the live page sent
the close beacon and ended his dev Soma (debt in backlog). Editing the repo while `dotnet watch`
runs restarts Soma: use a worktree during his races.

Later (10:20–10:50): incidents by kind ("Off track, you're at 2x"); Race start column (SoF and
iRating line at the grid, races only); "Radio call 1 / 2" on the first lap of practice / qualifying;
catching vs managing (car-ahead calls quiet after 3 laps without a catch) and the fastest car behind
(Spot 2, quiet after 3 laps with nobody gaining); after a pass, "plus N iRating available" (the
estimate for the place ahead, in total); wiki page [How the code works](wiki/how-the-code-works.md);
`DoStuff` / `StuffPacket` renamed `OnFrame` / `FrameResult`. 226 tests, release build 12-09 10:50.
Budget: 70% → 80% over ~5 h, 81% at sign-off (10:52).
After sign-off (10:55–11:05): fastest-behind range a setting; his rule "every hard-coded number a
setting" (the rest listed in the backlog); Kokoro speed for spotter and engineer (Voices & sound);
"When it's said" examples now come from each call's own wording, and tests fail if a call has no row
or a panel field isn't a setting (his "make sure the UI never falls behind"). Release build 11:03.

His race reports, checked on the recordings with today's build: most were the stale build; real
and fixed: stale gap at spot 1 (10.1 vs 9.7), lap-1 passes, lap-1 "Blue flag", no tyre call at
wetness 3, a false whole lap in side-by-side gaps.

### 2026-12-09 (afternoon to 23:02): pit and fuel calls, Pocono (Claude builds, he designs)

Written up 12-10 from the commits (the evening went unrecorded here). Branch `claude/fuel-calls`, 19 commits:
pit box countdown ("Box in 5..1"); pit service on entering pit road; fuel to the end (L/min over his last 5
clean green laps, at the line when it flips and when a caution comes out); pace car distance when it rolls;
no pace calls under caution; catch projection in laps ("They'll catch you in 5 laps"); green laps only for
comparisons; a lap call cut off by the spotter moves to the next spot; leave or lose a lap (countdown in the
stall while repairing, checked on his two long Pocono stops); the caution pit call (fuel and tyres in one line).

#### The 12-09 evening as written that night (found 12-13 on `claude/soma-build`, never merged)

Branch `claude/fuel-calls` (off `claude/soma-build`, **not merged**: his call after racing on it),
release build 12-09 23:02 published from it. 298 tests; Pocono (12-09 19:56) added as a transcript.

- **Afternoon on `claude/soma-build`**: pit box countdown (5,3,2,1 from `DriverPitTrkPct` + pit limit;
  "1" lands where he brakes), pit service at pit entry (`PitSvFlags`), radio calls on the out lap (his
  car built before iRacing gives a position), session switch must hold 1 s (live-only burst of 4),
  after-pass timer (5 s after the last pass), catch rule (a gain is said only if it closes before the
  flag) + projection, slowest ahead within 1 % of his lap, milestones always at the line, "Halfway
  home", lap/time column on What Soma said, Daytona map fix (no tracing from two-track recordings).
- **Pocono race** (hour, 50 % fuel cap = 35.4 L, 3 tyre sets, ~half the laps under caution). Found:
  caution = irsdk 0x8000 then 0x4000, never the yellow bits (an early scan regex was wrong for the C#
  recorder's `"key":value`, so "never seen" was false); caught calls 5-6 s to render and 42 repeats
  after spotter cut-offs; 41 lapping calls at restarts; 60 s gains from pit laps; pit strategy not
  audible over the spotter.
- **Built after it**: green laps only compared (pit road or caution = not green, both cars); nothing
  about a car within 1 s; lapping countdown only for cars first seen beyond 8 s (41 -> 2); a cut-off
  lap call moves to the next spot (dropped if none); projections "in N laps"; fuel to the end in
  L/min (his: math in L/min); caution moments on the grid ("Caution: first line", "after the pits",
  checked on Pocono's timeline); leave-or-lose-a-lap countdown in the stall (pit exit learned from
  cars leaving pit road; Bugatti check within 0.7 s); **pit call under caution** (fuel to the flag +
  tyre sets shared over projected green laps; Pocono replay matches his fuel stops, tyres at 28/57,
  "11 litres finishes it, 4 tyres" at lap 68 where he took 13 L); "Tyre sets to use" (he considered 2).
- **His decisions**: L/min for fuel; same class only for other-car models; always 4 tyres; everyone
  starts full; caution calls at the first line (strategy) and after the pits (who stayed out).
- **Lesson (mine)**: check a scan's pattern against the raw format before calling something "never
  seen"; it nearly sent the caution trigger out as unverified when the data had it all along.

**Late, decided, not built** (first thing next session):
- **Overtime reserve**, only when cautions are likely (his): caution rate = cautions per green lap
  so far (Pocono ~1 per 3); each green-white-checkered attempt ~3 caution laps + 2 green (measure
  the caution length from Pocono's late cautions); weight each attempt by its chance; reserve when
  the overtime chance passes a threshold (setting, ~50 %). Up to 3 attempts at Pocono; ask if it
  varies by series. His 19 L at caution 11 was this call ("no positions lost, predicted overtimes").
- **One countdown in the stall**: once "Leave or lose a lap" runs, it replaces the repair countdown
  (Pocono caution 10 interleaved them).
- "Fill it, another stop to come" every caution is long: shorten with the lap-call work.
- Free stop: stay-out calls could add "a top-up is free"; he judges the positions.

**Next**: merge `claude/fuel-calls` after a race on it; shorter lap calls (caught call ~6 s to
render); voice latency (cache fixed phrases / GPU); his practice calibration stops (fuel-only at 3
amounts, tyres alone, tyres + full fuel: concurrency per series), then the other-car fuel model and
"who stayed out" at "Caution: after the pits"; engineer vs spotter volume.

### 2026-12-10: strategy math, race database, main is C# (Claude builds, he designs)

From his drive (voice), then home:

- **His race goals, in order:** finish (his DNFs are crashing out or the incident DQ, not fuel), beat the
  iRating line, then race time. The drive-through line only costs time; the DQ line costs the finish. Pinned in
  [wiki/strategy-math.md](wiki/strategy-math.md), which lists every formula; each **?** is a choice of mine he
  hasn't signed off (fuel margin, one-lap gains, "iRating available" as total vs difference, timed laps left).
- **Backlog from him:** pre-race readiness (what's missing for this track), priority reminder ("catching P10
  for the line, 2 from the DQ"), pit margin (F1's safety car margin), track and car memory, the app split into
  Prep / Live / Calls (my call, mock before building).
- **Merged to main (his call):** `claude/fuel-calls` (with all of soma-build) onto main, which was the Python
  version. Main's four 11-16..11-24 notes entries kept beside the branch's. CLAUDE.md rewritten for the C#
  arrangement and checks.
- **Race database** (branch `claude/race-db`, not merged): `history/races.db`, read from every recording
  (21; one started with empty tick-0 frames, now skipped). Every car's laps and stops, his stop details, incidents,
  flags, conditions, results, iRating. [wiki/race-database.md](wiki/race-database.md) has the tables, the numbers
  for him to check (Pocono drive-through ~28 s, loss ~37 s; fuel per lap by track), and example queries. A test
  caught a real bug: reading a recording again hit the recordings table's unique key. 296 tests.
- **Lesson (mine):** the version-2 rebuild said "read 1" and I moved on; it was the re-import failing quietly
  (logged, skipped). A count lower than expected is a failure until explained.

### 2026-12-10 (evening, 16:20 to 17:25): call windows, the went-off call, merged (Claude builds, he designs)

- **Fuel:** draft on ovals checked in races.db (Daytona flat out: same L/lap in the draft; Pocono: 0.85 s faster
  and 0.1 L less). His call: L/lap for lap races, L/min for timed. Backlog, not built.
- **Proximity column (his):** share of the lap within the **attacking range, 0.5 s**, of a car ahead / behind.
  Backlog, not built.
- **Call windows (built):** calm = off the brake, and turning under 2 °/s, or flat out under **14 °/s** (his rule A,
  from the Spa yaw map: Eau Rouge, the tight bend, Blanchimont closed; sector 3 sweepers open). Steering angle
  failed (Daytona's straights broke into 15 pieces). races.db `track_bins` (builder version 3), drawn on the
  settings map with a slider. A call must finish inside its window.
- **Queue + went-off call (built):** `WindowQueue` (Call window moment; racing rule: nothing while a car is within
  0.5 s or alongside; stale after 20 % of his lap) and `OffWatch`. Worked through on the recordings with him:
  said once back up to speed, named by its place when said; passed a wreck = "Up to P13" merged over 5 s, no
  overtake; a tow = "P9 towed". Golden diff (Daytona lap-1 wreck) approved. Offline test drives tagged in races.db.
- **Merged `claude/race-db` to main (his call, 17:25).** 311 tests. He raced an oval at 17:30 on the dev build.
- **Not yet checked live:** the queue on a real track's windows; the fit uses 0.36 s a word, not the WAV length.

### 2026-12-10 (17:25 to 20:01): two oval races, fixes from them (Claude builds, he designs)

- **Raced:** Lanier at 17:30 (release build), another oval after. His flags, each fixed (test from the recording
  first where there was one): "Gap to P1" under the parade laps (`lanier_rolling_start`: no pass or went-off call
  before the racing state); "within 1.5 seconds" too wide on ovals (Close enough to see / Within get oval values,
  0.7 s, by iRacing's track category); Lanier's windows (1.3 and 1.5 s) too short for any call (a call longer
  than every window goes at the start of the longest; a call only goes stale after a window has opened; a
  whole-lap window always has a lap left).
- **His calls on wording and math:** race start broadest first (session changed, gridding, SoF, iRating line);
  after a pass: no gap within sight (3 s, a setting), his pace against theirs instead of their last lap, still
  silent in a pack (0.3 s), the iRating stays, and every place gained on track says it (wreck passed, tow);
  catch math on a typical lap (middle 3 of last 5 green laps, both settings): ahead "Faster than P5 by 0.4" is
  his last lap vs their typical, projection typical vs typical; behind typical vs typical throughout.
- **Race briefing mock** (https://claude.ai/artifact/GwK7gvjxsiFY5yZs2jmdB1): his calls in the backlog (open by
  hand, or on joining; race details read or typed; fuel needed and stops; Known after 5 clean laps).
- **Merged to main and published (20:01):** 321 tests. Lanier isn't in races.db until Soma restarts (the
  recording was live): learn the track live is next in the backlog.

### 2026-12-10 (20:01 to 21:35): more oval races, his calls (Claude builds, he designs)

- **Calls, his design:** catch calls once per car until one of you pulls away ("You're pulling away from P10");
  behind: "P10 is faster than you by 0.7 seconds a lap / They'll catch you in 4 laps"; ahead: "You'll catch them in
  3 laps" (no "within" number); "At this pace, the leader will lap you in N laps" (leader only, within 10 laps; others
  get the 5/3/1 countdown); timed-race laps left from the leader's typical lap minus laps down; spot intro: Radio
  call 2 only; race-start iRating calls wait until he's on the grid; gridding countdown in the car too.
- **His flag, a silent race (Charlotte):** the pace car parked at pit exit after the green ("approaching pits", off
  pit road) read as rolling, so the whole race was a caution: no lap, pass or fuel calls. Rolling now needs the
  racing surface. Test from the recording first (`pace_car_parked`).
- **Built:** "When it's said" by topic (one card per call, only its moments, its numbers), search for the whole app;
  call windows learned live (this run's clean laps added to races.db's; the scan button reads recordings in).
- **Lesson (mine):** his dev build runs from his repo; while he raced I worked in a worktree
  (`C:/Users/chris/iracing-soma-work`, recordings joined to his read-only), but merged from a side folder, so his
  repo stayed on an old branch and the dev build showed 21:09. Move his repo to main after each merge.
- **Merged to main, published 21:33:** 325 tests.

### 2026-12-11 (16:43 to 18:52): strategy math signed off, qualifying calls, race briefing tab (Claude builds, he designs)

- **Strategy math, his answers:** fuel reserve 1.1 laps (setting); laps left = the leader's, less laps down; caution
  assumes green to the end; the fuel call's fix parked; incident rate on his typical lap; "+N iRating" stays the
  total; slowest-ahead % hint shows seconds on a 90 s lap; on stopping, "To not get lapped, spare X of Y seconds of
  optional repair". Merged to main.
- **Qualifying (his flag at Langley, second lap silent):** iRacing's checkered came mid-lap 2. Now every timed lap is
  said at the line on Soma's clock ("Still P6, now 0.4 off P1"), drops settled 5 s (setting), cool-down laps
  ignored (fixed Winton and Tsukuba results), wrap-up at cool-down, ties "on pace with P7". Merged to main.
- **Measured from his recordings:** Soma's lap clock within 0.003 s of iRacing's (35 laps); laps before green by
  track (short ovals 1.7–2.8, big ovals 0.8–0.9, road 0–0.3); his gap to the winner 1.2 % (19 races); the "+1"
  finish rule holds (6 of 6 timed races); two Pocono box misses (backed up 2.9 and 5.4 m). Launch 2.1 s merged.
- **Race briefing tab (branch `claude/briefing`, not merged):** in the settings window (his call: in the app). Track
  and car picker, race and qualifying length (switches), dry / wet (wetness 3+), cards, race plan (laps, the extra
  lap test, laps before green, fuel to take, qualifying fuel, stops off the clock), Known / Thin / Missing with a key
  and tooltips, in practice today. His rules: fuel burn = median of every green lap there; fuel ignores pit loss;
  **no other car's data** (fill rate, box in, launch and leaders all per car). races.db builder version 4 records
  box in and launch per stop: every recording is read again on the next start.
- **Backlog:** voice speed sliders (his flag), fixed setups (Langley locks fuel), his old ACC strategy sheet
  (endurance stints, qualifying pit exit), the VIR 4 h team event 12-18/19.
- **Lesson (mine):** I guessed numbers in two tests instead of working them (0.3 vs 0.4, 71 vs 70 laps); and "Thin"
  used for an answer, not data quality. Work every expected number by hand.

### 2026-12-11 (19:41 to 23:27): strategy brief, briefing evidence, live practice, Charlotte trucks (Claude builds, he designs)

- **Race strategy brief** ([brief.md](brief.md), on main): the TUM race-simulation papers (F1, lap time = base +
  tyre + fuel + ..., Monte Carlo over cautions), their simulator code (tyre shapes, fuel 0.027 s/kg at Monza, pit loss
  halves under safety car; a cubic-tyre bug in their code), the Nordschleife paper (few numbers). The 2018 paper and
  dissertation are behind TUM's network: skipped (his). His: endurance = max fuel and tyres, splash and dash last;
  tyre wear in iRacing is unknown (car, conditions); cautions only in league ovals so far.
- **Fuel and tyre test** (backlog, his idea; my draft, his OK on the order and on VIR in the 4 h car): stint A fresh
  tyres full tank, a tyres-only stop, stint B fresh tyres on what's left. His lap-to-lap spread from races.db: about
  0.5 % of a lap (0.11 s Langley, 0.45 s Bugatti, 0.56 s Lime Rock); at VIR about 0.5 s, so 20 laps see wear only
  past ~0.04 s a lap; I suggested 25 + 5 (about 50 min), his call. Tread is only in the pit stall: stop in the box after
  the last lap. iRacing gives fuel density per car (`DriverCarFuelKgPerLtr`, 0.750).
- **Release build published 20:57** from main (strategy + qualifying), Launch set to 2.1 in settings.json.
- **Briefing (branch `claude/briefing`, all merged into it, not into main):** every row's data (rule, every race /
  lap / stop with date and lap, the worked sum; his flag: Tsukuba's "0.1 laps before green" = (27.50 − 26.79 − 0.646)
  ÷ 0.646 = 0.09); a typeable picker; Laps / Minutes and Dry / Wet as two-way buttons; Pit lane's stop uses this
  car's box times (a fixed 3.9 s from other cars before, his rule); follows the loaded session (track, car, tank,
  lengths from the session; a first visit listed); **live practice**: the recording being written is read every 30 s
  in practice, and a line turning Known is said ("Fuel and lap pace known. Next: a lap through pit lane at the limit,
  no stop."; new call "Practice: what's known", my wording); recordings marked finished and read at once (his race
  was skipped: Soma restarted 10 s after its last frame, inside the 2 min guard); a race read at cool-down; the tab
  redraws when races.db changes. 370 tests.
- **He raced the Charlotte truck series** (Silverado): P15 of 26, 38 laps; a second race ended meatballed.
- **Lesson (mine):** a new call needs its topic group on the page (the test caught it); and a timer that parses a
  whole recording must not run in a race (caught before merging, practice only).

### 2026-12-12 (16:38 to 20:55): race-day calls, ghost cars, best laps, fuel from races.db (Claude builds, he designs)

- **Main is the working branch today (his call):** `claude/briefing` merged first; every later branch fast-forwarded in.
  Release build published 20:54 from `887430b`. Races tonight: Charlotte trucks (P2, then P12 after a hit on the 2-to-go
  restart), Michigan.
- **New calls:** lapped car ahead, once at 3 s ("Blue flag car ahead"; a clump is one call, and only the cars he's
  racing *behind* a blue flag car are named, his rule: "Blue flag ahead of P3 to P5"); grid alarm (beeps every second
  from 10 s, out of the car; a lap race has no gridding clock, so 120 s is assumed, his call, a setting); hot lap behind
  on his out lap (practice, qualifying; 5 / 3 / 1); best laps in races and practice ("Fastest lap, P3, 29.98",
  "Personal best", green laps from lap 2, said once the chunk of cars crossing the line is across (his rule), in a call
  window, at the next line if it waited too long); briefing tab "Practice read in N s".
- **Fixes:** fuel and caution strategy start from his races.db burn for the track and car until 2 clean green laps
  (Charlotte: no call for two early cautions); ghost cars (a car missing from a frame keeps its last state on track:
  cars from an earlier race or server read as lappers, "P37 lapping you" every other lap at Michigan) skipped by the new
  calls and the blue-flag countdown; a lap after iRacing takes a lap back isn't green (a 45.25 "fastest lap"); the
  spots page follows the session's track; replay skips empty tick-0 frames before the session info (Michigan).
- **His designs, written up:** box or stay out under caution priced in places ([strategy-math](wiki/strategy-math.md):
  stay out costs the places fresh tyres take, box costs the cars ahead that stay out; the call as cars ahead reach pit
  entry, "Leader's boxing, 5 of the 6 ahead are in"); Charlotte as the worked example (+2.1 s a lap after 24 green laps).
- **Parked (his):** a spotter / engineer / strategist split, and a strategist voice ("James here") only for strategy up
  for discussion; which side a wreck is on (dropped: iRacing gives no sideways position; "low" is knowable from the
  surface); the practice programme (a planned race the briefing works toward); offline sessions (ignore).
- **Lessons (mine):** check a recording before guessing (three wrong guesses on P37 before the replay showed it); a
  `git checkout` of whole files threw away my own uncommitted work on them; a filter relative to a mark (5 % too fast)
  stalled when the mark was wrong.

### 2026-12-13 (afternoon, 13:00 to 13:33): BWRL prep, multiclass (Claude builds, he designs)

From a project thread, run on his PC. For the BWRL Watkins Glen race, Tuesday 12-15 (GTP and GT3; he drives the Merc
GT3; [league-brief.md](league-brief.md)).

- **Recording checked:** the Stream Deck "Soma" key runs `publish/working/Soma.exe` with no arguments, so it records;
  "Soma Dev" restarts on code changes and splits a recording, so not for the race. The raw rate is about 7 MB a minute (the
  12-13 43 min run was 297 MB, 24 MB archived). C: has 809 GB free, and the OneDrive archive works. The desktop "soma.bat"
  shortcut is the old ACC Python version.
- **His calls:** **always position in class.** Other classes are "a blue flag vibe", awareness only: never a place, gap
  or catch rate. Said by class: "A GTP is lapping you, 5 seconds back", "Next car is a GTP" (closing on one ahead, the
  3 s blue-flag mark, my pick), "Yellow. A GTP caused it". **Laps left uses the overall leader.** Class names come from
  `CarClassShortName` without a trailing "Class".
- **Built and merged to main (his "merge it"):** `c8ba6eb` (places ranked within each class; the positions map holds his
  class; went off, fastest behind, the leader lapping him, best laps, qualifying standing and blue-flag racing are all
  in-class) and `28e9fd3` (the other-class lines, the overall leader for laps left). A one-class session is unchanged: no
  golden moved. 448 tests passed. Release build published 13:33.
- **Still mine to check:** "the leader will lap you" means his class leader. No multiclass recording exists yet; his
  test race is the first, though an official multiclass race starts every class on one green.
- **Split start (his design, 13:36; his OK 13:43, merged on his "merge those"):** not in the fastest class (shortest
  `CarClassEstLapTime`), his class starts after iRacing's green once its leader runs 15 kph over `TrackPaceSpeed` for
  0.5 s (both settings, Flags card, my picks), or crosses the S/F line, whichever comes first; Soma starts anyway after
  120 s. "Green" is said then, and the start window, passes, went off, blue flag car ahead and rejoin wait for it; the same
  after every caution. Measured on the 12-08 Spa GT3 start: the leader ran up to 29 kph over pace speed on the pace laps,
  so it only counts after the green. To test in a multiclass race. The text below was written before it was built.
- **Open, his to design:** the GT3 start. iRacing's green is for the whole field, and the GT3s go when their class pole
  goes (after the pit-entry barrels, by the S/F line). Soma's start calls key on the green, so they come early, and again
  at every safety car restart. Also open: whether the End of Line penalty at the lap-2 class split shows as a black flag
  (Soma would say "Black flag"), and whether the league's safety car is an iRacing caution. Only the Glen recording settles
  these.

### 2026-12-13 (13:56 to 14:13): qualifying counted an invalid lap (Claude builds, he designs)

From a project thread, run on his PC, in worktree `C:\Users\chris\soma-quali`.

- **His flag (12-11):** Charlotte trucks qualifying (`20261211-230419`, 23:03): four wheels off at turn 4 on lap 2, an
  incident, iRacing threw the lap out (he was P4 on 30.566), Soma said "Up to P1, 0.0 clear of P2". Now a lap with an
  incident isn't a time: "Invalid lap, still P4" ("down to P5" when he dropped meanwhile; "Invalid lap" with no time yet).
  Test `quali_off_track`, red first with his exact line.
- **Second bug, found by the golden diff:** the end of the out lap (iRacing's lap count -1 to 0) wasn't a lap start for
  incidents, so an off on the out lap spoiled the first timed lap (10-20 twice, laps iRacing kept). New `CarEvent.FirstLapStarted`;
  test `quali_out_lap_off`, red then green.
- **Goldens:** 8 recordings changed; every changed line checked against iRacing's own last lap time (-1 = thrown out),
  all match. Five old sessions had the same bogus call ("P6, 11.5 off P1" on 12-08). 461 tests pass.
- **Branch `claude/project-thread-v54ibx` (150b1b4), not pushed, not merged, not published** (his to OK). The 12-08
  19:47 session lost its "Qualified P9" wrap-up (no valid lap): backlogged with the wording.
- **Not checked:** an incident that lands after the line (an off in the last tenth) is missed; practice best laps
  ("Personal best") don't look at incidents either.

### 2026-12-13 (18:46 to 20:30): his endurance sheet in Soma, box ahead of the leader, strategies (Claude builds, he designs)

From mobile. His ask: his old endurance strategy sheet's inputs ready in Soma, as the race planning platform; for the
BWRL Glen race 12-15 (Merc GT3, 90 min). The sheet's Apps Script is `scratch.gs` in the repo root (untracked).

- **Box ahead of the leader** (his sheet's "biggest gap to P1 to pit and come out before the leader", for blue flags):
  limit = class leader's lap − stop − 3 s. Live, decided 30 m past pit entry (learned from cars driving in, like pit
  exit), on track with his pit-road flag off: "Box within N laps to stay ahead of the leader" every lap from 3 out,
  said at once; none left, "Too late… stay out till they're by"; then at the pit entry before the lap the leader
  catches him, "The leader will catch you this lap. Box this lap". A box-this-lap says the service ("4 tyres, add 52
  litres", fuel at pit entry after this lap's burn) and arms "Box, box" in the call window before pit entry.
- **His rules:** tyres when the fill is over half the car's tank as built (Merc 106 L, not the 84.8 BoP), road only;
  ovals fuel only for now; tyres after the fuel (sequential). Strategies from his sheet: full tanks + splash,
  aggressive (equal stints, least fuel), plus one stop fewer (target burn and break-even lap). "Strategy confirmed" in
  the briefing (track + car, 24 h) lets the box call set the pit fuel and tyres (SDK pit command, as DRE; live only).
- **Briefing:** box-ahead row, one stop fewer row, strategy choice + Stints row, strategy charts (stint bars, race
  trace; mock https://claude.ai/artifact/DeV2XQ4FU8k1cgmmBsqJNb). Drive-throughs leave out repair stops (the Glen read
  35 s, now 29). The usual gap to the winner splits road and ovals (his flag).
- **The Glen numbers** (12-13 test drive): 1:42.6, 3.39 L a lap, tank 84.8, lane 29 s, fill 1.3 s + L ÷ 2.6, tyres
  21 s. 90 min = 54 laps, 188 L, two stops. Full tanks: trail P1 by under 12 s; aggressive +30 s (two tyre changes, 22 L
  more filled); one stop fewer: 3.07 L, 1.78 L/min at 1:43.3 (a 10 % cut from 1.99), ties full tanks.
- **Signed off** (his): the gap limit, the stop's cost, tyres after the fuel, one stop fewer, aggressive; strategy-math
  §8 and §9. Wording his OK.
- **Merged and published 20:38** (his OK). 526 tests pass, no golden moved. Road-course cautions: the oval caution
  strategy call is off there (his rule), what to say is his to design. Not tested: the pit command in the sim, a race with
  the box call (no recording has a green stop with the leader closing).

### 2026-12-14 (08:21 to 09:31): the settings panel (Claude builds, he designs)

From his phone. His idea: "if I can't see it, it doesn't exist", so every setting on one screen, coloured to move the eye.

- **Mock first** (https://claude.ai/artifact/GpiR1mgSnAyARMofY8zN7F), then built on his "switch to this style for the actual app".
  Voices & sound, Spotter timing and When it's said became one **Panel** tab, 13 topic groups in five pinned columns (a
  narrow window wraps whole columns). Dark cockpit: defaults grey, his changes blue (12 today), amber needs him (strategy
  not confirmed for the session's track and car, with Confirm). Tap a value: a slider pop-up with the hint and default
  (his: "a slider pop-up, maybe"); tap where a call is said: its places, only the ones it has (most calls have one).
- `/api/state` sends the defaults. New test: every setting is on the panel. Checked by screenshots of the real app on his
  settings, wide and phone width. Dropped: the spotter overlap timeline picture (offered back, in the pop-up).
- **His worry, density:** more settings will outgrow one screen. My order when it does: hide default numbers behind their
  call ("+3"), then filter by road/oval and race/practice, then let it scroll. Not built; trigger not yet in the backlog.
- **Branch `claude/settings-panel` (74f9e0d), pushed, not merged, not published:** he merges when home. One full test run
  had 1 failure I didn't capture (output trimmed); two re-runs passed 527/527. Likely the known flaky archive test, unproven.

### 2026-12-14 (16:24 to 19:26): his sheet in the briefing, the race plan, a pit test (Claude builds, he designs)

At home, PC. Merged twice (his OK) and published 19:24: main 946d4bc is the release.

- **Panel:** every value reads as a phrase ("group cars within 1 s of each other"), hint on hover; accent blue, red only
  for errors. Group gap is a chain (each car within 1 s of the next), not a size.
- **Briefing on one screen** (his: "lotta scrolling"; input beside its answer): qualifying, race, strategies + trace,
  practice + what's known. Race this on each strategy row (pick + confirm). Strategies renamed: Full tanks, Even
  stints, Full then even (new, his: one stint full, the rest even), Save a stop.
- **His sheet** (`Strats` tab, read via xlsx export with formulas): qualifying laps = floor((Minutes − Ends at) ÷ lap)
  + 1 (league: a lap started finishes) or no +1 (official); Run up/down; fuel = laps run × burn, no reserve. Leave the
  box by = window end + laps before the flag + pit DT + 10 s buffer, and a live countdown (60, 30, 10, Go now).
  Multiclass: Fastest class lap sets a timed race's end; he runs the laps he can by then (GTP 1:33.0 at the Glen 90 min:
  leader 59, him 54). A Tank box. Save race plan: inputs, strategy confirmed, leave-by, per track and car.
- **Tyres, his rule:** a set lasts 1.5 tanks as built (the Merc 159 L), changed at the last stop before it runs out;
  live age = fuel burnt since a new set. Tank as built off-session = the car's biggest tank in races.db.
- **Human-in-the-loop tests** (his: "might be a repeating thing"): docs/wiki/human-tests.md, in CLAUDE.md.
- **AI runs at the Glen:** qualifying countdown passed. Pit stop failed twice, both fixed: no box call (box-ahead only
  speaks when the leader is about to lap him; now "Box this lap" for fuel, under 2 laps just past pit entry); service
  not set (one confirmation slot, overwritten by the Nordschleife; now per saved plan); no "Box, box" (he pitted
  first, pit entry unlearned; now races.db's). A false "Wait" at 155 kph (stale 60 Hz frames; pace over 0.2 s, fixture
  `glen_stale_estimate`). New: the plan on the grid, the fuel state leaving the box.
- **My misses tonight:** wrote the pit test expecting "Box this lap" without checking its trigger; a new call came up
  Off (missing default; now a test); a build error hidden by a piped test run (now gated on the build).

### 2026-12-15 (08:10 to 08:27): motion on the page (Claude builds, he designs)

His idea from bed: pages and the strategy charts popping into existence were harsh on the eyes. Built CSS entrances
(`claude/ui-motion`, merged with his OK, 4e91c4c, published 08:26): a page eases in on its tab, its groups column by
column; shown boxes and popups fade in; strategy bars grow and the race trace draws in when the charts appear. Only
on appearing (an "enter" class, off after 1.2 s), so a redraw after an edit doesn't move; off under reduce-motion.
Checked: build, 563 tests, headless end-state screenshots (preview server, not 5317). **Unseen in motion by him.**
Known: hovering the trace within its first second restarts the draw.

### 2026-12-18 (day into night): the mission, incidents, fuel by distance (Claude builds, he designs)

- **Mission reset** (his: features built "for the sake of presenting information"): [wiki/mission.md](wiki/mission.md). Proof
  calls (Soma has the picture, he stops checking) vs action calls; the test "what decision does this change, who makes
  it, and when?"; the hats. His labels: Soma makes the facts, the **strategist** (own voice) filters them by the race
  goals and hands calls to the **engineer** (own voice); the **spotter** works as now. Strategist goals in order: finish
  (incidents, fuel), beat the expected position (iRating rank), beat the iRating line if it's ahead of that, don't lose
  places, gain only where realistic. Hats per call: his sheet https://claude.ai/artifact/VPqF9AuKyWiMfFifJ5Y56H (not yet
  written into the mission page).
- **Incidents** (`claude/incident-rate`, then `claude/incident-count`): every incident said with the count again; in
  races, over his rate adds "You're over your incident rate, N clean laps to get it back". Official: corners per
  incident from his SR chart (`SafetyRating.cs`); hosted: the first penalty spread over the race. Heard live at VIR (he
  won from P4): "1 clean lap", right (A 2.34, 18 turns, CPI 43.5).
- **Monza 40 min** (`20261218-201254`, P8): "P8 ahead" after his stop while the relative said P13 was right; iRacing's
  position lags a lap when cars cross the line in the pit lane and he passes them leaving it.
- **Fuel** (`claude/fuel-short`, on top of incident-count; his rules after Monza): short means short (the 1.1-lap
  reserve only goes into a stop's fill); fuel and laps left both from the start of the lap (Monza's box call 98%
  through a lap asked 40 L, now 36); lap races use his laps, not the leader's count; within half a lap is "cutting it
  close" in litres; timed races say the leader's extra lap when it's on a border (0.5 s a lap, my default) and would
  leave him short; **box for fuel by distance**: short of the finish and the fuel won't reach his pit box the time
  after next, road to 0.0, ovals 1.1 laps more (my default for his "> 1 lap"); every box call sets the service.
- **Backlog from today:** defending (how soon they catch him decides how hard), positions in a pit cycle, the
  briefing not refreshing (cause found: races.db only takes ended recordings, and the startup burn lookup ran 10 s
  before the import; he restarted Soma to get the numbers in), readable recordings, facts view, overtake threat before
  a long straight, desired incident rate on the grid, the strategist's field trend and out of reach.

### 2026-12-19 (16:30 to 18:10): pages that follow races.db, reads on triggers, one dropdown (Claude builds, he designs)

His ask: "make the race briefing, and debriefing a smoother experience, track spots as well, this stuff needs to feel
like it's updating live". Merged to main (8655de2, his OK) and published 18:03. **He confirmed the pages update live.**

- **Cause:** every page reads races.db, which took a recording only when it ended; the practice read (every 30 s, whole
  recording) skipped qualifying, races and test drives (iRacing's "Offline Testing" is session type Unknown).
- **Reads on triggers only (his rule, after lag in the car):** never a timer. Once when he settles after 10 s+ of
  driving: stopped in his pit stall, or out of the car (`ReadMoment`); never at a race stop before the flag (my call);
  plus the header's **Refresh** (any session). A read traces the track map first, then writes races.db.
- **Pages:** the page's 2 s poll sends the status to every tab; each redraws in place when races.db's change count
  moves. The Debrief follows the live session and lists it from the moment he joins ("no laps yet"); the Track tab
  lists races.db's tracks at once. The fuel and stop priors are looked up again after every read (the Monza bug).
- **One dropdown everywhere (his):** `picker.js`: an arrow that always opens the whole list, type to filter, first
  click selects the text. Briefing, Debrief, Track. The voice picker in the popup stays a select (his "fine").
- **His rule, saved:** a design change to one control goes to every similar control in the same change.
- **Measured:** a Refresh of a 7 min test drive came back in well under a second; reads cost about 1 s per minute of
  recording at worst (Monza 12-18 startup import). Not timed in a race.
- **Lesson (mine):** I ran a 2 min build and test while he drove and stopped it; CPU work waits until he's out of the car.

### 2026-12-19 (22:30 to 23:20): calls by hat, the goals' order, practice fuel (Claude designs nothing, he does)

- **Calls by hat** written from his sheet into [wiki/mission.md](wiki/mission.md#calls-by-hat-his-sheet-12-18) (60cac00):
  a table per hat. **His rule:** a new call goes on the sheet first, then mission.md. Good enough as it stands.
- **Race goals, his order (newest wins):** finish, beat the expected position, beat the iRating line, then time.
  mission.md and strategy-math.md's 12-10 list both now say so.
- **Backlog, practice fuel as a suite** (his): once past pit entry, "box this lap or you run out next lap"; Box, box
  corners before entry; the service a full tank with **the tyres left as he set them**. `PitCommands.Set` clears the
  tyres when a plan has none, so this needs a third choice. Check the gates fire in practice first.
- **Turn numbers:** his two reasons are proof (then places on track instead of ahead or behind) and teaching. The
  call itself was built the same night by another session; the backlog item now says so.

### 2026-12-23 (08:00 to 09:45): Ricard debrief A1/A2, tread after the flag, pit rules, the backlog's bugs (Claude builds, he designs)

Off day, double tokens. Done: the Ricard debrief's clear fixes, pit rules before Motegi, then (his) the backlog's bugs first.

- **Merged to `main` and published 08:57** (his "we can merge"), `claude/typical-board` (7cf49a6): Ricard **A1** (the leader's
  checkered: iRacing's state goes to Checkered and `SessionTimeRemain` jumps to 174.6 s of its own clock; now
  `Session.LeaderFinished`: his lap is the last, no fuel / window / box calls), **A2** (an incident line renders during its 2 s
  settle, `VoiceBank.Prepare`), **tread after the flag** (builder **11**; iRacing updates tread in the stall and when the car
  leaves the track; Debrief Stops gets an "End" row), **pit rules** (`AltAssetTag` IMSA / NEC / DTM = together: a stop is fixed
  + the longer of fill and tyres, tyres 11.7 s a setting, free tyres taken; a Pit stops switch in the briefing, saved with the
  plan; one stop price everywhere), notes no longer replay their entrance on redraw, incidents by turn ("T5", "exit of T3",
  "entry to T4", his 12-19 rule), the Ricard race as a golden.
- **races.db is builder 11**, rebuilt on a copy (111 recordings, 4.5 min at low priority) and swapped in; his half-rebuilt one
  is `history/races.db.before-v11` (Soma Dev started the rebuild in the app when he opened it: check what runs before saving
  a bump).
- **`claude/bugs-12-23`, merged and published (his OK):** last-lap passes (after the leader's flag
  iRacing's order, finished cars keep their place; went-off calls stop then too); no "Wait" for braking hard on track (the
  rejoin watch starts within 5 s of his own off, a spin over 1.0 rad/s, or an incident; both settings); shutdown errors (frame
  writer, page server, engineer queue); voice speed (Preview plays at the set speed, the speed sliders have one); an AI race
  restarted (sub-session 0, clock back over 5 s) starts fresh. Goldens read line by line. 842 pass, 12 skipped.
- **Backlog:** fixed bugs now move to [backlog-done.md](backlog-done.md) (his rule). His GT3 tank table, Gemini's pit-service
  claims and the racedata.ai article are in the [brief](brief.md), checked against his recordings (Gemini's 20-25 s for tyres
  under IMSA rules is wrong for the Merc: 11.7 s measured).
- **Lesson (mine):** I skipped the sweep on several fixes; he asked. Doing it found two twins (went-off calls after the flag,
  the engineer's queue at close). Every fix's commit now says what its sweep checked.

### 2026-12-23 (10:00 to 16:15): rejoin everywhere, B1, the incident allowance, C1, tread strips, voice threads (Claude builds, he designs)

Back from his break. Three FF1600 races at Oschersleben in one Soma (each new event started fresh: the log's "another
event ... starting fresh" at every switch, fuel from races.db 0.886 → 0.877 → 0.878 L a lap). Voice speed slider
confirmed live (his). All merged to `main` (his OK each) and published; last publish 16:13 from 01887f2. 864 pass, 12 skip.

- **Rejoin, every session** (his): "Wait" / "Safe to rejoin" in practice and qualifying too; **said only once he can
  decide** (his: "mid-slide, I don't need to hear wait"): under 50 kph (a setting) and stopped or off the track. Gating
  the watch's start at 50 lost real spins; the pit-entry lane ("approaching pits") ended the watch (Glen 12-20 9833 s:
  spun into it, nothing said): fixed. Goldens: 17 moved, every removed race call a drive-on. ARCA 12-09 4797 s (spun to
  17 kph, rolled on) is now silent: his "don't worry about the oval right now".
- **B1** (Ricard): each line in the fuel window sets the stop's service silently; his once iRacing's pit fuel moves
  more than 1.5 L (a setting; autofill flickers 1 L on its own). Ricard replay: set 74 L at 2826 s, his at 2927.9 s.
  iRacing echoes every pit command on screen: he doesn't mind.
- **Incident allowance**, official races only (his: hosted he's flat out until it's a problem): on the grid "Incident
  allowance, 3x" (laps × turns ÷ the CPI his **desired SR** needs in his class, a setting, default **3.00**, his);
  each incident ", 5x left" / ", allowance used, keep it clean" / ", N over your allowance, keep it clean". Found on the
  way: on the grid iRacing's time left is the gridding countdown, so with a P1 there the laps-left estimate said ~1 lap
  (F4 12-09: 0x); `Session.RaceClockS` (the race's length before the green) fixes it and the grid fuel plan's twin.
- **C1** qualifying "safe by" (his design): clock left − window end − (rest of this lap + laps before the last ×
  lap), no buffer; off pit road, spot 2 of the out lap, at a line when it moved > 5 s; "One lap short: push, or drop a
  lap". The saved plan now keeps its run and lap: **he must re-save his plans**. Glen 12-15 replay: 19, 22, then 6 s
  (the off at 165-170 s cost 16 s). Found: the out lap's end is a FirstLapStarted, not a new lap.
- **races.db builder 12**: table `tread`, inner / middle / outer per tyre at each stop and the session's end. Rebuilt
  in place, Soma closed (115 recordings, 4 min 38 s); his old one `history/races.db.before-v12`. Ricard matches the
  debrief's table.
- **A3 frame rate**: Kokoro rendered on every core; measured one long line 3.0 s at 16 threads, 3.1 at 2. Now 2
  threads pinned to the last cores (a setting), the live render below normal. **Unproven until a race.**
- **Decisions logged:** league races keep the iRating number (his); push vs SR as an expected-value model (backlog);
  "Thoughts for later" bucket in the backlog (last chance to pit in qualifying).
- **My misses:** a minute's benchmark while iRacing was open (he was editing key binds); two "Windows cannot find '\\'"
  dialogs from `cmd //c "start \"\" ..."` in Git Bash; told him the Glen qualifying save stayed on track (it went off
  at 32 kph); claimed "every real case under 50 kph" before checking the race goldens.

### 2026-12-24 (07:31 to 09:08): race outlook designed by voice, no code (Claude builds, he designs)

From a hub session, on his phone in the car. **Docs only**; the design, his words and every number are in the backlog: Race outlook
for every car, Pit window traffic, Pit to get out from behind a slower car, Drivers by name.

- **The answer to "how do we check the math":** races.db holds every car's laps and stops, so predict from a lap of a
  finished race and score it against what happened.
- **His calls:** pit window first, then the reason to pit, then the outlook. Gaps, not a clear / traffic verdict. Gaps in
  seconds, time lost or gained per lap in percent. Only the out lap matters. Fuel only against tyres side by side. Names, not
  positions. Options, and he picks; close or unsure, he stays out.
- **What the scores say:** a car that will stop in the next 3 laps is the hard part (19 % right, about 72 % for the others);
  assuming full tanks doesn't fix it. The out lap is about 5 % slow. Net position beats road position a little during stops.
- **My misses:** three numbers given before I'd checked what they measured (the "late pit exit" was the out lap; 35 s from tyres
  was nearer 25; trouble in packs when he meant predictability). The other cars' stops first left out the correction his had.
- **Scratch scripts only**, in the session scratchpad, will be lost: the scoring is to be rebuilt in the repo's tests.

### 2026-12-24 (from 09:12): the pit window scoring, built (his go-ahead; merged 12-24, his OK)

- **What:** `PitWindow.cs` (pure, nothing says it) and its score on his 4 road races, kept like a golden. Numbers in the backlog,
  how it's marked in the wiki.
- **Found by reading the misses against races.db:** cars that had stopped were marked "on track, 60 s away" (the score's error);
  before anyone has finished an out lap the math took it as free (its error, 8 s at Ricard; now 5 % until measured).
- **First fair test, 12-24 evening, Road America (`20261224-200218`):** 29 of 30 sure names right, 37 of 43 found; all five races 77 %.
- **For the live call later:** the 5 % came from the same races it's scored on, so the next road race is the first fair test.
  `SOMA_GOLDEN=update` adds it.

### 2026-12-24 (afternoon): cars in the pits, and a car exiting the pits (his design, by voice)

- **Merged (his OK):** the pit window places cars that are in the pits by the fuel they need, no tyres.
- **Merged, his OK (both pit exit pieces, afternoon):** "Car exiting pits, ahead of you", the spotter's, timed to the first turn (his
  idea). road courses only (his); 13 calls over every recording, 11 right in full; the rest listed in backlog-done.
- **Pit exit, his question:** iRacing has a second fixed line after the limiter line; it's the blend line (his: "that confirmed it",
  Pocono's 300 m). Calls are timed to the first turn or the blend line, whichever is later.
- **Merged with it:** leaving the pits himself, the spotter says
  who'll be at turn 1 with him, then the engineer who's around him. Results in backlog-done.
- **My misses:** 22 calls at first; the frames showed cars driving into their boxes, him leaving the pits himself, and his slow out
  lap used as his pace. All fixed before he saw it.
- **Built on `claude/names`, his to merge:** drivers by name in every call about a car; "Pit exit clear", the engineer's. Fixed on the
  way: iRacing's estimated clock runs to each class's own lap, so other classes were mistimed near the line; "Remember, cold tyres"
  three times in a row. Found: in practice, cars with no timed lap are invisible to most calls (Bugs).

### 2026-12-24 (evening): a car he's racing pits, built (his design; merged, his OK)

- **What:** `CarPits.cs`, call "A car you're racing pits". How it works and how close it was: the wiki and backlog-done. A few lines a race.
- **Lesson:** scoring with a 60 s window, not his 3 s, gave 50 cars to check instead of 6; the bad four-tyre line only showed there.
- **The scoring was a scratch script** (said against where the car really came out); the goldens pin what's said.
- **He raced it at Road America that night** (`20261224-200218`): "P19 Ahsan in the Ferrari is taking tires. He will exit right with you" at 20:48; not yet
  checked against where the car came out.
- **Black flag calls**, branch `claude/black-flag` (his design and go-ahead): the wiki. Not known: whether a penalty can be served under a caution (12-11: a stop
  under one didn't clear it, once).
- **Voice playback of Claude's replies** on this PC, local only: `read-aloud.cmd`, in his folder.

### 2026-12-24 (from 21:40): the Setups tab (his ask; merged with the black flag calls, his OK)

- **What:** two sessions' setups side by side, read from the recordings. How it works: the wiki, How the code works.
- **Where it came from:** Road America's fixed setup felt "VERY loose in the back end" after the 40 min race. The sheets are the same but for
  0.3 mm of front ride height and one click each of ABS and TC. Rear slides were a little bigger on full throttle out of the corner at 41 % of the lap
  (5.7 and 6.7 degrees in two qualifying laps, 4.6 to 6.1 in the other race), much the same elsewhere. Wind was 12 to 23 km/h against 0 to 9:
  a guess, two timed laps. To settle it: both setups back to back in a test session, same weather.
- **Lesson:** iRacing's session YAML only hears of an in-car change once he's out of the car; the frames have it live. Its CarSetup section is UTF-8.

## Next

**Handoff, 12-28 morning, mutation testing (read this one first):**
- **His idea, 12-27: code tags** so Claude can "feel" where a fix's twins are. Worked through by voice: a tag is memory across
  sessions for Claude, not search. On the backlog, Bugs and debt ("Tags that link twins across sessions"), a trial on one concept.
- **Mutation testing, run (his "find all the holes!!", "good test!"):** Stryker.NET over all of Soma.Core, every test but the
  goldens, 13.5 h overnight in a scratchpad worktree: 79% caught, about 1,700 holes. The holes by area, on track first, are on
  Bugs and debt ("Mutation testing's holes"); report in `logs/mutation/2026-12-28/`. Next: the spotter's level car, the caution's
  moments, tyres or not, each a test from a recording (check the goldens don't already catch it).
- **Lessons:** Stryker needs the SDK's MSBuild (`--msbuild-path`) or it fails on .NET 10; it instruments every file whatever
  `mutate` says, so one file runs fast only with a test filter; it has no progress in a log (use `--open-report` so he can
  watch); 14 workers on all cores runs his fans loud, re-pin the processes live instead. During races a watcher kept it on
  2 idle cores. Claude's b4b616e broke BacklogTests (a text out of its list's order), fixed by another session in fd64049:
  run BacklogTests before pushing a backlog change.

**Handoff, 12-27 night, damage and the last tyres (read this one first):**
- **Talked, not built:** his Road America questions (was the damage worth repairing, pit early or wait for the window, tyres
  at the last stop, the lapping confusion), answered from the recording and written into the debrief as B6
  ([road-america-2026-12-27.md](debriefs/road-america-2026-12-27.md)). The finding that shapes it: iRacing shows the repair
  seconds only on pit road, never on track. His idea: tell Soma on the question key ("I've got damage", "boxing this lap").
- **Open, his:** what the damage loss is measured against (Claude's pick: the same cars' median lap). Then it goes on the
  Pit stops backlog page.
- **Tonight's ARCA Michigan race** (`20261227-194636`, no stop, qualified P1): recorded, not replayed. Its archive copy failed
  once (OneDrive access), then went through at 20:28:46.

**Handoff, 12-27 night, the rejoin out lap and planned strategy (read this one first):**
- **Merged, not published (his OK to merge; "we'll publish later"):** "Wait" on the out lap (`88ecf6b`). His flag: the
  Road America spin at 2655 s, lap-19 out lap, stopped off the track with cars lapping him, nothing said. The rejoin watch
  armed only after a second at 0.9 pace and pit road disarmed it (out lap peaked 0.85). Now watched whenever he's on track
  under green, off pit road. Test from the recording (`road_america_out_lap_spin`); goldens gained three right calls.
  **Publish with Soma closed**: the build he raced tonight doesn't have it.
- **Designed, not built (his: "don't do the build yet"):** planned strategy against what he did, in the Debrief (backlog,
  Debrief). Layout decided on a mockup (https://claude.ai/artifact/KE893TKqafanwUHFJYM6FG): one bar, the plan faded, his
  stops as marks, re-plans dashed; the Stops table with a Planned column under it. Soma saves the plan and each re-plan
  against the race's session as it says them; no backfill. Check first whether storing it bumps the races.db builder.
- **Tonight's race:** recorded, not replayed or debriefed yet.
- **Shared folder:** my branch was cut from an unmerged branch another session had checked out (sorted with that session,
  rebased onto main). Check `git branch --show-current` before branching; merge in a temp worktree when another session
  is working there.
- **Left running, not mine:** a Stryker run (dotnet-stryker) since 4:11 PM, through his race.

**Handoff, 12-27 night, asking Soma (read this one first; next: the live spoken answers):**
- **Merged and published 19:40 (his OK):** the question key on the wheel (DirectInput, his R12 buttons 23 + 36, held
  together), the question mic picked on the page, What Soma said as a chat (newest at the bottom, a box, Hold to talk),
  typed updates answered in writing (gap ahead, race, fuel, strategy, from the calls he has), `--replay --from`, and the
  tests in two tiers (fast run 10 s; full before a merge; CLAUDE.md's Check).
- **His first clips, scored:** [voice-trials.md](voice-trials.md). ARCA Michigan, 7 questions: Whisper small, primed with
  the update words and the drivers, heard 6 in 0.95 s each; "fuel" heard "dual" by every model. His own words: strategy
  update, gap behind, race update, fuel status, pace difference behind, car behind, laps left.
- **His design calls (voice backlog, Requests):** answers in the medium asked (typed written, spoken spoken); a spoken
  answer waits for the next call window, rendered ahead ("question, wait for the answer, get the answer"); "pace
  difference behind" is the pace call for the car right behind, on demand.
- **Next, the live version:** Whisper.net with small.en in Soma, primed from the call catalog plus the session's
  drivers and his mishearings; answers through the "When asked" moment. Measure the time with iRacing live. To design
  with him first: gap behind, car behind, laps left. Not yet tried: the mic picker in VR (the default was the Quest's).
- **Noted:** I pushed `claude/question-clips` once before reading a failing full run (a flaky test,
  `RenderAheadTests.TheLeaveCountIsPreparedInTheStall`, passes alone; flaked under load before). The rejoin session
  branched off my unmerged branch by accident; sorted between us, both merged. A replay built `-c Release` can't be
  Ctrl+C'd (no console): the docs say plain `dotnet run`. Whisper's scratch setup: faster-whisper 1.2.1 in a venv; its
  PyAV decoder failed, so the script hands it the WAV samples.

**Handoff, 12-27 evening, setup and top speed (read this one first, with the afternoon's):**
- **The setup look (his ask, morning):** the race sheet's car stepped out flat in second at T5, T6 and T8 (slip 2.1 to
  2.7 degrees), pushed in the Carousel and the Kink. His change for the race: wing 9 to 8 with ride height to match; the soft rear
  bar (D4 to D3, Claude's) had no time. Wind matters: about 0.14 km/h of top speed per km/h of headwind (two races).
- **Slow on the straights (his, after the race):** answered in the debrief, C5 (corrected 12-27 evening; my first read,
  from 0.5 s speeds, wrongly said he over-slowed five corners). Lap by lap (50 of his laps against Wood's median), 0.39 s:
  about 0.22 on the straights, T14 0.10 and T1 0.08 on most laps; he gains at T5, T12, T13. Open, his: drag, T14 and T1.
  **Lesson:** speeds from track position in 0.2 s steps for braking zones; check a blur before reading a corner.
- **Wing 7? (his question, last):** maybe; the risk is the braking zones more than understeer. Less wing alone makes it
  looser at speed; the Carousel push likely came from the matched ride height and costs 0 against Wood. 9 to 8 was worth about
  1 km/h; 7 might give 0.1 s/lap, against his T5 (0.09) and T12 (0.05) braking gains. Test: practice on 7, lap by lap against
  a Merc in the same session: straights, T5/T12 braking, Carousel and Kink. TC on the Merc: 7 to 11 dry, higher = less help.
- **Backlog, his (Driving and setups):** Balance map (the track map coloured push/loose) and Wind on the straights;
  the Top speed entry now has the measured answer. Scripts were throwaway (scratchpad).

**Handoff, 12-27 afternoon, after the Road America 180 min (read this one first; next session: talk about the race):**
- **The race:** P27 of 60, 20x, two repairs (lap 18, bumper, 42 s; lap 27, wheel, 179 s), a spin on the lap-19 out lap
  (cold tyres, turn 1 curb). His debrief and Claude's read: [debriefs/road-america-2026-12-27.md](debriefs/road-america-2026-12-27.md).
  Open there, his: A1 (a lapping call with cars between: build it), B1 blue flag repeats (116 lines), B2 the repair
  calls' "spare 13 of 43 seconds", B3 cold tyres every corner, B4 the new car ahead, B5 top speed.
- **Merged and published (his OK):** races.db opens as one write (the practice watch missed a read at each start since
  the builder-13 merge; two opens at once). The debrief points are in the backlog topics.

**Handoff, 12-27 morning (read this one first):**
- **Later the same morning, merged and published 10:41 (his OK each time):**
  - **Five strategies,** his order on the bars: Full tanks, Full, then even, Full, then even with spare (the default, spoken
    "Full, then even with spare"), Even stints, Save a stop. Full, then even has no spare again. The picker is one per row.
  - **Rating history merged** (builder 13), and its rebuilt races.db swapped in with the published build. The first swap,
    before publishing, broke the builder-12 Soma's writes (positional inserts); undone, then redone together. Now every
    insert names its columns (`RaceDbSchema.RowTable`, tested against a new database).
  - **His saved strategy setting is still Full tanks,** and so is his saved 180 min Road America plan; he changes them on the page.
  - **Flaky once:** DebriefTests.GlenPractice and VersusTests failed in one full run, passed on rerun (they copy races.db
    while Soma Dev was writing it).
- **Merged and published 09:30 (his OK each time):**
  - **Full, then even with a 10 min spare is the default.** His calls: even stints with a spare in **minutes** of fuel (not
    laps or a percent), 10 to start; the start stays full.
  - **Measured by three agents first.** Only 2 of his 74 races had 2 green stops. Wet case: the Glen 12-20 drying wanted
    about 10 min. Fuel cost: the Merc measures 0.005 to 0.012 s a lap per kg; the default went 0.035 to 0.01.
  - **His saved settings still say Full tanks and 0.035.** settings.json saves every value; he changes them on the page.
  - **The briefing's strategies:**
    - the fuel window hatched on the bars;
    - every strategy reaches the flag (stops in whole laps, fills that fit);
    - Save a stop's burn in whole laps, never "best";
    - "best" boxed;
    - a row per stop under the bars.
  - **The briefing mixed two servers' races** in one recording (`20261208-213203`); fixed with 4 twins.
- **Designed, his:**
  - **Pit window gaps:** one car, both gaps ("5 back on pit exit, even after the out lap"). A group: Claude's wording, `?`
    in Strategy.
  - **Even tyre stints:** a new Strategy entry, open.
- **Open, his:** Pocono 12-09's grid plan now says "Full, then even" with the same laps as Full tanks (the spare fills
  every tank). Name it Full tanks then?
- **Noted:** I pushed main once with a failing test (my command pushed after a failed test). Fixed a minute later
  (`fd64049`). Since then main is pushed only after the test passes.
- **From the iRating session** (its text):
  - 12-27 morning, Rating history built (his design; branch `claude/rating-history`, not merged): races.db builder 13
    keeps `events.official` and every driver's licence (`drivers.licence`, "A 3.45"); views `rating_history` and
    `irating_by_category` answer "can I reach 2000?". Check passed (1274).
  - The copy was rebuilt (150 recordings, 5.5 min) and is in `C:\Users\chris\iracing-soma-ratings\history\races.db`.
    **When merging:** copy that file over `history/races.db` with Soma closed, before the first start of a builder-13
    Soma, or it re-reads everything on start.
  - The Talladega "duplicate" was one server in two recordings (34 servers are), and the 5 "no results" races were
    offline sessions.
  - Now: SportsCar 1905 (peak 1994, A 2.76), Formula 1793 (B 1.56), Oval 1681 (B 1.71).

**Handoff, 12-26 night, after the Michigan ARCA races (read this one first):**
- **Merged to `main`, published 22:54 (his OK: "you can merge and stuff whenever you want"):** qualifying ranks his lap by iRacing's time and the lap call
  waits for it, 1.4 to 2.0 s (his flag: "Qualified P12" for P10; his OK on the wait); his session incidents from the count Soma saw, not
  the results' 0 (built by an agent, his offer). Texts in backlog-done.
- **races.db repaired in place (his OK, 22:57):** the 62 sessions that read 0 now have the count Soma logged; copy before in
  `history/races.db.before-incidents`; manifest rewritten. Left: the Debrief's Incidents tile should read `sessions.incidents` (bugs and debt).
- **Designed, not built:** three wide that iRacing has stopped calling (Cars around you). His crash at Michigan, lap 13: iRacing said
  "2 right", Soma said "Two right", then "Car right" 1 s before contact with the car on the wall still overlapping. His idea: remember
  each car's lane ("we're basically tracking"), and an overlay to prove it works. Open: words, how far back counts, ovals only.
- **Found:** Soma's clock is a 60 Hz tick (0.017 s) off iRacing's on one qualifying lap in 8 (40 recordings), not "within 0.003 s".
  Race calls use it for every car, so they're consistent; noted only.
- **Noted:** `reason_out` is 'Running' in all 79 of his races (the recording ends before iRacing posts it; the Debrief works out
  "Stopped" itself). The Debrief's Incidents tile reads the `incidents` table, which misses a count he already had when recording began.

**Handoff, 12-25 22:10, end of the night (read this one first):**
- **On `main` and in the release build:** everything up to the thrown-out qualifying lap, the passed cars, the shared quiet times and the fuel below.
- **Fuel at a stop (merged and published, his OK):** a stop's fuel is the laps left + 0.3 laps, the laps after the stop
  at 3 % over his measured litres a lap (ten stops measured), and a whole lap more only when one may come (his 0.3 and his OK on the 3 %). Checked against the fuel really used in five road races: 1 to
  2 L at the flag, 7 at the Glen 12-15.
- **Saved for later (his):** the undercut heads-up, designed and scored in the backlog, Strategy. It needs nothing stored: Soma times every car as it goes.
- **To look at:** Talladega 12-25 (`20261225-211730`, P14 to P4, four cautions): "Box. Fuel to the
  end, 4 tyres" came at every caution, the last with about two minutes left (22:04:23). Worth a stop there? Read it against the human test (Pace car on an oval).
- **To look at:** that recording wasn't archived (access denied for a moment); the raw copy is in `recordings/`.
- **iRacing's frames** went to nothing on the grid at Road America as he got out of the car to refuel in VR, the graphics card at 15.1 of 16.3 GB. Not
  Soma, as far as the numbers show. The reply reader stays on while he races (his).

**12-25 night, after the second Langley race (P13 to P3; merged and published, his OK):**
- **Built:** a qualifying lap iRacing throws out after the line is taken back; a call about a car isn't said once it's on his other side; the five
  watches that keep a car quiet share one memory. Texts in backlog-done.
- **He asked** if the standard still held after a compaction. It hadn't in places: copies patched instead of shared, docs changed in one place of
  four. **Lesson:** read CODING.md again after a compaction, before the next line of code.
- **Open:** five methods over 60 lines and no check for it (Bugs and debt).
- **`b98ec02`'s message** says Ricard 12-20; the recording is 12-22.

**12-25 evening, his answers after the second Michigan race, the bug list and the Python (merged, his OK; publishing waits for the sim to be closed):**
- **The engineer's calls get through in traffic now**, "Still there" waiting for the engineer is **all right with him**, and the pace car calls and
  "Get ready" sound good. That race had no caution, so the human test (Pace car on an oval) stays under Next.
- **The bug list** (his: "you're good to churn through them"): closing one of two pages, the recorder's tests,
  replays with races.db's numbers, "Cold tyres" twice, cars with no timed lap, a car's quiet time carrying from practice into the race. Two had
  gone already. Stop cost: parked by him.
- **The briefing's tiles match the Debrief's** (his ask): weather, iRating and the place it expects, incidents his safety rating
  allows, typical and best laps. Checked from saved data only, not with iRacing's live weather in the running page.
- **For him to decide:** "Hot lap behind" while he's stopped or slow on an out lap (7 lines in 72 s in `20261208-194410`), and a yellow caused by
  a car with no place yet, said as plain "Yellow".
- **The old Python is in `archive/python`**, not deleted, its tests silenced. The `.venv` at the top stays: read-aloud runs from it.

**12-25 evening, the Debrief's easy things (merged, his OK):**
- **Built:** place by lap, green and caution laps, iRating and the line, incidents against the field, qualifying against race pace, who was out.
- **Found:** `laps.position` is a lap behind (it matched the crossings on 1,047 of 1,486 laps in one-class races), and over every class. Use
  `PlaceByLap` for a place at the line.
- **Then from his screenshots of the running page:** a race's tiles in two rows, the laps table and Stops fit their columns, headings over their
  numbers, Sections as narrow as it needs, a section's wind as head or tail and then side (it showed only the bigger).
- **Open:** on an oval the third column is mostly empty while Sections sits at the bottom.

**12-25 evening, after Michigan (merged and published before his next race; he asked for updates between races):**
- **Built:** the voice losing a place's number ("P Moose" for "P15 Moose", 6 lines in 10 since names came in); short lap calls in traffic, his
  place first, "Still there" not over the engineer, calls on time at their spot; the Debrief's laps split at his stops, a key for the chart's
  marks, where he finished.
- **Not checked by ear or in the running page:** the voice was checked by its phonemes, the page from static samples.
- **Open:** the engineer's lap calls don't check they fit before the next corner.

**12-25 evening, after Langley (merged, his OK):**
- **Built:** a driver's place counts as told only when the line named him; "You're P8" with a car-ahead, car-behind or passing call when it's
  news; the Debrief's laps against another driver (the class winner first), matched by the moment, with the race in thirds.
- **Watch in the next race:** how "You're P8" sounds, and the pace car calls (first heard at Michigan, 15:54).
- **To check:** he heard "P" with no number near the end of Langley. The last line with a name was "2 blue flags ahead of P4 Fresn, 3
  seconds" (15:35:03): render it and listen, then a line in `Pronunciation.cs` if the voice drops the 4.
- **The release build** has the oval calls and the first of these; "You're P8" and the overlay come with the next publish.
- **Worktrees:** `iracing-soma-oval`, `-grid` and `-laps`, all merged, can go.

**12-25 afternoon, ovals and the briefing (merged, his OK; publishing waits for Soma to be closed):**
- **Built:** "Pace car in turn 2 ..." while he catches the pack, "Get ready" before the green, rank with arrows and licences on the grid card,
  what his wanted safety rating allows this race. Texts in backlog-done; how the calls work in the wiki, Ovals under caution.
- **Not yet seen or heard live:** the calls (human test: Pace car on an oval), the safety rating row on a real page. The grid card was
  drawn from a sample. His to say after hearing them: 6 s apart, the wording, when it counts him as in the pack.
- **Which line is faster:** measured, in the backlog (Cars around you). He wants it for picking a line from behind the field; low priority.
- **How he works now:** anything slow runs in the background and the docs get written meanwhile; two idle cores while he's in the sim.
- **Worktrees:** `iracing-soma-oval` and `iracing-soma-grid`, both merged, can go.

**12-25 afternoon, the backlog regrouped (merged, his OK; his: "long lists are still too much"):** `docs/backlog.md` is what's next and
14 topics; each topic's page in `docs/backlog/` has its short list over the full text (`backlog-ideas.md` is gone). A list is
capped at 12 lines, Claude's number, by `BacklogTests`. No change to the app, so nothing to publish.

**Handoff, 12-25 11:40, the grid in the briefing (read this one first):**
- **On `main`, in the release build (12-25, his OK: "looks good enough"):** the grid card on the Race briefing page (his ask), and "Hot lap behind" while disqualified
  (his flag at Talladega, `20261225-111653`). Both in backlog-done; how the grid works is in the wiki, How the code works.
- **To watch in his next race:** the card going from by iRating to "so far" to the grid. Claude checked it only from saved recordings.
- **iRacing's qualifying list is the grid:** 47 of 47 recorded races, drivers without a time included. Before the green no car has a position.
- **Lesson:** `dotnet test` starts its testhost at normal priority even from an idle shell. Lower the testhost itself while he races.

**Handoff, 12-25 10:15, after Motegi (`20261225-091150`):**
- **Built on `claude/quali-calls`, 12-25** (backlog-done): the four qualifying calls, the leader's stop in the laps left, a position a hair
  below zero at the line. 1,093 tests pass. The leader's stop formula: his OK, with his reserve at 1.3 laps.
- **Frame rate settled:** 40-odd AI, median 72 fps, lowest 69.6, never under 50 (Ricard: 6.7 % under). He noticed no trouble.
- **Human tests still to run:** Black flag, A car you're racing pits, "Car exiting pits".
- **Context:** he minds how fast it goes. Print small tables from a recording, never a whole lap.

**Handoff, 12-25 morning, weather in the Debrief (read this one first; it adds to the ones below):**
- **On `main`, in the release build (his OK):** wind on the Debrief's track map, and weather through the page (strip, laps, runs, sections), read from the
  recording when a session is opened. With it, `claude/serving-black-flag` (below): the black flag call and the race history re-read.
- **iRacing's `WindDir` is where the wind comes from**, checked against the car's acceleration; how, in the wiki, How the code works.
- **races.db's start temperatures:** fixed for new recordings; 85 of 203 old rows keep a made-up value until the next builder bump. Nothing reads them.
- **Unseen by him:** the page was checked from saved data of the two 12-24 Road America races, not in his own window.
- **Lesson:** two sessions share this folder. I switched its branch while the other had uncommitted work; `ListAgents` and `git status` first.

**Handoff, 12-25 morning, held cars and names:**
- **On `main`, in the release build (his OK):** the Ahsan call was wrong (a black flag, not tyres; 115 s out); a car held for a flag is now said
  only as it leaves its box. McLaren and other Mc names, Aston, Renault, Ligier said right; accented names read in UTF-8.
- **races.db names repaired in place** (his OK): 46 names, only the name column; the copy before is `history/races.db.before-names`. `races.json` the same way, 26 entries.
- **Built after it, `claude/serving-black-flag`, merged with the weather:** "Ahsan is in the pits, serving a black flag" (his go-ahead), and the race history
  re-read (8 minutes to 50 s, survives a refused save).
- **What the black flag call rests on:** six recordings, race sessions, 17 other cars going into the pits with the
  flag already on: 7 had it clear in there, 9 drove straight through with it still on at the exit, 1 stood 174 s and left with it on. A flag that comes on
  just after pit entry is a new penalty, not one being served.
- **Noted, not fixed:** `--replay` doesn't pass the track's turns, so its pit exit lines come a few seconds off the golden transcripts'.
- **"A car you're racing pits" still needs a run:** the one line it said was the wrong one.

**Handoff, 12-25 07:39 (read this one first; it adds to the one below):**
- **On `main`, pushed, in the release build (12-25):** everything below, and the Setups tab's arrows (▲ higher, ▼ lower, the amount beside
  them; orange and blue, since higher isn't better). Layout settled with him: names left, first setup right-aligned, arrows centered, second setup.
- **Waiting on his call, only one:** `claude/setup-brief` (12-15, a document; what to add to it first is further down).

**Handoff, 12-24 22:00:**
- **On `main`, pushed:** drivers by name, cars exiting the pits, "A car you're racing pits", the black flag calls (his pit service off
  until it's served), the Setups tab.
- **Human tests, his:** "Black flag", "A car you're racing pits", "Car exiting the pits".
- **Mine, not done:** check the Ahsan call (20:48, `20261224-200218`) against where the car came out, add it to the test's Runs.
- **Black flag, open:** iRacing's data has no penalty type or length, so his HUD element stays on. No screen reading (his).
- **Read-aloud (local):** the voice is Alan now, one speaker, no randomness. His last word was that the speed hadn't changed:
  Alan is slower, so 1.3 undid it; set to 1.8 after he signed off, unheard by him.

**Handoff, 12-24 morning, race outlook designed, pit window scored:**
- **On `main` (his OK, 12-24):** the pit window math and its score; nothing spoken, nothing to test in the car.
- **Said in the car from 8 in 10** of the sure names right (his; 77 % now), with careful wording that firms up as it improves.
- **Merged (12-24):** cars in the pits when asked are placed by the fuel they need, no tyres (his); found 60 to 66 %.
- **Next on it (?):** ask again just before pit entry; most of the cars in the pits, or about to stop, have shown their hand by then.
- **He owes, no hurry:** the **?** items in Pit window traffic (window from 2 s ahead of his exit, who catches him on the out
  lap, "if he stays out" for cars due to stop).
- **The number everything waits on:** a tyre model. The fuel and tyre test (backlog) gives it; Ricard's 12 fuel-only cars against
  2 with tyres suggests about 1 s a lap, thin.

**Handoff, 12-23 16:15:** all of today is on `main`, published (16:13) and pushed (his OK); CI green
(run 51454030329). `gh` is installed now (`C:\Program Files\GitHub CLI\gh.exe`). CI warns Node 20 is retired for
`actions/checkout@v4` and `actions/setup-dotnet@v4`: bump both to v5 (tooling, mine).
- **First thing in his next race:** check the frame rate. Replay the recording's `FrameRate` against Ricard's (under 50
  fps for 6.7 % of the race) and the log's render times (2 threads: about 5 % slower).
- **He must re-save his race plans** in the Briefing, or "safe by" stays silent (old plans lack the run and lap).
- **Human tests before he relies on them:** "Pit stop, end to end" (B1's rows, autofill on); "Leave the pits in
  qualifying" (safe by); a practice spin for rejoin (no written test).
- **Ricard debrief left:** D1 who's pitting, D2 the talkative grid, D2 the faster class near spotter level (parked, his).
- **Open, his:** the ARCA roll-on (silent now); the overtake threat on a long straight and the yellow as a spotter call
  (backlog).


**Handoff, 12-23 09:45, after the bug run (read this one first):** he's taking a break, then the rest of the Ricard debrief.
- **State:** `claude/bugs-12-23` merged to `main` (his OK, 2861171) and published; his folder on `main`; `main` is local
  only, **not pushed** (never asked today). 842 pass, 12 skipped. races.db builder 11 is in place.
- **Decided, not built:** **B1** the fuel window sets the service every lap of the window, silently (his: "i can trust soma to
  put the correct fuel in"); my lean, stated, not objected to: once he changes the fuel himself Soma leaves it for the rest of
  the window (detect by `PitSvFuel` moving away from what iRacing showed after Soma's set, 2 s settle; autofill might look like
  him: the human test with autofill on tells). **D2** faster class: at 1 s the spotter takes the approach call (RejoinFact's
  path: spotter phrases); above that the engineer as now.
- **Open, his:** the yellow as a spotter call, "Yellow in T5, 2 cars": a car alongside or the yellow first; on a straight,
  "Yellow before T5"? (backlog, Bugs). The 0.4 s overtake threat on a long straight (his: the gap needed for a pass at some
  speed difference) is in the backlog. Ricard debrief: C1 (quali "safe by"), D2 the talkative grid, E iRating wording in
  league races, D1 who's pitting.
- **Human tests before he relies on them:** "Pit stop, end to end" in an IMSA practice session (only official IMSA sessions
  carry the tag): "4 tyres" whenever the fill is over about 30 L. Rejoin: an off or spin says "Wait" at once, braking hard on
  track for something says nothing (no written test; offered).
- **Built-not-moved:** about 13 backlog entries say "built" but never left; offered to move them to the archive, no answer.

**Handoff, 12-22 22:30, after the Ricard league race (read this one first):** class P7 to P9 (P16 overall), 45 laps, 14x,
recording `20261222-191902` (archived). The work list is [debriefs/league-ricard-2026-12-22.md](debriefs/league-ricard-2026-12-22.md)
(on `claude/ricard-prep`, with the 12-22 pit test notes; not merged). He was fried: nothing below has his answers yet.
- **His main ask (B1):** the fuel window sets the service every lap until the box-by lap, silently. Autofill had 71 L, about
  1 L short; he set 73 himself. Open: the fill, and whether Soma stops once he changes it.
- **Bug (A1):** "Box this lap, add 9 litres" on his last lap: the GTP leader's checkered made `SessionTimeRemain` jump 0 to
  174.6 s. Four more places read that clock.
- **Late off-track (A2):** 3.3 s = 2.0 s settle + 1.4 s render; render the lines ahead; the settle is his call.
- **Built tonight, `claude/typical-board`** (on `claude/ricard-prep`): the Debrief's class typical laps as a leaderboard
  under the strip (his ask, his screenshot); and YamlDotNet 18.1.2 (an advisory, GHSA-r5w3-c3gf-w53h, failed every build
  as NU1903, CI too). 816 pass, 12 skipped. **Unseen by him; not merged, not published** (the release Soma was open).
  His race typical was 14th of 26 in class (2:05.22) though he finished P9.
- **Not pushed.**

**Handoff, 12-20 21:15, another event starts Soma fresh (read this one first):** his Lime Rock F4 race (15 min) on lap 2:
"Short 16 laps on fuel, one stop does it" with 15 L at 0.5 L a lap (12 spare); "3 laps spare" on lap 6; "Faster than P6 by
17.0 seconds". Cause: one Soma ran the Nashville race at 19:17, then Lime Rock; the cars kept Nashville's race laps (laps
filed by session number, 2 in both) and FuelWatch kept Nashville's 1.15 L burns over races.db's 0.511.
- **Fixed, merged (his OK) and published 21:15, not pushed:** `Pipeline.StartEvent`, once a sub-session switch has held,
  starts a new Player, Session and call queues; "session changed" still said. Tests: tonight's two recordings back to back
  (this PC), two trimmed pairs (CI); golden 20261019-175649 has "Personal best" 0.7 s earlier. 798 pass, 12 skipped.
- **First live check:** next time he races two events in one Soma, the log says "another event (sub-session ...):
  starting fresh" and the second race's fuel call starts from races.db.
- **Noted, not fixed:** the archiver's `Directory.Move` got "Access denied" once live (20:45:37, fine on the retry 30 s
  later) and once in a test run; a retry on the rename would fix it.

**Handoff, 12-20 18:05, the Glen debrief, day's end (read this one first):** he went through the IMSA 2 h 40 at the Glen
(P16 to P6) item by item. The work list is [debriefs/imsa-2h40-glen-2026-12-20.md](debriefs/imsa-2h40-glen-2026-12-20.md);
the branch's copy has every built item ticked with notes.
- **State:** `claude/debrief-page` merged to `main` 12-20 evening (his OK) and the release build published from it;
  pushed (his OK). 794 tests pass, 12 skipped. Done today:
  A1 to A5, B1 to B4, C0, C1, C2, C4 (levels only), C7, D6, D7, E1 to E8. Another session worked on the Track tab on
  the same branch the same evening (93d17ce). Untracked `dotnet-tools.json`, `no_tokens.md`, `scratch.gs`: leave them.
- **races.db is builder 9:** rebuilt on a copy and swapped in (his old one kept as `history/races.db.before-v9`).
- **Built this evening:** rain bands moved to the overlays' tiers from his source (in the [brief](brief.md)); the fuel
  window ("Fuel window open, box by lap 30") and how early he can box ("You can box up to 11 laps early", his wording:
  "spare" sounded like too much fuel), with error bars on the burn (highest and lowest of his last 5 laps, the minimum
  said), Strategy math section 11; the tyre call at his levels (slicks wrong from moderately wet, wets at very lightly
  wet or drier, lightly wet the crossover), both settings shown by iRacing's names.
- **Open, his call (parked, he was tired):** the 12-09 Red Bull Ring F4 race had wets right at very lightly wet ("it was
  wets for that f4 race"), against today's levels; ideas in the backlog under the wet tyre call. Also there: on the grid
  the tyre call says "box" where it should say "consider setting".
- **His notes on `main`'s debrief (7a74eb8, 14:27) aren't in the branch's copy:** under C7 (built since), D1 cold tyres
  ("just on pit exit, and maybe on the next two spot calls as well, so 3 times total") and D5 (race milestones, or
  reminders for the next stop). Copied into the branch's copy word for word (2057ee8, his ask), which the merge kept.
- **Next:** C3 (drys at the right time; his add: the track goes dry before the fuel window, "stay out N more laps to the
  fuel window", needs the time lost on the wrong tyres), C4's once per tyre choice, C5, C6 (his notes, one at a time),
  C8, D1 to D5. D2 needs its math signed off.
- **Before he relies on it:** human test "Pit stop, end to end" (he'll run it before Tuesday) (the grid plan line, the window, leaving the box). The
  release build is this merge.
- **Still open from the morning:** the strategy stop labels (backlog; redo the mockup he liked), tyres by time lost;
  update this PC's .NET SDK (his call); CI not checked (no `gh` on this PC).
- **Reading the recording:** it's compressed in the archive and no longer in `recordings/`. Unpack it to a scratch folder
  (2.2 GB). One line per frame, about 10 a second; a stray line doesn't parse, so skip those.

**Handoff, 12-20 07:05, next build: say when the plan doesn't fit the race:** his words: "notice
how you're warning of app behavior, the app should make this obvious ... HEY YOUR SAVED PLAN IS DIFFERENT THAN YOUR
CURRENT SESSION". I had warned him in chat that the Glen race (2 h 40) would quietly use his 12-16 90 min plan.
- **Today's behaviour:** `SavedRacePlan.For` (Settings.cs) takes the plan of the race's length, else his last-picked plan
  of any length; `Pipeline.Handle` uses it for the grid call, the qualifying countdown and the live fill. Nothing says
  the length differs, on the grid or in the Briefing.
- **To build:** the Briefing shows it when the session's race is on screen and no plan has its length; the grid call
  says it with its fix (in the car he can't save a plan). Backlog item "Say when the plan doesn't fit the race".
- **Ask him first:** on a mismatch, does the grid keep using his pick (and say so), or plan from the fuel in the car
  (and say so)? Then the wording, checked for mishearing.
- **Lesson (mine):** a warning I give him about how the app behaves is a gap in the app; put it in the backlog then.
- Also open, below: this PC's .NET SDK update after the race (his call: keep up with CI, don't pin).

**Handoff, 12-20 06:55, sections per track:** `claude/sections` merged to `main` (his OK) and
published 06:53. races.db is at **builder 8**, rebuilt on a copy and swapped in (his old one `history/races.db.before-v8`).
He races the Glen at 8:00 (2 h 40, Merc GT3): he must save a 160 min plan in the Briefing, or the grid uses the 12-16
90 min Classic Boot plan (stops 24 and 48).
- **Built (his, 12-20):** one set of sections per track, his (Track tab, Edit sections, like turns) or Soma's picks
  from every session there summed (Ricard: 449, 1148, 2721, 3694, 4593, 5092 m; Glen Classic Boot 7 sections from 10
  sessions). Per track, not per car (his call; he puts per car at 20 %: it needs no rebuild, the crossings don't
  depend on the cuts). **Timing lines every 25 m** (his: braking boards are 50 m apart), not 200 a lap; the section
  rules in metres (ends within 50 m one place; braking 50 m back to 150 m on). races.db keeps `section_marks` and his
  `lap_lines`; the Debrief times the track's sections from them, so moving a cut never reads recordings again.
- **Moved by the 25 m lines:** pit loss stretches. Glen Classic Boot drive-through (his 10 green stops) 22.79 s, was
  23.17 s over 9.
- **Sweep (his question: "did we do a sweep for this bug?"):** a panel save dropped his sections (test caught it);
  an older build dropped any setting it didn't know on its next save (now kept as it was: `SomaSettings.Unknown`); the
  PC-only tests opened his real races.db and the schema's DROP TABLE removed last night's section tables from it (now
  they read one copy a run, `Recordings.RaceDb()`, and opening the db never drops anything).
- **Unseen by eye:** the Track tab's sections editor and the Debrief's Sections table. Ask him to look.
- **Noted, not fixed:** the call windows and track maps split the lap into 400 regardless of length (14 m at Ricard,
  63 m at the 24h), the same kind of inconsistency the timing lines had.
- **Still open from 12-19:** the warm-up filter (Ricard tyre falloff reads -0.091), the fuel cost (Soma 0.012 vs his
  0.008 by hand).
- **CI (06:58):** red from b61aaca to 04e2e24 (CA2026 on CI's newer .NET SDK; this PC's 10.0.404 doesn't have the rule).
  Fixed on `claude/ci-fix`, merged (his OK), green, published 06:58. **His call:** don't pin the SDK ("perhaps it's a
  good thing we were made aware of a newer version"); update this PC's .NET 10 SDK to the newest after the race, then
  rebuild all for new analyzer findings and add "keep the SDK current with CI" to wiki/running.md. Not done yet: ask.

**Handoff, 12-19 23:30, sections built (read this one first):** his folder is on `claude/sections` (30cab4f, not
merged; the release is still `main`, 23:05). races.db rebuilt at builder 7 on a copy and swapped in (old one
`history/races.db.before-v7`); 97 recordings in 194 s. Sections are cut a line before the earliest braking at the end
of a 4 s flat-out run he makes on half his laps or more, never at the line; his time through each is stored per lap.
The Debrief has a Sections table: each run's windows (median lap and each section's median, + the slow margin) and
his times, over-window ones marked. Tonight's Ricard session: 459-1148, -2727, -3875, -4622, -5110, then across the
line to 459 (the map he approved, but T10-T11 starts at T10 itself: he lifted there tonight). **For his morning
look:** the table on screen (unseen by anyone), and sections vary by session (12-18 Ricard cut at 3674/4076/5081 m),
so comparing sessions needs one set per track: his call how (his approved set, or the most common).

**Handoff, 12-19 23:20, calls and hats (docs only; the Ricard handoff below is the code state):**
- **Next, his pick tomorrow:** the new calls (practice fuel suite, places on track by turn number); the pace calls
  question (mission.md, his sheet notes: does the strategist pass on, change or hold "faster than the car ahead").
- **Sheet:** turn numbers isn't on his calls-by-hat sheet yet; ask him which hat (engineer for proof, coach for teaching).

**Handoff, 12-19 23:15, Ricard prep, night (read this one first):**
- **State:** everything merged to `main` (ec6c28f, his OK) and published 23:05: race plan picker, road fuel margin
  (his panel: 0.7 L), grid plan from the fuel in the car, pit loss between braking points, parallel rebuild, turn
  numbers on the first out lap, run plans (fuel weight, tyre falloff) in the briefing, leave-by on each plan, pit-road
  blips under 3 s aren't stops (builder 6; db swapped in, his old ones `history/races.db.before-v5`/`-v6`), strategies
  run as the box call with fuel at green/each stop/flag, Formation input, one input grid, panel fields as sentences,
  stint times, tank reach beside Tank. Open branch: only `claude/setup-brief` (12-15). Another session left
  `docs/wiki/mission.md` uncommitted (the hats sheet link); carried across merges, untouched.
- **His first fuel plan** (`20261219-205025`, Ricard test drive): 85 L (95 put the front too low), 22 L, 85 L. By
  hand (laps 3-5, 14-15, 19-20, spin laps out): **0.008 s a lap per kg** (sections 0.007); heavy runs 122.93 and
  122.96, light 122.53, 49 kg. The Glen 12-15 suggested 0.01. Soma's row says 0.012 Thin: it counts his warm-up laps
  and the worn laps 6-8. The T7-T8 straight: light 0.065 s quicker, +1.3 km/h out of T7, +0.8 km/h top. He felt the
  light car loose (rear ride height up), a spin at T12; tyre wear from lap 7 of a stint.
- **Wrong number to fix:** Tyre falloff at Ricard reads -0.091 s a lap per lap (warm-up laps inside the 2 % window).
  His call: keep warm-up laps, filter by pace; 2 % is 2.5 s at Ricard and the warm-ups were 1 % off, so the window
  needs about 0.8 %, or a window per section (a warm-up is slow everywhere, a mistake in one section). Decide with the
  Debrief showing both windows.
- **Sections** (Ricard map, scratch `ricard_sections.png`; the app's maps are right, only that plot was y-flipped):
  T1-T2 0-1149 m, T3-T7 -2736, T8-T9 -3746, T10-T11 -4603, T12-T13 -5091, T14-T15 to the line. **His rule, agreed
  23:30: cut only at braking points, never at the line** ("for timing's sake, no matter where the line is, it's still
  once a lap"): T14-T15 runs across the line to just before T1's braking (about 460 m), and T1-T2 starts there. A
  lap's sections still cover the track once (a theoretical best still adds up), not iRacing's line-to-line lap; the
  wrapping section is listed with the lap it starts in; an in-lap's cut section and the out lap don't count.
- **Next, his asks:** (1) sections in Soma (generated per track, his turns' names) and in the Debrief with section
  times and the 2 % windows for laps and sections (builder bump: rebuild a copy, swap in); (2) the warm-up filter
  above; (3) the backlog items below.
- **Truck race** after: qualified P2, finished P3, 0x.

**Handoff, 12-19 18:30, Ricard prep (read this one first):**
- **State:** his folder is on `claude/race-plan-picker` (3b65f15), on top of `claude/live-pages` (the other session's,
  untested by him). None merged. The release (`publish/working`) is this branch, published 18:29. races.db is already
  rebuilt at builder version 5 (his old one: `history/races.db.before-v5`), so Soma won't rebuild on start.
- **Built today (his designs):** race plan picker (a plan per race length; the grid uses the race's length, else his
  pick; no expiry); road fuel margin 1.0 L (a setting beside the oval one; he stutters at 0.3 to 0.4 L); the plan said
  as he gets in the car on the grid, and with none saved, Full tanks from the fuel in the car (Save a stop left out until
  measured); pit loss between braking points; recordings read in parallel (17 min to 5.6 for a rebuild).
- **Pit stop human test passed** at Ricard (`20261219-171513`): Soma's 26 L won over autofill; under Runs.
- **Practice debrief idea** (his): show time on the table by turn, sections cut where long flat-out runs end; Ricard
  numbers in the backlog (2:02.65 best, 2:02.04 from his own best corners; T3-T7 and T8-T9 most).
- **Before Tuesday's Ricard race:** tyre life is still 30 % on his panel (back to 150 %); save Tuesday's plan in the
  briefing with its length; look at the picker and the grid plan in Soma Dev (unseen by him).

**Handoff, 12-19 18:10, live pages (read this one first):**
- **State:** main 8655de2 = the release (published 18:03); his folder on main. 651 tests pass, 12 skipped, goldens unchanged.
  The other session's worktree `soma-plans` (`claude/race-plan-picker`, uncommitted edits) is built on an earlier commit
  of today's work: merge main into it before it lands.
- **Next, his pick for another day:** a test audit. Why 12 tests skip on this PC (golden recordings archived?), coverage,
  then mutation testing (Stryker.NET) on Soma.Core when he isn't driving; bring him the list of tests that catch nothing.
- **Watch:** a race pit stop shouldn't read (no `recording read into races.db` in the log in the box); after the race,
  getting out of the car should.

**Handoff, 12-18 late, settings guards (read this one first, then the Monza one below):**
- **State:** all merged to `main` (7c9bb04, his OK): incident rate, incident count, fuel short, settings guards. His
  folder is on `main`; the release (`publish/working`) is main, published Soma closed. 645 tests pass, goldens unchanged.
  The fuel human test below still stands before he relies on the fuel changes.
- **What:** he asked how a panel value gets to the code and whether any of it is gross. Two hand-kept lists could
  fail quietly: the copy from settings to Core (now `Pipeline.ApplyTuning`) and the fields a panel save keeps from
  the briefing (now `WebUi.FromPage`). Each has a test now, seen failing; a third test checks the panel's min and
  max are the server's clamp. It found the spotter's three holds clamped wider on the server; now the panel's
  (his values inside). The path is in the wiki: How the code works, "From the panel to a call".
- **No drive needed:** what Soma says didn't change.

**Handoff, 12-18 night, after Monza (read this one first):**
- **State:** his folder is on `claude/fuel-short` (1d59f62), on top of `claude/incident-count` (cb86b89) on top of
  `claude/incident-rate` (2896200); none merged, his call. The release (`publish/working`) is fuel-short, published
  after the last commit. 640 tests pass; goldens updated and read line by line; Monza `20261218-201254` added.
- **Before he relies on the fuel changes:** the human test "Pit stop, end to end", once with iRacing's fuel autofill on
  (does Soma's fill or autofill's win). The box call now sets the service without a saved plan.
- **Wording placeholders, his to change:** "cutting it close, N litres spare / short, save N a lap"; "If the leader's 0.3
  a lap quicker, it's one more lap, and you're short". **My defaults, his to confirm:** the leader's border 0.5 s a lap;
  the oval box margin 1.1 laps.
- **Next, his pick:** the briefing refresh (backlog, top of Bugs: live laps into the briefing, look the priors up after
  the startup import); write the hats from his sheet into the mission page; the strategist (defending: where "defend"
  turns into "let them go" is open).

**Handoff, 12-15 22:15, the Glen race gone through (read this one first):**
- **He finished P21 of 37 GT3s.** Race page: https://claude.ai/artifact/Qsx1x3hi4AJW8N8waAMqDc (private; trace, losses, tyres, what-if).
  Strategy deep dive is for another time, his words. Its questions: one stop on 3% saving, the splash, tyres against their cost.
- **Merged (his OK), none of it heard live:** "Safe to rejoin" needs 6 s and stands to 4 s; "Wait" stops once he's driving on;
  no places for other classes there; "P26 behind is faster"; a GTP is "a prototype"; repeated lines rendered ahead, "Box, box"
  too; tyre age resets on tyres done in the box (iRacing's set count stayed at 1).
- **Watch:** with 6 s, short ovals may rarely hear "Safe" (Southern National's 5.6 s opening isn't called now).
- **Next bug:** last-lap passes that aren't (backlog, top of Bugs). Also in the backlog: reading who took tyres.
- **OBS, his first stream:** the encoder skipped 96.9% of frames (NVENC 40 ms a frame, 16.7 allowed; drawing fine). OBS wasn't
  run as admin, so it got no GPU priority. To try: run as admin, preset P3, multipass off. Not Soma's recording (0.2 MB/s).

**Handoff, 12-15 21:50, after the league race:**
- **State:** the release = Soma Dev = main's code at e163eb5 (published 18:28); only notes and backlog since. 583 tests
  pass. His folder is on `main`, up to date. **The BWRL Glen race was run on the release and recorded** to the checkered
  flag (21:41): `recordings/20261215-193922` (raw until that Soma closes, then the archive), log
  `logs/20261215-193920.log`; practice is `20261215-183357`. Nobody has gone through it yet, and he hasn't said how it went.
- **From the race's log, read only, not looked into:** plan "2 stops, laps 24 and 48"; 20:14 "Short 6 laps on fuel, one
  stop does it"; 20:30 "Box this lap to stay ahead of the leader, fuel only, add 37 litres", "Box, box" 20:31, no stop
  logged; 20:52 "4 tyres, add 80 litres", stopped 20:54; 20:55 "Short 2 laps on fuel"; 21:02 "The leader will catch you
  this lap. Box this lap, 4 tyres, add 13 litres", stopped 21:04 for 13 L **without tyres**, 10 minutes after the last stop;
  then "Fuel to the end, 1 lap spare". "Box in 5" took 0 ms (rendered ahead, works); **"Box, box" still took 1.05 s**: it
  isn't in `CountdownPhrases`.
- **Built today, tested before the race:** page motion and the trace tooltip; laps left at his own pace until
  the leader is done; one stop or more; optional repair in minutes; countdowns rendered ahead; "Next car is a GTP" only
  when its laps are slower; pit lane from his own stops once he has 3 (29 s at the Glen, not 49); stop ticks aligned.
- **First next session:** ask how it went and what sounded wrong. Then in the recording: the lines above; laps left and the
  fuel calls with GTPs ahead; the litres set at the stop; the countdown's timing; the second "Green" (his margin is 35 km/h, up from 15) against
  when the GT3 leader went; the safety car (the 12-13 open questions in [league-brief](league-brief.md)).
- **Then, his asks:** (1) **pit rules** (backlog: iRacing's four kinds, `AltAssetTag` in the session YAML), (2) **a faster
  car coming in practice** (backlog; the rule and wording need his OK).
- **Waiting on his call:** merge `claude/setup-brief` (a document only). Add to it first: the T6 spin was on entry, off
  throttle, so its changes for rotation (softer front bar, rear up) make that worse; preload and rear rebound are the
  cures, from the manual and learnsetup.gitbook.io. The Mechanic's first check needs no driving: how fast he builds brake
  pressure in each big stop (backlog).
- **Ways of working, from today:** Soma Dev must refresh with every change (pull his folder after a merge); hold back
  only while Soma is recording, or for untested code that touches his files. Low on tokens this week: keep it small.
- **Watch:** replay a fix on the race it came from before merging. Today's first laps-left fix passed its tests and was
  wrong once he was laps down; the replay showed it.

**Handoff, 12-15 17:40:** main a2fd481 = the release (published 17:38, his OK), before tonight's BWRL race. From his 45 min
official race at the Glen (`20261215-164751`; hit on lap 4, crashed out on lap 8):
- **Laps left** = the laps he drives until the leader is done, at his pace. It gave a GT3 the GTPs' laps (28, not 24), and
  took off laps he was down, which don't shorten his race. The box call and the pit fuel use it.
- **One stop** = the fuel in the car and then a full tank (it asked a full tank alone to cover the race).
- Optional repair over 2 minutes is said in minutes. Countdown lines are rendered ahead (each came 0.75 s late).
- "Next car is a GTP" only when its last green lap is slower than his typical one (replaces any other class closing).
- **Not yet driven:** all of it; replayed on that race only. Listen for the countdown's timing at a real stop.
- **Flaky once:** `AFileHeldOpenKeepsTheWholeRawCopyUntilTheNextTry` failed in one full run of three, 8 of 8 alone; cause
  not found (message not kept). The archiver deletes raw copies: look if it happens again.
- An official split start says "Green" twice a second apart (iRacing's for his split, then his class leader going).
- **Setup brief** on `claude/setup-brief`, not merged (his call). After it was written: the lap 8 spin at T6 was on entry, off
  throttle, 6 km/h or more faster in; the slide grew as the brake came off, so not a rear lockup. His changes for
  rotation would make that worse. A second source agrees on the cures (preload, rear rebound): learnsetup.gitbook.io.

**Handoff, 12-15 16:40:** main 7d98f31 = the release (published 16:39): plus the race trace tooltip fix (his
screenshot: the entrances' fill `both` trapped the fixed tooltip in its box; now `backwards`, and a page test). Not yet
seen on his real chart. Soma Dev was open, so it was merged and published from a worktree: **his repo folder is behind
origin/main, pull it** once Soma Dev is closed. His Glen Classic Boot setup (12-14 18:19 recording): iRacing's
`medium_downforce_sprint.sto`, modified, 12 L in it from the pit test. Session YAML `CarSetup` holds the whole setup.

**Handoff, 12-15 08:27:** main 4e91c4c = the release (published 08:26): 12-14 night's plus the motion. Race tonight,
BWRL Glen: the 12-14 19:26 handoff's race-day steps stand. He looks at the motion next time Soma opens.

**Handoff, 12-14 night:** main 1c158ca = the release (published after 19:26, his OK): plus pace carried through the
event (practice/qualifying pace until race laps, like with like), pit exit's clock stored per stop (new stops; the
Glen's past exits need a races.db rebuild, his OK), races against AI out of pace/races/qualifying/history (test drives
stay; the Glen Merc: 32 -> 22 laps, races here 2 -> 0). Untested live.

**Handoff, 12-14 19:26:** main 946d4bc = the release (published 19:24); his repo on `claude/settings-panel` (same code).
Race tomorrow 12-15, BWRL Glen: Save race plan on race day (qualifying Minutes 20, Ends at 10:00, Last lap finishes,
Run 6 → leave by 19:12; race Minutes 90; the GTP lap if known). **Pit stop human test to run again** (AI race, 12 L,
a set lasts 30 %, autofuel off): the service set and "Box, box" are fixed but undriven. Backlog top: theoretical best,
presets, qualifying pack + "clear by" + time left to his window, tyre time per car, replays without races.db.

**Handoff, 12-14 09:31:** `claude/settings-panel` waits on his merge (then publish, Soma closed). His repo is on that
branch, so Soma Dev shows the panel; the Stream Deck release build is still 12-13 20:38. Race Tuesday 12-15.

**Handoff, 12-13 20:38:** `claude/lead-lap-box` merged to main (his OK, 4dfaffe, with the road-course caution change:
the caution strategy call is ovals only) and published 20:38; his repo on main. The race is Tuesday 12-15. Then the 12-15 recording answers: the GT3 start, the safety car, the box call live, the
auto-set. Backlog: the strategy dial, fuel weight and tyre falloff, where each call is said.

**Handoff, 12-13 14:13:** main = split start merged (2d20edf). The invalid-lap fix waits on his OK to merge and publish
(branch above, worktree `soma-quali`). He's finding a multiclass race to record.

**Handoff, 12-12 20:55:** main = everything tonight, published 20:54; his repo on main. Next he named: road course work
when week 13 ends and the GT3 series are back. Open, his to design: ghost cars at the source (his idea: time since each
car's last report; a server switch resets the clock); the pit-entry call under caution (measure first: seconds between
the cars ahead reaching pit entry and him; pit entry per track); tyre falloff measured live for box-or-stay-out; a box
call buried in a burst (Charlotte: 2 s after "5 laps to go"); the roles idea; the practice programme. Worktree
`iracing-soma-work` is on `claude/replay-early-frames` (merged; can go); `claude/briefing-live` can go.

**Handoff, 12-11 23:27:** his repo on `claude/briefing` (dev build, everything tonight); `claude/briefing-live` is the
same commit (can go). Main = strategy + qualifying, published 20:57; the briefing isn't in the release build until he
merges `claude/briefing`. **Queued (his):** (1) session details per track and car ("4 sessions": by type, and a
Sessions row with its data); (2) **qualifying bug**: a lap with an off-track called P1 (iRacing threw it out; he was
about P4): a failing test from tonight's qualifying recording first; (3) **race debrief** at his checkered: finish,
the iRating line, incidents as a rate per corner (safety rating is per corner; check whether iRacing gives corners per
lap); his paused questions: "good job" or not, the grid gain, the iRating number. Then his proper look at the briefing,
the VIR 4 h rules once the event opens (12-18/19).

**Handoff, 12-11 18:52:** his repo is on `claude/briefing` (dev build), main = strategy and qualifying merged but
**not published** (Soma was running). His to do: test the briefing tab (after the races.db rebuild at version 4),
then merge `claude/briefing`. Then publish, Soma closed, and set "Launch" in settings.json from 2.5 to 2.1 (his OK).
Open: the live leave-the-pits countdown on the per-car launch; a series filter for per-car numbers; the track map in
the briefing; the stint planner (VIR 4 h).

**Handoff, 12-10 21:35:** main = everything, published; his repo on main. His to go through: the formula page
(strategy-math ? items), the race briefing mock, and his "what he knows" / milestone race update ideas (backlog).
Then the briefing build. Open: iRating through pit cycles (paused). Worktree `iracing-soma-work` can stay; its
`recordings` is a junction to his (remove the junction with `rmdir`, never a recursive delete).

**Handoff, 12-10 16:17 (from a hub session; he's home, reopening here):**

- **State.** `main` = the C# Soma (merged today). `claude/race-db` = the race database + today's backlog and
  strategy-math edits, pushed, **not merged** (his call). 296 tests pass on it. The release build
  (`publish/working`) predates both: publish after a merge, Soma closed. `history/races.db` is built locally
  (builder version 2, all 21 recordings).
- **He's looking at:** the fuel saving report, https://claude.ai/artifact/3LmnPj3guhfpAA8cjeBWi2 (his green laps:
  fuel per lap vs lap time per track, close-car-at-the-line table, the database's tables). Data made by a scratch
  script from races.db; nobody had opened it in a browser yet, so check it rendered when he says.
- **Read first:** [wiki/strategy-math.md](wiki/strategy-math.md) (his race goals: finish, beat the iRating line,
  then time; each **?** awaits his sign-off) and [wiki/race-database.md](wiki/race-database.md) (on the race-db
  branch). Backlog items from today, all on race-db: pre-race readiness, priority reminder, pit margin, track and
  car memory (built), app split Prep / Live / Calls, a car ahead goes off, straights as call windows (timing:
  once the wheel straightens, lines rendered ahead), every call carries its fix (fuel first), pit loss measured on
  purpose, proximity per lap (his refinement: cars ahead = traffic, cars behind only = chosen saving; keep the gap
  signed).
- **Open threads, his to decide:** merge race-db; the **?** items; the "went off" window (10 s suggested) and when
  it's said; pit-test and fuel-save-test designs (measure on purpose in practice).
- **Likely next:** his read of the fuel report and the database numbers, then proximity per lap (builder version 3)
  and/or the Prep page mockup with real data. Fuel-call fix needs measured pit loss + the fuel-save test first.
- **Watch:** do the session start in full before anything (pull, these notes in full, CODING.md); it was skipped
  again today. A count lower than expected is a failure until explained (the version-2 rebuild said "read 1").

**12-10:** his review of the race database numbers (wiki page), then the Prep page mockup with real data; sign-off
on the **?** items in strategy-math.md; merge `claude/race-db` (his call). The release build predates the merge.

**12-09:** answered and built (incident kinds, management phase, fastest behind, radio calls). Open:
hold / repeat (paused, his call); a third spot on long tracks; CLAUDE.md's Check line still lists the
Python checks (CI is dotnet only); the page changes since 08:24 are unseen by eye (he looks next run).

**12-08 (C#):** open design calls are at the top of the [backlog](backlog.md) (passed milestones,
laps-left estimate, join-fact timing, facts per session type). Next facts he named: session timing
calls, next car ahead after a pass. Everything below is the Python-era plan, kept for history.


**12-06 (hub session):** a friend he races with is building an AI race strategy engineer. **Soma is parked**
until he sees what that covers; then decide what to build, and whether he or Claude builds it (Soma was his
last human-paced project, for tool and for skill).
**TTS: switch Piper → Kokoro, decided 12-06** ("sounds miles better"), not done yet. Bench
[bench/tts_ab.py](../bench/tts_ab.py) (`uv run --with kokoro-onnx bench/tts_ab.py [--play]`; model files in
`voices/` from kokoro-onnx release `model-files-v1.0`). Idle, best of 3: Piper `-low` 20–45 ms per call
(RTF 0.010); Kokoro 230–310 ms short calls, 660–730 ms long (RTF ~0.15); int8 no faster than fp32 here, so
use int8 (smaller). Not yet measured with iRacing running. For the switch: cache fixed phrases (spotter) at
startup; synthesize long calls sentence by sentence. Voices tried: `bf_emma`, `bm_george`, `af_heart`.

**Reordered 10-16:** a week in, no caught-call code yet. The list had polish ahead of the
feature (my ordering). Caught call goes first, against the replay loop as it stands.

0. Pre-sim habit: `uv run pytest`, `uv run mypy`, `uv run ruff check`.
1. His: **caught-call detection**, against the loader/replay loop as is. Redesign + delta test
   done 10-17 (`7d7cc60`). **Speaks 10-18**, calls correct on the 10-16 race. **Spoke live
   10-20.** Flag events done 11-12. Player + session reset 11-17. Session change on
   `SessionNum` or `SubSessionID` 11-22. **Next (11-22):** fix the mypy/ruff hits in his
   uncommitted `test_player.py` and the copy test that can't fail; decide on parking stubs;
   write the milestone check in `Player.handle_frame` (percent first: measured, no estimate;
   then lap, which meets `positions[1]`); green the remaining Player and session-change stubs;
   merge `player_constants` → `main`.
   **Then (11-12):** laps left: measure the finish rule,
   then 2-to-go / 1-to-go calls, then the line report (gap ahead, gap behind, time left).
   Still open: the cause of the 60 s / 7 s catches in `20261020-112829`.
   Old plan, for reference: fix the
   0-laps guard, then a template voice line for the
   delta (load voice once; speaking blocks the loop; decide when it fires). Mini sectors after the line works. Keep it pure (snapshots in, event
   out) so it runs against recordings. Reference once he has his own:
   `git show 282c4a7:irsdk/irsdk_lapTiming/lapTiming.cpp`, `processLapInfo` (line crossing
   from `CarIdxLapDistPct` wrap).
2. His: explore the recording as (1) needs it. Open: `CarIdxPosition` on the grid before green,
   what `CarIdxF2Time` holds, YAML `ClassPosition` base.
3. **Parked until the caught call works** (not blocking it):
   - Live/replay unification: both sources yield `Snapshot`, one `for snapshot in source` loop;
     STOP during reconnect. Matters when running live; shape it from what the detector needs.
   - Verify replay end to end on the real recording (do this when (1) first runs).
   - Ruff leftovers, `possibly-undefined` in mypy config.
   - Recorder `index.json` → `{tick: file}`; gzip; recorder tests (stub in
     `tests/test_recorder.py`: every YAML tick is a frame tick); loader test nits (ticks as
     ordered list to catch dupes, fixture hint `dict[int, ...]`); `ir.disconnect()` on exit.
4. His: function signatures for the question list above, then 5–8 radio-style variants per
   question as `question → expected call` (incl. ambiguous ones → `clarify`). His spec.
5. Mine once (4) exists: router eval harness, 3B vs 8B; score correct call, correct `none`,
   correct `clarify` separately.
6. His: first projection (laps to catch), numbers/facts check.
