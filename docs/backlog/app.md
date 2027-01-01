# Settings and the track map

[Backlog](../backlog.md). The short list first, the full text of each below it.

- **"When it's said" page, redesigned**: topic groups and a search; mock first
- **Every tuning number a setting**: the numbers still in the code
- **The track map's key**: hide it, and switch each kind of mark
- **Track maps for tracks not yet raced**
- **Tester warnings**: say once what Soma can't handle
- **Pit wall for watching a race back**: his video in the page, Soma's numbers beside it

Parked:

- **A page that explains each setting**
- **Pit road on the track map**
- **Which split am I in**: needs iRacing's data API

## Full text

### "When it's said" page, redesigned

- **"When it's said" page, redesigned (12-10, his; not built, mock first):** the grid (about 27 calls x 9 moment
  columns, numbers behind taps) is hard to find things in. Instead: a list of calls in **fixed topic groups** (Cars
  ahead, Cars behind, Passes, Race & flags, Pits & fuel, Start & field, You), so changing a call's moment never
  re-sorts it; each row shows its name, a real example line and when it's said in short; tap opens one card with
  its examples, **only the moments that call can use**, and its numbers (a shared number says what it's shared
  with). The spot order stays one small drag card at the top. **Search for the whole app** (his: not one page):
  names, example lines, setting names ("oval", "iRating", "gap"). First-time guide: skipped for now (his call).

### Every tuning number a setting

- **Every tuning number a setting** (his rule, 12-09): each goes in its call's tap panel. Done: pass
  clear / group gaps, quiet-after laps, behind range, milestones, voice speeds. Left (Soma.Core):
  lapping marks 5/3/1 s (`BlueFlags.cs`; the window and group gap are settings), quiet 60 s (`ClosingCount.cs`); incident close-to-line 4, settle
  2 s (`EventFacts.cs`, `Incidents.cs`); tie 0.05 s (`SlowestAheadFact`), gained 0.05 s (`Pace.cs`);
  in-a-fight 0.3 s (`Passes.cs`); pit marks, gridding marks, practice / quali marks (`PitStop.cs`,
  `Session.cs`); tyre wetness 3 / 2 (`Tyres.cs`); yellow range 600 m, slow 15 m/s (`Yellows.cs`);
  level within 2 m (`Proximity.cs`).
- **Tap-to-edit fields per call** (12-09, built for milestones and After a pass): more calls get
  their numbers there (incident close-to-line 4, tyre thresholds, yellow range, pit marks).

### The track map's key

- **The Track tab's map has no key** (12-20, his, with a picture of the Glen: "what are we looking at here, lol"). Five
  kinds of mark: turn numbers, the two spots for lap facts (round, also numbered 1 and 2), call windows (green), section
  starts (orange, S1 on) and the line. The only explanation is a paragraph under it and the sliders' small print. Claude's
  pick: a key beside the map that switches each kind on and off, only turns and the line on at first, and spots that
  don't look like turn numbers. Also: Soma numbers 9 turns there, iRacing says 11, so from the first one it misses, its
  numbers won't match what everyone else calls the turn.
  **Key built 12-20** on `claude/debrief-page` (his: "snuggle the legend in there"): "On the map" sits in the map's corner,
  the inputs on the left, the map in the rest; marks keep one size on screen (they shrank on tall tracks); call windows a
  soft halo; an arrow toward turn 1; zoom buttons. Not built: switching each kind on and off.
- **Hide / show the track map's legend** (12-20, his: "a toggle to hide/show track legend (preferably on the legend)"):
  the "On the map" key box over the Track tab's map (`mapkeybox`, settings.html) covers part of the track. A toggle on
  the box itself folds it down to its heading and back; remembered between visits.

### Track maps for tracks not yet raced

- **Track maps for tracks not yet raced**: today a map exists once a lap is recorded there.

### Tester warnings

- **Tester warnings**: when Soma meets something it doesn't handle (an unknown session type),
  say it once, log it, list it at shutdown; switchable.

### Pit wall for watching a race back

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

### A page that explains each setting

- **A page that explains each setting** (12-24, his, for later): "having a proper page for each setting or panel that explains
  deeply what each setting is changing could be a useful upgrade in settings adjustment experience". Open, his: a page per
  panel or per setting, and what it shows (words, a picture of the moment it moves, an example from a race of his).

### Pit road on the track map

- **Pit road on the track map** (12-20, his; skipped for now): the traced map leaves pit road out. Cheap: mark pit entry
  and exit from races.db's stops (`PitPositions`). Fuller: trace the lane from his own stops (heading and speed), pinned
  to the track at both ends; new tracing code, tests and a rescan of his recordings.

### Which split am I in

- **Which split am I in**: the YAML has no split number; needs iRacing's data API (paused 12-01).
