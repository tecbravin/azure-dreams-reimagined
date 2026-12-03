"""Recover the two native Takopoo schedules from the CD-loaded minigame overlay."""
from pathlib import Path
import struct,json,hashlib,uuid
from psx_disc import DiscImage
p=Path(__file__).resolve().parents[1];root=p.parent
town=(root/'TOWN/TOWN.BIN').read_bytes()
packed,lba=struct.unpack_from('<II',town,0x800D4740-0x8007D760)
assert packed&0x7fffff==0x20000
overlay=DiscImage(root/'Azure Dreams.bin').read_data(lba,packed>>23)
records=[]
for index in range(20):
    offset=0x6f80+index*40
    shots=[]
    for target in range(3):
        speed,acceleration,delay,pad=struct.unpack_from('<iiHH',overlay,offset+4+target*12)
        assert speed<0 and 0<delay<200 and pad==0
        shots.append(dict(velocity=speed,acceleration=acceleration,delay=delay))
    records.append(dict(delay=struct.unpack_from('<H',overlay,offset)[0],shots=shots))
out=p/'Assets/AzureDreams/Resources/Town/Arcade/TakopooTiming.json'
out.write_text(json.dumps(dict(source='TOWN descriptor 0x800D4740, overlay table 0x80026F80',
    lba=lba,overlaySha256=hashlib.sha256(overlay).hexdigest(),ticksPerSecond=60,rounds=records),indent=2)+'\n')
meta=Path(str(out)+'.meta')
if not meta.exists():meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid5(uuid.NAMESPACE_URL,'azure/TakopooTiming').hex+'\nTextScriptImporter:\n  externalObjects: {}\n')
print('Extracted 2 schedules, 20 round records and 60 projectile records:',out)
