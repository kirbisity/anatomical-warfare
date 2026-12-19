using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Sim.Foundation;

namespace Hacs.Menu.Setup
{
    /// <summary>One group of sliders as the sidebar shows it.</summary>
    public sealed class SliderGroup
    {
        public string Id;
        public List<SculptSlider> Sliders = new List<SculptSlider>();
    }

    /// <summary>One makeup control of the customiser's Makeup section: a colour, or a number shown on a slider in whole steps over `Span` (the part's own range is these divided by `Per`).</summary>
    public sealed class MakeupControl
    {
        public string Id;
        public bool IsColour;
        public int SpanMin, SpanMax, Per;
    }

    /// <summary>The result of reading a preset file's text: a face, or one of the error words ("empty", "tooLarge", "notJson", "notFace"; the strings are face.error.*).</summary>
    public sealed class FaceParse
    {
        public FaceSculpt Face;
        public string Error;
        public bool Ok => Face != null;
    }

    /// <summary>
    /// The face customiser's own reckoning, apart from its screen (src/faceui/state.js): a slider set or reset, a group reset, the sliders in their groups, a preset file's text
    /// read as a face, and the makeup's controls. Plain data in, plain data out; the screen draws it.
    /// </summary>
    public static class FaceEditor
    {
        /// <summary>A preset file larger than this is not a face: refused before it is parsed.</summary>
        public const int MaxFileBytes = 64 * 1024;

        /// <summary>The Similar Faces grid: how many variations (a 3 by 3 grid) and how far each slider may stray, in slider steps.</summary>
        public const int SimilarCount = 9, SimilarSpread = 36;

        /// <summary>The makeup section's controls (FACE_UI.makeup).</summary>
        public static readonly IReadOnlyList<MakeupControl> MakeupControls = new[]
        {
            new MakeupControl { Id = "lip.colour", IsColour = true },
            new MakeupControl { Id = "shadow.colour", IsColour = true },
            new MakeupControl { Id = "blush.colour", IsColour = true },
            new MakeupControl { Id = "blush.amount", SpanMin = 0, SpanMax = 100, Per = 100 },
            new MakeupControl { Id = "liner.amount", SpanMin = 0, SpanMax = 100, Per = 100 },
            new MakeupControl { Id = "liner.wing", SpanMin = 0, SpanMax = 100, Per = 100 },
            new MakeupControl { Id = "base.finish", SpanMin = -100, SpanMax = 100, Per = 100 },
        };

        /// <summary>A slider's value as the byte it is kept as (sliderByte): false where what was typed is no number (empty text is none).</summary>
        public static bool SliderByte(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) || !FaceJs.Finite(n)) return false;
            value = (int)Math.Max(FaceSculpt.Min, Math.Min(FaceSculpt.Max, FaceJs.Round(n)));
            return true;
        }

        /// <summary>The face with one slider set (the value made a byte); an id the face has not leaves it as it was. (The ethnicity slider here sets the number only; the screen's preset select loads a preset.)</summary>
        public static FaceSculpt WithSlider(FaceSculpt face, string id, double value)
        {
            if (!FaceJs.Finite(value)) return face;
            int held = (int)Math.Max(FaceSculpt.Min, Math.Min(FaceSculpt.Max, FaceJs.Round(value)));
            FaceSculpt next = face.Copy();
            if (next.Sliders.ContainsKey(id ?? "")) next.Sliders[id] = held;
            else if (next.Surface.ContainsKey(id ?? "")) next.Surface[id] = held;
            else return face;
            return next;
        }

        /// <summary>What a slider goes back to: its value in the face's own preset for its sex.</summary>
        public static int BaselineOf(FaceSculpt face, string id)
        {
            int v = FaceSculpt.Default(face.Preset, face.Sex).Get(id);
            return v >= 0 ? v : FaceSculpt.Neutral;
        }

        public static FaceSculpt ResetSlider(FaceSculpt face, string id) => WithSlider(face, id, BaselineOf(face, id));

        /// <summary>Every slider of a group back to the preset's baseline (the preset slider is the select's: left alone).</summary>
        public static FaceSculpt ResetGroup(FaceSculpt face, string group)
        {
            FaceSculpt next = face;
            foreach (SculptSlider s in FaceSculpt.AllSliders)
                if (s.Group == group && s.Kind != "preset") next = WithSlider(next, s.Id, BaselineOf(face, s.Id));
            return next;
        }

        /// <summary>The sliders the sidebar shows by group in <see cref="FaceSculpt.Groups"/>' order; the preset slider (the select's) is left out.</summary>
        public static List<SliderGroup> SlidersByGroup()
        {
            var groups = new List<SliderGroup>();
            foreach (string id in FaceSculpt.Groups)
            {
                var group = new SliderGroup { Id = id };
                foreach (SculptSlider s in FaceSculpt.AllSliders) if (s.Group == id && s.Kind != "preset") group.Sliders.Add(s);
                if (group.Sliders.Count > 0) groups.Add(group);
            }
            return groups;
        }

        /// <summary>
        /// A preset file's text read as a face (parseFaceText): the face, or an error word. A face is an object with a sliders object; whatever it holds besides is the
        /// schema's to settle (every slider clamped into 0..255, what is missing filled from the preset).
        /// </summary>
        public static FaceParse ParseText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new FaceParse { Error = "empty" };
            if (text.Length > MaxFileBytes) return new FaceParse { Error = "tooLarge" };
            DataNode raw;
            try { raw = Data.ParseJson(text, "face"); } catch (Exception) { return new FaceParse { Error = "notJson" }; }
            if (!raw.IsObject || !raw.Has("sliders") || !raw["sliders"].IsObject) return new FaceParse { Error = "notFace" };
            return new FaceParse { Face = FaceSculpt.Normalize(raw) };
        }

        /// <summary>The word key of an error ("face.error.empty" ...), in the string table.</summary>
        public static string ErrorKey(string error) => "face.error." + error;

        /// <summary>A makeup control's value on the slider (a number in the control's steps); a colour has none.</summary>
        public static int MakeupControlValue(FaceSculpt face, MakeupControl control) => (int)FaceJs.Round(face.Makeup.Number(control.Id) * control.Per);

        public static string MakeupControlColour(FaceSculpt face, MakeupControl control) => face.Makeup.Colour(control.Id);

        /// <summary>The face with a control's slider value (in its steps) put on its makeup.</summary>
        public static FaceSculpt WithMakeupControl(FaceSculpt face, MakeupControl control, double steps)
        {
            if (!FaceJs.Finite(steps)) return face;
            FaceSculpt next = face.Copy();
            next.Makeup = face.Makeup.WithPart(control.Id, steps / control.Per);
            return next;
        }

        public static FaceSculpt WithMakeupColour(FaceSculpt face, MakeupControl control, string hex)
        {
            FaceSculpt next = face.Copy();
            next.Makeup = face.Makeup.WithColour(control.Id, hex);
            return next;
        }

        public static FaceSculpt WithMakeupLook(FaceSculpt face, string look) { FaceSculpt n = face.Copy(); n.Makeup = face.Makeup.WithLook(look); return n; }

        public static FaceSculpt WithMakeupStrength(FaceSculpt face, double strength) { FaceSculpt n = face.Copy(); n.Makeup = face.Makeup.WithStrength(strength); return n; }

        /// <summary>The face's makeup back to its look's own parts.</summary>
        public static FaceSculpt ResetMakeup(FaceSculpt face) { FaceSculpt n = face.Copy(); n.Makeup = face.Makeup.ResetParts(); return n; }

        /// <summary>A new face (a preset, a random one, a reset) wearing the makeup of the face it replaces: shape and makeup are chosen apart.</summary>
        public static FaceSculpt KeepMakeup(FaceSculpt next, FaceSculpt from)
        {
            FaceSculpt n = next.Copy();
            n.Makeup = from == null ? new FaceMakeup() : from.Makeup.Copy();
            return n;
        }
    }
}
