"""Strips of poses drawn from MotionBench's dumps: stick men, side or front, a row of moments or a row of men.
   python strips.py OUT.png  ROW [ROW ...]
   ROW = label|csv|side|ID|T0|DT|N          one man, N moments DT apart, seen from his side
       | label|csv|rank|T|N|WHERE           N men at moment T seen from the front, WHERE: far (no foe within 15 m, standing) or slow (moving under 1.2 m/s, no foe within 15 m)
       | label|image.jpg|ref                a reference picture, fitted to the row
   Left limbs are drawn light, right limbs dark; a foot that is planted has a bar under it; the grey line is his straight-legged hip height."""
import sys, os, math
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from measure import men_of, P

CELL_W, CELL_H, PAD = 150, 250, 26
DARK, LIGHT, BODY, GROUND = (40, 40, 48), (150, 160, 178), (70, 70, 80), (120, 110, 100)

def cell(draw, ox, oy, X, H, floor, ax, down, hip0=None):
    """One man in a cell whose floor middle is (ox, oy): ax = the unit way on the floor (x, z) that is the cell's right."""
    s = (CELL_H - 30) / 1.12
    c = X[P['pel']]
    def pt(i):
        p = X[i]; return (ox + ((p[0] - c[0]) * ax[0] + (p[2] - c[2]) * ax[1]) / H * s, oy - (p[1] - floor) / H * s)
    draw.line((ox - CELL_W / 2 + 6, oy, ox + CELL_W / 2 - 6, oy), fill=GROUND, width=1)
    if hip0: draw.line((ox - 24, oy - hip0 * s, ox + 24, oy - hip0 * s), fill=(205, 205, 205), width=1)
    def limb(ids, col, w=4):
        draw.line([pt(P[i]) for i in ids], fill=col, width=w, joint='curve')
    limb(('lsh', 'lel', 'lha'), LIGHT); limb(('lhip', 'lkn', 'lft'), LIGHT, 5)
    limb(('pel', 'neck'), BODY, 7); limb(('lsh', 'rsh'), BODY, 4); limb(('lhip', 'rhip'), BODY, 4)
    limb(('rhip', 'rkn', 'rft'), DARK, 5); limb(('rsh', 'rel', 'rha'), DARK)
    hx, hy = pt(P['head']); r = 0.062 * s
    draw.ellipse((hx - r, hy - r, hx + r, hy + r), fill=BODY)
    for k, name in enumerate(('lft', 'rft')):
        if down[k]:
            fx, fy = pt(P[name]); draw.line((fx - 9, fy + 5, fx + 9, fy + 5), fill=(190, 60, 40), width=3)

def row_side(spec, cache):
    label, path, _, mid, t0, dt, n = spec
    men = cache.setdefault(path, men_of(path)); m = next(x for x in men if x['id'] == int(mid))
    img = Image.new('RGB', (CELL_W * int(n), CELL_H + PAD), (247, 245, 240)); d = ImageDraw.Draw(img)
    d.text((6, 4), label, fill=(30, 30, 30))
    for k in range(int(n)):
        i = int(np.argmin(np.abs(m['t'] - (float(t0) + k * float(dt)))))
        yaw = m['yaw'][i]; ax = (math.cos(yaw), -math.sin(yaw))
        footfloor = min(m['X'][i, 13, 1], m['X'][i, 14, 1]) - 0.045 * m['H'][i]
        cell(d, CELL_W * k + CELL_W / 2, CELL_H + PAD - 12, m['X'][i], m['H'][i], footfloor, ax, (m['downL'][i] > 0, m['downR'][i] > 0), 0.53)
        d.text((CELL_W * k + 6, PAD - 8), '%.2f s  %.1f m/s' % (m['t'][i], m['speed'][i]), fill=(110, 110, 110))
    return img

def row_rank(spec, cache):
    label, path, _, t, n, where = spec
    men = cache.setdefault(path, men_of(path)); picked = []
    for m in men:
        i = int(np.argmin(np.abs(m['t'] - float(t))))
        if abs(m['t'][i] - float(t)) > 0.2 or not m['up'][i] or m['striking'][i] or m['foe'][i] < 15: continue
        if where == 'far' and m['speed'][i] > 0.15: continue
        if where == 'slow' and not (0.25 < m['speed'][i] < 1.2): continue
        picked.append((m, i))
    picked = picked[:int(n)]
    img = Image.new('RGB', (CELL_W * int(n), CELL_H + PAD), (247, 245, 240)); d = ImageDraw.Draw(img)
    d.text((6, 4), label + '  (%d men)' % len(picked), fill=(30, 30, 30))
    for k, (m, i) in enumerate(picked):
        yaw = m['yaw'][i]
        ax = (math.sin(yaw), math.cos(yaw)) if where == 'far' else (math.cos(yaw), -math.sin(yaw))
        footfloor = min(m['X'][i, 13, 1], m['X'][i, 14, 1]) - 0.045 * m['H'][i]
        cell(d, CELL_W * k + CELL_W / 2, CELL_H + PAD - 12, m['X'][i], m['H'][i], footfloor, ax, (m['downL'][i] > 0, m['downR'][i] > 0), 0.53)
        d.text((CELL_W * k + 6, PAD - 8), m['name'].split('/')[-1][:14] + ' %.1f' % m['speed'][i], fill=(110, 110, 110))
    return img

def row_ref(spec, width):
    label, path, _ = spec
    im = Image.open(path).convert('RGB'); h = int(im.size[1] * width / im.size[0])
    img = Image.new('RGB', (width, h + PAD), (247, 245, 240)); img.paste(im.resize((width, h)), (0, PAD)); ImageDraw.Draw(img).text((6, 4), label, fill=(30, 30, 30))
    return img

if __name__ == '__main__':
    out, specs = sys.argv[1], [a.split('|') for a in sys.argv[2:]]
    cache, rows = {}, []
    for s in specs:
        if s[2] == 'side': rows.append(row_side(s, cache))
        elif s[2] == 'rank': rows.append(row_rank(s, cache))
    width = max(r.size[0] for r in rows)
    order = []
    it = iter(rows)
    for s in specs: order.append(row_ref(s, width) if s[2] == 'ref' else next(it))
    sheet = Image.new('RGB', (width, sum(r.size[1] for r in order)), (247, 245, 240)); y = 0
    for r in order: sheet.paste(r, (0, y)); y += r.size[1]
    sheet.save(out); print(out, sheet.size)
