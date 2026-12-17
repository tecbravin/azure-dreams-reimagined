"""Build optional Snowman and Ifrit HD shader lookup tables."""
from pathlib import Path
import re
import uuid
from build_mandara_oleem_palette import write_png

HD = Path(__file__).resolve().parents[1] / "Assets/AzureDreams/Resources/Reimagined/Monsters/HD"


def ramp(colors):
    stops = [bytes.fromhex(c) for c in colors.split()]
    row = bytearray()
    for x in range(256):
        i, t = divmod(x * (len(stops) - 1), 255)
        for a, b in zip(stops[i], stops[min(i + 1, len(stops) - 1)]):
            row.append(round(a + (b - a) * t / 255))
    return row


def install(name, variant, first, second):
    path = HD / f"{name}_Lut_{variant}.png"
    identity = ramp("000000 ffffff")
    write_png(path, [ramp(first), ramp(second), identity, identity])
    meta = path.with_suffix(".png.meta")
    if not meta.exists():
        template = (HD / f"{name}_Lut_enemy.png.meta").read_text()
        content, count = re.subn(r"(?m)^guid: [0-9a-f]+", "guid: " + uuid.uuid4().hex, template)
        assert count == 1
        meta.write_text(content)
    print(path.name, path.stat().st_size)


if __name__ == "__main__":
    # Mask R/G: Snowman arms/body, Ifrit red/gold regions.
    snow = "000000 46546e 8599b3 b6c9de dbe8f5 eff7ff f8fcff ffffff ffffff"
    install("Snowman", "white_blue", "000000 091d50 0c419d 1267da 2c94ff 69beff bceaff ffffff", snow)
    install("Snowman", "white_red", "000000 470919 941025 d9202a f44237 ff7861 ffc1ab ffffff", snow)
    install("Ifrit", "brown", "000000 291512 50291a 774126 985932 b77b4d e0ae7c fff0ce",
            "000000 321b13 623719 955323 bc7738 e4a85c ffd591 fff5d9")
