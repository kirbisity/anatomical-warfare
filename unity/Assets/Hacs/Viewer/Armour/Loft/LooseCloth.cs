using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>What the loft noted of a garment's points for its drape: the limb's stretch each lies on (0 none; <see cref="LooseCloth"/>'s, plus one on his right), how far along it and round it.</summary>
    public sealed class LimbCloth
    {
        public byte[] Limb;
        public float[] Along, Round;
        /// <summary>How much light the folds leave each point (1: all): SplitMeshes' uv1.w, for a fold lit from before has no shade of its own.</summary>
        public float[] Shade;
    }

    /// <summary>
    /// The room and the folds of a man's clothes. The loft cuts every sleeve and trouser leg to the limb; here, once a build, each is let out as its people cut it (<c>DRAPES</c> in loftunity.json, worn
    /// by outfit, <c>WEARS</c>). Cloth has no body of its own: it lies on the shoulder, the outside of the arm and the front of the thigh, and what there is too much of it is on the slack side, hangs to
    /// whichever side is down (the shader's, by the limb as it is held) and gathers over the tie, in a few long creases. Nothing is let out farther than the armour, the skirt or the other leg leaves room for. And the wrapped collar of an East Asian coat, a band
    /// round the nape crossing on the breast, the wearer's left over the right. No cloth is simulated, and no bone added. No UnityEngine here.
    /// </summary>
    public static class LooseCloth
    {
        /// <summary>The switch, on; <c>-hacsNoDrapes</c> turns it off.</summary>
        public static bool On = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsNoDrapes") < 0;

        /// <summary>(a timing's switch, <c>-hacsClothFew</c>) A fifth fewer points round a garment and along it: about two thirds of them.</summary>
        private static readonly bool Few = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsClothFew") >= 0;

        /// <summary>So many times the loft's own rings along a garment with folds.</summary>
        public static readonly double Rows = Few ? 1.3 : 1.6;
        /// <summary>And so many points round it.</summary>
        public static readonly int Sides = Few ? 20 : 26;
        /// <summary>(OverSleeve: a coat's or a mail shirt's own sleeve worn over it, whose shoulder is cut as flat, and which is let out no further.)</summary>
        public const int UpperSleeve = 1, ForeSleeve = 3, Thigh = 5, Shin = 7, Skirt = 9, OverSleeve = 11;
        /// <summary>How near (m) cloth may come to what is worn over it, and to the man's own middle between his legs.</summary>
        private const double Clear = 0.004, Middle = 0.003;
        /// <summary>How far (m) out what is worn over the cloth is looked for, and how steeply cloth held in there may stand up beside it.</summary>
        private const double Reach = 0.12, Steep = 0.8;
        /// <summary>How much of the room under a skirt a thigh's cloth takes: the leg moves in there.</summary>
        private const double UnderSkirt = 0.35;
        /// <summary>And a sleeve's under a coat's, a guard's or a shoulder's plate.</summary>
        private const double UnderSleeve = 0.6;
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
        /// One fold: a crease standing <c>Deep</c> (m) over the cloth beside it, from a place along the limb and an angle round it to another (0 its front, positive to his left on the left limb and
        /// the other way on the right), <c>Wide</c> (m) from its crest to its foot, dying out at both ends.
        /// </summary>
        private struct Crease { public double U0, A0, U1, A1, Deep, Wide; }

        /// <summary>
        /// A garment's cut: how far the cloth stands off by the place along the limb on its slack side (<c>slack</c>: the angle of that side, the share of it on the side the cloth lies on), how far it
        /// sags where the limb lies level (<c>hang</c>), and its creases.
        /// </summary>
        private sealed class Cut
        {
            public (double At, double Out)[] Ease, Hang;
            public double Slack, Share;
            public Crease[] Creases;
            /// <summary>A skirt's pleats: so many round it, so deep (m) at its hem.</summary>
            public double Round, Deep;
            /// <summary>How much lighter a crease's crest is than the cloth beside it: more on a dark cloth, whose shaded side has nothing left to lose.</summary>
            public double Crest;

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
                const double degree = Math.PI / 180;
                DressValue creases = drape.Get("creases"), slack = drape.Get("slack"), pleats = drape.Get("pleats");
                var cut = new Cut
                {
                    Ease = Pairs("ease"), Hang = Pairs("hang"), Creases = new Crease[creases.IsArray ? creases.Count : 0], Slack = slack.IsArray ? slack[0].Number * degree : 0, Share = slack.IsArray ? slack[1].Number : 1,
                    Round = pleats.IsArray ? pleats[0].Number : 0, Deep = pleats.IsArray ? pleats[1].Number : 0,
                    Crest = drape.Get("crest").IsNull ? 0.16 : drape.Get("crest").Number,
                };
                for (int k = 0; k < cut.Creases.Length; k++)
                {
                    DressValue c = creases[k];
                    cut.Creases[k] = new Crease { U0 = c[0].Number, A0 = c[1].Number * degree, U1 = c[2].Number, A1 = c[3].Number * degree, Deep = c[4].Number, Wide = c[5].Number };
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

            /// <summary>How far the cloth stands off at an angle (a left limb's): all of it on its slack side, next to none where it lies on the limb.</summary>
            public double Eased(double u, double angle)
            {
                double low = 0.5 + 0.5 * Math.Cos(angle - Slack);
                return At1(Ease, u) * (Share + (1 - Share) * low * low);
            }

            /// <summary>The highest crease at a place (m, less than none beside it), and how far (m) along the limb and round it its crest lies from there where that is within <paramref name="reach"/>.</summary>
            public double Creased(double u, double angle, double metres, double radius, double reach, out double along, out double round, out double shade)
            {
                double most = 0, least = 0, near = reach, dark = 0;
                along = round = 0;
                foreach (Crease c in Creases)
                {
                    double off = Turned(angle - (c.A0 + c.A1) / 2) + (c.A0 + c.A1) / 2;
                    double x0 = c.U0 * metres, y0 = c.A0 * radius, dx = c.U1 * metres - x0, dy = c.A1 * radius - y0, x = u * metres, y = off * radius;
                    double s = Math.Max(0, Math.Min(1, ((x - x0) * dx + (y - y0) * dy) / (dx * dx + dy * dy)));
                    // (a crease bows a little on its way)
                    double bow = 0.12 * Math.Sqrt(dx * dx + dy * dy) * Math.Sin(Math.PI * s) * (c.A1 > c.A0 ? 1 : -1), length = Math.Sqrt(dx * dx + dy * dy);
                    double px = x0 + dx * s - dy / length * bow - x, py = y0 + dy * s + dx / length * bow - y, d = Math.Sqrt(px * px + py * py), h = c.Deep * Math.Pow(Math.Sin(Math.PI * Math.Max(0.02, Math.Min(0.98, s))), 0.6);
                    if (d < near && h > 0.25 * c.Deep) { near = d; along = px; round = py; }
                    double t = d / c.Wide;
                    if (t < 1) most = Math.Max(most, h * Math.Pow(1 - t, 1.4));
                    else if (t < 2.2) least = Math.Min(least, -0.22 * h * Math.Sin(Math.PI * (t - 1) / 1.2));
                    // (dark along its foot, on the side it falls over more than on the other: cloth lying over cloth)
                    double falls = (x - x0) * dy - (y - y0) * dx > 0 ? 1 : 0.35;
                    if (t > 0.25 && t < 1.7) dark = Math.Max(dark, falls * Math.Min(1, h / 0.011) * Math.Pow(Math.Sin(Math.PI * Math.Pow((t - 0.25) / 1.45, 0.75)), 1.3));
                }
                shade = (1 - Darkest * dark) * (1 + Crest * Math.Min(1, most / 0.012));
                return most > 0 ? most : least;
            }

            private static double Turned(double a) => a - 2 * Math.PI * Math.Round(a / (2 * Math.PI));
        }

        /// <summary>The build's garments let out, in place. <paramref name="coarse"/>: at the crowd's level, whose few rings carry no folds.</summary>
        public static void Drape(FitFinal f, BoneFrame[] frames, DressValue look, LimbCloth cloth, bool coarse)
        {
            if (!On || cloth == null) return;
            DressValue top = Of(look.Get("top"));
            Cut sleeves = Cut.Of(top), legs = Cut.Of(Of(look.Get("bottom"))), skirt = Cut.Of(top.Get("skirt"));
            int n = f.Vertices;
            cloth.Shade = new float[n];
            for (int v = 0; v < n; v++) cloth.Shade[v] = 1;
            var way = new D3[n];
            var into = new double[n];
            var folded = new double[n];
            var limit = new double[n];
            for (int v = 0; v < n; v++) limit[v] = double.PositiveInfinity;
            Yoke(f, frames, cloth);
            if (legs != null && !coarse) Seat(f, frames, cloth);
            Overlap[] joints = null;
            for (int stretch = UpperSleeve; stretch <= Shin; stretch += 2)
                for (int side = 0; side < 2; side++)
                {
                    int limb = stretch + side;
                    Cut cut = stretch < Thigh ? sleeves : legs;
                    int bone = stretch == UpperSleeve ? side == 0 ? Rig.LUpperArm : Rig.RUpperArm : stretch == ForeSleeve ? side == 0 ? Rig.LForearm : Rig.RForearm : stretch == Thigh ? side == 0 ? Rig.LThigh : Rig.RThigh : side == 0 ? Rig.LShin : Rig.RShin;
                    D3 origin = frames[bone].Origin, line = D3.Sub(frames[bone].End, origin);
                    double length = D3.Length(line), hand = side == 0 ? 1 : -1;
                    line = D3.Scale(line, 1 / length);
                    if (stretch == UpperSleeve) { Shoulder(f, cloth, limb, origin, line, length, hand); Shoulder(f, cloth, OverSleeve + side, origin, line, length, hand); }
                    if (cut == null || cut.Ease.Length == 0) continue;
                    joints ??= new[] { new Overlap(f, cloth, frames, UpperSleeve, Rig.LUpperArm, Rig.LForearm), new Overlap(f, cloth, frames, UpperSleeve + 1, Rig.RUpperArm, Rig.RForearm),
                        new Overlap(f, cloth, frames, Thigh, Rig.LThigh, Rig.LShin), new Overlap(f, cloth, frames, Thigh + 1, Rig.RThigh, Rig.RShin) };
                    List<int> over = null;
                    for (int v = 0; v < n; v++)
                    {
                        if (cloth.Limb[v] != limb) continue;
                        double u = cloth.Along[v] + (stretch == ForeSleeve || stretch == Shin ? 1 : 0), angle = hand * cloth.Round[v];
                        D3 at = At(f, v), off = D3.Sub(at, origin), middle = D3.Add(origin, D3.Scale(line, D3.Dot(off, line))), r = D3.Sub(at, middle);
                        double radius = D3.Length(r);
                        if (radius < 1e-4) continue;
                        way[v] = D3.Scale(r, 1 / radius);
                        double fold = 0;
                        if (!coarse)
                        {
                            fold = cut.Creased(u, angle, length, radius, 0.5 * 2 * Math.PI * radius / Sides, out double along, out double round, out double shade);
                            cloth.Shade[v] = (float)shade;
                            // (a point by a crest is set on it: a sharp line on few points)
                            if (along != 0 || round != 0)
                            {
                                D3 about = D3.Cross(line, way[v]);
                                // (round it by the loft's angle: from the front to his left)
                                double turn = hand * round / radius;
                                way[v] = D3.Normalize(D3.Add(D3.Scale(way[v], Math.Cos(turn)), D3.Scale(about, Math.Sin(turn))));
                                middle = D3.Add(middle, D3.Scale(line, along));
                                at = D3.Add(middle, D3.Scale(way[v], radius));
                                f.Positions[v * 3] = (float)at.X; f.Positions[v * 3 + 1] = (float)at.Y; f.Positions[v * 3 + 2] = (float)at.Z;
                            }
                        }
                        into[v] = (coarse && stretch >= Thigh ? 0.4 : 1) * cut.Eased(u, angle) + Math.Max(fold, -0.8 * Math.Max(0, cut.Eased(u, angle)) - 0.0015);
                        if (!coarse) into[v] += Joint(joints[stretch < Thigh ? side : 2 + side], stretch == UpperSleeve || stretch == Thigh, cloth.Along[v], u);
                        folded[v] = fold;
                        over ??= Over(f, cloth, origin, line, length, stretch >= Thigh);
                        double room = Room(f, over, at, way[v]);
                        // (cloth that as fitted stands out through what is worn over it goes back in under it)
                        double through = double.IsInfinity(room) ? Sunk(f, over, at, way[v]) : 0;
                        limit[v] = through > 0 ? -through - Clear : Math.Max(0, room * (stretch < Thigh ? UnderSleeve : UnderSkirt) - Clear);
                        // (a leg's inner side keeps to its own half)
                        if (stretch >= Thigh && way[v].Z * (at.Z >= 0 ? 1 : -1) < -0.05) limit[v] = Math.Min(limit[v], Math.Max(0, (Math.Abs(at.Z) - Middle) / Math.Abs(way[v].Z)));
                        double hang = coarse ? 0 : Cut.At1(cut.Hang, u);
                        if (hang > 0) Hang(f, v, middle, line, hang, bone);
                    }
                }
            if (skirt != null) Skirts(f, frames, cloth, skirt, coarse, way, into, folded, limit);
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

        /// <summary>The stretch over a joint where a garment's two tubes run over each other: each ring's girth in it, and where it begins and ends (the joint: 1).</summary>
        private sealed class Overlap
        {
            public readonly double From = double.PositiveInfinity, To = double.NegativeInfinity;
            public readonly Dictionary<float, (double Sum, int Count)> Upper = new Dictionary<float, (double, int)>(), Lower = new Dictionary<float, (double, int)>();

            public Overlap(FitFinal f, LimbCloth cloth, BoneFrame[] frames, int upper, int above, int below)
            {
                for (int v = 0; v < f.Vertices; v++)
                {
                    bool first = cloth.Limb[v] == upper;
                    if (!first && cloth.Limb[v] != upper + 2) continue;
                    BoneFrame bone = frames[first ? above : below];
                    D3 off = D3.Sub(At(f, v), bone.Origin), line = D3.Normalize(D3.Sub(bone.End, bone.Origin));
                    double radius = D3.Length(D3.Sub(off, D3.Scale(line, D3.Dot(off, line))));
                    Dictionary<float, (double Sum, int Count)> rings = first ? Upper : Lower;
                    rings.TryGetValue(cloth.Along[v], out (double Sum, int Count) was);
                    rings[cloth.Along[v]] = (was.Sum + radius, was.Count + 1);
                    if (first) To = Math.Max(To, cloth.Along[v]); else From = Math.Min(From, cloth.Along[v] + 1);
                }
            }

            public static double Girth(Dictionary<float, (double Sum, int Count)> rings, double along)
            {
                double near = double.PositiveInfinity, girth = 0;
                foreach (KeyValuePair<float, (double Sum, int Count)> ring in rings)
                    if (Math.Abs(ring.Key - along) < near) { near = Math.Abs(ring.Key - along); girth = ring.Value.Sum / ring.Value.Count; }
                return girth;
            }
        }

        /// <summary>How far a ring in the overlap moves so that both tubes are one there, going from the upper's girth to the lower's, each one's own end a hair in under the other.</summary>
        private static double Joint(Overlap joint, bool upper, double along, double u)
        {
            if (joint.To <= joint.From || u < joint.From - 1e-6 || u > joint.To + 1e-6) return 0;
            double share = (u - joint.From) / (joint.To - joint.From);
            // (from the one's own girth to the other's as they go: drawn in at the knee as both are, and no ring standing round it)
            double girth = Overlap.Girth(joint.Upper, u), goal = girth + (Overlap.Girth(joint.Lower, u - 1) - girth) * share;
            double under = 0.0035 * Math.Pow(upper ? share : 1 - share, 3);
            return goal - Overlap.Girth(upper ? joint.Upper : joint.Lower, along) - under;
        }

        /// <summary>
        /// The line of a sleeve from his neck over the shoulder and down: cut flat, it lies along the outside of the arm as straight as a board, where the loft followed the muscle round and stood the
        /// sleeve's head over the shoulder's own line.
        /// </summary>
        private static void Shoulder(FitFinal f, LimbCloth cloth, int limb, D3 origin, D3 line, double length, double hand)
        {
            const double to = 0.62;
            D3 outer = D3.Normalize(D3.Sub(new D3(0, 0, hand), D3.Scale(line, hand * line.Z))), fore = D3.Cross(outer, line);
            // each ring's own reach outward, forward and back, as lofted, and that of the ring where the line comes down on the arm
            var reach = new Dictionary<float, double[]>();
            float at = float.NaN;
            for (int v = 0; v < f.Vertices; v++)
            {
                if (cloth.Limb[v] != limb) continue;
                float along = cloth.Along[v];
                if (!reach.TryGetValue(along, out double[] most)) reach[along] = most = new double[3];
                D3 off = D3.Sub(At(f, v), origin);
                double x = D3.Dot(off, fore);
                most[0] = Math.Max(most[0], D3.Dot(off, outer));
                most[1] = Math.Max(most[1], x);
                most[2] = Math.Max(most[2], -x);
                if (float.IsNaN(at) || Math.Abs(along - to) < Math.Abs(at - to)) at = along;
            }
            if (float.IsNaN(at)) return;
            double[] low = reach[at];
            for (int v = 0; v < f.Vertices; v++)
            {
                if (cloth.Limb[v] != limb || cloth.Along[v] >= at) continue;
                D3 p = At(f, v), off = D3.Sub(p, origin);
                double share = (to - cloth.Along[v]) / to, x = D3.Dot(off, fore), z = D3.Dot(off, outer);
                double[] own = reach[cloth.Along[v]];
                // (straight up from there, and in to the shoulder's own point over the last of it)
                double head = Math.Pow(Math.Max(0, share - 0.55) / 0.65, 1.3);
                if (z > 0 && own[0] > 0) p = D3.Add(p, D3.Scale(outer, z * (Math.Min(1, low[0] * (1.02 - 0.42 * head) / own[0]) - 1)));
                int way = x > 0 ? 1 : 2;
                if (own[way] > 0) p = D3.Add(p, D3.Scale(fore, x * (Math.Min(1, low[way] * (1.08 + 0.24 * share) / own[way]) - 1)));
                // (and its head set lower on the arm: it stood up out of the shoulder's line when the arm hung)
                if (cloth.Along[v] < 0.12) p = D3.Add(p, D3.Scale(line, (0.12 - cloth.Along[v]) * 0.35 * length));
                f.Positions[v * 3] = (float)p.X; f.Positions[v * 3 + 1] = (float)p.Y; f.Positions[v * 3 + 2] = (float)p.Z;
            }
        }

        private static readonly string[] Soft = { "top", "trim", "cloth", "cloth2", "leather", "lining", "shirt", "fur" };

        /// <summary>
        /// What is worn on the trunk brought in to the sleeves' line at the shoulders: cut to the width of the muscle that stood there, a vest's or a coat's corners stuck out over the arms.
        /// </summary>
        private static void Yoke(FitFinal f, BoneFrame[] frames, LimbCloth cloth)
        {
            if (Array.IndexOf(cloth.Limb, (byte)UpperSleeve) < 0) return;
            const double past = -0.012, from = -0.14, full = -0.03;
            for (int v = 0; v < f.Vertices; v++)
            {
                if (cloth.Limb[v] != 0 || f.Regions[v] == "skin") continue;
                D3 at = At(f, v), joint = frames[at.Z >= 0 ? Rig.LUpperArm : Rig.RUpperArm].Origin;
                double over = Math.Abs(at.Z) - Math.Abs(joint.Z) - past, up = Math.Max(0, Math.Min(1, (at.Y - joint.Y - from) / (full - from)));
                if (over <= 0 || up <= 0 || over > 0.2) continue;
                // (a shoulder's plate or board stands over the arm as it was made)
                if (Array.IndexOf(Soft, f.Regions[v]) < 0) continue;
                f.Positions[v * 3 + 2] -= (float)(Math.Sign(at.Z) * over * up * up * (3 - 2 * up));
            }
        }

        /// <summary>The seat of his breeches drawn in where a coat's or a jack's skirt hangs over it: a thigh thrown back pushed it out through the skirt at the hip.</summary>
        private static void Seat(FitFinal f, BoneFrame[] frames, LimbCloth cloth)
        {
            D3 hips = D3.Scale(D3.Add(frames[Rig.LThigh].Origin, frames[Rig.RThigh].Origin), 0.5);
            var skirts = new List<int>();
            for (int t = 0; t < f.Indices.Length; t += 3)
            {
                int a = f.Indices[t];
                if (cloth.Limb[a] != 0 && cloth.Limb[a] != Skirt || f.Regions[a] == "kit" || f.Regions[a] == "skin" || f.Regions[a] == "boot" || Math.Abs(f.Positions[a * 3 + 1] - hips.Y) > 0.35) continue;
                skirts.Add(t);
            }
            var sunk = new List<(int V, D3 In)>();
            for (int v = 0; v < f.Vertices; v++)
            {
                if (cloth.Limb[v] != 0 || f.Regions[v] != "kit" || f.Positions[v * 3 + 1] > hips.Y + 0.08) continue;
                D3 at = At(f, v);
                var aside = new D3(at.X - hips.X, 0, at.Z - hips.Z);
                double far = D3.Length(aside);
                if (far < 0.03) continue;
                aside = D3.Scale(aside, 1 / far);
                // (its lower edge, which the thighs carry the most, the farthest in)
                double low = Math.Max(0, Math.Min(1, (hips.Y + 0.08 - at.Y) / 0.14));
                if (Room(f, skirts, at, aside) < Reach) sunk.Add((v, D3.Scale(aside, Math.Min(0.6 * far, 0.008 + 0.065 * low))));
            }
            foreach ((int v, D3 back) in sunk) { f.Positions[v * 3] -= (float)back.X; f.Positions[v * 3 + 2] -= (float)back.Z; }
        }

        /// <summary>A robe's skirt pleated from his hips to its hem, its pleats standing out from its own line and never in on his legs.</summary>
        private static void Skirts(FitFinal f, BoneFrame[] frames, LimbCloth cloth, Cut cut, bool coarse, D3[] way, double[] into, double[] folded, double[] limit)
        {
            D3 hips = D3.Scale(D3.Add(frames[Rig.LThigh].Origin, frames[Rig.RThigh].Origin), 0.5);
            double low = double.PositiveInfinity;
            for (int v = 0; v < f.Vertices; v++) if (cloth.Limb[v] == Skirt) low = Math.Min(low, f.Positions[v * 3 + 1]);
            double length = hips.Y - low;
            if (length < 0.05) return;
            List<int> over = null;
            // his legs in their trousers and boots, which the skirt was cut across: it goes round them
            var legs = new List<int>();
            for (int t = 0; t < f.Indices.Length; t += 3)
            {
                int a = f.Indices[t];
                if ((cloth.Limb[a] >= Thigh && cloth.Limb[a] < Skirt || cloth.Limb[a] == 0 && f.Regions[a] == "boot") && f.Positions[a * 3 + 1] < hips.Y - 0.25 * length && f.Positions[a * 3 + 1] > low - 0.06) legs.Add(t);
            }
            for (int v = 0; v < f.Vertices; v++)
            {
                if (cloth.Limb[v] != Skirt) continue;
                D3 at = At(f, v);
                double u = Math.Min(1, (hips.Y - at.Y) / length);
                var aside = new D3(at.X - hips.X, 0, at.Z - hips.Z);
                if (D3.Length(aside) < 1e-4) continue;
                way[v] = D3.Normalize(aside);
                if (u <= 0) continue;
                double angle = Math.Atan2(aside.Z, aside.X), fold = coarse ? 0 : cut.Deep * Math.Pow(u, 1.3) * Math.Pow(Math.Abs(Math.Cos(cut.Round * angle / 2 + 0.7 * Math.Sin(2 * angle) + 0.4 * u)), 2.2);
                double round = 0, own = D3.Length(aside);
                var from = new D3(hips.X, at.Y, hips.Z);
                foreach (int t in legs)
                    foreach (double lift in new[] { -0.012, 0.012 })
                        round = Math.Max(round, Hit(D3.Add(from, new D3(0, lift, 0)), way[v], At(f, f.Indices[t]), At(f, f.Indices[t + 1]), At(f, f.Indices[t + 2])));
                if (!coarse) cloth.Shade[v] = (float)(1 - 0.34 * Math.Min(1, u * 1.2) * (1 - fold / Math.Max(1e-6, cut.Deep * Math.Pow(u, 1.3))));
                into[v] = Math.Max(fold, round > 0 ? Math.Min(0.06, round + 0.009 - own) : 0);
                folded[v] = fold;
                if (over == null)
                {
                    over = Over(f, cloth, hips, new D3(0, -1, 0), length, false);
                    over.RemoveAll(t => f.Regions[f.Indices[t]] == "boot");
                }
                limit[v] = Math.Max(0, Room(f, over, at, way[v]) - Clear);
            }
        }

        private static D3 At(FitFinal f, int v) => new D3(f.Positions[v * 3], f.Positions[v * 3 + 1], f.Positions[v * 3 + 2]);

        /// <summary>The triangles by a limb that are no garment's own and no skin: what is worn over it.</summary>
        private static List<int> Over(FitFinal f, LimbCloth cloth, D3 origin, D3 line, double length, bool under)
        {
            var over = new List<int>();
            for (int t = 0; t < f.Indices.Length; t += 3)
            {
                int a = f.Indices[t];
                if (cloth.Limb[a] != 0 && cloth.Limb[a] < OverSleeve && (cloth.Limb[a] != Skirt || !under) || f.Regions[a] == "skin") continue;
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

        /// <summary>How far (m) under a point of cloth lies what should be over it; 0 for nothing there. (A boot is worn either way.)</summary>
        private static double Sunk(FitFinal f, List<int> over, D3 at, D3 way)
        {
            const double most = 0.022;
            double deepest = 0;
            D3 back = D3.Scale(way, -1);
            foreach (int t in over)
            {
                if (f.Regions[f.Indices[t]] == "boot") continue;
                D3 a = At(f, f.Indices[t]), off = D3.Sub(a, at);
                if (D3.Dot(off, off) > 0.03) continue;
                double hit = Hit(at, back, a, At(f, f.Indices[t + 1]), At(f, f.Indices[t + 2]));
                if (hit > 0 && hit < most) deepest = Math.Max(deepest, hit);
            }
            return deepest;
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
        private static void Hang(FitFinal f, int v, D3 middle, D3 line, double hang, int bone)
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
            var strip = new List<(D3 At, D3 Way)>();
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
                    double breadth = front ? width : width * (0.75 + 0.25 * Math.Max(0, Math.Min(1, (2.2 - angle) / (2.2 - turn)))), drop = breadth;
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
                // (a stiff band, folded and sewn: it runs smooth over what is uneven under it, and what stands through it is laid under it, below)
                for (int c = 0; c < section.Length; c++)
                {
                    var smooth = new D3[back + fore + 1];
                    for (int k = 0; k < smooth.Length; k++) smooth[k] = laid[k, c].At;
                    for (int pass = 0; pass < (coarse ? 1 : 14); pass++)
                    {
                        var was = (D3[])smooth.Clone();
                        for (int k = 1; k < smooth.Length - 1; k++) smooth[k] = D3.Add(D3.Scale(was[k], 0.5), D3.Scale(D3.Add(was[k - 1], was[k + 1]), 0.25));
                    }
                    for (int k = 0; k < smooth.Length; k++) laid[k, c].At = smooth[k];
                }
                for (int k = 0; k <= back + fore; k++) for (int c = 0; c < section.Length; c++) strip.Add((laid[k, c].At, laid[k, c].Way));
                int[] last = null;
                for (int k = 0; k <= back + fore; k++)
                {
                    var row = new int[section.Length];
                    for (int c = 0; c < section.Length; c++)
                    {
                        (D3 at, D3 way, int on) = laid[k, c];
                        D3 normal = on < 0 ? way : D3.Normalize(D3.Add(way, new D3(f.Normals[on * 3], f.Normals[on * 3 + 1], f.Normals[on * 3 + 2])));
                        row[c] = grown.Point(D3.Add(at, D3.Scale(normal, lift * section[c].Lift + 0.0005)), normal, on < 0 ? f.Indices[near[0]] : on, role);
                    }
                    for (int c = 0; last != null && c < section.Length - 1; c++) grown.Quad(last[c], last[c + 1], row[c], row[c + 1], side > 0);
                    last = row;
                }
            }
            if (under > 0) { Band(-1, 0.02, under, 0.0055, "shirt"); Band(1, 0.02, under, 0.0065, "shirt"); }
            Band(-1, wide, 0, 0.0085, "trim");
            Band(1, wide, 0, 0.011, "trim");
            // the coat's trunk in the opening is his skin
            double Mouth(double angle, int side)
            {
                D3 edge = D3.Sub(Neck(angle, Inner(angle), side == 0 ? 1 : side).At, root);
                return Math.Sqrt(edge.X * edge.X + edge.Z * edge.Z);
            }
            string[] regions = (string[])f.Regions.Clone();
            var bared = new HashSet<int>();
            var scraps = new HashSet<int>();
            foreach (int t in near)
                for (int e = 0; e < 3; e++)
                {
                    int v = f.Indices[t + e];
                    D3 off = D3.Sub(At(f, v), root);
                    double angle = Math.Abs(Math.Atan2(off.Z, off.X)), aside = Math.Abs(off.Z);
                    if (!coarse && regions[v] == "skin" && !bared.Contains(v))
                    {
                        // (and outside the band none of him is bare: scraps of his shoulders' skin, left where a coat worn over it opens)
                        bool beside = angle < turn && aside < startZ ? off.Y < startY - slope * (startZ - aside) - wide * 1.2
                            : off.Y < 0.05 && Math.Sqrt(off.X * off.X + off.Z * off.Z) > Mouth(Math.Max(turn, angle), Math.Sign(off.Z)) + wide * 0.3;
                        if (beside) { regions[v] = "top"; scraps.Add(v); }
                        continue;
                    }
                    if (regions[v] != "top") continue;
                    if (angle > Math.PI * 0.6) continue;
                    if (angle < turn && aside < startZ ? off.Y > startY - slope * (startZ - aside) - wide * 0.1 : off.Y > -0.03 && Math.Sqrt(off.X * off.X + off.Z * off.Z) < Mouth(Math.Max(turn, angle), Math.Sign(off.Z)) + wide * 0.05) { regions[v] = "skin"; bared.Add(v); }
                }
            f.Regions = regions;
            if (scraps.Count > 0)
            {
                // (a scrap's last triangles, from the coat's colour to the skin's, are drawn shut on the skin's side: the coat's own trunk is under them, and no edge is opened)
                var shut = new Dictionary<int, int>();
                for (int t = 0; t < f.Indices.Length; t += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = f.Indices[t + e];
                        if (!scraps.Contains(a)) continue;
                        for (int k = 1; k < 3; k++)
                        {
                            int b = f.Indices[t + (e + k) % 3];
                            if (regions[b] == "skin" && (!shut.TryGetValue(a, out int was) || D3.Length(D3.Sub(At(f, a), At(f, b))) < D3.Length(D3.Sub(At(f, a), At(f, was))))) shut[a] = b;
                        }
                    }
                var to = new List<(int A, D3 At)>();
                foreach (KeyValuePair<int, int> one in shut) to.Add((one.Key, At(f, one.Value)));
                foreach ((int a, D3 at) in to) { f.Positions[a * 3] = (float)at.X; f.Positions[a * 3 + 1] = (float)at.Y; f.Positions[a * 3 + 2] = (float)at.Z; }
            }
            // (and lies as deep as his skin, the coat's cut edge under his neck's)
            foreach (int v in bared) for (int k = 0; k < 3; k++) f.Positions[v * 3 + k] -= 0.006f * f.Normals[v * 3 + k];
            // under the band and beside it nothing stands as high as it: its edge is its own, straight, and not where it meets what is under it
            var done = new HashSet<int>();
            foreach (int t in near)
                for (int e = 0; e < 3; e++)
                {
                    int v = f.Indices[t + e];
                    if (!done.Add(v)) continue;
                    D3 at = At(f, v);
                    double least = 0.05;
                    D3 from = default, way = default;
                    foreach ((D3 p, D3 w) in strip)
                    {
                        D3 off = D3.Sub(at, p);
                        double aside = D3.Length(D3.Sub(off, D3.Scale(w, D3.Dot(off, w))));
                        if (aside < least && Math.Abs(D3.Dot(off, w)) < 0.03) { least = aside; from = p; way = w; }
                    }
                    if (least >= 0.05) continue;
                    double over = D3.Dot(D3.Sub(at, from), way) + 0.003 - 0.12 * Math.Max(0, least - 0.02);
                    if (over <= 0) continue;
                    over = Math.Min(0.018, over);
                    f.Positions[v * 3] -= (float)(way.X * over); f.Positions[v * 3 + 1] -= (float)(way.Y * over); f.Positions[v * 3 + 2] -= (float)(way.Z * over);
                }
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
        private const double Lit = 1.6;
        /// <summary>How dark (of the colour as it is seen) the foot of a deep crease is.</summary>
        private const double Darkest = 0.62;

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
