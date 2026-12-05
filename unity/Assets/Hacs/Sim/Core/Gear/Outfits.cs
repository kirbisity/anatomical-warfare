// src/outfits.js's functions (slice C6b.2), in the source's order, over four files: this one (the covers, finishes, heels, headgear, the random
// picks, factions, sets and cards, outfitOf), Outfits.Slots.cs (the helmet and arm slots, armour tiers), Outfits.Traits.cs (helmets, the layer under a
// kit, gearTraits) and Outfits.Rags.cs. Its tables are OutfitsTables (C6a, t.Outfits) and OutfitSetsTables (C4c, t.OutfitSets); ARMOR_KINDS and
// coverage.js are C4a's (Hacs.Sim.Armour), weapons.js and loadout.js C6b.1's. Behaviour is the source's, its bugs too (PARITY.md, source quirks).
// Results are JsRecords (OutfitsTypes.cs): the source's objects key for key, a table's own object where the source hands one out. The module's
// private constants the port spells out (GAUNTLETS, HELM_SLOT_MIN_KG, HELM_SLOT_BODY_KG, the heel constants, NO_PROTECTION, NO_HELMET) are checked
// against the source text by the golden (Tools~/golden/outfits-fns.mjs); ARM_REGION and NO_ARMS through what they make. Its memos and NO_* objects are the world's OutfitsMemo
// (world.Memo.Outfits): every function that reaches one takes it.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public static partial class Outfits
    {
        // ---- the source's private constants -----------------------------------------------------------------------------------------------

        /// <summary>outfits.js:739 HEEL_SOLE_BELOW_ANKLE.</summary>
        public const double HeelSoleBelowAnkle = 0.0565;

        /// <summary>outfits.js:740 FOOT_PER_METRE: 0.25 / 1.8.</summary>
        public const double FootPerMetre = 0.25 / 1.8;

        /// <summary>outfits.js:3876 HELM_SLOT_MIN_KG.</summary>
        public const double HelmSlotMinKg = 0.8;

        /// <summary>outfits.js:4189 HELM_SLOT_BODY_KG.</summary>
        public const double HelmSlotBodyKg = 75;

        /// <summary>outfits.js:277 GAUNTLETS[helm], or null (undefined).</summary>
        public static string GauntletsOf(string helm)
        {
            switch (helm)
            {
                case "greatHelm": return "mailMitten";
                case "hounskull": return "hourglass";
                case "sallet": return "gothic";
                case "closeHelmet": return "mitten";
                case "stechhelm": return "mitten";
                default: return null;
            }
        }

        /// <summary>The keys of GAUNTLETS in the source's order (a new array; the golden checks it).</summary>
        public static string[] GauntletsKeys() => new[] { "greatHelm", "hounskull", "sallet", "closeHelmet", "stechhelm" };

        private static string Num(double x) => Js.NumberToString(x);

        private static OutfitSpec OutfitOf(Tables t, string kind) => JsObj.At(t.Outfits.Outfits, kind);

        /// <summary>`OUTFITS[kind].designs`: a TypeError for a kind that is not an outfit.</summary>
        private static OutfitDesign[] DesignsOf(Tables t, string kind) =>
            (OutfitOf(t, kind) ?? throw new InvalidOperationException("outfits.js: OUTFITS[" + kind + "] is undefined (TypeError in JS)")).Designs;

        private static bool IsUndefined(object v) => v is JsUndefined;

        private static T Must<T>(T value, string what) where T : class =>
            value ?? throw new InvalidOperationException("outfits.js: " + what + " is undefined (TypeError in JS)");

        // ---- outfits.js:66 the armour's metal ------------------------------------------------------------------------------------------------

        private static double ProofOf(Tables t, string metal) => JsObj.At(t.Outfits.ArmourMetals, metal)?.Proof ?? 1;

        /// <summary>
        /// tempered(protection, metal, to = null) (outfits.js:66): a kit's figures in its own metal; the parts in `to` only (`metalTo`), else all.
        /// The protection itself where the metal is iron's proof.
        /// </summary>
        private static TableRecord Tempered(Tables t, TableRecord protection, string metal, string[] to)
        {
            if (ProofOf(t, metal) == 1) return protection;
            bool Within(string key) => to == null || JsObj.Includes(to, key);
            TableRecord own = JsObj.Rec(protection, "regions");
            JsRecord regions = null;
            if (own != null)
            {
                regions = new JsRecord();
                IReadOnlyList<string> keys = own.Keys;
                for (int i = 0; i < keys.Count; i++)
                {
                    object value = JsObj.Raw(own, keys[i]);
                    regions.Set(keys[i], Within(keys[i]) ? TemperFigures(t, value as TableRecord, metal) ?? value : value);
                }
            }
            var result = JsRecord.Copy(Within("torso") ? TemperFigures(t, protection, metal) : protection);
            if (regions != null) result.Set("regions", regions);
            return result;
        }

        /// <summary>temperFigures(figures, metal) (outfits.js:74): one set of figures in a metal; the figures themselves where nothing changes.</summary>
        private static TableRecord TemperFigures(Tables t, TableRecord figures, string metal)
        {
            double proof = ProofOf(t, metal);
            if (proof == 1 || figures == null || (JsObj.Truthy(figures, "worn") && metal != "bronze")) return figures;
            JsRecord result = JsRecord.Copy(figures);
            double Toward(double was, double now) => proof > 1 ? Js.Max(was, now) : Js.Min(was, now);
            double? cut = JsObj.Num(result, "cut");
            if (cut > 0) result.Set("cut", Toward(cut.Value, Js.Round(Weapons.CutOfEdgeProof(t, Weapons.EdgeProofOf(t, cut) * proof) * 1000) / 1000));
            double? pierce = JsObj.Num(result, "pierce");
            if (pierce > 0) result.Set("pierce", Toward(pierce.Value, Js.Round(Weapons.PierceOfPuncture(t, Weapons.PunctureOf(t, pierce) * proof) * 1000) / 1000));
            return result;
        }

        // ---- outfits.js:140 ----------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// footCoverOf(kind) (outfits.js:140): FOOT_COVERS[kind] for a kind listed (null for a sabaton), else NO_FOOT_COVER (the one object of
        /// FOOT_COVERS.bare). An Object.prototype name is not a kind here (the source's `in` finds it: PARITY quirks).
        /// </summary>
        public static FootCover FootCoverOf(Tables t, string kind)
        {
            TableMap<FootCover> covers = t.Outfits.FootCovers;
            return kind != null && covers.ContainsKey(kind) ? covers[kind] : covers["bare"];
        }

        // ---- outfits.js:200 finishes ---------------------------------------------------------------------------------------------------------

        /// <summary>finishedLook(kind, outfit, look) (outfits.js:200): the look in the chosen steel and decoration where its kit offers them; else the look.</summary>
        private static TableRecord FinishedLook(Tables t, string kind, OutfitChoice outfit, TableRecord look)
        {
            OutfitFinishes finishes = OutfitOf(t, kind).Finishes;
            if (finishes == null || outfit == null) return look;
            string steel = JsObj.Includes(finishes.Steels, outfit.Steel) ? t.Outfits.SteelFinishes[outfit.Steel].Color : null;
            ArmourDecorSpec chosen = JsObj.Includes(finishes.Decors, outfit.Decor) ? t.Outfits.ArmourDecor[outfit.Decor] : null;
            if (!JsObj.Truthy(steel) && chosen == null) return look;
            JsRecord decor = chosen != null ? new JsRecord().Set("kind", chosen.Kind).Set("gold", chosen.Gold) : null;
            object Finished(object piece, string slot)
            {
                if (JsObj.Truthy(piece) && JsObj.Includes(finishes.Pieces, slot) && (slot != "feet" || JsObj.Str(piece as TableRecord, "kind") == "sabaton"))
                {
                    JsRecord made = JsRecord.Copy(piece);
                    if (JsObj.Truthy(steel)) made.Set("color", steel);
                    if (decor != null) made.Set("decor", decor).Set("gold", JsObj.Val(decor, "gold"));
                    return made;
                }
                return piece;
            }
            JsRecord result = JsRecord.Copy(look);
            result.Set("armor", Finished(JsObj.Raw(look, "armor"), "armor"));
            result.Set("head", Finished(JsObj.Raw(look, "head"), "head"));
            result.Set("feet", Finished(JsObj.Raw(look, "feet"), "feet"));
            return result;
        }

        /// <summary>finishOptions(kind) (outfits.js:218): the steel and decoration pickers' [value, label] lists, each null for a kit that offers none.</summary>
        public static FinishOptions FinishOptions(Tables t, string kind)
        {
            OutfitFinishes finishes = OutfitOf(t, kind)?.Finishes;
            var options = new FinishOptions();
            if (finishes == null) return (FinishOptions)options.Set("steel", null).Set("decor", null);
            var steel = new string[finishes.Steels.Length + 1][];
            steel[0] = new[] { "own", "The finish's own" };
            for (int i = 0; i < finishes.Steels.Length; i++) steel[i + 1] = new[] { finishes.Steels[i], t.Outfits.SteelFinishes[finishes.Steels[i]].Label };
            var decor = new string[finishes.Decors.Length + 1][];
            decor[0] = new[] { "none", "None" };
            for (int i = 0; i < finishes.Decors.Length; i++) decor[i + 1] = new[] { finishes.Decors[i], t.Outfits.ArmourDecor[finishes.Decors[i]].Label };
            return (FinishOptions)options.Set("steel", steel).Set("decor", decor);
        }

        /// <summary>
        /// withFinish(outfit, field, value) (outfits.js:228): a new outfit without `field`, and with it set to `value` unless that is the design's own
        /// ('own', 'none'). A null outfit is `{}`.
        /// </summary>
        public static OutfitChoice WithFinish(OutfitChoice outfit, string field, string value)
        {
            var rest = new OutfitChoice();
            if (outfit != null)
            {
                IReadOnlyList<string> keys = outfit.Keys;
                for (int i = 0; i < keys.Count; i++) if (keys[i] != field) rest.Set(keys[i], JsObj.Raw(outfit, keys[i]));
            }
            if (value == "own" || value == "none") return rest;
            // (A value of none, a string argument's undefined, is set as undefined: `{ ...rest, [field]: undefined }`.)
            rest.Set(field, (object)value ?? JsUndefined.Value);
            return rest;
        }

        // ---- outfits.js:280 ----------------------------------------------------------------------------------------------------------------------

        /// <summary>gauntletOf(look) (outfits.js:280): the gauntlet a design's harness has (a HAND_WEAR name).</summary>
        public static object GauntletOf(TableRecord look)
        {
            object own = JsObj.Val(Must(look, "look"), "gauntlet");
            if (JsObj.Truthy(own)) return own;
            TableRecord head = JsObj.Rec(look, "head");
            string helm = JsObj.Str(head, "design") ?? JsObj.Str(head, "kind");
            return GauntletsOf(helm) ?? (JsObj.Str(JsObj.Rec(look, "armor"), "kind") == "mail" ? "mailMitten" : "mitten");
        }

        // ---- outfits.js:746 heels ------------------------------------------------------------------------------------------------------------

        /// <summary>heelLift(heels, heightM) (outfits.js:746): how far heels lift the body (m); 0 for none.</summary>
        public static double HeelLift(TableRecord heels, double heightM)
        {
            if (heels == null) return 0;
            double pitch = JsObj.NaNum(heels, "pitch");
            double toeTip = FootPerMetre * heightM * (0.65 + JsObj.NaNum(heels, "point"));
            return toeTip * JsMath.Sin(pitch) - HeelSoleBelowAnkle * (1 - JsMath.Cos(pitch)) + (JsObj.Num(heels, "platform") ?? 0);
        }

        /// <summary>heelFooting(heels) (outfits.js:754): footing in heels pitched this far (1 for none).</summary>
        public static double HeelFooting(Tables t, TableRecord heels) =>
            heels != null ? Js.Max(0.3, 1 - t.Outfits.HeelFootingPerRadian * JsObj.NaNum(heels, "pitch")) : 1;

        // ---- outfits.js:3632 headgear, the random picks, families --------------------------------------------------------------------------

        /// <summary>headgearOptions(kind) (outfits.js:3632): 'none', a headset unless a design has a helmet, and the outfit's own (boxing's for an unknown kind).</summary>
        public static string[] HeadgearOptions(Tables t, string kind)
        {
            OutfitSpec outfit = OutfitOf(t, kind) ?? t.Outfits.Outfits["boxing"];
            bool helmet = false;
            for (int i = 0; i < outfit.Designs.Length && !helmet; i++) helmet = outfit.Designs[i].Head != null;
            var options = new List<string> { "none" };
            if (!helmet) options.Add("headset");
            if (outfit.Headgear != null) options.AddRange(outfit.Headgear);
            return options.ToArray();
        }

        /// <summary>defaultHeadgear(kind) (outfits.js:3639): what a fighter in this outfit wears on his head to begin with (a new array).</summary>
        public static string[] DefaultHeadgear(Tables t, string kind)
        {
            string first = OutfitOf(t, kind)?.DefaultHeadgear;
            return JsObj.Truthy(first) ? new[] { first } : new string[0];
        }

        /// <summary>
        /// randomColors(kind, random) (outfits.js:3649): `{ top, bottom }` from the outfit's palette (a key only where the palette names one; a name
        /// CLOTH_COLORS lacks holds undefined); `{}` for a kit with none. Draws one number from <paramref name="random"/> where there is a palette.
        /// </summary>
        public static JsRecord RandomColors(Tables t, string kind, Rng random)
        {
            string[][] palette = OutfitOf(t, kind)?.Palette;
            var colors = new JsRecord();
            if (palette == null || palette.Length == 0) return colors;
            string[] pair = palette[(int)Math.Floor(random.Next() * palette.Length)];
            string top = pair.Length > 0 ? pair[0] : null, bottom = pair.Length > 1 ? pair[1] : null;
            TableMap<string> cloth = t.Outfits.ClothColors;
            if (JsObj.Truthy(top)) colors.Set("top", cloth.ContainsKey(top) ? cloth[top] : (object)JsUndefined.Value);
            if (JsObj.Truthy(bottom)) colors.Set("bottom", cloth.ContainsKey(bottom) ? cloth[bottom] : (object)JsUndefined.Value);
            return colors;
        }

        /// <summary>
        /// randomDesign(kind, random, sex = null) (outfits.js:3660): a design index at random among those dealt (`picked`, else every design not Level
        /// Mode's, a character's own or chosen only), for a man or a woman those not cut for the other; 0 where none (or no such kind: no draw).
        /// </summary>
        public static double RandomDesign(Tables t, string kind, Rng random, string sex = null)
        {
            OutfitSpec spec = OutfitOf(t, kind);
            if (spec == null) return 0;
            var dealt = new List<double>();
            if (spec.Picked != null) dealt.AddRange(spec.Picked);
            else
            {
                for (int i = 0; i < spec.Designs.Length; i++)
                {
                    OutfitDesign design = spec.Designs[i];
                    if (!(design.LevelOnly == true || design.Special == true || design.Chosen == true)) dealt.Add(i);
                }
            }
            var pool = new List<double>();
            for (int i = 0; i < dealt.Count; i++)
            {
                if (!JsObj.Truthy(sex)) { pool.Add(dealt[i]); continue; }
                OutfitDesign design = JsObj.At(spec.Designs, dealt[i]);
                if (!JsObj.Truthy(design?.Sex) || design.Sex == sex) pool.Add(dealt[i]);
            }
            int at = (int)Math.Floor(random.Next() * pool.Count);
            return at < pool.Count ? pool[at] : 0;
        }

        /// <summary>familyKinds(family) (outfits.js:3671): the outfits of a family (null: those with none, as `undefined === undefined`).</summary>
        public static string[] FamilyKinds(Tables t, string family)
        {
            var kinds = new List<string>();
            string[] keys = t.Outfits.OutfitKeys;
            for (int i = 0; i < keys.Length; i++) if (t.Outfits.Outfits[keys[i]].Family == family) kinds.Add(keys[i]);
            return kinds.ToArray();
        }

        /// <summary>
        /// paintedLook(look, paint) (outfits.js:3676): the look with a theme's paint on it (each `paint` path's string field set to its colour, the
        /// pieces on the path copied once); the look itself without paint.
        /// </summary>
        private static TableRecord PaintedLook(TableRecord look, TableRecord paint)
        {
            if (paint == null || look == null) return look;
            JsRecord painted = JsRecord.Copy(look);
            IReadOnlyList<string> paths = paint.Keys;
            for (int p = 0; p < paths.Count; p++)
            {
                object colour = JsObj.Raw(paint, paths[p]);
                string[] parts = paths[p].Split('.');
                string piece = parts[0];
                if (parts.Length < 2 || !JsObj.Truthy(JsObj.Val(painted, piece)) || !IsObject(JsObj.Val(painted, piece))) continue;
                object current = JsObj.Val(painted, piece);
                JsRecord copy = ReferenceEquals(current, JsObj.Val(look, piece)) ? JsRecord.Copy(JsObj.Val(look, piece)) : (JsRecord)current;
                painted.Set(piece, copy);
                JsRecord at = copy;
                for (int index = 1; index < parts.Length - 1; index += 1)
                {
                    object next = JsObj.Val(at, parts[index]);
                    if (!JsObj.Truthy(next) || !IsObject(next)) { at = null; break; }
                    JsRecord made = JsRecord.Copy(next);
                    at.Set(parts[index], made);
                    at = made;
                }
                if (at != null && JsObj.Val(at, parts[parts.Length - 1]) is string) at.Set(parts[parts.Length - 1], colour);
            }
            return painted;
        }

        /// <summary>`typeof x === 'object'` for a value a JsRecord holds (null aside: the callers test truth first).</summary>
        private static bool IsObject(object x) => x is TableRecord || x is Array;

        // ---- outfits.js:3745 factions ----------------------------------------------------------------------------------------------------------

        /// <summary>factionOf(inputs) (outfits.js:3745): a character's faction as set (`inputs.faction`, a FACTIONS key), else his outfit's, else 'ring'.</summary>
        public static string FactionOf(Tables t, OutfitsMemo memo, IOutfitInputs inputs)
        {
            if (JsObj.At(t.Outfits.Factions, inputs.Faction) != null) return inputs.Faction;
            return JsObj.Str(OutfitOf(t, memo, inputs).Spec, "faction") ?? "ring";
        }

        // ---- outfits.js:3754 sets ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// outfitSets(kind) (outfits.js:3754): the sets an outfit is worn in (the same array each call, memoised per world): those listed for it
        /// (OUTFIT_SETS, a set's null blurb the outfit's, else ''), else one, `own`, of all its designs.
        /// </summary>
        public static KitSet[] OutfitSets(Tables t, OutfitsMemo memo, string kind)
        {
            string id = kind ?? "undefined";
            if (memo.SetsByKind.TryGetValue(id, out KitSet[] known)) return known;
            OutfitSpec spec = OutfitOf(t, kind);
            OutfitSet[] listed = JsObj.At(t.OutfitSets.OutfitSets, kind);
            OutfitBlurb own = JsObj.At(t.OutfitSets.OutfitBlurbs, kind);
            KitSet[] sets;
            if (listed != null)
            {
                sets = new KitSet[listed.Length];
                for (int i = 0; i < listed.Length; i++)
                {
                    var set = new KitSet();
                    set.Spread(listed[i]);
                    set.Set("blurb", (object)listed[i].Blurb ?? (object)own ?? "");
                    sets[i] = set;
                }
            }
            else
            {
                spec = Must(spec, "OUTFITS[" + kind + "]");
                var designs = new double[spec.Designs.Length];
                for (int i = 0; i < designs.Length; i++) designs[i] = i;
                var set = new KitSet();
                set.Set("key", "own").Set("name", spec.Label).Set("blurb", (object)own ?? "").Set("designs", designs).Set("patch", new JsRecord());
                sets = new[] { set };
            }
            memo.SetsByKind[id] = sets;
            return sets;
        }

        private static KitSet FindSet(KitSet[] sets, string key)
        {
            for (int i = 0; i < sets.Length; i++) if (sets[i].Key == key) return sets[i];
            return null;
        }

        /// <summary>setOfDesign(kind, design) (outfits.js:3765): the set a design belongs to (the first, for a design no set lists).</summary>
        public static KitSet SetOfDesign(Tables t, OutfitsMemo memo, string kind, double design)
        {
            KitSet[] sets = OutfitSets(t, memo, kind);
            for (int i = 0; i < sets.Length; i++) if (JsObj.Includes(sets[i].Designs, design)) return sets[i];
            return sets.Length > 0 ? sets[0] : null;
        }

        /// <summary>
        /// patchedProtection(base = {}, patch) (outfits.js:3771): the outfit's protection with a set's over it, region by region. `base` null is the
        /// default's fresh `{}`; a null patch gives base itself.
        /// </summary>
        private static TableRecord PatchedProtection(TableRecord baseProtection, TableRecord patch)
        {
            TableRecord b = baseProtection ?? new JsRecord();
            if (patch == null) return b;
            TableRecord baseRegions = JsObj.Rec(b, "regions");
            TableRecord patchRegions = JsObj.Rec(patch, "regions");
            JsRecord regions = JsRecord.Copy(baseRegions);
            if (patchRegions != null)
            {
                IReadOnlyList<string> keys = patchRegions.Keys;
                for (int i = 0; i < keys.Count; i++)
                    regions.Set(keys[i], JsRecord.Copy(JsObj.Val(baseRegions, keys[i])).Spread(JsObj.Val(patchRegions, keys[i])));
            }
            JsRecord result = JsRecord.Copy(b).Spread(patch);
            result.Set("bullet", JsRecord.Copy(JsObj.Val(b, "bullet")).Spread(JsObj.Val(patch, "bullet")));
            if (baseRegions != null || patchRegions != null) result.Set("regions", regions);
            return result;
        }

        /// <summary>
        /// setSpec(kind, key) (outfits.js:3780): an outfit as worn in one of its sets, memoised per world (the same object each time): the OUTFITS
        /// object itself for no such set, or a lone set with an empty patch; else `{ ...spec, ...patch, label: set.name, protection }`.
        /// </summary>
        public static TableRecord SetSpec(Tables t, OutfitsMemo memo, string kind, string key)
        {
            string id = (kind ?? "undefined") + "/" + (key ?? "undefined");
            if (memo.SetSpecs.TryGetValue(id, out TableRecord known)) return known;
            OutfitSpec spec = OutfitOf(t, kind);
            KitSet[] sets = OutfitSets(t, memo, kind);
            KitSet set = FindSet(sets, key);
            TableRecord patch = (TableRecord)set?.Patch ?? new JsRecord();
            TableRecord made;
            if (set == null || (patch.Keys.Count == 0 && sets.Length == 1)) made = spec;
            else
            {
                Must(spec, "OUTFITS[" + kind + "]");
                made = JsRecord.Copy(spec).Spread(patch).Set("label", set.Name)
                    .Set("protection", PatchedProtection(spec.Protection, JsObj.Rec(patch, "protection")));
            }
            memo.SetSpecs[id] = made;
            return made;
        }

        /// <summary>pickableSets() (outfits.js:3792): every set the builders offer, grouped by faction in FACTION_KEYS order (fresh objects).</summary>
        public static PickableSet[] PickableSets(Tables t, OutfitsMemo memo)
        {
            var sets = new List<PickableSet>();
            string[] kinds = t.Outfits.PickableOutfitKeys;
            for (int k = 0; k < kinds.Length; k++)
            {
                string kind = kinds[k];
                OutfitSpec spec = t.Outfits.Outfits[kind];
                KitSet[] own = OutfitSets(t, memo, kind);
                for (int i = 0; i < own.Length; i++)
                {
                    bool some = false;
                    double[] designs = own[i].Designs;
                    for (int d = 0; d < designs.Length && !some; d++) some = JsObj.At(spec.Designs, designs[d])?.LevelOnly != true;
                    if (!some) continue;
                    var entry = new PickableSet();
                    entry.Set("kind", kind).Set("key", own[i].Key).Set("name", own[i].Name).Set("faction", spec.Faction ?? "ring");
                    sets.Add(entry);
                }
            }
            var grouped = new List<PickableSet>();
            string[] factions = t.Outfits.FactionKeys;
            for (int f = 0; f < factions.Length; f++) for (int i = 0; i < sets.Count; i++) if (sets[i].Faction == factions[f]) grouped.Add(sets[i]);
            return grouped.ToArray();
        }

        /// <summary>firstDesignOf(kind, key) (outfits.js:3800): the first design of a set a builder may put on; null (undefined) for a set of none.</summary>
        public static double? FirstDesignOf(Tables t, OutfitsMemo memo, string kind, string key)
        {
            KitSet[] sets = OutfitSets(t, memo, kind);
            KitSet set = Must(FindSet(sets, key) ?? (sets.Length > 0 ? sets[0] : null), "the set");
            OutfitDesign[] designs = DesignsOf(t, kind);
            double[] list = set.Designs;
            for (int i = 0; i < list.Length; i++) if (JsObj.At(designs, list[i])?.LevelOnly != true) return list[i];
            return list.Length > 0 ? list[0] : (double?)null;
        }

        /// <summary>The figures of `protection` at the first region named that it has (`at` of setCard, outfits.js:3814): a fresh `{ blunt, cut, pierce }`.</summary>
        private static JsRecord FiguresAt(TableRecord protection, params string[] names)
        {
            TableRecord regions = JsObj.Rec(protection, "regions");
            TableRecord own = null;
            for (int i = 0; i < names.Length && own == null; i++)
            {
                object found = JsObj.Val(regions, names[i]);
                if (JsObj.Truthy(found)) own = (TableRecord)found;
            }
            return new JsRecord()
                .Set("blunt", (object)JsObj.Num(own, "blunt") ?? JsObj.Raw(protection, "blunt"))
                .Set("cut", (object)JsObj.Num(own, "cut") ?? JsObj.Raw(protection, "cut"))
                .Set("pierce", (object)JsObj.Num(own, "pierce") ?? JsObj.Raw(protection, "pierce"));
        }

        /// <summary>
        /// setCard(kind, key, bodyKg = 75) (outfits.js:3809): a set's card for a man of `bodyKg`: weight, movement, the share of each harm stopped on
        /// the trunk, head and arms, the helmet's mass and face, the finishes. A key no set has is the first set's.
        /// </summary>
        public static KitCard SetCard(Tables t, OutfitsMemo memo, string kind, string key, double bodyKg = 75)
        {
            KitSet[] sets = OutfitSets(t, memo, kind);
            KitSet set = Must(FindSet(sets, key) ?? (sets.Length > 0 ? sets[0] : null), "the set");
            TableRecord spec = SetSpec(t, memo, kind, set.Key);
            UnderArmourSpec under = JsObj.At(t.Outfits.UnderArmour, JsObj.Str(spec, "under"));
            TableRecord protection = LayeredProtection(t, JsRecord.Copy(memo.NoProtection).Spread(JsObj.Val(spec, "protection")), under);
            OutfitDesign[] designs = DesignsOf(t, kind);
            // (`look` is read only where the source reads it: a set whose first design is missing throws there, as `look.head` does.)
            OutfitDesign look = JsObj.At(designs, set.Designs.Length > 0 ? set.Designs[0] : double.NaN);
            TableRecord helmet = JsObj.Rec(spec, "helmet") ?? JsObj.At(t.Outfits.Helmets, Must(look, "the set's first design").Head?.Kind);
            string face;
            if (helmet != null && JsObj.NaNum(helmet, "mass") > 0.5)
                face = JsObj.Str(helmet, "face") ?? (JsObj.Truthy(JsObj.Val(Must(look, "the set's first design").Head, "mask")) ? "closed" : "open");
            else face = "bare";
            int finishes = 0;
            for (int i = 0; i < set.Designs.Length; i++) if (JsObj.At(designs, set.Designs[i])?.LevelOnly != true) finishes++;
            var card = new KitCard();
            card.Set("kind", kind).Set("key", set.Key).Set("name", set.Name).Set("blurb", set.Blurb).Set("faction", JsObj.Str(spec, "faction") ?? "ring")
                .Set("kg", ((JsObj.Num(spec, "extraMass") ?? 0) + (under?.ExtraMass ?? 0)) * bodyKg).Set("movement", JsObj.Str(spec, "movement") ?? "excellent")
                .Set("torso", FiguresAt(protection, "torso")).Set("head", FiguresAt(protection, "head")).Set("arm", FiguresAt(protection, "UpperArm", "limb"))
                .Set("helmetKg", JsObj.Num(helmet, "mass") ?? 0).Set("face", face).Set("finishes", (double)finishes);
            return card;
        }

        // ---- outfits.js:3829 outfitOf ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// outfitOf(inputs) (outfits.js:3829): the outfit a fighter wears: its kind (boxing for none or an unknown one), design (clamped to the outfit's),
        /// set, the set's spec, and the look (the design with the helmet slot's head, the arm slot's arms, the chosen finish and an army's paint).
        /// </summary>
        public static OutfitWorn OutfitOf(Tables t, OutfitsMemo memo, IOutfitInputs inputs)
        {
            OutfitChoice outfit = inputs.Outfit;
            string kind = OutfitOf(t, outfit?.Kind) != null ? outfit.Kind : "boxing";
            OutfitDesign[] designs = t.Outfits.Outfits[kind].Designs;
            double design = Js.Max(0, Js.Min(designs.Length - 1, outfit?.Design ?? 0));
            KitSet set = SetOfDesign(t, memo, kind, design);
            HelmPiece helm = WornHelm(t, memo, inputs);
            OutfitDesign own = JsObj.At(designs, design);
            TableRecord drawn;
            if (outfit != null && outfit.BareHead) drawn = JsRecord.Copy(own).Set("head", null);
            else if (helm != null) drawn = JsRecord.Copy(own).Set("head", helm.Head);
            else drawn = own;
            ArmPiece arms = ArmsChanged(t, memo, inputs, kind, design);
            TableRecord armed = arms != null ? JsRecord.Copy(drawn).Set("armor", JsRecord.Copy(JsObj.Val(drawn, "armor")).Set("arms", arms.Table)) : drawn;
            var worn = new OutfitWorn();
            worn.Set("kind", kind).Set("design", design).Set("set", Must(set, "the set").Key).Set("spec", SetSpec(t, memo, kind, set.Key))
                .Set("look", (object)PaintedLook(FinishedLook(t, kind, outfit, armed), outfit?.Paint) ?? JsUndefined.Value);
            return worn;
        }
    }
}
