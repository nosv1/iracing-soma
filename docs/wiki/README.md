# Soma wiki

How Soma works and why it's built that way. Each page: what it does, then the decisions with the
date and the reason. Ideas not built yet: [backlog](../backlog.md). Session history: [notes](../notes.md).

| Page | What |
| --- | --- |
| [Mission](mission.md) | **What Soma is for**: the hats, proof vs action, and the test every feature passes before it's built |
| [How the code works](how-the-code-works.md) | **Start here to read the code**: one frame from iRacing to your ear, every file in one table |
| [Running Soma](running.md) | Release vs dev, the window, Stream Deck keys, logs, settings file |
| [Spotter](spotter.md) | Car left / right / clear, the holds, "car alongside" at starts |
| [Engineer calls](engineer-calls.md) | Every call: when, wording, the numbers behind it (flags, yellows, gridding, incidents, passes, tyres, pits, lapping, qualifying, catching vs managing) |
| [Race database](race-database.md) | Every recorded race in one SQLite file: laps and stops of every car, conditions, results; what's in it, the numbers to check, example queries |
| [Strategy math](strategy-math.md) | Every formula behind a strategy call (fuel, leave or lose, catch, laps left, incidents, iRating), with unapproved choices marked |
| [Positions, laps, milestones](laps-and-milestones.md) | Order on track, laps left, milestones |
| [People and iRating](people-and-irating.md) | Race history, drivers raced before, SoF, iRating line |
| [Recordings and tests](recordings-and-tests.md) | Recorder, golden transcripts, fixtures, tools, CI |
| [Human-in-the-loop tests](human-tests.md) | Checks only a drive can do (pit service, qualifying countdown): setup, expected calls, what to look at |

**The rule over all of it** (his, 12-08): recorded data drives development. Every live run is
recorded; each problem he reports becomes a test cut from the recording before the fix; golden
transcripts show any change in what Soma says as a diff he approves.

**Code:** C# / .NET 10, `src/Soma.Core` (pure logic, no I/O beyond reading recordings),
`src/Soma.App` (iRacing, audio, settings page), `tests/Soma.Tests`. NASA/JPL Power of 10 (hub
CODING.md), strict build (warnings are errors, all analyzers).
