using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hacs.Sim.Foundation;

namespace Hacs.Menu.Setup
{
    /// <summary>One slider of the face customiser: the key a made face keeps it under, its range, and its words.</summary>
    public sealed class FaceSlider
    {
        public string Key;
        public double Min, Max, Neutral;
        public Localized Title;
        /// <summary>"shape": the head's proportions; "skin": what the skin's shader paints.</summary>
        public string Group;
    }

    /// <summary>One choice of a swatch row (a colour or a named option): the value kept, the colour it shows (for a colour), its words.</summary>
    public sealed class FaceChoice
    {
        public string Value, Swatch;
        public Localized Title;
    }

    /// <summary>
    /// The player's own face, as the face customiser keeps it: a plain record of what the head the game draws takes from a made face (the fight's
    /// FACE block: Hacs.Game.Frames.HrplFaceRecords.CustomPhotoCast), not the web's forty sculpt sliders. A face of the game's set of 232 (`FaceId`: the
    /// cast, its head and its skin's maps), the three proportions the casting itself varies (`Width`, `EyeRow`, `MouthRow`: -1..1), the five details the skin's
    /// shader paints (`Stubble`, `Freckles`, `Moles`, `Redness`, `Wrinkles`: 0..1), and the colours and styles of the look (skin, hair, eyes, facial hair, hair
    /// style; "" is the face's own). <see cref="ToJson"/> is what a fight is handed (GameEntry.Face) and what the store keeps.
    /// </summary>
    public sealed class CustomFace
    {
        /// <summary>The face a new player starts with (a face of the set the game's British men are cast from).</summary>
        public const string DefaultFaceId = "british-m1";

        public string FaceId = DefaultFaceId;
        public double Width, EyeRow, MouthRow;
        public double Stubble = 0.2, Freckles = 0.05, Moles = 0.005, Redness = 0.15, Wrinkles = 0.1;
        /// <summary>'#rrggbb', or "" for the face's own.</summary>
        public string Skin = "", Hair = "";
        /// <summary>A name of <see cref="EyeColors"/>, or "" (the look's own).</summary>
        public string EyeColor = "";
        /// <summary>A key of <see cref="FacialHairs"/>, or "".</summary>
        public string FacialHair = "";
        /// <summary>A key of <see cref="HairStyles"/>, or "".</summary>
        public string HairStyle = "";
        /// <summary>The web's sculpt (about 40 sliders, ethnicity, makeup: <see cref="FaceSculpt"/>), or null for a face made of the reduced record alone. It rides in the record as the text "sculpt" (the host reads flat records), so a fight, a saved fighter and the store carry it whole.</summary>
        public FaceSculpt Sculpt;

        /// <summary>The sliders, in the order they are shown.</summary>
        public static readonly IReadOnlyList<FaceSlider> Sliders = new[]
        {
            Slider("width", -1, 1, 0, "Face width", "脸宽", "shape"),
            Slider("eyeRow", -1, 1, 0, "Eye height", "眼位高低", "shape"),
            Slider("mouthRow", -1, 1, 0, "Mouth height", "嘴位高低", "shape"),
            Slider("stubble", 0, 1, 0.2, "Stubble", "胡茬", "skin"),
            Slider("freckles", 0, 1, 0.05, "Freckles", "雀斑", "skin"),
            Slider("moles", 0, 0.05, 0.005, "Moles", "痣", "skin"),
            Slider("redness", 0, 1, 0.15, "Ruddiness", "红润", "skin"),
            Slider("wrinkles", 0, 1, 0.1, "Age lines", "皱纹", "skin"),
        };

        private static FaceSlider Slider(string key, double min, double max, double neutral, string en, string zh, string group) =>
            new FaceSlider { Key = key, Min = min, Max = max, Neutral = neutral, Title = new Localized(en, zh), Group = group };

        public static readonly IReadOnlyList<FaceChoice> SkinTones = new[]
        {
            Swatch("", "", "Face's own", "原色"), Swatch("#f1d0bd", "#f1d0bd", "Porcelain", "瓷白"), Swatch("#e3b99b", "#e3b99b", "Light", "白皙"),
            Swatch("#c99a76", "#c99a76", "Light tan", "浅麦色"), Swatch("#a9795a", "#a9795a", "Medium", "中等"), Swatch("#8d5524", "#8d5524", "Tan", "小麦色"),
            Swatch("#6a3f26", "#6a3f26", "Brown", "棕褐"), Swatch("#4a2a1a", "#4a2a1a", "Deep", "深色"),
        };

        public static readonly IReadOnlyList<FaceChoice> HairColors = new[]
        {
            Swatch("", "", "Face's own", "原色"), Swatch("#120d0a", "#120d0a", "Black", "黑"), Swatch("#2a1a10", "#2a1a10", "Dark brown", "深棕"),
            Swatch("#6b4a2a", "#6b4a2a", "Brown", "棕"), Swatch("#c9a25e", "#c9a25e", "Blond", "金"), Swatch("#8a3a1c", "#8a3a1c", "Red", "红"),
            Swatch("#8d8d8d", "#8d8d8d", "Grey", "灰"),
        };

        public static readonly IReadOnlyList<FaceChoice> EyeColors = new[]
        {
            Swatch("", "", "Default", "默认"), Swatch("brown", "#6b3f22", "Brown", "棕"), Swatch("hazel", "#8a6a2c", "Hazel", "榛色"), Swatch("blue", "#2f6fc0", "Blue", "蓝"),
            Swatch("green", "#3f8a52", "Green", "绿"), Swatch("grey", "#7a8a9a", "Grey", "灰"), Swatch("amber", "#c0821c", "Amber", "琥珀"),
        };

        public static readonly IReadOnlyList<FaceChoice> FacialHairs = new[]
        {
            Swatch("", "", "Default", "默认"), Swatch("none", "", "None", "无"), Swatch("mustache", "", "Moustache", "八字胡"), Swatch("handlebar", "", "Handlebar", "翘胡"),
            Swatch("beard", "", "Beard", "络腮胡"), Swatch("longBeard", "", "Long beard", "长须"),
        };

        public static readonly IReadOnlyList<FaceChoice> HairStyles = new[]
        {
            Swatch("", "", "Default", "默认"), Swatch("cleanShort", "", "Clean short", "利落短发"), Swatch("fade", "", "Fade", "渐变"), Swatch("buzz", "", "Buzz", "寸头"),
            Swatch("spiky", "", "Spiky", "刺头"), Swatch("cornrows", "", "Cornrows", "脏辫"), Swatch("midLong", "", "Mid long", "中长发"), Swatch("long", "", "Long", "长发"),
            Swatch("dreads", "", "Dreads", "雷鬼辫"), Swatch("topknot", "", "Topknot", "发髻"), Swatch("sakayaki", "", "Sakayaki", "月代头"), Swatch("bald", "", "Bald", "光头"),
            Swatch("bun", "", "Bun", "盘发"), Swatch("ponytail", "", "Ponytail", "马尾"),
        };

        private static FaceChoice Swatch(string value, string colour, string en, string zh) => new FaceChoice { Value = value, Swatch = colour, Title = new Localized(en, zh) };

        public double Get(string key)
        {
            switch (key)
            {
                case "width": return Width;
                case "eyeRow": return EyeRow;
                case "mouthRow": return MouthRow;
                case "stubble": return Stubble;
                case "freckles": return Freckles;
                case "moles": return Moles;
                case "redness": return Redness;
                case "wrinkles": return Wrinkles;
                default: throw new ArgumentException("no face slider '" + key + "'");
            }
        }

        /// <summary>Sets a slider, held to its range.</summary>
        public void Set(string key, double value)
        {
            FaceSlider slider = Find(key);
            double v = double.IsNaN(value) ? slider.Neutral : Math.Min(slider.Max, Math.Max(slider.Min, value));
            switch (key)
            {
                case "width": Width = v; break;
                case "eyeRow": EyeRow = v; break;
                case "mouthRow": MouthRow = v; break;
                case "stubble": Stubble = v; break;
                case "freckles": Freckles = v; break;
                case "moles": Moles = v; break;
                case "redness": Redness = v; break;
                case "wrinkles": Wrinkles = v; break;
            }
        }

        private static FaceSlider Find(string key)
        {
            foreach (FaceSlider slider in Sliders) if (slider.Key == key) return slider; // js-for-of
            throw new ArgumentException("no face slider '" + key + "'");
        }

        public CustomFace Copy() { var c = (CustomFace)MemberwiseClone(); c.Sculpt = Sculpt?.Copy(); return c; }

        /// <summary>
        /// A face made of a sculpt: the reduced record's face id is the sculpt's photo face, or else its preset's first set's pick for its sex (customFaceId), so the head the
        /// game draws today wears that face while the sculpt rides along for the deformation (the solver) and the paint.
        /// </summary>
        public static CustomFace FromSculpt(FaceSculpt sculpt)
        {
            if (sculpt == null) throw new ArgumentNullException(nameof(sculpt));
            bool female = sculpt.Sex == "female";
            string id = sculpt.Photo != null && FaceBaseTable.SexOfFace(sculpt.Photo) == sculpt.Sex ? sculpt.Photo : FaceBaseTable.PickOf(FaceSculpt.PresetOf(sculpt.Preset).Regions[0], female);
            return new CustomFace { FaceId = id, Sculpt = sculpt.Copy() };
        }

        /// <summary>Every slider back to its neutral (the face, colours and styles as they are).</summary>
        public void ResetSliders() { foreach (FaceSlider slider in Sliders) Set(slider.Key, slider.Neutral); } // js-for-of

        /// <summary>
        /// A face made from a seed, the same each time: a face of the set that stands in <paramref name="faceIds"/> (the manifest's, in its order),
        /// the sliders a little off neutral, a skin, hair, eyes and beard from the choices. A seed with no faces gives the default face.
        /// </summary>
        public static CustomFace Made(int seed, IReadOnlyList<string> faceIds)
        {
            var random = new System.Random(seed);
            var face = new CustomFace();
            if (faceIds != null && faceIds.Count > 0) face.FaceId = faceIds[random.Next(faceIds.Count)];
            foreach (FaceSlider slider in Sliders) // js-for-of
            {
                double span = slider.Max - slider.Min;
                face.Set(slider.Key, slider.Neutral + (random.NextDouble() - 0.5) * span * (slider.Group == "shape" ? 0.9 : 0.4));
            }
            face.Skin = SkinTones[random.Next(SkinTones.Count)].Value;
            face.Hair = HairColors[random.Next(HairColors.Count)].Value;
            face.EyeColor = EyeColors[1 + random.Next(EyeColors.Count - 1)].Value;
            face.FacialHair = FacialHairs[random.Next(FacialHairs.Count)].Value;
            face.HairStyle = HairStyles[random.Next(HairStyles.Count)].Value;
            return face;
        }

        /// <summary>The face as the host reads it (GameFaces): a JSON object, a colour or style left out where it is the face's own.</summary>
        public string ToJson()
        {
            var o = new StringBuilder("{\"faceId\":").Append(Quote(FaceId));
            if (Skin.Length > 0) o.Append(",\"skin\":").Append(Quote(Skin));
            if (Hair.Length > 0) o.Append(",\"hair\":").Append(Quote(Hair));
            if (EyeColor.Length > 0) o.Append(",\"eyeColor\":").Append(Quote(EyeColor));
            if (FacialHair.Length > 0) o.Append(",\"facialHair\":").Append(Quote(FacialHair));
            if (HairStyle.Length > 0) o.Append(",\"hairStyle\":").Append(Quote(HairStyle));
            foreach (FaceSlider slider in Sliders) o.Append(",\"").Append(slider.Key).Append("\":").Append(Get(slider.Key).ToString("R", CultureInfo.InvariantCulture)); // js-for-of
            if (Sculpt != null) o.Append(",\"sculpt\":").Append(Quote(Sculpt.ToJson()));
            return o.Append('}').ToString();
        }

        /// <summary>A face from its JSON (ToJson's): what it lacks is the default's, a slider past its end held to it; null where the text is no object.</summary>
        public static CustomFace FromJson(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            DataNode node;
            try { node = Data.ParseJson(text, "face"); } catch (Exception) { return null; }
            return FromNode(node);
        }

        /// <summary>A face from its object (FromJson's), or null where it is none.</summary>
        public static CustomFace FromNode(DataNode node)
        {
            if (node == null || !node.IsObject) return null;
            var face = new CustomFace();
            if (Text(node, "faceId") is string id && id.Length > 0) face.FaceId = id;
            face.Skin = Colour(Text(node, "skin"));
            face.Hair = Colour(Text(node, "hair"));
            face.EyeColor = Known(EyeColors, Text(node, "eyeColor"));
            face.FacialHair = Known(FacialHairs, Text(node, "facialHair"));
            face.HairStyle = Known(HairStyles, Text(node, "hairStyle"));
            foreach (FaceSlider slider in Sliders) // js-for-of
                if (node.Has(slider.Key) && node[slider.Key].IsNumber) face.Set(slider.Key, node[slider.Key].Number());
            if (node.Has("sculpt"))
            {
                DataNode sculpt = node["sculpt"];
                if (sculpt.IsString) face.Sculpt = FaceSculpt.FromJson(sculpt.Text());
                else if (sculpt.IsObject) face.Sculpt = FaceSculpt.Normalize(sculpt);
            }
            return face;
        }

        private static string Text(DataNode node, string key) => node.Has(key) && node[key].IsString ? node[key].Text() : null;

        private static string Known(IReadOnlyList<FaceChoice> choices, string value)
        {
            foreach (FaceChoice choice in choices) if (choice.Value == value) return value; // js-for-of
            return "";
        }

        /// <summary>'#rrggbb' as it is, anything else "".</summary>
        private static string Colour(string text)
        {
            if (text == null || text.Length != 7 || text[0] != '#') return "";
            for (int i = 1; i < 7; i++)
            {
                char c = text[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return "";
            }
            return text.ToLowerInvariant();
        }

        private static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    /// <summary>
    /// The face kept in Prefs (the game's prefix: a new key, nothing old to copy) as one JSON text with whether it is worn in fights, as
    /// <see cref="SavedSetupStore"/> keeps setups: two delegates (the UI hands PlayerPrefs in, a test a string), so this stays pure.
    /// </summary>
    public sealed class CustomFaceStore
    {
        public const string StorageKey = "anatomical-warfare.face.v1";

        private readonly Func<string> _read;
        private readonly Action<string> _write;

        public CustomFaceStore(Func<string> read, Action<string> write)
        {
            _read = read ?? throw new ArgumentNullException(nameof(read));
            _write = write ?? throw new ArgumentNullException(nameof(write));
        }

        /// <summary>The face kept, or the default one where none is (or the stored text will not read).</summary>
        public CustomFace Load() => Read(out bool _);

        /// <summary>Whether the player wears the face in fights (the "use my face" toggle). Off until it is chosen.</summary>
        public bool Worn { get { Read(out bool worn); return worn; } }

        public bool Keep(CustomFace face, bool worn)
        {
            if (face == null) throw new ArgumentNullException(nameof(face));
            try { _write("{\"worn\":" + (worn ? "true" : "false") + ",\"face\":" + face.ToJson() + "}"); return true; } catch (Exception) { return false; }
        }

        public bool Keep(CustomFace face) => Keep(face, Worn);

        public bool Wear(bool worn) => Keep(Load(), worn);

        /// <summary>The face a fight is handed (GameRequest.FaceJson): the kept face's JSON where it is worn, else null.</summary>
        public string FaceForFight() { CustomFace face = Read(out bool worn); return worn ? face.ToJson() : null; }

        private CustomFace Read(out bool worn)
        {
            worn = false;
            string text = null;
            try { text = _read(); } catch (Exception) { /* an unreadable store is an empty one */ }
            if (string.IsNullOrWhiteSpace(text)) return new CustomFace();
            try
            {
                DataNode node = Data.ParseJson(text, "face store");
                if (!node.IsObject) return new CustomFace();
                worn = node.Has("worn") && node["worn"].IsBool && node["worn"].Bool();
                return node.Has("face") && node["face"].IsObject ? CustomFace.FromNode(node["face"]) ?? new CustomFace() : new CustomFace();
            }
            catch (Exception) { worn = false; return new CustomFace(); }
        }
    }
}
