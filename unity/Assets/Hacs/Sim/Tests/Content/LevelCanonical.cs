// The canonical text of a level's createWorld call (slice B6a), made from the C# call as unity/Tools~/probes-b6-world0.mjs `canonicalCall`
// makes it from the JS's files: `{"args":…,"lie":…,"world":…}`, every object's keys sorted (UTF-16 code units), arrays in order, numbers as
// JSON.stringify writes them, the probe record's tags where JSON has no value ({"u":1} undefined; {"n":"NaN"|"Inf"|"-Inf"|"-0"}; {"f":1} code).
// - args: what probe/world0.mjs writes of the options (`options`: their keys; seed, place, climate, general, formation where given; corners;
//   kitLevels as "<text> <bits>"), as JSON.parse reads it back (a key holding undefined gone, NaN null);
// - lie: lie-k.json's tables (`{ place, entry }`), null where no place is named;
// - world: `{ fighters: [{ body: { inputs } }], arena, rules }` (arena and rules where given), each man's inputs as the record has them.
using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Tests
{
    internal static class LevelCanonical
    {
        /// <summary>The canonical text of <paramref name="call"/>, its men's kit levels by <paramref name="kitLevel"/> and its place's lie by <paramref name="lieOf"/>.</summary>
        public static string Of(WorldCall call, ScenarioLevel level, Func<BodyInputs, double> kitLevel, Func<string, PlaceLie> lieOf)
        {
            var args = new List<(string, LevelPlain)>
            {
                ("options", LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of("seed"), LevelPlain.Of("arena"), LevelPlain.Of("rules"), LevelPlain.Of("formation"), LevelPlain.Of("place"), LevelPlain.Of("climate"), LevelPlain.Of("general") })),
            };
            if (call.Seed.HasValue) args.Add(("seed", LevelPlain.Of(call.Seed.Value)));
            if (call.Place != null) args.Add(("place", LevelPlain.Of(call.Place)));
            if (call.Climate != null) args.Add(("climate", LevelPlain.Of(call.Climate)));
            args.Add(("general", call.General == null ? LevelPlain.Null : LevelPlain.Object(("corner", LevelPlain.Of(call.General.Corner)), ("index", LevelPlain.Of(call.General.Index)))));
            if (call.Formation != null) args.Add(("formation", ((LevelFormation)call.Formation).LevelPlain));
            var corners = new List<LevelPlain>();
            var kits = new List<LevelPlain>();
            for (int i = 0; i < call.Entries.Count; i++)
            {
                corners.Add(LevelPlain.Of(call.Entries[i].Corner));
                kits.Add(LevelPlain.Of(BitsOf(kitLevel(call.Entries[i].Inputs))));
            }
            args.Add(("corners", LevelPlain.Array(corners)));
            args.Add(("kitLevels", LevelPlain.Array(kits)));

            var sb = new StringBuilder();
            sb.Append("{\"args\":");
            // (JSON.stringify then JSON.parse: a key holding undefined is gone, NaN is null.)
            Canonical(sb, Reparsed(LevelPlain.Object(args.ToArray())));
            sb.Append(",\"lie\":");
            if (!string.IsNullOrEmpty(call.Place)) Canonical(sb, Reparsed(LevelPlain.Object(("place", LevelPlain.Of(call.Place)), ("entry", LieOf(lieOf(call.Place))))));
            else sb.Append("null");
            sb.Append(",\"world\":");
            var world = new List<(string, LevelPlain)>();
            var fighters = new List<LevelPlain>();
            for (int i = 0; i < call.Entries.Count; i++) fighters.Add(LevelPlain.Object(("body", LevelPlain.Object(("inputs", Record(call.Entries[i].Inputs))))));
            world.Add(("fighters", LevelPlain.Array(fighters)));
            if (call.Arena != null) world.Add(("arena", Recorded(level.Arena)));
            if (call.Rules != null) world.Add(("rules", Recorded(level.Rules)));
            Canonical(sb, LevelPlain.Object(world.ToArray()));
            sb.Append('}');
            return sb.ToString();
        }

        /// <summary>probe/world0.mjs bitsOf(x): "<JS text> <float64 bits, hex>".</summary>
        private static string BitsOf(double x) => Js.NumberToString(x) + " " + ((ulong)BitConverter.DoubleToInt64Bits(x)).ToString("x16");

        /// <summary>lie-k.json's `entry` (probe/world0.mjs:36-39).</summary>
        private static LevelPlain LieOf(PlaceLie own)
        {
            if (own == null) return LevelPlain.Null;
            LevelPlain terrain = LevelPlain.Null;
            if (own.Terrain != null)
            {
                LevelPlain layers = LevelPlain.Null;
                if (own.Terrain.Layers != null)
                {
                    var list = new List<LevelPlain>();
                    for (int i = 0; i < own.Terrain.Layers.Count; i++)
                    {
                        LieLayer layer = own.Terrain.Layers[i];
                        list.Add(LevelPlain.Object(("from", layer.From.HasValue ? LevelPlain.Of(layer.From.Value) : LevelPlain.Null), ("length", LevelPlain.Of(layer.Length)), ("height", LevelPlain.Of(layer.Height)), ("shape", LevelPlain.Of(layer.Shape))));
                    }
                    layers = LevelPlain.Array(list);
                }
                terrain = LevelPlain.Object(("seed", LevelPlain.Of(own.Terrain.Seed)), ("layers", layers));
            }
            return LevelPlain.Object(("own", LevelPlain.Of(own.Own == true)), ("terrain", terrain));
        }

        /// <summary>JSON.parse(JSON.stringify(value)).</summary>
        private static LevelPlain Reparsed(LevelPlain value) => LevelPlain.From(Data.ParseJson(value.Json(), "canonical"));

        // ---- A record's value (simsnapshot.js encode, as plainOf reads it back) -------------------------------------------------------------

        private static LevelPlain Tag(string key, LevelPlain value) => LevelPlain.Object((key, value));

        /// <summary>A number as the record writes it: JSON's, or { n } for what JSON has not.</summary>
        private static LevelPlain Number(double n)
        {
            if (double.IsNaN(n)) return Tag("n", LevelPlain.Of("NaN"));
            if (double.IsPositiveInfinity(n)) return Tag("n", LevelPlain.Of("Inf"));
            if (double.IsNegativeInfinity(n)) return Tag("n", LevelPlain.Of("-Inf"));
            if (n == 0 && double.IsNegative(n)) return Tag("n", LevelPlain.Of("-0"));
            return LevelPlain.Of(n);
        }

        /// <summary>A plain value as a record holds it (a level's arena or rules: numbers tagged, a key holding undefined { u }).</summary>
        private static LevelPlain Recorded(LevelPlain v)
        {
            switch (v.Kind)
            {
                case LevelPlain.Kinds.Undefined: return Tag("u", LevelPlain.Of(1));
                case LevelPlain.Kinds.Number: return Number(v.Number());
                case LevelPlain.Kinds.Array:
                    var items = new List<LevelPlain>();
                    for (int i = 0; i < v.Count; i++) items.Add(Recorded(v[i]));
                    return LevelPlain.Array(items);
                case LevelPlain.Kinds.Object:
                    var entries = new List<(string, LevelPlain)>();
                    for (int i = 0; i < v.Keys.Count; i++) entries.Add((v.Keys[i], Recorded(v[v.Keys[i]])));
                    return LevelPlain.Object(entries.ToArray());
                default: return v;
            }
        }

        /// <summary>A table record (a man's inputs and what they hold) as the record holds it: its own keys, one holding undefined { u }.</summary>
        private static LevelPlain Record(TableRecord record)
        {
            var entries = new List<(string, LevelPlain)>();
            for (int i = 0; i < record.Keys.Count; i++)
            {
                string key = record.Keys[i];
                bool undefined = record.IsUndefined(key);
                entries.Add((key, undefined ? Tag("u", LevelPlain.Of(1)) : ValueOf(record.Get(key))));
            }
            return LevelPlain.Object(entries.ToArray());
        }

        private static LevelPlain ValueOf(object value)
        {
            switch (value)
            {
                case null: return LevelPlain.Null;
                case double n: return Number(n);
                case int n: return Number(n);
                case string s: return LevelPlain.Of(s);
                case bool b: return LevelPlain.Of(b);
                case TableRecord record: return Record(record);
                case JsValue js: return JsOf(js);
                case System.Collections.IEnumerable list:
                    var items = new List<LevelPlain>();
                    foreach (object item in list) items.Add(ValueOf(item)); // js-for-of (an array's items)
                    return LevelPlain.Array(items);
                default: throw new InvalidOperationException("LevelCanonical: a " + value.GetType().Name + " in a man's inputs");
            }
        }

        private static LevelPlain JsOf(JsValue js)
        {
            switch (js.Kind)
            {
                case JsKind.Undefined: return Tag("u", LevelPlain.Of(1));
                case JsKind.Null: return LevelPlain.Null;
                case JsKind.Bool: return LevelPlain.Of(js.Number != 0);
                case JsKind.Number: return Number(js.Number);
                case JsKind.String: return LevelPlain.Of(js.Text);
                case JsKind.Function: return Tag("f", LevelPlain.Of(1));
                default: return ValueOf(js.Object);
            }
        }

        // ---- canonicalJson --------------------------------------------------------------------------------------------------------------

        private static void Canonical(StringBuilder sb, LevelPlain v)
        {
            switch (v.Kind)
            {
                case LevelPlain.Kinds.Null: sb.Append("null"); return;
                case LevelPlain.Kinds.Undefined: throw new InvalidOperationException("LevelCanonical: undefined where the JSON has none");
                case LevelPlain.Kinds.Bool: sb.Append(v.Bool() ? "true" : "false"); return;
                case LevelPlain.Kinds.Number: sb.Append(JsJson.NumberText(v.Number())); return;
                case LevelPlain.Kinds.String: sb.Append(JsJson.Quoted(v.Text())); return;
                case LevelPlain.Kinds.Array:
                    sb.Append('[');
                    for (int i = 0; i < v.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        Canonical(sb, v[i]);
                    }
                    sb.Append(']');
                    return;
                default:
                    var keys = new List<string>(v.Keys);
                    Js.StableSort(keys, (a, b) => string.CompareOrdinal(a, b));
                    sb.Append('{');
                    for (int i = 0; i < keys.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append(JsJson.Quoted(keys[i])).Append(':');
                        Canonical(sb, v[keys[i]]);
                    }
                    sb.Append('}');
                    return;
            }
        }
    }
}
