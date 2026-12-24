// src/weapons.js's functions (slice C6b.1), in the source's order; its tables are WeaponsTables (C6a, t.Weapons). Behaviour is the source's,
// its bugs too (PARITY.md, source quirks): `undefined` reads as null (`x ?? d`), as NaN where the source does arithmetic on it, and as false
// where it is tested for truth. The module's private tables the port spells out (SHAFT_FLEX, NO_BUILD) are checked against the source text by
// the golden (Tools~/golden/weapons-fns.mjs). Its module scratch (`measured`, the `sample*` arrays: ENGINE-DESIGN 1.3, Scratch) is local to
// each call here; its memos (`bendReaches`, `LEVEL_CUTS`) and NO_BUILD's one object are the world's WeaponsMemo (world.Memo.Weapons, D15).
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public static partial class Weapons
    {
        // weapons.js:2753 SHAFT_FLEX: ShaftFlexPulse, ShaftFlexDefaultSeconds, generated (Tools~/gen-physicsconsts.mjs, Gear/GearConsts.g.cs).

        /// <summary>Math.SQRT1_2 (weapons.js:3065), the correctly rounded √½ (the golden checks it against V8's).</summary>
        public const double Sqrt1Over2 = 0.7071067811865476;

        // ---- JS reads of a value that may be undefined ----------------------------------------------------------------------------------------

        private static double N(double? x) => x ?? double.NaN;

        private static bool Truthy(double? x) => x.HasValue && x.Value != 0 && !double.IsNaN(x.Value);

        private static bool Truthy(double x) => x != 0 && !double.IsNaN(x);

        private static bool Truthy(bool? x) => x == true;

        private static bool Truthy(string x) => !string.IsNullOrEmpty(x);

        /// <summary>`o[key] !== undefined` on a table object (absent: undefined; present holding null: defined).</summary>
        private static bool Defined(TableRecord o, string key) => o != null && !o.IsUndefined(key);

        /// <summary>`o[key]` read as a number (BLADES.bleed's tables by a runtime key): an absent key is undefined, which arithmetic reads as NaN.</summary>
        private static double Key(TableRecord o, string key) => o.Get(key) is double d ? d : double.NaN;

        // ---- weapons.js:438 ---------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// cartridgeRecoil({ bulletKg, muzzle, chargeKg, gasSpeed = 1.7, gasShare = 1 }) (N·s). An absent bulletKg, muzzle or chargeKg is undefined
        /// in the source, NaN here; an absent gasSpeed or gasShare is null (its default).
        /// </summary>
        public static double CartridgeRecoil(double bulletKg, double muzzle, double chargeKg, double? gasSpeed = null, double? gasShare = null)
        {
            double speed = gasSpeed ?? 1.7;
            double share = gasShare ?? 1;
            return bulletKg * muzzle + chargeKg * muzzle * speed * share;
        }

        /// <summary>
        /// What a bow gives an arrow (Klopsteg 1943; Kooi 1983): stored = fullness x draw weight x (draw length - brace); kept = what the limbs' hysteresis leaves x m / (m + virtual mass).
        /// <paramref name="arrowKg"/> null: its own arrow. The builds are data (tables/weapons.json `cast`); where they come from:
        /// <para>Horn composites (all): `kept` 0.91, the heavier bows in Karpowicz's tests (atarn.org, seven bows of 67-136 lb over 13-100 g arrows), whose stored energy is 0.50-0.55 of draw
        /// weight x stroke: so 0.52-0.55 here, no longer 0.57-0.6. Ottoman: 90-160 lb common in war and war arrows of 300-650 grains (19-42 g) after the same author: 110 lb and 40 g, 28.7 in drawn,
        /// ears of ~27 g (their virtual mass, 13 g). Mongol: longer stiff ears (~40 g, an estimate), a 65 g arrow, 100 lb (no measured war bow found: a common man's, in the Ottoman range).
        /// Ming: ~100 lb (the manuals' 70-120), ears of ~55 g and a 90 g arrow (estimates). Manchu: 130 lb (the regulations' 8-12 li, 107-160 lb), ears near 30 cm long with string bridges, ~80 g each,
        /// a string of ~24 g (estimates); its war arrow ~100-105 cm, 11-13 mm and 80-120 g, most near 100 (Dekker, mandarinmansion.com, on zhanjian): 110 g, no longer 140, which are the largest known.</para>
        /// <para>Wood: `kept` 0.85. Longbow: 135 lb, `fullness` 0.45 (a warbow of 90 lb at 32 in stores 118 J, customthumbrings.com 2018: 0.455), its tips set by two speeds in Strickland and Hardy (62.25 m/s
        /// with 57.8 g at 150 lb, 47.2 with 102 g at 144 lb); war arrow 95 g, 78 cm, 11.5 mm. Yumi: ~100 lb (period war bows are put anywhere from 70 to near 200 lb; one early Edo bow measured 196), long limbs that
        /// move a fair mass (an estimate); ya of 86-97 cm, 90 g. The common self bow: estimates throughout.</para>
        /// <para>Heads (`points`, widths): the narrow one for armour, a broad one for flesh; estimates from surviving heads, not measured for each people.</para>
        /// </summary>
        public static BowCastResult BowCast(Tables t, WeaponSpec spec, double share = 1, double? arrowKg = null)
        {
            WeaponCast cast = spec?.Cast;
            ArrowTable arrow = t.Weapons.Arrow;
            if (cast == null)
            {
                // A bow with no build given: the reference war arrow (ARROW) at its speed, by the share of the draw.
                double referenceKg = (2 * arrow.Joules) / JsMath.Pow(arrow.Speed, 2);
                return new BowCastResult(0, arrow.Joules, 1, arrow.Joules * share, referenceKg, arrow.Speed * JsMath.Sqrt(share));
            }
            double kg = arrowKg ?? cast.ArrowKg;
            double stroke = cast.DrawLength - cast.Brace;
            double stored = cast.Fullness * N(spec.DrawN) * stroke;
            double efficiency = (cast.Kept * kg) / (kg + cast.VirtualKg);
            double joules = stored * efficiency * share;
            return new BowCastResult(stroke, stored, efficiency, joules, kg, JsMath.Sqrt((2 * joules) / kg));
        }

        // ---- weapons.js:1735 --------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// buildOf(spec, shaftFrom) (weapons.js:1735): the weapon's build (a fresh object), or NO_BUILD for one that does not wear here: the one
        /// object <paramref name="memo"/> holds (memo.NoBuild, per world), the same each call. `ShaftRadius` is null where the source's is undefined
        /// (no own radius and no spec radius: no table weapon); Build.ShaftRadius holds that undefined (E1: written `{u:1}`).
        /// </summary>
        public static Build BuildOf(WeaponsMemo memo, WeaponSpec spec, double shaftFrom)
        {
            if (Truthy(spec.Ranged) || Truthy(spec.Bow) || spec.Rope != null || Truthy(spec.Mounted) || Truthy(spec.Tethered)) return memo.NoBuild;
            WeaponBuild own = spec.Build;
            bool edged = !Truthy(spec.Brittle) && Edged(spec.Harm);
            double strikeFrom = N(spec.StrikeFrom);
            bool hafted = strikeFrom >= shaftFrom || strikeFrom < 0;
            string edge = Defined(own, "edge") ? own.Edge : edged ? "steel" : null;
            string shaft = Defined(own, "shaft") ? own.Shaft : hafted ? "hardwood" : null;
            string blade = Defined(own, "blade") ? own.Blade : Truthy(edge) && !Truthy(shaft) ? edge : null;
            return new Build
            {
                Edge = edge, Blade = blade, Shaft = shaft, ShaftRadius = own?.ShaftRadius ?? spec.Radius, Langets = own?.Langets ?? 0,
                Section = own?.Section,
            };
        }

        /// <summary>`Object.values(spec.harm ?? {}).some((mix) => (mix.cut ?? 0) > 0 || (mix.pierce ?? 0) > 0)`, in the harm's key order.</summary>
        private static bool Edged(WeaponHarm harm)
        {
            if (harm == null) return false;
            for (int i = 0; i < harm.Keys.Count; i++)
            {
                string key = harm.Keys[i];
                double? cut, pierce;
                if (key == "swing" && harm.Swing != null && !harm.IsUndefined(key)) { cut = harm.Swing.Cut; pierce = harm.Swing.Pierce; }
                else if (key == "thrust" && harm.Thrust != null && !harm.IsUndefined(key)) { cut = harm.Thrust.Cut; pierce = harm.Thrust.Pierce; }
                else throw new InvalidOperationException("weapons.js buildOf: harm." + key + " is not an object (TypeError in JS)");
                if ((cut ?? 0) > 0 || (pierce ?? 0) > 0) return true;
            }
            return false;
        }

        /// <summary>freeShaft(spec, build) (weapons.js:1754): the free wood ahead of the front hand (m), null for a weapon that is all pole.</summary>
        public static double? FreeShaft(WeaponSpec spec, Build build)
        {
            double strikeFrom = N(spec.StrikeFrom);
            if (strikeFrom < 0) return null;
            double length = N(spec.Length);
            double headFrom = Truthy(spec.Head) ? length - spec.Head.Value : strikeFrom + (spec.PointFrom ?? 0) * (length - strikeFrom);
            return Js.Max(0.1, headFrom - build.Langets);
        }

        // ---- weapons.js:1905 shields ------------------------------------------------------------------------------------------------------------

        /// <summary>shieldReach(spec) (weapons.js:1905): its radius (null where it has none), or a shaped shield's half-diagonal.</summary>
        public static double? ShieldReach(ShieldSpec spec) => Truthy(spec.Shape) ? JsMath.Hypot(N(spec.Width) / 2, N(spec.Height) / 2) : spec.Radius;

        private static bool Shaped(ShieldDisc shield) => shield.Spec != null && Truthy(shield.Spec.Shape);

        /// <summary>shieldClosest(p, shield) (weapons.js:1914): the point of the shield nearest p (a new array).</summary>
        public static double[] ShieldClosest(double[] p, ShieldDisc shield)
        {
            ShieldSpec spec = shield.Spec;
            if (!Shaped(shield))
            {
                double[] offset = V3.Sub(p, shield.Centre);
                double height = V3.Dot(offset, shield.Normal);
                double[] flat = V3.Sub(offset, V3.Scale(shield.Normal, height));
                double outward = V3.Length(flat);
                double radius = N(shield.Radius);
                return outward <= radius ? V3.Add(shield.Centre, flat) : V3.Add(shield.Centre, V3.Scale(flat, radius / outward));
            }
            double curve = N(spec.Curve);
            double tall = N(spec.Height);
            double[] axis = V3.Sub(shield.Centre, V3.Scale(shield.Normal, curve));
            double[] d = V3.Sub(p, axis);
            double up = Js.Max(-tall / 2, Js.Min(tall / 2, V3.Dot(d, shield.Up)));
            double most = N(spec.Width) / 2 / curve;
            double angle = Js.Max(-most, Js.Min(most, JsMath.Atan2(V3.Dot(d, shield.Across), V3.Dot(d, shield.Normal))));
            double[] round = V3.Add(V3.Scale(shield.Normal, JsMath.Cos(angle) * curve), V3.Scale(shield.Across, JsMath.Sin(angle) * curve));
            return V3.Add(axis, V3.Add(V3.Scale(shield.Up, up), round));
        }

        /// <summary>behindShield(p, shield) (weapons.js:1936): behind its face and within its outline.</summary>
        public static bool BehindShield(double[] p, ShieldDisc shield)
        {
            ShieldSideResult side = ShieldSide(p, shield);
            return side.Inside && side.Height < 0;
        }

        /// <summary>weapons.js:1943 `measured`: measureSide's answer (module scratch in the source; a local here).</summary>
        private struct Measured
        {
            public bool Inside;
            public double Height;
            public double OnX, OnY, OnZ;
            public double OutX, OutY, OutZ;
        }

        /// <summary>measureSide(px, py, pz, shield) (weapons.js:1950), into <paramref name="m"/>.</summary>
        private static void MeasureSide(double px, double py, double pz, ShieldDisc shield, ref Measured m)
        {
            ShieldSpec spec = shield.Spec;
            double[] centre = shield.Centre;
            double[] normal = shield.Normal;
            if (!Shaped(shield))
            {
                // A flat disc: the point's offset from the centre, less its height over the face, held within the radius.
                double radius = N(shield.Radius);
                double ox = px - centre[0];
                double oy = py - centre[1];
                double oz = pz - centre[2];
                double over = ox * normal[0] + oy * normal[1] + oz * normal[2];
                double fx = ox - normal[0] * over;
                double fy = oy - normal[1] * over;
                double fz = oz - normal[2] * over;
                double outward = JsMath.Sqrt(fx * fx + fy * fy + fz * fz);
                if (outward <= radius)
                {
                    m.OnX = centre[0] + fx;
                    m.OnY = centre[1] + fy;
                    m.OnZ = centre[2] + fz;
                }
                else
                {
                    double squeeze = radius / outward;
                    m.OnX = centre[0] + fx * squeeze;
                    m.OnY = centre[1] + fy * squeeze;
                    m.OnZ = centre[2] + fz * squeeze;
                }
                double rx = m.OnX - centre[0];
                double ry = m.OnY - centre[1];
                double rz = m.OnZ - centre[2];
                m.Inside = JsMath.Sqrt(rx * rx + ry * ry + rz * rz) < radius - 1e-3;
                m.OutX = normal[0];
                m.OutY = normal[1];
                m.OutZ = normal[2];
            }
            else
            {
                // A curved rectangle bending back round an upright axis.
                double[] up = shield.Up;
                double[] across = shield.Across;
                double curve = N(spec.Curve);
                double tall = N(spec.Height);
                double ax = centre[0] - normal[0] * curve;
                double ay = centre[1] - normal[1] * curve;
                double az = centre[2] - normal[2] * curve;
                double dx = px - ax;
                double dy = py - ay;
                double dz = pz - az;
                double rise = Js.Max(-tall / 2, Js.Min(tall / 2, dx * up[0] + dy * up[1] + dz * up[2]));
                double most = N(spec.Width) / 2 / curve;
                double around = Js.Max(-most, Js.Min(most, JsMath.Atan2(dx * across[0] + dy * across[1] + dz * across[2], dx * normal[0] + dy * normal[1] + dz * normal[2])));
                double cos = JsMath.Cos(around) * curve;
                double sin = JsMath.Sin(around) * curve;
                double onX = ax + (up[0] * rise + (normal[0] * cos + across[0] * sin));
                double onY = ay + (up[1] * rise + (normal[1] * cos + across[1] * sin));
                double onZ = az + (up[2] * rise + (normal[2] * cos + across[2] * sin));
                m.OnX = onX;
                m.OnY = onY;
                m.OnZ = onZ;
                double ex = onX - ax;
                double ey = onY - ay;
                double ez = onZ - az;
                double height = ex * up[0] + ey * up[1] + ez * up[2];
                double angle = JsMath.Atan2(ex * across[0] + ey * across[1] + ez * across[2], ex * normal[0] + ey * normal[1] + ez * normal[2]);
                m.Inside = Math.Abs(height) < tall / 2 - 1e-3 && Math.Abs(angle) < N(spec.Width) / 2 / curve - 1e-3;
                double bend = 1 / curve;
                m.OutX = (ex - up[0] * height) * bend;
                m.OutY = (ey - up[1] * height) * bend;
                m.OutZ = (ez - up[2] * height) * bend;
            }
            m.Height = (px - m.OnX) * m.OutX + (py - m.OnY) * m.OutY + (pz - m.OnZ) * m.OutZ;
        }

        /// <summary>shieldSide's result (weapons.js:2024): `{ onShield, inside, outward, height }`.</summary>
        private sealed class ShieldSideResult
        {
            public double[] OnShield;
            public bool Inside;
            public double[] Outward;
            public double Height;
        }

        /// <summary>shieldSide(p, shield) (weapons.js:2021).</summary>
        private static ShieldSideResult ShieldSide(double[] p, ShieldDisc shield)
        {
            var m = new Measured();
            MeasureSide(p[0], p[1], p[2], shield, ref m);
            double[] outward = Shaped(shield) ? new[] { m.OutX, m.OutY, m.OutZ } : shield.Normal;
            return new ShieldSideResult { OnShield = new[] { m.OnX, m.OnY, m.OnZ }, Inside = m.Inside, Outward = outward, Height = m.Height };
        }

        /// <summary>
        /// An exact early-out for <see cref="ShieldContact"/> (no source counterpart; a port-side speed-up with no effect on any result): true only
        /// when the segment (a = <paramref name="x"/>[<paramref name="ia"/>], b = <paramref name="x"/>[<paramref name="ib"/>], three doubles each)
        /// of this radius is proved clear of the shield, so ShieldContact would return null; false whenever there is any doubt (then the caller
        /// runs ShieldContact as before). It reads, never writes.
        /// The proof. Every point the measure puts on the shield (its `on`) lies within <c>rs</c> of the disc's centre: a flat disc's by the
        /// clamp to its radius; a curved rectangle's because on it the offset from the centre is up*rise + curve*((cos-1)*normal + sin*across),
        /// of length sqrt(rise^2 + chord^2) with |rise| at most tall/2 and chord at most the arc, width/2 (the frame unit and square, checked).
        /// If the whole segment is further than rs + radius + margin from the centre then, for every sample: (1) one outside the outline has
        /// depth radius - |p - on| &lt; 0; (2) one inside it and in front has height = |p - on| (the offset is along the outward direction there:
        /// a flat disc's by construction, a curved one's because the rise is unclamped and `on` is the nearest point of the cylinder), more
        /// than radius, so depth &lt; 0; (3) one inside and behind counts only if another sample is inside and in front (`through`), and
        /// then the straight segment between the two crosses the shield's surface (a convex disc, or a wedge narrower than a half turn
        /// over a strip), a point nearer the centre than rs, a contradiction. So no depth is above 0 and ShieldContact returns null. The
        /// margin (2 cm, against rounding of about 1e-15) covers the 1e-3 inside threshold and every rounding; a NaN anywhere fails the
        /// final comparison, so it never skips.
        /// </summary>
        public static bool ShieldClear(double[] x, int ia, int ib, ShieldDisc shield, double radius)
        {
            ShieldSpec spec = shield.Spec;
            if (spec == null || !shield.Radius.HasValue) return false;
            double[] n = shield.Normal;
            double[] c = shield.Centre;
            double nn = n[0] * n[0] + n[1] * n[1] + n[2] * n[2];
            if (!(Math.Abs(nn - 1) < 1e-6)) return false;
            double rs = shield.Radius.Value;
            if (Shaped(shield))
            {
                double[] up = shield.Up;
                double[] across = shield.Across;
                double curve = N(spec.Curve);
                double tall = N(spec.Height);
                double wide = N(spec.Width);
                if (!(curve > 0) || !(wide / 2 / curve < 1.5) || !(tall > 0) || !(wide > 0)) return false;
                double uu = up[0] * up[0] + up[1] * up[1] + up[2] * up[2];
                double aa = across[0] * across[0] + across[1] * across[1] + across[2] * across[2];
                double un = up[0] * n[0] + up[1] * n[1] + up[2] * n[2];
                double ua = up[0] * across[0] + up[1] * across[1] + up[2] * across[2];
                double an = across[0] * n[0] + across[1] * n[1] + across[2] * n[2];
                if (!(Math.Abs(uu - 1) < 1e-6 && Math.Abs(aa - 1) < 1e-6 && Math.Abs(un) < 1e-6 && Math.Abs(ua) < 1e-6 && Math.Abs(an) < 1e-6)) return false;
                rs = JsMath.Sqrt(tall * tall / 4 + wide * wide / 4);
            }
            double ax = x[ia * 3], ay = x[ia * 3 + 1], az = x[ia * 3 + 2];
            double lx = x[ib * 3] - ax, ly = x[ib * 3 + 1] - ay, lz = x[ib * 3 + 2] - az;
            double ll = lx * lx + ly * ly + lz * lz;
            double cx = c[0] - ax, cy = c[1] - ay, cz = c[2] - az;
            double t = ll > 0 ? (cx * lx + cy * ly + cz * lz) / ll : 0;
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            double dx = cx - lx * t, dy = cy - ly * t, dz = cz - lz * t;
            double limit = rs + (radius > 0 ? radius : 0) + 0.02;
            return dx * dx + dy * dy + dz * dz > limit * limit;
        }

        /// <summary>
        /// shieldContact(a, b, shield, radius) (weapons.js:2042): a segment of this radius against a shield, sampled along it; null if clear.
        /// The source's sample arrays (module scratch, :2028-2032) are this call's own.
        /// </summary>
        public static ShieldContactResult ShieldContact(double[] a, double[] b, ShieldDisc shield, double radius)
        {
            // A ball (a fist) is one point; a blade a point every 8 cm or so.
            // (V3.Length(V3.Sub(b, a)), the same operations without the array)
            double lx = b[0] - a[0], ly = b[1] - a[1], lz = b[2] - a[2];
            double length = JsMath.Sqrt(lx * lx + ly * ly + lz * lz);
            double samples = length < 1e-6 ? 0 : Js.Max(4, Js.Min(24, Math.Ceiling(length / 0.08)));
            // (the samples: this call's own, on the stack; every slot read was written first, indexes 0..samples)
            Span<bool> sampleInside = stackalloc bool[25];
            Span<double> sampleHeight = stackalloc double[25];
            Span<double> sampleOn = stackalloc double[75];
            Span<double> sampleOut = stackalloc double[75];
            Span<double> sampleAt = stackalloc double[75];
            var m = new Measured();
            bool before = false;
            bool behind = false;
            for (int index = 0; index <= samples; index += 1)
            {
                double along = Truthy(samples) ? index / samples : 0;
                int at = index * 3;
                double px = a[0] + (b[0] - a[0]) * along;
                double py = a[1] + (b[1] - a[1]) * along;
                double pz = a[2] + (b[2] - a[2]) * along;
                MeasureSide(px, py, pz, shield, ref m);
                sampleAt[at] = px;
                sampleAt[at + 1] = py;
                sampleAt[at + 2] = pz;
                sampleOn[at] = m.OnX;
                sampleOn[at + 1] = m.OnY;
                sampleOn[at + 2] = m.OnZ;
                sampleOut[at] = m.OutX;
                sampleOut[at + 1] = m.OutY;
                sampleOut[at + 2] = m.OutZ;
                sampleHeight[index] = m.Height;
                sampleInside[index] = m.Inside;
                if (m.Inside)
                {
                    if (m.Height >= 0) before = true;
                    else behind = true;
                }
            }
            bool through = before && behind;
            bool flat = !Shaped(shield);
            double bestDepth = 0;
            int bestIndex = -1;
            bool bestOutward = true;
            double awayX = 0;
            double awayY = 0;
            double awayZ = 0;
            for (int index = 0; index <= samples; index += 1)
            {
                int at = index * 3;
                double depth;
                bool outward = true;
                double x = sampleOut[at];
                double y = sampleOut[at + 1];
                double z = sampleOut[at + 2];
                if (sampleInside[index] && (sampleHeight[index] >= 0 || through))
                {
                    depth = radius - sampleHeight[index];
                }
                else if (!sampleInside[index])
                {
                    double ox = sampleAt[at] - sampleOn[at];
                    double oy = sampleAt[at + 1] - sampleOn[at + 1];
                    double oz = sampleAt[at + 2] - sampleOn[at + 2];
                    double distance = JsMath.Sqrt(ox * ox + oy * oy + oz * oz);
                    depth = radius - distance;
                    if (distance > 1e-6)
                    {
                        double scale = 1 / distance;
                        x = ox * scale;
                        y = oy * scale;
                        z = oz * scale;
                        outward = false;
                    }
                }
                else continue;
                if (depth > 0 && (bestIndex < 0 || depth > bestDepth))
                {
                    bestDepth = depth;
                    bestIndex = index;
                    bestOutward = outward;
                    awayX = x;
                    awayY = y;
                    awayZ = z;
                }
            }
            if (bestIndex < 0) return null;
            int best = bestIndex * 3;
            // (A flat shield's outward is its own normal, the very array; an offset's away is new.)
            double[] away = bestOutward && flat ? shield.Normal : new[] { awayX, awayY, awayZ };
            return new ShieldContactResult(bestDepth, new[] { sampleOn[best], sampleOn[best + 1], sampleOn[best + 2] }, Truthy(samples) ? bestIndex / samples : 0,
                new[] { sampleAt[best], sampleAt[best + 1], sampleAt[best + 2] }, away);
        }

        // ---- weapons.js:2489 bleeding, bullets --------------------------------------------------------------------------------------------------

        /// <summary>bleedRate(kind, joules, zone) (weapons.js:2489): an unknown kind or zone reads undefined, so NaN, as the source.</summary>
        public static double BleedRate(Tables t, string kind, double joules, string zone)
        {
            BladesBleed spec = t.Weapons.Blades.Bleed;
            double excess = Js.Max(0, joules - Key(spec.From, kind));
            double through = Key(spec.Through, zone);
            return through * (1 - JsMath.Exp(-excess / through)) * Key(spec.PerJoule, kind) * Key(spec.Zone, zone);
        }

        /// <summary>bleedToLose(left, seconds) (weapons.js:2497).</summary>
        public static double BleedToLose(Tables t, double left, double seconds)
        {
            double clot = t.Weapons.Blades.ClotSeconds;
            return Js.Max(0, left) / (clot * (1 - JsMath.Exp(-seconds / clot)));
        }

        /// <summary>bulletRatingAt(spec, region) (weapons.js:2569): what the kit is proof against there (J), or null.</summary>
        public static double? BulletRatingAt(Tables t, OutfitSpec spec, string region) =>
            region == "limb" && !Truthy(spec?.Machine) && !Truthy(spec?.LimbsProved) ? (double?)null : spec?.BulletRating ?? t.Weapons.Gun.Energy;

        /// <summary>bulletProof(bulletRating, energy = GUN.energy) (weapons.js:2574). A null rating or energy is the source's undefined (or null rating).</summary>
        public static double BulletProof(Tables t, double? bulletRating, double? energy = null)
        {
            double gun = t.Weapons.Gun.Energy;
            double rating = Js.Max(bulletRating ?? gun, gun);
            return Js.Min(1, rating / (energy ?? gun));
        }

        /// <summary>bulletRegion(capsuleKey) (weapons.js:2647).</summary>
        public static string BulletRegion(string capsuleKey)
        {
            if (capsuleKey == "head") return "head";
            if (capsuleKey == "trunk") return "torso";
            return "limb";
        }

        /// <summary>
        /// offHandAlong(spec, half = false, move = null) (weapons.js:2661): where the off hand holds (m along from the main hand). Null where the
        /// source returns undefined (a lead-ahead weapon with no `spacing`); NaN where it negates an undefined `spacing`.
        /// </summary>
        public static double? OffHandAlong(WeaponSpec spec, bool half = false, MoveSpec move = null)
        {
            if (half && spec.HalfSword != null) return spec.HalfSword.Along * N(spec.Length);
            if (move?.OffAlong != null && Truthy(spec.Ricasso)) return Js.Min(move.OffAlong.Value, spec.Ricasso.Value);
            return Truthy(spec.LeadAhead) || Truthy(spec.SupportAhead) ? spec.Spacing : -N(spec.Spacing);
        }

        /// <summary>segmentToDisc(a, b, centre, normal, radius, samples = 10) (weapons.js:2693).</summary>
        public static DiscNearest SegmentToDisc(double[] a, double[] b, double[] centre, double[] normal, double radius, double samples = 10)
        {
            var best = new DiscNearest(double.PositiveInfinity, centre, 0, null);
            for (int index = 0; index <= samples; index += 1)
            {
                double along = index / samples;
                double[] p = V3.Lerp(a, b, along);
                double[] offset = V3.Sub(p, centre);
                double height = V3.Dot(offset, normal);
                double[] flat = V3.Sub(offset, V3.Scale(normal, height));
                double outward = V3.Length(flat);
                double[] onDisc = outward <= radius ? V3.Add(centre, flat) : V3.Add(centre, V3.Scale(flat, radius / outward));
                double distance = V3.Length(V3.Sub(p, onDisc));
                if (distance < best.Distance) best = new DiscNearest(distance, onDisc, along, p);
            }
            return best;
        }

        /// <summary>
        /// createWeapon(kind) (weapons.js:2710): a fighter's weapon in hand, or null for no such weapon. The keys the source sets to undefined keep
        /// their defaults (null / Undefined), and a C#-made Weapon writes them `{u:1}` ([Js(Undefined = true)]). E0's Weapon (gen-shape), its
        /// Spec the table's own WeaponSpec (E1; C6b.1's interim WeaponInHand is gone).
        /// </summary>
        public static Weapon CreateWeapon(Tables t, string kind)
        {
            WeaponSpec spec = kind == null ? null : t.Weapons.Weapons[kind];
            if (spec == null) return null;
            bool left = spec.Hand == "l";
            var weapon = new Weapon
            {
                Kind = kind, Spec = spec, Main = left ? "l" : "r", Off = left ? "r" : "l", Held = true, TwoHanded = spec.Hands != "one",
                Dir = new double[] { 1, 0, 0 }, Spin = new double[] { 0, 0, 0 }, Tip = new double[] { 0, 0, 0 }, TipPrev = JsValue.Null, TipVelocity = new double[] { 0, 0, 0 }, Strain = 0,
                // The share of the turn the stroke asks that the weapon can make (physics.js updateWeapon, turnLimit): the stroke's pace.
                TurnPace = 1,
                // A gun with a charge (a matchlock) starts loaded.
                Loaded = true, Reloaded = 0,
                Make = null,
                // A torch's head alight (a spec with `torch`): lit as it is taken up (physics/flame.js reads it).
                Lit = spec.Torch != null,
            };
            // The literal's keys in its order, those it sets to undefined so (E4b: C7.1 saves the weapon in hand at world 0).
            weapon.JsKeysFrom("kind", "spec", "main", "off", "held", "twoHanded", "dir", "spin", "tip", "tipPrev", "tipVelocity", "strain", "turnPace", "loaded", "reloaded");
            string[] unset = { "handling", "charges", "colour", "edge", "dulled", "spent", "draw", "facing", "rope", "wear", "saddled" };
            for (int i = 0; i < unset.Length; i++) weapon.JsSetUndefined(unset[i]);
            weapon.JsSet("make");
            weapon.JsSet("lit");
            return weapon;
        }

        /// <summary>handShares(spec) (weapons.js:2733): the share of the weapon's mass each hand carries.</summary>
        public static HandSharesResult HandShares(WeaponSpec spec) => spec.Hands == "one" ? new HandSharesResult(1, 0) : new HandSharesResult(0.6, 0.4);

        // ---- weapons.js:2753 shaft flex, effective mass -----------------------------------------------------------------------------------------

        /// <summary>
        /// shaftFlexOf(spec) (weapons.js:2760): how far a blow's bending wave runs along the shaft in its contact (Infinity: none that bends) and the
        /// free wood ahead of the hand. Kept in <paramref name="memo"/> by spec, as the source's `bendReaches` (the same object each time).
        /// </summary>
        public static ShaftFlexResult ShaftFlexOf(Tables t, WeaponsMemo memo, WeaponSpec spec)
        {
            if (memo.BendReaches.TryGetValue(spec, out ShaftFlexResult known)) return known;
            Build build = BuildOf(memo, spec, t.Config.World.Wear.ShaftFrom);
            MaterialShaft stuff = Truthy(build.Shaft) ? t.Weapons.Materials[build.Shaft]?.Shaft : null;
            double reach = double.PositiveInfinity;
            if (stuff != null && Truthy(stuff.Modulus) && build.ShaftRadius > 0)
            {
                double shaftRadius = build.ShaftRadius.Value;
                double outer = Truthy(spec.Build?.ShaftTop) ? JsMath.Sqrt(shaftRadius * spec.Build.ShaftTop.Value) : shaftRadius;
                double inner = outer * (stuff.IsUndefined("bore") ? 0 : stuff.Bore);
                double perMass = (stuff.Modulus * (outer * outer + inner * inner)) / (4 * stuff.Density);
                double seconds = spec.ContactSeconds ?? ShaftFlexDefaultSeconds;
                reach = 2 * JsMath.Sqrt(ShaftFlexPulse * seconds) * JsMath.Pow(perMass, 0.25);
            }
            var bend = new ShaftFlexResult(reach, double.IsPositiveInfinity(reach) ? null : FreeShaft(spec, build));
            memo.BendReaches[spec] = bend;
            return bend;
        }

        /// <summary>shaftFlexShare(spec, distance) (weapons.js:2778, private).</summary>
        private static double ShaftFlexShare(Tables t, WeaponsMemo memo, WeaponSpec spec, double distance)
        {
            ShaftFlexResult flex = ShaftFlexOf(t, memo, spec);
            if (double.IsPositiveInfinity(flex.Reach)) return 1;
            double lever = Math.Abs(distance);
            return Js.Min(1, flex.Reach / Js.Max(1e-3, flex.Wood == null ? lever : Js.Min(lever, flex.Wood.Value)));
        }

        /// <summary>effectiveMassAt(spec, armMass, distance, armLength = 0.6, along = 0, held = false) (weapons.js:2791).</summary>
        public static double EffectiveMassAt(Tables t, WeaponsMemo memo, WeaponSpec spec, double armMass, double distance, double armLength = 0.6, double along = 0, bool held = false)
        {
            double mass = N(spec.Mass);
            double balance = N(spec.Balance);
            double total = mass + armMass;
            double centre = (mass * balance) / total;
            double reach = N(spec.Length) + N(spec.Handle);
            double ownInertia = (mass * reach * reach) / 12;
            double inertia = ownInertia + mass * JsMath.Pow(balance - centre, 2) + armMass * centre * centre;
            double loose = 1 / (1 / total + JsMath.Pow(distance - centre, 2) / Js.Max(1e-4, inertia));
            // A committed blow is struck with the wrist locked: arm and weapon turn as one about the shoulder for the instant of contact.
            double pivoted = (armMass * JsMath.Pow(armLength * 0.45, 2) + ownInertia + mass * JsMath.Pow(armLength + balance, 2)) / JsMath.Pow(armLength + Math.Abs(distance), 2);
            // (A long shaft's flex: only as much of that turning mass as its bending wave reaches in the contact, SHAFT_FLEX.)
            double turning = Js.Max(loose, pivoted) * ShaftFlexShare(t, memo, spec, distance);
            if (held) return along * along * total + (1 - along * along) * turning;
            return 1 / ((along * along) / total + (1 - along * along) / turning);
        }

        /// <summary>pointFirst(spec, along, at) (weapons.js:2813).</summary>
        public static bool PointFirst(Tables t, WeaponSpec spec, double along, double at) => at >= (spec.PointFrom ?? t.Weapons.Blades.PointShare) && along > 0.5;

        /// <summary>stoppedBlunt(blunt, stopped) (weapons.js:2821).</summary>
        public static double StoppedBlunt(Tables t, double blunt, double stopped) => blunt + Js.Min(stopped, Js.Max(0, t.Weapons.Blades.StoppedMost - blunt));

        /// <summary>
        /// harmMix(spec, mode, along, at) (weapons.js:2831): `spec.harm[mode] ?? spec.harm.swing ?? { blunt: 1 }`, mode 'swing' or 'thrust' (any other,
        /// null too, reads the swing's). A spec with no `harm` throws, as the source's TypeError.
        /// </summary>
        public static HarmMixResult HarmMix(Tables t, WeaponSpec spec, string mode, double along, double at)
        {
            WeaponHarm harm = spec.Harm ?? throw new InvalidOperationException("weapons.js harmMix: spec.harm is undefined (TypeError in JS)");
            double? blunt = 1, cut = null, pierce = null;
            if (mode == "thrust" && harm.Thrust != null) { blunt = harm.Thrust.IsUndefined("blunt") ? (double?)null : harm.Thrust.Blunt; cut = harm.Thrust.Cut; pierce = harm.Thrust.Pierce; }
            else if (harm.Swing != null) { blunt = harm.Swing.IsUndefined("blunt") ? (double?)null : harm.Swing.Blunt; cut = harm.Swing.Cut; pierce = harm.Swing.Pierce; }
            var mix = new HarmMixResult(blunt ?? 0, 0, 0);
            double across = JsMath.Sqrt(Js.Max(0, 1 - along * along));
            double power = t.Weapons.Blades.CutAlignmentPower;
            if (mode == "thrust")
            {
                // A spear's whole head is its point (a leaf of sharp iron): driven along the shaft it goes in wherever on the head it meets him.
                bool goesIn = PointFirst(t, spec, along, at);
                mix.Pierce = goesIn ? (pierce ?? 0) * along : 0;
                mix.Cut = (cut ?? 0) * JsMath.Pow(across, power);
                if (!goesIn) mix.Blunt = Js.Max(mix.Blunt, 0.3);
            }
            else
            {
                mix.Cut = (cut ?? 0) * JsMath.Pow(across, power);
                mix.Pierce = 0;
            }
            return mix;
        }

        // ---- weapons.js:2872 points and edges against armour ------------------------------------------------------------------------------------

        /// <summary>punctureOdds(share) (weapons.js:2872, private).</summary>
        private static double PunctureOdds(double share) => share / (1 - share);

        /// <summary>cutOfEdgeProof(joules) (weapons.js:2888). Null is the source's undefined.</summary>
        public static double CutOfEdgeProof(Tables t, double? joules)
        {
            if (!(joules > 0)) return 0;
            EdgeProofTable proof = t.Weapons.EdgeProof;
            double odds = JsMath.Pow(joules.Value / proof.Joules, 1 / proof.Power) * PunctureOdds(proof.At);
            return Js.Min(proof.Most, odds / (1 + odds));
        }

        /// <summary>edgeProofOf(cut, roll = 0.5) (weapons.js:2895). A null cut is undefined or null (`cut ?? 0`); a null roll its default.</summary>
        public static double EdgeProofOf(Tables t, double? cut, double? roll = null)
        {
            EdgeProofTable proof = t.Weapons.EdgeProof;
            double share = Js.Min(proof.Most, Js.Max(0, cut ?? 0));
            if (share <= 0) return 0;
            double draw = roll ?? 0.5;
            return proof.Joules * JsMath.Pow(PunctureOdds(share) / PunctureOdds(proof.At), proof.Power) * (1 + proof.Spread * (2 * draw - 1));
        }

        /// <summary>edgeThrough(cut, past) (weapons.js:2911).</summary>
        public static double EdgeThrough(Tables t, double? cut, double? past)
        {
            double share = Js.Min(1, Js.Max(0, cut ?? 0));
            if (!(past > 0)) return 0;
            double brought = past.Value;
            if (share >= t.Weapons.Blades.Slice.HardFrom) return brought * (1 - share);
            return brought - share * Js.Min(brought, t.Weapons.EdgeProof.Joules);
        }

        /// <summary>pierceOfPuncture(joules, width = PUNCTURE.width) (weapons.js:2919). A null width is its default.</summary>
        public static double PierceOfPuncture(Tables t, double? joules, double? width = null)
        {
            if (!(joules > 0)) return 0;
            PunctureTable puncture = t.Weapons.Puncture;
            double across = width ?? puncture.Width;
            double odds = JsMath.Pow(joules.Value / (puncture.Joules * (across / puncture.Width)), 1 / puncture.Power) * PunctureOdds(puncture.At);
            return Js.Min(puncture.Most, odds / (1 + odds));
        }

        /// <summary>punctureOf(pierce, width = PUNCTURE.width) (weapons.js:2926).</summary>
        public static double PunctureOf(Tables t, double? pierce, double? width = null)
        {
            PunctureTable puncture = t.Weapons.Puncture;
            double share = Js.Min(puncture.Most, Js.Max(0, pierce ?? 0));
            double across = width ?? puncture.Width;
            return puncture.Joules * JsMath.Pow(PunctureOdds(share) / PunctureOdds(puncture.At), puncture.Power) * (across / puncture.Width);
        }

        /// <summary>pointWidthOf(spec) (weapons.js:2932).</summary>
        public static double PointWidthOf(Tables t, WeaponSpec spec) => spec.PointWidth ?? 2 * (spec.Radius ?? t.Weapons.Puncture.Width / 2);

        /// <summary>cuttingWidth(width, cutProof) (weapons.js:2943). A null width (undefined) is returned as it is, as the source returns it.</summary>
        public static double? CuttingWidth(Tables t, double? width, double? cutProof)
        {
            double bodkin = t.Weapons.Puncture.Width;
            if (!(width > bodkin)) return width;
            return bodkin + (width.Value - bodkin) * Js.Min(1, Js.Max(0, cutProof ?? 0));
        }

        /// <summary>pointThrough(joules, pierce, roll = 0.5, width = PUNCTURE.width) (weapons.js:2952). Null: undefined (and for pierce, null).</summary>
        public static double PointThrough(Tables t, double? joules, double? pierce, double? roll = null, double? width = null)
        {
            PunctureTable puncture = t.Weapons.Puncture;
            double share = Js.Min(puncture.Most, Js.Max(0, pierce ?? 0));
            if (!(joules > 0)) return 0;
            if (share <= 0) return 1;
            double brought = joules.Value;
            double proof = PunctureOf(t, share, width) * (1 + puncture.Spread * (2 * (roll ?? 0.5) - 1));
            return brought <= proof ? 0 : ((brought - proof) / brought) * (1 - puncture.After * share);
        }

        /// <summary>
        /// sliceGain(spec, relative, dir, distance, protection = {}) (weapons.js:2976): what a curved edge's draw adds to a cut. A null protection
        /// is the default `{}` (the source's undefined; its null would throw).
        /// </summary>
        public static double SliceGain(Tables t, WeaponSpec spec, double[] relative, double[] dir, double distance, ICutProtection protection = null)
        {
            double curve = spec.Curve ?? 0;
            BladesSlice rule = t.Weapons.Blades.Slice;
            if (!Truthy(curve) || (protection?.Cut ?? 0) >= rule.HardFrom) return 1;
            EdgeSlideResult edge = EdgeSlide(spec, relative, dir, distance);
            if (edge.Across < 1e-6 || edge.Press <= 1e-6) return 1;
            double ratio = Js.Min(rule.Most, edge.Slide / edge.Press);
            double straight = Js.Min(rule.Most, Math.Abs(edge.Chord) / edge.Across);
            return Js.Max(1, (1 + ratio * ratio) / (1 + straight * straight));
        }

        /// <summary>edgeSlide(spec, relative, dir, distance) (weapons.js:2993).</summary>
        public static EdgeSlideResult EdgeSlide(WeaponSpec spec, double[] relative, double[] dir, double distance)
        {
            double curve = spec.Curve ?? 0;
            double length = N(spec.Length);
            double chord = relative[0] * dir[0] + relative[1] * dir[1] + relative[2] * dir[2];
            double across = JsMath.Hypot(relative[0] - chord * dir[0], relative[1] - chord * dir[1], relative[2] - chord * dir[2]);
            double share = Js.Max(0, Js.Min(1, distance / length));
            double lean = JsMath.Atan((2 * Math.Abs(curve) * share) / length);
            // The edge leans away from the way it moves (a sabre's back bows away from its edge): it meets the motion's chord-wise
            // part as a draw towards the hilt adds to it. A forward curve leans the other way.
            double sign = Js.Sign(curve);
            double slide = Math.Abs(chord * JsMath.Cos(lean) - sign * across * JsMath.Sin(lean));
            double press = across * JsMath.Cos(lean) + sign * chord * JsMath.Sin(lean);
            return new EdgeSlideResult(slide, press, chord, across);
        }

        // ---- weapons.js:3007 targets --------------------------------------------------------------------------------------------------------------

        private static double[] AddVec(double[] a, double[] b) => new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] };

        private static double[] Scale3(double[] a, double s) => new[] { a[0] * s, a[1] * s, a[2] * s };

        /// <summary>slerpDir(a, b, t) (weapons.js:3011): spherical blend of two unit vectors (a new array).</summary>
        public static double[] SlerpDir(double[] a, double[] b, double t, V3Pool v = null)
        {
            double cos = Js.Max(-1, Js.Min(1, V3.Dot(a, b)));
            if (cos > 0.9995) return V3In.Normalize(v, V3In.Lerp(v, a, b, t));
            double angle = JsMath.Acos(cos);
            double sin = JsMath.Sin(angle);
            if (sin < 1e-4)
            {
                // Opposite: turn through a perpendicular.
                double[] side = V3In.Normalize(v, Math.Abs(a[1]) < 0.9 ? V3In.Cross(v, a, new double[] { 0, 1, 0 }) : V3In.Cross(v, a, new double[] { 1, 0, 0 }));
                return t < 0.5 ? SlerpDir(a, side, t * 2, v) : SlerpDir(side, b, t * 2 - 1, v);
            }
            double wa = JsMath.Sin((1 - t) * angle) / sin;
            double wb = JsMath.Sin(t * angle) / sin;
            return V3In.Normalize(v, V3In.Add(v, V3In.Scale(v, a, wa), V3In.Scale(v, b, wb)));
        }

        /// <summary>guardTargets(style, body) (weapons.js:3030): the main hand (local, in heights) and where the weapon points.</summary>
        public static HandDir GuardTargets(StyleSpec style, IBladeBody body, V3Pool v = null)
        {
            StyleWeaponGuard guard = style.WeaponGuard ?? throw new InvalidOperationException("weapons.js guardTargets: style.weaponGuard is undefined (TypeError in JS)");
            double height = body.HeightM;
            return v != null ? new HandDir(v.Scale(guard.Hand, height), v.Normalize(guard.Dir)) : new HandDir(Scale3(guard.Hand, height), V3.Normalize(guard.Dir));
        }

        /// <summary>contactShare(move, spec) (weapons.js:3041).</summary>
        public static double ContactShare(MoveSpec move, WeaponSpec spec) =>
            move.SweetSpot == true ? (N(spec.StrikeFrom) + N(spec.Length)) / (2 * N(spec.Length)) : move.ContactAt ?? 0.7;

        private static double[] Unit(double[] v) => V3.Length(v) > 1e-6 ? V3.Normalize(v) : new double[] { 0, 0, 0 };

        /// <summary>levelCut(spec) (weapons.js:3053): whether a move is a level cut. Kept in <paramref name="memo"/> by move (weakly), as the source's LEVEL_CUTS.</summary>
        public static bool LevelCut(WeaponsMemo memo, MoveSpec spec)
        {
            if (spec == null || spec.Path != "blade" || spec.Mode != "swing" || spec.From?.Dir == null) return false;
            if (memo.LevelCuts.TryGetValue(spec, out object known)) return (bool)known;
            double[] from = V3.Normalize(spec.From.Dir);
            double[] to = V3.Normalize(spec.To.Dir);
            double[] middle = spec.Mid != null ? V3.Normalize(spec.Mid) : SlerpDir(from, to, 0.5);
            double[] normal = V3.Add(Unit(V3.Cross(from, middle)), Unit(V3.Cross(middle, to)));
            double size = V3.Length(normal);
            // (And the hands carry it more across than down or up: a draw cut turned flat as the hands drop is still a cut down.)
            double[] travel = V3.Sub(spec.To.Hand, spec.From.Hand);
            bool level = size > 1e-6 && Math.Abs(normal[1]) / size > Sqrt1Over2 && Math.Abs(travel[1]) < JsMath.Hypot(travel[0], travel[2]);
            memo.LevelCuts.AddOrUpdate(spec, level);
            return level;
        }

        /// <summary>bladeTargets(move, t, aim, body, spec, reachShare = 1) (weapons.js:3078): the main hand (local) and the blade's direction at time t.</summary>
        public static HandDir BladeTargets(WeaponsMemo memo, MoveSpec move, double t, double[] aim, IBladeBody body, WeaponSpec spec, double reachShare = 1)
        {
            double height = body.HeightM;
            var from = new HandDir(Scale3(move.From.Hand, height), V3.Normalize(move.From.Dir));
            bool hilt = move.HiltTruthy;
            double windup = N(move.Windup);
            double extendUntil = N(move.ExtendUntil);
            if (move.Mode == "thrust")
            {
                // Point on the line from the hand to the aim, then driven along it, so the point arrives first; it goes `depth` past the surface it aims at.
                double[] dir = V3.Normalize(V3.Sub(aim, from.Hand));
                // Driven hilt first (a weapon art's pommel strike, `hilt`): the blade laid back along the line, the pommel leading.
                double[] pointing = hilt ? Scale3(dir, -1) : dir;
                if (t < windup) return new HandDir(from.Hand, SlerpDir(from.Dir, pointing, Js.Min(1, t / Js.Max(1e-3, windup))));
                double u = Js.Min(1, (t - windup) / (extendUntil - windup));
                // (The pommel is `handle` behind the hand: the hand goes to `depth` past the surface, less that.)
                if (hilt) return new HandDir(V3.Lerp(from.Hand, V3.Sub(aim, V3.Scale(dir, N(spec.Handle) - (move.Depth ?? 0.1))), JsMath.Pow(Js.Min(1, u / (move.ExtendShare ?? 0.75)), 2)), pointing);
                // Couched: the hand stays at the hip on that line, and goes on along it only as far as the body throws itself in (`drive`).
                if (move.Couched != null) return new HandDir(V3.Add(from.Hand, V3.Scale(dir, N(move.Couched.Drive) * JsMath.Pow(Js.Min(1, u / (move.ExtendShare ?? 0.75)), 2))), dir);
                // Accelerating all the way in, as a punch does, not easing to a stop at the skin.
                double[] end = V3.Sub(aim, V3.Scale(dir, N(spec.Length) * reachShare - (move.Depth ?? 0.25)));
                // Fully out by `extendShare` of the way (three quarters by default), then held there for the hand to arrive.
                double outward = Js.Min(1, u / (move.ExtendShare ?? 0.75));
                return new HandDir(V3.Lerp(from.Hand, end, outward * outward), dir);
            }
            var to = new HandDir(Scale3(move.To.Hand, height), V3.Normalize(move.To.Dir));
            double[] middleDir = move.Mid != null ? V3.Normalize(move.Mid) : SlerpDir(from.Dir, to.Dir, 0.5);
            // (Swung hilt first, `hilt`: laid on the mark by the middle of the pommel's span behind the hand.)
            double[] middle = V3.Sub(aim, V3.Scale(middleDir, hilt ? -(N(spec.Handle) - 0.02) : N(spec.Length) * ContactShare(move, spec)));
            // A quadratic curve through `middle` at u = `meet` (½ unless the move says).
            double meet = move.Meet ?? 0.5;
            // A level cut (levelCut) is cocked and carried through at the height it is to meet its mark, so it crosses him level there.
            if (LevelCut(memo, move))
            {
                double hips = body.Ankle + body.Shank + body.Thigh;
                double want = Js.Min(hips + body.Trunk, Js.Max(hips, middle[1]));
                double lift = want - (from.Hand[1] * (1 - meet) + to.Hand[1] * meet);
                from.Hand = new[] { from.Hand[0], from.Hand[1] + lift, from.Hand[2] };
                to.Hand = new[] { to.Hand[0], to.Hand[1] + lift, to.Hand[2] };
            }
            if (t < windup) return from;
            double v = Js.Min(1, (t - windup) / (extendUntil - windup));
            double[] control = V3.Scale(V3.Sub(V3.Sub(middle, Scale3(from.Hand, JsMath.Pow(1 - meet, 2))), Scale3(to.Hand, meet * meet)), 1 / (2 * meet * (1 - meet)));
            double[] hand = AddVec(AddVec(Scale3(from.Hand, JsMath.Pow(1 - v, 2)), Scale3(control, 2 * v * (1 - v))), Scale3(to.Hand, v * v));
            return new HandDir(hand, v < meet ? SlerpDir(from.Dir, middleDir, v / meet) : SlerpDir(middleDir, to.Dir, (v - meet) / (1 - meet)));
        }
    }
}
