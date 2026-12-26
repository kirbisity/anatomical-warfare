// Slice B2 part 2: the BODY block (bodyrecord.mjs bodyRecord, crowdTemplates; hrpl.mjs writeHeader's `BODY (v2)`): the body's own numbers (its
// lengths, segments, height and neck), the few things his outfit changes in the skin (the flags, the breastplate's span), and the crowd template
// he is drawn with (the first man of his crowd shape: crowdview.js crowdShapeKey). What it reads of the page is held here, typed: loftbody.js
// LOFT.plateBreastplate and LOFT.ribBand.from, armourkinds.js ARMOR_KINDS' cinch and rigidBreastplate, sculpt.js SCULPT's traits (sculptTraits,
// skinrules.js rulesTraits' ribs), crowdview.js CROWD_VIEW's steps; the harness carries the JS's own and Sim/Tests/Frames compares them.
// Slice B2b: the BASE and CROWD blocks' base record (bodyrecord.mjs baseRecord), made by the body's shape (Core/Game/Shape, the one C# copy of
// sculpt.js's traits and the loft's base parts) from the man as the contract shows him.
using System;
using System.Collections.Generic;
using Hacs.Game.Shape;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using ShapeSculpt = Hacs.Game.Shape.Sculpt;

namespace Hacs.Game.Frames
{
    /// <summary>bodyrecord.mjs bodyRecord: { flags, breastplate [from, to], heightM, neckIndex, lengths[10], segments[9][4] }.</summary>
    public sealed class HrplBodyRecord
    {
        public int Flags;
        public double[] Breastplate;
        public double HeightM;
        public double NeckIndex;
        public double[] Lengths;
        public double[][] Segments;
    }

    public static class HrplBody
    {
        /// <summary>main.js rebuildViews: a fight of more than this many fighters draws all but each side's lead as a crowd.</summary>
        public const int CrowdDrawing = 8;

        /// <summary>bodyrecord.mjs SEGMENTS: body.segments' keys in the record's order.</summary>
        public static string[] SegmentKeys() => new[] { "trunk", "lUpperArm", "rUpperArm", "lForearm", "rForearm", "lThigh", "rThigh", "lShank", "rShank" };

        /// <summary>bodyrecord.mjs LENGTHS: body.lengths' keys in the record's order.</summary>
        public static string[] LengthKeys() => new[] { "ankle", "shank", "thigh", "trunk", "neckToHead", "hipSpan", "shoulderSpan", "upperArm", "forearmToFist", "headRadius" };

        // ---- the page's constants (checked against the JS's by the harness) ---------------------------------------------------------------

        /// <summary>loftbody.js LOFT.plateBreastplate.</summary>
        public static double[] PlateBreastplate() => new[] { 0.32, 1.02 };

        /// <summary>loftbody.js LOFT.ribBand.from.</summary>
        public const double RibFrom = 0.25;

        /// <summary>armourkinds.js ARMOR_KINDS[kind].cinch (a corset: the waist drawn in).</summary>
        public static bool Cinch(string kind) => kind == "corset" || kind == "overbust" || kind == "overbustSleeved";

        /// <summary>armourkinds.js ARMOR_KINDS[kind].rigidBreastplate (the trunk's span the chest bone carries alone), or null.</summary>
        public static double[] RigidBreastplate(string kind)
        {
            switch (kind)
            {
                case "nanbanDo": case "conquistador": case "landsknecht": case "breastplate": case "footBreastplate": case "knightBascinet": case "knightJupon": return new[] { 0.32, 0.96 };
                case "scotsPike": return new[] { 0.32, 0.955 };
                case "scotsHarness": return new[] { 0.32, 0.965 };
                case "orderVest": case "orderLight": return new[] { 0.5, 0.95 };
                case "cuirass": return new[] { 0.3, 0.96 };
                default: return null;
            }
        }

        /// <summary>The armour kinds the two read (for the harness's check against ARMOR_KINDS).</summary>
        public static string[] ArmourKindsRead() => new[] { "nanbanDo", "conquistador", "orderVest", "orderLight", "corset", "overbust", "overbustSleeved", "landsknecht", "breastplate", "footBreastplate", "knightBascinet", "knightJupon", "cuirass", "scotsPike", "scotsHarness" };

        /// <summary>sculpt.js SCULPT's traits' numbers, by name (Shape/BaseShapeTables.g.cs, generated from the module).</summary>
        public static double Sculpt(string name)
        {
            switch (name)
            {
                case "boneFatBelow": return BaseShapeTables.SculptBoneFatBelow;
                case "boneFatSpan": return BaseShapeTables.SculptBoneFatSpan;
                case "leanFatFrom": return BaseShapeTables.SculptLeanFatFrom;
                case "leanFatSpan": return BaseShapeTables.SculptLeanFatSpan;
                case "bulkFromMuscle": return BaseShapeTables.SculptBulkFromMuscle;
                case "bulkFromTraining": return BaseShapeTables.SculptBulkFromTraining;
                case "smiThin": return BaseShapeTables.SculptSmiThin;
                case "smiHuge": return BaseShapeTables.SculptSmiHuge;
                case "womanBulk": return BaseShapeTables.SculptWomanBulk;
                default: throw new ArgumentException("sculpt: no " + name);
            }
        }

        /// <summary>crowdview.js CROWD_VIEW.heightStep, bmiStep.</summary>
        public const double HeightStep = 6;
        public const double BmiStep = 3;

        // ---- the man as the body's shape reads him ------------------------------------------------------------------------------------

        /// <summary>The man's body (body.js buildBody's result) as Core/Game/Shape reads it, from the contract's rig view.</summary>
        public static ShapeBody ShapeOf(IRigView rig)
        {
            TableRecord inputs = rig.Inputs;
            var body = new ShapeBody
            {
                Sex = JsRecord.Text(inputs, "sex"),
                Exercise = JsRecord.Arithmetic(inputs, "exercise"),
                ExerciseNullish = JsRecord.At(inputs, "exercise") == null,
                Frame = JsRecord.Text(inputs, "frame"),
                BodyFat = JsRecord.Arithmetic(inputs, "bodyFat"),
                HeightM = rig.HeightM,
                StatureM = rig.StatureM,
                MassKg = rig.MassKg,
                BodyMassKg = rig.BodyMassKg,
                MuscleKg = rig.MuscleKg,
                FatKg = rig.FatKg,
                Ffmi = rig.Ffmi,
                NeckIndex = rig.NeckIndex,
            };
            foreach (string key in SegmentKeys()) // js-for-of
            {
                IRigSegmentView segment = rig.Segment(key);
                if (segment != null) body.WithSegment(key, new ShapeSegment { SkinRadius = segment.SkinRadius, MuscleRadius = segment.MuscleRadius, Muscle = segment.Muscle, Fat = segment.Fat });
            }
            foreach (string name in new[] { "ankle", "shank", "thigh", "trunk", "neckToHead", "hipSpan", "headRadius", "upperArm", "elbowToWrist", "wristToFist", "shoulderSpan", "forearmToFist" }) // js-for-of
                body.WithLength(name, rig.Length(name));
            return body;
        }

        /// <summary>skinrules.js rulesTraits(body).ribs: ribs show through a starved or thin trunk.</summary>
        public static double RulesRibs(IRigView rig) => ShapeSculpt.Rules(ShapeOf(rig)).Ribs;

        // ---- BODY -----------------------------------------------------------------------------------------------------------------------

        /// <summary>bodyrecord.mjs bodyRecord (FLAGS: female 1, gloved 2, corset 4, armoured 8, breastplate 16, ribs 32).</summary>
        public static HrplBodyRecord Record(IBoutView bout, IFighterView man)
        {
            IRigView rig = man.Rig;
            IWornView worn = bout.WornBy(man);
            // (`look.armor?.kind` of no look: a TypeError, as the source's)
            TableRecord look = worn.Look ?? throw new InvalidOperationException("bodyrecord: outfitOf(inputs).look is undefined");
            TableRecord armour = JsRecord.Record(look, "armor");
            string kind = JsRecord.Text(armour, "kind");
            double[] breastplate = kind == "plate" ? PlateBreastplate() : RigidBreastplate(kind);
            bool armoured = armour != null;
            int flags = 0;
            if (JsRecord.Text(rig.Inputs, "sex") == "female") flags |= 1;
            if (worn.Gloved) flags |= 2;
            if (Cinch(kind)) flags |= 4;
            if (armoured) flags |= 8;
            if (breastplate != null) flags |= 16;
            if (!armoured && RulesRibs(rig) > RibFrom) flags |= 32;
            string[] lengths = LengthKeys(), segments = SegmentKeys();
            var record = new HrplBodyRecord
            {
                Flags = flags, Breastplate = breastplate != null ? new[] { breastplate[0], breastplate[1] } : new[] { 0.0, 0 }, HeightM = rig.HeightM, NeckIndex = rig.NeckIndex,
                Lengths = new double[lengths.Length], Segments = new double[segments.Length][],
            };
            for (int i = 0; i < lengths.Length; i++) record.Lengths[i] = rig.Length(lengths[i]);
            for (int i = 0; i < segments.Length; i++)
            {
                IRigSegmentView segment = rig.Segment(segments[i]);
                record.Segments[i] = new[] { segment.SkinRadius, segment.MuscleRadius, segment.Muscle, segment.Fat };
            }
            return record;
        }

        /// <summary>writeHeader's BODY block: u8 flags, u16 template, f64 [...breastplate, heightM, neckIndex, ...lengths, ...segments.flat()].</summary>
        public static void Write(HrplWriter out_, HrplBodyRecord body, int template)
        {
            out_.U8(body.Flags);
            out_.U16(template);
            foreach (double v in body.Breastplate) out_.F64(v); // js-for-of
            out_.F64(body.HeightM);
            out_.F64(body.NeckIndex);
            foreach (double v in body.Lengths) out_.F64(v); // js-for-of
            foreach (double[] segment in body.Segments) foreach (double v in segment) out_.F64(v); // js-for-of
        }

        // ---- the crowd ------------------------------------------------------------------------------------------------------------------

        /// <summary>muster.js leadOf(fighters, corner, index): the index-th man of a side, else its first; null for none.</summary>
        public static IFighterView LeadOf(IReadOnlyList<IFighterView> men, string corner, int index = 0)
        {
            IFighterView first = null;
            int seen = 0;
            for (int i = 0; i < men.Count; i++)
            {
                IFighterView man = men[i];
                if (man.Side != corner) continue;
                if (seen == index) return man;
                first = first ?? man;
                seen++;
            }
            return first;
        }

        /// <summary>main.js:746: the leads' ids (each side's first man), as the source's Set of `leadOf(...)?.id` (null for a side with none).</summary>
        public static List<int?> Leads(IBoutView bout)
        {
            var leads = new List<int?>();
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
            {
                int? id = LeadOf(bout.Men, corner)?.Id;
                if (!leads.Contains(id)) leads.Add(id);
            }
            return leads;
        }

        /// <summary>bodyrecord.mjs crowdTemplates (shape: crowdShapeKey) and crowdColourings (crowdKey): each man's index, or the first of his key's.</summary>
        public static int[] Firsts(IBoutView bout, HrplCrowdKeys keys, bool shape)
        {
            IReadOnlyList<IFighterView> men = bout.Men;
            var of = new int[men.Count];
            if (men.Count <= CrowdDrawing)
            {
                for (int i = 0; i < of.Length; i++) of[i] = i;
                return of;
            }
            List<int?> leads = Leads(bout);
            var first = new List<string>();
            var at = new List<int>();
            for (int i = 0; i < men.Count; i++)
            {
                if (leads.Contains(men[i].Id))
                {
                    of[i] = i;
                    continue;
                }
                string key = shape ? keys.ShapeKey(bout, men[i]) : keys.ColourKey(bout, men[i]);
                int known = first.IndexOf(key);
                if (known < 0)
                {
                    first.Add(key);
                    at.Add(i);
                    known = first.Count - 1;
                }
                of[i] = at[known];
            }
            return of;
        }

        /// <summary>bodyrecord.mjs drawnInFull: all of a fight of 8 or fewer, else each side's lead.</summary>
        public static bool[] DrawnInFull(IBoutView bout)
        {
            var full = new bool[bout.Men.Count];
            List<int?> leads = bout.Men.Count <= CrowdDrawing ? null : Leads(bout);
            for (int i = 0; i < full.Length; i++) full[i] = leads == null || leads.Contains(bout.Men[i].Id);
            return full;
        }

        // ---- BASE, CROWD ------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// bodyrecord.mjs baseRecord(B, body, crowd): the man's base record, by the body's shape (Shape/BaseShape.cs). What it reads beyond his body:
        /// his bind points and the bone frames over the loft's joints (rig.js bindPoints, boneFrames: HrplRig), and whether his outfit is a
        /// corset (ARMOR_KINDS[outfitOf(inputs).look.armor?.kind]?.cinch: `look.armor` of no look a TypeError, as the source's).
        /// </summary>
        public static BaseShapeRecord BaseRecord(IBoutView bout, IFighterView man, bool crowd)
        {
            IRigView rig = man.Rig;
            TableRecord look = bout.WornBy(man).Look ?? throw new InvalidOperationException("loftbody: outfitOf(inputs).look is undefined");
            bool corseted = Cinch(JsRecord.Text(JsRecord.Record(look, "armor"), "kind"));
            var bones = new HrplRig(rig);
            string[] names = HrplRig.Names();
            Func<string, double[]> FramesOf(double[][] points)
            {
                HrplBone[] frames = bones.BoneFrames(points);
                return bone => frames[Array.IndexOf(names, bone)].X;
            }
            return BaseShape.Record(ShapeOf(rig), crowd, corseted, HrplRig.BindPoints(rig), FramesOf);
        }

        /// <summary>The base record's numbers as the blocks write them: baseScalars (28), then the rings (1950).</summary>
        private static void WriteRecord(HrplWriter out_, BaseShapeRecord record)
        {
            out_.U8(1);
            foreach (double v in record.Scalars()) out_.F64(v); // js-for-of
            foreach (double v in record.Rings) out_.F64(v); // js-for-of
        }

        /// <summary>writeHeader's BASE block (v3): u8 1 and the man's base record (bodyrecord.mjs baseRecord) for a man drawn in full, else u8 0.</summary>
        public static void WriteBase(HrplWriter out_, IBoutView bout, int index) => WriteBase(out_, bout, index, DrawnInFull(bout));

        /// <summary>WriteBase with <paramref name="full"/> (<see cref="DrawnInFull"/> of this bout, as it stands) already made: a header of every man makes it once, not once a man.</summary>
        public static void WriteBase(HrplWriter out_, IBoutView bout, int index, bool[] full)
        {
            if (full[index]) WriteRecord(out_, BaseRecord(bout, bout.Men[index], false));
            else out_.U8(0);
        }

        /// <summary>
        /// bodyrecord.mjs writeCrowd: u16 his colouring (crowdColourings: the first man of his crowd key's), then u8 1 and the crowd's base record
        /// (baseRecord's crowd form, for the first man of a colouring in a crowd) or u8 0.
        /// </summary>
        public static void WriteCrowd(HrplWriter out_, IBoutView bout, HrplCrowdKeys keys, int index) =>
            WriteCrowd(out_, bout, index, Firsts(bout, keys, false), DrawnInFull(bout));

        /// <summary>WriteCrowd with <paramref name="colourings"/> (<see cref="Firsts"/> of the crowd's keys, shape false) and <paramref name="full"/> already made, as the bout stands.</summary>
        public static void WriteCrowd(HrplWriter out_, IBoutView bout, int index, int[] colourings, bool[] full)
        {
            int colouring = colourings[index];
            out_.U16(colouring);
            if (!full[index] && colouring == index) WriteRecord(out_, BaseRecord(bout, bout.Men[index], true));
            else out_.U8(0);
        }
    }
}
