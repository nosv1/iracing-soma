# Running Soma

- **Release** (Stream Deck **Soma**, `publish/working/Soma.exe`): no console; the Soma window is
  the app. Closing the window (the X) stops Soma cleanly. Rebuilt with
  `dotnet publish src/Soma.App -c Release -o publish/working` (can't while it's running).
- **Dev** (Stream Deck **Soma dev**, `~/scripts/Soma-Dev.cmd`): `dotnet watch` in a terminal; any
  saved code or page change rebuilds and restarts Soma in seconds, and the page reloads itself.
  Closing the window ends the watch and the terminal too.
- **One Soma at a time.** A second start finds the settings port taken and opens the running
  Soma's window instead.
- **Settings page**: http://localhost:5317 (the window). Tabs: Panel, Race briefing, Debrief, Setups,
  What Soma said, Ask, Track. The panel (12-14, his) has every setting and call on one wide screen, by topic: grey
  values are defaults, blue ones his, amber needs him (an unconfirmed strategy). Tap a value for a
  slider pop-up with what it does and its default; tap where a call is said to add or take away
  places (only the places that call has). Changes apply live and save to `settings.json` (repo root,
  gitignored). Install it from Edge as an app for its own icon.
- **Logs**: `logs/<start>.log`, and a copy in each recording as `soma.log`.
- **A race again, from a moment** (12-27, his: to try asking at a point of a race):
  `dotnet run --project src/Soma.App -- --replay <recording folder> --from 2:2655` (session 2 at
  2655 s; `--from 2655` takes the first session that gets there). The race up to there runs through in seconds,
  silent, its calls in What Soma said; then it plays in real time, aloud, with the Ask tab's answers and the question
  key working, and its window opens. One Soma at a time: close Soma first. Stop it with Ctrl+C or by closing its
  window. Not `-c Release`: that build has no console (the Stream Deck one), so Ctrl+C never reaches it (12-27).
  Clips from a replay go to `questions/` at the repo root.
- **Whisper's model** (12-30): `voices/ggml-small.en-q8_0.bin` (264 MB, gitignored, beside Kokoro's). Soma downloads it itself on
  its first start without it, on the hearing thread (a few minutes; the log says so, the panel shows the percent under the
  question key), checks its size and SHA-256, and loads it once. Until it's there, or if the download fails, voice requests
  are off: clips are still saved, What Soma said says why, and the next start tries again. To skip the download, copy it in
  from another checkout (`iracing-soma-whisper/voices/`).

## Decisions

- **C#, not Python** (12-08): he reads C#; a SimHub plugin and IRSDKSharper exist in .NET.
- **The window is the app, the X closes it, no prompt** (12-08): "there should never be a case
  where I close Soma while it's relevant". The page tells Soma on close; Soma waits 5 s for a
  page to come back (a reload) before stopping, and
  doesn't stop while another Soma page is open (12-25: a copy closing ended it under a minimised window). Backstop: 10 min with no page and no iRacing
  stops it, never mid-session.
- **Settings are never lost to an older build** (12-08, after the 9:21 build wiped his track
  spots): unknown rows in a newer file are skipped, the rest kept; an unreadable file is copied
  to `settings.json.bad` before anything saves over it.
- **Every POST is JSON-only** (12-08): a web page elsewhere can't change settings or stop Soma.
- **Sound chain** (12-08): clip → raised to 0.9 peak (Kokoro peaks ~0.5) → radio effect (300–3000
  Hz band, drive) → squelch (own dial) → volume (0–200%) → soft limiter. Applied at playback, so
  the cached clips stay clean and a dial change applies to the next call.
- **Spotter cuts the engineer off; a cut line is said once more** (12-08).
- **Startup line** "Soma ready." at 1.2x Kokoro speed, picked by ear from five takes (12-08).

**Which build is running** (12-09): the settings page's Build chip and the log's first lines show when
the running Soma was built. The release build is a snapshot: it only changes when it's published
(`dotnet publish src/Soma.App -c Release -o publish/working`, with Soma closed). On 12-09 a race ran on
the previous night's build and most of what looked like bugs was that.
