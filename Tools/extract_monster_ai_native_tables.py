"""Extract audited monster AI spell metadata and Barong groups from NTSC-U executable."""
from pathlib import Path
import hashlib, json, struct
ROOT = Path(__file__).resolve().parents[1]
def extract():
    b = (ROOT.parent / "SLUS_006.14").read_bytes()
    base = struct.unpack_from("<I", b, 0x18)[0]
    def offset(address): return address - base + 0x800
    spells = [list(b[offset(0x8006DE24)+i*20+16:offset(0x8006DE24)+i*20+20]) for i in range(52)]
    counts, excluded = [], []
    for kind in range(20):
        pos = offset(0x80073414)+kind*20
        count, ptr = b[pos+2], struct.unpack_from("<I", b, pos+12)[0]
        counts.append(count)
        excluded.append([i for i in range(1,count) if struct.unpack_from("<H",b,offset(ptr)+20*i)[0]&0x10] if kind not in (0,18) else [])
    return dict(sourceSHA256=hashlib.sha256(b).hexdigest(),spellAddress="0x8006DE24",spells=spells,categoryAddress="0x80073414",categoryCounts=counts,excludedSubtypes=excluded)
if __name__ == "__main__":
    out=ROOT/"Validation/MonsterAiParity/native-tables.json"
    out.write_text(json.dumps(extract(),indent=2),encoding="utf-8")
    print(out)
