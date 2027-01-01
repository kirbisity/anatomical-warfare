// src/physics/diveroll.js (slice C7.5a): a forward roll, as a body makes one: the dive onto the hands, the tuck, the roll over one
// shoulder and across the back, and the momentum carried up onto the feet. What the muscles chase each step is a body shape turned
// about a diagonal axis by an angle and carried at a centre of mass, from a small rigid-body model of his own body run alongside his
// particles (DiveRollModel). Tuning: WORLD.diveRoll. Functions that take no world in the source take the Tables first (ENGINE-DESIGN
// 1.2). Calls into other slices' code: DownUpPlaceholders.
//
// The roll's state lives on the fighter in the source (`fighter.diveRoll`, :563), the census's DiveRollState (E4a). diveRollTarget and
// updateDiveRoll also take the state as an argument (DiveRollTarget(fighter, roll, index), UpdateDiveRoll(world, fighter,
// roll, dt)), which is what the source reads from the fighter; the one-argument forms read the fighter as the source does.
// The shapes' cache (`fighter.diveRollShapes`, :192) is on the fighter as the census merged it: its sides' shapes are BodyModels
// holding `crouch, dive, tuck, fold, radius, hump, peak, crouchHeight` (needs/c7-5a.md asks for a kind of their own).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using static Hacs.Sim.Physics.DownUpPlaceholders;

namespace Hacs.Sim.Physics
{
    /// <summary>diveRollOutlook's result (diveroll.js:469).</summary>
    public sealed class DiveRollOutlook
    {
        public string Outcome;
        public double Dive;
        public double Distance;
        public double Seconds;
        public double Slam;
        public double ArmRatio;
        public double Carry;
        public double Fold;
        public double Takeoff;
        public bool Clean;
    }

    public static partial class DiveRoll
    {
        private const int RollParts = P.Count;
        // diveroll.js:37-38 ROLL_G, ROLL_TURN: RollG, RollTurn, generated (Tools~/gen-physicsconsts.mjs, Physics/PhysicsConsts.g.cs).
        // ROLL_FORE, ROLL_ACROSS (:198-199): the roll's axes, made where they are used (a static array would be mutable state).
        private static double[] RollFore() => new double[] { 1, 0, 0 };
        private static double[] RollAcross() => new double[] { 0, 0, 1 };

        private static double RollClamp(double value) => Js.Max(0, Js.Min(1, value));

        private static double RollEase(double u) => u * u * (3 - 2 * u);

        // ---- fighter.diveRoll (E4a typed it) ----

        /// <summary>`fighter.diveRoll`: his roll, or null.</summary>
        private static DiveRollState DiveRollOf(Fighter fighter) => fighter.DiveRoll;

        /// <summary>`fighter.diveRoll = value` (a roll, :563; null, :680, :692): the key holds it, last if new (E4b key log).</summary>
        private static void SetDiveRoll(Fighter fighter, DiveRollState value)
        {
            fighter.DiveRoll = value;
            fighter.JsSet("diveRoll");
        }

        /// <summary>diveroll.js:43 rollMass: his total mass with all he wears (kg).</summary>
        private static double RollMass(Fighter fighter)
        {
            double[] masses = fighter.Body.Masses;
            double sum = 0;
            for (int i = 0; i < masses.Length; i++) sum = sum + masses[i];
            return sum;
        }

        /// <summary>
        /// diveroll.js:52 tuckFold: how tightly he can fold into a tuck (0 not at all, 1 a gymnast's), as his aged joints bend, as his
        /// armour lets his hips and knees close, and less as the belly stops his thighs meeting his chest.
        /// </summary>
        public static double TuckFold(Tables t, BodyModel body)
        {
            CfgWorldDiveRollTuck spec = t.Config.World.DiveRoll.Tuck;
            double fat = Js.Max(0, (body.Inputs.BodyFat ?? 0.15) - spec.FatFrom);
            return RollClamp(spec.Fold * (body.Joints ?? 1) * body.Gear.Foot * (1 - spec.Fat * fat));
        }

        // ---- The shapes his muscles chase, in his own frame (x along the roll, y up, z to his left), centred on his centre of mass.

        /// <summary>diveroll.js:61 rollCentred: the shape about its centre of mass.</summary>
        private static List<double[]> RollCentred(Fighter fighter, double[][] output)
        {
            double[] masses = fighter.Body.Masses;
            double kg = 0;
            double[] centre = { 0, 0, 0 };
            for (int index = 0; index < RollParts; index++)
            {
                kg += masses[index];
                for (int axis = 0; axis < 3; axis++) centre[axis] += output[index][axis] * masses[index];
            }
            for (int axis = 0; axis < 3; axis++) centre[axis] /= kg;
            var centred = new List<double[]>(output.Length);
            for (int i = 0; i < output.Length; i++) centred.Add(V3.Sub(output[i], centre));
            return centred;
        }

        /// <summary>diveroll.js:74 rollTrunk: the trunk, shoulders and head on a pelvis at the origin, the trunk along `along`, the head along `headDir`.</summary>
        private static void RollTrunk(Fighter fighter, double[][] output, double[] along, double[] headDir)
        {
            Lengths L = fighter.Body.Lengths;
            double H = fighter.Body.HeightM.Value;
            output[P.Pelvis] = new double[] { 0, 0, 0 };
            output[P.Neck] = V3.Scale(along, L.Trunk);
            output[P.Head] = V3.Add(output[P.Neck], V3.Scale(V3.Normalize(headDir), L.NeckToHead));
            for (int s = 0; s < 2; s++)
            {
                string side = s == 0 ? "l" : "r";
                double sign = s == 0 ? 1 : -1;
                output[Rising.Shoulder(side)] = V3.Add(V3.Sub(output[P.Neck], V3.Scale(along, 0.025 * H)), new[] { 0, 0, (sign * L.ShoulderSpan) / 2 });
                output[Rising.Hip(side)] = new[] { 0, 0, (sign * L.HipSpan) / 2 };
            }
        }

        private static void RollArm(Fighter fighter, double[][] output, string side, double sign, double[] wanted, double[] pole)
        {
            Lengths L = fighter.Body.Lengths;
            double[] shoulder = output[Rising.Shoulder(side)];
            double[] hand = ClampReach(shoulder, wanted, (L.UpperArm + L.ForearmToFist) * 0.97);
            output[Rising.Hand(side)] = hand;
            output[Rising.Elbow(side)] = TwoBoneIK(shoulder, hand, L.UpperArm, L.ForearmToFist, new[] { pole[0], pole[1], sign * pole[2] });
        }

        private static void RollLeg(Fighter fighter, double[][] output, string side, double sign, double[] foot, double[] pole)
        {
            Lengths L = fighter.Body.Lengths;
            output[Rising.Foot(side)] = foot;
            output[Rising.Knee(side)] = TwoBoneIK(output[Rising.Hip(side)], foot, L.Thigh, L.Shank, new[] { pole[0], pole[1], sign * pole[2] });
        }

        /// <summary>diveroll.js:101 rollCrouch: the crouch he gathers into and comes up into: knees bent, the trunk leaning forward, the hands reaching down ahead.</summary>
        private static List<double[]> RollCrouch(Tables t, Fighter fighter)
        {
            CfgWorldDiveRollShapeCrouch spec = t.Config.World.DiveRoll.Shape.Crouch;
            Lengths L = fighter.Body.Lengths;
            var output = new double[RollParts][];
            double[] along = { JsMath.Sin(spec.Lean), JsMath.Cos(spec.Lean), 0 };
            RollTrunk(fighter, output, along, V3.Add(along, new[] { 0.25, 0, 0 }));
            double reach = (L.UpperArm + L.ForearmToFist) * 0.92;
            void Legs(double ahead)
            {
                for (int s = 0; s < 2; s++)
                {
                    string side = s == 0 ? "l" : "r";
                    double sign = s == 0 ? 1 : -1;
                    RollLeg(fighter, output, side, sign, new[] { ahead, -(L.Thigh + L.Shank) * spec.Legs, (sign * L.HipSpan) / 2 * 1.15 }, new[] { 1, 0.3, 0.2 });
                }
            }
            for (int s = 0; s < 2; s++)
            {
                string side = s == 0 ? "l" : "r";
                double sign = s == 0 ? 1 : -1;
                RollArm(fighter, output, side, sign, V3.Add(output[Rising.Shoulder(side)], V3.Scale(V3.Normalize(new[] { 1, -1.1, 0 }), reach)), new[] { -0.4, -0.2, 1 });
            }
            // The feet under his centre of mass (and `footAhead` of a thigh before it), so that he balances on them and can stand off them.
            Legs(0);
            double[] masses = fighter.Body.Masses;
            double total = masses[0];
            for (int i = 1; i < masses.Length; i++) total = total + masses[i];
            double[] centre = new double[3];
            for (int axis = 0; axis < 3; axis++)
            {
                double sum = 0;
                for (int index = 0; index < output.Length; index++) sum = sum + output[index][axis] * masses[index];
                centre[axis] = sum / total;
            }
            Legs(centre[0] + spec.FootAhead * L.Thigh);
            return RollCentred(fighter, output);
        }

        /// <summary>diveroll.js:120 rollDive: the dive's stretch: the legs straight behind, the arms reaching out ahead of the chest.</summary>
        private static List<double[]> RollDive(Tables t, Fighter fighter)
        {
            CfgWorldDiveRollShapeDive spec = t.Config.World.DiveRoll.Shape.Dive;
            Lengths L = fighter.Body.Lengths;
            var output = new double[RollParts][];
            double[] along = { JsMath.Sin(spec.Arch), JsMath.Cos(spec.Arch), 0 };
            RollTrunk(fighter, output, along, V3.Add(along, new[] { 0.3, 0, 0 }));
            double reach = (L.UpperArm + L.ForearmToFist) * 0.95;
            for (int s = 0; s < 2; s++)
            {
                string side = s == 0 ? "l" : "r";
                double sign = s == 0 ? 1 : -1;
                RollArm(fighter, output, side, sign, V3.Add(output[Rising.Shoulder(side)], V3.Scale(V3.Normalize(new[] { 1, spec.Hands, sign * 0.05 }), reach)), new[] { -0.3, 0, 1 });
                RollLeg(fighter, output, side, sign, V3.Add(output[Rising.Hip(side)], V3.Scale(V3.Normalize(new[] { -spec.LegsBack, -1, 0 }), (L.Thigh + L.Shank) * 0.96)), new double[] { 1, 0, 0.1 });
            }
            return RollCentred(fighter, output);
        }

        /// <summary>
        /// diveroll.js:139 rollTuck: the tuck, as tight as he can make it (`fold`): the back rounded, the chin on the chest (unless a helmet
        /// bolted to his cuirass holds the head), the thighs up, the heels to the seat, the hands on the shins; the head turned away from
        /// the shoulder he rolls over (`side`: his left +1).
        /// </summary>
        private static List<double[]> RollTuck(Tables t, Fighter fighter, double fold, double side)
        {
            CfgWorldDiveRollShapeTuck spec = t.Config.World.DiveRoll.Shape.Tuck;
            Lengths L = fighter.Body.Lengths;
            var output = new double[RollParts][];
            double[] along = V3.Normalize(new[] { spec.Curl * fold, 1, 0 });
            double chin = fighter.Body.Gear.HeadLocked ? 0 : fold;
            double bowed = spec.Chin * chin;
            double[] forward = { along[1], -along[0], 0 };
            double[] head = V3.Add(V3.Add(V3.Scale(along, JsMath.Cos(bowed)), V3.Scale(forward, JsMath.Sin(bowed))), new[] { 0, 0, -side * JsMath.Sin(spec.HeadAside * chin) });
            RollTrunk(fighter, output, along, head);
            output[P.Neck] = V3.Scale(output[P.Neck], 1 - 0.08 * fold);
            double hip = -System.Math.PI / 2 + spec.Hip * fold;
            double inner = System.Math.PI - spec.Knee * fold;
            double[] thigh = { JsMath.Cos(hip), JsMath.Sin(hip), 0 };
            double[] shank = Joints.TurnAbout(thigh, new double[] { 0, 0, 1 }, -(System.Math.PI - inner));
            for (int s = 0; s < 2; s++)
            {
                string limb = s == 0 ? "l" : "r";
                double sign = s == 0 ? 1 : -1;
                double[] knee = V3.Add(output[Rising.Hip(limb)], V3.Scale(thigh, L.Thigh));
                double[] foot = V3.Add(knee, V3.Scale(shank, L.Shank));
                RollLeg(fighter, output, limb, sign, new[] { foot[0], foot[1], foot[2] * 1.1 }, new[] { 1, 0.5, 0.2 });
                RollArm(fighter, output, limb, sign, V3.Add(V3.Lerp(output[Rising.Knee(limb)], output[Rising.Foot(limb)], 0.4), new[] { 0, 0, sign * 0.03 }), new[] { -0.5, -0.3, 1 });
            }
            return RollCentred(fighter, output);
        }

        private static string SideKey(double side) => Js.NumberToString(side);

        /// <summary>diveroll.js:165 rollShapes: the shapes for his body, built once per body (and per side), kept on the fighter.</summary>
        private static BodyModel RollShapes(Tables t, Fighter fighter, double side)
        {
            string key = SideKey(side);
            OrderedMap<string, BodyModel> cache = fighter.DiveRollShapes;
            bool sameBody = cache != null && cache.TryGetValue("body", out BodyModel cachedBody) && ReferenceEquals(cachedBody, fighter.Body);
            if (sameBody && cache.TryGetValue(key, out BodyModel known) && known != null) return known;
            double fold = TuckFold(t, fighter.Body);
            var shapes = new BodyModel { Crouch = RollCrouch(t, fighter), Dive = RollDive(t, fighter), Tuck = RollTuck(t, fighter, fold, side), Fold = fold };
            // The tuck's rolling radius: how high its centre rides over the floor, on average over the turn from the shoulder to the feet.
            CfgWorldDiveRoll spec = t.Config.World.DiveRoll;
            double bank = -side * spec.Diagonal.Walk;
            double from = spec.Dive.Reach + spec.Hands.Turn;
            double to = RollTurn - spec.Roll.Open;
            double sum = 0;
            double peakHeight = double.NegativeInfinity;
            double peakAngle = System.Math.PI;
            for (int step = 0; step <= 12; step++)
            {
                double angle = from + ((to - from) * step) / 12;
                double height = RollSupport(fighter, RollTurned(shapes.Tuck, bank, angle));
                sum += height;
                if (height > peakHeight)
                {
                    peakHeight = height;
                    peakAngle = angle;
                }
            }
            shapes.Radius = Js.Max(spec.Roll.LeastRadius, sum / 13);
            // Its hump: where the hips come over the shoulders the centre rides highest, and a roll too slow to carry him over it rocks back off it.
            shapes.Hump = Js.Max(0, peakHeight - shapes.Radius.Value);
            shapes.Peak = peakAngle;
            shapes.CrouchHeight = RollSupport(fighter, shapes.Crouch);
            // `{ ...(cache?.body === fighter.body ? cache : {}), body: fighter.body, [key]: shapes }`: a plain object, its integer-like keys first.
            var made = new OrderedMap<string, BodyModel>(jsObjectKeys: true);
            if (sameBody)
                foreach (KeyValuePair<string, BodyModel> entry in cache) made[entry.Key] = entry.Value; // js-for-of (object spread)
            made["body"] = fighter.Body;
            made[key] = shapes;
            fighter.DiveRollShapes = made;
            fighter.JsSet("diveRollShapes"); // diveroll.js:192 `fighter.diveRollShapes = { ... }` (E4b key log)
            return shapes;
        }

        /// <summary>diveroll.js:202 rollTurned: a shape banked `bank` rad and turned forward by `angle`.</summary>
        private static List<double[]> RollTurned(List<double[]> shape, double bank, double angle)
        {
            var turned = new List<double[]>(shape.Count);
            double[] fore = RollFore(), across = RollAcross();
            for (int i = 0; i < shape.Count; i++) turned.Add(Joints.TurnAbout(Joints.TurnAbout(shape[i], fore, bank), across, -angle));
            return turned;
        }

        /// <summary>diveroll.js:207 rollBank: how far he is banked now.</summary>
        private static double RollBank(Tables t, DiveRollModel model)
        {
            CfgWorldDiveRoll spec = t.Config.World.DiveRoll;
            double full = -model.Side * model.Diagonal;
            if (model.Phase == "hands") return full * RollEase(RollClamp((model.Angle - model.Touch) / spec.Hands.Turn));
            if (model.Phase != "roll") return 0;
            double open = RollTurn - spec.Roll.Open;
            return model.Angle < open ? full : full * (1 - RollEase(RollClamp((model.Angle - open) / spec.Roll.Open)));
        }

        private static List<double[]> RollBlend(List<double[]> a, List<double[]> b, double u)
        {
            var blended = new List<double[]>(a.Count);
            for (int index = 0; index < a.Count; index++) blended.Add(V3.Lerp(a[index], b[index], u));
            return blended;
        }

        /// <summary>diveroll.js:221 rollSupport: how high his centre of mass stands over the floor with this shape resting on it.</summary>
        private static double RollSupport(Fighter fighter, List<double[]> positions)
        {
            double low = double.PositiveInfinity;
            for (int index = 0; index < RollParts; index++) low = Js.Min(low, positions[index][1] - fighter.Radius[index]);
            return -low;
        }

        /// <summary>diveroll.js:228 rollInertia: his moment of inertia (kg m^2) about the roll's axis through his centre, in this shape.</summary>
        private static double RollInertia(Fighter fighter, List<double[]> positions, double[] axis)
        {
            double sum = 0;
            for (int index = 0; index < RollParts; index++)
            {
                double[] r = positions[index];
                double along = V3.Dot(r, axis);
                sum += fighter.Body.Masses[index] * (V3.Dot(r, r) - along * along);
            }
            return sum;
        }

        // ---- The model of the roll.

        /// <summary>diveroll.js:241 rollShapeNow: the shape (unturned) for the model's phase and how far through it he is.</summary>
        private static List<double[]> RollShapeNow(Tables t, DiveRollModel model, BodyModel shapes)
        {
            CfgWorldDiveRoll diveRoll = t.Config.World.DiveRoll;
            if (model.Phase == "gather") return RollBlend(model.From ?? shapes.Crouch, shapes.Crouch, RollEase(RollClamp(model.T / model.Gather)));
            if (model.Phase == "air") return RollBlend(shapes.Crouch, shapes.Dive, RollEase(RollClamp(model.Angle / diveRoll.Dive.Reach)));
            if (model.Phase == "hands")
            {
                // The chin goes to the chest first (`headFirst` x as fast as the rest folds), before the head can reach the floor.
                double u = RollClamp((model.Angle - model.Touch) / diveRoll.Hands.Turn);
                double head = RollEase(RollClamp(u * diveRoll.Hands.HeadFirst));
                var blended = new List<double[]>(shapes.Dive.Count);
                for (int index = 0; index < shapes.Dive.Count; index++)
                    blended.Add(V3.Lerp(shapes.Dive[index], shapes.Tuck[index], index == P.Head ? head : RollEase(u)));
                return blended;
            }
            CfgWorldDiveRollRoll spec = diveRoll.Roll;
            double open = RollTurn - spec.Open;
            return model.Angle < open ? shapes.Tuck : RollBlend(shapes.Tuck, shapes.Crouch, RollEase(RollClamp((model.Angle - open) / spec.Open)));
        }

        /// <summary>
        /// diveroll.js:259 diveRollBody: what his body brings to a roll now: his mass, his legs' takeoff (jumpOf), what his arms can take,
        /// his bones, his tuck, and the roll's losses. `legs` null is the source's default (limbShares' legs), `strength` null his motorScale.
        /// </summary>
        public static DiveRollCapacity DiveRollBody(World world, Fighter fighter, Sided<double> legs = null, double? strengthOr = null)
        {
            Tables t = world.Tables;
            legs ??= Motors.LimbShares(world, fighter).Leg;
            double strength = strengthOr ?? fighter.MotorScale;
            CfgWorldDiveRoll spec = t.Config.World.DiveRoll;
            BodyModel body = fighter.Body;
            Lengths L = body.Lengths;
            double kg = RollMass(fighter);
            JumpModel jump = Jump.JumpOf(t.Config, fighter, legs, strength);
            RiseForces forces = Rising.RiseForces(world, fighter, strength);
            double joints = body.Joints ?? 1;
            double fold = TuckFold(t, body);
            // Rolling resistance: a round back rolls, a flat or plated one bumps over its edges.
            double loss = spec.Roll.Loss + spec.Roll.Unround * (1 - fold) + spec.Roll.Plate * (1 - body.Gear.Foot);
            return new DiveRollCapacity
            {
                Kg = kg,
                Jump = new JumpTry { V = jump.V, Height = jump.Height, Flight = jump.Flight, Force = jump.Force, Push = jump.Push, Cost = jump.Cost, Can = jump.Can },
                LegLength = L.Thigh + L.Shank,
                Shortening = Jump.JumpBodyOf(t.Config, fighter).Shortening,
                // Both legs' push over all he weighs, as sound and strong as they are now.
                Legs = 2 * Jump.JumpBodyOf(t.Config, fighter).LegForce * Js.Max(0, (legs.L + legs.R) / 2) * Js.Max(0, Js.Min(1, strength)) * Jump.JumpBodyOf(t.Config, fighter).Joints,
                ArmForce = (forces.Arm.L + forces.Arm.R) * spec.Hands.Eccentric,
                ArmGive = spec.Hands.Give * (L.UpperArm + L.ForearmToFist) * (spec.Hands.JointShare + (1 - spec.Hands.JointShare) * joints),
                Bone = Js.Max(0.35, body.BoneDensity ?? 1),
                Fold = fold,
                Loss = loss,
            };
        }

        /// <summary>
        /// diveroll.js:290 diveRollModel: the model at the start of a roll: going `speed` m/s along `dir` ([x, z], unit), his centre `centre`
        /// (world), the shoulder he rolls over `side`.
        /// </summary>
        public static DiveRollModel DiveRollModel(World world, Fighter fighter, double speed, double[] dir, double[] centre, double side,
            List<double[]> from = null, double lift = 0, bool gathered = false)
        {
            Tables t = world.Tables;
            CfgWorldDiveRoll spec = t.Config.World.DiveRoll;
            CfgWorldJump jump = t.Config.World.Jump;
            DiveRollCapacity capacity = DiveRollBody(world, fighter);
            double fast = RollClamp((speed - spec.Diagonal.From) / (spec.Diagonal.Run - spec.Diagonal.From));
            double diagonal = spec.Diagonal.Walk + (spec.Diagonal.Most - spec.Diagonal.Walk) * fast;
            // The gather: the jump's own crouch, shallower and quicker at speed; from a landing, none.
            double running = Js.Max(jump.Crouch.Running, 1 - speed / jump.Crouch.Fast);
            return new DiveRollModel
            {
                Phase = gathered ? "air" : "gather", T = 0, Elapsed = 0, Side = side, Diagonal = diagonal, Dir = (double[])dir.Clone(), Lift = lift,
                Centre = (double[])centre.Clone(), V = new[] { speed, 0 }, Angle = 0, Spin = 0, Gather = spec.Gather * jump.Crouch.Seconds * running, Running = running,
                Capacity = capacity, From = from, Flight = 0, Touch = 0, Energy = 0, Slam = 0, Travelled = 0, Outcome = null, Gathered = gathered,
            };
        }

        /// <summary>diveroll.js:308 rollTakeoff: the legs' push into the dive: their jump speed along the dive's angle.</summary>
        private static void RollTakeoff(Tables t, DiveRollModel model, Fighter fighter)
        {
            CfgWorldDiveRollDive spec = t.Config.World.DiveRoll.Dive;
            DiveRollCapacity capacity = model.Capacity;
            double v = capacity.Jump.V * spec.Legs;
            double top = spec.LegTop * capacity.Shortening;
            double forward = v * JsMath.Cos(spec.Angle) * RollClamp(1 - model.V[0] / top);
            model.V = new[] { model.V[0] + forward, v * JsMath.Sin(spec.Angle) };
            BodyModel shapes = RollShapes(t, fighter, model.Side);
            // The hands reach the floor when the stretch, turned forward `reach`, rests on it: the flight is the ballistic fall to that height.
            List<double[]> dive = RollTurned(shapes.Dive, 0, spec.Reach);
            double low = RollSupport(fighter, dive);
            double above = Js.Max(0, model.Centre[1] - model.Lift - low);
            double vy = model.V[1];
            model.Flight = (vy + JsMath.Sqrt(vy * vy + 2 * RollG * above)) / RollG;
            // Turned forward over the flight from the crouch to the reach: the push behind his centre pitches him.
            model.Spin = spec.Reach / Js.Max(spec.LeastFlight, model.Flight);
            model.Phase = "air";
            model.T = 0;
        }

        /// <summary>
        /// diveroll.js:333 rollHandsDown: the hands on the floor: what the arms must take against what they give over their bend; what
        /// they cannot take comes onto his shoulder (`slam`, m/s). His way on is carried through the arms (`keep`), braked by the slam.
        /// </summary>
        private static void RollHandsDown(Tables t, DiveRollModel model, Fighter fighter, BodyModel shapes)
        {
            CfgWorldDiveRollHands spec = t.Config.World.DiveRoll.Hands;
            DiveRollCapacity capacity = model.Capacity;
            double kg = capacity.Kg * spec.Share;
            double falling = Js.Max(0, -model.V[1]);
            double tuck = shapes.Radius.Value;
            double drop = Js.Max(0, model.Centre[1] - model.Lift - tuck);
            double asked = 0.5 * kg * falling * falling + spec.Take * kg * RollG * drop;
            model.Boost = (1 - spec.Take) * capacity.Kg * RollG * drop;
            double given = capacity.ArmForce * capacity.ArmGive;
            double over = Js.Max(0, asked - given);
            model.ArmRatio = asked / Js.Max(1, given);
            model.Slam = JsMath.Sqrt((2 * over) / kg);
            model.V = new[] { Js.Max(0, model.V[0] * spec.Keep * (1 - t.Config.World.DiveRoll.Slam.Brake * Js.Min(1, model.Slam / Js.Max(1, falling + 1)))), 0 };
            model.Touch = model.Angle;
            model.Contact = model.Centre[1] - model.Lift;
            model.Reach = V3.Length(shapes.Dive[P.LHand]);
            model.Phase = "hands";
            model.T = 0;
        }

        /// <summary>diveroll.js:357 rollRide: how high the centre rides on the floor.</summary>
        private static double RollRide(Tables t, DiveRollModel model, BodyModel shapes)
        {
            CfgWorldDiveRoll spec = t.Config.World.DiveRoll;
            double radius = shapes.Radius.Value;
            if (model.Phase == "hands") return model.Contact.Value + (radius - model.Contact.Value) * RollEase(RollClamp((model.Angle - model.Touch) / spec.Hands.Turn));
            double open = RollTurn - spec.Roll.Open;
            if (model.Angle < open)
            {
                double off = (model.Angle - shapes.Peak.Value) / spec.Roll.HumpWidth;
                return radius + (System.Math.Abs(off) < 0.5 ? shapes.Hump.Value * JsMath.Pow(JsMath.Cos(System.Math.PI * off), 2) : 0);
            }
            return radius + (shapes.CrouchHeight.Value - radius) * RollEase(RollClamp((model.Angle - open) / spec.Roll.Open));
        }

        /// <summary>diveroll.js:368 rollEnergy: the energy of the rolling body (J): its way on and its turning about the contact, and its height.</summary>
        private static double RollEnergy(DiveRollModel model, double inertiaNow, double radius)
        {
            double kg = model.Capacity.Kg;
            double v = model.V[0];
            return 0.5 * kg * v * v * (1 + inertiaNow / (kg * radius * radius)) + kg * RollG * (model.Centre[1] - model.Lift);
        }

        private static void Along(DiveRollModel model, double distance)
        {
            model.Centre[0] += model.Dir[0] * distance;
            model.Centre[2] += model.Dir[1] * distance;
            model.Travelled += distance;
        }

        /// <summary>
        /// diveroll.js:378 stepDiveRollModel: one step of the model. Returns the outcome once there is one: "rise" (his feet under him),
        /// "slammed" (the arms gave and the shoulder took more than he can), "stalled" (on his back, out of momentum); else null.
        /// </summary>
        public static string StepDiveRollModel(Tables t, DiveRollModel model, Fighter fighter, double dt)
        {
            CfgWorldDiveRoll spec = t.Config.World.DiveRoll;
            BodyModel shapes = RollShapes(t, fighter, model.Side);
            model.T += dt;
            model.Elapsed += dt;
            if (model.Phase == "gather")
            {
                Along(model, model.V[0] * dt);
                // Down into the crouch and up out of it as the legs drive.
                model.Stand ??= model.Centre[1];
                double dip = Js.Max(0, model.Stand.Value - model.Lift - RollSupport(fighter, shapes.Crouch)) * model.Running;
                model.Centre[1] = model.Stand.Value - dip * JsMath.Sin(System.Math.PI * RollClamp(model.T / model.Gather));
                if (model.T >= model.Gather)
                {
                    model.Centre[1] = model.Stand.Value;
                    RollTakeoff(t, model, fighter);
                }
                return null;
            }
            if (model.Phase == "air")
            {
                Along(model, model.V[0] * dt);
                model.V[1] -= RollG * dt;
                model.Centre[1] += model.V[1] * dt;
                model.Angle += model.Spin * dt;
                List<double[]> flying = RollTurned(RollShapeNow(t, model, shapes), RollBank(t, model), model.Angle);
                if (model.Centre[1] - model.Lift <= RollSupport(fighter, flying) && model.V[1] <= 0)
                {
                    model.Centre[1] = model.Lift + RollSupport(fighter, flying);
                    model.Dive = model.Travelled;
                    RollHandsDown(t, model, fighter, shapes);
                    if (model.Slam > spec.Slam.FallFrom * model.Capacity.Bone) return model.Outcome = "slammed";
                }
                return null;
            }
            List<double[]> shape = RollTurned(RollShapeNow(t, model, shapes), RollBank(t, model), model.Angle);
            double height = RollRide(t, model, shapes);
            if (model.Phase == "hands")
            {
                // Over the hands: the body pivots on them at its way on over the reach, lowered by the arms onto the shoulder.
                Along(model, model.V[0] * dt);
                model.Angle += (model.V[0] / Js.Max(0.3, model.Reach.Value)) * dt + spec.Hands.Least * dt;
                model.Centre[1] = model.Lift + height;
                if (model.Angle - model.Touch >= spec.Hands.Turn)
                {
                    model.Phase = "roll";
                    model.T = 0;
                    double handsRadius = Js.Max(spec.Roll.LeastRadius, height);
                    model.Energy = RollEnergy(model, RollInertia(fighter, shape, RollAcross()), handsRadius) + (model.Boost ?? 0);
                }
                return null;
            }
            // Rolling: the energy he has, less the rolling resistance's work, paid out between his way on, his turning and his height.
            double radius = Js.Max(spec.Roll.LeastRadius, height);
            double kg = model.Capacity.Kg;
            model.Energy -= (model.Capacity.Loss * RollG + spec.Roll.Knock * (model.V[0] * model.V[0]) / radius) * kg * model.V[0] * dt;
            // Coming round onto his feet: his legs' surplus over his weight pays for the rise into the crouch, at up to `rock` m/s.
            if (model.Angle >= RollTurn - spec.Roll.Open) model.Energy += Js.Max(0, model.Capacity.Legs - 1) * kg * RollG * spec.Roll.Rock * dt;
            double turning = 1 + RollInertia(fighter, shape, RollAcross()) / (kg * radius * radius);
            double kinetic = model.Energy - kg * RollG * height;
            model.V[0] = kinetic > 0 ? JsMath.Sqrt((2 * kinetic) / (kg * turning)) : 0;
            model.Centre[1] = model.Lift + height;
            Along(model, model.V[0] * dt);
            model.Angle += (model.V[0] / radius) * dt;
            double feet = RollTurn - spec.Roll.Feet;
            if (model.Angle >= RollTurn)
            {
                model.Angle = RollTurn;
                return model.Outcome = "rise";
            }
            if (model.V[0] <= spec.Roll.Stall)
            {
                model.V[0] = 0;
                return model.Outcome = model.Angle >= feet ? "rise" : "stalled";
            }
            return null;
        }

        /// <summary>
        /// diveroll.js:462 diveRollOutlook: what a roll would come to from here, run on the model alone: the dive's length, the whole
        /// distance, the time to his feet, the arms' ratio, the slam, the outcome, and whether it is clean.
        /// </summary>
        public static DiveRollOutlook DiveRollOutlook(World world, Fighter fighter, double speed, double side = 1)
        {
            Tables t = world.Tables;
            double[] centre = { 0, RollCentreHeight(fighter), 0 };
            DiveRollModel model = DiveRollModel(world, fighter, speed, new double[] { 1, 0 }, centre, side);
            string outcome = null;
            for (int step = 0; step < 600 && outcome == null; step++) outcome = StepDiveRollModel(t, model, fighter, 1.0 / 120);
            CfgWorldDiveRoll spec = t.Config.World.DiveRoll;
            bool hurt = model.Slam > spec.Slam.HarmFrom * model.Capacity.Bone;
            return new DiveRollOutlook
            {
                Outcome = outcome ?? "stalled", Dive = model.Dive ?? model.Travelled, Distance = model.Travelled, Seconds = model.Elapsed, Slam = model.Slam,
                ArmRatio = model.ArmRatio ?? 0, Carry = model.V[0], Fold = model.Capacity.Fold, Takeoff = model.Capacity.Jump.V,
                Clean = outcome == "rise" && !hurt && model.Capacity.Jump.Can,
            };
        }

        /// <summary>diveroll.js:477 rollCentreHeight: his centre of mass's height over his floor now (m).</summary>
        private static double RollCentreHeight(Fighter fighter) => RollCentreOf(fighter)[1] - (fighter.Lift ?? 0);

        private static double[] RollCentreOf(Fighter fighter)
        {
            double[] masses = fighter.Body.Masses;
            double[] centre = { 0, 0, 0 };
            double kg = 0;
            for (int index = 0; index < RollParts; index++)
            {
                kg += masses[index];
                for (int axis = 0; axis < 3; axis++) centre[axis] += fighter.X[index * 3 + axis] * masses[index];
            }
            return V3.Scale(centre, 1 / kg);
        }

        private static double[] RollCentreVelocity(Fighter fighter)
        {
            double[] masses = fighter.Body.Masses;
            double[] velocity = { 0, 0, 0 };
            double kg = 0;
            for (int index = 0; index < RollParts; index++)
            {
                kg += masses[index];
                for (int axis = 0; axis < 3; axis++) velocity[axis] += fighter.V[index * 3 + axis] * masses[index];
            }
            return V3.Scale(velocity, 1 / kg);
        }

        // ---- In the game.

        /// <summary>diveroll.js:506 rollForward: his speed along the way he faces (m/s), his speed, and the unit way he is going ([x, z]).</summary>
        private static void RollForward(Fighter fighter, out double ahead, out double speed, out double[] dir)
        {
            double[] heading = { JsMath.Cos(fighter.Yaw), -JsMath.Sin(fighter.Yaw) };
            double vx = fighter.RootVelocity[0], vz = fighter.RootVelocity[1];
            speed = JsMath.Hypot(vx, vz);
            ahead = vx * heading[0] + vz * heading[1];
            dir = speed > 0.2 ? new[] { vx / speed, vz / speed } : heading;
        }

        /// <summary>
        /// diveroll.js:520 wantsDiveRoll: would his step out be a roll: going forward faster than a step can catch? Not a body that cannot
        /// dive (legs too weak to leave the floor, a broken one, a machine or a beast's frame).
        /// </summary>
        public static bool WantsDiveRoll(World world, Fighter fighter, Fighter striker = null)
        {
            CfgWorldDiveRoll spec = world.Tables.Config.World.DiveRoll;
            if (fighter.State != "up" || fighter.Mount != null || fighter.Jump != null || JsTruth.Of(fighter.Crawling) || fighter.Netted != null || DiveRollOf(fighter) != null) return false;
            // (`fighter.body.quadruped`: no field on the census's BodyModel (no corpus body is a beast's), undefined in every state.)
            if (fighter.Body.Gear.Machine) return false;
            if (fighter.Move < spec.Pushing && fighter.Rush == null) return false;
            RollForward(fighter, out double ahead, out double speed, out _);
            if (speed < 1e-3 || ahead < speed * JsMath.Cos(spec.Cone)) return false;
            double legLength = fighter.Body.Lengths.Thigh + fighter.Body.Lengths.Shank;
            double capture = ahead * JsMath.Sqrt(Js.Max(0.2, RollCentreHeight(fighter)) / RollG);
            double reach = spec.Catch * legLength * (striker?.Punch != null && !striker.Punch.Landed ? spec.Under : 1);
            if (capture < reach) return false;
            // He sees the ground he would roll over: not into a ditch or off a bank (the fall stays for the man knocked or carried there).
            if (FloorFallsAway(world, fighter)) return false;
            JumpModel model = Jump.JumpOf(world.Tables.Config, fighter, Motors.LimbShares(world, fighter).Leg, fighter.MotorScale);
            // (Anyone but the man played stops at empty: he cannot pay for it.)
            if (!JsTruth.Of(fighter.Player) && fighter.Stamina < spec.CostJumps * model.Cost) return false;
            return model.Can;
        }

        /// <summary>
        /// Whether the floor along the roll he would make lies more than a step's height (WORLD.terrain.stepUp) under or over the one he stands on
        /// (his own: no line of the web's). Looked at first every half metre out to 6 m, which on flat ground finds nothing and asks no
        /// more; only where it does is the roll's own length worked out (diveRollOutlook) and the floor read along that, and his height on.
        /// </summary>
        private static bool FloorFallsAway(World world, Fighter fighter)
        {
            Config config = world.Tables.Config;
            Arena arena = fighter.Arena ?? world.Arena;
            double lift = fighter.Lift ?? 0;
            double step = config.World.Terrain.StepUp;
            RollForward(fighter, out _, out double speed, out double[] dir);
            double[] centre = RollCentreOf(fighter);
            bool Lower(double along) => System.Math.Abs(GroundContact.FloorUnder(config, arena, centre[2] + dir[1] * along, centre[0] + dir[0] * along, lift, world.Memo) - lift) > step;
            bool any = false;
            for (double along = 0.5; along <= 6 && !any; along += 0.5) any = Lower(along);
            if (!any) return false;
            double reach = DiveRollOutlook(world, fighter, speed).Distance + fighter.Body.HeightM.Value;
            for (double along = 0.25; along <= reach; along += 0.25) if (Lower(along)) return true;
            return false;
        }

        /// <summary>
        /// diveroll.js:541 startDiveRoll: into the roll, along the way he is going, at `costJumps` of his own jump. `gathered`: already off
        /// the floor with his speed (a jump's landing rolled out): no crouch, straight to the hands.
        /// </summary>
        public static bool StartDiveRoll(World world, Fighter fighter, bool gathered = false, double aside = 0, string reason = "dives into a roll")
        {
            Tables t = world.Tables;
            CfgWorldDiveRoll spec = t.Config.World.DiveRoll;
            RollForward(fighter, out double motionAhead, out _, out double[] motionDir);
            // (`aside`: the legs push off the line he was going, rad to his left.)
            double[] dir = { motionDir[0] * JsMath.Cos(aside) - motionDir[1] * JsMath.Sin(aside), motionDir[0] * JsMath.Sin(aside) + motionDir[1] * JsMath.Cos(aside) };
            double ahead = motionAhead * JsMath.Cos(aside);
            double[] centre = RollCentreOf(fighter);
            double side = fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Main == "l" ? -1 : 1;
            double[] heading = { dir[0], 0, dir[1] };
            double yaw = JsMath.Atan2(-heading[2], heading[0]);
            // The shape he starts from: his body as it stands now, in the roll's frame.
            var from = new List<double[]>(P.Count);
            for (int index = 0; index < P.Count; index++) from.Add(RollToFrame(V3.Sub(Point(fighter.X, index), centre), yaw));
            DiveRollModel model = DiveRollModel(world, fighter, Js.Max(0, ahead), dir, centre, side, from, fighter.Lift ?? 0, gathered);
            if (gathered)
            {
                double[] velocity = RollCentreVelocity(fighter);
                model.V = new[] { Js.Max(0, velocity[0] * dir[0] + velocity[2] * dir[1]), velocity[1] };
                model.Flight = 0;
                model.Spin = spec.Dive.Reach / spec.Dive.LeastFlight;
            }
            Overdraft.DrawStamina(world.Tables.Config, fighter, spec.CostJumps * model.Capacity.Jump.Cost);
            fighter.Yaw = yaw;
            fighter.State = "rising";
            SetDiveRoll(fighter, new DiveRollState { Model = model, StartedAt = world.Time, Yaw = yaw, Targets = null, Velocities = null, Impulse = new double[] { 0, 0, 0 } });
            fighter.Rise = null;
            fighter.JsSet("rise"); // diveroll.js:564 `fighter.rise = null`: the key holds null, last if new (E4b key log)
            fighter.Punch = null;
            fighter.JsSet("punch");
            fighter.Defence = null;
            fighter.JsSet("defence");
            fighter.GuardHeld = false;
            fighter.Rush = null;
            fighter.JsSet("rush");
            fighter.Move = 0;
            fighter.Strafe = 0;
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "diveRoll", Fighter = fighter.Id, Speed = model.V[0], Effects = new List<string> { reason } });
            return true;
        }

        /// <summary>diveroll.js:576 rollToFrame: a vector from the world into the roll's frame (x along the way, z to his left).</summary>
        private static double[] RollToFrame(double[] v, double yaw)
        {
            double cos = JsMath.Cos(yaw);
            double sin = JsMath.Sin(yaw);
            return new[] { v[0] * cos - v[2] * sin, v[1], v[0] * sin + v[2] * cos };
        }

        private static double[] RollFromFrame(double[] v, double yaw)
        {
            double cos = JsMath.Cos(yaw);
            double sin = JsMath.Sin(yaw);
            return new[] { v[0] * cos + v[2] * sin, v[1], -v[0] * sin + v[2] * cos };
        }

        /// <summary>diveroll.js:589 diveRollTarget: where his muscles drive each part this substep (all parts at once, on the first).</summary>
        public static PartTarget DiveRollTarget(Tables t, Fighter fighter, int index) => DiveRollTarget(t, fighter, DiveRollOf(fighter), index);

        /// <summary>diveRollTarget over the roll's state given (what the source reads from `fighter.diveRoll`).</summary>
        public static PartTarget DiveRollTarget(Tables t, Fighter fighter, DiveRollState roll, int index)
        {
            EnsureRollTargets(t, fighter, roll);
            return new PartTarget { Target = roll.Targets[index], Velocity = roll.Velocities[index] };
        }

        /// <summary>
        /// DiveRollTarget written into <paramref name="target"/> and <paramref name="velocity"/> (the solver's own): no new object a part.
        /// </summary>
        public static void DiveRollTargetInto(Tables t, Fighter fighter, int index, double[] target, double[] velocity)
        {
            DiveRollState roll = DiveRollOf(fighter);
            EnsureRollTargets(t, fighter, roll);
            double[] at = roll.Targets[index], moving = roll.Velocities[index];
            target[0] = at[0]; target[1] = at[1]; target[2] = at[2];
            velocity[0] = moving[0]; velocity[1] = moving[1]; velocity[2] = moving[2];
        }

        // Every part's target and velocity, worked out once for the model as it stands: the model moves once a step (UpdateDiveRoll, which
        // forgets them), and nothing else they are made of changes between. The source made them again at every part 0 asked, which the
        // solver asks every substep: the same numbers eight times a step, some 15 KB each.
        private static void EnsureRollTargets(Tables t, Fighter fighter, DiveRollState roll)
        {
            if (roll.Targets == null)
            {
                DiveRollModel model = roll.Model;
                BodyModel shapes = RollShapes(t, fighter, model.Side);
                List<double[]> shape = RollShapeNow(t, model, shapes);
                List<double[]> now = RollTurned(shape, RollBank(t, model), model.Angle);
                double rate = model.Phase == "air" ? model.Spin
                    : model.Phase == "gather" ? 0
                    : model.Phase == "hands" ? model.V[0] / Js.Max(0.3, model.Reach ?? 0.8)
                    : model.V[0] / Js.Max(t.Config.World.DiveRoll.Roll.LeastRadius, RollRide(t, model, shapes));
                List<double[]> ahead = RollTurned(shape, RollBank(t, model), model.Angle + 0.01);
                double[] along = { model.Dir[0] * model.V[0], model.Phase == "air" ? model.V[1] : 0, model.Dir[1] * model.V[0] };
                roll.Targets = new List<double[]>(now.Count);
                for (int i = 0; i < now.Count; i++) roll.Targets.Add(V3.Add(model.Centre, RollFromFrame(now[i], roll.Yaw)));
                roll.Velocities = new List<double[]>(now.Count);
                for (int part = 0; part < now.Count; part++) roll.Velocities.Add(V3.Add(along, RollFromFrame(V3.Scale(V3.Sub(ahead[part], now[part]), rate / 0.01), roll.Yaw)));
                // Nothing is driven into the floor: a part the shape would put under it rests on it, and comes down onto it no faster than it is already coming.
                for (int part = 0; part < RollParts; part++)
                {
                    double floor = model.Lift + fighter.Radius[part];
                    if (roll.Targets[part][1] < floor)
                    {
                        roll.Targets[part][1] = floor;
                        roll.Velocities[part][1] = Js.Max(0, roll.Velocities[part][1]);
                    }
                }
            }
        }

        /// <summary>
        /// diveroll.js:619 updateDiveRoll: each step of a roll: the model on, his root carried with it, and what ends it. Returns null while
        /// he rolls; "rise" once he is getting up from the crouch; "fell" when it was lost.
        /// </summary>
        public static string UpdateDiveRoll(World world, Fighter fighter, double dt) => UpdateDiveRoll(world, fighter, DiveRollOf(fighter), dt);

        /// <summary>updateDiveRoll over the roll's state given (what the source reads from `fighter.diveRoll`).</summary>
        public static string UpdateDiveRoll(World world, Fighter fighter, DiveRollState roll, double dt)
        {
            Tables t = world.Tables;
            CfgWorldDiveRoll spec = t.Config.World.DiveRoll;
            DiveRollModel model = roll.Model;
            roll.Targets = null;
            // His body off the model's line (a blow, a man, a wall) and the roll is lost.
            double[] centre = RollCentreOf(fighter);
            double gap = JsMath.Hypot(centre[0] - model.Centre[0], centre[2] - model.Centre[2]);
            if (model.Phase != "gather" && gap > spec.BreakGap * fighter.Body.HeightM.Value) return RollLost(world, fighter, "stopped in his roll");
            if (OverHisFloor(model, fighter)) return RollLost(world, fighter, "rolls off his floor");
            // A blow or a body met changes his way on, as a whole body of his mass: along it, his roll's speed; across it past
            // `knockBreak` m/s, or brought to a stop, and the roll is lost.
            double kg = model.Capacity.Kg;
            double[] knock = V3.Scale(roll.Impulse, 1 / kg);
            roll.Impulse = new double[] { 0, 0, 0 };
            double along = knock[0] * model.Dir[0] + knock[2] * model.Dir[1];
            double across = JsMath.Hypot(knock[0] - along * model.Dir[0], knock[2] - along * model.Dir[1]);
            if (across > spec.KnockBreak) return RollLost(world, fighter, "knocked out of his roll");
            if (along < 0 && model.V[0] + along <= spec.Roll.Stall && model.Phase != "gather") return RollLost(world, fighter, "stopped in his roll");
            if (along != 0 && model.Phase != "gather")
            {
                double before = model.V[0];
                model.V[0] = Js.Max(0, before + along);
                if (model.Phase == "roll") model.Energy += 0.5 * kg * (model.V[0] * model.V[0] - before * before);
            }
            // Come round onto his feet: he settles into the crouch until his hips are up in it or `settleMost` s have gone, then stands.
            if (model.Outcome == "rise")
            {
                model.Settle = (model.Settle ?? 0) + dt;
                double step = Js.Min(model.V[0], spec.Rise.Brake * dt);
                model.Carried = Js.Max(model.Carried ?? 0, model.V[0]);
                model.V[0] -= step;
                model.Centre[0] += model.Dir[0] * model.V[0] * dt;
                model.Centre[2] += model.Dir[1] * model.V[0] * dt;
                fighter.Root = new[] { model.Centre[0], model.Centre[2] };
                double hips = fighter.X[P.Pelvis * 3 + 1] - model.Lift;
                double crouched = model.Centre[1] - model.Lift + RollShapes(t, fighter, model.Side).Crouch[P.Pelvis][1];
                if (hips < spec.Rise.Settled * crouched && model.Settle < spec.Rise.SettleMost) return null;
                RollComeUp(world, fighter, model);
                return "rise";
            }
            string outcome = StepDiveRollModel(t, model, fighter, dt);
            fighter.Root = new[] { model.Centre[0], model.Centre[2] };
            if (outcome == "slammed")
            {
                RollHurtShoulder(world, fighter, model);
                return RollLost(world, fighter, "his arms give: lands on his shoulder");
            }
            if (outcome == "stalled") return RollLost(world, fighter, "runs out of roll: on his back");
            if (outcome == "rise" && model.Slam > spec.Slam.HarmFrom * model.Capacity.Bone) RollHurtShoulder(world, fighter, model);
            if (model.Elapsed > spec.Most) return RollLost(world, fighter, "tangled in his roll");
            return null;
        }

        /// <summary>
        /// The roll's floor is the one under him now, not the one he dived from (his own: no line of the web's). In the air he falls on to it,
        /// however far below; gathering, he runs on it. On it already (over his hands, rolling, coming round), with it gone from under him by
        /// more than half his centre's height over it (or risen as much before him), he has rolled off an edge (or into a bank): true, and the roll is lost to a fall. (Cerignola, 12-25: a
        /// man dived on the bank's lip and rolled across the ditch through the air at the bank's height, his feet 2.3 m over its floor.)
        /// </summary>
        public static bool OverHisFloor(DiveRollModel model, Fighter fighter)
        {
            double under = fighter.Lift ?? 0;
            double drop = model.Lift - under;
            if (drop == 0) return false;
            bool onIt = model.Phase != "gather" && model.Phase != "air";
            double rode = model.Centre[1] - model.Lift;
            model.Lift = under;
            // (Up as down: a bank met in the air or in the roll stops it; nobody is carried up a face by his roll.)
            if (model.Phase == "air") return under > model.Centre[1];
            if (onIt && System.Math.Abs(drop) > 0.5 * rode) return true;
            model.Centre[1] -= drop;
            if (model.Stand != null) model.Stand = model.Stand.Value - drop;
            return false;
        }

        /// <summary>diveroll.js:671 rollHurtShoulder: the shoulder took what the arms did not: the trunk bruised past what his bones take.</summary>
        private static void RollHurtShoulder(World world, Fighter fighter, DiveRollModel model)
        {
            CfgWorldDiveRollSlam spec = world.Tables.Config.World.DiveRoll.Slam;
            double past = model.Slam - spec.HarmFrom * model.Capacity.Bone;
            if (past <= 0 || JsTruth.Of(model.Hurt)) return;
            model.Hurt = true;
            AddDamage(world.Tables, fighter, "trunk", spec.Harm * past, false);
        }

        private static string RollLost(World world, Fighter fighter, string reason)
        {
            SetDiveRoll(fighter, null);
            Balance.Fall(world, fighter, reason);
            return "fell";
        }

        /// <summary>
        /// diveroll.js:690 rollComeUp: up from the roll: in the crouch, his feet under him, facing the way he rolled; rising.js's stand from
        /// there, the shorter the more of his way on he still has.
        /// </summary>
        private static void RollComeUp(World world, Fighter fighter, DiveRollModel model)
        {
            Tables t = world.Tables;
            CfgWorldDiveRollRise spec = t.Config.World.DiveRoll.Rise;
            CfgWorldRise rise = t.Config.World.Rise;
            SetDiveRoll(fighter, null);
            fighter.Yaw = JsMath.Atan2(-model.Dir[1], model.Dir[0]);
            // He stands up over his feet.
            double[] feet = V3.Lerp(Point(fighter.X, P.LFoot), Point(fighter.X, P.RFoot), 0.5);
            fighter.Root = new[] { feet[0], feet[2] };
            Feet.PlantFeet(fighter);
            string lead = model.Side > 0 ? "l" : "r";
            RiseMargins margins = Rising.RiseMargins(world, fighter, 1, lead);
            double seconds = (rise.Seconds.Stand * Rising.StagePace(t, margins.Stand) * (margins.Braced ? rise.BraceSlow : 1)) / fighter.Body.Gear.Foot;
            var from = new List<double[]>(P.Count);
            for (int index = 0; index < P.Count; index++) from.Add(Point(fighter.X, index));
            double carry = Js.Min(spec.CarryMost, spec.Carry * (model.Carried ?? model.V[0]));
            var risen = new Rise
            {
                Stage = "stand", T = carry * seconds, Elapsed = 0, Seconds = seconds, From = from, To = null, Roll = null, Lead = lead,
                Braced = margins.Braced, Tries = 0, Margin = margins.Stand, Pushed = true, FromRoll = true,
            };
            fighter.Rise = risen;
            fighter.RiseFloor = fighter.Lift ?? 0;
            fighter.JsSet("rise"); // diveroll.js:703 `fighter.rise = { ... }` (E4b key log)
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "diveRollUp", Fighter = fighter.Id, Travelled = model.Travelled, Seconds = model.Elapsed, Slam = model.Slam, Effects = new List<string> { "rolls up onto his feet" },
            });
        }
    }
}
