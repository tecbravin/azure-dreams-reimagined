"""Extract the restaurant's rotating pig-head sign from the original Town data.

Source (nothing is hand modelled or painted):
  * mesh: TownGeometry type 0, face list 30 (82 faces) - the mesh id stored by
    initialize_object_appearance_with_delay (town object callback 95);
  * texture: PS1 page 0x000D / CLUT 0x7E45 from the ad_model_town_min VRAM capture;
  * lighting: initialize_person_projection light/colour matrices, applied per face
    exactly as draw_lit_mesh does (NormalColorCol with the mesh-local normal, so
    the shading turns together with the head) and baked into a small atlas.

Output: Resources/Town/Retail/RestaurantSign/{geometry.json,pig_head.png}.
Local space: Unity units (one Town cell = 64 PS1 units), origin on the ground
under the post, X = psx x, Y = -psx z, Z = psx y (same handedness as the Town mesh).
"""
import json
import struct
import uuid
from pathlib import Path

import numpy as np
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
WORKSPACE = PROJECT.parent
GEOMETRY = WORKSPACE / "extracted_assets/reimagined_pipeline/TownGeometry"
VRAM = WORKSPACE / "extracted_assets/azure_dreams_3d_models/ad_model_town_min/vram.bin"
OUTPUT = PROJECT / "Assets/AzureDreams/Resources/Town/Retail/RestaurantSign"
META_TEMPLATE = (PROJECT / "Assets/AzureDreams/Textures/Town/CapturedScenes/"
                 "ad_model_town_min/textures/page_13_clut_32256.png.meta")
TYPE_INDEX, LIST_ID = 0, 30
EXPECTED_FACES, PAGE, CLUT = 82, 0x000D, 0x7E45
ATLAS_WIDTH, PAD = 256, 2


def read_faces():
    stem = f"town_geometry_type_{TYPE_INDEX}"
    meta = json.loads((GEOMETRY / f"{stem}_metadata.json").read_text(encoding="utf-8"))
    data = (GEOMETRY / f"{stem}.bytes").read_bytes()
    regions = meta["region_offsets"]
    position = struct.unpack_from("<I", data, regions["face_list_pointers"] + LIST_ID * 4)[0]
    faces = []
    while True:
        vertices = struct.unpack_from("<4H", data, position)
        uv0, uv1, normal_word, last = struct.unpack_from("<4I", data, position + 8)
        if (uv0 >> 16, uv1 >> 16) != (CLUT, PAGE):
            raise ValueError("Unexpected texture binding in the pig face list")
        normal = struct.unpack_from("<3h", data, regions["normals"] + (normal_word & 0xFFFF) * 8)
        points = [struct.unpack_from("<3h", data, regions["vertices"] + v * 8) for v in vertices]
        uvs = [(uv0 & 255, (uv0 >> 8) & 255), (uv1 & 255, (uv1 >> 8) & 255),
               ((normal_word >> 16) & 255, normal_word >> 24), (last & 255, (last >> 8) & 255)]
        corners = 3 if vertices[2] == vertices[3] else 4
        faces.append((points[:corners], uvs[:corners], normal))
        # draw_lit_mesh stops on byte 0x16 == 1 with a negative byte 0x17.
        if ((last >> 16) & 0xFF) == 1 and (last >> 24) >= 128:
            break
        position += 24
    if len(faces) != EXPECTED_FACES:
        raise ValueError(f"Expected {EXPECTED_FACES} faces, found {len(faces)}")
    return faces


def decode_page():
    words = np.fromfile(VRAM, dtype="<u2")
    if words.size != 1024 * 512:
        raise ValueError("Expected a 1 MiB VRAM capture")
    u = np.arange(256)[None, :]
    v = np.arange(256)[:, None]
    packed = words[(((PAGE >> 4) & 1) * 256 + v) * 1024 + (PAGE & 15) * 64 + u // 4]
    colors = words[(CLUT >> 6) * 1024 + (CLUT & 63) * 16 + ((packed >> ((u & 3) * 4)) & 15)]
    channels = [(colors >> shift) & 31 for shift in (0, 5, 10)]
    rgb = np.stack([(c << 3) | (c >> 2) for c in channels], axis=-1).astype(np.uint8)
    alpha = np.where(colors == 0, 0, 255).astype(np.uint8)[..., None]
    return np.concatenate((rgb, alpha), axis=-1)


def light_factor(normal):
    """Texture modulation (1.0 = unchanged) from the Town's GTE lighting."""
    n = np.array(normal, dtype=float) / 4096.0
    first = max(0.0, float(np.dot((-0.5, 0.5, -0.5), n)))
    second = max(0.0, float(np.dot((0.5, -0.5, 0.5), n)))
    # back colour 0xB0, colour matrix 0x3C0 / -0x100, white object tint (0x80).
    return float(np.clip(0xB0 * 16 / 4096 + 0x3C0 / 4096 * first - 0x100 / 4096 * second, 0, 255 / 128))


def main():
    faces = read_faces()
    page = decode_page()
    tiles = []
    for index, (_, uvs, normal) in enumerate(faces):
        us, vs = [p[0] for p in uvs], [p[1] for p in uvs]
        left, top = min(us), min(vs)
        tile = page[top:max(vs) + 1, left:max(us) + 1].astype(float)
        tile[..., :3] = np.clip(np.round(tile[..., :3] * light_factor(normal)), 0, 255)
        tiles.append((index, left, top, np.pad(tile.astype(np.uint8), ((PAD, PAD), (PAD, PAD), (0, 0)), "edge")))

    placed, x, y, row = {}, 0, 0, 0
    for index, left, top, tile in sorted(tiles, key=lambda t: (-t[3].shape[0], t[0])):
        height, width = tile.shape[:2]
        if x + width > ATLAS_WIDTH:
            x, y, row = 0, y + row, 0
        placed[index] = (x, y, left, top, tile)
        x += width
        row = max(row, height)
    atlas_height = 1
    while atlas_height < y + row:
        atlas_height *= 2
    atlas = np.zeros((atlas_height, ATLAS_WIDTH, 4), np.uint8)

    positions, texcoords, triangles = [], [], []
    for index, (points, uvs, _) in enumerate(faces):
        ax, ay, left, top, tile = placed[index]
        atlas[ay:ay + tile.shape[0], ax:ax + tile.shape[1]] = tile
        base = len(positions) // 3
        for (px, py, pz), (u, v) in zip(points, uvs):
            positions += [px / 64.0, -pz / 64.0, py / 64.0]
            texcoords += [round((ax + PAD + u - left + 0.5) / ATLAS_WIDTH, 6),
                          round(1.0 - (ay + PAD + v - top + 0.5) / atlas_height, 6)]
        triangles += [base, base + 1, base + 2]
        if len(points) == 4:
            triangles += [base + 1, base + 3, base + 2]

    OUTPUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray(atlas, "RGBA").save(OUTPUT / "pig_head.png", optimize=True)
    (OUTPUT / "geometry.json").write_text(json.dumps(
        {"vertices": positions, "uvs": texcoords, "triangles": triangles},
        separators=(",", ":")) + "\n", encoding="utf-8")
    meta = OUTPUT / "pig_head.png.meta"
    if not meta.exists():
        text = META_TEMPLATE.read_text(encoding="utf-8")
        old_guid = next(line for line in text.splitlines() if line.startswith("guid: "))
        text = (text.replace(old_guid, "guid: " + uuid.uuid5(uuid.NAMESPACE_URL, "azure-dreams/pig_head").hex)
                .replace("enableMipMap: 1", "enableMipMap: 0")
                .replace("nPOTScale: 1", "nPOTScale: 0")
                .replace("textureCompression: 1", "textureCompression: 0"))
        meta.write_text(text, encoding="utf-8")
    ys = positions[1::3]
    print(f"{len(faces)} faces, atlas {ATLAS_WIDTH}x{atlas_height}, height {min(ys)}..{max(ys)}")


if __name__ == "__main__":
    main()
