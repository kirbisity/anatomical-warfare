using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>A skirt split into two leg panels (loftbody.js legSplit :2378): the loft's sides round, the splits' edge (rad from the front and the back), the splits cut out.</summary>
    internal sealed class LegSplit
    {
        public int Sides;
        public double Edge;
        public HolesFunc Holes;
        /// <summary>(slits only) the gaps' centres round the piece (rad) and the t below which they are open.</summary>
        public double[] Centres;
        public double From;
    }

    /// <summary>
    /// The lofted armour's build (src/loftbody.js), this file: a coat of plates and what is laid on it (slice G4-W1e): the splits of a skirt,
    /// a brigandine's rivet heads (studsOn :2202), its apron's binding (apronOn :2339), its front opening's (placketOn :2357), the leg panels'
    /// make (legSplit :2378, legPanelsOn :2390), steel bands across a skirt (bandsOn :2427).
    /// </summary>
    internal static partial class ArmourLoft
    {
        /// <summary>inLamellaGap (:1576): whether an angle round a piece (0 at the front) falls in one of its splits (`gaps`: centres, `gapWidth` the half width, rad).</summary>
        internal static bool InLamellaGap(DressValue paint, double angle)
        {
            DressValue width = paint.Get("gapWidth");
            double half = width.IsNull ? 0 : width.Number;
            DressValue gaps = paint.Get("gaps");
            if (gaps.IsNull) return false;
            for (int i = 0; i < gaps.Count; i++)
            {
                double centre = gaps[i].Number;
                if (Math.Abs(PageMath.Atan2(PageMath.Sin(angle - centre), PageMath.Cos(angle - centre))) < half) return true;
            }
            return false;
        }

        /// <summary>apronEdge (:1566): whether a place on a piece (t, the angle round it) is on the binding round an apron panel ([from, to, half width]).</summary>
        internal static bool ApronEdge(DressValue apron, double t, double angle)
        {
            double from = apron[0].Number, to = apron[1].Number, half = apron[2].Number;
            if (PageMath.Cos(angle) <= 0) return false;
            double across = Math.Abs(PageMath.Sin(angle));
            bool inside = t > from && t < to && across < half;
            return inside && (across > half * 0.72 || t < from + 0.07 || t > to - 0.07);
        }

        /// <summary>fromSplit (:2365): the angle from a place round a piece to the nearer of the leg panels' splits, before and behind.</summary>
        internal static double FromSplit(double angle) =>
            Math.Min(Math.Abs(PageMath.Atan2(PageMath.Sin(angle), PageMath.Cos(angle))), Math.Abs(PageMath.Atan2(PageMath.Sin(angle - Math.PI), PageMath.Cos(angle - Math.PI))));

        /// <summary>cutEdge (:2368): where a loft of `sides` round cut within `half` of 0 (asked at each quad's middle) ends.</summary>
        internal static double CutEdge(int sides, double half)
        {
            double step = (Math.PI * 2) / sides;
            return Math.Max(0, Math.Floor(half / step - 0.5) + 1) * step;
        }

        /// <summary>legSplit (:2378): the skirt's sides round (LOFT.legs.fine as many), its splits' edge, its holes (the splits cut out below `from`).</summary>
        internal static LegSplit LegSplitOf(DressValue paint, int sides)
        {
            DressValue legs = paint.Get("legs");
            double split = legs.Get("split").Number, from = legs.Get("from").Number;
            int fine = (int)(sides * L("legs.fine"));
            return new LegSplit { Sides = fine, Edge = CutEdge(fine, split), Holes = (t, angle) => t < from && FromSplit(angle) < split };
        }

        /// <summary>
        /// legPanelsOn (:2390): the splits' edges bound in the coat's binding, and the front panel hanging over the split before to the hem, a
        /// finer loft over the same rings standing a little out (weighted whole as its middle), bound down both its edges and across its top.
        /// `uv` (where given) its tile at an inflation. Gives the front panel's edge (rad) and how far out it stands.
        /// </summary>
        internal static void LegPanelsOn(ArmourMesh mesh, ArmourRings rings, double inflate, DressValue paint, BonesFunc bones, int sides, LegSplit split, PaintFunc color,
            Func<double, UvMaker> uv, out double edgeOut, out double standOut)
        {
            DressValue legs = paint.Get("legs");
            double wide = L("legs.wide");
            string role = EdgeOrBase(paint);
            double outward = inflate + L("studs.lift") * 0.6;
            void Strip(double from, double to, double a, double b, double lift, bool whole = false)
            {
                for (double place = from; place < to - 1e-6; place = Math.Min(to, Math.Floor(place) + 1))
                {
                    double next = Math.Min(to, Math.Floor(place) + 1);
                    int first = mesh.Count;
                    AddPatch(mesh, rings, new[] { new[] { place, a, lift }, new[] { place, b, lift }, new[] { next, b, lift }, new[] { next, a, lift } }, role, bones);
                    if (!whole) continue;
                    double[] ats = { place, place, next, next };
                    for (int corner = 0; corner < 4; corner++)
                    {
                        D3 p = OnRing(RingAt(rings, ats[corner]), 0, 1);
                        int at = (first + corner) * 3;
                        mesh.WeightPositions[at] = p.X;
                        mesh.WeightPositions[at + 1] = p.Y;
                        mesh.WeightPositions[at + 2] = p.Z;
                    }
                }
            }
            double opens = PlaceAt(rings, legs.Get("from").Number);
            foreach (double centre in new[] { 0, Math.PI })
            {
                Strip(0, opens, centre + split.Edge, centre + split.Edge + wide, outward);
                Strip(0, opens, centre - split.Edge - wide, centre - split.Edge, outward);
            }
            DressValue front = legs.Get("front");
            double top = front[0].Number, half = front[1].Number;
            int finer = (int)(sides * L("legs.finer"));
            double edge = CutEdge(finer, half);
            double stand = inflate + L("legs.stand");
            Loft(mesh, rings, finer, paint: color, inflate: stand, capStart: false, capEnd: false, bones: bones,
                holes: (t, angle) => t > top || Math.Abs(PageMath.Atan2(PageMath.Sin(angle), PageMath.Cos(angle))) >= half, weighAt: 0, uv: uv?.Invoke(stand));
            double lift = stand + L("studs.lift") * 0.6;
            double high = PlaceAt(rings, top);
            Strip(0, high, edge - wide, edge, lift, true);
            Strip(0, high, -edge, -edge + wide, lift, true);
            Strip(Math.Max(0, high - L("legs.deep")), high, -edge, edge, lift, true);
            edgeOut = edge;
            standOut = stand;
        }

        /// <summary>
        /// (Unity) A coat's skirt cut right through at its `gaps` into long panels (`paint.slits`: [from t, half width rad]): the Ming split
        /// tassets, not a skirt. Twice the loft's sides round so a slit is a clean cut; below `from` each gap is open, so what is under it (the robe)
        /// shows, and each panel (a hung body of its own, tablePiece's `hung`) swings with its nearer thigh and parts from the next as he steps.
        /// </summary>
        internal static LegSplit SlitsOf(DressValue paint, int sides)
        {
            DressValue slits = paint.Get("slits"), gaps = paint.Get("gaps");
            double from = slits[0].Number, half = slits[1].Number;
            int fine = sides * 2;
            var centres = new double[gaps.Count];
            for (int i = 0; i < centres.Length; i++) centres[i] = gaps[i].Number;
            return new LegSplit { Sides = fine, Edge = CutEdge(fine, half), Holes = (t, angle) => t < from && NearestGap(centres, angle) < half, Centres = centres, From = from };
        }

        /// <summary>The angle from a place round a piece to the nearest of `centres` (rad).</summary>
        private static double NearestGap(double[] centres, double angle)
        {
            double nearest = Math.PI;
            for (int i = 0; i < centres.Length; i++)
                nearest = Math.Min(nearest, Math.Abs(PageMath.Atan2(PageMath.Sin(angle - centres[i]), PageMath.Cos(angle - centres[i]))));
            return nearest;
        }

        /// <summary>
        /// (Unity) The slit panels' binding (<see cref="SlitsOf"/>): a strip of the coat's edge colour down both sides of every slit, from the hem to
        /// where it opens, and one round each panel's hem; faces of their own, each on its panel's body (so it swings with it).
        /// </summary>
        internal static void SlitEdgesOn(ArmourMesh mesh, ArmourRings rings, double inflate, DressValue paint, BonesFunc bones, LegSplit slit)
        {
            double wide = L("legs.wide"), lift = inflate + L("studs.lift") * 0.6;
            string role = EdgeOrBase(paint);
            double opens = PlaceAt(rings, slit.From);
            void Strip(double from, double to, double a, double b)
            {
                for (double place = from; place < to - 1e-6; place = Math.Min(to, Math.Floor(place) + 1))
                {
                    double next = Math.Min(to, Math.Floor(place) + 1);
                    AddPatch(mesh, rings, new[] { new[] { place, a, lift }, new[] { place, b, lift }, new[] { next, b, lift }, new[] { next, a, lift } }, role, bones);
                }
            }
            foreach (double centre in slit.Centres)
            {
                // (a hair outside the cut, so each strip lies on the panel beside it: BodyAt reads the angle)
                Strip(0, opens, centre + slit.Edge + 1e-4, centre + slit.Edge + wide);
                Strip(0, opens, centre - slit.Edge - wide, centre - slit.Edge - 1e-4);
            }
            // (the hem: one patch a side of the fine loft, those of the panels only)
            const double hemDeep = 0.22;
            for (int step = 0; step < slit.Sides; step++)
            {
                double a = (step / (double)slit.Sides) * Math.PI * 2, b = ((step + 1) / (double)slit.Sides) * Math.PI * 2;
                if (NearestGap(slit.Centres, (a + b) / 2) < slit.Edge) continue;
                AddPatch(mesh, rings, new[] { new[] { 0, a + 1e-4, lift }, new[] { 0, b - 1e-4, lift }, new[] { hemDeep, b - 1e-4, lift }, new[] { hemDeep, a + 1e-4, lift } }, role, bones);
            }
        }

        /// <summary>
        /// (Unity) The points of a loft from <paramref name="from"/> on, those below <paramref name="lowest"/> (a ring's t), weighed at that height at
        /// their own angle: their skin weights are the ones the cloth has there, so a long robe hangs from the hips rather than riding the thighs to its hem.
        /// </summary>
        internal static void WeighNoLower(ArmourMesh mesh, ArmourRings rings, int from, double lowest)
        {
            ArmourRing at = RingAt(rings, PlaceAt(rings, lowest));
            for (int vertex = from; vertex < mesh.Count; vertex++)
            {
                if (!mesh.RingT.TryGetValue(vertex, out double t) || t >= lowest) continue;
                D3 p = OnRing(at, mesh.RingA[vertex], 1);
                mesh.WeightPositions[vertex * 3] = p.X;
                mesh.WeightPositions[vertex * 3 + 1] = p.Y;
                mesh.WeightPositions[vertex * 3 + 2] = p.Z;
            }
        }

        /// <summary>`paint.edge ?? paint.base`.</summary>
        private static string EdgeOrBase(DressValue paint) => !paint.Get("edge").IsNull ? paint.Get("edge").Text : paint.Get("base").AsString();

        /// <summary>
        /// apronOn (:2339): a coat's apron panel over its skirt (`paint.apron`: from, to along the piece, its half width round as the sine of the
        /// angle): its binding laid round its four sides, strips of faces of their own. (Math.asin of a table's constant: .NET's asin gives V8's
        /// bits for the apron's 0.42, checked in the census's slice; no asin of a computed value is taken.)
        /// </summary>
        internal static void ApronOn(ArmourMesh mesh, ArmourRings rings, double inflate, DressValue paint, BonesFunc bones)
        {
            DressValue apron = paint.Get("apron");
            double low = PlaceAt(rings, apron[0].Number), high = PlaceAt(rings, apron[1].Number);
            double across = Math.Asin(apron[2].Number);
            const double deep = 0.22, wide = 0.07;
            double outward = inflate + L("studs.lift") * 0.6;
            string role = EdgeOrBase(paint);
            const int lengths = 6;
            for (int piece = 0; piece < lengths; piece++)
            {
                double a = -across + (2 * across * piece) / lengths;
                double b = -across + (2 * across * (piece + 1)) / lengths;
                foreach (double[] p in new[] { new[] { low, low + deep }, new[] { high - deep, high } })
                    AddPatch(mesh, rings, new[] { new[] { p[0], a, outward }, new[] { p[0], b, outward }, new[] { p[1], b, outward }, new[] { p[1], a, outward } }, role, bones);
            }
            foreach (double[] ab in new[] { new[] { -across, -across + wide }, new[] { across - wide, across } })
                AddPatch(mesh, rings, new[] { new[] { low, ab[0], outward }, new[] { low, ab[1], outward }, new[] { high, ab[1], outward }, new[] { high, ab[0], outward } }, role, bones);
        }

        /// <summary>placketOn (:2357): a coat's front opening bound (`paint.placket`, its half width round, rad): a strip of faces of its own, ring to ring.</summary>
        internal static void PlacketOn(ArmourMesh mesh, ArmourRings rings, double inflate, DressValue paint, BonesFunc bones)
        {
            double half = paint.Get("placket").Number;
            double outward = inflate + L("studs.lift") * 0.6;
            string role = EdgeOrBase(paint);
            for (int place = 0; place < rings.Count - 1; place++)
                AddPatch(mesh, rings, new[] { new double[] { place, -half, outward }, new double[] { place, half, outward }, new double[] { place + 1, half, outward }, new double[] { place + 1, -half, outward } }, role, bones);
        }

        /// <summary>bandsOn (:2427): steel bands riveted across a skirt (`paint.bands`: how many, over its lower two thirds), broken at its splits and under the apron.</summary>
        internal static void BandsOn(ArmourMesh mesh, ArmourRings rings, double inflate, DressValue paint, BonesFunc bones)
        {
            int span = rings.Count - 1;
            double tall = 0.05 * span;
            double outward = inflate + L("studs.lift") * 0.5;
            const int steps = 40;
            DressValue apron = paint.Get("apron"), legs = paint.Get("legs");
            bool hasApron = Js2.Truthy(apron), hasLegs = Js2.Truthy(legs);
            double front = hasApron ? apron[2].Number : 0;
            int bands = (int)paint.Get("bands").Number;
            for (int band = 0; band < bands; band++)
            {
                double place = span * (0.12 + (0.5 * band) / Math.Max(1, bands - 1));
                // (on leg panels the bands run across each panel to its split, the front panel over them, not under the apron)
                bool underApron = hasLegs ? hasApron && place + tall > PlaceAt(rings, apron[0].Number) - 0.05 : true;
                for (int step = 0; step < steps; step++)
                {
                    double a = (step / (double)steps) * Math.PI * 2;
                    double b = ((step + 1) / (double)steps) * Math.PI * 2;
                    double middle = (a + b) / 2;
                    if (hasLegs && FromSplit(middle) < legs.Get("split").Number + L("legs.wide")) continue;
                    if (InLamellaGap(paint, middle) || (underApron && PageMath.Cos(middle) > 0 && Math.Abs(PageMath.Sin(middle)) < front)) continue;
                    AddPatch(mesh, rings, new[] { new[] { place - tall, a, outward }, new[] { place - tall, b, outward }, new[] { place + tall, b, outward }, new[] { place + tall, a, outward } }, "steel", bones);
                }
            }
        }

        /// <summary>
        /// studsOn (:2202): a brigandine's rivet heads as faces of their own, in rows. Only where its cloth wears no tile (with the maps the heads are
        /// in the picture: tablePiece's studded branch): no man of the pilots' replays, so not ported (no golden to hold it to).
        /// </summary>
        internal static void StudsOn(ArmourMesh mesh, IList<ArmourRing> rings, double inflate, DressValue paint, BonesFunc bones, double within = double.NaN) =>
            throw Unported("a brigandine's rivet heads drawn as faces (studsOn: its cloth without a tile)");
    }
}
