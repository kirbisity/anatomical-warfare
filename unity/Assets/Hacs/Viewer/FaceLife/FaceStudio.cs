using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A face studio (lane 2, faces as drawn): a head built and posed without a replay, for the face contact sheets (Editor/FaceCapture.Sheets) and the
    /// tests. A <see cref="Subject"/> names a reference face, a sex, an age, one of the seven body builds (basebody.js BASE_BODY.family.builds) and his
    /// facial hair; <see cref="Record"/> makes the FACE record the recorder would have written for such a man (photoface.js photoFaceFor's detail, without
    /// its random jitter), and <see cref="Expressions"/> the expressions the game drives, at the strengths the sim's state gives them
    /// (faceexpr.js FACE_EXPRESSION.most and face.js update's rig targets for a photo head).
    /// </summary>
    public static class FaceStudio
    {
        /// <summary>One studio sitter.</summary>
        public sealed class Subject
        {
            public string FaceId, Build = "N", FacialHair = "none", HairLength, Label;
            /// <summary>(lane hair) His hair style (hairmass.js HAIR_SHAPES's keys, <see cref="HairStyles"/>), or null: a woman's long hair, a man's short cut.</summary>
            public string HairStyle;
            public bool Female;
            public double Age = 30;
            /// <summary>The cast's skin and hair (the manifest's for the face: assets/faces/manifest.json).</summary>
            public Color32 Skin = new Color32(0xb3, 0x86, 0x76, 255), Hair = new Color32(0x32, 0x1a, 0x14, 255);
            /// <summary>His look's hair colour (the roster's hairColor, which the game paints the scalp in over the face's own), or null: the face's.</summary>
            public Color32? LookHair;
            /// <summary>(v13) His own face colour (ARGB, 0 none): Guan Yu's red-brown.</summary>
            public uint FaceColor;
        }

        /// <summary>The seven builds' morph inputs (facemorph.js faceMorphWeights: bmi, smi, bodyFat, exercise, frame), E emaciated to F4 the fattest.</summary>
        public static readonly string[] Builds = { "E", "N", "M", "F1", "F2", "F3", "F4" };

        public static double[] BuildInputs(string build, bool female)
        {
            double fat = female ? 0.08 : 0;
            switch (build)
            {
                case "E": return new[] { 15.0, 6.5, 0.05 + fat, 0.2, -1 };
                case "M": return new[] { 27.0, 13.0, 0.1 + fat, 1, 1 };
                case "F1": return new[] { 27.0, 9.5, 0.27 + fat, 0.3, 0 };
                case "F2": return new[] { 33.0, 10.0, 0.35 + fat, 0.2, 0 };
                case "F3": return new[] { 40.0, 10.5, 0.43 + fat, 0.1, 0 };
                case "F4": return new[] { 60.0, 11.0, 0.55 + fat, 0, 0 };
                default: return new[] { female ? 21.5 : 22.5, 9.0, 0.17 + fat, 0.4, 0 };
            }
        }

        /// <summary>faceregions.js REGION_DETAIL.freckles, by set.</summary>
        private static readonly Dictionary<string, double> Freckled = new Dictionary<string, double>
        {
            { "irish", 1 }, { "british", 0.7 }, { "swedish", 0.6 }, { "finnish", 0.6 }, { "dutch", 0.5 }, { "whiteAmerican", 0.5 }, { "german", 0.4 }, { "russian", 0.4 },
            { "french", 0.3 }, { "swiss", 0.3 },
        };

        /// <summary>The FACE record a man of <paramref name="s"/> is drawn from (null when the data has no such face).</summary>
        public static FaceRecord Record(FaceData data, Subject s)
        {
            int index = data.IndexOf(s.FaceId);
            if (index < 0) return null;
            string set = data.FaceSets[index];
            Color skin = s.Skin;
            double lightness = (Math.Max(skin.r, Math.Max(skin.g, skin.b)) + Math.Min(skin.r, Math.Min(skin.g, skin.b))) / 2.0;
            double light = Math.Min(1, Math.Max(0, (lightness - 0.45) / 0.25));
            bool beard = s.FacialHair != "none";
            Freckled.TryGetValue(set, out double freckles);
            var cast = new FaceCast
            {
                Face = index, FaceId = s.FaceId, Skin = s.Skin, Age = s.Age, FacialHair = s.FacialHair,
                HairStyle = s.HairStyle ?? (s.Female ? "long" : "cleanShort"),
            };
            // (lane hair: the style's painted scalp, as the recorder writes it from HAIR_SHAPES)
            HairShape shape = HairStyles.Of(cast.HairStyle);
            cast.HairLength = s.HairLength ?? shape.Length;
            cast.HairScalp = shape.Scalp;
            cast.HairStubble = shape.Stubble;
            // (the hair greys from 42, as photoFaceFor has it)
            double grey = Math.Min(1, Math.Max(0, (s.Age - 42) / 30)) * 0.75;
            Color hair = Color.Lerp(s.Hair, new Color(0x9a / 255f, 0x95 / 255f, 0x8e / 255f), (float)grey);
            cast.Hair = hair;
            // (the scalp's paint is his look's colour, else the cast's: not greyed, as the recorder writes it; the drawn head greys it by age, HeadRenderer.HairAt)
            cast.Paint = s.LookHair ?? s.Hair;
            cast.FaceColor = s.FaceColor;
            double[] build = BuildInputs(s.Build, s.Female);
            int seed = 17;
            foreach (char c in s.FaceId) seed = unchecked(seed * 31 + c);
            cast.Detail[0] = (seed & 0x7fffffff) % 1000 / 10.0;
            cast.Detail[1] = s.Female ? 0 : beard ? 0.85 : 0.35;
            cast.Detail[2] = freckles * light * 0.6;
            cast.Detail[3] = 0.006;
            cast.Detail[4] = light * 0.45;
            cast.Detail[5] = Math.Min(1, Math.Max(0, Math.Max((s.Age - 35) / 35, (build[2] - 0.25) * 1.2)));
            var record = new FaceRecord { HelmKind = "", HelmFlags = 0, Cast = cast };
            for (int k = 0; k < 5; k++) record.Morph[k] = build[k];
            record.Morph[5] = s.Age;
            return record;
        }

        /// <summary>One expression as the game drives a photo head: the ten channel weights (faceexpr.js, capped at FACE_EXPRESSION.most) and the rig's targets (face.js update).</summary>
        public sealed class Pose
        {
            public string Name, Why;
            public readonly double[] Weights = new double[10];
            public double Lid, Mouth, Brow, Flush, Damage;
            /// <summary>The man is out (dead or knocked out): his lids and jaw hang (face.js `out`).</summary>
            public bool Out;
            /// <summary>(v13) The record's side of the last blow (0 none, 1 his left, 2 his right, 3 the front) and how he is out (1 knocked out, 2 dead).</summary>
            public int HeadSide, OutKind;

            public FaceExprFrame Frame()
            {
                var f = new FaceExprFrame { Lid = Lid, Mouth = Mouth, Brow = Brow, Flush = Flush, Damage = Damage, HeadSide = HeadSide, Out = OutKind };
                Array.Copy(Weights, f.Weights, 10);
                return f;
            }
        }

        private static Pose P(string name, string why, double lid = 0, double mouth = 0, double brow = 0, double flush = 0, double damage = 0, params (int Channel, double Weight)[] weights)
        {
            var p = new Pose { Name = name, Why = why, Lid = lid, Mouth = mouth, Brow = brow, Flush = flush, Damage = damage };
            foreach (var w in weights) p.Weights[w.Channel] = w.Weight;
            return p;
        }

        // EXPRESSION_CHANNELS: fury 0, fear 1, shout 2, pain 3, calm 4, frown 5, press 6, smirk 7, jawLeft 8, jawRight 9
        /// <summary>Each expression the code supports, at the strength the game gives it at its height.</summary>
        public static Pose[] Expressions()
        {
            return new[]
            {
                P("neutral", "calm, nothing happening", lid: 0, weights: (4, 1.0)),
                P("fury", "a charge with his blood up: fury at its most 0.6", weights: (0, 0.6)),
                P("fear", "fear at its most 0.55 (his mouth parts)", weights: (1, 0.55)),
                P("shout", "an order bellowed: shout at its most 0.8", weights: (2, 0.8)),
                P("pain", "a blow just taken: pain 0.55, the wince (lid 0.75, mouth 0.9, brow 0.8)", lid: 0.75, mouth: 0.9, brow: 0.8, weights: (3, 0.55)),
                P("pain-wounds", "wounds, no fresh blow: pain 0.33", weights: (3, 0.33)),
                P("effort", "spent: stamina 0, panting (mouth 0.9), flush 0.7", mouth: 0.9, flush: 0.7, weights: (4, 0.6)),
                P("stunned", "stunned: lid 0.45, mouth 0.3, brow -0.6", lid: 0.45, mouth: 0.3, brow: -0.6),
                P("blink", "a blink: lids shut", lid: 1, weights: (4, 1.0)),
                P("frown", "idle micro-expression: frown 0.5", 0, 0, 0, 0, 0, (5, 0.5), (4, 0.5)),
                P("press", "idle micro-expression: lips pressed 0.5", 0, 0, 0, 0, 0, (6, 0.5), (4, 0.5)),
                P("smirk", "idle micro-expression: half smile 0.5", 0, 0, 0, 0, 0, (7, 0.5), (4, 0.5)),
                P("bruised", "head damage 1 (bruise share 0.6)", damage: 1, weights: (4, 1.0)),
                new Pose { Name = "bruised-left", Why = "head damage 1, the last blow on his left (v13 headSide 1)", Damage = 1, HeadSide = 1 },
                new Pose { Name = "bruised-right", Why = "head damage 1, the last blow on his right (v13 headSide 2)", Damage = 1, HeadSide = 2 },
                new Pose { Name = "knocked-out", Why = "v13 out 1: knocked out, lids shut, no expression", Lid = 1, Mouth = 0.15, Damage = 0.6, HeadSide = 2, Out = true, OutKind = 1 },
                new Pose { Name = "dead", Why = "v13 out 2: dead, eyes half open, the jaw slack, no expression", Lid = 1, Mouth = 0.6, Damage = 0.6, HeadSide = 2, Out = true, OutKind = 2 },
            };
        }

        /// <summary>The neutral sheet's sitters: a spread of peoples (the owner's picks, master-sheets/picks.txt), ages and builds.</summary>
        public static Subject[] NeutralSpread()
        {
            // (lane hair: each people in a style of its period (haircustoms.js HAIR_CUSTOMS), so the sheet shows the hair as the game deals it)
            return new[]
            {
                H(S("british-m2", false, 30, "N"), "pageboy"), H(S("british-w3", true, 30, "N"), "long"), H(S("irish-m2", false, 28, "N"), "longWaves"), H(S("spanish-m3", false, 35, "N", "beard"), "cleanShort"),
                H(S("russian-w4", true, 25, "N"), "daenggi"), H(S("afghan-m3", false, 40, "N", "longBeard"), "cleanShort"), H(S("iranian-w4", true, 30, "N"), "braidedUpdo"), H(S("chinese-m2", false, 30, "N"), "topknot"),
                H(S("japanese-w4", true, 28, "N"), "ponytail"), H(S("korean-m4", false, 30, "N"), "sangtuLoose"), H(S("mongolian-m1", false, 35, "M"), "kegul"), H(S("thai-m4", false, 30, "N"), "buzz"),
                H(S("westAfrican-m1", false, 30, "M"), "afro"), H(S("ethiopian-w1", true, 28, "N"), "bun"), H(S("africanAmerican-m4", false, 30, "N"), "fade"), H(S("mexican-w4", true, 30, "N"), "nativeBraids"),
                H(S("graecoRoman-m2", false, 30, "N"), "caesar"), H(Jurchen(S("jurchen-m4", false, 35, "N", "mustache")), "queue"), H(S("preColonialAndean-m3", false, 30, "N"), "pageboy"), H(S("uzbek-w2", true, 30, "N"), "longWaves"),
                // ages on one face
                S("german-m2", false, 20, "N"), S("german-m2", false, 45, "N"), S("german-m2", false, 60, "N", "beard"), H(S("german-m2", false, 75, "N"), "sidePart"),
                // the seven builds on one face
                S("french-m3", false, 30, "E"), S("french-m3", false, 30, "N"), S("french-m3", false, 30, "M"), S("french-m3", false, 30, "F1"),
                S("french-m3", false, 30, "F2"), S("french-m3", false, 30, "F3"), S("french-m3", false, 30, "F4"), H(S("french-w1", true, 30, "F3"), "victorianUpdo"),
                // (lane hair) more of the period styles: the samurai's sakayaki, a Jurchen bannerman, women and men side by side
                H(S("japanese-m2", false, 30, "N"), "sakayaki"), H(Jurchen(S("jurchen-m2", false, 25, "N")), "queue"), H(S("german-w2", true, 45, "N"), "hime"), H(S("mongolian-w2", true, 25, "N"), "nativeBraids"),
                H(S("british-m2", false, 30, "N"), "long"), H(S("british-w3", true, 30, "N"), "pageboy"), H(S("irish-m2", false, 60, "N", "handlebar"), "dreads"), H(S("korean-w1", true, 30, "N"), "bun"),
            };
        }

        /// <summary>(v13) Guan Yu as the roster has him: a Chinese face of 45 with a long beard and black hair, and his red-brown face colour (0 for the untinted control).</summary>
        public static Subject GuanYu(uint faceColor = 0xffb06c48)
        {
            Subject s = S("chinese-m2", false, 45, "M", "longBeard");
            s.LookHair = new Color32(0x12, 0x0d, 0x0a, 255);
            s.FaceColor = faceColor;
            s.Label = "Guan Yu (chinese-m2 45 longBeard)" + (faceColor != 0 ? " face colour #" + (faceColor & 0xffffff).ToString("x6") : " untinted");
            return s;
        }

        private static Subject H(Subject s, string style)
        {
            s.HairStyle = style;
            s.Label += " " + style;
            return s;
        }

        /// <summary>The expression sheet's four sitters.</summary>
        public static Subject[] ExpressionSitters()
        {
            return new[] { S("british-m2", false, 30, "N"), S("westAfrican-m1", false, 30, "N"), S("japanese-w4", true, 28, "N"), S("afghan-m3", false, 40, "N", "beard") };
        }

        /// <summary>
        /// A Jurchen as the roster dresses him: black hair (roster-cards WARRIORS, every Jurchen unit's look hairColor #120d0a). The face's own hair in the web's
        /// manifest (jurchen-m1, m2, m4: #56-#58 grey brown) was measured off the photo's shaved pate; the game paints the look's colour over it.
        /// </summary>
        private static Subject Jurchen(Subject s)
        {
            s.LookHair = new Color32(0x12, 0x0d, 0x0a, 255);
            return s;
        }

        private static Subject S(string id, bool female, double age, string build, string facialHair = "none") =>
            new Subject { FaceId = id, Female = female, Age = age, Build = build, FacialHair = facialHair, Label = id + " age " + age + " build " + build + (facialHair != "none" ? " " + facialHair : "") };
    }
}
