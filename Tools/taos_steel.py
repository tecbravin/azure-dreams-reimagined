"""Couraca de aco para o King Madillon (pedido do dono: aparencia dura de metal).

Usado por build_taos_sprites.py quando o monstro tem "steel" na configuracao, com as mesmas funcoes de taos_armor.py
e tambem nas coordenadas do modelo em repouso (z = 1,54 no focinho e -0,99 na cauda; y = 1,42 no alto das costas):
- seis chapas curvas, cada uma por cima da seguinte, com borda grossa e rebites; aba saliente sobre as patas;
- patas em aneis de malha de aco, espinhos polidos, cara como elmo de aco azulado;
- reflexo de ambiente em vez de luz difusa: ceu claro, horizonte escuro e brilho estreito, que e o que faz ler como metal.
"""
import numpy as np

from taos_armor import step

EDGES = np.array([1.24, .92, .60, .20, -.14, -.46, -.80])
RIM = .60
STEEL = np.array([.60, .66, .76])


def setup(dog, clip):
    q = dog.pose(clip, 0)
    root = np.arange(dog.weld.max() + 1)

    def find(i):
        while root[i] != i:
            root[i] = root[root[i]]
            i = root[i]
        return i
    for t in dog.weld[dog.tri]:
        a = find(t[0])
        for other in t[1:]:
            root[find(other)] = a
    comp = np.array([find(i) for i in dog.weld])
    size = np.bincount(comp, minlength=len(root))[comp][dog.tri[:, 0]]
    dog.part = np.where(size > 100, 1.0, np.where(size > 40, 2.0, 0.0))     # tronco, patas, espinhos e garras
    dog.double = True                                            # espinhos do DS so tem um lado
    dog.corner_rest = q[dog.tri]
    dog.level(11)


def attach(dog, q):
    return q


def plates(r):
    z = r[..., 2] - .16 * (np.clip(r[..., 1], .4, 1.4) - .9)
    k = np.clip(np.searchsorted(-EDGES, -z) - 1, 0, len(EDGES) - 2)
    return k, np.clip((EDGES[k] - z) / (EDGES[k] - EDGES[k + 1]), 0, 1)


def cover(r):
    """1 na couraca, 0 na barriga e na cara."""
    front = 1.16 - .30 * step(1.15, .55, r[..., 1])
    return step(RIM - .04, RIM + .015, r[..., 1]) * step(front + .03, front - .02, r[..., 2])


def displace(dog, P, N, R, part):
    k, f = plates(R)
    c = cover(R)
    lip = .012 + .085 * f ** 2.2 + .070 * step(RIM + .20, RIM, R[..., 1])
    tuck = -.05 * step(RIM - .02, RIM - .12, R[..., 1]) * step(1.0, .8, np.abs(R[..., 2]))
    return P + N * np.where(part[:, None] == 1, c * lip + (1 - c) * tuck, 0)[..., None]


def slope(h, group, hit, unit):
    """Inclinacao do relevo na tela, sem atravessar de uma peca para outra."""
    out = []
    for ax in (1, 0):
        a, b = np.roll(h, 1, ax), np.roll(h, -1, ax)
        ok = (np.roll(group, 1, ax) == group) & (np.roll(group, -1, ax) == group) & hit
        out.append(np.where(ok, np.clip((b - a) * unit * .5, -1.1, 1.1), 0))
    return out


def reflect(nor):
    """Quanto o metal devolve do ambiente, pela direcao refletida (a camera olha ao longo de z)."""
    x, y = 2 * nor[..., 2] * nor[..., 0], 2 * nor[..., 2] * nor[..., 1]
    sky = .56 + .50 * step(.05, .90, y)
    ground = .20 + .42 * step(-.10, -.80, y)
    out = ground + (sky - ground) * step(-.05, .05, y)             # horizonte quase cortado
    out = out + .55 * np.exp(-((x + .55) / .13) ** 2) * step(-.2, .3, y)      # janela de luz a esquerda
    out = out + .22 * np.exp(-((x - .70) / .10) ** 2)                         # contraluz a direita
    return out


def carve(attr, nor, local, hit, unit, fine):
    r, part = local[..., :3], np.round(local[..., 3])
    rgb, body = attr[..., :3].copy(), attr[..., 3].copy()
    trunk, leg, spike = hit & (part == 1), hit & (part == 2), hit & (part == 0)
    blue = trunk & (rgb[..., 2] > rgb[..., 0] * 1.7) & ((r[..., 2] > .98) | (r[..., 2] < -.74))      # cara e ponta da cauda
    eye = trunk & (rgb.min(-1) > .30) & (r[..., 2] > 1.12) & (r[..., 1] < 1.05) & ~blue
    c = np.where(trunk & ~blue & ~eye, cover(r), 0)
    k, f = plates(r)
    shell, under = c > .5, trunk & (c <= .5) & ~blue & ~eye
    around = np.arctan2(r[..., 0], r[..., 1] - .70) * .62
    tint = np.ones(hit.shape)
    h = np.zeros(hit.shape)

    steel = hit & ~blue & ~eye
    rgb[steel] = STEEL
    rgb[spike] = STEEL * 1.06
    rgb[under] = STEEL * .42
    tint *= 1 - c * .62 * step(.16, 0, f) * (k > 0)                           # sombra da chapa da frente
    tint *= 1 + c * .45 * step(.88, .97, f)                                   # canto vivo, polido
    if fine:
        h += c * .075 * f ** 2.2
        h -= c * .030 * step(.80, .84, f) * step(.90, .86, f)                 # vinco antes da borda
        # rebites: um arco por chapa
        gap = .150
        length = (EDGES[k] - EDGES[k + 1])
        near = np.hypot((around / gap - np.round(around / gap)) * gap, (f - .60) * length)
        dome = np.sqrt(np.clip(1 - (near / .030) ** 2, 0, 1))
        h += c * .034 * dome
        tint *= 1 - c * .55 * step(.046, .032, near) * (near > .030)
        # patas em aneis de malha
        ring = np.modf(np.abs(r[..., 1] + 3) / .085)[0]
        h += leg * .022 * np.sin(np.pi * ring) ** .7
        tint *= 1 - leg * .45 * step(.16, 0, np.minimum(ring, 1 - ring))
        # escovado do aco e riscos
        grain = np.modf(np.abs(np.sin(np.floor(r[..., 2] / .006) * 12.99) * 43758.5))[0]
        tint *= 1 - (shell | leg) * .10 * (grain - .5)
        scratch = np.abs(np.sin(r[..., 2] * 9.1 + around * 5.3 + 1.3 * np.sin(around * 3.1)))
        tint *= 1 + shell * .28 * (scratch < .006)
        # viseira do elmo: aresta no meio da cara
        ridge = np.abs(r[..., 0])
        h += blue * .040 * np.clip(1 - ridge / .10, 0, 1)
        gx, gy = slope(h, np.where(hit, part, -1), hit, unit)
        nor = nor.copy()
        nor[..., 0] -= gx
        nor[..., 1] += gy
        nor /= np.maximum(np.linalg.norm(nor, axis=-1, keepdims=True), 1e-9)
    shine = reflect(nor)
    amount = np.where(eye, 0, np.where(under, .55, np.where(blue, .80, 1.0)))
    tint = tint * (1 + (shine - 1) * amount)
    rgb = np.clip(rgb * tint[..., None], 0, 1)
    half = np.array([-.26, .42, .87])
    spark = np.clip((nor * half).sum(-1), 0, 1) ** 90 * np.where(hit & ~under & ~eye, .85, 0)
    rgb = rgb + spark[..., None] * (1 - rgb)
    if fine:
        body = np.where(steel, 1.0, np.where(blue | eye, 0.0, body))
    else:
        body = np.where(steel, 0, body)                       # classe BODY: todo o aco segue o genero
    return np.dstack([rgb, body]), np.where(hit[..., None], nor, 0)
