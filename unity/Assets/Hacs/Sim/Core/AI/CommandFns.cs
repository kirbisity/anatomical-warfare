// src/command.js's functions that read tables and plain values only (slice C8a, census class (a)), line for line. Its tables are CommandTables
// (d.Command, gen-ai.mjs); SPACING.foot, the default room of a man (physics/config.js), is the caller's: `scale` (t.Config.Spacing.Foot).
// The orders themselves read and write world state the census has no field for (world.commands, groupCommands, formPlaces, orderGroups,
// commandMen): they wait for C8b (scratchpad c8a/CENSUS.md).
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    /// <summary>A shape's places (command.js shapeLayout): `local` [x ahead, z to the left] about the man who orders it, `fronts` each place's rank (greater to the front).</summary>
    public sealed class ShapeLayout
    {
        public readonly List<double[]> Local;
        public readonly List<double> Fronts;

        public ShapeLayout(List<double[]> local, List<double> fronts)
        {
            Local = local;
            Fronts = fronts;
        }
    }

    public static partial class CommandFns
    {
        // ---- command.js:242 commandApart -------------------------------------------------------------------------------------------------

        public static double CommandApart(double[] a, double[] b) => JsMath.Hypot(a[0] - b[0], a[1] - b[1]);

        // ---- command.js:448 blockSizes ---------------------------------------------------------------------------------------------------

        /// <summary>How `count` men are parted into blocks of at most SHAPE_BLOCK_MEN, as equal as may be (110: [37, 37, 36]).</summary>
        public static List<double> BlockSizes(AiData d, double count)
        {
            var sizes = new List<double>();
            if (count <= 0) return sizes;
            double blocks = System.Math.Ceiling(count / d.Command.ShapeBlockMen);
            // (Array.from({ length: blocks }): a NaN length is 0; one past what an array holds (Infinity) throws RangeError.)
            if (blocks > int.MaxValue) throw new InvalidOperationException("RangeError: Invalid array length (blockSizes " + count + ")");
            int length = double.IsNaN(blocks) ? 0 : (int)blocks;
            for (int index = 0; index < length; index++) sizes.Add(System.Math.Floor(count / blocks) + (index < count % blocks ? 1 : 0));
            return sizes;
        }

        // ---- command.js:460 shapeLayout ------------------------------------------------------------------------------------------------

        /// <summary>
        /// The places of a shape for `count` men about the man who orders it (see ShapeLayout); a block shape (BLOCK_SHAPES) of more men than
        /// SHAPE_BLOCK_MEN is several blocks side by side, COMMAND.shape.blockGap apart, the row of them centred on him. `scale` is SPACING.foot by default.
        /// </summary>
        public static ShapeLayout ShapeLayoutOf(AiData d, string kind, double count, double scale)
        {
            List<double> sizes;
            if (System.Array.IndexOf(d.Command.BlockShapes, kind) >= 0) sizes = BlockSizes(d, count);
            else sizes = new List<double> { count };
            if (sizes.Count <= 1) return OneShape(d, kind, count, scale);
            var blocks = new List<ShapeLayout>();
            for (int i = 0; i < sizes.Count; i++) blocks.Add(OneShape(d, kind, sizes[i], scale));
            var spans = new List<double[]>();
            for (int b = 0; b < blocks.Count; b++)
            {
                double low = double.PositiveInfinity;
                double high = double.NegativeInfinity;
                List<double[]> places = blocks[b].Local;
                for (int i = 0; i < places.Count; i++) low = Js.Min(low, places[i][1]);
                for (int i = 0; i < places.Count; i++) high = Js.Max(high, places[i][1]);
                spans.Add(new[] { low, high });
            }
            double gap = ShapeRoom(d, scale).BlockGap;
            double width = 0;
            for (int i = 0; i < spans.Count; i++) width = width + spans[i][1] - spans[i][0];
            width += gap * (blocks.Count - 1);
            // From the right (-z) to the left, each block moved along the front to its place in the row.
            double edge = -width / 2;
            var local = new List<double[]>();
            var fronts = new List<double>();
            for (int index = 0; index < blocks.Count; index++)
            {
                double low = spans[index][0];
                double high = spans[index][1];
                double shift = edge - low;
                List<double[]> places = blocks[index].Local;
                for (int i = 0; i < places.Count; i++) local.Add(new[] { places[i][0], places[i][1] + shift });
                fronts.AddRange(blocks[index].Fronts);
                edge += high - low + gap;
            }
            return new ShapeLayout(local, fronts);
        }

        // ---- command.js:485 shapeRoom ------------------------------------------------------------------------------------------------------

        /// <summary>COMMAND.shape at a man's room: its files, ranks, the wedge's point and the gaps between blocks widened alike (a new object, `{ ...spec }`).</summary>
        public static CommandShape ShapeRoom(AiData d, double scale)
        {
            CommandShape spec = d.Command.Command.Shape;
            return CommandShape.JsWith(spec, ("file", spec.File * scale), ("rank", spec.Rank * scale), ("ahead", spec.Ahead * scale), ("blockGap", spec.BlockGap * scale));
        }

        // ---- command.js:491 oneShape ---------------------------------------------------------------------------------------------------------

        /// <summary>One shape's places for `count` men (shapeLayout), not parted into blocks.</summary>
        public static ShapeLayout OneShape(AiData d, string kind, double count, double scale)
        {
            if (kind == "crescent") return CrescentShape(d, count, scale);
            CommandShape spec = ShapeRoom(d, scale);
            var local = new List<double[]>();
            if (kind == "line")
            {
                // Ranks of equal length, he in the middle of the front one (a gap left for him).
                double deep = spec.Deep + (count >= spec.DeepFrom ? 1 : 0);
                double across = System.Math.Ceiling((count + 1) / deep);
                for (double rank = 0; local.Count < count; rank += 1)
                {
                    for (double file = 0; file < across && local.Count < count; file += 1)
                    {
                        double z = (file - (across - 1) / 2) * spec.File;
                        if (rank == 0 && System.Math.Abs(z) < spec.File / 2) continue;
                        local.Add(new[] { -rank * spec.Rank, z });
                    }
                    if (rank == 0 && across == 1) local.Add(new[] { 0, spec.File });
                }
            }
            else if (kind == "wedge")
            {
                // Its point a step before him, each rank one man wider (he in the second rank's middle gap).
                for (double rank = 0; local.Count < count; rank += 1)
                {
                    for (double file = 0; file <= rank && local.Count < count; file += 1)
                    {
                        double z = (file - rank / 2) * spec.File;
                        double x = spec.Ahead - rank * spec.Rank;
                        if (System.Math.Abs(x) < 0.3 && System.Math.Abs(z) < 0.3) continue;
                        local.Add(new[] { x, z });
                    }
                }
            }
            else
            {
                // A hollow square round him: its sides long enough to hold every man at a file's room, its corners filled.
                double perSide = Js.Max(2, System.Math.Ceiling(count / 4) + 1);
                double half = ((perSide - 1) * spec.File) / 2;
                var ring = new List<double[]>();
                for (double k = 0; k < perSide - 1; k += 1)
                {
                    double t = -half + k * spec.File;
                    ring.Add(new[] { half, t });
                    ring.Add(new[] { t + spec.File, half });
                    ring.Add(new[] { -half, -t });
                    ring.Add(new[] { -t - spec.File, -half });
                }
                // The front side first, then the flanks, the rear last.
                Js.StableSort(ring, (a, b) => b[0] - a[0]);
                // (ring.slice(0, count): count truncated to a whole index (NaN 0), a negative one counted from the ring's end, at most its length.)
                double cut = double.IsNaN(count) ? 0 : System.Math.Truncate(count);
                double end = cut < 0 ? Js.Max(ring.Count + cut, 0) : Js.Min(cut, ring.Count);
                for (int i = 0; i < end; i++) local.Add(ring[i]);
            }
            var fronts = new List<double>();
            for (int i = 0; i < local.Count; i++) fronts.Add(local[i][0]);
            return new ShapeLayout(local, fronts);
        }

        // ---- command.js:538 crescentShape ------------------------------------------------------------------------------------------------

        /// <summary>
        /// The crescent (COMMAND.shape.crescent): its ranks arcs about one centre ahead of him, the front rank the inner one, each the same bow from
        /// horn to horn; as few ranks as keep each no longer than `longest`; the middle of its rear rank `before` m ahead of him.
        /// </summary>
        public static ShapeLayout CrescentShape(AiData d, double count, double scale)
        {
            CommandShape spec = ShapeRoom(d, scale);
            double arc = spec.Crescent.Arc;
            double longest = spec.Crescent.Longest;
            double before = spec.Crescent.Before;
            var local = new List<double[]>();
            var fronts = new List<double>();
            if (count <= 0) return new ShapeLayout(local, fronts);
            double length = count * spec.File;
            double deep = Js.Max(1, System.Math.Ceiling(length / longest));
            // The inner radius that gives the ranks together the length of every man's room (the outer ranks the longer).
            double inner = Js.Max(spec.File, (length / arc - (spec.Rank * deep * (deep - 1)) / 2) / deep);
            // (Array.from({ length: deep }): a NaN count gives no ranks; one past what an array holds throws RangeError.)
            if (deep > int.MaxValue) throw new InvalidOperationException("RangeError: Invalid array length (crescentShape " + count + ")");
            int ranks = double.IsNaN(deep) ? 0 : (int)deep;
            var radii = new double[ranks];
            for (int rank = 0; rank < ranks; rank++) radii[rank] = inner + rank * spec.Rank;
            double total = 0;
            for (int rank = 0; rank < ranks; rank++) total += radii[rank];
            // The men parted among the ranks by their length round, the rest to the front.
            var counts = new double[ranks];
            for (int rank = 0; rank < ranks; rank++) counts[rank] = System.Math.Floor((count * radii[rank]) / total);
            double parted = 0;
            for (int rank = 0; rank < ranks; rank++) parted += counts[rank];
            double rest = count - parted;
            for (int rank = 0; rest > 0; rank = (rank + 1) % ranks, rest -= 1) counts[rank] += 1;
            double centre = before + (ranks > 0 ? radii[ranks - 1] : double.NaN); // (radii[-1] is undefined)
            for (int rank = 0; rank < ranks; rank++)
            {
                double radius = radii[rank];
                double men = counts[rank];
                for (double index = 0; index < men; index += 1)
                {
                    // Evenly round the bow, the horns half a man's room in from its ends (one man: the middle).
                    double angle = men > 1 ? -arc / 2 + (arc * (index + 0.5)) / men : 0;
                    local.Add(new[] { centre - radius * JsMath.Cos(angle), radius * JsMath.Sin(angle) });
                    fronts.Add(-(double)rank); // (-0 for the front rank, as JS -rank)
                }
            }
            return new ShapeLayout(local, fronts);
        }

        // ---- command.js:788 meanOf -------------------------------------------------------------------------------------------------------

        /// <summary>The mean of some points ([x, z]), or null for none.</summary>
        public static double[] MeanOf(List<double[]> points)
        {
            if (points.Count == 0) return null;
            double x = 0;
            double z = 0;
            for (int i = 0; i < points.Count; i++)
            {
                x += points[i][0] / points.Count;
                z += points[i][1] / points.Count;
            }
            return new[] { x, z };
        }

        // ---- command.js:873 turnedToward ---------------------------------------------------------------------------------------------------

        /// <summary>A unit way turned toward another by at most `most` rad.</summary>
        public static double[] TurnedToward(double[] way, double[] want, double most)
        {
            double angle = JsMath.Atan2(way[0] * want[1] - way[1] * want[0], way[0] * want[0] + way[1] * want[1]);
            double turn = Js.Max(-most, Js.Min(most, angle));
            double cos = JsMath.Cos(turn);
            double sin = JsMath.Sin(turn);
            return new[] { way[0] * cos - way[1] * sin, way[0] * sin + way[1] * cos };
        }
    }
}
