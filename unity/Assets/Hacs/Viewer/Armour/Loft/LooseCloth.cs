using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>What the loft noted of a garment's points for its drape: the limb's stretch each lies on (0 none; <see cref="LooseCloth"/>'s, plus one on his right), how far along it and round it.</summary>
    public sealed class LimbCloth
    {
        public byte[] Limb;
        public float[] Along, Round;
    }

    /// <summary>
    /// The room and the folds of a man's clothes. The loft cuts every sleeve and trouser leg to the limb; here, once a build, each is let out as its people cut it (<c>DRAPES</c> in loftunity.json, worn
    /// by outfit, <c>WEARS</c>): so much cloth round the limb at each place along it, gathered where it is tied, a few folds in the crook and over the gather, and how far it sags under a limb held out,
    /// which the shader lets fall to whichever side is down. Nothing is let out farther than the armour, the skirt or the other leg leaves room for. And the wrapped collar of an East Asian coat, a band
    /// round the nape crossing on the breast, the wearer's left over the right. No cloth is simulated, and no bone added. No UnityEngine here.
    /// </summary>
    public static class LooseCloth
    {
        /// <summary>The switch, on; <c>-hacsNoDrapes</c> turns it off.</summary>
        public static bool On = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsNoDrapes") < 0;

        /// <summary>So many times the loft's own rings along a garment with folds.</summary>
        public const double Rows = 2.2;
        public const int UpperSleeve = 1, ForeSleeve = 3, Thigh = 5, Shin = 7;
        /// <summary>How near (m) cloth may come to what is worn over it, and to the man's own middle between his legs.</summary>
        private const double Clear = 0.004, Middle = 0.003;
        /// <summary>How far (m) out what is worn over the cloth is looked for, and how steeply cloth held in there may stand up beside it.</summary>
        private const double Reach = 0.12, Steep = 0.8;
        /// <summary>How much of the room under a skirt a thigh's cloth takes: the leg moves in there.</summary>
        private const double UnderSkirt = 0.35;
        /// <summary>Added to the bone in clothFallWay's packed number: a round sag, not a bag's narrow fold (HacsArmour.shader).</summary>
        private const int Round = 32;

        // ---- what is worn

        /// <summary>An outfit's look with its garments' drapes named on them (WEARS): what the look says itself stays.</summary>
        public static DressValue Worn(DressValue look, string outfit)
        {
            if (!On || !look.IsObject || outfit == null) return look;
            DressValue wears = LoftData.Shared.Tables.Get("WEARS").Get(outfit);
            if (!wears.IsObject) return look;
            foreach (string piece in wears.Keys)
            {
                DressValue own = look.Get(piece), more = wears.Get(piece);
                if (!own.IsObject) continue;
                foreach (string key in more.Keys) if (own.Get(key).IsNull) own = Js2.With(own, key, more.Get(key));
                look = Js2.With(look, piece, own);
            }
            return look;
        }

        /// <summary>The drape a garment of the look has, or null.</summary>
        public static DressValue Of(DressValue garment)
        {
            DressValue name = garment.Get("drape");
            return On && name.IsString ? LoftData.Shared.Tables.Get("DRAPES").Get(name.Text) : DressValue.Null;
        }

        // ---- let out

        /// <summary>
        /// Folds about a place along a limb (<c>at</c>, <c>span</c> to either side), <c>deep</c> (m): across it, a <c>wave</c> (m) from one to the next, or down it, so many <c>round</c> it; aslant by
        /// <c>lean</c>; deepest on the side <c>turn</c> looks to (0 the front, 3.14 the back), with a <c>share</c> of that on the other.
        /// </summary>
        private sealed class Fold { public double At, Span, Wave, Deep, Lean, Turn, Share, Phase, Round; }

        private sealed class Cut
        {
            public (double At, double Out)[] Ease, Hang;
            public Fold[] Folds;

            public static Cut Of(DressValue drape)
            {
                if (!drape.IsObject) return null;
                (double, double)[] Pairs(string key)
                {
                    DressValue list = drape.Get(key);
                    if (!list.IsArray) return Array.Empty<(double, double)>();
                    var made = new (double, double)[list.Count];
                    for (int k = 0; k < made.Length; k++) made[k] = (list[k][0].Number, list[k][1].Number);
                    return made;
                }
                DressValue folds = drape.Get("folds");
                var cut = new Cut { Ease = Pairs("ease"), Hang = Pairs("hang"), Folds = new Fold[folds.IsArray ? folds.Count : 0] };
                for (int k = 0; k < cut.Folds.Length; k++)
                {
                    DressValue f = folds[k];
                    cut.Folds[k] = new Fold
                    {
                        At = f.Get("at").Number, Span = f.Get("span").Number, Wave = Js2.Num(f.Get("wave"), 1), Deep = f.Get("deep").Number, Lean = Js2.Num(f.Get("lean"), 0), Turn = Js2.Num(f.Get("turn"), 0),
                        Share = Js2.Num(f.Get("share"), 1), Round = Js2.Num(f.Get("round"), 0), Phase = Js2.Num(f.Get("phase"), 0),
                    };
                }
                return cut;
            }

            public static double At1((double At, double Out)[] list, double u)
            {
                if (list.Length == 0) return 0;
                if (u <= list[0].At) return list[0].Out;
                for (int k = 1; k < list.Length; k++)
                {
                    if (u > list[k].At) continue;
                    double s = (u - list[k - 1].At) / (list[k].At - list[k - 1].At);
                    s = s * s * (3 - 2 * s);
                    return list[k - 1].Out + (list[k].Out - list[k - 1].Out) * s;
                }
                return list[list.Length - 1].Out;
            }

            /// <summary>The folds' height (m, 0 in their valleys) at <paramref name="u"/> along the limb (1 its joint) and an angle round it, a stretch being <paramref name="metres"/> long.</summary>
            public double Folded(double u, double angle, double metres, int side)
            {
                double all = 0;
                foreach (Fold f in Folds)
                {
                    double off = (u - f.At) / f.Span;
                    if (Math.Abs(off) >= 1) continue;
                    double env = (1 - off * off) * (1 - off * off), about = angle - f.Turn;
                    // (each fold a little aslant round the limb and nowhere quite even, and his two sides unlike)
                    double phase = f.Phase + 2.1 * side + (f.Round > 0
                        ? f.Round * angle + f.Lean * off * (side == 0 ? 1 : -1) + 0.8 * Math.Sin(angle + 5 * u + f.Phase)
                        : 2 * Math.PI * (u - f.At) * metres / f.Wave + f.Lean * Math.Cos(about + (side == 0 ? 0.5 : -0.7)) + 0.7 * Math.Sin(2 * about + 1.3 * side + f.Phase));
                    double crest = Math.Abs(Math.Cos(phase / 2));
                    all += f.Deep * env * (f.Share + (1 - f.Share) * (0.5 + 0.5 * Math.Cos(about))) * (1 - (1 - crest) * (1 - crest));
                }
                return all;
            }
        }

        /// <summary>The build's garments let out, in place. <paramref name="coarse"/>: at the crowd's level, whose few rings carry no folds.</summary>
        public static void Drape(FitFinal f, BoneFrame[] frames, DressValue look, LimbCloth cloth, bool coarse)
        {
            if (!On || cloth == null) return;
            Cut sleeves = Cut.Of(Of(look.Get("top"))), legs = Cut.Of(Of(look.Get("bottom")));
            if (sleeves == null && legs == null) return;
            int n = f.Vertices;
            var way = new D3[n];
            var axis = new D3[n];
            var into = new double[n];
            var folded = new double[n];
            var limit = new double[n];
            for (int v = 0; v < n; v++) limit[v] = double.PositiveInfinity;
            for (int stretch = UpperSleeve; stretch <= Shin; stretch += 2)
                for (int side = 0; side < 2; side++)
                {
                    int limb = stretch + side;
                    Cut cut = stretch < Thigh ? sleeves : legs;
                    if (cut == null) continue;
                    int bone = stretch == UpperSleeve ? side == 0 ? Rig.LUpperArm : Rig.RUpperArm : stretch == ForeSleeve ? side == 0 ? Rig.LForearm : Rig.RForearm : stretch == Thigh ? side == 0 ? Rig.LThigh : Rig.RThigh : side == 0 ? Rig.LShin : Rig.RShin;
                    D3 origin = frames[bone].Origin, line = D3.Sub(frames[bone].End, origin);
                    double length = D3.Length(line);
                    line = D3.Scale(line, 1 / length);
                    List<int> over = null;
                    for (int v = 0; v < n; v++)
                    {
                        if (cloth.Limb[v] != limb) continue;
                        double u = cloth.Along[v] + (stretch == ForeSleeve || stretch == Shin ? 1 : 0);
                        D3 at = At(f, v), off = D3.Sub(at, origin);
                        axis[v] = D3.Add(origin, D3.Scale(line, D3.Dot(off, line)));
                        D3 r = D3.Sub(at, axis[v]);
                        double radius = D3.Length(r);
                        if (radius < 1e-4) continue;
                        way[v] = D3.Scale(r, 1 / radius);
                        double hang = coarse ? 0 : Cut.At1(cut.Hang, u);
                        double fold = coarse ? 0.35 * Mean(cut, u) : cut.Folded(u, cloth.Round[v], length, side);
                        into[v] = (coarse ? 0.75 : 1) * Cut.At1(cut.Ease, u) + fold;
                        folded[v] = coarse ? 0 : fold;
                        over ??= Over(f, cloth, origin, line, length);
                        limit[v] = Math.Max(0, Room(f, over, at, way[v]) * (stretch < Thigh ? 1 : UnderSkirt) - Clear);
                        // (a leg's inner side keeps to its own half)
                        if (stretch >= Thigh && way[v].Z * (at.Z >= 0 ? 1 : -1) < -0.05) limit[v] = Math.Min(limit[v], Math.Max(0, (Math.Abs(at.Z) - Middle) / Math.Abs(way[v].Z)));
                        if (hang > 0) Hang(f, v, axis[v], line, hang, cloth.Round[v], bone);
                    }
                }
            Gentle(f, cloth, limit);
            for (int v = 0; v < n; v++)
            {
                double by = Math.Min(into[v], limit[v]);
                if (cloth.Limb[v] == 0) continue;
                D3 to = D3.Add(At(f, v), D3.Scale(way[v], by));
                f.Positions[v * 3] = (float)to.X; f.Positions[v * 3 + 1] = (float)to.Y; f.Positions[v * 3 + 2] = (float)to.Z;
                way[v] = D3.Scale(way[v], Math.Max(1e-6, Math.Min(folded[v], by)));
            }
            Light(f, cloth, way);
        }

        /// <summary>What the folds stand out on the whole, for a level too coarse to draw them.</summary>
        private static double Mean(Cut cut, double u)
        {
            double all = 0;
            foreach (Fold f in cut.Folds)
            {
                double off = (u - f.At) / f.Span;
                if (Math.Abs(off) < 1) all += f.Deep * (1 - off * off) * (1 - off * off);
            }
            return all;
        }

        private static D3 At(FitFinal f, int v) => new D3(f.Positions[v * 3], f.Positions[v * 3 + 1], f.Positions[v * 3 + 2]);

        /// <summary>The triangles by a limb that are no garment's own and no skin: what is worn over it.</summary>
        private static List<int> Over(FitFinal f, LimbCloth cloth, D3 origin, D3 line, double length)
        {
            var over = new List<int>();
            for (int t = 0; t < f.Indices.Length; t += 3)
            {
                int a = f.Indices[t];
                if (cloth.Limb[a] != 0 || f.Regions[a] == "skin") continue;
                D3 off = D3.Sub(At(f, a), origin);
                double along = D3.Dot(off, line);
                if (along < -0.3 * length - 0.05 || along > 1.2 * length + 0.05 || D3.Length(D3.Sub(off, D3.Scale(line, along))) > 0.32) continue;
                over.Add(t);
            }
            return over;
        }

        private static double Room(FitFinal f, List<int> over, D3 at, D3 way)
        {
            double least = double.PositiveInfinity;
            // (from a little inside: cloth fitted close under a plate may stand a hair out of it)
            D3 from = D3.Sub(at, D3.Scale(way, 0.006));
            foreach (int t in over)
            {
                D3 a = At(f, f.Indices[t]);
                D3 off = D3.Sub(a, at);
                if (D3.Dot(off, off) > 0.05) continue;
                double hit = Hit(from, way, a, At(f, f.Indices[t + 1]), At(f, f.Indices[t + 2]));
                if (hit > 0 && hit < Reach && hit - 0.006 < least) least = hit - 0.006;
            }
            return least;
        }

        private static double Hit(D3 from, D3 way, D3 a, D3 b, D3 c)
        {
            D3 e = D3.Sub(b, a), g = D3.Sub(c, a), p = D3.Cross(way, g);
            double det = D3.Dot(e, p);
            if (Math.Abs(det) < 1e-14) return -1;
            D3 s = D3.Sub(from, a);
            double u = D3.Dot(s, p) / det;
            if (u < 0 || u > 1) return -1;
            D3 q = D3.Cross(s, e);
            double v = D3.Dot(way, q) / det;
            return v < 0 || u + v > 1 ? -1 : D3.Dot(g, q) / det;
        }

        /// <summary>Cloth held in somewhere stands up beside it no more steeply than <see cref="Steep"/>.</summary>
        private static void Gentle(FitFinal f, LimbCloth cloth, double[] limit)
        {
            for (int pass = 0; pass < 6; pass++)
            {
                bool any = false;
                for (int t = 0; t < f.Indices.Length; t += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = f.Indices[t + e], b = f.Indices[t + (e + 1) % 3];
                        if (cloth.Limb[a] == 0 || cloth.Limb[a] != cloth.Limb[b]) continue;
                        double far = Steep * D3.Length(D3.Sub(At(f, a), At(f, b)));
                        if (limit[a] > limit[b] + far) { limit[a] = limit[b] + far; any = true; }
                        if (limit[b] > limit[a] + far) { limit[b] = limit[a] + far; any = true; }
                    }
                if (!any) break;
            }
        }

        /// <summary>A point's sag: what the shader needs to let it down (FitFinish.FallOf's channels), nothing of it standing in the build.</summary>
        private static void Hang(FitFinal f, int v, D3 middle, D3 line, double hang, double round, int bone)
        {
            f.FallOff ??= new float[f.Vertices * 4];
            f.FallWay ??= new float[f.Vertices * 4];
            D3 to = D3.Sub(middle, At(f, v));
            f.FallOff[v * 4] = (float)to.X; f.FallOff[v * 4 + 1] = (float)to.Y; f.FallOff[v * 4 + 2] = (float)to.Z; f.FallOff[v * 4 + 3] = 0;
            f.FallWay[v * 4] = (float)(line.X * hang); f.FallWay[v * 4 + 1] = (float)(line.Y * hang); f.FallWay[v * 4 + 2] = (float)(line.Z * hang);
            f.FallWay[v * 4 + 3] = 7 * (1 + 64 * (bone + Round));
        }

        // ---- the wrapped collar

        /// <summary>
        /// The collar of a wrapped coat (a drape's <c>collar</c>, m): a band <c>wide</c> round the nape, <c>high</c> on it, coming forward over the collar bones and straight to where the two cross,
        /// <c>cross</c> under the neck's root, the wearer's left over the right and on under his belt or his armour; inside it the edge of his shirt, <c>under</c>, and in the opening his skin, where
        /// the coat's round-necked trunk was. Points and triangles added; each goes with the body right under it.
        /// </summary>
        public static FitFinal Collar(FitFinal f, BoneFrame[] frames, DressValue look, bool coarse)
        {
            DressValue spec = Of(look.Get("top")).Get("collar");
            if (!On || !spec.IsObject || look.Get("top").IsNull) return f;
            if (spec.Get("scoop").IsArray) Scoop(f, frames, spec.Get("scoop")[0].Number, spec.Get("scoop")[1].Number);
            double wide = spec.Get("wide").Number, high = spec.Get("high").Number, cross = spec.Get("cross").Number, under = coarse ? 0 : Js2.Num(spec.Get("under"), 0);
            D3 root = frames[Rig.Neck].Origin;
            var near = new List<int>();
            for (int t = 0; t < f.Indices.Length; t += 3)
            {
                int a = f.Indices[t];
                if ((f.Regions[a] != "top" && f.Regions[a] != "skin") || f.Cloth != null && (a >= f.Cloth.Limb.Length || f.Cloth.Limb[a] != 0)) continue;
                D3 off = D3.Sub(At(f, a), root);
                if (off.Y > -0.32 && off.Y < 0.12 && Math.Abs(off.Z) < 0.2) near.Add(t);
            }
            if (near.Count == 0) return f;
            // the outermost of the body along a line from inside it
            bool Out(D3 from, D3 way, out double far, out int vertex)
            {
                far = -1;
                vertex = -1;
                foreach (int t in near)
                {
                    double hit = Hit(from, way, At(f, f.Indices[t]), At(f, f.Indices[t + 1]), At(f, f.Indices[t + 2]));
                    if (hit <= far || hit > 0.22) continue;
                    far = hit;
                    D3 p = D3.Add(from, D3.Scale(way, hit));
                    double least = double.PositiveInfinity;
                    for (int e = 0; e < 3; e++)
                    {
                        double d = D3.Length(D3.Sub(At(f, f.Indices[t + e]), p));
                        if (d < least) { least = d; vertex = f.Indices[t + e]; }
                    }
                }
                return far > 0;
            }
            const double turn = Math.PI / 3;
            // (round the neck: an angle from the front, and a height over its root; before: a place aside of the middle, and a height)
            (D3 At, D3 Way, int On) Neck(double angle, double y, double side)
            {
                var way = new D3(Math.Cos(angle), 0, side * Math.Sin(angle));
                D3 from = D3.Add(root, new D3(0, y, 0));
                if (!Out(from, way, out double far, out int v)) far = 0.07;
                return (D3.Add(from, D3.Scale(way, far)), way, v);
            }
            (D3 At, D3 Way, int On) Breast(double z, double y)
            {
                D3 from = D3.Add(root, new D3(-0.02, y, z));
                if (!Out(from, D3.UnitX, out double far, out int v)) far = 0.09;
                return (D3.Add(from, D3.Scale(D3.UnitX, far)), D3.UnitX, v);
            }
            double Inner(double angle) => high * (angle > Math.PI * 0.6 ? 1 - 0.3 * (1 - (angle - Math.PI * 0.6) / (Math.PI * 0.4)) : 0.7 - 1.1 * (1 - (angle - turn) / (Math.PI * 0.6 - turn)));
            double startY = Inner(turn), startZ = Math.Abs(D3.Sub(Neck(turn, startY, 1).At, root).Z), slope = (startY + cross) / startZ;
            var grown = new Added(f);
            int back = coarse ? 5 : 12, fore = coarse ? 6 : 16;
            (double Across, double Lift)[] section = coarse ? new[] { (0.0, 0.6), (1.0, 0.4) } : new[] { (0.0, -0.6), (0.06, 1.0), (0.92, 1.0), (1.0, 0.0) };
            void Band(double side, double width, double inside, double lift, string role)
            {
                var laid = new (D3 At, D3 Way, int On)[back + fore + 1, section.Length];
                for (int k = 0; k <= back + fore; k++)
                {
                    double z = 0, y = 0, angle = 0;
                    bool front = k > back;
                    if (!front) { angle = Math.PI + (turn - Math.PI) * k / back; y = Inner(angle); }
                    else { z = startZ - (startZ + 0.075) * (k - back) / fore; y = startY - slope * (startZ - z); }
                    double lean = Math.Sqrt(1 + slope * slope);
                    // (round the neck the band lies down the slope of the shoulder: so much lower that it is as wide as it is)
                    double breadth = front ? width : width * (0.6 + 0.4 * Math.Max(0, Math.Min(1, (2.2 - angle) / (2.2 - turn)))), drop = breadth;
                    if (!front)
                    {
                        D3 edge = Neck(angle, y, side).At;
                        for (double low = 0, top = breadth * 1.1; top - low > 0.0015;)
                        {
                            drop = (low + top) / 2;
                            if (D3.Length(D3.Sub(Neck(angle, y - drop, side).At, edge)) > breadth) top = drop; else low = drop;
                        }
                    }
                    for (int c = 0; c < section.Length; c++)
                    {
                        double across = section[c].Across * breadth - inside;
                        laid[k, c] = front ? Breast(side * (z + across * slope / lean), y - across / lean) : Neck(angle, y - across * drop / breadth, side);
                    }
                }
                // (a stiff band, folded and sewn: it runs smooth over what is uneven under it, and never through it)
                for (int c = 0; c < section.Length; c++)
                {
                    var smooth = new D3[back + fore + 1];
                    for (int k = 0; k < smooth.Length; k++) smooth[k] = laid[k, c].At;
                    for (int pass = 0; pass < (coarse ? 1 : 6); pass++)
                    {
                        var was = (D3[])smooth.Clone();
                        for (int k = 1; k < smooth.Length - 1; k++) smooth[k] = D3.Add(D3.Scale(was[k], 0.5), D3.Scale(D3.Add(was[k - 1], was[k + 1]), 0.25));
                    }
                    for (int k = 1; k < smooth.Length - 1; k++)
                    {
                        double sunk = D3.Dot(D3.Sub(laid[k, c].At, smooth[k]), laid[k, c].Way);
                        laid[k, c].At = D3.Add(smooth[k], D3.Scale(laid[k, c].Way, Math.Max(0, Math.Min(0.012, sunk))));
                    }
                }
                int[] last = null;
                for (int k = 0; k <= back + fore; k++)
                {
                    var row = new int[section.Length];
                    for (int c = 0; c < section.Length; c++)
                    {
                        (D3 at, D3 way, int on) = laid[k, c];
                        D3 normal = on < 0 ? way : D3.Normalize(D3.Add(way, new D3(f.Normals[on * 3], f.Normals[on * 3 + 1], f.Normals[on * 3 + 2])));
                        row[c] = grown.Point(D3.Add(at, D3.Scale(normal, lift * section[c].Lift + 0.0005)), normal, on < 0 ? near[0] : on, role);
                    }
                    for (int c = 0; last != null && c < section.Length - 1; c++) grown.Quad(last[c], last[c + 1], row[c], row[c + 1], side > 0);
                    last = row;
                }
            }
            if (under > 0) { Band(-1, 0.02, under, 0.0045, "shirt"); Band(1, 0.02, under, 0.0055, "shirt"); }
            Band(-1, wide, 0, 0.007, "trim");
            Band(1, wide, 0, 0.0095, "trim");
            // the coat's trunk in the opening is his skin
            double Mouth(double angle, int side)
            {
                D3 edge = D3.Sub(Neck(angle, Inner(angle), side == 0 ? 1 : side).At, root);
                return Math.Sqrt(edge.X * edge.X + edge.Z * edge.Z);
            }
            string[] regions = (string[])f.Regions.Clone();
            var bared = new HashSet<int>();
            foreach (int t in near)
                for (int e = 0; e < 3; e++)
                {
                    int v = f.Indices[t + e];
                    if (regions[v] != "top") continue;
                    D3 off = D3.Sub(At(f, v), root);
                    double angle = Math.Abs(Math.Atan2(off.Z, off.X)), aside = Math.Abs(off.Z);
                    if (angle > Math.PI * 0.6) continue;
                    if (angle < turn && aside < startZ ? off.Y > startY - slope * (startZ - aside) - wide * 0.3 : off.Y > -0.03 && Math.Sqrt(off.X * off.X + off.Z * off.Z) < Mouth(Math.Max(turn, angle), Math.Sign(off.Z)) + wide * 0.3) { regions[v] = "skin"; bared.Add(v); }
                }
            f.Regions = regions;
            // (and lies as deep as his skin, the coat's cut edge under his neck's)
            foreach (int v in bared) for (int k = 0; k < 3; k++) f.Positions[v * 3 + k] -= 0.006f * f.Normals[v * 3 + k];
            return grown.Done();
        }

        /// <summary>
        /// A cuirass' upper edge brought down before the breast (<c>scoop</c>: how far under the neck's root, and half how wide, m), where the loft carries it to the neck: what stood over the
        /// line is laid along it, so its edge is the line's.
        /// </summary>
        private static void Scoop(FitFinal f, BoneFrame[] frames, double deep, double half)
        {
            D3 root = frames[Rig.Neck].Origin;
            double Line(double z) => -deep * Math.Max(0, 1 - Math.Pow(Math.Abs(z) / half, 2.5));
            var breast = new List<int>();
            for (int v = 0; v < f.Vertices; v++)
            {
                D3 off = D3.Sub(At(f, v), root);
                if (!LoftRoles.PlatePaints.Contains(f.Regions[v]) && f.Regions[v] != "armor" && f.Regions[v] != "gold" || off.X < 0.01 || Math.Abs(off.Z) > half || off.Y < -deep - 0.08 || off.Y > 0.06) continue;
                breast.Add(v);
            }
            var to = new List<(int V, D3 At)>();
            foreach (int v in breast)
            {
                D3 at = At(f, v), off = D3.Sub(at, root);
                double line = Line(off.Z);
                if (off.Y <= line) continue;
                // (where the breast itself is at that height: between the nearest of its points over the line and under it, by the same place across)
                double x = at.X, low = double.PositiveInfinity, high = double.PositiveInfinity, xLow = x, xHigh = x;
                foreach (int o in breast)
                {
                    D3 other = D3.Sub(At(f, o), root);
                    double d = 2 * Math.Abs(other.Z - off.Z) + Math.Abs(other.Y - line);
                    if (other.Y <= line && d < low) { low = d; xLow = root.X + other.X; }
                    if (other.Y > line && d < high) { high = d; xHigh = root.X + other.X; }
                }
                x = double.IsInfinity(low) ? xHigh : xLow + (xHigh - xLow) * low / Math.Max(1e-6, low + high);
                to.Add((v, new D3(x, root.Y + line, at.Z)));
            }
            foreach ((int v, D3 at) in to) { f.Positions[v * 3] = (float)at.X; f.Positions[v * 3 + 1] = (float)at.Y; }
        }

        /// <summary>A body with points and triangles added, each point hung as one of the body's.</summary>
        private sealed class Added
        {
            private readonly FitFinal _f;
            private readonly List<float> _positions = new List<float>(), _normals = new List<float>(), _uvs = new List<float>();
            private readonly List<int> _on = new List<int>(), _index = new List<int>();
            private readonly List<string> _roles = new List<string>();

            public Added(FitFinal f) { _f = f; }

            public int Point(D3 at, D3 normal, int on, string role)
            {
                _positions.Add((float)at.X); _positions.Add((float)at.Y); _positions.Add((float)at.Z);
                _normals.Add((float)normal.X); _normals.Add((float)normal.Y); _normals.Add((float)normal.Z);
                _uvs.Add(_f.Uvs[on * 2]); _uvs.Add(_f.Uvs[on * 2 + 1]);
                _on.Add(on);
                _roles.Add(role);
                return _f.Vertices + _on.Count - 1;
            }

            public void Quad(int a, int b, int c, int d, bool turned)
            {
                foreach (int v in turned ? new[] { a, c, b, b, c, d } : new[] { a, b, c, b, d, c }) _index.Add(v);
            }

            public FitFinal Done()
            {
                T[] Joined<T>(T[] own, List<T> more) { var all = new T[own.Length + more.Count]; own.CopyTo(all, 0); more.CopyTo(all, own.Length); return all; }
                T[] Hung<T>(T[] own, int wide)
                {
                    if (own == null) return null;
                    var all = new T[(_f.Vertices + _on.Count) * wide];
                    own.CopyTo(all, 0);
                    for (int k = 0; k < _on.Count; k++) Array.Copy(own, _on[k] * wide, all, (_f.Vertices + k) * wide, wide);
                    return all;
                }
                return new FitFinal
                {
                    Vertices = _f.Vertices + _on.Count, Positions = Joined(_f.Positions, _positions), Normals = Joined(_f.Normals, _normals), Uvs = Joined(_f.Uvs, _uvs), Indices = Joined(_f.Indices, _index),
                    Regions = Joined(_f.Regions, _roles), Rigid = Hung(_f.Rigid, 1), SkinIndex = Hung(_f.SkinIndex, 4), SkinWeight = Hung(_f.SkinWeight, 4), Sway = Hung(_f.Sway, 1), Air = Hung(_f.Air, 1),
                    FallOff = Hung(_f.FallOff, 4), FallWay = Hung(_f.FallWay, 4), Covered = _f.Covered, HiddenTriangles = _f.HiddenTriangles, Skirt = _f.Skirt,
                };
            }
        }

        /// <summary>How much deeper the folds are lit than they are.</summary>
        private const double Lit = 0.8;

        /// <summary>The garments' normals from their triangles again, the points of a seam as one; <paramref name="way"/>: each point's way out, as long as its fold stands there.</summary>
        private static void Light(FitFinal f, LimbCloth cloth, D3[] way)
        {
            var first = new Dictionary<(int, int, int, int), int>();
            var of = new int[f.Vertices];
            var sum = new D3[f.Vertices];
            D3 Deep(int v) => D3.Add(At(f, v), D3.Scale(way[v], Lit));
            for (int v = 0; v < f.Vertices; v++)
            {
                if (cloth.Limb[v] == 0) continue;
                var key = (cloth.Limb[v], (int)Math.Round(f.Positions[v * 3] * 1e4), (int)Math.Round(f.Positions[v * 3 + 1] * 1e4), (int)Math.Round(f.Positions[v * 3 + 2] * 1e4));
                if (!first.TryGetValue(key, out int one)) first[key] = one = v;
                of[v] = one;
            }
            for (int t = 0; t < f.Indices.Length; t += 3)
            {
                int a = f.Indices[t], b = f.Indices[t + 1], c = f.Indices[t + 2];
                if (cloth.Limb[a] == 0 || cloth.Limb[b] == 0 || cloth.Limb[c] == 0) continue;
                D3 at = Deep(a), face = D3.Cross(D3.Sub(Deep(b), at), D3.Sub(Deep(c), at));
                sum[of[a]] = D3.Add(sum[of[a]], face);
                sum[of[b]] = D3.Add(sum[of[b]], face);
                sum[of[c]] = D3.Add(sum[of[c]], face);
            }
            for (int v = 0; v < f.Vertices; v++)
            {
                if (cloth.Limb[v] == 0) continue;
                double long1 = D3.Length(sum[of[v]]);
                if (long1 < 1e-12) continue;
                if (D3.Dot(sum[of[v]], way[v]) < 0) long1 = -long1;
                f.Normals[v * 3] = (float)(sum[of[v]].X / long1); f.Normals[v * 3 + 1] = (float)(sum[of[v]].Y / long1); f.Normals[v * 3 + 2] = (float)(sum[of[v]].Z / long1);
            }
        }
    }
}
