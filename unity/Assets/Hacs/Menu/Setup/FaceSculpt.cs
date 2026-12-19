using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Sim.Foundation;

namespace Hacs.Menu.Setup
{
    /// <summary>One slider of the sculpt customiser (src/facecustom/schema.js FACE_SLIDERS): its key, group, kind and words. 0..255, 128 neutral.</summary>
    public sealed class SculptSlider
    {
        public string Id, Group;
        /// <summary>"preset" (the ethnicity slider: picks a preset), "macro" (age, balance, emphasis), "shape" (one feature) or "surface" (the skin's, kept in <see cref="FaceSculpt.Surface"/>).</summary>
        public string Kind;
        public Localized Title;
        public bool IsSurface => Kind == "surface";
    }

    /// <summary>An ethnicity preset: an ancestral group, the face sets it stands for (the first its own) and its words.</summary>
    public sealed class SculptPreset
    {
        public string Id;
        public Localized Title;
        public string[] Regions;
    }

    /// <summary>
    /// A made face as the web's customiser keeps it (src/facecustom/schema.js): a preset, the photo face it wears (or none), a sex, a slider for each feature
    /// (<see cref="Sliders"/>, 0..255, 128 neutral), a few for the skin's surface, its makeup and, where set by hand, its own mix of the base heads. Its JSON
    /// (<see cref="ToJson"/>, <see cref="FromJson"/>) has the web's shape, so a face copied from the web pastes here and back.
    /// </summary>
    public sealed class FaceSculpt
    {
        public const int Version = 1;
        public const int Min = 0, Max = 255, Neutral = 128;
        public const string DefaultPreset = "mediterranean";

        public string Preset = DefaultPreset;
        /// <summary>One of the 232 faces (a face id), or null.</summary>
        public string Photo;
        /// <summary>"male" or "female".</summary>
        public string Sex = "male";
        /// <summary>The shape sliders by id (all of <see cref="ShapeIds"/>, the ethnicity one set from the preset).</summary>
        public Dictionary<string, int> Sliders = new Dictionary<string, int>();
        /// <summary>The surface sliders by id.</summary>
        public Dictionary<string, int> Surface = new Dictionary<string, int>();
        public FaceMakeup Makeup = new FaceMakeup();
        /// <summary>The face's own mix of the base heads (<see cref="FaceBaseTable.Bases"/> order), or null.</summary>
        public double[] Bases;

        // ---- the sliders ------------------------------------------------------------------------------------------------

        private static SculptSlider S(string id, string group, string en, string zh, string kind = "shape") =>
            new SculptSlider { Id = id, Group = group, Kind = kind, Title = new Localized(en, zh) };

        /// <summary>The sliders, in the order they are shown (the web's FACE_SLIDERS).</summary>
        public static readonly IReadOnlyList<SculptSlider> AllSliders = new[]
        {
            S("ethnicity", "general", "Ethnicity Preset", "族裔预设", "preset"),
            S("age", "general", "Apparent Age", "外貌年龄", "macro"),
            S("gender", "general", "Masculine-Feminine Balance", "阳刚-阴柔", "macro"),
            S("emphasis", "general", "Feature Emphasis", "五官强调", "macro"),
            S("browHeight", "browEyes", "Brow Height", "眉高"),
            S("browInner", "browEyes", "Inner Brow", "眉头"),
            S("browOuter", "browEyes", "Outer Brow", "眉尾"),
            S("eyePosition", "browEyes", "Eye Position", "眼位"),
            S("eyeSize", "browEyes", "Eye Size", "眼睛大小"),
            S("eyeSlant", "browEyes", "Eye Slant", "眼角倾斜"),
            S("eyeSpacing", "browEyes", "Eye Spacing", "眼距"),
            S("bridgeDepth", "nose", "Bridge Depth", "鼻梁高低"),
            S("bridgeLength", "nose", "Bridge Length", "鼻梁长度"),
            S("nosePosition", "nose", "Nose Position", "鼻位"),
            S("noseHeight", "nose", "Nose Height", "鼻长"),
            S("noseProtrusion", "nose", "Nose Protrusion", "鼻尖前突"),
            S("noseSlant", "nose", "Nose Slant", "鼻尖倾斜"),
            S("nostrilWidth", "nose", "Nostril Width", "鼻翼宽度"),
            S("nostrilSize", "nose", "Nostril Size", "鼻孔大小"),
            S("nostrilSlant", "nose", "Nostril Slant", "鼻翼倾斜"),
            S("cheekHeight", "cheeksMouth", "Cheekbone Height", "颧骨高度"),
            S("cheekDepth", "cheeksMouth", "Cheekbone Depth", "颧骨突出"),
            S("cheekWidth", "cheeksMouth", "Cheekbone Width", "颧骨宽度"),
            S("mouthPosition", "cheeksMouth", "Mouth Position", "嘴位"),
            S("mouthWidth", "cheeksMouth", "Mouth Width", "嘴宽"),
            S("mouthProtrusion", "cheeksMouth", "Mouth Protrusion", "嘴部前突"),
            S("mouthSlant", "cheeksMouth", "Mouth Slant", "嘴角倾斜"),
            S("lipThickness", "cheeksMouth", "Lip Thickness", "唇厚"),
            S("lipFullness", "cheeksMouth", "Lip Fullness", "唇丰满度"),
            S("lipSize", "cheeksMouth", "Lip Size", "唇大小"),
            S("jawWidth", "jawChin", "Jaw Width", "下颌宽度"),
            S("jawProtrusion", "jawChin", "Jaw Protrusion", "下颌前突"),
            S("jawContour", "jawChin", "Jaw Contour", "下颌轮廓"),
            S("chinLength", "jawChin", "Chin Length", "下巴长度"),
            S("chinHeight", "jawChin", "Chin Height", "下巴高度"),
            S("chinWidth", "jawChin", "Chin Width", "下巴宽度"),
            S("chinProtrusion", "jawChin", "Chin Protrusion", "下巴前突"),
            S("chinDepth", "jawChin", "Chin Depth", "颏唇沟深度"),
            S("normalStrength", "surface", "Facial Normal Map Strength", "面部法线强度", "surface"),
            S("normalBlend", "surface", "Facial Normal Map Blending", "面部法线混合", "surface"),
            S("skinTone", "surface", "Skin Tone", "肤色", "surface"),
            S("roughness", "surface", "Skin Roughness", "皮肤粗糙度", "surface"),
            S("luster", "surface", "Luster", "光泽", "surface"),
        };

        /// <summary>The groups in the order the sidebar shows them.</summary>
        public static readonly IReadOnlyList<string> Groups = new[] { "general", "browEyes", "nose", "cheeksMouth", "jawChin", "surface" };

        public static readonly IReadOnlyList<string> ShapeIds = Ids(false);
        public static readonly IReadOnlyList<string> SurfaceIds = Ids(true);

        private static IReadOnlyList<string> Ids(bool surface)
        {
            var ids = new List<string>();
            foreach (SculptSlider s in AllSliders) if (s.IsSurface == surface) ids.Add(s.Id);
            return ids;
        }

        public static SculptSlider SliderOf(string id)
        {
            foreach (SculptSlider s in AllSliders) if (s.Id == id) return s;
            return null;
        }

        /// <summary>A slider's value as the byte it is kept as: whole, within 0..255, a value that is no number the neutral (faceClampSlider).</summary>
        public static int Clamp(double value) => double.IsNaN(value) || double.IsInfinity(value) ? Neutral : (int)Math.Min(Max, Math.Max(Min, FaceJs.Round(value)));

        /// <summary>A slider's departure from neutral as a share: -1 at 0, 0 at 128, +1 at 255 (sliderOffset).</summary>
        public static double Offset(double value) => (value - Neutral) / (Neutral - Min);

        // ---- the presets ------------------------------------------------------------------------------------------------

        private static SculptPreset P(string id, string en, string zh, params string[] regions) => new SculptPreset { Id = id, Title = new Localized(en, zh), Regions = regions };

        /// <summary>The presets in the ethnicity slider's order, west to east and north to south.</summary>
        public static readonly IReadOnlyList<SculptPreset> Presets = new[]
        {
            P("northEuropean", "Northern European", "北欧", "british", "swedish", "dutch", "irish", "finnish", "whiteAmerican"),
            P("centralEuropean", "Central & Eastern European", "中东欧", "german", "russian", "swiss", "french"),
            P("mediterranean", "Mediterranean", "地中海", "graecoRoman", "spanish"),
            P("westAsian", "West Asian", "西亚", "iranian", "afghan"),
            P("southAsian", "South Asian", "南亚", "afghan", "iranian"),
            P("centralAsian", "Central Asian", "中亚", "uzbek", "mongolian"),
            P("eastAsian", "East Asian", "东亚", "chinese", "korean", "japanese", "jurchen"),
            P("southeastAsian", "Southeast Asian", "东南亚", "thai", "filipino"),
            P("pacific", "Pacific Islander", "太平洋岛民", "filipino", "thai"),
            P("eastAfrican", "East African", "东非", "ethiopian", "westAfrican"),
            P("westAfrican", "West & Southern African", "西非与南非", "westAfrican", "blackSouthAfrican", "africanAmerican"),
            P("indigenousAmerican", "Indigenous American", "美洲原住民", "preColonialAndean", "mexican"),
            P("latinAmerican", "Caribbean & Latin American", "加勒比与拉丁美洲", "puertoRican", "mexican"),
        };

        /// <summary>The second set's share of a preset's head's shares of the bases (FACE_PRESET.blend).</summary>
        public const double PresetBlend = 0.3;

        public static SculptPreset PresetOf(string id)
        {
            foreach (SculptPreset p in Presets) if (p.Id == id) return p;
            return null;
        }

        private static int PresetIndex(string id)
        {
            for (int i = 0; i < Presets.Count; i++) if (Presets[i].Id == id) return i;
            return -1;
        }

        /// <summary>The preset a value of the ethnicity slider picks: the range cut into equal bands, one a preset.</summary>
        public static string PresetForSlider(double value)
        {
            double share = Clamp(value) / (double)(Max + 1);
            int at = Math.Min(Presets.Count - 1, (int)Math.Floor(share * Presets.Count));
            return Presets[at].Id;
        }

        /// <summary>The ethnicity slider's value for a preset: the middle of its band.</summary>
        public static int SliderForPreset(string presetId) => (int)FaceJs.Round((Math.Max(0, PresetIndex(presetId)) + 0.5) / Presets.Count * (Max + 1));

        /// <summary>The preset a face set belongs to (the first that names it first, else the first that names it at all).</summary>
        public static string PresetForSet(string setId)
        {
            foreach (SculptPreset p in Presets) if (p.Regions[0] == setId) return p.Id;
            foreach (SculptPreset p in Presets) if (Array.IndexOf(p.Regions, setId) >= 0) return p.Id;
            return DefaultPreset;
        }

        // ---- making a face ----------------------------------------------------------------------------------------------

        /// <summary>A preset's own face for a sex: every slider at neutral (the ethnicity one its preset's), its surface neutral.</summary>
        public static FaceSculpt Default(string presetId = DefaultPreset, string sex = "male")
        {
            string id = PresetOf(presetId) != null ? presetId : DefaultPreset;
            var face = new FaceSculpt { Preset = id, Sex = sex == "female" ? "female" : "male" };
            foreach (string name in ShapeIds) face.Sliders[name] = Neutral;
            face.Sliders["ethnicity"] = SliderForPreset(id);
            foreach (string name in SurfaceIds) face.Surface[name] = Neutral;
            return face;
        }

        public FaceSculpt Copy()
        {
            var c = (FaceSculpt)MemberwiseClone();
            c.Sliders = new Dictionary<string, int>(Sliders);
            c.Surface = new Dictionary<string, int>(Surface);
            c.Makeup = Makeup.Copy();
            c.Bases = Bases == null ? null : (double[])Bases.Clone();
            return c;
        }

        /// <summary>A slider's value on the face, wherever it is kept (-1 for an id that is none).</summary>
        public int Get(string id)
        {
            if (Surface.TryGetValue(id ?? "", out int s)) return s;
            return Sliders.TryGetValue(id ?? "", out int v) ? v : -1;
        }

        /// <summary>The face with one slider set (a new face). The ethnicity slider loads its preset: the own face and surface (no photo), the sex and makeup kept (setSlider).</summary>
        public FaceSculpt With(string id, double value)
        {
            if (id == "ethnicity")
            {
                FaceSculpt next = Default(PresetForSlider(value), Sex);
                next.Makeup = Makeup.Copy();
                return next;
            }
            FaceSculpt c = Copy();
            if (c.Surface.ContainsKey(id ?? "")) c.Surface[id] = Clamp(value);
            else if (c.Sliders.ContainsKey(id ?? "")) c.Sliders[id] = Clamp(value);
            return c;
        }

        /// <summary>The face wearing one of the photo faces (setPhotoFace): its preset that face's set's where its own does not name the set; the sliders stay.</summary>
        public FaceSculpt WithPhoto(string faceId)
        {
            FaceSculpt c = Copy();
            string set = FaceBaseTable.SetOf(faceId);
            if (set == null) { c.Photo = null; return c; }
            if (Array.IndexOf(PresetOf(c.Preset).Regions, set) < 0)
            {
                c.Preset = PresetForSet(set);
                c.Sliders["ethnicity"] = SliderForPreset(c.Preset);
            }
            c.Photo = faceId;
            return c;
        }

        /// <summary>A new preset or sex: the preset's baseline for that sex, the makeup kept (a preset is a starting face, not a filter).</summary>
        public FaceSculpt WithPreset(string presetId, string sex)
        {
            FaceSculpt next = Default(presetId, sex);
            next.Makeup = Makeup.Copy();
            return next;
        }

        // ---- the head's mix of the bases --------------------------------------------------------------------------------

        /// <summary>A preset's shares of the base heads for a sex: its first set's, with <see cref="PresetBlend"/> of its second's (presetBaseWeights).</summary>
        public static double[] PresetBaseWeights(string presetId, string sex)
        {
            SculptPreset p = PresetOf(presetId) ?? PresetOf(DefaultPreset);
            return FaceBaseTable.RegionWeights(p.Regions, sex == "female", PresetBlend);
        }

        /// <summary>This face's shares of the base heads: its own if it has them; else its photo face's set's; else its preset's (faceBaseWeights).</summary>
        public double[] BaseWeights()
        {
            if (Bases != null) return FaceBaseTable.Whole(Bases);
            string set = FaceBaseTable.SetOf(Photo);
            return set != null ? FaceBaseTable.WeightsFor(set, Sex == "female") : PresetBaseWeights(Preset, Sex);
        }

        // ---- reading and writing ---------------------------------------------------------------------------------------

        /// <summary>
        /// A clean face from whatever was saved or handed in (normalizeFace): every slider present, whole and within 0..255, the preset one there is (a named
        /// preset wins over the ethnicity slider), its makeup clean, unknown fields dropped; a slider missing is neutral. A face with no `sliders` object is
        /// still read (the web's normalize does; <see cref="Parse"/> is the strict reader).
        /// </summary>
        public static FaceSculpt Normalize(DataNode source)
        {
            if (source == null || !source.IsObject) return Default();
            DataNode given = source.Has("sliders") && source["sliders"].IsObject ? source["sliders"] : null;
            string preset = source.Has("preset") && source["preset"].IsString ? source["preset"].Text() : null;
            string id = PresetOf(preset) != null ? preset : given != null && given.Has("ethnicity") ? PresetForSlider(FaceJs.Number(given["ethnicity"])) : DefaultPreset;
            string sex = source.Has("sex") && source["sex"].IsString && source["sex"].Text() == "female" ? "female" : "male";
            FaceSculpt face = Default(id, sex);
            if (source.Has("photo") && source["photo"].IsString && FaceBaseTable.SetOf(source["photo"].Text()) != null) face.Photo = source["photo"].Text();
            if (given != null)
                foreach (string name in ShapeIds)
                    if (name != "ethnicity" && given.Has(name)) face.Sliders[name] = Clamp(FaceJs.Number(given[name]));
            if (source.Has("surface") && source["surface"].IsObject)
                foreach (string name in SurfaceIds)
                    if (source["surface"].Has(name)) face.Surface[name] = Clamp(FaceJs.Number(source["surface"][name]));
            face.Makeup = source.Has("makeup") ? FaceMakeup.Normalize(source["makeup"]) : new FaceMakeup();
            if (source.Has("bases") && source["bases"].IsObject)
            {
                var own = new double[FaceBaseTable.Bases.Count];
                bool any = false;
                for (int i = 0; i < own.Length; i++)
                {
                    string key = FaceBaseTable.Bases[i];
                    double n = source["bases"].Has(key) ? FaceJs.Number(source["bases"][key]) : 0;
                    own[i] = FaceJs.Finite(n) && n > 0 ? n : 0;
                    any |= own[i] > 0;
                }
                if (any) face.Bases = own;
            }
            return face;
        }

        /// <summary>The face as text, in the web's shape and key order (faceToJSON).</summary>
        public string ToJson()
        {
            var o = new StringBuilder("{\"version\":").Append(Version);
            o.Append(",\"preset\":").Append(FaceJs.Quote(Preset));
            o.Append(",\"photo\":").Append(Photo == null ? "null" : FaceJs.Quote(Photo));
            o.Append(",\"sex\":").Append(FaceJs.Quote(Sex));
            o.Append(",\"sliders\":{");
            AppendSliders(o, ShapeIds, Sliders);
            o.Append("},\"surface\":{");
            AppendSliders(o, SurfaceIds, Surface);
            o.Append("},\"makeup\":").Append(Makeup.ToJson());
            if (Bases != null)
            {
                o.Append(",\"bases\":{");
                bool first = true;
                for (int i = 0; i < Bases.Length; i++)
                {
                    if (!(Bases[i] > 0)) continue;
                    if (!first) o.Append(',');
                    first = false;
                    o.Append(FaceJs.Quote(FaceBaseTable.Bases[i])).Append(':').Append(FaceJs.Write(Bases[i]));
                }
                o.Append('}');
            }
            return o.Append('}').ToString();
        }

        private static void AppendSliders(StringBuilder o, IReadOnlyList<string> ids, Dictionary<string, int> values)
        {
            for (int i = 0; i < ids.Count; i++)
            {
                if (i > 0) o.Append(',');
                o.Append(FaceJs.Quote(ids[i])).Append(':').Append(values[ids[i]]);
            }
        }

        /// <summary>A face from its text (faceFromJSON): a clean face whatever the text held; the default face for text that is not JSON.</summary>
        public static FaceSculpt FromJson(string text)
        {
            try { return Normalize(Data.ParseJson(text, "face")); } catch (Exception) { return Default(); }
        }

        /// <summary>A face's slider values as the shader takes them (surfaceValues): strength, blend (-1..1), tone (a brightness factor), roughness, luster.</summary>
        public void SurfaceValues(out double strength, out double blend, out double tone, out double roughness, out double luster)
        {
            double Share(string id) => (Surface.TryGetValue(id, out int v) ? v : Neutral) / (double)Neutral;
            strength = Math.Pow(Share("normalStrength"), 2);
            blend = Offset(Surface.TryGetValue("normalBlend", out int b) ? b : Neutral);
            tone = Math.Pow(2, -1.5 * Offset(Surface.TryGetValue("skinTone", out int t) ? t : Neutral));
            roughness = Share("roughness");
            luster = Math.Pow(Share("luster"), 2);
        }

        // ---- random and similar ----------------------------------------------------------------------------------------

        private const int RandomSpread = 40, RandomMacro = 18, RandomSurface = 14;

        private static double Triangle(Func<double> rng) => rng() - rng();

        /// <summary>
        /// A random face (randomFace): a preset and a sex (given, else drawn), its sliders strayed from the preset's own face by up to `spread` steps (the macros
        /// and the surface by less). <paramref name="rng"/> gives 0..1.
        /// </summary>
        public static FaceSculpt Random(Func<double> rng, string preset = null, string sex = null, int spread = RandomSpread)
        {
            string id = PresetOf(preset) != null ? preset : Presets[Math.Min(Presets.Count - 1, (int)Math.Floor(rng() * Presets.Count))].Id;
            string drawn = sex != null ? (sex == "female" ? "female" : "male") : rng() < 0.5 ? "female" : "male";
            return Strayed(Default(id, drawn), spread, Math.Min(spread, RandomMacro), Math.Min(spread, RandomSurface), rng);
        }

        private static FaceSculpt Strayed(FaceSculpt face, int shape, int macro, int surface, Func<double> rng)
        {
            FaceSculpt o = face.Copy();
            foreach (SculptSlider entry in AllSliders)
            {
                if (entry.Kind == "preset") continue;
                int most = entry.Kind == "shape" ? shape : entry.Kind == "macro" ? macro : surface;
                int moved = Clamp(o.Get(entry.Id) + Triangle(rng) * most);
                if (entry.IsSurface) o.Surface[entry.Id] = moved; else o.Sliders[entry.Id] = moved;
            }
            return o;
        }

        /// <summary>`n` faces near this one (similarFaces): the same preset and sex, no slider further than `spread` steps from it.</summary>
        public List<FaceSculpt> Similar(Func<double> rng, int n = 9, int spread = 12)
        {
            var list = new List<FaceSculpt>();
            for (int i = 0; i < n; i++) list.Add(Strayed(this, spread, spread, spread, rng));
            return list;
        }

        /// <summary>A key for the face's shape (faceShapeKey): two faces alike in it have the same head.</summary>
        public string ShapeKey()
        {
            var o = new StringBuilder().Append(Preset).Append('|').Append(Photo ?? "").Append('|').Append(Sex).Append('|');
            for (int i = 0; i < ShapeIds.Count; i++) o.Append(i > 0 ? "," : "").Append(Sliders[ShapeIds[i]]);
            o.Append('|');
            if (Bases != null) for (int i = 0; i < Bases.Length; i++) o.Append(i > 0 ? "," : "").Append(FaceJs.Write(Bases[i]));
            return o.ToString();
        }
    }
}
