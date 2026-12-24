"""Registra no jogo um monstro de Tao's Adventure cuja arte ja esta em ArtExperiments/<Nome>HD.

  python Tools/build_taos_sprites.py Nome            arte (entrada em MONSTERS)
  python Tools/add_taos_monster.py Nome              dados, prefab, retratos, paletas, Core (entrada em SPECS)
  python Tools/build_taos_sprites.py --install-built Nome [Nome...]
  python Tools/transcode_mask_blobs_dxt1.py --apply
  python Tools/sync_core.py

Falta a mao: linha em Guests (TowerGameController.GuestMonsters.cs, sempre no fim) e a habilidade, se houver.
Pode rodar de novo. Copias dos arquivos mudados ficam em ~/edits/orig/<Nome>.
"""
import json
import re
import shutil
import sys
import uuid
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_taos_sprites as T

PROJECT = Path(__file__).resolve().parents[1]
ASSETS = PROJECT / "Assets/AzureDreams"
RETAIL = ASSETS / "Resources/Town/Retail"
SCRIPTS = ASSETS / "Scripts"
CORE = PROJECT.parent / "AzureDreams/AzureDreams.Core"

# stats: base e crescimento (ATQ, DEF, AGI, PV); o crescimento multiplica a base. Conferir com Validation/Taos/Curve.cs.
SPECS = {
    "Madillon": dict(title="Madillon", floors=(7, 9), level=8, element=1, spell=16, hidden=43, atk=(5, 17), defence=(8, 17), agi=(4, 18),
                     hp=(10, 18), exp=(2, 14), luck=70, mp=80, sell=1200, evolves="3E", talents=0, lift=True, fly=False),
    "KingMadillon": dict(title="King Madillon", floors=(16, 16), level=16, element=1, spell=16, atk=(6, 20), defence=(9, 17),
                         agi=(4, 20), hp=(12, 18), exp=(3, 17), luck=70, mp=80, sell=3600, evolves="", talents=0, lift=False, fly=False),
    "Louie": dict(title="Louie", floors=(37, 37), level=32, element=2, spell=0, hidden=37, atk=(7, 20), defence=(6, 18), agi=(5, 19),
                  hp=(12, 19), exp=(3, 21), luck=75, mp=80, sell=7000, evolves="", talents=0, lift=False, fly=False),
    "Gonphanto": dict(title="Gonphanto", floors=(29, 31), level=28, element=4, spell=3, atk=(8, 18), defence=(7, 18), agi=(3, 22),
                      hp=(14, 18), exp=(3, 20), luck=65, mp=80, sell=5600, evolves="", talents=0, lift=False, fly=False),
    "Demoroid": dict(title="Demoroid", floors=(22, 24), level=22, element=1, spell=31, atk=(6, 18), defence=(5, 18), agi=(5, 19),
                     hp=(9, 18), exp=(3, 18), luck=80, mp=90, sell=4200, evolves="", talents=1024, lift=True, fly=False),
    # floors (0, 0) = so na segunda torre (Guests: SecondTowerOnly)
    "Missure": dict(title="Missure", floors=(0, 0), level=30, element=4, spell=36, atk=(8, 18), defence=(6, 18), agi=(7, 18),
                    hp=(11, 18), exp=(3, 21), luck=75, mp=90, sell=7500, evolves="", talents=2048, lift=False, fly=False),
    "Bloody": dict(title="Bloody", floors=(0, 0), level=20, element=4, spell=15, atk=(6, 18), defence=(4, 19), agi=(6, 18),
                   hp=(8, 18), exp=(2, 18), luck=75, mp=80, sell=3800, evolves="", talents=0, lift=True, fly=True),
    "Capran": dict(title="Capran", floors=(12, 14), level=13, element=2, spell=14, atk=(6, 17), defence=(6, 17), agi=(3, 22),
                   hp=(10, 18), exp=(2, 16), luck=70, mp=80, sell=2200, evolves="", talents=0, lift=True, fly=False),
    "Gecola": dict(title="Gecola", floors=(0, 0), level=20, element=1, spell=4, atk=(6, 18), defence=(5, 18), agi=(6, 18),
                   hp=(10, 18), exp=(2, 18), luck=70, mp=80, sell=3400, evolves="", talents=0, lift=True, fly=False),
    "Heelan": dict(title="Heelan", floors=(0, 0), level=20, element=4, spell=39, atk=(5, 19), defence=(4, 19), agi=(7, 18),
                   hp=(9, 18), exp=(2, 18), luck=75, mp=90, sell=3600, evolves="", talents=0, lift=True, fly=True),
    # so por evolucao do Bowder (Guests: EvolutionOnly)
    "Gundagal": dict(title="Gundagal", floors=(0, 0), level=20, element=1, spell=1, atk=(7, 18), defence=(5, 18), agi=(6, 22),
                     hp=(10, 21), exp=(3, 17), luck=70, mp=90, sell=4000, evolves="", evolved_from=58, talents=0x2000, lift=False, fly=False),
    # so por evolucao do Gundagal, no nivel 50
    "Leostar": dict(title="Leostar", floors=(0, 0), level=50, element=1, spell=1, atk=(8, 18), defence=(6, 18), agi=(6, 23),
                    hp=(12, 22), exp=(3, 19), luck=75, mp=100, sell=8000, evolves="", evolved_from=69, evolve_level=50,
                    talents=0x3000, lift=False, fly=False),
    # evolui para Demoroid, que tambem vive solto
    "Agoil": dict(title="Agoil", floors=(14, 16), level=15, element=1, spell=31, hidden=34, atk=(5, 18), defence=(5, 17), agi=(4, 21),
                  hp=(8, 18), exp=(2, 14), luck=85, mp=80, sell=2400, evolves="41", evolves_at=30, talents=0, lift=True, fly=False),
    "Unigon": dict(title="Unigon", floors=(0, 0), level=25, element=2, spell=26, atk=(6, 18), defence=(5, 19), agi=(7, 17),
                   hp=(11, 18), exp=(3, 17), luck=70, mp=90, sell=4800, evolves="", talents=0x01000000, lift=False, fly=False),
    "Metalbee": dict(title="Metalbee", floors=(18, 20), level=19, element=4, spell=57, hidden=13, atk=(6, 18), defence=(4, 20), agi=(8, 16),
                     hp=(8, 18), extra=(-20, 35), exp=(2, 17), luck=70, mp=80, sell=3600, evolves="", talents=0, lift=True, fly=True),
    "Holip": dict(title="Holip", floors=(34, 34), level=31, element=1, spell=0, hidden=7, atk=(4, 19), defence=(5, 17), agi=(7, 17),
                  hp=(8, 18), exp=(2, 12), luck=60, mp=70, sell=6800, evolves="", talents=0, lift=True, fly=False),
    "Dynamon": dict(title="Dynamon", floors=(32, 34), level=30, element=2, spell=5, atk=(7, 18), defence=(8, 17), agi=(3, 23),
                    hp=(13, 18), exp=(3, 20), luck=70, mp=80, sell=6400, evolves="", talents=0, lift=False, fly=False),
    # evolui para Howhoot, que tambem vive solto
    "Hootkun": dict(title="Hootkun", floors=(11, 13), level=12, element=4, spell=33, atk=(5, 18), defence=(5, 17), agi=(7, 16),
                    hp=(8, 19), exp=(2, 14), luck=70, mp=80, sell=2000, evolves="3B", talents=0, lift=True, fly=True),
    "TiWu": dict(title="Ti-Wu", floors=(0, 0), level=33, element=4, spell=55, hidden=1, atk=(8, 18), defence=(6, 18), agi=(6, 19),
                 hp=(12, 18), exp=(3, 21), luck=74, mp=110, sell=8800, evolves="", talents=0, lift=False, fly=False),
    "Meturtle": dict(title="Meturtle", floors=(0, 0), level=31, element=2, spell=56, hidden=19, atk=(7, 18), defence=(9, 17), agi=(3, 22),
                     hp=(15, 17), exp=(3, 21), luck=72, mp=90, sell=7800, evolves="", talents=0, lift=False, fly=False),
    # boss: sem ovo, sem loja e fora dos andares; cadastrado em SecondTowerBosses
    "DoguraChaos": dict(title="Dogura Chaos", floors=(0, 0), level=98, element=1, spell=0, atk=(8, 20), defence=(7, 18), agi=(6, 20),
                        hp=(15, 19), exp=(4, 22), luck=80, mp=120, sell=0, evolves="", talents=0, lift=False, fly=False, boss=True),
}


def read(p):
    return Path(p).read_bytes().decode("utf-8")


def write(p, s, nl):
    Path(p).write_bytes(s.replace("\r\n", "\n").replace("\n", nl).encode("utf-8"))


def ending(raw):
    return "\r\n" if "\r\n" in raw else "\n"


def main():
    name = sys.argv[1]
    spec, art = SPECS[name], T.MONSTERS[name]
    T.configure(name)
    species, low = art["species"], name.lower()
    backup = Path.home() / "edits/orig" / name
    backup.mkdir(parents=True, exist_ok=True)

    def keep(p):
        if not (backup / (p.name + ".bak")).exists():
            shutil.copy2(p, backup / (p.name + ".bak"))

    # metas com guid proprio e a mesma importacao do Bowder
    guid = {}
    hd = ASSETS / "Resources/Reimagined"
    for folder, pattern in ((ASSETS / "Resources/Monsters/RetailActions", "monster_3a.png"), (hd / "Monsters/HD", "Bowder*"),
                            (hd / "Tower/StatusPortraits", "portrait_bowder_*"), (ASSETS / "Sprites/Portraits/ADStateDisplay", "portrait_bowder_*"),
                            (PROJECT / "Assets/StreamingAssets/HdArt/Monsters/HD", "Bowder*"),
                            (PROJECT / "Validation/HdMove/Originals/Monsters/HD", "Bowder*"), (ASSETS / "Prefabs/Monsters", "Bowder.prefab")):
        for f in folder.glob(pattern):
            meta = Path(str(f) + ".meta")
            if f.suffix == ".meta" or not meta.exists():
                continue
            new = f.with_name(f.name.replace("monster_3a", f"monster_{species:02x}").replace("Bowder", name).replace("bowder", low))
            target = Path(str(new) + ".meta")
            if not target.exists():
                text = re.sub(r"guid: \w+", "guid: " + uuid.uuid4().hex, read(meta), count=1)
                target.write_bytes(text.replace("Bowder", name).replace("bowder", low).encode("utf-8"))
            guid[new.relative_to(PROJECT).as_posix()] = re.search(r"guid: (\w+)", read(target)).group(1)

    root = str(3470294269719288796 + species - 58)
    prefabs = ASSETS / "Prefabs/Monsters"
    (prefabs / f"{name}.prefab").write_bytes(read(prefabs / "Bowder.prefab").replace("3470294269719288796", root).replace(
        "m_Name: Bowder", f"m_Name: {name}").replace("_indexedSpecies: 58", f"_indexedSpecies: {species}").encode("utf-8"))

    # tabelas indexadas pela especie: a linha entra exatamente na posicao dela
    def table(p, first, count, lines, stop):
        raw = read(p)
        s = raw.replace("\r\n", "\n")
        a = s.index(first) + len(first)
        b = s.index(stop, a) if stop else len(s.rstrip("\n")) + 1
        rows = s[a:b].rstrip("\n").split("\n")
        if len(rows) > species * count:
            return
        assert len(rows) == species * count, (p, len(rows))
        keep(p)
        write(p, s[:a] + "\n".join(rows + lines) + "\n" + s[b:], ending(raw))

    table(RETAIL / "EggFamiliarPrefabs.asset", "  _bySpecies:\n", 1,
          [f"  - {{fileID: {root}, guid: {guid[f'Assets/AzureDreams/Prefabs/Monsters/{name}.prefab']}, type: 3}}"], None)
    table(ASSETS / "Resources/Tower/MonsterStatusPortraits.asset", "  portraits:\n", 3,
          [f"  - {{fileID: 2800000, guid: {guid[f'Assets/AzureDreams/Sprites/Portraits/ADStateDisplay/portrait_{low}_{g}.png']}, type: 3}}"
           for g in ("fire", "water", "wind")], "  sourceFolder:")

    # json: mesmo formato do arquivo
    def data(file, fn):
        p = RETAIL / file
        raw = read(p)
        s = raw.replace("\r\n", "\n")
        doc = json.loads(s)
        style = next(o for o in (dict(indent=2), dict(indent=2, ensure_ascii=False), dict(indent=1), dict(indent=1, ensure_ascii=False),
                                 dict(indent=4), dict(indent=4, ensure_ascii=False)) if json.dumps(doc, **o) == s.rstrip("\n"))
        fn(doc)
        out = json.dumps(doc, **style) + s[len(s.rstrip("\n")):]
        if out != s:
            keep(p)
            write(p, out, ending(raw))

    def units(doc):
        rows = doc["units"]
        unit = dict(next(u for u in rows if u["unitId"] == 58))
        unit.update(unitId=species, name=spec["title"], baseAtk=spec["atk"][0], growthAtk=spec["atk"][1], baseDef=spec["defence"][0],
                    growthDef=spec["defence"][1], baseAgility=spec["agi"][0], growthAgility=spec["agi"][1], baseHp=spec["hp"][0],
                    growthHp=spec["hp"][1], baseExp=spec["exp"][0], growthExp=spec["exp"][1], baseLuck=spec["luck"], baseMp=spec["mp"],
                    nativeSpellId=spec["spell"], hiddenSpellId=spec.get("hidden", 0), nativeElement=spec["element"], pushable=True, liftable=spec["lift"], flying=spec["fly"],
                    evolvesInto=spec["evolves"], talentIds=spec["talents"])
        if "extra" in spec:                                       # (PV, agilidade) somados ate o nivel 99
            unit["extraHp"], unit["extraAgility"] = spec["extra"]
        if "evolves_at" in spec:                                  # sem isto evolui no 20
            unit["evolveLevel"] = spec["evolves_at"]
        rows[:] = [u for u in rows if u["unitId"] != species]
        rows.insert(max(i for i, u in enumerate(rows) if 58 <= u["unitId"] < species) + 1, unit)
        if "evolved_from" in spec:
            next(u for u in rows if u["unitId"] == spec["evolved_from"])["evolvesInto"] = f"{species:02X}"
            if "evolve_level" in spec:
                next(u for u in rows if u["unitId"] == spec["evolved_from"])["evolveLevel"] = spec["evolve_level"]
        for f in doc["floors"]:
            f["entries"][:] = [e for e in f["entries"] if e["unitId"] != species]
            if spec["floors"][0] <= f["floor"] <= spec["floors"][1]:
                f["entries"].insert(0, {"unitId": species, "level": spec["level"], "likelihood": 4})

    def eggs(doc):
        row = dict(next(s for s in doc["species"] if s["id"] == 58))
        row.update(id=species, name=spec["title"], hp=spec["hp"][0], attack=spec["atk"][0], defense=spec["defence"][0], mp=spec["mp"])
        doc["species"][:] = [s for s in doc["species"] if s["id"] != species] + [row]
        for f in doc["floors"]:
            if f["choices"] is None:                              # andar sem ovos
                continue
            f["choices"][:] = [c for c in f["choices"] if c["species"] != species]
            if spec["floors"][0] <= f["floor"] <= spec["floors"][1]:
                f["choices"].append({"species": species, "weight": 3})

    def shop(doc):
        doc["eggs"][:] = [e for e in doc["eggs"] if e["id"] != species] + [{"id": species, "name": spec["title"].upper(), "sell": spec["sell"]}]

    data("unit_progression.json", units)
    if not spec.get("boss"):
        data("egg_catalog.json", eggs)
        data("monster_shop.json", shop)

    # paletas do Classic: uma entrada por linha
    p = RETAIL / "monster_palettes.json"
    raw = read(p)
    nl = ending(raw)
    entry = {"species": species, "name": name}
    for g in ("enemy", "fire", "water", "wind"):
        entry[g] = [0, *T.GENUS[g], *(T.FIXED.get(i, 0) for i in range(9, 16)), *[-1] * 48]
    entry["rgbIndices"] = []
    line = json.dumps(entry, separators=(",", ":"))
    rows = raw.split(nl)
    old = [i for i, r in enumerate(rows) if r.startswith(f'{{"species":{species},')]
    if old:
        rows[old[0]] = line + ("," if rows[old[0]].endswith(",") else "")
    else:
        last = max(i for i, r in enumerate(rows) if r.startswith('{"species":'))
        rows[last] += ","
        rows.insert(last + 1, line)
    out = nl.join(rows)
    assert json.loads(out)["entries"][-1]["rgbIndices"] == []
    if out != raw:
        keep(p)
        p.write_bytes(out.encode("utf-8"))

    # Core e nomes do atlas
    def code(p, fn):
        raw = read(p)
        s = fn(raw.replace("\r\n", "\n"))
        if s != raw.replace("\r\n", "\n"):
            keep(p)
            write(p, s, ending(raw))

    const = re.sub(r"(?<!^)(?=[A-Z])", "_", name).upper()

    def enum(s):
        if re.search(rf"\b{const}\s*=", s):
            return s
        lines = s.split("\n")
        last = max(i for i, l in enumerate(lines) if re.match(r"\s+\w+\s*= 0x3[A-F],|\s+\w+\s*= 0x[4-9]\w,", l))
        lines.insert(last + 1, f"    {const:<9} = 0x{species:02X},")
        return "\n".join(lines)

    code(CORE / "MonsterSpecies.cs", enum)
    code(CORE / "InitialStatsTable.cs", lambda s: s if f"MonsterSpecies.{const} + 1" in s else
         re.sub(r"\(int\)MonsterSpecies\.\w+ \+ 1\]", f"(int)MonsterSpecies.{const} + 1]", s, count=1))
    code(SCRIPTS / "MonsterTurnSpriteView.cs", lambda s: s if f'"{name}" =>' in s else
         re.sub(r'("Bowder" => 58,[^;]*?) _ => 0', rf'\1 "{name}" => {species}, _ => 0', s, count=1))
    code(SCRIPTS / "MonsterTurnSpriteView.Reimagined.cs", lambda s: s if f'=> "{name}",' in s else
         s.replace('            56 => "Beldo",', f'            {species} => "{name}",\n            56 => "Beldo",', 1))
    print(name, species, const, len(guid), "metas")


if __name__ == "__main__":
    main()
