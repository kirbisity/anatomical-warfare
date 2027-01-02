using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Content;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A solid of a place as the drawing reads it: the sim's own numbers (terrain.js's keys), copied once out of the place's content, so nothing here reaches into the engine's
    /// physics. The place's frame and metres; a slab, stairs, a ramp, a wall or a field, each with the numbers its kind has.
    /// </summary>
    public sealed class TownSolid
    {
        public string Kind;
        public double[] At, Size, Cells, Heights;
        public double? Yaw, Top, Bottom, From, To, Steps, Rise;

        /// <summary>The place's solids (PyongyangTown.Solids()), in its order.</summary>
        public static List<TownSolid> Of(PyongyangTown sim)
        {
            var solids = new List<TownSolid>();
            foreach (var s in sim.Solids())
                solids.Add(new TownSolid { Kind = s.Kind, At = s.At, Size = s.Size, Cells = s.Cells, Heights = s.Heights, Yaw = s.Yaw, Top = s.Top, Bottom = s.Bottom, From = s.From, To = s.To, Steps = s.Steps, Rise = s.Rise });
            return solids;
        }
    }

    /// <summary>
    /// A town drawn from its place's own solids (pure: no Unity), the part every such town shares (12-22: Pyongyang's, KoreaTown, and the canal town's, CanalTown): its plan's
    /// items, each naming a run of solids and the few numbers they do not hold; the solids in Unity's frame; how much of a thing is drawn by how far it stands from the fight; and the
    /// merging by block and by surface, so a town is some hundreds of renderers and never one a house. A town says what each kind of item looks like, and nothing else.
    /// </summary>
    public abstract class TownPlan
    {
        /// <summary>One thing of the plan: its kind, its solids (from <see cref="First"/>, <see cref="Count"/> of them; -1 and 0: none) and its kind's numbers.</summary>
        public sealed class Item
        {
            public string Kind;
            public int First, Count;
            public double[] N;
        }

        /// <summary>What may change of a town and not its plan.</summary>
        public sealed class Settings
        {
            /// <summary>The houses' style and the gates', halls' and pavilions'. Their snow and their lit windows are set from <see cref="Snow"/> and <see cref="Lit"/>.</summary>
            public TownStyle House = TownStyle.House(), Palace = TownStyle.Palace();
            /// <summary>The snow lying (0: bare), the share of the windows lit, whether the stone lanterns burn.</summary>
            public double Snow = 0.45, Lit;
            public bool Lanterns = true;
            /// <summary>How far (m) from the fight a house is drawn in full, then across-the-street; past that a skyline. The landmarks (gates, halls, pavilions, bridges) keep their detail twice as far.</summary>
            public double Full = 30, Middle = 90;
            /// <summary>Past this far (m) a block throws no shadow.</summary>
            public double Shadows = 90;
            /// <summary>The blocks' size (m) near the fight, over the town and over the far town.</summary>
            public double Near = 20, Block = 40, Far = 90;
            /// <summary>The drawn-only town past the walked streets.</summary>
            public bool FarTown = true;
            /// <summary>(12-25, The Last Night) Things of the plan left undrawn (by a thing's first solid): a story that stands a quarter of the town in another state draws that quarter itself. Null: the whole town, as every battle has it.</summary>
            public System.Func<TownSolid, bool> Leave;
            /// <summary>
            /// (12-25) The ground a story walks, where it is not the fight's (Unity x0, x1, z0, z1): details and blocks are sized by the distance from this box, so the town is
            /// in full wherever the player can come and not only round the battle's square. Null: the fight's ground, as every battle has it.
            /// </summary>
            public double[] Walk;
            /// <summary>
            /// (12-25, The Last Night) The town's banners after the fire: no white or red cloth on the wall (by night the pale linen shone as nothing else did) but dark,
            /// sooted cloth, some of it torn off short and some burnt up to the arm.
            /// </summary>
            public bool Sooted;
            /// <summary>
            /// (12-25) Paths trodden in the snow besides the town's own streets, in the plan (ax, az, bx, bz, half width, strength 0..1 each): a story's, where men went from a
            /// gate to a door. Null: none.
            /// </summary>
            public static List<double[]> Paths;
        }

        /// <summary>A merged block: its mesh, whether it is far from the cameras' line (never hidden for the view), whether it throws a shadow.</summary>
        public sealed class Block
        {
            public string Name;
            public readonly TownMesh Mesh = new TownMesh();
            public bool Low, Cast;
        }

        /// <summary>A tree to stand as the landscape's own model, not as a kit shape: the open country's pines and bare trees (Unity x, z; m; degrees).</summary>
        public struct Planted { public bool Pine; public double X, Z, High, Turn; }

        public string Key { get; }
        /// <summary>The place's x at Unity's middle: the place's (x, z) is Unity's (x - shift, -z).</summary>
        public double Shift { get; }
        public IReadOnlyList<TownSolid> Solids { get; }
        public List<Item> Items { get; }
        /// <summary>The ground the fight and its cameras hold (Unity, half sizes about <see cref="FocusX"/>): details and blocks are sized by the distance from it.</summary>
        public double FocusX { get; protected set; }
        /// <summary>The story's walked ground the last <c>Build</c> was sized by (Settings.Walk), null for the fight's.</summary>
        protected double[] Walked;
        public double FocusHalfX { get; protected set; }
        public double FocusHalfZ { get; protected set; }

        /// <summary>A plan over <paramref name="solids"/>, its items <paramref name="rows"/> (a generated table's lines: a kind, its first solid, how many, its numbers) naming <paramref name="named"/> of them.</summary>
        protected TownPlan(string key, double shift, List<TownSolid> solids, string rows, int named, string generator)
        {
            Key = key;
            Shift = shift;
            Solids = solids;
            if (solids.Count != named) throw new InvalidOperationException(key + " has " + solids.Count + " solids, its kinds name " + named + " (rerun unity/Tools~/" + generator + ")");
            Items = new List<Item>();
            foreach (string line in rows.Split('\n'))
            {
                string[] parts = line.Trim().Split(' ');
                if (parts.Length < 3) continue;
                var item = new Item { Kind = parts[0], First = int.Parse(parts[1], CultureInfo.InvariantCulture), Count = int.Parse(parts[2], CultureInfo.InvariantCulture), N = new double[parts.Length - 3] };
                for (int k = 3; k < parts.Length; k++) item.N[k - 3] = double.Parse(parts[k], CultureInfo.InvariantCulture);
                Items.Add(item);
            }
        }

        /// <summary>A plan drawn by its own hand, with no table of the sim's solids (the coasts: CoastPlace; the sim fights on their bare floor and the card's works).</summary>
        protected TownPlan(string key)
        {
            Key = key;
            Solids = new List<TownSolid>();
            Items = new List<Item>();
        }

        /// <summary>The ground's height (m) at Unity's (x, z).</summary>
        public abstract double GroundAt(double x, double z);

        /// <summary>The distance (m) from the fight's ground out to Unity's (x, z).</summary>
        public double Out(double x, double z)
        {
            if (Walked != null) { double wx = Math.Max(0, Math.Max(Walked[0] - x, x - Walked[1])), wz = Math.Max(0, Math.Max(Walked[2] - z, z - Walked[3])); return Math.Sqrt(wx * wx + wz * wz); }
            double dx = Math.Max(0, Math.Abs(x - FocusX) - FocusHalfX), dz = Math.Max(0, Math.Abs(z) - FocusHalfZ);
            return Math.Sqrt(dx * dx + dz * dz);
        }

        // ---- the solids in Unity's frame (a solid's own u axis is local +x of Along, a building's front local +z of Front)

        protected P3 At(TownSolid s, double y) => new P3(s.At[0] - Shift, y, -s.At[1]);
        protected static double Degrees(TownSolid s) => (s.Yaw ?? 0) * 180 / Math.PI;
        protected TownFrame Along(TownSolid s, double y) => new TownFrame(At(s, y), -Degrees(s));
        protected TownFrame Front(TownSolid s, double y) => new TownFrame(At(s, y), 180 - Degrees(s));

        protected double Lowest(TownFrame f, double w, double d)
        {
            double low = double.MaxValue;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++) { P3 p = f.P(i * w / 2, 0, j * d / 2); low = Math.Min(low, GroundAt(p.X, p.Z)); }
            return low;
        }

        /// <summary>The town in merged blocks under <paramref name="set"/> (null: its own).</summary>
        public abstract List<Block> Build(Settings set = null, Item only = null);

        /// <summary>A town's drawing being merged: which block a thing at a place goes in, and how much of it is drawn there.</summary>
        protected sealed class Merge
        {
            private readonly TownPlan _town;
            private readonly Settings _set;
            private readonly Dictionary<string, Block> _blocks = new Dictionary<string, Block>();

            public Merge(TownPlan town, Settings set) { _town = town; _set = set; }

            /// <summary>The block for a thing at Unity's (x, z): small ones near the fight, which may be hidden for the view; the town's; the far town's.</summary>
            public Block On(double x, double z, bool far = false, bool coarse = false)
            {
                double d = _town.Out(x, z);
                // (coarse: a small low thing near the fight, a rock or a bush that never hides it, in the town's larger blocks: fewer pieces to draw)
                bool near = d < _set.Full && !coarse;
                double size = far ? _set.Far : near ? _set.Near : _set.Block;
                int i = (int)Math.Floor(x / size), j = (int)Math.Floor(z / size);
                string name = (far ? "far town " : near ? "street " : "town ") + i + " " + j;
                if (_blocks.TryGetValue(name, out Block block)) return block;
                double middle = _town.Out((i + 0.5) * size, (j + 0.5) * size);
                return _blocks[name] = new Block { Name = name, Low = !near, Cast = !far && middle < _set.Shadows + size / 2 };
            }

            /// <summary>
            /// A house's own block where it stands at the fight (<paramref name="reach"/>: from its middle to its corner): it gives way to the view whole, with all that hangs on it. In the
            /// town's larger blocks it never did (they hold the ground too): the lens behind such a house saw through its one-sided walls and was left with its boards and shutters.
            /// </summary>
            public Block House(double x, double z, double reach, int number)
            {
                double d = _town.Out(x, z);
                if (d - reach >= _set.Full) return On(x, z);
                string name = "house " + number;
                if (_blocks.TryGetValue(name, out Block block)) return block;
                return _blocks[name] = new Block { Name = name, Low = false, Cast = d < _set.Shadows };
            }

            /// <summary>The detail a thing at Unity's (x, z) is drawn in: 2 in full, 1 across the street, 0 a skyline. A landmark keeps its detail twice as far as a house.</summary>
            public int Detail(double x, double z, bool landmark = false) { double d = _town.Out(x, z) * (landmark ? 0.5 : 1); return d < _set.Full ? 2 : d < _set.Middle ? 1 : 0; }

            /// <summary>The blocks that hold anything, in the order they were begun.</summary>
            public List<Block> Blocks()
            {
                var made = new List<Block>();
                foreach (Block b in _blocks.Values) if (b.Mesh.Vertices > 0) made.Add(b);
                return made;
            }
        }
    }
}
