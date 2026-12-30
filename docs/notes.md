# Session notes

Claude's notes for this repo. Cross-project context lives in the hub:
[nosv1/nosv1](https://github.com/nosv1/nosv1).

Entries a week old or older are in [notes-archive.md](notes-archive.md) (his, 12-28): moved there at sign-off,
searched when needed, not read at session start.

## Where things stand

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

### 2026-12-28 (evening): a sortable mutation table (tooling, his ask)

- **His ask:** "can't sort mutation report by column". Stryker's HTML viewer has no column sort, so there's nothing to turn on.
- **Built:** `logs/mutation/sortable.py <mutation-report.json>` writes `files.html` next to the report: one row per file (score,
  valid, killed, timeout, survived, no coverage, compile error, ignored), click a header to sort, a click again flips it; file
  names link into the report. Made for `logs/mutation/2026-12-28/`. `logs/` is gitignored, so it isn't in the repo. Unseen by me
  in the browser: if the links open the front page, the paths need fixing.

## Next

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
