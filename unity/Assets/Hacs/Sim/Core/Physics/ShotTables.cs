// The module tables of the shot modules (slice C7.5c), in each module's order, with the source's numbers: suppression.js NEAR_MISS,
// VOLLEY_SHOCK, MISSILE_HIT; cover.js COVER; ranged.js SUPPORT_GRIP, SADDLE_SPREAD, LONG_GUN, CYLINDER_LOAD, MAGAZINE_CHANGE, TUBE_LOAD,
// FAR_OFF_LINE, NEAR_OFF_LINE, ARROW_PATH, FIRE_LANE, BULLET_JOINT; net.js CATCHES; throwable.js WHOLE_BODY; beltpistol.js DRAWN_FROM,
// POINTED. Reached as `world.Tables.Shot` (Engine/Tables.Shot.cs): one per Tables, immutable after it is made. throwable.js THROW_KEYS is
// made from weapons.js THROW: ThrowableFns.ThrowKeyAt reads its times there. Bound to the live modules bit for bit by Tests/ShotGoldenTests.cs.
using System.Collections.Generic;

namespace Hacs.Sim.Physics
{
    public sealed class ShotTables
    {
        /// <summary>suppression.js:82 NEAR_MISS.</summary>
        public readonly NearMissTable NearMiss = new NearMissTable();
        /// <summary>suppression.js:64 VOLLEY_SHOCK.</summary>
        public readonly VolleyShockTable VolleyShock = new VolleyShockTable();
        /// <summary>suppression.js:272 MISSILE_HIT.</summary>
        public readonly MissileHitTable MissileHit = new MissileHitTable();
        /// <summary>cover.js:29 COVER.</summary>
        public readonly CoverTable Cover = new CoverTable();

        /// <summary>ranged.js:51 SUPPORT_GRIP: the support hand on a two-handed pistol, from the gun hand (heights, local).</summary>
        public readonly double[] SupportGrip = { -0.012, -0.018, 0.022 };
        /// <summary>ranged.js:112 LONG_GUN.</summary>
        public readonly LongGunTable LongGun = new LongGunTable();
        /// <summary>ranged.js:121 CYLINDER_LOAD.</summary>
        public readonly CylinderLoadTable CylinderLoad = new CylinderLoadTable();
        /// <summary>ranged.js:151 MAGAZINE_CHANGE.</summary>
        public readonly StagedLoad MagazineChange = new StagedLoad(
            new[] { 0.24, 0.62, 0 }, new[] { 0.9, -0.4, 0 }, new[] { 0.14, 0.67, 0.1 },
            new[]
            {
                LoadStop.OnGun(0, 0.3, -0.01), LoadStop.OnGun(0.1, 0.3, -0.01), LoadStop.OnBody(0.34, "pouch"), LoadStop.OnGun(0.56, 0.12, -0.19),
                LoadStop.OnGun(0.66, 0.12, -0.13), LoadStop.OnGun(0.8, 0.04, 0.02), LoadStop.OnGun(1, 0.3, -0.01),
            },
            drop: 0.08, take: 0.34, seat: 0.66);
        /// <summary>ranged.js:174 TUBE_LOAD.</summary>
        public readonly StagedLoad TubeLoad = new StagedLoad(
            new[] { 0.24, 0.58, 0 }, new[] { 0.8, 0.45, 0 }, new[] { 0.06, 0.56, 0.15 },
            new[] { LoadStop.OnBody(0, "pouch"), LoadStop.OnGun(0.42, 0.05, -0.06), LoadStop.OnGun(0.62, 0.13, -0.045), LoadStop.OnBody(1, "pouch") },
            pushed: 0.62);
        /// <summary>ranged.js:242 FAR_OFF_LINE (m).</summary>
        public readonly double FarOffLine = 1.6;
        /// <summary>ranged.js:245 NEAR_OFF_LINE: NEAR_MISS.reach + 0.9, as the module reckons it at its load.</summary>
        public readonly double NearOffLine;
        /// <summary>ranged.js:634 ARROW_PATH.step (s).</summary>
        public readonly double ArrowPathStep = 0.02;
        /// <summary>ranged.js:980 FIRE_LANE.</summary>
        public readonly FireLaneTable FireLane = new FireLaneTable();

        /// <summary>throwable.js:37 WHOLE_BODY: every particle, an equal share `[index, 1]`. One list, pushed by reference with each blast.</summary>
        public readonly List<double[]> WholeBody = new List<double[]>();

        /// <summary>throwable.js:357 THROW_KEYS' hands (× height: forward, up, out to his side), twists and leans; their `at` are THROW's (ThrowableFns).</summary>
        public readonly double[][] ThrowHands =
        {
            new[] { 0.17, 0.62, 0.08 }, new[] { 0.15, 0.68, 0.06 }, new[] { -0.14, 0.98, 0.16 }, new[] { 0.2, 0.96, 0.04 }, new[] { 0.3, 0.62, -0.02 },
        };
        public readonly double[] ThrowTwists = { 0, 0, -0.6, 0.5, 0.3 };
        public readonly double[] ThrowLeans = { 0, 0, -0.08, 0.15, 0.1 };

        /// <summary>beltpistol.js:152 DRAWN_FROM, :153 POINTED (× height: forward, up, out to its side).</summary>
        public readonly double[] DrawnFrom = { 0.04, 0.5, 0.14 };
        public readonly double[] Pointed = { 0.36, 0.8, 0.08 };

        public ShotTables()
        {
            NearOffLine = NearMiss.Reach + 0.9;
            for (int index = 0; index < P.Count; index += 1) WholeBody.Add(new double[] { index, 1 });
        }

        /// <summary>ranged.js:89 `SADDLE_SPREAD[gait]`: null (undefined) for a gait it does not name.</summary>
        public static double? SaddleSpread(string gait)
        {
            switch (gait)
            {
                case "stand": return 0;
                case "walk": return 0.004;
                case "trot": return 0.03;
                case "canter": return 0.01;
                case "gallop": return 0.014;
                default: return null;
            }
        }

        /// <summary>ranged.js:1365 `BULLET_JOINT[part]`: the joint a shattered limb bone gives way at; null (undefined) for any other part.</summary>
        public static string BulletJoint(string part)
        {
            switch (part)
            {
                case "UpperArm":
                case "Forearm": return "Elbow";
                case "Thigh":
                case "Shank": return "Knee";
                default: return null;
            }
        }

        /// <summary>net.js:12 `CATCHES.has(key)`: the head, the trunk and the arms, not the legs.</summary>
        public static bool NetCatches(string key) =>
            key == "head" || key == "trunk" || key == "lUpperArm" || key == "rUpperArm" || key == "lForearm" || key == "rForearm";
    }

    public sealed class NearMissTable
    {
        public readonly bool On = true;
        public readonly double Sound = 343;
        public readonly double BallFrom = 120;
        public readonly double Crack = 0.5;
        public readonly NearMissHeft Heft = new NearMissHeft();
        public readonly double Core = 0.3;
        public readonly double Reach = 1.6;
        public readonly double HalfLife = 2;
        public readonly double Scale = 1;
        public readonly double Most = 1;
        public readonly double Least = 0.12;
        public readonly NearMissSteady Steady = new NearMissSteady();
        public readonly double Halt = 1;
        public readonly double Defend = 0.6;
        public readonly double Spread = 1.5;
        public readonly NearMissPose Pose = new NearMissPose();
    }

    public sealed class NearMissHeft
    {
        public readonly double Reference = 1000;
        public readonly double Power = 0.25;
        public readonly double Least = 0.3;
        public readonly double Most = 1.5;
    }

    public sealed class NearMissSteady
    {
        public readonly double Skill = 0.5;
        public readonly double Discipline = 0.4;
        public readonly double Courage = 0.5;
        public readonly double Adrenaline = 0.5;
        public readonly double Running = 0.7;
        public readonly double Fear = 0.6;
    }

    public sealed class NearMissPose
    {
        public readonly double Dip = 0.035;
        public readonly double Lean = 0.3;
    }

    public sealed class VolleyShockTable
    {
        public readonly bool On = true;
        public readonly double HalfLife = 4;
        public readonly double Scale = 2;
        public readonly double Hit = 1.5;
        public readonly double Near = 1.5;
        public readonly double Within = 5;
        public readonly double Attack = 0.7;
        public readonly double Guard = 0.5;
        public readonly double Give = 1.2;
        public readonly double Fear = 0.5;
    }

    public sealed class MissileHitTable
    {
        public readonly bool On = true;
        public readonly double Most = 1;
        public readonly double Full = 400;
        public readonly double Power = 0.5;
        public readonly double Spared = 0.25;
        public readonly double Steadied = 0.5;
        public readonly double GuardFrom = 0.3;
        public readonly double GuardFull = 1.5;
    }

    public sealed class CoverTable
    {
        /// <summary>COVER.materials.earth.stress, .masonry.stress (Pa).</summary>
        public readonly double EarthStress = 1.2e7;
        public readonly double MasonryStress = 9e7;
        public readonly double ArrowArea = 1e-4;
        public readonly double BallArea = 2.3e-4;
        /// <summary>COVER.marks: [part, up] each; the parts' particles in MarkParticles.</summary>
        public readonly string[] MarkParts = { "head", "neck", "pelvis" };
        public readonly int[] MarkParticles = { P.Head, P.Neck, P.Pelvis };
        public readonly double[] MarkUps = { 0, -0.2, 0 };
        public readonly double ShooterUp = 0.15;
        public readonly double ShooterOut = 0.9;
        public readonly double Near = 8;
        public readonly double Sight = 40;
        public readonly double Every = 0.5;

        /// <summary>`COVER.materials[material].stress`: throws for a material the table does not have, as the source's `undefined.stress` does.</summary>
        public double StressOf(string material) =>
            material == "earth" ? EarthStress : material == "masonry" ? MasonryStress : throw new System.InvalidOperationException("COVER.materials has no " + (material ?? "undefined"));
    }

    public sealed class LongGunTable
    {
        public readonly double HandOut = 0.55;
        public readonly double CheekRise = 0.35;
        public readonly double[] ReloadHand = { 0.14, 0.42, -0.04 };
        public readonly double RamFrom = 0.5;
        public readonly double RamStroke = 0.22;
        public readonly double RamPerSecond = 1.4;
        public readonly double[] SpanHand = { 0.16, 0.5, -0.04 };
        public readonly double[] SpanDir = { 0.35, -1, 0.02 };
        public readonly double SpanFrom = 0.45;
        public readonly double SpanStroke = 0.3;
        public readonly double[] PistolReloadHand = { 0.2, 0.6, 0.02 };
    }

    public sealed class CylinderLoadTable
    {
        public readonly double[] Hand = { 0.3, 0.6, 0.02 };
        public readonly double[] Dir = { 0.65, -0.5, -0.12 };
        public readonly double[] Pouch = { 0.12, 0.58, 0.16 };
        public readonly double[] Mouth = { 0.07, 0.035 };
        public readonly double[] Rammer = { 0.13, -0.04 };
        public readonly double[] Phases = { 0.25, 0.5, 0.75 };
    }

    /// <summary>A staged load (MAGAZINE_CHANGE, TUBE_LOAD): the gun as held, the pouch, the support hand's stops, and its own shares.</summary>
    public sealed class StagedLoad
    {
        public readonly double[] Hand;
        public readonly double[] Dir;
        public readonly double[] Pouch;
        public readonly LoadStop[] Stops;
        /// <summary>MAGAZINE_CHANGE's drop, take, seat; NaN (undefined) on TUBE_LOAD, which has none.</summary>
        public readonly double Drop, Take, Seat;
        /// <summary>TUBE_LOAD's pushed; NaN (undefined) on MAGAZINE_CHANGE.</summary>
        public readonly double Pushed;

        public StagedLoad(double[] hand, double[] dir, double[] pouch, LoadStop[] stops, double drop = double.NaN, double take = double.NaN, double seat = double.NaN, double pushed = double.NaN)
        {
            Hand = hand;
            Dir = dir;
            Pouch = pouch;
            Stops = stops;
            Drop = drop;
            Take = take;
            Seat = seat;
            Pushed = pushed;
        }

        /// <summary>`load[stop.body]`: the only body place a stop names is the pouch.</summary>
        public double[] BodyPlace(string name) => name == "pouch" ? Pouch : throw new System.InvalidOperationException("a staged load has no " + name);
    }

    /// <summary>A stop of a staged load: `{ at, gun: [along, up] }` or `{ at, body: 'pouch' }`.</summary>
    public sealed class LoadStop
    {
        public readonly double At;
        public readonly double[] Gun;
        public readonly string Body;

        private LoadStop(double at, double[] gun, string body)
        {
            At = at;
            Gun = gun;
            Body = body;
        }

        public static LoadStop OnGun(double at, double along, double up) => new LoadStop(at, new[] { along, up }, null);

        public static LoadStop OnBody(double at, string body) => new LoadStop(at, null, body);
    }

    public sealed class FireLaneTable
    {
        public readonly double Sway = 0.1;
        public readonly double Deviations = 3;
        public readonly double Beyond = 5;
    }
}
