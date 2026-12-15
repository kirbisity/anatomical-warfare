using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Land
{
    /// <summary>
    /// src/env/terrain.js, the pure parts: the land's height function (<see cref="HeightField"/>), where woods stand, the sun past the hills, the near map's values
    /// (<see cref="NearMapBuilder"/>) and the disc's arrays (<see cref="DiscBuilder"/>). All in the JS's axes (right handed); <c>LandMeshes</c> mirrors z once, at the Unity mesh.
    /// </summary>
    public static class EnvTerrain
    {
        /// <summary>The file's envSmooth: smoothstep of value between from and to (clamped).</summary>
        public static double Smooth(double from, double to, double value)
        {
            double t = Math.Min(1, Math.Max(0, (value - from) / (to - from)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>envWoodsAt: where woods stand, 0..1 at a point: broad stands with gaps, the same for the trees planted and the land's colour.</summary>
        public static double WoodsAt(double x, double z, double seed)
        {
            double broad = EnvNoise.Fbm(x / 420, z / 420, seed + 900, 3, false);
            double fine = EnvNoise.Value(x / 60, z / 60, seed + 901);
            return Smooth(0.44, 0.6, broad * 0.8 + fine * 0.2);
        }

        /// <summary>
        /// envSunPast: how much of the sun reaches (x, y, z) past the land itself, 0..1: a ray toward the sun walked in growing steps; the nearest miss, as a share of the distance
        /// walked, is the penumbra. `sun` is the unit direction to it (JS axes).
        /// </summary>
        public static double SunPast(HeightField height, double[] sun, double x, double y, double z)
        {
            double steps = LandTune.TerrainShadowSteps, reach = LandTune.TerrainShadowReach, soft = LandTune.TerrainShadowSoft;
            double flat = JsMath.Hypot(sun[0], sun[2]);
            if (flat < 1e-3) return 1;
            double rise = sun[1] / flat;
            double lit = 1;
            double ratio = JsMath.Pow(reach / 4, 1 / (steps - 1));
            double walked = 4;
            for (int step = 0; step < (int)steps; step++)
            {
                double clear = y + walked * rise - height.At(x + (sun[0] / flat) * walked, z + (sun[2] / flat) * walked);
                lit = Math.Min(lit, 0.5 + clear / (soft * walked));
                if (lit <= 0) return 0;
                walked *= ratio;
            }
            return Math.Min(1, Math.Max(0, lit));
        }
    }

    /// <summary>
    /// envHeightField(terrain, keepOut, field): the land's height function for a place, flat at the fought ground (the lie, from the physics's own `field` where given) out to
    /// keepOut + flatMargin, and rising or falling beyond it with no slope where it starts.
    /// </summary>
    public sealed class HeightField
    {
        private readonly LandPlace _place;
        private readonly double _keepX, _keepZ;
        private readonly LieField _field;

        public HeightField(LandPlace place, double keepOutX, double keepOutZ, LieField field = null)
        {
            _place = place;
            _keepX = keepOutX;
            _keepZ = keepOutZ;
            _field = field;
        }

        /// <summary>The place's height at (x, z) in m.</summary>
        public double At(double x, double z)
        {
            double margin = LandTune.TerrainFlatMargin;
            LandLayer[] layers = _place.Layers;
            double fought;
            if (_field != null && EnvLie.At(_field, x, z, out double inField)) fought = inField;
            else fought = EnvLie.Height(_place, x, z) - (_field != null ? _field.Base : 0);
            double outX = Math.Max(0, Math.Abs(x) - _keepX - margin);
            double outZ = Math.Max(0, Math.Abs(z) - _keepZ - margin);
            double outside = JsMath.Hypot(outX, outZ);
            if (outside <= 0) return fought;
            double y = fought;
            if (_place.HasFall) y -= _place.FallDrop * EnvTerrain.Smooth(_place.FallFrom, _place.FallTo, outside);
            for (int index = 0; index < layers.Length; index++)
            {
                LandLayer layer = layers[index];
                double share = layer.From == 0 ? Math.Max(0, EnvTerrain.Smooth(layer.From, layer.Full, outside) - EnvLie.Fought) : EnvTerrain.Smooth(layer.From, layer.Full, outside);
                if (share <= 0) continue;
                y += share * EnvLie.Roll(_place, layer, index, x, z);
            }
            return y;
        }
    }

    /// <summary>A round or trunk-band shadow to lay on the near map (envBuildNearMap's `shadows`), already moved to where it falls. A field the JS leaves out is NaN.</summary>
    public struct NearShadow
    {
        public bool Band;
        public double X, Z;
        // round
        public double Radius, Depth, SunX, SunZ, Stretch;
        public bool HasOver;
        public double OverX, OverZ, OverRadius;
        // band
        public double ToX, ToZ, Half, Tall;
    }

    /// <summary>A thing standing on the ground that grass does not grow through (envBuildNearMap's `footprints`).</summary>
    public struct NearFootprint
    {
        public double X, Z, HalfX, HalfZ;
    }

    /// <summary>The near map: values (r height m, g grass share, b sun share, a bare; mapSize x mapSize, row 0 at z = -mapHalf) and the cover (RGBA bytes, `Fine` square).</summary>
    public sealed class NearMapData
    {
        public int Size, Fine;
        public float[] Values;
        public byte[] Cover;
    }

    /// <summary>envBuildNearMap: a square map over the middle of the place, mapHalf m each way (the values as the JS holds them before three's half floats).</summary>
    public static class NearMapBuilder
    {
        private static double Of(double value, double fallback) => double.IsNaN(value) ? fallback : value;

        public static NearMapData Build(LandPlace place, HeightField height, double[] sun, NearShadow[] shadows, NearFootprint[] footprints)
        {
            int mapSize = (int)LandTune.TerrainMapSize;
            double mapHalf = LandTune.TerrainMapHalf;
            double texel = (2 * mapHalf) / mapSize;
            var values = new float[mapSize * mapSize * 4];
            // The land's own shadow, on a coarse grid (it is soft and the walk is the dear part), then spread.
            int coarse = mapSize / 8;
            var shade = new float[coarse * coarse];
            // (the load split: the rows on worker threads, here and in the map below; each texel is its own, so the same map)
            System.Threading.Tasks.Parallel.For(0, coarse, row =>
            {
                for (int column = 0; column < coarse; column++)
                {
                    double x = ((column + 0.5) / coarse) * 2 * mapHalf - mapHalf;
                    double z = ((row + 0.5) / coarse) * 2 * mapHalf - mapHalf;
                    shade[row * coarse + column] = (float)EnvTerrain.SunPast(height, sun, x, height.At(x, z) + 0.3, z);
                }
            });
            double ShadeAt(double u, double v)
            {
                double x = Math.Min(coarse - 1.001, Math.Max(0, u * coarse - 0.5));
                double z = Math.Min(coarse - 1.001, Math.Max(0, v * coarse - 0.5));
                double xf = Math.Floor(x), zf = Math.Floor(z);
                int x0 = (int)xf, z0 = (int)zf;
                double fx = x - xf, fz = z - zf;
                double a = shade[z0 * coarse + x0];
                double b = shade[z0 * coarse + x0 + 1];
                double c = shade[(z0 + 1) * coarse + x0];
                double d = shade[(z0 + 1) * coarse + x0 + 1];
                return (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fz;
            }

            // How the land is used (ENV.grass.mosaic): one rule over the whole map, the fought ground with the rest.
            double mosaic = LandTune.GrassMosaic, ragged = LandTune.GrassRagged;
            double kept = !double.IsNaN(place.Kept) ? place.Kept : (!double.IsNaN(place.FloorHeight) ? place.FloorHeight : place.BladeHigh);
            double keptShare = Math.Min(1, kept / ((place.BladeLow + place.BladeHigh) / 2));
            double wear = place.Wear;
            var counted = new double[2048];
            for (int at = 0; at < 2048; at++)
            {
                double cx = ((at * 0.618034) % 1) * 2 * mapHalf - mapHalf;
                double cz = ((at * 0.754878) % 1) * 2 * mapHalf - mapHalf;
                counted[at] = EnvNoise.Fbm(cx / mosaic, cz / mosaic, 79, 3, false);
            }
            Array.Sort(counted);
            double grazed = Math.Min(1, Math.Max(0, Of(place.Grazed, 0)));
            double lawnUnder = grazed > 0 ? counted[(int)Math.Floor(grazed * (counted.Length - 1))] : -1;
            int segments = 0;
            for (int p = 0; p < place.Paths.Length; p++) segments += place.Paths[p].Points.Length / 2 - 1;
            var ax = new double[segments]; var az = new double[segments]; var dxs = new double[segments]; var dzs = new double[segments];
            var lengths = new double[segments]; var halves = new double[segments]; var bys = new double[segments];
            int s = 0;
            for (int p = 0; p < place.Paths.Length; p++)
            {
                LandPath path = place.Paths[p];
                for (int at = 1; at < path.Points.Length / 2; at++)
                {
                    double pax = path.Points[(at - 1) * 2], paz = path.Points[(at - 1) * 2 + 1], pbx = path.Points[at * 2], pbz = path.Points[at * 2 + 1];
                    ax[s] = pax; az[s] = paz; dxs[s] = pbx - pax; dzs[s] = pbz - paz;
                    double len = (pbx - pax) * (pbx - pax) + (pbz - paz) * (pbz - paz);
                    lengths[s] = len != 0 ? len : 1;
                    halves[s] = path.Width / 2;
                    bys[s] = path.By;
                    s++;
                }
            }
            System.Threading.Tasks.Parallel.For(0, mapSize, row =>
            {
                double z = (row + 0.5) * texel - mapHalf;
                for (int column = 0; column < mapSize; column++)
                {
                    double x = (column + 0.5) * texel - mapHalf;
                    int at = (row * mapSize + column) * 4;
                    values[at] = (float)height.At(x, z);
                    double raggedNoise = EnvNoise.Value(x / 2.3, z / 2.3, 77);
                    double patch = EnvNoise.Fbm(x / 5.5, z / 5.5, 78, 3, false);
                    // Where people walk: the yards and the paths, their edges ragged and broken by the ground's own patches.
                    double trodden = 0;
                    for (int y = 0; y < place.Worn.Length; y++)
                    {
                        LandYard yard = place.Worn[y];
                        double cos = JsMath.Cos(yard.Turn);
                        double sin = JsMath.Sin(yard.Turn);
                        double along = ((x - yard.X) * cos + (z - yard.Z) * sin) / yard.Rx;
                        double across = (-(x - yard.X) * sin + (z - yard.Z) * cos) / yard.Rz;
                        trodden = Math.Max(trodden, yard.By * (1 - EnvTerrain.Smooth(0.3, 1.3, JsMath.Hypot(along, across) + (raggedNoise - 0.5) * 0.5 * ragged + (patch - 0.5) * ragged)));
                    }
                    for (int k = 0; k < segments; k++)
                    {
                        if (Math.Abs(x - ax[k] - dxs[k] / 2) > Math.Abs(dxs[k]) / 2 + 4 * halves[k] || Math.Abs(z - az[k] - dzs[k] / 2) > Math.Abs(dzs[k]) / 2 + 4 * halves[k]) continue;
                        double along = Math.Min(1, Math.Max(0, ((x - ax[k]) * dxs[k] + (z - az[k]) * dzs[k]) / lengths[k]));
                        double off = JsMath.Hypot(x - ax[k] - dxs[k] * along, z - az[k] - dzs[k] * along) / halves[k];
                        trodden = Math.Max(trodden, bys[k] * (1 - EnvTerrain.Smooth(0.45, 1.5, off + (raggedNoise - 0.5) * 2 * ragged)));
                    }
                    // The sward: short in the lawns of the mosaic and where it is trodden, at its height in the rank patches.
                    double lawn = Math.Max(grazed > 0 ? 1 - EnvTerrain.Smooth(lawnUnder - 0.025, lawnUnder + 0.025, EnvNoise.Fbm(x / mosaic, z / mosaic, 79, 3, false)) : 0, Math.Min(1, trodden * 1.5));
                    double tall = (1 - (1 - keptShare) * lawn) * (1 - 0.45 * trodden);
                    // Bare earth: in the ground's own patches, more of them the more the land is worn and trodden.
                    double bare = Math.Max(Math.Min(1, wear + trodden), Math.Min(1.5, wear));
                    double worn = Math.Min(1, EnvTerrain.Smooth(0.62 - 0.5 * bare, 0.86 - 0.4 * bare, patch) * (0.4 + 0.6 * EnvTerrain.Smooth(0, 0.35, bare)));
                    tall *= 1 - 0.85 * worn;
                    values[at + 1] = (float)tall;
                    values[at + 2] = (float)ShadeAt((column + 0.5) / mapSize, (row + 0.5) / mapSize);
                    values[at + 3] = (float)worn;
                }
            });

            // What stands over the ground, kept finer than the map (ENV.shadow.coverFine).
            double reachMost = LandTune.ShadowReachMost, underCrown = LandTune.ShadowUnderCrown, atWall = LandTune.ShadowAtWall, wallReach = LandTune.ShadowWallReach;
            int fine = (int)(mapSize * LandTune.ShadowCoverFine);
            double fineTexel = texel / LandTune.ShadowCoverFine;
            var cover = new byte[fine * fine * 4];
            for (int i = 0; i < cover.Length; i++) cover[i] = (i & 3) == 3 ? (byte)0 : (byte)255;

            for (int i = 0; i < shadows.Length; i++)
            {
                NearShadow shadow = shadows[i];
                if (shadow.Band && shadow.Half != 0)
                {
                    // A trunk's band: each texel loses the share of it the band covers.
                    double bx = shadow.ToX - shadow.X;
                    double bz = shadow.ToZ - shadow.Z;
                    double longSq = bx * bx + bz * bz;
                    if (longSq == 0) longSq = 1;
                    double tall = Of(shadow.Tall, 0);
                    double cx = (shadow.X + shadow.ToX) / 2, cz = (shadow.Z + shadow.ToZ) / 2;
                    double half = shadow.Half;
                    double rx = Math.Abs(bx) / 2 + half, rz = Math.Abs(bz) / 2 + half;
                    Range(cx, cz, rx, rz, fineTexel, fine, mapHalf, fineTexel, out int c0, out int c1, out int r0, out int r1);
                    for (int row = r0; row <= r1; row++)
                    {
                        for (int column = c0; column <= c1; column++)
                        {
                            int at = (row * fine + column) * 4;
                            double dx = (column + 0.5) * fineTexel - mapHalf - cx;
                            double dz = (row + 0.5) * fineTexel - mapHalf - cz;
                            double along = Math.Min(1, Math.Max(0, ((dx + bx / 2) * bx + (dz + bz / 2) * bz) / longSq));
                            double off = JsMath.Hypot(dx + bx / 2 - bx * along, dz + bz / 2 - bz * along);
                            double covered = Math.Min(1, Math.Min(2 * half, fineTexel) / fineTexel) * Math.Min(1, Math.Max(0, (half + fineTexel / 2 - off) / fineTexel));
                            cover[at + 2] = ToByte(cover[at + 2] * (1 - covered));
                            cover[at + 3] = ToByte(Math.Max(cover[at + 3], Math.Min(255, (255 * along * tall) / reachMost)));
                        }
                    }
                    continue;
                }
                double stretch = Of(shadow.Stretch, 1);
                double sunX = Of(shadow.SunX, 1), sunZ = Of(shadow.SunZ, 0);
                {
                    Range(shadow.X, shadow.Z, shadow.Radius * stretch, shadow.Radius * stretch, 0, fine, mapHalf, fineTexel, out int c0, out int c1, out int r0, out int r1);
                    for (int row = r0; row <= r1; row++)
                    {
                        for (int column = c0; column <= c1; column++)
                        {
                            int at = (row * fine + column) * 4;
                            double dx = (column + 0.5) * fineTexel - mapHalf - shadow.X;
                            double dz = (row + 0.5) * fineTexel - mapHalf - shadow.Z;
                            double inside = 1 - EnvTerrain.Smooth(0.45, 1, JsMath.Hypot(dx * sunZ - dz * sunX, (dx * sunX + dz * sunZ) / stretch) / shadow.Radius);
                            cover[at + 1] = ToByte(cover[at + 1] * (1 - shadow.Depth * inside));
                        }
                    }
                }
                if (shadow.HasOver)
                {
                    Range(shadow.OverX, shadow.OverZ, shadow.OverRadius, shadow.OverRadius, 0, fine, mapHalf, fineTexel, out int c0, out int c1, out int r0, out int r1);
                    for (int row = r0; row <= r1; row++)
                    {
                        for (int column = c0; column <= c1; column++)
                        {
                            int at = (row * fine + column) * 4;
                            double dx = (column + 0.5) * fineTexel - mapHalf - shadow.OverX;
                            double dz = (row + 0.5) * fineTexel - mapHalf - shadow.OverZ;
                            cover[at] = ToByte(cover[at] * (1 - (1 - underCrown) * (1 - EnvTerrain.Smooth(0.3, 1.1, JsMath.Hypot(dx, dz) / shadow.OverRadius))));
                        }
                    }
                }
            }

            // What stands on the ground: no grass through it, the earth bare at its foot, half the sky hidden beside it.
            for (int i = 0; i < footprints.Length; i++)
            {
                NearFootprint print = footprints[i];
                Range(print.X, print.Z, print.HalfX, print.HalfZ, 1.2, mapSize, mapHalf, texel, out int c0, out int c1, out int r0, out int r1);
                for (int row = r0; row <= r1; row++)
                {
                    for (int column = c0; column <= c1; column++)
                    {
                        double dx = (column + 0.5) * texel - mapHalf - print.X;
                        double dz = (row + 0.5) * texel - mapHalf - print.Z;
                        double inside = 1 - EnvTerrain.Smooth(0, 1.2, Outside(print, dx, dz));
                        int at = (row * mapSize + column) * 4;
                        values[at + 1] = (float)(values[at + 1] * (1 - inside));
                        values[at + 3] = (float)Math.Max(values[at + 3], inside * 0.7);
                    }
                }
                Range(print.X, print.Z, print.HalfX, print.HalfZ, wallReach, fine, mapHalf, fineTexel, out c0, out c1, out r0, out r1);
                for (int row = r0; row <= r1; row++)
                {
                    for (int column = c0; column <= c1; column++)
                    {
                        int at = (row * fine + column) * 4;
                        double dx = (column + 0.5) * fineTexel - mapHalf - print.X;
                        double dz = (row + 0.5) * fineTexel - mapHalf - print.Z;
                        cover[at] = ToByte(Math.Min(cover[at], 255 * (atWall + (1 - atWall) * EnvTerrain.Smooth(0, wallReach, Outside(print, dx, dz)))));
                    }
                }
            }
            for (int at = 1; at < cover.Length; at += 4) cover[at] = (byte)(255 - cover[at]);
            return new NearMapData { Size = mapSize, Fine = fine, Values = values, Cover = cover };
        }

        private static double Outside(NearFootprint print, double dx, double dz) =>
            JsMath.Hypot(Math.Max(0, Math.Abs(dx) - print.HalfX), Math.Max(0, Math.Abs(dz) - print.HalfZ));

        /// <summary>A Uint8Array element's store: ToUint8 of the number (truncated; the values here stay in 0..255).</summary>
        private static byte ToByte(double value) => (byte)(uint)((long)Math.Truncate(double.IsNaN(value) ? 0 : value) & 0xff);

        /// <summary>The texel range a stamp covers (the JS `stamp` and `stampFine`).</summary>
        private static void Range(double x, double z, double halfX, double halfZ, double soft, int size, double mapHalf, double texel, out int c0, out int c1, out int r0, out int r1)
        {
            c0 = (int)Math.Max(0, Math.Floor((x - halfX - soft + mapHalf) / texel));
            c1 = (int)Math.Min(size - 1, Math.Ceiling((x + halfX + soft + mapHalf) / texel));
            r0 = (int)Math.Max(0, Math.Floor((z - halfZ - soft + mapHalf) / texel));
            r1 = (int)Math.Min(size - 1, Math.Ceiling((z + halfZ + soft + mapHalf) / texel));
        }
    }

    /// <summary>envBuildTerrain's arrays: the disc of rings x sectors quads out to `reach` m, one vertex at the middle (JS axes, float32 as the JS holds them).</summary>
    public sealed class DiscData
    {
        public float[] Position, Normal, Shade, Woods;
        public uint[] Index;
    }

    public static class DiscBuilder
    {
        public static DiscData Build(LandPlace place, HeightField height, double[] sun)
        {
            int rings = (int)LandTune.TerrainRings, sectors = (int)LandTune.TerrainSectors;
            double inner = LandTune.TerrainInner, reach = LandTune.TerrainReach;
            double ratio = JsMath.Pow(reach / inner, 1.0 / (rings - 1));
            int count = 1 + rings * sectors;
            var position = new float[count * 3];
            var normal = new float[count * 3];
            var shade = new float[count];
            var woods = new float[count];
            normal[1] = 1;
            shade[0] = 1;
            double seed = place.Seed;
            double woodsFrom = place.WoodsFrom;
            // (the load split: each ring's radius as the walk out made it, then the rings on worker threads; each vertex is its own, so the same land)
            var radii = new double[rings];
            double walk = inner;
            for (int ring = 0; ring < rings; ring++) { radii[ring] = walk; walk *= ratio; }
            System.Threading.Tasks.Parallel.For(0, rings, ring =>
            {
                double radius = radii[ring];
                // The slope is measured over about a quad's width, so the shading is as smooth as the mesh.
                double reachOut = Math.Max(0.5, radius * 0.03);
                for (int sector = 0; sector < sectors; sector++)
                {
                    // Alternate rings are turned half a sector: the triangles are near equilateral and show no spokes.
                    double angle = ((sector + (ring % 2) * 0.5) / sectors) * Math.PI * 2;
                    double x = JsMath.Cos(angle) * radius;
                    double z = JsMath.Sin(angle) * radius;
                    double y = height.At(x, z);
                    int at = 1 + ring * sectors + sector;
                    position[at * 3] = (float)x;
                    position[at * 3 + 1] = (float)y;
                    position[at * 3 + 2] = (float)z;
                    double dx = (height.At(x + reachOut, z) - height.At(x - reachOut, z)) / (2 * reachOut);
                    double dz = (height.At(x, z + reachOut) - height.At(x, z - reachOut)) / (2 * reachOut);
                    double length = JsMath.Hypot(dx, 1, dz);
                    normal[at * 3] = (float)(-dx / length);
                    normal[at * 3 + 1] = (float)(1 / length);
                    normal[at * 3 + 2] = (float)(-dz / length);
                    shade[at] = (float)EnvTerrain.SunPast(height, sun, x, y + 0.3, z);
                    woods[at] = radius > woodsFrom ? (float)(place.WoodsCover * EnvTerrain.WoodsAt(x, z, seed) * EnvTerrain.Smooth(woodsFrom, woodsFrom * 2.5, radius)) : 0;
                }
            });
            var index = new uint[sectors * 3 + (rings - 1) * sectors * 6];
            int n = 0;
            for (int sector = 0; sector < sectors; sector++)
            {
                index[n++] = 0;
                index[n++] = (uint)(1 + ((sector + 1) % sectors));
                index[n++] = (uint)(1 + sector);
            }
            for (int ring = 0; ring < rings - 1; ring++)
            {
                for (int sector = 0; sector < sectors; sector++)
                {
                    int next = (sector + 1) % sectors;
                    uint a = (uint)(1 + ring * sectors + sector);
                    uint b = (uint)(1 + ring * sectors + next);
                    uint c = (uint)(1 + (ring + 1) * sectors + sector);
                    uint d = (uint)(1 + (ring + 1) * sectors + next);
                    // The outer ring is turned half a sector one way or the other; the diagonal follows it.
                    if (ring % 2 == 0)
                    {
                        index[n++] = a; index[n++] = b; index[n++] = c;
                        index[n++] = b; index[n++] = d; index[n++] = c;
                    }
                    else
                    {
                        index[n++] = a; index[n++] = d; index[n++] = c;
                        index[n++] = a; index[n++] = b; index[n++] = d;
                    }
                }
            }
            return new DiscData { Position = position, Normal = normal, Shade = shade, Woods = woods, Index = index };
        }
    }
}
