# iracing-soma

Soma (Strategy Operations and Monitoring Assistant): a spoken spotter and race engineer for iRacing.

> **Soma holds the race picture so the driver doesn't have to.** In the car it speaks when you must act, or when
> hearing it lets you stop checking. Out of the car it shows its work, so you can trust the numbers it acts on.

More on that in [Mission](docs/wiki/mission.md). A rewrite of the ACC version in
[strategist](https://github.com/nosv1/strategist), which is kept as a read-only archive.

## What it does

- **Spotter:** car left, car right, clear, and "car alongside" at the start.
- **Engineer:** flags and yellows, gridding, incidents and your incident rate, passes and gaps, laps left, fuel
  (short, the fuel window, box for fuel), pit service, tyres in the wet, lapping traffic, qualifying. Each call is
  said at its own spot on track and says what to do about the problem.
- **Settings page** (<http://localhost:5317>, the Soma window): every setting and call on one panel, the race
  briefing and fuel plan, a debrief of each session, what Soma said, and the track sections and spots.
- **Race database:** every recorded session goes into `history/races.db` (laps and stops for every car, conditions
  and results). The briefing's burn, stop and pace numbers come from it.

Every call, with its wording and the numbers behind it: [Engineer calls](docs/wiki/engineer-calls.md),
[Spotter](docs/wiki/spotter.md), [Strategy math](docs/wiki/strategy-math.md).

## Running it

Windows only (iRacing telemetry is Windows shared memory). Needs the .NET 10 SDK and the Kokoro voice model
[`kokoro-v1.0.int8.onnx`](https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.0/kokoro-v1.0.int8.onnx)
(from [kokoro-onnx](https://github.com/thewh1teagle/kokoro-onnx/releases/tag/model-files-v1.0)) saved in `voices/`,
which is gitignored. Whisper's model for spoken requests (`ggml-small.en-q8_0.bin`, 264 MB) Soma downloads into `voices/` itself
on its first start ([Running Soma](docs/wiki/running.md)).

| What | Command, from the repo root |
| --- | --- |
| Live (records to `recordings/`) | `dotnet run --project src/Soma.App` |
| Replay a recording | `dotnet run --project src/Soma.App -- --replay recordings/<folder>` |
| Add new recordings to races.db | `dotnet run --project src/Soma.App -- --build-db` |
| Release build (close Soma first) | `dotnet publish src/Soma.App -c Release -o publish/working` |

Release vs dev builds, Stream Deck keys, logs and the settings file: [Running Soma](docs/wiki/running.md).

## Code and checks

C# / .NET 10. `src/Soma.Core` is pure logic (no audio, network or SDK), `src/Soma.App` handles iRacing, voice and
the settings page, and the xUnit tests are in `tests/Soma.Tests`. The old Python version is in
`archive/python`, kept for reference.

```bat
dotnet build Soma.slnx -c Release
dotnet test Soma.slnx -c Release
```

Warnings are errors, with every analyzer on, under the NASA/JPL *Power of 10* standard
([CODING.md](https://github.com/nosv1/nosv1/blob/main/CODING.md)). CI runs both commands on every push.

Development runs on recorded data. Every live session is recorded, and each bug becomes a test cut from its
recording before it's fixed. Golden transcripts replay every recording, so any change in what Soma says shows up
as a diff. See [Recordings and tests](docs/wiki/recordings-and-tests.md).

## Docs

- [Wiki](docs/wiki/README.md): how it works and why. Start with
  [How the code works](docs/wiki/how-the-code-works.md).
- [Backlog](docs/backlog.md): everything not built yet.
- [Notes](docs/notes.md): session history.
