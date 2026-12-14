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

Each run gets a line under its test: the date, the recording, what passed, what didn't.

## Pit stop, end to end

The box calls are race-only, so this is a short **race against AI**, not a test drive.

**Setup**

1. iRacing: a race against AI, any road course with a GT3 (written for Watkins Glen Classic Boot, the Merc), **20
   minutes**, 4 or 5 AI quick enough that **you won't lead**: the box-ahead call is silent at P1.
2. Garage: start on **15 L** (about 4 laps), so a stop is due early.
3. Panel: **a set lasts 50 %** (53 L), so the stop takes tyres; put it back to 150 % after. (At 150 %, expect fuel
   only.)
4. Briefing, the track and car: race **Minutes 20**, a strategy, **Save race plan**. It says "Saved"; reopening the
   briefing brings the inputs back.

**In the race**

| When | Soma says | Check |
| --- | --- | --- |
| At the line, short of fuel | the fuel call (short by N laps) | said |
| About 3 laps before the stop | "Box within N laps to stay ahead of the leader" | said |
| The lap to stop | "Box this lap, 4 tyres, add N litres" | **iRacing's pit menu (F4): fuel to add N, all four tyres ticked** |
| The call window before pit entry | "Box, box" | said |
| On pit road | the pit box countdown, 5, 3, 2, 1 | in time with the box |
| In the box | pit service, then the stop | matches what iRacing did |

If the pit menu didn't change, note the lap and leave it until after the stop: the recording shows what Soma sent,
and the log says `pit service set: …` or `NOT set (Windows refused)`.

**Runs**

- (none yet)

## Leave the pits in qualifying

Needs a **timed (open) qualifying** session: a race against AI with qualifying, if iRacing runs it timed; else a
league or official qualifying.

**Setup:** the briefing's qualifying: Minutes (the session's), Ends at (your class's end on the clock, 0:00 when
it's the session's end), the last-lap rule, Run; **Save race plan**. It shows "Leave the box from … to …".

| When | Soma says | Check |
| --- | --- | --- |
| In the garage or the box, 60 s before the leave-by time | "Leave the pits in 60 seconds" | the session clock reads leave-by + 1:00 |
| 30 and 10 s before | "30", "10" | |
| At the leave-by time | "Go now" | leaving then, the laps planned fit before the flag |
| Out on track | nothing more | |

**Runs**

- (none yet)
