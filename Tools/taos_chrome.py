"""Pele de metal polido para a Metalbee (pedido do dono: "metal reluzente").

Usado por build_taos_sprites.py quando o monstro tem "chrome" na configuracao. O modelo nao muda de forma; so a luz:
- listras amarelas: ouro polido, com o ambiente refletido em faixas (ceu claro, horizonte cortado, chao quente);
- listras pretas, cara e ferrao: aco escuro, com reflexo azulado;
- asas: as do DS, so com um brilho que corre na diagonal;
- brilhos pequenos e quase brancos onde a luz bate de frente.
"""
import numpy as np

from taos_armor import step

LUMA = np.array([.299, .587, .114])


def setup(dog, clip):
    q = dog.pose(clip, 0)
    dog.part = np.zeros(len(dog.tri))
    dog.corner_rest = q[dog.tri]
    dog.level(6)                                             # curvas lisas: o reflexo mostra cada faceta


def attach(dog, q):
    return dog.thicken(q)


def displace(dog, P, N, R, part):
    return P


def reflect(nor):
    """O que o metal devolve do ambiente (a camera olha ao longo de z)."""
    x, y = 2 * nor[..., 2] * nor[..., 0], 2 * nor[..., 2] * nor[..., 1]
    sky = .78 + .72 * step(.02, .75, y)
    ground = .16 + .55 * step(-.12, -.85, y)
    out = ground + (sky - ground) * step(-.035, .035, y)      # horizonte quase cortado: e o que le como cromado
    out = out + .85 * np.exp(-((x + .50) / .12) ** 2) * step(-.35, .25, y)
    out = out + .40 * np.exp(-((x - .72) / .09) ** 2)
    # nucleo escuro logo abaixo do horizonte: sem ele a curva parece plastico
    return out * (1 - .55 * np.exp(-((y + .22) / .16) ** 2))


def carve(attr, nor, local, hit, unit, fine):
    rgb, body = attr[..., :3].copy(), attr[..., 3].copy()
    hi, lo = rgb.max(-1), rgb.min(-1)
    gold = np.clip((hi - lo) / np.maximum(hi, .08) * 1.6 - .5, 0, 1) * step(.16, .34, hi) * hit      # listra amarela
    wing = step(.40, .55, lo) * hit
    dark = hit * (1 - np.maximum(gold, wing))
    shine = reflect(nor)[..., None]
    base = rgb
    metal = np.clip(base * (.30 + 1.0 * shine ** 1.25), 0, 1)                                                # ouro
    metal = metal + (np.clip(shine - 1.02, 0, 1) * 1.0) * (1 - metal)                                 # estoura para o claro
    steel = (np.array([.10, .12, .17]) + base * .25) * (.18 + 2.5 * shine ** 1.7)
    r = local[..., :3]
    sweep = np.exp(-(np.modf(np.abs(r[..., 0] * .9 + r[..., 1] * 1.4 + r[..., 2] * .6 + 40) / .9)[0] - .5) ** 2 / .006)
    foil = np.clip(base + .35 * sweep[..., None], 0, 1)
    out = metal * gold[..., None] + steel * dark[..., None] + foil * wing[..., None]
    half = np.array([-.26, .42, .87])
    facing = np.clip((nor * half).sum(-1), 0, 1)
    spark = np.clip(facing ** 90 * 1.8 + facing ** 24 * .38, 0, 1) * np.where(hit, 1 - .5 * wing, 0)
    out = np.clip(out, 0, 1)
    out = out + spark[..., None] * (1 - out)
    if not fine:
        body = np.where(hit, body, 0)                        # classes do Classico: as mesmas
    return np.dstack([np.where(hit[..., None], out, attr[..., :3]), body]), nor
