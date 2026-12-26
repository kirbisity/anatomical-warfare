// Slice B2-3: HRPL's FACE block (unity/Tools~/facerecord.mjs faceRecords and writeFace): per man the headgear's kind and flags, the face
// morph's inputs, and the photo face he is cast (photoface.js photoFaceFor) with what follows from it, made from the bout through the contract.
//
// The cast depends on the order the page builds the men in and on a generator seeded by each man's name and his place in that order: main.js
// rebuildViews calls resetPhotoCasting, then builds the leads (each side's first man: muster.js leadOf) and then the rest in the fighters'
// order, and every man reached is dealt from photoSeeded(photoHash(name) + photoCastCount * 7919), photoCastCount counting up from 0
// (HrplFaceCasting: the count is the producer's, one a fight, never the world's). A man who wears his own face colour (look.faceColor) is asked like
// any other (the page drew him a stylised head and asked none; the Unity port casts him a photo face and carries the colour as
// HrplFaceRecord.FaceColor, for the viewer to tint the skin with), and one with no origin (an animal's coat, a machine's shell: faceregions.js hasOrigin) is answered null before he is counted. The
// draws, in the source's order: the set, the face, the skin's hue, saturation and lightness, the width, eye row and mouth row, the detail's
// seed, a clean-shaven man's stubble, the freckles (one draw, a second on the first's 0.6), the moles, the redness.
//
// Read from the pack: the faces' manifest (assets/faces/manifest.json, as the page fetches it: PHOTO_FACES.base + manifest.json) through the
// caller's reader, as Tables are read. The source's tables (facecatalog.js, faceregions.js, PHOTO_FACES, the headgear's kinds) are
// HrplFaceTables.g.cs (unity/Tools~/gen-facecast.mjs). The colours are threelite's Color (three.js r128's, the recorder's page), its doubles
// as the source holds them (HrplColor). A made face (BoutEntry.Face, World.MadeFaces: customPhotoCast) is read as the port's plain object (CustomPhotoCast).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Frames
{
    /// <summary>The faces' manifest as the casting reads it (photoface.js loadPhotoFaces): each face by its key, in the file's order, with its set, skin, hair and beard.</summary>
    public sealed class HrplFaceManifest
    {
        /// <summary>The manifest's path in the pack (photoface.js PHOTO_FACES.base + 'manifest.json', the page's assets/faces/).</summary>
        public const string Path = "faces/manifest.json";

        private readonly OrderedMap<string, HrplFaceEntry> _faces = new OrderedMap<string, HrplFaceEntry>();
        private readonly List<string> _keys = new List<string>();

        /// <summary>The manifest read from the pack (`read`: a file's text by its path in the pack, as Tables.Load's reader).</summary>
        public static HrplFaceManifest Read(Func<string, string> read) => From(Data.ParseJson(read(Path), Path));

        public static HrplFaceManifest From(DataNode root)
        {
            var manifest = new HrplFaceManifest();
            foreach (KeyValuePair<string, DataNode> face in root["faces"].Members) // js-for-of
            {
                DataNode entry = face.Value;
                manifest._keys.Add(face.Key);
                manifest._faces[face.Key] = new HrplFaceEntry
                {
                    Set = entry["set"].Text(), Skin = entry["skin"].Text(), Hair = entry["hair"].Text(), Beard = entry.Has("beard") && entry["beard"].IsBool && entry["beard"].Bool(),
                };
            }
            return manifest;
        }

        /// <summary>photoManifest.faces[key], or null.</summary>
        public HrplFaceEntry Of(string key) => key != null && _faces.TryGetValue(key, out HrplFaceEntry entry) ? entry : null;

        /// <summary>facerecord.mjs `faceKeys.indexOf(faceId)`: the face's place in the file.</summary>
        public int IndexOf(string key) => _keys.IndexOf(key);
    }

    /// <summary>A face of the manifest: its set, skin and hair ('#rrggbb'), and whether its photo has a beard.</summary>
    public sealed class HrplFaceEntry
    {
        public string Set;
        public string Skin;
        public string Hair;
        public bool Beard;
    }

    /// <summary>threelite.mjs Color (three.js r128's): r, g, b as doubles, the operations the casting uses.</summary>
    public sealed class HrplColor
    {
        public double R = 1, G = 1, B = 1;

        /// <summary>`new THREE.Color(value)`: a number (setHex) or CSS text ('#rgb', '#rrggbb': setStyle).</summary>
        public static HrplColor Of(object value)
        {
            var colour = new HrplColor();
            value = JsWalk.Plain(value);
            if (value is double d) return colour.SetHex(d);
            if (value is int i) return colour.SetHex(i);
            if (value is string text) return colour.SetStyle(text);
            if (value == null) return colour;
            throw new InvalidOperationException("faces: a colour of " + value.GetType().Name);
        }

        public HrplColor SetHex(double hex)
        {
            int whole = Js.ToInt32(Math.Floor(hex));
            R = ((whole >> 16) & 255) / 255.0;
            G = ((whole >> 8) & 255) / 255.0;
            B = (whole & 255) / 255.0;
            return this;
        }

        /// <summary>A hex digit's value, or -1.</summary>
        private static int Digit(char c) => c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;

        /// <summary>parseInt(text.substr(at, count), 16) of hex digits.</summary>
        private static int Hex(string text, int at, int count)
        {
            int value = 0;
            for (int i = 0; i < count; i++) value = value * 16 + Digit(text[at + i]);
            return value;
        }

        /// <summary>setStyle's '#rgb' and '#rrggbb'; rgb(), hsl() and a colour's name (none in the records' colours) are not ported.</summary>
        public HrplColor SetStyle(string style)
        {
            bool hex = style.Length > 1 && style[0] == '#';
            for (int i = 1; hex && i < style.Length; i++) hex = Digit(style[i]) >= 0;
            if (hex && style.Length == 4)
            {
                // (parseInt(c + c, 16): the digit twice, its value times 17)
                R = Hex(style, 1, 1) * 17 / 255.0;
                G = Hex(style, 2, 1) * 17 / 255.0;
                B = Hex(style, 3, 1) * 17 / 255.0;
                return this;
            }
            if (hex && style.Length == 7)
            {
                R = Hex(style, 1, 2) / 255.0;
                G = Hex(style, 3, 2) / 255.0;
                B = Hex(style, 5, 2) / 255.0;
                return this;
            }
            throw new NotPortedException("unity/Tools~/threelite.mjs Color.setStyle: " + style + " (rgb(), hsl(), a colour's name)");
        }

        /// <summary>getHex: `((r * 255) &lt;&lt; 16) ^ ((g * 255) &lt;&lt; 8) ^ ((b * 255) &lt;&lt; 0)`.</summary>
        public int GetHex() => (Js.ToInt32(R * 255) << 16) ^ (Js.ToInt32(G * 255) << 8) ^ Js.ToInt32(B * 255);

        /// <summary>'#' + getHexString(): `('000000' + getHex().toString(16)).slice(-6)`.</summary>
        public string HexStyle()
        {
            int hex = GetHex();
            // (Number.prototype.toString(16): lower-case digits, a minus sign before a negative's)
            long magnitude = hex < 0 ? -(long)hex : hex;
            string digits = "";
            do
            {
                digits = "0123456789abcdef"[(int)(magnitude % 16)] + digits;
                magnitude /= 16;
            }
            while (magnitude > 0);
            string padded = "000000" + (hex < 0 ? "-" : "") + digits;
            return "#" + padded.Substring(padded.Length - 6);
        }

        /// <summary>getHSL: hue, saturation, lightness.</summary>
        public void GetHsl(out double hue, out double saturation, out double lightness)
        {
            double max = Js.Max(Js.Max(R, G), B);
            double min = Js.Min(Js.Min(R, G), B);
            lightness = (min + max) / 2.0;
            if (min == max)
            {
                hue = 0;
                saturation = 0;
                return;
            }
            double delta = max - min;
            saturation = lightness <= 0.5 ? delta / (max + min) : delta / (2 - max - min);
            hue = double.NaN;
            if (max == R) hue = (G - B) / delta + (G < B ? 6 : 0);
            else if (max == G) hue = (B - R) / delta + 2;
            else if (max == B) hue = (R - G) / delta + 4;
            hue /= 6;
        }

        private static double EuclideanModulo(double n, double m) => ((n % m) + m) % m;

        private static double Hue2Rgb(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1.0 / 6) return p + (q - p) * 6 * t;
            if (t < 1.0 / 2) return q;
            if (t < 2.0 / 3) return p + (q - p) * 6 * (2.0 / 3 - t);
            return p;
        }

        public HrplColor SetHsl(double h, double s, double l)
        {
            h = EuclideanModulo(h, 1);
            s = Js.Max(0, Js.Min(1, s));
            l = Js.Max(0, Js.Min(1, l));
            if (s == 0)
            {
                R = G = B = l;
                return this;
            }
            double p = l <= 0.5 ? l * (1 + s) : l + s - l * s;
            double q = 2 * l - p;
            R = Hue2Rgb(q, p, h + 1.0 / 3);
            G = Hue2Rgb(q, p, h);
            B = Hue2Rgb(q, p, h - 1.0 / 3);
            return this;
        }

        public HrplColor Lerp(HrplColor colour, double alpha)
        {
            R += (colour.R - R) * alpha;
            G += (colour.G - G) * alpha;
            B += (colour.B - B) * alpha;
            return this;
        }
    }

    /// <summary>photoFaceFor's answer (photoface.js): the face dealt, his skin and hair ('#rrggbb'), the jitter, the detail, his age.</summary>
    public sealed class HrplCast
    {
        public string FaceId;
        public string Set;
        public string Sex;
        public HrplFaceEntry Face;
        public string Skin;
        public string Hair;
        /// <summary>width, eyeRow, mouthRow.</summary>
        public double[] Jitter;
        /// <summary>seed, stubble, freckles, moles, redness, wrinkles.</summary>
        public double[] Detail;
        public double Age;
        /// <summary>(HRPL v15, HrplSculpt) A made face's sculpt (the customiser's sliders and makeup, FaceSculpt's JSON as text), or null: drawn only, the viewer shapes and paints the head by it.</summary>
        public string Sculpt;
    }

    /// <summary>photoface.js's casting state: photoCastCount (resetPhotoCasting sets it 0). The producer's, one a fight.</summary>
    public sealed class HrplFaceCasting
    {
        public double Count;
    }

    /// <summary>facerecord.mjs's record of a man: helm { kind, flags }, morph, and his cast (null for none).</summary>
    public sealed class HrplFaceRecord
    {
        public string HelmKind;
        public int HelmFlags;
        public double[] Morph;
        public HrplCast Cast;
        public int Face;
        public double Skin;
        public double Hair;
        public double Paint;
        public string HairStyle;
        public string FacialHair;
        public string HairLength;
        public string HairScalp;
        public double HairStubble;
        /// <summary>look.faceColor (a man's own face colour, the viewer's tint of the cast's skin) as an opaque ARGB, or 0: none (absent: no tint). Not in the page's FACE record (era block, HRPL v13).</summary>
        public double FaceColor;
    }

    public static class HrplFaceRecords
    {
        /// <summary>facerecord.mjs HELM_FLAGS.</summary>
        public const int Closed = 1, HidesHair = 2, ShowsBeard = 4, OpenFace = 8;

        private static object At(TableRecord record, string key) => JsWalk.Plain(JsRecord.At(record, key));

        private static bool Truthy(object value) =>
            value != null && !(value is bool b && !b) && !(value is string s && s.Length == 0) && !(value is double d && (d == 0 || double.IsNaN(d))) && !(value is int i && i == 0);

        private static double? Number(TableRecord record, string key)
        {
            object value = At(record, key);
            if (value is double d) return d;
            if (value is int i) return i;
            return null;
        }

        // ---- faceregions.js, facecatalog.js ----

        /// <summary>facecatalog.js faceIdSex: /-w[1-4]$/ a woman's.</summary>
        public static string FaceIdSex(string faceId)
        {
            string id = faceId ?? "";
            return id.Length >= 3 && id[id.Length - 3] == '-' && id[id.Length - 2] == 'w' && id[id.Length - 1] >= '1' && id[id.Length - 1] <= '4' ? "female" : "male";
        }

        /// <summary>faceregions.js toOrigin: a set's id as it is, an old region's its set, anything else null.</summary>
        public static string ToOrigin(string id) => id != null && HrplFaceTables.SetPlace(id) != null ? id : HrplFaceTables.LegacySet(id);

        /// <summary>faceregions.js hasOrigin: not an animal's or a machine's kit, and not a rigid build.</summary>
        public static bool HasOrigin(TableRecord inputs) =>
            !HrplFaceTables.NonHumanKit(At(JsRecord.Record(inputs, "outfit"), "kind") as string) && !Truthy(At(JsRecord.Record(inputs, "build"), "rigid"));

        /// <summary>facecatalog.js placeDistance: the great-circle distance (rad) of two places ([lat, lon], degrees).</summary>
        public static double PlaceDistance(double[] a, double[] b)
        {
            double lat1 = (a[0] * Math.PI) / 180, lon1 = (a[1] * Math.PI) / 180;
            double lat2 = (b[0] * Math.PI) / 180, lon2 = (b[1] * Math.PI) / 180;
            double cosine = JsMath.Sin(lat1) * JsMath.Sin(lat2) + JsMath.Cos(lat1) * JsMath.Cos(lat2) * JsMath.Cos(lon1 - lon2);
            return JsMath.Acos(Js.Min(1, Js.Max(-1, cosine)));
        }

        /// <summary>faceregions.js regionDistance.</summary>
        private static double RegionDistance(string a, string b) =>
            PlaceDistance(HrplFaceTables.SetPlace(ToOrigin(a)) ?? new double[] { 0, 0 }, HrplFaceTables.SetPlace(ToOrigin(b)) ?? new double[] { 0, 0 });

        /// <summary>faceregions.js nearestRegion: itself (or an old region's set) if available, else the nearest available.</summary>
        public static string NearestRegion(string region, List<string> available)
        {
            string origin = ToOrigin(region) ?? region;
            if (available.Contains(origin)) return origin;
            string best = null;
            for (int i = 0; i < available.Count; i++)
            {
                if (best == null || RegionDistance(origin, available[i]) < RegionDistance(origin, best)) best = available[i];
            }
            return best;
        }

        /// <summary>faceregions.js regionsFor: his own faceRegion (or his look's, or the outfit's), else his kit's, else his skin tone's.</summary>
        public static List<string> RegionsFor(TableRecord inputs, object outfitRegion)
        {
            var named = new List<string>();
            if (!HasOrigin(inputs)) return named;
            object own = At(inputs, "faceRegion") ?? At(JsRecord.Record(inputs, "look"), "faceRegion") ?? outfitRegion;
            if (Truthy(own))
            {
                List<object> items = JsWalk.Items(own);
                if (items == null) items = new List<object> { own };
                for (int i = 0; i < items.Count; i++)
                {
                    // ([own].flat(): one level of arrays opened)
                    List<object> inner = JsWalk.Items(JsWalk.Plain(items[i]));
                    if (inner != null) { for (int k = 0; k < inner.Count; k++) AddOrigin(named, JsWalk.Plain(inner[k])); }
                    else AddOrigin(named, JsWalk.Plain(items[i]));
                }
            }
            if (named.Count > 0) return named;
            string kind = At(JsRecord.Record(inputs, "outfit"), "kind") as string;
            string tone = At(JsRecord.Record(inputs, "look"), "skinTone") as string ?? "medium";
            return new List<string>(HrplFaceTables.KitRegions(kind) ?? HrplFaceTables.ToneRegions(tone) ?? HrplFaceTables.ToneRegions("medium"));
        }

        private static void AddOrigin(List<string> named, object region)
        {
            if (!(region is string id)) throw new NotPortedException("src/faceregions.js regionsFor: a faceRegion that is not a set's name");
            string origin = ToOrigin(id);
            if (Truthy(origin)) named.Add(origin);
        }

        /// <summary>faceregions.js regionTone: the tone a set stands for, medium for one not listed.</summary>
        private static string RegionTone(string region) => HrplFaceTables.RegionTone(ToOrigin(region)) ?? "medium";

        /// <summary>faceregions.js toneRange: the region's tone and TONE_REACH steps either way, lightest first.</summary>
        private static List<string> ToneRange(string region)
        {
            string[] ladder = HrplHeaderRecords.SkinLadder();
            int middle = Array.IndexOf(ladder, RegionTone(region));
            double reach = HrplFaceTables.ToneReachWide(ToOrigin(region)) ?? HrplFaceTables.ToneReachSteps;
            // (Array.prototype.slice(Math.max(0, middle - reach), middle + reach + 1))
            int from = (int)Js.Max(0, middle - reach);
            int to = (int)Js.Min(ladder.Length, middle + reach + 1);
            var range = new List<string>();
            for (int i = from; i < to; i++) range.Add(ladder[i]);
            return range;
        }

        /// <summary>faceregions.js clampTone.</summary>
        private static string ClampTone(string region, string tone)
        {
            string[] ladder = HrplHeaderRecords.SkinLadder();
            List<string> range = ToneRange(region);
            if (range.Contains(tone)) return tone;
            if (Array.IndexOf(ladder, tone) < 0) return RegionTone(region);
            return Array.IndexOf(ladder, tone) < Array.IndexOf(ladder, range[0]) ? range[0] : range[range.Count - 1];
        }

        /// <summary>faceregions.js skinShadeOf: the look's shade within the region's span, else its named tone's (clampTone).</summary>
        private static double SkinShadeOf(string region, TableRecord look)
        {
            string[] ladder = HrplHeaderRecords.SkinLadder();
            List<string> range = ToneRange(region);
            double low = Array.IndexOf(ladder, range[0]), high = Array.IndexOf(ladder, range[range.Count - 1]);
            double? shade = Number(look, "skinShade");
            if (shade.HasValue && !double.IsNaN(shade.Value) && !double.IsInfinity(shade.Value)) return Js.Min(high, Js.Max(low, shade.Value));
            return Array.IndexOf(ladder, ClampTone(region, At(look, "skinTone") as string));
        }

        /// <summary>faceregions.js toneShift: the shades a photo skin is moved from and to, or false to leave it (an origin of his own only).</summary>
        public static bool ToneShift(TableRecord inputs, out double from, out double to)
        {
            from = to = 0;
            TableRecord look = JsRecord.Record(inputs, "look");
            object own = At(look, "faceRegion");
            List<object> list = JsWalk.Items(own);
            if (list != null) own = list.Count > 0 ? JsWalk.Plain(list[0]) : null;
            string origin = ToOrigin(own as string);
            double? shade = Number(look, "skinShade");
            bool finite = shade.HasValue && !double.IsNaN(shade.Value) && !double.IsInfinity(shade.Value);
            if (!Truthy(origin) || (!Truthy(At(look, "skinTone")) && !finite)) return false;
            from = Array.IndexOf(HrplHeaderRecords.SkinLadder(), RegionTone(origin));
            to = SkinShadeOf(origin, look);
            return !(Math.Abs(to - from) < 0.005);
        }

        /// <summary>skintones.js luminance: a colour's relative luminance, 0..1.</summary>
        private static double Luminance(int hex) => 0.2126 * (((hex >> 16) & 255) / 255.0) + 0.7152 * (((hex >> 8) & 255) / 255.0) + 0.0722 * ((hex & 255) / 255.0);

        // ---- photoface.js ----

        /// <summary>photoface.js photoHash: over the name's code points (each its first UTF-16 unit), hash * 31 + unit, from 2166136261.</summary>
        public static uint PhotoHash(string text)
        {
            uint hash = 2166136261u;
            string s = text ?? "";
            for (int i = 0; i < s.Length; i++)
            {
                hash = unchecked(hash * 31u + s[i]);
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) i++;
            }
            return hash;
        }

        /// <summary>photoSetsOf: the sets with faces of a sex in the manifest, in FACE_SETS' order.</summary>
        private static List<string> PhotoSetsOf(HrplFaceManifest manifest, string sex)
        {
            var sets = new List<string>();
            foreach (string set in HrplFaceTables.FaceSets()) if (PhotoFacesOf(manifest, set, sex).Count > 0) sets.Add(set); // js-for-of
            return sets;
        }

        /// <summary>photoFacesOf: a set's faces of a sex that the manifest has.</summary>
        private static List<string> PhotoFacesOf(HrplFaceManifest manifest, string set, string sex)
        {
            var faces = new List<string>();
            string[] listed = (sex == "female" ? HrplFaceTables.SetFacesFemale(set) : HrplFaceTables.SetFacesMale(set)) ?? new string[0];
            for (int i = 0; i < listed.Length; i++) if (manifest.Of(listed[i]) != null) faces.Add(listed[i]);
            return faces;
        }

        /// <summary>
        /// photoface.js photoFaceFor(inputs, outfitRegion) on a copy of his inputs (facerecord.mjs: never one the casting has kept): null for a man
        /// with no origin (not counted); else his place in the casting is taken and his face dealt.
        /// </summary>
        public static HrplCast PhotoFaceFor(HrplFaceManifest manifest, HrplFaceCasting casting, TableRecord inputs, object outfitRegion, OrderedMap<string, JsValue> made = null)
        {
            if (!HasOrigin(inputs)) return null;
            TableRecord look = JsRecord.Record(inputs, "look");
            string sex = At(inputs, "sex") as string == "female" ? "female" : "male";
            if (made != null)
            {
                // (a made face takes its turn in the fight's count, drawing nothing from the casting's stream: the men after it are dealt as they always were)
                casting.Count += 1;
                HrplCast mine = CustomPhotoCast(manifest, inputs, look, made, sex);
                if (mine != null) return mine;
                casting.Count -= 1; // (a made face the manifest cannot wear is no made face: the man is dealt as any other)
            }
            List<string> available = PhotoSetsOf(manifest, sex);
            Rng random = Rng.Seeded(PhotoHash(NameText(At(inputs, "name"))) + casting.Count * 7919);
            casting.Count += 1;
            List<string> regions = RegionsFor(inputs, outfitRegion);
            var sets = new List<string>(regions.Count);
            for (int i = 0; i < regions.Count; i++) sets.Add(NearestRegion(regions[i], available));
            string dealtSet = sets[(int)(Math.Floor(random.Next() * sets.Count) % sets.Count)];
            List<string> faces = PhotoFacesOf(manifest, dealtSet, sex);
            string dealt = faces[(int)(Math.Floor(random.Next() * faces.Count) % faces.Count)];
            // (his own face, look.faceId, if the manifest has it and it is of his sex: the draws made all the same)
            string own = At(look, "faceId") as string;
            string faceId = Truthy(own) && manifest.Of(own) != null && FaceIdSex(own) == sex ? own : dealt;
            HrplFaceEntry face = manifest.Of(faceId);
            string set = face.Set;
            HrplColor skin = HrplColor.Of(face.Skin);
            skin.GetHsl(out double h, out double s, out double l);
            double hue = h + (random.Next() - 0.5) * 2 * HrplFaceTables.VaryWarm * 0.1;
            double saturation = s * (1 + (random.Next() - 0.5) * 2 * HrplFaceTables.VaryWarm);
            double lightness = l * (1 + (random.Next() - 0.5) * 2 * HrplFaceTables.VaryBright);
            skin.SetHsl(hue, saturation, lightness);
            if (ToneShift(inputs, out double shiftFrom, out double shiftTo))
            {
                double ratio = Luminance(HrplHeaderRecords.ShadeColor(shiftTo)) / Luminance(HrplHeaderRecords.ShadeColor(shiftFrom));
                double scale = Js.Min(ratio, 1 / Js.Max(Js.Max(Js.Max(skin.R, skin.G), skin.B), 1e-6));
                skin.R *= scale;
                skin.G *= scale;
                skin.B *= scale;
            }
            double age = Number(inputs, "age") ?? 30;
            double grey = Js.Min(1, Js.Max(0, (age - 42) / 30)) * 0.75;
            HrplColor hair = HrplColor.Of(face.Hair).Lerp(HrplColor.Of(0x9a958e), grey);
            double width = (random.Next() - 0.5) * 2 * HrplFaceTables.VaryWidth;
            double eyeRow = (random.Next() - 0.5) * 2 * HrplFaceTables.VaryEyeRow;
            double mouthRow = (random.Next() - 0.5) * 2 * HrplFaceTables.VaryMouthRow;
            skin.GetHsl(out double _, out double _, out double skinLightness);
            double light = Js.Min(1, Js.Max(0, (skinLightness - 0.45) / 0.25));
            string facialHair = At(look, "facialHair") as string ?? "none";
            double beardy = (HrplFaceTables.Beard(HrplFaceTables.RegionGroup(ToOrigin(set))) ?? 0.5) * (0.6 + 0.4 * Js.Min(1, age / 35));
            double seed = random.Next() * 100;
            double stubble = 0;
            if (sex == "male")
            {
                double grown = facialHair == "none" ? 0.25 + 0.35 * random.Next() : 0.85;
                stubble = Js.Min(1, grown * beardy * (facialHair == "none" ? 1 : 1.4)) * (face.Beard ? HrplFaceTables.BeardStubble : 1);
            }
            double freckleShare = HrplFaceTables.Freckles(set) ?? 0;
            double freckles = freckleShare * light * (random.Next() < 0.6 ? 0.3 + 0.7 * random.Next() : 0);
            double moles = 0.002 + 0.01 * random.Next();
            double redness = light * (0.25 + 0.4 * random.Next());
            double bodyFat = Number(inputs, "bodyFat") ?? 0.15;
            double wrinkles = Js.Min(1, Js.Max(Js.Max(0, (age - 35) / 35), (bodyFat - 0.25) * 1.2));
            return new HrplCast
            {
                FaceId = faceId, Set = set, Sex = sex, Face = face, Skin = skin.HexStyle(), Hair = hair.HexStyle(),
                Jitter = new[] { width, eyeRow, mouthRow }, Detail = new[] { seed, stubble, freckles, moles, redness, wrinkles }, Age = age,
            };
        }

        /// <summary>
        /// A made face's cast (photoface.js customPhotoCast, in the port's own terms: the face is a plain object of the cast's choices, not the web's
        /// 40 sculpt sliders, which the head the port draws has no use for): `faceId` (a face of the manifest, the twin of his sex if it is the other's),
        /// `skin`, `hair` ('#rrggbb', else the face's own, the hair greyed with age), `width`, `eyeRow`, `mouthRow` (-1..1: a share of the jitter the casting
        /// itself ranges over, VaryWidth, VaryEyeRow, VaryMouthRow), and `stubble`, `freckles`, `moles`, `redness`, `wrinkles` (0..1: the shader's detail; a
        /// key left out is what a man of that people and age has). Null where `faceId` is none the manifest has. No draw is made but the detail's seed
        /// (from his name and face, as the web's), so the same face is the same every time.
        /// </summary>
        public static HrplCast CustomPhotoCast(HrplFaceManifest manifest, TableRecord inputs, TableRecord look, OrderedMap<string, JsValue> made, string sex)
        {
            string wanted = CustomText(made, "faceId");
            if (wanted == null || manifest.Of(wanted) == null) return null;
            string faceId = wanted;
            if (FaceIdSex(faceId) != sex)
            {
                if (faceId.Length < 3) return null;
                string twin = faceId.Substring(0, faceId.Length - 3) + (sex == "female" ? "-w" : "-m") + faceId.Substring(faceId.Length - 1);
                if (manifest.Of(twin) == null) return null;
                faceId = twin;
            }
            HrplFaceEntry face = manifest.Of(faceId);
            string set = face.Set;
            HrplColor skin = HrplColor.Of(CustomColor(made, "skin", face.Skin));
            double age = Number(inputs, "age") ?? 30;
            double grey = Js.Min(1, Js.Max(0, (age - 42) / 30)) * 0.75;
            HrplColor hair = made.ContainsKey("hair") && CustomText(made, "hair") != null ? HrplColor.Of(CustomColor(made, "hair", face.Hair)) : HrplColor.Of(face.Hair).Lerp(HrplColor.Of(0x9a958e), grey);
            skin.GetHsl(out double _, out double _, out double skinLightness);
            double light = Js.Min(1, Js.Max(0, (skinLightness - 0.45) / 0.25));
            string facialHair = At(look, "facialHair") as string ?? "none";
            double beardy = (HrplFaceTables.Beard(HrplFaceTables.RegionGroup(ToOrigin(set))) ?? 0.5) * (0.6 + 0.4 * Js.Min(1, age / 35));
            double stubble = sex == "male" ? Js.Min(1, (facialHair == "none" ? 0.4 : 0.85) * beardy * (facialHair == "none" ? 1 : 1.4)) * (face.Beard ? HrplFaceTables.BeardStubble : 1) : 0;
            double bodyFat = Number(inputs, "bodyFat") ?? 0.15;
            double seed = Rng.Seeded(PhotoHash(NameText(At(inputs, "name")) + "|" + faceId)).Next() * 100;
            double[] jitter =
            {
                Unit(made, "width", 0) * HrplFaceTables.VaryWidth, Unit(made, "eyeRow", 0) * HrplFaceTables.VaryEyeRow, Unit(made, "mouthRow", 0) * HrplFaceTables.VaryMouthRow,
            };
            double[] detail =
            {
                seed, sex == "male" ? Share(made, "stubble", stubble) : 0, Share(made, "freckles", (HrplFaceTables.Freckles(set) ?? 0) * light * 0.3),
                Share(made, "moles", 0.005), Share(made, "redness", light * 0.3), Share(made, "wrinkles", Js.Min(1, Js.Max(Js.Max(0, (age - 35) / 35), (bodyFat - 0.25) * 1.2))),
            };
            return new HrplCast { FaceId = faceId, Set = set, Sex = sex, Face = face, Skin = skin.HexStyle(), Hair = hair.HexStyle(), Jitter = jitter, Detail = detail, Age = age, Sculpt = CustomText(made, "sculpt") };
        }

        private static string CustomText(OrderedMap<string, JsValue> made, string key) =>
            made.TryGetValue(key, out JsValue v) && v.Kind == JsKind.String && v.Text.Length > 0 ? v.Text : null;

        /// <summary>A colour of the made face ('#rrggbb' or 'rrggbb') as '#rrggbb', else the face's own.</summary>
        private static string CustomColor(OrderedMap<string, JsValue> made, string key, string fallback)
        {
            string text = CustomText(made, key);
            if (text == null) return fallback;
            string digits = text[0] == '#' ? text.Substring(1) : text;
            if (digits.Length != 6) return fallback;
            for (int i = 0; i < 6; i++)
            {
                char c = digits[i];
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex) return fallback;
            }
            return "#" + digits;
        }

        private static double CustomNumber(OrderedMap<string, JsValue> made, string key, double fallback) =>
            made.TryGetValue(key, out JsValue v) && v.Kind == JsKind.Number && !double.IsNaN(v.Number) && !double.IsInfinity(v.Number) ? v.Number : fallback;

        /// <summary>A -1..1 slider, held there.</summary>
        private static double Unit(OrderedMap<string, JsValue> made, string key, double fallback) => Js.Min(1, Js.Max(-1, CustomNumber(made, key, fallback)));

        /// <summary>A 0..1 detail, held there.</summary>
        private static double Share(OrderedMap<string, JsValue> made, string key, double fallback) => Js.Min(1, Js.Max(0, CustomNumber(made, key, fallback)));

        /// <summary>`String(text ?? '')` of a name (a string, or a number's text).</summary>
        private static string NameText(object name)
        {
            if (name == null) return "";
            if (name is string text) return text;
            if (name is double d) return Js.NumberToString(d);
            if (name is int i) return Js.NumberToString(i);
            throw new NotPortedException("src/photoface.js photoHash of a name that is not text");
        }

        // ---- facerecord.mjs ----

        /// <summary>facerecord.mjs FRAME_CODES[frame] ?? 0.</summary>
        private static double FrameCode(object frame) => frame as string == "small" ? -1 : frame as string == "large" ? 1 : 0;

        /// <summary>facerecord.mjs morphInputs: bmi, smi, bodyFat, exercise, frame, age (facemorph.js :42).</summary>
        public static double[] MorphInputs(IRigView body)
        {
            TableRecord inputs = body.Inputs;
            return new[]
            {
                body.BodyMassKg / JsMath.Pow(body.StatureM, 2), body.MuscleKg / JsMath.Pow(body.StatureM, 2), JsRecord.Arithmetic(inputs, "bodyFat"),
                Number(inputs, "exercise") ?? 0, FrameCode(At(inputs, "frame")), Number(inputs, "age") ?? 30,
            };
        }

        /// <summary>
        /// wardrobe.js dressFor's head (outfitOf(inputs).look.head, none where the kit's head piece is the wearer's choice and not worn:
        /// OUTFITS optionalHead and inputs.accessories), then facerecord.mjs helmOf: its kind and flags.
        /// </summary>
        public static void Helm(Tables t, IWornView worn, TableRecord inputs, out string kind, out int flags)
        {
            TableRecord head = JsRecord.Record(worn.Look, "head");
            string outfitKind = At(JsRecord.Record(inputs, "outfit"), "kind") as string;
            TableRecord spec = outfitKind == null ? null : JsRecord.Record(t.Outfits.Outfits, outfitKind);
            if (spec == null) spec = JsRecord.Record(t.Outfits.Outfits, "boxing");
            object optional = At(spec, "optionalHead");
            if (Truthy(optional))
            {
                List<object> worn_ = JsWalk.Items(At(inputs, "accessories")) ?? new List<object>();
                bool chosen = false;
                for (int i = 0; i < worn_.Count; i++) if (Equals(JsWalk.Plain(worn_[i]), optional)) chosen = true;
                if (!chosen) head = null;
            }
            kind = "";
            flags = 0;
            if (head == null) return;
            kind = At(head, "kind") as string;
            bool openFace = Truthy(At(head, "openFace"));
            bool showsBeard = openFace && !Truthy(At(head, "maskDesign"));
            // (a bascinet without its visor, head.design "open": the men of 1351; his face is seen in it)
            bool closed = HrplFaceTables.ClosedHelm(kind) && At(head, "design") as string != "open";
            flags = (closed ? Closed : 0) | (!HrplFaceTables.ShowsHair(kind) ? HidesHair : 0) | (showsBeard ? ShowsBeard : 0) | (openFace ? OpenFace : 0);
        }

        /// <summary>
        /// facerecord.mjs faceRecords: every man's record, cast in the page's order (the leads first, the rest in the fighters' order: a stable
        /// sort), the casting begun again (resetPhotoCasting).
        /// </summary>
        public static HrplFaceRecord[] Records(Tables t, IBoutView bout, HrplFaceManifest manifest, HrplCrowdKeys keys)
        {
            IReadOnlyList<IFighterView> men = bout.Men;
            var records = new HrplFaceRecord[men.Count];
            List<int?> leads = HrplBody.Leads(bout);
            var order = new List<int>(men.Count);
            for (int i = 0; i < men.Count; i++) if (leads.Contains(men[i].Id)) order.Add(i);
            for (int i = 0; i < men.Count; i++) if (!leads.Contains(men[i].Id)) order.Add(i);
            var casting = new HrplFaceCasting();
            for (int o = 0; o < order.Count; o++)
            {
                int index = order[o];
                IFighterView man = men[index];
                TableRecord inputs = man.Rig.Inputs;
                IWornView worn = bout.WornBy(man);
                TableRecord lookOwn = JsRecord.Record(inputs, "look");
                TableRecord face = JsRecord.Record(worn.Look, "face");
                // (`face ? { ...inputs.look, ...face } : inputs.look ?? {}`: a key of the outfit's face over his own)
                object Look(string key) => (face != null ? At(face, key) : null) ?? At(lookOwn, key);
                Helm(t, worn, inputs, out string helmKind, out int helmFlags);
                var record = new HrplFaceRecord { HelmKind = helmKind, HelmFlags = helmFlags, Morph = MorphInputs(man.Rig) };
                // (outfitOf(inputs).faceRegion: outfits.js outfitOf returns none, so photoFaceFor's default, null)
                // (the page's `look.faceColor ? null : ...` is not kept: Guan Yu is cast a face like any Han man, his colour carried beside it)
                HrplCast cast = PhotoFaceFor(manifest, casting, inputs, null, bout.MadeFaceOf(man));
                if (Look("faceColor") is string faceColor && faceColor.Length > 0) record.FaceColor = Argb(HrplColor.Of(faceColor).GetHex());
                if (cast != null)
                {
                    string hairStyle = keys.HairStyleFor(bout, man, At(worn.Look, "hair") as string);
                    HrplHairShape shape = HrplCrowdKeys.ShapeOf(hairStyle);
                    string facialHair = Look("facialHair") as string;
                    record.Cast = cast;
                    record.Face = manifest.IndexOf(cast.FaceId);
                    record.Skin = Argb(HrplColor.Of(cast.Skin).GetHex());
                    record.Hair = Argb(HrplColor.Of(cast.Hair).GetHex());
                    record.Paint = Argb(HrplColor.Of(Look("hairColor") ?? cast.Hair).GetHex());
                    record.HairStyle = hairStyle;
                    record.FacialHair = facialHair == "stubble" ? "none" : facialHair ?? "none";
                    record.HairLength = shape?.Length ?? "short";
                    record.HairScalp = shape?.Scalp ?? "";
                    record.HairStubble = shape?.Stubble ?? -1;
                }
                records[index] = record;
            }
            return records;
        }

        /// <summary>facerecord.mjs argb: `(0xff000000 | hex) >>> 0`.</summary>
        private static double Argb(int hex) => unchecked((uint)(0xff000000u | (uint)hex));

        /// <summary>facerecord.mjs writeFace.</summary>
        public static void Write(HrplWriter out_, HrplFaceRecord record)
        {
            out_.Str(record.HelmKind);
            out_.U8(record.HelmFlags);
            foreach (double v in record.Morph) out_.F64(v); // js-for-of
            HrplCast c = record.Cast;
            out_.U8(c != null ? 1 : 0);
            if (c == null) return;
            out_.U16(record.Face);
            out_.U32(record.Skin);
            out_.U32(record.Hair);
            out_.U32(record.Paint);
            foreach (double v in c.Jitter) out_.F64(v); // js-for-of
            foreach (double v in c.Detail) out_.F64(v); // js-for-of
            out_.F64(c.Age);
            out_.Str(record.HairStyle);
            out_.Str(record.FacialHair);
            out_.Str(record.HairLength);
            out_.Str(record.HairScalp);
            out_.F64(record.HairStubble);
        }
    }
}
