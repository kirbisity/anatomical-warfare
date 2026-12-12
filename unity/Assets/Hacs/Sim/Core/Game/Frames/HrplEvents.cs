// Slice B2: the records of a frame's new events, made from the bout's event stream (IBoutView.Events): HRPL's EVENTS record and its IMPACT
// record (hrpl.mjs collect, writeEventRecord; impactrecord.mjs impactOf, writeImpacts) and the WNDS side file's event record (hrpl.mjs
// woundDetail, writeWoundEvent). An event's `big` and a severed event's `trunk` are read through EventCensusGap: `big` is SimEvent's since
// E4c's census; `trunk`, which the census lacks, reads as the source's absent value (D19), its tripwire in Sim/Tests/Frames.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Frames
{
    /// <summary>hrpl.mjs createEncoder's event state: the kind and text tables (text 0 is ''), and how many of the world's events were read.</summary>
    public sealed class HrplEventState
    {
        public readonly List<string> Kinds = new List<string>();
        public readonly List<string> Texts = new List<string> { "" };
        public int Seen;
    }

    /// <summary>One kept event as the replay holds it (hrpl.mjs collect).</summary>
    public struct HrplEvent
    {
        public int Frame;
        public int Kind;
        public double A;
        public double B;
        public int Text;
        public double[] Point;
    }

    /// <summary>Keys of an event the recorders read: `big` and `trunk` (SimEvent's: `trunk` since B10b's severTrunk, once a D19 stand-in for a key the census never saw).</summary>
    public static class EventCensusGap
    {
        /// <summary>`event.big` (impactrecord.mjs flags 16; deflect.js:96 writes it): SimEvent.Big since E4c's census.</summary>
        public static bool Big(SimEvent e) => e.Big == true;

        /// <summary>`event.trunk` (a trunk cut through, physics.js:10083; dressrecord.mjs dressEventText, woundDetail's flag 64): SimEvent.Trunk since B10b.</summary>
        public static bool Trunk(SimEvent e) => e.Trunk == true;
    }

    public static class HrplEvents
    {
        /// <summary>hrpl.mjs KEPT: the ticker's events, and (v7) the dress events.</summary>
        public static bool IsKept(string kind)
        {
            switch (kind)
            {
                case "landed": case "blocked": case "parry": case "deflect": case "glance": case "clash": case "bladeBlock": case "killed": case "disarmed":
                case "unhorsed": case "horseDown": case "crash": case "trod": case "staggered": case "shieldBroke": case "weaponBroke": case "legSevered":
                case "accessory": case "severed":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>dressrecord.mjs DRESS_EVENTS.</summary>
        public static bool IsDress(string kind) => kind == "accessory" || kind == "severed";

        /// <summary>hitfeel.js:127 HITFEEL.sparks.steel: the parts that meet as steel (impactrecord.mjs steelOnSteel). The harness checks it against the JS's.</summary>
        public static string[] SteelParts() => new[] { "blade", "blunt", "shieldmetal" };

        private static string Text(JsValue value)
        {
            switch (value.Kind)
            {
                case JsKind.String: return value.Text;
                case JsKind.Number: return Js.NumberToString(value.Number);
                case JsKind.Bool: return value.Number != 0 ? "true" : "false";
                case JsKind.Null: return "null";
                default: throw new NotSupportedException("hrpl: an event's text of kind " + value.Kind);
            }
        }

        /// <summary>dressrecord.mjs dressEventText.</summary>
        public static string DressText(SimEvent e)
        {
            if (e.Kind == "accessory") return e.Helmet == true ? "helmet:" + (e.Item ?? "") : e.Item ?? "";
            return EventCensusGap.Trunk(e) ? "trunk:" + (e.Joint ?? "") : (e.Joint ?? "") + ":" + (e.Side ?? "");
        }

        /// <summary>hrpl.mjs collect: the world's new kept events, given to `frame`, the kind and text tables grown as they are first met.</summary>
        public static List<HrplEvent> Collect(IBoutView bout, HrplEventState state, int frame)
        {
            var fresh = new List<HrplEvent>();
            IReadOnlyList<SimEvent> events = bout.Events;
            for (; state.Seen < events.Count; state.Seen++)
            {
                SimEvent e = events[state.Seen];
                if (!IsKept(e.Kind)) continue;
                bool dress = IsDress(e.Kind);
                double a = dress ? e.Fighter ?? -1 : e.Attacker ?? e.Fighter ?? -1;
                double b = dress ? -1 : e.Defender ?? e.Other ?? -1;
                string effect = dress ? DressText(e) : e.Effects != null && e.Effects.Count > 0 && e.Effects[0] != null ? e.Effects[0] : !e.Target.IsNullish ? Text(e.Target) : "";
                double[] point = e.Point ?? new double[] { 0, 0, 0 };
                var quantised = new double[point.Length];
                for (int i = 0; i < point.Length; i++) quantised[i] = HrplFrames.Quantise(point[i]);
                fresh.Add(new HrplEvent { Frame = frame, Kind = IndexOf(state.Kinds, e.Kind), A = a, B = b, Text = IndexOf(state.Texts, effect), Point = quantised });
            }
            return fresh;
        }

        private static int IndexOf(List<string> table, string value)
        {
            int at = table.IndexOf(value);
            if (at >= 0) return at;
            table.Add(value);
            return table.Count - 1;
        }

        /// <summary>hrpl.mjs writeEventRecord.</summary>
        public static void WriteEvent(HrplWriter out_, HrplEvent e)
        {
            out_.U32(e.Frame);
            out_.U8(e.Kind);
            out_.I16(e.A);
            out_.I16(e.B);
            out_.U16(e.Text);
            foreach (double v in e.Point) out_.I32(v); // js-for-of
        }

        private static double Finite(double? value) => value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value) ? value.Value : 0;

        private static bool SteelOnSteel(List<string> parts)
        {
            if (parts == null) return true;
            string[] steel = SteelParts();
            foreach (string part in parts) if (Array.IndexOf(steel, part) < 0) return false; // js-for-of
            return true;
        }

        /// <summary>impactrecord.mjs impactOf then writeImpacts' record: u8 flags, f32 impulse, edge, harm, normal[3], slide[3].</summary>
        public static void WriteImpact(HrplWriter out_, SimEvent e)
        {
            double[] normal = e.Normal != null && e.Normal.Length >= 3 ? e.Normal : null;
            double[] slide = e.Slide != null && e.Slide.Length >= 3 ? e.Slide : null;
            double energy = e.Energy ?? double.NaN;
            bool energyCounts = e.Energy.HasValue && energy != 0 && !double.IsNaN(energy) && !string.IsNullOrEmpty(e.Weapon);
            // (Js.Max: JS's Math.max, a NaN either side NaN, +0 over -0)
            double edge = Js.Max((e.Cut ?? 0) + (e.Pierce ?? 0), energyCounts ? energy : 0);
            int flags = (normal != null ? 1 : 0) | (slide != null ? 2 : 0) | (SteelOnSteel(e.Parts) ? 4 : 0) | (e.Deflect == true ? 8 : 0) | (EventCensusGap.Big(e) ? 16 : 0);
            out_.U8(flags);
            out_.F32(Finite(e.Impulse));
            out_.F32(Finite(edge));
            out_.F32(Finite(e.Harm));
            // (every part of the event's own vector, as `for (const v of impact.normal)` writes it; three zeros without one)
            foreach (double v in normal ?? new double[3]) out_.F32(Finite(v)); // js-for-of
            foreach (double v in slide ?? new double[3]) out_.F32(Finite(v)); // js-for-of
        }

        /// <summary>hrpl.mjs WOUND_EVENTS: the events whose numbers the WNDS file keeps.</summary>
        public static bool IsWoundEvent(string kind) => kind == "landed" || kind == "blocked" || kind == "bladeBlock" || kind == "severed";

        private static double Num(double? value) => value ?? double.NaN;

        private static double[] Vector(double[] v) => v != null && v.Length == 3 ? v : null;

        /// <summary>hrpl.mjs woundDetail then writeWoundEvent, for an event of WOUND_EVENTS at `frame`.</summary>
        public static void WriteWound(HrplWriter out_, SimEvent e, int frame)
        {
            List<string> effects = e.Effects ?? new List<string>();
            bool severed = e.Kind == "severed";
            int flags = 0;
            if (!string.IsNullOrEmpty(e.Weapon)) flags |= 1;
            if (e.Bleeds == true) flags |= 2;
            if (!string.IsNullOrEmpty(e.Severed) && !severed) flags |= 4;
            if (e.Haft == true) flags |= 8;
            if ((e.Lodged != null && e.Lodged.Bone) || effects.Contains("the bone cut into")) flags |= 16;
            if (effects.Contains("deep cut")) flags |= 32;
            if (severed && EventCensusGap.Trunk(e)) flags |= 64;
            out_.U32(frame);
            out_.Str(e.Kind);
            out_.I16(severed ? e.Fighter ?? -1 : e.Attacker ?? e.Fighter ?? -1);
            out_.I16(severed ? -1 : e.Defender ?? e.Other ?? -1);
            double[] point = Vector(e.Point) ?? new double[] { 0, 0, 0 };
            foreach (double v in point) out_.F64(v); // js-for-of
            out_.U8(flags);
            out_.Str(severed ? "" : e.Target.IsNullish ? "" : Text(e.Target));
            foreach (double v in new[] { Num(e.Cut), Num(e.Pierce), Num(e.Energy), Num(e.Harm), Num(e.Impulse), Num(e.Speed), Num(e.EdgeShare) }) out_.F64(v); // js-for-of
            double[] normal = Vector(e.Normal), edge = Vector(e.Edge), travel = Vector(e.Travel);
            out_.U8((normal != null ? 1 : 0) | (edge != null ? 2 : 0) | (travel != null ? 4 : 0));
            foreach (double[] v in new[] { normal, edge, travel }) if (v != null) foreach (double value in v) out_.F64(value); // js-for-of
            if (severed)
            {
                out_.Str(e.Joint ?? "");
                out_.Str(e.Side ?? "");
                out_.U16(e.Debris ?? 65535);
            }
        }
    }
}
