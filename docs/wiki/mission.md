# Mission

What Soma is for, and the test every feature passes before it's built. His, 12-18: a soft reset after
the Debrief tab showed data with no clear reason to show it.

## The mission

> **Soma holds the race picture so the driver doesn't have to.**
> - **In the car:** it speaks when he must act, or when hearing it lets him stop checking.
> - **Out of the car:** it shows its work, so he can trust the numbers it acts on, and it does a crew's
>   job to make the next race better.

The driver needs to trust the software. Once he does, he doesn't have to carry the race picture in
his head: he can just race and act on what he's told.

## Two kinds of work, in two places

| | In the car (live) | Out of the car (between sessions) |
| --- | --- | --- |
| **Proof** | Trust calls: "Caught P3 by 7 seconds" | Debrief: "is this the session I drove?" |
| **Action** | Spotter, engineer and strategist calls | Mechanic, coach and strategist plans |

**Proof** is real work, not decoration. A trust call needs no action from him; its job is to show that
Soma has the picture, so he stops looking at the black box. The debrief does the same after the
session: a strategist working from a wrong tyre rate is worse than none, and only he can catch a
wrong number, because he remembers how the session went. Trust calls cost radio time that action calls
also need, so they get a budget (open, his).

**An order needs proof** (his, 12-24, on "box for dry tyres"): "we can't say to box if we don't have the backing behind it. We
can state the fact so that it can prove that it's aware". Without the numbers that show an action pays, the call states what
Soma sees and he decides.

## The test

Before anything is built: **"What decision does this change, who makes it, and when?"**

- Proof counts as a decision: **"Do I trust this number enough to let Soma act on it?"**
- No answer means it's **exploring**. That's still worth doing, because it's where his ideas come
  from, but it lives in a throwaway page, not in Soma.
- A question that comes out of exploring ("which corners are my problem children?") goes in the
  backlog under the hat that would own it. Then it's built. This is the 10-10 rule from the hub:
  the questions he keeps asking become built-ins.
- **Every backlog item from 12-18 on names its hat and the decision it serves.** Older items
  aren't retrofitted.

## Who speaks (his, 12-18)

**Soma** produces the facts and has no voice. It sends them to two places:

- **The strategist** (its own voice) filters Soma's facts by the race goals and sends the ones that matter to the
  **engineer** (its own voice) to say. Its own voice is for the decisions: push, defend, save, box. In his words, the
  strategist "is just a way to filter out the situational awareness calls that currently exist, but also its goal is
  to satisfy the race goals". The race goals are in [strategy math](strategy-math.md): finish, beat the expected
  position, beat the iRating line, then time.
- **The spotter** gets its facts straight from Soma and works as it does now: what's around the car, said at once.

**The strategist's goals, in order** (his, 12-18). Each is worked on only once the ones above it are on plan:

1. **Finish.** The threats are the incident points and fuel. Calls about them always get through.
2. **Beat the expected position:** his rank in the field by iRating ("You're 4th of 17 by iRating" means P4). "iRating
   is the actual metric."
3. **Beat the iRating line,** if it's ahead of the expected position ("P8 or better gains iRating"). Behind it, beating
   the expected position covers it.
4. **Don't lose places** once 2 and 3 are on plan.
5. **Gain more places,** only where that's realistic (a car he'll catch before the flag). Race time on its own matters
   little once the goals above are met.

Example, the VIR win 12-18: expected P4 of 17, line P8, so P4 was the target. He started P4, already on target, so the
next job was not to lose P4, then "P1 to P2 group ahead, plus 76 iRating available". He won.

A fact the strategist holds back isn't lost: it stays in the log, and the debrief can show what was held and why. This
also answers the trust budget: the proof calls built his trust, and now the strategist thins them out.

## The hats

Each hat has one goal. What each one says, and when it says it, is his to write: his sheet
[Soma calls by hat](https://claude.ai/artifact/VPqF9AuKyWiMfFifJ5Y56H) lists every call under its hat.

| Hat | Goal | Decision it serves | When |
| --- | --- | --- | --- |
| **Spotter** | No contact he didn't see coming | Where to put the car | Live, seconds |
| **Engineer** | He never has to look away to know his race | Push, save, defend | Live, laps |
| **Strategist** | The best expected result against his race goals (finish, beat the expected position, beat the iRating line, then time: [strategy math](strategy-math.md)) | Box or stay out, and what service | Live and pre-race |
| **Mechanic** | A car he can drive faster and more consistently | Setup change | Between sessions |
| **Coach** | He knows where the time and the incidents are | What to practise | Between sessions |

Whether hats get their own voices is the open "Spotter / engineer / strategist" item in the
[backlog](../backlog.md) (his 12-12: "when the strategist talks, we listen"). The hats are a design
layer for now: in the code every call still speaks in one voice.

### Calls by hat (his sheet, 12-18)

His sheet [Soma calls by hat](https://claude.ai/artifact/VPqF9AuKyWiMfFifJ5Y56H) is the source; this is its copy.
**A new call goes on the sheet first, then here.** Good enough as it stands; revisit as calls change. Proof:
it shows Soma has the picture. Action: he does something. Both: either, depending on the moment.

**Spotter**

| Call | Kind | What he hears | When |
| --- | --- | --- | --- |
| Car left / right / clear | Action | Car left. Still there. Clear. (also Three wide, Two left) | Any overlap iRacing reports; a clear after every called overlap |
| Car alongside at starts | Action | Car alongside | On the start, side by side on the grid or rolling |
| Safe to rejoin | Action | Wait, after P5, 3 seconds. Safe to rejoin | Any session, under green, on track off pit road (12-23; the out lap too, 12-27): stopped or slow within 5 s of his own off, spin or incident (12-23) |
| Pace car | Proof | Pace car is rolling, 4 seconds ahead. Pace car in the pits | When the pace car goes out or comes in |
| Where the pace car is | Proof | Pace car in turn 2. Pace car on the back straight | Ovals, cautions: at each turn and straight until he has caught the pack |
| Get ready for the green | Action | Get ready | Ovals: iRacing holds the green, 13 to 25 s before it. His cue for second gear |
| Pit box countdown | Action | Box in 5 ... 3 seconds ... 1 second | Seconds to his stall at the pit speed limit |

**Strategist**

| Call | Kind | What he hears | When |
| --- | --- | --- | --- |
| Fuel to the end | Both | Fuel to the end, 2 laps spare. Short 6 laps on fuel, one stop does it | Races, at the line once it can tell, and when it changes |
| Fuel window | Action | Fuel window open, box by lap 30. Box up to 9 laps early now, was 11 | Races, at the line: once a stint when boxing that lap adds no stop at his highest burn; how many laps early he can box with the plan, leaving the box, and when it changes by more than his burn's spread (12-20) |
| Box ahead of the leader | Both | The leader will catch you this lap. Box this lap / Fuel only, add 37 litres | Races with a stop due: once a stop would put him behind his class leader |
| Box for fuel | Action | Box this lap / Fuel only, add 37 litres | Just past pit entry, when the fuel won't reach his box the time after next and falls short of the finish. Races with the service; practice and test drives "Box this lap or you run out next lap", no service, the session's clock for the finish (01-02) |
| Pit call under caution | Both | Box. Fill it, another stop to come, 4 tyres. Stay out. Fuel to the end, 1 lap spare | Ovals, under caution: fuel to the flag and tyre sets over the green laps left |
| Race plan on the grid | Proof | 2 stops, laps 24 and 48. You can box up to 11 laps early | As he gets in the car on the grid: the saved plan of this race's length (Race this on a briefing row since: the plan races that row, its stops and all, 12-30, after the Motegi grid said the plan saved the day before); none of its length, his default strategy (Full, then even with spare since 12-27, or Full tanks) from the fuel in the car, saying the saved plan's length (his, 12-20); no burn known on the grid, at the line once his burn is measured, only if a stop is needed |
| Turn numbers | Proof, then teaching | Turns 8 and 9 | First out lap of practice, just before each turn: his, else Soma's picks |
| Page: Race briefing | Proof | (the plan, strategies, what's known for this track and car) | Before the race |

**Engineer**

| Call | Kind | What he hears | When |
| --- | --- | --- | --- |
| Faster than the car ahead | Proof | Faster than P5 by 0.4 seconds / Gap to P5 ahead is 2.3 seconds / You'll catch them in 3 laps | At his spot; his last lap against their usual pace, only a car he'll reach before the flag |
| Slowest car ahead | Proof | Slowest ahead is P3, 0.2 quicker | Laps he caught nobody; only when that car was quicker by at most 1 % of his lap |
| Gap to the car ahead | Proof | Gap to P4 ahead is 0.9 seconds | The fallback when Slowest car ahead is off |
| Fastest car behind | Proof | P5 behind is faster than you by 0.4 seconds a lap / They'll catch you in 6 laps. You're pulling away from P5 | A car that reaches him before the flag at that rate; once, until one of them pulls away |
| After a pass | Proof | P4 ahead, you're 0.3 a lap quicker, plus 14 iRating available | 5 s after his last pass, once clear of the car passed; a place gained with the same car still ahead is no pass (12-30) |
| Race milestones | Proof | Halfway home, 12 minutes left. 5 laps to go. Last lap | Always at the line |
| Flags | Proof | Green. Yellow, 2 cars. P4 caused it. Yellow cleared. Debris. Meatball. Black flag. Checkered flag | When the flag changes |
| Incidents | Action | Off track, you're at 2x. 1 a minute from here | Each incident: what it was and his count; the rate he can afford when close to a limit |
| Car ahead went off | Proof | P4 towed (or his place once he's passed them) | A car ahead within 10 s: once it's back up to speed, towed, or passed |
| Car lapping you | Proof | The leader will lap you in 6 laps (boxing now adds a stop, stay out, planned stop in 31 laps). P2 lapping you, 3 seconds back. P5 and 1 more lapping you, 5 seconds back | At the line when the leader will lap him, once; then a countdown as the nearest lapping car of his class arrives, a bunch of them one call |
| Faster car approaching | Both | Prototype approaching, 5 seconds. 3 prototypes approaching, 5 seconds. 3 seconds to approaching prototype | Races: a faster class, lapping him or not; practice: anyone faster. A countdown as they arrive |
| Lapped car ahead | Proof | Blue flag car ahead, 3 seconds. Blue flag ahead of P12 to P14, 3 seconds | Once, as he closes to 3 s of a car he's lapping |
| Rain | Both | Rain starting, light. Track is moderately wet, it'll get wetter. Rain stopped, it'll start drying | In the car: rain starting, stopping, heavier or easing |
| Tyres vs track | Both | Track is very lightly wet, no rain. In the pits: consider setting to wet tyres, track is moderately wet, light rain | Once, when the right tyre changes |
| Box, box | Action | Box, box | On the lap he's coming in, before pit entry; on an oval at spot 2 |
| Pit service | Proof | Stopping for 4 tyres, 37 litres of fuel and tearoff | On entering pit road |
| Pit repairs | Both | Repairs 1 minute 20, optional 2 minutes 10. Required repairs done | In the stall, then a countdown |
| Leave or lose a lap | Both | Leave in 8 or lose a lap. Leave in 30 to stay ahead of P7. Let the leader by, 5 seconds | In the stall while repairing: the pace car, the leader or the car behind to pit exit, less his drive out and enough to stay ahead through his out lap |
| Strength of field | Proof | Strength of field 2123. You're 8th of 12 by iRating | Races, on joining and at the start |
| iRating line | Proof | P7 or better gains iRating | Races, on joining and at the start |
| Drivers you've raced | Proof | (drivers in this race he's raced before) | On joining |
| Session timing | Both | Gridding has started. 1 minute until gridding closes. 5 minutes left in qualifying | Session clock milestones |
| Grid alarm | Both | (three beeps a second) | From gridding's first second while he's out of the car (01-01) |
| Leave your box (qualifying) | Both | (countdown to his leave-by time) | Timed qualifying, in the garage or the box |
| Qualifying result | Proof | P4, 2.4 off P1. Down to P5. Invalid lap, still P4. Qualified P8, 1.7 off P1 | After each of his laps, each drop, and when it ends |
| Hot lap behind | Both | Hot lap behind, 4 seconds | Practice and open qualifying, on his out lap |
| Your best lap | Proof | Personal best, 1:32.1 | Races, practice and test drives, when he beats his best this session |
| Fastest lap of the session | Proof | Fastest lap, P3, 1:32.4 | Races and practice, green laps from lap 2 |
| Practice: what's known | Both | (a briefing line now known, and what to get next) | Practice, when his laps fill a race briefing line |
| Where the spots are | Proof | Radio call 2 | First lap of practice and qualifying, as he passes spot 2 |
| Session changed | Proof | Session changed | Practice to qualifying, server switch |
| Soma ready | Proof | Soma ready | Once when Soma starts |
| Connected | Proof | Connected | When iRacing connects |

**Coach:** Page: Track (the track outline, turns, call spots), set up per track. **Mechanic:** nothing yet.
**Unsure:** Page: Debrief (any session from races.db).

**His notes on the sheet, open:**
- **The pace calls** (faster than the car ahead, slowest car ahead, gap ahead) are proof today, but what he does with
  them is a strategist decision: push to catch them, or is it possible at all? Whether the strategist hands them on,
  changes them or holds them is the next design question.
- **Pit service** is proof twice: Soma knows the plan, and it's reading the service set in the car.
- **iRating line:** it's roughly the field size ÷ 2; what he'd rather hear is the iRating gained or lost per position.

## The debrief's job

Proof first, discovery second.

- **Done when every number a call uses is on it**, next to what happened, so he can check it: fuel
  per lap, tyre rate, pace, pit lane time, laps left, incidents. A number that feeds a call but
  isn't on the page is a gap.
- Anything on the page that feeds no call is labelled **exploring**, so it's clear nothing depends
  on it yet.
- Questions it raises go to the backlog under their hat (problem corners: the coach).

## The data

His, 12-18: recording every session only pays off if the data can be used, **by the code and by
him, inside Soma and outside it.** It isn't a hat; it's the crew's logbook that every hat reads.

- **For the code:** races.db and the archive's manifest.json ([race database](race-database.md),
  [recordings](recordings-and-tests.md)).
- **For him:** a recording says what it was without being opened: date, kind (race, practice,
  qualifying, test drive, offline), event or series, track, car, laps. Folders are named by start
  time only today; the Debrief tab's session list reads better than the folders do.
- **Outside the code:** the data can leave Soma in a plain form (CSV for a spreadsheet). His:
  unlikely to be needed, but it should be possible.
