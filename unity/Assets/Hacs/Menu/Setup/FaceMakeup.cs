using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hacs.Sim.Foundation;

namespace Hacs.Menu.Setup
{
    /// <summary>The JS number rules the saved face keeps (src/facecustom: Math.round, Number(x), Number.isFinite), so a face from the web reads the same here.</summary>
    public static class FaceJs
    {
        /// <summary>Math.round: halves go up.</summary>
        public static double Round(double v) => Math.Floor(v + 0.5);

        /// <summary>Number(node), NaN where JS gives NaN (an object); null is 0, a flag 0 or 1, text its number (empty text 0).</summary>
        public static double Number(DataNode node)
        {
            if (node == null) return double.NaN;
            if (node.IsNumber) return node.Number();
            if (node.IsNull) return 0;
            if (node.IsBool) return node.Bool() ? 1 : 0;
            if (node.IsString)
            {
                string t = node.Text().Trim();
                if (t.Length == 0) return 0;
                return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : double.NaN;
            }
            return double.NaN;
        }

        public static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        /// <summary>A number as JS writes it into JSON (shortest round trip; whole numbers without a point).</summary>
        public static string Write(double v) => v.ToString("R", CultureInfo.InvariantCulture);

        public static string Quote(string s)
        {
            var o = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '"') o.Append("\\\"");
                else if (c == '\\') o.Append("\\\\");
                else if (c < 0x20) o.Append("\\u").Append(((int)c).ToString("x4"));
                else o.Append(c);
            }
            return o.Append('"').ToString();
        }
    }

    /// <summary>A look of the makeup picker: its id and words, and its parts (only what it changes over the bare face's).</summary>
    public sealed class MakeupLook
    {
        public string Id;
        public Localized Title;
        internal Dictionary<string, string> Changes = new Dictionary<string, string>();
    }

    /// <summary>
    /// A face's makeup (src/facecustom/makeup.js), as plain data: a look at a strength, with any of its parts changed. A part is addressed as
    /// "part.number" ("lip.colour", "blush.amount"); a number is held to its range and kept to three places, a colour is '#rrggbb'.
    /// </summary>
    public sealed class FaceMakeup
    {
        public const int Version = 1;

        public string Look = "none";
        public double Strength = 1;
        /// <summary>The parts changed over the look's, in the order they were given: id to number (as text of its value) or colour.</summary>
        public List<KeyValuePair<string, string>> Parts = new List<KeyValuePair<string, string>>();

        // ---- the parts and their ranges -------------------------------------------------------------------------------------

        private sealed class PartSpec
        {
            public bool Colour;
            public double Min, Max;
            public string Bare;
        }

        private static readonly Dictionary<string, PartSpec> Specs = BuildSpecs();

        private static Dictionary<string, PartSpec> BuildSpecs()
        {
            var s = new Dictionary<string, PartSpec>();
            void N(string id, double min, double max, string bare) => s[id] = new PartSpec { Min = min, Max = max, Bare = bare };
            void C(string id, string bare) => s[id] = new PartSpec { Colour = true, Bare = bare };
            N("base.cover", 0, 1, "0"); N("base.finish", -1, 1, "0"); N("base.pale", 0, 1, "0");
            N("conceal.under", 0, 1, "0"); N("conceal.highlight", 0, 1, "0");
            N("contour.amount", 0, 1, "0");
            C("blush.colour", "#d47a72"); N("blush.amount", 0, 1, "0"); N("blush.row", 0.45, 0.65, "0.555"); N("blush.out", 0.04, 0.16, "0.098"); N("blush.size", 0.02, 0.08, "0.04"); N("blush.lift", 0, 1, "0.25");
            C("shadow.colour", "#b88c7c"); C("shadow.crease", "#5a3a30"); N("shadow.amount", 0, 1, "0"); N("shadow.reach", 0, 1, "0.4"); N("shadow.smoke", 0, 1, "0.3");
            N("shadow.lower", 0, 1, "0"); N("shadow.shimmer", 0, 1, "0"); N("shadow.metal", 0, 1, "0");
            N("liner.amount", 0, 1, "0"); N("liner.wing", 0, 1, "0"); N("liner.lower", 0, 1, "0");
            N("lashes.amount", 0, 1, "0");
            N("brow.fill", 0, 1, "0");
            C("lip.colour", "#b8706a"); N("lip.amount", 0, 1, "0"); N("lip.gloss", -1, 1, "0"); N("lip.gradient", 0, 1, "0"); N("lip.over", 0, 1, "0");
            return s;
        }

        /// <summary>Every part id, in the source's order (the bare face's).</summary>
        public static IReadOnlyList<string> PartIds => PartOrder;

        private static readonly string[] PartOrder =
        {
            "base.cover", "base.finish", "base.pale", "conceal.under", "conceal.highlight", "contour.amount",
            "blush.colour", "blush.amount", "blush.row", "blush.out", "blush.size", "blush.lift",
            "shadow.colour", "shadow.crease", "shadow.amount", "shadow.reach", "shadow.smoke", "shadow.lower", "shadow.shimmer", "shadow.metal",
            "liner.amount", "liner.wing", "liner.lower", "lashes.amount", "brow.fill",
            "lip.colour", "lip.amount", "lip.gloss", "lip.gradient", "lip.over",
        };

        /// <summary>The parts the customiser's screen offers (makeup.js MAKEUP_SCREEN_PARTS).</summary>
        public static readonly IReadOnlyList<string> ScreenParts = new[] { "lip.colour", "shadow.colour", "blush.colour", "blush.amount", "liner.amount", "liner.wing", "base.finish" };

        public static bool IsColourPart(string id) => Specs.TryGetValue(id ?? "", out PartSpec spec) && spec.Colour;

        /// <summary>A part's range (min, max); false for a colour or an id that is no part.</summary>
        public static bool RangeOf(string id, out double min, out double max)
        {
            min = max = 0;
            if (!Specs.TryGetValue(id ?? "", out PartSpec spec) || spec.Colour) return false;
            min = spec.Min; max = spec.Max;
            return true;
        }

        // ---- the looks -----------------------------------------------------------------------------------------------------

        private static MakeupLook Mk(string id, string en, string zh, string changes)
        {
            var look = new MakeupLook { Id = id, Title = new Localized(en, zh) };
            if (changes.Length > 0)
                foreach (string pair in changes.Split(' '))
                {
                    int eq = pair.IndexOf('=');
                    look.Changes[pair.Substring(0, eq)] = pair.Substring(eq + 1);
                }
            return look;
        }

        /// <summary>The looks in the picker's order (none first, then the chart's twelve).</summary>
        public static readonly IReadOnlyList<MakeupLook> Looks = new[]
        {
            Mk("none", "None", "无妆", ""),
            Mk("natural", "Natural", "素颜妆", "base.cover=0.15 conceal.under=0.15 lashes.amount=0.2 brow.fill=0.15 lip.colour=#c28076 lip.amount=0.25 lip.gloss=0.25"),
            Mk("softGlam", "Soft glam", "柔和妆", "base.cover=0.55 base.finish=0.1 conceal.under=0.4 conceal.highlight=0.3 contour.amount=0.45 blush.colour=#c0705a blush.amount=0.35 blush.row=0.56 blush.out=0.1 shadow.colour=#caa08e shadow.crease=#5a3022 shadow.amount=0.8 shadow.reach=0.5 shadow.smoke=0.8 shadow.lower=0.45 shadow.shimmer=0.5 liner.amount=0.5 liner.wing=0.2 liner.lower=0.3 lashes.amount=0.7 brow.fill=0.5 lip.colour=#a86a5a lip.amount=0.75 lip.gloss=-0.1 lip.over=0.1"),
            Mk("fullGlam", "Full glam", "全妆", "base.cover=0.85 base.finish=-0.3 conceal.under=0.6 conceal.highlight=0.5 contour.amount=0.8 blush.colour=#b86a5a blush.amount=0.3 shadow.colour=#d9a892 shadow.crease=#3a1c1a shadow.amount=0.9 shadow.reach=0.65 shadow.smoke=0.8 shadow.lower=0.55 shadow.shimmer=0.7 shadow.metal=0.15 liner.amount=0.95 liner.wing=0.9 liner.lower=0.45 lashes.amount=1 brow.fill=0.85 lip.colour=#8a5a58 lip.amount=0.95 lip.gloss=-0.6 lip.over=0.35"),
            Mk("dewy", "Dewy", "水光妆", "base.cover=0.35 base.finish=1 conceal.under=0.3 conceal.highlight=0.7 contour.amount=0.1 blush.colour=#d88a80 blush.amount=0.25 shadow.colour=#cfa694 shadow.amount=0.25 shadow.reach=0.3 shadow.smoke=0 shadow.shimmer=0.6 lashes.amount=0.4 brow.fill=0.25 lip.colour=#c88078 lip.amount=0.45 lip.gloss=1"),
            Mk("matte", "Matte", "哑光妆", "base.cover=0.8 base.finish=-1 conceal.under=0.4 contour.amount=0.6 blush.colour=#a85e50 blush.amount=0.25 shadow.colour=#7a4c38 shadow.crease=#3e2418 shadow.amount=0.75 shadow.reach=0.55 shadow.smoke=0.6 shadow.lower=0.4 liner.amount=0.4 liner.wing=0.15 lashes.amount=0.7 brow.fill=0.9 lip.colour=#7e4048 lip.amount=0.95 lip.gloss=-1"),
            Mk("korean", "Korean", "韩系妆", "base.cover=0.7 base.finish=0.5 base.pale=0.15 conceal.under=0.35 conceal.highlight=0.4 contour.amount=0.05 blush.colour=#ef8a96 blush.amount=0.85 blush.row=0.54 blush.out=0.078 blush.size=0.05 blush.lift=0 shadow.colour=#e2a294 shadow.crease=#c27c72 shadow.amount=0.4 shadow.reach=0.25 shadow.smoke=0.1 shadow.lower=0.45 shadow.shimmer=0.3 liner.amount=0.4 liner.wing=0.35 lashes.amount=0.5 brow.fill=0.3 lip.colour=#e04a4a lip.amount=0.95 lip.gloss=0.3 lip.gradient=0.9"),
            Mk("cleanGirl", "Clean girl", "清透妆", "base.cover=0.4 base.finish=0.7 conceal.under=0.3 conceal.highlight=0.55 contour.amount=0.25 blush.colour=#d4706a blush.amount=0.45 blush.row=0.545 blush.out=0.11 blush.lift=0.5 shadow.colour=#b88a78 shadow.amount=0.15 shadow.shimmer=0.2 lashes.amount=0.5 brow.fill=1 lip.colour=#c27a72 lip.amount=0.5 lip.gloss=0.85"),
            Mk("oldMoney", "Old money", "老钱风", "base.cover=0.6 conceal.under=0.4 conceal.highlight=0.25 contour.amount=0.35 blush.colour=#c07a6a blush.amount=0.25 shadow.colour=#9a7a6a shadow.crease=#54382e shadow.amount=0.65 shadow.smoke=0.5 shadow.lower=0.15 liner.amount=0.45 liner.wing=0.25 lashes.amount=0.6 brow.fill=0.6 lip.colour=#b87868 lip.amount=0.7"),
            Mk("bridal", "Bridal", "新娘妆", "base.cover=0.75 base.finish=0.3 conceal.under=0.5 conceal.highlight=0.6 contour.amount=0.45 blush.colour=#d8707a blush.amount=0.6 shadow.colour=#cc9484 shadow.crease=#6a3a40 shadow.amount=0.7 shadow.reach=0.5 shadow.smoke=0.55 shadow.lower=0.35 shadow.shimmer=0.75 shadow.metal=0.1 liner.amount=0.6 liner.wing=0.4 liner.lower=0.3 lashes.amount=0.9 brow.fill=0.7 lip.colour=#c0606a lip.amount=0.85 lip.gloss=0.2"),
            Mk("smokeyEye", "Smokey eye", "烟熏妆", "base.cover=0.6 conceal.under=0.3 conceal.highlight=0.2 contour.amount=0.5 blush.colour=#a86a58 blush.amount=0.15 shadow.colour=#2c2828 shadow.crease=#121012 shadow.amount=0.95 shadow.reach=0.7 shadow.smoke=1 shadow.lower=0.9 shadow.shimmer=0.25 liner.amount=0.8 liner.wing=0.2 liner.lower=0.9 lashes.amount=0.9 brow.fill=0.75 lip.colour=#a87060 lip.amount=0.6"),
            Mk("editorial", "Editorial", "创意妆", "base.cover=0.5 base.finish=0.9 conceal.under=0.3 conceal.highlight=0.8 contour.amount=0.3 blush.colour=#c08070 blush.amount=0.1 shadow.colour=#d8b060 shadow.crease=#cfd0d6 shadow.amount=1 shadow.reach=0.6 shadow.smoke=0.6 shadow.lower=0.5 shadow.shimmer=1 shadow.metal=1 liner.amount=0.2 lashes.amount=0.6 brow.fill=0.5 lip.colour=#c08672 lip.amount=0.5 lip.gloss=1"),
            Mk("goth", "Goth", "哥特妆", "base.cover=0.9 base.finish=-0.5 base.pale=1 contour.amount=0.35 shadow.colour=#2a2428 shadow.crease=#0e0c10 shadow.amount=0.95 shadow.reach=0.7 shadow.smoke=0.95 shadow.lower=0.95 liner.amount=0.9 liner.wing=0.35 liner.lower=0.9 lashes.amount=0.9 brow.fill=0.9 lip.colour=#140e12 lip.amount=1 lip.gloss=0.2"),
        };

        public static MakeupLook LookOf(string id)
        {
            foreach (MakeupLook look in Looks) if (look.Id == id) return look;
            return null;
        }

        // ---- reading and keeping ------------------------------------------------------------------------------------------

        /// <summary>No makeup.</summary>
        public static FaceMakeup None() => new FaceMakeup();

        public FaceMakeup Copy() => new FaceMakeup { Look = Look, Strength = Strength, Parts = new List<KeyValuePair<string, string>>(Parts) };

        /// <summary>'#rrggbb' (lower case) from "rrggbb" or "#rrggbb" (case free, trimmed), else null.</summary>
        public static string HexOf(string value)
        {
            if (value == null) return null;
            string t = value.Trim();
            if (t.StartsWith("#", StringComparison.Ordinal)) t = t.Substring(1);
            if (t.Length != 6) return null;
            foreach (char c in t) if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return null;
            return "#" + t.ToLowerInvariant();
        }

        private static double Held(double v, double min, double max) => Math.Min(max, Math.Max(min, v));
        private static double Thousandths(double v) => FaceJs.Round(v * 1000) / 1000;

        /// <summary>A part's value held to its range, as text (a number as its shortest text, a colour '#rrggbb'); null for one that is no such thing.</summary>
        private static string PartValue(string id, DataNode value)
        {
            if (!Specs.TryGetValue(id, out PartSpec spec)) return null;
            if (spec.Colour) return value != null && value.IsString ? HexOf(value.Text()) : null;
            double n = FaceJs.Number(value);
            return FaceJs.Finite(n) ? FaceJs.Write(Thousandths(Held(n, spec.Min, spec.Max))) : null;
        }

        /// <summary>The part's id as the web reads it: the first two names of a dotted text.</summary>
        private static string PartIdOf(string id)
        {
            string[] bits = (id ?? "").Split('.');
            return bits.Length >= 2 ? bits[0] + "." + bits[1] : id ?? "";
        }

        /// <summary>
        /// A clean makeup from whatever was saved or handed in (normalizeMakeup): a look id alone is that look; a known look (else none), a strength in 0..1
        /// (1 where not given), the changed parts that are real parts, each held to its range; the drawn heads' older form (eyes, lips, liner) is read as the
        /// source reads it; anything else is none.
        /// </summary>
        public static FaceMakeup Normalize(DataNode input)
        {
            var make = new FaceMakeup();
            if (input == null) return make;
            if (input.IsString)
            {
                if (LookOf(input.Text()) != null) make.Look = input.Text();
                return make;
            }
            if (!input.IsObject) return make;
            if (!input.Has("look") && (input.Has("eyes") || input.Has("lips") || input.Has("liner"))) return FromDrawn(input);
            string look = input.Has("look") && input["look"].IsString ? input["look"].Text() : null;
            if (look != null && LookOf(look) != null) make.Look = look;
            if (input.Has("strength") && !input["strength"].IsNull)
            {
                double n = FaceJs.Number(input["strength"]);
                if (FaceJs.Finite(n)) make.Strength = Thousandths(Held(n, 0, 1));
            }
            if (input.Has("parts") && input["parts"].IsObject)
                foreach (KeyValuePair<string, DataNode> part in input["parts"].Members)
                {
                    string value = PartValue(PartIdOf(part.Key), part.Value);
                    if (value != null) make.SetPart(PartIdOf(part.Key), value);
                }
            return make;
        }

        public static FaceMakeup Normalize(string input) => new FaceMakeup { Look = LookOf(input) != null ? input : "none" };

        private static FaceMakeup FromDrawn(DataNode drawn)
        {
            var make = new FaceMakeup { Look = drawn.Has("eyes") && drawn["eyes"].IsString && drawn["eyes"].Text() == "smoky" ? "smokeyEye" : "natural" };
            if (drawn.Has("liner") && drawn["liner"].IsString && drawn["liner"].Text() == "winged") make.SetPart("liner.wing", "0.6");
            if (drawn.Has("lowerLash") && drawn["lowerLash"].IsString && drawn["lowerLash"].Text() == "heavy") make.SetPart("liner.lower", "0.9");
            string lips = null;
            if (drawn.Has("lips"))
            {
                DataNode l = drawn["lips"];
                if (l.IsNumber) lips = "#" + ((long)l.Number()).ToString("x").PadLeft(6, '0');
                else if (l.IsString) lips = HexOf(l.Text());
            }
            if (lips != null) { make.SetPart("lip.colour", lips); make.SetPart("lip.amount", "1"); }
            return make;
        }

        private void SetPart(string id, string value)
        {
            for (int i = 0; i < Parts.Count; i++)
                if (Parts[i].Key == id) { Parts[i] = new KeyValuePair<string, string>(id, value); return; }
            Parts.Add(new KeyValuePair<string, string>(id, value));
        }

        /// <summary>Whether it draws anything: a look other than none at some strength, or a part changed on none.</summary>
        public bool Worn => Strength > 0 && (Look != "none" || Parts.Count > 0);

        /// <summary>A makeup with its look or strength changed (a look drops the parts changed, as picking a look does).</summary>
        public FaceMakeup WithLook(string look)
        {
            var next = new FaceMakeup { Look = LookOf(look) != null ? look : "none", Strength = Strength };
            return next;
        }

        public FaceMakeup WithStrength(double strength)
        {
            FaceMakeup next = Copy();
            next.Strength = FaceJs.Finite(strength) ? Thousandths(Held(strength, 0, 1)) : 1;
            return next;
        }

        /// <summary>A makeup with one part changed (a number held to its range; an id or value that is no part's leaves it as it was).</summary>
        public FaceMakeup WithPart(string id, double number)
        {
            id = PartIdOf(id);
            if (!Specs.TryGetValue(id, out PartSpec spec) || spec.Colour || !FaceJs.Finite(number)) return Copy();
            FaceMakeup next = Copy();
            next.SetPart(id, FaceJs.Write(Thousandths(Held(number, spec.Min, spec.Max))));
            return next;
        }

        public FaceMakeup WithColour(string id, string hex)
        {
            id = PartIdOf(id);
            string held = HexOf(hex);
            if (!Specs.TryGetValue(id, out PartSpec spec) || !spec.Colour || held == null) return Copy();
            FaceMakeup next = Copy();
            next.SetPart(id, held);
            return next;
        }

        /// <summary>The look's own parts back (the look and its strength kept).</summary>
        public FaceMakeup ResetParts() => new FaceMakeup { Look = Look, Strength = Strength };

        // ---- reading a part -----------------------------------------------------------------------------------------------

        private string TextOf(string id)
        {
            foreach (KeyValuePair<string, string> part in Parts) if (part.Key == id) return part.Value;
            MakeupLook look = LookOf(Look);
            if (look != null && look.Changes.TryGetValue(id, out string changed)) return changed;
            return Specs[id].Bare;
        }

        /// <summary>A number part's value: its change if changed, else its look's (makeupPart).</summary>
        public double Number(string id)
        {
            if (!Specs.TryGetValue(id ?? "", out PartSpec spec) || spec.Colour) throw new ArgumentException("no makeup number '" + id + "'");
            return double.Parse(TextOf(id), CultureInfo.InvariantCulture);
        }

        /// <summary>A colour part's value ('#rrggbb').</summary>
        public string Colour(string id)
        {
            if (!Specs.TryGetValue(id ?? "", out PartSpec spec) || !spec.Colour) throw new ArgumentException("no makeup colour '" + id + "'");
            return TextOf(id);
        }

        /// <summary>
        /// The parts to draw (resolveMakeup): the look's, the changes over them, every amount scaled by the strength (colours, places and sizes kept; a finish's
        /// sheen or matte scaled too). Numbers by part id; colours by part id.
        /// </summary>
        public void Resolve(out Dictionary<string, double> numbers, out Dictionary<string, string> colours)
        {
            numbers = new Dictionary<string, double>();
            colours = new Dictionary<string, string>();
            foreach (string id in PartOrder)
            {
                if (Specs[id].Colour) { colours[id] = Colour(id); continue; }
                string name = id.Substring(id.IndexOf('.') + 1);
                bool kept = name == "row" || name == "out" || name == "size" || name == "lift" || name == "reach" || name == "smoke" || name == "wing" || name == "gradient";
                double v = Number(id);
                numbers[id] = kept ? v : Thousandths(v * Strength);
            }
        }

        // ---- JSON ---------------------------------------------------------------------------------------------------------

        /// <summary>The makeup as the web writes it: <c>{"version":1,"look":"none","strength":1,"parts":{}}</c>.</summary>
        public string ToJson()
        {
            var o = new StringBuilder("{\"version\":").Append(Version).Append(",\"look\":").Append(FaceJs.Quote(Look)).Append(",\"strength\":").Append(FaceJs.Write(Strength)).Append(",\"parts\":{");
            for (int i = 0; i < Parts.Count; i++)
            {
                if (i > 0) o.Append(',');
                o.Append(FaceJs.Quote(Parts[i].Key)).Append(':');
                o.Append(Specs[Parts[i].Key].Colour ? FaceJs.Quote(Parts[i].Value) : Parts[i].Value);
            }
            return o.Append("}}").ToString();
        }
    }
}
