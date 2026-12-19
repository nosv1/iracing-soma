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
  to satisfy the race goals". The race goals are in [strategy math](strategy-math.md): finish, beat the iRating line,
  then time.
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

Each hat has one goal. What each one says, and when it says it, is his to write.

| Hat | Goal | Decision it serves | When |
| --- | --- | --- | --- |
| **Spotter** | No contact he didn't see coming | Where to put the car | Live, seconds |
| **Engineer** | He never has to look away to know his race | Push, save, defend | Live, laps |
| **Strategist** | The best expected result against his race goals (finish, beat the iRating line, then time: [strategy math](strategy-math.md)) | Box or stay out, and what service | Live and pre-race |
| **Mechanic** | A car he can drive faster and more consistently | Setup change | Between sessions |
| **Coach** | He knows where the time and the incidents are | What to practise | Between sessions |

Which existing calls belong to which hat, and whether hats get their own voices, is the open
"Spotter / engineer / strategist" item in the [backlog](../backlog.md) (his 12-12: "when the
strategist talks, we listen").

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
