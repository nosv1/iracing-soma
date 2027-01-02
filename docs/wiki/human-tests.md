# Human-in-the-loop tests

Checks only a drive can do (12-14, his: "this might be a repeating thing"): what iRacing does with what Soma sends,
and calls no recording has yet. Unit tests and golden transcripts can't see either. Each test says when to run it,
the setup, what Soma should say, and what to look at. Run them on **Soma Dev**, with no code edits during the drive
(an edit restarts it and splits the recording). Afterwards, Claude replays the recording against the table, the call
transcript and the log; every miss becomes a test cut from that recording before the fix (the recorded-data rule).

| Test | Run it after a change to |
| --- | --- |
| [Pit stop, end to end](#pit-stop-end-to-end) | the box calls, the fuel call, the tyre rule, the pit service iRacing is given, the race plan |
| [Leave the pits in qualifying](#leave-the-pits-in-qualifying) | the qualifying exit time or its countdown |
| [Car exiting the pits](#car-exiting-the-pits) | the pit exit call: when it speaks, its words, its voice |
| [Faster cars over the engineer](#faster-cars-over-the-engineer) | when a car coming is said against the engineer and spotter (`AudioOut.Cuts`, `Engineer`) |
| [A car you're racing pits](#a-car-youre-racing-pits) | the pitting-car call: fill rate, pit lane times, its words; the call for a car serving a black flag |
| [Black flag](#black-flag) | the black flag calls, his pit service off and back on |
| [Box for fuel in practice](#box-for-fuel-in-practice) | the practice box call, Box, box outside races, the best-lap call in a test drive |
| [Grid alarm](#grid-alarm) | the grid alarm, gridding's clock, the lap-race countdown |
| [Pace car on an oval](#pace-car-on-an-oval) | where the pace car is, "Get ready" |
| [Question clips](#question-clips) | the question key, the wheel reader, the mic, where clips are saved |
| [Asking aloud](#asking-aloud) | Whisper, its prompt, the note word, the mishearings, an answer's timing, Say again, What Soma said's lines |
| [Pages update live](#pages-update-live) | the header's Refresh, when races.db reads the live recording, what the briefing, debrief or Track tab redraw on |

Each run gets a line under its test: the date, the recording, what passed, what didn't.

## Pit stop, end to end

The box calls with the service are race-only (practice gets "Box this lap or you run out next lap" alone), so this is a short **race against AI**, not a test drive.

**Setup**

1. iRacing: a race against AI, any road course with a GT3 (written for Watkins Glen Classic Boot, the Merc), **20
   minutes**, 4 or 5 AI quick enough that **you won't lead**: the box-ahead call is silent at P1.
2. Garage: start on **15 L** (about 4 laps), so a stop is due early.
3. Panel: **a set lasts 50 %** (53 L), so the stop takes tyres; put it back to 150 % after. (At 150 %, expect fuel
   only.)
4. Briefing, the track and car: race **Minutes 20**, a strategy, **Save race plan**. It says "Saved"; reopening the
   briefing brings the inputs back. (Since 12-18 the box call sets the service without a saved plan too; the plan is
   for the gridding call.)
   **Race this after saving** (12-30, the Motegi grid said the plan saved the day before): with the plan saved, Race this on
   another row: the plan picker's line shows that strategy, and the grid says it with that row's stops.
   **A costed plan** (12-29): once, Race this and Save race plan on a row under "Priced with fuel weight and tyre wear".
   At the stop the box call prices the tyres again from the race as it stands: "4 tyres" or fuel only as that row's stop
   shows, unless the race went another way. Note what it said against the row.
5. iRacing's fuel autofill: run once with it **on** (as at Monza 12-18) to see whether Soma's litres or autofill's win.

**In the race**

| When | Soma says | Check |
| --- | --- | --- |
| In the car on the grid | "Plan: Full tanks, one stop, lap N, …. You can box up to N laps early" (since 12-20; the saved plan of this race's length, with the strategy you last raced on the briefing (12-30), else your pick; none saved, your default strategy from the fuel in the car, since 12-19: Full, then even with spare since 12-27, Full tanks if that's your pick) | said; laps as the briefing showed |
| At the line, short of fuel | the fuel call (short by N laps; within half a lap, "cutting it close", in litres) | said; short means short of the laps left, not of the reserve (12-18) |
| Just past pit entry, short, and the fuel won't reach your pit box the time after next (road: with 1 L left, a setting since 12-19; ovals 1.1 laps more) | "Box this lap, 4 tyres, add N litres" (fuel), or the leader's box calls when he's about to lap you | **iRacing's pit menu (F4): fuel to add N, all four tyres ticked** |
| The call window before pit entry; on an oval, spot 2 | "Box, box" | said, before you brake for the pits |
| On pit road | the pit box countdown, 5, 3, 2, 1 | in time with the box |
| In the box | pit service, then the stop | matches what iRacing did |
| At the line, once a stint (12-20) | "Fuel window open, box by lap N" when stopping that lap adds no stop | said once; N at or before the plan's lap |
| Every line while the window is open (B1, 12-23) | nothing (silent) | **F4 menu: fuel to add and tyres set each lap** (log: `pit service set (fuel window, silent)`); with autofill on, still Soma's litres a few seconds later |
| In the window, change the fuel yourself by 2 L or more | nothing | log: `he changed the fuel`; your number stands at the next line |
| Pulling away from the box | the stint ("This stint will be N minutes, box up to N laps early", or "Fueled to the end") | said once |
| Just before the pit exit line, after new tyres (12-21) | "Cold tyres" | said before the limiter comes off, not after |
| The next track spot after pit exit | "Remember, cold tyres" | said once, at spot 1 or 2 |
| Race: clicking to the grid (12-21) | nothing about tyres | no "Cold tyres" as you appear |
| Race start, road course, pace car out ahead of the grid | "Pace car in the pits", "Remember, cold tyres" | the reminder right after, not at a spot |
| Race start, standing start or oval | "Gridding has ended", "Remember, cold tyres" | the reminder right after, not at the green |

If the pit menu didn't change, note the lap and leave it until after the stop: the recording shows what Soma sent,
and the log says `pit service set: …` or `NOT set (Windows refused)`.

**Runs**

- **12-14, `20261214-180009`** (Glen, Merc, AI, 20 min): the fuel call and the pit box countdown worked. **Failed:** no
  box call, so Soma never set the service (iRacing's default 106 L + tyres stood): box ahead of the leader only speaks
  when the leader is about to lap him. Fixed: "Box this lap" for fuel (`ff6171b`). Also a false "Wait, After P10" at
  155 kph (stale 60 Hz frames; fixed `de06571`, fixture `glen_stale_estimate`). Run again.
- **12-19, `20261219-171513`** (Ricard GP, Merc, AI, 20 min, 15 L, a set lasts 30 %, autofill on): **passed.** "Short 6
  laps on fuel, one stop does it"; just past pit entry "Box this lap / 4 tyres, add 26 litres" with `pit service set: 4
  tyres, add 26 litres`; "Box, box"; "Stopping for 4 tyres, 26 litres of fuel and tearoff"; the box countdown 5, 3, 2, 1;
  "Fuel to the end, 1 lap spare". **Soma's litres win over autofill:** iRacing added 26.0 L (autofill enabled, not
  active), four tyres, 31.0 s in the stall. He reached the stall with 0.43 L (road: to 0.0, his rule), after iRacing's
  own estimate said under a lap. Not heard: the plan on the grid (saved 5 s before gridding ended). For Ricard use a set
  lasts 30 %: at 50 % (53 L) a 20 min race burns about 38 L, so the stop would be fuel only.
- **12-22, `20261222-182234` then `20261222-182728`** (Ricard GP, Merc, AI, 20 min, a set lasts 30 %; one Soma, the
  release 12-21 20:09): the first start had too much fuel for a stop and he left after a lap; the restart had 15 L.
  **Passed:** "Pace car in the pits / Remember, cold tyres" both starts; "Box this lap / 4 tyres, add 26 litres" with
  `pit service set: 4 tyres, add 26 litres`; "Box, box"; the service line; the box countdown; "Cold tyres" before the
  exit, "Fueled to the end", "Remember, cold tyres" at the next spot. **Failed:** no plan on the second grid and no
  fuel call: the restart carried the first race over (an AI race is always sub-session 0, session 0; backlog, Bugs).
  **Not a fair check:** the first grid's plan ("2 stops, laps 3 and 6") came from Claude's setup step, Tank 15 (the
  briefing's Tank is the tank size, not the fuel at the start), so no "box up to N laps early" (the plan's stops weren't
  the fewest). "Fuel window open" can't come in a 3-lap first stint (already open at the stint's first line isn't news).
- **12-25, `20261225-091150`** (Motegi, Merc, 40-odd AI, 20 min, 25 % tanks): "Fuel window open, box by lap 7" after lap 3; the service
  set silently at three lines (14, 17, 16 L); box call, stop and "Fueled to the end" as they should. One lap too much fuel (backlog, Laps
  left in timed races). Not tried: changing the fuel himself in the window.

## Leave the pits in qualifying

Needs a **timed (open) qualifying** session: a race against AI with qualifying, if iRacing runs it timed; else a
league or official qualifying.

**Setup:** the briefing's qualifying: Minutes (the session's), Ends at (your class's end on the clock, 0:00 when
it's the session's end), the last-lap rule, Run; **Save race plan**. It shows "Leave the box from … to …".

| When | Soma says | Check |
| --- | --- | --- |
| In the garage or the box, 60 s before the leave-by time | "Leave your box in 60 seconds" | the session clock reads leave-by + 1:00 |
| 30 and 10 s before | "30", "10" | |
| At the leave-by time | "Go now" | leaving then, the laps planned fit before the flag |
| Off pit road (C1, 12-23; **re-save the plan first**: plans saved before 12-23 have no run or lap for it) | "Safe by N seconds" | N ≈ the time you left before leave-by + the buffer |
| Spot 2 of the out lap | "Safe by N seconds" again | |
| A session with 2 laps and a clock (12-25; no plan needed): leaving the pits, spot 2 | "Safe by N seconds" | N ≈ the clock left as you finish lap 2 |
| Others beat your time while you're on track (12-25) | "Down to P…" at spot 1 or 2 only | one call a spot, your place then |
| Your window ends before the session (12-25) | "5 minutes left in qualifying" | 5 minutes to your window's end |
| At the line, only when it moved more than 5 s (a setting) | "Safe by N seconds", or "One lap short: push, or drop a lap" | back off for a gap: the number drops by what you gave |
| On the last lap | nothing | |

**Runs**

- **12-14, `20261214-180009`** (AI qualifying, 15 min ending at 5:00, run 5, leave by 12:30): passed. 60, 30, 10, Go now
  on time; out lap + 4, the last started with about 5:30 left (30 s spare against 10 planned: the out lap is quicker
  than lap + drive-through). His asks: time-left calls to his window's end, a "clear by" margin each lap, beat the
  pack out (backlog).

## Car exiting the pits

Whether it's early enough to look, and true when he does: the recordings can't say. Any busy practice at a road course with a map
(Track tab), 15 minutes; pits are busiest just after a session opens.

| When | Soma says | Check |
| --- | --- | --- |
| Coming up to pit exit at pace, a car leaving in front | "Car exiting pits, ahead of you" (spotter's voice) | you had time to look, and it was there |
| The same, and you pass it before the first turn | "Car exiting pits, you're closing fast" | said before you're on it |
| Level with you at pit exit | "Car exiting pits, beside you" | then the spotter's own car left / right |
| A car leaving that you never see | nothing | tell Claude the lap if it spoke |
| Leaving the pits yourself, a car coming down the straight | "Car coming, just behind you at turn 1" (or "at turn 1 with you") | soon enough to use, and it was there |
| Leaving with nobody near | the engineer: "Pit exit clear" | nobody was, and it came before "Cold tyres" |
| In a race, a few seconds after turn 1 | the engineer: "You're P13, Smith 4 seconds ahead, a prototype 2 seconds behind" | true, and not while the spotter is busy |

**Runs**

- **12-25, `20261225-091150`** (Motegi, Merc, AI): leaving the pits, said: "Car coming, just behind you at turn 1" (practice), "Pit exit
  clear" (qualifying, race), "You're P21, Van Veen 5 seconds ahead, P22 Brown 1 second behind". Not yet checked against the cars.
  "Car exiting pits" never came: still to run.

## Faster cars over the engineer

Since 12-30 (Motegi 12-29, his: "Lapping cars got delayed until after the radio call"): the counts of a car coming up behind you go
before the engineer and cut off his line. Only audio can show it; the recordings say when a call was made, not when it played. A
multiclass race (GT3 with prototypes), or practice with faster cars, 20 minutes.

| When | Soma says | Check |
| --- | --- | --- |
| A prototype closing while the engineer talks (a lap call, a strategy line) | his line stops; "Prototype approaching, 5 seconds", then his line again (a lap call at its next spot) | the count came at once, his line came back |
| A string of prototypes | "4 prototypes approaching, 3 seconds" with no wait to render (the log: "rendered in 0 ms") | on time, before the first is beside you |
| The spotter calls a car alongside during a count | the spotter cuts the count; it's said again once, measured again | not said a third time |

**Runs**

## A car you're racing pits

Whether it's soon enough to push on, and not too much talk. Any road race with a stop; it says nothing until **you** have made
yours, so pit before the cars around you. Expect 0 to 3 lines a race. Against AI on small tanks they all stop on the same lap (his,
12-25, Motegi): stop a lap or two before it.

| When | Soma says | Check |
| --- | --- | --- |
| After your stop, a car of your class goes in and would come out within 3 s of you on fuel only | "Smith has entered pits. He will exit 2 seconds ahead of you if he doesn't take tires" | in time to push; about right if he took only fuel |
| He's still stopped 4 s after his fuel is in, and you took no tyres | "Smith is taking tires, we'll keep an eye on him" | he comes out well behind that |
| The same, and you took tyres | nothing | a non-threat (his, 12-24) |
| He leaves his box within 3 s of you | "Smith is leaving his box. He will exit 1 second behind you, no new tires" | he's there at pit exit; does a line this late still help? (his, 12-24) |
| IMSA races | the same without the tyre words | tyres go on with the fuel there, so Soma can't tell |
| A car with a black flag, or damage it must fix | nothing until it leaves its box within 3 s of you | how long it's held can't be known (since 12-25) |
| The car one place ahead or behind goes in with its black flag out (any race, before your stop too) | "Smith is in the pits, serving a black flag" | it was, and worth hearing (since 12-25) |

**Runs**

- **12-24, `20261224-200218`** (Road America, Merc, 40 min race): one line, and it was **wrong**. "P19 Ahsan in the Ferrari is taking tires. He will
  exit right with you" (2204.6 s). Ahsan had a black flag (from 2091.9 s), stood in his box 137.6 s in all, the flag on for the first 67.6 s, and came
  out 115 s after you had passed pit exit. Fixed 12-25: a car held for a flag isn't placed. Run again: no true line heard yet.

## Black flag

"Hold" and "Go" come from one stop on record, and the pit service boxes can only be checked in the sim. A short **race against AI**, no
rating at stake. Speed on pit road for a flag; more over the limit should bring a stop instead of a drive-through.

**Setup:** tick four tyres, some fuel and the tearoff in the pit menu before the flag, and note the litres.

| When | Soma says | Check |
| --- | --- | --- |
| The flag comes out as you leave the pits | "Black flag, from the pits. 3 laps to serve it" | **the pit menu: everything unticked**, and it stays that way |
| At the line | "Black flag, 2 laps left to serve it" | iRacing's own count, if it shows one |
| Onto pit road | "Serving the black flag. Drive through, or stop in the box if it's a stop and go" | no "Clear your pit service"; the count to the box |
| Stopped for a stop-and-go or a hold | "Hold", then "Go" | "Go" as iRacing lets you go |
| Back on track | "Black flag cleared" | **the pit menu: tyres, fuel and tearoff ticked again, the same litres** |

**Runs:** none yet.

## Box for fuel in practice

A test drive (01-02, his "No box this lap call?" and "No new PB call?" at Motegi 12-28). **Setup:** a test drive with about 5 laps
of fuel; drive until it runs low, then box when told. The recordings say when it comes (Ricard 12-22: at 1.3 laps, he boxed with
1.3 L); this is about hearing it.

| When | Soma says | Check |
| --- | --- | --- |
| A lap beats your best | "Personal best, 1:48.4" (alone, never "Fastest lap of the session") | from the second timed lap |
| Just past pit entry, about 2 laps of fuel left | "Box this lap or you run out next lap" | early or late for the fuel you had; nothing after it (you set the fill) |
| The lap you come in | "Box, box", before pit entry | in time to brake for the pit lane |

**Runs:** none yet.

## Grid alarm

Any race (01-01, after the Nordschleife grid closed at 60 s with him out of the car). **Setup:** be in the garage, out
of the car, when the race session opens; click to the grid after 10 s or so.

| When | Soma says | Check |
| --- | --- | --- |
| The race session opens, you in the garage | "Gridding has started", then three beeps every second | the beeps start within a second or two, not near the end; a line the engineer says is heard whole, the beeps wait for it |
| You click to the grid | the beeps stop | none once you're in the car |

**Runs:** none yet.

## Pace car on an oval

Any oval race with a caution (12-25, trucks or ARCA); no setup. The recordings cover the timing, so this is about hearing it.

| When | Soma says | Look at |
| --- | --- | --- |
| Caution, you're driving round to the pack | "Pace car in turn 2", "Pace car on the back straight", "Pace car entering turn 3", at least 6 s apart | the pace car really there when it's said; too many on a short track |
| In line behind it | nothing more | whether it stopped too early or too late |
| Lights out, before the pace car pits | "Get ready", then "Pace car in the pits" | enough time for second gear |

## Minimum speeds in practice

Any practice session, a few clean laps (12-28, first at Motegi). The turns are the Track tab's; check they sit where you'd
call the turns before relying on the numbers.

| When | Soma says | Look at |
| --- | --- | --- |
| Out lap and first timed lap | nothing | no best lap yet, and the out lap never counts |
| After a green lap, on the way out of a turn | "Turn 5, 4 slower" / "Turn 8, 3 faster" when 3 km/h or more off your best lap there | said soon enough after the turn to still remember it; the number matching the corner you felt |
| A turn within 3 km/h of your best | nothing | too quiet or too chatty: the panel's "from" |
| A spin or off in a turn | nothing for that turn | |

**Runs:**

- 12-28, Motegi, Merc GT3, test drive (`20261228-170539`, 75 min; iRacing's test drive reads as Unknown, taken as
  practice): 225 lines, rendered in 1.2 s median, 2.5 s at most. His: "useful", not too late at most exits, "encouraging to
  hear turn whatever faster". Open: he couldn't tell which lap it was against, nor why a turn was silent; the ghost car was
  ahead on a "faster" exit; by section instead of by turn (all in the backlog, Minimum speeds, next).

## Question clips

His, 12-27: "a crap shoot of audio to process". Soma records what he asks; the clips are the test set for hearing him (his bar:
far better than DRE, whose mishearing made him repeat himself). Since 12-30 it hears and answers them too: that's
[Asking aloud](#asking-aloud). Any race; no setup beyond the key.

**Setup:** Voices & sound, **Question key**: tap the wheel value, hold the wheel button or buttons, let go; it shows the
buttons. Pick **mic**: the Quest's ("Headset Microphone (Oculus Virt") in VR. It's there only while Link runs; until then
Soma listens on Windows' default and moves to it within 5 s (the log says which).

| When | Do | Check |
| --- | --- | --- |
| On the page, before driving | hold the key, ask anything, let go | two quiet pips; the log has `question key down` and `question clip: ... (N s, the mic)`; What Soma said shows what Whisper heard (or why it didn't) |
| On track, page open | the Ask tab | each request's answer changes as the race does (gap, place, fuel); once the car ahead has pitted, car ahead says "pit N laps before/after you" (ovals too); type a phrase another request has: "Can't add"; an iRating request gives your place and the line as the grid said them, an Incidents one your count as the incident call did (01-01); in an AI race with !yellow$ in chat macro 15, "throw caution" throws one and Soma says "Caution thrown" |
| In the race, anywhere | ask what you'd want to know: gaps, fuel, laps left, a driver by name, the car ahead | a pip after each, unless a call was playing |
| After the race | nothing | the clips are in the recording's `questions` folder, one per question |

Claude then runs them through Whisper and counts: words right, names right, how long each took.

**Runs:**
- 12-27, ARCA Michigan (`20261227-194636`): 7 clips, all saved, pips heard; the mic left on Windows' default (in VR, loud
  enough: -23 to -28 dB). Scored in [voice-trials.md](../voice-trials.md): 6 of 7 with Whisper small, primed. Not tried: the
  mic picker in VR.

## Asking aloud

His design, 12-30: Soma hears the clip and answers at once ("We can start with immediate responses as soon as it gets it"); a
clip that starts with the note word is a note. Whisper on this PC took about 3 s a clip on 2 threads with iRacing closed (1.7 s on 4, the default, his 01-01): live, with the
sim running, is the number that counts; the question threads setting is the dial.

**Setup:** Soma Dev, the panel's Voices & sound: under Question key, "Whisper: ready ..." (the first start downloads the model,
264 MB: wait for it). Answers to your requests and Say again both at **When asked**; note word **note**. A practice session,
any road course, the sim live, the page open on What Soma said.

| When | Do | Check |
| --- | --- | --- |
| Out of the car, before driving | hold the key: "car ahead" | What Soma said: `"Car ahead." → car ahead` from you, then "No session yet." if iRacing hasn't loaded a session, else the answer |
| On track, a car ahead | each starting request, one per straight: car ahead, gap ahead, gap behind, race update, fuel update, strategy update | each heard right (What Soma said, `"..." → request`); the answer after it, from the race then; **the time from letting go to the answer** (the log: `question clip:` to `engineer:`, its `heard in N ms` and `rendered in N ms`) |
| On track | "Note, the car feels loose in turn 3" | `Note: The car feels loose in turn 3` in What Soma said; nothing said back; a .txt beside the clip with the words |
| On track | something no request has, e.g. "where's the leader" | `→ no request has those words`, then "Say again", said even straight after a long engineer line (01-01) |
| After | the Ask tab, Heard this run | every question of the race, the ones with no request first; ▶ plays the clip; "Add to…" puts its words on the request picked |
| On track | a long one in a corner (to feel the timing) | whether at once is right, or the call window would be better (his call: "if I start getting mad or not listening enough during corners") |
| After | nothing | iRacing's frame rate held while Soma heard (his bar: above 50 FPS); each clip has its .txt |

Claude then reads the log against this table, scores the clips in [voice-trials.md](../voice-trials.md) as a run, and adds a line here.

**Runs:**

## Pages update live

His ask, 12-19: "this stuff needs to feel like it's updating live"; the data there on demand, without switching tabs,
leaving the session or restarting. Read on triggers only (his, 12-19: a read while driving lagged): stopped in your
pit box after a run, out of the car, or the header's **Refresh**. Never at a race stop.

**Setup:** Soma Dev, a test drive or practice at a track and car with **no races.db data yet** if you can (a new
combination shows the most), then a race against AI (qualifying on, short).

| When | Do | Check |
| --- | --- | --- |
| Joined, before a lap | look at the header | Refresh greyed only before the recording starts; "This session not read yet" |
| Practice or a test drive, 2 clean laps, then stop in your box | Briefing open | within a few seconds its numbers change where you are; "This session read N s ago" resets; no stutter while driving |
| Same, on the Debrief | open it | "Live · …" picked, your laps there |
| A new track, after a clean lap, in the box | Track tab | the track is listed, the map appears without a restart |
| Out of the car in the garage | the log | `recording read into races.db` once |
| Qualifying, after a lap | press **Refresh** | "Read: every page is up to date"; the Debrief follows to the qualifying session |
| A race pit stop | nothing | no read in the log while in the box |
| After the race, out of the car | the Debrief | the race is there |
| Race start | the log's `fuel: starting burn …` | it has your practice burn, not "none in races.db" (looked up again after each read) |

**Runs**

- **12-19, `20261219-173904`** (Paul Ricard test drive, Merc, on the 30 s timer build): lag felt; the session wasn't
  read (its type is "Unknown", the timer read only Practice); one Refresh at 17:45:48 got the event but no laps.
  Rebuilt on triggers (`claude/read-triggers`). Run again.
- **12-19, `20261219-175749`** (Paul Ricard test drive, on the trigger build): passed, his word: "the pages do update
  live". Not yet run: qualifying Refresh, a race stop, after the race.

