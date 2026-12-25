// Slice B2 part 2: the header's records up to the fighter's body, made from the bout through the engine contract: ARENA (hrpl.mjs arenaOf and
// writeHeader's start: the magic, the format's numbers, the recording's title and key, the arena, the place drawn), the WEAPONS and SHIELDS
// tables' entries (hrpl.mjs weaponIndex, shieldIndex, writeWeaponEntry, writeShieldEntry: each entry made from the weapon or shield where the
// encoder first meets it), and FIGHTER (hrpl.mjs fighterInfo and its part of writeHeader: names, colours, radii, the horse's sizes).
// The page's constants these read are held here, typed: skintones.js SKIN_TONES, which the harness carries beside every fight and
// Sim/Tests/Frames compares; hrpl.mjs OPEN_PLAINS and CORNER_COLOURS (hrpl.mjs's own, not exported), which only the ARENA and FIGHTER bytes
// check, where the eight fights reach them (no fight draws a plain's hills: sarhu, the one plain, is a place the viewer draws).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Frames
{
    /// <summary>What createEncoder is given beside the world (its `spec`): the recording's title and key, the place the page draws it in, the stride.</summary>
    public sealed class HrplSpec
    {
        public string Title;
        public string Key;
        /// <summary>The place the spec names, or null (createEncoder's `place = undefined`).</summary>
        public string Place;
        public int Stride = 1;
        /// <summary>The floor the picture is drawn for (m, half its sides), where it is not the world's own: a stage's world has no edge
        /// (Stage.Far), and its game says how much of it there is to see (Host/StageGame.cs). Null in every battle.</summary>
        public double? HalfX, HalfZ;
    }

    /// <summary>A weapon table's entry (hrpl.mjs weaponIndex): its kind, the blade's radius and length (m), its paint (ARGB, 0 none).</summary>
    public sealed class HrplWeaponEntry
    {
        public string Kind;
        public double Radius;
        public double Length;
        public double Colour;
    }

    /// <summary>A shield table's entry (hrpl.mjs shieldIndex): its kind and the paint it takes from his kit's cloth (ARGB, 0 none).</summary>
    public sealed class HrplShieldEntry
    {
        public string Kind;
        public double Paint;
    }

    /// <summary>A feature of the arena drawn by the viewer (hrpl.mjs arenaOf: 0 a hill's dome, 1 a post or a rope, 2 a box).</summary>
    public struct HrplFeature
    {
        public int Kind;
        public double[] P0;
        public double[] P1;
        public double Radius;
        public double Colour;
    }

    /// <summary>The arena as the viewer is given it (hrpl.mjs arenaOf, and createEncoder's place).</summary>
    public sealed class HrplArena
    {
        public double HalfX;
        public double HalfZ;
        public bool Ring;
        public double GroundY;
        public double Ground;
        public double Sky;
        public List<HrplFeature> Features = new List<HrplFeature>();
        public string Place;
    }

    /// <summary>A content record read by its keys, as the JS reads an object (`record?.key`): null where absent.</summary>
    public static class JsRecord
    {
        public static object At(TableRecord record, string key) => record?.Get(key);

        public static TableRecord Record(TableRecord record, string key) => At(record, key) as TableRecord;

        public static string Text(TableRecord record, string key) => At(record, key) as string;

        /// <summary>A number member, or null where it is absent or not a number.</summary>
        public static double? Number(TableRecord record, string key)
        {
            object value = At(record, key);
            if (value is double d) return d;
            if (value is int i) return i;
            return null;
        }

        /// <summary>A member as JS arithmetic reads it: a number as it is, null 0, undefined (absent) NaN.</summary>
        public static double Arithmetic(TableRecord record, string key)
        {
            if (record == null || record.IsUndefined(key)) return double.NaN;
            object value = record.Get(key);
            if (value == null) return 0;
            if (value is double d) return d;
            if (value is int i) return i;
            if (value is bool b) return b ? 1 : 0;
            throw new InvalidOperationException("frames: " + key + " is not a number in arithmetic");
        }
    }

    public static class HrplHeaderRecords
    {
        public const int Version = 12;
        public const double StepHz = 60;
        public const double Quantum = 0.001;

        /// <summary>hrpl.mjs argb: a '#rrggbb' string (either case) or a number made opaque (0xff alpha), anything else 0.</summary>
        public static double Argb(object hex)
        {
            if (hex is string text)
            {
                if (text.Length != 7 || text[0] != '#') return 0;
                uint value = 0;
                for (int i = 1; i < 7; i++)
                {
                    int digit = HexDigit(text[i]);
                    if (digit < 0) return 0;
                    value = value * 16 + (uint)digit;
                }
                return 0xff000000u | value;
            }
            if (hex is double number) return 0xff000000u | (uint)Js.ToInt32(number);
            return 0;
        }

        private static int HexDigit(char c) => c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;

        /// <summary>hrpl.mjs CORNER_COLOURS (red, blue), or null for another side.</summary>
        public static double? CornerColour(string side) => side == "red" ? 0xc8262c : side == "blue" ? 0x2457c5 : (double?)null;

        /// <summary>hrpl.mjs PLACES_DRAWN: the places the viewer draws as the page does.</summary>
        public static bool PlaceDrawn(string place) => place == "ring" || place == "field" || place == "sarhu" || place == "sengoku";

        /// <summary>The place the page draws a bout in, `place ?? world.place ?? (ring ? 'ring' : '')`, before <see cref="PlaceDrawn"/> blanks the header's: the header's and the viewer's (U-WEATHER) one expression.</summary>
        public static string PlaceKeyOf(string specPlace, string floorPlace, bool ring) => specPlace ?? floorPlace ?? (ring ? "ring" : "");

        // ---- ARENA ------------------------------------------------------------------------------------------------------------------------

        /// <summary>hrpl.mjs mulberry: the scenery's seeded random, mulberry32.</summary>
        private sealed class Mulberry
        {
            private uint _a;

            public Mulberry(double seed) { _a = Js.ToUint32(seed); }

            public double Next()
            {
                _a = unchecked(_a + 0x6d2b79f5u);
                uint t = _a;
                t = unchecked((t ^ (t >> 15)) * (t | 1u));
                t ^= unchecked(t + (t ^ (t >> 7)) * (t | 61u));
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }

        /// <summary>hrpl.mjs OPEN_PLAINS (render.js:1121-1146): a plain's ground colour and its far hills (count, radius, height, colour, distance), or null.</summary>
        private static object[] OpenPlain(string place)
        {
            switch (place)
            {
                case "mobei": return new object[] { "#857a5e", 12, new[] { 14.0, 24 }, new[] { 0.12, 0.26 }, 0x6e664e, new[] { 58.0, 54 } };
                case "catalaunian": return new object[] { "#7c8a44", 9, new[] { 16.0, 26 }, new[] { 0.14, 0.3 }, 0x6f8444, new[] { 62.0, 60 } };
                case "sarhu": return new object[] { "#8a7e52", 10, new[] { 16.0, 26 }, new[] { 0.18, 0.36 }, 0x5e6a44, new[] { 62.0, 58 } };
                case "carrhae": return new object[] { "#c2ac84", 7, new[] { 12.0, 20 }, new[] { 0.1, 0.2 }, 0xa8906a, new[] { 70.0, 66 } };
                default: return null;
            }
        }

        private static HrplFeature Feature(int kind, double[] p0, double[] p1, double radius, double colour) => new HrplFeature { Kind = kind, P0 = p0, P1 = p1, Radius = radius, Colour = colour };

        /// <summary>hrpl.mjs arenaOf(world, seed), then createEncoder's place (its features dropped where the viewer draws the place itself).</summary>
        public static HrplArena Arena(IBoutView bout, HrplSpec spec, double seed = 1)
        {
            IArenaView floor = bout.Arena;
            double halfX = spec?.HalfX ?? floor.HalfX, halfZ = spec?.HalfZ ?? floor.HalfZ;
            var arena = new HrplArena { HalfX = halfX, HalfZ = halfZ, Ring = floor.Ring, GroundY = 0, Ground = 0xff8a7e52u, Sky = 0xff9db8d8u };
            List<HrplFeature> features = arena.Features;
            if (arena.Ring)
            {
                // render.js:2380-2430: a canvas box, four corner posts (the corners red, white, blue, white), three ropes a side.
                arena.GroundY = -1.5;
                arena.Ground = 0xff0e1018u;
                arena.Sky = 0xff0b0d14u;
                double half = halfX;
                features.Add(Feature(2, new[] { 0, -0.2, 0 }, new[] { half + 0.3, 0.2, half + 0.3 }, 0, 0xff9aa7b8u));
                features.Add(Feature(2, new[] { 0, -0.95, 0 }, new[] { half + 0.35, 0.55, half + 0.35 }, 0, 0xff171a24u));
                double[][] corners = { new[] { half, half, 0xffd8d8d8u }, new[] { -half, half, 0xff000000u | 0xc8262cu }, new[] { -half, -half, 0xffd8d8d8u }, new[] { half, -half, 0xff000000u | 0x2457c5u } };
                for (int c = 0; c < corners.Length; c++)
                {
                    double x = corners[c][0], z = corners[c][1], colour = corners[c][2];
                    features.Add(Feature(1, new[] { x, 0, z }, new[] { x, 1.45, z }, 0.06, 0xff9ea3adu));
                    features.Add(Feature(2, new[] { x * 0.985, 0.85, z * 0.985 }, new[] { 0.08, 0.525, 0.08 }, 0, colour));
                }
                double[] heights = { 0.42, 0.82, 1.22 };
                for (int h = 0; h < heights.Length; h++)
                {
                    for (int side = 0; side < 4; side++)
                    {
                        double[] a = corners[side], b = corners[(side + 1) % 4];
                        features.Add(Feature(1, new[] { a[0], heights[h], a[1] }, new[] { b[0], heights[h], b[1] }, 0.022, 0xffeeeeeeu));
                    }
                }
            }
            else
            {
                object[] plain = OpenPlain(floor.Place);
                if (plain != null)
                {
                    // render.js OPEN_PLAINS: the ground's base colour, the far hills (domes on a ring round the floor).
                    arena.Ground = Argb(plain[0]);
                    var random = new Mulberry(seed);
                    int count = (int)plain[1];
                    double[] radius = (double[])plain[2], height = (double[])plain[3], distance = (double[])plain[5];
                    double colour = Argb((double)(int)plain[4]);
                    for (int index = 0; index < count; index++)
                    {
                        double angle = (index + random.Next() * 0.6) / count * Math.PI * 2;
                        double r = radius[0] + random.Next() * (radius[1] - radius[0]);
                        double h = (height[0] + random.Next() * (height[1] - height[0])) * r;
                        features.Add(Feature(0, new[] { JsMath.Cos(angle) * (halfX + distance[0]), 0, JsMath.Sin(angle) * (halfZ + distance[1]) }, new[] { 0, h, 0 }, r, colour));
                    }
                }
                else arena.Ground = 0xff6e7a4au;
            }
            // (G8, v5: the place the page draws; `place ?? world.place ?? (ring ? 'ring' : '')`, '' unless the viewer draws it, its features then not recorded)
            string place = PlaceKeyOf(spec.Place, floor.Place, arena.Ring);
            if (!PlaceDrawn(place)) arena.Place = "";
            else
            {
                arena.Place = place;
                arena.Features = new List<HrplFeature>();
            }
            return arena;
        }

        /// <summary>hrpl.mjs writeHeader up to the tables: "HRPL", the version, the step rate, the stride, the frame count, the quantum, the title and key, the arena.</summary>
        public static void WriteArena(HrplWriter out_, HrplSpec spec, double frames, HrplArena arena, int version = Version)
        {
            out_.Latin1("HRPL");
            out_.U16(version);
            out_.U16(0);
            out_.F32(StepHz);
            out_.U16(spec.Stride);
            out_.U32(frames);
            out_.F32(Quantum);
            out_.Str(spec.Title);
            out_.Str(spec.Key);
            out_.F32(arena.HalfX);
            out_.F32(arena.HalfZ);
            out_.U8(arena.Ring ? 1 : 0);
            out_.F32(arena.GroundY);
            out_.U32(arena.Ground);
            out_.U32(arena.Sky);
            out_.U16(arena.Features.Count);
            for (int f = 0; f < arena.Features.Count; f++)
            {
                HrplFeature feature = arena.Features[f];
                out_.U8(feature.Kind);
                for (int i = 0; i < 3; i++) out_.F32(feature.P0[i]);
                for (int i = 0; i < 3; i++) out_.F32(feature.P1[i]);
                out_.F32(feature.Radius);
                out_.U32(feature.Colour);
            }
            out_.Str(arena.Place);
        }

        // ---- WEAPONS, SHIELDS -------------------------------------------------------------------------------------------------------------

        /// <summary>hrpl.mjs writeWeaponEntry.</summary>
        public static void WriteWeaponEntry(HrplWriter out_, HrplWeaponEntry entry)
        {
            out_.Str(entry.Kind);
            out_.F32(entry.Radius);
            out_.F32(entry.Length);
            out_.U32(entry.Colour);
        }

        /// <summary>hrpl.mjs writeShieldEntry.</summary>
        public static void WriteShieldEntry(HrplWriter out_, HrplShieldEntry entry)
        {
            out_.Str(entry.Kind);
            out_.U32(entry.Paint);
        }

        /// <summary>writeHeader's WEAPONS block: the count, each entry (an entry the producer did not make itself is the harness's state: none may be).</summary>
        public static void WriteWeapons(HrplWriter out_, HrplFrameState state)
        {
            out_.U8(state.WeaponEntries.Count);
            foreach (HrplWeaponEntry entry in state.WeaponEntries) WriteWeaponEntry(out_, entry ?? throw new InvalidOperationException("hrpl: a weapon entry not made")); // js-for-of
        }

        /// <summary>writeHeader's SHIELDS block.</summary>
        public static void WriteShields(HrplWriter out_, HrplFrameState state)
        {
            out_.U8(state.ShieldEntries.Count);
            foreach (HrplShieldEntry entry in state.ShieldEntries) WriteShieldEntry(out_, entry ?? throw new InvalidOperationException("hrpl: a shield entry not made")); // js-for-of
        }

        // ---- FIGHTER ----------------------------------------------------------------------------------------------------------------------

        /// <summary>skintones.js SKIN_TONES, in SKIN_LADDER's order (porcelain .. deep).</summary>
        public static string[] SkinLadder() => new[] { "porcelain", "light", "lightTan", "medium", "tan", "deep" };

        public static int SkinTone(string tone)
        {
            switch (tone)
            {
                case "porcelain": return 0xd9c4c2;
                case "light": return 0xe8b796;
                case "lightTan": return 0xcc9a66;
                case "medium": return 0xc58c64;
                case "tan": return 0xa8704a;
                case "deep": return 0x7a4a2e;
                default: return -1;
            }
        }

        /// <summary>skintones.js shadeColor: the two tones either side of a shade blended.</summary>
        public static int ShadeColor(double shade)
        {
            string[] ladder = SkinLadder();
            double at = Js.Min(ladder.Length - 1, Js.Max(0, double.IsNaN(shade) || shade == 0 ? 0 : shade));
            int below = (int)Math.Floor(at);
            int above = (int)Js.Min(ladder.Length - 1, below + 1);
            int a = SkinTone(ladder[below]), b = SkinTone(ladder[above]);
            double t = at - below;
            int hex = 0;
            for (int shift = 16; shift >= 0; shift -= 8)
            {
                double value = (a >> shift) & 255;
                hex = (hex << 8) | Js.ToInt32(Js.Round(value + (((b >> shift) & 255) - value) * t));
            }
            return hex;
        }

        /// <summary>skintones.js lookSkinHex: the look's shade's colour, else its named tone's, else medium's.</summary>
        /// <summary>"#rrggbb" as 0xrrggbb; -1 for anything else (null, a name, a short form).</summary>
        private static int HexRgb(string text)
        {
            if (text == null || text.Length != 7 || text[0] != '#') return -1;
            int v = 0;
            for (int k = 1; k < 7; k++)
            {
                char c = text[k];
                int d = c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;
                if (d < 0) return -1;
                v = (v << 4) | d;
            }
            return v;
        }

        public static int LookSkinHex(TableRecord look)
        {
            // A look's own skin colour first (the primates' look.skinColor, "#rrggbb"): the web drew it and sent the tone's.
            int own = HexRgb(JsRecord.Text(look, "skinColor"));
            if (own >= 0) return own;
            double? shade = JsRecord.Number(look, "skinShade");
            if (shade.HasValue && !double.IsNaN(shade.Value) && !double.IsInfinity(shade.Value)) return ShadeColor(shade.Value);
            int tone = SkinTone(JsRecord.Text(look, "skinTone") ?? "medium");
            return tone >= 0 ? tone : SkinTone("medium");
        }

        /// <summary>hrpl.mjs fighterInfo's part of writeHeader (the FIGHTER block): `horse` the mount he was given when the fight was made, or null.</summary>
        public static void WriteFighter(HrplWriter out_, IBoutView bout, IFighterView man, IMountView horse)
        {
            IRigView rig = man.Rig;
            TableRecord inputs = rig.Inputs;
            TableRecord look = bout.WornBy(man).Look;
            out_.Str(JsRecord.Text(inputs, "name") ?? "fighter " + Js.NumberToString(man.Id));
            out_.Str(JsRecord.Text(inputs, "style") ?? "");
            out_.U8(man.Side == "red" ? 0 : 1);
            out_.U32(0xff000000u | (uint)(CornerColour(man.Side) ?? 0x888888));
            out_.U32(0xff000000u | (uint)LookSkinHex(JsRecord.Record(inputs, "look")));
            out_.U32(Argb(JsRecord.At(JsRecord.Record(look, "top"), "color")));
            out_.U32(Argb(JsRecord.At(JsRecord.Record(look, "bottom"), "color")));
            out_.U32(Argb(JsRecord.At(JsRecord.Record(look, "armor"), "color")));
            out_.U32(Argb(JsRecord.At(JsRecord.Record(look, "head"), "color")));
            double[] radii =
            {
                rig.Length("headRadius"), rig.Segment("trunk").SkinRadius, rig.Segment("lUpperArm").SkinRadius, rig.Segment("lForearm").SkinRadius,
                rig.Segment("lThigh").SkinRadius, rig.Segment("lShank").SkinRadius, man.Radii[P.LHand], man.Radii[P.LFoot], 0.045,
            };
            for (int i = 0; i < radii.Length; i++) out_.F32(radii[i]);
            if (horse == null)
            {
                out_.U8(0);
                return;
            }
            out_.U8(1);
            out_.U32(Argb(horse.Coat));
            out_.F32(horse.Withers);
            out_.U8(horse.BodyParts);
            out_.U8(horse.LegCount);
            for (int part = 0; part < horse.BodyParts; part++) out_.F32(horse.PartRadius(part) * horse.Withers);
        }
    }
}
