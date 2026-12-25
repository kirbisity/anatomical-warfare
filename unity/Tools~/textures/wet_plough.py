"""A fresh plough soaked by a night's rain (Agincourt's field), made here and not scanned: our own, no licence but the game's.

The scan it replaces (Poly Haven's farm_furrows) is seven unbroken light and dark stripes, and close up a field of it read
as boards. Here the plough has turned the clay over in slices a foot and more wide that waver, break and slump: each slice a
steep shining face and a crumbled back, torn into clods from a fist to a loaf, rain lying dark and smooth in what is low.
A tile is 4.5 m, eleven slices, and repeats both ways (every noise in it is periodic).

  python wet_plough.py OUT_DIR      writes wet_plough_{diff,nor_gl,arm}_2k.jpg (arm: occlusion, roughness, metal)
"""
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree

N, TILE, SLICES = 2048, 4.5, 11
rng = np.random.default_rng(1415)
v, u = np.meshgrid(np.arange(N) / N, np.arange(N) / N, indexing="ij")   # v across the furrows, u along them


def noise(across, along, power=1.0):
    """Periodic noise in -1..1, its lumps `across` by `along` metres."""
    fy, fx = np.fft.fftfreq(N) * N, np.fft.rfftfreq(N) * N
    r = np.sqrt((fy[:, None] * across / TILE) ** 2 + (fx[None, :] * along / TILE) ** 2)
    spectrum = np.exp(-0.5 * (r ** 2) * 2.0 ** power) * np.exp(2j * np.pi * rng.random((N, N // 2 + 1)))
    spectrum[0, 0] = 0
    field = np.fft.irfft2(spectrum, s=(N, N))
    return field / np.abs(field).max()


def clods(size, share, long=1.35):
    """Lumps of earth of about `size` m, a `share` of the places holding one: 0 between them, to 1 on top."""
    count = int((TILE / size) ** 2 / long)
    at = rng.random((count, 2))
    keep = rng.random(count) < share
    big = 0.55 + 0.6 * rng.random(count)
    scale = np.array([1.0, 1.0 / long])
    tree = cKDTree(at * scale % scale, boxsize=scale)
    bent = np.stack([(v + 0.10 * size / TILE * warp_a) % 1, (u + 0.10 * size / TILE * warp_b) % 1], -1)
    far, which = tree.query(bent.reshape(-1, 2) * scale % scale, k=2, workers=-1)
    r = far[:, 0].reshape(N, N) * TILE / (size * 0.62)
    edge = ((far[:, 1] - far[:, 0]) * TILE / size).reshape(N, N)
    who = which[:, 0].reshape(N, N)
    dome = np.sqrt(np.clip(1 - (r / big[who]) ** 2, 0, 1)) * np.clip(edge * 5, 0, 1)
    return dome * keep[who] * big[who], who, keep


warp_a, warp_b = noise(0.03, 0.03) * 2.2, noise(0.03, 0.03) * 2.2
# the slices: each wavers along its way, leans over its neighbour, and is broken off in lengths
waver = 0.11 * noise(0.6, 0.9) + 0.045 * noise(0.22, 0.3) + 0.014 * noise(0.07, 0.09)
across = v * SLICES + waver * SLICES / TILE * 1.6
row, t = np.floor(across).astype(int) % SLICES, across - np.floor(across)
back, face = np.clip(t / 0.72, 0, 1), np.clip((1 - t) / 0.28, 0, 1)
slice_ = np.minimum(back ** 0.8, face ** 1.1)
own = 0.75 + 0.5 * rng.random(SLICES)[row]
standing = np.clip(0.5 + 1.15 * noise(0.3, 0.5), 0.0, 1.05)
height = 0.085 * slice_ * own * standing + 0.03 * noise(0.9, 1.4)
for size, share, high in ((0.24, 0.4, 0.06), (0.13, 0.45, 0.036), (0.065, 0.45, 0.015), (0.03, 0.4, 0.006)):
    lump, who, keep = clods(size, share)
    height += high * lump * (0.45 + 0.55 * standing)
height += 0.007 * noise(0.03, 0.04) + 0.0022 * noise(0.01, 0.012) + 0.0008 * noise(0.004, 0.004)

# what is low holds the wet; what stands up is washed paler
low = gaussian_filter(height, 90, mode="wrap")
stands = np.clip((height - low) / 0.05, -1, 1)
wet = np.clip(0.5 - 0.62 * stands + 0.3 * noise(0.5, 0.8), 0, 1)
hollow = np.clip((gaussian_filter(height, 9, mode="wrap") - height) / 0.012, 0, 1)
occlusion = np.clip(1 - 0.42 * hollow - 0.3 * np.clip(-stands, 0, 1), 0.4, 1)
dark, pale = np.array([56, 44, 34.0]), np.array([98, 80, 61.0])
mix = np.clip(0.5 + 0.42 * stands - 0.25 * (wet - 0.5) + 0.16 * noise(0.03, 0.04) + 0.12 * noise(0.4, 0.6), 0, 1)[..., None]
colour = dark + (pale - dark) * mix
colour *= (0.72 + 0.28 * occlusion)[..., None] * (1 + 0.07 * noise(0.006, 0.007))[..., None]
# last summer's stubble turned under: a few short straws, pale, lying any way
straw = np.zeros((N, N))
for _ in range(420):
    y, x, a, l = rng.random() * N, rng.random() * N, rng.random() * np.pi, rng.uniform(18, 60)
    k = np.arange(0, l, 0.5)
    for w in (-0.6, 0.0, 0.6):
        straw[(y + np.sin(a) * k + np.cos(a) * w).astype(int) % N, (x + np.cos(a) * k - np.sin(a) * w).astype(int) % N] = 1
straw = gaussian_filter(straw, 0.6, mode="wrap") * (stands > -0.25)
colour += (np.array([150, 126, 84.0]) - colour) * (0.75 * straw)[..., None]
rough = np.clip(0.86 - 0.62 * wet ** 1.2 + 0.08 * noise(0.01, 0.01) + 0.1 * straw, 0.22, 1)

pixel = TILE / N
dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / (2 * pixel)
dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / (2 * pixel)
normal = np.stack([-dx, dy, np.ones_like(dx)], -1)   # (gl: green up the picture)
normal /= np.linalg.norm(normal, axis=-1, keepdims=True)


def save(kind, picture):
    Image.fromarray(np.clip(np.rint(picture), 0, 255).astype(np.uint8)).save("%s/wet_plough_%s_2k.jpg" % (sys.argv[1], kind), quality=92, subsampling=0)


save("diff", colour)
save("nor_gl", (normal * 0.5 + 0.5) * 255)
save("arm", np.stack([occlusion, rough, np.zeros_like(rough)], -1) * 255)
print("height %.3f to %.3f m, mean colour %s" % (height.min(), height.max(), colour.mean((0, 1)).round()))
