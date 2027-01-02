using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The Sim's data tables for the dress (outfits.json and what outfitOf reads with it), loaded once from <c>Assets/Hacs/Sim/Data</c>. In a player
    /// build that folder is not there: <see cref="Get"/> then says no, and the hands and feet stay G1's.
    /// </summary>
    public static class DressTables
    {
        private static Tables _tables;
        private static MemoTables _memo;
        private static bool _tried;
        public static string Error;

        private static readonly object LoadLock = new object();

        /// <summary>The tables and their memo, loaded once under a lock (slice T1). The memo is filled by what reads it and is for ONE thread: the main thread's (BodyRenderer.BuildArmourAhead makes every dress there, before its worker tasks start, and the tasks read no Sim table).</summary>
        public static bool Get(out Tables tables, out MemoTables memo)
        {
            lock (LoadLock)
            {
                if (!_tried)
                {
                    try
                    {
                        string dir = Path.Combine(Application.dataPath, "Hacs", "Sim", "Data");
                        _tables = Tables.Load(name => File.ReadAllText(Path.Combine(dir, name)));
                        _memo = new MemoTables();
                    }
                    catch (Exception e)
                    {
                        Error = e.Message;
                        _tables = null;
                    }
                    _tried = true;
                }
                tables = _tables;
                memo = _memo;
                return _tables != null;
            }
        }
    }

    /// <summary>
    /// outfits.js's IOutfitInputs over what the dress record holds of a man (<see cref="DressInputs"/>): his outfit (read by BodyOutfit's own reader from
    /// the record's JSON), sex, faction, height and sidearm.
    /// </summary>
    internal sealed class DressOutfitInputs : IOutfitInputs
    {
        private readonly DressInputs _dress;

        public DressOutfitInputs(DressInputs dress)
        {
            _dress = dress;
            DressValue outfit = dress.Outfit;
            if (!outfit.IsObject) return;
            string json = "{\"version\":1,\"value\":" + DressJson.Write(outfit) + "}";
            Outfit = BodyOutfit.Read(Data.Parse(json, "dress")["value"], new TableLinks());
        }

        public BodyOutfit Outfit { get; set; }
        public string Faction => _dress.Faction.Length == 0 ? null : _dress.Faction;
        public string Sex => _dress.Raw("sex").AsString(null);
        public double? HeightCm => _dress.Raw("heightCm").IsNumber ? _dress.Raw("heightCm").Number : (double?)null;
        public string Sidearm => _dress.Raw("sidearm").AsString(null);
        public JsValue Throwable => JsValue.Undefined;
        public JsValue Pistol => JsValue.Undefined;
        public bool EndlessAmmo => false;
        public JsValue Gloves => JsValue.Undefined;
        public ILoadoutInputs WithOutfitKind(string kind) => throw new NotSupportedException("gearTraits is not part of the drawing");
    }

    /// <summary>A <see cref="DressValue"/> as JSON text, and a Sim table record (a look, a piece of it) as a <see cref="DressValue"/>.</summary>
    public static class DressJson
    {
        public static string Write(DressValue v)
        {
            var text = new StringBuilder();
            Write(text, v);
            return text.ToString();
        }

        private static void Write(StringBuilder s, DressValue v)
        {
            switch (v.Kind)
            {
                case DressKind.Null: s.Append("null"); break;
                case DressKind.False: s.Append("false"); break;
                case DressKind.True: s.Append("true"); break;
                case DressKind.Number: s.Append(v.Number.ToString("R", CultureInfo.InvariantCulture)); break;
                case DressKind.String: Quote(s, v.Text); break;
                case DressKind.Array:
                    s.Append('[');
                    for (int i = 0; i < v.Items.Length; i++) { if (i > 0) s.Append(','); Write(s, v.Items[i]); }
                    s.Append(']');
                    break;
                default:
                    s.Append('{');
                    for (int i = 0; i < v.Items.Length; i++) { if (i > 0) s.Append(','); Quote(s, v.Keys[i]); s.Append(':'); Write(s, v.Items[i]); }
                    s.Append('}');
                    break;
            }
        }

        private static void Quote(StringBuilder s, string text)
        {
            s.Append('"');
            foreach (char c in text)
            {
                if (c == '"' || c == '\\') s.Append('\\').Append(c);
                else if (c < 32) s.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else s.Append(c);
            }
            s.Append('"');
        }

        /// <summary>A table record's value as the dress record has it (keys in the JS's order; a key holding undefined is left out, as JSON.stringify does).</summary>
        public static DressValue Of(object value)
        {
            switch (value)
            {
                case null: return DressValue.Null;
                case bool b: return new DressValue(b ? DressKind.True : DressKind.False);
                case double d: return new DressValue(DressKind.Number) { Number = d };
                case int i: return new DressValue(DressKind.Number) { Number = i };
                case string s: return new DressValue(DressKind.String) { Text = s };
                case TableRecord r:
                {
                    var keys = new List<string>();
                    var items = new List<DressValue>();
                    foreach (string key in r.Keys)
                    {
                        if (r.IsUndefined(key)) continue;
                        keys.Add(key);
                        items.Add(Of(r.Get(key)));
                    }
                    return new DressValue(DressKind.Object) { Keys = keys.ToArray(), Items = items.ToArray() };
                }
                case IEnumerable list:
                {
                    var items = new List<DressValue>();
                    foreach (object item in list) items.Add(Of(item));
                    return new DressValue(DressKind.Array) { Items = items.ToArray() };
                }
                default:
                    // (a nullable number or flag the record holds boxed as its value is already unwrapped by the cases above)
                    if (value is IConvertible) return new DressValue(DressKind.Number) { Number = Convert.ToDouble(value, CultureInfo.InvariantCulture) };
                    return DressValue.Null;
            }
        }

        /// <summary>A copy of an object with <paramref name="key"/> set (in place if it has it, else last), as the JS's `{ ...a, key: value }`.</summary>
        public static DressValue With(DressValue obj, string key, DressValue value)
        {
            var keys = new List<string>(obj.IsObject ? obj.Keys : Array.Empty<string>());
            var items = new List<DressValue>(obj.IsObject ? obj.Items : Array.Empty<DressValue>());
            int at = keys.IndexOf(key);
            if (at >= 0) items[at] = value; else { keys.Add(key); items.Add(value); }
            return new DressValue(DressKind.Object) { Keys = keys.ToArray(), Items = items.ToArray() };
        }

        public static DressValue Object(params (string key, DressValue value)[] entries)
        {
            var keys = new string[entries.Length];
            var items = new DressValue[entries.Length];
            for (int i = 0; i < entries.Length; i++) { keys[i] = entries[i].key; items[i] = entries[i].value; }
            return new DressValue(DressKind.Object) { Keys = keys, Items = items };
        }
    }

    /// <summary>
    /// What a man's hands and feet are made of and wear (the page's wardrobe.js dressFor, handKind, handWear, handBuild and buildFootwear's palette,
    /// as far as hands and feet read them), resolved from his dress record. <see cref="Resolve"/> needs the Sim's tables (<see cref="DressTables"/>)
    /// and returns null without them or for a record it cannot read.
    /// </summary>
    public sealed class HandsFeetDress
    {
        // wardrobe.js HAND_BUILD
        private const double BuildFat = 0.55, BuildFemale = 0.95, BuildLeast = 0.85, BuildMost = 1.3, ReliefBase = 0.85;

        /// <summary>wardrobe.js handKind: 'gloved' (G1's boxing glove), 'tekko', 'tactical', 'gauntlet', 'proximity' or 'bare'.</summary>
        public string HandKind = "bare";
        /// <summary>handform.js HAND_WEAR's name (wardrobe.js handWear).</summary>
        public string Cover = "bare";
        /// <summary>The design's glove colour (`look.gloves`) as a hex number, -1 for none.</summary>
        public int GloveHex = -1;
        /// <summary>wardrobe.js handBuild: the hand's thickness against the reference man's (to 0.05), and the relief of its back.</summary>
        public double Girth = 1, Relief = 1;
        /// <summary>wardrobe.js buildHand: the wrist behind the hand point and the knuckles' face ahead of it (at the builder's size), the size of the hand and foot groups.</summary>
        public double Heel, Face, HandScale = 1, Ground, FootScale = 1;
        public string FeetKind = "bare";
        public Footwear.Design Design = new Footwear.Design();
        public Footwear.Heels Heels;
        public Footwear.Palette Palette;
        /// <summary>The cloth atlas's tile on the upper (wardrobe.js wornMaterial), '' for none.</summary>
        public string Stuff = "";
        /// <summary>roleColors' steel (the armour's colour) as a hex number, and whether the armour is lacquer (lamellar, okegawa: a glossier steel).</summary>
        public int SteelHex, SkinHex;
        /// <summary>A gauntlet's border, where its harness has one of its own (gilt, or filed bright); -1: its steel.</summary>
        public int EdgeHex = -1;
        public bool Lacquer;
        public bool FemaleFeet;

        /// <summary>Whether the hand is drawn from the hand form (not G1's boxing glove).</summary>
        public bool DrawsHands => HandKind != "gloved";

        /// <summary>
        /// Resolve a man's hands and feet. <paramref name="skinHex"/>: his skin (lookSkinHex), <paramref name="cornerHex"/> his side's colour,
        /// <paramref name="body"/> his body (the heel, the foot's ground and the size).
        /// </summary>
        public static HandsFeetDress Resolve(DressInputs dress, BodyRecord body, int skinHex, int cornerHex)
        {
            if (dress == null || body == null || !DressTables.Get(out Tables t, out MemoTables memo)) return null;
            try { return ResolveOf(t, memo, dress, body, skinHex, cornerHex); }
            catch (Exception e)
            {
                DressTables.Error = e.GetType().Name + ": " + e.Message;
                return null;
            }
        }

        private static bool Truthy(DressValue v) => PaintRoles.Truthy(v);

        private static int HexOf(DressValue v, int fallback, int corner)
        {
            if (v.IsNull) return fallback;
            if (v.IsNumber) return (int)v.Number;
            if (v.IsString) return v.Text == "corner" ? corner : new R128Color().SetStyle(v.Text).GetHex();
            return fallback;
        }

        private static HandsFeetDress ResolveOf(Tables t, MemoTables memo, DressInputs dress, BodyRecord body, int skinHex, int cornerHex)
        {
            OutfitWorn worn = Outfits.OutfitOf(t, memo, new DressOutfitInputs(dress));
            OutfitDesign lookT = worn.Look;
            DressValue look = lookT == null ? DressValue.Null : DressJson.Of(lookT);
            bool female = dress.Female;
            DressValue dressV = DressFor(dress, look);
            DressValue feet = dressV.Get("feet"), armor = dressV.Get("armor");

            var r = new HandsFeetDress { SkinHex = skinHex };
            RolePalette colours = PaintRoles.RoleColors(dressV, cornerHex, new R128Color(skinHex));
            r.SteelHex = colours.Get("steel").GetHex();
            string armorKind = armor.Get("kind").AsString("");
            r.Lacquer = armorKind == "lamellar" || armorKind == "okegawa";

            // handKind (wardrobe.js :5140), glovedFists (outfits.js :4543)
            bool gloved = dress.Inputs.Has("gloves") ? dress.Raw("gloves").Kind != DressKind.False : worn.Spec.Fists == "gloved";
            string fists = worn.Spec.Fists, hands = worn.Spec.Hands;
            r.HandKind = gloved ? "gloved" : hands == "tekko" ? "tekko" : fists == "gloved-tactical" ? "tactical" : fists == "gauntlet" ? "gauntlet" : fists == "gloved-proximity" ? "proximity" : "bare";

            // handWear (wardrobe.js :435)
            DressValue glove = look.Get("gloves");
            r.GloveHex = Truthy(glove) ? HexOf(glove, -1, cornerHex) : -1;
            // (a boxing glove is his corner's: render.js gloveMaterial)
            if (gloved) r.GloveHex = cornerHex;
            if (r.HandKind == "gauntlet") r.Cover = Truthy(armor.Get("robot")) ? "steel" : Outfits.GauntletOf(lookT);
            else if (r.HandKind == "tekko" || r.HandKind == "tactical" || r.HandKind == "proximity") r.Cover = r.HandKind;
            else if (r.HandKind == "bare" && Truthy(look.Get("drawnGloves"))) r.Cover = look.Get("drawnGloves").AsString("bare");
            else r.Cover = Truthy(glove) ? "kid" : "bare";

            // handBuild (wardrobe.js :304)
            FrameSpec frame = t.Body.Frames[dress.Raw("frame").AsString("medium")] ?? t.Body.Frames["medium"];
            double fat = dress.Raw("bodyFat").IsNumber ? dress.Raw("bodyFat").Number : 0.16;
            double age = dress.Raw("age").IsNumber ? dress.Raw("age").Number : 30;
            double girth = Math.Sqrt(frame.Bone) * (1 + BuildFat * (fat - 0.16)) * (female ? BuildFemale : 1);
            r.Girth = HandForm.Round(Math.Min(BuildMost, Math.Max(BuildLeast, girth)) * 20) / 20;
            r.Relief = ReliefBase + Share(age, 30, 70, 0.5) + Share(fat, 0.16, 0.06, 0.35);

            // buildHand :358-360 and buildFootwear :500, :506
            r.HandScale = body.HeightM / HandForm.HandStature;
            double wristToFist = body.Base != null ? body.Base.WristToFist : double.NaN;
            r.Heel = HandForm.Round(wristToFist / r.HandScale * 500) / 500;
            r.Face = HandForm.Round(t.Config.World.Fists.Bare.Radius / r.HandScale * 500) / 500;
            r.FootScale = body.HeightM / Footwear.FootStature;
            r.Ground = HandForm.Round(body.Lengths[BodyRecord.Ankle] / r.FootScale * 1000) / 1000;

            // the feet and their palette (buildFootwear :499-507)
            r.FeetKind = feet.Get("kind").AsString("bare");
            r.Design = new Footwear.Design
            {
                Point = feet.Get("point").AsNumber(double.NaN),
                Lames = feet.Get("lames").IsNumber ? (int)feet.Get("lames").Number : -1,
                Rivets = Truthy(feet.Get("rivets")),
                Laced = Truthy(feet.Get("laced")),
                Socks = Truthy(feet.Get("socks")),
            };
            DressValue heels = feet.Get("heels");
            r.Heels = Truthy(heels) ? new Footwear.Heels
            {
                Point = heels.Get("point").AsNumber(0.28),
                Platform = heels.Get("platform").AsNumber(0),
                Pitch = heels.Get("pitch").AsNumber(0),
                Straps = (int)heels.Get("straps").AsNumber(0),
                Round = Truthy(heels.Get("round")),
                Block = Truthy(heels.Get("block")),
            } : null;
            r.Palette = new Footwear.Palette
            {
                Upper = colours.Get("boot").GetHex(),
                Accent = HexOf(feet.Get("accent"), -1, cornerHex),
                Skin = skinHex,
                Gold = colours.Get("gold").GetHex(),
                Trim = HexOf(feet.Get("trim"), -1, cornerHex),
            };
            // (Fable review 1 B #11 converted a tactical boot's dye here, sRGB to linear, as the page took it as linear and a coyote or olive boot went near
            // white in the sun; since D61 every look colour reaches the shader linear through LookColor, so it is not converted here as well)
            r.Stuff = DetailMaps.ClothMaterialOf(DressJson.Object(("feet", DressJson.Object(("kind", new DressValue(DressKind.String) { Text = r.FeetKind })))), "boot", dress.Faction, worn.Kind) ?? "";
            return r;
        }

        /// <summary>A 0xRRGGBB colour read as sRGB and written as the linear value the page's convention draws (so it shows as the colour named).</summary>
        public static int SrgbToLinearHex(int hex)
        {
            if (hex < 0) return hex;
            int Channel(int c) { double x = c / 255.0; x = x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); return (int)Math.Round(x * 255); }
            return (Channel((hex >> 16) & 255) << 16) | (Channel((hex >> 8) & 255) << 8) | Channel(hex & 255);
        }

        /// <summary>
        /// wardrobe.js dressFor :66-93 (what roleColors, the hands and feet and the lofted armour's paint read of it): the outfit's look with the man's
        /// own colours on his top and bottom, his side's tint on the armour and its lace, his feet. <paramref name="look"/>: outfitOf(inputs).look.
        /// </summary>
        internal static DressValue DressFor(DressInputs dress, DressValue look)
        {
            bool female = dress.Female;
            DressValue chosen = dress.Colors;
            DressValue tint = dress.Tint;
            DressValue lookTop = look.Get("top"), lookBottom = look.Get("bottom"), lookArmor = look.Get("armor");
            DressValue top = Truthy(lookTop) && (!Truthy(lookTop.Get("female")) || female)
                ? DressJson.With(lookTop, "color", Nullish(chosen.Get("top"), lookTop.Get("color"))) : DressValue.Null;
            DressValue bottom = Truthy(lookBottom)
                ? DressJson.With(lookBottom, "color", Nullish(chosen.Get("bottom"), lookBottom.Get("color"))) : DressValue.Null;
            DressValue feet = female && Truthy(look.Get("femaleFeet")) ? look.Get("femaleFeet")
                : Truthy(look.Get("feet")) ? look.Get("feet") : DressJson.Object(("kind", new DressValue(DressKind.String) { Text = "bare" }));
            DressValue armor = Truthy(lookArmor) && Truthy(tint)
                ? DressJson.With(DressJson.With(lookArmor, "color", Nullish(tint.Get("armor"), lookArmor.Get("color"))), "lace", Nullish(tint.Get("lace"), lookArmor.Get("lace")))
                : lookArmor;
            return DressJson.Object(("look", look), ("top", top), ("bottom", bottom), ("armor", armor), ("feet", feet));
        }

        private static DressValue Nullish(DressValue a, DressValue b) => a.IsNull ? b : a;

        private static double Share(double value, double from, double to, double most) => most * Math.Min(1, Math.Max(0, (value - from) / (to - from)));
    }
}
