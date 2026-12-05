// src/physics/flame.js (slice C7.5e): the flamethrower's fire, a torch's touch, what burns (men, machines, horses) and the fear of it.
// FLAME is FlameTable (tables.Flame: the source's numbers, checked by bits against the JS in Tools~/golden/fire-guns.mjs). TORCH_FIRE, the
// module's scratch (:392), is world.Engine.TorchFire.
// The fire's state is classes of this file, each key in the source literal's order ([JsKeys]). The field census has not seen them: no corpus
// fight has a flamethrower or a lit torch (scratchpad needs/c7-5e-fire-guns.md). The engine types reach them through the typed accessors at
// the end ("the census' gaps"): a key no World, Fighter or Horse field holds reads as absent (a loaded world never has one: the codec throws
// on a key no field binds), and writing one throws NotPortedException until E4 declares the field. Calls into other slices' code are the
// placeholders at the very end, which throw.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>FLAME (flame.js:38): the jet, a lump's strike, the patches, the burning, the suit, a machine's heating, the fear, a torch, the tanks.</summary>
    public sealed class FlameTable
    {
        public readonly double Speed = 23;
        public readonly double Flow = 1.8;
        public readonly double Blobs = 50;
        public readonly double Drag = 0.42;
        public readonly double BestAngle = 0.62;
        public readonly double Jitter = 0.025;
        public readonly double Life = 3.5;
        public readonly double MaxBlobs = 260;
        public readonly double Radius = 0.26;
        public readonly double Clear = 0.2;
        public readonly double Stick = 0.5;
        public readonly FlamePatchTable Patch = new FlamePatchTable();
        public readonly FlameManTable Man = new FlameManTable();
        public readonly FlameSuitTable Suit = new FlameSuitTable();
        public readonly FlameMachineTable Machine = new FlameMachineTable();
        public readonly FlameFrightTable Fright = new FlameFrightTable();
        public readonly FlameTorchTable Torch = new FlameTorchTable();
        public readonly double TanksKg = 30;
        public readonly double KeptKg = 6.6;
        public readonly string Sidearm = "handgun";
    }

    /// <summary>FLAME.patch.</summary>
    public sealed class FlamePatchTable
    {
        public readonly double Burn = 0.035;
        public readonly double Wet = 1.6;
        public readonly double Merge = 0.6;
        public readonly double Reach = 0.35;
        public readonly double ReachMost = 0.8;
        public readonly double Most = 80;
    }

    /// <summary>FLAME.man.</summary>
    public sealed class FlameManTable
    {
        public readonly double Burn = 0.001;
        public readonly double Cover = 0.3;
        public readonly double Clothes = 4;
        public readonly double ClothesHeat = 0.5;
        public readonly double Plate = 0.6;
        public readonly double StuckHeat = 0.8;
        public readonly double StuckFrom = 0.01;
        public readonly double Trunk = 0.14;
        public readonly double Limbs = 0.08;
        public readonly double Head = 0.06;
        public readonly double CatchFrom = 0.25;
        /// <summary>`rollShare: [0.2, 0.75]`, the least skilled's share and the best's.</summary>
        public readonly double[] RollShare = { 0.2, 0.75 };
        public readonly double RollSeconds = 3;
        public readonly double RollEvery = 0.45;
        public readonly double RollPush = 9;
        public readonly double Roll = 3;
        public readonly double Wet = 4;
        public readonly double FuelRoll = 1;
        public readonly double FuelWet = 1;
        public readonly double CryEvery = 1.6;
        public readonly double Flux = 120;
        public readonly double Radiant = 0.5;
    }

    /// <summary>FLAME.suit.</summary>
    public sealed class FlameSuitTable
    {
        public readonly double TppRadiant = 0.5;
        public readonly double CalPerCm2 = 41.84;
    }

    /// <summary>FLAME.machine.</summary>
    public sealed class FlameMachineTable
    {
        public readonly double Burn = 0.025;
        public readonly double FuelHeat = 43e6;
        public readonly double Absorbed = 0.05;
        public readonly double SpecificHeat = 900;
        public readonly double Cooling = 15;
        public readonly double Limit = 60;
        public readonly double Patch = 0.3;
    }

    /// <summary>FLAME.fright.</summary>
    public sealed class FlameFrightTable
    {
        public readonly double Self = 1;
        public readonly double Nearby = 0.4;
        public readonly double Near = 8;
        public readonly double Passing = 0.5;
        public readonly double Stream = 2;
        public readonly double HalfLife = 3;
    }

    /// <summary>FLAME.torch.</summary>
    public sealed class FlameTorchTable
    {
        public readonly double Power = 5;
        public readonly double Lick = 0.05;
        public readonly double Flux = 80;
        public readonly double Loss = 0.04;
        public readonly TorchStuff Cloth = new TorchStuff(0.26, 260);
        public readonly TorchStuff Shell = new TorchStuff(5.3, 300);
        public readonly double Hard = 0.5;
    }

    /// <summary>FLAME.torch.cloth and .shell: `{ areal, ignites }`.</summary>
    public sealed class TorchStuff
    {
        public readonly double Areal;
        public readonly double Ignites;

        public TorchStuff(double areal, double ignites)
        {
            Areal = areal;
            Ignites = ignites;
        }
    }

    // ---- the fire's state (the census has not seen it: see the file's head) -----------------------------------------------------------------

    /// <summary>`world.flame` (flame.js:122 `{ blobs, free, patches, valves }`; `torches` set at :388).</summary>
    [Engine.JsKeys("blobs,free,patches,valves,torches")]
    public sealed partial class FlameState
    {
        /// <summary>The lumps in flight. A lump that lands moves to `free` and is taken from there again (:213, :309-311): one object, two lists.</summary>
        public List<FlameBlob> Blobs;
        public List<FlameBlob> Free;
        public List<FirePatch> Patches;
        /// <summary>A Map by fighter id.</summary>
        public OrderedMap<double, FlameValve> Valves;
        [Js(Optional = true)] public bool? Torches;
    }

    /// <summary>A lump of fuel in flight (flame.js:213).</summary>
    [Engine.JsKeys("x,v,fuel,age,owner,corner")]
    public sealed partial class FlameBlob
    {
        public double[] X;
        public double[] V;
        public double Fuel;
        public double Age;
        /// <summary>The shooter's id.</summary>
        public double Owner;
        public string Corner;
    }

    /// <summary>A burning patch on the floor (flame.js:329): `x` is the array addFirePatch was handed.</summary>
    [Engine.JsKeys("x,fuel,age,wet,seed")]
    public sealed partial class FirePatch
    {
        public double[] X;
        public double Fuel;
        public double Age;
        public bool Wet;
        public double Seed;
    }

    /// <summary>A flamethrower's valve (flame.js:165).</summary>
    [Engine.JsKeys("until,open,burst,carry,at")]
    public sealed partial class FlameValve
    {
        public double Until;
        public bool Open;
        public double Burst;
        public double Carry;
        public double[] At;
    }

    /// <summary>`fighter.burning` (flame.js:483), `by` added at :488.</summary>
    [Engine.JsKeys("fuel,clothes,heat,through,part,reacted,rolling,running,rollClock,cryClock,side,since,machine,by")]
    public sealed partial class ManBurning
    {
        public double Fuel;
        public double Clothes;
        public double Heat;
        public double Through;
        public string Part;
        public bool Reacted;
        public bool Rolling;
        public bool Running;
        public double RollClock;
        public double CryClock;
        public double Side;
        public double Since;
        public bool Machine;
        [Js(Optional = true)] public double? By;
    }

    /// <summary>`horse.burning` (flame.js:494).</summary>
    [Engine.JsKeys("fuel,heat,since")]
    public sealed partial class HorseBurning
    {
        public double Fuel;
        public double Heat;
        public double Since;
    }

    /// <summary>A part a torch's flames heat (`fighter.seared[capsule key]`, flame.js:454).</summary>
    [Engine.JsKeys("rise,areal")]
    public sealed partial class SearedPart
    {
        public double Rise;
        public double Areal;
    }

    /// <summary>`fighter.carriesLight` (flame.js:407): `{ kind: 'torch', hand: 'lHand' | 'rHand' }`.</summary>
    [Engine.JsKeys("kind,hand")]
    public sealed partial class CarriedLight
    {
        public string Kind;
        public string Hand;
    }

    /// <summary>A torch's fire (torchFire's `out`, TORCH_FIRE's shape): the burning head's two ends along the stave, and the flames' top.</summary>
    public sealed class TorchFirePoints
    {
        public readonly double[] Base = new double[3];
        public readonly double[] Tip = new double[3];
        public readonly double[] Top = new double[3];
    }

    public static class Flame
    {
        // ---- flame.js:118-123 ----------------------------------------------------------------------------------------------------------------

        /// <summary>BURNED_LIMBS (:118), after the trunk and the head (:550): the parts burnOnMan burns, in its order.</summary>
        private static string BurnedPart(int k)
        {
            switch (k)
            {
                case 0: return "trunk";
                case 1: return "head";
                case 2: return "lUpperArm";
                case 3: return "rUpperArm";
                case 4: return "lThigh";
                case 5: return "rThigh";
                case 6: return "lShank";
                case 7: return "rShank";
                default: throw new ArgumentOutOfRangeException(nameof(k));
            }
        }

        private const int BurnedParts = 8;

        /// <summary>The fire's state on the world, made when first wanted (:121).</summary>
        private static FlameState FlameStateOf(World world)
        {
            FlameState flame = FlameOf(world);
            if (flame == null) SetFlame(world, flame = new FlameState { Blobs = new List<FlameBlob>(), Free = new List<FlameBlob>(), Patches = new List<FirePatch>(), Valves = new OrderedMap<double, FlameValve>() });
            return flame;
        }

        /// <summary>
        /// A man to carry the flamethrower (:129): his kit's weight cut to what he keeps on under the tanks (FLAME.keptKg) and the full tanks added,
        /// carried on his back (`packKg`: body.js, a load that costs him wind), a pistol for his sidearm. New inputs (`{ ...inputs, sidearm, outfit }`).
        /// </summary>
        public static Body.BodyInputs WithTanks(Tables t, Body.BodyInputs inputs)
        {
            FlameTable spec = t.Flame;
            Body.BodyOutfit outfit = inputs.Outfit;
            double own = BodyMassKgOf(t, Body.BodyInputs.JsWith(inputs, ("outfit", OutfitWith(outfit, ("extraMass", 0.0)))));
            // `inputs.outfit?.extraMass ?? (OUTFITS[inputs.outfit?.kind] ? outfitOf(inputs).spec.extraMass : 0) ?? 0`.
            double? extra = outfit?.ExtraMass;
            if (extra == null) extra = outfit?.Kind != null && t.Outfits.Outfits.ContainsKey(outfit.Kind) ? OutfitSpecExtraMass(t, inputs) : 0;
            double kept = Js.Min(extra ?? 0, spec.KeptKg / own);
            Body.BodyOutfit laden = OutfitWith(outfit, ("extraMass", kept + spec.TanksKg / own), ("packKg", spec.TanksKg), ("carriedShare", 0.0));
            return Body.BodyInputs.JsWith(inputs, ("sidearm", inputs.Sidearm ?? spec.Sidearm), ("outfit", laden));
        }

        /// <summary>`{ ...outfit, key: value, ... }`: an absent outfit spreads nothing.</summary>
        private static Body.BodyOutfit OutfitWith(Body.BodyOutfit outfit, params (string Key, object Value)[] changes) =>
            outfit == null ? Body.BodyOutfit.JsLiteral(changes) : Body.BodyOutfit.JsWith(outfit, changes);

        // ---- :140 aimJet ---------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The elevation (rad) to put a jet leaving at `speed` with linear `drag` onto a mark `distance` m off and `rise` m above: the lower of
        /// the two arcs, by bisection on the closed-form flight; the best angle when it is out of reach. A null argument is the source's default.
        /// </summary>
        public static double AimJet(Tables t, double distance, double rise, double? speed = null, double? drag = null, double? gravity = null)
        {
            FlameTable spec = t.Flame;
            double v = speed ?? spec.Speed;
            double k = drag ?? spec.Drag;
            double g = gravity ?? t.Config.World.Gravity;
            double most = spec.BestAngle;
            if (HeightAt(most, distance, v, k, g) < rise) return most;
            double low = -0.6;
            double high = most;
            for (int pass = 0; pass < 22; pass += 1)
            {
                double middle = (low + high) / 2;
                if (HeightAt(middle, distance, v, k, g) < rise) low = middle;
                else high = middle;
            }
            return (low + high) / 2;
        }

        /// <summary>aimJet's `heightAt` (:141).</summary>
        private static double HeightAt(double angle, double distance, double speed, double drag, double gravity)
        {
            double across = speed * JsMath.Cos(angle);
            double share = (distance * drag) / across;
            if (share >= 1) return double.NegativeInfinity;
            double t = -JsMath.Log(1 - share) / drag;
            return ((speed * JsMath.Sin(angle) + gravity / drag) * distance) / across - (gravity * t) / drag;
        }

        // ---- :161 flamePulse -----------------------------------------------------------------------------------------------------------------

        /// <summary>The trigger held one more round: the valve open another 1/rate s (from fire(), physics/ranged.js), the jet's push back in his hands.</summary>
        public static void FlamePulse(World world, Fighter fighter, Weapon weapon)
        {
            FlameTable spec = world.Tables.Flame;
            FlameState flame = FlameStateOf(world);
            WeaponShotAutomatic automatic = weapon.Spec.Shot.Automatic;
            double rate = automatic != null ? automatic.Rate : 10;
            if (!flame.Valves.TryGetValue(fighter.Id, out FlameValve valve) || valve == null)
                flame.Valves[fighter.Id] = valve = new FlameValve { Until = double.NegativeInfinity, Open = false, Burst = 0, Carry = 0, At = new double[] { 0, 0, 0 } };
            if (!(valve.Until > world.Time)) valve.Burst += 1;
            valve.Until = world.Time + 1 / rate + 0.02;
            int hand = Particle(weapon.Main, "Hand");
            world.PendingImpulses.Add(new Impulse
            {
                Fighter = fighter,
                Shares = new List<double[]> { new double[] { hand, 1 }, new double[] { Particle(weapon.Main, "Elbow"), 0.5 }, new double[] { Particle(weapon.Main, "Shoulder"), 0.9 } },
                Direction = V3.Scale(weapon.Dir, -1),
                ImpulseValue = (spec.Flow * spec.Speed) / rate,
            });
        }

        // ---- :173 stepFlame ------------------------------------------------------------------------------------------------------------------

        /// <summary>physics.js:5232 `if (world.flame) stepFlame(world, dt)`: the Flame phase, its guard included.</summary>
        public static void Phase(World world, double dt)
        {
            if (FlameOf(world) != null) StepFlame(world, dt);
        }

        /// <summary>The fire, each step: the jets, the lumps in flight, the patches, the torches' touch, what burns (men, machines, horses), and the fear of it.</summary>
        public static void StepFlame(World world, double dt)
        {
            FlameState flame = FlameOf(world);
            foreach (KeyValuePair<double, FlameValve> entry in flame.Valves) // js-for-of: `for (const [id, valve] of flame.valves)`
            {
                FlameValve valve = entry.Value;
                Fighter fighter = JsObj.At(world.Fighters, entry.Key);
                valve.Open = valve.Until > world.Time && (fighter?.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Spec.Shot?.Flame == true) && fighter.State == FighterStates.Up;
                if (valve.Open) EmitJet(world, flame, fighter, valve, dt);
            }
            if (flame.Blobs.Count > 0) FlyFuel(world, flame, dt);
            if (flame.Patches.Count > 0) BurnFirePatches(world, flame, dt);
            if (flame.Torches == true)
            {
                CarryTorchLight(world);
                SearClothes(world, dt);
            }
            for (int i = 0; i < world.Fighters.Count; i += 1)
            {
                Fighter fighter = world.Fighters[i];
                ManBurning burning = BurningOf(fighter);
                if ((burning != null && burning.Machine) || HeatCOf(fighter) > 0) BurnOnMachine(world, fighter, dt);
                else if (burning != null) BurnOnMan(world, fighter, dt);
            }
            if (world.Horses != null)
            {
                for (int i = 0; i < world.Horses.Count; i += 1)
                {
                    Horse horse = world.Horses[i];
                    if (HorseBurningOf(horse) != null || HorseHeatCOf(horse) > 0) BurnOnHorse(world, horse, dt);
                }
            }
            FrightenOfFire(world, flame, dt);
        }

        /// <summary>Lumps out of the nozzle this step, aimed up for the range to his mark (:195).</summary>
        private static void EmitJet(World world, FlameState flame, Fighter fighter, FlameValve valve, double dt)
        {
            FlameTable spec = world.Tables.Flame;
            Weapon weapon = fighter.Weapon;
            Rng random = world.Rng;
            double[] muzzle = V3.Add(Point(fighter.X, Particle(weapon.Main, "Hand")), V3.Scale(weapon.Dir, weapon.Spec.Muzzle[0]));
            valve.At = muzzle;
            // His mark: the blow's aim while he holds the trigger; else the man he has his weapon on (his trunk); else straight on.
            Fighter on = fighter.AimAt == null ? null : JsObj.At(world.Fighters, fighter.AimAt.Value);
            double[] mark = fighter.Punch?.Aim != null ? ToWorld(fighter, fighter.Punch.Aim)
                : on != null ? V3.Lerp(Point(on.X, P.Pelvis), Point(on.X, P.Neck), 0.5)
                : V3.Add(muzzle, V3.Scale(weapon.Dir, 10));
            double flat0 = mark[0] - muzzle[0];
            double flat1 = mark[2] - muzzle[2];
            double distance = Js.Max(0.5, JsMath.Hypot(flat0, flat1));
            double angle = AimJet(world.Tables, distance, mark[1] - muzzle[1]);
            valve.Carry += spec.Blobs * dt;
            while (valve.Carry >= 1)
            {
                valve.Carry -= 1;
                if (flame.Blobs.Count >= spec.MaxBlobs) continue;
                double yaw = JsMath.Atan2(flat1, flat0) + (random.Next() - 0.5) * 2 * spec.Jitter;
                double pitch = angle + (random.Next() - 0.5) * 2 * spec.Jitter;
                double speed = spec.Speed * (0.96 + random.Next() * 0.08);
                FlameBlob blob;
                if (flame.Free.Count > 0)
                {
                    blob = flame.Free[flame.Free.Count - 1];
                    flame.Free.RemoveAt(flame.Free.Count - 1);
                }
                else blob = null;
                if (blob == null) blob = new FlameBlob { X = new double[] { 0, 0, 0 }, V = new double[] { 0, 0, 0 }, Fuel = 0, Age = 0, Owner = 0, Corner = "" };
                blob.V[0] = JsMath.Cos(pitch) * JsMath.Cos(yaw) * speed;
                blob.V[1] = JsMath.Sin(pitch) * speed;
                blob.V[2] = JsMath.Cos(pitch) * JsMath.Sin(yaw) * speed;
                // Spread along the step, so the jet is a rope and not beads.
                double lead = random.Next() * dt;
                for (int axis = 0; axis < 3; axis += 1) blob.X[axis] = muzzle[axis] + blob.V[axis] * lead;
                blob.Fuel = spec.Flow / spec.Blobs;
                blob.Age = lead;
                blob.Owner = fighter.Id;
                blob.Corner = fighter.Corner;
                flame.Blobs.Add(blob);
            }
        }

        /// <summary>The floor's height under a point (the stage's terrain, or the flat floor) (:229).</summary>
        private static double FloorUnderFlame(World world, double x, double y, double z)
        {
            TerrainData terrain = world.Arena.Terrain;
            // (`floorAt(...) ?? -Infinity`: C3a's FloorAt is already -Infinity where there is no floor.)
            return terrain != null ? Terrain.FloorAt(terrain, x, z, y + 0.5) : 0;
        }

        /// <summary>The part of a man a point is on (head, trunk, a thigh), or null: within FLAME.radius of the line from his feet to his head (:235).</summary>
        public static string StruckPart(Tables t, Fighter fighter, double[] at)
        {
            double[] x = fighter.X;
            double dx = at[0] - x[P.Pelvis * 3];
            double dz = at[2] - x[P.Pelvis * 3 + 2];
            if (dx * dx + dz * dz > 1.7) return null;
            double[] feet = V3.Scale(V3.Add(Point(x, P.LFoot), Point(x, P.RFoot)), 0.5);
            double[] axisLine = V3.Sub(Point(x, P.Head), feet);
            double along = Js.Max(0, Js.Min(1, V3.Dot(V3.Sub(at, feet), axisLine) / Js.Max(1e-6, V3.Dot(axisLine, axisLine))));
            double[] off = V3.Sub(at, V3.Add(feet, V3.Scale(axisLine, along)));
            if (V3.Dot(off, off) > t.Flame.Radius * t.Flame.Radius) return null;
            if (along > 0.86) return "head";
            if (along > 0.48) return "trunk";
            bool left = V3.Length(V3.Sub(at, Point(x, P.LKnee))) < V3.Length(V3.Sub(at, Point(x, P.RKnee)));
            return left ? "lThigh" : "rThigh";
        }

        /// <summary>The horse (or robot dog) standing that a point is in (within one of its capsules), or null (:252).</summary>
        public static Horse StruckHorse(World world, double[] at)
        {
            if (world.Horses == null) return null;
            for (int h = 0; h < world.Horses.Count; h += 1)
            {
                Horse horse = world.Horses[h];
                if (horse.State == "down") continue;
                double dx = at[0] - horse.At[0];
                double dz = at[2] - horse.At[1];
                if (dx * dx + dz * dz > 9 * horse.Withers * horse.Withers) continue;
                for (int c = 0; c < horse.Capsules.Count; c += 1)
                {
                    Capsule capsule = horse.Capsules[c];
                    double[] along = V3.Sub(capsule.B, capsule.A);
                    double share = Js.Max(0, Js.Min(1, V3.Dot(V3.Sub(at, capsule.A), along) / Js.Max(1e-9, V3.Dot(along, along))));
                    double[] off = V3.Sub(at, V3.Add(capsule.A, V3.Scale(along, share)));
                    if (V3.Dot(off, off) < capsule.Radius * capsule.Radius) return horse;
                }
            }
            return null;
        }

        /// <summary>The lumps in flight (:268): drag and gravity; one that meets a man, a horse or the floor leaves its fuel there and goes back to the pool.</summary>
        private static void FlyFuel(World world, FlameState flame, double dt)
        {
            FlameTable spec = world.Tables.Flame;
            List<FlameBlob> blobs = flame.Blobs;
            double slow = JsMath.Exp(-spec.Drag * dt);
            for (int index = blobs.Count - 1; index >= 0; index -= 1)
            {
                FlameBlob blob = blobs[index];
                blob.V[1] -= world.Tables.Config.World.Gravity * dt;
                for (int axis = 0; axis < 3; axis += 1)
                {
                    blob.V[axis] *= slow;
                    blob.X[axis] += blob.V[axis] * dt;
                }
                blob.Age += dt;
                bool done = blob.Age > spec.Life;
                if (!done)
                {
                    for (int i = 0; i < world.Fighters.Count; i += 1)
                    {
                        Fighter fighter = world.Fighters[i];
                        if (fighter.Dormant == true || fighter.Hidden == true || (fighter.Id == blob.Owner && blob.Age < spec.Clear)) continue;
                        string part = StruckPart(world.Tables, fighter, blob.X);
                        if (part == null) continue;
                        // A robot dog's load (its sensor head, its turret) is the robot's own: the fuel on it is on the dog.
                        if (fighter.Mount != null && HorseMachine(fighter.Mount) && fighter.Mount.State != "down") IgniteHorse(world, fighter.Mount, blob.Fuel * spec.Stick, blob.Owner);
                        else IgniteMan(world, fighter, blob.Fuel * spec.Stick, part, blob.Owner);
                        AddFirePatch(world, flame, new[] { blob.X[0], FloorUnderFlame(world, blob.X[0], fighter.X[P.Pelvis * 3 + 1], blob.X[2]), blob.X[2] }, blob.Fuel * (1 - spec.Stick));
                        done = true;
                        break;
                    }
                }
                if (!done && world.Horses != null && world.Horses.Count > 0)
                {
                    Horse horse = StruckHorse(world, blob.X);
                    if (horse != null && !(horse.Rider == blob.Owner && blob.Age < spec.Clear))
                    {
                        IgniteHorse(world, horse, blob.Fuel * spec.Stick, blob.Owner);
                        AddFirePatch(world, flame, new[] { blob.X[0], FloorUnderFlame(world, blob.X[0], blob.X[1], blob.X[2]), blob.X[2] }, blob.Fuel * (1 - spec.Stick));
                        done = true;
                    }
                }
                if (!done)
                {
                    double floor = FloorUnderFlame(world, blob.X[0], blob.X[1], blob.X[2]);
                    if (blob.X[1] <= floor)
                    {
                        AddFirePatch(world, flame, new[] { blob.X[0], floor, blob.X[2] }, blob.Fuel);
                        done = true;
                    }
                }
                if (done)
                {
                    blobs[index] = blobs[blobs.Count - 1];
                    blobs.RemoveAt(blobs.Count - 1);
                    flame.Free.Add(blob);
                }
            }
        }

        /// <summary>Fuel at a point of the floor (:316): into a patch near it, or a new patch (the oldest put out past FLAME.patch.most).</summary>
        private static void AddFirePatch(World world, FlameState flame, double[] at, double fuel)
        {
            if (double.IsNaN(at[1]) || double.IsInfinity(at[1])) return;
            FlamePatchTable spec = world.Tables.Flame.Patch;
            for (int i = 0; i < flame.Patches.Count; i += 1)
            {
                FirePatch patch = flame.Patches[i];
                double dx = patch.X[0] - at[0];
                double dz = patch.X[2] - at[2];
                if (dx * dx + dz * dz < spec.Merge * spec.Merge && Math.Abs(patch.X[1] - at[1]) < 0.3)
                {
                    patch.Fuel += fuel;
                    return;
                }
            }
            if (flame.Patches.Count >= spec.Most) flame.Patches.RemoveAt(0);
            string ground = SurfaceAt(world, at[0], at[1], at[2]);
            flame.Patches.Add(new FirePatch { X = at, Fuel = fuel, Age = 0, Wet = ground == "water" || ground == "mud", Seed = world.Rng.Next() });
        }

        /// <summary>How far a patch's flames reach (m): more as it holds more fuel (:333).</summary>
        public static double PatchReach(Tables t, FirePatch patch) => Js.Min(t.Flame.Patch.ReachMost, t.Flame.Patch.Reach + patch.Fuel);

        /// <summary>The patches burn down (:335); a man on foot standing in one catches (his clothes, by his foot's thigh); the spent ones go.</summary>
        private static void BurnFirePatches(World world, FlameState flame, double dt)
        {
            FlamePatchTable spec = world.Tables.Flame.Patch;
            for (int i = 0; i < flame.Patches.Count; i += 1)
            {
                FirePatch patch = flame.Patches[i];
                patch.Fuel -= spec.Burn * (patch.Wet ? spec.Wet : 1) * dt;
                patch.Age += dt;
                double reach = PatchReach(world.Tables, patch);
                for (int f = 0; f < world.Fighters.Count; f += 1)
                {
                    Fighter fighter = world.Fighters[f];
                    if (fighter.Dormant == true || fighter.Mount != null || BurningOf(fighter)?.Clothes > 0) continue;
                    for (int k = 0; k < 2; k += 1)
                    {
                        int foot = k == 0 ? P.LFoot : P.RFoot;
                        double dx = fighter.X[foot * 3] - patch.X[0];
                        double dz = fighter.X[foot * 3 + 2] - patch.X[2];
                        if (dx * dx + dz * dz < reach * reach && fighter.X[foot * 3 + 1] - patch.X[1] < 0.4)
                        {
                            IgniteMan(world, fighter, 0, foot == P.LFoot ? "lThigh" : "rThigh", null);
                            break;
                        }
                    }
                }
            }
            // (`flame.patches = flame.patches.filter(...)`: a new array, as the source's.)
            var burning = new List<FirePatch>(flame.Patches.Count);
            for (int i = 0; i < flame.Patches.Count; i += 1) if (flame.Patches[i].Fuel > 0) burning.Add(flame.Patches[i]);
            flame.Patches = burning;
        }

        // ---- Torches (:356) ------------------------------------------------------------------------------------------------------------------

        /// <summary>A torch's flame height over its head (m): Heskestad's, from its fire's power and the head's width (:359).</summary>
        public static double TorchFlameHeight(Tables t, WeaponSpec spec) => 0.235 * JsMath.Pow(t.Flame.Torch.Power, 0.4) - 1.02 * (spec.Radius ?? double.NaN) * 2;

        /// <summary>The torch in each of his hands, lit (a held weapon with `torch` whose head burns), or null: his weapon's, then his off hand's (:362).</summary>
        public static Weapon LitTorch(Fighter fighter, bool second = false)
        {
            Weapon weapon = second ? fighter.OffWeapon : fighter.Weapon;
            return weapon != null && weapon.Held && weapon.Lit && weapon.Spec.Torch != null ? weapon : null;
        }

        /// <summary>
        /// A torch's fire now, into `out` (its parts' places, m): `base` and `tip`, the burning head along the stave; `top`, the flames' height
        /// over the head's middle (:371).
        /// </summary>
        public static TorchFirePoints TorchFire(Tables t, Fighter fighter, Weapon torch, TorchFirePoints output)
        {
            WeaponSpec spec = torch.Spec;
            int hand = Particle(torch.Main, "Hand") * 3;
            double[] x = fighter.X;
            double length = spec.Length ?? double.NaN;
            double from = length - spec.Torch.Head;
            for (int axis = 0; axis < 3; axis += 1)
            {
                output.Base[axis] = x[hand + axis] + torch.Dir[axis] * from;
                output.Tip[axis] = x[hand + axis] + torch.Dir[axis] * length;
                output.Top[axis] = (output.Base[axis] + output.Tip[axis]) / 2;
            }
            output.Top[1] += TorchFlameHeight(t, spec);
            return output;
        }

        /// <summary>Whether the world holds a torch alight: the fire's state made for it (stepFlame steps the torches' touch). From createWorld, joinWorld (:386).</summary>
        public static void KindleTorches(World world)
        {
            bool any = false;
            for (int i = 0; i < world.Fighters.Count && !any; i += 1) any = LitTorch(world.Fighters[i]) != null || LitTorch(world.Fighters[i], true) != null;
            if (!any) return;
            FlameStateOf(world).Torches = true;
        }

        /// <summary>
        /// Each step (:398): a man with a torch alight in his hand carries its light (`fighter.carriesLight`, a torch's, at that hand: read by the
        /// watch, levelmode/awareness.js lightAt); one whose torch is gone or out, no longer.
        /// </summary>
        private static void CarryTorchLight(World world)
        {
            for (int i = 0; i < world.Fighters.Count; i += 1)
            {
                Fighter fighter = world.Fighters[i];
                Weapon torch = LitTorch(fighter) ?? LitTorch(fighter, true);
                CarriedLight carried = CarriesLightOf(fighter);
                if (torch == null)
                {
                    if (carried?.Kind == "torch") SetCarriesLight(fighter, null);
                    continue;
                }
                string hand = torch.Main + "Hand";
                if (carried?.Kind != "torch" || carried.Hand != hand) SetCarriesLight(fighter, new CarriedLight { Kind = "torch", Hand = hand });
            }
        }

        /// <summary>
        /// The torches' touch, each step (:416, FLAME.torch): each part of each man that a lit torch's flames touch heats as a thin sheet in the
        /// flame (its cloth or its shell: torchCover), every part cooling to the air between touches; a part come to its ignition sets his
        /// clothes alight there, as a patch underfoot does (igniteMan), by the torch's bearer.
        /// </summary>
        private static void SearClothes(World world, double dt)
        {
            FlameTorchTable spec = world.Tables.Flame.Torch;
            double air = world.Climate != null ? world.Climate.Air : world.Tables.Config.World.Heat.Reference.Air;
            // What was heated cools (its own time: areal / loss), and is forgotten once within a hundredth of a degree of the air.
            for (int i = 0; i < world.Fighters.Count; i += 1)
            {
                Fighter man = world.Fighters[i];
                OrderedMap<string, SearedPart> seared = SearedOf(man);
                if (seared == null) continue;
                bool any = false;
                foreach (KeyValuePair<string, SearedPart> entry in seared) // js-for-of: `for (const key in seared)`, a dictionary (an object made with jsObjectKeys)
                {
                    SearedPart part = entry.Value;
                    part.Rise -= ((spec.Loss * part.Rise) / part.Areal) * dt;
                    if (part.Rise < 0.01) seared.Remove(entry.Key);
                    else any = true;
                }
                if (!any) SetSeared(man, null);
            }
            TorchFirePoints scratch = world.Engine.TorchFire;
            for (int b = 0; b < world.Fighters.Count; b += 1)
            {
                Fighter bearer = world.Fighters[b];
                if (bearer.Dormant == true || bearer.Hidden == true) continue;
                for (int s = 0; s < 2; s += 1)
                {
                    Weapon torch = LitTorch(bearer, s == 1);
                    if (torch == null) continue;
                    TorchFirePoints fire = TorchFire(world.Tables, bearer, torch, scratch);
                    double head = (torch.Spec.Radius ?? double.NaN) + spec.Lick;
                    for (int m = 0; m < world.Fighters.Count; m += 1)
                    {
                        Fighter man = world.Fighters[m];
                        if (man.Dormant == true || man.Hidden == true || man.Body.Gear.Machine || BurningOf(man)?.Clothes > 0) continue;
                        // (Nothing of a man stands 1.5 m from his hips: the rest are passed over at once.)
                        double dx = man.X[P.Pelvis * 3] - fire.Tip[0];
                        double dz = man.X[P.Pelvis * 3 + 2] - fire.Tip[2];
                        if (dx * dx + dz * dz > 2.25) continue;
                        List<CapsuleCacheList> parts = Capsules(man);
                        for (int c = 0; c < parts.Count; c += 1)
                        {
                            CapsuleCacheList capsule = parts[c];
                            double[][] ends = CapsuleEnds(man, capsule);
                            double[] a = ends[0];
                            double[] bEnd = ends[1];
                            Closest onHead = ClosestBetween(fire.Base, fire.Tip, a, bEnd);
                            Closest inFlame = ClosestBetween(fire.Tip, fire.Top, a, bEnd);
                            // (The flames over the head as wide as round it at their foot, narrowing to their tip.)
                            bool touched = V3.Length(V3.Sub(onHead.OnFirst, onHead.OnSecond)) - capsule.Radius < head || V3.Length(V3.Sub(inFlame.OnFirst, inFlame.OnSecond)) - capsule.Radius < head * (1 - inFlame.S);
                            if (!touched) continue;
                            TorchStuff cover = TorchCover(world, man, capsule.Key);
                            OrderedMap<string, SearedPart> seared = SearedOf(man);
                            if (seared == null) SetSeared(man, seared = new OrderedMap<string, SearedPart>(jsObjectKeys: true));
                            if (!seared.TryGetValue(capsule.Key, out SearedPart part) || part == null) seared[capsule.Key] = part = new SearedPart { Rise = 0, Areal = cover.Areal };
                            part.Areal = cover.Areal;
                            part.Rise += ((spec.Flux - spec.Loss * part.Rise) / cover.Areal) * dt;
                            if (part.Rise >= cover.Ignites - air)
                            {
                                IgniteMan(world, man, 0, capsule.Key, bearer.Id);
                                SetSeared(man, null);
                                world.Events.Add(new SimEvent { Time = world.Time, Kind = "alight", Fighter = man.Id, Attacker = bearer.Id, Effects = new List<string> { "his clothes catch from the torch" } });
                                break;
                            }
                        }
                    }
                }
            }
        }

        /// <summary>What covers a part of him, as a torch's flames meet it (:470): cloth, or a hard shell (his armour there; a helmet and mask).</summary>
        private static TorchStuff TorchCover(World world, Fighter man, string key)
        {
            FlameTorchTable spec = world.Tables.Flame.Torch;
            ProtectionGuard guard = ProtectionAt(man.Body.Gear, key);
            string stuff = guard.Stuff;
            bool hard = stuff == null ? (guard.Cut ?? 0) >= spec.Hard : stuff != "pad" && JsObj.Includes(world.Tables.LeafBody.ArmourCover.Armour, stuff);
            return hard ? spec.Shell : spec.Cloth;
        }

        /// <summary>
        /// Fuel on a man (kg; 0: only his clothes caught, or a machine stood in the fire), on a part of him, by `by` (who threw it; null: undefined)
        /// (:481). A machine has no clothes to catch: the fuel burns on its shell (burnOnMachine).
        /// </summary>
        private static void IgniteMan(World world, Fighter fighter, double fuel, string part, double? by)
        {
            bool machine = fighter.Body.Gear.Machine;
            ManBurning burning = BurningOf(fighter);
            if (burning == null)
                SetBurning(fighter, burning = new ManBurning { Fuel = 0, Clothes = 0, Heat = 0, Through = 1, Part = part, Reacted = false, Rolling = false, Running = false, RollClock = 0, CryClock = 0, Side = 1, Since = world.Time, Machine = machine });
            burning.Fuel += fuel;
            // (A machine in a burning patch, or a man in an unburnt fireproof suit: the flames on him this moment, `clothes` his time
            // left in them; nothing of his catches.)
            burning.Clothes = machine || SuitIntact(fighter) ? 0.1 : world.Tables.Flame.Man.Clothes;
            if (by != null) burning.By = by;
            if (part == "trunk" || part == "head") burning.Part = part;
        }

        /// <summary>Fuel on a horse or a robot dog (kg) (:493).</summary>
        private static void IgniteHorse(World world, Horse horse, double fuel, double? by)
        {
            HorseBurning burning = HorseBurningOf(horse);
            if (burning == null) SetHorseBurning(horse, burning = new HorseBurning { Fuel = 0, Heat = 0, Since = world.Time });
            burning.Fuel += fuel;
            if (by != null) horse.LastHitBy = by;
        }

        /// <summary>The share of the heat that reaches him: plate over most of him keeps much of it off (:500; private in the source, public for its golden).</summary>
        public static double FireExposure(Tables t, Fighter fighter) => 1 - (fighter.Body.Gear.CutProof ? t.Flame.Man.Plate : 0);

        /// <summary>A fireproof suit's budget (kJ/m² its layers soak up before the skin under them burns), from its rating (:503).</summary>
        public static double SuitBudget(Tables t, OutfitFireproof suit) => suit.Tpp * t.Flame.Suit.CalPerCm2 * (1 - suit.Reflect * t.Flame.Suit.TppRadiant);

        /// <summary>The share of the fire's heat a fireproof suit lets through, its budget `spent` (a share of it): `leak`, then rising to all (:506).</summary>
        public static double SuitThrough(OutfitFireproof suit, double spent) => suit.Leak + (1 - suit.Leak) * Js.Min(1, Js.Max(0, (spent - 1) / suit.Breach));

        /// <summary>Whether he wears a fireproof suit not yet burnt through (:509).</summary>
        private static bool SuitIntact(Fighter fighter) => fighter.Body.Gear.Fireproof != null && (SuitSpentOf(fighter) ?? 0) < 1;

        /// <summary>
        /// The share of the fire's heat (`heat`, 0..1 of FLAME.man.flux) that reaches his skin this moment (:515): all of it unsuited; through a
        /// fireproof suit, what its spent budget lets through, the suit taking what it does not reflect into its budget for `dt` s.
        /// </summary>
        private static double FireproofThrough(World world, Fighter fighter, double heat, double dt)
        {
            OutfitFireproof suit = fighter.Body.Gear.Fireproof;
            if (suit == null) return 1;
            FlameManTable man = world.Tables.Flame.Man;
            double absorbed = heat * man.Flux * (1 - suit.Reflect * man.Radiant) * dt;
            double spent = (SuitSpentOf(fighter) ?? 0) + absorbed / SuitBudget(world.Tables, suit);
            SetSuitSpent(fighter, spent);
            return SuitThrough(suit, spent);
        }

        /// <summary>Whether he stands or lies in water; or, down, lies on snow (`down`): pressed into burning cloth, it melts and soaks it as water does (:524).</summary>
        private static bool InWaterNow(World world, Fighter fighter, bool down = false)
        {
            if (fighter.Wading != null) return true;
            string ground = SurfaceAt(world, fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 1] - 0.9, fighter.X[P.Pelvis * 3 + 2]);
            return ground == "water" || (down && ground == "snow");
        }

        /// <summary>A man burning (:530): the fuel and his clothes burn down; the burns, the cries; alight past catchFrom, he reacts; rolling, he rolls.</summary>
        private static void BurnOnMan(World world, Fighter fighter, double dt)
        {
            FlameTable flameTable = world.Tables.Flame;
            FlameManTable spec = flameTable.Man;
            ManBurning burning = BurningOf(fighter);
            bool down = fighter.State == FighterStates.Down || fighter.State == FighterStates.Out;
            bool wet = InWaterNow(world, fighter, down);
            double smother = (down ? spec.Roll : 1) * (wet ? spec.Wet : 1);
            // (On a fireproof suit's unburnt foil the gel cannot soak in: it burns off as an open film.)
            double burnOff = SuitIntact(fighter) ? flameTable.Machine.Burn : spec.Burn;
            burning.Fuel = Js.Max(0, burning.Fuel - burnOff * (down ? spec.FuelRoll : 1) * (wet ? spec.FuelWet : 1) * dt);
            burning.Clothes = Js.Max(0, burning.Clothes - smother * dt);
            burning.Heat = Js.Min(1, Js.Max(Js.Max(burning.Fuel / spec.Cover, burning.Fuel >= spec.StuckFrom ? spec.StuckHeat : 0), burning.Clothes > 0 ? spec.ClothesHeat : 0)) * FireExposure(world.Tables, fighter);
            if (burning.Heat <= 0.01)
            {
                SetBurning(fighter, null);
                return;
            }
            // `heat`: the fire on him (as it is seen and heard); `through`, its share that reaches his skin (a fireproof suit's); `felt`, that.
            burning.Through = FireproofThrough(world, fighter, burning.Heat, dt);
            double felt = burning.Heat * burning.Through;
            if (fighter.State == FighterStates.Out) return;
            // The burns: the trunk, the limbs, the head, as much as the heat.
            CfgWorld config = world.Tables.Config.World;
            double toughness = world.Tables.Body.Body.Toughness;
            for (int k = 0; k < BurnedParts; k += 1)
            {
                string key = BurnedPart(k);
                double rate = k == 0 ? spec.Trunk : k == 1 ? spec.Head : spec.Limbs;
                double capacity = (config.DamageCapacity.Num(Unsided(key)) ?? 20) * toughness;
                AddDamage(fighter, key, felt * rate * dt * capacity, false);
            }
            burning.CryClock -= dt;
            if (burning.CryClock <= 0 && felt > 0.05)
            {
                burning.CryClock = spec.CryEvery;
                SoundVoice(world, fighter, "struck", felt, "burn");
            }
            if (!burning.Reacted && felt >= spec.CatchFrom && fighter.State == FighterStates.Up && !Truthy(fighter.Player)) CatchAlight(world, fighter, burning);
            if (burning.Rolling && fighter.State == FighterStates.Down) RollOver(world, fighter, burning, dt);
        }

        /// <summary>`key.replace(/^[lr](?=[A-Z])/, '')`: a part's name without its side (lThigh is Thigh).</summary>
        private static string Unsided(string key) =>
            key.Length > 1 && (key[0] == 'l' || key[0] == 'r') && key[1] >= 'A' && key[1] <= 'Z' ? key.Substring(1) : key;

        /// <summary>The heat a fire puts into a machine this moment (W): its share of the fire's, as much as it burns (`heat` 0..1) (:564; public for its golden).</summary>
        public static double MachineHeating(Tables t, double heat) => heat * t.Flame.Machine.Burn * t.Flame.Machine.FuelHeat * t.Flame.Machine.Absorbed;

        /// <summary>A machine's heat (K over the air) after `dt` s taking `watts` in, its heat capacity `capacity` J/K, cooling as it does (:567; public for its golden).</summary>
        public static double Warmed(Tables t, double? heatC, double watts, double capacity, double dt) =>
            Js.Max(0, (heatC ?? 0) + ((watts - t.Flame.Machine.Cooling * (heatC ?? 0)) * dt) / capacity);

        /// <summary>Fuel burning on a robot (or one stood in the fire) (:572): it burns off; the robot warms; past its limit, it cuts out.</summary>
        private static void BurnOnMachine(World world, Fighter fighter, double dt)
        {
            FlameTable flameTable = world.Tables.Flame;
            FlameMachineTable spec = flameTable.Machine;
            ManBurning burning = BurningOf(fighter);
            double heat = 0;
            if (burning != null)
            {
                burning.Fuel = Js.Max(0, burning.Fuel - spec.Burn * (InWaterNow(world, fighter) ? flameTable.Man.Wet : 1) * dt);
                burning.Clothes = Js.Max(0, burning.Clothes - dt);
                heat = Js.Min(1, Js.Max(burning.Fuel / flameTable.Man.Cover, burning.Clothes > 0 ? spec.Patch : 0));
                burning.Heat = heat;
                if (heat <= 0.01) SetBurning(fighter, null);
            }
            double heatC = Warmed(world.Tables, HeatCOf(fighter), MachineHeating(world.Tables, heat), (fighter.Body.MassKg ?? double.NaN) * spec.SpecificHeat, dt);
            SetHeatC(fighter, heatC);
            if (heatC < 0.05 && BurningOf(fighter) == null) SetHeatC(fighter, heatC = 0);
            if (heatC > spec.Limit && (fighter.State == FighterStates.Up || fighter.State == FighterStates.Rising || fighter.State == FighterStates.Down))
            {
                KnockOut(world, fighter, new SimEvent { Attacker = burning?.By ?? -1, Effects = new List<string>() }, "overheats: its cut-outs stop it");
            }
        }

        /// <summary>Fuel burning on a horse (as a man's trunk, against its own limit) or a robot dog (it warms, and past its limit goes down) (:591).</summary>
        private static void BurnOnHorse(World world, Horse horse, double dt)
        {
            FlameTable flameTable = world.Tables.Flame;
            HorseBurning burning = HorseBurningOf(horse);
            double heat = 0;
            if (burning != null)
            {
                burning.Fuel = Js.Max(0, burning.Fuel - flameTable.Man.Burn * dt);
                heat = Js.Min(1, burning.Fuel / flameTable.Man.Cover);
                burning.Heat = heat;
                if (heat <= 0.01) SetHorseBurning(horse, null);
            }
            if (horse.State != "up") return;
            if (HorseMachine(horse))
            {
                Fighter rider = horse.Rider == null ? null : JsObj.At(world.Fighters, horse.Rider.Value);
                double riderKg = rider?.Body.MassKg ?? 0;
                double heatC = Warmed(world.Tables, HorseHeatCOf(horse), MachineHeating(world.Tables, heat), (horse.Mass + riderKg) * flameTable.Machine.SpecificHeat, dt);
                SetHorseHeatC(horse, heatC);
                if (heatC < 0.05 && HorseBurningOf(horse) == null) SetHorseHeatC(horse, heatC = 0);
                if (heatC > flameTable.Machine.Limit) BringDown(world, horse, "overheats: its cut-outs stop it");
                return;
            }
            // `{ ...WORLD.mount.horse, ...horse.spec?.harm }.trunkFatal`: the breed's own harm's, else WORLD's.
            double limit = (HorseHarmTrunkFatal(horse) ?? world.Tables.Config.World.Mount.Horse.TrunkFatal) * world.Tables.Body.Body.Toughness;
            horse.Trauma += heat * flameTable.Man.Trunk * limit * dt;
            if (horse.Trauma > limit) BringDown(world, horse, "burned");
        }

        /// <summary>Alight: he drops and rolls (the drilled, the skilled the more often), or panics and runs, letting his weapon go (:614).</summary>
        private static void CatchAlight(World world, Fighter fighter, ManBurning burning)
        {
            double[] rollShare = world.Tables.Flame.Man.RollShare;
            double least = rollShare[0];
            double most = rollShare[1];
            burning.Reacted = true;
            if (world.Rng.Next() < least + (most - least) * (fighter.Body.Skill ?? 0.5))
            {
                DropAndRoll(world, fighter);
                return;
            }
            fighter.Panicked = true;
            fighter.Panics = (fighter.Panics ?? 0) + 1;
            fighter.CalmFor = 0;
            fighter.Punch = null;
            fighter.Clinch = null;
            burning.Running = true;
            if (fighter.Weapon != null && fighter.Weapon.Held) DropWeapon(world, fighter, "dropped");
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "panic", Fighter = fighter.Id, Effects = new List<string> { "on fire: runs" } });
        }

        /// <summary>
        /// Alight and on his feet (or his knees), he drops and rolls (:636): down for FLAME.man.rollSeconds, pushed over side to side (rollOver)
        /// while it burns. An AI man's choice when he catches (catchAlight); the man played's, by the Crawl button (control.js toggleCrawl).
        /// False if he is not burning or not up.
        /// </summary>
        public static bool DropAndRoll(World world, Fighter fighter)
        {
            ManBurning burning = BurningOf(fighter);
            if (burning == null || burning.Rolling || fighter.State != FighterStates.Up) return false;
            burning.Reacted = true;
            Fall(world, fighter, "on fire: drops and rolls");
            fighter.DownTimer = world.Tables.Flame.Man.RollSeconds;
            burning.Rolling = true;
            return true;
        }

        /// <summary>Rolling on the floor (:647): pushed over one way and back, kept down while it still burns and his time to roll lasts.</summary>
        private static void RollOver(World world, Fighter fighter, ManBurning burning, double dt)
        {
            FlameManTable spec = world.Tables.Flame.Man;
            burning.RollClock -= dt;
            if (world.Time - burning.Since < spec.RollSeconds * 2 && burning.Heat > 0.1) fighter.DownTimer = Js.Max(fighter.DownTimer, 0.3);
            if (burning.RollClock > 0) return;
            burning.RollClock = spec.RollEvery;
            burning.Side = -burning.Side;
            double[] across = V3.Sub(Point(fighter.X, P.RShoulder), Point(fighter.X, P.LShoulder));
            double[] direction = V3.Normalize(new[] { across[0] * burning.Side, 0.25, across[2] * burning.Side });
            world.PendingImpulses.Add(new Impulse
            {
                Fighter = fighter,
                Shares = new List<double[]> { new double[] { P.LShoulder, 1 }, new double[] { P.RShoulder, 1 }, new double[] { P.Pelvis, 0.6 }, new double[] { P.LHip, 0.5 }, new double[] { P.RHip, 0.5 } },
                Direction = direction,
                ImpulseValue = spec.RollPush,
            });
        }

        /// <summary>The fear of fire on each man (:660): on him, near him, going past him; fading as it goes.</summary>
        private static void FrightenOfFire(World world, FlameState flame, double dt)
        {
            FlameFrightTable spec = world.Tables.Flame.Fright;
            double fade = JsMath.Pow(0.5, dt / spec.HalfLife);
            // (`world.fighters.filter(...)`: a new array each step, as the source's.)
            var burning = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i += 1)
            {
                Fighter man = world.Fighters[i];
                if (BurningOf(man)?.Heat > 0.1 && man.State != FighterStates.Out) burning.Add(man);
            }
            for (int i = 0; i < world.Fighters.Count; i += 1)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.State == FighterStates.Out || fighter.Body.Gear.Machine) continue;
                double[] pelvis = Point(fighter.X, P.Pelvis);
                double felt = BurningOf(fighter)?.Heat > 0.1 ? spec.Self : 0;
                for (int o = 0; o < burning.Count; o += 1)
                {
                    Fighter other = burning[o];
                    if (other == fighter) continue;
                    double apart = JsMath.Hypot(other.X[P.Pelvis * 3] - pelvis[0], other.X[P.Pelvis * 3 + 2] - pelvis[2]);
                    if (apart < spec.Near) felt = Js.Max(felt, spec.Nearby * (1 - apart / spec.Near));
                }
                if (felt < spec.Passing)
                {
                    for (int index = 0; index < flame.Blobs.Count; index += 4)
                    {
                        FlameBlob blob = flame.Blobs[index];
                        if (blob.Corner == fighter.Corner) continue;
                        double dx = blob.X[0] - pelvis[0];
                        double dy = blob.X[1] - pelvis[1];
                        double dz = blob.X[2] - pelvis[2];
                        if (dx * dx + dy * dy + dz * dz < spec.Stream * spec.Stream)
                        {
                            felt = spec.Passing;
                            break;
                        }
                    }
                }
                double? fright = FlameFrightOf(fighter);
                if (felt > 0 || Truthy(fright)) SetFlameFright(fighter, Js.Max((fright ?? 0) * fade, felt));
            }
        }

        // ---- the source's small reads ----------------------------------------------------------------------------------------------------------

        /// <summary>`P[`${main}${part}`]`: a hand, elbow or shoulder of the side a weapon is held on ('l' or 'r').</summary>
        private static int Particle(string main, string part)
        {
            bool left = main == "l";
            if (!left && main != "r") throw new ArgumentException("a weapon's main is 'l' or 'r', not " + main);
            switch (part)
            {
                case "Hand": return left ? P.LHand : P.RHand;
                case "Elbow": return left ? P.LElbow : P.RElbow;
                case "Shoulder": return left ? P.LShoulder : P.RShoulder;
                default: throw new ArgumentException(part);
            }
        }

        /// <summary>JS truthiness of a JsValue.</summary>
        private static bool Truthy(JsValue v)
        {
            switch (v.Kind)
            {
                case JsKind.Bool: return v.Number != 0;
                case JsKind.Number: return v.Number != 0 && !double.IsNaN(v.Number);
                case JsKind.String: return v.Text.Length > 0;
                case JsKind.Object:
                case JsKind.Function: return true;
                default: return false;
            }
        }

        /// <summary>JS truthiness of a number that may be absent.</summary>
        private static bool Truthy(double? x) => x.HasValue && x.Value != 0 && !double.IsNaN(x.Value);

        // ---- the census' gaps: typed accessors over the engine types (scratchpad needs/c7-5e-fire-guns.md; E4 declares the fields) ----------
        // A key no field holds reads as absent: every World, Fighter and Horse the port has was loaded (the codec throws on a key no field
        // binds) or made by C#, which cannot write one. Writing one throws until the field exists; then each accessor is its field.

        private static NotPortedException CensusNeed(string what) => new NotPortedException("census: " + what + " (E4; needs/c7-5e-fire-guns.md)");

        /// <summary>`world.flame` (flame.js:122): no World field.</summary>
        public static FlameState FlameOf(World world) => null;

        private static void SetFlame(World world, FlameState flame) => throw CensusNeed("world.flame, FlameState (flame.js:122)");

        /// <summary>`fighter.burning` (JsValue: the census saw it undefined only): a ManBurning this file made, or absent.</summary>
        public static ManBurning BurningOf(Fighter fighter)
        {
            JsValue value = fighter.Burning;
            if (value.IsNullish) return null;
            if (value.Object is ManBurning burning) return burning;
            throw CensusNeed("fighter.burning held untyped, ManBurning (flame.js:483)");
        }

        private static void SetBurning(Fighter fighter, ManBurning burning) => fighter.Burning = burning == null ? JsValue.Undefined : JsValue.OfObject(burning);

        /// <summary>`fighter.flameFright` (JsValue: the census saw it undefined only): a number, or absent.</summary>
        public static double? FlameFrightOf(Fighter fighter)
        {
            JsValue value = fighter.FlameFright;
            if (value.IsNullish) return null;
            if (value.Kind == JsKind.Number) return value.Number;
            throw CensusNeed("fighter.flameFright held a " + value.Kind + " (flame.js:686: a number)");
        }

        private static void SetFlameFright(Fighter fighter, double fright) => fighter.FlameFright = JsValue.Of(fright);

        /// <summary>`fighter.seared` (flame.js:453): no Fighter field.</summary>
        private static OrderedMap<string, SearedPart> SearedOf(Fighter fighter) => null;

        private static void SetSeared(Fighter fighter, OrderedMap<string, SearedPart> seared) => throw CensusNeed("fighter.seared, a dictionary of SearedPart (flame.js:453)");

        /// <summary>`fighter.heatC` (flame.js:583): no Fighter field.</summary>
        private static double? HeatCOf(Fighter fighter) => null;

        private static void SetHeatC(Fighter fighter, double heatC) => throw CensusNeed("fighter.heatC (flame.js:583)");

        /// <summary>`fighter.carriesLight` (flame.js:407): no Fighter field.</summary>
        private static CarriedLight CarriesLightOf(Fighter fighter) => null;

        private static void SetCarriesLight(Fighter fighter, CarriedLight light) => throw CensusNeed("fighter.carriesLight, CarriedLight (flame.js:403, :407)");

        /// <summary>`fighter.suitSpent` (flame.js:519): no Fighter field.</summary>
        private static double? SuitSpentOf(Fighter fighter) => null;

        private static void SetSuitSpent(Fighter fighter, double spent) => throw CensusNeed("fighter.suitSpent (flame.js:519)");

        /// <summary>`horse.burning` (flame.js:494): no Horse field.</summary>
        private static HorseBurning HorseBurningOf(Horse horse) => null;

        private static void SetHorseBurning(Horse horse, HorseBurning burning) => throw CensusNeed("horse.burning, HorseBurning (flame.js:494)");

        /// <summary>`horse.heatC` (flame.js:603): no Horse field.</summary>
        private static double? HorseHeatCOf(Horse horse) => null;

        private static void SetHorseHeatC(Horse horse, double heatC) => throw CensusNeed("horse.heatC (flame.js:603)");

        /// <summary>`horse.spec?.machine` (flame.js:286, :601): the census' Spec has no `machine` (a robot dog's: E4 item 3).</summary>
        private static bool HorseMachine(Horse horse) => false;

        /// <summary>`horse.spec?.harm?.trunkFatal` (flame.js:608): the census' Spec has no `harm`.</summary>
        private static double? HorseHarmTrunkFatal(Horse horse) => null;

        /// <summary>`world.ear` (audio/log.js's guard, soundVoice :215): no World field, so never set.</summary>
        private static bool EarOf(World world) => false;

        // ---- placeholders: other slices' code (the lead swaps in the real calls at integration) ----------------------------------------------

        /// <summary>closestBetween's result (physics.js:8279 `{ s, t, onFirst, onSecond }`), as far as this file reads it.</summary>
        private sealed class Closest
        {
            public readonly double S;
            public readonly double T;
            public readonly double[] OnFirst;
            public readonly double[] OnSecond;

            public Closest(double s, double t, double[] onFirst, double[] onSecond)
            {
                S = s;
                T = t;
                OnFirst = onFirst;
                OnSecond = onSecond;
            }
        }

        /// <summary>protectionAt's guard (physics.js:969), as far as torchCover reads it: `stuff` (null: undefined) and `cut`.</summary>
        private sealed class ProtectionGuard
        {
            public readonly string Stuff;
            public readonly double? Cut;

            public ProtectionGuard(string stuff, double? cut)
            {
                Stuff = stuff;
                Cut = cut;
            }
        }

        private static double[] Point(double[] x, int index) => throw new NotPortedException("physics.js:2801 point (C7.1)");

        private static double[] ToWorld(Fighter fighter, double[] local) => throw new NotPortedException("physics.js:2815 toWorld (C7.1)");

        private static ProtectionGuard ProtectionAt(GearTraits gear, string capsuleKey) => throw new NotPortedException("physics.js:969 protectionAt (C7.1)");

        private static void DropWeapon(World world, Fighter fighter, string reason) => throw new NotPortedException("physics.js:519 dropWeapon (C7.1)");

        private static void Fall(World world, Fighter fighter, string reason) => throw new NotPortedException("physics.js:5368 fall (C7.3a)");

        private static List<CapsuleCacheList> Capsules(Fighter fighter) => throw new NotPortedException("physics.js:7897 capsules (C7.3a)");

        private static double[][] CapsuleEnds(Fighter fighter, CapsuleCacheList capsule) => throw new NotPortedException("physics.js:7954 capsuleEnds (C7.3a)");

        private static Closest ClosestBetween(double[] p1, double[] q1, double[] p2, double[] q2) => throw new NotPortedException("physics.js:8279 closestBetween (C7.4a)");

        private static void AddDamage(Fighter fighter, string key, double deltaV, bool blocked) => throw new NotPortedException("physics.js:11694 addDamage (C7.4b)");

        private static void KnockOut(World world, Fighter defender, SimEvent ev, string reason) => throw new NotPortedException("physics.js:11885 knockOut (C7.4b)");

        /// <summary>
        /// audio/log.js:214 soundVoice(world, fighter, kind, strength, { striker }): its first line, `if (!world.ear) return` (:215), is kept, so a
        /// headless world (no ear) goes on as the JS does; with an ear, the rest (the voice into the ear) throws until audio is ported.
        /// </summary>
        private static void SoundVoice(World world, Fighter fighter, string kind, double strength, string striker)
        {
            if (!EarOf(world)) return;
            throw new NotPortedException("audio/log.js:214 soundVoice (audio: no slice)");
        }

        /// <summary>
        /// audio/surface.js:130 surfaceAt: what the floor is at a point (water, mud, ...). SIM logic despite its folder: a patch on water burns
        /// faster (flame.js:328) and a man in water is put out (inWaterNow :526, from burnOnMan and burnOnMachine). Owner to be decided (after C7.5d).
        /// </summary>
        private static string SurfaceAt(World world, double x, double y, double z) =>
            throw new NotPortedException("audio/surface.js:130 surfaceAt (sim logic, read by flame.js:328 and :526; owner to be decided, after C7.5d)");

        private static void BringDown(World world, Horse horse, string reason) => throw new NotPortedException("physics/mounted.js:1666 bringDown (C7.5b)");

        /// <summary>`buildBody(inputs).bodyMassKg` (body.js buildBody, withTanks :130).</summary>
        private static double BodyMassKgOf(Tables t, Body.BodyInputs inputs) => throw new NotPortedException("body.js buildBody (C6b.3)");

        /// <summary>`outfitOf(inputs).spec.extraMass` (withTanks :131): Outfits.OutfitOf takes an IOutfitInputs, which BodyInputs is not yet (the D10 seam).</summary>
        private static double? OutfitSpecExtraMass(Tables t, Body.BodyInputs inputs) =>
            throw new NotPortedException("outfits.js:3829 outfitOf(inputs): BodyInputs as IOutfitInputs, the D10 seam (C7.1)");
    }
}
