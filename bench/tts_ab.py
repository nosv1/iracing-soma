"""A/B Piper against Kokoro on the same race calls: synthesis time, real-time factor, WAVs to listen to.

uv run --with kokoro-onnx bench/tts_ab.py             # time every engine, write WAVs to bench/runs/tts-<stamp>/
uv run --with kokoro-onnx bench/tts_ab.py --play      # also play each clip, engine by engine

Kokoro files (in voices/, gitignored), from github.com/thewh1teagle/kokoro-onnx releases, tag model-files-v1.0:
kokoro-v1.0.onnx, kokoro-v1.0.int8.onnx, voices-v1.0.bin. Run it once idle, once with iRacing running.
"""

import argparse
import time
import wave
from dataclasses import dataclass
from datetime import datetime
from pathlib import Path
from typing import Protocol

import numpy as np
import numpy.typing as npt
import sounddevice as sd
from kokoro_onnx import Kokoro
from piper import PiperVoice

VOICES_DIR = Path(__file__).parent.parent / "voices"
RUNS_DIR = Path(__file__).parent / "runs"
REPEATS = 3  # timed runs per call; the first (warm-up) run is not counted

CALLS = (
    "Caught Smith by eight tenths.",
    "Yellow flag, sector two.",
    "Box this lap, box this lap.",
    "Car behind is closing, gap one point two, he's half a second a lap quicker.",
    "Fuel is good to the end with two laps spare. Tyres look fine, keep pushing.",
)

Audio = npt.NDArray[np.float32]


class Engine(Protocol):
    name: str

    def synth(self, text: str) -> tuple[Audio, int]: ...


@dataclass
class PiperEngine:
    name: str
    voice: PiperVoice

    def synth(self, text: str) -> tuple[Audio, int]:
        chunks = list(self.voice.synthesize(text))
        if not chunks:
            raise RuntimeError(f"{self.name}: no audio for {text!r}")
        audio = np.concatenate([c.audio_float_array for c in chunks]).astype(np.float32)
        return audio, chunks[0].sample_rate


@dataclass
class KokoroEngine:
    name: str
    model: Kokoro
    voice: str
    lang: str

    def synth(self, text: str) -> tuple[Audio, int]:
        samples, rate = self.model.create(text, voice=self.voice, speed=1.0, lang=self.lang)
        if samples.size == 0:
            raise RuntimeError(f"{self.name}: no audio for {text!r}")
        return samples.astype(np.float32), int(rate)


def load_engines() -> list[Engine]:
    voices_bin = VOICES_DIR / "voices-v1.0.bin"
    for need in (voices_bin, VOICES_DIR / "kokoro-v1.0.onnx", VOICES_DIR / "kokoro-v1.0.int8.onnx"):
        if not need.exists():
            raise FileNotFoundError(f"missing {need}; see this file's docstring")
    fp32 = Kokoro(str(VOICES_DIR / "kokoro-v1.0.onnx"), str(voices_bin))
    int8 = Kokoro(str(VOICES_DIR / "kokoro-v1.0.int8.onnx"), str(voices_bin))
    return [
        PiperEngine("piper southern_female-low (now)", PiperVoice.load(str(VOICES_DIR / "en_GB-southern_english_female-low.onnx"))),
        PiperEngine("piper alan-medium", PiperVoice.load(str(VOICES_DIR / "en_GB-alan-medium.onnx"))),
        KokoroEngine("kokoro fp32 bf_emma", fp32, "bf_emma", "en-gb"),
        KokoroEngine("kokoro int8 bf_emma", int8, "bf_emma", "en-gb"),
        KokoroEngine("kokoro int8 bm_george", int8, "bm_george", "en-gb"),
        KokoroEngine("kokoro int8 af_heart", int8, "af_heart", "en-us"),
    ]


def write_wav(path: Path, audio: Audio, rate: int) -> None:
    if rate <= 0:
        raise ValueError(f"bad sample rate {rate}")
    pcm = (np.clip(audio, -1.0, 1.0) * 32767).astype(np.int16)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(pcm.tobytes())


def bench(engine: Engine, out_dir: Path, play: bool) -> None:
    engine.synth(CALLS[0])  # warm-up: first call pays for graph setup
    worst_ms, total_synth, total_audio = 0.0, 0.0, 0.0
    for i, text in enumerate(CALLS):
        best = float("inf")
        audio, rate = engine.synth(text)
        for _ in range(REPEATS):
            t0 = time.perf_counter()
            audio, rate = engine.synth(text)
            best = min(best, time.perf_counter() - t0)
        seconds = audio.size / rate
        worst_ms = max(worst_ms, best * 1000)
        total_synth += best
        total_audio += seconds
        print(f"    call {i + 1}: {best * 1000:6.0f} ms for {seconds:4.1f} s of speech")
        write_wav(out_dir / f"{engine.name.replace(' ', '_')}_call{i + 1}.wav", audio, rate)
        if play:
            sd.play(audio, rate)
            sd.wait()
    print(f"  {engine.name}: worst {worst_ms:.0f} ms, real-time factor {total_synth / total_audio:.3f} (lower is faster)")


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--play", action="store_true")
    args = ap.parse_args()
    out_dir = RUNS_DIR / f"tts-{datetime.now().astimezone():%Y%m%d-%H%M%S}"
    out_dir.mkdir(parents=True)
    for engine in load_engines():
        print(engine.name)
        bench(engine, out_dir, args.play)
    print(f"\nWAVs: {out_dir}")


if __name__ == "__main__":
    main()
