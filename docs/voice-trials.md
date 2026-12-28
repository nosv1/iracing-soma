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
