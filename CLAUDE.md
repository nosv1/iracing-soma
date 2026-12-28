# iracing-soma

Soma (Strategy Operations and Monitoring Assistant): a spoken race engineer for iRacing. A clean
rewrite of the ACC version in [strategist](https://github.com/nosv1/strategist), which stays a
frozen archive to read, not to build on.

## Read first

**Before anything else this session, fetch and read Chris's profile:**
<https://raw.githubusercontent.com/nosv1/nosv1/main/PROFILE.md>

It says who he is and how to work with him: flight instructor by default, he writes the code that
is the skill. It applies here unless this file says otherwise. If the fetch fails, say so; don't
proceed as a generic assistant.

**Before reviewing or writing any code, fetch and read the coding standard:**
<https://raw.githubusercontent.com/nosv1/nosv1/main/CODING.md>

Then read [docs/notes.md](docs/notes.md) (session notes; update at sign-off, commit as Claude). At sign-off, entries a
week old or older move to [docs/notes-archive.md](docs/notes-archive.md), word for word (his, 12-28); search the archive
when needed, don't read it at session start.
The idea and the first milestone's spec live in the hub:
<https://raw.githubusercontent.com/nosv1/nosv1/main/ideas/iracing-race-engineer.md>

## This project

**Since 2026-12-08: Claude builds, he designs** (his call). He decides what Soma says, when, and the
math behind it; Claude writes the C# and the tests, and brings him the design calls. Everything that
isn't built yet starts at [docs/backlog.md](docs/backlog.md); how it works is in the [wiki](docs/wiki/README.md)
(start with [How the code works](docs/wiki/how-the-code-works.md); the strategy formulas he signs off
are in [Strategy math](docs/wiki/strategy-math.md)).

- **Backlog flow** (his, 12-23): an idea (his or Claude's) goes on its topic's page in `docs/backlog/`: one line in the short
  list, its full text below under the same title. `docs/backlog.md` is only what's next and the topics (12-25, his: "long lists
  are still too much"); no list over 12 lines: merge, park or split. He designs; Claude builds on a branch, the test from a
  recording first; every error found is fixed and swept for twins (the commit says what the sweep checked). **The merge that
  builds an entry moves it**: its text to `docs/backlog-done.md` with the date and commit, its line out of the list (an open
  remainder stays as a smaller entry). A human test to run goes under Next until he has. `BacklogTests` fails when a list and
  its texts drift apart, a list gets too long, or the front page misses a topic.
- **Stack:** C# / .NET 10. `src/Soma.Core` is pure logic (no audio, network or SDK), `src/Soma.App` is the
  thin shell (iRacing, voice, settings page), `tests/Soma.Tests` is xUnit. `archive/python` is the
  old version, reference only, its tests silenced.
- **Runs on Windows, not WSL.** iRacing's telemetry is Windows shared memory.
- **Recorded data drives development** (his rule, notes 12-08): record every live run, replay it, every
  bug he flags becomes a test from the recording first, golden transcripts diff every change in what's said.
- **Run:** see [docs/wiki/running.md](docs/wiki/running.md). After a batch of changes, publish the release
  build he races on (`dotnet publish src/Soma.App -c Release -o publish/working`, Soma closed). During his
  races, edit in a worktree: `dotnet watch` restarts Soma on any change.
- **Branches:** work on a `claude/...` branch; merging to `main` is his call.

## Coding standard

**Every agent started here** reads CODING.md in full first, does its sweep ("Where else does it live") after each fix, and says in its
report what the sweep found, fixed and left (his, 12-25). Claude reads it again after a compaction.

The hub's [CODING.md](https://github.com/nosv1/nosv1/blob/main/CODING.md) at its strictest settings
(NASA/JPL Power of 10). In the C# that means: warnings are errors with every analyzer on
(`Directory.Build.props`), every growing collection has a cap, inputs checked at the top of each method,
no recursion, small methods.

- **Check:** `dotnet build Soma.slnx -c Release` then `dotnet test Soma.slnx -c Release`. CI runs both on
  every push (`.github/workflows/check.yml`). **Two tiers** (his, 12-27: "speed up development without costing
  reliability"): while working and before a branch commit, the fast run, `--filter "Category!=Golden&Category!=Slow"`
  (about 10 s); the full run before every merge to main. `Golden` = a test that replays a full recording, `Slow` = one
  that's slow on purpose (repeats to catch a race); tag a new one so, or the fast run slows down again. Golden transcripts check against the full recordings only on
  this PC (they're gitignored); after an intended change in what's said, `SOMA_GOLDEN=update` and read the
  `git diff` of `tests/transcripts/` line by line.
- **Human-in-the-loop tests** ([docs/wiki/human-tests.md](docs/wiki/human-tests.md), his, 12-14): checks only a drive
  can do. When a change touches what a test lists, say which test to run before he relies on it; after his run,
  replay the recording against its table and add a line under the test's Runs.
