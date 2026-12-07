// Slice B2: the live feel packet's record of one event (unity/Tools~/live/feel.mjs feelRecord: what the page's drama.js, hitfeel.js and
// artdrama.js read of a world event), made from the bout's event stream, as the JSON text JSON.stringify writes for it. The moment is drama.js
// momentFor, the strength hitfeel.js hitStrength; an event's `big` and `trunk` are the census's gaps (EventCensusGap: read as absent).
using System.Collections.Generic;
using System.Text;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    /// <summary>A small JSON writer as JSON.stringify writes: numbers as JS prints them (NaN and the infinities null), strings escaped alike.</summary>
    public sealed class JsJson
    {
        private readonly StringBuilder _text = new StringBuilder();
        private bool _first = true;

        public JsJson Open() { Comma(); _text.Append('{'); _first = true; return this; }

        public JsJson Close() { _text.Append('}'); _first = false; return this; }

        private void Comma()
        {
            if (!_first) _text.Append(',');
            _first = false;
        }

        private JsJson Key(string key)
        {
            Comma();
            String(_text, key);
            _text.Append(':');
            _first = true;
            return this;
        }

        public JsJson Value(string key, string value) { Key(key); _first = false; String(_text, value); return this; }

        public JsJson Value(string key, bool value) { Key(key); _first = false; _text.Append(value ? "true" : "false"); return this; }

        public JsJson Null(string key) { Key(key); _first = false; _text.Append("null"); return this; }

        public JsJson Value(string key, double value) { Key(key); _first = false; Number(_text, value); return this; }

        public JsJson Value(string key, double[] values)
        {
            Key(key);
            _first = false;
            _text.Append('[');
            for (int i = 0; i < values.Length; i++)
            {
                if (i > 0) _text.Append(',');
                Number(_text, values[i]);
            }
            _text.Append(']');
            return this;
        }

        /// <summary>A key whose value is an object written next (Open ... Close).</summary>
        public JsJson Object(string key) { Key(key); _first = true; _text.Append('{'); return this; }

        public override string ToString() => _text.ToString();

        public static void Number(StringBuilder text, double value) => text.Append(double.IsNaN(value) || double.IsInfinity(value) ? "null" : Js.NumberToString(value));

        /// <summary>JSON.stringify's string: " and \ escaped, \b \f \n \r \t, other controls and lone surrogates as \u00xx (well-formed JSON.stringify).</summary>
        public static void String(StringBuilder text, string value)
        {
            text.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': text.Append("\\\""); continue;
                    case '\\': text.Append("\\\\"); continue;
                    case '\b': text.Append("\\b"); continue;
                    case '\f': text.Append("\\f"); continue;
                    case '\n': text.Append("\\n"); continue;
                    case '\r': text.Append("\\r"); continue;
                    case '\t': text.Append("\\t"); continue;
                }
                bool lone = char.IsHighSurrogate(c) ? !(i + 1 < value.Length && char.IsLowSurrogate(value[i + 1])) : char.IsLowSurrogate(c) && !(i > 0 && char.IsHighSurrogate(value[i - 1]));
                if (c < 0x20 || lone) text.Append("\\u").Append(((int)c).ToString("x4"));
                else text.Append(c);
            }
            text.Append('"');
        }
    }

    /// <summary>unity/Tools~/live/look.mjs lookBlow: a new 'landed' or 'blocked' blow not on a shield, as the look packet's JSON text.</summary>
    public static class HrplLook
    {
        /// <summary>
        /// look.mjs round: `Number(value.toFixed(places))`, a NaN or an infinity 0. toFixed takes the integer n nearest |x| * 10^places (of two, the
        /// larger), exactly, from the double's own bits; Number then reads n / 10^places to the nearest double (a correctly rounded division while n
        /// is under 2^53). Not .NET's formatting, which Mono does not round alike.
        /// </summary>
        public static double RoundFixed(double value, int places = 4)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return 0;
            if (System.Math.Abs(value) >= 1e21) return value;
            long bits = System.BitConverter.DoubleToInt64Bits(value);
            bool negative = bits < 0;
            int exponent = (int)((bits >> 52) & 0x7ff);
            long mantissa = bits & 0xfffffffffffffL;
            if (exponent == 0) exponent = 1;
            else mantissa |= 1L << 52;
            int e = exponent - 1075;
            System.Numerics.BigInteger scale = System.Numerics.BigInteger.Pow(10, places);
            System.Numerics.BigInteger n;
            if (e >= 0) n = (new System.Numerics.BigInteger(mantissa) * scale) << e;
            else
            {
                System.Numerics.BigInteger num = new System.Numerics.BigInteger(mantissa) * scale;
                System.Numerics.BigInteger den = System.Numerics.BigInteger.One << -e;
                n = (2 * num + den) / (2 * den);
            }
            double magnitude = n < (System.Numerics.BigInteger.One << 53) ? (double)n / (double)scale : Js.ParseNumber(n.ToString() + "e-" + places);
            return negative ? -magnitude : magnitude;
        }

        private static double[] Vector(double[] v) => v != null && v.Length >= 3 ? new[] { RoundFixed(v[0]), RoundFixed(v[1]), RoundFixed(v[2]) } : null;

        private static bool Truthy(JsValue value) =>
            value.Kind == JsKind.String ? value.Text.Length > 0 : value.Kind == JsKind.Number ? value.Number != 0 && !double.IsNaN(value.Number) : value.Kind == JsKind.Bool ? value.Number != 0 : value.Kind == JsKind.Object || value.Kind == JsKind.Function;

        /// <summary>look.mjs lookBlow as JSON.stringify writes it, or null where neither view reads the event.</summary>
        public static string Blow(SimEvent e)
        {
            bool onShield = e.Target.Kind == JsKind.String && e.Target.Text == "shield";
            if ((e.Kind != "landed" && e.Kind != "blocked") || onShield || e.Point == null) return null;
            double edge = (e.Cut ?? 0) + (e.Pierce ?? 0);
            var json = new JsJson().Open().Value("kind", e.Kind).Value("time", e.Time).Value("attacker", e.Attacker ?? -1).Value("defender", e.Defender ?? -1);
            if (e.Target.Kind == JsKind.Number) json.Value("target", e.Target.Number);
            else json.Value("target", e.Target.Kind == JsKind.String ? e.Target.Text : "");
            double[] point = Vector(e.Point);
            if (point != null) json.Value("point", point);
            else json.Null("point");
            json.Value("normal", Vector(e.Normal) ?? new double[3]).Value("impulse", RoundFixed(e.Impulse ?? 0)).Value("speed", RoundFixed(e.Speed ?? 0)).Value("edge", RoundFixed(edge));
            json.Value("blade", e.Kind == "landed" && Truthy(e.Target) && !string.IsNullOrEmpty(e.Weapon) && edge > 4);
            return json.Close().ToString();
        }
    }

    public static class HrplFeel
    {
        /// <summary>feel.mjs FEEL_KINDS: the events the page's pace and feel read beyond a moment.</summary>
        public static bool IsFeelKind(string kind)
        {
            switch (kind)
            {
                case "landed": case "blocked": case "parry": case "deflect": case "execution": case "executionBlow": case "executionThrust": case "nearMiss":
                case "art": case "bladeBlock": case "clash":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>hitfeel.js:44, :46 HITFEEL.impulse and .energy (light, heavy). The harness checks them against the JS's.</summary>
        public const double ImpulseLight = 4, ImpulseHeavy = 70, EnergyLight = 10, EnergyHeavy = 150;

        /// <summary>body.js P[name]: the particle of a key (head neck lShoulder ... rFoot), null for another.</summary>
        private static double? Particle(string name)
        {
            switch (name)
            {
                case "head": return P.Head;
                case "neck": return P.Neck;
                case "lShoulder": return P.LShoulder;
                case "rShoulder": return P.RShoulder;
                case "lElbow": return P.LElbow;
                case "rElbow": return P.RElbow;
                case "lHand": return P.LHand;
                case "rHand": return P.RHand;
                case "pelvis": return P.Pelvis;
                case "lHip": return P.LHip;
                case "rHip": return P.RHip;
                case "lKnee": return P.LKnee;
                case "rKnee": return P.RKnee;
                case "lFoot": return P.LFoot;
                case "rFoot": return P.RFoot;
                default: return null;
            }
        }

        /// <summary>drama.js:97's joint to particle part ({ shoulder: 'Shoulder', elbow: 'Elbow', wrist: 'Hand', ... }), "undefined" for another.</summary>
        private static string JointPart(string joint)
        {
            switch (joint)
            {
                case "shoulder": return "Shoulder";
                case "elbow": return "Elbow";
                case "wrist": return "Hand";
                case "hip": return "Hip";
                case "knee": return "Knee";
                case "ankle": return "Foot";
                default: return "undefined";
            }
        }

        /// <summary>A moment (drama.js momentFor): its kind, man and particle (a missing particle undefined: null here), and `always`.</summary>
        public sealed class Moment
        {
            public string Kind;
            public double? Fighter;
            public double? Particle;
            public bool Always;
        }

        private static string First(SimEvent e) => e.Effects != null && e.Effects.Count > 0 ? e.Effects[0] : null;

        /// <summary>drama.js:94 momentFor.</summary>
        public static Moment MomentFor(SimEvent e)
        {
            string kind = e.Kind;
            Moment Of(string k, double? fighter, double? particle, bool always = false) => new Moment { Kind = k, Fighter = fighter, Particle = particle, Always = always };
            if (kind == "knockout") return Of("knockout", e.Fighter, P.Head);
            if (kind == "broken") return Of("broken", e.Fighter, Particle(e.Joint) ?? P.Neck);
            if (kind == "severed")
            {
                double? particle = e.Joint == "neck" ? P.Neck : EventCensusGap.Trunk(e) ? P.Pelvis
                    : Particle((e.Side ?? "undefined") + JointPart(e.Joint));
                return Of("severed", e.Fighter, particle);
            }
            if (kind == "held" || kind == "pinned") return Of(kind, e.Fighter, P.Neck);
            if (kind == "panic" || kind == "rally" || kind == "rage") return Of(kind, e.Fighter, P.Head);
            if (kind == "rise") return Of("rise", e.Fighter, P.Head, true);
            if (kind == "unhorsed" && !(First(e)?.StartsWith("slumps", System.StringComparison.Ordinal) ?? false)) return Of("knockdown", e.Fighter, P.Neck);
            if (kind == "trampled" && e.Fell == true) return Of("knockdown", e.Fighter, P.Neck);
            if (kind == "staggered") return Of("staggered", e.Fighter, P.Head);
            if (kind == "deflect" && e.ByPlayer == true) return Of(EventCensusGap.Big(e) ? "bigDeflect" : "deflect", e.Fighter, P.RHand, true);
            if (kind == "execution" || kind == "executionThrust" || kind == "executionBlow") return Of(kind, e.Fighter, P.Head, true);
            if (kind == "killed") return Of("killed", e.Fighter, P.Neck);
            if (kind == "bledOut") return Of("bledOut", e.Fighter, P.Neck);
            if (kind == "disarmed" && (First(e)?.Contains("knocked away") ?? false)) return Of("disarmed", e.Fighter, P.RHand);
            if (kind == "accessory") return Of("accessory", e.Fighter, P.Head);
            if ((kind == "landed" || kind == "blocked") && e.Knockout != true && e.Effects.Exists(effect => effect.StartsWith("knockdown", System.StringComparison.Ordinal)))
                return Of("knockdown", e.Defender, e.Target.Kind == JsKind.String && e.Target.Text == "head" ? P.Head : P.Neck);
            return null;
        }

        private static double LogShare(double value, double light, double heavy) =>
            value > light ? Js.Max(0, Js.Min(1, JsMath.Log(value / light) / JsMath.Log(heavy / light))) : 0;

        /// <summary>hitfeel.js:165 hitStrength.</summary>
        public static double HitStrength(SimEvent e)
        {
            if (e.Kind == "nearMiss") return e.Strength ?? 0;
            double byImpulse = LogShare(e.Impulse ?? 0, ImpulseLight, ImpulseHeavy);
            double edge = (e.Cut ?? 0) + (e.Pierce ?? 0);
            bool energyCounts = e.Energy.HasValue && e.Energy.Value != 0 && !double.IsNaN(e.Energy.Value) && !string.IsNullOrEmpty(e.Weapon);
            double byEnergy = LogShare(Js.Max(edge, energyCounts ? e.Energy.Value : 0), EnergyLight, EnergyHeavy);
            return Js.Max(byImpulse, byEnergy);
        }

        /// <summary>feel.mjs feelRecord as JSON.stringify writes it, or null where no part of the page's pace and feel reads the event.</summary>
        public static string Record(Tables t, SimEvent e)
        {
            Moment moment = MomentFor(e);
            bool feel = IsFeelKind(e.Kind);
            if (moment == null && !feel) return null;
            var json = new JsJson().Open().Value("kind", e.Kind).Value("time", e.Time);
            if (moment != null)
            {
                json.Object("moment").Value("kind", moment.Kind);
                // (an absent man or particle is undefined: JSON.stringify leaves the key out)
                if (moment.Fighter.HasValue) json.Value("fighter", moment.Fighter.Value);
                if (moment.Particle.HasValue) json.Value("particle", moment.Particle.Value);
                json.Value("always", moment.Always).Close();
            }
            if (feel)
            {
                json.Value("attacker", e.Attacker ?? -1).Value("defender", e.Defender ?? -1).Value("fighter", e.Fighter ?? -1).Value("other", e.Other ?? -1);
                json.Value("punch", e.Punch ?? "");
                if (e.Target.Kind == JsKind.Number) json.Value("target", e.Target.Number);
                else json.Value("target", e.Target.Kind == JsKind.String ? e.Target.Text : "");
                json.Value("big", EventCensusGap.Big(e)).Value("harm", e.Harm ?? 0).Value("hit", HitStrength(e)).Value("point", e.Point != null);
                if (e.Point != null) json.Value("at", e.Point);
                json.Value("edge", (e.Cut ?? 0) + (e.Pierce ?? 0));
                if (e.Normal != null) json.Value("normal", e.Normal);
                bool plate = e.Effects != null && e.Effects.Exists(effect => effect.Contains("plate"));
                json.Value("plate", plate).Value("byPlayer", e.ByPlayer == true);
                if (e.Kind == "art")
                {
                    MoveSpec spec = e.Punch != null && t.Moves.All.TryGetValue(e.Punch, out MoveSpec found) ? found : null;
                    json.Value("windup", spec?.Windup ?? 0.3).Value("duration", spec?.Duration ?? 1);
                }
            }
            return json.Close().ToString();
        }
    }
}
