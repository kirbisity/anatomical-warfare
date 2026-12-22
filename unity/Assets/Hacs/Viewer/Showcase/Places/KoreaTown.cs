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
    /// The walled town of Pyongyang, 1593, drawn from the sim's own solids (pure: no Unity). The sim's list (PyongyangTown.Solids()) is what men walk on and are stopped by;
    /// PyongyangKinds names each of its 931 solids from the live plan; here each is drawn where the sim has it, by GiwaKit's shapes, its height the building's own and
    /// not its collision top. Merged by block and by surface (<see cref="Build"/>). Two stages stand the one town: the town fight's (key "pyongyangtown", the place moved by
    /// -PY_TOWN_FIGHT.at) and the walls' (key "pyongyang", the place as it is). A night, a thaw or another town is other <see cref="Settings"/>, never another plan.
    /// </summary>
    public sealed class KoreaTown
    {
        /// <summary>One thing of the plan: its kind, its solids (from <see cref="First"/>, <see cref="Count"/> of them; -1 and 0: none) and its kind's numbers.</summary>
        public sealed class Item
        {
            public string Kind;
            public int First, Count;
            public double[] N;
        }

        /// <summary>What may change of the town and not its plan.</summary>
        public sealed class Settings
        {
            /// <summary>The houses' style and the gates', halls' and pavilions'. Their snow and their lit windows are set from <see cref="Snow"/> and <see cref="Lit"/>.</summary>
            public TownStyle House = TownStyle.House(), Palace = TownStyle.Palace();
            /// <summary>The snow lying (0: bare), the share of the windows lit, whether the stone lanterns burn.</summary>
            public double Snow = 0.45, Lit;
            public bool Lanterns = true;
            /// <summary>How far (m) from the fight a house is drawn in full, then across-the-street; past that a skyline. The gates, halls and pavilions keep their detail twice as far.</summary>
            public double Full = 30, Middle = 90;
            /// <summary>Past this far (m) a block throws no shadow.</summary>
            public double Shadows = 90;
            /// <summary>The blocks' size (m) near the fight, over the town and over the far town.</summary>
            public double Near = 20, Block = 40, Far = 90;
            /// <summary>The drawn-only town east of the walked streets.</summary>
            public bool FarTown = true;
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

        public readonly string Key;
        public readonly double Shift;
        public readonly IReadOnlyList<TownSolid> Solids;
        public readonly List<Item> Items = new List<Item>();
        public readonly KoreaGround Ground;
        /// <summary>The ground the fight and its cameras hold (Unity, half sizes about <see cref="FocusX"/>): details and blocks are sized by the distance from it.</summary>
        public readonly double FocusX, FocusHalfX, FocusHalfZ;

        private static readonly Dictionary<string, KoreaTown> Made = new Dictionary<string, KoreaTown>();

        /// <summary>Whether <paramref name="key"/>'s stage is this town.</summary>
        public static bool Has(string key) => key == "pyongyang" || key == "pyongyangtown";

        /// <summary>The town of a stage's key, made once; null for any other place.</summary>
        public static KoreaTown For(string key)
        {
            if (!Has(key)) return null;
            if (!Made.TryGetValue(key, out KoreaTown town)) Made[key] = town = new KoreaTown(key, new PyongyangTown(PyongyangTables.Load()));
            return town;
        }

        public KoreaTown(string key, PyongyangTown sim)
        {
            Key = key;
            bool fight = key == "pyongyangtown";
            Shift = fight ? sim.TownFightAt[0] : 0;
            Solids = TownSolid.Of(sim);
            if (Solids.Count != PyongyangKinds.Solids) throw new InvalidOperationException("Pyongyang has " + Solids.Count + " solids, its kinds name " + PyongyangKinds.Solids + " (rerun unity/Tools~/gen-pyongyang-town.mjs)");
            foreach (string line in PyongyangKinds.Rows.Split('\n'))
            {
                string[] parts = line.Trim().Split(' ');
                if (parts.Length < 3) continue;
                var item = new Item { Kind = parts[0], First = int.Parse(parts[1], CultureInfo.InvariantCulture), Count = int.Parse(parts[2], CultureInfo.InvariantCulture), N = new double[parts.Length - 3] };
                for (int k = 3; k < parts.Length; k++) item.N[k - 3] = double.Parse(parts[k], CultureInfo.InvariantCulture);
                Items.Add(item);
            }
            Ground = new KoreaGround(Solids, Shift);
            FocusX = fight ? 0 : -32; FocusHalfX = fight ? 14 : 38; FocusHalfZ = 9;
        }

        /// <summary>The kinds of solid that are no thing to draw: the ground itself, and the walks' invisible bounds at the edges of the place.</summary>
        public static bool Unseen(string kind) => kind == "field" || kind == "bound";

        /// <summary>The distance (m) from the fight's ground out to Unity's (x, z).</summary>
        public double Out(double x, double z)
        {
            double dx = Math.Max(0, Math.Abs(x - FocusX) - FocusHalfX), dz = Math.Max(0, Math.Abs(z) - FocusHalfZ);
            return Math.Sqrt(dx * dx + dz * dz);
        }

        // ---- the solids in Unity's frame (the place's (x, z) is (x - shift, -z); a solid's own u axis is local +x of Along, a building's front local +z of Front)

        private P3 At(TownSolid s, double y) => new P3(s.At[0] - Shift, y, -s.At[1]);
        private static double Degrees(TownSolid s) => (s.Yaw ?? 0) * 180 / Math.PI;
        private TownFrame Along(TownSolid s, double y) => new TownFrame(At(s, y), -Degrees(s));
        private TownFrame Front(TownSolid s, double y) => new TownFrame(At(s, y), 180 - Degrees(s));

        private double Lowest(TownFrame f, double w, double d)
        {
            double low = double.MaxValue;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++) { P3 p = f.P(i * w / 2, 0, j * d / 2); low = Math.Min(low, Ground.At(p.X, p.Z)); }
            return low;
        }

        /// <summary>The open country's trees (outside the walls), for the landscape's own tree models.</summary>
        public List<Planted> Trees()
        {
            var trees = new List<Planted>();
            foreach (Item item in Items)
                if (item.First >= 0 && Modelled(item))
                    trees.Add(new Planted { Pine = item.Kind == "pinetree", X = Solids[item.First].At[0] - Shift, Z = -Solids[item.First].At[1], High = item.N[1], Turn = item.N[2] * 47 % 360 });
            return trees;
        }

        /// <summary>Where the paper lanterns hang nearest the fight (Unity x, z), nearest first: the yard gates' and the temple's, for the few real lamps a night can have.</summary>
        public List<double[]> Lamps(int count)
        {
            var at = new List<double[]>();
            foreach (Item g in Items) if (g.Kind == "yardgate") at.Add(new[] { g.N[0] - Shift, -g.N[1] });
            foreach (double[] l in Lanterns) at.Add(new[] { l[0] - Shift, -l[1] });
            at.Sort((a, b) => Out(a[0], a[1]).CompareTo(Out(b[0], b[1])));
            return at.GetRange(0, Math.Min(count, at.Count));
        }

        private bool Modelled(Item item) => (item.Kind == "pinetree" || item.Kind == "baretree") && item.First >= 0 && Solids[item.First].At[0] < KoreaGround.WallX;

        /// <summary>How trodden (0..1) the ground is at Unity's (x, z): the streets, the lanes, the square, the road out of the gate and the strip before the wall: slush and frozen mud where the snow is worn.</summary>
        public double Trodden(double x, double z)
        {
            double px = x + Shift, pz = -z, most = 0, n = EnvNoiseAt(px, pz);
            foreach (Item i in _ways ??= Items.FindAll(k => k.Kind == "way" || k.Kind == "street" || k.Kind == "flags"))
            {
                double[] v = i.N;
                double d, half, strength;
                if (i.Kind == "way") { d = Segment(px, pz, v[0], v[1], v[2], v[3]); half = v[4]; strength = v[5]; }
                else { d = Math.Max(Math.Max(v[0] - px, px - v[1]), Math.Max(v[2] - pz, pz - v[3])) + 1; half = 1; strength = i.Kind == "flags" ? 0.55 : 0.45; }
                double soft = 0.6 + half * 0.35;
                most = Math.Max(most, strength * (1 - PlaceLandscape.Smooth((d + (n - 0.5) * soft * 1.6 - half + soft) / (2 * soft))));
            }
            // (the road out of the gate, bending as carts bend; and the ground the columns beat flat before the wall)
            if (px < 2 && px > -150)
            {
                double way = KoreaGround.GateZ + 6 * Math.Sin(px / 34) * Math.Min(1, -Math.Min(0, px) / 24);
                most = Math.Max(most, 0.85 * (1 - PlaceLandscape.Smooth((Math.Abs(pz - way) + (n - 0.5) * 2 - 1.2) / 2.4)));
                most = Math.Max(most, 0.6 * (1 - PlaceLandscape.Smooth((Math.Abs(pz) + (n - 0.5) * 7 - 6) / 6)) * PlaceLandscape.Smooth((px + 95) / 50));
            }
            return Math.Max(0, Math.Min(1, most));
        }

        private List<Item> _ways;
        private static double EnvNoiseAt(double x, double z) => 0.5 + 0.5 * (0.7 * PlaceRelief.Noise(x / 5.0, z / 5.0, 91) + 0.4 * PlaceRelief.Noise(x / 1.7, z / 1.7, 92));
        private static double Segment(double x, double z, double ax, double az, double bx, double bz)
        {
            double dx = bx - ax, dz = bz - az, t = Math.Max(0, Math.Min(1, ((x - ax) * dx + (z - az) * dz) / Math.Max(1e-9, dx * dx + dz * dz)));
            return Math.Sqrt((x - ax - t * dx) * (x - ax - t * dx) + (z - az - t * dz) * (z - az - t * dz));
        }

        /// <summary>
        /// Where the landscape's own hills, trees and rocks give way to this ground (1: wholly, 0: not at all): over the walked place, the far town and the river, fading over
        /// <paramref name="fade"/> m past their edges.
        /// </summary>
        public double Held(double x, double z, double fade = 70)
        {
            double px = x + Shift, pz = -z;
            double town = Math.Max(Math.Max(-150 - px, px - 312), Math.Max(-130 - pz, pz - 130)), river = Math.Max(120 - pz, pz - 610);
            return 1 - PlaceLandscape.Smooth(Math.Max(0, Math.Min(town, river)) / Math.Max(1e-6, fade));
        }

        // ---- the drawing

        /// <summary>The town in merged blocks. <paramref name="only"/>: one item alone (the tests').</summary>
        public List<Block> Build(Settings set = null, Item only = null)
        {
            set = set ?? new Settings();
            TownStyle house = set.House.Copy(), palace = set.Palace.Copy();
            house.Snow = palace.Snow = set.Snow; house.Lit = palace.Lit = set.Lit;
            var blocks = new Dictionary<string, Block>();

            Block On(double x, double z, bool far = false)
            {
                double d = Out(x, z);
                bool near = d < set.Full;
                double size = far ? set.Far : near ? set.Near : set.Block;
                int i = (int)Math.Floor(x / size), j = (int)Math.Floor(z / size);
                string name = (far ? "far town " : near ? "street " : "town ") + i + " " + j;
                if (blocks.TryGetValue(name, out Block block)) return block;
                double middle = Out((i + 0.5) * size, (j + 0.5) * size);
                return blocks[name] = new Block { Name = name, Low = !near, Cast = !far && middle < set.Shadows + size / 2 };
            }
            // (a landmark keeps its detail twice as far as a house)
            int Detail(double x, double z, bool landmark = false) { double d = Out(x, z) * (landmark ? 0.5 : 1); return d < set.Full ? 2 : d < set.Middle ? 1 : 0; }

            foreach (Item item in only != null ? new List<Item> { only } : Items) Draw(item);
            if (only == null) Accents();
            var made = new List<Block>();
            foreach (Block b in blocks.Values) if (b.Mesh.Vertices > 0) made.Add(b);
            return made;

            void Draw(Item item)
            {
                TownSolid s = item.First >= 0 ? Solids[item.First] : null, last = item.First >= 0 ? Solids[item.First + item.Count - 1] : null;
                double[] n = item.N;
                TownMesh Mesh(P3 p) => On(p.X, p.Z).Mesh;
                switch (item.Kind)
                {
                    case "rampart": Rampart(item); break;
                    case "gate":
                    {
                        TownSolid mid = Solids[item.First + 2];
                        double foot = mid.Bottom.Value - n[1] - n[2];
                        TownFrame f = Front(mid, foot);
                        GiwaKit.GateBlock(Mesh(f.At), f, n[0] + 2 * s.Size[0], mid.Size[1], mid.Top.Value - foot, n[0], n[1], n[2], palace, Detail(f.At.X, f.At.Z, true));
                        break;
                    }
                    case "passage": Flags(s.At[0] - s.Size[0] / 2, s.At[0] + s.Size[0] / 2, s.At[1] - s.Size[1] / 2, s.At[1] + s.Size[1] / 2, 0.02, 0); break;   // (under the arch no snow lies)
                    case "gatestair":
                    {
                        TownFrame f = Along(s, s.From.Value);
                        GiwaKit.Stairs(Mesh(f.At), f, s.Size[0], s.Size[1], (int)s.Steps.Value, s.Rise.Value, palace, Math.Max(1, Detail(f.At.X, f.At.Z)), 0.1, false);
                        break;
                    }
                    case "pavilion": Pavilion(item); break;
                    case "hall":
                    {
                        Terraced(item.First, item.Count - 1, true);
                        TownFrame f = Front(last, s.Top.Value);
                        TownStyle hall = palace.Copy();
                        if (n[0] == 0) { hall.Brackets = 1; hall.BracketHigh = 0.35; hall.Overhang = 1.3; hall.Ridge = 0.45; hall.Lift = 0.7; }
                        GiwaKit.Hall(Mesh(f.At), f, last.Size[0] - 0.3, last.Size[1] - 0.3, last.Top.Value - last.Bottom.Value - 2.2, hall, Detail(f.At.X, f.At.Z, true), item.First);
                        break;
                    }
                    case "terrace": Terraced(item.First, item.Count, true); break;
                    case "shop": case "hanok": case "thatch":
                    {
                        double floor = last.Bottom.Value + 1, w = last.Size[0], d = last.Size[1];
                        TownFrame f = Front(last, floor);
                        TownMesh m = Mesh(f.At);
                        int detail = Detail(f.At.X, f.At.Z);
                        if (item.Count > 1) Terraced(item.First, item.Count - 1, false);
                        double under = item.Count > 1 ? 0.05 : floor - Lowest(f, w, d) + 0.4;
                        if (item.Kind == "thatch") GiwaKit.Cottage(m, f, w, d, n[0], house, detail, (int)n[1], under);
                        else GiwaKit.House(m, f, w, d, n[0], house, detail, (int)n[1], item.Kind == "shop", under);
                        break;
                    }
                    case "yardwall": case "fieldwall":
                    {
                        double foot = s.Bottom.Value + 1, half = s.Size[0] / 2;
                        TownFrame f = Along(s, foot);
                        GiwaKit.YardWall(Mesh(f.At), f, -half, half, s.Size[1], n[0], foot - Lowest(f, s.Size[0], 0.6) + 0.4, house, Detail(f.At.X, f.At.Z), item.Kind == "fieldwall");
                        break;
                    }
                    case "terraceend":
                        for (int k = 0; k < item.Count; k++)
                        {
                            TownSolid e = Solids[item.First + k];
                            TownFrame f = Along(e, e.Bottom.Value + 0.5);
                            GiwaKit.Parapet(Mesh(f.At), f, -e.Size[0] / 2, e.Size[0] / 2, 0, 0, -e.Size[1] / 2, e.Size[1] / 2, 1.05, palace, Detail(f.At.X, f.At.Z, true));
                        }
                        break;
                    case "pagoda": { TownFrame f = Front(s, s.Bottom.Value + 1); GiwaKit.Pagoda(Mesh(f.At), f, (int)n[0], n[1], palace); break; }
                    case "lantern": { TownFrame f = Front(s, s.Bottom.Value + 0.5); GiwaKit.Lantern(Mesh(f.At), f, n[0], palace, Detail(f.At.X, f.At.Z, true), set.Lanterns); break; }
                    case "jars":
                    {
                        TownFrame f = Front(s, s.Top.Value);
                        int detail = Detail(f.At.X, f.At.Z);
                        GiwaKit.Terrace(Mesh(f.At), f, s.Size[0], s.Size[1], s.Top.Value - Lowest(f, s.Size[0], s.Size[1]) + 0.3, house, Math.Min(1, detail));
                        GiwaKit.Jars(Mesh(f.At), f, (int)n[0], house, detail, (int)n[1]);
                        break;
                    }
                    case "pinetree": case "baretree": case "oaktree":
                    {
                        if (Modelled(item)) break;   // (Trees(): the landscape's own models)
                        double x = (s != null ? s.At[0] : n[3]) - Shift, z = -(s != null ? s.At[1] : n[4]);
                        var foot = new P3(x, Ground.At(x, z), z);
                        int detail = Detail(x, z), seed = (int)Math.Abs(n[2]);
                        // (the oaks keep their rust leaves through the winter, and of the yards' other trees one in three is a maple still in its own)
                        if (item.Kind == "pinetree") GiwaKit.SnowPine(Mesh(foot), foot, n[1], house, detail, seed);
                        else GiwaKit.RustTree(Mesh(foot), foot, n[1], house, detail, seed, item.Kind == "oaktree" || TownMesh.Hash(seed, 1, 7) < 0.34 ? 1 : 0, Ground.At);
                        break;
                    }
                    case "rock":
                    {
                        double x = (s != null ? s.At[0] : n[4]) - Shift, z = -(s != null ? s.At[1] : n[5]);
                        // (a tor's blocks stand one on another: such a stone keeps the plan's own height, on the block under it)
                        double ground = Lowest(new TownFrame(new P3(x, 0, z), 0), n[1] * 0.7, n[1] * 0.7);
                        var foot = new P3(x, n[0] > ground + 0.5 ? n[0] : ground, z);
                        GiwaKit.Rock(Mesh(foot), foot, n[1], n[2], house, Detail(x, z), (int)Math.Abs(n[3]));
                        break;
                    }
                    case "barricade":
                    {
                        // (the sim's block is as long as the stretch and its own thickness)
                        TownFrame f = Along(s, 0);
                        double half = (s.Size[0] - s.Size[1]) / 2 + 0.3;
                        int pieces = Math.Max(1, (int)Math.Round(2 * half / 20));
                        for (int k = 0; k < pieces; k++)
                        {
                            double a = -half + 2 * half * k / pieces, b = -half + 2 * half * (k + 1) / pieces;
                            P3 mid = f.P((a + b) / 2, 0, 0);
                            GiwaKit.Barricade(Mesh(mid), f, a, b, x => { P3 p = f.P(x, 0, 0); return Ground.At(p.X, p.Z); }, house, Detail(mid.X, mid.Z), item.First + k);
                        }
                        break;
                    }
                    case "barricadegate":
                    {
                        P3 a = At(s, s.Bottom.Value + 1), b = At(last, last.Bottom.Value + 1);
                        TownMesh m = Mesh(a);
                        foreach (P3 p in new[] { a, b }) m.Pole("log", p - P3.Up * 0.4, p + P3.Up * (n[1] + 0.5), 0.25, 0.22, 8, true);
                        P3 way = (b - a).Unit;
                        m.Pole("log", a - way * 0.5 + P3.Up * (n[1] + 0.1), b + way * 0.5 + P3.Up * (n[1] + 0.1), 0.18, 0.18, 7, true);
                        // (its two leaves of planks standing open)
                        var f = new TownFrame(P3.Lerp(a, b, 0.5), -Math.Atan2(way.Z, way.X) * 180 / Math.PI);
                        foreach (int side in new[] { -1, 1 }) m.Box(house.Plank, f.Child(side * n[0] / 2, 0, 0, side * 78), side > 0 ? -n[0] / 2 : 0, side > 0 ? 0 : n[0] / 2, 0.1, n[1] - 0.2, -0.06, 0.06, 0.7);
                        break;
                    }
                    case "watchstand": { TownFrame f = Front(s, s.Bottom.Value + 1); GiwaKit.WatchStand(Mesh(f.At), f, s.Size[0] - 0.2, s.Top.Value - s.Bottom.Value - 2, house); break; }
                    case "ruin":
                    {
                        // (a burnt farm: its stone base, charred posts and a fallen beam)
                        double foot = s.Bottom.Value + 2;
                        TownFrame f = Front(s, foot + 0.7);
                        TownMesh m = Mesh(f.At);
                        GiwaKit.Terrace(m, f, s.Size[0], s.Size[1], f.At.Y - Lowest(f, s.Size[0], s.Size[1]) + 0.4, house, 1, "rubble");
                        for (int k = 0; k < 7; k++)
                        {
                            double x = s.Size[0] * (0.42 - 0.28 * (k % 4)), z = s.Size[1] * (k < 4 ? 0.4 : -0.4);
                            m.Pole("charred", f.P(x, -0.1, z), f.P(x + 0.2, 0.9 + 2.0 * TownMesh.Hash(k, 3, 9), z), 0.14, 0.1, 6, true);
                        }
                        m.Pole("charred", f.P(-s.Size[0] * 0.4, 0.15, -1), f.P(s.Size[0] * 0.25, 1.9, 0.8), 0.12, 0.1, 6, true);
                        break;
                    }
                    case "stele":
                    {
                        TownFrame f = Front(s, s.Bottom.Value + 1);
                        TownMesh m = Mesh(f.At);
                        m.Lump("boulder", f.P(0, 0.2, 0), new P3(1.0, 0.45, 1.25), f.Yaw, 0.08, 2, 77, 0.8, 14, 5, house.White, set.Snow);
                        m.Box(house.Stone, f, -0.46, 0.46, 0.45, 2.75, -0.14, 0.14, 0.7);
                        m.Box(house.Coping, f, -0.6, 0.6, 2.7, 3.0, -0.24, 0.24, 0.9, true);
                        if (set.Snow > 0.1) m.Box(house.White, f, -0.56, 0.52, 3.0, 3.0 + 0.12 * set.Snow, -0.2, 0.22);
                        break;
                    }
                    case "yardgate":
                    {
                        var f = new TownFrame(new P3(n[0] - Shift, n[3], -n[1]), 180 - n[2] * 180 / Math.PI);
                        GiwaKit.YardGate(Mesh(f.At), f, n[4], n[5], n[4] > 3 ? palace : house, Detail(f.At.X, f.At.Z));
                        break;
                    }
                    case "bell":
                    {
                        var top = new P3(n[0] - Shift, n[2], -n[1]);
                        TownMesh m = Mesh(top);
                        m.Pole("bronze", top - P3.Up * n[3], top - P3.Up * (n[3] * 0.25), n[3] * 0.33, n[3] * 0.29, 14);
                        m.Pole("bronze", top - P3.Up * (n[3] * 0.25), top, n[3] * 0.29, n[3] * 0.08, 14, true);
                        break;
                    }
                    case "flags": Flags(n[0], n[1], n[2], n[3], 0.03, set.Snow); break;
                    case "farhouse": case "farhall":
                    {
                        if (!set.FarTown) break;
                        double x = n[0] - Shift, z = -n[1];
                        var f = new TownFrame(new P3(x, Ground.At(x, z), z), 180 - n[4] * 180 / Math.PI);
                        TownMesh m = On(x, z, true).Mesh;
                        double under = f.At.Y - Lowest(f, n[2], n[3]) + 0.5;
                        if (item.Kind == "farhall") { GiwaKit.Terrace(m, f.Child(0, n[5], 0), n[2] + 4, n[3] + 4, n[5] + under + 0.5, palace, 0); GiwaKit.House(m, f.Child(0, n[5], 0), n[2], n[3], n[6], palace, 0, 3, false, 0); }
                        else if (n[5] > 0) GiwaKit.Cottage(m, f, n[2], n[3], n[6], house, 0, 3, under);
                        else GiwaKit.House(m, f, n[2], n[3], n[6] + 0.4, house, 0, 3, false, under);
                        break;
                    }
                }
            }

            // a run of the city's wall: each of its solids' pairs (the parapet's block and the walk behind it) in lengths of about 5 m, then the walls closing its ends
            void Rampart(Item item)
            {
                int segments = (int)item.N[0];
                for (int k = 0; k < segments; k++)
                {
                    TownSolid face = Solids[item.First + 2 * k], walk = Solids[item.First + 2 * k + 1];
                    TownFrame f = Along(face, 0);
                    P3 out_ = At(face, 0) - At(walk, 0);
                    bool flip = P3.Dot(f.Way(0, 0, 1), out_) < 0;
                    if (flip) f = Front(face, 0);
                    double from = walk.Kind == "ramp" ? walk.From.Value : walk.Top.Value, to = walk.Kind == "ramp" ? walk.To.Value : walk.Top.Value;
                    if (flip) { double t = from; from = to; to = t; }
                    double half = walk.Size[0] / 2, outer = face.Size[1] / 2;
                    // (the sim's block is the parapet's 0.6 m and the batter before it, 0.3 m: the face's foot on the block's outer edge)
                    var section = new GiwaKit.WallSection { Outer = outer, Batter = 0.3, Thick = face.Size[1] - 0.3, Parapet = 1.1, Walk = walk.Size[1] };
                    int pieces = Math.Max(1, (int)Math.Round(2 * half / 5));
                    for (int p = 0; p < pieces; p++)
                    {
                        double a = -half + 2 * half * p / pieces, b = -half + 2 * half * (p + 1) / pieces, back = -outer - walk.Size[1];
                        double Y(double x) => from + (to - from) * (x + half) / (2 * half);
                        double G(double x, double z) { P3 q = f.P(x, 0, z); return Ground.At(q.X, q.Z); }
                        P3 mid = f.P((a + b) / 2, 0, 0);
                        bool far = mid.X + Shift > 150;
                        double drift = 0.55 * PlaceLandscape.Smooth((Out(mid.X, mid.Z) - 8) / 18);   // (none on the fought ground)
                        GiwaKit.CityWall(On(mid.X, mid.Z, far).Mesh, f, a, b, G(a, outer + 0.3), G(b, outer + 0.3), Y(a), Y(b), G(a, back - 0.6), G(b, back - 0.6), section, palace, far ? 0 : Detail(mid.X, mid.Z), drift);
                    }
                }
                for (int k = 2 * segments; k < item.Count; k++)
                {
                    TownSolid end = Solids[item.First + k];
                    double top = end.Top.Value - 3, half = end.Size[0] / 2 - 0.45;   // (within the wall's own body: the sim's block stands half a metre out of its face)
                    TownFrame f = Along(end, top);
                    TownMesh m = On(f.At.X, f.At.Z).Mesh;
                    m.Box(palace.Stone, f, -half, half, end.Bottom.Value - top, 0.9, -end.Size[1] / 2, end.Size[1] / 2, 0.6);
                    GiwaKit.Cap(m, f, -half, half, 0.9, 0.9, end.Size[1] / 2 + 0.1, 0.17, palace, 1, palace.Coping, true);
                }
            }

            // a terrace and the flights up to it, with a balustrade round a high one's edge, open at its stairs
            void Terraced(int first, int count, bool rails)
            {
                TownSolid slab = Solids[first];
                double w = slab.Size[0], d = slab.Size[1], top = slab.Top.Value;
                TownFrame f = Front(slab, top);
                int detail = Detail(f.At.X, f.At.Z, rails);
                double under = top - Lowest(f, w + 0.4, d + 0.4) + 0.4;
                GiwaKit.Terrace(On(f.At.X, f.At.Z).Mesh, f, w, d, under, palace, Math.Min(detail, w * d > 160 ? 1 : 2), under > 2.5 ? "citystone" : null);
                var gaps = new List<double[]>();
                for (int k = 1; k < count; k++)
                {
                    TownSolid s = Solids[first + k];
                    TownFrame g = Along(s, s.From.Value);
                    TownMesh m = On(g.At.X, g.At.Z).Mesh;
                    double run = s.Size[0], wide = s.Size[1], high = s.Steps.Value * s.Rise.Value;
                    GiwaKit.Stairs(m, g, run, wide, (int)s.Steps.Value, s.Rise.Value, palace, detail, s.From.Value - Lowest(g, run, wide) + 0.4);
                    // (which side it climbs to, and where along it, in the terrace's own frame)
                    P3 rel = g.At - f.At, x = f.Way(1, 0, 0), z = f.Way(0, 0, 1);
                    double u = P3.Dot(rel, x), v = P3.Dot(rel, z);
                    gaps.Add(Math.Abs(v) / d > Math.Abs(u) / w ? new[] { v > 0 ? 0 : 2, u, wide / 2 + 0.3 } : new[] { u > 0 ? 1.0 : 3, v, wide / 2 + 0.3 });
                    if (rails && high > 1.5)
                        foreach (int side in new[] { -1, 1 })
                            GiwaKit.Balustrade(m, g.P(-run / 2, 0.1, side * (wide / 2 + 0.12)), g.P(run / 2, high + 0.1, side * (wide / 2 + 0.12)), palace, detail);
                }
                if (!rails || top - (Lowest(f, w + 1, d + 1)) < 0.9) return;
                TownMesh on = On(f.At.X, f.At.Z).Mesh;
                P3 C(int side, double t) { double e = 0.22; return side == 0 ? f.P(t, 0, d / 2 - e) : side == 2 ? f.P(t, 0, -d / 2 + e) : side == 1 ? f.P(w / 2 - e, 0, t) : f.P(-w / 2 + e, 0, t); }
                for (int side = 0; side < 4; side++)
                {
                    double half = (side % 2 == 0 ? w : d) / 2 - 0.22, at = -half;
                    var cuts = gaps.FindAll(g => (int)g[0] == side);
                    cuts.Sort((p, q) => p[1].CompareTo(q[1]));
                    foreach (double[] g in cuts) { GiwaKit.Balustrade(on, C(side, at), C(side, g[1] - g[2]), palace, detail); at = g[1] + g[2]; }
                    GiwaKit.Balustrade(on, C(side, at), C(side, half), palace, detail);
                }
            }

            void Pavilion(Item item)
            {
                double[] n = item.N;
                int steps = (int)n[1];
                if (steps > 0) Terraced(item.First, steps, true);
                double x = 0, z = 0;
                int count = item.Count - steps;
                for (int k = 0; k < count; k++) { TownSolid p = Solids[item.First + steps + k]; x += p.At[0]; z += p.At[1]; }
                double foot = Solids[item.First + steps].Top.Value - n[5];
                var f = new TownFrame(new P3(x / count - Shift, foot, -z / count), 180 - n[0] * 180 / Math.PI);
                P3 right = f.Way(1, 0, 0), front = f.Way(0, 0, 1);
                var posts = new List<double[]>();
                for (int k = 0; k < count; k++) { P3 p = At(Solids[item.First + steps + k], foot) - f.At; posts.Add(new[] { P3.Dot(p, right), P3.Dot(p, front) }); }
                TownStyle style = palace;
                if (n[3] < 6.5) { style = palace.Copy(); style.Overhang = 1.35; style.Lift = 0.75; style.Ridge = 0.45; style.Brackets = 2; style.BracketHigh = 0.42; }
                GiwaKit.Pavilion(On(f.At.X, f.At.Z).Mesh, f, n[3], n[4], n[5], n[2] > 0 ? new[] { n[6], n[7], n[8] } : null, style, Detail(f.At.X, f.At.Z, true), posts, item.First);
            }

            // flagstones, the place's x0..x1 by z0..z1: each its own size, worn at its corners, some under the snow
            void Flags(double x0, double x1, double z0, double z1, double lift, double snow)
            {
                int row = 0;
                for (double z = z0; z < z1 - 0.3; z += 0.86, row++)
                    for (double x = x0 + (row % 2) * 0.55; x < x1 - 0.3; x += 1.16)
                    {
                        double ux = x + 0.55 - Shift, uz = -(z + 0.42), h = TownMesh.Hash((int)Math.Floor(x * 3), row, 15);
                        if (Out(ux, uz) > set.Middle || TownMesh.Broken(ux, uz, 2.6, 18) < snow * 0.85) continue;
                        double ex = Math.Min(1.1, x1 - x), ez = Math.Min(0.8, z1 - z), y = lift + 0.02 * h;
                        P3 C(double a, double b) { double cx = x + a * ex - Shift, cz = -(z + b * ez); return new P3(cx, Ground.At(cx, cz) + y, cz); }
                        On(ux, uz).Mesh.Quad(palace.Coping, C(0.03, 0.02 + 0.05 * h), C(0.98 - 0.05 * h, 0.03), C(0.97, 0.97), C(0.02 + 0.04 * h, 0.96), P3.Up, 0.75 + 0.2 * h, 0.8 + 0.2 * h, x, z);
                    }
            }

            // what the plan does not have, off the fighting floors: lit stone lanterns either side of the gates' ways, and a few rust-red trees where the streets open
            void Accents()
            {
                foreach (double[] p in Lanterns)
                {
                    double x = p[0] - Shift, z = -p[1];
                    GiwaKit.Lantern(On(x, z).Mesh, new TownFrame(new P3(x, Ground.At(x, z), z), 0), 2.1, palace, Detail(x, z, true), set.Lanterns);
                }
                foreach (double[] p in Maples)
                {
                    double x = p[0] - Shift, z = -p[1];
                    GiwaKit.RustTree(On(x, z).Mesh, new P3(x, Ground.At(x, z), z), p[2], house, Detail(x, z), (int)(p[0] * 3 + p[1] + 500), 1, Ground.At);
                }
            }
        }

        /// <summary>Stone lanterns beside the ways (the place's x, z): the west gate's two sides, the temple's gate and its stair, the governor's gate.</summary>
        public static readonly double[][] Lanterns =
        {
            new double[] { -6.5, -55.2 }, new double[] { -6.5, -44.8 }, new double[] { 12.5, -55.2 }, new double[] { 12.5, -44.8 }, new double[] { 63.4, -66.5 }, new double[] { 70.6, -66.5 },
            new double[] { 62.6, -78 }, new double[] { 71.4, -78 }, new double[] { 104.2, -47 }, new double[] { 113.8, -47 },
        };

        /// <summary>Maples still in their rust leaves (the place's x, z, and height, m).</summary>
        public static readonly double[][] Maples =
        {
            new double[] { -13, -61, 7.5 }, new double[] { -16, -38, 6 }, new double[] { 58.5, -70, 7 }, new double[] { 76, -73, 6.5 }, new double[] { 46, -92, 7.5 }, new double[] { 34, -104, 6.5 },
        };
    }
}
