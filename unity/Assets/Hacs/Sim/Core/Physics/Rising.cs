// src/physics/rising.js (slice C7.5a): getting up off the floor, as a body does it, stage by stage (gather, roll, push, step, kneel,
// stand), each a pose the muscles chase, its pace the margin of what his limbs can push now over what the stage asks (WORLD.rise).
// All of the module but supportLimit and the three things only it uses (bracedOn, PUSHES, FEET), which slice C7.2 ports
// (Physics/SupportLimit.cs). No module state in the source (its constants are recomputed here as small functions). Functions that
// take no world in the source take the Tables first (ENGINE-DESIGN 1.2). Calls into other slices' code: DownUpPlaceholders.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using static Hacs.Sim.Physics.DownUpPlaceholders;

namespace Hacs.Sim.Physics
{
    /// <summary>riseForces' result: what each limb can push with now (N), and his weight with all he wears (N).</summary>
    public sealed class RiseForces
    {
        public Sided<double> Arm;
        public Sided<double> Leg;
        public double Weight;
    }

    /// <summary>riseMargins' result: `{ braced, lead, push, step, kneel, stand }`.</summary>
    public sealed class RiseMargins
    {
        public bool Braced;
        public string Lead;
        public double Push;
        public double Step;
        public double Kneel;
        public double Stand;

        /// <summary>`margins[stage]` for a lifting stage.</summary>
        public double Of(string stage)
        {
            switch (stage)
            {
                case "push": return Push;
                case "step": return Step;
                case "kneel": return Kneel;
                case "stand": return Stand;
                default: throw new System.ArgumentException("not a lifting stage: " + stage);
            }
        }
    }

    /// <summary>liftMargin's result: `{ legs, arms, kg }`.</summary>
    public sealed class LiftMargin
    {
        public double Legs;
        public double Arms;
        public double Kg;
    }

    public static class Rising
    {
        // ---- the module's constants (rising.js:31-35, :336-337, :454) ----

        /// <summary>OTHER (:33): the other side.</summary>
        private static string Other(string side) => side == "l" ? "r" : side == "r" ? "l" : throw new System.ArgumentException(side);

        private static double Ease(double u) => u * u * (3 - 2 * u);

        private static double EaseRate(double u) => 6 * u * (1 - u);

        /// <summary>ARMS (:337): the hands and elbows.</summary>
        private static bool IsArm(int index) => index == P.LHand || index == P.LElbow || index == P.RHand || index == P.RElbow;

        /// <summary>LIFTING (:454): the stages that lift him.</summary>
        private static bool Lifting(string stage) => stage == "push" || stage == "step" || stage == "kneel" || stage == "stand";

        internal static int Hand(string side) => side == "l" ? P.LHand : P.RHand;
        internal static int Elbow(string side) => side == "l" ? P.LElbow : P.RElbow;
        internal static int Shoulder(string side) => side == "l" ? P.LShoulder : P.RShoulder;
        internal static int Hip(string side) => side == "l" ? P.LHip : P.RHip;
        internal static int Knee(string side) => side == "l" ? P.LKnee : P.RKnee;
        internal static int Foot(string side) => side == "l" ? P.LFoot : P.RFoot;

        /// <summary>`sided[side]`.</summary>
        internal static double Of(Sided<double> sided, string side) => side == "l" ? sided.L : sided.R;

        private static double Sum(double[] values)
        {
            double sum = 0;
            for (int i = 0; i < values.Length; i++) sum = sum + values[i];
            return sum;
        }

        private static List<double[]> NewPose() => new List<double[]>(new double[P.Count][]);

        // ---- exports ----

        /// <summary>
        /// rising.js:42 restedToRise: has he come to rest on the floor (or waited as long as he will)? Called each step while down;
        /// measured by how far the parts really moved since the last step.
        /// </summary>
        public static bool RestedToRise(Tables t, Fighter fighter, double dt)
        {
            CfgWorldRise spec = t.Config.World.Rise;
            double[] last = fighter.RestAt;
            double[] x = fighter.X;
            double fastest = double.PositiveInfinity;
            if (last != null)
            {
                fastest = 0;
                for (int index = 0; index < P.Count * 3; index += 3)
                    fastest = Js.Max(fastest, JsMath.Hypot(x[index] - last[index], x[index + 1] - last[index + 1], x[index + 2] - last[index + 2]) / dt);
            }
            fighter.RestAt = (double[])x.Clone();
            fighter.RestFor = fastest < spec.RestSpeed ? (fighter.RestFor ?? 0) + dt : 0;
            return fighter.RestFor >= spec.RestSeconds || -fighter.DownTimer >= spec.WaitMost;
        }

        /// <summary>
        /// rising.js:61 riseForces: what each limb can push with now (N), an arm through its hand, a leg through its foot, each as sound
        /// as it is (limbShares), at `strength` of the whole; and his weight with all he wears.
        /// </summary>
        public static RiseForces RiseForces(World world, Fighter fighter, double strength = 1)
        {
            Tables t = world.Tables;
            BodyModel body = fighter.Body;
            double[] force = body.MuscleForce ?? body.MotorForce;
            Shares shares = Motors.LimbShares(world, fighter);
            double pushShare = t.Config.World.Rise.PushShare;
            double Arm(string side) => (force[Hand(side)] + force[Elbow(side)]) * pushShare * Of(shares.Arm, side) * strength;
            double Leg(string side) => (force[P.Pelvis] * 0.5 + force[Knee(side)] + force[Foot(side)] * 0.5) * Of(shares.Leg, side) * strength;
            return new RiseForces
            {
                Arm = new Sided<double> { L = Arm("l"), R = Arm("r") },
                Leg = new Sided<double> { L = Leg("l"), R = Leg("r") },
                Weight = Sum(body.Masses) * t.Config.World.Gravity,
            };
        }

        /// <summary>
        /// rising.js:76 riseMargins: what his limbs can do in each lifting stage over what it asks (WORLD.rise.asks). `lead` null is the
        /// source's default, the stronger leg.
        /// </summary>
        public static RiseMargins RiseMargins(World world, Fighter fighter, double strength = 1, string lead = null)
        {
            Tables t = world.Tables;
            lead ??= StrongerLeg(world, fighter);
            CfgWorldRise spec = t.Config.World.Rise;
            // On ground that grips less (`fighter.mired.footing`), only that share of the push lifts him.
            RiseForces forces = RiseForces(world, fighter, strength * (fighter.Mired?.Footing ?? 1));
            Sided<double> arm = forces.Arm, leg = forces.Leg;
            double weight = forces.Weight;
            double arms = arm.L + arm.R;
            double legs = leg.L + leg.R;
            string rear = Other(lead);
            double stand = (Of(leg, lead) + spec.RearShare * Of(leg, rear)) / (spec.Asks.Stand * weight);
            bool braced = stand < spec.BraceBelow;
            double brace = braced ? spec.BraceShare * arms : 0;
            return new RiseMargins
            {
                Braced = braced,
                Lead = lead,
                Push = (arms + spec.LegsInPush * legs) / (spec.Asks.Push * weight),
                Step = (arms + spec.RearShare * Of(leg, lead)) / (spec.Asks.Step * weight),
                Kneel = (Of(leg, lead) + spec.RearShare * Of(leg, rear) + brace) / (spec.Asks.Kneel * weight),
                Stand = (Of(leg, lead) + spec.RearShare * Of(leg, rear) + brace) / (spec.Asks.Stand * weight),
            };
        }

        /// <summary>rising.js:97 strongerLeg: the leg he comes up on (a hurt one is the one he kneels on); the left if they are alike.</summary>
        private static string StrongerLeg(World world, Fighter fighter)
        {
            Shares shares = Motors.LimbShares(world, fighter);
            return shares.Leg.R > shares.Leg.L + 0.05 ? "r" : "l";
        }

        /// <summary>rising.js:106 stagePace: how much longer than its own time a stage takes at this margin (WORLD.rise.pace).</summary>
        public static double StagePace(Tables t, double margin)
        {
            CfgWorldRise rise = t.Config.World.Rise;
            CfgWorldRisePace pace = rise.Pace;
            if (margin >= pace.Easy) return 1;
            if (margin <= pace.Low) return rise.Slowest;
            return Js.Min(rise.Slowest, 1 + (pace.K * (pace.Easy - margin)) / (margin - pace.Low));
        }

        /// <summary>
        /// rising.js:119 beginRise: the stages laid out from how he lies; he will rise facing the way his head lies from his hips.
        /// `fromKnees`: on his hands and knees already (crawling), he starts by bringing a foot through.
        /// </summary>
        public static void BeginRise(World world, Fighter fighter, bool fromKnees = false)
        {
            Tables t = world.Tables;
            CfgWorldRise spec = t.Config.World.Rise;
            double[] pelvis = Point(fighter.X, P.Pelvis);
            double[] neck = Point(fighter.X, P.Neck);
            double[] trunk = V3.Sub(neck, pelvis);
            double[] heading = { trunk[0], 0, trunk[2] };
            if (JsMath.Hypot(heading[0], heading[2]) < 0.3 * V3.Length(trunk))
            {
                // Sitting up: forward is where his belly faces.
                double[] left = V3.Sub(Point(fighter.X, P.LHip), Point(fighter.X, P.RHip));
                heading = V3.Cross(V3.Normalize(trunk), left);
                heading[1] = 0;
            }
            if (JsMath.Hypot(heading[0], heading[2]) < 1e-6) heading = new[] { JsMath.Cos(fighter.Yaw), 0, -JsMath.Sin(fighter.Yaw) };
            heading = V3.Normalize(heading);
            fighter.Yaw = JsMath.Atan2(-heading[2], heading[0]);
            // On hands and knees his hips are over his knees, a little behind where he will stand.
            double ahead = spec.KneesBack * fighter.Body.HeightM.Value;
            fighter.Root = new[] { pelvis[0] + heading[0] * ahead, pelvis[2] + heading[2] * ahead };
            List<double[]> from = NewPose();
            for (int index = 0; index < P.Count; index++) from[index] = Point(fighter.X, index);
            string lead = StrongerLeg(world, fighter);
            fighter.Rise = new Rise
            {
                Stage = "gather", T = 0, Elapsed = 0, Seconds = spec.Seconds.Gather, From = from, To = TidyPose(fighter, from), Roll = null,
                Lead = lead, Braced = false, Tries = fighter.RiseTries ?? 0,
            };
            fighter.RiseFloor = fighter.Lift ?? 0;
            fighter.RollsRound = fighter.RollsX = fighter.RollsZ = 0;
            // (rising.js:139-141 add `rise`, `motorScale` and `restAt` in this order where he lacks them; `restAt` holds null: E4b key log.)
            fighter.JsSet("rise");
            fighter.MotorScale = spec.StrengthFrom;
            fighter.JsSet("motorScale");
            fighter.RestAt = null;
            fighter.JsSet("restAt");
            if (fromKnees)
            {
                fighter.Rise.Stage = "step";
                fighter.Rise.To = Local(fighter, FootThrough(world, fighter, lead));
                fighter.Rise.Seconds = spec.Seconds.Step;
                fighter.MotorScale = Js.Max(fighter.MotorScale, 0.8);
            }
        }

        /// <summary>rising.js:149 tidyPose: lying straight, the trunk where it lies, arms along its sides, legs straight down from the hips.</summary>
        private static List<double[]> TidyPose(Fighter fighter, List<double[]> at)
        {
            Lengths L = fighter.Body.Lengths;
            List<double[]> output = NewPose();
            for (int i = 0; i < at.Count; i++) output[i] = (double[])at[i].Clone();
            double[] pelvis = at[P.Pelvis];
            double[] neck = at[P.Neck];
            double[] down = V3.Normalize(V3.Sub(pelvis, neck));
            for (int s = 0; s < 2; s++)
            {
                string side = s == 0 ? "l" : "r";
                double[] shoulder = at[Shoulder(side)];
                double[] outward = V3.Normalize(V3.Sub(shoulder, neck));
                double[] arm = V3.Normalize(V3.Add(down, V3.Scale(outward, 0.25)));
                output[Elbow(side)] = V3.Add(shoulder, V3.Scale(arm, L.UpperArm));
                output[Hand(side)] = V3.Add(output[Elbow(side)], V3.Scale(arm, L.ForearmToFist));
                double[] hip = at[Hip(side)];
                double[] leg = V3.Normalize(V3.Add(down, V3.Scale(V3.Normalize(V3.Sub(hip, pelvis)), 0.1)));
                output[Knee(side)] = V3.Add(hip, V3.Scale(leg, L.Thigh));
                output[Foot(side)] = V3.Add(output[Knee(side)], V3.Scale(leg, L.Shank));
            }
            return OnFloor(fighter, output);
        }

        /// <summary>rising.js:169 onFloor: no part below its own radius over his floor.</summary>
        private static List<double[]> OnFloor(Fighter fighter, List<double[]> positions)
        {
            var output = new List<double[]>(positions.Count);
            for (int index = 0; index < positions.Count; index++)
            {
                double[] position = positions[index];
                output.Add(new[] { position[0], Js.Max(position[1], fighter.Radius[index] + (fighter.Lift ?? 0)), position[2] });
            }
            return output;
        }

        /// <summary>rising.js:174 trunkFrame: the trunk's axis (hips to neck), its left (across the hips) and front (the belly's way).</summary>
        private static void TrunkFrame(List<double[]> at, out double[] axis, out double[] left, out double[] front)
        {
            axis = V3.Normalize(V3.Sub(at[P.Neck], at[P.Pelvis]));
            double[] across = V3.Sub(at[P.LHip], at[P.RHip]);
            left = V3.Normalize(V3.Sub(across, V3.Scale(axis, V3.Dot(across, axis))));
            front = V3.Cross(axis, left);
        }

        /// <summary>
        /// rising.js:189 rollAngle: the roll onto his front, the angle about the trunk that turns his chest to the floor; of the two ways
        /// round the shorter, unless he lies near enough flat on his back (WORLD.rise.roll).
        /// </summary>
        private static double RollAngle(World world, Fighter fighter, List<double[]> at)
        {
            Tables t = world.Tables;
            TrunkFrame(at, out double[] axis, out double[] left, out double[] front);
            double[] floorward = V3.Sub(new double[] { 0, -1, 0 }, V3.Scale(axis, -axis[1]));
            if (V3.Length(floorward) < 1e-6) return 0;
            double[] down = V3.Normalize(floorward);
            double angle = JsMath.Atan2(V3.Dot(V3.Cross(front, down), axis), V3.Dot(front, down));
            CfgWorldRiseRoll spec = t.Config.World.Rise.Roll;
            if (System.Math.Abs(angle) < spec.ChoiceFrom) return angle;
            double other = angle - Js.Sign(angle) * 2 * System.Math.PI;
            // The side that goes down first turning by `turn`: the left if the left hip sinks.
            string SideDown(double turn) => Joints.TurnAbout(left, axis, Js.Sign(turn) * 0.1)[1] < left[1] ? "l" : "r";
            double[] centre = V3.Lerp(at[P.Pelvis], at[P.Neck], 0.5);
            double[] masses = fighter.Body.Masses;
            double limbs = 0;
            double kg = 0;
            int[] names = { P.LHand, P.RHand, P.LElbow, P.RElbow, P.LKnee, P.RKnee, P.LFoot, P.RFoot };
            for (int n = 0; n < names.Length; n++)
            {
                limbs += V3.Dot(V3.Sub(at[names[n]], centre), left) * masses[names[n]];
                kg += masses[names[n]];
            }
            // How far (m) his limbs lie to his left of his trunk.
            double lean = limbs / kg;
            Shares shares = Motors.LimbShares(world, fighter);
            double Cost(double turn)
            {
                string side = SideDown(turn);
                double held = fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Main == side ? spec.Weapon : 0;
                return System.Math.Abs(turn) / System.Math.PI + spec.BadArm * (1 - Of(shares.Arm, side)) + held - spec.Limbs * (side == "l" ? lean : -lean) / fighter.Body.HeightM.Value;
            }
            return Cost(other) < Cost(angle) ? other : angle;
        }

        /// <summary>rising.js:220 handsAndKnees: on hands and knees, in his own frame. A broken arm hangs; the other hand goes in under his chest.</summary>
        private static List<double[]> HandsAndKnees(World world, Fighter fighter)
        {
            Tables t = world.Tables;
            CfgWorldRise spec = t.Config.World.Rise;
            Lengths L = fighter.Body.Lengths;
            double H = fighter.Body.HeightM.Value;
            double[] r = fighter.Radius;
            List<double[]> output = NewPose();
            double knees = -spec.KneesBack * H;
            double hipHeight = r[P.LKnee] + L.Thigh * 0.97;
            double shoulderHeight = r[P.LHand] + (L.UpperArm + L.ForearmToFist) * 0.95;
            double rise = Js.Min(L.Trunk * 0.9, shoulderHeight - hipHeight);
            double[] along = V3.Normalize(new[] { JsMath.Sqrt(Js.Max(0, L.Trunk * L.Trunk - rise * rise)), rise, 0 });
            double[] pelvis = { knees, hipHeight, 0 };
            double[] neck = V3.Add(pelvis, V3.Scale(along, L.Trunk));
            output[P.Pelvis] = pelvis;
            output[P.Neck] = neck;
            output[P.Head] = V3.Add(neck, V3.Scale(V3.Normalize(V3.Add(along, new[] { 0, 0.25, 0 })), L.NeckToHead));
            Shares shares = Motors.LimbShares(world, fighter);
            bool oneArm = shares.Arm.L < 0.05 || shares.Arm.R < 0.05;
            for (int s = 0; s < 2; s++)
            {
                string side = s == 0 ? "l" : "r";
                double sign = s == 0 ? 1 : -1;
                double z = (sign * L.HipSpan) / 2;
                output[Hip(side)] = new[] { knees, hipHeight, z };
                output[Knee(side)] = new[] { knees, r[Knee(side)], z };
                output[Foot(side)] = new[] { knees - L.Shank * 0.95, r[Foot(side)], z * 1.1 };
                double[] shoulder = V3.Add(V3.Sub(neck, V3.Scale(along, 0.025 * H)), new[] { 0, 0, (sign * L.ShoulderSpan) / 2 });
                output[Shoulder(side)] = shoulder;
                // One arm to push on: its hand in under the middle of his chest, a tripod with the knees.
                double[] hand = { shoulder[0] + 0.02 * H, r[Hand(side)], oneArm ? shoulder[2] * spec.OneArmIn : shoulder[2] };
                output[Hand(side)] = hand;
                output[Elbow(side)] = TwoBoneIK(shoulder, hand, L.UpperArm, L.ForearmToFist, new[] { -0.3, 0, sign });
            }
            return output;
        }

        /// <summary>rising.js:253 footThrough: still on his hands and the rear knee, the lead foot brought through and planted under him.</summary>
        private static List<double[]> FootThrough(World world, Fighter fighter, string lead)
        {
            Tables t = world.Tables;
            List<double[]> output = HandsAndKnees(world, fighter);
            Lengths L = fighter.Body.Lengths;
            double H = fighter.Body.HeightM.Value;
            double sign = lead == "l" ? 1 : -1;
            double knees = -t.Config.World.Rise.KneesBack * H;
            double[] foot = { knees + 0.03 * H + L.Thigh * 0.85, L.Ankle, sign * (L.HipSpan / 2) * 1.3 };
            output[Foot(lead)] = foot;
            output[Knee(lead)] = TwoBoneIK(output[Hip(lead)], foot, L.Thigh, L.Shank, new[] { 1, 1, sign * 0.3 });
            return output;
        }

        /// <summary>
        /// rising.js:271 kneeling: on one knee, the lead foot planted, the rear knee still down, the trunk up over the hips; `braced`, both
        /// hands pressing on the lead knee, else off the floor, forward of his hips, ready.
        /// </summary>
        private static List<double[]> Kneeling(Tables t, Fighter fighter, string lead, bool braced)
        {
            CfgWorldRise spec = t.Config.World.Rise;
            Lengths L = fighter.Body.Lengths;
            double H = fighter.Body.HeightM.Value;
            double[] r = fighter.Radius;
            List<double[]> output = NewPose();
            string rear = Other(lead);
            double sign = lead == "l" ? 1 : -1;
            double knees = -spec.KneesBack * H;
            double half = L.HipSpan / 2;
            double hipHeight = r[Knee(rear)] + L.Thigh * 0.95;
            double[] pelvis = { knees + 0.03 * H, hipHeight, 0 };
            output[P.Pelvis] = pelvis;
            output[Hip(rear)] = new[] { pelvis[0], hipHeight, -sign * half };
            output[Hip(lead)] = new[] { pelvis[0], hipHeight, sign * half };
            output[Knee(rear)] = new[] { knees, r[Knee(rear)], -sign * half };
            output[Foot(rear)] = new[] { knees - L.Shank * 0.95, r[Foot(rear)], -sign * half };
            double[] leadFoot = { pelvis[0] + L.Thigh * 0.85, L.Ankle, sign * half * 1.3 };
            output[Foot(lead)] = leadFoot;
            output[Knee(lead)] = TwoBoneIK(output[Hip(lead)], leadFoot, L.Thigh, L.Shank, new[] { 1, 1, sign * 0.3 });
            double lean = braced ? spec.KneelLean : spec.KneelLeanFree;
            double[] along = { JsMath.Sin(lean), JsMath.Cos(lean), 0 };
            double[] neck = V3.Add(pelvis, V3.Scale(along, L.Trunk));
            output[P.Neck] = neck;
            output[P.Head] = V3.Add(neck, V3.Scale(V3.Normalize(V3.Add(along, new[] { 0.1, 0, 0 })), L.NeckToHead));
            double[] knee = output[Knee(lead)];
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "l" : "r";
                double s = i == 0 ? 1 : -1;
                double[] shoulder = V3.Add(V3.Sub(neck, V3.Scale(along, 0.025 * H)), new[] { 0, 0, (s * L.ShoulderSpan) / 2 });
                output[Shoulder(side)] = shoulder;
                double[] wanted = braced
                    ? side == lead ? V3.Add(knee, new[] { 0, r[Hand(side)], 0 }) : V3.Add(V3.Lerp(output[Hip(lead)], knee, 0.6), new[] { 0, r[Hand(side)], 0 })
                    : V3.Add(shoulder, new[] { 0.16 * H, -0.24 * H, -s * 0.03 * H });
                double[] hand = ClampReach(shoulder, wanted, (L.UpperArm + L.ForearmToFist) * 0.98);
                output[Hand(side)] = hand;
                output[Elbow(side)] = TwoBoneIK(shoulder, hand, L.UpperArm, L.ForearmToFist, new[] { -0.3, -0.5, s });
            }
            return output;
        }

        /// <summary>rising.js:309 local: a pose in his own frame to the world's, on his floor.</summary>
        private static List<double[]> Local(Fighter fighter, List<double[]> positions)
        {
            var world = new List<double[]>(positions.Count);
            for (int i = 0; i < positions.Count; i++) world.Add(ToWorld(fighter, positions[i]));
            return OnFloor(fighter, world);
        }

        /// <summary>
        /// How far his floor has gone down (or up) under him since the stage he is in began (m). The points of a stage are where his parts were and where
        /// they are to come, taken once as it begins: heights over the floor he lay on then. A man getting up who is moved meanwhile (shoved, dragged by a
        /// press, slid off a bank) to where the floor is lower has no ground at those heights: his muscles do not hold him up over a ditch at the bank's
        /// height (Cerignola, 12-25: a pikeman of the rear rank hung over the ditch for a second and a half, his feet 1.4 m over its floor), so the points
        /// go with his floor and he comes down onto it.
        /// </summary>
        private static double Fallen(Fighter fighter) => double.IsNaN(fighter.RiseFloor) ? 0 : (fighter.Lift ?? 0) - fighter.RiseFloor;

        private static double[] Over(double[] point, double fallen) => fallen == 0 ? point : new[] { point[0], point[1] + fallen, point[2] };

        // ---- looking to himself while he gets up (Unity's own; AiFns.Rising.cs, ControlFns.Act.cs) ----

        /// <summary>Whether he is up as far as one knee: his hands off the floor, free for his guard.</summary>
        internal static bool OnHisKnee(Fighter fighter) => fighter.State == FighterStates.Rising && fighter.DiveRoll == null && (fighter.Rise?.Stage == "kneel" || fighter.Rise?.Stage == "stand");

        /// <summary>Lying on the floor awake and come to rest from his fall, whole enough to turn over.</summary>
        internal static bool LiesAwake(World world, Fighter fighter) => fighter.State == FighterStates.Down && !JsValueRead.Truthy(fighter.Fainted) && fighter.Crawling != true && fighter.Yielded == null && fighter.Dormant != true
            // (Not one still out of himself from the blow that put him down: for as long as it holds him down over what a mere fall does, and while his head swims.)
            // (Nor one with a leg or his neck broken, who will not stand on it: Timers has him crawl or fight from the ground.)
            && !RootsFeetPlaceholders.LegBroken(world, fighter) && !fighter.Broken.Contains("neck")
            && fighter.DownTimer <= world.Tables.Config.World.Balance.FallSeconds && Knocks.DazedShare(fighter) < 0.5 && JsMath.Hypot(fighter.V[P.Pelvis * 3], fighter.V[P.Pelvis * 3 + 1], fighter.V[P.Pelvis * 3 + 2]) < 0.5;

        /// <summary>Whether the man come to finish him is down on him already, a knee on his body: he does not roll from under that.</summary>
        internal static bool KneltOn(World world, Fighter fighter) => KneelerOn(world, fighter) != null;

        /// <summary>The man down on him to finish him, or null.</summary>
        internal static Fighter KneelerOn(World world, Fighter fighter)
        {
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Finisher finisher = world.Fighters[i].Finisher;
                if (finisher != null && world.Fighters[i].State == FighterStates.Up && finisher.Target == fighter.Id && !finisher.Standing && (finisher.Phase == "kneel" || finisher.Phase == "thrust") && OverHim(world, world.Fighters[i], fighter, true)) return world.Fighters[i];
            }
            return null;
        }

        /// <summary>Whether he is near enough to the man's trunk for his knee to be on it and his point to reach it: where he kneels for it (FINISHER.standOff), or as near to that as he takes for there (`arrived`); once down on him
        /// (`kept`), till the man is an arm's length beyond that place (he sits back on his heels, and the man under him stirs).</summary>
        internal static bool OverHim(World world, Fighter over, Fighter man, bool kept = false)
        {
            double ax = man.X[P.Pelvis * 3], az = man.X[P.Pelvis * 3 + 2], bx = man.X[P.Neck * 3] - ax, bz = man.X[P.Neck * 3 + 2] - az;
            double x = over.X[P.Pelvis * 3] - ax, z = over.X[P.Pelvis * 3 + 2] - az, long2 = bx * bx + bz * bz;
            double s = long2 > 1e-9 ? Js.Max(0, Js.Min(1, (x * bx + z * bz) / long2)) : 0;
            var spec = world.Tables.Finisher.Finisher;
            return JsMath.Hypot(x - bx * s, z - bz * s) <= spec.StandOff + (kept ? over.Body.Reach.Value : spec.Arrived);
        }

        /// <summary>Getting up, his hands still on the floor (or rolling over it): a man come to finish him still has him on the floor, and goes down on him there.</summary>
        internal static bool HandsOnFloor(Fighter fighter) => fighter.State == FighterStates.Rising && fighter.DiveRoll == null && fighter.Rise != null && !OnHisKnee(fighter);

        /// <summary>
        /// Whether a man on the floor can lift the man on him off. Beneath, he has his muscles alone (the man without his kit), by the strength his wind leaves him, his skill in a hold over the other's and
        /// his footing. Over him bears all the other weighs, kit and all, as well as his own wind lets him keep it there. In shirts an even match; in harness he beneath must be much the fresher.
        /// </summary>
        private static bool LiftsOff(World world, Fighter fighter, Fighter over) =>
            fighter.Body.BodyMassKg.Value * Overdraft.FatigueScale(world.Tables.Config, fighter.Stamina) * Grappling.GrappleEdge(world.Tables, fighter, over) * (fighter.Mired?.Footing ?? 1)
            > over.Body.MassKg.Value * Overdraft.FatigueScale(world.Tables.Config, over.Stamina);

        /// <summary>
        /// A man come down on him as he gets up, hands on the floor: borne flat again under the knee, unless he is rolling out from under it, or lifts him off (then he goes on getting up, and the other is left standing).
        /// </summary>
        internal static void BorneDown(World world, Fighter fighter, Fighter over)
        {
            if (!HandsOnFloor(fighter) || fighter.RollsRound != 0 || LiftsOff(world, fighter, over)) return;
            fighter.State = FighterStates.Down;
            fighter.MotorScale = 0;
            fighter.RestFor = 0;
            fighter.Rise = null;
            fighter.JsSet("rise");
            fighter.RollsRound = fighter.RollsX = fighter.RollsZ = 0;
            fighter.TriedRise = true;
            fighter.DownTimer = world.Tables.Config.World.Pin.Retry;
        }

        /// <summary>
        /// Under the man come to finish him, awake, he catches the hand with the dagger and bridges. The point not on its way yet is held off a moment, once for each stab (he does not lie still for it: FINISHER.settleMost);
        /// and if he can lift him, he throws him off. It costs him an evasion's breath for each of the two men he lifts. False: there is none on him, or he has not the breath.
        /// </summary>
        private static bool Heave(World world, Fighter fighter)
        {
            Fighter over = KneelerOn(world, fighter);
            double cost = RollCost(world, fighter) * (1 + over?.Body.MassKg.Value / fighter.Body.MassKg.Value ?? 1);
            if (over == null || fighter.Stamina < cost) return false;
            bool off = LiftsOff(world, fighter, over);
            IntentFns.DrawStamina(world, fighter, cost);
            Finisher finisher = over.Finisher;
            if (off)
            {
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "pinBroken", Fighter = fighter.Id, Attacker = over.Id, Effects = new List<string> { "heaves him off" } });
                Balance.Fall(world, over, "thrown off");
            }
            else if (!finisher.HeldOff && (over.Punch == null ? finisher.ThrustAt == null : over.Punch == finisher.Punch && over.Punch.T < (over.Punch.Spec.Windup ?? 0)))
            {
                finisher.HeldOff = true;
                over.Punch = null;
                over.JsSet("punch");
                finisher.Punch = null;
                finisher.ThrustAt = null;
                finisher.T = -world.Tables.Finisher.Finisher.SettleMost;
            }
            return true;
        }

        /// <summary>The breath a roll over the floor costs him: an evasion's, by the weight he has on him.</summary>
        private static double RollCost(World world, Fighter fighter) =>
            world.Tables.Config.World.Overdraft.DefenceCost / fighter.Body.Aerobic.Value * fighter.Body.MassKg.Value / fighter.Body.BodyMassKg.Value;

        /// <summary>He wards as he gets up: his arms go where his guard has them, over his hips as they are now, and press on no knee.</summary>
        private static bool Wards(Fighter fighter) => fighter.Defence != null && OnHisKnee(fighter);

        /// <summary>
        /// Lying, or with his hands still on the floor, he drops flat and rolls over the floor, about once round, the way `from` ([x, z]) points as nearly as his body lies to it: as far as his trunk's own girth
        /// carries him. It costs him the breath of an evasion, by the weight he has on him. False: he is past that, at it already, held, or has not the breath.
        /// </summary>
        internal static bool RollAway(World world, Fighter fighter, double[] from)
        {
            // (Lying there, he need not first be getting up: he turns over with what the fall has left him.)
            bool lies = LiesAwake(world, fighter);
            if (KneltOn(world, fighter)) return lies && Heave(world, fighter);
            if (lies && (fighter.Netted != null || RootsFeetPlaceholders.PinnedBy(world, fighter).Count > 0 || fighter.Stamina < RollCost(world, fighter))) return false;
            if (lies)
            {
                fighter.State = FighterStates.Rising;
                BeginRise(world, fighter);
            }
            if (fighter.State != FighterStates.Rising || fighter.DiveRoll != null || fighter.Rise == null || OnHisKnee(fighter) || fighter.RollsRound != 0 || fighter.Netted != null || RootsFeetPlaceholders.PinnedBy(world, fighter).Count > 0) return false;
            BodyModel body = fighter.Body;
            double cost = RollCost(world, fighter);
            if (fighter.Stamina < cost) return false;
            IntentFns.DrawStamina(world, fighter, cost);
            double elapsed = fighter.Rise.Elapsed;
            BeginRise(world, fighter);
            fighter.Rise.Elapsed = elapsed;
            double[] trunk = V3.Sub(Point(fighter.X, P.Neck), Point(fighter.X, P.Pelvis));
            // (Rolling without slipping he goes to the side his turn takes his back: the axis crossed with up.)
            double sideX = -trunk[2], sideZ = trunk[0], size = JsMath.Hypot(sideX, sideZ);
            if (size < 1e-6) return false;
            double way = sideX * from[0] + sideZ * from[1] < 0 ? -1 : 1;
            // (That way round till he lies face down, his hands under him to push up from: three quarters of a half turn at the least, or it takes him nowhere.)
            List<double[]> lying = NewPose();
            for (int index = 0; index < P.Count; index++) lying[index] = Point(fighter.X, index);
            double turn = RollAngle(world, fighter, lying);
            while (turn * way < 0.75 * System.Math.PI) turn += way * 2 * System.Math.PI;
            fighter.RollsRound = turn;
            double far = System.Math.Abs(turn) * body.Segments["trunk"].SkinRadius;
            fighter.RollsX = way * sideX / size * far;
            fighter.RollsZ = way * sideZ / size * far;
            return true;
        }

        /// <summary>rising.js:312 riseTarget: where his muscles drive a part while he gets up.</summary>
        public static PartTarget RiseTarget(Tables t, Fighter fighter, int index)
        {
            Rise rise = fighter.Rise;
            double fallen = Fallen(fighter);
            if (IsArm(index) && Wards(fighter))
            {
                double[] hips = Motors.StandingTarget(t, fighter, P.Pelvis).Target;
                PartTarget ward = Motors.StandingTarget(t, fighter, index);
                return new PartTarget { Target = V3.Add(ward.Target, new[] { fighter.X[P.Pelvis * 3] - hips[0], PelvisHeight(fighter) - hips[1], fighter.X[P.Pelvis * 3 + 2] - hips[2] }), Velocity = ward.Velocity };
            }
            if (rise.Stage == "stand")
            {
                string rear = Other(rise.Lead);
                if (index == Foot(rear)) DrawFootIn(t, fighter, rear == "l" ? fighter.Feet.L : fighter.Feet.R);
                PartTarget standing = Motors.StandingTarget(t, fighter, index);
                // His hands stay pressing on his knee until his legs are nearly straight.
                double v = IsArm(index) && rise.Braced ? HandsOff(t, fighter) : Js.Min(1, rise.T / rise.Seconds);
                return new PartTarget { Target = V3.Lerp(Over(rise.From[index], fallen), standing.Target, Ease(v)), Velocity = V3.Scale(standing.Velocity, Ease(v)) };
            }
            double seconds = rise.Seconds;
            double u = Js.Min(1, rise.T / seconds);
            double[] from = Over(rise.From[index], fallen);
            double[] to = rise.Roll == null ? Over(rise.To[index], fallen) : null;
            if (to != null) return new PartTarget { Target = V3.Lerp(from, to, Ease(u)), Velocity = V3.Scale(V3.Sub(to, from), u < 1 ? EaseRate(u) / seconds : 0) };
            // Rolling: the tidy pose turned about the trunk, a share of the way.
            double roll = rise.Roll.Value;
            double[] centre = Over(V3.Lerp(rise.From[P.Pelvis], rise.From[P.Neck], 0.5), fallen);
            // (Rolling away from a man over him, he goes over the floor as he turns.)
            double gone = fighter.RollsRound != 0 ? Ease(u) : 0;
            double[] axis = V3.Normalize(V3.Sub(rise.From[P.Neck], rise.From[P.Pelvis]));
            double angle = roll * Ease(u);
            double[] offset = V3.Sub(from, centre);
            double[] target = V3.Add(centre, Joints.TurnAbout(offset, axis, angle));
            double rate = u < 1 ? (roll * EaseRate(u)) / seconds : 0;
            return new PartTarget
            {
                Target = new[] { target[0] + fighter.RollsX * gone, Js.Max(target[1], fighter.Radius[index] + (fighter.Lift ?? 0)), target[2] + fighter.RollsZ * gone },
                Velocity = V3.Add(V3.Scale(V3.Cross(axis, Joints.TurnAbout(offset, axis, angle)), rate), fighter.RollsRound != 0 && u < 1 ? new[] { fighter.RollsX * EaseRate(u) / seconds, 0, fighter.RollsZ * EaseRate(u) / seconds } : new double[3]),
            };
        }

        /// <summary>
        /// RiseTarget written into <paramref name="target"/> and <paramref name="velocity"/> (the solver's own, read before the next part is asked
        /// for): the same sums in the same order, its points slots of the world's pool, no new array. Every part of a man getting up is asked
        /// every substep; as RiseTarget made them, that was some 7 to 13 KB a substep a man.
        /// </summary>
        public static void RiseTargetInto(Tables t, Fighter fighter, int index, PhysicsState scratch, double[] target, double[] velocity)
        {
            Rise rise = fighter.Rise;
            double[] from = rise.From[index];
            // (his floor gone down under him since the stage began: its points with it, Fallen)
            double fallen = Fallen(fighter);
            if (rise.Stage == "stand")
            {
                string rear = Other(rise.Lead);
                if (index == Foot(rear)) DrawFootIn(t, fighter, rear == "l" ? fighter.Feet.L : fighter.Feet.R);
                Motors.StandingTargetInto(t, fighter, index, target, velocity, scratch);
                // His hands stay pressing on his knee until his legs are nearly straight.
                double v = IsArm(index) && rise.Braced ? HandsOff(t, fighter) : Js.Min(1, rise.T / rise.Seconds);
                double eased = Ease(v);
                for (int axis = 0; axis < 3; axis += 1)
                {
                    double was = axis == 1 ? from[axis] + fallen : from[axis];
                    target[axis] = was + (target[axis] - was) * eased;
                    velocity[axis] = velocity[axis] * eased;
                }
                if (IsArm(index) && Wards(fighter)) WardTarget(t, fighter, index, scratch, target, velocity);
                return;
            }
            if (IsArm(index) && Wards(fighter))
            {
                WardTarget(t, fighter, index, scratch, target, velocity);
                return;
            }
            double seconds = rise.Seconds;
            double u = Js.Min(1, rise.T / seconds);
            double[] to = rise.Roll == null ? rise.To[index] : null;
            if (to != null)
            {
                double eased = Ease(u), by = u < 1 ? EaseRate(u) / seconds : 0;
                for (int axis = 0; axis < 3; axis += 1)
                {
                    target[axis] = from[axis] + (to[axis] - from[axis]) * eased;
                    velocity[axis] = (to[axis] - from[axis]) * by;
                }
                target[1] += fallen;
                return;
            }
            // Rolling: the tidy pose turned about the trunk, a share of the way.
            V3Pool pool = scratch.Vec;
            int mark = pool.Mark();
            double roll = rise.Roll.Value;
            double[] centre = pool.Lerp(rise.From[P.Pelvis], rise.From[P.Neck], 0.5);
            double[] axisOf = pool.Normalize(pool.Sub(rise.From[P.Neck], rise.From[P.Pelvis]));
            double angle = roll * Ease(u);
            double[] turned = pool.TurnAbout(pool.Sub(from, centre), axisOf, angle);
            double[] at = pool.Add(centre, turned);
            double rate = u < 1 ? (roll * EaseRate(u)) / seconds : 0;
            double[] round = pool.Scale(pool.Cross(axisOf, turned), rate);
            target[0] = at[0];
            target[1] = Js.Max(at[1] + fallen, fighter.Radius[index] + (fighter.Lift ?? 0));
            target[2] = at[2];
            velocity[0] = round[0];
            velocity[1] = round[1];
            velocity[2] = round[2];
            if (fighter.RollsRound != 0)
            {
                double gone = Ease(u), by = u < 1 ? EaseRate(u) / seconds : 0;
                target[0] += fighter.RollsX * gone;
                target[2] += fighter.RollsZ * gone;
                velocity[0] += fighter.RollsX * by;
                velocity[2] += fighter.RollsZ * by;
            }
            pool.Release(mark);
        }

        /// <summary>Where a warding man's arm is asked to be: as his guard has it on his feet, as much lower as his hips are under a standing man's.</summary>
        private static void WardTarget(Tables t, Fighter fighter, int index, PhysicsState scratch, double[] target, double[] velocity)
        {
            Motors.StandingTargetInto(t, fighter, P.Pelvis, target, velocity, scratch);
            double x = fighter.X[P.Pelvis * 3] - target[0], y = PelvisHeight(fighter) - target[1], z = fighter.X[P.Pelvis * 3 + 2] - target[2];
            Motors.StandingTargetInto(t, fighter, index, target, velocity, scratch);
            target[0] += x;
            target[1] += y;
            target[2] += z;
        }

        /// <summary>
        /// rising.js:350 handsOff: how far his hands have come off his knee standing up: none until the hips are `braceFrom` of the way up,
        /// all by `braceTo`; or, past the stand's time, once the hips have stopped coming up for `braceStall` s there or higher, over the
        /// stand's time again. Stalled lower (night-r2), his legs are not carrying him yet and his hands press on.
        /// </summary>
        private static double HandsOff(Tables t, Fighter fighter)
        {
            CfgWorldRise spec = t.Config.World.Rise;
            Rise rise = fighter.Rise;
            double from = rise.From[P.Pelvis][1] + Fallen(fighter);
            // (toWorld's height: the pose's own and his floor's, no array made for it.)
            double to = fighter.Desired[P.Pelvis][1] + (fighter.Lift ?? 0);
            double up = (PelvisHeight(fighter) - from) / Js.Max(1e-6, to - from);
            double stalled = up < spec.BraceFrom ? 0 : (rise.T - Js.Max(rise.Seconds, (rise.GainedAt ?? 0) + spec.BraceStall)) / rise.Seconds;
            return Js.Max(0, Js.Min(1, Js.Max((up - spec.BraceFrom) / (spec.BraceTo - spec.BraceFrom), stalled)));
        }

        /// <summary>
        /// rising.js:360 drawFootIn: standing up off one knee, the rear foot slides in as far as it must for the leg to reach it from the
        /// rising hip, staying on the floor.
        /// </summary>
        private static void DrawFootIn(Tables t, Fighter fighter, Foot foot)
        {
            Lengths L = fighter.Body.Lengths;
            int footIndex = (int)foot.Index;
            string side = footIndex == P.LFoot ? "l" : "r";
            int hipAt = Hip(side) * 3;
            double hip0 = fighter.X[hipAt], hip1 = fighter.X[hipAt + 1], hip2 = fighter.X[hipAt + 2];
            double reach = (L.Thigh + L.Shank) * t.Config.World.Rise.LegReach;
            double[] at = foot.Planted;
            double height = hip1 - (fighter.Lift ?? 0) - fighter.Desired[footIndex][1];
            double across = JsMath.Hypot(at[0] - hip0, at[2] - hip2);
            // (Out of the leg's reach either way, it is left where it is.)
            if (System.Math.Abs(height) >= reach || across < 1e-6) return;
            double most = JsMath.Sqrt(reach * reach - height * height);
            if (across <= most) return;
            double share = most / across;
            foot.Planted = new[] { hip0 + (at[0] - hip0) * share, at[1], hip2 + (at[2] - hip2) * share };
        }

        private static double PelvisHeight(Fighter fighter) => fighter.X[P.Pelvis * 3 + 1];

        /// <summary>
        /// rising.js:385 updateRise: a stage's time; on to the next once its time is up and the hips have come up to where it puts them
        /// (or he has strained at it `patience` s more). Returns "stood" on his feet (on his knees, crawling), "beaten" when he could not
        /// get up, else null.
        /// </summary>
        public static string UpdateRise(World world, Fighter fighter, double dt)
        {
            Tables t = world.Tables;
            Rise rise = fighter.Rise;
            CfgWorldRise spec = t.Config.World.Rise;
            // (His hands off his knee to ward, one who needs them there to get up comes no further meanwhile.)
            if (!(rise.Braced && Wards(fighter))) rise.T += dt;
            rise.Elapsed += dt;
            // Hurt from the fall as he will be once up, the muscles coming back as he goes.
            double hurt = fighter.Hurt > 0 && JsTruth.Of(fighter.HurtFor) ? 1 - (1 - t.Config.World.Hurt.HurtStrength) * (fighter.Hurt.Value / fighter.HurtFor.Value) : 1;
            // The less hurt, the more of his strength he rises with.
            double fresh = 1 - BodyHarm(t, fighter);
            fighter.MotorScale = Js.Min(1, spec.StrengthFrom + spec.FreshStrength * fresh + rise.Elapsed / t.Config.World.GetUpSeconds) * hurt;
            // The strength he has to lift himself with, once his muscles have gathered.
            rise.Strength = hurt;
            // Straining near his limit tires him: the nearer, the more (WORLD.rise.effort).
            if (Lifting(rise.Stage) && JsTruth.Of(rise.Margin))
            {
                double margin = rise.Margin.Value;
                fighter.Stamina = Js.Max(Js.Min(fighter.Stamina, 0), fighter.Stamina - (spec.Effort * dt) / (JsMath.Sqrt(Js.Max(0.1, fighter.Body.Aerobic.Value)) * margin * margin));
            }
            double pace = 1 - spec.FreshPace * fresh;
            double seconds = rise.Seconds * pace;
            // Still coming up (the hips `gain` higher than they have been this stage), he keeps at it.
            double hips = PelvisHeight(fighter);
            if (rise.Best == null || hips > rise.Best + spec.Gain)
            {
                rise.Best = Js.Max(hips, rise.Best ?? hips);
                rise.GainedAt = rise.T;
            }
            if (rise.T < seconds) return null;
            double wanted = rise.Stage == "stand" ? ToWorld(fighter, fighter.Desired[P.Pelvis])[1] : rise.To?[P.Pelvis]?[1] ?? 0;
            // (On a floor below y 0 the shares are of the height above that floor.)
            double floorBase = Js.Min(0, fighter.Lift ?? 0);
            bool there = PelvisHeight(fighter) - floorBase >= (wanted - floorBase) * (rise.Stage == "stand" ? spec.Stood : spec.Reached)
                || rise.Stage == "gather" || rise.Stage == "roll" || rise.Stage == "step";
            // Short of it, he strains `patience` s past his stage's time and past the last time he gained height, `strainMost` s at most;
            // on his feet if not quite straight, `patience` s.
            bool nearlyUp = rise.Stage == "stand" && hips - floorBase >= (wanted - floorBase) * spec.Reached;
            double strained = nearlyUp ? seconds + spec.Patience : Js.Min(seconds + spec.StrainMost, Js.Max(seconds, rise.GainedAt ?? double.NaN) + spec.Patience);
            if (!there && rise.T < strained) return null;
            // Long at it and up on his feet, if not quite straight, he is up.
            if (!there) return nearlyUp ? "stood" : "beaten";
            List<double[]> current;
            if (rise.Roll == null && rise.To != null) current = rise.To;
            else
            {
                current = NewPose();
                for (int index = 0; index < P.Count; index++) current[index] = RiseTarget(t, fighter, index).Target;
            }
            if (fighter.RollsRound != 0)
            {
                if (rise.Stage == "gather")
                {
                    Next(world, fighter, current, "roll", null, fighter.RollsRound);
                    rise.Seconds /= fighter.Body.Gear.Foot;
                    return null;
                }
                // Face down where he lies now, he pushes himself up from there, as out of any roll.
                fighter.RollsRound = fighter.RollsX = fighter.RollsZ = 0;
                double elapsed = rise.Elapsed, tries = rise.Tries;
                BeginRise(world, fighter);
                fighter.Rise.Elapsed = elapsed;
                fighter.Rise.Tries = tries;
                fighter.Rise.Strength = hurt;
                for (int index = 0; index < P.Count; index++) current[index] = Point(fighter.X, index);
                Next(world, fighter, current, "push", Local(fighter, HandsAndKnees(world, fighter)));
                return null;
            }
            if (rise.Stage == "gather")
            {
                double angle = RollAngle(world, fighter, current);
                if (System.Math.Abs(angle) > spec.RollFrom) Next(world, fighter, current, "roll", null, angle);
                else Next(world, fighter, current, "push", Local(fighter, HandsAndKnees(world, fighter)));
            }
            else if (rise.Stage == "roll")
            {
                Next(world, fighter, current, "push", Local(fighter, HandsAndKnees(world, fighter)));
            }
            else if (rise.Stage == "push")
            {
                if (JsTruth.Of(fighter.Crawling)) return "stood";
                rise.Pushed = true;
                Next(world, fighter, current, "step", Local(fighter, FootThrough(world, fighter, rise.Lead)));
            }
            else if (rise.Stage == "step")
            {
                rise.Pushed = true;
                // Whether his legs alone will stand him up, or his hands must press on his knee: as strong as he is now.
                rise.Braced = RiseMargins(world, fighter, rise.Strength.Value, rise.Lead).Braced;
                Next(world, fighter, current, "kneel", Local(fighter, Kneeling(t, fighter, rise.Lead, rise.Braced)));
            }
            else if (rise.Stage == "kneel")
            {
                Next(world, fighter, current, "stand", null);
            }
            else return "stood";
            return null;
        }

        /// <summary>updateRise's `next` (rising.js:419): on to `stage`, its time by the margin his limbs have in it.</summary>
        private static void Next(World world, Fighter fighter, List<double[]> current, string stage, List<double[]> to, double? roll = null)
        {
            Tables t = world.Tables;
            CfgWorldRise spec = t.Config.World.Rise;
            Rise rise = fighter.Rise;
            double time = Seconds(spec.Seconds, stage);
            double? margin = null;
            if (stage == "roll") time = spec.Seconds.Roll * Js.Max(0.4, System.Math.Abs(roll.Value) / System.Math.PI);
            else if (Lifting(stage))
            {
                // Slower the nearer his limbs are to their limit in it, as strong as he is now (and slower again with his hands on his
                // knee), and as his armour lets his limbs move (its footwork share).
                RiseMargins margins = RiseMargins(world, fighter, rise.Strength.Value, rise.Lead);
                margin = margins.Of(stage);
                time *= (StagePace(t, margin.Value) * (rise.Braced && (stage == "kneel" || stage == "stand") ? spec.BraceSlow : 1)) / fighter.Body.Gear.Foot;
            }
            rise.Stage = stage;
            rise.T = 0;
            rise.Best = null;
            rise.GainedAt = 0;
            rise.From = current;
            fighter.RiseFloor = fighter.Lift ?? 0;
            rise.To = to;
            rise.Roll = roll;
            rise.Seconds = time;
            rise.Margin = margin;
        }

        /// <summary>`WORLD.rise.seconds[stage]`.</summary>
        private static double Seconds(CfgWorldRiseSeconds seconds, string stage)
        {
            switch (stage)
            {
                case "gather": return seconds.Gather;
                case "roll": return seconds.Roll;
                case "push": return seconds.Push;
                case "step": return seconds.Step;
                case "kneel": return seconds.Kneel;
                case "stand": return seconds.Stand;
                default: throw new System.ArgumentException("no such stage: " + stage);
            }
        }

        /// <summary>
        /// rising.js:461 liftMargin: what his limbs can lift over what there is to lift, both legs through the feet and both arms through
        /// the hands (sound and rested), with the strength he has (`scale`), over his weight with all he wears.
        /// </summary>
        public static LiftMargin LiftMargin(Tables t, BodyModel body, double scale = 1)
        {
            double[] force = body.MuscleForce ?? body.MotorForce;
            double gravity = t.Config.World.Gravity;
            double weight = Sum(body.Masses) * gravity;
            double pushShare = t.Config.World.Rise.PushShare;
            double Leg(string side) => force[P.Pelvis] * 0.5 + force[Knee(side)] + force[Foot(side)] * 0.5;
            double Arm(string side) => (force[Hand(side)] + force[Elbow(side)]) * pushShare;
            return new LiftMargin { Legs = (scale * (Leg("l") + Leg("r"))) / weight, Arms = (scale * (Arm("l") + Arm("r"))) / weight, Kg = weight / gravity };
        }

        /// <summary>
        /// rising.js:475 standWobble: after the stand, how unsteady his first moments on his feet are, more the nearer his legs were to
        /// their limit, the more tired, dazed or hurt, the fatter and the older (WORLD.rise.wobble). A new `{ t, seconds, size }`.
        /// </summary>
        public static Wobble StandWobble(Tables t, Fighter fighter)
        {
            CfgWorldRiseWobble spec = t.Config.World.Rise.Wobble;
            double margin = fighter.Rise?.Margin ?? spec.EasyMargin;
            double strain = Js.Max(0, Js.Min(1, (spec.EasyMargin - margin) / (spec.EasyMargin - 1)));
            double tired = 1 - Js.Max(0, Js.Min(1, fighter.Stamina));
            double dazed = Js.Max(BodyHarm(t, fighter), Js.Min(1, fighter.Dazed / 2));
            double fat = Js.Max(0, (fighter.Body.Inputs.BodyFat ?? 0.15) - 0.18) * 3;
            double old = 1 - (fighter.Body.Joints ?? 1);
            double shaky = spec.Strain * strain + spec.Tired * tired + spec.Dazed * dazed + spec.Fat * fat + spec.Old * old;
            return new Wobble { T = 0, Seconds = spec.Seconds * (spec.Least + shaky), Size = spec.Size * (spec.Least + shaky) };
        }
    }
}
