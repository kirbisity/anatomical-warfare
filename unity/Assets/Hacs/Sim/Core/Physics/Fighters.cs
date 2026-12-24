// Slice C7.1: a man made (src/physics.js createFighter :158-296, particleRadii :140, fistsOf :2288, addConstraint :2280, BONE_LINKS and
// BRACES :73-83) and set down (placeFighter :2109, placeOnFloor :2126; the frames point :2801, setPoint :2810, toWorld :2815, toLocal :2820),
// and life.js lifePhases :38. Arms.cs takes up his weapon (armFighter :310); Worlds.cs makes the world around him (createWorld :2321).
//
// The Fighter literal (:162-286) sets 276 keys, 222 of them to undefined: his key log (E4b, JsKeyLog) is the literal's keys in its order,
// each undefined where the literal says so (FighterLiteral, read off the source), so a save writes him as the JS does; a key a later
// statement adds (cannotWield, hidden) is logged at that statement.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Fighters
    {
        // ---- physics.js:73-83 -----------------------------------------------------------------------------------------------------

        /// <summary>BRACES (physics.js:73): the trunk's braces, each with its compliance's key of WORLD (a new array: no static state).</summary>
        private static string[][] Braces() => new[]
        {
            new[] { "lShoulder", "rShoulder", "braceCompliance" }, new[] { "lHip", "rHip", "braceCompliance" },
            new[] { "lShoulder", "lHip", "braceCompliance" }, new[] { "rShoulder", "rHip", "braceCompliance" },
            new[] { "lShoulder", "rHip", "diagonalCompliance" }, new[] { "rShoulder", "lHip", "diagonalCompliance" },
            new[] { "neck", "lHip", "diagonalCompliance" }, new[] { "neck", "rHip", "diagonalCompliance" },
        };

        /// <summary>BONE_LINKS (physics.js:79) (a new array: no static state).</summary>
        private static string[][] BoneLinks() => new[]
        {
            new[] { "neck", "head" }, new[] { "neck", "lShoulder" }, new[] { "neck", "rShoulder" }, new[] { "lShoulder", "lElbow" }, new[] { "rShoulder", "rElbow" },
            new[] { "lElbow", "lHand" }, new[] { "rElbow", "rHand" }, new[] { "pelvis", "neck" }, new[] { "pelvis", "lHip" }, new[] { "pelvis", "rHip" },
            new[] { "lHip", "lKnee" }, new[] { "rHip", "rKnee" }, new[] { "lKnee", "lFoot" }, new[] { "rKnee", "rFoot" },
        };

        // ---- createFighter (physics.js:158) ---------------------------------------------------------------------------------------

        /// <summary>
        /// createFighter(inputs, { id, corner, x, facing, random }) (physics.js:158): his body built from the inputs, standing at rest at (x, 0)
        /// facing `facing`, his style taken up (a mixed style's first by a draw), his weapon and shield in hand, his grenade and belt pistol.
        /// Draws from `random` in the source's order: his life's phases, a mixed style's pick, armFighter's.
        /// </summary>
        public static Fighter CreateFighter(Tables t, MemoTables memo, BodyInputs inputs, int id, string corner, double x, double facing, Rng random)
        {
            BodyModel body = Bodies.BuildBody(t, t.Moves, memo, inputs);
            List<double[]> rest = Pose.RestPose(t, body);
            int count = P.Count;
            StyleSpec own = Arms.StyleOf(t, inputs.Style);
            var fighter = new Fighter
            {
                Id = id,
                Corner = corner,
                Body = body,
                X = new double[count * 3],
                V = new double[count * 3],
                Prev = new double[count * 3],
                InvMass = InverseMasses(body.Masses),
                Radius = ParticleRadii(t, memo, body),
                Constraints = new List<Constraint>(),
                Root = new[] { x, 0.0 },
                RootVelocity = new[] { 0.0, 0.0 },
                Yaw = facing,
                Move = 0,
                Intent = NewIntent(),
                Desired = rest,
                Targets = CopyPoints(rest),
                Feet = null,
                HitAt = Filled(count, -1e9),
                Life = LifePhases(t, random),
                State = FighterStates.Up,
                MotorScale = 1,
                Stamina = 1,
                Injuries = new List<Injury>(),
                // A mixed fighter starts in one of his styles and switches as he goes.
                Mixed = own?.Mix != null ? inputs.Style : null,
                // The style he fights in on foot when he rides with another (loadout.js ridingInputs).
                FootStyle = inputs.FootStyle,
                LegDamage = new Sided<double> { L = 0, R = 0 },
                Damage = new OrderedMap<string, double>(true),
                DamageVersion = 0,
                Broken = new OrderedSet<string>(),
                Limp = new OrderedSet<double>(),
                Knock = new double[] { 0, 0, 0 },
                Stats = new Stats(),
                Contacts = new OrderedSet<string>(),
                AiRoom = null,
                WindDebt = 0,
                Heat = HeatFns.FreshHeat(t.Config),
            };
            // (`style`: after `life` in the literal, so a mixed style's pick is the draw after his life's.)
            fighter.Style = own?.Mix != null ? own.Mix[(int)System.Math.Floor(random.Next() * own.Mix.Length)] : own != null ? inputs.Style : "boxing";
            fighter.JsKeysFrom();
            FighterLiteral.Log(fighter);
            for (int index = 0; index < count; index += 1) SetPoint(fighter.X, index, ToWorld(fighter, rest[index]));
            System.Array.Copy(fighter.X, fighter.Prev, fighter.X.Length);
            Feet.PlantFeet(fighter);
            string[][] links = BoneLinks();
            for (int i = 0; i < links.Length; i++) AddConstraint(t, fighter, links[i][0], links[i][1], 0);
            string[][] braces = Braces();
            for (int i = 0; i < braces.Length; i++) AddConstraint(t, fighter, braces[i][0], braces[i][1], braces[i][2] == "braceCompliance" ? t.Config.World.BraceCompliance : t.Config.World.DiagonalCompliance);
            Arms.ArmFighter(t, memo, fighter, fighter.Style, random);
            fighter.Throwable = ThrowableFns.CarriedThrowable(t, body.Gear);
            fighter.BeltPistol = BeltPistolFns.CarriedPistol(t, body.Gear);
            return fighter;
        }

        /// <summary>`body.masses.map((mass) => 1 / mass)`.</summary>
        private static double[] InverseMasses(double[] masses)
        {
            var inverse = new double[masses.Length];
            for (int i = 0; i < masses.Length; i++) inverse[i] = 1 / masses[i];
            return inverse;
        }

        private static double[] Filled(int count, double value)
        {
            var array = new double[count];
            for (int i = 0; i < count; i++) array[i] = value;
            return array;
        }

        /// <summary>`rest.map((point) => [...point])`.</summary>
        private static List<double[]> CopyPoints(List<double[]> points)
        {
            var copy = new List<double[]>(points.Count);
            for (int i = 0; i < points.Count; i++) copy.Add((double[])points[i].Clone());
            return copy;
        }

        /// <summary>`intent: {}`: an object with no keys (logged so, as later statements add them).</summary>
        private static Intent NewIntent()
        {
            var intent = new Intent();
            intent.JsKeysFrom();
            return intent;
        }

        /// <summary>particleRadii(body) (physics.js:140): each particle's contact radius, the flesh around it (reclothe's too, Revive.cs).</summary>
        internal static double[] ParticleRadii(Tables t, MemoTables memo, BodyModel body)
        {
            OrderedMap<string, Segment> segments = body.Segments;
            var radii = new double[P.Count];
            for (int index = 0; index < P.Count; index++)
            {
                string name = t.Body.Particles[index];
                string side = name.Substring(0, 1);
                double radius;
                if (name == "head") radius = body.Lengths.HeadRadius;
                else if (name == "neck") radius = segments["trunk"].SkinRadius * 0.45;
                else if (name == "pelvis") radius = segments["trunk"].SkinRadius * 0.7;
                else if (name.EndsWith("Shoulder", System.StringComparison.Ordinal)) radius = segments[side + "UpperArm"].SkinRadius * 1.2;
                else if (name.EndsWith("Elbow", System.StringComparison.Ordinal)) radius = segments[side + "Forearm"].SkinRadius;
                else if (name.EndsWith("Hand", System.StringComparison.Ordinal)) radius = FistRadius(t, memo, body);
                else if (name.EndsWith("Hip", System.StringComparison.Ordinal)) radius = segments[side + "Thigh"].SkinRadius;
                else if (name.EndsWith("Knee", System.StringComparison.Ordinal)) radius = segments[side + "Shank"].SkinRadius;
                // The ankle: on the floor through the foot, or through a heel under it.
                else radius = 0.045 + (body.Gear?.HeelLift ?? 0);
                radii[index] = radius;
            }
            return radii;
        }

        /// <summary>fistsOf(body).radius (physics.js:2288): WORLD.fists.gloved's unless his inputs say otherwise, else .bare's.</summary>
        public static double FistRadius(Tables t, MemoTables memo, BodyModel body) =>
            Outfits.GlovedFists(t, memo, body.Inputs) ? t.Config.World.Fists.Gloved.Radius : t.Config.World.Fists.Bare.Radius;

        /// <summary>`P[name]` by a runtime name (body.js:14): its index in PARTICLES.</summary>
        public static int ParticleIndex(Tables t, string name)
        {
            string[] names = t.Body.Particles;
            for (int i = 0; i < names.Length; i++) if (names[i] == name) return i;
            return -1;
        }

        /// <summary>addConstraint(fighter, a, b, compliance) (physics.js:2280): a distance kept at the rest pose's.</summary>
        private static void AddConstraint(Tables t, Fighter fighter, string a, string b, double compliance)
        {
            int i = ParticleIndex(t, a);
            int j = ParticleIndex(t, b);
            double rest = V3.Length(V3.Sub(fighter.Desired[i], fighter.Desired[j]));
            fighter.Constraints.Add(new Constraint { I = i, J = j, Rest = rest, Compliance = compliance });
        }

        /// <summary>life.js:38 lifePhases(random): his idle's phases (one draw per period), bounce and feint offset, in that order.</summary>
        private static Life LifePhases(Tables t, Rng random)
        {
            LifeTable life = t.Life;
            var phases = new double[life.Periods.Length];
            for (int i = 0; i < phases.Length; i++) phases[i] = random.Next() * System.Math.PI * 2;
            double bounceHz = life.BounceHzMin + random.Next() * life.BounceHzRange;
            double feintOffset = random.Next() * life.FeintEvery;
            return new Life { Phases = phases, BounceHz = bounceHz, FeintOffset = feintOffset };
        }

        // ---- placing (physics.js:2109-2143) ---------------------------------------------------------------------------------------

        /// <summary>placeFighter(fighter, x, z = fighter.root[1]) (physics.js:2109): every particle moved by as much as his root, his feet planted again.</summary>
        public static void PlaceFighter(Fighter fighter, double x, double? zGiven = null)
        {
            double z = zGiven ?? fighter.Root[1];
            double dx = x - fighter.Root[0];
            double dz = z - fighter.Root[1];
            fighter.Root = new[] { x, z };
            for (int index = 0; index < fighter.X.Length; index += 3)
            {
                fighter.X[index] += dx;
                fighter.X[index + 2] += dz;
                fighter.Prev[index] += dx;
                fighter.Prev[index + 2] += dz;
            }
            Feet.PlantFeet(fighter);
        }

        /// <summary>placeOnFloor(fighter, x, z, floor, yaw) (physics.js:2126): placed, his stance lifted to the floor's height, facing `yaw`.</summary>
        public static void PlaceOnFloor(Fighter fighter, double x, double z, double floor, double yaw)
        {
            PlaceFighter(fighter, x, z);
            double rise = floor - (fighter.Lift ?? 0);
            for (int index = 1; index < fighter.X.Length; index += 3)
            {
                fighter.X[index] += rise;
                fighter.Prev[index] += rise;
            }
            fighter.Lift = floor;
            fighter.Yaw = yaw;
            Feet.PlantFeet(fighter);
        }

        // ---- frames (physics.js:2801-2823) ----------------------------------------------------------------------------------------

        /// <summary>point(array, index) (physics.js:2801): particle `index` of a flat array, a new [x, y, z].</summary>
        public static double[] Point(double[] array, int index) => new[] { array[index * 3], array[index * 3 + 1], array[index * 3 + 2] };

        /// <summary>setPoint(array, index, value) (physics.js:2810).</summary>
        public static void SetPoint(double[] array, int index, double[] value)
        {
            array[index * 3] = value[0];
            array[index * 3 + 1] = value[1];
            array[index * 3 + 2] = value[2];
        }

        /// <summary>toWorld(fighter, local) (physics.js:2815): a point of his stance frame in the world (on horseback lifted to the saddle).</summary>
        public static double[] ToWorld(Fighter fighter, double[] local)
        {
            double[] turned = Yaw.Rotate(local, fighter.Yaw);
            return new[] { fighter.Root[0] + turned[0], turned[1] + (fighter.Lift ?? 0), fighter.Root[1] + turned[2] };
        }

        /// <summary>toLocal(fighter, world) (physics.js:2820): a world point in his stance frame.</summary>
        public static double[] ToLocal(Fighter fighter, double[] at) =>
            Yaw.Rotate(new[] { at[0] - fighter.Root[0], at[1] - (fighter.Lift ?? 0), at[2] - fighter.Root[1] }, -fighter.Yaw);

        /// <summary>ToWorld in a slot of <paramref name="v"/>.</summary>
        internal static double[] ToWorld(V3Pool v, Fighter fighter, double[] local)
        {
            double[] turned = v.YawRotate(local, fighter.Yaw);
            turned[0] = fighter.Root[0] + turned[0];
            turned[1] = turned[1] + (fighter.Lift ?? 0);
            turned[2] = fighter.Root[1] + turned[2];
            return turned;
        }

        /// <summary>ToLocal in a slot of <paramref name="v"/>.</summary>
        internal static double[] ToLocal(V3Pool v, Fighter fighter, double[] at) =>
            v.YawRotate(at[0] - fighter.Root[0], at[1] - (fighter.Lift ?? 0), at[2] - fighter.Root[1], -fighter.Yaw);

        /// <summary>`${side}Hand`, `${side}Knee`, `${side}Foot`: the keys of the two sides without a text made each time.</summary>
        internal static string HandKey(string side) => side == "l" ? "lHand" : side == "r" ? "rHand" : side + "Hand";
        internal static string KneeKey(string side) => side == "l" ? "lKnee" : side == "r" ? "rKnee" : side + "Knee";
        internal static string FootKey(string side) => side == "l" ? "lFoot" : side == "r" ? "rFoot" : side + "Foot";
        internal static string HipKey(string side) => side == "l" ? "lHip" : side == "r" ? "rHip" : side + "Hip";
    }

    /// <summary>life.js LIFE: the numbers lifePhases reads (the rest come with idleMotion, C7.3b), in the source's values.</summary>
    public sealed class LifeTable
    {
        /// <summary>LIFE.periods (s): one phase each.</summary>
        public readonly double[] Periods = { 1.7, 2.9, 4.3, 3.3, 2.3, 5.1, 1.9, 3.7, 2.7, 4.7, 2.1, 3.1, 6.1, 5.7 };
        /// <summary>LIFE.bounceHz { min, range }.</summary>
        public readonly double BounceHzMin = 1.6;
        public readonly double BounceHzRange = 0.5;
        /// <summary>LIFE.feintEvery (s).</summary>
        public readonly double FeintEvery = 2.4;
    }
}
