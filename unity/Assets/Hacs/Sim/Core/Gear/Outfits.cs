// src/outfits.js's functions (slice C6b.2), in the source's order, over four files: this one (the covers, finishes, heels, headgear, the random
// picks, factions, sets and cards, outfitOf), Outfits.Slots.cs (the helmet and arm slots, armour tiers), Outfits.Traits.cs (helmets, the layer under a
// kit, gearTraits) and Outfits.Rags.cs. Its tables are OutfitsTables (C6a, t.Outfits) and OutfitSetsTables (C4c, t.OutfitSets); ARMOR_KINDS and
// coverage.js are C4a's (Hacs.Sim.Armour), weapons.js and loadout.js C6b.1's. Behaviour is the source's, its bugs too (PARITY.md, source quirks).
// Every object is of its JS kind's class: a set's spec an OutfitSpec, a protection an OutfitProtection, a guard an OutfitGuard, gaps OutfitGaps,
// a helmet a HelmetSpec, a look an OutfitDesign (made with the classes' JsWith/JsLiteral, keys in the source's order), gearTraits' the state's
// GearTraits; the module's own results are OutfitsTypes.cs's. The module's private constants the port spells out (GAUNTLETS, HELM_SLOT_MIN_KG,
// HELM_SLOT_BODY_KG, the heel constants, NO_PROTECTION, NO_HELMET) are checked against the source text by the golden
// (Tools~/golden/outfits-fns.mjs); ARM_REGION and NO_ARMS through what they make. Its memos are the world's (world.Memo): setSpecs E0's [Memo]
// MemoTables.SetSpecs, the rest and the NO_* objects MemoTables.Outfits; every function that reaches one takes the MemoTables.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using Hacs.Sim.Body;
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

        // ---- reading and making the objects -------------------------------------------------------------------------------------------------

        private static string Num(double x) => Js.NumberToString(x);

        private static OutfitSpec OutfitOf(Tables t, string kind) => JsObj.At(t.Outfits.Outfits, kind);

        /// <summary>`OUTFITS[kind].designs`: a TypeError for a kind that is not an outfit.</summary>
        private static OutfitDesign[] DesignsOf(Tables t, string kind) =>
            (OutfitOf(t, kind) ?? throw new InvalidOperationException("outfits.js: OUTFITS[" + kind + "] is undefined (TypeError in JS)")).Designs;

        private static T Must<T>(T value, string what) where T : class =>
            value ?? throw new InvalidOperationException("outfits.js: " + what + " is undefined (TypeError in JS)");

        /// <summary>`o.key` of a number field that a record may lack (a fresh `{}` spread, a patch): the value where the key holds one, else null (undefined).</summary>
        private static double? Figure(TableRecord o, string key, double value) => o != null && !o.IsUndefined(key) ? value : (double?)null;

        /// <summary>A value for JsWith/JsLiteral: null is the key holding undefined.</summary>
        private static object Undef(object value) => value ?? JsValue.Undefined;

        /// <summary>A number for JsWith/JsLiteral where the source may write undefined (null).</summary>
        private static object Undef(double? value) => value.HasValue ? (object)value.Value : JsValue.Undefined;

        /// <summary>JS truthiness of a JsValue.</summary>
        private static bool Truthy(JsValue v)
        {
            switch (v.Kind)
            {
                case JsKind.Bool: return v.Bool;
                case JsKind.Number: return v.Number != 0 && !double.IsNaN(v.Number);
                case JsKind.String: return v.Text.Length > 0;
                case JsKind.Object: return true;
                default: return false;
            }
        }

        /// <summary>`{ ...a, ...b }` of two protections, b perhaps undefined (null: a's keys only).</summary>
        private static OutfitProtection Spread(OutfitProtection a, OutfitProtection b) => b == null ? OutfitProtection.JsWith(a) : OutfitProtection.JsSpread(a, b);

        /// <summary>`{ ...a, ...b }` of two guards, either perhaps undefined (null).</summary>
        private static OutfitGuard Spread(OutfitGuard a, OutfitGuard b) =>
            a == null ? (b == null ? OutfitGuard.JsLiteral() : OutfitGuard.JsWith(b)) : b == null ? OutfitGuard.JsWith(a) : OutfitGuard.JsSpread(a, b);

        /// <summary>`{ blunt, cut, pierce, deflects }`: a guard's figures as a literal (a null figure the key holding undefined).</summary>
        private static OutfitGuard GuardOf(double? blunt, double? cut, double? pierce, bool? deflects)
        {
            if (!deflects.HasValue) return OutfitGuard.JsLiteral(("blunt", Undef(blunt)), ("cut", Undef(cut)), ("pierce", Undef(pierce)));
            return OutfitGuard.JsLiteral(("blunt", Undef(blunt)), ("cut", Undef(cut)), ("pierce", Undef(pierce)), ("deflects", deflects.Value));
        }

        /// <summary>A JS object of guards made key by key in code (`regions[k] = v`, `delete regions[k]`), then made a TableMap.</summary>
        private sealed class Guards
        {
            private readonly List<string> _keys = new List<string>();
            private readonly List<OutfitGuard> _values = new List<OutfitGuard>();

            /// <summary>`{ ...from }` (null: `{}`).</summary>
            public Guards(TableMap<OutfitGuard> from = null)
            {
                if (from == null) return;
                for (int i = 0; i < from.Count; i++) Set(from.KeyAt(i), from.ValueAt(i));
            }

            public int Count => _keys.Count;
            public string KeyAt(int i) => _keys[i];

            public OutfitGuard this[string key]
            {
                get
                {
                    int at = _keys.IndexOf(key);
                    return at >= 0 ? _values[at] : null;
                }
            }

            public void Set(string key, OutfitGuard value)
            {
                int at = _keys.IndexOf(key);
                if (at >= 0) _values[at] = value;
                else
                {
                    _keys.Add(key);
                    _values.Add(value);
                }
            }

            public void Delete(string key)
            {
                int at = _keys.IndexOf(key);
                if (at < 0) return;
                _keys.RemoveAt(at);
                _values.RemoveAt(at);
            }

            public TableMap<OutfitGuard> ToMap() => new TableMap<OutfitGuard>(_keys.ToArray(), _values.ToArray(), null);
        }

        // ---- outfits.js:66 the armour's metal ------------------------------------------------------------------------------------------------

        private static double ProofOf(Tables t, string metal) => JsObj.At(t.Outfits.ArmourMetals, metal)?.Proof ?? 1;

        /// <summary>
        /// tempered(protection, metal, to = null) (outfits.js:66): a kit's figures in its own metal; the parts in `to` only (`metalTo`), else all.
        /// The protection itself where the metal is iron's proof.
        /// </summary>
        private static OutfitProtection Tempered(Tables t, OutfitProtection protection, string metal, string[] to)
        {
            if (ProofOf(t, metal) == 1) return protection;
            bool Within(string key) => to == null || JsObj.Includes(to, key);
            TableMap<OutfitGuard> own = protection.Regions;
            TableMap<OutfitGuard> regions = null;
            if (own != null)
            {
                var made = new Guards();
                for (int i = 0; i < own.Count; i++) made.Set(own.KeyAt(i), Within(own.KeyAt(i)) ? TemperFigures(t, own.ValueAt(i), metal) : own.ValueAt(i));
                regions = made.ToMap();
            }
            OutfitProtection from = Within("torso") ? TemperFigures(t, protection, metal) : protection;
            return regions != null ? OutfitProtection.JsWith(from, ("regions", regions)) : OutfitProtection.JsWith(from);
        }

        private static double Toward(double proof, double was, double now) => proof > 1 ? Js.Max(was, now) : Js.Min(was, now);

        private static double TemperedCut(Tables t, double proof, double cut) =>
            Toward(proof, cut, Js.Round(Weapons.CutOfEdgeProof(t, Weapons.EdgeProofOf(t, cut) * proof) * 1000) / 1000);

        private static double TemperedPierce(Tables t, double proof, double pierce) =>
            Toward(proof, pierce, Js.Round(Weapons.PierceOfPuncture(t, Weapons.PunctureOf(t, pierce) * proof) * 1000) / 1000);

        /// <summary>temperFigures(figures, metal) (outfits.js:74) of a kit's whole: its figures in a metal; the figures themselves where nothing changes.</summary>
        private static OutfitProtection TemperFigures(Tables t, OutfitProtection figures, string metal)
        {
            double proof = ProofOf(t, metal);
            // (A protection has no `worn`.)
            if (proof == 1 || figures == null) return figures;
            var changes = new List<(string Key, object Value)>();
            double? cut = Figure(figures, "cut", figures.Cut), pierce = Figure(figures, "pierce", figures.Pierce);
            if (cut > 0) changes.Add(("cut", TemperedCut(t, proof, cut.Value)));
            if (pierce > 0) changes.Add(("pierce", TemperedPierce(t, proof, pierce.Value)));
            return OutfitProtection.JsWith(figures, changes.ToArray());
        }

        /// <summary>temperFigures(figures, metal) (outfits.js:74) of a region's guard.</summary>
        private static OutfitGuard TemperFigures(Tables t, OutfitGuard figures, string metal)
        {
            double proof = ProofOf(t, metal);
            if (proof == 1 || figures == null || (figures.Worn == true && metal != "bronze")) return figures;
            var changes = new List<(string Key, object Value)>();
            if (figures.Cut > 0) changes.Add(("cut", (double?)TemperedCut(t, proof, figures.Cut.Value)));
            if (figures.Pierce > 0) changes.Add(("pierce", (double?)TemperedPierce(t, proof, figures.Pierce.Value)));
            return OutfitGuard.JsWith(figures, changes.ToArray());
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

        /// <summary>The finish on a piece: `{ ...piece, color: steel, decor, gold: decor.gold }` (each where chosen), as a list for the class's JsWith.</summary>
        private static (string Key, object Value)[] FinishOn(string steel, OutfitDecor decor)
        {
            var changes = new List<(string Key, object Value)>();
            if (JsObj.Truthy(steel)) changes.Add(("color", steel));
            if (decor != null)
            {
                changes.Add(("decor", decor));
                changes.Add(("gold", decor.Gold));
            }
            return changes.ToArray();
        }

        /// <summary>`look[key]` for JsWith: the value, or undefined where the look lacks the key.</summary>
        private static object PieceValue(OutfitDesign look, string key, object piece) => look.IsUndefined(key) ? JsValue.Undefined : piece;

        /// <summary>finishedLook(kind, outfit, look) (outfits.js:200): the look in the chosen steel and decoration where its kit offers them; else the look.</summary>
        private static OutfitDesign FinishedLook(Tables t, string kind, OutfitChoice outfit, OutfitDesign look)
        {
            OutfitFinishes finishes = OutfitOf(t, kind).Finishes;
            if (finishes == null || outfit == null) return look;
            string steel = JsObj.Includes(finishes.Steels, outfit.Steel) ? t.Outfits.SteelFinishes[outfit.Steel].Color : null;
            ArmourDecorSpec chosen = JsObj.Includes(finishes.Decors, outfit.Decor) ? t.Outfits.ArmourDecor[outfit.Decor] : null;
            if (!JsObj.Truthy(steel) && chosen == null) return look;
            OutfitDecor decor = chosen != null ? OutfitDecor.JsLiteral(("kind", chosen.Kind), ("gold", chosen.Gold)) : null;
            // (`look.armor` of no look: a TypeError.)
            Must(look, "look");
            bool Finishes(TableRecord piece, string slot) => piece != null && JsObj.Includes(finishes.Pieces, slot);
            OutfitDesignArmor armor = Finishes(look.Armor, "armor") ? OutfitDesignArmor.JsWith(look.Armor, FinishOn(steel, decor)) : look.Armor;
            OutfitDesignHead head = Finishes(look.Head, "head") ? OutfitDesignHead.JsWith(look.Head, FinishOn(steel, decor)) : look.Head;
            // (A foot only when it is steel: a sabaton, not a boot.)
            OutfitDesignFeet feet = Finishes(look.Feet, "feet") && look.Feet.Kind == "sabaton" ? OutfitDesignFeet.JsWith(look.Feet, FinishOn(steel, decor)) : look.Feet;
            return OutfitDesign.JsWith(look, ("armor", PieceValue(look, "armor", armor)), ("head", PieceValue(look, "head", head)), ("feet", PieceValue(look, "feet", feet)));
        }

        /// <summary>finishOptions(kind) (outfits.js:218): the steel and decoration pickers' [value, label] lists, each null for a kit that offers none.</summary>
        public static FinishOptions FinishOptions(Tables t, string kind)
        {
            OutfitFinishes finishes = OutfitOf(t, kind)?.Finishes;
            if (finishes == null) return new FinishOptions(null, null);
            var steel = new string[finishes.Steels.Length + 1][];
            steel[0] = new[] { "own", "The finish's own" };
            for (int i = 0; i < finishes.Steels.Length; i++) steel[i + 1] = new[] { finishes.Steels[i], t.Outfits.SteelFinishes[finishes.Steels[i]].Label };
            var decor = new string[finishes.Decors.Length + 1][];
            decor[0] = new[] { "none", "None" };
            for (int i = 0; i < finishes.Decors.Length; i++) decor[i + 1] = new[] { finishes.Decors[i], t.Outfits.ArmourDecor[finishes.Decors[i]].Label };
            return new FinishOptions(steel, decor);
        }

        /// <summary>
        /// withFinish(outfit, field, value) (outfits.js:228): a new outfit without `field`, and with it set to `value` unless that is the design's own
        /// ('own', 'none'). A null outfit is `{}`.
        /// </summary>
        public static OutfitChoice WithFinish(OutfitChoice outfit, string field, string value)
        {
            OutfitChoice rest = outfit != null ? outfit.Without(field) : new OutfitChoice();
            if (value == "own" || value == "none") return rest;
            // (A value of none, a string argument's undefined, is set as undefined: `{ ...rest, [field]: undefined }`.)
            return rest.Put(field, Undef(value));
        }

        // ---- outfits.js:280 ----------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// gauntletOf(look) (outfits.js:280): the gauntlet a design's harness has (a HAND_WEAR name). (`look.gauntlet`, the design's own, is read
        /// first in the source: no design has one, and OutfitDesign has no such key.)
        /// </summary>
        public static string GauntletOf(OutfitDesign look)
        {
            Must(look, "look");
            string helm = look.Head?.Design ?? look.Head?.Kind;
            return GauntletsOf(helm) ?? (look.Armor?.Kind == "mail" ? "mailMitten" : "mitten");
        }

        // ---- outfits.js:746 heels ------------------------------------------------------------------------------------------------------------

        /// <summary>heelLift(heels, heightM) (outfits.js:746): how far heels lift the body (m); 0 for none.</summary>
        public static double HeelLift(OutfitDesignFeetHeels heels, double heightM)
        {
            if (heels == null) return 0;
            double pitch = heels.Pitch;
            double toeTip = FootPerMetre * heightM * (0.65 + heels.Point);
            return toeTip * JsMath.Sin(pitch) - HeelSoleBelowAnkle * (1 - JsMath.Cos(pitch)) + (heels.Platform ?? 0);
        }

        /// <summary>heelFooting(heels) (outfits.js:754): footing in heels pitched this far (1 for none).</summary>
        public static double HeelFooting(Tables t, OutfitDesignFeetHeels heels) =>
            heels != null ? Js.Max(0.3, 1 - t.Outfits.HeelFootingPerRadian * heels.Pitch) : 1;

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
        /// randomColors(kind, random) (outfits.js:3649): `{ top, bottom }` (inputs.outfit.colors, BodyOutfitColors) from the outfit's palette (a key
        /// only where the palette names one; a name CLOTH_COLORS lacks holds undefined); `{}` for a kit with none. Draws one number from
        /// <paramref name="random"/> where there is a palette.
        /// </summary>
        public static BodyOutfitColors RandomColors(Tables t, string kind, Rng random)
        {
            string[][] palette = OutfitOf(t, kind)?.Palette;
            if (palette == null || palette.Length == 0) return BodyOutfitColors.JsLiteral();
            string[] pair = palette[(int)Math.Floor(random.Next() * palette.Length)];
            string top = pair.Length > 0 ? pair[0] : null, bottom = pair.Length > 1 ? pair[1] : null;
            TableMap<string> cloth = t.Outfits.ClothColors;
            var colors = new List<(string Key, object Value)>();
            if (JsObj.Truthy(top)) colors.Add(("top", cloth.ContainsKey(top) ? cloth[top] : (object)JsValue.Undefined));
            if (JsObj.Truthy(bottom)) colors.Add(("bottom", cloth.ContainsKey(bottom) ? cloth[bottom] : (object)JsValue.Undefined));
            return BodyOutfitColors.JsLiteral(colors.ToArray());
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

        // ---- outfits.js:3676 paintedLook --------------------------------------------------------------------------------------------------------

        /// <summary>The field a record's class binds `key` to (its [Js] key), or null.</summary>
        private static FieldInfo FieldOf(Type type, string key)
        {
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                var js = (JsAttribute)Attribute.GetCustomAttribute(fields[i], typeof(JsAttribute));
                if (js != null && js.Key == key) return fields[i];
            }
            return null;
        }

        /// <summary>
        /// `{ ...record, key: value }` for a record of a look's whatever class (the look's pieces, and the pieces in them: paint names its path at
        /// run time), by the class's own JsWith; a value is wrapped as a JsValue where the class holds one so. `{ ...record }` with no key.
        /// </summary>
        private static TableRecord RecordWith(TableRecord record, string key, object value)
        {
            Type type = record.GetType();
            var changes = new (string Key, object Value)[key == null ? 0 : 1];
            if (key != null)
            {
                FieldInfo field = FieldOf(type, key);
                if (field != null && field.FieldType == typeof(JsValue) && !(value is JsValue))
                    value = value is string s ? JsValue.Of(s) : JsValue.OfObject(value);
                changes[0] = (key, value);
            }
            MethodInfo with = type.GetMethod("JsWith", BindingFlags.Public | BindingFlags.Static);
            return (TableRecord)with.Invoke(null, new object[] { record, changes });
        }

        /// <summary>`typeof x === 'object'` of a value paint finds on its path (null aside: tested first). An array is one too, but no class holds an array as an object.</summary>
        private static TableRecord PaintObject(object x)
        {
            if (x is Array) throw new InvalidOperationException("outfits.js paintedLook: a paint path through an array (copied as an object in JS) has no typed form");
            return x as TableRecord;
        }

        /// <summary>
        /// The rest of a paint path from `at` (a copy made for this look): each object on it copied (`at[rest[i]] = { ...at[rest[i]] }`), then a
        /// string at its end set to the colour; at an end that is not an object, the copies made so far and nothing more (`at = null; break`).
        /// </summary>
        private static TableRecord PaintAlong(TableRecord at, string[] parts, int index, string colour)
        {
            string key = parts[index];
            if (index == parts.Length - 1) return at.Get(key) is string && !at.IsUndefined(key) ? RecordWith(at, key, colour) : at;
            object next = at.Get(key);
            TableRecord inner = next == null ? null : PaintObject(next);
            if (inner == null) return at;
            return RecordWith(at, key, PaintAlong(RecordWith(inner, null, null), parts, index + 1, colour));
        }

        /// <summary>
        /// paintedLook(look, paint) (outfits.js:3676): the look with a theme's paint on it (each `paint` path's string field set to its colour, the
        /// pieces on the path copied: a design's own objects are shared by every man in it); the look itself without paint.
        /// </summary>
        private static OutfitDesign PaintedLook(OutfitDesign look, TableMap<string> paint)
        {
            if (paint == null || look == null) return look;
            TableRecord painted = OutfitDesign.JsWith(look);
            for (int p = 0; p < paint.Count; p++)
            {
                string colour = paint.ValueAt(p);
                string[] parts = paint.KeyAt(p).Split('.');
                string piece = parts[0];
                object current = painted.Get(piece);
                if (parts.Length < 2 || current == null || PaintObject(current) == null) continue;
                // (A piece copied once, then its fields set.)
                TableRecord copy = ReferenceEquals(current, look.Get(piece)) ? RecordWith((TableRecord)current, null, null) : (TableRecord)current;
                painted = RecordWith(painted, piece, PaintAlong(copy, parts, 1, colour));
            }
            return (OutfitDesign)painted;
        }

        // ---- outfits.js:3745 factions ----------------------------------------------------------------------------------------------------------

        /// <summary>factionOf(inputs) (outfits.js:3745): a character's faction as set (`inputs.faction`, a FACTIONS key), else his outfit's, else 'ring'.</summary>
        public static string FactionOf(Tables t, MemoTables memo, IOutfitInputs inputs)
        {
            if (JsObj.At(t.Outfits.Factions, inputs.Faction) != null) return inputs.Faction;
            return OutfitOf(t, memo, inputs).Spec.Faction ?? "ring";
        }

        // ---- outfits.js:3754 sets ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// outfitSets(kind) (outfits.js:3754): the sets an outfit is worn in (the same list each call, memoised per world; read-only): those listed
        /// for it (OUTFIT_SETS, a set's null blurb the outfit's, else ''), else one, `own`, of all its designs.
        /// </summary>
        public static IReadOnlyList<KitSet> OutfitSets(Tables t, MemoTables memo, string kind)
        {
            OutfitsMemo own = memo.Outfits;
            string id = kind ?? "undefined";
            if (own.SetsByKind.TryGetValue(id, out ReadOnlyCollection<KitSet> known)) return known;
            OutfitSpec spec = OutfitOf(t, kind);
            OutfitSet[] listed = JsObj.At(t.OutfitSets.OutfitSets, kind);
            OutfitBlurb blurb = JsObj.At(t.OutfitSets.OutfitBlurbs, kind);
            JsValue kitBlurb = blurb != null ? JsValue.OfObject(blurb) : JsValue.Of("");
            KitSet[] sets;
            if (listed != null)
            {
                sets = new KitSet[listed.Length];
                for (int i = 0; i < listed.Length; i++)
                {
                    OutfitSet set = listed[i];
                    var keys = new List<string>(set.Keys);
                    if (!keys.Contains("blurb")) keys.Add("blurb");
                    sets[i] = new KitSet(keys.ToArray(), set.Key, set.Designs, set.Name, set.Blurb != null ? JsValue.OfObject(set.Blurb) : kitBlurb, set.Patch);
                }
            }
            else
            {
                spec = Must(spec, "OUTFITS[" + kind + "]");
                var designs = new double[spec.Designs.Length];
                for (int i = 0; i < designs.Length; i++) designs[i] = i;
                sets = new[] { new KitSet(new[] { "key", "name", "blurb", "designs", "patch" }, "own", designs, spec.Label, kitBlurb, OutfitSetPatch.JsLiteral()) };
            }
            var made = new ReadOnlyCollection<KitSet>(sets);
            own.SetsByKind[id] = made;
            return made;
        }

        private static KitSet FindSet(IReadOnlyList<KitSet> sets, string key)
        {
            for (int i = 0; i < sets.Count; i++) if (sets[i].Key == key) return sets[i];
            return null;
        }

        /// <summary>setOfDesign(kind, design) (outfits.js:3765): the set a design belongs to (the first, for a design no set lists).</summary>
        public static KitSet SetOfDesign(Tables t, MemoTables memo, string kind, double design)
        {
            IReadOnlyList<KitSet> sets = OutfitSets(t, memo, kind);
            for (int i = 0; i < sets.Count; i++) if (JsObj.Includes(sets[i].Designs, design)) return sets[i];
            return sets.Count > 0 ? sets[0] : null;
        }

        /// <summary>
        /// INTERIM (C6b.2 report, gen-outfitsets): an OUTFIT_SETS patch's `helmet` as the spec's kind, HelmetSpec (gen-outfitsets types it
        /// OutfitSetPatchHelmet): one per patch object per world, so a set's spec hands out the same object every time as the source hands out the
        /// patch's own. Goes when the patch is typed with the spec's classes.
        /// </summary>
        public static HelmetSpec HelmetOfPatch(MemoTables memo, OutfitSetPatchHelmet helmet)
        {
            if (helmet == null) return null;
            OrderedMap<object, TableRecord> kinds = memo.Outfits.PatchKinds;
            if (kinds.TryGetValue(helmet, out TableRecord known)) return (HelmetSpec)known;
            var entries = new (string Key, object Value)[helmet.Keys.Count];
            for (int i = 0; i < entries.Length; i++) entries[i] = (helmet.Keys[i], helmet.IsUndefined(helmet.Keys[i]) ? JsValue.Undefined : helmet.Get(helmet.Keys[i]));
            HelmetSpec made = HelmetSpec.JsLiteral(entries);
            kinds[helmet] = made;
            return made;
        }

        /// <summary>INTERIM (C6b.2 report, gen-outfitsets): an OUTFIT_SETS patch's `gaps` as the spec's kind, OutfitGaps; as <see cref="HelmetOfPatch"/>.</summary>
        public static OutfitGaps GapsOfPatch(MemoTables memo, OutfitSetPatchGaps gaps)
        {
            if (gaps == null) return null;
            OrderedMap<object, TableRecord> kinds = memo.Outfits.PatchKinds;
            if (kinds.TryGetValue(gaps, out TableRecord known)) return (OutfitGaps)known;
            var entries = new (string Key, object Value)[gaps.Keys.Count];
            for (int i = 0; i < entries.Length; i++)
            {
                string key = gaps.Keys[i];
                object value = gaps.IsUndefined(key) ? JsValue.Undefined : key == "mail" ? JsValue.OfObject(gaps.Mail) : gaps.Get(key);
                entries[i] = (key, value);
            }
            OutfitGaps made = OutfitGaps.JsLiteral(entries);
            kinds[gaps] = made;
            return made;
        }

        /// <summary>
        /// patchedProtection(base = {}, patch) (outfits.js:3771): the outfit's protection with a set's over it, region by region. `base` null is the
        /// default's fresh `{}`; a null patch gives base itself.
        /// </summary>
        private static OutfitProtection PatchedProtection(OutfitProtection baseProtection, OutfitSetPatchProtection patch)
        {
            OutfitProtection b = baseProtection ?? OutfitProtection.JsLiteral();
            if (patch == null) return b;
            TableMap<OutfitSetGuard> patchRegions = patch.Regions;
            var regions = new Guards(b.Regions);
            if (patchRegions != null)
            {
                for (int i = 0; i < patchRegions.Count; i++)
                {
                    OutfitSetGuard own = patchRegions.ValueAt(i);
                    var changes = new (string Key, object Value)[own == null ? 0 : own.Keys.Count];
                    for (int k = 0; k < changes.Length; k++) changes[k] = (own.Keys[k], own.IsUndefined(own.Keys[k]) ? JsValue.Undefined : own.Get(own.Keys[k]));
                    OutfitGuard under = JsObj.At(b.Regions, patchRegions.KeyAt(i));
                    regions.Set(patchRegions.KeyAt(i), under != null ? OutfitGuard.JsWith(under, changes) : OutfitGuard.JsLiteral(changes));
                }
            }
            // `{ ...base.bullet, ...patch.bullet }`.
            OutfitSetPatchProtectionBullet patchBullet = patch.Bullet;
            var bulletChanges = new (string Key, object Value)[patchBullet == null ? 0 : patchBullet.Keys.Count];
            for (int k = 0; k < bulletChanges.Length; k++)
                bulletChanges[k] = (patchBullet.Keys[k], patchBullet.IsUndefined(patchBullet.Keys[k]) ? JsValue.Undefined : patchBullet.Get(patchBullet.Keys[k]));
            OutfitProtectionBullet bullet = b.Bullet != null ? OutfitProtectionBullet.JsWith(b.Bullet, bulletChanges) : OutfitProtectionBullet.JsLiteral(bulletChanges);
            bool withRegions = b.Regions != null || patchRegions != null;
            TableMap<OutfitGuard> merged = withRegions ? regions.ToMap() : null;
            // `{ ...base, ...patch, bullet, ...(regions) }`: the patch's keys in its order, its bullet and regions the merged ones.
            var all = new List<(string Key, object Value)>();
            for (int i = 0; i < patch.Keys.Count; i++)
            {
                string key = patch.Keys[i];
                if (key == "bullet") all.Add((key, bullet));
                else if (key == "regions") all.Add((key, withRegions ? merged : (object)JsValue.Undefined));
                else all.Add((key, patch.IsUndefined(key) ? JsValue.Undefined : patch.Get(key)));
            }
            all.Add(("bullet", bullet));
            if (withRegions) all.Add(("regions", merged));
            return OutfitProtection.JsWith(b, all.ToArray());
        }

        /// <summary>
        /// setSpec(kind, key) (outfits.js:3780): an outfit as worn in one of its sets, memoised per world (the same object each time, in
        /// MemoTables.SetSpecs): the OUTFITS object itself for no such set, or a lone set with an empty patch; else
        /// `{ ...spec, ...patch, label: set.name, protection }`.
        /// </summary>
        public static OutfitSpec SetSpec(Tables t, MemoTables memo, string kind, string key)
        {
            string id = (kind ?? "undefined") + "/" + (key ?? "undefined");
            if (memo.SetSpecs.TryGetValue(id, out OutfitSpec known)) return known;
            OutfitSpec spec = OutfitOf(t, kind);
            IReadOnlyList<KitSet> sets = OutfitSets(t, memo, kind);
            KitSet set = FindSet(sets, key);
            OutfitSetPatch patch = set?.Patch;
            OutfitSpec made;
            if (set == null || ((patch == null || patch.Keys.Count == 0) && sets.Count == 1)) made = spec;
            else
            {
                Must(spec, "OUTFITS[" + kind + "]");
                OutfitProtection protection = PatchedProtection(spec.Protection, patch?.Protection);
                var changes = new List<(string Key, object Value)>();
                for (int i = 0; patch != null && i < patch.Keys.Count; i++)
                {
                    string k = patch.Keys[i];
                    object value;
                    if (patch.IsUndefined(k)) value = JsValue.Undefined;
                    else if (k == "helmet") value = HelmetOfPatch(memo, patch.Helmet);
                    else if (k == "gaps") value = GapsOfPatch(memo, patch.Gaps);
                    // (Its place the patch's; its value the merged one, set below.)
                    else if (k == "protection") value = protection;
                    else value = patch.Get(k);
                    changes.Add((k, value));
                }
                changes.Add(("label", set.Name));
                changes.Add(("protection", protection));
                made = OutfitSpec.JsWith(spec, changes.ToArray());
            }
            memo.SetSpecs[id] = made;
            return made;
        }

        /// <summary>pickableSets() (outfits.js:3792): every set the builders offer, grouped by faction in FACTION_KEYS order (fresh objects).</summary>
        public static PickableSet[] PickableSets(Tables t, MemoTables memo)
        {
            var sets = new List<PickableSet>();
            string[] kinds = t.Outfits.PickableOutfitKeys;
            for (int k = 0; k < kinds.Length; k++)
            {
                string kind = kinds[k];
                OutfitSpec spec = t.Outfits.Outfits[kind];
                IReadOnlyList<KitSet> own = OutfitSets(t, memo, kind);
                for (int i = 0; i < own.Count; i++)
                {
                    bool some = false;
                    double[] designs = own[i].Designs;
                    for (int d = 0; d < designs.Length && !some; d++) some = JsObj.At(spec.Designs, designs[d])?.LevelOnly != true;
                    if (!some) continue;
                    sets.Add(new PickableSet(kind, own[i].Key, own[i].Name, spec.Faction ?? "ring"));
                }
            }
            var grouped = new List<PickableSet>();
            string[] factions = t.Outfits.FactionKeys;
            for (int f = 0; f < factions.Length; f++) for (int i = 0; i < sets.Count; i++) if (sets[i].Faction == factions[f]) grouped.Add(sets[i]);
            return grouped.ToArray();
        }

        /// <summary>firstDesignOf(kind, key) (outfits.js:3800): the first design of a set a builder may put on; null (undefined) for a set of none.</summary>
        public static double? FirstDesignOf(Tables t, MemoTables memo, string kind, string key)
        {
            IReadOnlyList<KitSet> sets = OutfitSets(t, memo, kind);
            KitSet set = Must(FindSet(sets, key) ?? (sets.Count > 0 ? sets[0] : null), "the set");
            OutfitDesign[] designs = DesignsOf(t, kind);
            double[] list = set.Designs;
            for (int i = 0; i < list.Length; i++) if (JsObj.At(designs, list[i])?.LevelOnly != true) return list[i];
            return list.Length > 0 ? list[0] : (double?)null;
        }

        /// <summary>The figures of `protection` at the first region named that it has (`at` of setCard, outfits.js:3814): a fresh `{ blunt, cut, pierce }`.</summary>
        private static OutfitGuard FiguresAt(OutfitProtection protection, params string[] names)
        {
            OutfitGuard own = null;
            for (int i = 0; i < names.Length && own == null; i++) own = JsObj.At(protection.Regions, names[i]);
            return GuardOf(own?.Blunt ?? Figure(protection, "blunt", protection.Blunt), own?.Cut ?? Figure(protection, "cut", protection.Cut),
                own?.Pierce ?? Figure(protection, "pierce", protection.Pierce), null);
        }

        /// <summary>
        /// setCard(kind, key, bodyKg = 75) (outfits.js:3809): a set's card for a man of `bodyKg`: weight, movement, the share of each harm stopped on
        /// the trunk, head and arms, the helmet's mass and face, the finishes. A key no set has is the first set's.
        /// </summary>
        public static KitCard SetCard(Tables t, MemoTables memo, string kind, string key, double bodyKg = 75)
        {
            IReadOnlyList<KitSet> sets = OutfitSets(t, memo, kind);
            KitSet set = Must(FindSet(sets, key) ?? (sets.Count > 0 ? sets[0] : null), "the set");
            OutfitSpec spec = SetSpec(t, memo, kind, set.Key);
            UnderArmourSpec under = JsObj.At(t.Outfits.UnderArmour, spec.Under);
            OutfitProtection protection = LayeredProtection(t, Spread(memo.Outfits.NoProtection, spec.Protection), under);
            OutfitDesign[] designs = DesignsOf(t, kind);
            // (`look` is read only where the source reads it: a set whose first design is missing throws there, as `look.head` does.)
            OutfitDesign look = JsObj.At(designs, set.Designs.Length > 0 ? set.Designs[0] : double.NaN);
            HelmetSpec helmet = spec.Helmet ?? JsObj.At(t.Outfits.Helmets, Must(look, "the set's first design").Head?.Kind);
            string face;
            if (helmet != null && helmet.Mass > 0.5) face = helmet.Face ?? (Truthy(look.Head?.Mask ?? JsValue.Undefined) ? "closed" : "open");
            else face = "bare";
            int finishes = 0;
            for (int i = 0; i < set.Designs.Length; i++) if (JsObj.At(designs, set.Designs[i])?.LevelOnly != true) finishes++;
            return new KitCard(kind, set.Key, set.Name, set.Blurb, spec.Faction ?? "ring", ((spec.ExtraMass ?? 0) + (under?.ExtraMass ?? 0)) * bodyKg,
                spec.Movement ?? "excellent", FiguresAt(protection, "torso"), FiguresAt(protection, "head"), FiguresAt(protection, "UpperArm", "limb"),
                helmet?.Mass ?? 0, face, finishes);
        }

        // ---- outfits.js:3829 outfitOf ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// outfitOf(inputs) (outfits.js:3829): the outfit a fighter wears: its kind (boxing for none or an unknown one), design (clamped to the outfit's),
        /// set, the set's spec, and the look (the design with the helmet slot's head, the arm slot's arms, the chosen finish and an army's paint).
        /// KNOWN GAP (C6b.2 report, gen-outfits): the arm slot's `look.armor.arms` (its table) has no key in OutfitDesignArmor: look.armor is the
        /// fresh copy the source makes, without it.
        /// </summary>
        public static OutfitWorn OutfitOf(Tables t, MemoTables memo, IOutfitInputs inputs)
        {
            OutfitChoice outfit = inputs.Outfit;
            string kind = OutfitOf(t, outfit?.Kind) != null ? outfit.Kind : "boxing";
            OutfitDesign[] designs = t.Outfits.Outfits[kind].Designs;
            double design = Js.Max(0, Js.Min(designs.Length - 1, outfit?.Design ?? 0));
            KitSet set = SetOfDesign(t, memo, kind, design);
            HelmPiece helm = WornHelm(t, memo, inputs);
            OutfitDesign own = JsObj.At(designs, design);
            OutfitDesign drawn;
            if (outfit?.BareHead == true) drawn = own != null ? OutfitDesign.JsWith(own, ("head", null)) : OutfitDesign.JsLiteral(("head", null));
            else if (helm != null) drawn = own != null ? OutfitDesign.JsWith(own, ("head", helm.Head)) : OutfitDesign.JsLiteral(("head", helm.Head));
            else drawn = own;
            ArmPiece arms = ArmsChanged(t, memo, inputs, kind, design);
            OutfitDesign armed = drawn;
            if (arms != null)
            {
                // (`drawn.armor` of no design: a TypeError.)
                OutfitDesignArmor armor = Must(drawn, "the design").Armor;
                armed = OutfitDesign.JsWith(drawn, ("armor", armor != null ? OutfitDesignArmor.JsWith(armor) : OutfitDesignArmor.JsLiteral()));
            }
            return new OutfitWorn(kind, design, Must(set, "the set").Key, SetSpec(t, memo, kind, set.Key), PaintedLook(FinishedLook(t, kind, outfit, armed), outfit?.Paint));
        }
    }
}
