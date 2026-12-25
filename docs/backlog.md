# Backlog

What's open, one line each. **Full text** (his words, the numbers, the open questions) is in
[backlog-ideas.md](backlog-ideas.md) under the same title; built ones move to [backlog-done.md](backlog-done.md). Rewritten
12-23 as an index (his: "bit overwhelming to look at right now, lotta ideas, lotta old ones").

## Next

- **A race to check the frame rate** (Ricard A3, 12-23): Kokoro on 2 pinned threads; compare the race's time under 50 fps
  with Ricard's 6.7 %, and the log's render times.
- **Human tests** (12-23): Pit stop, end to end, autofill on (B1's rows); Leave the pits in qualifying (safe by; **re-save
  the race plans first**); a practice spin (rejoin, no written test).
- **Human test** (12-24): [Car exiting the pits](wiki/human-tests.md#car-exiting-the-pits), 15 minutes of a busy practice.
- **Human test** (12-24): [A car you're racing pits](wiki/human-tests.md#a-car-youre-racing-pits), your next road race with a stop.
- **Human test** (12-24): [Black flag](wiki/human-tests.md#black-flag), a short AI race: speed on pit road.
- **Ricard debrief, his to design:** D1 who's pitting, who took tyres, who he's racing; D2 the talkative grid; D2 the
  faster class near spotter level (decided: the spotter takes it at 1 s; waiting, his).
- **CI:** `actions/checkout` and `actions/setup-dotnet` v4 to v5 (Node 20 retired; tooling, Claude's).

## Bugs (his flags)

- **Cars with no timed lap are missing in practice and qualifying** (12-24, Claude): "Safe to rejoin" can't see them
- **The race history re-read at start rarely finishes** (12-25, Claude)
- **Stop cost leftovers** (12-19, Claude)
- **A wreck ahead, part 2** (12-15)

## Seed from what's known, not just this session (12-14 night, his)

- **Pace carried across the event**
- **Pit exit timing from the exits on record** (12-14)

## Briefing as his sheet (12-14 evening, his; sheet "Strats" tab, column R)

- **Replays start without races.db** (12-14)
- **A faster car coming, in practice** (12-15, his)
- **Tyre change time per car** (12-14, his)
- **Qualifying, his flags from the Glen AI run** (12-14)
- **"No stop needed"**
- **Theoretical best** (his)
- **Event presets** (his)
- **Open, his** (his)
- **Qualifying pack** (his)

## Open design calls (his)

- **Race outlook for every car** (12-24, his): the whole, in three pieces; the next two lines are the first two
- **Pit window traffic** (12-24, his): piece 1, who's in his pit window and the gaps, fuel only against tyres
- **The story finished** (12-24, his): how a "catching you" ended
- **Pit to get out from behind a slower car** (12-24, his): piece 2, draft rules
- **Push or bring it home: iRating against safety rating** (12-23, his)
- **A race view in the Debrief** (12-23, his)
- **Where the time goes, across the week** (12-23, his)
- **Class leaderboard and cars that didn't run the race** (12-23, his)
- **Tyres when they're cheap, not only free** (12-23, his)
- **Other cars' tyre times and tanks** (12-23, his)
- **Strategy dial** (12-13, his)
- **Tyres on ovals** (12-13)
- **Road-course cautions** (12-13, his)
- **Safety cars in the strategy** (12-13)
- **Wets or drys, proved by lap times** (12-24, his)
- **Equal stints when a stop is still to come** (12-20, his)
- **Where his box is in the pit lane** (12-20, his)
- **IMSA 2 h 40 at the Glen, 12-20: its own list** (12-20, his)
- **Name races by what they were** (12-20, his)
- **The Track tab's map has no key** (12-20, his)
- **Pit road on the track map** (12-20, his)
- **Strategy stop labels overlap** (12-20, his)
- **Tyre life by green laps** (12-13, his)
- **Qualifying with no valid lap** (12-13, his)
- **Recordings a person can read** (12-18, his)
- **Spotter / engineer / strategist** (12-12)
- **Ghost cars in a bin** (12-12, his)
- **Following or not, strategy-wise** (12-12, his)
- **Tyre and pace falloff from history, as it happens** (12-12, his)
- **Road courses, next on the plate** (12-12, his)
- **Practice programme** (12-12)
- **Ghost cars** (12-12)
- **Box call buried** (12-12)
- **A page that explains each setting** (12-24, his)
- **Every tuning number a setting** (12-09, his)
- **Laps left in timed races** (his)
- **Join facts timing**
- **Facts per session type, and their order** (12-08)
- **Slowest car ahead** (his)
- **Which flags** (12-09)
- **Yellow wording** (12-09)
- **Flags through the spotter** (12-08)
- **Safety car window** (12-20, his)

## Calls to build

- **Box for fuel in practice** (12-19, his)
- **Facts view after a session** (12-18, his)
- **Overtake threat before a long straight** (12-18, his)
- **Strategist on the car-ahead and car-behind calls: the field's trend** (12-18, his)
- **Fuel weight and tyre falloff from races.db** (12-13, his)
- **Did they take tyres** (12-15, his)
- **Tyres or not, decided in the box** (12-16)
- **Pit command check in the sim** (12-13)
- **Where each call is said** (12-13, his)
- **Tyre change time in the briefing** (12-13, his)
- **Practice calls** (12-13, his)
- **Practice debrief** (12-13, his)
- **Save a stop on the grid** (12-19, his)
- **A rebuild of races.db in about a minute** (12-19, his)
- **Setups over a race week** (12-19, his)
- **Run plan display** (12-19, his)
- **Save a stop shows "best" on an unmeasured saving** (12-19)
- **Tyre options in the race strategies** (12-18, his)
- **"Soma learned it" confirmations** (12-13, his)
- **Mechanic** (12-13, his)
- **Spot 2 on road courses, automatic** (12-13, his)
- **GT3 restart line at the Glen** (12-13)
- **Rejoin report** (12-13, his)
- **Race updates in the call windows, a part at a time** (12-13, his)
- **Overtime fuel reserve** (12-09, his)
- **One countdown in the stall** (12-09, his)
- **Requests** (12-13, his)
- **A third spot on long tracks** (12-09)
- **Next car ahead, after a pass** (12-08)
- **Time until the yellow** (12-08)
- **Slow or stopped car ahead** (12-08, Claude)
- **Pit road** (Claude)
- **Line report** (11-11)
- **Which split am I in** (12-01)
- **Other cars' flags**
- **Oil pressure warning**
- **Water temp in the draft (ovals)**
- **Pre-race readiness** (12-10, his)
- **App grows past settings** (12-10, his)
- **iRating through pit cycles** (12-10, his)
- **What he knows** (12-10, his idea, for later; he has more ideas)
- **"When it's said" page, redesigned** (12-10, his; not built, mock first)
- **Every call carries its fix** (10-11, his)
- **Proximity per lap in the race database** (12-10, his)
- **Fuel rate by race type** (12-10, his)
- **Pit loss, measured on purpose** (12-10, his)
- **Fuel and tyre test** (12-11, his)
- **Sectors** (12-11, his)
- **Stale skipped test**
- **Strategy math sign-off** (12-10, his)
- **Priority reminder** (12-10, his)
- **Pit margin** (12-10, his)
- **Spot reminders** (12-09)

## Driving feedback

- **Watch my splits**
- **Start reaction time**
- **Braking smoothness**
- **"Keep me posted on X"**

## People and track

- **A People tab** (12-08, Claude)
- **Familiar driver near him** (12-08, Claude)
- **Mini sectors** (12-08)
- **Track maps for tracks not yet raced**

## Voice and app

- **Render ahead the other lines known before their moment** (12-23)
- **Getaway time from his own stops** (12-23, Claude, Talladega)
- **Hold and repeat** (12-09)
- **Tap-to-edit fields per call** (12-09)
- **Chat out of the seat** (12-09)
- **Incident debrief** (12-09)
- **Race prep / practice** (12-09)
- **DRE's voice commands as a menu** (12-13, his)
- **Kokoro dials** (12-08)
- **Australian voice** (12-08)
- **Voice personalities**
- **Tester warnings**
- **Hide / show the track map's legend** (12-20, his)

## Thoughts for later (his: not to build, kept so they aren't lost)

- **Last chance to pit in qualifying** (12-23, his)

## Debt

- **Closing any copy of the page can end Soma** (12-09)
- **Ruff over baseline in the old Python** (12-09)
- **A second event in one run gets no soma.log**
- **Session YAML lags telemetry ~0.8 s at an event start** (12-08)
- **Tests can't run the recorder**
- **Python version**
