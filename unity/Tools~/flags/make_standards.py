"""The armies' standards that wear a picture (Viewer/Render/FlagCloths: a standard whose flag has a file here wears it near the eye; the painted
pieces of ArmyFlagCloths stay for the crowd and as the fallback):
    python make_standards.py FONT.ttf OUTDIR [SHEET.png]
writes OUTDIR/<flag>.png for each flag below (the names of tables/armyflags.json), 512 wide (a tall nobori 288), and a sheet of all of them.
A picture's colours are the charges'; its alpha is 0 where the cloth's own ground shows (the shader lays the picture over the flag's ground
colour, so ground and crowd agree whatever the tint), 1 on a charge. Top row: the cloth's top; left: the staff's side.
The same arms, in the same places and sizes on the cloth as ArmyFlagCloths.ShapesOf lays its pieces: only the drawing is finer.
The drawing is this file's own: outlines as smooth closed curves through a few points, limbs as strokes of varying width (the lion walking and
the lily are those of Tools~/story/make_standard.py, the king's standard at Dunnottar, redrawn here where they were small). Written characters
are set in Noto Serif SC (Menu/Fonts/notoserifsc, SIL Open Font Licence), heavy: a printed face, not a brush hand.
What each rests on is said at its function; "(unchecked)" is general knowledge, not looked up for this file."""
import sys, math, os
from PIL import Image, ImageDraw, ImageFont

FONT, OUT = sys.argv[1], sys.argv[2]
K = 4                                   # drawn four times the size and brought down
WHITE, RED, GOLD, BLACK, BLUE, PURPLE = (0xf2, 0xee, 0xe4), (0xb3, 0x16, 0x1b), (0xd9, 0xa9, 0x3a), (0x17, 0x16, 0x1a), (0x24, 0x39, 0x8a), (0x5d, 0x2a, 0x5e)
FLAME = (0xe8, 0xc2, 0x3a)

def smooth(points, per=12, closed=True):
    """A Catmull-Rom curve through the points."""
    n, out = len(points), []
    for i in (range(n) if closed else range(n - 1)):
        p0 = points[(i - 1) % n] if closed or i > 0 else points[i]
        p1, p2 = points[i], points[(i + 1) % n]
        p3 = points[(i + 2) % n] if closed or i + 2 < n else points[(i + 1) % n]
        for k in range(per):
            t = k / per
            out.append(tuple(0.5 * ((2 * p1[a]) + (-p0[a] + p2[a]) * t + (2 * p0[a] - 5 * p1[a] + 4 * p2[a] - p3[a]) * t * t + (-p0[a] + 3 * p1[a] - 3 * p2[a] + p3[a]) * t ** 3) for a in (0, 1)))
    if not closed: out.append(points[-1])
    return out

def stroke(path, widths, per=12):
    """A line of varying width along a smooth path: its outline."""
    line = smooth(path, per, closed=False)
    n, left, right = len(line), [], []
    for i, (x, y) in enumerate(line):
        ax, ay = line[max(0, i - 1)]; bx, by = line[min(n - 1, i + 1)]
        dx, dy = bx - ax, by - ay; d = math.hypot(dx, dy) or 1
        t = i / (n - 1) * (len(widths) - 1); k = min(int(t), len(widths) - 2); w = (widths[k] + (widths[k + 1] - widths[k]) * (t - k)) / 2
        left.append((x - dy / d * w, y + dx / d * w)); right.append((x + dy / d * w, y - dx / d * w))
    return left + right[::-1]

class Cloth:
    """A cloth `aspect` times as high as wide. Shapes are given in the width's units: x 0..1 from the staff, y 0..aspect down."""
    def __init__(self, name, ground, aspect, wide=512):
        self.name, self.ground, self.aspect = name, ground, aspect
        self.w, self.h = wide, int(round(wide * aspect))
        self.im = Image.new("RGBA", (self.w * K, self.h * K), ground + (0,))
        self.d = ImageDraw.Draw(self.im)
    def poly(self, colour, ring, to=(0, 0, 1)):
        x0, y0, s = to[0], to[1], to[2]
        mirror = len(to) > 3 and to[3]
        s2 = self.w * K
        fill = (self.ground + (0,)) if colour is None else colour + (255,)
        self.d.polygon([((x0 + (-x if mirror else x) * s) * s2, (y0 + y * s) * s2) for (x, y) in ring], fill=fill)
    def rect(self, colour, x0, y0, x1, y1): self.poly(colour, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)])
    def disc(self, colour, x, y, r):
        s2 = self.w * K
        self.d.ellipse([(x - r) * s2, (y - r) * s2, (x + r) * s2, (y + r) * s2], fill=(self.ground + (0,)) if colour is None else colour + (255,))
    def bar(self, colour, x0, y0, x1, y1, w0, w1=None):
        w1 = w0 if w1 is None else w1
        dx, dy = x1 - x0, y1 - y0; d = math.hypot(dx, dy) or 1; nx, ny = -dy / d / 2, dx / d / 2
        self.poly(colour, [(x0 + nx * w0, y0 + ny * w0), (x1 + nx * w1, y1 + ny * w1), (x1 - nx * w1, y1 - ny * w1), (x0 - nx * w0, y0 - ny * w0)])
    def word(self, colour, text, x, y, high, weight=900):
        """A character `high` tall, its middle at (x, y)."""
        font = ImageFont.truetype(FONT, int(high * self.w * K))
        try: font.set_variation_by_axes([weight])
        except Exception: pass
        self.d.text((x * self.w * K, y * self.w * K), text, font=font, fill=colour + (255,), anchor="mm")
    def save(self):
        im = self.im.resize((self.w, self.h), Image.LANCZOS)
        im.save(os.path.join(OUT, self.name + ".png"))
        return im

# ---- a fleur-de-lis in a box 1 wide and 1.25 high: the middle leaf, the two that curl out and down, the band, the three feet
def lily(c, to, colour=GOLD):
    c.poly(colour, smooth([(0.5, 0.0), (0.585, 0.2), (0.625, 0.42), (0.585, 0.64), (0.5, 0.76), (0.415, 0.64), (0.375, 0.42), (0.415, 0.2)]), to)
    for k in (-1, 1):
        c.poly(colour, smooth([(0.5 + k * 0.1, 0.74), (0.5 + k * 0.17, 0.52), (0.5 + k * 0.21, 0.3), (0.5 + k * 0.33, 0.19), (0.5 + k * 0.455, 0.27), (0.5 + k * 0.485, 0.43), (0.5 + k * 0.4, 0.54), (0.5 + k * 0.335, 0.47), (0.5 + k * 0.37, 0.39), (0.5 + k * 0.31, 0.36), (0.5 + k * 0.265, 0.56), (0.5 + k * 0.17, 0.78)]), to)
        c.poly(colour, smooth([(0.5 + k * 0.06, 0.86), (0.5 + k * 0.19, 0.88), (0.5 + k * 0.33, 1.02), (0.5 + k * 0.3, 1.12), (0.5 + k * 0.17, 1.07), (0.5 + k * 0.08, 0.97)]), to)
    c.poly(colour, smooth([(0.22, 0.75), (0.5, 0.73), (0.78, 0.75), (0.8, 0.81), (0.78, 0.87), (0.5, 0.89), (0.22, 0.87), (0.2, 0.81)], 6), to)
    c.poly(colour, smooth([(0.43, 0.87), (0.57, 0.87), (0.555, 1.05), (0.5, 1.25), (0.445, 1.05)], 6), to)

# ---- a lion passant guardant in a box 3 wide and 1 high: walking to the staff, his face to us, a forepaw raised, the tail over his back
def lion_passant(c, to, colour=GOLD, detail=RED, claws=BLUE):
    c.poly(colour, smooth([(0.78, 0.36), (1.05, 0.27), (1.45, 0.29), (1.85, 0.27), (2.12, 0.33), (2.2, 0.48), (2.08, 0.6), (1.8, 0.6), (1.45, 0.56), (1.1, 0.6), (0.85, 0.58)]), to)
    c.poly(colour, [(0.82, 0.1), (1.0, 0.1), (0.92, 0.2), (1.06, 0.27), (0.93, 0.34), (1.02, 0.46), (0.8, 0.48)], to)                       # the mane behind the face
    c.poly(colour, smooth([(0.62, 0.07), (0.50, 0.03), (0.40, 0.10), (0.33, 0.22), (0.35, 0.38), (0.45, 0.50), (0.60, 0.56), (0.76, 0.50), (0.87, 0.38), (0.88, 0.22), (0.82, 0.10), (0.72, 0.03)]), to)
    c.poly(colour, smooth([(0.37, 0.15), (0.31, 0.02), (0.47, 0.05)], 5), to); c.poly(colour, smooth([(0.76, 0.05), (0.92, 0.02), (0.86, 0.16)], 5), to)   # the ears
    c.poly(colour, stroke([(1.0, 0.5), (0.8, 0.64), (0.6, 0.66), (0.42, 0.74)], [0.17, 0.13, 0.11, 0.13]), to)                          # the raised forepaw
    c.poly(colour, stroke([(1.15, 0.5), (1.15, 0.72), (1.1, 0.9), (0.93, 0.93)], [0.2, 0.14, 0.11, 0.12]), to)
    c.poly(colour, stroke([(1.9, 0.5), (1.82, 0.7), (1.78, 0.9), (1.6, 0.93)], [0.22, 0.14, 0.11, 0.12]), to)
    c.poly(colour, stroke([(2.08, 0.46), (2.22, 0.68), (2.2, 0.9), (2.03, 0.93)], [0.22, 0.14, 0.11, 0.12]), to)
    c.poly(colour, stroke([(2.15, 0.38), (2.42, 0.36), (2.55, 0.2), (2.42, 0.07), (2.2, 0.1), (2.0, 0.14)], [0.1, 0.07, 0.06, 0.06, 0.06, 0.07]), to)   # the tail over the back
    c.poly(colour, smooth([(2.02, 0.2), (1.9, 0.2), (1.76, 0.1), (1.9, 0.11), (1.86, 0.02), (2.0, 0.07)], 4), to)                       # its tuft
    # his face: the eyes, the nose's line and the mouth, in the field's colour; armed and langued azure: the tongue and the claws
    for ex in (0.5, 0.71): c.poly(detail, smooth([(ex - 0.04, 0.24), (ex, 0.21), (ex + 0.04, 0.24), (ex, 0.275)], 4), to)
    c.poly(detail, [(0.585, 0.3), (0.635, 0.3), (0.64, 0.4), (0.58, 0.4)], to)
    c.poly(detail, stroke([(0.47, 0.41), (0.54, 0.455), (0.61, 0.42), (0.68, 0.455), (0.75, 0.41)], [0.02, 0.03, 0.03, 0.03, 0.02], 6), to)
    c.poly(claws, smooth([(0.585, 0.46), (0.635, 0.46), (0.63, 0.55), (0.61, 0.58), (0.59, 0.55)], 4), to)
    for (px, py) in ((0.4, 0.75), (0.93, 0.95), (1.6, 0.95), (2.03, 0.95)):
        for k in (-1, 0, 1): c.poly(claws, [(px - 0.02 + k * 0.045, py - 0.03), (px + 0.02 + k * 0.045, py - 0.03), (px - 0.05 + k * 0.045, py + 0.045)], to)

# ---- a lion rampant in a unit square, looking to the staff: the body steep, on one hind leg
def lion_rampant(c, to, colour, claws):
    c.poly(colour, [(0.44, 0.125), (0.50, 0.105), (0.495, 0.15), (0.555, 0.15), (0.525, 0.195), (0.585, 0.215), (0.54, 0.25), (0.595, 0.285), (0.545, 0.305), (0.59, 0.355), (0.53, 0.35), (0.47, 0.34), (0.47, 0.20)], to)
    c.poly(colour, smooth([(0.40, 0.37), (0.45, 0.29), (0.53, 0.30), (0.585, 0.38), (0.625, 0.50), (0.655, 0.60), (0.63, 0.69), (0.55, 0.69), (0.50, 0.60), (0.455, 0.52), (0.41, 0.45)]), to)
    c.poly(colour, smooth([(0.455, 0.135), (0.385, 0.12), (0.325, 0.15), (0.275, 0.175), (0.245, 0.195), (0.255, 0.225), (0.30, 0.235), (0.335, 0.25), (0.30, 0.262), (0.262, 0.285), (0.275, 0.315), (0.33, 0.32), (0.385, 0.325), (0.44, 0.33), (0.49, 0.28), (0.495, 0.19)]), to)
    c.poly(colour, stroke([(0.45, 0.335), (0.36, 0.30), (0.28, 0.255), (0.205, 0.215)], [0.085, 0.07, 0.055, 0.06]), to)
    c.poly(colour, stroke([(0.44, 0.43), (0.35, 0.435), (0.27, 0.42), (0.195, 0.43)], [0.085, 0.07, 0.055, 0.06]), to)
    c.poly(colour, stroke([(0.60, 0.62), (0.61, 0.72), (0.565, 0.79), (0.575, 0.87), (0.50, 0.895)], [0.13, 0.105, 0.06, 0.055, 0.06]), to)
    c.poly(colour, stroke([(0.545, 0.635), (0.46, 0.665), (0.385, 0.69), (0.36, 0.76), (0.295, 0.775)], [0.12, 0.10, 0.065, 0.055, 0.06]), to)
    c.poly(colour, stroke([(0.64, 0.63), (0.73, 0.60), (0.79, 0.51), (0.765, 0.40), (0.705, 0.32), (0.715, 0.22), (0.785, 0.165)], [0.05, 0.036, 0.03, 0.028, 0.028, 0.03, 0.034]), to)
    c.poly(colour, smooth([(0.775, 0.175), (0.80, 0.125), (0.86, 0.10), (0.845, 0.145), (0.895, 0.16), (0.85, 0.185), (0.875, 0.225), (0.815, 0.205)]), to)
    c.poly(claws, stroke([(0.315, 0.25), (0.265, 0.25), (0.215, 0.268)], [0.02, 0.018, 0.004]), to)
    for (px, py, ax) in ((0.205, 0.215, -2.6), (0.195, 0.43, 3.14), (0.50, 0.895, 2.9), (0.295, 0.775, 2.7)):
        for k in (-1, 0, 1):
            a = ax + 0.55 * k; nx, ny = math.cos(a), math.sin(a); bx, by = px + nx * 0.02, py + ny * 0.02
            c.poly(claws, [(bx - ny * 0.012, by + nx * 0.012), (bx + ny * 0.012, by - nx * 0.012), (bx + nx * 0.055, by + ny * 0.055)], to)

def lilies():
    """France modern: azure, three fleurs-de-lis or, two and one; the king's arms from Charles V (1376 on; Wikipedia, National emblem of France / France moderne: unchecked)."""
    c = Cloth("lilies", (0x24, 0x39, 0x8a), 1)
    for (x, y) in ((0.27, 0.28), (0.73, 0.28), (0.5, 0.72)): lily(c, (x - 0.16, y - 0.2, 0.32))
    return c

def royal_england():
    """England 1340 to about 1406: quarterly, France ancient (azure strewn with fleurs-de-lis or) first and fourth, England (gules, three lions passant
    guardant in pale or, armed and langued azure) second and third (Wikipedia, Royal arms of England: as armyflags.json has it for 1381)."""
    c = Cloth("royalEngland", (0xab, 0x1e, 0x29), 1)
    c.rect(BLUE, 0, 0, 0.5, 0.5); c.rect(BLUE, 0.5, 0.5, 1, 1)
    for o in (0, 0.5):
        # strewn: rows of lilies by turns, the quarter's edge cutting those that reach it
        for row in range(5):
            for col in range(-1, 4):
                x = o + 0.085 + col * 0.165 + (0.0825 if row % 2 else 0); y = o + 0.045 + row * 0.115
                if x < o - 0.04 or x > o + 0.54: continue
                lily(c, (x - 0.045, y - 0.056, 0.09))
        # (what ran over the quarter's edge into its neighbours is painted out by them)
    c.rect(None, 0.5, 0, 1, 0.5); c.rect(None, 0, 0.5, 0.5, 1)
    for (ox, oy) in ((0.5, 0), (0, 0.5)):
        for n in range(3): lion_passant(c, (ox + 0.045, oy + 0.03 + n * 0.152, 0.142))
    return c

def burgundy():
    """The Cross of Burgundy: a red saltire of two lopped branches on white, the field sign of the Habsburgs' Spanish soldiers from 1506
    (Wikipedia, Cross of Burgundy; List of flags of Spain: as armyflags.json)."""
    c = Cloth("burgundy", (0xef, 0xe9, 0xd8), 1)
    for way in (1, -1):
        y0 = 0.05 if way > 0 else 0.95; y1 = 1 - y0
        dx, dy = 0.9, y1 - y0; d = math.hypot(dx, dy); ux, uy = dx / d, dy / d; nx, ny = -uy, ux
        # the branch: a little thicker at each knot
        path, widths = [], []
        for i in range(17):
            t = i / 16; path.append((0.05 + dx * t, y0 + dy * t)); widths.append(0.07 + (0.014 if i % 2 == 1 else 0))
        c.poly(RED, stroke(path, widths, 4))
        for n in range(8):
            # the lopped boughs: stubs by turns to either hand, leaning toward the branch's end, cut square
            t = 0.1 + n * 0.115; x = 0.05 + dx * t; y = y0 + dy * t; hand = 1 if n % 2 == 0 else -1
            ex, ey = x + (nx * hand * 0.075 + ux * 0.045), y + (ny * hand * 0.075 + uy * 0.045)
            c.bar(RED, x, y, ex, ey, 0.058, 0.046)
    return c

def castile():
    """Castile and Leon quarterly: gules a castle or, argent a lion rampant purpure (the Crown's arms; unchecked. Whose flag Gonzalo's foot bore is not known: armyflags.json)."""
    c = Cloth("castile", (0xa8, 0x20, 0x2a), 1)
    c.rect(WHITE, 0.5, 0, 1, 0.5); c.rect(WHITE, 0, 0.5, 0.5, 1)
    for (x, y) in ((0.25, 0.25), (0.75, 0.75)):
        # a castle of three towers, the middle one taller, each embattled; a gate and windows azure
        c.rect(GOLD, x - 0.15, y + 0.0, x + 0.15, y + 0.17)
        for (tx, top, half) in ((-0.115, -0.09, 0.04), (0.115, -0.09, 0.04), (0, -0.16, 0.048)):
            c.rect(GOLD, x + tx - half, y + top, x + tx + half, y + 0.02)
            for m in (-1, 0, 1): c.rect(GOLD, x + tx + m * half * 0.8 - half * 0.24 - (half * 0.2 if m else 0) * 0, y + top - 0.022, x + tx + m * half * 0.8 + half * 0.24, y + top)
        for m in range(-3, 4): c.rect(GOLD, x + m * 0.045 - 0.013, y - 0.02, x + m * 0.045 + 0.013, y)
        c.poly(BLUE, smooth([(x - 0.032, y + 0.17), (x - 0.032, y + 0.1), (x, y + 0.065), (x + 0.032, y + 0.1), (x + 0.032, y + 0.17)], 6))
        for (tx, ty) in ((-0.115, -0.04), (0.115, -0.04), (0, -0.1)): c.poly(BLUE, smooth([(x + tx - 0.012, y + ty + 0.03), (x + tx - 0.012, y + ty), (x + tx, y + ty - 0.012), (x + tx + 0.012, y + ty), (x + tx + 0.012, y + ty + 0.03)], 4))
    for (x, y) in ((0.75, 0.25), (0.25, 0.75)): lion_rampant(c, (x - 0.535 * 0.44, y - 0.5 * 0.44, 0.44), PURPLE, RED)
    return c

def ermine():
    """Brittany: ermine plain, the duke's arms from 1316 (unchecked): black ermine spots on white, each a tail with three tufts over it."""
    c = Cloth("ermine", (0xf4, 0xf1, 0xea), 1)
    for row in range(4):
        for at in range(3 if row % 2 == 0 else 2):
            x = (0.2 if row % 2 == 0 else 0.35) + at * 0.3; y = 0.15 + row * 0.235
            c.poly(BLACK, smooth([(x, y - 0.05), (x + 0.02, y + 0.0), (x + 0.058, y + 0.1), (x + 0.02, y + 0.085), (x, y + 0.105), (x - 0.02, y + 0.085), (x - 0.058, y + 0.1), (x - 0.02, y + 0.0)], 6))
            for (ox, oy) in ((0, -0.078), (-0.042, -0.043), (0.042, -0.043)): c.disc(BLACK, x + ox, y + oy, 0.019)
    return c

def rising_sun():
    """The Imperial Japanese Army's regimental colour: a red sun in the middle with sixteen rays to the edges, 1870 on (Wikipedia, Rising Sun Flag: as armyflags.json)."""
    c = Cloth("risingSun", (0xf5, 0xf1, 0xe8), 1)
    for n in range(16):
        a = 2 * math.pi * n / 16; h = math.pi / 16
        c.poly(RED, [(0.5, 0.5), (0.5 + 0.9 * math.cos(a - h / 2), 0.5 + 0.9 * math.sin(a - h / 2)), (0.5 + 0.9 * math.cos(a + h / 2), 0.5 + 0.9 * math.sin(a + h / 2))])
    c.disc(RED, 0.5, 0.5, 0.2)
    return c

NOBORI = 1.25 / 0.36                    # the nobori's cloth: 0.36 by 1.25 m (weaponview.js)
def crests(name, ground, draw):
    """A nobori with its crest three times down it, as the pieces have it (at 0.16, 0.5 and 0.84 of its height)."""
    c = Cloth(name, ground, NOBORI, 288)
    for f in (0.16, 0.5, 0.84): draw(c, 0.5, f * NOBORI)
    return c

def hollyhock():
    """Tokugawa: the mitsuba aoi, three hollyhock (wild ginger) leaves in a ring, their points to the middle (Wikipedia, Mon (emblem); Tokugawa clan: unchecked)."""
    def crest(c, x, y):
        c.disc(BLACK, x, y, 0.43); c.disc(None, x, y, 0.385)
        for n in range(3):
            a = -math.pi / 2 + n * 2 * math.pi / 3; ux, uy = math.cos(a), math.sin(a)
            def at(along, aside): return (x + ux * along - uy * aside, y + uy * along + ux * aside)
            # the leaf: a heart, its point at the middle, its lobes out by the ring; the stalk runs on from between the lobes to the ring
            c.poly(BLACK, smooth([at(0.035, 0), at(0.12, 0.075), at(0.2, 0.15), at(0.285, 0.155), at(0.33, 0.095), at(0.315, 0.03), at(0.28, 0), at(0.315, -0.03), at(0.33, -0.095), at(0.285, -0.155), at(0.2, -0.15), at(0.12, -0.075)]))
            # its veins, in the cloth's colour: the midrib and three to each side
            c.poly(None, stroke([at(0.07, 0), at(0.17, 0), at(0.27, 0)], [0.008, 0.012, 0.012], 4))
            for s in (-1, 1):
                for (a0, b0, a1, b1) in ((0.1, 0.0, 0.2, 0.1), (0.15, 0.0, 0.26, 0.1), (0.2, 0.0, 0.305, 0.065)):
                    c.poly(None, stroke([at(a0, s * b0), at((a0 + a1) / 2 + 0.01, s * (b0 + b1) / 2 * 0.8), at(a1, s * b1)], [0.008, 0.009, 0.006], 4))
            c.bar(BLACK, *at(0.3, 0), *at(0.39, 0), 0.022)
    return crests("hollyhock", (0xf0, 0xeb, 0xdd), crest)

def tomoe():
    """Kobayakawa: the mitsudomoe, three commas turning in a round (Wikipedia, Tomoe; Kobayakawa clan: unchecked). Which way theirs turned was not looked up:
    as the pieces turn it on the face where the staff is to the left."""
    def crest(c, x, y):
        for n in range(3):
            a = -math.pi / 2 + n * 2 * math.pi / 3
            # a comma: its head a round, its tail sweeping on round the middle and thinning to a point
            path, widths = [], []
            for s in range(13):
                t = s / 12; b = a + t * 1.75; r = 0.2 + 0.19 * t
                path.append((x + r * math.cos(b), y + r * math.sin(b))); widths.append(0.235 * (1 - t) ** 0.8 + 0.004)
            c.poly(BLACK, stroke(path, widths, 4))
            c.disc(BLACK, x + 0.2 * math.cos(a), y + 0.2 * math.sin(a), 0.1225)
    return crests("tomoe", (0xeb, 0xe6, 0xd6), crest)

def eiraku():
    """Oda Nobunaga: the Eiraku Tsuho coin (the Ming Yongle cash, its legend read top, bottom, right, left) on yellow (Wikipedia, Eiraku Tsuho; Oda Nobunaga: unchecked)."""
    def crest(c, x, y):
        c.disc(BLACK, x, y, 0.43); c.disc(None, x, y, 0.385)
        c.rect(BLACK, x - 0.125, y - 0.125, x + 0.125, y + 0.125); c.rect(None, x - 0.095, y - 0.095, x + 0.095, y + 0.095)
        for (ch, dx, dy) in (("永", 0, -0.25), ("樂", 0, 0.25), ("通", 0.25, 0), ("寳", -0.25, 0)): c.word(BLACK, ch, x + dx, y + dy, 0.2)
    return crests("eiraku", (0xd6, 0xb0, 0x2c), crest)

def ishida():
    """Ishida Mitsunari: dai-ichi dai-man dai-kichi, 大一大万大吉, black on white (Wikipedia, Ishida Mitsunari: unchecked). In one column down the
    cloth, as the pieces have it; his crest groups the six."""
    c = Cloth("ishida", (0xf3, 0xee, 0xe0), NOBORI, 288)
    for n, ch in enumerate("大一大万大吉"): c.word(BLACK, ch, 0.5, (0.09 + n * 0.164) * NOBORI, 0.5)
    return c

def command_flag():
    """The Ming command flag, a ling qi (令旗): a red cloth, a gold disc in its middle with 令 (the order) on it in black, and small even tongues
    of flame along its three free edges, as Ming banners are fringed. Drawn after the common form of such flags; no one flag was copied and no
    source was checked. The cloth's own cut is the game's (weaponview.js 'chinese': its foot rises a little toward the fly)."""
    c = Cloth("commandFlag", (0xc0, 0x39, 0x2b), 0.5 / 0.7)
    k = 0.5 / 0.7
    foot = lambda fx: (1 - 0.15 * fx - 0.008) * k
    deep = 0.075 * k
    def tongue(bx, by, ox, oy, lx, ly, wide):
        """One tongue: its root `wide` along (lx, ly) at (bx, by), licking out along (ox, oy) by `deep` and bent toward the fly."""
        at = lambda along, out: (bx + lx * along + ox * out, by + ly * along + oy * out)
        c.poly(FLAME, smooth([at(0, -0.01), at(wide * 0.1, deep * 0.45), at(wide * 0.62, deep * 0.98), at(wide * 0.72, deep * 0.55), at(wide * 0.96, deep * 0.3), at(wide, -0.01)], 8))
    n = 11
    for i in range(n):
        x0 = 0.02 + i * 0.96 / n
        # along the head, tongues licking up to the edge; along the foot, down to it (the foot rises toward the fly)
        tongue(x0, deep + 0.004, 0, -1, 1, 0, 0.96 / n * 0.92)
        y0, y1 = foot(x0), foot(x0 + 0.96 / n)
        tongue(x0, y0 - deep - 0.004, 0, 1, 1, (y1 - y0) / (0.96 / n), 0.96 / n * 0.92)
    m = 6
    high = foot(1.0) - 2 * deep
    for i in range(m):
        # along the fly, licking out to it
        tongue(1 - deep - 0.004, deep + i * high / m, 1, 0, 0, 1, high / m * 0.92)
    mid = (0.47, 0.49 * k)
    c.disc(FLAME, mid[0], mid[1], 0.215 * k)
    c.word(BLACK, "令", mid[0], mid[1] - 0.006, 0.3 * k)
    return c

made = [f() for f in (royal_england, lilies, burgundy, castile, ermine, rising_sun, command_flag, hollyhock, tomoe, eiraku, ishida)]
os.makedirs(OUT, exist_ok=True)
tiles = [(c, c.save()) for c in made]
print("standards:", ", ".join("%s %dx%d" % (c.name, c.w, c.h) for c, _ in tiles))
if len(sys.argv) > 3:
    # the sheet: each picture over its own ground (as the shader lays it), its name under it
    pad, high = 24, 560
    cells = []
    for c, im in tiles:
        s = min(1.0, 512 / im.height) if im.height > 512 else 1.0
        show = Image.new("RGB", im.size, c.ground); show.paste(im, (0, 0), im)
        if c.aspect > 1.5: show = show.resize((int(im.width * 520 / im.height), 520), Image.LANCZOS)
        cells.append((c.name, show))
    wide = sum(s.width for _, s in cells) + pad * (len(cells) + 1)
    sheet = Image.new("RGB", (wide, high + 40), (70, 72, 76)); d = ImageDraw.Draw(sheet)
    font = ImageFont.truetype(FONT, 20)
    x = pad
    for name, show in cells:
        sheet.paste(show, (x, pad)); d.text((x, high + 4), name, font=font, fill=(235, 235, 235)); x += show.width + pad
    sheet.save(sys.argv[3])
