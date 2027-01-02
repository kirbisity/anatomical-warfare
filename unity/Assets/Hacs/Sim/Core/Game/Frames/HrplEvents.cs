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
        public static List<HrplEvent> Collect(IBoutView bout, HrplEventState state, int frame) => Collect(bout, state, frame, null, false);

        /// <summary>The kind of a fired shot in the frames (HRPL v14, U-SHOTS): A the shooter, Text the weapon's kind, Point the muzzle.</summary>
        public const string ShotKind = "shot";

        /// <summary>The kind of where a shot came down (HRPL v14): A the shooter, B the man it struck or -1, Text what it struck (a body part, "horse", "works") or "missed", Point where.</summary>
        public const string ShotLandKind = "shotLand";

        /// <summary>
        /// Collect, and with `shots` (HRPL v14) also the shots fired, each made from an event the sim already logs (nothing is added to the fight): a hand gun's `shot`
        /// event (from = the muzzle, to = where it stopped; every round logs one, a miss too), a cannon's `cannon` event (its muzzle), a bow's or crossbow's `loosed` event
        /// (the shooter's drawing hand), and a cannon ball's or an arrow's hit as a landing. `kept` (if given) gets the event each record was made from, in the records' order,
        /// for the IMPACT records that follow.
        /// </summary>
        public static List<HrplEvent> Collect(IBoutView bout, HrplEventState state, int frame, List<SimEvent> kept, bool shots)
        {
            var fresh = new List<HrplEvent>();
            IReadOnlyList<SimEvent> events = bout.Events;
            for (; state.Seen < events.Count; state.Seen++)
            {
                SimEvent e = events[state.Seen];
                if (shots && AddShots(bout, state, frame, e, fresh, kept)) continue;
                if (!IsKept(e.Kind)) continue;
                bool dress = IsDress(e.Kind);
                double a = dress ? e.Fighter ?? -1 : e.Attacker ?? e.Fighter ?? -1;
                double b = dress ? -1 : e.Defender ?? e.Other ?? -1;
                string effect = dress ? DressText(e) : e.Effects != null && e.Effects.Count > 0 && e.Effects[0] != null ? e.Effects[0] : !e.Target.IsNullish ? Text(e.Target) : "";
                double[] point = e.Point ?? new double[] { 0, 0, 0 };
                fresh.Add(new HrplEvent { Frame = frame, Kind = IndexOf(state.Kinds, e.Kind), A = a, B = b, Text = IndexOf(state.Texts, effect), Point = Quantised(point) });
                if (kept != null) kept.Add(e);
            }
            return fresh;
        }

        private static double[] Quantised(double[] point)
        {
            var quantised = new double[point.Length];
            for (int i = 0; i < point.Length; i++) quantised[i] = HrplFrames.Quantise(point[i]);
            return quantised;
        }

        private static void AddRecord(HrplEventState state, int frame, string kind, double a, double b, string text, double[] point, SimEvent e, List<HrplEvent> fresh, List<SimEvent> kept)
        {
            fresh.Add(new HrplEvent { Frame = frame, Kind = IndexOf(state.Kinds, kind), A = a, B = b, Text = IndexOf(state.Texts, text), Point = Quantised(point) });
            if (kept != null) kept.Add(e);
        }

        /// <summary>The shot records of one event; true if the event is a shot's own (a cannon's or a bow's) and wholly taken, false if it goes on to the kept test.</summary>
        private static bool AddShots(IBoutView bout, HrplEventState state, int frame, SimEvent e, List<HrplEvent> fresh, List<SimEvent> kept)
        {
            double shooter = e.Attacker ?? -1;
            switch (e.Kind)
            {
                case "shot":
                {
                    bool cannonBall = !e.Gun.IsNullish;
                    // a hand gun's round: its muzzle, and where it came down
                    if (!cannonBall && e.From.Kind == JsKind.Object && e.From.Object is double[] muzzle && muzzle.Length >= 3)
                        AddRecord(state, frame, ShotKind, shooter, -1, e.Weapon ?? "", muzzle, e, fresh, kept);
                    double[] down = e.To ?? e.Point;
                    if (down != null && down.Length >= 3)
                        AddRecord(state, frame, ShotLandKind, shooter, e.Defender ?? -1, e.Target.Kind == JsKind.String ? e.Target.Text : "missed", down, e, fresh, kept);
                    return false;
                }
                case "cannon":
                    if (e.Point != null && e.Point.Length >= 3) AddRecord(state, frame, ShotKind, shooter, -1, e.Gun.Kind == JsKind.String ? e.Gun.Text : "cannon", e.Point, e, fresh, kept);
                    return true;
                case "loosed":
                {
                    int id = (int)shooter;
                    if (id < 0 || id >= bout.Men.Count) return true;
                    IFighterView man = bout.Men[id];
                    IHeldView held = man.MainHeld;
                    if (held == null || man.Joints == null || man.Joints.Count < 3 * (Hacs.Sim.P.RHand + 1)) return true;
                    int joint = 3 * (held.Hand == "l" ? Hacs.Sim.P.LHand : Hacs.Sim.P.RHand);
                    var grip = new double[] { man.Joints[joint], man.Joints[joint + 1], man.Joints[joint + 2] };
                    AddRecord(state, frame, ShotKind, shooter, -1, held.Kind ?? "", grip, e, fresh, kept);
                    return true;
                }
                case "arrow":
                    if (e.Point != null && e.Point.Length >= 3) AddRecord(state, frame, ShotLandKind, shooter, e.Defender ?? -1, e.Target.Kind == JsKind.String ? e.Target.Text : "missed", e.Point, e, fresh, kept);
                    return false;
                default:
                    return false;
            }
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
        public static void WriteWound(HrplWriter out_, SimEvent e, int frame, double[] drawnAt = null)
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
            double[] point = Vector(drawnAt ?? e.Point) ?? new double[] { 0, 0, 0 };   // (on the arm as it is drawn: Physics/HandsDrawn.cs)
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
