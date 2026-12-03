"""Extract the pictures and voices of Beldo's floor-40 scene from the PS1 disc.

Pictures: DUNGEON.BIN sectors 156+9*N (N = 0..17), loaded by the scene functions at 0x8016F834/0x8016F8A4:
resource pack with a raw 8bpp 128x128 image (rect 0x340,0x100,0x40,0x80) and a 256-colour CLUT.
Voices: XA clips named by script opcode 0x1D (start sector, channel, end sector, file) inside STR/Q_GUY_M.STR
(disc LBA 31452), one sector in eight, 37.8 kHz stereo 4-bit ADPCM.
Writes Resources/Tower/Retail/Beldo/Scene00..17.png and Voice1..6.ogg.
"""
from pathlib import Path
import array, struct, subprocess, tempfile, wave
from PIL import Image

P = Path(__file__).resolve().parents[1]
W = P.parent
OUT = P / "Assets/AzureDreams/Resources/Tower/Retail/Beldo"
VOICE_LBA = 31452  # STR/Q_GUY_M.STR
# Voice number: (first sector, last sector, channel, XA file), as written in the script.
VOICES = {
    1: (0x13D4, 0x15C4, 4, 7),  # Beldo's cry
    2: (0x1355, 0x156D, 5, 7),  # Beldo's laugh / grunt
    3: (0x0002, 0x06B2, 2, 1),  # picture 16
    4: (0x0000, 0x0988, 0, 1),  # picture 17
    5: (0x0BC6, 0x0E6E, 6, 4),  # start of the second scene
    6: (0x0001, 0x0829, 1, 1),  # Beldo's death
}


def pictures():
    data = (W / "DUNGEON/DUNGEON.BIN").read_bytes()
    for index in range(18):
        pack = data[(156 + 9 * index) * 2048:(165 + 9 * index) * 2048]
        kind, _, offset = struct.unpack_from("<HHI", pack, 0)
        x, y, w, h = struct.unpack_from("<4H", pack, 8)
        assert (kind, offset, x, y, w, h) == (5, 0x24, 0x340, 0x100, 0x40, 0x80), index
        clut_kind, _, clut_offset = struct.unpack_from("<HHI", pack, 16)
        assert (clut_kind, clut_offset) == (2, 0x4024), index
        palette = struct.unpack_from("<256H", pack, clut_offset)
        colours = [tuple(((c >> k) & 31) * 255 // 31 for k in (0, 5, 10)) + (255,) for c in palette]
        image = Image.new("RGBA", (128, 128))
        image.putdata([colours[i] for i in pack[offset:offset + 128 * 128]])
        image.save(OUT / f"Scene{index:02d}.png")


def decode_xa(sectors):
    k0, k1 = (0, 60, 115, 98), (0, 0, -52, -55)
    out = array.array("h")
    history = [[0, 0], [0, 0]]
    for sector in sectors:
        for group in range(18):
            base = 24 + group * 128
            channels = ([], [])
            for block in range(8):
                parameter = sector[base + 4 + block]
                shift, which = parameter & 15, (parameter >> 4) & 3
                s = history[block & 1]
                for word in range(28):
                    byte = sector[base + 16 + word * 4 + block // 2]
                    nibble = (byte >> (4 * (block & 1))) & 15
                    value = ((nibble ^ 8) - 8) << 12 >> shift
                    value += (s[0] * k0[which] + s[1] * k1[which] + 32) >> 6
                    value = max(-32768, min(32767, value))
                    s[1], s[0] = s[0], value
                    channels[block & 1].append(value)
            for left, right in zip(*channels):
                out.append(left)
                out.append(right)
    return out


def voices():
    with (W / "Azure Dreams.bin").open("rb") as disc:
        for number, (first, last, channel, file) in VOICES.items():
            sectors = []
            for index in range(first, last + 1, 8):
                disc.seek((VOICE_LBA + index) * 2352)
                sector = disc.read(2352)
                assert tuple(sector[16:18]) == (file, channel) and sector[18] & 4 and sector[19] == 1, (
                    number, index, sector[16:20].hex())
                sectors.append(sector)
            samples = decode_xa(sectors)
            with tempfile.TemporaryDirectory() as temp:
                path = Path(temp) / "voice.wav"
                with wave.open(str(path), "wb") as wav:
                    wav.setnchannels(2)
                    wav.setsampwidth(2)
                    wav.setframerate(37800)
                    wav.writeframes(samples.tobytes())
                subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(path), "-c:a", "libvorbis",
                                "-q:a", "5", str(OUT / f"Voice{number}.ogg")], check=True)
            step = 37800 // 2
            loud = [max(map(abs, samples[i:i + step * 2])) for i in range(0, len(samples), step * 2)]
            print(number, f"{len(samples) / 2 / 37800:.2f}s", "peak per 0.5s:", [v // 1000 for v in loud])


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    pictures()
    voices()
    sheet = Image.new("RGBA", (6 * 132, 3 * 132), (40, 0, 40, 255))
    for index in range(18):
        sheet.paste(Image.open(OUT / f"Scene{index:02d}.png"), (index % 6 * 132 + 2, index // 6 * 132 + 2))
    preview = P / "Validation/BeldoScene"
    preview.mkdir(parents=True, exist_ok=True)
    sheet.save(preview / "pictures.png")
    print("ok")
