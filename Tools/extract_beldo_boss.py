"""Extract the floor 40 Beldo fight art from the retail disc files.

Writes to Assets/AzureDreams/Resources:
  Tower/Retail/Beldo/Boss.png + Boss.json  combat Beldo (DUNGEON.BIN bank 56 at 0x904800): standing forms,
      walk, spell, attack, laugh, the fusion with Kewne, the sword summon and the planted sword.
  Tower/Retail/Beldo/Symbol.png            magic circle under the ultimate egg (sprite chain 0x941F30, LZ page
      at 0x942000, drawn by func_800F63D0).
  Sfx/Retail/819.wav                       sound of the sword summon (advance_actor_effect_sequence, tick 0x24).

Beldo's parts without the 0x20/0x40 flags are streamed: for the k-th such part of a chain, the signed word at
chain - 4 * (k + 1) is the offset of its compressed 4bpp image from bank + header[3].
"""

import argparse
import json
from pathlib import Path
import struct
import sys
import wave

from PIL import Image

import extract_monster_sprites as monsters
import render_trap_sfx as sfx

BANK = 0x904800
SYMBOL_CHAIN, SYMBOL_PAGE = 0x941F30, 0x942000
# name -> (first animation, number of directions)
CLIPS = {
    "stand0": (0, 8), "stand2": (16, 8), "stand3": (24, 8),
    "walk3": (56, 8), "spell3": (88, 8), "attack2": (112, 8), "attack3": (120, 8),
    "laugh2": (137, 8), "laugh3": (145, 8),
    "fusion": (153, 1), "summon": (154, 1), "sword": (158, 1),
}
ORIGIN = (64, 88)
CANVAS = 128


def decompress(data, at):
    """Streamed part image -> packed 4bpp rows. Header byte: 0 raw, odd linear RLE, even column-order RLE."""
    head = data[at]
    s = at + 1
    if head == 0:
        size = data[s] | data[s + 1] << 8
        return data[s + 2:s + 2 + size]
    nibbles = []

    def tokens():
        nonlocal s
        while True:
            token = data[s]
            s += 1
            if token & 0xF0:
                for _ in range((token >> 4) + 1):
                    yield token & 15
            elif token:
                packed = 0
                for i in range(token * 2):
                    if i % 2 == 0:
                        packed = data[s]
                        s += 1
                    yield packed >> 4 if i % 2 == 0 else packed & 15
            else:
                return

    if head & 1:
        for value in tokens():
            nibbles.append(value)
        out = bytearray((len(nibbles) + 1) // 2)
        for n, value in enumerate(nibbles):
            out[n >> 1] |= value << (4 * (n & 1))
        return bytes(out)
    stride = head >> 1
    size = data[s] | data[s + 1] << 8
    s += 2
    out = bytearray(size)
    position, high, column = 0, 0, 0
    # Column-order streams have no terminator: they end when every column is filled.
    while True:
        token = data[s]
        s += 1
        values = []
        if token & 0xF0:
            values = [token & 15] * ((token >> 4) + 1)
        else:
            for i in range(token * 2):
                if i % 2 == 0:
                    packed = data[s]
                    s += 1
                values.append(packed >> 4 if i % 2 == 0 else packed & 15)
        for value in values:
            out[position] |= value << (4 * high)
            position += stride
            if position >= size:
                high ^= 1
                if high == 0:
                    column += 1
                    if column >= stride:
                        return bytes(out)
                position = column


def colour(word):
    return tuple(((word >> shift & 31) * 255 // 31) for shift in (0, 5, 10)) + (255 if word else 0,)


def poses(dungeon):
    bank, header, chains, indices, words = monsters.decode_bank(dungeon, 56)
    anchor = header[9]
    order = sorted(chains)
    cache = {}

    def render(pose):
        if pose in cache:
            return cache[pose]
        pointer = order[pose]
        frame = Image.new("RGBA", (CANVAS, CANVAS))
        parts, streamed = [], 0
        for part in chains[pointer]:
            flags, w, h = part["flags"], part["width"], part["height"]
            x, y, row = part["x"], part["y"], part["clut_raw"]
            if flags & 0x20:
                continue
            if flags & 0x40:
                if not w or not h:
                    continue
                u, v = part["u"], part["v"]
                crop = indices.crop((u, v, u + w, v + h))
                values = list(crop.tobytes())
            else:
                offset = struct.unpack_from("<i", dungeon, bank + pointer - anchor - 4 * (streamed + 1))[0]
                streamed += 1
                raw = decompress(dungeon, bank + header[3] + offset)
                stride = (w + 3) // 4 * 2
                values = []
                for py in range(h):
                    for px in range(w):
                        at = py * stride + px // 2
                        byte = raw[at] if at < len(raw) else 0
                        values.append(byte >> 4 if px & 1 else byte & 15)
            image = Image.new("RGBA", (w, h))
            image.putdata([colour(words[row * 16 + value]) for value in values])
            if flags & 1:
                image = image.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            if flags & 2:
                image = image.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
            parts.append((-x - w if flags & 1 else x, -y - h if flags & 2 else y, image))
        for px, py, image in reversed(parts):
            frame.alpha_composite(image, (ORIGIN[0] + px, ORIGIN[1] + py))
        cache[pose] = frame
        return frame

    def animation(number):
        """(poses, ticks, loops) of one animation: 8-byte records, kind 2 = frame; terminator kind 1 loops."""
        at = bank + struct.unpack_from("<I", dungeon, bank + header[0] - anchor + number * 4)[0] - anchor
        frames, ticks = [], []
        for record in range(64):
            duration, kind, pointer = struct.unpack_from("<HHI", dungeon, at + record * 8)
            if kind != 2:
                return frames, ticks, kind == 1
            frames.append(order.index(pointer))
            ticks.append(duration)
        raise ValueError(f"Unterminated animation {number}")

    return render, animation


def pack(images, width):
    """Shelf packing of the trimmed poses; returns {pose: (x, y)} and the used height."""
    places, x, y, shelf = {}, 1, 1, 0
    for pose, image in sorted(images.items(), key=lambda item: (-item[1].height, item[0])):
        if x + image.width + 1 > width:
            x, y, shelf = 1, y + shelf + 1, 0
        places[pose] = (x, y)
        x += image.width + 1
        shelf = max(shelf, image.height)
    return places, y + shelf + 1


def export_boss(dungeon, output):
    render, animation = poses(dungeon)
    clips, used = [], []
    for name, (first, directions) in CLIPS.items():
        rows = []
        for direction in range(directions):
            frames, ticks, loops = animation(first + direction)
            rows.append((frames, ticks, loops))
            used += [pose for pose in frames if pose not in used]
        clips.append((name, rows))
    images, boxes = {}, {}
    for pose in used:
        frame = render(pose)
        box = frame.getbbox()
        if not box:
            raise ValueError(f"Empty pose {pose}")
        images[pose], boxes[pose] = frame.crop(box), box
    # Ground line: lowest pixel of the eight standing poses of every form.
    ground = max(boxes[row[0][0]][3] for name, rows in clips if name.startswith("stand") for row in rows)
    size = 512
    while True:
        places, height = pack(images, size)
        if height <= size:
            break
        size *= 2
        if size > 2048:
            raise ValueError("Beldo atlas does not fit 2048")
    atlas = Image.new("RGBA", (size, size))
    index, frames = {}, []
    for number, pose in enumerate(used):
        image, (x, y) = images[pose], places[pose]
        atlas.paste(image, (x, y))
        left, top, right, bottom = boxes[pose]
        index[pose] = number
        frames.append({
            "pose": pose, "x": x, "y": size - y - image.height, "w": image.width, "h": image.height,
            "px": round((ORIGIN[0] - left) / image.width, 5), "py": round((bottom - ground) / image.height, 5),
        })
    layout = {
        "pixelsPerUnit": 64, "ticksPerSecond": 60, "frames": frames,
        "clips": [{"name": name, "directions": [
            {"frames": [index[p] for p in poses_], "ticks": ticks, "loop": loops}
            for poses_, ticks, loops in rows]} for name, rows in clips],
    }
    output.mkdir(parents=True, exist_ok=True)
    atlas.save(output / "Boss.png")
    (output / "Boss.json").write_text(json.dumps(layout, separators=(",", ":")), encoding="utf-8")
    print(f"Boss.png {size}x{size}, {len(frames)} poses, ground y={ground - ORIGIN[1]}")


def export_symbol(dungeon, output, root):
    import importlib.util
    spec = importlib.util.spec_from_file_location(
        "containers", root / "extracted_assets/verified_decode/verify_container_reports.py")
    containers = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(containers)
    page_data = dungeon[SYMBOL_PAGE:SYMBOL_PAGE + 0x1000]
    pixels = containers.decode_lz(page_data[0x44:])[0]
    palette = struct.unpack_from("<16H", page_data, 0x24)
    page = Image.new("RGBA", (128, 128))
    page.putdata([colour(palette[pixels[y * 64 + x // 2] >> 4 if x & 1 else pixels[y * 64 + x // 2] & 15])
                  for y in range(128) for x in range(128)])
    image = Image.new("RGBA", (96, 96))
    for part in range(9):
        flags, code, x, y, tpage, clut, u, v, w, h = struct.unpack_from(
            "<BBbbHHBBBB", dungeon, SYMBOL_CHAIN + part * 12)
        image.paste(page.crop((u, v - 0x80, u + w, v - 0x80 + h)), (x + 48, y + 48))
    image.save(output / "Symbol.png")
    print("Symbol.png 96x96")


def export_sound(files, output):
    command = 0x819
    filename, header, body = sfx.BANKS[command >> 8]
    left, right = sfx.render(command, (files / filename).read_bytes(), header, body)
    channels = 1 if left == right else 2
    samples = left if channels == 1 else [v for frame in zip(left, right) for v in frame]
    with wave.open(str(output / "819.wav"), "wb") as wav:
        wav.setparams((channels, 2, sfx.RATE, 0, "NONE", "not compressed"))
        wav.writeframes(struct.pack(f"<{len(samples)}h", *samples))
    print(f"819.wav {len(left) / sfx.RATE:.3f}s")


def main():
    project = Path(__file__).resolve().parents[1]
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=project.parent)
    args = parser.parse_args()
    dungeon = (args.root / "DUNGEON/DUNGEON.BIN").read_bytes()
    resources = project / "Assets/AzureDreams/Resources"
    output = resources / "Tower/Retail/Beldo"
    export_boss(dungeon, output)
    export_symbol(dungeon, output, args.root)
    export_sound(args.root / "extracted_assets/files", resources / "Sfx/Retail")


if __name__ == "__main__":
    sys.exit(main())
