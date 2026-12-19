using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// The Ming arm guard (臂缚 bifu / 臂甲, the owner's reference photos of 12-19: a reconstruction's bright lames down the whole arm), Unity's own
    /// build, not the page's: the page draws the elite's arms as plain lofted tubes with lame lines (`lames` on an upperArm/forearm piece), which read
    /// as a sleeve of stripes. Here every lame is its own curved band:
    /// <list type="bullet">
    /// <item>a domed shoulder cop over the top of the arm;</item>
    /// <item>then <c>lames</c> (20) narrow steel lames from below the cop to the forearm, half on the upper arm and half on the forearm, each wrapping
    /// three quarters of the arm (open on the inner arm, <c>open</c> rad), its lower edge rolled and standing a little proud over the top of the next,
    /// which it laps by a fifth of a lame (a few mm), each a stiff body of its own riding its segment of the arm, so the elbow bends between them;</item>
    /// <item>a row of domed rivet heads across each lame (<c>rivets</c>, 4) and red leather strap ends showing under each lame's lower edge;</item>
    /// <item>the cloth sleeve they are riveted to, whole down the arm, seen in the open strip on the inner arm, laced across it with cord;</item>
    /// <item>a steel cuff round the wrist (<c>cuff</c>, on unless false), the last lame lapping its top.</item>
    /// </list>
    /// Measures: about 26 mm of each lame shows on a man's upper arm (the reference's ten lames from cop to elbow), the lap 5 mm, the lower edge
    /// 3 mm proud, rivet heads 6 mm across. Driven by the dress (<see cref="BiboOf"/>: <c>armor.bibo</c>, else the kit's <c>bibo</c>): <c>true</c>, a
    /// number of lames, or an object { lames, open, rivets, cuff, base, rivet, sleeve, cords, strap } (the last five roles: the kit's colours,
    /// <see cref="PaintRoles.RoleColors"/>: steel, gold, sleeve, cords, strap).
    /// </summary>
    internal static partial class ArmourLoft
    {
        /// <summary>The dress's arm guard spec: the outfit's own <c>armor.bibo</c> (false: none) over the kit's <c>bibo</c>; null where there is none.</summary>
        internal static DressValue BiboOf(DressValue armor, DressValue kit)
        {
            DressValue own = armor != null && armor.IsObject && armor.Has("bibo") ? armor.Get("bibo") : kit != null ? kit.Get("bibo") : DressValue.Null;
            return Js2.Truthy(own) ? own : null;
        }

        /// <summary>The guard's numbers, from its spec (the defaults the reference's).</summary>
        internal sealed class BiboShape
        {
            public int Lames = 20, Rivets = 4;
            public double Open = Math.PI / 2;
            public bool Cuff = true;
            /// <summary>A crowd man's coarser loft (<see cref="LoftDetail"/>): fewer steps round each lame, no rivet heads, strap ends or lacing.</summary>
            public bool Coarse;
            public string Plate = "steel", Rivet = "gold", Sleeve = "sleeve", Cords = "cords", Strap = "strap";
            /// <summary>How far out each layer stands, a share of the arm's radius: the sleeve, the lames' tops, the cop.</summary>
            public double SleeveOut = 1.18, LameOut = 1.3, CopOut = 1.46;
            /// <summary>How much further out a lame's lower edge stands than its top, and how much of the next lame it laps (shares of a lame).</summary>
            public double Tilt = 0.07, Lap = 0.2;

            public int UpperLames => (Lames + 1) / 2;
            public int ForeLames => Lames - UpperLames;

            public static BiboShape Of(DressValue spec)
            {
                var shape = new BiboShape();
                if (spec == null) return shape;
                if (spec.IsNumber) { shape.Lames = (int)Math.Max(6, Js.Round(spec.Number)); return shape; }
                if (!spec.IsObject) return shape;
                shape.Lames = (int)Math.Max(6, Js.Round(Js2.Num(spec.Get("lames"), shape.Lames)));
                shape.Rivets = (int)Math.Max(0, Js.Round(Js2.Num(spec.Get("rivets"), shape.Rivets)));
                shape.Open = Math.Max(0.2, Math.Min(Math.PI, Js2.Num(spec.Get("open"), shape.Open)));
                if (spec.Has("cuff")) shape.Cuff = Js2.Truthy(spec.Get("cuff"));
                shape.Plate = spec.Get("base").AsString(shape.Plate);
                shape.Rivet = spec.Get("rivet").AsString(shape.Rivet);
                shape.Sleeve = spec.Get("sleeve").AsString(shape.Sleeve);
                shape.Cords = spec.Get("cords").AsString(shape.Cords);
                shape.Strap = spec.Get("strap").AsString(shape.Strap);
                return shape;
            }
        }

        /// <summary>
        /// The guard on one arm: <paramref name="upper"/> rings down the upper arm (t from about -0.06 to past the elbow), <paramref name="fore"/> down
        /// the forearm to past the wrist, <paramref name="cop"/> over the shoulder (t about -0.26 to 0.28); <paramref name="outer"/> 1 for the left arm,
        /// -1 the right (the angle +-pi/2 is the arm's outside); <paramref name="wrist"/> the forearm's t at the wrist.
        /// </summary>
        internal static void BiboOn(ArmourMesh mesh, ArmourRings upper, ArmourRings fore, ArmourRings cop, double outer, double wrist, BiboShape shape, int sides)
        {
            int outerBody = mesh.Body;
            double lateral = outer * Math.PI / 2;
            double half = Math.PI - shape.Open / 2;

            // the sleeve under it all: the cloth the lames are riveted to, its own colour; drawn only where it shows, the open strip on the inner arm
            // and a margin under the lames' ends (under the lames it would come out between them where the arm bends: they ride rigid, it does not)
            mesh.Body = 0;
            double hidden = half - SleeveMargin;
            HolesFunc underLames = (t, angle) => Math.Abs(PageMath.Atan2(PageMath.Sin(angle - lateral), PageMath.Cos(angle - lateral))) < hidden;
            Loft(mesh, upper, sides * 2, color: shape.Sleeve, inflate: shape.SleeveOut, capStart: false, capEnd: false, holes: underLames);
            Loft(mesh, fore, sides * 2, color: shape.Sleeve, inflate: shape.SleeveOut - 0.02, capStart: false, capEnd: false, holes: underLames);

            // the cop: a dome over the top of the arm, wider round than the lames, its lower edge rolled
            mesh.Body = mesh.StiffBody("plate");
            double copTop = PlaceAt(cop, -0.24), copBottom = PlaceAt(cop, 0.24);
            double copHalf = Math.PI * 0.8;
            const int copRows = 6, copColumns = 16;
            var dome = new double[copRows + 2][][];
            for (int row = 0; row <= copRows; row++)
            {
                double v = row / (double)copRows;
                dome[row] = new double[copColumns + 1][];
                for (int c = 0; c <= copColumns; c++)
                {
                    double across = c / (double)copColumns;
                    double sideDrop = 0.06 * Sq(2 * across - 1) * Sq(2 * across - 1);
                    dome[row][c] = Corner(copTop + (copBottom - copTop) * v, lateral - copHalf + 2 * copHalf * across, shape.CopOut + 0.05 * PageMath.Sin(Math.PI * v) - sideDrop + (row == copRows ? 0.03 : 0));
                }
            }
            dome[copRows + 1] = new double[copColumns + 1][];
            for (int c = 0; c <= copColumns; c++) dome[copRows + 1][c] = Corner(copBottom + 0.02, dome[copRows][c][1], dome[copRows][c][2] - 0.06);
            AddGrid(mesh, cop, dome, shape.Plate, NoBones);
            if (!shape.Coarse) Rivets(mesh, cop, copBottom - (copBottom - copTop) * 0.1, lateral, copHalf * 0.8, 6, shape.CopOut + 0.03, shape.Rivet);

            // the lames down the upper arm, from under the cop's rim to the elbow, and down the forearm to the cuff (or the wrist)
            double foreEnd = shape.Cuff ? 0.76 : wrist - 0.02;
            Lames(mesh, upper, PlaceAt(upper, 0.17), PlaceAt(upper, 1.02), shape.UpperLames, lateral, half, shape, shape.LameOut);
            Lames(mesh, fore, PlaceAt(fore, -0.06), PlaceAt(fore, foreEnd), shape.ForeLames, lateral, half, shape, shape.LameOut - 0.02);

            // the cuff: a steel band round the wrist, almost closed on the inside, flaring a little to the hand, rolled at both edges
            if (shape.Cuff)
            {
                mesh.Body = mesh.StiffBody("plate");
                double top = PlaceAt(fore, foreEnd - 0.04), bottom = PlaceAt(fore, wrist - 0.01);
                double cuffHalf = Math.PI - 0.22;
                double cuffOut = shape.LameOut - 0.04;
                double[] places = { top, top, top + (bottom - top) * 0.5, bottom, bottom };
                double[] outs = { cuffOut - 0.04, cuffOut + 0.02, cuffOut + 0.01, cuffOut + 0.07, cuffOut + 0.02 };
                const int columns = 18;
                var band = new double[places.Length][][];
                for (int row = 0; row < places.Length; row++)
                {
                    band[row] = new double[columns + 1][];
                    for (int c = 0; c <= columns; c++) band[row][c] = Corner(places[row], lateral - cuffHalf + 2 * cuffHalf * c / columns, outs[row]);
                }
                AddGrid(mesh, fore, band, shape.Plate, NoBones);
                if (!shape.Coarse) Rivets(mesh, fore, top + (bottom - top) * 0.18, lateral, cuffHalf * 0.75, 5, cuffOut + 0.02, shape.Rivet);
            }

            // the cords laced across the open strip on the inner arm, a zigzag every two lames
            mesh.Body = 0;
            if (!shape.Coarse) Lacing(mesh, upper, PlaceAt(upper, 0.2), PlaceAt(upper, 0.98), lateral + Math.PI, shape.Open, shape.SleeveOut + 0.025, shape.Cords);
            if (!shape.Coarse) Lacing(mesh, fore, PlaceAt(fore, 0.0), PlaceAt(fore, foreEnd), lateral + Math.PI, shape.Open, shape.SleeveOut + 0.005, shape.Cords);
            mesh.Body = outerBody;
        }

        /// <summary>How far (rad) the sleeve runs on under each end of a lame from the open strip.</summary>
        private const double SleeveMargin = 0.45;

        private static double Sq(double v) => v * v;

        /// <summary>Metres to one place along a run of rings, and the run's mean radius (m).</summary>
        private static void RunScale(IList<ArmourRing> rings, out double metresPerPlace, out double radius)
        {
            RingMeasure m = ArmourDetail.MeasureRings(rings, 1);
            metresPerPlace = m.Length / Math.Max(1, rings.Count - 1);
            radius = m.Girth / (2 * Math.PI);
        }

        /// <summary><paramref name="count"/> lames from place <paramref name="from"/> to <paramref name="to"/>, each over the top of the next.</summary>
        private static void Lames(ArmourMesh mesh, ArmourRings rings, double from, double to, int count, double lateral, double half, BiboShape shape, double outAt)
        {
            if (count <= 0) return;
            RunScale(rings, out double perPlace, out double radius);
            double step = (to - from) / count;
            int columns = shape.Coarse ? 8 : 14;
            // (rows down a lame: its top, the body of it rising to the lower edge, the edge rolled out, the roll turned under: the edge's thickness)
            double[] us = { 0, 0.72, 1, 1 };
            for (int k = 0; k < count; k++)
            {
                mesh.Body = mesh.StiffBody("rows");
                double top = from + k * step, length = step * (1 + shape.Lap), bottom = top + length;
                double[] outs = { outAt, outAt + shape.Tilt * 0.72, outAt + shape.Tilt + 0.025, outAt + shape.Tilt - 0.03 };
                var grid = new double[us.Length][][];
                for (int row = 0; row < us.Length; row++)
                {
                    grid[row] = new double[columns + 1][];
                    double place = top + length * us[row] + (row == us.Length - 1 ? step * 0.02 : 0);
                    for (int c = 0; c <= columns; c++)
                    {
                        // (the lame's two ends turned in toward the sleeve a little: the plate's thickness at the open strip)
                        double end = c == 0 || c == columns ? 0.04 : 0;
                        grid[row][c] = Corner(place, lateral - half + 2 * half * c / columns, outs[row] - end);
                    }
                }
                AddGrid(mesh, rings, grid, shape.Plate, NoBones);
                // the rivet heads across the lame's lower half, where the next lame does not lap it
                if (shape.Coarse) continue;
                if (shape.Rivets > 0) Rivets(mesh, rings, top + length * 0.62, lateral, half * 0.8, shape.Rivets, outAt + shape.Tilt * 0.62, shape.Rivet);
                // two small red leather strap ends just showing under its lower edge (the straps behind the lames that hold them in order): 7 mm
                // wide, 4 mm out of the roll, lying on the next lame's top a hair above it, tucked up under the roll above
                if (k < count - 1 || !shape.Cuff)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        double angle = lateral + s * half * 0.55;
                        double wide = 0.0035 / (radius * outAt);
                        double showing = 0.004 / Math.Max(1e-4, perPlace);
                        double nextTop = top + step;
                        // (the next lame stands at outAt + Tilt * share at a share of its length down: the tab sits 1.5 mm proud of it)
                        double Proud(double place) => outAt + shape.Tilt * Math.Max(0, (place - nextTop) / length) + 0.0015 / Math.Max(0.01, radius);
                        double a = bottom - showing, b = bottom + showing;
                        AddPatch(mesh, rings, new[]
                        {
                            Corner(a, angle - wide, Proud(a)), Corner(a, angle + wide, Proud(a)),
                            Corner(b, angle + wide * 0.8, Proud(b)), Corner(b, angle - wide * 0.8, Proud(b)),
                        }, shape.Strap, NoBones);
                    }
            }
        }

        /// <summary><paramref name="count"/> domed rivet heads (6 mm across) in a row round the arm at <paramref name="place"/>, spread over <paramref name="spread"/> rad either side of <paramref name="centre"/>.</summary>
        private static void Rivets(ArmourMesh mesh, ArmourRings rings, double place, double centre, double spread, int count, double outAt, string role)
        {
            if (count <= 0) return;
            RunScale(rings, out double perPlace, out double radius);
            double headPlace = 0.003 / Math.Max(1e-4, perPlace), headAngle = 0.003 / Math.Max(1e-4, radius * outAt);
            for (int r = 0; r < count; r++)
            {
                double angle = count == 1 ? centre : centre - spread + 2 * spread * r / (count - 1);
                // (a low pyramid of four faces, 2.5 mm high: from afar a bright dot with a lit and a shaded side; `out` counts the ring's radius)
                double apex = outAt + 0.0025 / Math.Max(0.01, radius), foot = outAt + 0.0006 / Math.Max(0.01, radius);
                var head = new double[2][][];
                head[0] = new double[5][];
                head[1] = new double[5][];
                for (int c = 0; c < 5; c++)
                {
                    double turn = (c % 4) * Math.PI / 2;
                    head[0][c] = Corner(place, angle, apex);
                    head[1][c] = Corner(place + headPlace * PageMath.Cos(turn), angle + headAngle * PageMath.Sin(turn), foot);
                }
                AddGrid(mesh, rings, head, role, NoBones);
            }
        }

        /// <summary>A cord laced in a zigzag across the open strip (<paramref name="open"/> rad wide about <paramref name="centre"/>) from place <paramref name="from"/> to <paramref name="to"/>.</summary>
        private static void Lacing(ArmourMesh mesh, ArmourRings rings, double from, double to, double centre, double open, double outAt, string role)
        {
            RunScale(rings, out double perPlace, out double radius);
            double thick = 0.0018 / Math.Max(1e-4, perPlace);
            double edgeA = centre - open * 0.42, edgeB = centre + open * 0.42;
            double pitch = 0.05 / Math.Max(1e-4, perPlace);
            int crossings = (int)Math.Max(1, Math.Floor((to - from) / pitch));
            const int columns = 6;
            for (int i = 0; i < crossings; i++)
            {
                double a = from + i * pitch, b = a + pitch;
                bool down = i % 2 == 0;
                var strip = new double[2][][];
                for (int row = 0; row < 2; row++)
                {
                    strip[row] = new double[columns + 1][];
                    for (int c = 0; c <= columns; c++)
                    {
                        double f = c / (double)columns;
                        double angle = down ? edgeA + (edgeB - edgeA) * f : edgeB + (edgeA - edgeB) * f;
                        strip[row][c] = Corner(a + (b - a) * f + (row == 0 ? -thick : thick), angle, outAt);
                    }
                }
                AddGrid(mesh, rings, strip, role, NoBones);
            }
        }
    }
}
