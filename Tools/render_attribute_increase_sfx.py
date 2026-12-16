"""Recover cue 0x616 from the NTSC-U dungeon VAB, using the existing SPU approximation.
Decomp: src/dungeon/item/use_item_to_increase_attack.c, create_colored_effect_with_sound(..., 0x616).
"""
from pathlib import Path
import struct
import wave
from render_trap_sfx import render, BANKS, RATE

project = Path(__file__).resolve().parents[1]
filename, header, body = BANKS[6]
source = project.parent / "extracted_assets/files" / filename
left, right = render(0x616, source.read_bytes(), header, body)
channels = 1 if left == right else 2
samples = left if channels == 1 else [value for frame in zip(left, right) for value in frame]
assert samples and max(map(abs, samples)) > 0
output = project / "Assets/AzureDreams/Resources/Sfx/Retail/616.wav"
with wave.open(str(output), "wb") as wav:
    wav.setparams((channels, 2, RATE, 0, "NONE", "not compressed"))
    wav.writeframes(struct.pack(f"<{len(samples)}h", *samples))
print(f"616: {len(left)/RATE:.3f}s, {channels}ch, peak={max(map(abs, samples))}, source={filename}@{header:#x}/{body:#x}")
