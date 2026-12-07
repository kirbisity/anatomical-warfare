// Slice B2 part 2: what the header's records read of a man's inputs as a whole JS object (IRigView.Inputs: body.inputs, the content's own record,
// its keys in the order they were made): the OUTFIT block (dressrecord.mjs dressRecord, encodeDress: the inputs object itself, encoded, beside his
// faction and the weapon at his belt), and the crowd's keys (crowdview.js crowdKey and crowdShapeKey: JSON.stringify of the inputs with the
// drawing's changes, crowdHairLook's hair paint among them: haircustoms.js hairPaintKey, hairStyleFor). An object is walked as Object.entries
// walks it: its own keys in order, a key whose value is undefined (or a function) left out; an array's undefined is null.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Frames
{
    /// <summary>The JS values the walk meets, told apart.</summary>
    public static class JsWalk
    {
        /// <summary>A record's members as Object.entries gives them (undefined values left out).</summary>
        public static List<KeyValuePair<string, object>> Members(TableRecord record)
        {
            var members = new List<KeyValuePair<string, object>>();
            IReadOnlyList<string> keys = record.Keys;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                if (record.IsUndefined(key)) continue;
                object value = record.Get(key);
                if (value is JsValue js && (js.Kind == JsKind.Undefined || js.Kind == JsKind.Function)) continue;
                members.Add(new KeyValuePair<string, object>(key, value));
            }
            return members;
        }

        /// <summary>A value unwrapped from a JsValue (undefined as null: the walks' callers write it as the JS does in their place).</summary>
        public static object Plain(object value)
        {
            if (!(value is JsValue js)) return value;
            switch (js.Kind)
            {
                case JsKind.Undefined: case JsKind.Null: case JsKind.Function: return null;
                case JsKind.Bool: return js.Bool;
                case JsKind.Number: return js.Number;
                case JsKind.String: return js.Text;
                default: return js.Object;
            }
        }

        /// <summary>An array's items, or null for a value that is not an array.</summary>
        public static List<object> Items(object value)
        {
            if (value is string || value is TableRecord) return null;
            if (value is IList list)
            {
                var items = new List<object>(list.Count);
                for (int i = 0; i < list.Count; i++) items.Add(list[i]);
                return items;
            }
            return null;
        }

        /// <summary>JSON.stringify's text of a value (a record, an array, a string, a number, a boolean, null).</summary>
        public static void Json(JsJson json, object value)
        {
            value = Plain(value);
            if (value == null) { json.Null(); return; }
            if (value is string text) { json.String(text); return; }
            if (value is double number) { json.Number(number); return; }
            if (value is int whole) { json.Number(whole); return; }
            if (value is bool flag) { json.Bool(flag); return; }
            if (value is TableRecord record)
            {
                json.Open();
                foreach (KeyValuePair<string, object> member in Members(record)) // js-for-of
                {
                    json.Key(member.Key);
                    Json(json, member.Value);
                }
                json.Close();
                return;
            }
            List<object> items = Items(value);
            if (items == null) throw new InvalidOperationException("frames: JSON.stringify of a " + value.GetType().Name + " the walk does not hold");
            json.OpenArray();
            for (int i = 0; i < items.Count; i++) Json(json, items[i]);
            json.CloseArray();
        }
    }

    /// <summary>dressrecord.mjs encodeDress and the value encoding (see its header): the OUTFIT block of a man.</summary>
    public static class HrplDress
    {
        private static void Utf8(HrplWriter out_, string text, int limit, string what, bool u16)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            if (bytes.Length > limit) throw new InvalidOperationException("dressrecord: " + what + " is " + bytes.Length + " bytes, over " + limit);
            if (u16) out_.U16(bytes.Length);
            else out_.U8(bytes.Length);
            out_.Bytes(bytes);
        }

        /// <summary>dressrecord.mjs encodeValue: u8 tag (0 null, 1 false, 2 true, 3 f64, 4 string, 5 array, 6 object), then the value.</summary>
        public static void Value(HrplWriter out_, object value, string path)
        {
            value = JsWalk.Plain(value);
            if (value == null) { out_.U8(0); return; }
            if (value is bool flag) { out_.U8(flag ? 2 : 1); return; }
            if (value is double || value is int)
            {
                out_.U8(3);
                out_.F64(value is double d ? d : (int)value);
                return;
            }
            if (value is string text)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                if (bytes.Length > 65535) throw new InvalidOperationException("dressrecord: the string at " + path + " is " + bytes.Length + " bytes, over 65535");
                out_.U8(4);
                out_.U16(bytes.Length);
                out_.Bytes(bytes);
                return;
            }
            if (value is TableRecord record)
            {
                List<KeyValuePair<string, object>> members = JsWalk.Members(record);
                if (members.Count > 65535) throw new InvalidOperationException("dressrecord: the object at " + path + " has " + members.Count + " keys");
                out_.U8(6);
                out_.U16(members.Count);
                foreach (KeyValuePair<string, object> member in members) // js-for-of
                {
                    Utf8(out_, member.Key, 255, "the key " + path + "." + member.Key, false);
                    Value(out_, member.Value, path + "." + member.Key);
                }
                return;
            }
            List<object> items = JsWalk.Items(value);
            if (items == null) throw new InvalidOperationException("dressrecord: " + path + " is a " + value.GetType().Name + ", which the record does not hold");
            if (items.Count > 65535) throw new InvalidOperationException("dressrecord: the array at " + path + " has " + items.Count + " items");
            out_.U8(5);
            out_.U16(items.Count);
            for (int i = 0; i < items.Count; i++) Value(out_, items[i], path + "[" + Js.NumberToString(i) + "]");
        }

        /// <summary>dressRecord then encodeDress: str faction (outfits.js factionOf), str second (resolveArms(inputs).second ?? ''), value inputs.</summary>
        public static void Write(HrplWriter out_, IBoutView bout, IFighterView man)
        {
            IWornView worn = bout.WornBy(man);
            Utf8(out_, worn.Faction, 255, "a name", false);
            Utf8(out_, worn.Second ?? "", 255, "a name", false);
            Value(out_, man.Rig.Inputs, "inputs");
        }
    }

    /// <summary>
    /// crowdview.js crowdKey (the colouring's key: the side, the build rounded, the frame, the inputs but his name and build) and crowdShapeKey (the
    /// same without the side, the skill and the colours), each JSON.stringify's text; the hair as crowdHairLook paints it (hairPaintKey).
    /// `t` gives the game's tables (outfits.js OUTFITS: a kit's hairStyle, a design's hair), read by their keys.
    /// </summary>
    public sealed class HrplCrowdKeys
    {
        private readonly Tables _t;

        public HrplCrowdKeys(Tables t) { _t = t; }

        // ---- haircustoms.js, hairmass.js ----

        /// <summary>hairmass.js hairStyleKey: an alias resolved.</summary>
        public static string StyleKey(string style) => HrplHair.Alias(style) ?? style;

        /// <summary>hairmass.js hairShapeOf.</summary>
        public static HrplHairShape ShapeOf(string style) => style == null ? null : HrplHair.Shape(StyleKey(style));

        /// <summary>OUTFITS[kind] (the game's own record), or null.</summary>
        private TableRecord OutfitSpec(string kind) => kind == null ? null : JsRecord.Record(_t.Outfits.Outfits, kind);

        /// <summary>haircustoms.js hairCustomOf: the custom his hair is dealt from (his kit's, his faction's, today's).</summary>
        private (string Style, double Share)[] CustomOf(IBoutView bout, IFighterView man, bool female)
        {
            string kind = JsRecord.Text(JsRecord.Record(man.Rig.Inputs, "outfit"), "kind");
            string custom = (kind == null ? null : HrplHair.KitHair(kind)) ?? HrplHair.FactionHair(bout.WornBy(man).Faction) ?? "modern";
            return HrplHair.Custom(custom, female) ?? HrplHair.Custom("modern", female);
        }

        /// <summary>A template literal's `${value}` of a number or a string member, `?? fallback` first.</summary>
        private static string Literal(TableRecord record, string key, string fallback)
        {
            object value = JsWalk.Plain(JsRecord.At(record, key));
            if (value == null) return fallback;
            if (value is double d) return Js.NumberToString(d);
            if (value is int i) return Js.NumberToString(i);
            if (value is bool b) return b ? "true" : "false";
            return value as string ?? throw new InvalidOperationException("haircustoms: " + key + " in a template");
        }

        /// <summary>haircustoms.js hairSeed: his name, build and kit (FNV-1a), 0..1.</summary>
        private static double HairSeed(TableRecord inputs)
        {
            TableRecord outfit = JsRecord.Record(inputs, "outfit");
            double calories = JsRecord.Number(inputs, "calories") ?? 0, exercise = JsRecord.Number(inputs, "exercise") ?? 0;
            string text = Literal(inputs, "name", "") + "|" + Literal(inputs, "heightCm", "0") + "|" + Literal(inputs, "age", "0") + "|" + Js.NumberToString(Js.Round(calories)) + "|"
                + Js.NumberToString(Js.Round(exercise * 100)) + "|" + Literal(outfit, "kind", "") + "|" + Literal(outfit, "design", "");
            return Fnv.Hash(text) / 4294967296.0;
        }

        /// <summary>haircustoms.js pickShare: a style from the shares at `at` (0..1 of the way through them).</summary>
        private static string PickShare((string Style, double Share)[] shares, double at)
        {
            var entries = new List<(string Style, double Share)>();
            for (int i = 0; i < shares.Length; i++) if (shares[i].Share > 0) entries.Add(shares[i]);
            double total = 0;
            for (int i = 0; i < entries.Count; i++) total += entries[i].Share;
            double left = at * total;
            for (int i = 0; i < entries.Count; i++)
            {
                left -= entries[i].Share;
                if (left < 0) return entries[i].Style;
            }
            return entries.Count > 0 ? entries[entries.Count - 1].Style : "cleanShort";
        }

        /// <summary>haircustoms.js hairStyleFor(inputs, designHair).</summary>
        public string HairStyleFor(IBoutView bout, IFighterView man, string designHair)
        {
            if (!string.IsNullOrEmpty(designHair)) return StyleKey(designHair);
            TableRecord inputs = man.Rig.Inputs;
            bool female = JsRecord.Text(inputs, "sex") == "female";
            string kit = JsRecord.Text(OutfitSpec(JsRecord.Text(JsRecord.Record(inputs, "outfit"), "kind")), "hairStyle");
            if (!string.IsNullOrEmpty(kit) && !female) return StyleKey(kit);
            TableRecord look = JsRecord.Record(inputs, "look");
            if (JsRecord.At(look, "hairDealt") is bool dealt && dealt) return PickShare(CustomOf(bout, man, female), HairSeed(inputs));
            return StyleKey(JsRecord.Text(look, "hairStyle") ?? "cleanShort");
        }

        /// <summary>haircustoms.js hairPaintKey: what of his hair a crowd's far head paints ('length|scalp|stubble'), 'short' for no shape.</summary>
        public string HairPaintKey(IBoutView bout, IFighterView man, string designHair)
        {
            HrplHairShape shape = ShapeOf(HairStyleFor(bout, man, designHair));
            if (shape == null) return "short";
            return (shape.Length ?? "short") + "|" + (shape.Scalp ?? "") + "|" + (shape.Stubble.HasValue ? Js.NumberToString(shape.Stubble.Value) : "");
        }

        /// <summary>crowdHairLook's design hair: OUTFITS[inputs.outfit?.kind]?.designs?.[inputs.outfit?.design]?.hair ?? null.</summary>
        private string DesignHair(TableRecord inputs)
        {
            TableRecord outfit = JsRecord.Record(inputs, "outfit");
            var designs = JsRecord.At(OutfitSpec(JsRecord.Text(outfit, "kind")), "designs") as TableRecord[];
            double? design = JsRecord.Number(outfit, "design");
            if (designs == null || !design.HasValue) return null;
            double at = design.Value;
            if (at != Math.Floor(at) || at < 0 || at >= designs.Length) return null;
            return JsRecord.Text(designs[(int)at], "hair");
        }

        /// <summary>
        /// The inputs but `skip`'s keys, as JSON (crowdKey's `...look`, crowdShapeKey's `shape`): the look made crowdHairLook's (its hairStyle and hairDealt
        /// out, `hairPaint` last; crowdShapeKey's without its skin, hair and eye colours), and crowdShapeKey's outfit without its paint, theme and colours.
        /// </summary>
        private void Rest(JsJson json, IBoutView bout, IFighterView man, string[] skip, bool shape)
        {
            TableRecord inputs = man.Rig.Inputs;
            json.Open();
            foreach (KeyValuePair<string, object> member in JsWalk.Members(inputs)) // js-for-of
            {
                if (Array.IndexOf(skip, member.Key) >= 0) continue;
                object value = JsWalk.Plain(member.Value);
                json.Key(member.Key);
                if (member.Key == "look" && Truthy(value) && value is TableRecord look)
                {
                    string[] gone = shape ? new[] { "hairStyle", "hairDealt", "skinTone", "hairColor", "eyeColor" } : new[] { "hairStyle", "hairDealt" };
                    json.Open();
                    foreach (KeyValuePair<string, object> part in JsWalk.Members(look)) // js-for-of
                    {
                        if (Array.IndexOf(gone, part.Key) >= 0 || part.Key == "hairPaint") continue;
                        json.Key(part.Key);
                        JsWalk.Json(json, part.Value);
                    }
                    json.Key("hairPaint").String(HairPaintKey(bout, man, DesignHair(inputs)));
                    json.Close();
                }
                else if (shape && member.Key == "outfit" && Truthy(value) && value is TableRecord outfit)
                {
                    json.Open();
                    foreach (KeyValuePair<string, object> part in JsWalk.Members(outfit)) // js-for-of
                    {
                        if (part.Key == "paint" || part.Key == "theme" || part.Key == "colors") continue;
                        json.Key(part.Key);
                        JsWalk.Json(json, part.Value);
                    }
                    json.Close();
                }
                else JsWalk.Json(json, value);
            }
            json.Close();
        }

        private static bool Truthy(object value) => value != null && !(value is bool b && !b) && !(value is string s && s.Length == 0) && !(value is double d && (d == 0 || double.IsNaN(d)));

        /// <summary>`Math.round(heightCm / CROWD_VIEW.heightStep)`, `Math.round(bmi / CROWD_VIEW.bmiStep)`, then `frame` (undefined: null in the array).</summary>
        private static void Build(JsJson json, IFighterView man)
        {
            json.Number(Js.Round(JsRecord.Arithmetic(man.Rig.Inputs, "heightCm") / HrplBody.HeightStep));
            json.Number(Js.Round(man.Rig.Bmi / HrplBody.BmiStep));
            JsWalk.Json(json, JsRecord.At(man.Rig.Inputs, "frame"));
        }

        /// <summary>crowdview.js crowdKey.</summary>
        public string ColourKey(IBoutView bout, IFighterView man)
        {
            var json = new JsJson().OpenArray().String(man.Side);
            Build(json, man);
            Rest(json, bout, man, new[] { "name", "heightCm", "age", "exercise", "calories", "stats", "frame", "style" }, false);
            return json.CloseArray().Text;
        }

        /// <summary>crowdview.js crowdShapeKey.</summary>
        public string ShapeKey(IBoutView bout, IFighterView man)
        {
            var json = new JsJson().OpenArray();
            Build(json, man);
            Rest(json, bout, man, new[] { "name", "heightCm", "age", "exercise", "calories", "stats", "frame", "style", "skill" }, true);
            return json.CloseArray().Text;
        }
    }
}
