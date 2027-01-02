# How the code works

One read, top to bottom: how a telemetry tick from iRacing becomes a sentence in your ear, which file
does each step, and where to look when you want to change something. The other wiki pages say *what*
each call does and *why*; this one is the map of the code. File and type names are as of 12-09.

## The whole thing in one picture

```
 iRacing shared memory (60 Hz)            a recording folder (frames.txt + yaml_history/)
          │ LiveSource                              │ RecordingLoader
          └──────────────► Frame ◄──────────────────┘     one tick: telemetry vars + session YAML
                             │
                             ▼
                  Pipeline.Handle(frame)        (Soma.App: the one place both paths meet)
                   │                    │
                   │ spotter first      │ then the engineer
                   ▼                    ▼
        Spotter.Update ──►     Handler.OnFrame(session, frame, player)     (Soma.Core, pure)
        "Car left"             │  Session.FromFrame + Session.HandleFrame   → session events
                               │  Player.HandleFrame (milestones and the watches)
                               │  → a list of EventFacts: what could be said this frame
                               ▼
                      CallScheduler.Due      when: now (on change), at a track spot, joining…
                               │             one call per spot, by your priority order
                               ▼
                      Handler.AtSayTime      gaps measured again at the moment they're said
                               │
                               ▼
                 Engineer.Say → VoiceBank (Kokoro) → RadioEffect → AudioOut → speakers
```

The same `Pipeline` runs live and on recordings, so a recording replays through exactly the code that
ran in the race. That's what makes the golden transcripts possible (below).

## Two projects, one rule between them

| Project | What's in it | Rule |
| --- | --- | --- |
| `src/Soma.Core` | Everything that decides what to say: sessions, cars, laps, gaps, every call | Pure logic. No audio, no network, no iRacing SDK. Reads recordings, nothing else. |
| `src/Soma.App` | Everything that touches the world: iRacing, the voice, audio, the settings page, the recorder | Thin. Feeds frames in, speaks what comes out. |
| `tests/Soma.Tests` | xUnit tests, fixtures, golden transcripts | Tests only touch Core and the App's pure parts. |

Keeping decisions in Core is why every call can be tested from a recording without iRacing running.

## One frame's journey

**1. A frame arrives.** `Frame` (`Frame.cs`) is one tick: the telemetry vars Soma reads (session
time, flags, each car's lap distance, position, track surface, estimated time; your incidents, tyre
compound, pit repair time…) plus the session YAML in effect (`SessionInfo`: track, sessions, drivers,
results, incident limits, tyre types). Live, `LiveSource` builds it from IRSDKSharper; on replay,
`RecordingLoader` + `FrameJson` read it from `frames.txt`, and `SessionInfoYaml` parses the YAML. The
names of every var Soma reads live in one place, `IrsdkVars.cs`, which is also how the fixture tool
knows what to keep.

**2. The spotter goes first.** `Pipeline.Handle` hands `CarLeftRight` to `Spotter.Update` before
anything else (lowest latency). `StartWindow` and `Proximity` patch the ~12 s after a road-course green
where iRacing says "clear" with cars alongside. Spotter calls go straight to audio and cut off the
engineer; so does a count of a car coming up behind him, on the engineer's voice (12-30, `CallScheduler.IsCarComing`).

**3. The session updates.** `Handler.OnFrame` builds a throwaway `Session` from the frame
(`Session.FromFrame`) and merges it into the one that lives for the whole event (`Session.HandleFrame`):
practice, qualifying and the race of one server share it, so the race opens on qualifying pace. Joining another
event (another sub-session, once the switch has held a second) starts Soma fresh, as if just opened there: a new
`Session`, `Player` and call queues (`Pipeline.StartEvent`, 12-20, after the Nashville race's laps and burn said
"Short 16 laps on fuel" at Lime Rock). It still says "session changed".
Merging is where *changes* are noticed and recorded as **session events** (`Events.cs`): the session
changed, flags changed, the pace car moved, gridding opened or closed, a minute mark passed. In a race
the session also ranks cars by distance on track (`RankOnTrack`), because iRacing's own position lags
passes by seconds.

**4. Cars update.** Each `Car` (`Car.cs`) lives for the event and is updated in place: lap distance,
laps completed, track surface, speed, iRacing's estimated time. When a car crosses the line,
`HandleNewLap` records a `Lap` (`Lap.cs`) with Soma's own interpolated crossing time, which is what
lap times and per-lap gains come from.

**Cars with no place** (12-25). In practice and qualifying iRacing gives a car no position until it has a timed lap (and at times takes
everyone's away). Those are in `Session.Unplaced`, followed the same way until they're placed.
A call about **the road** (who is near, coming, leaving the pits) reads `Session.OnRoad`, which has both. A call about **places** (rank, leader,
gaps by place, fastest lap, how many cars) reads `Session.Cars` or `Session.Positions`, which never have them. In a race every car has a place.

**5. The player's watches run.** `Player` (`Player.cs`) holds what's tracked *across* frames for you,
one small class per call, each with an `Update(session)` that returns a fact or null:

| Watch | File | What it watches |
| --- | --- | --- |
| race milestones | `Player.cs` | laps / percent left at your crossing |
| `IncidentWatch` | `Incidents.cs` | your incident count settling; the budget; clean laps |
| `PassWatch` | `Passes.cs` | a pass, then being clear of the car you passed |
| `TyreWatch` | `Tyres.cs` | track wetness against your compound |
| `PitStopWatch` | `PitStop.cs` | repair time in the stall |
| `PitBoxWatch`, `PitServiceWatch` | `PitBox.cs` | what the stop is for; counting him into his pit box |
| `PenaltyWatch`, `PenaltyServiceWatch` | `Penalty.cs` | his black flag, out to served; his pit service off and back on |
| `BlueFlagWatch` | `BlueFlags.cs` | a car a lap up closing from behind |
| `LappedAheadWatch` | `LappedAhead.cs` | catching a car (or clump) a lap down on him |
| `GridWatch` | `GridWatch.cs` | a lap race's gridding countdown; the grid alarm out of the car |
| `HotLapWatch` | `HotLap.cs` | a car on a hot lap closing on his out lap (practice, qualifying) |
| `PitExitWatch` | `PitExit.cs` | a car leaving the pits that he'd meet by the first turn |
| `PitOutWatch` | `PitOut.cs` | cars on track at the first turn as he leaves the pits; then the cue for who's around him |
| `CarPenaltyWatch` | `CarPenalty.cs` | the car a place ahead or behind goes into the pits with its black flag on |
| `CarPitsWatch` | `CarPits.cs` | a car of his class pitting: whether it comes out near him, what it took |
| `BestLapWatch` | `BestLaps.cs` | the session's fastest lap and his best, as they happen |
| `LapVerdictWatch` | `LapVerdict.cs` | whether iRacing kept his last lap (1.7 s after the line) |
| `QualifyingWatch` | `Qualifying.cs` | your qualifying laps once iRacing posts them, then drops and the result |
| `PaceWatch` | `Pace.cs` | catching vs managing; the fastest car behind |

**6. Facts come out.** `Handler` turns session events and the watches' results into **facts**
(`EventFacts.cs`): records holding raw numbers, each with a `ToSpeech()` that does the rounding and the
wording. The lap calls at your crossing (caught, slowest ahead, gap ahead, fastest behind) are worked
out in `Handler.HandlePlayerEvents`. Other one-off logic lives beside its data: yellow cause in
`Yellows.cs`, gaps in `Gaps.cs`, iRating maths in `IRating.cs`.

**7. The scheduler decides when.** `CallScheduler.Due` (`Calls.cs`) gets this frame's facts and your
settings. Each fact has a kind (`FactKind`, one per call on the panel) and the kind's
ticked moments decide when it's said:
- **On change**: now.
- **Joining**: once when you join an event (strength of field, iRating line, drivers raced before).
- **Race start**: when the race session opens (`Pipeline` handles this one).
- **Spot 1 / Spot 2**: lap calls wait until you pass that point on the lap. Spots are per track.
  One call per spot: the highest in your priority order takes spot 1, the next moves to spot 2, the
  rest are dropped for that lap. Caught / slowest ahead / gap ahead share one slot.

**8. Measured when said.** A gap held for spot 1 at half a lap would be 45 s stale, so
`Handler.AtSayTime` measures gap calls again just before they're spoken, from iRacing's estimated
times (`Gaps.LiveS`, the same thing the relative uses).

**9. The voice.** `Engineer` (`Engineer.cs`) queues lines and speaks them on its own thread, never
over the spotter; the count of a car coming up behind him (faster class, lapping, hot lap) has a thread of its own, waits for
no engineer line and cuts off one playing (12-30, `CallScheduler.IsCarComing`, `AudioOut.Cuts`). `VoiceBank` renders text with Kokoro. A line takes 1 to 5 s to make, so
whatever is known before it's due is rendered ahead (12-23): **fixed lines** (`CountdownPhrases`: countdowns, repairs, flags,
"Down to P8", "Turn 5", "12 laps to go") once per voice and speed, kept on disk with the spotter clips; **held lines** from the moment
they're held for a spot, a window or a caution moment (`Pipeline.RenderAhead`, `LinesAhead`), and an incident line from the
moment its count moves. A line is rendered sentence by sentence, so a gap measured again when it's said costs that sentence
only. A line due now goes before anything rendering ahead. **Nothing waits for ever** (01-01, his: "mission critical", a race
silent from 14:11 to the flag, the engineer's thread held by one render while the queue dropped every line after it): a render
has 15 s (`Deadline.Within`, `VoiceBank.RenderLimitMs`), then the line is given up and logged, and a fresh Kokoro is loaded in the
background for the next (up to 3 a run); a line due now waits 3 s for its sentence rendering ahead (`LinesAhead.TakeLimitMs`), then
renders it itself; a line holding the engineer 20 s is logged with its step (`Engineer.StuckMs`), and the page's header shows the
trouble in red (`voiceTrouble`).
`Loudness` evens them out, `RadioEffect` adds the team-radio sound, `AudioOut` plays them. `CallLog`
keeps the last 200 calls for the page's "What Soma said" tab, with what Whisper heard on the question key.

**The Ask tab** (12-28, his): requests he builds, saved in `settings.Asks` (`AskRequest`: phrases, what it's about, the pieces
said, the car's name, number or model). Every piece is one entry in `AskPieces.All` (its group, its label, how it's said); the
tab lists them from there, so a new piece is one line. `AskRequests.Match` takes the request whose phrase he said whole, words
in order, the one of most words winning (a tie is no answer); `AskRequests.Answer` says its pieces from the race now.
`Pipeline.AnswersNow` works every request out once a second on the frame thread for the tab. A car's last stop comes from
`CarPitsWatch.LastStopOf`: every car's, kept in races, ovals too, from 3 s stopped. `AskChecks` checks a phrase as
he types it: refused when another request has it, said when it's inside another, a letter off one, or a driver, number or
make in the session. The subjects (01-01, his) are the car ahead, the car behind, a car, a place, you, the race, iRating and
incidents; the last two say what the grid and incident calls say, from `RatingSaid` (his place's iRating and one place up,
the line, the field; his count against this race's allowance, the next penalty), and a car's iRating is a car piece. On the
tab (01-01, his) each request is one line (its first phrase, subject, the answer now) that opens to edit, one at a time; it
moves by dragging its grip (or Up and Down on it), and Copy puts a copy right under it with the subject and pieces but
no phrases, since a phrase answers for one request only. Order doesn't change what answers, only the first 40 count. A place (01-01, his: "P1 update or P3 update") is one request
whose phrase has # where the number goes: `SpokenWords` splits "p3" and makes "three" a digit on both sides, and `Match`
hands back the request with the place heard as its `Who`; Whisper is primed with the # as a 3. **Admin** (01-01, his: "throw
caution") is a subject of things Soma does: heard on the key, `AdminCommands.Run` fires the iRacing chat macro in the
request's `Who` (1 to 15 as iRacing's options number them; the SDK counts from 0, so one less is sent, tried live 01-01; !yellow$
in it, the $ sends it) through the SDK's chat command (`PitCommands.ChatMacro`), once, and
says "Caution thrown"; live only, never in an official race. The tab's answer box says what it will do; nothing is sent there.
Dragging runs on pointer events, not the browser's drag and drop (a VR pointer never starts that). Every piece carries an
example made by the same words from made-up numbers (`AskPieceEntry.Example`), shown under its tick box; out of a session
the answer box shows the ticked pieces' examples joined as Soma would say them (01-01, his: "what the hell does leader mean?").

**Asking aloud** (12-30, his design): the question key's clip (`QuestionMic`, saved with the recording) gets a blip and goes to
`Transcriber`, Whisper's own thread at the lowest priority, under Kokoro's below-normal: `WhisperEar` runs whisper.cpp (Whisper.net)
with small.en, loaded once, on the question threads setting's count (4, his, 01-01), the caller and whisper.cpp's workers kept on the
same last cores as Kokoro's (`LastCores`; the workers are moved after the first clip, as whisper.cpp can't be told where to run them). The
encoder reads Whisper's whole 30 s: cut to the clip's length, his clips looped and took longer (12-30). It's primed with `WhisperPrompt`: his phrases first, the note
word, the words his known mishearings stand for, then the session's makes, drivers as Soma says them and numbers, cut at 600
letters (Whisper keeps a prompt's end and drops its start). `Hearing.Read` makes the words a note (they start with his note
word, a setting), a request (after `Hearing.Mishearings`, "dual" for "fuel" and the rest, are put right, `AskRequests.Match`),
no match, or nothing. `AskedAloud` puts the line in What Soma said as his and in the log, writes the words to a .txt beside the
clip, and hands a question to `Pipeline.Ask`. On the next frame it's an `AnswerFact` (its own row on the panel, Answers to
your requests; no match is the Say again row), scheduled like any call: "When asked" says it at once, "Call window" holds it
in the window queue, rendered while it waits and said at his next line if no window opens (`WindowQueue`, like best laps).
Either way its text is worked out again as it's said (`Pipeline.Measured`), as gaps are. No session: "No session yet."
Every question also goes on the Ask tab's **Heard this run** list (01-01, his: "need a cleaner way to see requests that didn't
get triggered"; `HeardLog`, 500 kept, apart from What Soma said's 200): the ones with no request first, each with ▶ for its clip
(`/api/heard/clip?n=`, by its number in the list, never a path from the page) and "Add to…" to put its words on a request or a
new one; then every question, newest first.
An answer (Say again too) is never given up on (01-01, his: "requests need to never get thrown away"): it has its own queue in
`Engineer`, taken before any other engineer line, and waits for the air however long it takes (two minutes at most: then the audio
is stuck, and the log says so). Any other engineer line is dropped after 5 s held by another voice, the engineer's own line
before it not counted (01-01: a 6 s gap call dropped the "Say again" after it at 21:17; 83 lines so in 12 days, "Box in 5" among them).
The model is `voices/ggml-small.en-q8_0.bin` (small.en at 8 bits: the same words on his clips, faster), fetched once by `WhisperModel` if it's missing (size and SHA-256 checked); none,
and voice requests are off, said in the log and under the question key on the panel.

## Around the edges

- **Settings** (`Settings.cs`): one immutable `SomaSettings` record, loaded from `settings.json` at
  the repo root, checked and clamped (`Checked()`), swapped whole when the page saves. Unknown entries
  from a newer Soma are dropped, not fatal.
- **The settings page** (`WebUi.cs` + `ui/settings.html`): a small local web server on port 5317,
  one HTML file with its own script. `/api/state` (settings, their defaults + status, polled every 2 s),
  `/api/settings` (save), `/api/tracks/scan`, `/api/trackmap`. The `Catalog` in `WebUi.cs` is the
  list of calls; the page's `GROUPS` places each one, and its numbers (`SETTINGS`), on the panel.
- **From the panel to a call** (12-18): a change on the panel posts the page's whole copy to `/api/settings`
  (300 ms after the last change). `WebUi.FromPage` keeps what the page doesn't edit (the briefing's strategy
  and plans, the Track tab's turns) from the current settings. `SettingsStore.Update` clamps it (`Checked()`),
  swaps the record and writes `settings.json`. On its next frame, `Pipeline.ApplyTuning` copies each number onto
  the Core part that uses it (`player.Offs.WindowS = current.WentOffWindowS`), and `ApplyRanges` picks the
  road or oval values. The voices and sound follow `SettingsStore.Changed` (`Program.OnSettingsChanged`). Which
  calls are on, and when, is read each frame (`MomentsOf`). Milestones wait for the next session.
  A new setting needs four lines: the property in `SomaSettings`, its clamp in `Checked()`, its field in the
  page's `SETTINGS`, its line in `ApplyTuning` (or, read somewhere else, a line in `SettingsReachTests.ReadElsewhere`
  saying where). Tests fail on each one missed: `EverySettingIsOnThePanel`,
  `ThePanelsRangesAreTheServers` (the panel's min and max are the clamp's), `EverySettingReachesWhatUsesIt`,
  and `WhatThePageDoesntEditIsKept`.
- **Track maps** (`TrackMaps.cs`): iRacing sends no positions, so a lap is traced from your heading
  and lap distance; cached per track. Built from recordings at start, at each live read (below), or "Look for new
  tracks"; "Redraw from my best lap" (01-01) traces it again from his fastest clean laps (`DebriefSource.MapLaps`, cut from
  their recording by the session clock, `TrackMaps.LineToLine`). `TrackMap.Source` says which lap. The Track tab lists races.db's tracks too, so a track shows before its map (`TrackMaps.Options`).
- **Pages that follow races.db** (12-19, his: "needs to feel like it's updating live"): the briefing, the debrief and
  the Track tab read races.db, which takes a recording when it ends. While it's written, `PracticeWatch` reads it in
  (marked unfinished, read again once finished) on triggers only, never a timer (12-19, his: reads while driving caused
  lag): when he settles after a run, stopped in his pit box or out of the car (`ReadMoment`, `Pipeline.Settled`; not at
  a race stop before the flag), and when he presses the header's **Refresh** (`LiveRefresh`, `/api/refresh`). Every write bumps `RaceDb.Changes`; the page's 2 s poll sends `/api/state` to every tab as a `soma:status`
  event, and a tab redraws where he is when the count moves (the debrief follows the live session, `liveSession`). The
  pipeline looks the fuel and stop priors up again on the same count (12-18 Monza: the startup lookup beat the import).
- **The grid in the briefing** (12-25, his: "the qualifying order and the starting position and all that once we know it"): his
  class in order, where he starts, where his iRating expects him, the iRating line, his iRating, strength of field, and what
  each finish is worth to him. `StartingGrid` works it out from the session YAML with the same numbers the calls use; `GridNow`
  keeps it until the YAML or the session changes; it goes to the page with `/api/state` (`status.grid`), shown while the loaded
  session's track and car are the ones picked. The order is iRacing's `QualifyResultsInfo`, drivers without a time included:
  checked on 47 recorded races, it's how the cars lined up. Before the race session it's "so far"; before the first time, and
  in an event with no qualifying (iRacing gives no list, ever), the field is listed by iRating. Each driver also has a licence and
  safety rating, and a rank by iRating in the class with an arrow against the grid: ▲3 starts three places ahead of the rank, ▼3
  behind (12-25, his). AI drivers and some hosted sessions have no licence ("R 0.00", "R 0.01"): none shown.
- **The fastest class's lap in the briefing** (01-01, his: "i dont ever need to input it unless soma doesn't know it"): in a
  multiclass field, the field's best lap in the latest session with one (practice, qualifying, the race; his: "use the latest best
  gtp lap ... update it in real time"; `QualifyResultsInfo` when no session has a time) 2 % slower (a setting, Pits & fuel, Race
  plan: his four multiclass races' top three of the fastest class ran 1.7 to 2.3 % off pole). `FastestClassLap` works it out from
  the session info, never stored; it's the Fastest class box's grey number, the real best and the percent beside it (his: "I want to see the real one and the one
  we're using"), and the plan's overall leader until he types one ("n/a"
  with one class or no lap yet), and a new best (`status.fastestClassBestS`) redraws the briefing. A lap he types wins, and only
  his is saved with a plan.
- **The safety rating in the briefing** (12-25, his): the last row of the race plan, in a loaded official session, for its track and car:
  his licence, the rating he wants, the incidents it allows over the race length on the page (laps × turns ÷ corners per incident) and
  the laps per incident. `BriefingRows.SafetyRow` uses the live call's sum (`IncidentWatch.For`); a timed race uses the plan's laps, the grid's
  call the laps he expects from his own pace, so the two can differ by a lap's worth. An estimate: iRacing publishes no formula.
- **The Setups tab** (12-24, his: "need a way to compare iracing setups"): two sessions he drove, what differs first.
  Read from the recordings when he picks one (1 to 3 s, kept after that), not from races.db, so there's no builder bump.
  `SetupReader` takes the garage sheet in effect while he drove (the last one, if he drove two in a session) and the
  in-car settings and weather from the frames: the session YAML only hears of an in-car change once he's out of the car.
  `SetupCompare` puts a corner's left and right on one row when both read the same; an arrow says
  whether the second is higher or lower, and by how much (`SetupChange`). Only sessions Soma recorded.
- **The Debrief's laps against a driver** (12-25, his: "how these paces change during the race, me compared to them"): `Versus.cs` in Core,
  asked for as `/api/debrief/against`; the drivers are his class in finishing order, the winner first. Each of his laps is beside the lap
  the other driver was on **at the same moment**, not the one with the same number: the same track, weather and caution, and a lap down
  doesn't shift one against the other. So fuel and tyres can differ, and a lap of theirs can show twice or not at all. A gap needs both laps
  at pace: timed, green, off pit road, not a run's first. The medians are of each driver's own pace laps in the same stretch
  of the clock, 3 or more, not of the matched pairs: **by his stints when he stopped, else by thirds** (his, 12-25). A stop is 2 s or more
  standing in his box: not a drive-through, nor waiting there for the start. Two with no lap between them are one break. A short stint keeps its row
  ("too few laps"); past 8 the longest are shown. A driver who stopped inside one of his stints has the lap noted ("stop L26"). In a race, laps after a car's finish are left out (the winner's slow lap back).
- **The tiles across the top** (12-25, his: "the race briefing and the debrief page need to start matching"): `tiles.js` draws both pages', so the
  words, the lap times and the weather can't differ. The same things in the same places: what's expected on the briefing (Expected, iRating, Race, Here
  before, Typical, Best; Fuel, Incidents allowed, weather), what happened on the Debrief (Finished, iRating, Laps, Qualifying, Typical, Best; Fuel,
  Incidents, weather). The briefing's field, allowance and weather come with the loaded session: the weather is the latest frame's (`Frame.Weather`),
  the Debrief's the whole session's.
- **His tyres lap by lap in the Debrief** (12-28, his: "just because I pit doesn't mean I took new tires ... just assume it's linear"):
  `TyreAge.cs` in Core, from races.db's readings (each stop's tread, the tyres that came in, and the session's last). The Laps table's
  **Set** is laps on the set (its oldest tyre), "new" on the first lap of a new one; **Tread %** is the most worn tyre's, a straight
  line between readings, none after the last. A new tyre is told by the readings, not by a stop: iRacing saw it changed, or a reading
  is above the one before (tread never grows; Motegi 12-28, a garage reset at lap 31 gave a new set with no tyres changed). A reading
  the same as the one before over laps is iRacing's held value and doesn't count. With no reading before his first lap (most races),
  the first set is taken as new and the hint says so. A stop before his first crossing (a sit in the stall) is read at lap 0.
- **Lap time, fuel and tread** (12-28, his: "a chart for lap times vs fuel vs tread percent ... as pop out window"): a button
  at the top of the Laps panel opens it over the page (a `<dialog>`, drawn when opened; Esc, Close or a click outside shuts it).
  Three charts on one lap axis, each its own scale: lap time (pace laps only: not pit, caution or a run's first lap; a lap far off
  sits at the top as an arrow, the same range as the rival chart's, `paceRange`), the tank at the line, and the Laps table's
  Tread %. Pit laps are dashed lines through all three, cautions shaded; one line follows the pointer and reads all three for
  the lap. All in `debrief.js`, from the data the Laps table already has.
- **What only a race has in the Debrief** (12-25, his: "do each of those"): `DebriefRace.cs`, all from races.db.
  - **Place by lap** (`PlaceByLap.cs`) is counted from the line crossings of his class: one more than the cars that did that lap before him.
    iRacing's own place (`laps.position`) isn't used: at the line it's still the lap before's, and it's over every class. A lap under half the car's
    middle lap is a tow (`TowLap`): no place, and no time anywhere in the Debrief. Cars can pass him after his last crossing, so the line under the chart also says where he finished.
  - **The iRating line** is the last place that still gains (`IRating.BreakEvenPosition`), an estimate like the change.
  - **Incidents:** the middle of his class's other cars with a lap. iRacing gives every car 0 until it posts the results, mostly after the recording
    ends, and in some races (leagues among them) for good; then only his own count shows.
  - **Qualifying** is held against his typical race lap on the same kind of track, wet or dry.
  - **Out of the race:** iRacing says only disconnected, disqualified or running. "Stopped" is Soma's: running, but no line crossing in the lap
    and a quarter before the flag (the winner's last lap). Not the flag itself, because the recording ends when he leaves, before slower cars come round.
- **The Debrief's weather** (12-25, his: "weather information throughout on that page"): read from the recording, as races.db has no
  wind; the page draws first, then asks `/api/debrief/weather`. `SessionFrames` reads a frame a second with him in the car (the Setups
  tab uses it too), `SessionWeather` does the sums. **iRacing's `WindDir` is where the wind comes from**, 0 = north, the same north as
  `YawNorth` and the track map. The variable list doesn't say; checked on two Road America qualifyings (12-24, 16 and 3 km/h of wind): at full
  throttle on the same stretches, the car gained less speed heading toward `WindDir`. Directions are averaged as arrows (350° and 10° make
  north); one that blew from all over gets a `~` and no arrow. A section shows head or tail and then side (either side), averaged at speed and off pit road.
- **The pit wall** (12-30, his: "see what Soma thinks the numbers are ... versus what's actually happening on track"): his stream
  video beside Soma's numbers, at `/pitwall`. Its data is a **timeline** of one session of one recording: `PitWallTimeline` runs a fresh
  `Pipeline` over the recording, no audio, as he heard it (his settings as they are when it's built, fixed for the run; drivers by name;
  his turns, an oval's places, the call windows and races.db's priors, looked up at once), and `Pipeline.Handled` hands each frame's
  session and player to `PitWallSpan` (Core), which keeps a `PitWallSnapshot` each whole second: frame i is at the start rounded up, + i,
  a gap in the recording repeating the frame after it. A race runs from its start, the formation lap in it (12-31, his), to his checkered ("chop it there"), the
  green kept as its own time; practice and qualifying whole; the calls are the ones said in that span. `PitWall.Snapshot` only reads what Soma already works out (the fuel
  call's laps of fuel, the fuel window and spare, the fill and tyres Soma set (`Player.ServiceShown`: the box call's or the fuel window's, else its sum at
  his last line; 01-01, his: "pit wall and soma need to use same numbers", it had summed its own each second, 82 / 85 into the pits), the Ask tab's stint line, each car's gap on the road (as the relative) and in the race, its laps and
  pace window, `CarPitsWatch`'s stops; a car's next stop counted as the leader's stops are, `CarPitsWatch.NextStopOf`); where it has nothing
  (where he'd come out pitting now, another car's fuel) it's null. `PitWallSource` builds one at a time on a lowest-priority thread
  (the page polls `/api/pitwall`, 202 with how far it is), keeps the last 3 in memory and every one gzipped in `history/pitwall/`,
  named by recording, session and `PitWallTimeline.Version`: **bump it whenever what's built changes**, or the old files are served.
  His **inputs** (12-30, his: "gas/brake/wheel inputs ... and gear") ride along as columns a tenth of a second apart (`PitWallInputs`:
  throttle, brake, wheel angle and lock, gear, speed, ABS, from every frame's own vars), with his black or meatball flag each second and
  the track's id for the map (the Track tab's traced map, `/api/trackmap`). The page draws the inputs and every car's dot on the map up
  to 30 times a second while the clock moves, smoothed between samples; the rest redraws when the second changes.
  `/api/pitwall/sessions` lists the sessions he drove (the Debrief's list) whose recording is on the PC, each recording with how many videos
  it has. **His videos** (12-30, his: "As soon as I paste that link into a recording, that needs to be saved") are Soma's, not the browser's:
  `PitWallVideos` keeps `history/videos.json` (its own file, not races.db, whose builder bump re-reads every recording): each video's
  YouTube id, the recordings it covers (12 at most: a stream can hold practice from one recording and the race from another), a sync point
  per `recording|session` (48 at most), the least recently used of 2000 dropped first. Written whole and kept only once it's on disk; a
  file that won't parse is copied to `.bad`, one that can't be opened locks the store so nothing saves over it. `PitWallVideoRoutes`
  answers `GET /api/pitwall/videos?key=` (a recording's videos, the latest first) and `POST /api/pitwall/video`, `/video/detach` and
  `/anchor` (a sync point, or both times null to clear it), each with the video or 400/404/500 and `{error}`. The page keeps only how it
  looks (where the video plays, the PiP box, the Events chips and tab); the sync points it kept before moved into Soma once. Its **Events**
  tab (flags, cautions, his stops in and out, his incidents and laps, other cars' stops) and its typed **clocks** (Session, Since green,
  Video) are built in the page from the timeline: a pick moves the wall, and the video through the sync point. Beside them, his **Lap** and the race's
  clock **Left** (01-01, his: "there's no session time left or lap number on this screen"). The fuel bar: the outline is the race
  left, the fill his laps of fuel, green past the outline where it's spare (01-01: it had spilled out of the box in blue).
- **Race history** (`RaceHistoryStore.cs`, `RaceHistory.cs`): every race and who was in it, for
  "drivers you've raced before".
- **Recorder** (`Recorder.cs`): every live run is written to `recordings/<start time>/`: all
  telemetry vars per frame to `frames.txt`, each new session YAML to `yaml_history/`. A new event
  starts a new folder.
- **Logs** (`Log.cs`): `logs/<start time>.log`, first lines include the build time.
- **Program** (`Program.cs`): options (`--replay`, `--realtime`, `--from`, `--no-record`), wiring, shutdown
  (waits for the recording to flush). `DevWatch` ends `dotnet watch` when the dev window closes.

## Tests and the recorded-data loop

| What | Where | How |
| --- | --- | --- |
| Unit tests | `tests/Soma.Tests/*Tests.cs` | One file per area; small hand-built sessions |
| Fixtures | `tests/recordings/<name>/` | Moments trimmed from real recordings (`trim_recording.py`); listed in its README |
| Golden transcripts | `tests/transcripts/<recording>.txt` | Everything Soma says over each full recording; a test replays them all and diffs |
| Scores | `tests/scores/*.txt` | How often a prediction was right on his finished races; a change to the math shows as a diff |

Run: `dotnet test Soma.slnx -c Release`. After an intended change in what's said:
`SOMA_GOLDEN=update` and the same command, then read the `git diff` of `tests/transcripts/` line by
line. That diff is the review: today it caught a false "133.6 seconds" gap and a "0.0 seconds" pack
call before they reached a race. Full recordings stay local (gitignored, hundreds of MB), so the
golden test skips recordings it can't find: on this PC it checks all of them, in CI none (CI runs
the unit tests and fixtures).

## Build, run, publish

- **Dev** (Stream Deck "Soma dev"): `dotnet watch` rebuilds and restarts on every source change.
- **Release** (Stream Deck "Soma"): runs `publish/working/Soma.exe`, a snapshot that only changes on
  `dotnet publish src/Soma.App -c Release -o publish/working` (Soma closed). The Build chip on the
  page and the log's first lines say which build is running.
- Strict build: warnings are errors, all analyzers on, NASA/JPL Power of 10 (hub CODING.md). In this
  code that shows up as: every collection that grows has a cap (`MaxCalls`, `MaxRemembered`…), inputs
  are checked at the top of each method, no recursion, small methods.

## Where to start reading

1. `Frame.cs`: what one tick holds.
2. `Handler.cs`: `OnFrame`, the frame-to-facts path, about 200 lines.
3. `Session.cs` → `HandleFrame` and the `Detect…` methods: how changes become events.
4. One watch end to end, e.g. `Tyres.cs` (40 lines) with `TyreTests.cs` and its fixture.
5. `Calls.cs`: `CallScheduler`, the timing and priority rules.
6. `Pipeline.cs`: how it's all wired live.

## Every file

| File | Does |
| --- | --- |
| **Soma.Core** | |
| `BlueFlags.cs` | Car of his class lapping him, counted in at 5 / 3 / 1 s |
| `Approach.cs` | Faster cars approaching: other classes in a race, anyone in practice; a string is one call |
| `Around.cs` | Who is around him on the road after a stop |
| `DriverNames.cs` | Drivers by name in every call about a car |
| `LappedAhead.cs` | Lapped car ahead, once at 3 s; a clump is one call |
| `GridWatch.cs` | Grid alarm out of the car from gridding's first second; lap-race gridding taken as 120 s (the countdown's clock) |
| `HotLap.cs` | Hot lap behind on his out lap, counted at 5 / 3 / 1 s |
| `Calls.cs` | `FactKind`, `Moment`, track spots, `CallScheduler` (when, priority, one per spot) |
| `Car.cs` | One car for the run, placed or not: position, laps, lap distance, speed, estimated time, lap times, gains |
| `CorruptRecordingException.cs` | A recording or frame missing something Soma needs |
| `Driver.cs` | A driver from the YAML |
| `Enums.cs` | Flags, session types and states, track surfaces |
| `EventFacts.cs` | Every fact and its wording |
| `Events.cs` | Session and car events noticed in a frame |
| `Frame.cs` | One tick; `SessionInfo` and the YAML records |
| `FrameJson.cs` | Reads a recorded frame |
| `Gaps.cs` | Live time gaps (iRacing's estimate; pace fallback) |
| `Handler.cs` | Frame in, facts out; lap calls; say-time gaps |
| `IRating.cs` | iRating change estimate, strength of field, break-even position |
| `Incidents.cs` | Incident limits, the settling watch, budget |
| `IrsdkVars.cs` | Every var name Soma reads |
| `Lap.cs` | A completed lap and its interpolated crossing |
| `LapVerdict.cs` | A lap iRacing threw out after the line, marked not clean |
| `Pace.cs` | Catching or managing; fastest car behind |
| `Passes.cs` | After a pass: the car or group ahead |
| `PitBox.cs` | Countdown to his pit box on pit road (5, 3, 2, 1 s at the limit) |
| `Penalty.cs` | His black flag: the calls, and his pit service under it |
| `CarPenalty.cs` | The car a place either side of him serving a black flag |
| `CarPits.cs` | A car he's racing pits: where it comes out; his own stop's fill rate (`OwnStopWatch`) |
| `CostedTyres.cs` | The costed strategies' tyres: every combination of tyres or not at each stop, the cheapest; the briefing's costed rows and a costed plan's box call share it (Strategy math, section 13) |
| `PitExit.cs` | Car exiting the pits, in the spotter's voice; his time to a place ahead (`LapClock`) |
| `PitOut.cs` | Cars coming as he leaves the pits, in the spotter's voice |
| `PitStop.cs` | Repair countdown in the stall |
| `PitWindow.cs` | Who is around him at pit exit if he boxes this lap; scored against finished races, not said yet |
| `PitWall.cs` | The pit wall's snapshot of a moment (only Soma's own numbers), its stops, and one session's span a second at a time |
| `Player.cs` | Your milestones and all the watches |
| `Proximity.cs` | A car level with you from lap distance (start window) |
| `Qualifying.cs` | Qualifying result and drops |
| `QuietCars.cs` | The cars a call was said about lately, forgotten with the session; shared by five watches |
| `RaceHistory.cs` | A race and its field, for race history |
| `RecordingLoader.cs` | Replays a recording folder as frames |
| `Session.cs` | The session for the run: merge, detect changes, rank on track, laps left |
| `SessionInfoYaml.cs` | Parses the YAML parts Soma reads |
| `CarSetup.cs` | A garage setup from the YAML; two of them compared, for the Setups tab |
| `AskRequests.cs` | His requests: matching what he said to one, and its answer from the race now |
| `AskPieces.cs` | Every piece a request can say, one entry each |
| `AskChecks.cs` | A phrase checked against the others, the drivers and the note word as he types it; the note word against the phrases |
| `Hearing.cs` | A clip's words read: a note, a request (known mishearings put right first), no match or nothing; the line for What Soma said |
| `WhisperPrompt.cs` | Whisper's prompt: his phrases first, then the note word and the session's cars, capped |
| `QuestionClips.cs` | The question key: wheel buttons, held together |
| `SetupReader.cs` | The setup, in-car settings and weather he drove a session with |
| `SpotIntro.cs` | "Radio call 1 / 2" on the first lap |
| `Spotter.cs` | Car left / right / clear / still there |
| `StartingGrid.cs` | The grid in the briefing: his class in order, and what each finish is worth |
| `StartWindow.cs` | The post-green window where iRacing's spotter data is wrong |
| `Tyres.cs` | Tyres against track wetness |
| `TyreAge.cs` | His tyres lap by lap for the Debrief: laps on the set, tread straight between readings |
| `Yellows.cs` | Which car caused the yellow |
| **Soma.App** | |
| `AudioOut.cs` | One output device; the spotter cuts off anything, a car coming cuts off an engineer line (`Speaker`, `Cuts`) |
| `AskedAloud.cs` | A question clip from saved to answered: the blip, the words in What Soma said and beside the clip, the question to the pipeline |
| `QuestionMic.cs` | The mic, always on; a clip while the question key is held |
| `WheelInput.cs` | The wheel's buttons, in the background |
| `Transcriber.cs` | Whisper's thread: the model fetched and loaded once, clips heard in turn, on or off for the page |
| `WhisperEar.cs` | whisper.cpp with small.en: one clip's words, kept on the last cores |
| `WhisperModel.cs` | The model's download, once: timeout, size and SHA-256 |
| `LastCores.cs` | The CPU's last cores, shared by Kokoro and Whisper |
| `CallLog.cs` | Last 200 calls for the page, each with his lap and time left (`RaceClock.cs`) |
| `RaceClock.cs` | Lap and time / laps left when a call was made |
| `DevWatch.cs` | Ends `dotnet watch` with the dev window |
| `Engineer.cs` | Speaks engineer lines on its own thread; the counts of a car coming on a second one, first |
| `GridNow.cs` | The loaded event's grid for the page, worked out again only on a change |
| `LiveSource.cs` | iRacing shared memory → frames |
| `Log.cs` | Console and file log |
| `Loudness.cs` | Evens out clip loudness |
| `Pipeline.cs` | Frame → spotter, facts, scheduler, say |
| `PitWallTimeline.cs` | One session of a recording replayed for the pit wall: a snapshot a second and the calls, as the page reads them |
| `PitWallSource.cs` | The pit wall's sessions and timelines: built in the background, kept in memory and in `history/pitwall/` |
| `PitWallVideos.cs` | His pit wall videos, the recordings each covers and their sync points, in `history/videos.json`; their routes |
| `Program.cs` | Options, wiring, startup and shutdown |
| `RaceHistoryStore.cs` | `history/races.json` |
| `RadioEffect.cs` | Team-radio sound |
| `Recorder.cs` | Writes recordings |
| `Settings.cs` | Settings record, checks, store |
| `TrackMaps.cs` | Traces and caches track outlines |
| `Transcript.cs` | What Soma says over a recording (golden transcripts) |
| `VoiceBank.cs` | Kokoro voices, cached spotter clips |
| `WholeFile.cs` | A file saved whole or not at all, tried again when Windows refuses |
| `Pronunciation.cs` | Words Kokoro says wrong, put right as a line is rendered |
| `SetupsSource.cs` + `ui/setups.js` | The Setups tab: two sessions' setups side by side |
| `WebUi.cs` + `ui/settings.html` | The settings page and its API |
