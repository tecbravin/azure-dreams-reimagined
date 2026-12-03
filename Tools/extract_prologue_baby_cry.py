"""Decode the birth dialogue's retail 0x700 cue from the opening VAB bank."""
import hashlib
import json
from pathlib import Path
import struct
import wave

from psx_disc import DiscImage
from extract_retail_sfx import RATE, render

project = Path(__file__).resolve().parents[1]
town, record = DiscImage(project.parent / 'Azure Dreams.bin').read_file('TOWN/TOWN.BIN')
digest = hashlib.sha256(town).hexdigest()
assert digest == '907725012d8d9e1deab18c28b62f4d304057e86a6415df605b9ffb87cfb2fe18'
# Original dialogue starts with script_sound_command (1E), little-endian 0700,
# immediately before the two printed baby cries.
assert town[0x42782E:0x427831] == bytes((0x1E, 0, 7))
header, body, cue = 0x3D6000, 0x3D7000, 0x700
pcm = render(cue, town, header, body)
assert pcm and max(map(abs, pcm)) > 100
target = project / 'Assets/AzureDreams/Resources/Sfx/Prologue/BabyCry.wav'
target.parent.mkdir(parents=True, exist_ok=True)
with wave.open(str(target), 'wb') as output:
    output.setparams((1, 2, RATE, 0, 'NONE', 'not compressed'))
    output.writeframes(struct.pack(f'<{len(pcm)}h', *pcm))
provenance = dict(source='TOWN/TOWN.BIN', source_sha256=digest, iso_record=record,
                  bank_record=13, header=hex(header), body=hex(body), cue=hex(cue),
                  dialogue_command_offset='0x42782E', sample_rate=RATE, frames=len(pcm),
                  seconds=len(pcm) / RATE,
                  identification='Birth dialogue explicitly calls 0x700; opening bank 13 tone 0/sample 1 contains the paired vocal cries. Other candidate scene banks were inspected before selection.',
                  renderer='extract_retail_sfx.render: native ADPCM, selected note/pitch and VAB volumes; short release, without full SPU ADSR emulation')
report = project.parent / 'extracted_assets/reimagined_pipeline/PrologueChildren/BabyCry-source.json'
report.parent.mkdir(parents=True, exist_ok=True)
report.write_text(json.dumps(provenance, indent=2) + '\n', encoding='utf-8')
print(f'BabyCry: {len(pcm) / RATE:.3f}s mono PCM, native cue {cue:03X}, bank 13')
