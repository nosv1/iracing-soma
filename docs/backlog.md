# Backlog

Chris's ideas, captured raw, grouped. Not specced; expand when picked up. Built things move to the
[wiki](wiki/README.md) (how they work, decisions); this file is only what's open. Cleaned 12-08.

## Seed from what's known, not just this session (12-14 night, his)

- **Pace carried across the event** (first): each car's typical lap from this event's practice and qualifying (same
  server, same drivers) until it has race laps; then races.db's for drivers raced before. Gives the leader's pace (laps
  left in a timed race: the fuel call from lap one; tonight it waited for lap 3) and the field's (catch, gap, fastest
  behind, box ahead) from the green. He doesn't know the GTPs' pace ahead: Soma takes it from their qualifying.
- **Pit exit timing from the exits on record**: store iRacing's estimated-time clock at each exit in races.db's stops
  (his and every car's), rebuild races.db (his OK), seed `PitExitEstS` for Leave or lose a lap. Pit exit's position is
  already seeded (12-14); the clock adds the corners.

## Briefing as his sheet (12-14 evening, his; sheet "Strats" tab, column R)

- **Replays start without races.db** (12-14): live, the fuel call starts from his races.db burn; a replay of a short run
  (the Glen AI race, 3 laps) never has a burn, so no fuel or box call, and its golden can't test them. Give the replay
  the same lookup.
- **A faster car coming, in practice** (his, 12-15: "need to know in practice if a faster car is approaching"). Now only
  "Hot lap behind" on his out lap (`HotLap.cs`); "A GTP is lapping you" is races only (`BlueFlags.cs`). Suggested, not yet
  agreed: practice, any lap, a faster class or a quicker car of his class that's really closing (by lap pace, as "Next car
  is a GTP" since 12-15): "A GTP behind, 5 seconds", 3, 1.
- **Pit rules per race** (**built 12-23**: read live from `AltAssetTag`, a Pit stops switch in the briefing saved with the plan,
  together = the longer of fill and tyres, free tyres taken; strategy math §8. Still open: NEC's fill and DTM's tyre time,
  and fill rates and tyre times from races.db kept apart by rule) (his, 12-15, before an official IMSA race at the Glen): IMSA does fuel and tyres at the same
  time; Soma assumes one after the other (the league's rule), so a tyre stop is priced too long there. It needs to be
  possible to change: at the same time = the longer of the two, not the sum. Touches the strategies' stop cost, when
  tyres are worth it, box ahead (`BoxAheadTyresS`), and the tyre time measured below. Saved with the race plan.
  **Next up (his, 12-15: "need a pit rules option").** iRacing's [list](https://support.iracing.com/support/solutions/articles/31000179080-series-specific-sporting-regulations-branding)
  (read 12-15) has four kinds of stop: **Default** (fuel, then tyres; also ROOKIE, PMNA, NOTC, NOABS), **IMSA** (at the
  same time), **NEC** (same time, the Nürburgring's slow fuel rate), **DTM** (same time, much faster tyres). The session
  YAML names it: `WeekendInfo: AltAssetTag` was `IMSA` in the 12-15 official race, blank in the 12-14 AI race (not yet
  seen for NEC or DTM). So: read it live, a choice in the briefing for planning ahead. NEC's fill and DTM's tyre time need
  measuring. Fill rates and tyre times from races.db must not mix rules.
- **Tyre change time per car** (his, 12-14): measured from his tyre stops in races.db (stopped − the fill at that car's
  rate); the 21 s setting only as the fallback, the panel saying which.
- **Qualifying, his flags from the Glen AI run (12-14):** time-left calls count to his window's end, not the session's;
  "clear by 30 seconds" (spare time to start his last lap) each lap of the run; leaving ahead of the first car beats the
  leave-by time (old league: no overtaking in qualifying, so the biggest gap and always on a hot lap); quali fuel can be
  capped by the setup (17 L failed tech, the splitter too low). The out lap's 20 s was his start at the end of pit lane
  (AI qualifying), not the model: keep it.
- **"No stop needed"** in Strategies when the race fits in one tank (now: "Needs the race's length and your lap").

- **Theoretical best** in "Lap pace" (his ask): the sum of his best sectors on valid green laps. Needs sectors in
  races.db: iRacing's split points (`SplitTimeInfo`, my lean) or his per track (his call, open), crossing times
  interpolated between 10 Hz frames; a rebuild of races.db. Same data as the practice calls' best sector (below).
- **Event presets** (his: "whole format"): a named event (BWRL Glen) holding race length, stint timer, qualifying
  length, qualifying's last-lap rule (league: a lap started finishes; official: the flag ends it), tyre sets, fuel cap
  %. Picking one fills the briefing's inputs; track and car stay their own pick.
- **Open, his:** the stint timer (my question: cap each stint at floor(timer ÷ lap) laps, one more stop when a
  strategy's stint runs past it?); the fuel cap (% of the tank as built, for the strategies' tank).
- **Qualifying pack** (his sheet's rows, his cell notes): pack length = drivers × 3 s. "Exit no earlier than" =
  the session's start − the pack's length: red means leave after it, or run fewer laps. Pack interference +0 = when
  the leader starts the lap he exits on; −1 = the leader's next lap after he exits; red risks catching the pack but
  avoids being passed by its leader, green is after the pack. Optimal box exit: the pack's time when the pack would be
  going through at the last possible moment (come out ahead of them), else exit-before; + pit DT + buffer. Field
  size from the session live.

## Bugs (his flags)

- **A restarted AI race carries the last one over** (12-22, his flag from the Ricard pit test: "on the grid, it didn't say
  the plan"; `20261222-182234` then `20261222-182728`, one Soma): an AI race is sub-session 0, session 0 every time, so
  a restart reads as the same session going on: no `StartEvent`, no session change. The plan stayed said (no plan on the
  second grid), and the first plan's stops (laps 3 and 6) stayed armed, so the fuel call kept silent ("the fuel keeps to
  the plan"). Also carried, unchecked: laps, burns, incidents. Hosted sessions have real ids, so not tonight's race.
  **His call:** what marks a new run (the reconnect itself while the id is 0? the session clock going back?). A rejoin
  to a hosted race mid-race must keep its state. Test from the two recordings back to back first.

- **Stop cost from broken test-drive laps** (12-19, Claude's flag from the Ricard pit test): **fixed on
  `claude/race-plan-picker`** by his rule, the loss timed from his last braking point before pit road to his first after
  it (Ricard 150 s became 29 s of lane, the Glen about 23 s). Left: two oval stops read 0.0 s (Daytona 12-08, Southern
  National 12-13), and stops he sat in for minutes in practice read short (the Glen 12-15, 189 s stopped, 4.8 s lane).
- **Fixed 12-18** (checked 12-23: the fuel and laps left count from the start of the lap). **The box call asks a lap too much fuel when said late in a lap** (12-18 Monza, `20261218-201254`, 1533 s): "Box this
  lap, add 40 litres" was said just before the line (Monza's pit entry is before it). The fill counts the lap he's on as a
  whole lap when he's 98% through it: 4 L too many. Right: 36 L (10 laps after the stop at 3.65 L, the 1.1-lap reserve, less
  the 4.76 L he arrived with). The laps left were right at every line (replayed), and so was the burn. Fix: count from
  where he is in the lap (the fuel as if at the line), for the fuel call too. Test first from this recording.
- **Fixed 12-18** (checked 12-23). **Short means short, not under the reserve** (12-18, his, after Monza: "the reserve is just for the safety net of if
  we're wrong by a whole lap, mainly how many laps we think are in the race; we're short when that number is below the
  number we need"). Today the 1.1-lap reserve comes off his fuel before every comparison, so Monza said "Short 1 lap" after
  the stop (38.6 L: 10.6 laps for 10) and "Box this lap, add 6 litres" with 3 to go (9.3 L: 2.6 laps for 2); he took the
  flag with 2.05 L. Fix: short, one stop, and box-for-fuel compare his laps of fuel without the reserve against the laps
  he needs; the reserve goes only into the fill at a stop. Monza replayed that way: "Fuel to the end, just" after the stop,
  nothing near the end, 36 L at the box.
- **Fixed 12-18**; autofill checked 12-19 (Soma's 26 L won). **A box call sets the service** (12-18, his, after Monza: "if it says box, it should set the services for me"). It
  only sets them once a race plan is saved or the briefing confirms the strategy (12-13), so at Monza it said 40 L and
  iRacing's autofill put in 34. His new rule: every box call with a service sets it. Check with autofill on: which one
  wins.

- **(1) fixed 12-23:** the rejoin watch starts only within 5 s of his own off, spin (yaw over 1.0 rad/s) or incident, both
  settings; fixture `glen_wreck_ahead`; five false rejoin lines left the goldens, three "Wait"s now start at the real
  trouble. **(2) still open**, his: does the yellow call's car count (12-20) cover it? **A wreck ahead** (12-15, the Glen's lap 1: two GT3s stopped in the esses, he had to stop to miss one, P28 to P35).
  (1) "Wait, After P37" was said while he braked for it: the rejoin watch took slowing for a wreck as an off of his own. Only
  watch when he's the one in trouble, not when cars just ahead are stopped or slow. (2) Nothing said the track was blocked:
  iRacing's caution waving flag came at 403.8 s as he was slowing, and "Pace car is rolling, 46 seconds behind you" 40 s
  later. A short spotter call, "cars stopped ahead"; wording and distance are his. Test: 20261215-193922, 395-450 s.

- **Fixed 12-23:** after the leader's flag iRacing's order (finished cars keep their place) and no pass calls; fixture
  `ricard_after_flag` (Ricard 12-22 had three more). **Passes that aren't, on the last lap** (12-15, his: "what was the influx of calls at the end of the race?"): from 5775 to
  5837 s, "Gap to P19 / P18 / P13 / P12 ahead" while iRacing had him P21 to the line. Cars that had taken the flag left the
  session, dropped out of `Session.PositionsOf`, and each looked like a place gained. Also wrong then: any position or iRating said.
  Fix: a car that has finished keeps its place, and no pass calls once the class leader has the flag. Test first: the
  recording 20261215-193922, 5735-5850 s.

- **Voice speed sliders don't seem to work** (12-11, live at Langley): changing a voice's speed on the page made no
  audible difference. Unchecked: whether the setting reaches the synthesizer, and when (new calls only, or after a
  restart).
- **Fixed by builder 9** (12-20, tyres by odometer; checked 12-23: the test drive's laps 8 and 9 read 4). **Tyre stops in a test drive count as no tyres** (12-13, his OK to fix): the race database reads `TiresUsed`, which
  never moved in the 12-13 Glen test drive (`20261213-141941`, laps 8 and 9: 4 tyres + tearoff, `tyres_changed` 0).
  Races are fine (11 four-tyre stops on record). Fix: read the tyre bits of `PitSvFlags` at service start, and
  `PlayerCarPitSvStatus` reaching done (2).
- **Fixed 12-23:** a closed frame writer drops the frame, a page request as Soma stops is no error. **Shutdown error** (12-13): closing Soma logged `ObjectDisposedException` on the recorder's BlockingCollection after
  "recording saved". The recording was fine; shutdown order.

## Open design calls (his)

- **A race view in the Debrief** (12-23, his: "this debrief page is mainly a personal view of the race, but im curious on a
  race view too, like what did everyone else do, when did they pit, time lost with traffic, anyone take tires? etc";
  thoughts for later). races.db already has every car's laps and stops; "did they take tyres" (below, Calls to build) is
  worked out on the 12-15 Glen race, and positions in a pit cycle is in the same place. Time lost in traffic needs a rule
  (a lap within some gap of the car ahead against the car's own clear laps). Content and layout his.
- **Where the time goes, across the week** (12-23, his: "visualize where im slowest and what to focus on driving and setup
  wise as we go through the week and notice what's losing me the most time"). His thought: the slowest corners likely
  have the most spread, since the time through them is large. The Debrief has sections per track and his time in each;
  this is the same sections across every session at the track, his best and typical in each, and which one gives the
  most back. Pairs with the practice debrief's corner line (Calls to build).
- **Class leaderboard and cars that didn't run the race** (12-23, his: "my pace was P14 based on this, but minus 4 for the
  folks that didn't do the whole race"): his typical ranks among every car with laps, retirements included. Mark or set
  apart the cars with far fewer laps; his call which.
- **Tyres when they're cheap, not only free** (12-23, his: "change tires when they're free (or minimally expensive - need to
  know tire wear cost for that tho)"). Free (the fill outlasts the change) is being built with pit rules; cheap needs the
  tyre cost per lap (falloff, below) against the seconds they add. The rule, from his link (the [brief](brief.md)): tyres pay
  when the drop-off over the stint is more than the change costs (24 s over 40 laps: 0.6 s a lap).
- **Other cars' tyre times and tanks** (12-23, his): 11.7 s for 4 tyres under IMSA rules is one car (the Merc, the Glen
  12-20), "i honestly don't know if that's the same for every car"; other cars' tank sizes aren't in the session info
  either, but are in iRacing's car manuals. Both matter once Soma models other cars' stops. **The GT3 tanks, his, 12-23:** in
  the [brief](brief.md) (Facts).
- **Tread by strip in races.db** (12-23, his: "do we have outer middle inner readings?"): the recordings have all three
  per tyre (the Ricard debrief's table), races.db keeps their mean. Add the strips at the next builder bump, not one of
  their own (a bump re-reads every recording).

- **Strategy dial** (12-13, his): the Moza KS's unused engine-map encoder (a click per turn, turns forever) picks the
  strategy. Each click steps to the next (wrapping), and Soma says it ("Aggressive"); 3 s with no click (a setting) and
  it's chosen and counts as confirmed, then Soma gives the plan ("Aggressive. Box in 4 laps, add 51 litres, 4 tyres").
  VR: he can't see the dial, only hears it. Soma reads the wheel's buttons directly (two per encoder, one per
  direction), learned by a turn on the settings page; unbound in iRacing so the car's map isn't touched. Also the
  answer to "switch to plan B?": Soma suggests, he turns. Other inputs considered: the windscreen tear-off box as a
  yes/no (his idea; `PitSvFlags` shows it, but it's real pit service and needs a macro); his voice-chat mute button
  (press = change the plan; it would also toggle his mute).
- **Tyres on ovals** (12-13): fuel only by default for now; tyres there go by green running and more, his to design.
- **Road-course cautions** (12-13, his: "we cannot use oval caution code for road courses"): the caution strategy
  call is ovals only now (on `claude/lead-lap-box`); what Soma says under a road-course caution is his to design.
- **Safety cars in the strategy** (12-13): a stop under caution is cheap and caution laps save fuel; whether the BWRL
  safety car is an iRacing caution is unknown until the 12-15 recording. Then: a shaded window on the race trace where
  boxing wins.
- **The wet tyre call says it once** (12-20, his, mid-race at the Glen on dry tyres: "Soma only needs to make that call
  once ... unless we have proof that the wets are faster. In this case, it's not faster"). Today `TyreWatch` repeats it
  at the line every lap while the tyres don't match: 7 laps running, 09:17 to 09:27, track at "very lightly wet" (3).
  Wanted: once per tyre choice, then quiet; again only on proof, such as cars of his class on wets lapping quicker.
  **His levels (12-20):** "very lightly wet was for dries. Lightly wet and above is for wets"; later the same day, from
  the SDK's table: "lightly wet could be a crossover". **Built 12-20:** slicks wrong from 5, wets at 3 or drier, 4 says
  nothing; both settings in the call's panel. Still open: once per tyre choice instead of every lap.
  **Open (his, 12-20, tired, parked):** the 12-09 Red Bull Ring F4 race says the other way: very lightly wet on the grid,
  he was on wets, and "it was wets for that f4 race". With these levels Soma now says "box for dry tyres" there (and
  "box" on the grid, where it should be "consider setting"). So 3 isn't always dry. Ideas to check against both
  recordings: rain falling or not (the Glen at 3 was drying, no rain; the F4 recording predates the Precipitation
  variable), the car, what the field ran (`CarIdxTireCompound`) and who was quicker. Today's 7 calls
  were all at 3: none would have been said. On wets, the dry tyre call moves up to 3 too (his "yes, exactly";
  `WetsDryUpTo` is 2). His to decide: does the call speak again when the track gets a step wetter? Test from this
  race's recording (`20261220-080353`).
  **The stop it should have called (his question, mid-race: "when that moment came ... if that would have still allowed
  me to have one stop at the end, then we should have pit then"):** 4 to 3 came on lap 21 (2738 s, 7210 s left). He
  stayed on wets to the end of lap 29, at about 114 s a lap; on drys he then ran 104 to 106 s. At 3.19 L a lap on drys a
  tank runs 33 laps, so a stop at the end of lap 22 left one more just possible, lap 23 with a lap spare. So the dry
  tyre call is the strategist's too: the first lap the stop doesn't add one later.
- **Equal stints when a stop is still to come** (12-20, his: "those two stints on either side should take minimal fuel, we're
  splitting the tire stints equally"): right, fuel weight and tyre wear both grow with the square of a stint's length. It's
  the Aggressive strategy; the default, Full tanks, loses about 20 s at the Glen with 36 laps left (32 + 4), 1.5 s with 56.
  Minimal fuel fixes the stop's lap: Claude suggests 2 laps spare. His to decide: make it the default?
- **Where his box is in the pit lane** (12-20, his: "dre would tell me before the race where the box was in the pit lane").
  iRacing gives his stall, races.db pit entry and exit; e.g. "Your box is 10 seconds in". On his sheet first, then when it's said.
- **Faster class approaching, in practice** (**built 12-20** on `claude/debrief-page`, his class too) (12-20, his, Glen practice: "I need heads up in practice when there's a
  faster class approaching me"). The blue flag call is race-only and counts lappers (`BlueFlags.Update`, `IsRace`);
  practice has no laps to be lapped on, so the trigger is a faster class's car closing behind him on track, by seconds.
  His to decide: the marks (the race's?), the wording, and whether his own class on a hot lap counts (the hot lap call).
- **Turn numbers use Soma's picks too** (**built 12-20** on `claude/debrief-page`) (12-20, his: none heard on the Glen out lap): the Track tab shows his turns else
  Soma's picks, but the call reads saved turns only (`Pipeline.TurnsFor`), and Edit then Done without a click saves
  nothing. One lookup for both, as sections have. Test from this morning's Glen practice recording.
- **IMSA 2 h 40 at the Glen, 12-20: its own list**, his asks and what the recording shows, in
  [debriefs/imsa-2h40-glen-2026-12-20.md](debriefs/imsa-2h40-glen-2026-12-20.md). Work from there and tick items off there.
- **Name races by what they were** (12-20, his: "we need to start naming these races based off the actual, like, what was
  the race, not the date ... It was an IMSA 2 hour 40 race, man"). Series and length first, then track, then date: "IMSA
  2 h 40 · Watkins Glen Classic Boot · Sun, Dec 20". In the Debrief's session picker (today "Sun, Dec 20, 08:03 AM · Race ·
  Watkins Glen ..."), the Briefing, the archive's folders (`mercedes-amg-gt3-2020-series-419`) and debrief docs. iRacing
  gives only the series' number (419), not its name, so a name is typed once per series and kept in the settings; until
  then "Series 419". The length is already in races.db. races.db holds about 17 series. A league race has series 0: its name
  comes from him too. His to decide: does Soma ask for the name when it sees a new series, or is it a list he fills in?
- **The Track tab's map has no key** (12-20, his, with a picture of the Glen: "what are we looking at here, lol"). Five
  kinds of mark: turn numbers, the two spots for lap facts (round, also numbered 1 and 2), call windows (green), section
  starts (orange, S1 on) and the line. The only explanation is a paragraph under it and the sliders' small print. Claude's
  pick: a key beside the map that switches each kind on and off, only turns and the line on at first, and spots that
  don't look like turn numbers. Also: Soma numbers 9 turns there, iRacing says 11, so from the first one it misses, its
  numbers won't match what everyone else calls the turn.
  **Key built 12-20** on `claude/debrief-page` (his: "snuggle the legend in there"): "On the map" sits in the map's corner,
  the inputs on the left, the map in the rest; marks keep one size on screen (they shrank on tall tracks); call windows a
  soft halo; an arrow toward turn 1; zoom buttons. Not built: switching each kind on and off.
- **Pit road on the track map** (12-20, his; skipped for now): the traced map leaves pit road out. Cheap: mark pit entry
  and exit from races.db's stops (`PitPositions`). Fuller: trace the lane from his own stops (heading and speed), pinned
  to the track at both ends; new tracing code, tests and a rescan of his recordings.
- **Strategy stop labels overlap** (12-20, his: "still a lot of overlapping here, for after the race"): the stop labels
  under each strategy bar run into each other when stops are close (Even stints 47 and 71, Full, then even 52 and 74, in
  the Glen 2 h 40 briefing). Made worse the same morning: a stop past 75% now ends its label at its tick (so it stays in
  the panel), which pushes it left into the one before. Wanted: labels that never overlap and never leave the panel
  (a second row when two would touch, or a shorter label). Same check for any labelled ticks.
- **Tyre life by green laps** (12-13, his): a set lasts about a standard tank (green laps; caution laps barely wear).
  The half-tank rule stands in. Reheating after a caution: measure from the stops table's wear columns, not theory.
  **12-20, his:** "we will stop changing tires based on fuel tank size and base it off tyre time loss": take tyres when
  the time a worn set loses over the laps still to run is more than the tyre change costs. The case that showed it:
  the Glen 2 h 40 briefing's Full tanks stops on lap 92 of 94 and takes 4 tyres (117 s) for 2 laps. Needs the
  falloff measured (the warm-up filter first: Ricard reads -0.091). Touches the strategies, the grid plan and box ahead.

- **Qualifying with no valid lap** (12-13, his "backlog it"): when every timed lap had an incident, iRacing posts no time
  and Soma now says no "Qualified P…" at the end (12-08 19:47, three invalid laps). Say something there ("No time, you
  start from the back")? Also his to word: "Invalid lap, still P4" (my placeholder) on branch `claude/project-thread-v54ibx`.

- **Recordings a person can read** (12-18, his; the data, see [mission](wiki/mission.md#the-data)): decision: which
  session to open, here or in a spreadsheet. A recording's folder (or the manifest) says what it was: date, kind (race,
  practice, qualifying, test drive, offline), event, track, car, laps. Folders are start times only now. Then a plain
  export (CSV) of a session's laps and stops. Naming and fields his to pick.
- **Spotter / engineer / strategist** (12-12, parked: "needs more thought"; hats and their goals now in
  [mission](wiki/mission.md#the-hats), 12-18): split the calls by role. His points so far:
  strategy normally goes to the engineer to say; a strategist voice ("Chris, James here") only for strategy that's up
  for discussion. Which calls are the spotter's (blue flags, lapping, hot lap, went off, flags, pace car) is open.
  **Later the same night (his):** box calls need a different voice: "engineer is wearing a lot of hats right now, but
  when the strategist talks, we listen". So a strategist voice for the decisions (box or stay out, the pit-entry call).
- **Ghost cars in a bin** (12-12, his idea): a car not reported for a while goes in a bin every call ignores; it comes
  out when it's reported again. Replaces the per-call `Car.InFrame` checks. The time is a setting; the bin has a cap;
  a server switch resets the clock (compare session numbers too).
- **Following or not, strategy-wise** (12-12, his): needs science first. Real-world data if it can be found (not
  tonight), and his recordings: the draft's effect on lap time and fuel per track (12-10's fuel report started this).
- **Tyre and pace falloff from history, as it happens** (12-12, his): practice should give it, but he doesn't do
  dedicated practice anymore, so observe it live: lap time against laps on the set, this stint and past stints at the
  track (Charlotte 12-12: +2.1 s a lap after 24 green laps). Feeds box-or-stay-out ([strategy-math](wiki/strategy-math.md)).
- **Road courses, next on the plate** (12-12, his, when week 13 ends and the GT3 series are back): the pit window in
  terms of other cars' positions (box to defend, box to undercut); predicting other drivers' pace, their races, and
  their strategies.
- **Practice programme** (12-12): a race coming up, created ahead of the session (track, car, lengths), that practice at
  that track and car works toward, since an official practice doesn't carry the race's length. The briefing tab and
  "Practice: what's known" are most of it already.

- **Ghost cars** (12-12): a car missing from a frame keeps its last state in the session, on track (`Session.cs`,
  "dropped out; not handled yet"). The new calls skip them (`Car.InFrame`); the older ones that scan every car don't.
  His idea: track the time since each car's last report. Note: a server switch resets the clock, so a ghost's last
  time can be later than now.
- **Box call buried** (12-12 Charlotte): "Box. Fuel to the end, 4 tyres" came 2 s after "5 laps to go" and 10 s after
  "Pace car is rolling"; he didn't hear it. A box call likely outranks the rest (first, or alone).

- **Every tuning number a setting** (his rule, 12-09): each goes in its call's tap panel. Done: pass
  clear / group gaps, quiet-after laps, behind range, milestones, voice speeds. Left (Soma.Core):
  lapping marks 5/3/1 s, re-arm 8 s, quiet 60 s (`BlueFlags.cs`); incident close-to-line 4, settle
  2 s (`EventFacts.cs`, `Incidents.cs`); tie 0.05 s (`SlowestAheadFact`), gained 0.05 s (`Pace.cs`);
  in-a-fight 0.3 s (`Passes.cs`); pit marks, gridding marks, practice / quali marks (`PitStop.cs`,
  `Session.cs`); tyre wetness 3 / 2 (`Tyres.cs`); yellow range 600 m, slow 15 m/s (`Yellows.cs`);
  level within 2 m (`Proximity.cs`).
- **Laps left in timed races**: the estimate uses the leader's best lap (runs a lap high) and the
  leader's laps, not his (a lap down runs one fewer). Claude's pick: leader's recent average; his
  own laps when lapped. Was his design ([wiki/laps-and-milestones.md](wiki/laps-and-milestones.md)).
- **Join facts timing**: strength of field / iRating line are said on joining, when the entry list
  can still change; "Race start" (the grid set) is the other moment. Needs the Race start column.
- **Facts per session type, and their order** (12-08): every fact reportable; he picks which, when,
  and in what order, per practice / qualifying / race. Qualifying at the line: lap time, delta to
  optimal, position, maybe P1's time (check what `LapDeltaToOptimalLap` holds). Today only the
  qualifying flag rule exists (yellows, black, meatball).
- **Slowest car ahead**: skip cars that pitted that lap (his rule, not built).
- **Which flags**: black, meatball, debris, red are spoken; still silent: furled (black flag
  warning), one lap to green, caution flags, crossed. One phrase per flag since 12-09 ("Yellow");
  human phrases later.
- **Yellow wording** (12-09): placeholder "Yellow. P4 caused it[, lapped car]" and "Yellow cleared";
  his phrasing. Check the named cars against what he saw.
- **Flags through the spotter** (12-08): a setting for which voice says flags; does a flag cut the
  engineer off like a spotter call?
- **Safety car window** (his, 12-20, next to the fuel window: "idk the science yet for safety car windows"): when a
  stop under the safety car is worth taking (the field slowed, pit loss smaller, pits maybe closed). The science first.

## Calls to build

- **Turn numbers on the first out lap of practice** (12-19, his). **Built 12-19 by another session** (5c56c8f, merged
  140f1a6): his saved turns, each said 1.5 s before he reaches it (a setting), close turns as one line, pit exit to the
  line, once a session. What's left is why it exists, in his order:
  1. **Proof** (engineer; decision: does he trust that Soma knows where he is on track). Once trusted, calls can name
     **places on track instead of ahead or behind** ("P5 off at T4"). That's the next step, not built.
  2. **Teaching** (coach; decision: which turn is which), so the debrief's turn numbers mean something.

  Not yet on his calls-by-hat sheet or in mission.md (sheet first, his rule).
- **Box for fuel in practice** (12-19, his; strategist; decision: pit this lap or run dry on track). Not about the
  race: practice has no race length, and fuel to the end and short don't come. The point is knowing someone is
  watching the tank, so he never stops on track. The suite, in his order:
  1. **Box this lap:** once he's past pit entry (this lap's chance is gone), if the fuel won't last to his pit box
     the time after next, "box this lap or you run out next lap". The same reach-the-box test as the race's box for
     fuel by distance (12-18), without the "short of the finish" half.
  2. **Box, box:** the existing call, corners before pit entry on the lap he's coming in.
  3. **The service: a full tank, tyres left as they are.** He sets tyres himself (sometimes fuel but no tyres, and
     there are no used sets to go back to). Not built that way: `PitCommands.Set` clears the tyres whenever a plan
     has none, so this needs a third choice, "don't touch the tyres". Full = the tank's capacity less what's in it.

  To check before building: that Box, box and the box call's gates fire in practice, and when the race's box call is
  said now (the line or past pit entry). **Open, his:** the wording; the margin (the race's road 1 L left, a setting since 12-19; ovals 1.1 laps,
  or its own).

- **Facts view after a session** (12-18, his: "need a post session view of the facts generated, then need to see what
  the strategist filters out with reason"; proof, every hat; decision: does Soma's picture match the session he drove,
  and is the strategist's filter right). In the Debrief: every fact Soma produced on a timeline, and for each one said
  or held, and why. First version before the strategist exists: the scheduler's reasons are already in the log ("cut
  off by the spotter", "queue full, dropped", "dropped after 5000 ms waiting"). The strategist's filter then adds its
  own reason ("held: P4 out of reach before the flag"). This makes the Debrief the page where Soma shows its work.

- **Overtake threat before a long straight** (12-18, his; spotter, action; decision: defend the line and get a good exit):
  a car behind within 0.4 s as he comes up to a long straight. The straights are the learned call windows
  (`StraightWindows`, from his clean laps per track, each with its length); "long" is a share of the lap. 0.4 s and the
  length are settings. Wording and the moment (before the corner onto the straight, or at its exit) are his.

- **Strategist on the car-ahead and car-behind calls: the field's trend** (12-18, his, while waiting to race; strategist,
  action; decision: push or manage). The engineer's catch and slowest-ahead calls are proof; what to do with them is the
  strategist's and his. Is the field speeding up or slowing down, against his own trend? Field quicker and him slower:
  unlikely to catch, "manage your pace". His pace proven faster: encouragement to go and catch them. To discuss before
  building (his: discussion before more development choices).
  **Out of reach (his, 12-18):** behind his target and the car ahead can't be caught before the flag: say it once with
  the reason, the typical pace against his ("P4 is out of reach, their typical lap is 0.3 quicker than yours"), then
  quiet. If it becomes catchable (their pace drops, they pit), the strategist speaks again: push. The goals it works to
  are in [mission](wiki/mission.md#who-speaks-his-12-18).
  **Defending (his, 12-18 after Monza):** how hard depends on how soon the faster car behind catches him. Catching
  him with 2 to go: defend with everything. Catching him with half the race left and faster: don't fight it much;
  defending costs race time, and risks losing more later. Safe from the rest of the field (nobody else catches him before
  the flag): give him the pace to keep hitting. Next step, his: project everyone's race to the flag from their pace. How
  hard a pass is at each track isn't known; a car much faster than the one it's behind gets by more easily. Open: where
  "defend" turns into "let them go" (laps left at the catch, the pace gap, or both).
  **Positions in a pit cycle (12-18 Monza):** between his stop and the leaders' (1651-1790 s), the order on the road had
  him P15 while he was really about P11. No call used it, but the strategist will need the order as it will be once
  everyone has stopped. iRacing's relative lags the other way: it kept him P13 for a lap after he passed three cars
  leaving the pits (Soma's P9 was right).

- **Desired incident rate on the grid** (12-18, his; engineer, proof; decision: how hard to push before the start): say
  the rate he wants with the iRating line on the grid, not on joining, where it gets lost. Official: the corners per
  incident that hold his safety rating (in laps: "1 every 4 laps"); hosted: the first penalty over the race. Wording his.
  Also his (12-18), for the incident call on `claude/incident-rate`: official, once the laps to get back are more than
  the laps left, "You're over budget this race, try to stay in the limits for the rest of the race", then a fresh budget
  from there; hosted, past the first penalty a new budget for the next one.

- **Fuel weight and tyre falloff from races.db** (12-13, his: backlog; he's not consistent enough for a test, so a
  regression over many green laps: lap time against fuel load and tyre age, untangled by laps after stops and different
  starting loads). Prices aggressive's lighter car (22 L less at the start, 8.5 s more filling) and curves the race
  trace.
- **Did they take tyres** (12-15, his: "save that logic for Soma too, that'll be useful later"): iRacing doesn't report other
  cars' tyre changes, so read it from how long they stood in the box. Worked out on the 12-15 Glen GT3 race:
  1. Stopped = `CarIdxTrackSurface` in the stall and `CarIdxLapDistPct` not moving; time it. Ignore under 2 s.
  2. Compare stops in the same pit window (fuel to the end, so similar litres). They fell in three groups: **31-34 s no
     tyres** (12 cars), **44-45 s unclear** (5: his read is damage repairs; Claude's was two tyres, as all five are within 1 s), **51-55 s four** (8, his own 52.5 s with 80 L among them). So four tyres
     cost about 20 s on top of the fuel there; service is sequential. Groups, not a fixed time: fuel, car and rules move them.
  3. Not decided (say nothing): between groups (one at 47.9 s), or far over (71 s and 213 s: repairs). A short fill with
     tyres can look like a long fill without: allow for laps since the last stop when stops are out of step.
  - **Falloff, same race:** each car's lap pace after the stop less its own before it, green laps within 1.8 s of its median,
    medians by group. Laps 2-8 after the stop: none +0.26 s, four +0.16. Laps 15-24: none +0.63 (10 cars), unclear +0.35 (4),
    four -0.13 (6). So old tyres cost about 0.1 s a lap at first, about 0.7 by the end of the stint: roughly 10-12 s over
    25 laps against 20 s in the box. 8 of the first 10 took none, the winner included. One race, tyres inferred.
  - **Checked against the drivers** (12-16, his screenshot of the league's Discord): car 38 says he took none (33.0 s
    stopped), car 9 says all four (52.9 s). Both groups confirmed by one car each. **44-45 s is probably two tyres:** car
    38 says left sides only looked the best option, halfway between 33 and 53 is 43, and that group's late falloff
    (+0.35) also sits between none and four. Nobody in that group has said so yet.
  - Left sides don't look best on these numbers: about 11 s more in the box, about 0.3 s a lap back late in the stint. The
    probable two-tyre cars finished P3, P11, P13 and P14 in GT3 (car 38 P5, car 9 P6). Four cars, so weak.
- **Tyres or not, decided in the box** (12-16, from the same chat, a league driver's tip): where service is sequential the
  fuel goes in first, so there's time to read the tyre percentages once stopped and untick them. Car 9 expected 50s or
  60s, saw 77, 83, 85, 85, and was already in the air. His own were the same: LF 77, RF 83, LR 86, RR 89 after 24 laps.
  Suggested, not agreed: Soma reads the wear when he stops and says it while the fuel goes in ("Tyres are good, 77 at
  worst. Skip them?"). His to design: the threshold, the wording, and whether Soma unticks them. Not for IMSA rules.
  **Parked, his (12-16):** nobody knows the limit yet, so research first, with practice at Paul Ricard this week: pace
  against tyre % over a long run, and one side only (left or right) as an option, which he had not considered.
- **Pit command check in the sim** (12-13): the confirmed-strategy auto-set (`PitCommands.cs`) is untested in iRacing;
  a test drive with the tick on shows it in the black box.
- **Where each call is said** (12-13, his: "when we make radio calls, think about where they should be called; if not,
  make it happen"): go through every call's decision point against where it's said today.

- **Tyre change time in the briefing** (12-13, his yes): a row like the fill rate, measured from his tyre stops in this
  car. First data: Glen test drive, 4 tyres + tearoff, stall 20.3 s and 20.2 s (service 19.6 s and 19.4 s); iRacing's
  estimate was about 20 s. Needs the `PitSvFlags` tyre fix (Bugs) for test-drive stops.
- **Practice calls** (12-13, his): every lap's time; best lap; best sector. Sectors aren't in iRacing's telemetry:
  split by lap distance (his choice of split points, per track, or iRacing's own `SplitTimeInfo` from the session info).
  Goal (his): replace the HUD's optimal-sectors box, and ideally the delta bar (less immersive). A new best lap that
  was slow in a sector says so: "Personal best, 2 tenths slow in sector 1" (margin a setting), so he knows the
  theoretical best. Test drives can have a reference car: its sector times are a target too. Unchecked: the 12-13 test drive `20261213-144308` has only his car in telemetry and the session info; record a run with the reference car on to see if iRacing exposes it.
- **Practice debrief** (12-13, his, "something to explore later"): after practice, his telemetry laid out against his
  best laps (speed, braking, throttle, line by corner; sectors), to see where the time is. Pairs with the mechanic.
  **12-18, his:** a practice session breakdown too: fuel, tyres, laps and so on (what the session gave: laps run and
  which were clean, pace, fuel per lap, tyre sets and wear, stops), to see in one place. Content and layout his to design.
  **12-18, his, after a one-off page for the Glen practice** (https://claude.ai/artifact/9pLxCANEA5L2isRWwJ3egs): not a
  written-up page, a **Debrief tab that fills in from races.db, with a session picker** (any session, practice first).
  **Test drives included** (his: league races give the session details, but practising for them is a test drive).
  **12-19, his:** "the motivation to practice is believing there is time on the table; practice debrief should show
  hints of life in areas to improve." First try, a scratch script on his two Ricard test drives (12-17, 12-18): his best
  lap against his best of each corner, from any lap. 24 equal segments said 1.4 s, but neighbours trade time; summed per
  corner it's 0.66 s, mostly three corners. Brake points matched within about 10 m on every lap; the quicker corners
  carried 5 to 7 km/h more minimum speed. So a corner's line could read: time behind his own best there, and what that
  lap did differently (minimum speed, brake point, throttle). **His, same day:** name sections by turn number (his
  saved turns), and cut them at the end of long flat-out runs, since a corner's exit sets the straight after it. Tried:
  flat out = throttle ≥ 95 % for ≥ 4 s, cut 30 m before the earliest braking of any lap (my picks, settings later).
  Ricard: T1-T2, T3-T7, T8-T9, T10-T11, T12-T13, T14-T15; gains 0.12, 0.17, 0.13, 0.12, 0.07, 0.00 = 2:02.04.
  **Built 12-19/12-20:** sections per track (his edited on the Track tab, else Soma's picks from every session there),
  never cut at the line, timed from his line crossings (25 m apart); the Debrief's Sections table with each run's 2 %
  windows. Not built yet: the corner line (time behind his best there, and what that lap did differently), and a
  theoretical best from the sections.
  **12-19, his:** the Debrief's Incidents panel names where each place is by turn number or straight (his saved turns),
  not metres from the line (`incidentsTable` in `debrief.js`, the "From the line" column and the strip's tooltips).
  In a turn: "T3". On a straight, by the nearer end (his): "exit of T3" if closer to T3, else "entry to T4". **Built 12-23:** a
  turn is within 100 m of its marker (Claude's number).
- **Say when the plan doesn't fit the race** (12-20, his: "notice how you're warning of app behavior, the app should make
  this obvious ... HEY YOUR SAVED PLAN IS DIFFERENT THAN YOUR CURRENT SESSION"). Today: for a race with no plan of its
  length, the grid quietly uses his last-picked plan of another length (the Glen 12-20: 2 h 40 race, only a 90 min plan
  saved, stops 24 and 48). Wanted: the Briefing says it when the session's race is on screen, and the grid call says it
  with its fix. **His call (12-20):** plan from the fuel in the car and say so. **Built 12-20:** the grid call ("Your
  saved plan is for 90 minutes, not this race. Plan from the fuel in the car: ..."; placeholder wording). **Still to
  build:** the Briefing's notice. **Fuel call vs plan (12-20):** the fuel call's "one stop does it" counts a full tank
  to the litre; the plan holds back the margin and ends each stint in the box, so near the edge they disagree (golden
  12-15: "Plan: 2 stops, laps 25 and 50" beside "Short 26 laps on fuel, one stop does it"). **His split:** "the engineer
  is making sure the car finishes, the strategist is tryna optimize; engineer is watching that fuel number and makes a
  fuel suggestion to strategist, strategist decides what the new strategy is". A stint ends in the pit box, or at the
  line when the race ends. So the stop count is the strategist's alone. Open: does the engineer's fuel line still go on
  air? No burn known on the grid (his, 12-20): silent there; once his own burn is measured
  (the line after lap 3), the plan from the fuel, its stops as race laps, only if a stop is needed. Noted: that plan
  counts tyre age from the lap it's made, not the start.
- **Save a stop on the grid** (12-19, his): the grid plan Soma picks when none is saved leaves Save a stop out only
  because its estimate (about a litre a lap saved for a couple of seconds) isn't realistic. It comes back once a
  fuel-save test in practice measures what saving costs in lap time.
- **A rebuild of races.db in about a minute** (12-19, his: "17 minutes is insane"): recordings now read in parallel
  (5.6 min for 91). Next: read only the fields the builder uses from each frame (UTF-8 bytes straight to the JSON reader,
  not a string per line), likely several times faster again.
- **Cold tyres call** (built 12-21, the Glen debrief's D1; engineer calls, Cold tyres) (12-19, his: "too often I forget, and it caused the crash last week"): leaving the pits on new
  tyres or from the garage. Open, his: said at pit exit and again before the first big braking zone?; until when (corners,
  laps, or warm if iRacing gives live tyre temperatures on track for his car: check a recording first); the wording.
- **Setups over a race week** (12-19, his thought experiment): fuel cost is the car's (the ruler, measured first);
  burn, pace and tyre falloff are each setup's. Tag every run with its setup (the session info carries it), measure
  per setup, and the briefing uses the race setup's numbers. A week's programme: baseline, fuel plan, setup work one
  change at a time, lock, long run on the race setup. Kin to the practice programme.
- **Run plan display** (12-19, his: "a chunk of text"; not built): Claude's pick, one line that opens to its steps
  (as the evidence rows do), then later a live checklist
  that ticks runs off as Soma sees them ("Run 1 ✓ 85 L, 3 laps · Run 2: waiting for about 22 L").
- **Turn numbers rendered ahead** (12-19, his first out lap): each line took about 1 s to render, most of its 1.5 s
  lead; render the 15 lines on joining, like the countdowns.
- **Save a stop shows "best" on an unmeasured saving** (12-19): mark it unmeasured until a fuel-save test.
- **Tyre options in the race strategies** (12-18, his): no tyres and 2-tyre stops, a switch per strategy (Claude: set per
  stop, 4 / 2 / none; every combination is 27 rows at 3 stops). **The 2-tyre stop time is a gap filled from his own data**
  (Missing until he does one; the Glen's other cars said about 44 s against 33 none and 53 four, Tyres or not above).
  **Tyre wear cost** per lap, measured from his stints once fuel weight is taken out: lap = base + fuel kg × fuel cost +
  tyre laps × tyre cost. **Fuel cost is a placeholder setting for now** (his, from Gemini: 0.03–0.04 s per kg per lap,
  unverified; brief.md has 0.027 s/kg for F1 at Monza). Density per car from iRacing (`DriverCarFuelKgPerLtr`, 0.750).
  Worked check, the Glen practice 12-15: the second run was 0.35 s quicker with about 35 kg less fuel; at 0.035 s/kg
  fuel alone is 1.2 s, so tyres (and a cooler track) would be about 0.9 s over about 17 laps. Formula to strategy-math
  for his sign-off before it's built.
- **"Soma learned it" confirmations** (12-13, his): when a briefing number that was missing or thin gets new data, say
  so. "That stop was 20.3 s in the box. Pit loss is now 41 s." Fill rate, tyre change, box in and launch, pit loss,
  burn. Only on new information.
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
- **Spot 2 on road courses, automatic** (12-13, his, "probably"): the longest straight nearest the 50 % mark of the
  lap. Glen Classic Boot (the league layout) has no Inner Loop chicane, so the back straight is one long run.
- **GT3 restart line at the Glen** (12-13): he stopped level with the pit-entry barrels on his out lap, lap distance
  0.9567 (pit road starts at 0.9533). For the split start: his class may go after this point, and has started by the
  S/F line (league rule). Also kept (his, 12-13): fuel-only stops still exclude any stop with optional repairs on offer
  (the Glen lap 7 fill, 24.8 L in 11.0 s, stays out).

- **Rejoin report** (12-13, his, after the Southern National spin; wording waiting on his OK): once he's back up
  to speed after an off, a spin or a stop, the situation. In order: his place ("Down to P7" / "Still P7"); who's
  directly ahead on track ("lapping you" / "lapped car" when on another lap); the car he's chasing (the place
  ahead) only when that's someone else, with its gap and pace against his; who's directly behind on track, gap,
  faster or slower, lapping or lapped. Trigger (from every race recording): up to speed under green, below 0.9
  of pace, 3 s or more lost (a setting), back at 0.9 for 1 s; not after pit road or a caution (pit exits and
  restarts never got up to speed first). Wobbles and traffic lose up to 2.3 s; the 10 real incidents lost 3.2 s
  or more. The 12-13 case at 472 s: "Down to P7. P1 right ahead, lapping you. P6 is 9.9 seconds up the road,
  even pace. Behind, P11, lapped car, 0.6 back, 1.2 a lap slower."
- **Safe to rejoin** (12-13, his, the same spin: facing backwards, he saw the pack and waited, but didn't know
  the gap): the spotter says "Wait" (every 2 s) while a car is inside the safe gap at its normal pace, then "Safe
  to rejoin" when none is. Only after he's dropped from racing speed (not pit road, not cautions). Safe gap a
  setting, default open: 12-13 at 15.5 s laps with 12 cars, 5 s opened twice for half a second (446.5 s,
  462.5 s), 6 s never in 25 s; he took ~9 s back to speed and P1 caught him from 4.1 s.
- **Race updates in the call windows, a part at a time** (12-13, his): the rejoin report and the like are said
  in the call windows, rendered ahead. When the spotter steps on one, only the part he stepped on is said again,
  not the whole update. (Today a call is one clip rendered as it's played, so a cut repeats all of it.)
- **Overtime fuel reserve** (12-09, his, decided that night, not built; notes 12-09 "Late, decided"): only when
  cautions are likely. Caution rate = cautions per green lap so far (Pocono ~1 per 3); each green-white-checkered
  attempt ~3 caution laps + 2 green (measure from Pocono's late cautions); weight each attempt by its chance;
  reserve when the overtime chance passes a threshold (a setting, ~50 %). Up to 3 attempts at Pocono (the
  YAML's `GreenWhiteCheckeredLimit`); 12-13: Overstreet's Pocono strategy was sound until overtime (80 → 87 laps).
- **One countdown in the stall** (12-09, his, not built): once "Leave or lose a lap" runs, it replaces the repair
  countdown (Pocono caution 10 interleaved them).
- **Requests** (12-13, his, maybe today): he asks, Soma answers: car ahead, race update, best lap, and more.
  The rejoin report is the race update said on its own.
- **A third spot on long tracks** (12-09, later): tracks of 2 minutes or more might get three spots;
  then the management phase counts sections (spot to spot) instead of laps.
- **Gridding countdown in lap races** (12-09): SessionTimeRemain holds 604800 there; gridding lasted
  ~120 s in both 12-08 recordings. Count from GetInCar's start if that holds across more recordings.
- **Next car ahead, after a pass** (12-08): once a pass holds a few seconds (his number), the new car
  ahead: name, iRating vs his, gap, faster or not (recent laps). Claude's additions, his to cut:
  same lap or lapped; pitted / when (`CarIdxOnPitRoad`, now recorded); raced before (history).
- **Fast car coming through** (12-08): a very fast car behind on the same lap working through the
  field, or time until it catches him. Likely the caught call in reverse. (Cars lapping him: built
  12-09.)
- **Time until the yellow** (12-08): "yellow in 8 seconds". Needs where the incident is (a slow or
  stopped car ahead) and his speed. Our own wording (a common spotter feature).
- **Slow or stopped car ahead** (Claude, 12-08): `CarIdxTrackSurface`, speed near him. Safety.
- **Fuel** (Claude): "fuel to the end" / "short by 2 laps" (`FuelLevel`, use per lap measured);
  practice reminder before qualifying.
- **Pit road** (Claude): "limiter" if he enters without it (`OnPitRoad` + `EngineWarnings` bit);
  "traffic coming" at pit exit.
- **Session end** (Claude): finishing position, positions gained, best lap, iRating change.
- **Weather** (Claude): rain starting, track wetter (`TrackWetness`, declared wet).
- **Line report** (11-11): gap ahead, gap behind, time left in one line; every lap or on request.
- **Which split am I in**: the YAML has no split number; needs iRacing's data API (paused 12-01).
- **Other cars' flags** (`CarIdxSessionFlags`): "P5 has the meatball", damaged and catchable; may
  explain outlier catches (the 7.4 s one).
- **Oil pressure warning** (`EngineWarnings & 0x0004`, `OilPress`); check it doesn't fire on start.
- **Water temp in the draft (ovals)**: call the rate of rise before the light (`WaterTemp`,
  `EngineWarnings & 0x0001`). Threshold per car unknown.

- **Pre-race readiness** (12-10, his idea on a drive): before a race, the engineer says what's missing for
  this track: no clean lap (no track map), pit exit not learned, no fuel burn. Needs per-track memory: today
  the burn and pit exit restart every session; only maps persist. Then "carry practice burn into the race".
- **Track and car memory** (12-10, his rule: "any data we get from a race, save it for future races"):
  per track + car, kept across sessions: pit loss (drive-through, stop), pit exit, fuel L/min, lap times
  with conditions (track temp, wetness, weather), incident spots. Every live run is already recorded, so
  the store is built from recordings, and the old ones backfill it. Feeds pre-race readiness, the pit
  margin and fuel from the first lap. **Built 12-10:** the race database ([wiki/race-database.md](wiki/race-database.md)),
  read from every recording; left: practice burn into the race, pit exit kept, and the Prep page to see it.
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
  green burn + 1.1 laps reserve, all green; over a tank, "fill it, N stops". Qualifying not worked through yet.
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
- **iRating through pit cycles (12-10, his):** every place gained on track now says the iRating available (passes,
  wrecks passed, tows). Places that change because cars pit are less clear: his to work out (say it after the cycle
  settles? only for his own stop?).
- **"Radio call 1" at the start of a qualifying lap (12-10, his, a note, nothing decided):** the spot intro says
  "Radio call 1/2" as he passes each spot on the first lap of practice and qualifying; with spot 1 at the line (the
  default) on a short track, it lands as he crosses to start a timed lap, the worst moment. Open: skip it on the
  lap he starts a qualifying run, say it only on an out lap, or through the call-window queue.
- **What he knows (12-10, his idea, for later; he has more ideas):** Soma keeps track of what it has told him (his
  place, who's catching whom, being lapped, fuel, the iRating at stake) and says a thing again only when it changes.
  Tonight's "once per car until one of you pulls away" is the first piece. **Milestones as race updates** (his): at
  a milestone he wants a race update, but not things he already knows: the update says what changed since he last
  heard it. A tough balance, his words; design with him.
- **Race-start iRating calls wait for the grid (12-10, his, mid-race):** strength of field and the iRating line
  are said when the race session opens (gridding starts), often before he's in the car. Say them **once he's on
  the grid**: in his car in the world during gridding (iRacing's GetInCar / warmup). Claude's read; if he's never
  in the car before gridding ends, at "Gridding has ended". Order unchanged (broadest to most specific).
- **"When it's said" page, redesigned (12-10, his; not built, mock first):** the grid (about 27 calls x 9 moment
  columns, numbers behind taps) is hard to find things in. Instead: a list of calls in **fixed topic groups** (Cars
  ahead, Cars behind, Passes, Race & flags, Pits & fuel, Start & field, You), so changing a call's moment never
  re-sorts it; each row shows its name, a real example line and when it's said in short; tap opens one card with
  its examples, **only the moments that call can use**, and its numbers (a shared number says what it's shared
  with). The spot order stays one small drag card at the top. **Search for the whole app** (his: not one page):
  names, example lines, setting names ("oval", "iRating", "gap"). First-time guide: skipped for now (his call).
- **Learn the track live (12-10, his):** count calm stretches from his laps during the session and add them to
  races.db's, so a new track's windows (map green, queue) come within a few clean laps; and **"Look for new
  tracks" also reads new recordings into races.db** (today only a restart does, and Lanier showed no green).
  **Built 12-10:** frames carry yaw rate, brake, throttle and speed; the pipeline counts this run's clean laps at the
  track in use and adds them to races.db's, worked out again after each clean lap (map and queue); the scan button
  also reads finished recordings into races.db and the counts are re-read.
- **A car ahead goes off** (12-10, his design; answers the skipped `GainFromAnOffIsCalledAsAnOff`): say it
  when it happens ("Heads up, P9 went off"), or at the next spot, only when that car is in a window ahead (or
  will be after the off). Then the lap's caught call leaves that car out, so a gain from its off isn't called a
  catch. Open, his: the window (Claude's default would match the fastest-behind range, 10 s, as a setting);
  now vs next spot vs start of a straight. Off = `CarIdxTrackSurface` off track (the 7.4 s case: P9 off 4.8 s).
  Not when the yellow call covers it (his, 12-10): only past the yellow range (600 m, `Yellows.cs`) but inside
  the window, where the car matters to his race but he won't drive up on it.
  **Decided 12-10 (his):** it goes through the call-window queue, the first call to use it. Every queued call
  carries a relevance check, run each frame, and its line is written when a window opens, not when it's raised.
  Went off: **said once that car is back up to speed**, with the time it lost ("P9 went off, lost 4 seconds, now
  3.1 ahead"); a meatball before it's said adds "has damage". **If he passes the car while it's off or
  recovering, it's not an overtake**: no pass call, and the went-off call says the gain ("P9 went off, you're
  up to P8"). Dropped when the car leaves the 10 s window, or when it's old: **30 s or one of his laps,
  whichever is first** (30 s is old news on a 15 s track; both settings).
  **Built 12-10 (his calls through the evening):** said once the car is back up to speed (pace ≥ 0.9 for 1 s,
  pace = how fast iRacing's estimated lap time runs for it), naming it by its place **when said** (in a wreck
  two cars each went off as P9). Stale after 20 % of his lap (30 s before a lap time). **If he passes it first,
  he saw it:** no overtake, no went-off call, just his place, merged over 5 s ("Up to P13"). **A tow ahead is
  said** ("P9 towed": out of the world or into its stall without pit road). Through the call-window queue
  with the racing rule. Checked on Daytona 12-09's lap-1 wreck ("P9 towed", "Up to P13"); the 10-20 P6 off was
  inside 600 m, so the yellow had it (`went_off` fixture).
- **Straights as call windows** (12-10, his): beside spot 1 and 2 (the lap calls), every straight on the track map
  is a window for ad hoc calls (a car going off, pit margin, reminders), so nothing lands in a braking zone.
  Found automatically from the traced lap (low yaw rate, notes 11-14), and he can mark or unmark them on the map.
  Ties to Spot reminders and the 10-10 rule "hold non-urgent messages until a straight".
  Timing (his, 12-10): not at full throttle (he's still sorting out the exit), but once he's straight. Claude's
  plan: the window opens where the wheel straightens on the traced lap (yaw rate settles), not at the apex or the
  throttle; the line is rendered ahead (Kokoro takes 0.2-0.7 s, notes 12-06) so it starts on time; a call that
  won't finish before the next braking zone waits for the next straight. Opening point a setting per straight.
  **Decided 12-10 (his, from the Spa and Daytona maps):** windows come from what the car does, not the wheel
  (his wheel sits ~5.6° on Daytona's straights). **Calm** = off the brake, and turning under 2 °/s, or flat out
  (throttle ≥ 95 %) and turning under **14 °/s** (a setting; rule A). Spa: sector 3's sweepers, Kemmel from
  Raidillon and the run down to Eau Rouge open; Eau Rouge, the tight bend before sector 3, Blanchimont and the
  chicanes stay closed. Daytona: the whole lap is open. A stretch is a window when he was calm there on half
  his clean laps, summed over every recording at the track. **A call is said only if it finishes inside the
  window** (its length is known: the line is rendered to a WAV before it plays). **Racing rule:** a call that
  can wait holds while a car is within 0.5 s ahead or behind (the attacking range) or alongside. Spot 1 and
  spot 2 calls keep their own timing; the windows and the racing rule are only for the ad hoc calls.
  **Built 12-10 (step 1):** `StraightBins` counts calm per 1/400 of the lap into races.db (`track_bins`,
  builder version 3), `StraightWindows` finds the windows, the settings map draws them in green with the
  14 °/s slider. **Step 2 built 12-10:** `WindowQueue` holds "Call window" facts until a window with time left
  for the line (0.36 s a word), not racing anyone; a track with no windows yet says them at once. First user:
  the went-off call. Live, the window is checked against the estimate, not the rendered WAV (next step).

- **Every call carries its fix** (his pinned rule, notes 10-11; he raised it again 12-10 reading the fuel math:
  "a radio call with a problem is useless to me"). Fuel short at the line today says "Short 2 laps on fuel, one
  stop does it": a direction, not a fix. Options to price, in code: **save** (the % per lap needed = short ÷ laps
  left; possible only if it's inside what he's shown he can save at this track, and its lap-time cost), **stop**
  (box by lap N, add X L; cost = pit loss), **wait for a caution** (ovals; a gamble, say so). Say the cheaper
  one: "Short 2 laps: save 4 % a lap, about 0.2 s, or box by lap 30 for 9 L." Needs: measured pit loss, and a
  fuel-save test in practice (normal laps vs lift-and-coast laps: litres saved and seconds lost). Then go
  through every call for the same rule.

- **Proximity per lap in the race database** (12-10, his: to tell a traffic lap from a clean one when reading
  fuel burn). Per lap of every car: share of the lap spent within 0.5 s of a car ahead and of a car behind (from
  `CarIdxEstTime` gaps each frame), so the draft and traffic separate from mistakes. Today only the gap at the
  line exists (fuel report: https://claude.ai/artifact/3LmnPj3guhfpAA8cjeBWi2).
  His refinement (12-10): direction matters. Close cars **ahead** = traffic (saving forced on him, or the draft);
  close cars **behind** with no one ahead = any saving was his choice. Keep the gap signed (+ ahead, - behind)
  or as two columns, so a slow lap can be read as traffic, chosen saving, or a mistake.
  His column (12-10): **share of the lap spent behind a driver** (0–1, by lap distance), and the same for a driver
  close behind. A share reads the same at every track and lap length, where seconds don't. Per frame (10 Hz),
  for every car: is a car within the gap ahead (by `CarIdxEstTime`), and how far did the lap advance. Gap a
  setting: **attacking range, 0.5 s** (his, 12-10: inside it the car ahead changes his inputs, on a road course
  or an oval; at 1 s on a road course he is still pushing, and on the tail is about 0.3 s). A car in the pits
  doesn't count.
  On ovals a car ahead is also the **draft** (12-10, his): faster at the same fuel when flat out, and less fuel
  where he can lift (Pocono: 0.1 L a lap less). A slow lap at the same fuel there means the tow was lost, not saved.

- **Fuel rate by race type** (his call, 12-10): L/lap for lap races, L/min for timed races; see
  [wiki/strategy-math.md](wiki/strategy-math.md), section 1. Small change in `Fuel.cs`; goldens of lap races will
  move slightly.

- **Pit loss, measured on purpose** (12-10, his: race stops are sloppier than a clean measurement). A formal
  number per track and car wins over the race database's average. Claude's suggestion: a "pit test" in practice
  (a clean lap, then a lap through pit lane at the limit without stopping; Soma times the difference = the
  drive-through) or typed in by hand. Race stops stay as the fallback and a check.
- **Fuel and tyre test** (12-11, his idea: a long stint and a short stint, both on fresh tyres; Claude drafts the
  details, his sign-off pending). Measures lap time per kg of fuel and per lap of tyre age, per car (and
  conditions), which one stint can't separate. Draft: stint A, fresh tyres and a full tank, about 20 clean laps;
  pit for **tyres only, no fuel**; stint B, fresh tyres on what fuel is left, about 5 laps. A's early laps against
  B's early laps (same tyre age) = the fuel effect; A's last laps against B's first (same fuel) = the tyre effect.
  Fit `lap = base + a × fuel kg + b × tyre age` over both stints (fuel kg = litres × `DriverCarFuelKgPerLtr`).
  Drop out-laps and laps with a car close ahead; keep the track temperature. Lap counts are set by his lap-to-lap
  spread (to measure from races.db first). See [brief.md](brief.md), open questions 1 and 2.
- **Sectors** (12-11, from the Nordschleife paper; his: "we're not tracking sectors yet"): lap times per sector,
  for the lap-time model per sector (fuel and tyre effects differ by sector) and maybe sector calls.
- **Stale skipped test:** `RecorderTests.EveryYamlTickIsAFrameTick` says the C# recorder isn't written; it is.

- **Strategy math sign-off** (12-10, his rule: "if I know the math and agree to it, it's still my plan"):
  [wiki/strategy-math.md](wiki/strategy-math.md) lists every formula with **?** on Claude's unapproved
  choices. Go through them with him; each answer becomes a setting or a test.

- **Priority reminder** (12-10, his): when catching the iRating line and close to the DQ, say both, e.g.
  "Catching P10 for the line. 2 from the DQ, don't get DQ'd." Remind him of his race goals (finish, then the
  line, then time; [wiki/strategy-math.md](wiki/strategy-math.md)), not a decision made for him.
  Trigger: the catch projection on the car at the line position + incidents within N of the DQ (N his).
  Wording his.
  The two lines differ (his, 12-10; e.g. 17x drive-through, 32x DQ): the DQ costs the finish (priority 1);
  the drive-through only costs time, so pushing past it can be worth it when the cushion behind is
  bigger than a drive-through. The call then says the cushion: "a drive-through costs 25 s, P13 is 40 s
  back". Needs pit loss (drive-through time per track), not modelled yet.
- **Pit margin** (12-10, his; F1's "safety car margin"): if he had to stop now, who behind gets by?
  Margin to a car = gap − stop loss (drive-through or a stop; cheaper under caution); with that car's gain
  per lap, laps until the margin is gone. "P13 is 40 back, gaining 0.5 a lap: your drive-through cushion
  is gone in 30 laps." Catch projection + pit loss; also the basis for "pit now or stay out".

- **Spot reminders** (12-09, design): his own points on the track map with a word to say there, as in
  the ACC Soma ("TC" where he needed min TC at x). The map and spot picking become part of the
  design, not just the two lap-call spots. Related: corner reminders (11-14 notes).

## Driving feedback

- **Watch my splits**: projected lap ≈ reference + live delta (`LapDeltaToBestLap` and siblings,
  each with `_OK`); which reference, and what to say.
- **Start reaction time**: green to throttle onset; needs 60 Hz around the start (recordings are
  10 Hz).
- **Braking smoothness**: pick one measure first (spiky application, ragged release, pumping);
  pedal traces need more than 10 Hz.
- **"Keep me posted on X"** by voice: a watch list, topic → how often; needs the voice router.

## People and track

- **A People tab** (Claude, 12-08): everyone he's raced, how often, how he finished against them.
- **Familiar driver near him** (Claude, 12-08): "car ahead is Smith, you beat him at Spa".
- **Mini sectors** (12-08): timestamp every car at N points (interpolated between 60 Hz ticks); a
  true gap at any moment. Builds on the on-track order.
- **Track maps for tracks not yet raced**: today a map exists once a lap is recorded there.

## Voice and app

- **Render ahead the other lines known before their moment** (12-23, the sweep after the Ricard debrief's A2): the incident
  line now renders during its 2 s settle; the after-pass gap waits 5 s and the went-off call waits for the car to be back
  up to speed, so both could render while they wait. Measure each one's render time in a log first.

- **Hold and repeat** (12-09): Soma steps on him in voice chat. A wheel or Stream Deck button holds
  the engineer (calls queue, stale ones dropped); another repeats the last or the held calls. Then
  automatic: wait while anyone transmits on iRacing radio (`RadioTransmitCarIdx`), or on his mic
  for Discord. "Soma, stop" by voice needs the router. Open: wheel or Stream Deck.
- **Tap-to-edit fields per call** (12-09, built for milestones and After a pass): more calls get
  their numbers there (incident close-to-line 4, tyre thresholds, yellow range, pit marks).
- **Chat out of the seat** (12-09): the What Soma said tab becomes a conversation, e.g. strategy
  before a race. Needs the voice router / LLM.
- **Incident debrief** (12-09, not priority): min / max / median incidents after the race (others'
  counts arrive in the last YAML, after the flag), or a race debrief page.
- **Race prep / practice** (12-09, later): what Soma does outside the race; his officials serve as
  practice for the endurance races.
- **DRE's voice commands as a menu** (12-13, his: "make note of them for soma ... haven't dug into what i want"):
  [dre-commands.md](dre-commands.md) lists all 521 commands from DRE, the app he used before, plus how DRE
  understands a request (one slot for any driver, split then match by meaning) and Claude's picks that feed the
  items here (Requests, Keep me posted, Pit margin, Hold and repeat, Weather). Nothing picked yet.
- **Kokoro dials** (12-08): per-voice speed (the 1.2x "Soma ready." showed it matters), blends.
- **Australian voice** (12-08): Kokoro has only American and British English; look at other engines.
- **Voice personalities**: traits → voice, speed, and a wording set; wording is the bigger part.
- **Tester warnings**: when Soma meets something it doesn't handle (an unknown session type),
  say it once, log it, list it at shutdown; switchable.
- **Hide / show the track map's legend** (12-20, his: "a toggle to hide/show track legend (preferably on the legend)"):
  the "On the map" key box over the Track tab's map (`mapkeybox`, settings.html) covers part of the track. A toggle on
  the box itself folds it down to its heading and back; remembered between visits.

## Debt

- **Closing any copy of the page can end Soma** (12-09): the close beacon stops Soma unless a page
  polls within 5 s; a minimized window's timers are throttled, so a second page (a reload, a headless
  screenshot) closing ended it at 08:26. Count open pages, or have only the app window send it.
- **Ruff over baseline in the old Python** (12-09): `src/soma/player.py` SIM102, `src/soma/session.py`
  PLR0911 + SIM102 (his WIP `f9a10f5`), so CI's ruff step fails. His code; or delete `src/soma`
  (reference only since C#).
- **A second event in one run gets no soma.log** of its own (one log mirror per run).
- **Session YAML lags telemetry ~0.8 s at an event start**: those frames are skipped and counted as
  frame errors (12-08 race 2); harmless, could be expected rather than an error.
- **Tests can't run the recorder** (needs IRSDKSharper data): the per-event folder switch is
  checked by review and the split tool, not a test.
- **Python version** (`src/soma`, `tests/*.py`): reference only since the C# switch; delete when
  nothing needs it. `trim_recording.py` and `split_events.py` stay (tooling).
