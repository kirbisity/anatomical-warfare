using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A man's hair as built (lane hair): one mesh in the head's own frame, in the JS's axes (x forward, y up, z to the head's left) like
    /// <see cref="HeadGeometry"/>, two index lists (near: every shell layer and card; far: fewer layers, the silhouette's cards), and for each point the
    /// lattice vertex it moves with (the face's expressions move the scalp a little and the jaw a lot: a beard follows the chin).
    /// Vertex data the shader (<c>Hacs/Hair</c>) reads: uv0 the atlas place (shells) or across and along the card (cards); uv1 (the layer's height of the
    /// shell, 0 to 1, or a card's raggedness; the kind); colour (r: occlusion, gb: the comb's direction in the atlas, a: how much hair stands there).
    /// </summary>
    public sealed class HairMesh
    {
        /// <summary>The shader's kinds (uv1.y).</summary>
        public const float ShellStraight = 0, ShellCurly = 1, Card = 2, CardWavy = 3, Braid = 4, Solid = 5, Knot = 6, BeardShell = 7;

        public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<Vector4> Tangents = new List<Vector4>();
        /// <summary>uv0: xy the atlas place; zw (hair 2), on a cap combed to a knot, its strand place about the knot (HairCards.Builder.KnotPlace), else 0.</summary>
        public readonly List<Vector4> Uv = new List<Vector4>();
        public readonly List<Vector2> Uv2 = new List<Vector2>();
        public readonly List<Color> Colours = new List<Color>();
        public readonly List<int> Anchors = new List<int>();
        /// <summary>(lane hair 3) How far each point swings with the head's motion: its distance down its lock from the root (m) times how far along it is, 0 for
        /// what is held to the head (the shell, knots, ties, the chonmage).</summary>
        public readonly List<float> Swing = new List<float>();
        public readonly List<int> Near = new List<int>(), Far = new List<int>();
        public HairShape Shape;
        public string FacialHair;
        public HairCards.Helm Helm;

        public int Count => Points.Count;
        public bool Empty => Near.Count == 0;
        public int NearTriangles => Near.Count / 3;
        public int FarTriangles => Far.Count / 3;

        internal int Add(Vector3 p, Vector3 n, Vector3 t, Vector2 uv, Vector2 uv2, Color c, int anchor, float swing = 0) =>
            Add(p, n, t, new Vector4(uv.x, uv.y, 0, 0), uv2, c, anchor, swing);

        internal int Add(Vector3 p, Vector3 n, Vector3 t, Vector4 uv, Vector2 uv2, Color c, int anchor, float swing = 0)
        {
            Swing.Add(swing);
            Points.Add(p);
            Normals.Add(n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up);
            Tangents.Add(new Vector4(t.x, t.y, t.z, 1));
            Uv.Add(uv);
            Uv2.Add(uv2);
            Colours.Add(c);
            Anchors.Add(anchor);
            return Points.Count - 1;
        }

        internal void Tri(int a, int b, int c, bool near, bool far)
        {
            if (near) { Near.Add(a); Near.Add(b); Near.Add(c); }
            if (far) { Far.Add(a); Far.Add(b); Far.Add(c); }
        }
    }

    /// <summary>The head's lattice as a surface over the atlas (du round from the face's middle, row down from the crown): points, normals, the polar angle.</summary>
    public sealed class HeadSurface
    {
        private readonly LatticeHead _l;
        private readonly double[] _du, _row;
        /// <summary>+1 where a positive du is the head's left (the JS's +z).</summary>
        public readonly double LeftSign;
        public readonly double Radius;

        public HeadSurface(LatticeHead lattice, double radius)
        {
            _l = lattice;
            Radius = radius;
            _du = new double[lattice.Stride];
            for (int c = 0; c < lattice.Stride; c++) _du[c] = lattice.Uvs[c * 2] - 0.5;
            _row = lattice.RowValues;
            At(0.25, 0.4, out Vector3 p, out _, out _);
            LeftSign = p.z >= 0 ? 1 : -1;
        }

        private static void Bracket(double[] a, double x, out int i0, out int i1, out double t)
        {
            int n = a.Length;
            bool up = a[n - 1] >= a[0];
            if (up ? x <= a[0] : x >= a[0]) { i0 = i1 = 0; t = 0; return; }
            if (up ? x >= a[n - 1] : x <= a[n - 1]) { i0 = i1 = n - 1; t = 0; return; }
            for (int i = 0; i < n - 1; i++)
            {
                double lo = a[i], hi = a[i + 1];
                if ((x - lo) * (x - hi) <= 0)
                {
                    i0 = i; i1 = i + 1;
                    t = hi == lo ? 0 : (x - lo) / (hi - lo);
                    return;
                }
            }
            i0 = i1 = n - 1; t = 0;
        }

        private Vector3 P(int v) => new Vector3((float)_l.Positions[v * 3], (float)_l.Positions[v * 3 + 1], (float)_l.Positions[v * 3 + 2]);
        private Vector3 N(int v) => new Vector3(_l.Normals[v * 3], _l.Normals[v * 3 + 1], _l.Normals[v * 3 + 2]);

        /// <summary>The surface's point and normal at (du, row), and the lattice vertex nearest it.</summary>
        public void At(double du, double row, out Vector3 point, out Vector3 normal, out int anchor)
        {
            Bracket(_du, du, out int c0, out int c1, out double tc);
            Bracket(_row, row, out int r0, out int r1, out double tr);
            int s = _l.Stride;
            int a = r0 * s + c0, b = r0 * s + c1, c = r1 * s + c0, d = r1 * s + c1;
            float fc = (float)tc, fr = (float)tr;
            point = Vector3.Lerp(Vector3.Lerp(P(a), P(b), fc), Vector3.Lerp(P(c), P(d), fc), fr);
            normal = Vector3.Lerp(Vector3.Lerp(N(a), N(b), fc), Vector3.Lerp(N(c), N(d), fc), fr).normalized;
            anchor = (fr < 0.5f ? r0 : r1) * s + (fc < 0.5f ? c0 : c1);
        }

        /// <summary>The du of an azimuth (radians from the face, + the head's left).</summary>
        public double DuOf(double azimuth)
        {
            double a = Math.Atan2(Math.Sin(azimuth), Math.Cos(azimuth));
            return a / (2 * Math.PI) * LeftSign;
        }

        public static double PolarOf(Vector3 p) => Math.Acos(Math.Max(-1, Math.Min(1, p.y / Math.Max(1e-9, p.magnitude))));

        /// <summary>The atlas row at which the surface in column <paramref name="du"/> reaches <paramref name="polar"/> (radians from the crown).</summary>
        public double RowAtPolar(double du, double polar)
        {
            double last = 0, lastPolar = 0;
            for (int r = 0; r < _row.Length; r++)
            {
                At(du, _row[r], out Vector3 p, out _, out _);
                double q = PolarOf(p);
                if (r > 0 && (q - polar) * (lastPolar - polar) <= 0 && q != lastPolar)
                    return last + (_row[r] - last) * (polar - lastPolar) / (q - lastPolar);
                last = _row[r];
                lastPolar = q;
            }
            return polar <= 0.01 ? _row[0] : _row[_row.Length - 1];
        }

        /// <summary>The surface at a polar and an azimuth.</summary>
        public void AtPolar(double polar, double azimuth, out Vector3 point, out Vector3 normal, out int anchor, out double du, out double row)
        {
            du = DuOf(azimuth);
            row = RowAtPolar(du, polar);
            At(du, row, out point, out normal, out anchor);
        }

        /// <summary>The surface's distance from the head's centre along <paramref name="direction"/> (head local), by its nearest lattice points.</summary>
        public double RadiusAlong(Vector3 direction)
        {
            Vector3 d = direction.normalized;
            double best = -2, radius = Radius;
            int n = _l.Vertices;
            double sum = 0, weight = 0;
            for (int v = 0; v < n; v++)
            {
                Vector3 p = P(v);
                float m = p.magnitude;
                if (m < 1e-6f) continue;
                double c = Vector3.Dot(p / m, d);
                if (c > best) { best = c; radius = m; }
                if (c > 0.995) { double w = (c - 0.995) + 1e-4; sum += m * w; weight += w; }
            }
            return weight > 0 ? sum / weight : radius;
        }
    }

    /// <summary>
    /// The Unity hair cards (lane hair; the owner's call 2026-12-12: own cards built from the hair data, no port of the web's builders, no bought asset):
    /// a shell cap of layers over the scalp, hanging cards, knots, plaits, ropes, and a beard's shell and cards, all fitted to the man's own lattice head
    /// (so to his build and face), from his recorded style (<see cref="HairStyles"/>), facial hair and headgear.
    /// </summary>
    public static class HairCards
    {
        /// <summary>
        /// What his headgear leaves of his hair: all, under a band (the cap kept low), under a hat (only below its brim), none (a helmet that hides it), or
        /// under a hat open on top (below its brim, and a knot on the crown through it).
        /// </summary>
        /// <para>Hooded: cloth or mail to the shoulders, under which no hair hangs out at all.</para>
        public enum Helm { None, Band, Hat, Hidden, OpenHat, Hooded }

        /// <summary>The shell's layers near and far, and the hang's cards round the head near and far.</summary>
        public const int ShellNear = 6, ShellFar = 3, BeardNear = 4, BeardFar = 2, HangNear = 30, HangFar = 14;

        /// <summary>(hair 3) What a man's near hair may cost in triangles (the tests hold it under 4000): the cap's inner layers give way first.</summary>
        public const int NearBudget = 3950;
        /// <summary>Below this polar a hat's brim hides the hair.</summary>
        public const double BrimPolar = 1.45;
        /// <summary>Under a helmet that hides the hair, what hangs is drawn from here down (the nape's polar, behind).</summary>
        public const double NapePolar = 2.0;

        private static readonly HashSet<string> Bands = new HashSet<string> { "hachimaki", "llautu", "featherBand", "headguard", "branks" };

        /// <summary>
        /// (hair 6) Where a tied band lies round the head, measured for its kind on the fitted mesh: its upper and lower edge before the face by polar
        /// (radians from the crown), how much lower both lie behind (times the back's share, cos of the bearing, to the 1.5), and how high off the
        /// lattice's corners the hair under it lies at most (m), under its inner face.
        /// </summary>
        public readonly struct BandPlace
        {
            public readonly double Top, Foot, BackDrop, Under;
            public BandPlace(double top, double foot, double backDrop, double under) { Top = top; Foot = foot; BackDrop = backDrop; Under = under; }
        }

        /// <summary>
        /// (hair 6) The bands measured, by headgear kind; a kind not here presses nothing and its hanging hair falls as without the press. The hachimaki: the
        /// fit seats it 0.2 head radii over the brow and the dress tilts it down behind (HelmetFit SeatBand, HelmetLookDress.HeadBand), at 1.10 to 1.32
        /// before and 1.21 to 1.44 behind the ears on the leads' heads, its inner face a cloth gap (3 mm, HelmetFit.Gap) clear of the head's outline.
        /// The llautu and the feather band are rings that touch the head only before the face and behind (on the sides 20 mm off it), the headguard and
        /// the branks have no band mesh here (wardrobe-drawn; the branks an iron cage the fit does not seat): none of these is pressed.
        /// </summary>
        public static readonly Dictionary<string, BandPlace> BandPlaces = new Dictionary<string, BandPlace>
        {
            { "hachimaki", new BandPlace(1.11, 1.32, 0.12, 0.0025) },
        };

        /// <summary>(hair 6) How far past the band's edges the hair is still pressed (radians), and over how much more it rises to stand as it does.</summary>
        public const double BandPressPast = 0.03, BandPressFade = 0.05;

        /// <summary>(hair 6) The measured place of band <paramref name="kind"/>, if it has one (<see cref="BandPlaces"/>).</summary>
        public static bool BandPlaceOf(string kind, out BandPlace place)
        {
            place = default;
            return kind != null && BandPlaces.TryGetValue(kind, out place);
        }

        /// <summary>(hair 6) A tied band's lower edge (polar) at <paramref name="azimuth"/> (<see cref="BandPlace"/>).</summary>
        public static double BandFoot(BandPlace band, double azimuth) => band.Foot + Math.Pow(Math.Max(0, -Math.Cos(azimuth)), 1.5) * band.BackDrop;

        /// <summary>(hair 6) How much a point of the scalp lies under a tied band, 0 to 1 (<see cref="BandPlace"/>).</summary>
        public static double UnderBand(BandPlace band, double polar, double azimuth)
        {
            double back = Math.Pow(Math.Max(0, -Math.Cos(azimuth)), 1.5) * band.BackDrop;
            double top = band.Top + back - BandPressPast, foot = band.Foot + back + BandPressPast;
            return Smooth(top - BandPressFade, top, polar) * (1 - Smooth(foot, foot + BandPressFade, polar));
        }

        /// <summary>
        /// (lane hair 2, the hub's ask 2026-12-13) Hats that cover the crown but let the back hair out, though FACE flags them hidesHair (wardrobe.js
        /// buildHeadgear hides the hair under every headgear it does not clear): under them the queue, a tail and plaits show from under the brim at the
        /// nape, and nothing on the crown. True: open on top (the Ming garrison's cloth wrap, wound below the topknot), so a topknot shows too.
        /// The FACE flags are not changed; the viewer reads this table the way HairColours overrides the recorded colour.
        /// </summary>
        public static readonly Dictionary<string, bool> BackHairHats = new Dictionary<string, bool>
        {
            { "mingHat", false }, { "clothWrap", true }, { "loovuuz", false }, { "furHat", false },
            { "feltHat", false }, { "topHat", false }, { "shako", false }, { "policeCap", false },
            { "blueBonnet", false }, { "broadHat", false },
        };

        /// <summary>
        /// What covers his head, for his hair: his headgear by the FACE record's kind and flags (and <see cref="BackHairHats"/>), and what the kit he is drawn in puts there
        /// (<see cref="FaceRecord.KitCover"/>), the closer of the two: under a kit's linen cap a man the record calls bareheaded had his whole hair drawn through the linen.
        /// </summary>
        public static Helm HelmOf(FaceRecord record)
        {
            Helm helm = WornOf(record);
            switch (record?.KitCover ?? HeadCover.None)
            {
                case HeadCover.Hood: return Helm.Hooded;
                case HeadCover.Cap: return Helm.Hidden;
                case HeadCover.Hat: return helm == Helm.None || helm == Helm.Band ? Helm.Hat : helm;
                case HeadCover.Band: return helm == Helm.None ? Helm.Band : helm;
                default: return helm;
            }
        }

        private static Helm WornOf(FaceRecord record)
        {
            if (record == null || string.IsNullOrEmpty(record.HelmKind)) return Helm.None;
            if (record.Closed) return Helm.Hidden;
            // (a cloth open on top is open for a knot on the crown and for nothing else: a man with none wears it closed, his hair under it cut to the brim)
            if (BackHairHats.TryGetValue(record.HelmKind, out bool openTop)) return openTop && CrownKnot(record.Cast) ? Helm.OpenHat : Helm.Hat;
            if (record.HidesHair) return Helm.Hidden;
            return Bands.Contains(record.HelmKind) ? Helm.Band : Helm.Hat;
        }

        /// <summary>The polar under which a knot stands on the crown, where a cloth open on top lets it through.</summary>
        public const double CrownKnotPolar = 0.6;

        /// <summary>Whether his hair is bound in a knot on the crown (the only hair a cloth open on top lets through, <see cref="HelmOf"/>).</summary>
        public static bool CrownKnot(FaceCast cast)
        {
            if (cast == null) return false;
            foreach (HairPart part in HairStyles.Of(cast.HairStyle, cast.HairLength).Parts)
                if (part.Kind == HairPart.Kinds.Knot && part.Polar < CrownKnotPolar) return true;
            return false;
        }

        private static double Smooth(double a, double b, double x)
        {
            double t = Math.Min(1, Math.Max(0, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>Where the hair leaves the scalp (polar from the crown) by azimuth: the hairline, lifted over the ears (the web's hairLeavePolar).</summary>
        public static double LeavePolar(double azimuth)
        {
            double f = Math.Abs(Math.Atan2(Math.Sin(azimuth), Math.Cos(azimuth))) / Math.PI;
            return 0.95 + 1.2 * Smooth(0.05, 0.95, f) - 0.28 * Math.Exp(-Math.Pow((Math.Abs(f * Math.PI) - 1.6) / 0.35, 2));
        }

        /// <summary>The painted beard's area (the face atlas's detail map, red: a rounded box under the nose to under the chin, the lips left bare), 0 to 1.</summary>
        public static double BeardArea(double du, double row, string facialHair)
        {
            du = Math.Abs(du);
            bool beard = HairStyles.Beard(facialHair);
            double box = Smooth(0.16, 0.135, du) * Smooth(0.625, 0.645, row) * Smooth(0.93, 0.905, row);
            double lips = Smooth(0.075, 0.055, du) * Smooth(0.668, 0.68, row) * Smooth(0.73, 0.718, row);
            double area = box * (1 - lips);
            if (beard) return area;
            if (!HairStyles.Mustache(facialHair)) return 0;
            double wide = facialHair == "handlebar" ? 0.095 : 0.075;
            double tash = Smooth(wide, wide - 0.02, du) * Smooth(0.632, 0.645, row) * Smooth(0.684, 0.672, row);
            if (facialHair == "goatee") tash = Math.Max(tash, Smooth(0.07, 0.05, du) * Smooth(0.72, 0.735, row) * Smooth(0.86, 0.84, row));
            return tash;
        }

        /// <summary>A bundle's radius (m) holding <paramref name="share"/> of a head's hair (about 100 000 hairs of 0.07 mm), packed as a plait, a tail or a loc.</summary>
        public static double BundleRadius(double share, string packing)
        {
            double pack = packing == "plait" ? 0.3 : packing == "loc" ? 0.2 : 0.25;
            return Math.Sqrt(share * 100000 * Math.Pow(0.000035, 2) / pack);
        }

        /// <summary>Build a man's hair for his lattice head (<paramref name="g"/>, its painted scalp), his style, facial hair and headgear.</summary>
        /// <param name="helmKind">The headgear's kind (FACE record HelmKind): under a band, where it presses (<see cref="BandPlaces"/>).</param>
        public static HairMesh Build(HeadGeometry g, string style, string length, string facialHair, Helm helm, int seed, bool ribbons = true, string helmKind = null)
        {
            HairShape shape = HairStyles.Of(style, length);
            var mesh = new HairMesh { Shape = shape, FacialHair = facialHair ?? "none", Helm = helm };
            var surface = new HeadSurface(g.Skull, g.Radius);
            var b = new Builder(mesh, g, surface, shape, helm, seed, helmKind) { Ribboned = ribbons };
            if (helm == Helm.Hidden && shape.Family != HairFamily.Bald)
            {
                // (a helmet that hides the hair still lets a plait hang from under it at the nape: the queue under a Qing helmet; long hair's back below it)
                foreach (HairPart part in shape.Parts)
                {
                    if (part.Kind != HairPart.Kinds.Plait || part.Length < 1.5) continue;
                    b.Part(part, 1, NapePolar);
                    if (part.Mirror) b.Part(part, -1, NapePolar);
                }
                if (shape.Hang && !double.IsNaN(shape.Back) && shape.Back < -1.5) b.Hang(NapePolar);
            }
            bool under = helm == Helm.Hidden || helm == Helm.Hooded;
            if (!under && shape.Family != HairFamily.Bald)
            {
                if (shape.Hang) b.Hang();
                foreach (HairPart part in shape.Parts)
                {
                    b.Part(part, 1);
                    if (part.Mirror) b.Part(part, -1);
                }
            }
            if (HairStyles.Mustache(mesh.FacialHair)) b.Beard();
            // (hair 3: the cap last, so it knows what the locks, the parts and the beard cost the near list: HairCards.NearBudget)
            if (!under && shape.Family != HairFamily.Bald) b.Shell();
            return mesh;
        }

        private sealed class Builder
        {
            private readonly HairMesh _m;
            private readonly HeadGeometry _g;
            private readonly HeadSurface _s;
            private readonly HairShape _shape;
            private readonly Helm _helm;
            private readonly bool _tied;
            private readonly BandPlace _tie;
            private readonly double _r;
            private readonly System.Random _random;
            private Vector3 _knot;
            private bool _hasKnot;

            public Builder(HairMesh m, HeadGeometry g, HeadSurface s, HairShape shape, Helm helm, int seed, string helmKind = null)
            {
                _m = m; _g = g; _s = s; _shape = shape; _helm = helm; _r = g.Radius;
                _tied = helm == Helm.Band && BandPlaceOf(helmKind, out _tie);
                _random = new System.Random(seed);
                // tied hair is combed toward its knot or its tie
                foreach (HairPart part in shape.Parts)
                {
                    if (part.Kind == HairPart.Kinds.Knot || (part.Kind == HairPart.Kinds.Plait && part.Fall == "back" && part.Azimuth > 3) || part.Kind == HairPart.Kinds.Chonmage)
                    {
                        _s.AtPolar(part.Polar, part.Azimuth, out _knot, out _, out _, out _, out _);
                        _hasKnot = true;
                        break;
                    }
                }
            }

            private float R(double share) => (float)(share * _r);

            /// <summary>Under a hat (open on top or not): only what is below its brim.</summary>
            /// <summary>Whether a tied knot's two ribbons fall down his back: a Chinese scholar's.</summary>
            public bool Ribboned = true;

            /// <summary>The knot's band (<see cref="Knot"/>), where a ribbon is tied round it: its middle, its axis, its radius and its height.</summary>
            private Vector3 _bandCentre, _bandAxis;
            private double _bandRadius, _bandHeight;
            private bool _banded;
            private bool Hatted => _helm == Helm.Hat || _helm == Helm.OpenHat;

            /// <summary>The cap's thickness (m) at a scalp point.</summary>
            private double Thickness(double polar, double azimuth, Vector3 p)
            {
                if (!_shape.Cap) return _shape.Length == "crop" || _shape.Length == "bald" ? 0.028 * _r : 0.05 * _r;
                double leave = LeavePolar(azimuth);
                double s = Math.Min(1, polar / leave);
                double t = _shape.Crown + (_shape.Edge - _shape.Crown) * Smooth(0.35, 1, s);
                t += _shape.Front * Math.Exp(-Math.Pow(azimuth / 0.6, 2)) * Smooth(0.35, 0.85, s) * (1 - Smooth(0.9, 1.05, s));
                double[] round = _shape.Round;
                if (round != null)
                {
                    Vector3 centre = new Vector3(0, R(round[4]), 0);
                    Vector3 d = (p - centre).normalized;
                    double ax = (d.x >= 0 ? round[0] : round[1]) * _r, ay = round[2] * _r, az = round[3] * _r;
                    double reach = 1 / Math.Sqrt(Math.Pow(d.x / ax, 2) + Math.Pow(Math.Max(0, d.y) / ay, 2) + Math.Pow(Math.Min(0, d.y) / (_r * 1.05), 2) + Math.Pow(d.z / az, 2));
                    double outer = (centre + d * (float)reach).magnitude - p.magnitude;
                    t = Math.Max(t * _r, outer * Smooth(1.15, 0.8, s)) / _r;
                }
                t *= _r;
                if (_helm == Helm.Band) t = Math.Min(t, 0.04 * _r);
                if (Hatted) t = Math.Min(t, 0.03 * _r);
                return Math.Max(0.012 * _r, t);
            }

            /// <summary>Whether the cap's hair stands here (not cut to a fade's stubble, not under a hat's crown), 0 to 1.</summary>
            /// <summary>
            /// (hairmass.js hairShavedFrom) A shaved crown's cap: none above where its hair begins, `ShavedBack` behind, `ShavedSide` over the ears,
            /// and in front of the ears nowhere (2.6 rad, past the hairline). <paramref name="u"/>: the atlas column, 0.5 the face's middle.
            /// </summary>
            private double ShavedMask(double polar, double u)
            {
                if (double.IsNaN(_shape.ShavedSide)) return 1;
                double f = Math.Min(1, 2 * Math.Abs((((u % 1) + 1) % 1) - 0.5));
                double from = f >= 0.5
                    ? _shape.ShavedSide + (_shape.ShavedBack - _shape.ShavedSide) * Smooth(0.5, 1, f)
                    : _shape.ShavedSide + (2.6 - _shape.ShavedSide) * (1 - Smooth(0.28, 0.5, f));
                return Smooth(from - 0.04, from + 0.06, polar);
            }

            private double CapMask(double polar)
            {
                double m = 1;
                if (_shape.Top > 0) m *= Smooth(_shape.Top + 0.1, _shape.Top - 0.05, polar);
                if (Hatted) m *= Smooth(BrimPolar - 0.05, BrimPolar + 0.1, polar);
                return m;
            }

            /// <summary>Whether the cap is combed to its knot or tie (<see cref="CombAt"/>).</summary>
            private bool Knotted => _hasKnot && _shape.Family != HairFamily.Loose;

            /// <summary>
            /// (hair 2) A scalp point's strand place about the knot: its way to the knot over the head (radians of the head's round, so in head radii) along the
            /// direction it lies from the knot, as (10 + d cos a, 10 + d sin a); the shader takes the angle a about the knot as the strands' across and d as
            /// their run, so the strands converge on the knot without the atlas's crush. The angle's seam (a = pi) lies where it is least seen: from a knot on
            /// the crown to the face, a parting down the forehead where the hair is combed back; from one at the nape, down under the plait or the tail
            /// (toward the face and down, on the knot's plane). (The 10 tells a knot's place from none, 0; the shader cuts the seam per pixel.)
            /// </summary>
            private Vector2 KnotPlace(Vector3 p)
            {
                Vector3 k = Knotted ? _knot.normalized : Whorl.normalized, q = p.normalized;
                float from = Knotted ? KnotPlaceFrom : WhorlPlaceFrom;
                float d = Mathf.Acos(Mathf.Clamp(Vector3.Dot(k, q), -1f, 1f));
                // (the head's +x is the face's way; e1 is away from the seam)
                // (loose hair's is its parting, a little to one side)
                Vector3 seam = new Vector3(1, -1, Knotted ? 0 : 0.3f);
                Vector3 e1 = -(seam - k * Vector3.Dot(seam, k));
                if (e1.sqrMagnitude < 1e-6f) e1 = Vector3.left - k * Vector3.Dot(Vector3.left, k);
                e1.Normalize();
                Vector3 e2 = Vector3.Cross(k, e1);
                Vector3 w = q - k * Vector3.Dot(q, k);
                Vector2 dir = new Vector2(Vector3.Dot(w, e1), Vector3.Dot(w, e2));
                dir = dir.sqrMagnitude > 1e-12f ? dir.normalized : new Vector2(1, 0);
                return new Vector2(from + d * dir.x, from + d * dir.y);
            }

            /// <summary>What <see cref="KnotPlace"/> is counted from (the shader's test: over 5).</summary>
            public const float KnotPlaceFrom = 10f;
            /// <summary>The same for a cap combed from its whorl (the shader's test: over 20).</summary>
            public const float WhorlPlaceFrom = 30f;

            /// <summary>Where the hair of a cap with no knot is combed from (<see cref="CombAt"/>): a whorl a little behind the crown, or the brow where it is swept back.</summary>
            private bool SweptBack => _shape.Key == "sweptBack" || _shape.Family == HairFamily.Queue;
            private Vector3 Whorl => SweptBack ? new Vector3(1f, 0.25f, 0) : new Vector3(-0.35f, 1f, 0);

            private Vector3 CombAt(Vector3 p, Vector3 n)
            {
                Vector3 dir;
                if (Knotted) dir = _knot - p;
                else if (SweptBack) dir = new Vector3(-1, -0.4f, 0);
                else
                {
                    // combed down from a whorl a little behind the crown
                    dir = p - Whorl * (float)_r;
                }
                Vector3 t = dir - n * Vector3.Dot(dir, n);
                if (t.sqrMagnitude < 1e-12f) t = Vector3.Cross(n, Vector3.forward);
                return t.normalized;
            }

            /// <summary>The comb's direction in the atlas's strand cells (u 1400, v 700 to the unit), from a 3D surface direction.</summary>
            private Vector2 CombUv(double du, double row, Vector3 t)
            {
                const double h = 0.004;
                _s.At(du + h, row, out Vector3 pu, out _, out _);
                _s.At(du - h, row, out Vector3 pu0, out _, out _);
                _s.At(du, row + h, out Vector3 pv, out _, out _);
                _s.At(du, row - h, out Vector3 pv0, out _, out _);
                Vector3 dPdu = (pu - pu0) / (float)(2 * h), dPdrow = (pv - pv0) / (float)(2 * h);
                // u = 0.5 + du, v = 1 - row: dP/dv = -dP/drow
                float a = Vector3.Dot(t, dPdu) / Mathf.Max(1e-9f, dPdu.sqrMagnitude) * 1400f;
                float c = -Vector3.Dot(t, dPdrow) / Mathf.Max(1e-9f, dPdrow.sqrMagnitude) * 700f;
                var v = new Vector2(a, c);
                return v.sqrMagnitude > 1e-12f ? v.normalized : new Vector2(0, -1);
            }

            /// <summary>The shell cap: layers over the scalp's lattice triangles where hair can stand.</summary>
            /// <summary>The lattice's triangles thinned to every <paramref name="step"/>-th row and column (a coarse head is coarse already).</summary>
            private int[] Thinned(int step, double maxPolarStep = 0, bool round = false)
            {
                LatticeHead l = _g.Skull;
                // (a crowd's coarse head has every other row and column already)
                int at = l.Coarse ? Math.Max(1, (step + 1) / 2) : step;
                if (at <= 1) return l.Indices;
                // (lane hair 2: the lattice's rows are far apart over the crown (0.15 rad each), so every 4th or 8th row there makes chords that dip
                // into the skull, and the cap sank under the skin in a band over the crown: rows are added there until no step is over maxPolarStep)
                var extra = new List<int>();
                if (maxPolarStep > 0)
                {
                    int column = l.Stride / 2;
                    double PolarAt(int r, int col) => HeadSurface.PolarOf(new Vector3((float)l.Positions[(r * l.Stride + col) * 3], (float)l.Positions[(r * l.Stride + col) * 3 + 1], (float)l.Positions[(r * l.Stride + col) * 3 + 2]));
                    // (hair 3, round: the step measured down the back and both sides too, where an outline runs, not only down the face's middle)
                    int[] columns = round ? new[] { column, 0, column / 2, column + column / 2 } : new[] { column };
                    double Step(int from, int to) { double most = 0; foreach (int col in columns) most = Math.Max(most, Math.Abs(PolarAt(to, col) - PolarAt(from, col))); return most; }
                    int last = 0;
                    for (int r = 1; r < l.Rows - 1; r++)
                    {
                        if (r % at == 0) { last = r; continue; }
                        // (keep this row if going on to the next would step too far from the last kept)
                        if (Step(last, r + 1) > maxPolarStep) { extra.Add(r); last = r; }
                    }
                }
                return HeadLattice.ThinnedIndices(l.Rows, l.Stride, at, extra.ToArray());
            }

            /// <summary>The shell cap: layers over the scalp's lattice where hair can stand; near, six layers on every 4th row and column, far three on every 8th.</summary>
            public void Shell()
            {
                LatticeHead l = _g.Skull;
                int n = l.Vertices;
                var cover = new double[n];
                var wide = new double[n];
                var mask = new double[n];
                Scalp reach = _g.Scalp;
                reach.Hairline += FrontReach;
                double density = Math.Max(0.05, _g.Scalp.Density);
                for (int v = 0; v < n; v++)
                {
                    double u = l.Uvs[v * 2], vv = l.Uvs[v * 2 + 1];
                    Vector3 p = new Vector3((float)l.Positions[v * 3], (float)l.Positions[v * 3 + 1], (float)l.Positions[v * 3 + 2]);
                    // (the painted scalp's cover, its density taken out: a fade's crop is the stubble under the cap; the cap's own mask)
                    mask[v] = CapMask(HeadSurface.PolarOf(p)) * ShavedMask(HeadSurface.PolarOf(p), u);
                    cover[v] = Math.Min(1, HeadPaint.Cover(u, vv, _g.Scalp) / density) * mask[v];
                    wide[v] = Math.Min(1, HeadPaint.Cover(u, vv, reach) / density);
                }
                float kind = _shape.Curly ? HairMesh.ShellCurly : HairMesh.ShellStraight;
                // (a thick cap, curls, wants more layers to read as a volume)
                bool thick = _shape.Round != null || _shape.Crown > 0.15;
                // (faces-near: the layers' alpha is the hair the shader's own hairline (HairScalpCover, per pixel) may draw there, not the hairline itself: on
                // the thinned lattice the front's corners are 35 mm apart, and the cover laid linearly between them was a ramp over the whole cell that starved
                // the painted hairline and cut it along the cells' diagonals; the thickness still tapers by the hairline's own cover)
                int[] nearTris = Thinned(4, 0.4), farTris = Thinned(8, 0.6);
                // (hair 2: the triangles only the widened front reaches, the ring at the hairline, carry the inner half of the near layers, the hairline's own; the
                // far list none: the triangle budgets, and at a distance the line is a pixel)
                double[] nearAlpha = Reach(wide, cover, mask, ref nearTris, out int[] nearRing), farAlpha = Reach(wide, cover, mask, ref farTris, out _);
                // (hair 2) a cap combed to its knot draws its strands on their own place about the knot (KnotPlace), straight shells only (curls have no comb)
                // (2027) and every other straight cap about the whorl it is combed from: on the atlas's place its strands were crushed at the crown, averaged to one even
                // sheet, a glossy plastic cap
                bool knotted = kind == HairMesh.ShellStraight;
                // (hair 3) A haired head's outline is its cap's outer layers (the inner ones lie inside them; the outermost alone is strands' tips, which the
                // sky shows through), and on every 4th row their chords were 0.4 rad, 23 degrees, apart over the crown and the back: a polygon against the
                // sky. The layers past OutlineFrom of the cap's thickness (where its strands' mean thins out, the outline; a curly cap's stands a little
                // lower) are laid on rows no more than OutlinePolar apart, measured down the face, the back and both sides, and
                // stand clear of the inner layers' corners; the inner layers keep the coarse lattice, inside them.
                int nearLayers = ShellNear + (thick ? 2 : 0), outer = 0;
                for (int layer = 1; layer < nearLayers; layer++) if ((layer + 1.0) / nearLayers > OutlineFrom) outer++;
                Func<int, Vector3, Vector3, double, double, (double Thick, Vector3 Comb)> nearAt = (v, p, nrm, du, row) =>
                    (Thickness(HeadSurface.PolarOf(p), du * 2 * Math.PI * _s.LeftSign, p) * EdgeTaper(cover[v]), CombAt(p, nrm));
                int[] outlineTris = Thinned(4, OutlinePolar, round: true);
                // (their alpha the cap's own cover, not the hairline's reach: the hairline is the inner layers', and on the finer lattice a corner raised to
                // its triangles' most stood over a shaved front's edge)
                double[] outlineAlpha = cover;
                int[] outlineRing = new int[0];
                // (the near list held to NearBudget: inner layers left out, the second first and outward, the innermost, the scalp's own, always kept)
                int coarseCount = KeptCount(nearTris, nearAlpha), coarseRing = KeptCount(nearRing, nearAlpha);
                int fineCount = KeptCount(outlineTris, outlineAlpha), fineRing = KeptCount(outlineRing, outlineAlpha);
                int Cost(int skip)
                {
                    int sum = 0;
                    for (int layer = 0; layer < nearLayers; layer++)
                    {
                        if (layer >= 1 && layer <= skip) continue;
                        bool fine = layer >= nearLayers - outer, inside = (layer + 1.0) / nearLayers <= 0.5;
                        sum += fine ? fineCount + (inside ? fineRing : 0) : coarseCount + (inside ? coarseRing : 0);
                    }
                    return sum;
                }
                int leaveOut = 0;
                while (leaveOut < nearLayers - outer - 1 && _m.NearTriangles + Cost(leaveOut) > NearBudget) leaveOut++;
                var under = new Underlay();
                Layers(nearTris, nearAlpha, nearLayers, 0, true, false, kind, nearAt, lift: true, inner: nearRing, knotted: knotted,
                    layerTo: nearLayers - outer, leaveOut: leaveOut, export: under);
                Layers(outlineTris, outlineAlpha, nearLayers, 0, true, false, kind, nearAt, lift: true, inner: outlineRing, knotted: knotted,
                    layerFrom: nearLayers - outer, over: under);
                Layers(farTris, farAlpha, ShellFar, 0.3, false, true, kind, (v, p, nrm, du, row) =>
                    ((Thickness(HeadSurface.PolarOf(p), du * 2 * Math.PI * _s.LeftSign, p) + SagFar * _r) * EdgeTaper(cover[v]), CombAt(p, nrm)), knotted: knotted);
            }

            // (the thinned lattice's faces are flat: midway between two of its corners they cut that much into the round of the skull (head radii), and a close cap let the
            // painted scalp out in grey patches. Far only: near, each corner is lifted by what the skin rises over its own facets, FacetRise)
            private const double SagFar = 0.045;

            /// <summary>
            /// (faces-near, atlas rows) How far past the painted front hairline the shell's alpha reaches: the shader's hairline (HairScalpCover) is the paint's
            /// broken by noise of up to 0.046 rows and fades 0.008 rows further, so the thinned corner just below it must own some hair to carry it.
            /// </summary>
            private const double FrontReach = 0.07;

            /// <summary>(hair 3) The cap's outer near layers, past <see cref="OutlineFrom"/> of its thickness, its outline: on every 4th column and with rows added until
            /// no step down the head is over <see cref="OutlinePolar"/> rad, some 17 degrees, a chord's bow under a pixel and a half at 400 px of head.</summary>
            private const double OutlineFrom = 0.55;
            private const double OutlinePolar = 0.3;

            /// <summary>(hair 3) How many of <paramref name="tris"/> <see cref="Layers"/> keeps on each layer (its test, for a cap).</summary>
            private int KeptCount(int[] tris, double[] cover)
            {
                int count = 0;
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    if (Math.Max(cover[a], Math.Max(cover[b], cover[c])) < 0.02) continue;
                    if ((_m.Helm == Helm.Hat || _m.Helm == Helm.OpenHat) && Math.Min(cover[a], Math.Min(cover[b], cover[c])) < 0.02) continue;
                    count++;
                }
                return count;
            }

            /// <summary>
            /// (faces-near) The shell's per-corner alpha: every corner that owns some hair (<paramref name="wide"/>) takes the most of the triangles of
            /// <paramref name="tris"/> it is a corner of, so inside every triangle the hair stands at its most and the shader's per-pixel hairline cuts the edge;
            /// a corner owning none (a shaved front beside the hair) keeps none. Times the cap's own masks (a hat's brim, a shaved band), corner by corner.
            /// <paramref name="tris"/> comes back as only the triangles whose hair the narrow cover (<paramref name="narrow"/>) holds; <paramref name="ring"/>, those
            /// only the widened front reaches (hair 2: kept apart for the triangle budgets; a raised corner is also a corner of the triangles outside, so the
            /// layers are given these lists and test nothing more).
            /// </summary>
            private static double[] Reach(double[] wide, double[] narrow, double[] mask, ref int[] tris, out int[] ring)
            {
                int n = wide.Length;
                var most = new double[n];
                var kept = new List<int>();
                var outer = new List<int>();
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    if (Math.Max(wide[a] * mask[a], Math.Max(wide[b] * mask[b], wide[c] * mask[c])) < 0.02) continue;
                    List<int> into = Math.Max(narrow[a], Math.Max(narrow[b], narrow[c])) < 0.02 ? outer : kept;
                    into.Add(a); into.Add(b); into.Add(c);
                    double m = Math.Max(wide[a], Math.Max(wide[b], wide[c]));
                    most[a] = Math.Max(most[a], m); most[b] = Math.Max(most[b], m); most[c] = Math.Max(most[c], m);
                }
                var alpha = new double[n];
                for (int v = 0; v < n; v++) alpha[v] = (wide[v] > 0.001 ? Math.Max(wide[v], most[v]) : wide[v]) * mask[v];
                tris = kept.ToArray();
                ring = outer.ToArray();
                return alpha;
            }

            /// <summary>
            /// (faces-near) For each corner of the triangles <paramref name="keep"/> (of the thinned lattice): how far (m) the drawn skin, the full lattice, rises
            /// over the flat facets it is a corner of. A facet 35 mm tall at the front hairline dips some 2 to 4 mm under the round of the brow, and its inner
            /// layers went under the skin there: the hair's edge was where the facets came out of it, zigzagging along their diagonals. At most
            /// <paramref name="most"/> (a facet over an ear or a lip is not a reason to float the hair off the head).
            /// </summary>
            /// <summary>(hair 3) Layers laid by one call (<see cref="Layers"/>'s export), for another laid over them: their triangles and each corner's outer height (m).</summary>
            private sealed class Underlay { public List<int> Keep; public double[] Off; }

            /// <summary>
            /// (hair 3) <paramref name="value"/>, given at the corners of the triangles <paramref name="keep"/> of a thinned lattice, at every point of the full
            /// lattice inside them (laid flat over each in the atlas, the most where two meet); 0 outside them.
            /// </summary>
            private static double[] Spread(LatticeHead l, List<int> keep, double[] value)
            {
                int n = l.Vertices, stride = l.Stride;
                var at = new double[n];
                double[] uvs = l.Uvs;
                for (int t = 0; t < keep.Count; t += 3)
                {
                    int a = keep[t], b = keep[t + 1], c = keep[t + 2];
                    int r0 = Math.Min(a / stride, Math.Min(b / stride, c / stride)), r1 = Math.Max(a / stride, Math.Max(b / stride, c / stride));
                    int c0 = Math.Min(a % stride, Math.Min(b % stride, c % stride)), c1 = Math.Max(a % stride, Math.Max(b % stride, c % stride));
                    double ax = uvs[a * 2], ay = uvs[a * 2 + 1], bx = uvs[b * 2] - ax, by = uvs[b * 2 + 1] - ay, cx = uvs[c * 2] - ax, cy = uvs[c * 2 + 1] - ay;
                    double den = bx * cy - by * cx;
                    if (Math.Abs(den) < 1e-14) continue;
                    for (int r = r0; r <= r1; r++)
                        for (int col = c0; col <= c1; col++)
                        {
                            int k = r * stride + col;
                            double px = uvs[k * 2] - ax, py = uvs[k * 2 + 1] - ay;
                            double wb = (px * cy - py * cx) / den, wc = (bx * py - by * px) / den, wa = 1 - wb - wc;
                            if (wa < -1e-6 || wb < -1e-6 || wc < -1e-6) continue;
                            at[k] = Math.Max(at[k], wa * value[a] + wb * value[b] + wc * value[c]);
                        }
                }
                return at;
            }

            private static double[] FacetRise(LatticeHead l, List<int> keep, double most)
            {
                int n = l.Vertices, stride = l.Stride;
                var rise = new double[n];
                double[] pos = l.Positions, uvs = l.Uvs;
                for (int t = 0; t < keep.Count; t += 3)
                {
                    int a = keep[t], b = keep[t + 1], c = keep[t + 2];
                    int r0 = Math.Min(a / stride, Math.Min(b / stride, c / stride)), r1 = Math.Max(a / stride, Math.Max(b / stride, c / stride));
                    int c0 = Math.Min(a % stride, Math.Min(b % stride, c % stride)), c1 = Math.Max(a % stride, Math.Max(b % stride, c % stride));
                    if (r1 - r0 < 2 && c1 - c0 < 2) continue;
                    double ax = uvs[a * 2], ay = uvs[a * 2 + 1], bx = uvs[b * 2] - ax, by = uvs[b * 2 + 1] - ay, cx = uvs[c * 2] - ax, cy = uvs[c * 2 + 1] - ay;
                    double den = bx * cy - by * cx;
                    if (Math.Abs(den) < 1e-14) continue;
                    double high = 0;
                    for (int r = r0; r <= r1; r++)
                        for (int col = c0; col <= c1; col++)
                        {
                            int k = r * stride + col;
                            double px = uvs[k * 2] - ax, py = uvs[k * 2 + 1] - ay;
                            double wb = (px * cy - py * cx) / den, wc = (bx * py - by * px) / den, wa = 1 - wb - wc;
                            if (wa < -1e-9 || wb < -1e-9 || wc < -1e-9) continue;
                            double h = 0;
                            for (int axis = 0; axis < 3; axis++)
                                h += (pos[k * 3 + axis] - (wa * pos[a * 3 + axis] + wb * pos[b * 3 + axis] + wc * pos[c * 3 + axis])) * l.Normals[k * 3 + axis];
                            high = Math.Max(high, h);
                        }
                    high = Math.Min(high, most);
                    rise[a] = Math.Max(rise[a], high); rise[b] = Math.Max(rise[b], high); rise[c] = Math.Max(rise[c], high);
                }
                return rise;
            }

            /// <summary>(lane hair 2) The cap thins to the skin at the hairline, so its edge is not a lip standing off the forehead.</summary>
            private static double EdgeTaper(double cover) => 0.15 + 0.85 * Smooth(0, 0.8, cover);

            private static bool SpansMouth(LatticeHead l, int a, int b, int c)
            {
                double lo = 1, hi = 0, du = 0;
                foreach (int v in new[] { a, b, c })
                {
                    double row = 1 - l.Uvs[v * 2 + 1];
                    lo = Math.Min(lo, row); hi = Math.Max(hi, row);
                    du = Math.Max(du, Math.Abs(l.Uvs[v * 2] - 0.5));
                }
                return du < 0.085 && lo < 0.69 && hi > 0.705;
            }

            /// <summary>
            /// Shell layers over the lattice triangles <paramref name="tris"/> where <paramref name="cover"/> stands: each vertex pushed out by its thickness and
            /// combed (<paramref name="at"/>), the layers from <paramref name="from"/> of it to its whole, for the near or the far list.
            /// <paramref name="lift"/>: each corner lifted by what the skin rises over its facets (<see cref="FacetRise"/>), so no layer goes under it.
            /// <paramref name="combUvAt"/>: the comb in the atlas by (du, row), in place of each corner's own (<see cref="CombUv"/>); <paramref name="uvFrom"/>: the
            /// atlas place the layers' uv0 is counted from (the shader lays its strands across the comb on uv0: <see cref="Beard"/>).
            /// </summary>
            private void Layers(int[] tris, double[] cover, int layers, double from, bool near, bool far, float kind, Func<int, Vector3, Vector3, double, double, (double Thick, Vector3 Comb)> at,
                bool lift = false, Func<double, double, Vector2> combUvAt = null, Vector2 uvFrom = default, int[] inner = null, bool knotted = false,
                int layerFrom = 0, int layerTo = int.MaxValue, int leaveOut = 0, Underlay export = null, Underlay over = null)
            {
                LatticeHead l = _g.Skull;
                int n = l.Vertices;
                var used = new bool[n];
                var keep = new List<int>();
                int[] all = tris;
                if (inner != null && inner.Length > 0)
                {
                    all = new int[tris.Length + inner.Length];
                    tris.CopyTo(all, 0);
                    inner.CopyTo(all, tris.Length);
                }
                int innerFrom = int.MaxValue;
                for (int t = 0; t < all.Length; t += 3)
                {
                    if (t == tris.Length) innerFrom = keep.Count;
                    int a = all[t], b = all[t + 1], c = all[t + 2];
                    if (Math.Max(cover[a], Math.Max(cover[b], cover[c])) < 0.02) continue;
                    // (under a hat every corner has hair: a coarse triangle would reach over the brim)
                    if ((_m.Helm == Helm.Hat || _m.Helm == Helm.OpenHat) && Math.Min(cover[a], Math.Min(cover[b], cover[c])) < 0.02) continue;
                    // (a beard's triangle never spans the mouth: a thinned lattice would join the lips and close it)
                    if (kind == HairMesh.BeardShell && SpansMouth(l, a, b, c)) continue;
                    keep.Add(a); keep.Add(b); keep.Add(c);
                    used[a] = used[b] = used[c] = true;
                }
                if (keep.Count == 0) return;
                var thickOf = new double[n];
                var combOf = new Vector3[n];
                var combUvOf = new Vector2[n];
                for (int v = 0; v < n; v++)
                {
                    if (!used[v]) continue;
                    double du = l.Uvs[v * 2] - 0.5, row = 1 - l.Uvs[v * 2 + 1];
                    var p = new Vector3((float)l.Positions[v * 3], (float)l.Positions[v * 3 + 1], (float)l.Positions[v * 3 + 2]);
                    var nrm = new Vector3(l.Normals[v * 3], l.Normals[v * 3 + 1], l.Normals[v * 3 + 2]).normalized;
                    (double thick, Vector3 comb) = at(v, p, nrm, du, row);
                    thickOf[v] = thick;
                    combOf[v] = comb;
                    combUvOf[v] = combUvAt != null ? combUvAt(du, row) : CombUv(du, row, comb);
                }
                double[] rise = lift ? FacetRise(l, keep, 0.08 * _r) : null;
                // (hair 6) how much each corner lies under a tied band
                double[] pressOf = null;
                if (_tied && kind != HairMesh.BeardShell)
                {
                    pressOf = new double[n];
                    for (int v = 0; v < n; v++)
                    {
                        if (!used[v]) continue;
                        var p = new Vector3((float)l.Positions[v * 3], (float)l.Positions[v * 3 + 1], (float)l.Positions[v * 3 + 2]);
                        pressOf[v] = UnderBand(_tie, HeadSurface.PolarOf(p), (l.Uvs[v * 2] - 0.5) * 2 * Math.PI);
                    }
                }
                // (hair 3) the layers under these, as another call laid them: their outer corners' heights spread over their facets
                double[] floor = over != null && over.Keep != null ? Spread(l, over.Keep, over.Off) : null;
                if (export != null) { export.Keep = keep; export.Off = new double[n]; }
                int lastLayer = Math.Min(layers, layerTo) - 1;
                // (the heights exported are the outermost layer laid: when the budget leaves out the last inner layers, the one under them, else the
                // layers over them had no floor and dipped under these)
                int exportLayer = lastLayer;
                while (exportLayer >= 1 && exportLayer <= leaveOut) exportLayer--;
                var map = new int[n];
                // (hair 3: only the layers from layerFrom up to layerTo, of the cap's `layers`, less layers 1 to leaveOut)
                for (int layer = Math.Max(0, layerFrom); layer <= lastLayer; layer++)
                {
                    if (layer >= 1 && layer <= leaveOut) continue;
                    float f = (float)(from + (1 - from) * (layer + 1.0) / layers);
                    for (int v = 0; v < n; v++)
                    {
                        if (!used[v]) continue;
                        var p = new Vector3((float)l.Positions[v * 3], (float)l.Positions[v * 3 + 1], (float)l.Positions[v * 3 + 2]);
                        var nrm = new Vector3(l.Normals[v * 3], l.Normals[v * 3 + 1], l.Normals[v * 3 + 2]).normalized;
                        double thick = thickOf[v];
                        Vector3 comb = combOf[v];
                        // (2 mm and more off the skin, which bulges between a thinned lattice's points; the outer layers droop along the comb)
                        // (lane hair 2: a base under every layer, not a floor: the drawn head bulges a couple of millimetres off its lattice's points in
                        // places, and a thin cap's layers sank under it there in pale blotches)
                        // (faces-near: and lifted by what the skin rises over the corner's flat facets, so even the inner layers stand clear of it in a tall cell)
                        // (hair 3: the layers laid between the skin's rise and the cap's own thickness, not each on top of the rise: on the coarse lattice a
                        // corner's rise is its facets' bulge, millimetres, and the outer layers stood out by it at every corner, the outline a polygon of them)
                        double up = rise != null ? rise[v] : 0;
                        float off = 0.002f + (float)(up < thick ? up + (thick - up) * f : up + thick * f);
                        // (and layers on a finer lattice than those under them stand clear of them: over their facets, their corners' heights)
                        if (floor != null) off = Math.Max(off, (float)floor[v] + 0.0005f);
                        // (hair 6: under a tied band the hair is pressed flat under its inner face, every layer, so none stands through the cloth: off the
                        // lattice's corner, not on the skin's rise over its facets (a coarse facet's corners stood up to 9 mm off the skin there, FacetRise);
                        // between the corners it may dip under the skin's bulge, under the cloth)
                        double pressed = pressOf != null ? pressOf[v] : 0;
                        if (pressed > 0) off = (float)(off + (Math.Min(off, _tie.Under + up * (1 - pressed)) - off) * pressed);
                        if (export != null && layer == exportLayer) export.Off[v] = off;
                        Vector3 point = p + nrm * off + comb * (float)(thick * 0.25 * f * f * (1 - pressed));
                        Vector2 cuv = combUvOf[v];
                        var colour = new Color(1, cuv.x * 0.5f + 0.5f, cuv.y * 0.5f + 0.5f, (float)cover[v]);
                        Vector2 place = knotted ? KnotPlace(p) : Vector2.zero;
                        map[v] = _m.Add(point, nrm, comb, new Vector4((float)l.Uvs[v * 2] - uvFrom.x, (float)l.Uvs[v * 2 + 1] - uvFrom.y, place.x, place.y), new Vector2(f, kind), colour, v);
                    }
                    // (hair 2: the hairline's ring only in the inner half)
                    int upTo = f <= 0.5f ? keep.Count : Math.Min(keep.Count, innerFrom);
                    for (int t = 0; t < upTo; t += 3) _m.Tri(map[keep[t]], map[keep[t + 1]], map[keep[t + 2]], near, far);
                }
            }

            /// <summary>A path's points resampled to <paramref name="count"/> equal steps.</summary>
            private static List<Vector3> Resample(List<Vector3> path, int count)
            {
                var lengths = new double[path.Count];
                for (int i = 1; i < path.Count; i++) lengths[i] = lengths[i - 1] + (path[i] - path[i - 1]).magnitude;
                double total = lengths[path.Count - 1];
                var result = new List<Vector3>();
                int k = 1;
                for (int i = 0; i <= count; i++)
                {
                    double want = total * i / count;
                    while (k < path.Count - 1 && lengths[k] < want) k++;
                    double span = lengths[k] - lengths[k - 1];
                    float t = span > 1e-12 ? (float)((want - lengths[k - 1]) / span) : 0;
                    result.Add(i == 0 ? path[0] : Vector3.Lerp(path[k - 1], path[k], Mathf.Clamp01(t)));
                }
                return result;
            }

            /// <summary>(hair 6) A lock's height off the scalp where a tied band holds it down (<see cref="UnderBand"/>): under the band's inner face.</summary>
            private double Pressed(double offset, double polar, double azimuth)
            {
                double pressed = _tied ? UnderBand(_tie, polar, azimuth) : 0;
                return pressed > 0 ? offset + (Math.Min(offset, _tie.Under) - offset) * pressed : offset;
            }

            /// <summary>(hair 8) Under a hat, the share of a lock's way from the cheek's side it keeps as it goes aside round the face (0: all to the cheek's side).</summary>
            private const double AsideKeep = 0.5;

            /// <summary>
            /// The way a lock falls from a root on the scalp: over the head's surface (out by <paramref name="offset"/>, the cap's thickness and more as it
            /// goes) while the head still bulges, kept clear of the face, then down under its weight to <paramref name="toY"/> (m from the head's centre),
            /// standing out by <paramref name="flare"/>, back over the shoulders by <paramref name="drape"/>, before the chest (<paramref name="front"/>).
            /// </summary>
            private List<Vector3> Fall(double polar, double azimuth, double offset, double toY, double flare, double drape, bool front, out int anchor, double maxLength = double.PositiveInfinity, bool aside = true)
            {
                var path = new List<Vector3>();
                _s.AtPolar(polar, azimuth, out Vector3 p0, out Vector3 n0, out anchor, out _, out _);
                path.Add(p0 + n0 * (float)Pressed(offset * 0.6, polar, azimuth));
                double side = Math.Sign(azimuth == 0 ? 1 : azimuth);
                double az = azimuth, q = polar;
                // (hair 8) where a lock beside the face goes to: the cheek's side; under a hat, out toward it by half its way there, so the locks keep their
                // order and half their spacing (rooted at the brim, the five or six from the temple were all drawn to the cheek's side and met in one place
                // before the ear, a dark crossed tuft; bareheaded they root higher and the look is kept)
                const double faceSide = 1.25;
                double asideTo = Hatted && Math.Abs(azimuth) < faceSide ? faceSide - (faceSide - Math.Abs(azimuth)) * AsideKeep : faceSide;
                double length = 0;
                Vector3 last = path[0], leave = path[0], outward = new Vector3(n0.x, 0, n0.z);
                for (int step = 0; step < 40; step++)
                {
                    q += 0.07;
                    // (round the face: a lock beside it goes out toward the cheek's side as it comes down)
                    if (aside && Math.Abs(az) < asideTo && q > LeavePolar(az) - 0.25) az = side * (Math.Abs(az) + (asideTo - Math.Abs(az)) * 0.45);
                    _s.AtPolar(q, az, out Vector3 p, out Vector3 n, out _, out _, out _);
                    Vector3 at = p + n * (float)Pressed(offset * (1 + 0.04 * step), q, az);
                    if (at.y < toY || n.y < -0.25 || q > 2.9) break;
                    length += (at - last).magnitude;
                    path.Add(at);
                    last = at;
                    leave = at;
                    outward = new Vector3(n.x, 0, n.z);
                    if (length > maxLength) return path;
                }
                if (outward.sqrMagnitude < 1e-8f) outward = new Vector3(-1, 0, 0);
                outward.Normalize();
                // then straight down
                double y = leave.y;
                double stepY = 0.25 * _r;
                Vector3 at2 = leave;
                while (y > toY && length < maxLength)
                {
                    y = Math.Max(toY, y - stepY);
                    double below = leave.y - y;
                    Vector3 next = new Vector3(leave.x, (float)y, leave.z) + outward * (float)(flare * _r * Smooth(0, 1.2 * _r, below) + 0.02 * _r * Smooth(0, 0.5 * _r, below));
                    // the shoulders: below the jaw, long hair lies on the back (drape) or before the chest (front), and narrows to the neck's width
                    double shoulder = Smooth(-1.0 * _r, -2.0 * _r, y);
                    if (front)
                    {
                        next.x = Mathf.Lerp(next.x, (float)(0.55 * _r), (float)shoulder);
                        next.z = Mathf.Lerp(next.z, (float)(Math.Sign(next.z) * 1.05 * _r), (float)shoulder);
                    }
                    else if (drape > 0 || leave.x < 0)
                    {
                        // (mac-hair pass 3: judged on the studio body, the back of a man's upper back is about 1.1 r behind the head's centre: at 0.95 r the hair sank into it)
                        float backX = (float)(-(1.18 + 0.3 * drape) * _r);
                        float pull = (float)(shoulder * (leave.x < -0.2 * _r ? 1 : Math.Max(drape, 0.35) / 0.55));
                        next.x = Mathf.Lerp(next.x, Mathf.Min(next.x, backX), Mathf.Clamp01(pull));
                        // (lane hair 2: lower down it spreads over the back and the shoulder blades, its edges wrapping forward a little: a mass lying
                        // on the back, not a plane hung behind it)
                        double spread = drape > 0 ? Smooth(-2.0 * _r, -3.2 * _r, y) : 0;
                        float zLimit = (float)((0.9 + 0.45 * spread) * _r);
                        next.z = Mathf.Lerp(next.z, Mathf.Clamp(next.z * (float)(1 + 0.35 * spread), -zLimit, zLimit), (float)shoulder);
                        float wrap = next.z / zLimit;
                        next.x += (float)(0.28 * _r * spread * wrap * wrap);
                    }
                    length += (next - at2).magnitude;
                    path.Add(next);
                    at2 = next;
                }
                return path;
            }

            /// <summary>One card along a path: a strip <paramref name="width"/> wide (tapering by <paramref name="taper"/> to the tip), lying round the head.</summary>
            private void Strip(List<Vector3> path, double width, double taper, float kind, float ragged, int anchor, bool near, bool far, double twist = 0, double rootLength = 0, double core = 0, double twistFrom = 0, float depth = 1f, float card = 0f)
            {
                int count = path.Count;
                if (count < 2) return;
                // (lane hair 2: the root faded in over rootLength (m), so the card's start blends into the cap; a core where the card is a solid mass)
                double pathLength = 0;
                for (int i = 1; i < count; i++) pathLength += (path[i] - path[i - 1]).magnitude;
                float rootShare = (float)Math.Min(0.6, rootLength / Math.Max(1e-6, pathLength));
                double run = 0;
                var ids = new int[count * 2];
                for (int i = 0; i < count; i++)
                {
                    Vector3 p = path[i];
                    Vector3 along = (path[Math.Min(count - 1, i + 1)] - path[Math.Max(0, i - 1)]).normalized;
                    Vector3 radial = new Vector3(p.x, p.y * 0.3f, p.z);
                    if (radial.sqrMagnitude < 1e-10f) radial = Vector3.up;
                    radial.Normalize();
                    Vector3 across = Vector3.Cross(along, radial);
                    if (across.sqrMagnitude < 1e-10f) across = Vector3.Cross(along, Vector3.right);
                    across.Normalize();
                    // (twistFrom: lying flat on the head down to that share of its length, turned by twist only from there to its tip)
                    double turn = twistFrom > 0 ? twist * Smooth(twistFrom, 1, (double)i / (count - 1)) : twist;
                    if (turn != 0) across = Quaternion.AngleAxis((float)turn, along) * across;
                    Vector3 normal = Vector3.Cross(across, along).normalized;
                    if (Vector3.Dot(normal, radial) < 0) normal = -normal;
                    float t = (float)i / (count - 1);
                    if (i > 0) run += (path[i] - path[i - 1]).magnitude;
                    float swing = (float)(run * t);
                    float w = (float)(width * (1 - taper * t) * 0.5);
                    // root shade: the card's root sits in the cap's shadow
                    float ao = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(t * 3));
                    var c = new Color(ao, 0.5f + 0.5f * (float)core, rootShare, depth);
                    // (hair 7: uv0.z the card's own number, so its clumps and their ends are its own, not every card's alike)
                    ids[i * 2] = _m.Add(p - across * w, normal, along, new Vector4(0, t, card, 0), new Vector2(ragged, kind), c, anchor, swing);
                    ids[i * 2 + 1] = _m.Add(p + across * w, normal, along, new Vector4(1, t, card, 0), new Vector2(ragged, kind), c, anchor, swing);
                }
                for (int i = 0; i < count - 1; i++)
                {
                    _m.Tri(ids[i * 2], ids[i * 2 + 1], ids[i * 2 + 2], near, far);
                    _m.Tri(ids[i * 2 + 1], ids[i * 2 + 3], ids[i * 2 + 2], near, far);
                }
            }

            private double CapThickAt(double polar, double azimuth)
            {
                _s.AtPolar(polar, azimuth, out Vector3 p, out _, out _, out _, out _);
                return Thickness(polar, azimuth, p);
            }

            /// <summary>(hair 7) A hanging card's own number, 0.05 to 0.95 by its ring and place (not drawn from the build's random numbers: the cards stay where they were).</summary>
            private static float CardNumber(int ring, int i)
            {
                double x = Math.Sin(ring * 12.9898 + i * 78.233 + 0.5) * 43758.5453;
                return (float)(0.05 + 0.9 * (x - Math.Floor(x)));
            }

            /// <summary>(hair 4) The innermost ring of hanging cards' light, of the outermost's (a shell's innermost layer has 0.55 of its outermost's).</summary>
            private const double HangInnerDepth = 0.62;

            /// <summary>
            /// The hang: cards round the head from inside the cap down to where the cut ends (the fringe over the brow, the sides, the back). Long hair
            /// (lane hair 2) takes a third ring of narrower cards turned at varied angles over the other two, so it is a mass with depth, not a curtain;
            /// each card's root fades into the cap, its length and width vary, and the back falls longest in a soft V.
            /// </summary>
            public void Hang(double below = 0)
            {
                float kind = _shape.Texture == "straight" ? HairMesh.Card : HairMesh.CardWavy;
                float ragged = _shape.Blunt ? 0.08f : 0.45f;
                bool longHair = (!double.IsNaN(_shape.Back) && _shape.Back < -1.5) || (!double.IsNaN(_shape.Sides) && _shape.Sides < -1.5);
                int rings = longHair ? 3 : 2;
                for (int ring = 0; ring < rings; ring++)
                {
                    // (hair 4) the ring's depth in the mass, for the shader's light on it (HairCardOcclusion): the innermost in the shade of the others, the outermost
                    // in the full light, as a shell's layers are; under 0.99 marks a hanging card (a long beard's keep 1, as before)
                    float depth = (float)(0.98 * (HangInnerDepth + (1 - HangInnerDepth) * ring / (rings - 1.0)));
                    int count = HangNear;
                    for (int i = 0; i < count; i++)
                    {
                        double spacing = 2 * Math.PI / count;
                        double azimuth = -Math.PI + (i + 0.5 * ring + 0.25 + (ring == 2 ? 0.25 : 0)) * spacing + (ring > 0 ? (_random.NextDouble() - 0.5) * 0.5 * spacing : 0);
                        double a = Math.Abs(azimuth);
                        bool far = ring == 0 && i % 2 == 0;
                        bool fringe = !double.IsNaN(_shape.Fringe) && a < 0.75;
                        if (below > 0 && a < 1.7) continue;
                        if (fringe)
                        {
                            if (Hatted || ring == 2) continue;
                            double top = 0.25 + 0.1 * ring;
                            double thick = CapThickAt(top, azimuth);
                            List<Vector3> path = Fall(top, azimuth, thick * (0.85 + 0.15 * ring), _shape.Fringe * _r, 0, 0, false, out int an, aside: false);
                            Strip(Resample(path, far ? 3 : 6), 2 * Math.PI * _r * 0.75 / count * 1.9, 0.15, kind, ragged, an, true, far, 0, 0.05 * _r, depth: depth, card: CardNumber(ring, i));
                            continue;
                        }
                        if (double.IsNaN(_shape.Fringe) && a < 0.5) continue;
                        double w = Smooth(1.2, 1.8, a);
                        double sides = double.IsNaN(_shape.Sides) ? double.NaN : _shape.Sides;
                        double back = double.IsNaN(_shape.Back) ? double.NaN : _shape.Back;
                        if (double.IsNaN(sides) && double.IsNaN(back)) continue;
                        if (double.IsNaN(sides)) { if (w < 0.5) continue; sides = back; }
                        if (double.IsNaN(back)) { if (w > 0.5) continue; back = sides; }
                        double toY = (sides + (back - sides) * w) * _r;
                        // (long hair: the back falls longest in a soft V, every card its own length)
                        if (longHair) toY -= 0.25 * _r * Smooth(2.4, Math.PI, a);
                        if (Hatted) toY = Math.Min(toY, -0.3 * _r);
                        double root = Math.Max(below > 0 ? below : Hatted ? BrimPolar : 0.3, LeavePolar(azimuth) - 0.55 + 0.12 * ring + (ring == 2 ? 0.1 : 0));
                        // (hair 6: under a tied band they come out from under its lower edge, as under a hat from under its brim: a card laid over the band's
                        // width stood through it, its chords across the round of the head and its edges a flat strip's)
                        if (_tied) root = Math.Max(root, BandFoot(_tie, azimuth));
                        double thick2 = CapThickAt(root, azimuth);
                        double jitter = (_random.NextDouble() - 0.5) * (longHair ? 0.45 : 0.15) * _r;
                        double flare = _shape.Flare + 0.02 * ring + (ring == 2 ? 0.03 : 0);
                        List<Vector3> fall = Fall(root, azimuth, thick2 * (0.8 + 0.25 * ring), toY + jitter, flare, _shape.Drape, false, out int anchor);
                        int segments = far ? 4 : Math.Max(4, Math.Min(10, (int)(fall.Count * 0.6)));
                        double width = 2 * Math.PI * _r * 1.05 / count * (ring == 0 ? 2.0 : ring == 1 ? 1.7 : 1.2) * (0.8 + 0.4 * _random.NextDouble());
                        // (the outer ring's cards are turned a good deal, so seen from any side some show their face and no edge lines up)
                        double twist = (_random.NextDouble() - 0.5) * (ring == 2 ? 70 : 20);
                        Strip(Resample(fall, segments), width, longHair ? 0.5 : 0.3, kind, ragged, anchor, true, far, twist, 0.28 * _r, depth: depth, card: CardNumber(ring, i));
                    }
                }
            }

            public void Part(HairPart part, int mirror, double below = 0)
            {
                if (below > 0)
                {
                    var under = new HairPart { Kind = part.Kind, Polar = Math.Max(part.Polar, below), Azimuth = part.Azimuth, Length = part.Length - (Math.Max(part.Polar, below) - part.Polar) * 1.0,
                        Share = part.Share, Braid = part.Braid, Arc = part.Arc, Fall = part.Fall, Tie = part.Tie };
                    Plait(under, part.Azimuth * mirror);
                    return;
                }
                double azimuth = part.Azimuth * mirror;
                switch (part.Kind)
                {
                    case HairPart.Kinds.Knot:
                        // (a hat open on top lets a knot on the crown through it, lifted clear of the cloth)
                        if (Hatted && !(_helm == Helm.OpenHat && part.Polar < CrownKnotPolar)) return;
                        Knot(part.Polar, azimuth, part.SizeX, part.SizeY, part.SizeZ, part.Lift + (Hatted ? 0.12 : 0), part.Band);
                        break;
                    case HairPart.Kinds.Plait:
                        if (Hatted && part.Polar < BrimPolar)
                        {
                            // (lane hair 2: a queue or a tail rooted under the hat shows from under its brim, the part above it hidden)
                            if (part.Length - (BrimPolar - part.Polar) < 0.3) return;
                            Part(part, mirror, BrimPolar);
                            return;
                        }
                        Plait(part, azimuth);
                        break;
                    case HairPart.Kinds.Ropes:
                        if (Hatted) return;
                        Ropes(part);
                        break;
                    case HairPart.Kinds.Chonmage:
                        if (Hatted) return;
                        Chonmage();
                        break;
                    case HairPart.Kinds.Ribbon:
                        if (Hatted || !Ribboned) return;
                        Ribbons(part);
                        break;
                }
            }

            /// <summary>A knot: an ellipsoid of coiled hair (a bun, a topknot) set on the cap, a band round its foot.</summary>
            private void Knot(double polar, double azimuth, double sx, double sy, double sz, double lift, bool band)
            {
                _s.AtPolar(polar, azimuth, out Vector3 p, out Vector3 n, out int anchor, out _, out _);
                double thick = Thickness(polar, azimuth, p);
                Vector3 up = n;
                Vector3 fwd = Vector3.ProjectOnPlane(Vector3.right, up);
                if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.ProjectOnPlane(Vector3.up, up);
                fwd.Normalize();
                Vector3 side = Vector3.Cross(up, fwd).normalized;
                // (the web's sizes are the knot's half-axes, of r: it sits down into the cap, not on it)
                Vector3 centre = p + up * (float)(thick * 0.6 + (sy * 0.75 + lift) * _r);
                // (hair3 waist) a knot tied with ribbons (Ribbons) is drawn in at the tie: the bundle pinched to WaistWidth of its half-width over the band's
                // height, its turns swelling out again above, and below it a foot as wide as FootWidth where it goes into the cap's hair; the band lies close
                // round the waist, a millimetre or two proud of the hair. (Laid outside the knot at 0.86 of its half-width it stood off it like a square
                // collar, wider than its foot, the turns cutting its upper edge.) An untied knot keeps its cord inside the round ellipsoid, as before.
                HairPart ribbon = band ? Array.Find(_shape.Parts, q => q.Kind == HairPart.Kinds.Ribbon) : null;
                bool tied = ribbon != null && Ribboned && !Hatted;
                int lon = 12, lat = 8;
                // the rows' angles from the top: every lat-th of a half turn, and where tied the waist's edges and the swell's ends on rows of their own
                var rows = new List<double>();
                for (int j = 0; j <= lat; j++) rows.Add(Math.PI * j / lat);
                if (tied)
                {
                    foreach (double c in new[] { WaistAt + WaistHalf + WaistSwellUp, WaistAt + WaistHalf, WaistAt - WaistHalf })
                    {
                        double th = Math.Acos(c);
                        int near = rows.FindIndex(q => Math.Abs(q - th) < 0.12);
                        if (near >= 0) rows[near] = th; else rows.Add(th);
                    }
                    rows.Sort();
                }
                int count = rows.Count;
                var ids = new int[(lon + 1) * count];
                for (int j = 0; j < count; j++)
                {
                    double th = rows[j];
                    double c = Math.Cos(th), sn = Math.Sin(th);
                    // (the waist's share: 1 over the band, out to 0 where the turns have swelled back; the foot's width below it)
                    double waist = tied ? WaistShare(c) : 0;
                    double round = tied ? Math.Max(sn, FootWidth * Smooth(WaistAt, WaistAt - 0.2, c)) : sn;
                    for (int i = 0; i <= lon; i++)
                    {
                        double ph = 2 * Math.PI * i / lon;
                        Vector3 d, nn;
                        if (!tied)
                        {
                            // a coiled knot is lumpy: its turns stand out a little
                            double lump = 1 + 0.06 * Math.Sin(3 * ph + 2 * th) * Math.Sin(th);
                            d = fwd * (float)(Math.Sin(th) * Math.Cos(ph) * sx * lump * _r) + up * (float)(Math.Cos(th) * sy * _r) + side * (float)(Math.Sin(th) * Math.Sin(ph) * sz * lump * _r);
                            nn = (fwd * (float)(Math.Sin(th) * Math.Cos(ph) / sx) + up * (float)(Math.Cos(th) / sy) + side * (float)(Math.Sin(th) * Math.Sin(ph) / sz)).normalized;
                        }
                        else
                        {
                            Vector3 At(double t2, double p2)
                            {
                                double c2 = Math.Cos(t2), s2 = Math.Sin(t2);
                                double w2 = WaistShare(c2);
                                double r2 = Math.Max(s2, FootWidth * Smooth(WaistAt, WaistAt - 0.2, c2));
                                double lump2 = 1 + 0.06 * Math.Sin(3 * p2 + 2 * t2) * s2 * (1 - w2);
                                double h = r2 * lump2 + (WaistWidth - r2 * lump2) * w2;
                                return fwd * (float)(h * Math.Cos(p2) * sx * _r) + up * (float)(c2 * sy * _r) + side * (float)(h * Math.Sin(p2) * sz * _r);
                            }
                            d = At(th, ph);
                            // (its normal from the drawn-in shape itself: across the turns by a small step either way, round by another)
                            Vector3 along = At(Math.Min(Math.PI, th + 0.01), ph) - At(Math.Max(0, th - 0.01), ph), round2 = At(th, ph + 0.01) - At(th, ph - 0.01);
                            nn = Vector3.Cross(along, round2).normalized;
                            Vector3 outward = d - up * (float)(c * sy * _r);
                            if (nn.sqrMagnitude < 0.5f || sn < 1e-3) nn = (fwd * (float)(Math.Sin(th) * Math.Cos(ph) / sx) + up * (float)(Math.Cos(th) / sy) + side * (float)(Math.Sin(th) * Math.Sin(ph) / sz)).normalized;
                            else if (Vector3.Dot(nn, outward) < 0) nn = -nn;
                        }
                        // the hair wound round it: along the turns
                        Vector3 t = (-fwd * (float)Math.Sin(ph) + side * (float)Math.Cos(ph)).normalized;
                        double share = th / Math.PI;
                        // (the waist in the band's shade)
                        float ao = (float)((0.6 + 0.4 * Smooth(1, 0.2, share)) * (1 - 0.15 * waist));
                        // (hair 2: u across the turns, v along them, as a tail's tube has its strands along v: u round the knot drew its strands down its
                        // meridians, across the turns its light runs along. The turns climb a little as they go round, a coil: 0.3 of the way up each time
                        // round, which is a whole number of the shader's 70 strands, so the seam is unseen. u is the row's share of the half turn, so the
                        // waist's own rows carry the coil through unbroken)
                        ids[j * (lon + 1) + i] = _m.Add(centre + d, nn, t, new Vector2((float)(share + 0.3 * i / lon), (float)i / lon), new Vector2(0, HairMesh.Knot), new Color(ao, 0.5f, 0, 1), anchor);
                    }
                }
                for (int j = 0; j < count - 1; j++)
                    for (int i = 0; i < lon; i++)
                    {
                        int a = ids[j * (lon + 1) + i], b = ids[j * (lon + 1) + i + 1], c = ids[(j + 1) * (lon + 1) + i], d = ids[(j + 1) * (lon + 1) + i + 1];
                        _m.Tri(a, c, b, true, true);
                        _m.Tri(b, c, d, true, true);
                    }
                if (!band) return;
                _bandAxis = up;
                _banded = true;
                if (!tied)
                {
                    _bandCentre = centre - up * (float)(sy * 0.62 * _r);
                    _bandRadius = Math.Max(sx, sz) * 0.62 * _r;
                    _bandHeight = 0.07 * _r;
                    Ring(_bandCentre, up, _bandRadius, _bandHeight, new Color(0.1f, 0.08f, 0.07f), anchor);
                    return;
                }
                // the ribbon's band round the waist: a little shorter than it, so its edges lie on it and the turns swell out beyond them, and round (12 sides)
                _bandCentre = centre + up * (float)(WaistAt * sy * _r);
                _bandRadius = WaistWidth * Math.Max(sx, sz) * _r + 0.0015;
                _bandHeight = 2 * WaistHalf * sy * _r * 0.85;
                Ring(_bandCentre, up, _bandRadius, _bandHeight, Hex(ribbon.Tie, new Color(0.16f, 0.23f, 0.36f)), anchor, sides: 12);
            }

            /// <summary>A ribbon-tied knot's waist (<see cref="Knot"/>): its middle's height (of the knot's half-height, from its centre), its half-height,
            /// how far below and above it the turns swell back, and its width and the foot's below it (of the knot's half-width).</summary>
            private const double WaistAt = -0.5, WaistHalf = 0.1, WaistSwell = 0.15, WaistSwellUp = 0.4, WaistWidth = 0.5, FootWidth = 0.68;

            /// <summary>How much of a tied knot's row at <paramref name="c"/> (the cosine of its angle from the top) is drawn in to the waist: 1 over the band,
            /// out to 0 at the foot below it and, more slowly, up the swell above (the bundle rounds out over the tie, not in a ledge).</summary>
            private static double WaistShare(double c) => Smooth(WaistHalf + (c > WaistAt ? WaistSwellUp : WaistSwell), WaistHalf, Math.Abs(c - WaistAt));

            /// <summary>A tie or a band: a short tube of solid colour round <paramref name="axis"/>.</summary>
            private void Ring(Vector3 centre, Vector3 axis, double radius, double height, Color colour, int anchor, float swing = 0, int sides = 8)
            {
                axis.Normalize();
                Vector3 a = Vector3.Cross(axis, Vector3.right);
                if (a.sqrMagnitude < 1e-6f) a = Vector3.Cross(axis, Vector3.up);
                a.Normalize();
                Vector3 b = Vector3.Cross(axis, a);
                var ids = new int[(sides + 1) * 2];
                for (int i = 0; i <= sides; i++)
                {
                    double ph = 2 * Math.PI * i / sides;
                    Vector3 d = a * (float)Math.Cos(ph) + b * (float)Math.Sin(ph);
                    for (int k = 0; k < 2; k++)
                        ids[i * 2 + k] = _m.Add(centre + d * (float)radius + axis * (float)((k - 0.5) * height), d, axis, new Vector2((float)i / sides, k), new Vector2(0, HairMesh.Solid), colour, anchor, swing);
                }
                for (int i = 0; i < sides; i++)
                {
                    _m.Tri(ids[i * 2], ids[i * 2 + 2], ids[i * 2 + 1], true, true);
                    _m.Tri(ids[i * 2 + 1], ids[i * 2 + 2], ids[i * 2 + 3], true, true);
                }
            }

            /// <summary>A tube along a path (a plait, a tail, a rope, the chonmage): <paramref name="lobes"/> for a plait's crossings.</summary>
            private void Tube(List<Vector3> path, double radius, double tipRadius, int sides, float kind, bool lobes, int anchor, bool near, bool far, double tieAt = -1, Color tie = default, bool swings = true)
            {
                int count = path.Count;
                if (count < 2) return;
                var ids = new int[count * (sides + 1)];
                double total = 0;
                var lengths = new double[count];
                for (int i = 1; i < count; i++) { total += (path[i] - path[i - 1]).magnitude; lengths[i] = total; }
                Vector3 prevA = Vector3.zero;
                for (int i = 0; i < count; i++)
                {
                    Vector3 along = (path[Math.Min(count - 1, i + 1)] - path[Math.Max(0, i - 1)]).normalized;
                    Vector3 a = i == 0 ? Vector3.Cross(along, Vector3.up) : prevA - along * Vector3.Dot(prevA, along);
                    if (a.sqrMagnitude < 1e-8f) a = Vector3.Cross(along, Vector3.right);
                    a.Normalize();
                    prevA = a;
                    Vector3 b = Vector3.Cross(along, a);
                    double s = lengths[i] / Math.Max(1e-9, total);
                    double rad = radius + (tipRadius - radius) * Smooth(0.6, 1, s);
                    // past a tie the hair spreads a little, then ends in a point
                    if (tieAt > 0 && s > tieAt) rad = radius * 0.8 * (1 + 0.4 * Smooth(tieAt, tieAt + 0.04, s)) * (1 - Smooth(tieAt + 0.04, 1, s) * 0.85);
                    if (lobes) rad *= 1 + 0.2 * Math.Abs(Math.Sin(Math.PI * lengths[i] / (2.2 * radius)));
                    for (int k = 0; k <= sides; k++)
                    {
                        double ph = 2 * Math.PI * k / sides;
                        Vector3 d = a * (float)Math.Cos(ph) + b * (float)Math.Sin(ph);
                        ids[i * (sides + 1) + k] = _m.Add(path[i] + d * (float)rad, d, along, new Vector2((float)k / sides, (float)(lengths[i] / (2 * radius) / 8)),
                            new Vector2((float)s, kind), new Color(1, 0.5f, 0, 1), anchor, swings ? (float)(lengths[i] * s) : 0);
                    }
                }
                for (int i = 0; i < count - 1; i++)
                    for (int k = 0; k < sides; k++)
                    {
                        int p0 = ids[i * (sides + 1) + k], p1 = ids[i * (sides + 1) + k + 1], p2 = ids[(i + 1) * (sides + 1) + k], p3 = ids[(i + 1) * (sides + 1) + k + 1];
                        _m.Tri(p0, p2, p1, near, far);
                        _m.Tri(p1, p2, p3, near, far);
                    }
                if (tieAt > 0)
                {
                    int at = 0;
                    while (at < count - 1 && lengths[at] / total < tieAt) at++;
                    Vector3 axis = (path[Math.Min(count - 1, at + 1)] - path[Math.Max(0, at - 1)]).normalized;
                    Ring(path[at], axis, radius * 0.85, radius * 0.9, tie, anchor, swings ? (float)(lengths[at] * lengths[at] / Math.Max(1e-9, total)) : 0);
                }
            }

            private static Color Hex(string hex, Color fallback)
            {
                if (hex != null && ColorUtility.TryParseHtmlString(hex, out Color c)) return c;
                return fallback;
            }

            /// <summary>A plait or a tail from its root, falling to its length (a loop, half way and back).</summary>
            private void Plait(HairPart part, double azimuth)
            {
                double radius = BundleRadius(part.Share, part.Braid ? "plait" : "tail");
                double thick = CapThickAt(part.Polar, azimuth);
                double length = part.Length * _r * (part.Loop ? 0.5 : 1);
                List<Vector3> path = Fall(part.Polar, azimuth, thick + radius * 0.7, -10 * _r, part.Arc, part.Fall == "back" ? 0.4 : 0, part.Fall == "front", out int anchor, length);
                // (a tail stands off its root a little, where the hair is gathered)
                List<Vector3> near = Resample(path, Math.Max(6, Math.Min(24, (int)(part.Length * 4))));
                List<Vector3> far = Resample(path, Math.Max(3, Math.Min(8, (int)(part.Length * 1.5))));
                float kind = part.Braid ? HairMesh.Braid : HairMesh.Knot;
                Color tie = Hex(part.Tie, new Color(0.08f, 0.07f, 0.06f));
                double tieAt = part.Tie != null || part.Braid ? 0.86 : -1;
                Tube(near, radius, radius * (part.Braid ? 0.7 : 0.35), 6, kind, part.Braid, anchor, true, false, tieAt, tie);
                Tube(far, radius, radius * 0.6, 4, kind, false, anchor, false, true);
            }

            /// <summary>Ropes (locs, a moran's braids) from roots spread over the scalp.</summary>
            private void Ropes(HairPart part)
            {
                double radius = BundleRadius(part.Share, "loc");
                for (int i = 0; i < part.Count; i++)
                {
                    double golden = i * 2.39996;
                    double azimuth = Math.Atan2(Math.Sin(golden), Math.Cos(golden));
                    if (Math.Abs(azimuth) < 0.5) azimuth = Math.Sign(azimuth + 1e-9) * (0.5 + Math.Abs(azimuth) * 0.3);
                    double polar = 0.35 + (LeavePolar(azimuth) - 0.55) * ((i * 0.618) % 1);
                    double thick = CapThickAt(polar, azimuth);
                    double length = part.Length * _r * (0.85 + 0.3 * _random.NextDouble());
                    List<Vector3> path = Fall(polar, azimuth, thick + radius, -10 * _r, 0.03, 0.3, false, out int anchor, length);
                    bool far = i % 2 == 0;
                    Tube(Resample(path, 6), radius, radius * 0.7, 4, part.Braid ? HairMesh.Braid : HairMesh.Knot, false, anchor, true, false);
                    if (far) Tube(Resample(path, 3), radius * 1.2, radius, 3, HairMesh.Knot, false, anchor, false, true);
                }
            }

            /// <summary>The chonmage: the queue oiled, folded forward and laid along the shaved pate from the crown's back.</summary>
            private void Chonmage()
            {
                double radius = 0.06 * _r;
                var path = new List<Vector3>();
                int anchor = -1;
                for (int i = 0; i <= 8; i++)
                {
                    double t = i / 8.0;
                    // from the back of the crown (polar 0.62 behind) over the top to just before the crown in front (polar 0.3)
                    double polar = 0.62 - 0.92 * t;
                    double azimuth = polar >= 0 ? Math.PI : 0;
                    _s.AtPolar(Math.Abs(polar), azimuth, out Vector3 p, out Vector3 n, out int an, out _, out _);
                    if (i == 0) anchor = an;
                    double lift = radius * (1.2 + 0.8 * Math.Sin(Math.PI * Math.Min(1, t * 1.2)));
                    path.Add(p + n * (float)lift);
                }
                Tube(path, radius * 1.15, radius * 0.6, 6, HairMesh.Knot, false, anchor, true, true, swings: false);
                // the tie at its root
                Vector3 axis = (path[1] - path[0]).normalized;
                Ring(path[1], axis, radius * 1.1, radius * 0.8, new Color(0.85f, 0.85f, 0.82f), anchor);
            }

            /// <summary>
            /// A knot's ribbons: tied round its band (<see cref="Knot"/>), they leave it at the back side by side and lie down over the cap, then fall
            /// down his back. (hair3 ribbon) They were laid from a root on the cap a little behind the knot, apart from its band, under the hair's
            /// outer layers at their root and turned 15 degrees about their length all the way, so each went into the hair along a slant and showed
            /// as a sharp spike where it came out; and the two lay half over each other in one plane. Now they start on the band, lie flat over the
            /// cap clear of its hair (turned only once they hang), one a little over the other.
            /// </summary>
            private void Ribbons(HairPart part)
            {
                Color colour = Hex(part.Tie, new Color(0.16f, 0.23f, 0.36f));
                double width = 0.12 * _r;
                for (int k = 0; k < part.Count; k++)
                {
                    double s = k - (part.Count - 1) * 0.5;
                    double azimuth = part.Azimuth + s * 0.18;
                    double thick = CapThickAt(part.Polar, azimuth);
                    // (over the cap's outermost strands and what its corners rise by over the skin, FacetRise; the upper one over the other)
                    double offset = thick * 1.1 + (0.035 + 0.012 * k) * _r;
                    List<Vector3> fall = Fall(part.Polar, azimuth, offset, -10 * _r, 0.05, 0.3, false, out int anchor, part.Length * _r);
                    List<Vector3> path = Resample(fall, 7);
                    if (_banded)
                    {
                        // from the band's back, the two side by side
                        Vector3 back = Vector3.ProjectOnPlane(path[1] - _bandCentre, _bandAxis).normalized;
                        Vector3 across = Vector3.Cross(_bandAxis, back).normalized;
                        Vector3 root = _bandCentre + back * (float)(_bandRadius + 0.012 * _r * (k + 1)) + across * (float)(s * width * 0.7) - _bandAxis * (float)(_bandHeight * 0.2);
                        path[0] = root;
                    }
                    int start = _m.Count;
                    Strip(path, width, 0, HairMesh.Solid, 0, anchor, true, true, 15 * (k * 2 - 1), twistFrom: 0.35);
                    for (int v = start; v < _m.Count; v++) _m.Colours[v] = colour;
                }
            }

            /// <summary>The beard: a shell over the painted beard's area (the chin's, the jaw's, the lip's), and a long beard's cards hanging from the chin.</summary>
            public void Beard()
            {
                LatticeHead l = _g.Skull;
                int n = l.Vertices;
                string fh = _m.FacialHair;
                var cover = new double[n];
                for (int v = 0; v < n; v++) cover[v] = BeardArea(l.Uvs[v * 2] - 0.5, 1 - l.Uvs[v * 2 + 1], fh);
                double thickBase = fh == "longBeard" ? 0.09 : HairStyles.Beard(fh) ? 0.065 : 0.045;
                Vector3 Down(Vector3 nrm, double du, double row)
                {
                    Vector3 down = Vector3.ProjectOnPlane(new Vector3(0.15f, -1, 0), nrm);
                    // a moustache combed down and out from the philtrum
                    if (row < 0.69) down = Vector3.ProjectOnPlane(new Vector3(0, -1, (float)(Math.Sign(du) * _s.LeftSign * 0.8)), nrm);
                    return down.normalized;
                }
                (double, Vector3) At(int v, Vector3 p, Vector3 nrm, double du, double row)
                {
                    // fuller on the chin, thin over the lip and up the cheek
                    double thick = thickBase * _r * (0.45 + 0.55 * Smooth(0.66, 0.8, row)) * (0.4 + 0.6 * Smooth(0, 0.5, cover[v]));
                    return (thick, Down(nrm, du, row));
                }
                // (faces-near) The shader lays a shell's strands across its comb on uv0 x (1400, 700): on the atlas's own place (u about 0.5, v 0.33: some 220
                // strand cells from its origin) a comb turning from corner to corner (the moustache's, out to either side and round the curve of the lip) turned
                // the strands by hundreds of cells in a few, so they came out crushed, sheared and averaged into blocks, black and grey (the garbled moustache).
                // A beard's uv0 is counted from the mouth's middle instead, and its comb is one per part (each side of the philtrum, the middle, below the lip),
                // so its strands lie straight and even.
                Vector2 CombThere(double du, double row)
                {
                    _s.At(du, row, out _, out Vector3 nrm, out _);
                    return CombUv(du, row, Down(nrm, du, row));
                }
                Vector2 lipLeft = CombThere(-0.04, 0.658), lipMiddle = CombThere(0, 0.658), lipRight = CombThere(0.04, 0.658), underLip = CombThere(0, 0.79);
                Vector2 Comb(double du, double row) => row >= 0.69 ? underLip : du > 1e-9 ? lipRight : du < -1e-9 ? lipLeft : lipMiddle;
                var mouth = new Vector2(0.5f, (float)(1 - 0.69));
                // (the beard on the full lattice near: the mouth's rows are close together; every 2nd row and column far)
                // (a moustache alone on every row and column: it is no wider than two of a thinned lattice's, which left it in two scraps by the mouth's corners)
                // (a crowd man's is painted on his face and no shell laid over it, HeadPaint.PaintBeard and the face's _Beard: made on his painted head and worn on his
                // photo head, it cut in and out of the lip and the jaw in black scraps. A moustache alone is the face's paint on every man: _Mustache)
                if (!_g.Painted && fh != "mustache" && fh != "handlebar")
                {
                    bool lip = !HairStyles.Beard(fh);
                    Layers(Thinned(lip ? 1 : 3), cover, BeardNear, 0, true, false, HairMesh.BeardShell, At, lift: true, combUvAt: Comb, uvFrom: mouth);
                    Layers(Thinned(lip ? 2 : 6), cover, BeardFar, 0.3, false, true, HairMesh.BeardShell, At, combUvAt: Comb, uvFrom: mouth);
                }
                if (fh != "longBeard") return;
                // the long beard: cards from the chin and the jaw down onto the chest, drawn together to a rounded point
                int cards = 9;
                _s.At(0, 0.86, out Vector3 chin, out _, out _);
                for (int i = 0; i < cards; i++)
                {
                    double s = (i - (cards - 1) * 0.5) / ((cards - 1) * 0.5);
                    double du = s * 0.13, row = 0.8 + 0.06 * (1 - s * s);
                    _s.At(du, row, out Vector3 p, out Vector3 nrm, out int anchor);
                    Vector3 root = p + nrm * (float)(thickBase * _r * 0.6);
                    var path = new List<Vector3> { root };
                    Vector3 end = new Vector3(chin.x + (float)(0.12 * _r), chin.y - (float)(0.75 * _r), root.z * 0.35f);
                    for (int k = 1; k <= 6; k++)
                    {
                        float t = k / 6f;
                        Vector3 q = Vector3.Lerp(root, end, t);
                        // bowed out over the chin and the throat
                        q.x += (float)(Math.Sin(Math.PI * t) * 0.12 * _r);
                        path.Add(q);
                    }
                    Strip(path, 0.11 * _r * 2.2, 0.55, HairMesh.CardWavy, 0.45f, anchor, true, i % 2 == 0, 0, 0.1 * _r);
                }
                // (lane hair 2) its body: wide cards solid at the core, curved round the chin and turned at the sides, so at a distance it is a mass with
                // strands only at its edges, not a sparse fringe
                int body = 5;
                for (int i = 0; i < body; i++)
                {
                    double s = (i - (body - 1) * 0.5) / ((body - 1) * 0.5);
                    double du = s * 0.1, row = 0.79 + 0.05 * (1 - s * s);
                    _s.At(du, row, out Vector3 p, out Vector3 nrm, out int anchor);
                    Vector3 root = p + nrm * (float)(thickBase * _r * 0.45);
                    var path = new List<Vector3> { root };
                    Vector3 end = new Vector3(chin.x + (float)(0.1 * _r), chin.y - (float)(0.68 * _r), root.z * 0.3f);
                    for (int k = 1; k <= 5; k++)
                    {
                        float t = k / 5f;
                        Vector3 q = Vector3.Lerp(root, end, t);
                        q.x += (float)(Math.Sin(Math.PI * t) * (0.1 + 0.04 * (1 - s * s)) * _r);
                        path.Add(q);
                    }
                    Strip(path, 0.3 * _r, 0.6, HairMesh.CardWavy, 0.3f, anchor, true, true, s * 55, 0.12 * _r, 0.7);
                }
            }
        }
    }
}
