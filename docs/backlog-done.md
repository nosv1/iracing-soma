# Backlog: done

Bugs from the [backlog](backlog.md) once fixed (his, 12-23: "if bugs get fixed, lets move them out of the backlog into an
archive of some sort so backlog stays lean and relevant"). Newest first; each says when and how it was fixed, then the
entry as it stood. How the code works now is in the [wiki](wiki/README.md).

## Built 01-02

- **Test drives are practice; Box for fuel in practice** (built 01-02 on `claude/trip-bugs`, his calls that morning). iRacing names a
  test drive "Offline Testing", which read Unknown: now its own session type, and every practice gate reads one check
  (`SessionTypes.IsPractice`): the best-lap call (his "No new PB call?"), the spot intro and the practice briefing lines join the
  turn numbers, minimum speeds and burn lines that took Unknown before. Practice and test drives keep his burn (practice's own:
  the race's first line starts the race's) and "Box this lap or you run out next lap" comes past pit entry when the fuel won't
  reach the box the time after next (the session's clock for the finish, a test drive's a week), no service (his: he sets the
  fill); "Box, box" follows it as in a race. Found on the way: cars appearing in their stall (getting in, a reset, a new session)
  read as pit entries, so the Ricard practice learned its entry at 0.013 for 0.93 and the call came a lap early; a drive-in is
  now never a car appearing in its stall (a first try that also left out cars coming back from a frame out of the world
  lost a real call in the 12-18 race's golden, P4 driving in after a blip). The sweep: every `SessionType.Practice` and `Unknown` gate; the
  race-only gates the burn now reaches (the window, the service, the stop counts, the car pits: all still race-only); the pit
  entry event's readers (a penalty served, a car's stop, the leave count: all want drive-ins); pit exits (a car leaving the world
  reads -1, already left out); the wiki's box and best-lap lines; the panel's examples (the race's fuel line wasn't there either).
  The entries as they stood:

  - **Test drives aren't practice** (12-28, his voice notes 17:46 "No new PB call?" and 17:52 "No box this lap call?", Motegi
    test drive `20261228-170539`). iRacing's test drive isn't a Practice session (Soma reads it as Unknown); the best-lap call
    takes practice and races only, so no personal best was said. The turn numbers and minimum speeds take Unknown as practice.
    The box call: not checked (it works from a race's length). Sweep every `SessionType.Practice` gate for the same.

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

- **The Debrief's Incidents from the session's count** (built 01-02 on `claude/trip-bugs`). The tile and the count against the
  field read one count: the session's, or the last logged when higher (races.db: 5 of 275 sessions differ; 12-08's second server's
  lone qualifying read 0x for 1; the Glen 12-15's 7 is a second recording of one server, which the Debrief doesn't list; two older
  practices' counts read 0 with 2 and 3 logged). The sweep: nothing else reads the log as a
  count. The entry as it stood:

  - **The Debrief's Incidents from the session's count** (12-26, left from the incidents fix): the Debrief's Incidents tile and its count
    against the field take the last total in `incidents`, which misses a count he already had when the recording began (the Glen practice
    12-15: 7, the table has none). `sessions.incidents` is right for every session since the repair (12-26): read that instead. Also noted:
    `reason_out` says "Running" for him in all 79 races, because he always leaves before iRacing posts how a race ended (the Debrief works out
    "Stopped" itself); `drivers.incidents` is 0 for every car until the results post, which the Debrief already reads as "not known".

## Built 01-01

- **Answers never thrown away; Heard this run** (built 01-01 night on `claude/requests-never-dropped`, his asks after the Motegi race;
  never on the backlog). An answer (Say again too) has its own queue before any other engineer line and waits for the air however
  long (21:17 that night: "Say again" dropped behind a 6 s gap call); every line's 5 s wait no longer counts its own voice's line before
  it (83 lines dropped so in 12 days, "Box in 5" twice). The Ask tab's Heard this run: every question, the ones with no request first,
  with the clip and Add to. The Fastest class box shows the real best and the percent beside it. As he gave them:

  - (01-01, his) "requests need to never get thrown away"; "need a cleaner way to see requests that didn't get triggered"; "The
    fastest class lap needs to show the percent slower and also the actual".

- **Fastest class lap from the session** (built 01-01 on `claude/quali-fastest-class`, his design in chat that evening, "release when
  done"; never on the backlog). The briefing's Fastest class box shows Soma's lap greyed: the field's best lap in the latest session
  with one (practice, qualifying, then the race, live), 2 % slower (a setting; his four multiclass races' fastest class ran 1.7 to
  2.3 % off pole). "n/a" with one class or no lap yet; a lap he types wins. The request as he gave it:

  - (01-01, his) "can we auto fill this when quali finishes if we have the numbers for it?"; "i dont ever need to input it unless
    soma doesn't know it"; "use the latest best gtp lap (don't need to save in db, just update it in real time for the current
    session)"; "empty should be n/a or some hint".

- **Tank size beside the car's usual** (built 01-01 on `claude/briefing-tank-size`, `4b045bf`, his go: "that one's good to merge",
  after a screenshot of the Race card). The Tank box reads "(2.2 laps) · 25 % of 106 L full": the tank the plan uses as a share of
  the car's tank as built (the session's, else the biggest races.db has had for the car). The entry as it stood:

  - **Tank size beside the car's usual** (12-30, his: "show the car's usual tank size in the briefing tab next to tank size as a
    percentage and as a full tank"). Beside the briefing's tank size: the car's full tank in litres, and the race's tank as a % of it.

- **Box call before the braking for pit entry** (built 01-01 on `claude/oval-box-spot` for ovals; his design: "make the box call on
  ovals at spot 2"). The Chicagoland recording showed it: "Box, box" at 56 % of the lap, the start of the call window before pit entry
  (89 %), and he brakes for the pits from 59 %. On an oval it's at spot 2 now (his to place per track, halfway by default); road
  courses keep the window, their remainder an entry in Pit stops. The entry as it stood:

  - **Box call before the braking for pit entry** (12-30, his, ARCA Chicagoland `20261230-191349`: "i missed the bloody pit entry, box call
    came too late compared to when i needed to brake for pit entry"). A bug. "Box this lap" 19:59:26, "Box, box" 19:59:50; he missed the
    entry, called again at 20:00, stopped 20:00:34. The last box call's place is before where he brakes for pit entry, measured from his
    stops on record at the track, not at the entry line. Check its twin, Box call buried. Test from this recording first.

## Built 12-31

- **Pit wall for watching a race back** (built 12-30 and 12-31 on `claude/pit-wall`, merged 12-31 in `1814fc5`, his go: "release it";
  full run 1623 passed). How it works: the wiki, How the code works. Left open: Pit wall live on a site (App). The entry as it stood:

  - **Pit wall for watching a race back** (12-30, his, by voice; building on `claude/pit-wall`): his stream video plays in the page
    with Soma's pit wall beside it, so he sees what Soma thought against what happened on track. His: "when I do watch the race
    back, I can run that while I watch the race. So I can see what Soma thinks the numbers are in terms of strategies and other race
    outlooks versus what's actually happening on track."
    - **Video:** YouTube inside the page, with a pop-out for a second monitor, or picture-in-picture, dragged anywhere over the pit
      wall. Any playback speed ("I also don't want to have to watch it in 1x speed"): the pit wall follows the video's clock.
    - **Sync:** pick the session the video shows (qualifying too), line up one point (video time and recording time), play. Switch
      to the race and line it up the same way: each session keeps its own point. The page says Sync / Unsync / Synced (his word, 12-30:
      "sync" instead of "link").
    - **Saved in Soma** (12-30, his: "starting to feel like a database now. As soon as I paste that link into a recording, that needs to
      be saved. That way I don't need to go back and forth... I don't need to go find the link again. And then this link can be for
      multiple sessions, which means I need to be able to either pick multiple recordings for that YouTube link"). Built on
      `claude/pit-wall-videos`: a pasted link is saved with the recording picked (`history/videos.json`), picking a recording loads its
      video (the latest, if it has several), "Add this video to another recording" covers a stream with practice and race recorded apart,
      and Follow video moves between those recordings' sessions. Recordings with a video are marked in the picker.
    - **Events** (12-30, his: "we need a list of events somewhere so i can just click green flag and it'll jump to that moment in the
      playback"): a tab beside What Soma said; flags, cautions, his stops, incidents and laps, other cars' stops, each kind a chip.
    - **Typed clocks** (12-30, his: "need to be able to type the time i want to link with, so maybe those clocks at the top are
      inputtable?"): Session, Since green and Video take a typed time; Video moves only the video, so he can line up by numbers.
    - **The race runs green flag to checkered** ("chop it there").
    - **The look:** his friend's pit wall mock (12-30) is the vibe, not a copy: conditions; incidents, iRating, safety rating;
      inputs; pit stop and fuel (window, if you pit now, fuel a lap, laps and time of fuel); the relative; standings by class (gap,
      last lap, against you, best, stops, PIT and OUT marks). The layout is designed later.
    - **Strategy stays off the stream** (opponents watch it): the pit wall is his page, not the overlay.
    - **Layout pass (12-30, his, after his first look):** "might be able to be smarter about what's sized how, relative might be able
      to be bigger, a track map could be interesting, conditions panel doesn't need to be that big"; a hollow fuel bar ("maybe a hollow
      bar to show the whole time": the race left outlined, his fuel filled, the stop ticked); "gas/brake/wheel inputs ... and gear";
      in Events "lap times next to these" and "what happened on that lap, 1x, pit, caution, black flag, etc". Built on
      `claude/pit-wall-layout`: conditions one line in the fuel panel, a reason in place of a big dash, the relative full height, the
      map, the inputs, the lap rows. Passes per lap: places in class only (Soma keeps no list of passes yet).
    - **His bugs after the first look (12-30):** "nudge buttons don't seem to work" (they work, but a tenth moved nothing visible and a
      nudge moves the wall, not the video: each nudge now says what it did); "the events suggest fuel only for every driver" (a
      guess from how long the car stood, now said as one: "probably fuel only").
    - **His second look (12-31):** "the inputs graph is jittery" (it was drawn from points read between the tenths at the clock's
      phase, so its shape changed every draw; now the samples themselves, slid with the clock, and the video's clock steadied
      between the player's uneven reads); "i was expecting the nudge buttons when synced to back and forward the video too" (now
      they do; to fine-tune a sync: Wall vs video, ±0.1 and ±0.5, saved as pressed). "the nudge buttons change locations based on top bar's
      text" (the changing texts now sit in boxes of their own width). "for some reason it switches sessions" (an Unsync took the race's
      point away and Follow video went to the qualifying one; a session without a point now stays, and the grid and formation lap,
      before the race's point, count as the race). "i keep wanting to resize the panels manually" (the gaps between panels drag, saved
      on this PC per layout, a double-click puts them back; the video's height follows its column). "this ui aint it": one transport
      row, syncing under the video, the link in a menu (his pick of two).
    - **Later (his):** the same pit wall live on a site during a race, so a friend watching the stream or spectating has it without
      being in the race. The stream overlay on Soma's numbers, live rather than static popups, is in the broadcasts repo's backlog.

## Built 12-28

- **Mutation testing's holes: the fuel math** (12-28, same run; his: "handle the test for the fuel math real quick"; branch
  `claude/fuel-math-tests`). `FuelMathTests`, by hand: which laps count for his burn (the lap just done; under 20 L and over
  nothing, each edge; not with fuel that went up, a lap of no time, a caution or pit road on the way round), litres a lap at his
  median lap (odd and even counts, any order), only the last five laps, the error bars (least and most, none before five), the
  earlier races' burn only when it's one; the plan's guards one by one (no fuel and the last lap are plans), a full tank making it
  exactly, the tank unknown, one stop counting the fuel from the lap's start, the live plan's tank keeping the box's margin (road
  against oval); the plan other calls read is the green one; an empty tank at the line is said; said again every set laps; the
  caution call a minute apart (30 s quiet, 60 s said). `TheStintKeepsTheBoxsMargin` gained mid-lap fuel and exactly to the end.
  Stryker after: `Fuel.cs` 145 to 189 of 200. Left: six argument checks, and five that can't change an answer (0 minutes is 0 L
  either way; the burn is never 0; below zero the plan is null either way; a median is the same sorted either way). No code changed.

- **Tyres at the stop before a short last stint** (12-28, his: "fix the strategies splash and dash including a tire change";
  commit `5ebda4a`, branch `claude/splash-tyres`). At the stop before the last, when the last stint is no longer in whole laps
  (an even one too, his 12-28: "yes"), the set won't reach the flag and a new one from there will, the tyres go on there and
  the last stop is fuel only (his old sheet's flex stint). Briefing, grid plan and box call share it. With it (his, 12-28: "should
  match briefing and calls"): a set's life counts green running only in all three (his rule from the Motegi plan; the formation,
  cautions, reserve and fuel left at the flag no longer count, so Motegi's 169.1 L fits his 160 % and takes no tyres), and the
  briefing's Box ahead row prices the picked strategy's first stop. The Glen's Full, then even (24, 16, 14) and Even stints
  (18, 18, 18) change at stop 1. The entry:
  **Tyres at the stop before a short last stint** (12-28, his voice notes 18:07): "The amount of not optimal it is to take
  four tyres on a one or two lap stint, we got to fix that. The full tank strategy goes full tank, full tank, splash and
  dash, the four tyre stop, the last stop." "If the final stop is going to be a splash and dash or a shorter stint, that tyre
  switch should go to the stop before it." Today a set lasts 1.5 of the car's tank (his, 12-14) and goes on at the stop where
  it runs out.

- **Lap time, fuel and tread chart** (12-28, his: "were gonna need a chart for lap times vs fuel vs tread percent", "in the debrief
  somehow either as pop out window or expandable window"; branch `claude/debrief-tyre-age`). Never an entry: asked for and built
  the same evening, on the tyre age it reads. A button in the Laps panel opens three charts on one lap axis; how it works in the
  wiki, How the code works.

- **His tyres lap by lap in the Debrief** (12-28, his: "the laps panel should show when I'm on new tires, or show the tire age per lap.
  Because just because I pit doesn't mean I took new tires ... just assume it's linear"; branch `claude/debrief-tyre-age`). The Laps
  table's **Set** (laps on the set, "new" on a new set's first lap) and **Tread %** (the most worn tyre, straight between readings; each
  tyre in the hint). A new set is told by the readings, not a stop: tyres changed, or a reading above the one before (Motegi 12-28, the
  lap-31 garage reset: 0 changed, 70 % in, 94 % at the end). `TyreAge.cs`, `TyreAgeTests` (by hand, and the Motegi drive from races.db).
  No builder bump: stops and the session's end reading already had the tread. Asked for in chat, no backlog entry before.

- **Minimum speeds in practice** (12-28, his: "in my old ACC Soma, I had it in practice telling my min speeds through
  corners"; "that's actually useful"; commit `d53b847`, branch `claude/min-speed`). Never an entry: asked for and built the
  same evening. "Turn 5, 4 slower" on the way out of each turn against his best green lap's, from 3 km/h off up to 25 (the
  Practice tab's Minimum speeds panel). Driven the same night at Motegi (`20261228-170539`): "useful". He merged it
  expecting it to go by section later: that, and which lap it's against, are the entry Minimum speeds, next.

- **Save a stop's tyres** (12-28, his: "Let's fix the strategy bugs"; commit `b3b0449`, branch `claude/min-speed`). Never an
  entry: found in his question that evening ("22 seconds quicker if you can save that much"). 21 s of it was the tyre change
  the two-stop plans took and Save a stop didn't, because a set's life counts in litres and a saving burn uses fewer. Its laps
  now count at the push burn; the strategy lines age a set by the litres burnt on it, as the live box call does; the Stints
  row reads the strategy's own tyre stops. Left open: Tyres at the stop before a short last stint (the tyres page).

- **Mutation testing's holes: the fuel calls** (12-28, same run; his: "lets keep grinding through this"; branch `claude/fuel-tests`).
  `FuelTests`, `FuelWindowTests`, by hand: the first line after the plan quiet when the fuel keeps to it (his, 12-20: a stop already
  passed, one lap off, to the end with and without a stop left), only the first line; the leader's one more lap only when the fuel
  covers the laps but not one more, and only within 0.5 s a lap (each edge exact); the stint keeping the box's margin (road 1 L, oval
  1.1 laps); the stint's minutes by his best, else iRacing's estimate; the line after leaving the box quiet. The window: "no room to
  box early", once a stint, a stint starting open quiet, leaving the box afresh, open only at a line, not at a line in the pit lane,
  two laps of fuel, no change said without the error bar, forgotten out of a race. Stryker after: `FuelWindow.cs` 79 of 83 (left:
  argument checks, a reset the next line overwrites). `Fuel.cs` 145 of 200: the overnight 86% hid 84 timeouts; what they hid (the
  burn, the plan's math) is the next entry. No code changed. The entry as it stood: "Fuel (86%): silent when the plan holds
  (`AtLine`), laps from the fuel in the tank (`StintLaps`), the one-more-lap edge."

- **Mutation testing's holes: leaving the pits** (12-28, same run; his: "start with step 1. We'll work out the who's due to pit
  later"; branch `claude/pit-leave-tests`). `PitLeaveWatch`, the leave-or-lose-a-lap count, scored 62%; the goldens said its lines
  (the Glen 12-20, Bugatti 12-09, Pocono 12-09) but weren't in the run. `PitLeaveTests`: the Glen's 4-minute repair and Bugatti's
  let-by from their recordings (`glen_long_repair`, `bugatti_let_by`; each "Go now" checked against when the leader really reached
  pit exit: 22.2 and 21.6 s on, his drive out, cushion and out lap), then by hand: the line ready ahead, each mark once, two marks
  passed together, after "Go now" only that car, a new stop counting everyone, the counted car kept to "Go now", the repair he'd
  leave (once a stop; the sum), the leader on the line, who goes by with the leader (class, ahead on the road, a 2 s string), the
  pace car under caution (and a jump that isn't its speed), only in a race, his out lap by his typical lap and their gain (by his
  best before a typical). Stryker on the file after: 164 of 218 measured (left: exact decimal ties, equivalents, due to pit by his
  call, the caution let-by). No code changed. Left as a smaller entry: due to pit; the caution "Let the leader by". The entry as it
  stood: "Leaving the pits (`PitLeave`, 62%): who to let by, who's due to pit, the time to the exit."

- **Mutation testing's holes: the pace car's pack** (12-28, same run; his: "let's keep it the chaining method ... as soon as it's
  all one clump"; branch `claude/pace-car-pack-tests`). `PaceCarWatch`, "Pace car in turn 2" while he catches the pack, scored
  63%. The pack was the car right ahead within 150 m: at Pocono 12-09 (3369 s) a car slowing for the caution put him in it with the
  pace car 3,354 m on, and the calls stopped. Now every gap in the line from him up to the pace car is within 150 m. His other
  idea, every car within 5 % of the pace car's speed, measured over 17 cautions: it held at Talladega's short lines, rarely at
  Pocono's (0 to 38 % of the time, never in 4), so left out. `PaceCarWatchTests`: the Pocono caution from its recording
  (`pocono_strung_out`), then each edge by hand: every gap, the hold and a break, cars on pit road or off, his speed, staying in,
  pit road, race / oval / running, a stopped pace car, a car on the line, a place exactly 6 s on, a half-lap jump. Stryker on the
  file after: 72 of 78, null checks aside (left: exact floating-point ties at 150 m, 300 m, 1.3x and 1.56x, and two that can't
  change the answer). The entry as it stood: "The pace car's pack (`PaceCarWatch.UpdatePack`, 24 survived)."

- **Tyres on ovals: the green stop** (12-28, his: "when we're pitting with green flag and we're at the tire change ... we can
  have that call for a green flag pit stop too. And then it'll be on me for now to manage the risk"; "this will be for ovals";
  branch `claude/oval-green-tyres`). The box call's service on an oval was always fuel only; now "4 tyres" when the caution
  call's even share says this set has done its share (`TyreStintWatch`, a set limit needed; without one, fuel only as before).
  Road courses keep their rule. Left: the grid plan (Tyres on ovals in the grid plan). The entry as it stood: "Tyres on ovals
  (12-13): fuel only by default for now; tyres there go by green running and more, his to design."

- **Mutation testing's holes: tyres or not** (12-28, same run; his: "we can test the tire advice as it stands"; branch
  `claude/tyre-stint-tests`). `TyreStintWatch`, the caution pit call's tyre half on ovals, was run only by the goldens.
  `TyreStintTests`: the even share, caution laps shrinking the race, all green under 3 laps, a new set and a new session
  starting their counts, only race laps past the first, his planned sets capping the sets left, no advice without a limit,
  laps left or a race, take once the set has done its share. Stryker on the file after: 44 of 45 (left, a counter's
  starting value no test can see). No code changed. The entry as it stood: "Tyres or not (`TyreStints.Advice`): never run by
  any test."

- **Mutation testing's holes: the caution's moments** (12-28, same run; his OK; branch `claude/caution-clock-tests`).
  `CautionClock`, the first line under the caution and the first after a whole lap with the pits open, scored 20%: only the
  goldens ran it. `CautionClockTests`: the Pocono caution from its recording (`pocono_caution`: 633 s, 852 s, pitted from
  727 s), then each edge by hand: once each, a lap started before the pits opened, the pits closing and opening again, a lap
  from the very frame they open, each caution its own, nothing under green or outside a race, pitted for the whole caution.
  Stryker on the file after: 24 of 24 (100%). No code changed. The entry as it stood: "The caution's moments
  (`CautionClock.Update`, 20%): first line under yellow, after the pits; nothing tests them directly."

- **Mutation testing's holes: the spotter's level car** (12-28, from the overnight Stryker run; his: "let's go ahead and write
  these tests"; branch `claude/car-level-tests`). `Proximity.CarLevel`, "Car alongside" in a start's first seconds, scored 33%:
  the one test showed a level car seen, none showed a car not level or not counted staying unseen (flip the 2 m, or say
  "level" always, and nothing failed). `CarLevelTests`: the 2 m each way and a car in line, any car his, across the line, cars
  on pit road, off track or gone, him in the pits, no track length, lists of other lengths. Stryker on the file after: 41 of 42
  (97.6%); left, the exact 2.000 m, which two real cars never measure. No code changed: it was right, only unchecked.
  The entry as it stood: "The spotter's level car (`Proximity.CarLevel`, 33%): the 2 m, cars on pit road or off track, the
  wrap at the line."

## Built 12-27

- **No "Wait" on an out lap** (12-27, his flag from the Road America race: spun at turn 1 at 2655 s on the lap-19 out
  lap, stopped off the track with three cars lapping him, nothing said; branch `claude/rejoin-out-lap`). The rejoin watch
  armed only after a second at 0.9 of a normal pace and pit road disarmed it; the out lap peaked at 0.85. His rule: "if I'm
  on track I need to be aware of other drivers". Now it watches whenever he's on the circuit under green, off pit road;
  his own off, spin or incident still starts it. Test `ASpinOnTheOutLapSaysWait` (fixture `road_america_out_lap_spin`).
  Sweep: no other call waits for him to be up to speed first (the went-off call's "back up to speed" is about the other
  car recovering); a reset or tow starts in the stall, the same path, so fixed with it; the goldens gained three calls,
  each read against iRacing's times: the 10-20 lap-1 spin, and out-lap offs in the 12-20 Glen and 12-25 practices. The
  mission page and the settings hint said "after being up to speed"; changed.

- **Rating history** (12-27, branch `claude/rating-history`, builder 13). races.db keeps whether each event was official and
  every driver's licence; the views `rating_history` (one row per event, with his iRating at the next event in the category)
  and `irating_by_category` (events, official races, at or ahead of the line, first / peak / now, licence) answer it. The
  Talladega pair wasn't a duplicate: one server read from two recordings (Soma restarted mid-event, as 34 servers were); the
  view counts it once. The 5 races with no results were offline (AI races and test sessions, no server), so they have no
  iRating to post; the views leave them out. Left parked: iRacing's data service. The entry as it stood:

- **Rating history** (12-27, his: "can I reach 2000?" should be easy to answer next time, and future proof; store everyone's,
  not just his). races.db has each session's category (events.category) and everyone's iRating, but no licence and no real
  iRating after a race. Store, every session of any type: his and every driver's licence (iRacing's LicString for that
  session's category, "A 3.45"), beside the iRating already there. Every race: his iRating before and after, "after" being
  the estimate until his next start in that category shows the real number (which also checks the estimator). Questions
  then become queries: can I reach 2000, is my oval safety rating sliding, which car gains most, how has a rival moved. One
  saved view per category (races, first / peak / now, how often he finished at or ahead of the iRating line, latest
  licence) as the first of them. Builder 12→13 is a full re-read: rebuild a copy, warn him first, never while he races.
  Limit: only races Soma recorded; iRacing's data service has the full history but isn't available now (his, 12-27), so
  it's parked. Found on the way: Talladega 12-25 recordings 111653 and 120245 are the same race (identical rows); 5 races
  have no results (WG 12-14 x2, Ricard 12-19 and 12-22, Motegi 12-25).

- **Full, then even with a 10 minute spare, the default** (12-27, merged, `f19ce25`). Every stop but the last takes its even
  part of the fuel still needed and 10 minutes of fuel more (a setting), up to a tank; the briefing, the live fill and the
  grid plan agree (`FuelWatch.LitresFor`); the grid plan names it with 2 stops or more. The fuel cost default went 0.035 to
  0.01 s a lap per kg (the Merc's, measured). Also built from his ask the same morning: the fuel window hatched on the
  strategy bars (`Briefing.WindowOpens`, the live call's rule). The open part, tyre stints, is in Strategy, Even tyre stints.
  The entry as it stood:

- **Equal stints when a stop is still to come** (12-20, his: "those two stints on either side should take minimal fuel, we're
  splitting the tire stints equally"): right, fuel weight and tyre wear both grow with the square of a stint's length. It's
  the Aggressive strategy; the default, Full tanks, loses about 20 s at the Glen with 36 laps left (32 + 4), 1.5 s with 56.
  Minimal fuel fixes the stop's lap: Claude suggests 2 laps spare. His to decide: make it the default?
  **Leaning yes, with a spare** (his, 12-27): "the risk of not taking full fuel is losing the ability to go longer in case
  there is weather on the way or traffic in the pit window". A stop that isn't the last fills the even split + a spare
  (his first idea 125 %; Claude: a percent gives short stints the least room; his: laps move slowly on a short track,
  so **minutes of fuel**), capped at the tank; the start stays full (its fuel costs no pit time). The spare costs no pit
  time if he stops as planned, only weight. **10 min** (his, 12-27: "a nice round number to start out with while covering
  weather concerns"; 125 % at the Glen was about 7.5). Measured the same morning (agents, races.db and the frames):
  - **Rare:** 2 of his 74 online races had 2 green stops or more, both Merc at the Glen; 3 stops that weren't the last.
  - **His room used:** at 7 planned green stops he came in with 1.1 to 5.8 min of fuel (median 2.6); never boxed over 6 min
    early. Glen 12-15's stretch (laps to go grew about 3.5 min) hit the tank, not a spare.
  - **Weather:** one case, the Glen 12-20 drying; 10 min would have saved most early stoppers a stop (Tyres, Wets or drys).
  - **Fuel cost, Merc: 0.005 to 0.012 s a lap per kg** (Ricard race and test agree; the Glen not measurable), not the
    placeholder 0.035. So even stints gain little: the Glen, 36 left, his 84.8 L tank, 0.5 to 1.2 s; with 10 min spare,
    0.8 to 2.0 s *slower* than Full tanks; Glen 12-15 after its lap-24 stop, 0.6 to 1.5 s quicker with the spare. The
    backlog's 20 s was the 106 L tank at 0.035. Tyres decide it: even stints pay only when they fit one more set (about
    20 s at Ricard's wear, against a 21 s tyre change).
  - **Open, his:** the default (Claude now: keep Full tanks); the placeholder to 0.01 or wait for the Glen.

- **Strategies reach the flag, and their stop labels stop overlapping** (12-27, his screenshots, `c362604`): every
  strategy said "flag ... L short" (15 L on a 53 L tank, 3.2 on 106). Stops are counted in whole laps to the box, a fill
  that doesn't fit goes in at the next stop, and Save a stop's burn runs whole laps (the Glen 3.07 to 3.03 L a lap); Save a
  stop is never "best" (untested), "best" is boxed, and each stop's line under the bars has its own row. The entry as it
  stood:

- **Strategy stop labels overlap** (12-20, his: "still a lot of overlapping here, for after the race"): the stop labels
  under each strategy bar run into each other when stops are close (Even stints 47 and 71, Full, then even 52 and 74, in
  the Glen 2 h 40 briefing). Made worse the same morning: a stop past 75% now ends its label at its tick (so it stays in
  the panel), which pushes it left into the one before. Wanted: labels that never overlap and never leave the panel
  (a second row when two would touch, or a shorter label). Same check for any labelled ticks.

- **The briefing mixed two servers' races** (12-27, found measuring the fuel cost, `7c250b9`): one recording, two servers,
  both session 2 (`20261208-213203`); a race's laps and cars were read by recording and session number only. Now by the
  server too, with four twins fixed (burn pairs, the races here, run plan sessions, the AI filter); test from the
  recording's shape.

## Built 12-26

- **"Qualified P12" when he was P10** (12-26, his flag, Michigan ARCA lone qualifying, `20261226-174651`). Soma ranked his lap on its own clock
  against everyone else's posted by iRacing; its clock had his 38.084 at 38.101, behind 38.090 and 38.097. Once iRacing posts his lap (1.4 to
  2.0 s after the line), the lap call is said, his place by iRacing's time (his OK on the wait; `Qualifying.cs`, `Posted`; fixture
  `quali_posted_time`). A lap iRacing throws out after the line is one call now, "Invalid lap, still P8", not a lap taken back. **Sweep:** nothing else mixes the two clocks (the grid is iRacing's for
  everyone, race calls Soma's for everyone); the "within 0.003 s" in `BestLaps.cs`, `Qualifying.cs` and the wiki was Langley only. Over 40
  recordings one qualifying lap in 8 is a 60 Hz tick off (0.017 s), and some race laps too (Okayama 9 of 18).

- **His incidents in races.db said 0** (12-26, found the night of the Michigan ARCA race: stored 0, he had 6). `sessions.incidents` came from
  iRacing's results, which keep every car at 0 until the official results post, mostly after the recording ends: 30 of his 79 races, 18 of 82
  practices, 5 of 76 lone qualifyings and all 9 test drives read 0 with incidents in the `incidents` table. Now the count Soma saw in the
  telemetry (`SessionConditions.IncidentsEnd`), the results only when they say more (`RaceLogSummary.HisIncidents`); a session he never got in
  the car for has none. Merged 12-26 (`96ada5b`), test from a fixture cut from the race (`michigan_incidents_unposted`). The rows
  already in races.db were **repaired in place 12-26** (his OK): one SQL update from the `incidents` table and his laps' counts, raising
  only; 62 sessions, after which every session agrees with its `incidents` table; the copy before is `history/races.db.before-incidents`,
  and `--build-db` rewrote the manifest. The SQL is in `96ada5b`'s bugs-and-debt entry.

## Built earlier, found in the 12-25 regroup

Checked against the code, the wiki and the human tests.

- **A faster car coming, in practice** (his, 12-15: "need to know in practice if a faster car is approaching"). Now only
  "Hot lap behind" on his out lap (`HotLap.cs`); "A GTP is lapping you" is races only (`BlueFlags.cs`). Suggested, not yet
  agreed: practice, any lap, a faster class or a quicker car of his class that's really closing (by lap pace, as "Next car
  is a GTP" since 12-15): "A GTP behind, 5 seconds", 3, 1.
  **Built 12-20** (`Approach.cs`, Faster car approaching: anyone faster, in practice).
- **"No stop needed"** in Strategies when the race fits in one tank (now: "Needs the race's length and your lap").
  **Built 12-14** (`6fdcb47`).
- **Pit command check in the sim** (12-13): the confirmed-strategy auto-set (`PitCommands.cs`) is untested in iRacing;
  a test drive with the tick on shows it in the black box.
  **Passed 12-19** in iRacing (`20261219-171513`: Soma set 4 tyres and 26 L, and iRacing did it).
- **Join facts timing**: strength of field / iRating line are said on joining, when the entry list
  can still change; "Race start" (the grid set) is the other moment. Needs the Race start column.
  **Built:** strength of field and the iRating line have both moments, Joining and Race start.

## Built 12-25

- **No lap of spare fuel for a lap that can't come** (12-25, his, Road America: "we don't need a extra lap if the likelihood that an extra lap happens
  is minimal ... I just need the 0.3 to make sure my car doesn't stutter"). A stop's fill has 0.3 laps over the laps left, the laps after the stop at 3 % over his measured burn (Ricard would have been 1.2 L
  short without), and a whole lap more only when
  one may come (`Session.ExtraLapPossible`; ovals keep theirs for overtime). The setting has a new name, so his 1.3 is gone and it starts at 0.3.
  The math: Strategy math, Reserve.
- **A lap iRacing threw out counted in qualifying** (12-25, Langley, from the race's log). He touched the wall: no incident, so "Up to P7" at the
  line, and iRacing's last lap time read -1 1.5 s later. Soma went on with it and said "Qualified P11"; he started P13. Now "Invalid lap, down to
  P8", the lap before it stands, and the wrap-up waits for iRacing's time. `LapVerdict.cs` marks the lap, so the countdown to leave the pits
  doesn't take it for his pace either.
- **"Catching P7 Seams" with Seams behind him** (12-25, Langley, from the race's log): cut off by the spotter, he passed, and it was said again.
  Every call about a car ahead or behind is dropped once it's on his other side (`Handler.OnOtherSide`), and "Slowest ahead" and "You're pulling
  away" say the place as it is when they're said.
- **A car counted in late in practice stayed quiet into the race** (12-25, found with the cars without a timed lap). iRacing's clock starts over
  with each session, so "quiet for 60 s" from 1,500 s of practice held for the race's first 1,560 s. Faster cars (Ricard 12-22: a prototype
  not called in the race), the lapping car, blue flags ahead and the caution's fuel call had it. The five watches that remember cars now
  share one memory that forgets by session (`QuietCars.cs`).
- **The briefing's tiles match the Debrief's** (12-25, his: "the race briefing and the debrief page need to start matching ... those header panels").
  Same places, same order, the live weather with them; the grid card's line of facts went into the tiles. How: the wiki, How the code works.
- **"Cold tyres" twice** (12-25, found by the replays below: Nashville 12-19, Talladega 12-25). On an oval he gets in within 3 s of the pit exit, so it's
  said at once; half a second later iRacing counts the set he got in on, and it was taken for new tyres. `ColdTyres.cs`.
- **Closing any copy of the page can end Soma** (his, 12-25: "all these bugs look like plumbing, you're good to churn through them"). Each page has an
  id now, and Soma stops 5 s after one closes only if no other has been heard from in 2 minutes (`OpenPages.cs`). A page that crashes without
  saying so is caught by the no-page stop.
  As it stood: **Closing any copy of the page can end Soma** (12-09): the close beacon stops Soma unless a page
    polls within 5 s; a minimized window's timers are throttled, so a second page (a reload, a headless
    screenshot) closing ended it at 08:26. Count open pages, or have only the app window send it.
- **Replays start without races.db** (12-25). It was four lookups, not one: burn, typical lap, stop cost, pit road. They're one thing now
  (`RacePriors.cs`), and a replay gets what races.db knew before that recording (`tests/priors.json`).
  As it stood: **Replays start without races.db** (12-14): live, the fuel call starts from his races.db burn; a replay of a short run
    (the Glen AI race, 3 laps) never has a burn, so no fuel or box call, and its golden can't test them. Give the replay
    the same lookup.
- **Recorder tests** (12-25). The recorder took iRacing's own data object, which a test can't make; now a small tick. Tested: YAML only on frame ticks, a new
  event's own folder, blips.
  As it stood: **Stale skipped test:** `RecorderTests.EveryYamlTickIsAFrameTick` says the C# recorder isn't written; it is.
  - **Tests can't run the recorder** (needs IRSDKSharper data): the per-event folder switch is
    checked by review and the split tool, not a test.
- **Two that had gone already**, checked 12-25: a second event has its `soma.log` (the four newest looked at; fixed with the recording ending at the
  disconnect, 12-16), and no frame was skipped in 628 run logs since 12-08.
  As it stood: **A second event in one run gets no soma.log** of its own (one log mirror per run).
  As it stood: **Session YAML lags telemetry ~0.8 s at an event start**: those frames are skipped and counted as
    frame errors (12-08 race 2); harmless, could be expected rather than an error.
- **Cars with no timed lap are missing in practice and qualifying** (12-24, Claude, from the Glen practice of 12-20). iRacing gives a car
  no position there until it has a timed lap, and Soma only took in cars with one. So Safe to rejoin, Hot lap behind, Faster car
  approaching and Car exiting the pits didn't know about a car on its first laps. Built 12-25: they're followed beside the placed cars
  (`Session.Unplaced`), and the calls about the road read both (`Session.OnRoad`): those four, the yellow's cause, and a car close by that
  holds a call back. Whatever ranks or counts by place still sees placed cars only, so nothing can say "P0" and a race is as it was. At the
  Red Bull Ring (12-09, his out lap) it said "Safe to rejoin" with cars 0.8 and 3.1 s back; now "Wait, 3 seconds".
  Found on the way: iRacing took every place away for minutes at a time in the Ricard practice of 12-22, and Soma was blind to the whole
  field; and before Soma had timed a lap, its or his, no car got "Hot lap behind" (its class's estimated lap is used now).
- **The old Python** (12-25, his: "we can archive the python bits of this, don't delete, but can silence the tests"). In `archive/python`, its tests
  skipped. `trim_recording.py`, `split_events.py` and `make_icons.py` stayed where they were: still used. As it stood:
  - Ruff over baseline in the old Python (12-09): `player.py` SIM102, `session.py` PLR0911 + SIM102 (his WIP `f9a10f5`). Not fixed: nothing checks it.
  - Python version (`src/soma`, `tests/*.py`): reference only since the C# switch; delete when nothing needs it.
- **Easy things the Debrief left out** (12-25, his: "There's a lot of things that could be on this debrief page that aren't ... it's like easy
  stuff", then "do each of those"; not overtakes: "never mind, don't include overtakes"). Races only: his place by lap under the lap chart, green and
  caution laps, his iRating with the field's strength and the line, his incidents against the field's middle, his qualifying lap against his
  typical race lap, and who was out and why. `DebriefRace.cs`, `PlaceByLap.cs`; the rules are in the wiki, How the code works.
- **Incident debrief** (12-09): min / max / median incidents after the race (others' counts arrive in the last YAML, after the flag), or a race
  debrief page. Built with the one above: the middle, and how many had more than him.
- **Where he finished, in the Debrief** (12-25, his: "it says position, but I have no idea what position I finished in"). Its first tile, races
  only: place in class, where he started, of how many, over all in multiclass, Soma's iRating estimate.
- **"P" and a name, no number** (12-25, his, Langley and Michigan: "I'm still hearing times when it says P and then the name without the
  position"). The voice, not the call: the log had "P15 Moose behind", Kokoro's phonemes "P Moose". Over 63 names and P1 to P64, 62 % of
  "P15 Moose behind" lines lost the number, 58 % of "... in the Chevrolet went off"; none with the P and the number apart. GT3, LMP2 and
  "4x" were checked and keep theirs, and so do the lines kept on disk. How: the wiki, engineer calls, Drivers by name.
- **Getting through in traffic** (12-25, his, Michigan, `20261225-154637`: "the engineer can never get through. I haven't thought of a proper
  solution for that. The shorter lines could work"; "I'm not sure if the call is being released late"). It was. How it works now: the
  wiki, engineer calls, In traffic. The words and "Still there" waiting are Claude's: he hasn't heard them yet.
- **The Debrief's laps against another driver** (12-25, his: "it would be cool if I could like overlay that with a driver of choice. Obviously
  the leader is who I'm curious about ... Mainly, I'm kind of curious how these paces change during the race me compared to them"). A driver
  picker in the Laps panel, the class winner to start with: both lap times over the race, the medians by his stints (thirds when he didn't stop: his, the same day,
  "split them by pit stop"), and their lap and the gap beside each of his. A key draws the chart's own marks (his: "arrows and squares.
  Well, I don't know what they mean"). Langley (`20261225-151753`) against Louis: 0.38, 0.35 and 0.23 s a lap slower by thirds; he lost 0.37 from first to
  last, Louis 0.51. How laps are matched: the wiki, How the code works.
- **His own place with a call about a car, and a name without its place** (12-25, his, Langley, `20261225-151753`: "There was a name called,
  and I had no idea what position that guy was in"; "I have no idea what position I'm in ... it can be like, you're P8 now"). Both in the
  wiki, engineer calls, Drivers by name. The moments and "You're P8" are Claude's reading of his two ideas: he hasn't heard them yet.
- **Where the pace car is, and "Get ready"** (12-25, his, before Michigan: "as it goes through the different turns, and while I'm not in the
  pack, it should say, oh, it's on turn 2. Oh, it's on the back straight"; "a get ready call would tell me, hey, get ready. And that would
  be my trigger to put it in second gear, instead of having it be car specific"). Ovals only. How both work: the wiki, engineer calls,
  Ovals under caution. The turns come from the traced maps, as the Track tab's corners find none at Talladega and three at Michigan.
- **Rank, licence and safety rating in the grid** (12-25, his: "I want also the iRating ranking in there too. And then if we're being
  slick, we can do up-down arrows compared to the grid"; "really, really slick, we can put their safety rating, license"). Two columns
  on the grid card: licence with safety rating, and rank by iRating in the class with ▲ or ▼ and how many places the grid has them
  ahead of or behind it. Checked by hand on the Spa and Glen grids.
- **Safety rating in the briefing** (12-25, his: "put this safety rating requirements in the race briefing"; "We need to get that safety
  rating up today"). The race plan's last row, official sessions: "B 1.38, you want 3.00: 2x allowed in 25 laps · 1x every 10.9 laps". The
  live allowance's own sum, over the race length on the page.
- **The grid in the briefing** (12-25, his: "it would be cool if the race briefing showed like the qualifying order and the starting
  position and all that once we know it"; then "basically everything that is set on the grid can be shown on the page. Like iRating line,
  current, iRating expected position"). A card on the Race briefing page: his class in order with iRating, qualifying time and what each
  finish is worth to him; where he starts, where he's expected, the iRating line, his iRating, strength of field. The order is iRacing's
  qualifying list, checked on 47 recorded races: it's how the cars lined up. How it works: the wiki, How the code works.
- **"Hot lap behind" while disqualified** (12-25, his flag, Talladega, `20261225-111653`: "not sure why I gotta hop that behind call while I'm
  disqualified and qualifying"). Out of the car with no position yet, his car is missing from iRacing's frames, and Soma kept it on
  track where it last was, on an out lap; a truck passing that spot three minutes later was counted in. His car now leaves the world with
  him, for every call; and the call is silent in lone qualifying, where nobody else is on his track. Sweep: the yellow's cause had
  the same mistake (it measured "ahead" from where he last was); the others check he's in the car, or on track.
- **Qualifying calls after Motegi** (12-25, his; `20261225-091150`). (1) "Leave your box in 60 seconds", not "the pits": the time is to
  leaving the box. (2) "10 / 5 / 1 minutes left" count to his window's end from the saved plan ("it should use the race briefing
  data"; 12-14 too). (3) "Down to P…" on track only at spot 1 or 2, the place then; 12 calls in 2 min 35 s before. (4) "Safe by" in a
  session that sets the laps (2 laps in 8 minutes, 62 of his 66): the session's laps, its clock at 0 the end; said every time, however
  much is left (his). Checked on Road America 12-24: 96 s leaving the pits, 89 left as he finished.
- **The leader's own stop, in the laps left** (12-25, Motegi: 16 L at the stop, 1.9 laps left at the flag, 1.1 meant). The formula:
  the wiki, Strategy math. That race now counts right at 7 of 9 lines (4 before) and 13 L; seven other road races unchanged.
- **A position a hair below zero is the line** (12-25, found reading the transcripts). One frame of it at the line read as gone from the
  track: "safe by" took it for the pit exit and said "One lap short" with time for both (10-19). Fixed where cars are read, for every call;
  sweep: about 40 places checked `LapDist >= 0`. It also put his 10-19 qualifying right, P16 (it said P15).
- **Weather in the Debrief** (12-25, his: "session debrief needs to have weather information throughout on that page"; his first idea was "wind on
  the track map"). An arrow on the map, blowing across a ring with north marked; track temperature, wind and sky in the top strip; track temperature
  and wind for each lap; track temperature for each run; head, tail or cross wind for each section. Read from the recording when a session is opened
  (0.6 s for the 20 min race, 1.9 s for the 40 min one, then kept), so races.db isn't read again. How it works: the wiki, How the code works.
- **A session's start temperature in races.db was made up** (12-25, Claude, checking the Debrief's weather). Until the track has loaded, iRacing
  sends the air's temperature plus 6 or 14.25 °C, and that first reading was saved: 85 of 203 sessions. Start and end are now read while he's in the
  car. Nothing uses them yet, so the builder version stays at 12: the rows on record keep the old value until the next bump re-reads them.
- **A car near you serves a black flag** (12-25, his: "can soma tell if they're serving a black flag? i guess they have a black flag and they're in
  the pits"). "P19 Ahsan is in the pits, serving a black flag", the car one place either side (a setting). Rare: in 8 races, 27 cars went in with
  the flag on and one was next to him, in a caution pack at Pocono, where the line waited for room and the car was gone. Rules: the wiki, Engineer calls.
- **The race history re-read at start rarely finished** (12-25, Claude; 113 of 573 starts). Two causes: it parsed every session YAML of 127
  recordings, 8 minutes, so Soma was usually closed first; and a save Windows refused ended it unseen. Now only each event's last YAML is parsed (50 s,
  the same 60 races), it saves once a recording, and a refused save is tried again and logged. Stopped halfway it had also left a race with its
  mid-race results (one, 12-16). The settings, track maps and manifest are saved through the same `WholeFile` now.

- **A car serving a black flag isn't taking tyres** (12-25, Claude, checking the Ahsan call at Road America 12-24). "He will exit right with
  you" was 115 s out: he stood 138 s with a black flag. A car with a black flag or damage to fix is now said only as it leaves its box.
- **Names and makes said right** (12-25, his: "it's pronouncing McLaren as M C Laren and Aston Martin as Astin Martin"). Every make and the 1600
  names on record were checked: Mc names, Aston, Renault and Ligier fixed, Mercedes in the American voices. Accented names had been misread since
  iRacing's December build moved them to UTF-8 ("Víctor Díaz" was "ctor DA az").

## Built 12-24

- **Setups side by side** (12-24, his: "need a way to compare iracing setups ... can't load em side by side, but we have the recordings that
  have the setups?"). The Setups tab; how it works: the wiki, How the code works. First answer: Road America's fixed setup is
  `high_downforce_sprint` but for 0.3 mm of front ride height and one click each of ABS and TC. Not in it: a session's earlier setups
  (only the last one driven shows), `.sto` files never driven, lap times beside the setup.

- **Black flag calls** (12-24, his, after a drive-through at Road America for an unsafe pit exit). "Any information regarding the black flag that Soma can
  get, it should speak"; "untake all the service elements and then retake them when the black flag is cleared". It had said "Black flag",
  then "Stopping for 4 tyres and tearoff" on a drive-through. Drive-through or stop isn't in iRacing's data, so the HUD piece stays; reading
  the screen: no (his). The Debrief marks a stop made under a black flag, and a drive-through. How it works: the wiki, Engineer calls.
- **The car ahead pits: where he comes out** (12-24, his; strategist; decision: push now or not). "Then I can push a little harder if I
  need to for position on track." Going in: "Smith has entered pits. He will exit 2 seconds ahead of you if he doesn't take
  tires"; then "Smith is taking tires, we'll keep an eye on him", if he took none himself; then as it leaves its box. His: 3 s either
  side, only after his own stop, two tyres ignored, few calls. How it works: the wiki, Engineer calls and Strategy math 12.
  - **Checked on his four road races with a stop** (Glen 12-15, Monza, Glen 12-20, Ricard), every car within 60 s, said against
    where it really came out: going in, fuel-only stops, 17 of 22 within 2.5 s, the worst 6 s (Monza and Ricard); on four
    tyres 9 of 12 within 3 s, two of the others stopped far longer; leaving its box, 44 of 50 within 2.5 s.
  - **Decided after it was built (his, 12-24):** he took tyres too and a warned car takes them: a non-threat, nothing said, no warning
    taken back. "We'll keep an eye on him" leads to the catching call, if that car's pace picks up. Claude's wording and the 4 and
    14 s stay for now; how useful the later lines are, he'll hear in a race.
  - **Not told apart:** two tyres, repairs and a slow crew are all "longer than fuel", so a repair can be called "taking tires".
  - **Found on the way:** a flickering pit-road flag had one car said three times (Monza); his 220 s stop at the Glen 12-20 counted as what
    every stop takes, and it went silent; a stop 10 s longer than fuel was placed as if on four tyres.
- **The place with a driver's name** (12-24, his, after racing with names). "If we just say Smith is 0.8 seconds quicker, well, I don't
  know what that means and how relevant that is to me, unless I get a position with that name, for the first call at least." "P8
  Smith" the first time and when his place has changed, then "Smith". Rules: the wiki, Engineer calls.
- **The allowance when he's below the rating he wants** (12-24, his). At Okayama, A 2.85 wanting 3.00, Soma allowed 4x, he kept to it
  and the rating still fell: "that should not happen ... if I'm below target, I should have went up". The 4x was what holds a 3.00
  once there; getting past 3.00 takes 64 on an A. Now that below the target, 3x there, and the 48 at or above it; still one allowance, below the target or above it. The setting's
  note names his licence in an official session and the corners per incident it means ("let's put those notes in the tooltip"). How it
  works, and the check of the chart on 33 rating changes: the wiki, Strategy math, Incidents.
- **The wet tyre call says it once** (12-20 and 12-24, his). "I don't need to hear that every lap. I only need to hear it when it
  changes." In the 12-24 Okayama race it was said 8 times in 9 minutes, the same at the Glen 12-20 (9 times). Now once: again only
  after the track has gone the other way and back, after he changes tyres, or in a new session; a change must hold 30 s.
  **At very lightly wet the rain decides** (his, 12-24): raining, wets; not raining, dry tyres. This also settles the 12-09 Red Bull
  Ring F4 race left open on 12-20 ("it was wets for that f4 race"): very lightly wet, with rain. **No "box" on track** (his, 12-24: "it's giving
  me an action without the proof behind it"): it states the track and the weather. Still open, in the backlog: Wets or drys, proved
  by lap times.
- **Drivers by name** (12-24, his; every call about another car). Positions change and he loses track: "I don't know who the hell P8
  is". His rule: the name without the first name, numbers, initials and Jr / I / II; mixed cars, the car the first time; two with
  one name (11 of 54 races), the full name; no car numbers. "yeh lets use names" (12-24). How it works in the wiki, Engineer
  calls. The other half, how a catch ended, is still in the backlog: The story finished.
- **What's around him as he leaves the pits** (12-24, his; spotter, then engineer). "For when I pit exit, that can be useful too.
  Like if there are cars approaching, which is similar to the faster cars approaching call. But we could work out this in reverse
  for when I leave the pit lane, saying I'm going to have traffic, or an immediate update of who's around me now."
  - **Today, in a race, nothing by design:** Faster car approaching and Car lapping you only count a car first seen well back, so
    one already close as he leaves isn't said. Practice and qualifying have Hot lap behind, which does say it at once.
  - **Measured, his 8 race exits (the 4 road races):** on 3 a car went by him within 15 s of pit exit; at Glen 12-15 one 2 s after
    it and two more at 13 s.
  - **Claude's shape (?), two calls:** (1) the spotter, just before pit exit, timed as Car exiting pits is, to the first turn: "Car
    coming, 3 seconds", "2 cars coming", or "Clear behind"; (2) the engineer, once he's up to speed and in a call window: the car
    ahead and the car behind he's racing, with gaps, and what they've done (stopped or still to stop). Covers "traffic coming" in
    Pit road (Claude).
  - **Then his, 12-24:** "a spotter call is fine. Like a, hey, 2 cars are about to reach turn 1 right when you get there kind of
    thing. And then an engineer can come in after that's all handled, saying, here's the situation, with the cars on track at least."
  - **Built** (`claude/his-pit-exit`; `PitOut.cs`, `Around.cs`; how they work in the wiki). Every recording with him leaving the
    pits replayed: 12 spotter calls. 8 cars were at the turn from 0.1 to 2.4 s after him; 3 came later than the 2 s (2.9 to
    3.1); at Bugatti he took 42 s to reach the turn, so there's nothing to score. 4 exits with a car there were silent: first
    minutes of a recording, pit exit not learned yet (live it comes from the race database). The engineer spoke after 10 race
    stops; in the 9 checked, gaps, cars and laps match the raw telemetry.
  - **Nobody coming** (his, 12-24): not silent, and from the engineer, since the spotter talking "means there's danger". "Pit exit clear".
- **A car leaving the pits as he gets there** (12-24, his; spotter; safety, not strategy). "Then there's an emergency state where
  a driver is simply exiting the pits. We need to be aware of that too. That's like practice qualifying race situation. Any car
  exiting the pits needs to be made aware of." So: any session, any class, any lap. Nothing says it today; the pieces exist
  (pit exit learned per track, a car's time to pit exit: `PitLeave.cs`, his own exit's mirror image).
  - **Timed to the first turn after pit exit** (his, 12-24), not the exit line, and tighter than 3 s: DRE said "driver exiting
    pits, but like I would never see them. So it's like, are you just late, or why are you making this call when I don't know
    where the people are at?"
  - **Measured on the 4 road races' recordings** (all sessions, 498 cars leaving the pits): within 3 s at the exit line, 25. At the
    first turn, level with him or up to 2 s ahead: 6. **And 6 more he passed between pit exit and the turn** (Monza: 2.1 s
    ahead leaving, 2.6 s behind by the turn), which timing at the turn alone would miss. Exit to turn takes a car 4 s at the
    Glen, 9 at Ricard, 13 at Monza.
  - **The rule** (Claude's, "sounds good", his): say it when the car leaves in front of him (or up to half a second behind) and he'd be past it, level or
    within 2 s of it at the first turn: 12 calls in the four events. Say where: "Car exiting pits, ahead of you". The spotter's
    voice, before any strategy line; several cars at once are one call.
  - **Built** (`claude/pit-exit-call`, `PitExit.cs`; how it works in the wiki, Spotter). **Road courses only** (his, after
    Daytona: "we don't have to worry about pit exits on oval tracks for now"). Every recording replayed: 13 calls. Against the
    frames, 11 right in car and words; Ricard's second practice call was 2.5 s off it at the turn, not within 2; the Glen
    12-20 one at 2112 s said "ahead" of a car that came out level. Of the 12 measured before building, it says 9: the other three were under caution (quiet on
    purpose), 0.5 s behind him and 1.9 s ahead at the turn, both on the edge.
  - **Added:** "Car exiting pits, beside you" (his OK was for the other two wordings).

## Built 12-23, evening

- **Lines rendered ahead** (his, after Talladega: "things that could be pre-rendered"; `claude/render-ahead`): the repair countdown
  was 0.7 to 1.1 s late, its long marks rendered as they were due. Fixed lines have clips, held lines render as they're held,
  sentence by sentence.
- **A cushion under caution** (his, same race; `claude/render-ahead`): "Go now" was the last possible moment to beat the pace car, and 0.7 s
  too late at Talladega; now 3 s earlier, a setting. Test from the recording (`talladega_leaves_caution`).
- **Two pit countdowns at once** (his, 12-23, Talladega: "it can be confusing"; `claude/render-ahead`): the leave count first; the
  repair count is quiet from its first mark to "Go now", then back. "Repairs done" is still said.
- **Turn numbers rendered ahead** (12-19, his first out lap): each line took about 1 s to render, most of its 1.5 s
  lead; render the 15 lines on joining, like the countdowns.

## Built, moved in the 12-23 cleanup

Calls and ideas that were built before 12-23 and never left the backlog; each entry as it stood (its own text says
when it was built).

- **Built 12-23** (races.db builder 12, table `tread`; rebuilt, Ricard matches the debrief):
  **Tread by strip in races.db** (12-23, his: "do we have outer middle inner readings?"): the recordings have all three
    per tyre (the Ricard debrief's table), races.db keeps their mean. Add the strips at the next builder bump, not one of
    their own (a bump re-reads every recording).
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
- **Faster class approaching, in practice** (**built 12-20** on `claude/debrief-page`, his class too) (12-20, his, Glen practice: "I need heads up in practice when there's a
  faster class approaching me"). The blue flag call is race-only and counts lappers (`BlueFlags.Update`, `IsRace`);
  practice has no laps to be lapped on, so the trigger is a faster class's car closing behind him on track, by seconds.
  His to decide: the marks (the race's?), the wording, and whether his own class on a hot lap counts (the hot lap call).
- **Turn numbers use Soma's picks too** (**built 12-20** on `claude/debrief-page`) (12-20, his: none heard on the Glen out lap): the Track tab shows his turns else
  Soma's picks, but the call reads saved turns only (`Pipeline.TurnsFor`), and Edit then Done without a click saves
  nothing. One lookup for both, as sections have. Test from this morning's Glen practice recording.
- **Turn numbers on the first out lap of practice** (12-19, his). **Built 12-19 by another session** (5c56c8f, merged
  140f1a6): his saved turns, each said 1.5 s before he reaches it (a setting), close turns as one line, pit exit to the
  line, once a session. What's left is why it exists, in his order:
  1. **Proof** (engineer; decision: does he trust that Soma knows where he is on track). Once trusted, calls can name
     **places on track instead of ahead or behind** ("P5 off at T4"). That's the next step, not built.
  2. **Teaching** (coach; decision: which turn is which), so the debrief's turn numbers mean something.

  Not yet on his calls-by-hat sheet or in mission.md (sheet first, his rule).
- **Desired incident rate on the grid** (12-18, his; engineer, proof; decision: how hard to push before the start): say
  the rate he wants with the iRating line on the grid, not on joining, where it gets lost. Official: the corners per
  incident that hold his safety rating (in laps: "1 every 4 laps"); hosted: the first penalty over the race. Wording his.
  Also his (12-18), for the incident call on `claude/incident-rate`: official, once the laps to get back are more than
  the laps left, "You're over budget this race, try to stay in the limits for the rest of the race", then a fresh budget
  from there; hosted, past the first penalty a new budget for the next one.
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
- **Cold tyres call** (built 12-21, the Glen debrief's D1; engineer calls, Cold tyres) (12-19, his: "too often I forget, and it caused the crash last week"): leaving the pits on new
  tyres or from the garage. Open, his: said at pit exit and again before the first big braking zone?; until when (corners,
  laps, or warm if iRacing gives live tyre temperatures on track for his car: check a recording first); the wording.
- **Safe to rejoin** (12-13, his, the same spin: facing backwards, he saw the pack and waited, but didn't know
  the gap): the spotter says "Wait" (every 2 s) while a car is inside the safe gap at its normal pace, then "Safe
  to rejoin" when none is. Only after he's dropped from racing speed (not pit road, not cautions). Safe gap a
  setting, default open: 12-13 at 15.5 s laps with 12 cars, 5 s opened twice for half a second (446.5 s,
  462.5 s), 6 s never in 25 s; he took ~9 s back to speed and P1 caught him from 4.1 s.
- **Gridding countdown in lap races** (12-09): SessionTimeRemain holds 604800 there; gridding lasted
  ~120 s in both 12-08 recordings. Count from GetInCar's start if that holds across more recordings.
- **Fast car coming through** (12-08): a very fast car behind on the same lap working through the
  field, or time until it catches him. Likely the caught call in reverse. (Cars lapping him: built
  12-09.)
- **Fuel** (Claude): "fuel to the end" / "short by 2 laps" (`FuelLevel`, use per lap measured);
  practice reminder before qualifying.
- **Session end** (Claude): finishing position, positions gained, best lap, iRating change.
- **Weather** (Claude): rain starting, track wetter (`TrackWetness`, declared wet).
- **Track and car memory** (12-10, his rule: "any data we get from a race, save it for future races"):
  per track + car, kept across sessions: pit loss (drive-through, stop), pit exit, fuel L/min, lap times
  with conditions (track temp, wetness, weather), incident spots. Every live run is already recorded, so
  the store is built from recordings, and the old ones backfill it. Feeds pre-race readiness, the pit
  margin and fuel from the first lap. **Built 12-10:** the race database ([wiki/race-database.md](wiki/race-database.md)),
  read from every recording; left: practice burn into the race, pit exit kept, and the Prep page to see it.
- **"Radio call 1" at the start of a qualifying lap (12-10, his, a note, nothing decided):** the spot intro says
  "Radio call 1/2" as he passes each spot on the first lap of practice and qualifying; with spot 1 at the line (the
  default) on a short track, it lands as he crosses to start a timed lap, the worst moment. Open: skip it on the
  lap he starts a qualifying run, say it only on an out lap, or through the call-window queue.
- **Race-start iRating calls wait for the grid (12-10, his, mid-race):** strength of field and the iRating line
  are said when the race session opens (gridding starts), often before he's in the car. Say them **once he's on
  the grid**: in his car in the world during gridding (iRacing's GetInCar / warmup). Claude's read; if he's never
  in the car before gridding ends, at "Gridding has ended". Order unchanged (broadest to most specific).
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

## Fixed 12-23

- **Fixed 12-23:** sub-session 0 and the clock back more than 5 s in the same session starts fresh, as a new server does
  (his OK); tests in SessionTests. **A restarted AI race carries the last one over** (12-22, his flag from the Ricard pit test: "on the grid, it didn't say
  the plan"; `20261222-182234` then `20261222-182728`, one Soma): an AI race is sub-session 0, session 0 every time, so
  a restart reads as the same session going on: no `StartEvent`, no session change. The plan stayed said (no plan on the
  second grid), and the first plan's stops (laps 3 and 6) stayed armed, so the fuel call kept silent ("the fuel keeps to
  the plan"). Also carried, unchecked: laps, burns, incidents. Hosted sessions have real ids, so not tonight's race.
  **His call:** what marks a new run (the reconnect itself while the id is 0? the session clock going back?). A rejoin
  to a hosted race mid-race must keep its state. Test from the two recordings back to back first.

- **Fixed 12-23:** Preview plays at the set speed, and the speed pop-ups have their own Preview (his: "i can set the
  speed, but can't preview the change": the only Preview, on the voice picker, always played at 1.0). **Voice speed sliders don't seem to work** (12-11, live at Langley): changing a voice's speed on the page made no
  audible difference. Unchecked: whether the setting reaches the synthesizer, and when (new calls only, or after a
  restart).

- **Fixed 12-23:** after the leader's flag iRacing's order (finished cars keep their place) and no pass calls; fixture
  `ricard_after_flag` (Ricard 12-22 had three more). **Passes that aren't, on the last lap** (12-15, his: "what was the influx of calls at the end of the race?"): from 5775 to
  5837 s, "Gap to P19 / P18 / P13 / P12 ahead" while iRacing had him P21 to the line. Cars that had taken the flag left the
  session, dropped out of `Session.PositionsOf`, and each looked like a place gained. Also wrong then: any position or iRating said.
  Fix: a car that has finished keeps its place, and no pass calls once the class leader has the flag. Test first: the
  recording 20261215-193922, 5735-5850 s.

- **Fixed 12-23:** went-off calls stop at the leader's flag too (the sweep after the passes fix: a car that went off
  on the last lap, then finished into the garage, would have read "towed", a place gained).

- **(1) fixed 12-23:** the rejoin watch starts only within 5 s of his own off, spin (yaw over 1.0 rad/s) or incident,
  both settings; fixture `glen_wreck_ahead`; five false rejoin lines left the goldens, three "Wait"s now start at the
  real trouble. **A wreck ahead, part 1** (12-15, the Glen's lap 1): "Wait, After P37" was said while he braked for
  two stopped GT3s: the rejoin watch took slowing for a wreck as an off of his own. Only watch when he's the one in
  trouble. Part 2 is still open in the backlog.

- **Fixed 12-23:** a closed frame writer drops the frame, a page request as Soma stops is no error. **Shutdown error** (12-13): closing Soma logged `ObjectDisposedException` on the recorder's BlockingCollection after
  "recording saved". The recording was fine; shutdown order.
  Also 12-23: the engineer's queue, the same mistake (a line from the frame loop as Soma closed).

## Fixed 12-20

- **Fixed by builder 9** (12-20, tyres by odometer; checked 12-23: the test drive's laps 8 and 9 read 4). **Tyre stops in a test drive count as no tyres** (12-13, his OK to fix): the race database reads `TiresUsed`, which
  never moved in the 12-13 Glen test drive (`20261213-141941`, laps 8 and 9: 4 tyres + tearoff, `tyres_changed` 0).
  Races are fine (11 four-tyre stops on record). Fix: read the tyre bits of `PitSvFlags` at service start, and
  `PlayerCarPitSvStatus` reaching done (2).

## Fixed 12-19

- **Stop cost from broken test-drive laps** (12-19, Claude's flag from the Ricard pit test): fixed on
  `claude/race-plan-picker` by his rule, the loss timed from his last braking point before pit road to his first after
  it (Ricard 150 s became 29 s of lane, the Glen about 23 s). The leftovers are still in the backlog.

## Fixed 12-18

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
