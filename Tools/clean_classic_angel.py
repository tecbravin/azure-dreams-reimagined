"""Classic opening angel: the source frames kept most of the video's black backing. Clears the near-black area connected to the
outside (never inside the figure) from the uncompressed sheet of commit 1523dc58e. Every other pixel is unchanged."""
import io, subprocess
import numpy as np
from PIL import Image
P = 'Assets/StreamingAssets/Media/Title/AngelOpeningFrames.png'

def fill(open_, seeds, steps):
    seen = seeds & open_; stack = list(zip(*np.nonzero(seen))); h, w = open_.shape
    while stack:
        y, x = stack.pop()
        for dy, dx in steps:
            v, u = y + dy, x + dx
            if 0 <= v < h and 0 <= u < w and open_[v, u] and not seen[v, u]: seen[v, u] = True; stack.append((v, u))
    return seen

a = np.array(Image.open(io.BytesIO(subprocess.run(['git', 'show', '1523dc58e:' + P], capture_output=True, check=True).stdout)).convert('RGBA'))
clear = a[..., 3] < 8
edge = np.zeros_like(clear); edge[0] = edge[-1] = True; edge[:, 0] = edge[:, -1] = True
cross = [(1, 0), (-1, 0), (0, 1), (0, -1)]
a[fill(clear | (a[..., :3].max(2) < 28), clear | edge, cross)] = 0
body = a[..., 3] > 0  # the figures are bright: anything not touching bright skin, hair or wing is a crumb of the backing
a[~fill(body, body & (a[..., :3].max(2) > 150) & (a[..., 0] > a[..., 2] + 25), cross + [(1, 1), (1, -1), (-1, 1), (-1, -1)])] = 0
for _ in range(4):  # the dotted dark or bluish rim of the old cut-out
    gone = np.pad(a[..., 3] == 0, 1, constant_values=True)
    near = gone[:-2, 1:-1] | gone[2:, 1:-1] | gone[1:-1, :-2] | gone[1:-1, 2:]
    rgb = a[..., :3].astype(int)
    a[near & ((rgb.max(2) < 75) | (rgb[..., 2] > rgb[..., 0] + 8))] = 0
Image.fromarray(a).save(P, optimize=True)
print('cleared', round(float((a[..., 3] == 0).mean()), 3), 'of the sheet')
