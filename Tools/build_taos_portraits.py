"""Retratos (ficha) e ilustracoes (livro da Weedy) dos monstros de Tao's Adventure.

  python Tools/build_taos_portraits.py [Nome ...] [--install]

Ficha: o retrato desenhado do DS (Tools/extract_taos_portraits.py), nas cores dos tres generos do jogo: o corpo e
separado pelas mesmas regras das folhas (build_taos_sprites.classes) e segue as rampas de genero de la. Redesigned
parte do desenho de 75 px ampliado; Classic usa o de 32 px como esta no cartucho. Cinco monstros nao tem retrato no
DS e ficam com o do modelo. Livro: uma imagem para os dois estilos, como as originais do livro: "foto" em tom unico
de 720x720 com o monstro de corpo inteiro numa sala da torre (a ROM nao tem desenho grande de monstro).
Saida em ArtExperiments/TaosPortraits (sheet.png = todos).
"""
import shutil
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from PIL import Image, ImageFilter

import build_taos_sprites as B
from inspect_taos_monster import UPSCAYL

DS = B.PROJECT.parent / "extracted_assets/taos_adventure/portraits"
OUT = B.PROJECT / "ArtExperiments/TaosPortraits"
GENERA = ("fire", "water", "wind")


def drawing(name, size):
    """Retrato do DS, ou None. O de 75 px so tem desenho nas 67 linhas de cima."""
    path = DS / size / f"0{B.MONSTERS[name]['folder'][:2]}.png"
    if not path.exists():
        return None
    img = Image.open(path).convert("RGBA")
    return img.crop((0, 0, img.width, img.getchannel("A").getbbox()[3]))


def body_mask(rgba, name):
    """Quanto cada pixel do desenho e corpo (muda com o genero)."""
    B.configure(name)
    kept = {k: B.CFG.pop(k) for k in ("regions", "fixed_box") if k in B.CFG}   # posicoes na textura, nao no desenho
    body, _ = B.classes(rgba)
    B.CFG.update(kept)
    r, b = rgba[..., 0], rgba[..., 2]
    if name == "Madillon":                                # cara roxa
        body = np.where(b > r * .8, 0, body)
    if name == "KingMadillon":                            # cara azul
        body = np.where((b > r * 1.35) & (b > .3), 0, body)
    if name == "Gecola":                                  # pintas do mesmo roxo, mais claras; o chifre e azulado
        g = rgba[..., 1]
        body = np.maximum(body, ((r > g * 1.2) & (b > g * 1.2) & (r > b * .8)).astype(float))
    return body


def recolor(rgba, body, name, genus):
    """A luminancia do corpo, do escuro ao claro do desenho, corre pela rampa do genero."""
    luma = rgba[..., :3] @ B.LUMA
    inside = (body > .5) & (rgba[..., 3] > .9)
    lo, hi = np.percentile(luma[inside], [2, 98])
    ramp = np.array([B.rgb(c) for c in B.MONSTERS[name]["genus"][genus][::-1]]) / 255
    t = np.clip((luma - lo) / (hi - lo), 0, 1)
    dark = np.clip(luma / max(lo, 1e-3), 0, 1)[..., None]  # tracos mais escuros que o corpo continuam escuros
    new = np.stack([np.interp(t, np.linspace(0, 1, len(ramp)), ramp[:, c]) for c in range(3)], -1) * dark
    out = rgba.copy()
    out[..., :3] = rgba[..., :3] * (1 - body[..., None]) + new * body[..., None]
    return out


def upscale(img, stem):
    """4x com o mesmo ampliador das texturas; a cor se estende sob o transparente e o contorno e ampliado a parte."""
    a = np.asarray(img).copy()
    solid, colour = a[..., 3] > 0, a[..., :3].astype(float)
    known = solid.copy()
    while not known.all():
        near = np.zeros_like(colour)
        count = np.zeros(known.shape)
        for axis, step in ((0, 1), (0, -1), (1, 1), (1, -1)):
            k = np.roll(known, step, axis)
            c = np.roll(colour, step, axis)
            edge = [slice(None)] * 2
            edge[axis] = 0 if step == 1 else -1
            k[tuple(edge)] = False
            near += c * k[..., None]
            count += k
        fill = ~known & (count > 0)
        colour[fill] = near[fill] / count[fill][:, None]
        known |= fill
    source, big = OUT / f"{stem}_in.png", OUT / f"{stem}_4x.png"
    Image.fromarray(colour.round().astype(np.uint8)).save(source)
    subprocess.run([str(UPSCAYL / "bin/upscayl-bin.exe"), "-i", str(source), "-o", str(big),
                    "-m", str(UPSCAYL / "models"), "-n", "digital-art-4x", "-s", "4"], capture_output=True, check=True)
    rgb = np.asarray(Image.open(big).convert("RGB")) / 255.0
    source.unlink()
    big.unlink()
    alpha = Image.fromarray(np.pad(solid * 255, 1, mode="edge").astype(np.uint8))
    alpha = alpha.resize(((img.width + 2) * 4, (img.height + 2) * 4), Image.BICUBIC)
    alpha = np.asarray(alpha, float)[4:-4, 4:-4] / 255
    return np.dstack([rgb, np.clip((alpha - .5) * 2.5 + .5, 0, 1)])


def square(rgba, size):
    """Encaixa na base de um quadrado."""
    h = round(rgba.shape[0] * size / rgba.shape[1])
    planes = np.dstack([rgba[..., :3] * rgba[..., 3:], rgba[..., 3]])
    if h != rgba.shape[0]:
        planes = np.dstack([np.asarray(Image.fromarray(planes[..., c].astype(np.float32)).resize((size, h), Image.LANCZOS))
                            for c in range(4)]).clip(0, 1)
    out = np.zeros((size, size, 4))
    out[size - h:] = np.dstack([planes[..., :3] / np.maximum(planes[..., 3:], 1e-3), planes[..., 3]])
    return B.to_image(out)


def status(name):
    low = name.lower()
    source = drawing(name, "75")
    if source is None:
        return False
    art = upscale(source, low)
    small = np.asarray(drawing(name, "32")) / 255.0
    for genus in GENERA:
        square(recolor(art, body_mask(art, name), name, genus), 256).save(OUT / f"portrait_{low}_{genus}.png")
        square(recolor(small, body_mask(small, name), name, genus), 32).save(OUT / f"portrait_{low}_{genus}_classic.png")
    return True


# Escuro -> claro. Fogo castanho, agua azulada, vento oliva; 7 = sem genero proprio.
TONES = {1: [(24, 4, 6), (120, 74, 44), (198, 158, 112), (255, 246, 224)],
         2: [(10, 6, 14), (78, 82, 100), (146, 158, 176), (242, 250, 255)],
         4: [(10, 12, 6), (92, 88, 48), (172, 162, 112), (252, 252, 232)],
         7: [(18, 4, 12), (92, 64, 74), (164, 140, 142), (252, 244, 240)]}

ELEMENTS = {1: "Bowder Madillon KingMadillon Agoil Demoroid Gundagal Leostar Gecola Holip".split(),
            2: "Croakkel Capran Louie Unigon Dynamon Meturtle".split(),
            4: "Hootkun Howhoot Metalbee Bloody Heelan Gonphanto Missure TiWu".split(), 7: ["DoguraChaos"]}


def stone(atlas, box, size):
    img = Image.open(B.RES / f"Reimagined/Tower/Retail/{atlas}.png").convert("L").crop(box).resize(size, Image.LANCZOS)
    a = np.asarray(img, float) / 255
    return (a - a.mean()) / max(a.std(), .05)


def room(size, horizon, seed):
    """Sala da torre em tons de cinza: piso em perspectiva, parede ao fundo fora de foco e luz vinda de cima."""
    rng = np.random.default_rng(seed)
    floor = stone("tiles_t1", (258, 2, 446, 190), (256, 256))
    wall = stone("tiles_t2", (386, 836, 446, 950), (256, 384))
    y, x = np.mgrid[0:size, 0:size] / size
    depth = 1 / np.maximum(y - horizon + .05, 1e-3)
    u, v = (x - .5) * depth * .55 + 40.5, depth * .42 + rng.random() * 4
    tile = floor[(v % 1 * 255).astype(int), (u % 1 * 255).astype(int)]
    seam = np.minimum(np.minimum(u % 1, 1 - u % 1), np.minimum(v % 1, 1 - v % 1))
    near = np.clip((y - horizon) / (1 - horizon), 0, 1)
    ground = (.40 + .10 * tile * near ** .5) * np.where(seam < .02, .55, 1) + .16 * (1 - near)
    wu, wv = x * 2.4 + rng.random(), y * 2.0
    back = .30 + .07 * wall[(wv % 1 * 383).astype(int), (wu % 1 * 255).astype(int)]
    out = np.where(y > horizon, ground, back)
    side = rng.choice([.22, .78])
    glow = np.exp(-(((x - side) / .40) ** 2 + ((y - .16) / .42) ** 2))
    beam = np.exp(-((x - side - (y - .1) * (.5 - side) * 1.1) / (.06 + .16 * y)) ** 2) * np.clip(1.1 - y, 0, 1)
    out = np.clip(out * (.62 + .9 * glow) + .26 * glow + .16 * beam, 0, 1)
    soft = Image.fromarray((out * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(size / 170))
    soft = np.asarray(soft, float) / 255
    return out * near + soft * (1 - near)


def book(name):
    """Pagina do livro da Weedy: 720x720, tom unico (cabe em 256 cores sem perda)."""
    B.configure(name)
    B._DOG = B._TEX = None                                # o processo serve varios monstros
    dog, tex = B.setup()
    element = next(e for e, names in ELEMENTS.items() if name in names)
    size, samples, horizon, feet = 720, 3, .56, .86
    full = size * samples
    hover = bool(B.CFG.get("hover"))
    turn = B.rotation(B.CFG["portrait"]["yaw"], 14)
    P, N, U = dog.surface(dog.pose(B.FRAMES[0][1], 0), True)
    flat = (P.reshape(-1, 3) - [0, 0, B.CENTRE_Z]) @ turn.T
    lo, hi = flat[:, :2].min(0), flat[:, :2].max(0)
    unit = full * min(.80 / (hi[0] - lo[0]), .72 / (hi[1] - lo[1]))
    base = feet - (.12 if hover else 0)
    origin = (full / 2 - (lo[0] + hi[0]) / 2 * unit, full * base + lo[1] * unit)
    a, no, d, h = B.raster(dog, P, N, U, turn, unit, full, origin, tex[1], False)
    col, alpha, _ = B.paint(a, no, d, h, 1, 5)
    s = B.shrink(np.dstack([col * alpha[..., None], alpha]), samples)
    luma, alpha = s[..., :3] @ B.LUMA, s[..., 3]
    low, high = np.percentile(luma[alpha > .9], [2, 99])  # contraste de foto: usa a escala toda
    luma = np.clip((luma - low * alpha) / (high - low), 0, 1) ** .85 * .92 + .04 * alpha
    out = room(size, horizon, B.SPECIES)
    y, x = np.mgrid[0:size, 0:size] / size
    half = (hi[0] - lo[0]) * unit / full / 2
    shadow = np.exp(-(((x - .5) / (half * (.8 if hover else .92))) ** 4 + ((y - feet + .03) / (.05 if hover else .075)) ** 2))
    out = out * (1 - (.55 if hover else .78) * shadow) * (1 - alpha) + luma
    out += np.random.default_rng(B.SPECIES).normal(0, .012, out.shape)
    out *= 1 - .55 * np.clip(np.hypot(x - .5, y - .5) * 1.5 - .45, 0, 1)
    ramp = np.array(TONES[element])
    table = np.stack([np.interp(np.arange(256), [0, 85, 170, 255], ramp[:, c]) for c in range(3)], 1).round().astype(np.uint8)
    page = Image.fromarray((np.clip(out, 0, 1) * 255).round().astype(np.uint8), "L").convert("P")
    page.putpalette(table.tobytes())
    page.save(OUT / f"book_{name.lower()}.png", optimize=True)


def one(name):
    drawn = status(name)
    book(name)
    return name, drawn


def install(name, drawn):
    low, assets = name.lower(), B.PROJECT / "Assets"
    copies = [(f"book_{low}.png", assets / f"StreamingAssets/Media/Portraits/Book/taos_{low}.png")]
    for g in GENERA if drawn else ():
        copies += [(f"portrait_{low}_{g}.png", B.RES / f"Reimagined/Tower/StatusPortraits/portrait_{low}_{g}.png"),
                   (f"portrait_{low}_{g}_classic.png",
                    assets / f"AzureDreams/Sprites/Portraits/ADStateDisplay/portrait_{low}_{g}.png")]
    for source, target in copies:
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(OUT / source, target)


def main():
    names = [a for a in sys.argv[1:] if not a.startswith("--")] or list(B.MONSTERS)
    OUT.mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor(6) as pool:
        done = dict(pool.map(one, names))
    cell = 128
    sheet = Image.new("RGBA", (2 * 8 * cell, -(-len(names) // 2) * cell), (84, 88, 100, 255))
    for i, name in enumerate(names):
        low, x, y = name.lower(), i % 2 * 8 * cell, i // 2 * cell
        files = [f"book_{low}"]
        if done[name]:
            files += [f"portrait_{low}_{g}{c}" for c in ("", "_classic") for g in GENERA]
        for k, f in enumerate(files):
            img = Image.open(OUT / f"{f}.png").convert("RGBA")
            img = img.resize((cell - 4, cell - 4), Image.NEAREST if img.width < 128 else Image.LANCZOS)
            sheet.alpha_composite(img, (x + k * cell, y))
    sheet.convert("RGB").save(OUT / "sheet.png")
    if "--install" in sys.argv:
        for name, drawn in done.items():
            install(name, drawn)
    print(len(done), "monstros;", sum(done.values()), "com retrato do DS")


if __name__ == "__main__":
    main()
