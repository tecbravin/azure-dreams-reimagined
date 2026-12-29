"""Extrai as 66 musicas de Tao's Adventure (DS) para OGG.

  python Tools/taos_music/export.py

Grava em ../extracted_assets/taos_adventure/music: um OGG por musica (duas voltas do loop + fade de 8 s) e
music.json (duracao e pontos exatos do loop, em segundos). Precisa de node e de ../Tools/ffmpeg-portable.
O volume entre as musicas e o do jogo: o mesmo ganho vale para todas.
"""
import hashlib, json, re, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent
WORKSPACE = HERE.parents[2]
ROM = WORKSPACE / "Tao's Adventure - Curse of the Demon Seal (USA).nds"
OUT = WORKSPACE / "extracted_assets/taos_adventure/music"
FFMPEG = next((WORKSPACE / "Tools/ffmpeg-portable").glob("*/bin/ffmpeg.exe"))
COUNT = 66
# Nomes que os criadores deram em SoundData/sound_data.def (constantes e comentarios); as outras so tem o numero.
LABELS = {"B02": "Demo de abertura (explicacao)", "B07": "Ilha selvagem", "B11": "Soul Stealer", "B14": "Loja de monstros",
          "B15": "Biblioteca", "B23": "Casa de adivinhacao", "B25": "Casa da Min-Min", "B40": "Sonho", "B45": "Dialogo A",
          "B47": "Arma proibida"}


def scenes():
    """{musica: [roteiros que a tocam]}, pelos PLAYBGM dos arquivos ScriptData/*.xsr."""
    sys.path.insert(0, str(HERE.parent))
    import extract_taos_monsters
    files = extract_taos_monsters.rom_files(ROM.read_bytes())
    named = dict(re.findall(r"#define\s+(\w+)\s+SEQ_(\w+)", files["SoundData/sound_data.def"].decode("gbk", "replace")))
    used = {}
    for path, data in files.items():
        if path.startswith("ScriptData/") and path.endswith(".xsr"):
            for cue in re.findall(rb"^\s*PLAYBGM\s+(\w+)", data, re.M):
                used.setdefault(named.get(cue.decode(), cue.decode()), set()).add(Path(path).stem)
    return {k: sorted(v) for k, v in used.items()}


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp, ThreadPoolExecutor(6) as pool:
        wav = lambda i: str(Path(tmp) / f"{i}.wav")
        songs = list(pool.map(lambda i: json.loads(subprocess.run(["node", str(HERE / "render.cjs"), str(ROM), str(i), wav(i)], capture_output=True, text=True, check=True).stdout), range(COUNT)))
        gain = 0.97 / max(s["peak"] for s in songs)
        seen, used = {}, scenes()

        def encode(s):
            name = s["name"].replace("SEQ_", "")
            subprocess.run([str(FFMPEG), "-y", "-v", "error", "-i", wav(s["id"]), "-af", f"volume={gain}", "-c:a", "libvorbis", "-q:a", "7",
                            "-metadata", f"title={name}" + (f" - {LABELS[name]}" if name in LABELS else ""), "-metadata", "album=Tao's Adventure: Curse of the Demon Seal", str(OUT / f"{name}.ogg")], check=True)
            return hashlib.md5(Path(wav(s["id"])).read_bytes()).hexdigest()

        for s, digest in zip(songs, pool.map(encode, songs)):
            s["name"] = s["name"].replace("SEQ_", "")
            s["file"] = s["name"] + ".ogg"
            s["same_as"] = seen.setdefault(digest, s["name"]) if digest in seen else None
            seen.setdefault(digest, s["name"])
            s["label"], s["used_in"] = LABELS.get(s["name"]), used.get(s["name"], [])
            s["peak"] = round(s["peak"] * gain, 3)
            for key in ("strange", "periods", "tracks"):
                s.pop(key)
    (OUT / "music.json").write_text(json.dumps({"gain": gain, "songs": songs}, indent=1), encoding="utf-8")
    print(len(songs), "musicas; ganho", round(gain, 3), "; iguais:", [(s["name"], s["same_as"]) for s in songs if s["same_as"]])


if __name__ == "__main__":
    main()
