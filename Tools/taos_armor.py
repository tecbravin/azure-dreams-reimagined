"""Carapaca de tatu para o Madillon (pedido do dono: o modelo do DS, alisado, parecia um verme).

Usado por build_taos_sprites.py quando o monstro tem "armor" na configuracao. Trabalha nas coordenadas do modelo em
repouso, que acompanham o animal em qualquer pose:
- escudo no ombro, quatro cintas e escudo na garupa, cada placa por cima da seguinte (degrau na silhueta);
- borda da casca saliente sobre as patas, barriga recolhida e escura;
- placas osseas em relevo (sextavadas nos escudos, em tijolo nas cintas, miudas nas patas e no alto da cabeca);
- orelhas e cauda comprida com aneis.
Medidas em unidades do modelo: z = 1,33 no focinho e -0,89 na ponta da cauda; y = 1,08 no alto das costas.
"""
import sys

import numpy as np

NECK, EDGES, TAIL = .80, [.80, .36, .225, .09, -.045, -.18, -.60], -.60
RIM = .50                                                # altura da borda da casca
SHELL = np.array([.93, .67, .22])
LOW = np.array([.70, .42, .12])


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def setup(dog, clip):
    """Separa o tronco das patas e espinhos, acrescenta orelhas e guarda o repouso por canto."""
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
    tip = int(np.argmin(q[:, 2]))
    trunk = comp == comp[tip]
    dog.part = np.where(trunk[dog.tri[:, 0]], 1.0, 0.0)
    leg = np.array([(comp == c).sum() > 40 for c in comp])
    dog.part[(dog.part == 0) & leg[dog.tri[:, 0]]] = 2           # 0 = espinhos
    dog.tip = np.nonzero(dog.weld == dog.weld[tip])[0]
    dog.ring = np.nonzero(trunk & (np.abs(q[:, 2] + .71) < .03))[0]
    # Orelhas: folhas curtas e grossas presas a um triangulo do alto da cabeca.
    centre = q[dog.tri].mean(1)
    dog.ears, base, tris, uvs = [], len(q), [], []
    for side in (-1, 1):
        want = np.array([side * .13, .80, .93])
        host = min(np.nonzero(dog.part == 1)[0], key=lambda k: ((centre[k] - want) ** 2).sum())
        shape = np.array([[-.055, 0, .035], [.055, 0, .035], [.06, .12, -.01], [0, .25, -.05], [-.06, .12, -.01],
                          [0, .02, -.045], [0, .13, -.075]]) * [1, 1, 1]
        lean = .35 * side
        shape = np.stack([shape[:, 0] + shape[:, 1] * lean, shape[:, 1], shape[:, 2] - shape[:, 1] * .35], 1)
        world = shape + [want[0], want[1] - .03, want[2]]
        o, m = frame(q[dog.tri[host]])
        dog.ears.append((host, (world - o) @ np.linalg.inv(m).T))
        tris += [[base + i for i in t] for t in ((0, 1, 2), (0, 2, 4), (4, 2, 3), (1, 5, 6), (1, 6, 2), (2, 6, 3), (5, 0, 4), (5, 4, 6), (6, 4, 3))]
        base += len(shape)
        uvs += [[.90, .72]] * len(shape)
    dog.tri = np.concatenate([dog.tri, np.array(tris)])
    dog.part = np.r_[dog.part, np.full(len(tris), 3.0)]
    dog.corner_uv = np.concatenate([dog.corner_uv, np.array(uvs)[np.array(tris) - len(q)]])
    dog.weld = np.r_[dog.weld, dog.weld.max() + 1 + np.arange(len(uvs))]
    dog.double = True                                            # orelhas finas: dos dois lados
    dog.armor = sys.modules[__name__]
    dog.corner_rest = dog.pose(clip, 0)[dog.tri]
    dog.level(11)


def frame(p):
    a, b = p[1] - p[0], p[2] - p[0]
    n = np.cross(a, b)
    return p[0], np.stack([a, b, n / np.sqrt(np.linalg.norm(n) + 1e-12)], 1)


def attach(dog, q):
    """Cauda mais longa e orelhas, em qualquer pose."""
    q = q.copy()
    q[dog.tip] += (q[dog.tip] - q[dog.ring].mean(0)) * 1.5
    out = [q]
    for host, local in dog.ears:
        o, m = frame(q[dog.tri[host]])
        out.append(local @ m.T + o)
    return np.concatenate(out)


def plates(r):
    """(placa, posicao 0 frente..1 tras, no escudo?) pela coordenada de repouso."""
    z = r[..., 2] - .10 * (np.clip(r[..., 1], .3, 1.1) - .7)     # cintas levemente inclinadas
    k = np.clip(np.searchsorted(-np.array(EDGES), -z) - 1, 0, len(EDGES) - 2)
    front, back = np.array(EDGES)[k], np.array(EDGES)[k + 1]
    return k, np.clip((front - z) / (front - back), 0, 1), (k == 0) | (k == len(EDGES) - 2)


def cover(r):
    """1 na casca, 0 na barriga, no pescoco e na cauda."""
    return step(RIM - .035, RIM + .015, r[..., 1]) * step(TAIL - .02, TAIL + .03, r[..., 2]) * step(NECK + .04, NECK - .01, r[..., 2])


def displace(dog, P, N, R, part):
    """Degraus das placas e borda saliente, na propria malha (aparecem na silhueta)."""
    k, f, shield = plates(R)
    c = cover(R)
    lip = np.where(shield, .020, .0) + .052 * f ** 1.6
    lip = lip + np.where(k == 0, .035 * step(.16, 0, f), 0)                   # gola sobre a cabeca
    lip = lip + .060 * step(RIM + .16, RIM, R[..., 1])                       # aba sobre as patas
    tail = step(TAIL + .02, TAIL - .03, R[..., 2]) * .012
    tuck = -.05 * step(RIM - .02, RIM - .10, R[..., 1]) * step(.80, .60, np.abs(R[..., 2]))
    h = np.where(part[:, None] == 1, c * lip + (1 - c) * (tuck + tail), 0)
    return P + N * h[..., None]


def hexes(a, b, size):
    """(distancia a borda 0..1, numero da celula) de uma malha sextavada."""
    x, y = a / size, b / size / .8660254
    row = np.round(y)
    best = None
    for dr in (-1, 0, 1):
        r = row + dr
        col = np.round(x - .5 * (r % 2)) + .5 * (r % 2)
        for dc in (-1, 0, 1):
            d = np.hypot(x - col - dc, (y - r) * .8660254)
            ident = (col + dc) * 12.9898 + r * 78.233
            if best is None:
                best = [d, np.full_like(d, 9.0), ident]
            else:
                near = d < best[0]
                best = [np.where(near, d, best[0]), np.where(near, best[0], np.where(d < best[1], np.where(d > best[0] + 1e-9, d, best[1]), best[1])),
                        np.where(near, ident, best[2])]
    return np.clip((best[1] - best[0]) * 1.0, 0, 1), np.modf(np.abs(np.sin(best[2]) * 43758.5453))[0]


def carve(attr, nor, local, hit, unit, fine):
    """Relevo e cor por pixel. unit = pixels por unidade do modelo; fine = False no Clássico (so o que se le pequeno)."""
    r, part = local[..., :3], np.round(local[..., 3])
    rgb, body = attr[..., :3].copy(), attr[..., 3].copy()
    trunk, leg, ear = hit & (part == 1), hit & (part == 2), hit & (part == 3)
    yellow = body > .5
    c = np.where(trunk, cover(r), 0)
    k, f, shield = plates(r)
    around = np.arctan2(r[..., 0], r[..., 1] - .45) * .50
    along = r[..., 2]
    h, tint = np.zeros(hit.shape), np.ones(hit.shape)

    # casca
    col = LOW + (SHELL - LOW) * step(RIM - .02, .95, r[..., 1])[..., None]
    if fine:
        edge, ident = hexes(around, along, .125)
        brick = around / .085 + .5 * (k % 2)
        cell = np.abs(brick - np.round(brick)) * 2                            # 1 na junta
        joint = np.where(shield, step(0, .20, edge), step(1, .80, cell))
        jitter = np.where(shield, ident, np.modf(np.abs(np.sin(np.round(brick) * 7.7 + k * 3.1) * 999))[0])
        h += c * (.016 * joint + .05 * f ** 1.6)
        tint *= 1 - c * (.42 * (1 - joint) + .10 * (jitter - .5))
    tint *= 1 - c * .50 * step(.13, .0, f) * (k > 0)                          # sombra da placa da frente
    tint *= 1 + c * .20 * step(.82, .97, f)                                   # borda gasta, mais clara
    shell = c > .5
    rgb[shell] = col[shell]
    body[shell] = 1 if fine else body[shell]
    # barriga
    under = trunk & ~shell & yellow & (r[..., 1] < RIM + .02) & (r[..., 2] < NECK) & (r[..., 2] > TAIL)
    rgb[under] = LOW * .62
    # cauda em aneis
    tail = trunk & (r[..., 2] <= TAIL)
    ring = np.modf(np.abs(r[..., 2] + .6) / .062)[0]
    h += tail * .018 * ring
    tint *= 1 - tail * .40 * step(.2, 0, ring)
    if fine:
        # patas: escamas miudas; cabeca: escudo de escamas, menos os olhos
        e2, i2 = hexes(r[..., 2] + r[..., 0] * .6, r[..., 1], .062)
        h += leg * .007 * step(0, .3, e2)
        tint *= 1 - leg * .24 * step(.24, 0, e2)
        skull = trunk & (r[..., 2] > NECK) & (rgb[..., 2] > rgb[..., 0] * .8) & (rgb.max(-1) > .25)
        e3, i3 = hexes(np.arctan2(r[..., 0], r[..., 1] - .45) * .3, along, .085)
        h += skull * .010 * step(0, .25, e3)
        tint *= 1 - skull * (.26 * step(.2, 0, e3) + .08 * (i3 - .5))
        # relevo: inclina a normal pela altura, medida na tela
        group = np.where(hit, part, -1)
        gx, gy = np.zeros(hit.shape), np.zeros(hit.shape)
        for g, ax in ((gx, 1), (gy, 0)):
            a, b = np.roll(h, 1, ax), np.roll(h, -1, ax)
            ok = (np.roll(group, 1, ax) == group) & (np.roll(group, -1, ax) == group) & hit
            g[ok] = np.clip((b - a)[ok] * unit * .5, -.9, .9)
        nor = nor.copy()
        nor[..., 0] -= gx
        nor[..., 1] += gy
        nor /= np.maximum(np.linalg.norm(nor, axis=-1, keepdims=True), 1e-9)
        inner = ear & (nor[..., 2] > .55)
        tint[inner] *= .72
    rgb = np.clip(rgb * tint[..., None], 0, 1)
    return np.dstack([rgb, body]), np.where(hit[..., None], nor, 0)
