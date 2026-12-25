"""A picture without Blender: triangles splatted into a depth buffer and lit by three lights. For the first looks and the pose sheets while
memory is short; the judged pictures are Blender's (blend.py)."""
import numpy as np
from core import unit

ZONES = {'skin': (.72, .55, .45), 'steel': (.62, .64, .67), 'steel_dark': (.36, .37, .40), 'cloth': (.10, .30, .38), 'cloth_dark': (.05, .13, .17), 'binding': (.05, .08, .10),
         'lining': (.60, .56, .44), 'stud': (.85, .85, .84), 'gilt': (.62, .47, .22), 'leather': (.22, .12, .08), 'sash': (.45, .11, .09), 'boot': (.06, .06, .07), 'felt': (.82, .80, .74),
         'top': (.08, .36, .38), 'kit': (.10, .11, .13), 'tuft': (.5, .08, .08)}


def view_axes(az, el=0.0):
    """Camera looking at the man from azimuth `az` (deg, 0 the front, 90 his `l` side) and `el` up: (right, up, toward the camera)."""
    a, e = np.radians(az), np.radians(el)
    back = np.array([np.cos(a) * np.cos(e), np.sin(e), np.sin(a) * np.cos(e)])
    right = unit(np.cross([0, 1, 0], back))
    return right, np.cross(back, right), back


def render(meshes, az=0, el=4, size=(700, 1000), centre=(0, .92, 0), height=2.05, bg=(.72, .76, .73), smooth_shade=True, polished=()):
    """`polished`: zones that mirror a light tent (bright above, a dark line at the horizon), to judge the form of plate by."""
    w, h = size
    r, u, b = view_axes(az, el)
    s = h / height
    r, u, b = (x.astype(np.float32) for x in (r, u, b))
    centre = np.asarray(centre, np.float32)
    img = np.tile(np.array(bg, np.float32), (w * h, 1))
    deep = np.full(w * h, -np.inf, np.float32)
    lights = [((-.45 * r + .75 * u + .6 * b), .75), ((.8 * r + .2 * u + .4 * b), .28), (u, .15)]
    half = unit(unit(lights[0][0]) + b)
    rng = np.random.default_rng(1)
    for m in meshes:
        v = m.v.astype(np.float32)
        vn, fn = (x.astype(np.float32) for x in m.normals())
        area = np.linalg.norm(np.cross(v[m.f[:, 1]] - v[m.f[:, 0]], v[m.f[:, 2]] - v[m.f[:, 0]]), axis=1) / 2
        n = np.clip((area * s * s * 7).astype(int) + 3, 3, 40000)
        shiny = np.isin(m.zone.astype(str), list(polished))
        tint = np.array([ZONES.get(str(z), (.7, .2, .7)) for z in m.zone], np.float32)
        ends = np.cumsum(n)
        for lot in np.split(np.arange(len(n)), np.nonzero(np.diff(ends // 60000))[0] + 1):      # (a little at a time: memory)
            idx = np.repeat(lot, n[lot])
            r1, r2 = np.sqrt(rng.random(len(idx), np.float32)), rng.random(len(idx), np.float32)
            ba = np.stack([1 - r1, r1 * (1 - r2), r1 * r2], 1)[..., None]
            f = m.f[idx]
            q = (v[f] * ba).sum(1) - centre
            N = unit((vn[f] * ba).sum(1)).astype(np.float32) if smooth_shade else fn[idx]
            z = q @ b
            ix, iy = (q @ r * s + w / 2).astype(int), (h / 2 - q @ u * s).astype(int)
            ok = (ix >= 0) & (ix < w) & (iy >= 0) & (iy < h)
            pix, z, N, c, gl = iy[ok] * w + ix[ok], z[ok], N[ok], tint[idx[ok]], shiny[idx[ok]]
            o = np.argsort(z)
            pix, z, N, c, gl = pix[o], z[o], N[o], c[o], gl[o]
            top = np.full(w * h, -1)
            top[pix] = np.arange(len(pix))
            at = np.nonzero(top >= 0)[0]
            at = at[z[top[at]] > deep[at]]
            i = top[at]
            deep[at] = z[i]
            face = N[i] * np.sign(N[i] @ b)[:, None]
            l = .22 + sum(k * np.maximum(0, face @ unit(d)) for d, k in lights)
            shine = np.maximum(0, face @ half) ** 40 * .35 * (c[i].mean(1) > .5)
            col = c[i] * l[:, None] + shine[:, None]
            if polished:
                g = gl[i]
                mir = 2 * (face[g] @ b)[:, None] * face[g] - b
                e = np.interp(mir[:, 1] + .25 * (mir @ r), [-1, -.35, -.08, .02, .3, .75, 1.1], [.10, .16, .30, .12, .55, 1.05, .8])
                col[g] = c[i][g] * (1.35 * e + .12)[:, None]
            img[at] = np.clip(col, 0, 1)
    return img.reshape(h, w, 3)


def save(path, images, cols=None):
    from PIL import Image
    cols = cols or len(images)
    h, w = images[0].shape[:2]
    rows = -(-len(images) // cols)
    sheet = np.ones((rows * h, cols * w, 3))
    for i, im in enumerate(images):
        sheet[(i // cols) * h:(i // cols + 1) * h, (i % cols) * w:(i % cols + 1) * w] = im
    Image.fromarray((np.clip(sheet, 0, 1) ** (1 / 1.6) * 255).astype(np.uint8)).save(path)
