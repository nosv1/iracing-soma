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
- **Finding a recording** (12-28, his: "not as straightforward as it should be"): once archived, `recordings/` is empty. The
  archive is `%OneDrive%\Soma shares\` (`RecordingFiles.DefaultArchive`); grep its `manifest.json` for the start stamp
  (`20261227-110447`) and the `path` beside it is the folder under there (`road/<car>/<stamp>`): `frames.txt.gz`,
  `yaml_history.tar.gz` (its `index.json` sorts after the `.yaml` names), `soma.log`.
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
- **Earlier races for replays** `tests/priors.json` (12-25): his burn, typical lap, stop cost and pit road as races.db had them before each recording,
  so the calls that start from them are in the transcripts. `SOMA_GOLDEN=update` adds a recording that isn't in it; take one out to have it
  worked out again. A plain `--replay` asks races.db as it is now.
- **Turns for replays** `tests/turns.json` (12-24): the pit exit call needs a track's turns, and the maps are on this PC only.
  `CornersTests.HisTracksPrinted` writes it from the maps with `SOMA_GOLDEN=update`; do that after a new track's map.
- **Scores** `tests/scores/pit-window.txt` (12-24): the pit window's predictions against his finished races in races.db.
  - **How:** at the line before each green stop of 10 to 60 s by a car of his class, `PitWindow` predicts from only what was
    known then (earlier sessions at the track, this race so far), and `PitWindowScore` looks up who was really at pit exit.
  - **Given, not predicted:** how long the stop took and the race's number of laps.
  - **"There"** is within 2 s of the window (2 s ahead to 10 s behind); how far off the gap was is its own line. The simple
    guess (today's gaps less the stop) is what the math has to beat.
  - Same rules as the goldens: only the races in the file, none on CI, `SOMA_GOLDEN=update` to accept or to add new races.
    Cars are listed by iRacing's car index, never a name: the repo is public.
- **Test first**: a reported problem becomes a fixture and a failing test, then the fix. For a
  change in what's said, the golden is edited to the wanted transcript first.
- **CI** (GitHub, Windows runner): strict build + all tests on every push. The Python check was
  retired with the C# switch (12-08), and its tests are silenced in `archive/python` (12-25).
