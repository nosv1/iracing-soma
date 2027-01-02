# Session notes

Claude's notes for this repo. Cross-project context lives in the hub:
[nosv1/nosv1](https://github.com/nosv1/nosv1).

Entries a week old or older are in [notes-archive.md](notes-archive.md) (his, 12-28): moved there at sign-off,
searched when needed, not read at session start.

## Where things stand

### 2026-12-28 (evening): a sortable mutation table (tooling, his ask)

- **His ask:** "can't sort mutation report by column". Stryker's HTML viewer has no column sort, so there's nothing to turn on.
- **Built:** `logs/mutation/sortable.py <mutation-report.json>` writes `files.html` next to the report: one row per file (score,
  valid, killed, timeout, survived, no coverage, compile error, ignored), click a header to sort, a click again flips it; file
  names link into the report. Made for `logs/mutation/2026-12-28/`. `logs/` is gitignored, so it isn't in the repo. Unseen by me
  in the browser: if the links open the front page, the paths need fixing.

## Next

**Handoff, 01-02 morning, road trip to Baton Rouge (read this one first; his: "fix some bugs and continue on with the mutation
report"; he rode, decided by chat):**
- **On `main`, pushed, published 09:21 from `00d847c`** (his "good to release"; full run 1734): test drives are practice
  (iRacing's "Offline Testing" is its own type, every practice gate reads `SessionTypes.IsPractice`; the PB call there, and alone
  in the session a best is "Personal best", his pick); "Box this lap or you run out next lap" in practice and test drives (his
  12-19 wording, no service his call today, the session's clock for the finish), "Box, box" after it outside races; a car
  appearing in its stall is no longer a pit entry (Ricard practice learned 0.013 for 0.93; every track, and race starts too);
  the Debrief's Incidents tile from the session's count; the pit wall's stop colours in the column's hover (debrief A6).
- **Tests only, merged after** (the last `3764111`, full run 1801; no behaviour change, not published). Mutation, each file run
  alone: the Briefing 74.4 to 78.9 %, the call queue 58.1 to 76.2 %, `CarTrack` 39.1 to 70.4 %, `Sections` 57.7 to 78.9 %,
  `RaceLogBuilder` 22.9 to 50.5 % (new test files for each; results and what's left on Bugs and debt, Mutation testing's holes).
  Next by count: `RaceLogParts`.
- **Found on the way:** four telemetry names read as literal strings, two missing from `IrsdkVars`, so every cut lost
  iRacing's lap times and the declared-wet flag (now one place, `IrsdkVarsTests` fails on a literal); comments saying the
  caution bits never show were stale (every race cut has them). **Cut from the archive (his OK):** `motegi_green_minute`; the
  trim tool takes a tick window across sessions now.
- **Fuel research (his question), on the Fuel page:** practice pooled into stint 1's burn helps (Practice in stint 1's burn,
  parked, his call); litres a lap edges litres a minute by about 0.1 % (a lap's fuel doesn't follow its time: correlation 0.01).
  **His rule, 01-02:** litres a lap where the limit is laps (the box, a stint's end, a lap race), litres a minute where it's
  time (a timed race's clock, the spare, cautions); in Fuel rate by race type, its own branch (the goldens move).
  `tools/predictors.py practice` is new.
- **Human test before he relies on it:** Box for fuel in practice (a test drive run low), under Next.
- **Left in his folder, untracked or not mine:** `tools/schedule-import.py`, `dotnet-tools.json`, `no_tokens.md`, `scratch.gs`, and
  the tests' regenerated `turns.json`, `oval-places.json` (line endings), `scores/pit-window.txt`. Branch `claude/briefing-holes`
  is merged; `claude/trip-bugs` too.
- **My misses (later):** a build during a full run again (locked DLL, the run unharmed); a Charlotte scan with the wrong pace
  car that looked like a races.db bug until the race was rebuilt; two fixture checks on premises I hadn't read (a cut without
  the flags, a cut with no full run).
- **My misses:** the Debrief backlog's case (the Glen 12-15) was a second recording of one server the Debrief doesn't list; my
  first test used it and failed, the real case is 12-08's second lone qualifying. My first pit-entry fix also dropped cars back
  from a one-frame blip (the 12-18 golden caught it). A wait loop read the last run's log (the new one wasn't made yet): wait on
  the path the script prints.

**Handoff, 01-01 late night, the Motegi 160 race and what it found (read this one first; his: "release it, ending session"):**
- **On `main`, pushed, published 23:48 from `21e31eb`** (full runs 1714 and 1715, the fast tier after the page changes): the
  briefing's Fastest class box fills itself (the session's latest best of the fastest class + 2 %, a setting; n/a with one class or
  no lap; the real best and the percent beside it); answers never thrown away (their own queue, no give-up) and no engineer line's
  5 s wait counts its own voice's line before it (83 lines dropped so in 12 days, "Box in 5" twice); the Ask tab's Heard this run
  (every question, the misses first, ▶ and Add to); the pit wall's fill is the service Soma set (`Player.ServiceShown`; it flipped
  85 / 82 into the pits), Lap and Left in its header, spare fuel green; a watch restart opens no window (11 windows piled up);
  `tools/predictors.py` (pace and fuel predictors against races.db), `tools/test-window.ps1` (the tests in a minimized terminal
  with a progress bar; his ask).
- **His race** (`20270101-200252`, Motegi 160 min, 49 cars): P2 of 36 in class from P3, 8.4 s behind Cox, 18x (1x from the limit),
  about +98. [Debrief](debriefs/motegi-160-2027-01-01.md): led to lap 20; the lap 20 moment 7 s, the cold-tyre spin at pit exit 7 s,
  stop 2 4.4 s (4.2 s of optional repair left undone, the light on to the flag); his pace matched or beat Cox's every stint.
- **His Ask requests, added through Soma:** car behind, p# update (A place), incidents; "rating" on rating update.
- **Open, his (in the debrief):** the cold tyres line (what it tells him to do; the spin again after Road America); say the damage
  light and unfinished repairs (the FGR session's backlog entry, Pit stops); a call for the corner he keeps running wide at (turns
  11 and 9); the pit wall's stop colours in the column's hover; "Already asks for" to say which request has the phrase.
- **Analysis (chat, the FGR comparison):** the typical lap misses his next lap by 0.19 s typically (78 % within 0.5 s); FGR's
  median of 5 is the same; best 3 of 5 leans 0.14 s fast. Fuel: Soma's burn leans +0.3 %, FGR's mean-of-6-top-dropped +0.8 % (runs
  short), the box window's highest-of-5 −2.3 % (safe).
- **Unseen by me:** every page change tonight (the Heard list, the Fastest class note, the pit wall header and fuel bar): the
  release Soma had the port all night.
- **My misses:** 11 Soma settings windows opened by my edits while his release Soma ran; a build started during a test run (locked
  DLLs); the test window's log in UTF-16 at first; I said he finished the optional repair (iRacing zeroes the counter as the car
  leaves; the FGR session caught it); the FGR session's commits landed on my branch (we shared the folder).

**Handoff, 01-01 night, FGR compared with Soma (the FGR session; his: "compare and understand why the numbers are decided
differently ... that'll be my contribution"):**
- **FGR** is Fin's private repo (FinalGenesisRacing/fgr, cloned at `C:\Users\chris\fgr`): a SimHub plugin with a race team,
  Paige (strategy), Wyatt (engineer), Gemma (spotter). He's "Amos" there, credited for Soma's pit exit, corners/track map and
  planner ideas. His call: not collaborating on it (friction, and Fin decides there); FGR's code is read and run locally, never
  copied into Soma.
- **Built, outside the repo:** `C:\Users\chris\soma-fgr` (README): `SomaToFgr.exe` turns a recording into an FGR capture, and FGR's own
  `FGRStrategyTests.exe --replay / --team / --pitexit` runs on it. Replayed Motegi 12-29 and Chicagoland 12-30. Also
  `fgr-strategy-math.md` (FGR's math laid out like ours) and the report for Fin, artifact "Paige and Soma compared"
  (https://claude.ai/artifact/LGG1M2L87C97d22CnxNPKU, private until he shares it). Same method for lap pace (median of 5); the
  spotters matched (46 of 47 side calls within 3 s).
- **Filed:** Pit stops, "Damage from the dash light" (EngineWarnings 0x80/0x100; Paige calls it while driving). Cases: 12-29 race
  and tonight's Motegi (`20270101-200252`): the light came on with no incident, and stayed on because he left with 4.2 s of
  optional repair undone (0 on the counter is iRacing's exit reset). Noted there: the repair counter ran at about 0.7 s a second,
  a possible PitLeave twin, one stop only.
- **Open, his:**
  - Was Motegi 12-29 a split start? Soma's "Green" came 15 s after iRacing's (the ClassStart rule).
  - The grid plan doesn't count another class's leader (strategy-math §4): at Motegi both engineers planned two stops and moved to one
    once the GTP's pace came in (Paige lap 4, Soma 14:18). Backlog it? Asked, no answer yet.
  - An accuracy scorecard from recordings (each numbered call against what happened): which call first, and what counts as right.
  - Whether and how to send the report to Fin.
- **My misses:** the report first claimed Paige "said one stop from the grid, one stop was right" (her live plan said two), a 42.9 s
  median caused by his stops (the field's), 3.19 L a lap from the wrong race, blue flags and green as Paige ahead (his design
  choices). All fixed after he caught the first; memory `claims-trace-to-numbers`. Backlog commits first landed on another
  session's branch (the shared folder had switched); memory updated: check the branch right before every commit.

**Handoff, 01-01 evening, debris and the sweep (read this one first; his: "release it, sweep the errors"):**
- **On `main`, pushed, published 17:05 from `a82fe65`** (full run 1701): "Debris" once per section (his: "there can be debris in
  multiple corners"; the flag has no place but shows near the debris, so the section he's in; again there after 1.5 laps with no
  flag; his Track tab sections, else Soma's from races.db, `SectionCuts`); Fastest lap as an Ask piece under The race (he turns the
  call off on the Panel); the sweep: a lapped car out of the pits ahead of him is said too (the approach bug's twin in
  `LappedAheadWatch`), one pit-exit time per car (`Car.LeftPitRoadAtS`); no other wait without a limit; the other sounds that cut
  the engineer are the spotter's own calls.
- **Open, his:** the fastest-lap call off (his to tap); the Stream Deck's always-on-top (Elgato's setting).

**Handoff, 01-01 afternoon, the engineer went silent (read this one first; his: "mission critical stuff ... the equivalent of
a rocket blowing up"):**
- **On `main`, pushed, published 15:37 from `8b89778`** (his OK; full run 1694): his Nordschleife race 14:08 on the release build
  went silent after "Remember, cold tyres" at 14:11:21: the engineer's thread sat in one call, the queue dropped every line to the
  flag (his Ask answers too); the spotter and the question pips still played. Every way it can is a Kokoro render that never
  returned; Soma was closed before a stack could be taken (`dotnet-stack` is in the scratchpad now). Now a render has 15 s, then
  the line is given up and Kokoro loaded again; a sentence rendering ahead is waited for 3 s; a line holding the engineer 20 s is
  logged with its step and shown red in the header. Raced 14:57 to 15:14 on it (Motegi): spoke throughout.
- **Also merged:** faster cars out of the pits behind him are called (Motegi: two prototypes left the pits 2 s behind him and
  passed unsaid; the count took only cars first seen beyond its window, a restart rule; now a car out of the pits in the last
  30 s is counted; a broader first try added 25 wrong lapper lines to the goldens and was narrowed); the grid alarm plays
  behind the voice (his: "Engineer should have priority"); Redraw runs during the startup scan (his: "it says the track
  scanner is running"); the search box off the header's rule.
- **Open, his:** then fastest-lap calls and "Debris" (both done in the evening handoff above).
- **My misses:** I didn't take the stack before he restarted Soma (ask first next time: "leave it running"); the first
  approach fix was too broad and only the goldens caught it.

**Handoff, 01-01 (New Year), bugs, the Ask tab, a caution on the key (read this one first; his: "test done, done for now"):**
- **On `main`, pushed, published 12:41 from `0a9f4c2`** (his OK each; last full run 1680 passed): the Motegi checks (A5 to A7) and
  voice requests live (Whisper on 4 threads at the lowest priority), this morning; the car's full tank beside the race's in the Race
  card ("· 25 % of 106 L full", Briefing entry done); the briefing's races one per server (a 19 s rejoin of the finished Nordschleife
  server made a second recording; Talladega 12-25 the same) and "1 race here, too few dry laps" for a race too short to judge the
  leaders (the rule stays, his); the grid alarm from gridding's first second out of the car (his rule after missing the 8:00 grid;
  goldens gained 1487 alarm lines); the Ask tab's cards (one line each, open to edit, drag by the grip on pointer events since the
  browser's drag didn't start from his VR pointer, Copy, an example under every piece), the iRating, Incidents and A place subjects
  ("P3 update", one request that hears the number); "Box, box" at spot 2 on ovals, a choice in its panel (Chicagoland: it came at
  56 % of the lap, he brakes for the pits from 59 %); the in-the-box flag held through a blip (Chicagoland's two stint lines 5 s
  apart, "17 laps" on arriving, came from a one-frame drop at 60 Hz the recording didn't keep).
- **Merged after sign-off (his: "both those branches are good to release"; full run 1689, published 12:42 from `28fa165`, his folder on `main`):**
  `claude/ask-admin` (on `claude/map-redraw`): "Redraw from my best lap" on
  the Track tab (the Nordschleife from his 6:45.082 closes within 9.9 m, against 131 m; not pressed live yet) and each map's lap;
  the Admin subject, "throw caution" firing iRacing chat macro 15 (`!yellow$`, set by him; iRacing counts macros from 0, found
  live by firing 0, 14 and 15 from a script; worked in his AI race 12:20:42).
- **Merged with it:** `claude/load-tools`: `tools/load-watch.ps1` + `load-report.py` (system load in a race), `tools/caution-burn.py
  <stamp>` (caution against green burn, by gear; the 12-30 scratch script made a tool, his: minimize the inconvenience next time).
- **Caution burn measured** (Canadian Tire, Merc, pace speed 96.55 km/h, 4 laps behind the pace car after his formation-lap
  caution): 0.87 to 1.03 L a caution lap against 2.34 L green (about 0.4); litres per km at 80 to 100 km/h: 2nd 0.34, 3rd 0.22,
  4th 0.21 (2nd agrees with Motegi and the Glen). In the Strategy backlog; A4's design is his.
- **The 8:00 Nordschleife race's load:** iRacing 3.2 cores on average, one of its threads flat out in 24 % of samples; Moza Pit
  House 0.7 of a core; VRAM 11.8 GB at peak; Soma 0.4 on average, its voice cores (the last two) full in 4.5 % of samples.
- **Open, his:** how far the window moves before it's said (the stint bug's other half); no grid alarm in AI races (it annoyed
  him there); minimum speeds by section and which lap they're against; "Box, box" on a road course from his braking point;
  "Checkered flag" and the incidents said again when iRacing rejoined a finished server (noted, not on the backlog).
- **Human tests before he relies on them:** Grid alarm (new), the Ask tab row in Question clips, Pit stop end to end ("Box, box"
  at spot 2 on an oval).
- **Left in his folder, untracked:** `tools/schedule-import.py` and `history/schedule.db` (the 2027 S1 schedule, 143 series, 1671
  weeks; 779 rows still off by a wrapped column); the tests' regenerated json.
- **My misses:** "Duplicate" for his "copy"; the browser's drag, untried in VR; a commit made with committer "x" (amended before
  the push); chat macros assumed counted from 1; the 12-30 analysis left as a scratch script and written again.


**Handoff, 12-31 evening, the pit wall made usable (read this one first; his: "all looks good for now"):**
- **Backlog, on main (`09616c7`):** his six notes from the Chicagoland race filed: two bugs (Fuel: the stint length said twice,
  then the window change never said; Pit stops: the box call before the braking for pit entry), tank size beside the car's usual
  (Briefing), consistency over a stint (Driving), and two added to Tyres entries (tyres at the first green stop; left side a
  second faster than right).
- **`claude/pit-wall`**, **merged to main (`1814fc5`, his "release it"; full run 1623 passed) and published 20:04**, all from his use of it today: a synced nudge moves
  the video too; the inputs trace drawn at its own samples and the video clock steadied ("jittery"; I never saw it play, his eyes
  only); a race starts with its session, the formation lap in it (timeline v4; Motegi 5667 frames, 38 s); Follow video keeps a
  session that has no sync point, and counts the grid as the race; the bar redone, his pick of two (one transport row, syncing
  under the video with Wall vs video ±0.1 and ±0.5, the video link in a menu); fuel tiles don't overlap; draggable panels (saved
  per layout, a double-click resets); turn numbers on the map like the Debrief's, a quarter bigger; a purple best lap lines up
  (`1255049`; swept: no other padded highlight in a column); the video's Docked / PiP / Pop out / No video under the video (PiP's box
  now counts the sync bar, so it stays on screen); car makers' marks left of the names in the relative and standings (`makes.js`,
  Simple Icons 16.42.0, CC0; 24x14, each trimmed to its own outline; McLaren's is a wordmark and stays thin); his predicted lap
  under the relative (best clean lap so far + the gap at this point of the track; median miss 1.0 / 0.6 s at a quarter lap,
  0.14 / 0.09 s at 90 %, Motegi / Chicagoland; once a second). Fast tier green at every
  commit, the two pit wall goldens green after the formation change; the full run before the merge green.
- **Not checked:** pop-out mode with the new bar (headless Edge can't open it); Lap ▶ stuck after one jump, seen in headless only.
- **His folder is on `main` now**, the release build published from it (20:04); the pit wall is at Pit wall ↗ in the Stream Deck Soma too.
- **A bug, not on the backlog (Bugs is full at 12, his call what gives):** the release Soma started 17:58 hung after its window
  closed at 17:59: page dead, a core busy, until the 10 min backstop stopped it at 18:09:25, so Soma Dev's starts all said "is
  taken" (`logs/20261231-175852.log`). Next time, before it times out: `dotnet tool install dotnet-stack --tool-path <dir>`,
  then `dotnet-stack report -p <pid>`.
- **Open, mine to check:** Motegi's wall counts 6 stops (one each for 6 cars) though his whole class stopped under the lap 26
  caution; Chicagoland's "Soma: stop" column says "? → L8" for most cars at lap 19.
- **My misses:** I started live Soma on his PC for a screenshot while he was away (it said "Soma ready" and opened its window);
  the formation lap change broke Follow video (the race's point sits at the green, so the grid read as qualifying) and he found
  it, not me; I offered Unsync as the way to fine-tune a sync, and his Unsync deleted Motegi's race point.

**Handoff, 12-30 night (read this one first; his: "lets go ahead and try to finish the things we started (stay in one thread,
don't use agents ... maybe use one agent at a time) ... i talk to you, you talk to it"; he's off to bed):**
- **On `main`, published 18:50 from `0f0b035`:** Motegi A1 to A3 (Race this saves the row's whole plan, so the grid says the
  plan he picked; the same car ahead after a gained place isn't a pass; cars coming go before the engineer and cut him off,
  strings up to 8 rendered ahead). **His action before the next Motegi 90:** Race this again (settings hold the 12-28 plan).
  He raced ARCA at Chicagoland after ([debrief](debriefs/arca-chicagoland-2026-12-30.md): P13 to P7) (`20261230-190827`, `20261230-191349`, archived in big-ovals/arca-chevrolet-ss-hosted).
- **The pit wall** (his design today; backlog App, "Pit wall for watching a race back"): `claude/pit-wall` in his folder
  (`3040fb5`), not merged: his stream video in the page (docked, PiP, pop-out) synced at any speed, Soma's numbers a second at a
  time (timeline cached in `history/pitwall/`), videos and sync points saved per recording (`history/videos.json`), Events
  (click starts 3 s before), typed clocks, "Sync". His: "for the most part pit wall worked well". **His bugs:** the nudge
  buttons don't work; Events say "fuel only" for every driver's stop. **Open, his:** each car's predicted stop (built: its
  last stop + a tank at his burn; or its longest stint so far); mine: show it only once the car has laps of its own.
- **Finished in the main thread after he went to bed (22:20 to 23:00), none merged, each his to OK:**
  - **`claude/pit-wall`** (his folder, `81b8551`): his two bugs (a nudge now says what it did, to the tenth: in a headless run the
    nudges worked, but a tenth showed nothing and a nudge moves the wall, not the video; stops said as guesses, "probably fuel
    only", as the Ask tab says them) and the whole layout pass: inputs (throttle, brake, wheel, gear, km/h, ABS, the last 8 s,
    up to 30 draws a second), the track map with every car, conditions as one line, a reason instead of a big dash, the relative
    full height, the hollow fuel bar, a car gone from the server last with no place, lap times and what happened each lap in
    Events. Timeline v3 (old caches rebuild). Checked on the real Motegi race in a muted headless Edge, docked and not.
  - **`claude/motegi-checks`** (`c88e772`): A5 to A7 plus the A6 fix (a catch left out for a car that spun still counts as a
    catching lap, so "Slowest ahead is P13" at Motegi 4562 stays; test red without it). Every changed transcript line read;
    full run 1572 passed. A4 is his call (the fill counted the cautions as green).
  - **`claude/whisper-live`** (`../iracing-soma-whisper`): the agent's work reviewed and checked: Whisper small.en q8_0 (264 MB,
    SHA-256 checked, fetched once from whisper.cpp's Hugging Face copy; copied into his folder's voices/ so it won't download),
    primed with his phrases, the note word, drivers; notes, "Say again", answers at once or at the call window. His clips: 7 of
    7 Michigan questions matched; 35 Motegi clips heard. **Time per clip on this PC, sim closed: 3.1 s on 2 threads (the
    default), 1.7 s on 4, 0.9 s on 8: his call (the voice threads setting).**
- **Tonight's race, read from its log** (`20261230-191349`): after the caution stop, leaving the box, two lines 5 s apart that
  disagree: 19:44:59 "This stint will be 17 laps, no room to box early", 19:45:04 "This stint will be 26 laps, box up to 8 laps
  early"; then only "Fuel window open, box by lap 34" (19:55:48); "Box this lap" 19:59:26, "Box, box" 19:59:50 (he missed pit
  entry), again 20:00, stopped 20:00:34. Both are bugs for a test from this recording.
- **His notes from tonight's race, to file on the backlog's topic pages first thing:**
  - "exiting box said i could pit early by 14 laps then never got the call that the pit window changed" (check the recording).
  - "i missed the bloody pit entry, box call came too late compared to when i needed to brake for pit entry".
  - "i needed to take tires on first green flag stop given it was close enough to green flag pit and tire age (design
    decision for later)".
  - "sheesh bailey was fast, tigther lap times through the stint compared to most the other folks" (consistency over a stint).
  - "discovered left side tires change one second faster than right side tires in the practice before" (pit stop times).
  - Briefing: "show the car's usual tank size in the briefing tab next to tank size as a percentage and as a full tank".
- **Also on the broadcasts repo** (pushed to its main): the debug-screen idea became this pit wall; the overlay on Soma's
  numbers, live rather than static popups, stays there for later.
- **My misses:** my own check hung up mid-download and killed Soma Dev's page server (fixed, `5a0b6e0`); I told him Soma doesn't
  record his inputs (every var is in the frames at 10 Hz); a page agent's headless Edge played his video aloud; five agents
  at once ran into the usage limit mid-work (his rule now: one thread, one agent at a time).

**Handoff, 12-29 night, after the Motegi 90 min (read this one first; his: "save it all for later"):**
- **The race** (`20261229-190919`, archived to `Soma shares/road/mercedes-amg-gt3-2020-hosted/`): P12 of 23 in class from P23,
  about +34 iRating, 18x, 43 laps (two cautions). Stint 1 was saving at 3.2 L a lap; contact at 7x on lap 14 brought a fast repair;
  the black flag on lap 26 was passing under yellow at pit entry (his). The [debrief](debriefs/motegi-2026-12-29.md) has all of it.
- **His 35 clips transcribed** (faster-whisper medium and small primed, in the debrief, his corrections in); his notes about the
  calls sorted into A1 to A6 (bugs, three to check first) and C1 to C7 (his design). **Nothing built; all saved for later.**
- **The field's strategies in the Debrief** (his ask): grouped by stops, each green or caution; pace-adjusted, his formula signed
  off. **Not built:** under Motegi's lap 26 caution every car of his class stopped, so a caution stop has nothing to price
  against; open, his (backlog: Debrief, Strategies in the race, with my lean).
- **Order for next time:** B1 and B2 (the on-pace call and plan B) stay first, then A1 to A3.
- **My misses:** reported 27 clips (there were 35); I tried the signed-off formula only after his sign-off, and it didn't hold on
  the race it was signed off for. Try the math on the recording before asking for the sign-off.

**Handoff, 12-29 evening, costed strategies, the burn call, saving laps (read this one first; before his Motegi 90 min):**
- **On `main`, published 18:53 from `ddd583a` (his: "go ahead and try to merge after running full tests"):** the costed
  strategies (his design today: the same five again below the plain ones, priced against half the tank as filled and
  mid-stint, tyres by the cheapest combination with the set's life a hard limit; a saved costed plan re-prices its tyres at
  each stop live; Strategy math section 13, **? his sign-off**); "Burn each lap" after the line ("1.77 a minute, 3.21 a lap");
  laps over 2 % under his usual burn a minute leave the briefing's pace and burn (a setting; Motegi back to 1:48.77 and
  3.32 L). Earlier today, also on main: the picker's duplicate id (`74405b0`), the Motegi session's briefing fills
  (`9e3b1b0`), the setup brief (`9ea963c`). Full run 1547; the transcripts gained 630 burn lines, read.
- **The burn call narrowed** (his: "should be reduced to practice or test drive unless a save a stop strat is selected"):
  practice and test drives, a race only with Save a stop his strategy (live, through a saved plan), never qualifying. On
  `claude/burn-call-sessions`, full run 1552, merged to main (the transcripts lost 623 burn lines in races, 7 stay in practice).
- **His lift-and-coast test** (`20261229-181516`, a test drive at Motegi): laps 4 to 8, 3.20 to 3.24 L at 1:48.74 to 1:49.24,
  1.76 to 1.78 a minute; against 12-28's 3.316 L at 1:48.65, about 0.10 L a lap (3 %) for 0.35 to 0.4 s a lap. Save a stop
  needs 2.4 L over the race (3.22 L a lap, 1.77 a minute at 1:49.24); a whole lap is 3.3 L; with the box call's reserve about 5 L.
  Saving in traffic (his) costs little lap time. His laps lap by lap are in the chat; three offs in laps 5, 7 and 8.
- **Open, his:** the "on pace to save" call in stint 1 (on pace / behind / gone, push for two stops; the gone line, 3 % under his
  burn suggested from the test); the costed formulas; the spoken grid plan names a costed plan as its plain twin; a costed
  plan in a timed race doesn't look for an extra lap (his old sheet ranked most laps first).
- **His lesson, 12-29:** "we are not prepared for this race". Save a stop has no on-pace call and no plan B: if stint 1 burns too
  much, nothing says so until he leaves the box, and the fallback is Full tanks with a late splash, not his Full, then even with
  spare. First after Motegi: both (Next, Build).
- **Human tests:** Pit stop, end to end now has a costed-plan step; the Ask tab row in Question clips.
- **My misses:** a test run started with `&` from Bash wasn't tracked (waited on its process instead); a hand sum in a test
  said one tyre change where two were cheaper (the test caught it); I left a placeholder in a costed helper before the
  first build. Works well: tonight's merge ran in a worktree while he was about to drive, his folder untouched.

**Handoff, 12-28 night, the fuel math tested (his: "handle the test for the fuel math real quick"; he'll do more of the mutation
report another session):**
- **Merged (by the worktrees session, his ask), not published (tests only):** `FuelMathTests`. `Fuel.cs` 145 to 189 of 200 run
  alone; left are six argument checks and five that can't change an answer (backlog-done has the list).
- **Next in the mutation report, his:** off track (the races.db builders, the Briefing, the call queue hold the most); who's due
  to pit waits on scoring it on races.db with a page for him first (Strategy, Pit window traffic).
- **Flaky under load:** `RenderAheadTests.TheRepairCountIsQuietWhileTheLeaveCountRuns` failed once in a full run (18 s there,
  0.8 s alone); on Bugs and debt with its sibling.
- **Notes:** the 12-22 handoff moved to the archive (a week old).

**Handoff, 12-28 late night, the worktrees merged (read this one first; his: "need this folder to be on main and merged
with the other worktrees, if all the tests pass the other worktrees can be deleted"):**
- **His folder is on `main`** at `ddae42c`, pushed. Merged after a full run each, the last at 1529 passed, 10 skipped,
  transcripts unchanged: `claude/fuel-math-tests` (FuelMathTests, a backlog note on a render test that flaked under load),
  `claude/ask-pieces` (the Ask tab; the chat and /api/ask gone; the stop memory follows ovals) and `claude/splash-tyres`
  (tyres at the stop before a short last stint; the Glen 12-15 golden updated and read line by line by its session).
  `docs/backlog-done.md` conflicted: both 12-28 entries kept.
- **Worktrees removed:** `iracing-soma-fuel`, `-ask` and `-splash`, their local branches deleted (remote branches kept).
- **Release build published** 23:55 from `ddae42c`, Soma and the sim closed.
- **Before relying on them:** the Ask tab row in Question clips, and Pit stop, end to end (the box call's tyre choice moved). Both
  are under Next.
- **Left alone (his call, 12-28):** `claude/ask-list` (2 commits, "You can ask" in What Soma said). `claude/setup-brief` merged 12-29
  (his: "i'd like to see it"): `docs/setup-brief.md`, the Mercedes GT3 brief from 12-15.
- **My miss:** I removed the fuel worktree as clean while its session had just pushed one more commit; nothing lost, it's merged.
  Check the branch against origin right before a removal.

**Handoff, 12-28 night, Motegi practice, minimum speeds, tyre age:**
- **Merged and published 23:37 (his OK each):** `c64895e` minimum speeds in practice ("Turn 5, 4 slower" against his best green
  lap; he merged it "with expectation to change it to per section later") and Save a stop's tyres (a saving burn no longer
  stretches the set; the lines age a set as the live box call does). `da30743` the Debrief's tyre age (Set, Tread %), a "Lap time,
  fuel and tread" pop-out chart (his ask; he saw it live), and the archive's `.partial` rename retrying (two tests flaked on it).
- **Tomorrow, his race:** Motegi 90 min, Merc GT3, tyres after fuel. His test drive (`20261228-170539`) said no tyres: 24 laps
  left 74 to 83 % tread; stint 2 on the same set ran about 1:49.5 to 1:50, the reset set 1:48.3. Fuel cost set to 0.01 (his).
- **Open, his:** tyre life 170 % or the middle-stop placement ("fresh tyres on the first stint, work backwards"); the "use the
  fuel and tyre cost" tick box comes after the strategy bugs; save only in the stint that needs it (not on the backlog yet).
  The splash-and-dash tyres fix is another session's (`claude/splash-tyres`).
- **His folder is on `claude/debrief-tyre-age`**, fully merged. His practice notes and bugs are on the backlog (`cd1e30c`).
- **My misses:** `git merge` takes no `--author` (author it with `GIT_AUTHOR_NAME`/`EMAIL`); my repeat loop grepped the wrong
  word and hid a failure; I told him the live box call wouldn't take tyres at stop 2 when it would.

**Handoff, 12-28 evening, mutation holes ground through:**
- **Merged and published (his OK each):** Road America's lappers (A1, B1 and his follow-ups); tyres under caution take this
  caution's laps off the green laps left, no guess at later cautions; the oval green stop takes tyres by the share; in the pack
  once the line from him reaches the pace car (his chain rule, every gap within 150 m; his 5 % speed idea measured, left out).
  Test-only merges: the spotter's level car, the caution's moments, tyres or not, leaving the pits, the fuel calls and window
  (`449ed09`, not published: nothing said changed). Texts in backlog-done.
- **Next, his: the fuel math** (Bugs and debt, Mutation testing's holes): which laps count for his burn, its median and spread,
  the plan's laps of fuel. Then who's due to pit, scored on races.db with a page to show him before any test (Strategy).
- **The overnight report overstates** where its 1,350 timeouts fell (Stryker counts them caught): rerun a file alone, with every
  test but the goldens, before trusting its score.
- **Notes split (his):** entries a week old or older go to notes-archive.md at sign-off; nothing old enough today.
- **His folder is on `claude/ask-list`** (the "soma listens" session's "You can ask" page; he asked for it there). Claude's fuel
  worktree `iracing-soma-fuel` was removed after the merge.
- **Human tests before he relies on them:** "Pace car on an oval" (the calls stop once he's in the line, not before).
- **His calls today:** the caution "Let the leader by" wording is ignored for now (staying in past the pace car is on purpose).
- **My misses:** three fuel tests landed in the wrong class of a shared file, so a class filter never ran them (one was wrong);
  `WithLaps` cars have no best lap, so "not his best" tests couldn't fail (three fixed). A push of 12 MB of fixtures needed
  `http.postBuffer`.

**Handoff, 12-28 morning, mutation testing:**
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
