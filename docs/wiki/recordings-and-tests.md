# Recordings and tests

## Recorder

Every live run records to `recordings/<start>/` (gitignored): `frames.txt` (every telemetry var,
10 Hz, JSON lines) and `yaml_history/` (session YAML on change, `index.json` by tick).
- **One folder per event** (12-08): a new folder when the session tick restarts. Race 2 put two
  events in one folder; their YAML shared one tick index and replays flipped between tracks (25
  "session changed"). `tests/recordings/split_events.py` splits such a recording.
- **manifest.json** at the archive's root (12-16, his): every archived recording, newest first, with its path, start, sizes,
  track, car and each session's result. Written from the folders and races.db after each archive run (`ArchiveManifest.cs`),
  or by hand with `--build-db`. A field that changes meaning or goes away raises `version`.
- **Ends when iRacing disconnects** (12-16, his), not when Soma closes: marked finished, read into races.db, compressed into
  the OneDrive archive, manifest rewritten. Coming back to the same race starts a second folder. Closing Soma with iRacing
  still running, or before the compressing is done, leaves the raw copy for the next start.
- No folder until iRacing sends data (no empty folders); blip frames (session id 0) skipped.

## Tests (`dotnet test Soma.slnx -c Release`; Release so the dev build isn't touched)

- **Fixtures** in `tests/recordings/`, cut from real recordings with `trim_recording.py`
  (`--session --start --end`, `--min-tick/--max-tick` for multi-event recordings). Each named
  for the moment it pins: `position_lag`, `pace_in`, `start_alongside`, ...
- **Golden transcripts** `tests/transcripts/<recording>.txt`: what Soma says over each full
  recording (session, time, who, words, frame errors). A test replays them all and fails with the
  differing lines. Recordings not on the machine are listed, not failed (CI). To accept a change
  on purpose: `SOMA_GOLDEN=update`, review `git diff`, commit.
- **Test first**: a reported problem becomes a fixture and a failing test, then the fix. For a
  change in what's said, the golden is edited to the wanted transcript first.
- **CI** (GitHub, Windows runner): strict build + all tests on every push. The Python check was
  retired with the C# switch (12-08).
