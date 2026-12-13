using System;
using System.Collections.Generic;
using Hacs.Sim;

namespace Hacs.Viewer
{
    /// <summary>
    /// A design's tailored cut (src/loftbody.js tailoringOf :2884: LOFT.tailoring[`top.cut`], with its own choices over it: `lapel` 'peak' or 'notch',
    /// `vest`, `hood`). Heights are shares up the trunk (t), breadths metres.
    /// </summary>
    internal sealed class Tailoring
    {
        public DressValue Spec;
        public double Peak, Notch;
        public DressValue Vest;
        public bool Hood;

        public DressValue this[string key] => Spec.Get(key);
        public double N(string key) => Spec.Get(key).Number;
        public bool Has(string key) => Js2.Truthy(Spec.Get(key));
        public double Body => N("body");

        public static Tailoring Of(DressValue top, DressValue table, DressValue lapels)
        {
            if (!top.Get("cut").IsString || !table.Has(top.Get("cut").Text)) return null;
            DressValue cut = table.Get(top.Get("cut").Text);
            var made = new Tailoring { Spec = cut, Peak = cut.Get("peak").Number, Notch = cut.Get("notch").Number, Hood = Js2.Truthy(top.Get("hood")) };
            string lapel = top.Get("lapel").AsString();
            if (lapel == "peak") { made.Peak = lapels.Get("peak").Number; made.Notch = 0; }
            else if (lapel == "notch") { made.Peak = 0; made.Notch = lapels.Get("notch").Number; }
            made.Vest = Js2.Truthy(top.Get("vest")) ? (Js2.Truthy(cut.Get("vest")) ? cut.Get("vest") : lapels.Get("vest")) : DressValue.Null;
            return made;
        }
    }

    internal static partial class ArmourLoft
    {
        /// <summary>
        /// tailoredOn (:2902): a tailored coat's front laid on its trunk (`piece`) as faces of their own (decalOn), standing a few millimetres proud as
        /// cloth laid over cloth is: in the V the shirt, the tie and its knot (or a cravat's puffed knot), the waistcoat and its buttons; over them the
        /// lapels rolled back to the gorge, a notch or a peak at their head, and the collar's ends; the coat's buttons, its front edge from the last button
        /// down, flap pockets, a welt pocket and its square on his left breast, the seam down the back and the buttons over the back's pleats. (A hard
        /// shell's zip cut is not ported.)
        /// </summary>
        internal static void TailoredOn(ArmourMesh mesh, NotedPiece piece, Tailoring cut, DressValue dress, double neckR, double skirtTop, BonesFunc bones)
        {
            if (cut.Has("zip")) throw Unported("a shell's zip cut");
            ArmourRings rings = piece.Rings;
            ArmourRing RingOf(double t) => RingAt(rings, PlaceAt(rings, t));
            double Height(double t) => InPiece(piece, RingOf(t).Center)[0];
            double Half(double t) => RingOf(t).Width;
            double Lift(double layer) => CollarLift[0] + CollarLift[1] * layer;
            void Lay(Func<IDecalMesh, DecalTarget[][]> layout, double layer, string role, int facing = 1, string drawn = null) =>
                DecalOn(mesh, piece, layout, Lift(layer), role, bones, facing: facing, uv: DecalUv(mesh, role, drawn));
            DecalTarget[][] Grid(int rows, int columns, Func<int, int, double[]> at)
            {
                var grid = new DecalTarget[rows][];
                for (int row = 0; row < rows; row++)
                {
                    grid[row] = new DecalTarget[columns];
                    for (int column = 0; column < columns; column++) grid[row][column] = at(row, column);
                }
                return grid;
            }
            double bottom = Height(rings[0].T) + 0.004;
            double footUp = Height(cut.N("foot"));
            double reach = cut.N("reach") * neckR;
            double gorgeUp = Height(cut.N("gorge"));
            double open = cut.N("open"), wide = cut.N("wide");
            // (the opening's half breadth at a height: from the middle at the foot straight up to `open` at the gorge, where the lapel turns into the
            // collar, and on to the neck's side at the top edge)
            double OpenAt(double up, double high)
            {
                double gorge = Math.Min(gorgeUp, high - 0.03);
                if (up <= gorge) return Math.Max(0, (open * (up - footUp)) / Math.Max(0.01, gorge - footUp));
                return open + ((reach - open) * Math.Min(1, (up - gorge) / Math.Max(0.005, high - gorge)));
            }
            // the shirt in the V, under the lapels' edges (fine enough to lie on a bust's curve)
            Lay(view =>
            {
                Func<double, double> topAt = PieceTopEdge(view, piece);
                double high = topAt(reach), from = footUp, margin = wide * 0.3;
                const int rows = 16;
                return Grid(rows + 1, 13, (row, column) =>
                {
                    double share = column / 6.0 - 1;
                    double up = from + ((high - from) * row) / rows;
                    // (the margin under the lapels' edges grows from nothing at the foot, so none of it shows below the V)
                    double left = share * Math.Max(0.002, OpenAt(up, high) + margin * Math.Min(1, (up - from) / 0.06));
                    return new[] { Math.Min(up, topAt(left) - 0.001), left };
                });
            }, 0, "shirt");
            DressValue vest = cut.Vest;
            bool hasVest = Js2.Truthy(vest);
            double vestFoot = hasVest ? Height(vest.Get("foot").Number) : footUp;
            double KnotUp(IDecalMesh view) => PieceTopEdge(view, piece)(0) - 0.004;
            var build = new BuildDecalMesh(mesh);
            if (Js2.Truthy(dress.Get("cravat")))
            {
                // a cravat: a full knot puffed out at the throat, its ends falling into the waistcoat's V
                double[] acrosses = { -1, -0.66, -0.33, 0, 0.33, 0.66, 1 };
                Lay(view =>
                {
                    double top = KnotUp(view);
                    return Grid(7, 7, (row, column) =>
                    {
                        double down = row / 6.0, across = acrosses[column];
                        double breadth = 0.04 * (1 - 0.35 * down) * (1 + 0.15 * PageMath.Sin(down * Math.PI));
                        return new[] { top - 0.065 * down, across * breadth, 0.013 * PageMath.Sin(down * Math.PI) * (1 - across * across) + 0.004 };
                    });
                }, 2, "tie");
                Lay(StripLayout(new[] { KnotUp(build) - 0.06, -0.006 }, new[] { vestFoot + 0.01, -0.012 }, 0.032, 0.004, 6), 1, "tie");
            }
            else if (!dress.Get("tie").IsNull)
            {
                // a tie: widening down from its knot to its blade, under the waistcoat or into the coat's closing
                double tieTo = hasVest ? vestFoot - 0.01 : footUp - 0.015;
                bool knit = dress.Get("stuffs").Get("tie").AsString() == "knitSilk";
                double narrow = knit ? 0.026 : 0.02, broad = knit ? 0.028 : 0.038;
                Lay(view =>
                {
                    double top = KnotUp(view) - 0.035;
                    return Grid(9, 3, (row, column) =>
                    {
                        double share = row / 8.0, across = column - 1;
                        return new[] { top + (tieTo - top) * share, across * 0.5 * (narrow + (broad - narrow) * share), 0.0015 * (1 - Math.Abs(across)) };
                    });
                }, 1, "tie");
                Lay(view =>
                {
                    double top = KnotUp(view);
                    return Grid(4, 3, (row, column) => new[] { top - 0.012 * row, (column - 1) * (0.012 - 0.0015 * row), 0.004 * (1 - Math.Abs(column - 1)) });
                }, 2, "tie");
                // the shirt collar's points either side of the knot
                foreach (int hand in new[] { 1, -1 })
                    Lay(view =>
                    {
                        Func<double, double> topAt = PieceTopEdge(view, piece);
                        return Grid(4, 2, (row, side) =>
                        {
                            double share = row / 3.0;
                            double inner = hand * neckR * 0.25, outer = hand * neckR * 1.05;
                            double tipUp = topAt(0) - 0.07, tipLeft = hand * neckR * 0.8;
                            double left = side == 1 ? outer : inner;
                            return new[] { topAt(left) * (1 - share) + tipUp * share - 0.001, left * (1 - share) + tipLeft * share, 0.001 };
                        });
                    }, 3, "shirt");
            }
            if (hasVest)
            {
                // the waistcoat closing the V below its own: each front from its own V's edge out under the lapels, down into the coat
                string vestDrawn = Js2.Truthy(dress.Get("brocade")) ? "paisley" : null;
                foreach (int hand in new[] { 1, -1 })
                    Lay(view =>
                    {
                        Func<double, double> topAt = PieceTopEdge(view, piece);
                        double high = topAt(reach);
                        const int rows = 10;
                        return Grid(rows + 1, 4, (row, column) =>
                        {
                            double up = footUp + ((high - 0.004 - footUp) * row) / rows;
                            double outer = OpenAt(up, high) + wide * 0.3;
                            double inner = up <= vestFoot ? 0 : Math.Min(outer, reach * ((up - vestFoot) / Math.Max(0.01, high - vestFoot)));
                            return new[] { up, hand * (inner + (outer - inner) * (column / 3.0)) };
                        });
                    }, 3, "vest", drawn: vestDrawn);
                for (int index = 0; index < vest.Get("buttons").Number; index++)
                {
                    double up = vestFoot - 0.012 - index * vest.Get("pitch").Number;
                    if (up < footUp - 0.03) break;
                    Lay(ButtonLayout(up, 0, 0.0055, 0.0018), 4, Js2.Truthy(dress.Get("brocade")) ? "vest" : "button");
                }
            }
            // the lapels: rolled back from the opening's edge, widening to the gorge (a notch cut there, or a peak rising past it); the collar's ends over
            // their heads. (Each drawn twice: a shadow a little larger under it in the seams' shade, as the turned edge of a lapel throws one,
            // LOFT.tailoringLapels.shadow.)
            double shadow = L("tailoringLapels.shadow");
            double peak = cut.Peak;
            foreach (var (hand, grow, layer, shade) in new[] { (1, shadow, 4.5, true), (-1, shadow, 4.5, true), (1, 0.0, 5.0, false), (-1, 0.0, 5.0, false) })
            {
                Lay(view =>
                {
                    Func<double, double> topAt = PieceTopEdge(view, piece);
                    double high = topAt(hand * reach);
                    double gorge = Math.Min(gorgeUp, high - 0.03);
                    const int rows = 14;
                    return Grid(rows + 1, 5, (row, column) =>
                    {
                        double share = row / (double)rows, across = column * 0.25;
                        double up = footUp + (gorge - footUp) * share;
                        double inner = OpenAt(up, high);
                        double breadth = wide * (0.3 + 0.7 * (1 - Math.Pow(1 - share, 1.8))) + grow;
                        double rise = (peak + grow) * Math.Pow(across, 1.5) * Math.Pow(share, 8);
                        return new[] { up + rise + (row == rows ? grow : 0), hand * (inner + breadth * across * (1 + (peak != 0 ? 0.2 : 0) * Math.Pow(share, 8))), 0.006 * Math.Pow(1 - across, 0.7) };
                    });
                }, layer, shade ? "seam" : "lapel");
                if (shade) continue;
                // (the collar's end: from the lapel's head at the gorge up to the neck's side, narrower than the lapel by the notch)
                Lay(view =>
                {
                    Func<double, double> topAt = PieceTopEdge(view, piece);
                    double high = topAt(hand * reach);
                    double gorge = Math.Min(gorgeUp, high - 0.03);
                    double breadth = wide * (peak != 0 ? 0.55 : 0.7) - cut.Notch;
                    return Grid(4, 3, (row, column) =>
                    {
                        double share = row / 3.0, across = column * 0.5;
                        double up = gorge + (high - 0.002 - gorge) * share;
                        double at = open + (reach - open) * share;
                        return new[] { up - (peak != 0 ? 0.012 : 0.004) * (1 - share) * across, hand * (at + Math.Max(0.012, breadth * (1 - 0.7 * share)) * across), 0.003 };
                    });
                }, 6, "collar", drawn: Js2.Truthy(dress.Get("velvet")) ? "velvet" : null);
            }
            // the coat's buttons: down the middle, or in two rows; its front edge on from the last of them to the hem
            string buttonRole = Js2.Truthy(dress.Get("brass")) ? "gold" : "button";
            DressValue buttons = cut["buttons"];
            double spread = buttons.Get("spread").Number, size = buttons.Get("size").Number;
            if (double.IsNaN(spread)) spread = 0;
            DressValue buttonsAt = buttons.Get("at");
            for (int k = 0; k < buttonsAt.Count; k++)
                foreach (double left in spread != 0 ? new[] { spread, -spread } : new[] { 0.0 })
                    Lay(ButtonLayout(Height(buttonsAt[k].Number), left, size, size * 0.35), 7, buttonRole);
            double edge = spread != 0 ? -(spread + 0.035) : -0.012;
            Lay(StripLayout(new[] { bottom, edge }, new[] { footUp, edge }, 0.0025, 0.0006, 6), 0, "seam");
            // flap pockets at the hips; a welt and its square on his left breast
            if (cut.Has("pockets"))
            {
                DressValue pockets = cut["pockets"];
                double t = pockets.Get("t").Number, from = pockets.Get("from").Number, to = pockets.Get("to").Number, flap = pockets.Get("flap").Number;
                double up = Height(t), w = Half(t);
                foreach (int hand in new[] { 1, -1 })
                {
                    Lay(StripLayout(new[] { up - flap - 0.002, hand * from * w }, new[] { up - flap - 0.002, hand * to * w }, 0.004, 0, 6), 0, "seam");
                    Lay(_ => Grid(3, 7, (row, column) => new[] { up - (flap * row) / 2, hand * (from + ((to - from) * column) / 6) * w, 0.0012 }), 1, "top");
                }
            }
            if (cut.Has("chest"))
            {
                DressValue chest = cut["chest"];
                double t = chest.Get("t").Number, from = chest.Get("from").Number, to = chest.Get("to").Number, square = chest.Get("square").Number;
                double up = Height(t), w = Half(t);
                const double slope = 0.012;
                if (dress.Get("square").Kind != DressKind.False)
                    Lay(_ => Grid(2, 5, (row, column) => new[] { up + 0.012 + row * square + (slope * column) / 4, (from + 0.04 + ((to - from - 0.12) * column) / 4) * w, 0.0015 }), 1, "square");
                Lay(_ => Grid(2, 5, (row, column) => new[] { up + row * 0.017 + (slope * column) / 4, (from + ((to - from) * column) / 4) * w, 0.0018 }), 2, "top");
            }
            // behind: the centre seam, and the buttons over the skirt's pleats at the waist
            Lay(StripLayout(new[] { bottom, 0.0 }, new[] { PieceTopEdge(build, piece)(0) - 0.01, 0.0 }, 0.0025, 0.0005, 10), 0, "seam", facing: -1);
            if (cut.Has("hip") && !double.IsNaN(skirtTop))
                foreach (double left in new[] { cut.N("hip"), -cut.N("hip") })
                    Lay(ButtonLayout(Height(skirtTop + 0.03), left, size, size * 0.35), 1, buttonRole, facing: -1);
        }
    }
}
