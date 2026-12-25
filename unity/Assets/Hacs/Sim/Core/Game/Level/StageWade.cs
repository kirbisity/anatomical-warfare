// A man in a stage's water: levelmode/level.js wadeGear (the legs held by how deep it is over his feet, by WadeDrag; the tiring) for thin water, over any water a level says stands where he is, and
// what the web's knee-deep vault never asked: water a man can go under. A level calls Step once a step with its own water; nothing else runs it, so no battle is touched.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game
{
    /// <summary>What the water does, over the wade's own table. The estimates say so.</summary>
    public static class StageWadeSpec
    {
        /// <summary>level.js wadeGear: his sole under the foot's point (a share of his height); the stamina a second of wading costs held wholly, and the speed (m/s) from which it costs it all.</summary>
        public const double Sole = 0.073, Tire = 0.03, TireSpeed = 0.4;
        /// <summary>What he carries makes the wading that much dearer: cost x (1 + this x his kit's share of his own weight). ESTIMATE: wet wool and iron are lifted at every step, the water bears none of it above the hip.</summary>
        public const double Laden = 4;
        /// <summary>The mouth's height standing (a share of his stature): over it he has no footing and must swim.</summary>
        public const double Mouth = 0.88;
        /// <summary>What a man can keep up in the water (kg of iron and wet stuff over his own weight). ESTIMATE: a clothed man treading holds about 5 kg for a while, a harness of 14 kg takes him down.</summary>
        public const double Bears = 8;
        /// <summary>The stamina a second of keeping his head up costs a light man with nothing on him; as he nears what he can bear, up to three times it. ESTIMATE: under half a minute clothed in cold water.</summary>
        public const double Swim = 0.03;
        /// <summary>How long a man under holds out (s), and how much faster he gets it back.</summary>
        public const double Breath = 30, Recover = 3;
        /// <summary>A mouth this far under is under (m).</summary>
        public const double Under = 0.05;
    }

    /// <summary>The men of one stage's world in its water. Kept by the level beside the world; made anew with it.</summary>
    public sealed class StageWade
    {
        /// <summary>The water's surface over a point of the ground (m); null for none.</summary>
        public delegate double? Surface(double x, double z);

        /// <summary>Who has had his pouch under: his powder is wet until the world is made anew.</summary>
        public readonly HashSet<int> Wet = new HashSet<int>();
        /// <summary>Who has no footing now, and swims.</summary>
        public readonly HashSet<int> Swimming = new HashSet<int>();

        // (who has spent his strength swimming: he has no more of it till he stands again)
        private readonly HashSet<int> _spent = new HashSet<int>();
        // (where each man stood a step ago)
        private readonly Dictionary<int, double[]> _stood = new Dictionary<int, double[]>();

        /// <summary>How deep the water stands over his soles (m, 0 for none).</summary>
        public static double DepthOver(Fighter fighter, Surface water)
        {
            double[] x = fighter.X;
            double? level = water(x[P.Pelvis * 3], x[P.Pelvis * 3 + 2]);
            if (level == null) return 0;
            double feet = Js.Min(x[P.LFoot * 3 + 1], x[P.RFoot * 3 + 1]);
            return Math.Max(0, level.Value - feet + StageWadeSpec.Sole * (fighter.Body.HeightM ?? 1.75));
        }

        /// <summary>What he carries in the water (kg): all his kit weighs, by the share of his own weight it is.</summary>
        public static double Carried(Fighter fighter) => fighter.Body.GearKg ?? 0;

        /// <summary>Whether he can keep his head up out of his depth.</summary>
        public static bool Floats(Fighter fighter) => Carried(fighter) <= StageWadeSpec.Bears;

        public void Step(World world, Surface water, double dt)
        {
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                double depth = fighter.Dormant == true || fighter.Mount != null ? 0 : DepthOver(fighter, water);
                Hold(fighter, depth, dt);
                if (fighter.Dormant == true || fighter.State == FighterStates.Out) { Swimming.Remove(fighter.Id); continue; }
                double level = depth > 0 ? water(fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2]).Value : double.NegativeInfinity;
                if (fighter.X[P.Pelvis * 3 + 1] < level) Wet.Add(fighter.Id);
                Douse(world, fighter, water);
                Breathe(world, fighter, depth, level, dt);
            }
        }

        // level.js wadeGear, thin water's branch.
        private static void Hold(Fighter fighter, double depth, double dt)
        {
            GearTraits gear = fighter.Body.Gear;
            if (fighter.Wading != null && !ReferenceEquals(fighter.Wading.Gear, gear)) { fighter.Wading = null; fighter.JsSet("wading"); }
            Drag drag = depth > 0 ? FieldWorks.WadeDrag(null, depth, fighter.Body.HeightM, 1) : null;
            Drag held = drag != null && drag.Foot < 1 ? drag : null;
            Wading wading = fighter.Wading;
            if (held != null)
            {
                if (wading == null)
                {
                    wading = fighter.Wading = new Wading { Gear = gear, Base = new Base { Foot = gear.Foot, Accel = gear.Accel }, Set = null, Drag = held, Act = 1, Mud = false };
                    fighter.JsSet("wading");
                }
                else if (wading.Set != null && (gear.Foot != wading.Set.Foot || gear.Accel != wading.Set.Accel)) wading.Base = new Base { Foot = gear.Foot, Accel = gear.Accel };
                gear.Foot = wading.Base.Foot * held.Foot;
                gear.Accel = wading.Base.Accel * held.Accel;
                wading.Set = new Set { Foot = gear.Foot, Accel = gear.Accel };
                wading.Drag = held;
                wading.Act = held.Act;
                if (dt > 0 && fighter.State != FighterStates.Out)
                {
                    double[] v = fighter.RootVelocity;
                    double moving = Math.Min(1, (v != null ? JsMath.Hypot(v[0], v[1]) : 0) / StageWadeSpec.TireSpeed);
                    double laden = 1 + StageWadeSpec.Laden * Carried(fighter) / Math.Max(30, fighter.Body.MassKg ?? 80);
                    fighter.Stamina = Math.Max(0, fighter.Stamina - StageWadeSpec.Tire * (1 - held.Foot) * laden * moving * dt);
                }
            }
            else if (wading != null && !wading.Mud)
            {
                if (wading.Set != null && gear.Foot == wading.Set.Foot && gear.Accel == wading.Set.Accel)
                {
                    gear.Foot = wading.Base.Foot;
                    gear.Accel = wading.Base.Accel;
                }
                fighter.Wading = null;
                fighter.JsSet("wading");
            }
        }

        // A torch whose head is under goes out.
        private static void Douse(World world, Fighter fighter, Surface water)
        {
            for (int second = 0; second < 2; second++)
            {
                Weapon torch = Flame.LitTorch(fighter, second == 1);
                if (torch == null) continue;
                TorchFirePoints fire = Flame.TorchFire(world.Tables, fighter, torch, new TorchFirePoints());
                double? level = water(fire.Tip[0], fire.Tip[2]);
                if (level != null && fire.Tip[1] < level.Value) torch.Lit = false;
            }
        }

        private static double Bed(World world, double[] at, Fighter fighter) => Terrain.FloorAt(world.Arena.Terrain, at[0], at[1], fighter.X[P.Pelvis * 3 + 1]);

        // Out of his depth a man who can bear his kit swims, as long as his strength lasts, and does not walk on down; one who cannot, or is spent, or lies with his mouth under, is drowning.
        private void Breathe(World world, Fighter fighter, double depth, double level, double dt)
        {
            bool up = fighter.State == FighterStates.Up;
            bool noFooting = up && depth > StageWadeSpec.Mouth * (fighter.Body.HeightM ?? 1.75);
            bool swims = noFooting && Floats(fighter) && !_spent.Contains(fighter.Id);
            if (!noFooting) _spent.Remove(fighter.Id);
            if (swims)
            {
                Swimming.Add(fighter.Id);
                fighter.Stamina = Math.Max(0, fighter.Stamina - StageWadeSpec.Swim * (1 + 2 * Carried(fighter) / StageWadeSpec.Bears) * dt);
                if (fighter.Stamina <= 0) _spent.Add(fighter.Id);
            }
            else Swimming.Remove(fighter.Id);
            // (Held up by the water he cannot walk down the bottom under him, only along it or back.)
            if (!_stood.TryGetValue(fighter.Id, out double[] stood)) _stood[fighter.Id] = stood = new[] { fighter.Root[0], fighter.Root[1] };
            else if (swims && world.Arena.Terrain != null && Bed(world, fighter.Root, fighter) < Bed(world, stood, fighter) - 0.005)
            {
                fighter.Root[0] = stood[0];
                fighter.Root[1] = stood[1];
                fighter.RootVelocity[0] = fighter.RootVelocity[1] = 0;
            }
            stood[0] = fighter.Root[0];
            stood[1] = fighter.Root[1];

            bool under = swims ? false : noFooting || fighter.X[P.Head * 3 + 1] < level - StageWadeSpec.Under;
            double was = fighter.Breathless ?? 0;
            if (!under)
            {
                if (was > 0) fighter.Breathless = Math.Max(0, was - dt * StageWadeSpec.Recover);
                return;
            }
            fighter.Breathless = was + dt;
            if (fighter.Breathless < StageWadeSpec.Breath) return;
            var drowned = new SimEvent { Time = world.Time, Kind = "drowned", Fighter = fighter.Id, Attacker = fighter.LastHitBy ?? fighter.LastWoundedBy ?? fighter.Id, Point = Fighters.Point(fighter.X, P.Pelvis), Effects = new List<string> { "drowned" } };
            Wounding.KnockOut(world, fighter, drowned, "drowned", "drowned");
        }
    }
}
