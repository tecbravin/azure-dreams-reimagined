"""Rebuild Young Nico/Koh (or --guy) field sprites from authenticated scene tables.

No community-sheet coordinates, recoloring or generated artwork are used.
Requires Pillow and the adjacent town package/sprite decoders.
"""
import argparse
import json
from pathlib import Path
import shutil

from PIL import Image, ImageDraw
from psx_disc import DiscImage
from extract_town_character_packages import (
    EXPECTED_SLUS_SHA, EXPECTED_TOWN_SHA, parse_package, sha256, table_entries,
)
from extract_retail_town_residents import Town, render
from repair_resident_grounding import repair_bank

PROJECT = Path(__file__).resolve().parents[1]
JOBS = {'YoungNico': (11, 0x4EECC, 0x800D6DF8, 0x800D6E00),
        'YoungKoh': (1, 0x4F134, 0x800D6E90, 0x800D6E98)}
CELL, OX, OY = 96, 48, 64


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--disc', type=Path, default=PROJECT.parent / 'Azure Dreams.bin')
    parser.add_argument('--output', type=Path, default=PROJECT.parent / 'extracted_assets/reimagined_pipeline/PrologueChildren')
    parser.add_argument('--install', action='store_true')
    parser.add_argument('--guy', action='store_true', help='Extract Guy instead of the children')
    args = parser.parse_args()
    disc = DiscImage(args.disc)
    town_bytes, _ = disc.read_file('TOWN/TOWN.BIN')
    exe, _ = disc.read_file('SLUS_006.14')
    if sha256(town_bytes) != EXPECTED_TOWN_SHA or sha256(exe) != EXPECTED_SLUS_SHA:
        raise ValueError('Disc does not match authenticated NTSC-U source')
    args.output.mkdir(parents=True, exist_ok=True)
    descriptors = {e['resource_id']: e for e in table_entries(exe, town_bytes)}
    vram, written = bytearray(1048576), bytearray(524288)
    sources = []
    for selector in (6, 3):
        descriptor = descriptors[selector]
        folder = args.output / f'package_{selector:02d}'
        folder.mkdir(exist_ok=True)
        raw = disc.read_data(descriptor['lba'], descriptor['sectors'])
        parse_package(raw, folder)
        data = (folder / 'vram_words_le.bin').read_bytes()
        mask = (folder / 'vram_written_mask.bin').read_bytes()
        for i, value in enumerate(mask):
            if value:
                vram[i * 2:i * 2 + 2] = data[i * 2:i * 2 + 2]
                written[i] = 1
        sources.append(dict(**descriptor, sha256=sha256(raw)))
    town = Town(town_bytes)
    registrations = town.registrations()
    contact = Image.new('RGB', (8 * 128, 2 * 150), (40, 46, 54))
    draw = ImageDraw.Draw(contact)
    jobs = {'gy': (3, 0x49940, 0x800D5D18, 0x800D5D20)} if args.guy else JOBS
    for row, (name, (slot, offset, stand_walk, actions)) in enumerate(jobs.items()):
        registration = next(r for r in registrations if r['file_offset'] == offset)
        assert registration['slot'] == slot and registration['s16'] == stand_walk and registration['s20'] == actions
        clips = town.clips(stand_walk, actions, preserve_eight=True)
        assert len(clips) == 12 and all(len(dirs) in (1, 4, 8) for dirs in clips)
        clips = [dirs * 4 if len(dirs) == 1 else dirs for dirs in clips]
        pointers = sorted({ptr for dirs in clips for seq in dirs for _, ptr in town.sequence(seq)['entries']})
        frame_ids = {ptr: i for i, ptr in enumerate(pointers)}
        atlas = Image.new('RGBA', (8 * CELL, ((len(pointers) + 7) // 8) * CELL))
        frames = {}
        for ptr, index in frame_ids.items():
            frame = render(town.chain(ptr), vram, written, CELL, OX, OY)
            if frame.getbbox() is None:
                raise ValueError(f'Empty native frame: {ptr:#x}')
            frames[ptr] = frame
            atlas.alpha_composite(frame, (index % 8 * CELL, index // 8 * CELL))
        runtime = []
        for index, dirs in enumerate(clips):
            key = ('idle', 'walk')[index] if index < 2 else f'action_{index - 2:02d}'
            directions = []
            for seq in dirs:
                sequence = town.sequence(seq)
                directions.append(dict(frames=[frame_ids[p] for _, p in sequence['entries']],
                                       ticks=[t for t, _ in sequence['entries']], loop=sequence['loop']))
            runtime.append(dict(key=key, directions=directions))
        atlas.save(args.output / (name + '.png'))
        provenance = dict(town_sha256=EXPECTED_TOWN_SHA, executable_sha256=EXPECTED_SLUS_SHA,
                          slot=slot, registration_call_file_offset=hex(offset),
                          state_tables=[hex(stand_walk), hex(actions)], packages=sources,
                          frames=[dict(index=i, address=hex(p), parts=town.chain(p)) for p, i in frame_ids.items()],
                          note='Original native commands and repeated direction pointers; no invented poses.')
        bank = dict(cellSize=CELL, columns=8, frameCount=len(pointers), pivotX=OX / CELL,
                    pivotY=(CELL - OY) / CELL, ticksPerSecond=60, clips=runtime, source=provenance)
        json_path = args.output / (name + '.json')
        json_path.write_text(json.dumps(bank, indent=1) + '\n', encoding='utf-8')
        repair_bank(json_path)
        # Native walk uses eight timed entries; display its complete cycle.
        for i, (_, ptr) in enumerate(town.sequence(clips[1][0])['entries']):
            frame = frames[ptr].resize((128, 128), Image.Resampling.NEAREST)
            contact.paste(frame, (i * 128, row * 150), frame)
        draw.text((5, row * 150 + 130), name, fill='white')
        if args.install:
            target = PROJECT / ('Assets/AzureDreams/Resources/Town/Residents/Retail' if args.guy else
                                'Assets/AzureDreams/Resources/Town/Residents/Prologue')
            target.mkdir(parents=True, exist_ok=True)
            for suffix in ('.png', '.json'):
                shutil.copyfile(args.output / (name + suffix), target / (name + suffix))
        print(f'{name}: {len(pointers)} native frames, {len(clips)} clips, original ticks/CLUT/UV/offsets verified')
    contact.save(args.output / ('guy-walk-cycle.png' if args.guy else 'walk-cycles.png'))


if __name__ == '__main__':
    main()
