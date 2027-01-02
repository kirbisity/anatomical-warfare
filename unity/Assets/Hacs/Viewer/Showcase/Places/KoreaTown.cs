using System;
using System.Collections.Generic;
using Hacs.Content;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The walled town of Pyongyang, 1593, drawn from the sim's own solids (pure: no Unity). The sim's list (PyongyangTown.Solids()) is what men walk on and are stopped by;
    /// PyongyangKinds names each of its 931 solids from the live plan; here each is drawn where the sim has it, by GiwaKit's shapes, its height the building's own and
    /// not its collision top. Merged by block and by surface (<see cref="Build"/>). Two stages stand the one town: the town fight's (key "pyongyangtown", the place moved by
    /// -PY_TOWN_FIGHT.at) and the walls' (key "pyongyang", the place as it is). A night, a thaw or another town is other <see cref="Settings"/>, never another plan.
    /// </summary>
    public sealed class KoreaTown : TownPlan
    {
        public readonly KoreaGround Ground;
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
            : base(key, key == "pyongyangtown" ? sim.TownFightAt[0] : 0, TownSolid.Of(sim), PyongyangKinds.Rows, PyongyangKinds.Solids, "gen-pyongyang-town.mjs")
        {
            bool fight = key == "pyongyangtown";
            Ground = new KoreaGround(Solids, Shift);
            FocusX = fight ? 0 : -32; FocusHalfX = fight ? 14 : 38; FocusHalfZ = 9;
        }

        /// <summary>The kinds of solid that are no thing to draw: the ground itself, and the walks' invisible bounds at the edges of the place.</summary>
        public static bool Unseen(string kind) => kind == "field" || kind == "bound";

        public override double GroundAt(double x, double z) => Ground.At(x, z);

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
                else { d = Math.Max(Math.Max(v[0] - px, px - v[1]), Math.Max(v[2] - pz, pz - v[3])) + 1; half = 1; strength = i.Kind == "flags" ? 0.7 : 0.8; }
                double soft = 0.6 + half * 0.35;
                most = Math.Max(most, strength * (1 - PlaceLandscape.Smooth((d + (n - 0.5) * soft * 1.6 - half + soft) / (2 * soft))));
            }
            // (the road out of the gate, bending as carts bend; and, faintly, the ground the columns beat flat before the wall: fallen snow, or no man's track shows in it)
            if (px < 2 && px > -150)
            {
                double way = KoreaGround.GateZ + 6 * Math.Sin(px / 34) * Math.Min(1, -Math.Min(0, px) / 24);
                most = Math.Max(most, 0.85 * (1 - PlaceLandscape.Smooth((Math.Abs(pz - way) + (n - 0.5) * 2 - 1.2) / 2.4)));
                most = Math.Max(most, 0.2 * (1 - PlaceLandscape.Smooth((Math.Abs(pz) + (n - 0.5) * 7 - 6) / 6)) * PlaceLandscape.Smooth((px + 95) / 50));
            }
            // (final: the snow is not one sheet. Where it is trodden the wear is broken, ruts and hoof churn; off the ways, patches men and horses have crossed)
            // (pass 3: clean snow is the ground; the wear is lanes where men and carts go, soft at their edges, never the whole street: all worn, it read as wet gravel)
            double lane = 0.5 + 0.5 * PlaceRelief.Noise(px / 7.0, pz / 7.0, 93);
            most *= 0.75 * PlaceLandscape.Smooth((lane - 0.42) / 0.3);
            // (12-25: a story's own paths, from a gate to a door: narrow and whole, for a few men went the same way, one behind the other)
            if (Settings.Paths != null)
                foreach (double[] v in Settings.Paths)
                {
                    double d = Segment(px, pz, v[0], v[1], v[2], v[3]), soft = 0.35;
                    if (d > v[4] + 1) continue;
                    most = Math.Max(most, v[5] * (1 - PlaceLandscape.Smooth((d + (n - 0.5) * 0.5 - v[4] + soft) / (2 * soft))));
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
        public override List<Block> Build(Settings set = null, Item only = null)
        {
            set = set ?? new Settings();
            Walked = only == null ? set.Walk : null;
            TownStyle house = set.House.Copy(), palace = set.Palace.Copy();
            house.Snow = palace.Snow = set.Snow; house.Lit = palace.Lit = set.Lit;
            house.RoofSnow = palace.RoofSnow = 1.8;   // (pass 3: the roofs mostly white, their ridges showing through: the references')
            var merge = new Merge(this, set);
            Block On(double x, double z, bool far = false) => merge.On(x, z, far);
            int Detail(double x, double z, bool landmark = false) => merge.Detail(x, z, landmark);

            foreach (Item item in only != null ? new List<Item> { only } : Items)
            {
                if (set.Leave != null && item.First >= 0 && set.Leave(Solids[item.First])) continue;
                Draw(item);
            }
            if (only == null) Accents();
            return merge.Blocks();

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
                        GiwaKit.Terrace(m, f, s.Size[0], s.Size[1], f.At.Y - Lowest(f, s.Size[0], s.Size[1]) + 0.4, house, 1, house.Rubble);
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
                        double drift = 0.13 + 0.42 * PlaceLandscape.Smooth((Out(mid.X, mid.Z) - 8) / 18);   // (12-24: low at the fought ground, a hand's height half a metre out; it was none)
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

            // a banner on its pole: a tall narrow one hung from an arm at the top, or a pennon, the cloth blown a little off the pole's line
            void Banner(double x, double z, double high, int kind, int seed)
            {
                if (Out(x, z) > 2 * set.Middle) return;
                var foot = new P3(x, Ground.At(x, z), z);
                TownMesh m = On(x, z).Mesh;
                P3 top = foot + P3.Up * high;
                m.Pole("log", foot - P3.Up * 0.3, top, 0.05, 0.03, 5, true);
                double yaw = 0.35 + 0.9 * (TownMesh.Hash(seed, 3, 5) - 0.5);
                P3 way = new P3(Math.Cos(yaw), 0, Math.Sin(yaw)), side = new P3(-way.Z, 0, way.X);
                string cloth = set.Sooted ? (kind == 0 ? "sootcloth" : "sootred") : kind == 0 ? "sailcloth" : "ordercloth";
                // (after the fire, by the seed: one in three torn off short, its end in tatters; one in five burnt up to a rag under the arm, the hem black)
                double fate = set.Sooted ? TownMesh.Hash(seed, 7, 41) : 1;
                if (kind < 2)
                {
                    double w = 0.72, h = high * 0.6;
                    m.Pole("log", top - P3.Up * 0.1, top - P3.Up * 0.1 + way * (w + 0.06), 0.02, 0.02, 4);
                    // (burnt or torn it stays drawn as below: a hung cloth is a whole one)
                    if (TownMesh.ClothFlags && fate >= 0.53) { m.Flags.Add(new TownMesh.Hung { Top = top - P3.Up * 0.12, Out = way, W = w, H = h, Bar = true, Field = cloth, Stuff = "silk" }); return; }
                    P3 a = top - P3.Up * 0.12, b = a + way * w;
                    P3 a1 = a - P3.Up * (h / 2), b1 = b - P3.Up * (h / 2) + side * 0.16, a2 = a - P3.Up * h, b2 = b - P3.Up * h + side * 0.05 - way * 0.06;
                    if (fate < 0.2)
                    {
                        // (burnt: a rag a fifth of its length, eaten higher at the free edge, and a black hem)
                        P3 r0 = a - P3.Up * (h * 0.24), r1 = a + way * (w * 0.55) - P3.Up * (h * 0.17) + side * 0.04, r2 = b - P3.Up * (h * 0.08) + side * 0.05;
                        m.Quad(cloth, r0, r1, a + way * (w * 0.55), a, side);
                        m.Quad(cloth, r1, r2, b, a + way * (w * 0.55), side);
                        m.Quad("charred", r0 - P3.Up * 0.05, r1 - P3.Up * 0.06, r1, r0, side);
                        m.Quad("charred", r1 - P3.Up * 0.06, r2 - P3.Up * 0.04, r2, r1, side);
                    }
                    else if (fate < 0.53)
                    {
                        // (torn: the upper half whole, then three tatters of unlike length)
                        m.Quad(cloth, a1, b1, b, a, side);
                        for (int t = 0; t < 3; t++)
                        {
                            double u0 = t / 3.0 + 0.02, u1 = (t + 1) / 3.0 - 0.02, len = h * (0.08 + 0.3 * TownMesh.Hash(seed, t, 43));
                            P3 p0 = a1 + (b1 - a1) * u0, p1 = a1 + (b1 - a1) * u1, tip = (p0 + p1) * 0.5 - P3.Up * len + side * (0.1 * (TownMesh.Hash(seed, t, 44) - 0.3));
                            m.Tri(cloth, p0, tip, p1, side);
                        }
                    }
                    else
                    {
                        m.Quad(cloth, a1, b1, b, a, side);
                        m.Quad(cloth, a2, b2, b1, a1, side);
                    }
                }
                else
                {
                    if (TownMesh.ClothFlags) { m.Flags.Add(new TownMesh.Hung { Top = top - P3.Up * 0.1, Out = way, W = 1.5, H = 0.9, Taper = 0.94, Field = cloth, Stuff = "silk" }); return; }
                    P3 a = top - P3.Up * 0.1, b = top - P3.Up * 1.0, tip = top - P3.Up * 0.75 + way * 1.5 + side * 0.2;
                    m.Quad(cloth, b, tip, tip, a, side);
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
                // (final: the siege's own. Banners on the wall either side of the gate and over the camps, an iron basket of fire on its stand where a brazier burns)
                for (int k = 0; k < Banners.Length; k++) Banner(Banners[k][0] - Shift, -Banners[k][1], Banners[k][2], (int)Banners[k][3], k);
                foreach (double[] p in Siege)
                {
                    if (p[4] < 0.5 || p[2] > 4) continue;   // (a brazier's stand; a burning house has none)
                    double x = p[0] - Shift, z = -p[1], g = Ground.At(x, z);
                    TownMesh m = On(x, z).Mesh;
                    for (int leg = 0; leg < 3; leg++)
                    {
                        double a = leg * 2.094 + 0.4;
                        m.Pole("charred", new P3(x + 0.34 * Math.Cos(a), g - 0.05, z + 0.34 * Math.Sin(a)), new P3(x - 0.1 * Math.Cos(a), g + p[4] - 0.12, z - 0.1 * Math.Sin(a)), 0.03, 0.025, 4);
                    }
                    m.Pole("charred", new P3(x, g + p[4] - 0.3, z), new P3(x, g + p[4], z), 0.13, 0.26, 8, true);
                }
                foreach (double[] p in Maples)
                {
                    double x = p[0] - Shift, z = -p[1];
                    GiwaKit.RustTree(On(x, z).Mesh, new P3(x, Ground.At(x, z), z), p[2], house, Detail(x, z), (int)(p[0] * 3 + p[1] + 500), 1, Ground.At);
                }
            }
        }

        /// <summary>
        /// The siege (the place's x, z; a blaze's size in torches, 0 none; its smoke column's, 0 none; how high the fire stands, m: a brazier's basket):
        /// quarters burning in the town, the besiegers' camp fires west of the wall and their smoke further off, braziers on the wall's walk by the gate.
        /// </summary>
        public static readonly double[][] Siege =
        {
            new double[] { 178, -48, 14, 6, 3 }, new double[] { 236, -128, 16, 8, 3 }, new double[] { 150, 72, 12, 5, 3 }, new double[] { 305, 24, 18, 9, 3 },
            new double[] { -62, -28, 1.6, 0.8, 0 }, new double[] { -80, 16, 1.6, 0.8, 0 }, new double[] { -150, -20, 0, 3.5, 0 }, new double[] { -195, 70, 0, 3.5, 0 },
            new double[] { 3.3, -64.5, 1.3, 0, 1.2 }, new double[] { 3.3, -35.5, 1.3, 0, 1.2 },
        };

        /// <summary>Banners (the place's x, z; the pole's height, m; 0 a tall white one, 1 a tall red, 2 a red pennon): the defenders' on the wall, the besiegers' at their fires.</summary>
        public static readonly double[][] Banners =
        {
            new double[] { 3.4, -69, 4.6, 0 }, new double[] { 3.4, -74, 4.2, 1 }, new double[] { 3.4, -82, 4.6, 0 }, new double[] { 3.4, -31, 4.6, 0 }, new double[] { 3.4, -26, 4.2, 1 }, new double[] { 3.4, -18, 4.6, 0 },
            new double[] { 3.4, 16, 4.4, 0 }, new double[] { 3.4, 24, 4.2, 1 }, new double[] { 3.4, 40, 4.6, 0 }, new double[] { 3.4, 62, 4.4, 0 },
            new double[] { -64, -31, 4.2, 2 }, new double[] { -59.5, -26, 3.6, 2 }, new double[] { -82, 19, 4.2, 2 }, new double[] { -78, 13, 3.6, 2 }, new double[] { -66, -24, 5, 1 },
        };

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
