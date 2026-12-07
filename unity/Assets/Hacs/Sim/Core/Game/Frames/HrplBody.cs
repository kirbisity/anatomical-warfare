// Slice B2 part 2: the BODY block (bodyrecord.mjs bodyRecord, crowdTemplates; hrpl.mjs writeHeader's `BODY (v2)`): the body's own numbers (its
// lengths, segments, height and neck), the few things his outfit changes in the skin (the flags, the breastplate's span), and the crowd template
// he is drawn with (the first man of his crowd shape: crowdview.js crowdShapeKey). What it reads of the page is held here, typed: loftbody.js
// LOFT.plateBreastplate and LOFT.ribBand.from, armourkinds.js ARMOR_KINDS' cinch and rigidBreastplate, sculpt.js SCULPT's traits (sculptTraits,
// skinrules.js rulesTraits' ribs), crowdview.js CROWD_VIEW's steps; the harness carries the JS's own and Sim/Tests/Frames compares them.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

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

    /// <summary>sculpt.js sculptTraits: a body's shares (0..1) of bone, leanness and development, its fat by region.</summary>
    public sealed class HrplSculptTraits
    {
        public sealed class SculptRegion
        {
            public double Fat;
            public double Bony;
            public double Lean;
        }

        public bool Female;
        public double Developed;
        public SculptRegion Trunk;
        public SculptRegion Arm;
        public SculptRegion Fore;
        public SculptRegion Thigh;
        public SculptRegion Shank;
        public double NeckIndex;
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
                case "nanbanDo": case "conquistador": case "landsknecht": case "breastplate": return new[] { 0.32, 0.96 };
                case "orderVest": case "orderLight": return new[] { 0.5, 0.95 };
                case "cuirass": return new[] { 0.3, 0.96 };
                default: return null;
            }
        }

        /// <summary>The armour kinds the two read (for the harness's check against ARMOR_KINDS).</summary>
        public static string[] ArmourKindsRead() => new[] { "nanbanDo", "conquistador", "orderVest", "orderLight", "corset", "overbust", "overbustSleeved", "landsknecht", "breastplate", "cuirass" };

        /// <summary>sculpt.js SCULPT's traits' numbers, by name.</summary>
        public static double Sculpt(string name)
        {
            switch (name)
            {
                case "boneFatBelow": return 0.018;
                case "boneFatSpan": return 0.014;
                case "leanFatFrom": return 0.004;
                case "leanFatSpan": return 0.028;
                case "bulkFromMuscle": return 0.55;
                case "bulkFromTraining": return 0.45;
                case "smiThin": return 7;
                case "smiHuge": return 6.5;
                case "womanBulk": return 0.8;
                default: throw new ArgumentException("sculpt: no " + name);
            }
        }

        /// <summary>crowdview.js CROWD_VIEW.heightStep, bmiStep.</summary>
        public const double HeightStep = 6;
        public const double BmiStep = 3;

        // ---- sculpt.js, skinrules.js ----------------------------------------------------------------------------------------------------

        private static double Clamp(double value, double low = 0, double high = 1) => Js.Min(high, Js.Max(low, value));

        private static double Smooth(double low, double high, double x)
        {
            double t = Clamp((x - low) / (high - low));
            return t * t * (3 - 2 * t);
        }

        /// <summary>sculpt.js sculptTraits.</summary>
        public static HrplSculptTraits SculptTraits(IRigView rig)
        {
            bool female = JsRecord.Text(rig.Inputs, "sex") == "female";
            double FatOf(string key)
            {
                IRigSegmentView segment = rig.Segment(key);
                return Js.Max(0, segment.SkinRadius - segment.MuscleRadius);
            }
            HrplSculptTraits.SculptRegion Region(double fat) => new HrplSculptTraits.SculptRegion
            {
                Fat = fat, Bony = Clamp((Sculpt("boneFatBelow") - fat) / Sculpt("boneFatSpan")), Lean = Clamp(1 - (fat - Sculpt("leanFatFrom")) / Sculpt("leanFatSpan")),
            };
            double smi = rig.MuscleKg / JsMath.Pow(rig.StatureM, 2);
            double developed = Clamp(Sculpt("bulkFromMuscle") * ((smi - Sculpt("smiThin")) / Sculpt("smiHuge")) + Sculpt("bulkFromTraining") * JsRecord.Arithmetic(rig.Inputs, "exercise"), 0, 1.1)
                * (female ? Sculpt("womanBulk") : 1);
            return new HrplSculptTraits
            {
                Female = female,
                Developed = developed,
                Trunk = Region(FatOf("trunk")),
                Arm = Region((FatOf("lUpperArm") + FatOf("rUpperArm")) / 2),
                Fore = Region((FatOf("lForearm") + FatOf("rForearm")) / 2),
                Thigh = Region((FatOf("lThigh") + FatOf("rThigh")) / 2),
                Shank = Region((FatOf("lShank") + FatOf("rShank")) / 2),
                NeckIndex = rig.NeckIndex,
            };
        }

        /// <summary>skinrules.js rulesTraits(body).ribs: ribs show through a starved or thin trunk.</summary>
        public static double RulesRibs(IRigView rig)
        {
            HrplSculptTraits traits = SculptTraits(rig);
            double dev = traits.Developed;
            double lean = traits.Trunk.Lean;
            double bony = traits.Trunk.Bony * (1 - 0.85 * Clamp(dev));
            return JsMath.Pow(lean, 1.6) * Smooth(0.22, 0.85, bony) * (traits.Female ? 0.85 : 1);
        }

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
        /// writeHeader's BASE block (v3): u8 1 and the man's base record (bodyrecord.mjs baseRecord) for a man drawn in full, else u8 0. The base
        /// record is not ported (it stops at its NotPortedException): a crowd man's block alone is made.
        /// </summary>
        public static void WriteBase(HrplWriter out_, IBoutView bout, int index)
        {
            if (DrawnInFull(bout)[index]) HrplRecords.Ported("BASE");
            out_.U8(0);
        }

        /// <summary>
        /// bodyrecord.mjs writeCrowd: u16 his colouring (crowdColourings: the first man of his crowd key's), then u8 1 and the crowd's base record
        /// (baseRecord's crowd form, for the first man of a colouring in a crowd) or u8 0. The crowd's base record is not ported.
        /// </summary>
        public static void WriteCrowd(HrplWriter out_, IBoutView bout, HrplCrowdKeys keys, int index)
        {
            int colouring = Firsts(bout, keys, false)[index];
            out_.U16(colouring);
            if (!DrawnInFull(bout)[index] && colouring == index) HrplRecords.Ported("CROWD");
            out_.U8(0);
        }
    }
}
