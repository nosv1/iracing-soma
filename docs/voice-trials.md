# Hearing him: Whisper on his question clips

His bar (12-27): "If DRE is the standard, we need to be extremely better than it"; what he minds most is having to
repeat himself. Every run of his clips through a recognizer is scored here against what he actually said, so a change
to the model, the priming or the matching shows up as a number, not a feeling.

**How the clips are made:** the wheel's question key (the chat's Hold to talk until 12-28), 16 kHz mono, from 0.5 s before the key
to 0.3 s after; saved in the recording's `questions` folder (see [Running](wiki/running.md) and the human test Question
clips). **How a run is made:** faster-whisper 1.2.1 on the CPU (int8, 8 threads, beam 5, English), each model plain and
**primed** (Whisper's initial prompt: the update words and the session's driver names). Throwaway script, scratchpad.

## Run 1, 12-27: ARCA at Michigan (`20261227-194636`), 7 clips

In VR, Windows' default mic (the Quest's in VR, it seems): loudest -23 to -28 dB, against -50 dB from the desk mic at
18:48. Asked mid-race; his words confirmed by him. Times on 8 threads with the iRacing replay running.

| # | He said | tiny | base | small | **small, primed** | medium | medium, primed |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | Strategy update | ✗ | ✗ | ✓ | **✓** | ✓ | ✓ |
| 2 | Gap behind | ✗ "Get behind" | ✗ | ✗ "Yeah, behind" | **✓** | ✓ | ✓ |
| 3 | Race update | ✗ "Race up there" | ✗ | ✗ | **✓** | ✓ | ✓ |
| 4 | Fuel status | ✗ "Dual status" | ✗ | ✗ | **✗ "Dual status"** | ✗ | ✗ |
| 5 | Pace difference behind | ✗ "Paste" | ✗ | ✗ "Paste" | **✓** | ✗ | ✗ "Paste" |
| 6 | Car behind | ✗ "Carbine" | ✗ | ✗ | **✓** | ✗ | ✗ "Carbine" |
| 7 | Laps left | ✗ "Bob's left" | ✓ | ✗ "Labs" | **✓** | ✓ | ✓ |
| | **Right** | 0 (4 primed) | 1 (3 primed) | 1 | **6** | 4 | 4 |
| | **Time a clip** | 0.15 s | 0.3 s | 0.8 s | **0.95 s** | 2.3 s | 2.5 s |

- **Priming is most of it:** small went from 1 to 6 of 7. Bigger isn't better: medium, primed, was slower and scored 4.
- **"Fuel" is heard "dual"** by every model, primed or not (the prime said "fuel update", not "fuel status"). Two fixes to
  try: his own phrase in the prime, and "dual" read as fuel when matching (a mishearing learned from his clips).
- **His words, not Claude's four:** strategy update, gap behind, race update, fuel status, pace difference behind, car
  behind, laps left. The chat knows gap ahead, race, fuel and strategy; gap behind, car behind, pace difference and laps
  left are new.
- **Small sample:** 7 clips, one mic, one race. Each race of clips is a run here.

## Run 2, 12-30: Whisper in Soma (whisper.cpp), the Michigan seven again

Soma's own path: Whisper.net 1.9.6 (whisper.cpp, CPU), greedy, English, primed by `WhisperPrompt` with the trial's words as
his requests (the starting ones, "fuel status" on fuel update, car behind, pace difference behind, laps left), the note word,
his mishearings' words and Michigan's cars; then `Hearing.Read` (mishearings put right, then the phrase). The test:
`HeardClipsTests` (Slow, this PC only). iRacing closed, but other agents' builds and tests sharing the CPU: the times swing by
a second or two from run to run, so read them side by side, not alone.

**Heard: 7 of 7, matched 7 of 7** on every model and thread count tried. "Fuel status" came through as fuel itself (the prompt
had his phrase this time); "laps left" was written "Lap's left." (an apostrophe now joins its word). Cutting the encoder to
the clip's length (whisper.cpp's audio context) made them loop ("Car behind. Car behind. ...", "get behind" four times) and
take longer: not used.

| Model, threads, kept on | A clip, run A | run B |
| --- | --- | --- |
| **q8_0 (Soma's), 2 threads, last 4 logical processors, flash attention** | 3.3 s | **3.1 s** |
| q8_0, 2 threads, last 2 (one core), flash attention | | 4.6 s |
| f16, 2 threads, last 2 (one core) | 7.3 s | |
| f16, 2 threads, last 4 (two cores) | 4.4 s | 4.4 s |
| f16, the same, flash attention | 3.5 s (side by side: 3.7) | 3.4 s |
| q8_0, 4 threads, last 8, flash attention | | 1.7 s |
| q8_0, 8 threads, anywhere, flash attention | | 1.5 s |
| f16, 8 threads, anywhere | 2.1 s | |

- **Two threads on the last two logical processors are one core** on his 9800X3D (8 cores, 16 threads): Whisper's maths
  doesn't share a core well. So Whisper's threads get a core each (the last 4 for 2 threads), Kokoro's stay as they were.
- **q8_0** (small.en at 8 bits, 264 MB against 488): on Motegi's 35 clips the same words as the full model on 33, a closer one
  on one, a letter apart on the last; a seventh faster. **Flash attention:** a quarter faster, the same words. Both are Soma's.
- **Motegi through Soma (q8_0):** race update, strategy update and car ahead twice matched; "Time left." heard right this run
  ("Timelift." in another, now a known mishearing); "Where's Soto?" heard "Weyer's Soto."; "car ahead lap time" still
  "Coro Headbaptone"; one clip empty. Two long notes said without a note word matched car ahead (they had the words in
  them): live, his note word keeps a note from being answered. 3.1 s a clip on average.
- **Model load:** under 0.2 s. Soma hears a second of silence once at start, so Whisper's workers exist (and are on the last
  cores) before his first question.
- **Slower than faster-whisper** (run 1: 0.95 s on 8 threads, beam 5): whisper.cpp here is 1.5 s on 8.
- **Live will be slower:** iRacing takes the first cores and the GPU's driver threads; the human test Asking aloud measures it.
