"""Complete Classic poses of Arachne and Golem, including the parts stored compressed on the disc.

The community dump behind StreamingAssets/Monsters/Community drew those parts from whatever texture was in VRAM, so Golem's
upper body showed scrambled texels and Arachne slept standing. Uses the decoder of extract_killer_shared_effect.py.
  python Tools/extract_arachne_golem_poses.py            # contact sheets in Validation/ArachneGolem
  python Tools/extract_arachne_golem_poses.py --install  # monster_0c_{sleep,defeated,hit} and monster_2c_{attack,magic,hit,sleep,rest}
"""
import hashlib, json, sys
from PIL import Image, ImageDraw
import extract_killer_shared_effect as K

OUT = K.PROJECT / 'Validation/ArachneGolem'
COMMUNITY = K.PROJECT / 'Assets/StreamingAssets/Monsters/Community'
CELL = 96
# Animation groups (five views each: front, front side, side, back side, back), from the direction tables of each module:
# Arachne DUNGEON.BIN 0xB6824C: hit 20, falls on its back 25, lies asleep 30, kicks on its back while it fades 35.
# Golem 0x10A8710: powers down 10, rests 15 (sleep, or a familiar waiting for Koh), hit 40.
SHEETS = {12: {'sleep': (30,), 'defeated': (25, 35, 30), 'hit': (20,)},
          44: {'attack': (10,), 'magic': (10,), 'hit': (40,), 'sleep': (15,), 'rest': (10, 15)}}


def bank(species): return (0x56D6 - 12310 + (species - 1) * 43) * 2048


class Species:
    def __init__(self, dungeon, species):
        K.BANK = self.bank = bank(species); K.CELL, self.origin = 160, (80, 110); self.dungeon = dungeon
        self.header, self.chains, self.indices, self.palette, self.animations = K.read_monster_bank(dungeon)
        for chain in self.chains.values(): chain[:] = [part for part in chain if part['width'] and part['height']]  # 0x20: empty markers

    def pose(self, pointer, colour=False):
        K.BANK = self.bank
        rgba, indexed, _ = K.render_frame(self.chains[pointer], pointer, self.header[3], self.dungeon, self.indices, self.palette, self.origin)
        return Image.frombytes('RGBA', (K.CELL, K.CELL), bytes(rgba if colour else indexed))

    def group(self, first, view): return [(e['pointer'], e['ticks']) for e in self.animations[first + view] if e['kind'] == 2]


def main():
    dungeon = (K.ROOT / 'DUNGEON/DUNGEON.BIN').read_bytes()
    assert hashlib.sha256(dungeon).hexdigest() == K.EXPECTED_DUNGEON_SHA256
    OUT.mkdir(parents=True, exist_ok=True); install = '--install' in sys.argv
    path = COMMUNITY / 'manifest.json'; manifest = json.loads(path.read_text(encoding='utf-8-sig'))
    for number, sheets in SHEETS.items():
        s = Species(dungeon, number); idle = Image.open(COMMUNITY / f'monster_{number:02x}_walk.png').convert('RGBA')
        entry = next(m for m in manifest['monsters'] if m['species'] == number)
        # Same placement as the walking sheet: centred on the actor, each view standing on the bottom edge of its cell.
        ours = s.pose(s.group(5, 0)[0][0]).getbbox(); theirs = idle.crop((0, 0, CELL, CELL)).getbbox()
        dx = round((theirs[0] + theirs[2] - ours[0] - ours[2]) / 2)
        down = [CELL - max(s.pose(p).getbbox()[3] for g in {5} | {g for groups in sheets.values() for g in groups} for p, _ in s.group(g, v)) for v in range(5)]
        rows = [(n, [[p for g in groups for p in s.group(g, v)] for v in range(5)]) for n, groups in sheets.items()]
        wide = max(len(r) for _, views in rows for r in views)
        contact = Image.new('RGB', (wide * CELL + 60, len(rows) * 5 * CELL), (60, 64, 76)); pen = ImageDraw.Draw(contact)
        for k, (name, views) in enumerate(rows):
            columns = max(map(len, views)); sheet = Image.new('RGBA', (columns * CELL, 5 * CELL))
            for v, cels in enumerate(views):
                pen.text((1, (k * 5 + v) * CELL + 40), f'{name} {v}', fill='yellow')
                dy = down[v]
                for c, (pointer, ticks) in enumerate(cels):
                    box = (-dx, -dy, CELL - dx, CELL - dy); whole = s.pose(pointer); cut = whole.crop(box)
                    a, b = whole.getbbox(), cut.getbbox()
                    if (a[2] - a[0], a[3] - a[1]) != (b[2] - b[0], b[3] - b[1]): print('cropped', number, name, v, c, a, b)
                    sheet.paste(cut, (c * CELL, v * CELL)); shown = s.pose(pointer, True).crop(box)
                    contact.paste(shown, (60 + c * CELL, (k * 5 + v) * CELL), shown); pen.text((62 + c * CELL, (k * 5 + v) * CELL), str(ticks), fill='white')
            if install:
                file = f'monster_{number:02x}_{name}.png'; sheet.save(COMMUNITY / file, optimize=True)
                action = next((a for a in entry['actions'] if a['name'] == name), None)
                if action is None: action = {'name': name}; entry['actions'].append(action)
                action.clear(); action.update(name=name, file=file, columns=columns, frame_counts=[len(x) for x in views], native_groups=list(sheets[name]))
        contact.save(OUT / f'classic_{number:02x}.png'); print(number, 'offset', dx, down, contact.size)
    if install: path.write_text(json.dumps(manifest, indent=2), encoding='utf-8')


if __name__ == '__main__': main()
