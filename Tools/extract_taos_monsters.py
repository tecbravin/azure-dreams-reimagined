"""Extrai os monstros 3D de Tao's Adventure (Nintendo DS) para GLB.

  python Tools/extract_taos_monsters.py

Le a ROM na raiz do workspace e grava em ../extracted_assets/taos_adventure:
  raw/monsters/NNNN.nsbmd|nsbtx|nsbca  arquivos Nitro descomprimidos (NNNN = posicao no pacote)
  monsters/NN_Nome/                    GLB com esqueleto, textura e animacoes + PNG
  monsters.json                        nome, descricao, valores e animacoes de cada um
Precisa de ../Tools/apicula/apicula.exe.
"""
import json
import os
import re
import struct
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import taos_pak

WORKSPACE = Path(__file__).resolve().parents[2]
ROM = WORKSPACE / "Tao's Adventure - Curse of the Demon Seal (USA).nds"
APICULA = WORKSPACE / "Tools/apicula/apicula.exe"
OUT = WORKSPACE / "extracted_assets/taos_adventure"
KINDS = {b"BMD0": "nsbmd", b"BTX0": "nsbtx", b"BCA0": "nsbca", b"BTA0": "nsbta"}
STATS_SIZE, TEXT_SIZE = 68, 120
# A tabela de nomes tem tres registros a mais do chefe final (49-51): do modelo 49 ao 66 ela anda 3.
# Conferido pelas descricoes (ex.: modelo 49 e a lesma evoluida, registro 52). O resto sao partes de chefes.
PARTS = {67: "Dogura Chaos forma A", 68: "Dogura Chaos forma B", 69: "Dogura Chaos portal",
         70: "Fungigore broto", 71: "Fungigore raizes", 72: "Dogura Chaos forma C"}
# Capran: seis animacoes tem um osso extra no fim, que o apicula recusaria; as poses saem certas.
EXTRA_BONE = {16}


def record_of(model):
    return model if model < 49 else model + 3 if model < 67 else None


def rom_files(data):
    """{caminho: bytes} pelo sistema de arquivos da ROM (FNT/FAT)."""
    fnt, _, fat, _ = struct.unpack_from("<4I", data, 0x40)
    files = {}

    def walk(folder, prefix):
        offset, number = struct.unpack_from("<IH", data, fnt + (folder & 0xFFF) * 8)
        pos = fnt + offset
        while data[pos]:
            size, is_folder = data[pos] & 127, data[pos] >> 7
            name = prefix + data[pos + 1:pos + 1 + size].decode("latin1")
            pos += 1 + size
            if is_folder:
                walk(struct.unpack_from("<H", data, pos)[0], name + "/")
                pos += 2
            else:
                start, end = struct.unpack_from("<II", data, fat + number * 8)
                files[name] = data[start:end]
                number += 1

    walk(0, "")
    return files


def text(raw):
    return raw.split(b"\0")[0].decode("latin1").replace("\n", " ").strip()


def glb_json(path):
    raw = path.read_bytes()
    return json.loads(raw[20:20 + struct.unpack_from("<I", raw, 12)[0]])


def main():
    files = rom_files(ROM.read_bytes())
    pack = taos_pak.entries(files["GameData/MonsterPack.pak"])
    misc = files["GameData/MiscFilePack.pak"]
    tables = taos_pak.entries(misc)
    stats, texts = tables[6], tables[11]  # ingles; 7..10 e 12..15 sao fr/de/it/es

    raw_dir = OUT / "raw/monsters"
    raw_dir.mkdir(parents=True, exist_ok=True)
    paths = {}
    for i, blob in pack.items():
        paths[i] = raw_dir / f"{i:04d}.{KINDS[blob[:4]]}"
        paths[i].write_bytes(blob)

    starts = sorted(i for i in pack if pack[i][:4] == b"BMD0")
    ends = starts[1:] + [max(pack) + 1]

    def convert(k):
        group = [i for i in sorted(pack) if starts[k] <= i < ends[k]]
        rec = record_of(k)
        name = PARTS[k] if rec is None else text(stats[rec * STATS_SIZE:rec * STATS_SIZE + 20])
        folder = OUT / "monsters" / f"{k:02d}_{re.sub(r'[^A-Za-z0-9-]+', '_', name).strip('_')}"
        folder.mkdir(parents=True, exist_ok=True)
        # Sem --all-animations: o apicula so usa animacoes com o mesmo numero de ossos do modelo.
        run = subprocess.run([str(APICULA), "convert", *(str(paths[i]) for i in group), "-f", "glb",
                              "-o", str(folder), "--overwrite", *(["--all-animations"] if k in EXTRA_BONE else [])],
                             capture_output=True, text=True, timeout=60)
        glbs = list(folder.glob("*.glb"))
        if run.returncode or len(glbs) != 1:
            return {"index": k, "name": name, "error": run.stderr[-400:]}
        g = glb_json(glbs[0])
        used = [a["name"] for a in g.get("animations", [])]
        stored = [re.search(rb"mon_[0-9_]+", pack[i]).group().decode() for i in group if pack[i][:4] == b"BCA0"]
        triangles = sum(g["accessors"][p["indices"]]["count"] // 3 for m in g["meshes"] for p in m["primitives"])
        entry = {"index": k, "name": name, "folder": folder.name, "glb": glbs[0].name, "packIndex": starts[k],
                 "triangles": triangles, "joints": sum(len(s["joints"]) for s in g.get("skins", [])),
                 "animations": used, "animationsLeftOut": sorted(set(stored) - set(used))}
        if rec is not None:
            entry["record"] = rec
            entry["description"] = text(texts[rec * TEXT_SIZE:(rec + 1) * TEXT_SIZE])
            entry["rawStats"] = struct.unpack("<12I", stats[rec * STATS_SIZE + 20:(rec + 1) * STATS_SIZE])
        return entry

    with ThreadPoolExecutor(min(8, os.cpu_count())) as pool:
        result = list(pool.map(convert, range(len(starts))))
    (OUT / "monsters.json").write_text(json.dumps(result, indent=1, ensure_ascii=False), encoding="utf-8")
    failed = [r for r in result if "error" in r]
    print(f"{len(result) - len(failed)}/{len(result)} modelos, {sum(len(r.get('animations', [])) for r in result)} animacoes")
    for r in result:
        if r.get("error") or r.get("animationsLeftOut"):
            print(r["index"], r["name"], r.get("error") or f"fora: {r['animationsLeftOut']}")
    return bool(failed)


if __name__ == "__main__":
    sys.exit(main())
