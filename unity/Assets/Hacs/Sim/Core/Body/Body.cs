// src/body.js:200-1380 (slice C6b.3): a man's inputs completed (normaliseInputs) and his body built from them (buildBody, with boneStrength,
// fixedComposition and particleMasses). The module's tables are gen-body's (t.Body: Core/Body/BodyTables.g.cs); its private constants (SHARE,
// DENSITY, LENGTH, NECK_RISE, RIG_STATURE, ASSISTED) are written out below. Every expression is the source's, in its order of evaluation.
// The module keeps no memo: physiology.js's `settledBodies` (settleComposition's) is the caller's SettleCache, passed through (null: none).
// fighterFile (:1377, the menu's shareable file) is not ported: nothing in the simulation calls it.
//
// Undefined and null: a BodyInputs knows its keys (TableRecord), so `x === undefined` and `x ?? d` read as the source's; where the source
// does arithmetic on a number that may be absent, an undefined one is NaN and a null one 0 (Num), as JS's arithmetic reads them.
// The class is `Bodies` (namespace Hacs.Sim.Body is the body leaves' namespace, so no type can be named Body in Hacs.Sim).
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public static class Bodies
    {
        /// <summary>One tissue's row of body.js:34 SHARE: its share carried by each kind of segment.</summary>
        private sealed class TissueShare
        {
            private readonly double _head, _trunk, _upperArm, _forearm, _thigh, _shank;

            public TissueShare(double head, double trunk, double upperArm, double forearm, double thigh, double shank)
            {
                _head = head;
                _trunk = trunk;
                _upperArm = upperArm;
                _forearm = forearm;
                _thigh = thigh;
                _shank = shank;
            }

            /// <summary>`SHARE[tissue][kind]`: undefined (NaN) for a kind the row lacks.</summary>
            public double Of(string kind)
            {
                switch (kind)
                {
                    case "head": return _head;
                    case "trunk": return _trunk;
                    case "upperArm": return _upperArm;
                    case "forearm": return _forearm;
                    case "thigh": return _thigh;
                    case "shank": return _shank;
                    default: return double.NaN;
                }
            }
        }

        // body.js:34 SHARE: muscle and bone by Dempster's segment fractions, fat mostly on the trunk and thighs, "other" (organs, skin, blood)
        // mostly in the trunk and head.
        private static readonly TissueShare MuscleShare = new TissueShare(0.03, 0.44, 0.032, 0.024, 0.13, 0.073);
        private static readonly TissueShare BoneShare = new TissueShare(0.16, 0.34, 0.035, 0.03, 0.1, 0.085);
        private static readonly TissueShare FatShare = new TissueShare(0.02, 0.57, 0.035, 0.015, 0.11, 0.04);
        private static readonly TissueShare OtherShare = new TissueShare(0.12, 0.74, 0.02, 0.015, 0.025, 0.015);

        // body.js:40 DENSITY (kg per cubic metre).
        private const double MuscleDensity = 1060;
        private const double BoneDensityKg = 1850;
        private const double FatDensity = 900;
        private const double OtherDensity = 1050;

        // body.js:43 LENGTH: fractions of standing height (Drillis & Contini 1966); the arms and shoulders are ARM_LENGTHS'.
        private const double LengthAnkle = 0.039;
        private const double LengthShank = 0.246;
        private const double LengthThigh = 0.245;
        private const double LengthTrunk = 0.27;
        private const double LengthNeckToHead = 0.115;
        private const double LengthHipSpan = 0.1;
        private const double LengthHeadRadius = 0.055;

        // body.js:50 NECK_RISE: the head's joint over the neck's beyond LENGTH.neckToHead, a fraction of standing height.
        private const double NeckRise = 0.0057;

        // body.js:59 RIG_STATURE: the rig's stature over the stature given, for a man drawn on the base body (no fixed `build`).
        private const double RigStature = 0.99;

        /// <summary>A number the source does arithmetic on: undefined (absent) is NaN, null is 0.</summary>
        private static double Num(double? value, TableRecord owner, string key) => value ?? (owner.IsUndefined(key) ? double.NaN : 0);

        /// <summary>`record?.[key]` for a number key read with `??`: null where the record or the key is undefined, or the key holds null.</summary>
        private static double? Given(TableRecord record, string key) => record == null || record.IsUndefined(key) ? null : record.Get(key) as double?;

        // body.js:1084 clamp.
        private static double Clamp(double value, double low, double high) => Js.Min(high, Js.Max(low, value));

        // body.js:1083 segmentKind: 'lUpperArm' -> 'upperArm' (a leading l or r before a capital dropped, the first letter lowered).
        private static string SegmentKind(string key)
        {
            if (key.Length > 1 && (key[0] == 'l' || key[0] == 'r') && key[1] >= 'A' && key[1] <= 'Z') key = key.Substring(1);
            return key.Length == 0 ? key : char.ToLowerInvariant(key[0]) + key.Substring(1);
        }

        /// <summary>`FRAMES[inputs.frame] ?? FRAMES.medium`.</summary>
        private static FrameSpec FrameOf(Tables t, BodyInputs inputs) => JsObj.At(t.Body.Frames, inputs.Frame) ?? t.Body.Frames["medium"];

        /// <summary>
        /// boneStrength(inputs, tScore, frame, build) (body.js:200): a body's bones against the reference bone's (BODY.bone): `mineral`, `section`,
        /// `strength`, `toughness` and `impact`, each 1 for the reference man. A fixed build is its frame and its own `bones`, as given.
        /// </summary>
        public static Bone BoneStrength(Tables t, BodyInputs inputs, double tScore, FrameSpec frame, BodyBuild build = null)
        {
            if (build != null)
            {
                double given = frame.Bone * (Given(build, "bones") ?? 1);
                return new Bone { Mineral = 1, Section = given, Strength = given, Toughness = given, Impact = given };
            }
            BodyTable body = t.Body.Body;
            BodyBone spec = body.Bone;
            double mineral = Js.Max(0.35, 1 + 0.1 * tScore);
            double sex = inputs.Sex == "female" ? body.ReferenceBoneKg.Female / body.ReferenceBoneKg.Male : 1;
            double section = JsMath.Pow(frame.Bone, spec.WidthPower) * sex * JsMath.Pow(inputs.HeightCm / 100 / body.ReferenceHeightM, 2);
            double decades = Js.Max(0, (inputs.Age ?? 27) - spec.AgeFrom) / 10;
            double strong = Js.Max(spec.AgeFloor, 1 - spec.StrengthPerDecade * decades);
            double tough = Js.Max(spec.AgeFloor, 1 - spec.ToughnessPerDecade * decades);
            double sound = JsMath.Pow(mineral, spec.DensityPower) * section;
            return new Bone { Mineral = mineral, Section = section, Strength = sound * strong, Toughness = sound * tough, Impact = sound * JsMath.Sqrt(strong * tough) };
        }

        /// <summary>
        /// normaliseInputs(rawInputs) (body.js:1091): the player's inputs completed, a new object (`rawInputs` null: undefined). Exercise from an
        /// old file's `training`; his skill (his own, a hero's 1, his kit's, an ordinary man's); his kit's hair; the calories that settle at an
        /// old file's `bodyFat` (0.16 by default). `training` and `bodyFat` are deleted.
        /// </summary>
        public static BodyInputs NormaliseInputs(Tables t, BodyInputs rawInputs)
        {
            BodyInputs defaults = t.Body.DefaultInputs;
            BodyInputs raw = rawInputs;
            // `{ ...DEFAULT_INPUTS, ...rawInputs, look: { ...DEFAULT_INPUTS.look, ...rawInputs?.look } }` (`look` keeps DEFAULT_INPUTS' place).
            BodyLook look = raw?.Look != null ? BodyLook.JsSpread(defaults.Look, raw.Look) : BodyLook.JsWith(defaults.Look);
            BodyInputs inputs = BodyInputs.JsWith(raw != null ? BodyInputs.JsSpread(defaults, raw) : BodyInputs.JsWith(defaults), ("look", look));
            if (raw == null || (raw.Exercise == null && raw.IsUndefined("exercise")))
            {
                inputs.Exercise = raw?.Training ?? defaults.Exercise;
                inputs.SetKey("exercise");
            }
            // His own skill; else a hero's, the best there is; else what his kit's men are trained to (OUTFITS[kind].skill), else an ordinary man's.
            if (raw == null || (raw.Skill == null && raw.IsUndefined("skill")))
            {
                inputs.Skill = raw?.Hero == true ? 1 : JsObj.At(t.Outfits.Outfits, inputs.Outfit?.Kind)?.Skill ?? defaults.Skill;
                inputs.SetKey("skill");
            }
            // A kit that dresses its men's hair one way (OUTFITS[kind].hairStyle: the samurai's sakayaki), for every man in it.
            string kitHair = JsObj.At(t.Outfits.Outfits, inputs.Outfit?.Kind)?.HairStyle;
            if (!string.IsNullOrEmpty(kitHair) && inputs.Sex != "female") inputs.Look = BodyLook.JsWith(inputs.Look, ("hairStyle", kitHair));
            if (raw == null || (raw.Calories == null && raw.IsUndefined("calories")))
            {
                FrameSpec frame = FrameOf(t, inputs);
                inputs.Calories = Js.Round(Physiology.CaloriesForBodyFat(t, inputs, raw?.BodyFat ?? 0.16, frame.Lean));
                inputs.SetKey("calories");
            }
            // (body.js:1106-1110: street clothes from before outfits, an old file's `clothing`, made the casual outfit and were deleted. BodyInputs
            // has no `clothing` key, so no BodyInputs carries one: census need, scratchpad needs/c6b3.md.)
            inputs.JsDelete("training");
            inputs.JsDelete("bodyFat");
            return inputs;
        }

        /// <summary>
        /// buildBody(rawInputs) (body.js:1117): the full body model from a character's inputs. `moves` and `memo` are what gearTraits reads (the
        /// world's memos); `settled` the world's settleComposition memo (physiology.js settledBodies; null computes every time, the same numbers).
        /// The inputs are normalised into a new object, which the body holds and gets `training` and `bodyFat` written into.
        /// </summary>
        public static BodyModel BuildBody(Tables t, Moves moves, MemoTables memo, BodyInputs rawInputs, SettleCache settled = null)
        {
            BodyTable B = t.Body.Body;
            BodyInputs inputs = NormaliseInputs(t, rawInputs);
            FrameSpec frame = FrameOf(t, inputs);
            double yearsAging = Js.Max(0, Num(inputs.Age, inputs, "age") - B.AgingFrom);

            // A fixed build (`inputs.build`: a robot, an animal) is what it is: its mass and fat given, no diet or bone density settling into them.
            BodyBuild build = inputs.Build;
            // `statureM`: the height he is given, which his mass, bone and shape are of; `heightM`: the rig's, every length's measure (RIG_STATURE).
            double statureM = inputs.HeightCm / 100;
            double rigScale = build != null ? 1 : RigStature;
            double heightM = statureM * rigScale;
            Composition composition = build != null ? FixedComposition(build, statureM) : CompositionOf(Physiology.SettleComposition(t, inputs, frame.Lean, settled));
            double leanKg = composition.Lean;
            double fatKg = composition.Fat;
            double massKg = leanKg + fatKg;
            // Downstream reads training (skill, recruitment) and body fat from inputs.
            inputs.Training = inputs.Exercise;
            inputs.SetKey("training");
            inputs.BodyFat = composition.BodyFat;
            inputs.SetKey("bodyFat");
            double tScore = build != null ? 0 : Physiology.BoneTScore(t, inputs, massKg, composition.BodyFat);
            // Bone: the frame's skeleton, denser or more porous by its T-score (each SD ~10% of bone mineral).
            double boneDensity = Js.Max(0.35, 1 + 0.1 * tScore) * frame.Bone;
            Bone bone = BoneStrength(t, inputs, tScore, frame, build);
            double boneKg = ReferenceBoneKg(B, inputs.Sex) * JsMath.Pow(statureM / B.ReferenceHeightM, 3) * Js.Max(0.6, 1 + 0.05 * tScore) * frame.Bone;
            double otherKg = B.OrganShareOfLean * leanKg + B.OrganPerFatKg * fatKg;
            double muscleKg = Js.Max(0.05 * leanKg, leanKg - boneKg - otherKg);
            double ffmi = leanKg / (statureM * statureM);
            // What the years (and the feeding) have left (aging.js): strength falls faster than muscle, so each kilo left is weaker too.
            double starving = build != null ? 0 : Physiology.Starvation(t, inputs, composition.BodyFat);
            AgeingResult aged = Aging.Ageing(t, inputs, composition.BodyFat, starving);
            // A build's `strength`: force per kilogram of its muscle (or motor) against a man's.
            double muscleQuality = (aged.Strength / JsMath.Pow(aged.Muscle, B.AllometryExponent)) * (Given(build, "strength") ?? 1);
            // The same for the stat sheet without starvation, which the sheet weighs on its own (physiology.js STATS.starvationWeakness).
            AgeingResult unstarved = build != null ? null : Aging.Ageing(t, inputs, composition.BodyFat);
            double ageQuality = unstarved != null ? unstarved.Strength / JsMath.Pow(unstarved.Muscle, B.AllometryExponent) : 1;

            // A build's own proportions (`lengths`, shares of height) over a man's: `{ ...LENGTH, ...ARM_LENGTHS[sex] }`, in that key order.
            BodyBuildLengths own = build?.Lengths;
            ArmLengthsSpec arms = t.Body.ArmLengths[inputs.Sex == "female" ? "female" : "male"];
            var lengths = new Lengths
            {
                Ankle = (Given(own, "ankle") ?? LengthAnkle) * heightM,
                Shank = (Given(own, "shank") ?? LengthShank) * heightM,
                Thigh = (Given(own, "thigh") ?? LengthThigh) * heightM,
                Trunk = (Given(own, "trunk") ?? LengthTrunk) * heightM,
                NeckToHead = (Given(own, "neckToHead") ?? LengthNeckToHead) * heightM,
                HipSpan = (Given(own, "hipSpan") ?? LengthHipSpan) * heightM,
                HeadRadius = (Given(own, "headRadius") ?? LengthHeadRadius) * heightM,
                UpperArm = (Given(own, "upperArm") ?? arms.UpperArm) * heightM,
                ElbowToWrist = (Given(own, "elbowToWrist") ?? arms.ElbowToWrist) * heightM,
                WristToFist = (Given(own, "wristToFist") ?? arms.WristToFist) * heightM,
                ShoulderSpan = (Given(own, "shoulderSpan") ?? arms.ShoulderSpan) * heightM,
            };
            // (The forearm to the fist: the elbow to the wrist and the wrist to the fist, unless a build gives its own.)
            lengths.ForearmToFist = (Given(own, "forearmToFist") ?? arms.ElbowToWrist + arms.WristToFist) * heightM;
            // (`build?.lengths?.neckToHead === undefined`: a build with a neck of its own keeps it.)
            double neckRise = own == null || own.IsUndefined("neckToHead") ? NeckRise * heightM : 0;
            lengths.NeckToHead += neckRise;
            lengths.HipSpan *= frame.Width;
            double training = Num(inputs.Training, inputs, "training");
            lengths.ShoulderSpan *= frame.Width * (1 + 0.06 * training);

            // Training grows the arms (and shoulders) disproportionately; starvation strips the limbs before the trunk. Shares are renormalised
            // to sum to the body's muscle. (`{ ...SHARE.muscle }`, kind by kind; a build's own spread of muscle, multiples of a man's share.)
            BodyBuildMuscle spread = build?.Muscle;
            double shareHead = MuscleShare.Of("head") * (Given(spread, "head") ?? 1);
            double shareTrunk = MuscleShare.Of("trunk") * (Given(spread, "trunk") ?? 1);
            double shareUpperArm = MuscleShare.Of("upperArm") * (Given(spread, "upperArm") ?? 1);
            double shareForearm = MuscleShare.Of("forearm") * (Given(spread, "forearm") ?? 1);
            double shareThigh = MuscleShare.Of("thigh") * (Given(spread, "thigh") ?? 1);
            double shareShank = MuscleShare.Of("shank") * (Given(spread, "shank") ?? 1);
            double exercise = Num(inputs.Exercise, inputs, "exercise");
            shareUpperArm *= 1 + B.ArmHypertrophy * JsMath.Pow(exercise, 2.5);
            shareForearm *= 1 + B.ArmHypertrophy * JsMath.Pow(exercise, 2.5);
            shareUpperArm /= 1 + B.LimbWasting * starving;
            shareForearm /= 1 + B.LimbWasting * starving;
            shareThigh /= 1 + B.LimbWasting * starving;
            shareShank /= 1 + B.LimbWasting * starving;
            double shareTotal = shareHead + shareTrunk + 2 * (shareUpperArm + shareForearm + shareThigh + shareShank);
            shareHead /= shareTotal;
            shareTrunk /= shareTotal;
            shareUpperArm /= shareTotal;
            shareForearm /= shareTotal;
            shareThigh /= shareTotal;
            shareShank /= shareTotal;

            var segments = new OrderedMap<string, Segment>(true);
            TableMap<SegmentSpec> segmentTable = t.Body.Segments;
            bool rigid = build?.Rigid == true;
            for (int i = 0; i < segmentTable.Count; i++)
            {
                string key = segmentTable.KeyAt(i);
                string kind = SegmentKind(key);
                double muscleShare = kind == "head" ? shareHead : kind == "trunk" ? shareTrunk : kind == "upperArm" ? shareUpperArm
                    : kind == "forearm" ? shareForearm : kind == "thigh" ? shareThigh : kind == "shank" ? shareShank : double.NaN;
                var tissue = new Tissue
                {
                    Muscle = muscleKg * muscleShare,
                    Bone = boneKg * BoneShare.Of(kind),
                    Fat = fatKg * FatShare.Of(kind),
                    Other = otherKg * OtherShare.Of(kind),
                };
                double length = kind == "head" ? lengths.NeckToHead : kind == "trunk" ? lengths.Trunk : LengthOf(lengths, kind == "forearm" ? "forearmToFist" : kind);
                // (His own segment's section, at his given stature, drawn RIG_STATURE smaller with the rest of the rig: `rigScale`.)
                double sectionLength = kind == "head" ? length - neckRise : length;
                double boneLitres = tissue.Bone / BoneDensityKg;
                double muscleLitres = tissue.Muscle / MuscleDensity;
                double otherLitres = tissue.Other / OtherDensity;
                double fatLitres = tissue.Fat / FatDensity;
                segments[key] = new Segment
                {
                    Kind = kind,
                    Length = length,
                    Tissue = tissue,
                    Mass = tissue.Muscle + tissue.Bone + tissue.Fat + tissue.Other,
                    // Concentric layers: bone inside, muscle (with organs) around it, fat outside.
                    BoneRadius = RadiusFor(boneLitres, sectionLength, rigScale),
                    MuscleRadius = RadiusFor(boneLitres + muscleLitres + otherLitres, sectionLength, rigScale),
                    SkinRadius = RadiusFor(boneLitres + muscleLitres + otherLitres + fatLitres, sectionLength, rigScale),
                    // Fat makes flesh softer and thicker; muscle firmer. A rigid build (a machine's shells) gives as little as armour does.
                    FleshFirmness = rigid ? 1 : Clamp(tissue.Muscle / (tissue.Muscle + tissue.Fat * 1.6 + 1e-6), 0.2, 1),
                };
            }
            double lArm = segments["lUpperArm"].Tissue.Muscle + segments["lForearm"].Tissue.Muscle;
            double rArm = segments["rUpperArm"].Tissue.Muscle + segments["rForearm"].Tissue.Muscle;
            double lLeg = segments["lThigh"].Tissue.Muscle + segments["lShank"].Tissue.Muscle;
            double rLeg = segments["rThigh"].Tissue.Muscle + segments["rShank"].Tissue.Muscle;
            double trunkMuscle = segments["trunk"].Tissue.Muscle;
            double headMass = segments["head"].Mass;
            // Neck muscle is what couples the head to the body when it is hit.
            double neckIndex = Clamp((ffmi - 15) / 9, 0, 1.4) * muscleQuality;

            // What he wears weighs: armour is spread over the body like its own mass, moved by the same muscles, knocked back with the same body.
            GearTraits gear = Outfits.GearTraits(t, moves, memo, inputs);
            // In heels the ankle stands on the boot, not the floor: the whole body is lifted.
            lengths.Ankle += gear.HeelLift;
            double gearKg = massKg * gear.ExtraMass;
            double[] masses = ParticleMasses(t, segments, massKg);
            for (int i = 0; i < masses.Length; i++) masses[i] = masses[i] * (1 + gear.ExtraMass);
            BodyForcePerMuscleKg force = B.ForcePerMuscleKg;
            var motorForce = new double[P.Count];
            // Trained punchers recruit more of their muscle, faster: the larger part of the elite-novice gap in hand speed is skill, not size.
            double neuralDrive = B.NeuralDriveBase + B.NeuralDriveTrained * training;
            var strikeForce = new double[P.Count];
            var topSpeed = new double[P.Count];
            for (int i = 0; i < topSpeed.Length; i++) topSpeed[i] = double.PositiveInfinity;
            // Fast fibres: training builds them; old age wastes them most (aging.js). A build's `fast`: its share against a man's.
            double fastFibres = (0.72 + 0.38 * training) * aged.Fast * (Given(build, "fast") ?? 1);
            double legLength = lengths.Thigh + lengths.Shank;
            // The trunk turns the shoulders into a punch: the same cross-section law.
            double trunkForce = Allometric(B, trunkMuscle, B.ReferenceMuscleKg.Trunk) * force.Trunk * muscleQuality;
            double bulkOf = Given(build, "bulk") ?? 1;
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                double arm = left ? lArm : rArm;
                double leg = left ? lLeg : rLeg;
                int hand = left ? P.LHand : P.RHand, elbow = left ? P.LElbow : P.RElbow, foot = left ? P.LFoot : P.RFoot, knee = left ? P.LKnee : P.RKnee;
                double armForce = Allometric(B, arm, B.ReferenceMuscleKg.Arm) * force.Arm * muscleQuality * neuralDrive;
                motorForce[hand] = armForce;
                motorForce[elbow] = armForce * 0.6;
                strikeForce[hand] = armForce;
                strikeForce[elbow] = armForce;
                double kickForce = Allometric(B, leg, B.ReferenceMuscleKg.Leg) * B.KickForcePerMuscleKg * muscleQuality * neuralDrive;
                strikeForce[foot] = kickForce;
                strikeForce[knee] = kickForce * 0.9;
                double armLength = lengths.UpperArm + lengths.ForearmToFist;
                topSpeed[hand] = B.TopSpeedPerMetre.Arm * armLength * fastFibres * Pennation(B, arm, armLength, B.ReferenceBulk.Arm, rigScale, bulkOf);
                topSpeed[elbow] = topSpeed[hand] * 0.85;
                topSpeed[foot] = B.TopSpeedPerMetre.Leg * legLength * fastFibres * Pennation(B, leg, legLength, B.ReferenceBulk.Leg, rigScale, bulkOf);
                topSpeed[knee] = topSpeed[foot] * 0.6;
                motorForce[left ? P.LShoulder : P.RShoulder] = trunkForce;
                motorForce[left ? P.LHip : P.RHip] = trunkForce;
                motorForce[knee] = Allometric(B, leg, B.ReferenceMuscleKg.Leg) * force.Leg * muscleQuality;
                motorForce[foot] = Allometric(B, leg, B.ReferenceMuscleKg.Leg) * force.Leg * 2 * muscleQuality;
            }
            motorForce[P.Neck] = trunkForce;
            motorForce[P.Pelvis] = Allometric(B, lLeg + rLeg, B.ReferenceMuscleKg.Leg * 2) * force.Leg * 1.5 * muscleQuality;
            motorForce[P.Head] = segments["head"].Tissue.Muscle * force.Neck * (0.5 + neckIndex);
            // body.js:1077 ASSISTED: a powered frame's motors (a kit's `assist`, multiples of the wearer's own force by part) push with his
            // muscles. By part in the table's order (arm, trunk, leg), each joint in its list's.
            double share = Given(gear.Assist, "arm") ?? 1;
            Assist(motorForce, strikeForce, P.LHand, share);
            Assist(motorForce, strikeForce, P.RHand, share);
            Assist(motorForce, strikeForce, P.LElbow, share);
            Assist(motorForce, strikeForce, P.RElbow, share);
            share = Given(gear.Assist, "trunk") ?? 1;
            Assist(motorForce, strikeForce, P.LShoulder, share);
            Assist(motorForce, strikeForce, P.RShoulder, share);
            Assist(motorForce, strikeForce, P.LHip, share);
            Assist(motorForce, strikeForce, P.RHip, share);
            Assist(motorForce, strikeForce, P.Neck, share);
            share = Given(gear.Assist, "leg") ?? 1;
            Assist(motorForce, strikeForce, P.LKnee, share);
            Assist(motorForce, strikeForce, P.RKnee, share);
            Assist(motorForce, strikeForce, P.LFoot, share);
            Assist(motorForce, strikeForce, P.RFoot, share);
            Assist(motorForce, strikeForce, P.Pelvis, share);
            // Armour and tight tailoring keep the limbs from swinging as fast; so do stiff, worn joints.
            double jointFreedom = B.JointSpeedFloor + (1 - B.JointSpeedFloor) * aged.Joints;
            for (int index = 0; index < topSpeed.Length; index += 1) topSpeed[index] *= gear.Swing * jointFreedom;
            // What the muscles themselves can push (getting up off the floor lifts with this: physics/rising.js), before the floor below.
            var muscleForce = (double[])motorForce.Clone();
            // A motor must at least hold its own particle up, or the fighter sags.
            for (int index = 0; index < motorForce.Length; index += 1) motorForce[index] = Js.Max(motorForce[index], masses[index] * 9.81 * 2.2);

            double limbCarry = 1 + gear.ExtraMass * gear.LimbsCarry;
            double gloveKg = B.GloveKg;
            double lArmKg = segments["lUpperArm"].Mass + segments["lForearm"].Mass + gloveKg;
            double rArmKg = segments["rUpperArm"].Mass + segments["rForearm"].Mass + gloveKg;
            double technique = 0.75 + 0.25 * training;
            // A load carried on his back (`outfit.packKg`: a flamethrower's tanks) is wind spent on carrying it.
            double packed = massKg / (massKg + (inputs.Outfit?.PackKg ?? 0));
            // A build's own endurance (a machine's battery): `aerobic`. (`inputs.aerobic`, a man of uncommon wind, is a key BodyInputs lacks: read
            // as undefined until the census has it, scratchpad needs/c6b3.md.)
            double aerobic = (Given(build, "aerobic") ?? Clamp((0.45 + 0.6 * training - 1.2 * Js.Max(0, inputs.BodyFat.Value - 0.15)) * aged.Aerobic, 0.1, 1.1)) * packed;
            BodyFractureN fractureN = B.FractureN;

            return new BodyModel
            {
                Inputs = inputs,
                HeightM = heightM,
                StatureM = statureM,
                MassKg = massKg + gearKg,
                BodyMassKg = massKg,
                GearKg = gearKg,
                Gear = gear,
                LeanKg = leanKg,
                MuscleKg = muscleKg,
                BoneKg = boneKg,
                FatKg = fatKg,
                Ffmi = ffmi,
                BoneDensity = boneDensity,
                Bone = bone,
                MuscleQuality = muscleQuality,
                AgeQuality = ageQuality,
                NeckIndex = neckIndex,
                Composition = composition,
                TScore = tScore,
                // The years: shares of a young body's (aging.js); joints 1 young; stoop, the back's forward lean (rad).
                Aged = new Aged { Muscle = aged.Muscle, Strength = aged.Strength, Fast = aged.Fast, Joints = aged.Joints, Aerobic = aged.Aerobic, Bone = aged.Bone, Stoop = aged.Stoop },
                Joints = aged.Joints,
                Stoop = aged.Stoop,
                Lengths = lengths,
                Segments = segments,
                Masses = masses,
                MotorForce = motorForce,
                MuscleForce = muscleForce,
                StrikeForce = strikeForce,
                TopSpeed = topSpeed,
                Aerobic = aerobic,
                // A limb's mass behind a blow; with the share of the kit bolted rigidly to it (`limbsCarry`).
                LimbKg = new LimbKg
                {
                    LArm = (segments["lUpperArm"].Mass + segments["lForearm"].Mass) * limbCarry + gloveKg,
                    RArm = (segments["rUpperArm"].Mass + segments["rForearm"].Mass) * limbCarry + gloveKg,
                    LLeg = (segments["lThigh"].Mass + segments["lShank"].Mass) * limbCarry,
                    RLeg = (segments["rThigh"].Mass + segments["rShank"].Mass) * limbCarry,
                },
                Technique = technique,
                // His own skill, as far as his kit lets him use it (OUTFITS skillFactor); a unit's man his own share of his unit's (`aptitude`).
                Skill = Js.Min(1, (inputs.Skill ?? 0.5) * (inputs.Aptitude ?? 1)) * gear.SkillFactor,
                Reach = lengths.UpperArm + lengths.ForearmToFist,
                ReachScale = (lengths.UpperArm + lengths.ForearmToFist) / (t.Body.ReachReference * heightM),
                HeadMass = headMass,
                // Effective head mass at impact: a strong neck braces the head, a trained fighter tucks the chin; a fitted helmet's mass is the head's.
                HeadEffectiveMass = headMass * (1 + 0.9 * neckIndex) * (0.75 + 0.35 * training) + gear.Helmet.Mass,
                // Effective striking mass by punch: arm mass, plus trunk mass brought in by rotation, scaled by technique.
                StrikeMass = new StrikeMass
                {
                    Jab = (lArmKg * 0.55) * technique,
                    Cross = (rArmKg * 0.6 + massKg * 0.012) * technique,
                    Hook = (lArmKg * 0.6 + massKg * 0.01) * technique,
                    Uppercut = (rArmKg * 0.6 + massKg * 0.01) * technique,
                },
                // Head speed change that drops this fighter; a build's `brain`: how much more of a speed change its brain takes than a man's.
                Chin = 3.1 * (0.8 + 0.25 * neckIndex) * Js.Max(0.6, 1 - 0.004 * yearsAging) * B.ChinToughness * (Given(build, "brain") ?? 1),
                // Each bone's breaking load under a blow on this body (`bone.impact`); a powered frame's fist takes it into its strut (`fistBones`).
                Fracture = new Fracture
                {
                    Face = fractureN.Face * bone.Impact * B.Toughness,
                    Hand = fractureN.Hand * bone.Impact * gear.FistBones,
                    Rib = fractureN.Rib * bone.Impact * B.Toughness,
                    Forearm = fractureN.Forearm * bone.Impact * B.Toughness,
                    UpperArm = fractureN.UpperArm * bone.Impact * B.Toughness,
                    Shank = fractureN.Shank * bone.Impact * B.Toughness,
                    Thigh = fractureN.Thigh * bone.Impact * B.Toughness,
                },
            };
        }

        /// <summary>`BODY.referenceBoneKg[inputs.sex]`: undefined (NaN) for a sex the table lacks.</summary>
        private static double ReferenceBoneKg(BodyTable b, string sex) => sex == "male" ? b.ReferenceBoneKg.Male : sex == "female" ? b.ReferenceBoneKg.Female : double.NaN;

        /// <summary>`lengths[key]` for a segment kind's length key: undefined (NaN) for a kind with no length.</summary>
        private static double LengthOf(Lengths lengths, string key)
        {
            switch (key)
            {
                case "upperArm": return lengths.UpperArm;
                case "forearmToFist": return lengths.ForearmToFist;
                case "thigh": return lengths.Thigh;
                case "shank": return lengths.Shank;
                default: return double.NaN;
            }
        }

        // buildBody's radiusFor (body.js:1193): a segment's radius holding `litres` over its section's length, at his given stature.
        private static double RadiusFor(double litres, double length, double rigScale) => rigScale * JsMath.Sqrt(litres / (System.Math.PI * length / rigScale));

        // buildBody's allometric (body.js:1225): muscle force grows with its cross-section, mass to the 2/3.
        private static double Allometric(BodyTable b, double muscle, double reference) => reference * JsMath.Pow(muscle / reference, b.AllometryExponent);

        // buildBody's pennation (body.js:1238): a limb's top speed as the cos share of its fibres' angle, over the reference limb's.
        private static double Pennation(BodyTable b, double muscle, double length, double reference, double rigScale, double buildBulk)
        {
            double bulk = muscle / (length / rigScale) / (reference * buildBulk);
            double basis = (b.PennationDeg * System.Math.PI) / 180;
            double angle = Js.Min((b.PennationMaxDeg * System.Math.PI) / 180, JsMath.Asin(Js.Min(1, JsMath.Sin(basis) * Js.Max(1, bulk))));
            return JsMath.Cos(angle) / JsMath.Cos(basis);
        }

        private static void Assist(double[] motorForce, double[] strikeForce, int joint, double share)
        {
            motorForce[joint] *= share;
            strikeForce[joint] *= share;
        }

        /// <summary>fixedComposition(build, heightM) (body.js:1347): a fixed build's mass and fat share as given; not fed (rmr, tdee 0).</summary>
        private static Composition FixedComposition(BodyBuild build, double heightM)
        {
            double bodyFat = Given(build, "bodyFat") ?? 0;
            double massKg = Num(Given(build, "massKg"), build, "massKg");
            return new Composition { Lean = massKg * (1 - bodyFat), Fat = massKg * bodyFat, BodyFat = bodyFat, Bmi = massKg / (heightM * heightM), Rmr = 0, Tdee = 0 };
        }

        /// <summary>settleComposition's result as the body holds it (`{ lean, fat, weight, bodyFat, bmi, rmr, tdee, weeks, capped }`, a copy already).</summary>
        private static Composition CompositionOf(SettledBody s) => new Composition
        {
            Lean = s.Lean, Fat = s.Fat, Weight = s.Weight, BodyFat = s.BodyFat, Bmi = s.Bmi, Rmr = s.Rmr, Tdee = s.Tdee, Weeks = s.Weeks, Capped = JsValue.Of(s.Capped),
        };

        /// <summary>particleMasses(segments, massKg) (body.js:1353): each particle's share of its segments, scaled to keep the body's total exact.</summary>
        private static double[] ParticleMasses(Tables t, OrderedMap<string, Segment> segments, double massKg)
        {
            double gloveKg = t.Body.Body.GloveKg;
            var masses = new double[P.Count];
            double trunk = segments["trunk"].Mass;
            masses[P.Head] = segments["head"].Mass;
            masses[P.Neck] = trunk * 0.1;
            masses[P.Pelvis] = trunk * 0.36;
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                double upper = segments[left ? "lUpperArm" : "rUpperArm"].Mass;
                double fore = segments[left ? "lForearm" : "rForearm"].Mass;
                double thigh = segments[left ? "lThigh" : "rThigh"].Mass;
                double shank = segments[left ? "lShank" : "rShank"].Mass;
                masses[left ? P.LShoulder : P.RShoulder] = trunk * 0.12 + upper / 2;
                masses[left ? P.LElbow : P.RElbow] = upper / 2 + fore / 2;
                masses[left ? P.LHand : P.RHand] = fore / 2 + gloveKg;
                masses[left ? P.LHip : P.RHip] = trunk * 0.15 + thigh / 2;
                masses[left ? P.LKnee : P.RKnee] = thigh / 2 + shank / 2;
                masses[left ? P.LFoot : P.RFoot] = shank / 2;
            }
            double total = 0;
            for (int i = 0; i < masses.Length; i++) total += masses[i];
            // Rounding in the tissue shares; keep the body's total mass exact.
            var scaled = new double[P.Count];
            for (int i = 0; i < masses.Length; i++) scaled[i] = (masses[i] * (massKg + 2 * gloveKg)) / total;
            return scaled;
        }
    }
}
