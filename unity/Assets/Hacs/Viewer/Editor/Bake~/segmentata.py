# The lorica segmentata's tile drawn again, procedurally (Fable review 1, B #7: the cuirass read as a quilted shiny blob; reference-images
# armour/roman-armour roman-legionaries-segmented-armour-pair-01; Bishop's Corbridge/Kalkriese types): girth hoops, each lapping over the
# one below it at its lower edge, a dark gap line in the lip's shadow, two brass rivets a hoop. The tile is 0.18 m round by 0.156 m up
# (detailmaps.js segmentata), three hoops a tile: about 5 cm a hoop, six or seven down a man's torso.
#   python3 unity/Assets/Hacs/Viewer/Editor/Bake~/segmentata.py     rewrites Resources/Armour/tile-segmentata-{albedo,normal,orm}.png
#                                                                     and its mean in tiles.json (the .meta files are kept)
# The maps as the armour tiles have them (Hacs/Armour mode 2): albedo RGB (sRGB) with A the gilt mask (the kit's gold on the rivets);
# normal RGB (linear, x right, y up the body, z out; A the second mask, none here); ORM (occlusion, roughness, metalness). Deterministic.
import json, os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, '..', '..', 'Resources', 'Armour'))
N, HOOPS = 512, 3
rng = np.random.default_rng(7)

y = (np.arange(N) + 0.5) / N  # down the image = down the body (row 0 the tile's top)
x = (np.arange(N) + 0.5) / N
t = (y * HOOPS) % 1.0          # 0 at a hoop's top (tucked under the lip above), 1 at its own lip

# the hoop's height off the body: rising gently down to its lip, the lip rolled under; the next hoop starts low
h = 0.25 + 0.55 * t
roll = np.clip((t - 0.86) / 0.14, 0, 1)
h = h - 0.6 * roll ** 2
H = np.repeat(h[:, None], N, axis=1)

# the rivets: two a hoop, a third of the way down it, at a quarter and three quarters round
rivet = np.zeros((N, N))
for band in range(HOOPS):
    cy = (band + 0.42) / HOOPS
    for cx in (0.25, 0.75):
        d = np.sqrt(((x[None, :] - cx) * 1.0) ** 2 + ((y[:, None] - cy) * 0.156 / 0.18) ** 2) * 0.18
        rivet = np.maximum(rivet, np.clip(1 - (d / 0.0042) ** 2, 0, 1))
H = H + 0.35 * np.sqrt(rivet)

# a little hammered unevenness, low frequency
noise = rng.normal(0, 1, (N // 16, N // 16))
noise = np.array(Image.fromarray(noise.astype(np.float32)).resize((N, N), Image.BICUBIC))
H = H + 0.01 * noise

# normals from the height field: metres of height per tile unit, the step at each hoop's top (where the next starts) taken as the edge
scale_y = 0.156 / 0.004 * 0.06   # strength: a hoop's 4 mm of relief over its 5 cm
dy = np.roll(H, -1, axis=0) - np.roll(H, 1, axis=0)
dx = np.roll(H, -1, axis=1) - np.roll(H, 1, axis=1)
# (the drop from one lip to the next hoop's top is a cliff: kept, but not as one steep row; spread over the shadowed gap)
nx = -dx * N / 2 * 0.06
ny = dy * N / 2 * 0.06 * (0.156 / 0.18)   # image down is body down: a height rising down tilts the face up
nz = np.ones_like(H)
L = np.sqrt(nx ** 2 + ny ** 2 + nz ** 2)
nx, ny, nz = nx / L, ny / L, nz / L

# the gap: just under each lip, in its shadow
gap = np.clip(1 - t / 0.07, 0, 1) ** 1.5
G = np.repeat(gap[:, None], N, axis=1)
lip = np.repeat(np.clip((t - 0.9) / 0.1, 0, 1)[:, None], N, axis=1)

steel = 0.80 + 0.012 * noise
albedo = steel * (1 - 0.72 * G) * (1 - 0.15 * lip)
albedo = np.clip(albedo, 0, 1)
gold = np.clip(rivet * 1.6, 0, 1)
A = np.stack([albedo, albedo * 0.995, albedo * 0.985, gold], -1)
Nm = np.stack([nx * 0.5 + 0.5, ny * 0.5 + 0.5, nz * 0.5 + 0.5, np.zeros_like(nx)], -1)
occ = 1 - 0.6 * G - 0.15 * lip
rough = 0.42 + 0.025 * noise + 0.2 * G
orm = np.stack([np.clip(occ, 0, 1), np.clip(rough, 0, 1), np.full_like(occ, 0.99)], -1)

def save(a, name):
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name), optimize=True)

save(A, 'tile-segmentata-albedo.png')
save(Nm, 'tile-segmentata-normal.png')
save(np.array(Image.fromarray((orm * 255 + 0.5).astype(np.uint8)).resize((256, 256), Image.BILINEAR)) / 255.0, 'tile-segmentata-orm.png')
info_path = os.path.join(OUT, 'tiles.json')
info = json.load(open(info_path))
info['tiles']['segmentata']['mean'] = [round(float(A[..., k].mean()), 4) for k in range(3)]
open(info_path, 'w').write(json.dumps(info, separators=(',', ':')) + '\n')
print('segmentata', info['tiles']['segmentata'])
