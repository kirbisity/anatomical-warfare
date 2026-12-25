// src/armythemes.js (slice B6a), line for line: which themes a battle's sides wear (:432 battleThemes, :297 sameLook, :283 hslOf, :261
// rgbOf) and each man dressed in his side's (:352 themeFor, :375 themedMan, :409 themedSides; :266 hexOf, :272 shadeOf, :310 lacquered,
// :316 hashOf, :339 valueAt). The data is the module's own (ArmyThemesTables, gen-armythemes.mjs); outfitOf is the engine's (Gear/Outfits).
using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed class ArmyThemes
    {
        private readonly Tables _t;
        private readonly DataNode _d;
        // outfits.js outfitOf's memo (the source's module memo: what it gives is the same whatever it holds).
        private readonly MemoTables _memo = new MemoTables();
        private readonly TableLinks NoLinks = new TableLinks();

        /// <summary>ARMY_THEMES' crests and badges as the Tables hold them (HacsPack.ArmyThemesOf): a themed man wears the theme's own.</summary>
        private readonly OrderedMap<string, ArmyThemeObjects> _own;

        /// <summary>The armies' flags (tables/armyflags.json).</summary>
        public readonly ArmyFlags Flags;

        public ArmyThemes(Tables t, ArmyThemesTables tables)
        {
            _t = t;
            _d = tables.Tables;
            _own = HacsPack.ArmyThemesOf(t, tables);
            Flags = ArmyFlags.Load();
        }

        private const string HexDigits = "0123456789abcdef";

        /// <summary>armythemes.js:266 hexOf([r, g, b]).</summary>
        private static string HexOf(double[] rgb)
        {
            var text = new char[7];
            text[0] = '#';
            for (int i = 0; i < 3; i++)
            {
                // `.toString(16).padStart(2, '0')` of a whole channel 0-255.
                int channel = (int)Js.Max(0, Js.Min(255, Js.Round(rgb[i])));
                text[1 + i * 2] = HexDigits[channel >> 4];
                text[2 + i * 2] = HexDigits[channel & 15];
            }
            return new string(text);
        }

        /// <summary>armythemes.js:272 shadeOf(hex, amount): toward white (amount &gt; 0) or black, by |amount|.</summary>
        public static string ShadeOf(string hex, double amount)
        {
            double target = amount > 0 ? 255 : 0;
            double[] rgb = RgbOf(hex);
            for (int i = 0; i < 3; i++) rgb[i] = rgb[i] + (target - rgb[i]) * Math.Abs(amount);
            return HexOf(rgb);
        }

        /// <summary>armythemes.js:310 lacquered(hex): a colour lacquer would be laid on (not a pale, near-grey metal).</summary>
        private static bool Lacquered(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return false;
            var hsl = HslOf(hex);
            return !(hsl.Sat < 0.18 && hsl.Light > 0.2);
        }

        /// <summary>armythemes.js:316 hashOf(text): FNV-1a over the UTF-16 code units (Math.imul), `>>> 0`.</summary>
        private static uint HashOf(string text)
        {
            uint hash = 2166136261;
            for (int index = 0; index < text.Length; index += 1) hash = unchecked((hash ^ text[index]) * 16777619u);
            return hash;
        }

        /// <summary>armythemes.js:339 valueAt(object, path): a dotted path's value through a record's keys (null where it leads nowhere).</summary>
        private static object ValueAt(object at, string path)
        {
            string[] keys = path.Split('.');
            for (int i = 0; i < keys.Length; i++) at = at is TableRecord record ? record.Get(keys[i]) : null;
            return at;
        }

        /// <summary>armythemes.js:352 themeFor(inputs, themeKeys): the first theme naming his kit (and its `only`), else null.</summary>
        private (string Key, DataNode Theme)? ThemeFor(BodyInputs inputs, LevelPlain themeKeys)
        {
            string kind = inputs.Outfit?.Kind;
            DataNode own = null;
            bool polity = inputs.Polity != null && Array.IndexOf(CastMakers.Strings(_d["factions.POLITY_KEYS"]), inputs.Polity) >= 0;
            if (polity) own = _d["FACTION_THEMES"].Has(inputs.Polity) ? _d["FACTION_THEMES"][inputs.Polity] : null;
            int count = themeKeys == null ? 0 : themeKeys.Count;
            for (int i = 0; i < count; i++)
            {
                string key = themeKeys[i].Text();
                if (polity && !(own != null && ((own.Has("main") && own["main"].IsString && key == own["main"].Text()) || (own.Has("alt") && own["alt"].IsString && key == own["alt"].Text())))) continue;
                if (!_d["ARMY_THEMES"].Has(key)) continue;
                DataNode theme = _d["ARMY_THEMES"][key];
                if (kind == null || !theme.Has("kinds") || !theme["kinds"].Has(kind)) continue;
                if (theme.Has("only") && theme["only"].Has("mounted") && theme["only"]["mounted"].Bool() && inputs.Mounted != true) continue;
                return (key, theme);
            }
            return null;
        }

        private static string TextOr(DataNode n, string key) => n.Has(key) && n[key].IsString ? n[key].Text() : null;

        /// <summary>
        /// armythemes.js:375 themedMan(inputs, themeKeys): a man in his side's theme (the first of `themeKeys` that dresses his kit), the theme's
        /// colours written into his outfit (`paint`, `colors`, `tint`, `banner`, `crest`, `badge`, `sash`) and `standardColour`; as he was where none does.
        /// </summary>
        public BodyInputs ThemedMan(BodyInputs inputs, LevelPlain themeKeys)
        {
            var found = ThemeFor(inputs, themeKeys);
            if (found == null) return InPalette(inputs);
            DataNode theme = found.Value.Theme;
            string kind = inputs.Outfit.Kind;
            // `const { paint: _old, ...outfit } = inputs.outfit`
            BodyOutfit outfit = BodyOutfit.JsWith(inputs.Outfit);
            outfit.JsDelete("paint");
            OutfitWorn worn = Outfits.OutfitOf(_t, _memo, BodyInputs.JsWith(inputs, ("outfit", outfit)));
            OutfitDesign own = worn.Look;
            uint hash = ManHash(inputs);
            double step = ((double)(hash % 3) - 1) * _d["THEME_SHADE"]["step"].Number();
            DataNode spec = theme["kinds"][kind];
            double design = worn.Design;
            // `{ ...spec.paint, ...spec.designs?.[design] }`
            LevelPlain wanted = LevelPlain.Spread(spec.Has("paint") ? LevelPlain.From(spec["paint"]) : null, spec.Has("designs") && spec["designs"].Has(Js.NumberToString(design)) ? LevelPlain.From(spec["designs"][Js.NumberToString(design)]) : null);
            string field = theme["field"].Text();
            var roles = new OrderedMap<string, string> { ["field"] = field, ["deep"] = ShadeOf(field, -_d["THEME_SHADE"]["deep"].Number()), ["accent"] = TextOr(theme, "accent"), ["sign"] = TextOr(theme, "sign") };
            var paintKeys = new List<string>();
            var paintValues = new List<string>();
            var picked = new OrderedMap<string, string>();
            for (int i = 0; i < wanted.Keys.Count; i++)
            {
                string path = wanted.Keys[i];
                LevelPlain value = wanted[path];
                // Only a colour the design has: a theme adds no piece.
                object current = path == "top" || path == "bottom" ? ValueAt(own, path + ".color") : ValueAt(own, path);
                if (!(current is string)) continue;
                // (A value naming another path takes that path's pick: a doublet's sleeves the colour of the doublet.)
                string colour;
                if (value.Kind == LevelPlain.Kinds.Object)
                {
                    LevelPlain mix = value["mix"];
                    colour = mix[(int)((hash >> 3) % (uint)mix.Count)].Text();
                }
                else
                {
                    string name = value.Text();
                    colour = roles.TryGetValue(name, out string role) && role != null ? role : picked.TryGetValue(name, out string pick) && pick != null ? pick : name;
                }
                if (colour == null || !colour.StartsWith("#", StringComparison.Ordinal)) continue;
                picked[path] = colour;
                int at = paintKeys.IndexOf(path);
                string shaded = ShadeOf(colour, step);
                if (at >= 0) paintValues[at] = shaded;
                else
                {
                    paintKeys.Add(path);
                    paintValues.Add(shaded);
                }
            }
            // The palette wins over the side's colours (BRIGANDINE_PALETTES): a Ming coat stays in his class's set, unshaded.
            PaletteCoat(kind, own, inputs.Leads == true, hash, paintKeys, paintValues);
            // `const { top, bottom, ...look } = paint`
            string top = null, bottom = null;
            var lookKeys = new List<string>();
            var lookValues = new List<string>();
            for (int i = 0; i < paintKeys.Count; i++)
            {
                if (paintKeys[i] == "top") top = paintValues[i];
                else if (paintKeys[i] == "bottom") bottom = paintValues[i];
                else
                {
                    lookKeys.Add(paintKeys[i]);
                    lookValues.Add(paintValues[i]);
                }
            }
            // (`outfit.handColors`: no man's outfit holds the key (BodyOutfit has none): his colours are the theme's.)
            BodyOutfitColors colors;
            if (top != null && bottom != null) colors = outfit.Colors == null ? BodyOutfitColors.JsLiteral(("top", top), ("bottom", bottom)) : BodyOutfitColors.JsWith(outfit.Colors, ("top", top), ("bottom", bottom));
            else if (top != null) colors = outfit.Colors == null ? BodyOutfitColors.JsLiteral(("top", top)) : BodyOutfitColors.JsWith(outfit.Colors, ("top", top));
            else if (bottom != null) colors = outfit.Colors == null ? BodyOutfitColors.JsLiteral(("bottom", bottom)) : BodyOutfitColors.JsWith(outfit.Colors, ("bottom", bottom));
            else colors = outfit.Colors == null ? BodyOutfitColors.JsLiteral() : BodyOutfitColors.JsWith(outfit.Colors);
            // The lacquer: the theme's, else the side's own (scenarios.js SEKIGAHARA_WEST), on lacquered armour only.
            string themeLacquer = TextOr(theme, "lacquer");
            string lace = TextOr(theme, "lace");
            string lacquer = themeLacquer ?? outfit.Tint?.Armor;
            BodyOutfitTint tint;
            if (!string.IsNullOrEmpty(themeLacquer) || !string.IsNullOrEmpty(lace))
            {
                var parts = new List<(string, object)>();
                if (!string.IsNullOrEmpty(lacquer) && Lacquered(ValueAt(own, "armor.color") as string)) parts.Add(("armor", lacquer));
                if (!string.IsNullOrEmpty(lace)) parts.Add(("lace", lace));
                tint = BodyOutfitTint.JsLiteral(parts.ToArray());
            }
            else tint = outfit.Tint;
            DataNode every = theme.Has("every") ? theme["every"] : null;
            var changes = new List<(string, object)>();
            if (lookKeys.Count > 0) changes.Add(("paint", new TableMap<string>(lookKeys.ToArray(), lookValues.ToArray(), null)));
            if (colors != null && colors.Keys.Count > 0) changes.Add(("colors", colors));
            if (tint != null) changes.Add(("tint", tint));
            if (every != null && TextOr(every, "banner") is string banner && banner.Length > 0) changes.Add(("banner", banner));
            // (:408-409 `crest: every.crest`, `badge: every.badge`: the theme's own objects, by reference.)
            ArmyThemeEvery themeOwn = _own.TryGetValue(found.Value.Key, out ArmyThemeObjects objects) ? objects.Every : null;
            if (every != null && every.Has("crest")) changes.Add(("crest", themeOwn?.Crest ?? BodyOutfitCrest.Read(every["crest"], NoLinks)));
            if (every != null && every.Has("badge")) changes.Add(("badge", themeOwn?.Badge ?? BodyOutfitBadge.Read(every["badge"], NoLinks)));
            if (every != null && TextOr(every, "sash") is string sash && sash.Length > 0) changes.Add(("sash", sash));
            changes.Add(("theme", found.Value.Key));
            BodyOutfit themed = BodyOutfit.JsWith(outfit, changes.ToArray());
            string standard = every != null ? TextOr(every, "standard") : null;
            return string.IsNullOrEmpty(standard) ? JsWithMean(inputs, ("outfit", themed)) : JsWithMean(inputs, ("outfit", themed), ("standardColour", standard));
        }

        /// <summary>The per-man hash a theme shades him by (armythemes.js:385): his name, kit, design and height, FNV-1a.</summary>
        private static uint ManHash(BodyInputs inputs)
        {
            string design0 = inputs.Outfit.Design.HasValue ? Js.NumberToString(inputs.Outfit.Design.Value) : "0";
            string height = inputs.IsUndefined("heightCm") ? "0" : Js.NumberToString(inputs.HeightCm);
            return HashOf((inputs.Name ?? "") + "|" + inputs.Outfit.Kind + "|" + design0 + "|" + height);
        }

        // ---- the Ming brigandine palettes (BRIGANDINE_PALETTES) -------------------------------------------------------------------------------------

        /// <summary>The palette class (BRIGANDINE_PALETTES' entry) whose `kinds` hold <paramref name="kind"/>, or null: a kit no palette rules.</summary>
        public DataNode PaletteOf(string kind)
        {
            if (kind == null || !_d.Has("BRIGANDINE_PALETTES")) return null;
            DataNode classes = _d["BRIGANDINE_PALETTES"];
            for (int c = 0; c < classes.Count; c++)
            {
                DataNode kinds = classes[c]["kinds"];
                for (int k = 0; k < kinds.Count; k++) if (kinds[k].Text() == kind) return classes[c];
            }
            return null;
        }

        /// <summary>
        /// A colour in a palette range (`{ name, from, to }`): `from` to `to` channel by channel at <paramref name="at"/> (0..1), so every tone it gives
        /// lies between the range's ends.
        /// </summary>
        public static string InRange(DataNode range, double at)
        {
            double[] from = RgbOf(range["from"].Text());
            double[] to = RgbOf(range["to"].Text());
            var rgb = new double[3];
            for (int i = 0; i < 3; i++) rgb[i] = from[i] + (to[i] - from[i]) * at;
            return HexOf(rgb);
        }

        /// <summary>The range of a set a colour lies in (a channel's few steps of slack), or null: a class told <c>byDesign</c> wears its designs' own colours, so a column can be made of red men and green.</summary>
        private static DataNode RangeOf(DataNode set, string colour)
        {
            double[] c = RgbOf(colour);
            for (int r = 0; r < set.Count; r++)
            {
                double[] from = RgbOf(set[r]["from"].Text()), to = RgbOf(set[r]["to"].Text());
                bool within = true;
                for (int i = 0; i < 3; i++) within &= c[i] >= Js.Min(from[i], to[i]) - 4 && c[i] <= Js.Max(from[i], to[i]) + 4;
                if (within) return set[r];
            }
            return null;
        }

        /// <summary>
        /// The coat of a man of a palette kit: one colour of his class's `coat` set, and a tone within its range, by his hash (the bits the theme's
        /// shade does not read); an officer's (he leads) the class's `officer` colour where it keeps one. Written over <paramref name="keys"/> and
        /// <paramref name="values"/> (a paint, path by path): `armor.cloth` (the coat, and the skirt cut from it), and `head.coif` where his hood is
        /// cut from the coat's cloth. Nothing for a kit no palette rules.
        /// </summary>
        private void PaletteCoat(string kind, OutfitDesign own, bool leads, uint hash, List<string> keys, List<string> values)
        {
            DataNode palette = PaletteOf(kind);
            if (palette == null || !(ValueAt(own, "armor.cloth") is string cloth)) return;
            DataNode set = leads && palette.Has("officer") && palette["officer"].Count > 0 ? palette["officer"] : palette["coat"];
            DataNode range = !leads && palette.Has("byDesign") ? RangeOf(set, cloth) : null;
            range = range ?? set[(int)((hash >> 7) % (uint)set.Count)];
            string coat = InRange(range, (double)((hash >> 12) % 1024u) / 1023);
            Put(keys, values, "armor.cloth", coat);
            if (ValueAt(own, "head.coif") is string coif && string.Equals(coif, cloth, StringComparison.OrdinalIgnoreCase)) Put(keys, values, "head.coif", coat);
        }

        private static void Put(List<string> keys, List<string> values, string key, string value)
        {
            int at = keys.IndexOf(key);
            if (at >= 0) values[at] = value;
            else
            {
                keys.Add(key);
                values.Add(value);
            }
        }

        /// <summary>
        /// A man no theme dresses, his coat put in his palette (<see cref="PaletteCoat"/>) over the paint he has; as he was where no palette rules his kit.
        /// </summary>
        public BodyInputs InPalette(BodyInputs inputs)
        {
            string kind = inputs?.Outfit?.Kind;
            if (PaletteOf(kind) == null) return inputs;
            BodyOutfit bare = BodyOutfit.JsWith(inputs.Outfit);
            bare.JsDelete("paint");
            OutfitDesign own = Outfits.OutfitOf(_t, _memo, BodyInputs.JsWith(inputs, ("outfit", bare))).Look;
            var keys = new List<string>();
            var values = new List<string>();
            TableMap<string> had = inputs.Outfit.Paint;
            if (had != null) for (int i = 0; i < had.Count; i++) Put(keys, values, had.KeyAt(i), had.ValueAt(i));
            PaletteCoat(kind, own, inputs.Leads == true, ManHash(inputs), keys, values);
            if (keys.Count == 0) return inputs;
            BodyOutfit outfit = BodyOutfit.JsWith(inputs.Outfit, ("paint", new TableMap<string>(keys.ToArray(), values.ToArray(), null)));
            return JsWithMean(inputs, ("outfit", outfit));
        }

        /// <summary>`{ ...inputs, ... }` with his unit mean carried (a spread copies the symbol key), when a cast is given.</summary>
        private BodyInputs JsWithMean(BodyInputs inputs, params (string Key, object Value)[] changes) => _cast != null ? _cast.With(inputs, changes) : BodyInputs.JsWith(inputs, changes);

        private CastMakers _cast;

        /// <summary>The cast whose men are dressed (their unit means ride on a themed man, as the source's spread keeps the symbol).</summary>
        public void DressFor(CastMakers cast) => _cast = cast;

        /// <summary>armythemes.js:261 rgbOf(hex).</summary>
        private static double[] RgbOf(string hex)
        {
            // `parseInt(hex.slice(1), 16)`: the hex digits up to the first that is not one (the themes' colours are all six).
            long value = 0;
            int i = 1;
            for (; i < hex.Length; i++)
            {
                int digit = HexDigit(hex[i]);
                if (digit < 0) break;
                value = value * 16 + digit;
            }
            if (i == 1) return new[] { double.NaN, double.NaN, double.NaN };
            int bits = (int)(uint)(value & 0xffffffffL);
            return new double[] { (bits >> 16) & 255, (bits >> 8) & 255, bits & 255 };
        }

        private static int HexDigit(char c) => c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;

        /// <summary>armythemes.js:283 hslOf(hex): hue (degrees), saturation and lightness (0..1).</summary>
        public static (double Hue, double Sat, double Light) HslOf(string hex)
        {
            double[] rgb = RgbOf(hex);
            double r = rgb[0] / 255, g = rgb[1] / 255, b = rgb[2] / 255;
            double max = Js.Max(Js.Max(r, g), b);
            double min = Js.Min(Js.Min(r, g), b);
            double light = (max + min) / 2;
            if (max == min) return (0, 0, light);
            double span = max - min;
            double sat = light > 0.5 ? span / (2 - max - min) : span / (max + min);
            double hue = max == r ? ((g - b) / span + (g < b ? 6 : 0)) : max == g ? (b - r) / span + 2 : (r - g) / span + 4;
            return (hue * 60, sat, light);
        }

        /// <summary>armythemes.js:297 sameLook(themeA, themeB): whether two themes' field colours would be told apart.</summary>
        public bool SameLook(string themeA, string themeB)
        {
            DataNode contrast = _d["THEME_CONTRAST"];
            var a = HslOf(_d["ARMY_THEMES"][themeA]["field"].Text());
            var b = HslOf(_d["ARMY_THEMES"][themeB]["field"].Text());
            bool near = Math.Abs(a.Light - b.Light) < contrast["light"].Number();
            double grey = contrast["grey"].Number();
            if (a.Sat < grey && b.Sat < grey) return near;
            if (a.Sat < grey || b.Sat < grey) return false;
            double hue = Math.Abs(a.Hue - b.Hue);
            return Js.Min(hue, 360 - hue) < contrast["hue"].Number() && near;
        }

        /// <summary>
        /// armythemes.js:432 battleThemes(key, armies): a battle's sides' themes, `{ red: [keys], blue: [keys] }` (its own, else its armies'
        /// defaults, unless the two would look alike); null where none. `armies`: the level's `armies` (Undefined where it has none).
        /// </summary>
        public LevelPlain BattleThemes(string key, LevelPlain armies)
        {
            DataNode battle = _d["BATTLE_THEMES"];
            if (battle.Has(key)) return LevelPlain.From(battle[key]);
            if (armies == null || !armies.Truthy) return null;
            DataNode defaults = _d["ARMY_DEFAULT"];
            var entries = new List<(string, LevelPlain)>();
            bool any = false;
            for (int k = 0; k < armies.Keys.Count; k++)
            {
                string corner = armies.Keys[k];
                LevelPlain keys = armies[corner];
                var themes = new List<LevelPlain>();
                for (int i = 0; i < keys.Count; i++)
                {
                    string army = keys[i].Text();
                    // `.map((army) => ARMY_DEFAULT[army]).filter(Boolean)`
                    if (defaults.Has(army) && defaults[army].IsString && defaults[army].Text().Length > 0) themes.Add(LevelPlain.Of(defaults[army].Text()));
                }
                if (themes.Count > 0) any = true;
                entries.Add((corner, LevelPlain.Array(themes)));
            }
            if (!any) return null;
            LevelPlain sides = LevelPlain.Object(entries.ToArray());
            LevelPlain red = sides["red"][0];
            LevelPlain blue = sides["blue"][0];
            return red.Truthy && blue.Truthy && SameLook(red.Text(), blue.Text()) ? null : sides;
        }

        /// <summary>Each side's men under its army's flag (<see cref="ArmyFlags"/>: `standardColour`), but the men his battle names beside its general, who are not to be asked to bear it; a side with none as it was.</summary>
        public CastSides Flagged(CastSides cast, ArmyFlag red, ArmyFlag blue)
        {
            if (red == null && blue == null) return cast;
            var flagged = new CastSides();
            for (int s = 0; s < cast.Corners.Count; s++)
            {
                string corner = cast.Corners[s];
                ArmyFlag flag = corner == "red" ? red : corner == "blue" ? blue : null;
                List<BodyInputs> side = cast[corner];
                if (flag == null) { flagged[corner] = side; continue; }
                var men = new List<BodyInputs>(side.Count);
                for (int i = 0; i < side.Count; i++) {
                    UnitMean mean = _cast?.MeanOf(side[i]);
                    men.Add(mean != null && side[i].Leads != true && side[i].Name != mean.Name ? side[i] : JsWithMean(side[i], ("standardColour", flag.Ground)));
                }
                flagged[corner] = men;
            }
            return flagged;
        }

        /// <summary>armythemes.js:409 themedSides(cast, themes): each side's men in its themes (`themes`: { red: [keys], blue: [keys] }).</summary>
        public CastSides ThemedSides(CastSides cast, LevelPlain themes)
        {
            if (themes == null) return cast;
            var themed = new CastSides();
            for (int s = 0; s < cast.Corners.Count; s++)
            {
                string corner = cast.Corners[s];
                List<BodyInputs> side = cast[corner];
                var men = new List<BodyInputs>(side.Count);
                for (int i = 0; i < side.Count; i++) men.Add(ThemedMan(side[i], themes[corner]));
                themed[corner] = men;
            }
            return themed;
        }

        /// <summary>
        /// armythemes.js:445 factionThemes(factions) (slice B6d): a custom battle's sides' themes, `{ red: [keys], blue: [keys] }`: each faction's
        /// own (FACTION_THEMES, by `polityKey`), the blue in its alternate where it would look like one of the red's; each list without repeats.
        /// </summary>
        public LevelPlain FactionThemes(IReadOnlyList<string> red, IReadOnlyList<string> blue, Func<string, string> polityKey)
        {
            DataNode all = _d["FACTION_THEMES"];
            // `themesOf`: each faction's theme where it has one with a `main`.
            List<DataNode> ThemesOf(IReadOnlyList<string> factions)
            {
                var themes = new List<DataNode>();
                for (int i = 0; i < factions.Count; i++)
                {
                    string key = polityKey(factions[i]);
                    DataNode theme = key != null && all.Has(key) ? all[key] : null;
                    if (theme != null && theme.Has("main") && theme["main"].IsString && theme["main"].Text().Length > 0) themes.Add(theme);
                }
                return themes;
            }
            var reds = new List<string>();
            List<DataNode> redThemes = ThemesOf(red);
            for (int i = 0; i < redThemes.Count; i++) reds.Add(redThemes[i]["main"].Text());
            var blues = new List<string>();
            List<DataNode> blueThemes = ThemesOf(blue);
            for (int i = 0; i < blueThemes.Count; i++)
            {
                DataNode theme = blueThemes[i];
                string main = theme["main"].Text();
                bool alike = false;
                for (int r = 0; r < reds.Count && !alike; r++) alike = SameLook(reds[r], main);
                bool alt = theme.Has("alt") && theme["alt"].IsString && theme["alt"].Text().Length > 0;
                blues.Add(alt && alike ? theme["alt"].Text() : main);
            }
            LevelPlain Unique(List<string> keys)
            {
                var seen = new OrderedSet<string>();
                var items = new List<LevelPlain>();
                for (int i = 0; i < keys.Count; i++) if (seen.Add(keys[i])) items.Add(LevelPlain.Of(keys[i]));
                return LevelPlain.Array(items);
            }
            return LevelPlain.Object(("red", Unique(reds)), ("blue", Unique(blues)));
        }
    }
}
