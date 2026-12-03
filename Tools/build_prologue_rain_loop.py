"""Build the prologue rain bed that loops from the middle to the end.

Source: Resources/Sfx/Retail/Prologue704.wav (retail sound 0x704). It fades in during the first second and
drops in the last 0.15 s, so looping the whole clip leaves an audible hole. The output keeps the fade-in as a
one-shot intro and loops only LOOP_START..LOOP_END; the loop tail is cross-faded (equal power) into the samples
just before LOOP_START, so the wrap is continuous.

Output (raw PCM, so no codec padding at the loop point): int32 sample rate, int32 loop start (samples),
int16 mono samples [0, LOOP_END).
"""
import struct
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Assets/AzureDreams/Resources/Sfx/Retail/Prologue704.wav"
OUTPUT = ROOT / "Assets/AzureDreams/Resources/Sfx/Retail/Prologue704RainLoop.bytes"
LOOP_START, LOOP_END, CROSSFADE = 1.25, 2.85, 0.25  # seconds


def main():
    with wave.open(str(SOURCE)) as source:
        assert source.getnchannels() == 1 and source.getsampwidth() == 2
        rate = source.getframerate()
        samples = np.frombuffer(source.readframes(source.getnframes()), dtype="<i2").astype(np.float64)
    start, end, fade = (int(round(t * rate)) for t in (LOOP_START, LOOP_END, CROSSFADE))
    assert fade <= start < end <= len(samples)
    out = samples[:end].copy()
    angle = (np.arange(1, fade + 1) / fade) * (np.pi / 2)
    out[end - fade:end] = samples[end - fade:end] * np.cos(angle) + samples[start - fade:start] * np.sin(angle)
    pcm = np.clip(np.rint(out), -32768, 32767).astype("<i2")
    OUTPUT.write_bytes(struct.pack("<ii", rate, start) + pcm.tobytes())
    print(f"{OUTPUT.name}: intro {start / rate:.2f}s, loop {(end - start) / rate:.2f}s")


if __name__ == "__main__":
    main()
