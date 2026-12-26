"""The written signs of the towns: real characters as flat triangles, from the repo's own Noto Serif SC (OFL), for the kit's meshes.

    python make_signs.py OUT.cs [SHEET.png]

Why triangles: the town kit draws surfaces, not pictures; a shop's board carried five random gilt strokes a character, which anyone who reads Chinese saw at once.
The face is Noto Serif SC at a bold weight (a Song face cut bold, as carved and gilt boards are; at the heaviest the many-stroked ones, 鹽 鐵 醬, close up); the repo has no brush face with a free licence.
The words are below: the trades of a Jiangnan market town of the 1550s, in the full forms of the time, and two arches' inscriptions.
Each glyph: its outline flattened, holes bridged into their outlines, ears clipped; checked here against the outline's own even-odd fill.
"""
import sys, os, math
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer
from fontTools.pens.basePen import BasePen

HERE = os.path.dirname(os.path.abspath(__file__))
FONT = os.path.join(HERE, "..", "..", "Assets", "Hacs", "Menu", "Fonts", "notoserifsc", "NotoSerifSC[wght].ttf")
WEIGHT = 700
# a shop's board, read from the right as boards were: the trade, then the house's kind (舖 shop, 坊 workshop, 行 dealer, 莊 firm, 號 house, 園 works)
SHOPS = ["茶舖", "酒坊", "米行", "布莊", "藥舖", "當舖", "鹽號", "油坊", "絲行", "紙舖", "筆莊", "醬園", "書坊", "鐵舖", "染坊", "糧行"]
# an arch over a street: four characters of praise, as memorial arches carried
ARCHES = ["澤被桑梓", "忠孝節義"]
STEPS = 3          # straight pieces a curve
FLAT = 5.0         # a corner flatter than this (font units of 1000) is dropped


class Flat(BasePen):
    def __init__(self, glyphs):
        super().__init__(glyphs)
        self.rings = []

    def _moveTo(self, p): self.rings.append([p])
    def _lineTo(self, p): self.rings[-1].append(p)

    def _qCurveToOne(self, c, p):
        a = self.rings[-1][-1]
        for k in range(1, STEPS + 1):
            t = k / STEPS
            self.rings[-1].append(((1 - t) ** 2 * a[0] + 2 * t * (1 - t) * c[0] + t * t * p[0], (1 - t) ** 2 * a[1] + 2 * t * (1 - t) * c[1] + t * t * p[1]))

    def _curveToOne(self, c, d, p):
        a = self.rings[-1][-1]
        for k in range(1, STEPS + 2):
            t = k / (STEPS + 1); u = 1 - t
            self.rings[-1].append((u ** 3 * a[0] + 3 * u * u * t * c[0] + 3 * u * t * t * d[0] + t ** 3 * p[0], u ** 3 * a[1] + 3 * u * u * t * c[1] + 3 * u * t * t * d[1] + t ** 3 * p[1]))

    def _closePath(self): pass
    def _endPath(self): pass


def area(r): return sum(r[i][0] * r[(i + 1) % len(r)][1] - r[(i + 1) % len(r)][0] * r[i][1] for i in range(len(r))) / 2


def clean(r):
    r = [(round(x), round(y)) for x, y in r]
    out = []
    for p in r:
        if not out or p != out[-1]: out.append(p)
    if len(out) > 1 and out[0] == out[-1]: out.pop()
    changed = True
    while changed and len(out) > 3:
        changed = False
        for i in range(len(out)):
            a, b, c = out[i - 1], out[i], out[(i + 1) % len(out)]
            cross = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
            base = math.hypot(c[0] - a[0], c[1] - a[1])
            if base < 1e-9 or abs(cross) / base < FLAT and (b[0] - a[0]) * (c[0] - b[0]) + (b[1] - a[1]) * (c[1] - b[1]) > 0:
                del out[i]; changed = True; break
    return out


def inside(p, r):
    x, y = p; n = False
    for i in range(len(r)):
        (x0, y0), (x1, y1) = r[i], r[(i + 1) % len(r)]
        if (y0 > y) != (y1 > y) and x < x0 + (y - y0) * (x1 - x0) / (y1 - y0): n = not n
    return n


def crosses(a, b, c, d):
    def o(p, q, r): return (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0])
    if a in (c, d) or b in (c, d): return False
    return (o(a, b, c) > 0) != (o(a, b, d) > 0) and (o(c, d, a) > 0) != (o(c, d, b) > 0)


def bridged(outer, holes):
    """One ring: each hole cut into the outline by a bridge that crosses nothing."""
    ring = outer[:] if area(outer) > 0 else outer[::-1]
    holes = [h if area(h) < 0 else h[::-1] for h in holes]
    holes.sort(key=lambda h: -max(p[0] for p in h))
    for n, h in enumerate(holes):
        k = max(range(len(h)), key=lambda i: h[i][0])
        edges = [(ring[i], ring[(i + 1) % len(ring)]) for i in range(len(ring))]
        for other in holes[n:]: edges += [(other[i], other[(i + 1) % len(other)]) for i in range(len(other))]
        best = None
        for hk in sorted(range(len(h)), key=lambda i: -h[i][0])[:6]:
            for i in sorted(range(len(ring)), key=lambda i: (ring[i][0] - h[hk][0]) ** 2 + (ring[i][1] - h[hk][1]) ** 2):
                if not any(crosses(h[hk], ring[i], c, d) for c, d in edges):
                    best = (hk, i); break
            if best: break
        if not best: raise SystemExit("no bridge for a hole")
        hk, i = best
        ring = ring[:i + 1] + h[hk:] + h[:hk + 1] + ring[i:]
    return ring


def ears(ring):
    tris, idx = [], list(range(len(ring)))
    def o(a, b, c): return (ring[b][0] - ring[a][0]) * (ring[c][1] - ring[a][1]) - (ring[b][1] - ring[a][1]) * (ring[c][0] - ring[a][0])
    def holds(a, b, c, p):
        if ring[p] in (ring[a], ring[b], ring[c]): return False
        return o(a, b, p) >= 0 and o(b, c, p) >= 0 and o(c, a, p) >= 0
    guard = 0
    while len(idx) > 3 and guard < 100000:
        guard += 1
        cut = False
        for n in range(len(idx)):
            a, b, c = idx[n - 1], idx[n], idx[(n + 1) % len(idx)]
            if o(a, b, c) <= 0: 
                if o(a, b, c) == 0: del idx[n]; cut = True; break
                continue
            if any(holds(a, b, c, p) for p in idx if p not in (a, b, c)): continue
            tris.append((a, b, c)); del idx[n]; cut = True; break
        if not cut:
            # (a ring pinched by its bridges: take the most open corner as it is; the check against the outline's fill says what that cost)
            n = max(range(len(idx)), key=lambda n: o(idx[n - 1], idx[n], idx[(n + 1) % len(idx)]))
            if o(idx[n - 1], idx[n], idx[(n + 1) % len(idx)]) > 0: tris.append((idx[n - 1], idx[n], idx[(n + 1) % len(idx)]))
            del idx[n]
    if len(idx) == 3 and o(*idx) > 0: tris.append(tuple(idx))
    return tris


def glyph(font, glyphs, ch):
    pen = Flat(glyphs)
    glyphs[font.getBestCmap()[ord(ch)]].draw(pen)
    rings = [r for r in (clean(r) for r in pen.rings) if len(r) >= 3 and abs(area(r)) > 30]
    # (the face is a variable one: a character is strokes laid over one another, each its own outline, wound clockwise; a counter wound the other way is a hole
    # in the one stroke that holds it. So: by winding, never by nesting)
    outers = [r for r in rings if area(r) < 0]
    holes = {id(r): [] for r in outers}
    for h in rings:
        if area(h) <= 0: continue
        inn = [r for r in outers if inside(h[0], r)]
        if inn: holes[id(min(inn, key=lambda r: abs(area(r))))].append(h)
    points, tris, parts = [], [], []
    for r in outers:
        ring = bridged(r, holes[id(r)])
        base = len(points); points += ring
        tris += [(a + base, b + base, c + base) for a, b, c in ears(ring)]
        parts.append((r, holes[id(r)]))
    rings, depth = parts, None
    return points, tris, rings, depth


def main():
    out = sys.argv[1]
    font = instancer.instantiateVariableFont(TTFont(FONT), {"wght": WEIGHT})
    glyphs = font.getGlyphSet()
    chars = sorted(set("".join(SHOPS + ARCHES)))
    made, total = {}, 0
    for ch in chars:
        made[ch] = glyph(font, glyphs, ch); total += len(made[ch][1])
    lines = ["// GENERATED by Tools~/places/make_signs.py from Noto Serif SC (SIL Open Font License; Assets/Hacs/Menu/Fonts/notoserifsc), weight %d. Do not edit: run it again." % WEIGHT,
             "using System.Collections.Generic;", "", "namespace Hacs.Viewer.Showcase.Places", "{",
             "    /// <summary>The towns' written signs: what they say, and each character as flat triangles (corners x, y in thousandths of the character's square, y up; then three corners a triangle).</summary>",
             "    public static partial class TownSigns", "    {",
             "        /// <summary>The boards of a Jiangnan market town's shops in the 1550s, each read from the right: tea, wine, rice, cloth, medicine, pawn, salt, oil, silk, paper, brushes, sauces, books, iron, dyes, grain.</summary>",
             "        public static readonly string[] Shops = { %s };" % ", ".join('"%s"' % s for s in SHOPS),
             "        /// <summary>What a memorial arch over a street says, read from the right: \"his favour reaches his home country\"; \"loyal, filial, chaste, righteous\".</summary>",
             "        public static readonly string[] Arches = { %s };" % ", ".join('"%s"' % s for s in ARCHES),
             "        private static readonly Dictionary<char, (short[] Corners, short[] Triangles)> Glyphs = new Dictionary<char, (short[], short[])>", "        {"]
    for ch in chars:
        p, t, _, _ = made[ch]
        lines.append("            ['%s'] = (new short[] { %s }, new short[] { %s })," % (ch, ", ".join("%d, %d" % (x, y + 120) for x, y in p), ", ".join("%d, %d, %d" % x for x in t)))
    lines += ["        };", "    }", "}", ""]
    open(out, "w", encoding="utf-8", newline="\n").write("\n".join(lines))
    print("signs: %d characters, %d triangles" % (len(chars), total))
    if len(sys.argv) > 2:
        from PIL import Image, ImageDraw, ImageChops
        cell, cols = 220, 10
        rows = (len(chars) + cols - 1) // cols
        sheet = Image.new("RGB", (cols * cell, rows * cell * 2), (60, 22, 16))
        d = ImageDraw.Draw(sheet)
        worst = 0
        for n, ch in enumerate(chars):
            p, t, rings, depth = made[ch]
            ox, oy = (n % cols) * cell, (n // cols) * cell * 2
            def at(q, dy=0): return (ox + 10 + q[0] * 0.2, oy + dy + 10 + (880 - q[1]) * 0.2)
            for a, b, c in t: d.polygon([at(p[a]), at(p[b]), at(p[c])], fill=(190, 150, 60))
            a_img = Image.new("L", (cell, cell), 0); b_img = Image.new("L", (cell, cell), 0)
            da, db = ImageDraw.Draw(a_img), ImageDraw.Draw(b_img)
            for x, y, z in t: da.polygon([(10 + q[0] * 0.2, 10 + (880 - q[1]) * 0.2) for q in (p[x], p[y], p[z])], fill=255)
            for r, hs in rings:
                one = Image.new("L", (cell, cell), 0); do = ImageDraw.Draw(one)
                do.polygon([(10 + q[0] * 0.2, 10 + (880 - q[1]) * 0.2) for q in r], fill=255)
                for h in hs: do.polygon([(10 + q[0] * 0.2, 10 + (880 - q[1]) * 0.2) for q in h], fill=0)
                b_img = ImageChops.lighter(b_img, one)
            diff = sum(1 for u, v in zip(a_img.tobytes(), b_img.tobytes()) if u != v) / max(1, sum(1 for v in b_img.tobytes() if v))
            worst = max(worst, diff)
            sheet.paste(Image.merge("RGB", (b_img, b_img, b_img)), (ox, oy + cell))
        sheet.save(sys.argv[2])
        print("signs: the triangles against the outlines' own fill, worst difference %.3f of a character's ink" % worst)


if __name__ == "__main__":
    main()
