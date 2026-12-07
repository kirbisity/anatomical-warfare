// src/physics/press.js (slices C3a, C7.4a): the press of a crowd (WORLD.press): men in body contact carry force from one to the next.
// Module state: none in the source. Its state is the engine's (E1, one C# type per JS kind): `fighter.press` is Engine.FighterPress,
// `world.press` Engine.WorldPress with its Engine.Pair entries (C3a's seam types PressRecord, PressContact, PressContacts and the
// IPressFighter/IPressWorld/IPressBody seams gave way to them in C7.4a, when the step's Press phase came to run on the World).
// Config is passed in (`tables.Config`), as C3a had it.
using System;
using System.Collections.Generic;

using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Press
    {
        /// <summary>press.js:21 `pressRecord()`: a fresh press record (one per fighter, reused).</summary>
        public static FighterPress PressRecord() => new FighterPress { Load = 0, Count = 0, Others = new List<Fighter>(), Nx = new List<double>(), Nz = new List<double>(), Fx = 0, Fz = 0, Tx = 0, Tz = 0, Dx = 0, Dz = 0, Knock = 0 };

        /// <summary>press.js:26 the step's contacts, kept on the world and filled by recordContact (cleared by solvePress once read).</summary>
        private static WorldPress ContactsOf(World world)
        {
            if (world.Press == null)
            {
                world.Press = new WorldPress { Pairs = new OrderedMap<double, Pair>(), ListValue = new List<Pair>() };
                world.JsSet("press"); // press.js:27 `??=`, the key's first write
            }
            return world.Press;
        }

        /// <summary>
        /// press.js:35. Two bodies touching this substep (pushApart's deepest body touch), `normal` the unit from the second to the first.
        /// Each pair is kept once a step, at its deepest.
        /// </summary>
        public static void RecordContact(World world, Fighter first, Fighter second, double[] normal, double depth)
        {
            WorldPress press = ContactsOf(world);
            Fighter low = first.Id < second.Id ? first : second;
            Fighter high = low == first ? second : first;
            double key = (double)low.Id * 65536 + high.Id;
            double level = JsMath.Hypot(normal[0], normal[2]);
            if (level < 1e-6) return;
            // (Stored from the lower id to the higher.)
            double sign = first == low ? -1 : 1;
            if (press.Pairs.TryGetValue(key, out Pair known))
            {
                if (depth <= known.Depth) return;
                known.Depth = depth;
                known.Nx = (sign * normal[0]) / level;
                known.Nz = (sign * normal[2]) / level;
                return;
            }
            var entry = new Pair { A = low, B = high, Nx = (sign * normal[0]) / level, Nz = (sign * normal[2]) / level, Depth = depth };
            press.Pairs[key] = entry;
            press.ListValue.Add(entry);
        }

        /// <summary>press.js:58. Whether a man takes part in a press: on his feet, on the ground (not a rider, not crawling, not in the air).</summary>
        private static bool Standing(Fighter fighter) => fighter.State == "up" && fighter.Mount == null && fighter.Crawling != true && fighter.Air != true && fighter.Dormant != true;

        // JS `!x` on a number: 0, -0 and NaN are falsy.
        private static bool Falsy(double x) => x == 0 || double.IsNaN(x);

        private static void SlopeOfInto(Fighter fighter, out double sx, out double sz)
        {
            double[] slope = fighter.GroundSlope;
            sx = slope == null ? 0 : slope[0];
            sz = slope == null ? 0 : slope[1];
        }

        /// <summary>press.js:63. The floor's slope under him: rise per metre along x and z (0 off terrain). A new array when he has none (the source shares one: never written).</summary>
        public static double[] SlopeOf(Fighter fighter) => fighter.GroundSlope ?? new double[] { 0, 0 };

        /// <summary>press.js:69. The grip of his feet (N): the ground's on his weight (μ m g cos θ on a slope), as strong as his legs (`footing`, checkBalance's).</summary>
        public static double GripOf(Config config, Fighter fighter, double footing)
        {
            SlopeOfInto(fighter, out double sx, out double sz);
            return fighter.Body.MassKg.Value * config.World.Gravity * config.World.Crash.Brace.Grip * footing / JsMath.Sqrt(1 + sx * sx + sz * sz);
        }

        /// <summary>press.js:75. The slope's fall along the level unit (ux, uz) under him: sin θ that way (+ where it runs downhill, 0 off terrain).</summary>
        public static double SlopeFall(Fighter fighter, double ux, double uz)
        {
            SlopeOfInto(fighter, out double sx, out double sz);
            if (Falsy(sx) && Falsy(sz)) return 0;
            double grade = -(sx * ux + sz * uz);
            return grade / JsMath.Sqrt(1 + grade * grade);
        }

        /// <summary>
        /// press.js:88. The share of his feet's hold on the flat left to him against a push along the level unit (ux, uz) on a slope: his grip
        /// (μ cos θ of his weight) less his weight's own pull down the slope that way (sin θ), over μ: 1 on the flat, less for a push from above,
        /// more for one from below.
        /// </summary>
        public static double SlopeHold(Config config, Fighter fighter, double ux, double uz)
        {
            SlopeOfInto(fighter, out double sx, out double sz);
            if (Falsy(sx) && Falsy(sz)) return 1;
            double grip = config.World.Crash.Brace.Grip;
            return Js.Max(0, (grip / JsMath.Sqrt(1 + sx * sx + sz * sz) - SlopeFall(fighter, ux, uz)) / grip);
        }

        /// <summary>
        /// press.js:99. The step's press: from the contacts of the step before and each man's drive, the force carried through the pack, and the
        /// knock it gives the men it is not passed on from. `footingOf(fighter)` is checkBalance's footing (strong legs, gear).
        /// </summary>
        public static void SolvePress(Config config, World world, double dt, Func<Fighter, double> footingOf)
        {
            WorldPress press = ContactsOf(world);
            List<Fighter> fighters = world.Fighters;
            for (int f = 0; f < fighters.Count; f++)
            {
                FighterPress record = fighters[f].Press;
                if (record == null || (Falsy(record.Count) && Falsy(record.Load) && Falsy(record.Knock))) continue;
                record.Count = 0;
                record.Others.Clear();
                record.Nx.Clear();
                record.Nz.Clear();
                record.Load = 0;
                record.Knock = 0;
            }
            List<Pair> list = press.ListValue;
            if (list.Count == 0) return;
            // The men in it: each with his contacts, his drive and his hold.
            var members = new List<Fighter>();
            for (int c = 0; c < list.Count; c++)
            {
                Pair contact = list[c];
                Fighter a = contact.A, b = contact.B;
                if (!Standing(a) || !Standing(b)) continue;
                for (int side = 0; side < 2; side++)
                {
                    Fighter man = side == 0 ? a : b;
                    Fighter other = side == 0 ? b : a;
                    double sign = side == 0 ? 1 : -1;
                    if (man.Press == null) man.Press = PressRecord();
                    FighterPress record = man.Press;
                    if (Falsy(record.Count))
                    {
                        members.Add(man);
                        record.Fx = record.Fz = record.Tx = record.Tz = 0;
                    }
                    record.Count += 1;
                    record.Others.Add(other);
                    record.Nx.Add(sign * contact.Nx);
                    record.Nz.Add(sign * contact.Nz);
                }
            }
            press.Pairs.Clear();
            list.Clear();
            if (members.Count == 0) return;
            CfgWorldPress spec = config.World.Press;
            var footings = new double[members.Count];
            for (int m = 0; m < members.Count; m++) footings[m] = footingOf(members[m]);
            for (double sweep = 0; sweep < spec.Sweeps; sweep += 1)
            {
                for (int m = 0; m < members.Count; m += 1)
                {
                    Fighter man = members[m];
                    FighterPress record = man.Press;
                    // What bears on him: what the men touching him pass on to him, and his own weight along a slope.
                    double lx = 0;
                    double lz = 0;
                    for (int k = 0; k < record.Count; k += 1)
                    {
                        FighterPress other = record.Others[k].Press;
                        // (From the other to him: the other's normal to him is minus his to the other.)
                        double along = -(other.Tx * record.Nx[k] + other.Tz * record.Nz[k]);
                        if (along <= 0) continue;
                        lx -= record.Nx[k] * along * ShareOf(other, -record.Nx[k], -record.Nz[k]);
                        lz -= record.Nz[k] * along * ShareOf(other, -record.Nx[k], -record.Nz[k]);
                    }
                    record.Fx = lx;
                    record.Fz = lz;
                    double weight = man.Body.MassKg.Value * config.World.Gravity;
                    SlopeOfInto(man, out double sx, out double sz);
                    double steep = JsMath.Hypot(sx, sz);
                    double pull = steep > 1e-6 ? weight * steep / JsMath.Sqrt(1 + steep * steep) : 0;
                    double nx = lx - (pull * sx) / Js.Max(steep, 1e-6);
                    double nz = lz - (pull * sz) / Js.Max(steep, 1e-6);
                    double drive = JsMath.Hypot(record.Dx, record.Dz);
                    if (drive > 0)
                    {
                        // Driving: his feet push him on along his way; what bears against it is held by what grip his drive leaves.
                        double ux = record.Dx / drive;
                        double uz = record.Dz / drive;
                        double against = -(nx * ux + nz * uz);
                        double held = Js.Min(Js.Max(0, against), Js.Max(0, GripOf(config, man, footings[m]) - drive));
                        nx += record.Dx + ux * held;
                        nz += record.Dz + uz * held;
                    }
                    else
                    {
                        // Standing: his feet hold it, up to their grip that way.
                        double size = JsMath.Hypot(nx, nz);
                        double hold = GripOf(config, man, footings[m]);
                        double left = size > hold ? 1 - hold / size : 0;
                        nx *= left;
                        nz *= left;
                    }
                    record.Tx = nx;
                    record.Tz = nz;
                }
            }
            // What each man bears, and what he passes on to nobody: that drives him (his knock).
            for (int m = 0; m < members.Count; m += 1)
            {
                Fighter man = members[m];
                FighterPress record = man.Press;
                double borne = JsMath.Hypot(record.Fx, record.Fz);
                double size = JsMath.Hypot(record.Tx, record.Tz);
                record.Load = borne / Js.Max(1e-6, GripOf(config, man, footings[m]));
                if (size < 1e-9) continue;
                double passed = 0;
                for (int k = 0; k < record.Count; k += 1) passed += Js.Max(0, (record.Tx * record.Nx[k] + record.Tz * record.Nz[k]) / size) * ShareOf(record, record.Nx[k], record.Nz[k]);
                double free = size * Js.Max(0, 1 - passed);
                // (Not a man he is driving on himself with nothing before him: that is his own walk, not a shove.)
                if (free < 1e-6 || borne < 1e-6) continue;
                double fromOthers = Js.Min(free, borne);
                double kick = (fromOthers / (config.World.Balance.MassShare * man.Body.MassKg.Value)) * dt;
                man.Knock[0] += (record.Tx / size) * kick;
                man.Knock[2] += (record.Tz / size) * kick;
                record.Knock = kick;
            }
        }

        /// <summary>
        /// press.js:205. The share of a man's onward force (tx, tz) that goes to the contact along the unit (ux, uz): its squareness along the
        /// force over the squareness of all his contacts (the force goes to the men it points at).
        /// </summary>
        private static double ShareOf(FighterPress record, double ux, double uz)
        {
            double size = JsMath.Hypot(record.Tx, record.Tz);
            if (size < 1e-9) return 0;
            double tx = record.Tx / size;
            double tz = record.Tz / size;
            double mine = Js.Max(0, tx * ux + tz * uz);
            if (mine == 0) return 0;
            double total = 0;
            for (int k = 0; k < record.Count; k += 1) total += Js.Max(0, tx * record.Nx[k] + tz * record.Nz[k]);
            return total > 0 ? mine / total : 0;
        }

        /// <summary>
        /// press.js:221. His drive into the press, from the way he wants to go (`wanted`, level m/s) and his footwork's pace: `push` of his weight,
        /// as much of it as he is trying to go (a man walking on at a stroll leans in less than one trying to get through).
        /// </summary>
        public static void SetDrive(Config config, Fighter fighter, double[] wanted, double pace)
        {
            if (fighter.Press == null) fighter.Press = PressRecord();
            FighterPress record = fighter.Press;
            double speed = JsMath.Hypot(wanted[0], wanted[1]);
            if (speed < 1e-6 || pace <= 0)
            {
                record.Dx = record.Dz = 0;
                return;
            }
            double force = config.World.Press.Push * fighter.Body.MassKg.Value * config.World.Gravity * Js.Min(1, speed / pace);
            record.Dx = (wanted[0] / speed) * force;
            record.Dz = (wanted[1] / speed) * force;
        }

        /// <summary>
        /// press.js:239. His steps back kept out of a body that bears on him (`wanted`, level m/s, changed in place; `facing`, his level unit): a
        /// man pushing on him from behind (or beside) stands where he would step, and the way back into him is open only as fast as that man is
        /// going from him.
        /// </summary>
        public static void BlockStep(Fighter fighter, double[] wanted, double[] facing)
        {
            FighterPress record = fighter.Press;
            if (record == null || Falsy(record.Count)) return;
            for (int k = 0; k < record.Count; k += 1)
            {
                double nx = record.Nx[k];
                double nz = record.Nz[k];
                // (Only behind or beside him: a man before him is his to shove.)
                if (nx * facing[0] + nz * facing[2] > 0) continue;
                Fighter other = record.Others[k];
                double bears = -((other.Press != null ? other.Press.Tx : 0) * nx + (other.Press != null ? other.Press.Tz : 0) * nz);
                if (bears <= 0) continue;
                double into = wanted[0] * nx + wanted[1] * nz;
                double away = Js.Max(0, (other.RootVelocity != null ? other.RootVelocity[0] : 0) * nx + (other.RootVelocity != null ? other.RootVelocity[1] : 0) * nz);
                if (into <= away) continue;
                wanted[0] -= (into - away) * nx;
                wanted[1] -= (into - away) * nz;
            }
        }

        /// <summary>press.js:259. Whether he is carried by the press, not choosing his steps (WORLD.press blindFrom).</summary>
        public static bool Carried(Config config, Fighter fighter) => (fighter.Press != null ? fighter.Press.Load : 0) >= config.World.Press.BlindFrom;

        /// <summary>press.js:264. Whether he is hemmed in: two or more bodies touching him.</summary>
        public static bool Hemmed(Fighter fighter) => (fighter.Press != null ? fighter.Press.Count : 0) >= 2;

        // ---- the step's phase (physics.js:5083 `solvePress(world, dt, balanceFooting)`) ----

        /// <summary>
        /// physics.js:5083: the Press phase, `solvePress(world, dt, balanceFooting)`: balanceFooting (:5793, Roots.BalanceFooting) bound to
        /// the world's tables once (EngineState.PressFooting), the same delegate every step.
        /// </summary>
        public static void Step(World world, double dt)
        {
            PressFooting footing = world.Engine.PressFooting;
            if (footing.Of == null || footing.Tables != world.Tables) footing.Bind(world.Tables);
            SolvePress(world.Tables.Config, world, dt, footing.Of);
        }
    }

    /// <summary>physics.js:5793 balanceFooting (Roots.BalanceFooting) bound to one world's tables: made at its first Press phase, then reused.</summary>
    public sealed class PressFooting
    {
        /// <summary>The tables it is bound to (the world's: World.Tables is readonly).</summary>
        public Tables Tables { get; private set; }

        /// <summary>The bound balanceFooting: null until the world's first Press phase.</summary>
        public Func<Fighter, double> Of { get; private set; }

        internal void Bind(Tables tables)
        {
            Tables = tables;
            Of = BalanceFooting;
        }

        private double BalanceFooting(Fighter fighter) => Roots.BalanceFooting(Tables, fighter);
    }
}
