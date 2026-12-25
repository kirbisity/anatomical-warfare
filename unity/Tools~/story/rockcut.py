"""A mass of rock with rooms and stairs cut out of it, written as slabs: what is left over and under each box of air (make_dunnottar_palace.py, make_dunnottar_deep.py).
`slab` is the generator's own (name, x0, x1, z0, z1, top, bottom, stone), `steps` its list of flights."""
import collections
O = collections.OrderedDict
r4 = lambda v: round(v, 6)

class Rock:
    """A mass standing from `bottom` up to `top` over a rectangle, with boxes of air cut out of it."""
    def __init__(self, slab, steps, name, x0, x1, z0, z1, top, stone="rock", bottom=-6.0):
        self.slab, self.steps = slab, steps
        self.name, self.stone, self.cells = name, stone, [((x0, x1, z0, z1), [(bottom, top)])]
    def cut(self, x0, x1, z0, z1, y0, y1):
        cells = []
        for (a0, a1, c0, c1), spans in self.cells:
            i0, i1, k0, k1 = max(a0, x0), min(a1, x1), max(c0, z0), min(c1, z1)
            if i1 - i0 < 1e-4 or k1 - k0 < 1e-4 or all(t <= y0 + 1e-6 or b >= y1 - 1e-6 for b, t in spans): cells.append(((a0, a1, c0, c1), spans)); continue
            if i0 - a0 > 1e-4: cells.append(((a0, i0, c0, c1), spans))
            if a1 - i1 > 1e-4: cells.append(((i1, a1, c0, c1), spans))
            if k0 - c0 > 1e-4: cells.append(((i0, i1, c0, k0), spans))
            if c1 - k1 > 1e-4: cells.append(((i0, i1, k1, c1), spans))
            left = []
            for b, t in spans:
                if t <= y0 or b >= y1: left.append((b, t)); continue
                if b < y0 - 1e-4: left.append((b, y0))
                if t > y1 + 1e-4: left.append((y1, t))
            cells.append(((i0, i1, k0, k1), left))
        self.cells = cells
    def stair(self, name, x0, z0, x1, z1, y0, y1, width, high=2.3, rise=0.19, proof=True):
        """A stair cut from (x0, z0) at y0 to (x1, z1) at y1, along x or z: each tread its own height of air."""
        if y1 < y0: x0, z0, x1, z1, y0, y1 = x1, z1, x0, z0, y1, y0
        n = max(1, int(round((y1 - y0) / rise))); dx, dz = (x1 - x0) / n, (z1 - z0) / n
        for i in range(n):
            floor = y0 + (y1 - y0) * (i + 1) / n
            ax, az = x0 + dx * i, z0 + dz * i; bx, bz = ax + dx, az + dz
            if abs(dx) > abs(dz): self.cut(min(ax, bx), max(ax, bx), z0 - width / 2, z0 + width / 2, floor, floor + high)
            else: self.cut(x0 - width / 2, x0 + width / 2, min(az, bz), max(az, bz), floor, floor + high)
        if proof: self.steps.append(O(id=name, foot=[r4(x0), r4(z0), r4(y0)], head=[r4(x1), r4(z1), r4(y1)], width=width, steps=n))
    def write(self):
        # (neighbours of the same height joined, so that the stairs' cuts do not shred the mass)
        cells = [(tuple(round(v, 6) for v in r), tuple((round(b, 4), round(t, 4)) for b, t in s)) for r, s in self.cells if s]
        joined = True
        while joined:
            joined = False
            for (lo, hi, k0, k1) in ((0, 1, 2, 3), (2, 3, 0, 1)):
                by = collections.defaultdict(list)
                for r, s in cells: by[(r[k0], r[k1], s)].append(r)
                cells = []
                for (a, b, s), rects in by.items():
                    rects.sort(key=lambda r: r[lo]); run = list(rects[0])
                    for r in rects[1:]:
                        if abs(r[lo] - run[hi]) < 1e-4: run[hi] = r[hi]; joined = True
                        else: cells.append((tuple(run), s)); run = list(r)
                    cells.append((tuple(run), s))
        for (x0, x1, z0, z1), spans in cells:
            for b, t in spans: self.slab(self.name, x0, x1, z0, z1, t, b, self.stone)
