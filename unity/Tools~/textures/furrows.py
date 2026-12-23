"""Poly Haven's farm_furrows (CC0) made to tile along its furrows.

The scan is one bed: seven furrows with a trodden headland down each side, so tiled as it is it draws a ladder, a
cross strip every tile. This keeps the furrows' middle (the headlands cut off), cross-fades its two ends into each other
so it repeats along the furrows, and stretches it back to a square 2K map. The normal map's slope along the furrows is
divided by the stretch. The furrows repeat down the map as scanned (seven to a tile). The colour's light and dark are
drawn toward their mean (EVEN): the scan is a dry bed, pale crests over black troughs, and tinted to wet clay it drew a
corduroy; a rained-on plough's crest and trough are near one tone, its relief in the normal map.

  python -P -E furrows.py SRC_DIR OUT_DIR      (SRC_DIR: the three 2K JPEGs as downloaded)
"""
import sys
import numpy as np
from PIL import Image

FROM, TO, LAP = 0.17, 0.83, 0.07   # the kept span of the width, and the share of it cross-faded
EVEN = 0.5                         # the colour's contrast kept about its mean


def tile(a, normal, colour=False):
    h, w, _ = a.shape
    x0, x1, lap = int(w * FROM), int(w * TO), int(w * LAP)
    a = a[:, x0:x1].astype(np.float32)
    keep = a.shape[1] - lap
    t = np.linspace(0.0, 1.0, lap, dtype=np.float32)[None, :, None]
    out = a[:, :keep].copy()
    # (the first `lap` columns run from the strip past the end into the start, so the end meets it)
    out[:, :lap] = a[:, keep:] * (1 - t) + a[:, :lap] * t
    stretch = w / keep
    im = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).resize((w, h), Image.LANCZOS)
    if colour:
        c = np.asarray(im).astype(np.float32)
        mean = c.mean(axis=(0, 1), keepdims=True)
        im = Image.fromarray(np.clip(mean + (c - mean) * EVEN, 0, 255).astype(np.uint8))
    if not normal:
        return im
    n = np.asarray(im).astype(np.float32) / 127.5 - 1.0
    n[..., 0] /= stretch
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6)
    return Image.fromarray(np.clip((n + 1.0) * 127.5, 0, 255).astype(np.uint8))


def main(src, out):
    for kind in ("diff", "nor_gl", "arm"):
        name = "farm_furrows_%s_2k.jpg" % kind
        a = np.asarray(Image.open("%s/%s" % (src, name)).convert("RGB"))
        tile(a, kind == "nor_gl", kind == "diff").save("%s/%s" % (out, name), quality=92)
        print(name)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
