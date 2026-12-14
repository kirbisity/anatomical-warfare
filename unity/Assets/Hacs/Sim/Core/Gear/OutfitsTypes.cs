// The values src/outfits.js's functions take and return that are neither a table's kind nor the state's (slice C6b.2): its own results (the
// cards, the choices, an arm guard as a piece), the seam through which it reads a man's inputs (D10), and the module's per-process objects,
// held per world (D16). Every object here is typed, one class per JS kind, in the generated classes' manner: readonly fields, Object.keys order
// kept (TableRecord), compared by reference. The objects outfits.js makes of the tables' kinds (a set as offered, a set's spec, a protection, a
// guard, gaps, a helmet, a look, a tear) are the tables' classes, made with their JsWith/JsLiteral; a man's outfit is body.js's BodyOutfit
// (gen-body, written in place by the slots); gearTraits' is the state's GearTraits.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Hacs.Sim.Armour;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    /// <summary>The few JS reads outfits.js makes the same way over many kinds.</summary>
    public static class JsObj
    {
        /// <summary>`list.includes(value)` for a string list (null: no list).</summary>
        public static bool Includes(string[] list, string value)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Length; i++) if (list[i] == value) return true;
            return false;
        }

        /// <summary>`list.includes(value)` for a number list: SameValueZero (NaN finds NaN; 0 finds -0).</summary>
        public static bool Includes(double[] list, double value)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Length; i++) if (list[i] == value || (double.IsNaN(list[i]) && double.IsNaN(value))) return true;
            return false;
        }

        /// <summary>`array[index]` for a JS number index: the element, or null (undefined) for one out of range or not a whole number.</summary>
        public static T At<T>(T[] array, double index) where T : class
        {
            if (array == null || double.IsNaN(index) || index < 0 || index >= array.Length || Math.Floor(index) != index) return null;
            return array[(int)index];
        }

        /// <summary>`array[index]` for a JS number index over a read-only list.</summary>
        public static T At<T>(IReadOnlyList<T> list, double index) where T : class
        {
            if (list == null || double.IsNaN(index) || index < 0 || index >= list.Count || Math.Floor(index) != index) return null;
            return list[(int)index];
        }

        /// <summary>`map[key]` for a key that may be undefined (null): TableMap's lookup takes no null.</summary>
        public static V At<V>(TableMap<V> map, string key) => key == null || map == null ? default : map[key];

        /// <summary>JS truthiness of a string (null: undefined or null).</summary>
        public static bool Truthy(string s) => !string.IsNullOrEmpty(s);

        /// <summary>
        /// JSON.stringify(value) of what outfits.js stringifies (a region's figures, a kit's regions): an object's keys in order, a key holding
        /// undefined left out, numbers as Number::toString (NaN and the infinities as null), strings quoted.
        /// </summary>
        public static string Json(object value)
        {
            var text = new TextSink(64);
            WriteJson(text, value);
            return text.Text();
        }

        private static void WriteJson(TextSink text, object value)
        {
            switch (value)
            {
                case null: text.Append("null"); return;
                case JsValue v: WriteJson(text, v.Kind == JsKind.Undefined ? null : TableRead.Unwrap(v)); return;
                case bool b: text.Append(b ? "true" : "false"); return;
                case double d: text.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : Js.NumberToString(d)); return;
                case string s: Quote(text, s); return;
                case TableRecord record:
                {
                    text.Append('{');
                    bool first = true;
                    IReadOnlyList<string> keys = record.Keys;
                    for (int i = 0; i < keys.Count; i++)
                    {
                        if (record.IsUndefined(keys[i])) continue;
                        if (!first) text.Append(',');
                        first = false;
                        Quote(text, keys[i]);
                        text.Append(':');
                        WriteJson(text, record.Get(keys[i]));
                    }
                    text.Append('}');
                    return;
                }
                case Array array:
                {
                    text.Append('[');
                    for (int i = 0; i < array.Length; i++)
                    {
                        if (i > 0) text.Append(',');
                        WriteJson(text, array.GetValue(i));
                    }
                    text.Append(']');
                    return;
                }
                default: throw new InvalidOperationException("JsObj.Json: a value of a kind outfits.js never stringifies: " + value.GetType().Name);
            }
        }

        private static void Quote(TextSink text, string s)
        {
            text.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"' || c == '\\') text.Append('\\').Append(c);
                else if (c < ' ')
                {
                    const string hex = "0123456789abcdef";
                    text.Append("\\u00").Append(hex[c >> 4]).Append(hex[c & 15]);
                }
                else text.Append(c);
            }
            text.Append('"');
        }
    }

    /// <summary>A class of this file: its keys a fixed list (IsKey), its Object.keys those it was made with.</summary>
    public abstract class KitRecord : TableRecord
    {
        private readonly string[] _all;

        protected KitRecord(string[] all, string[] keys, string[] undefinedKeys = null)
        {
            _all = all;
            SetKeys(keys ?? all, undefinedKeys);
        }

        protected override bool IsKey(string key) => Array.IndexOf(_all, key) >= 0;
    }

    /// <summary>
    /// What outfits.js reads of a man's inputs (body.js normaliseInputs' object, or a builder's or a cast's object): `outfit`, `faction`, `sex`,
    /// `heightCm`, `sidearm`, `throwable`, `pistol`, `endlessAmmo`, `gloves`; and for loadout.js (gearTraits :4438) the inputs with the outfit's
    /// kind resolved. `throwable`, `pistol` and `gloves` are tested against undefined (`!== undefined`), so they are JsValues.
    /// </summary>
    // SEAM (C6b.3): body.js's inputs (BodyInputs) implement this, with ILoadoutInputs.
    public interface IOutfitInputs
    {
        /// <summary>
        /// `inputs.outfit` (body.js's, gen-body's BodyOutfit), null where undefined or null; set by setHelmSlot and setArmSlot's
        /// `inputs.outfit ??= { kind: 'boxing', design: 0 }`, which then write it in place.
        /// </summary>
        BodyOutfit Outfit { get; set; }

        string Faction { get; }
        string Sex { get; }

        /// <summary>`inputs.heightCm`, null where undefined or null (`?? 175`).</summary>
        double? HeightCm { get; }

        string Sidearm { get; }
        JsValue Throwable { get; }
        JsValue Pistol { get; }

        /// <summary>`Boolean(inputs.endlessAmmo)`.</summary>
        bool EndlessAmmo { get; }

        JsValue Gloves { get; }

        /// <summary>`{ ...inputs, outfit: { ...inputs.outfit, kind } }` as loadout.js reads it (gearTraits :4438): these inputs with the outfit's kind set.</summary>
        ILoadoutInputs WithOutfitKind(string kind);
    }

    /// <summary>outfitOf's result: `{ kind, design, set, spec, look }`; `Look` the design as drawn (the table's own where unchanged; undefined for none).</summary>
    public sealed class OutfitWorn : KitRecord
    {
        private static string[] All() => new[] { "kind", "design", "set", "spec", "look" };

        public readonly string Kind;
        public readonly double Design;

        /// <summary>
        /// The JS key `set` (outfits.js:3836, the set's key). `new`: it hides TableRecord.SetKey (JS `o.k = v` on a record made in code), which
        /// nothing may call on an OutfitWorn, a result no one writes into; renaming it would move its callers' name for a warning (E4a).
        /// </summary>
        [Js("set")] public new readonly string SetKey;

        public readonly OutfitSpec Spec;
        public readonly OutfitDesign Look;

        public OutfitWorn(string kind, double design, string setKey, OutfitSpec spec, OutfitDesign look)
            : base(All(), null, look == null ? new[] { "look" } : null)
        {
            Kind = kind;
            Design = design;
            SetKey = setKey;
            Spec = spec;
            Look = look;
        }

        protected override object Field(string key)
        {
            switch (key)
            {
                case "kind": return Kind;
                case "design": return Design;
                case "set": return SetKey;
                case "spec": return Spec;
                case "look": return Look;
                default: return null;
            }
        }
    }

    /// <summary>An entry of pickableSets: `{ kind, key, name, faction }`.</summary>
    public sealed class PickableSet : KitRecord
    {
        private static string[] All() => new[] { "kind", "key", "name", "faction" };

        public readonly string Kind;
        public readonly string Key;
        public readonly string Name;
        public readonly string Faction;

        public PickableSet(string kind, string key, string name, string faction) : base(All(), null)
        {
            Kind = kind;
            Key = key;
            Name = name;
            Faction = faction;
        }

        protected override object Field(string key) =>
            key == "kind" ? Kind : key == "key" ? Key : key == "name" ? Name : key == "faction" ? Faction : null;
    }

    /// <summary>An entry of helmChoices or armChoices: `{ kind, design, key, name, faction, kg, tier }`.</summary>
    public sealed class SlotChoice : KitRecord
    {
        private static string[] All() => new[] { "kind", "design", "key", "name", "faction", "kg", "tier" };

        public readonly string Kind;
        public readonly double Design;
        public readonly string Key;
        public readonly string Name;
        public readonly string Faction;
        public readonly double Kg;
        public readonly string Tier;

        public SlotChoice(string kind, double design, string key, string name, string faction, double kg, string tier) : base(All(), null)
        {
            Kind = kind;
            Design = design;
            Key = key;
            Name = name;
            Faction = faction;
            Kg = kg;
            Tier = tier;
        }

        protected override object Field(string key)
        {
            switch (key)
            {
                case "kind": return Kind;
                case "design": return Design;
                case "key": return Key;
                case "name": return Name;
                case "faction": return Faction;
                case "kg": return Kg;
                case "tier": return Tier;
                default: return null;
            }
        }
    }

    /// <summary>helmChoicesByTier / armChoicesByTier's `[tier, choices]`.</summary>
    public sealed class ChoicesOfTier
    {
        public readonly string Tier;
        public readonly SlotChoice[] Choices;

        public ChoicesOfTier(string tier, SlotChoice[] choices)
        {
            Tier = tier;
            Choices = choices;
        }
    }

    /// <summary>
    /// A set's card (setCard) and the worn card (wornCard): `{ kind, key, name, blurb, faction, kg, movement, torso, head, arm, helmetKg, face,
    /// finishes }`, then a changed arm slot's `arms` and `armsSlot`, a changed helm's `helm` (keys in the spreads' order). The figures are guards.
    /// </summary>
    public sealed class KitCard : KitRecord
    {
        private static string[] All() => new[]
        {
            "kind", "key", "name", "blurb", "faction", "kg", "movement", "torso", "head", "arm", "helmetKg", "face", "finishes", "arms", "armsSlot", "helm",
        };

        public readonly string Kind;
        public readonly string Key;
        public readonly string Name;
        public readonly JsValue Blurb;
        public readonly string Faction;
        public readonly double Kg;
        public readonly string Movement;
        public readonly OutfitGuard Torso;
        public readonly OutfitGuard Head;
        public readonly OutfitGuard Arm;
        public readonly double HelmetKg;
        public readonly string Face;
        public readonly double Finishes;
        public readonly string Arms;
        public readonly string ArmsSlot;
        public readonly string Helm;

        public KitCard(string kind, string key, string name, JsValue blurb, string faction, double kg, string movement, OutfitGuard torso, OutfitGuard head,
            OutfitGuard arm, double helmetKg, string face, double finishes) : base(All(), new[]
            {
                "kind", "key", "name", "blurb", "faction", "kg", "movement", "torso", "head", "arm", "helmetKg", "face", "finishes",
            })
        {
            Kind = kind;
            Key = key;
            Name = name;
            Blurb = blurb;
            Faction = faction;
            Kg = kg;
            Movement = movement;
            Torso = torso;
            Head = head;
            Arm = arm;
            HelmetKg = helmetKg;
            Face = face;
            Finishes = finishes;
        }

        private KitCard(KitCard a, string[] keys, double kg, OutfitGuard head, OutfitGuard arm, double helmetKg, string face, string arms, string armsSlot, string helm)
            : base(All(), keys)
        {
            Kind = a.Kind;
            Key = a.Key;
            Name = a.Name;
            Blurb = a.Blurb;
            Faction = a.Faction;
            Movement = a.Movement;
            Torso = a.Torso;
            Finishes = a.Finishes;
            Kg = kg;
            Head = head;
            Arm = arm;
            HelmetKg = helmetKg;
            Face = face;
            Arms = arms;
            ArmsSlot = armsSlot;
            Helm = helm;
        }

        private string[] KeysWith(params string[] more)
        {
            var keys = new List<string>(Keys);
            for (int i = 0; i < more.Length; i++) if (!keys.Contains(more[i])) keys.Add(more[i]);
            return keys.ToArray();
        }

        /// <summary>armedCard's `{ ...card, arms, armsSlot, arm, kg }`.</summary>
        public KitCard WithArms(string arms, string armsSlot, OutfitGuard arm, double kg) =>
            new KitCard(this, KeysWith("arms", "armsSlot", "arm", "kg"), kg, Head, arm, HelmetKg, Face, arms, armsSlot, Helm);

        /// <summary>wornCard's `{ ...card, helm, head, helmetKg, face, kg }`.</summary>
        public KitCard WithHelm(string helm, OutfitGuard head, double helmetKg, string face, double kg) =>
            new KitCard(this, KeysWith("helm", "head", "helmetKg", "face", "kg"), kg, head, Arm, helmetKg, face, Arms, ArmsSlot, helm);

        protected override object Field(string key)
        {
            switch (key)
            {
                case "kind": return Kind;
                case "key": return Key;
                case "name": return Name;
                case "blurb": return Blurb;
                case "faction": return Faction;
                case "kg": return Kg;
                case "movement": return Movement;
                case "torso": return Torso;
                case "head": return Head;
                case "arm": return Arm;
                case "helmetKg": return HelmetKg;
                case "face": return Face;
                case "finishes": return Finishes;
                case "arms": return Arms;
                case "armsSlot": return ArmsSlot;
                case "helm": return Helm;
                default: return null;
            }
        }
    }

    /// <summary>helmCardOf's result: `{ name, kg, face, head }`.</summary>
    public sealed class HelmCard : KitRecord
    {
        private static string[] All() => new[] { "name", "kg", "face", "head" };

        public readonly string Name;
        public readonly double Kg;
        public readonly string Face;
        public readonly OutfitGuard Head;

        public HelmCard(string name, double kg, string face, OutfitGuard head) : base(All(), null)
        {
            Name = name;
            Kg = kg;
            Face = face;
            Head = head;
        }

        protected override object Field(string key) => key == "name" ? Name : key == "kg" ? Kg : key == "face" ? Face : key == "head" ? (object)Head : null;
    }

    /// <summary>
    /// One slot of an arm piece's table: `{ l, r }`, each side's pieces (outfits.js:3974 tableSide) or null: ARMOR_KINDS' own list of pieces (a
    /// data node of the table, by identity), or a lone piece of it in a new array (a node made in code). A snapshot writes them as the JSON they
    /// are, a table's own listed by its path (E4a; SnapshotTables.cs).
    /// </summary>
    public sealed class ArmSides : KitRecord
    {
        private static string[] All() => new[] { "l", "r" };

        public readonly DataNode L;
        public readonly DataNode R;

        public ArmSides(DataNode l, DataNode r) : base(All(), null)
        {
            L = l;
            R = r;
        }

        /// <summary>For the snapshot codec (made from a row, its fields set from it).</summary>
        private ArmSides() : base(All(), null) { }

        protected override object Field(string key) => key == "l" ? L : key == "r" ? R : null;

        /// <summary>This slot as coverage.js reads `arms.upperArm` (an ARMOR_KINDS slot by side: `{ l, r }`, a side null where it has none).</summary>
        internal DataNode AsSlot()
        {
            var sides = new OrderedMap<string, DataNode>();
            sides["l"] = L ?? new DataNode(null, (object)null);
            sides["r"] = R ?? new DataNode(null, (object)null);
            return new DataNode(null, sides);
        }
    }

    /// <summary>
    /// An arm piece's `table`: `{ upperArm: { l, r }, forearm: { l, r } }`. The one type of this JS kind wherever it is held (E3): the piece's
    /// `table`, the look's `armor.arms` (gen-outfits' OutfitDesignArmor.arms, codeOnly) and gearTraits' `cover.arms` (gen-shape's Cover.arms).
    /// A snapshot writes and loads it (E4a): its pieces by the table's identity, a loaded one's <see cref="Sleeves"/> as a made one's.
    /// </summary>
    public sealed class ArmTable : KitRecord
    {
        private static string[] All() => new[] { "upperArm", "forearm" };

        public readonly ArmSides UpperArm;
        public readonly ArmSides Forearm;
        private ArmSleeves _sleeves;

        public ArmTable(ArmSides upperArm, ArmSides forearm) : base(All(), null)
        {
            UpperArm = upperArm;
            Forearm = forearm;
        }

        /// <summary>For the snapshot codec (made from a row, its fields set from it).</summary>
        private ArmTable() : base(All(), null) { }

        protected override object Field(string key) => key == "upperArm" ? UpperArm : key == "forearm" ? (object)Forearm : null;

        /// <summary>
        /// This table as coverageOf's `arms` (outfits.js armPieceOf passes the table: coverage.js reads `arms.upperArm` as it reads an
        /// ARMOR_KINDS slot), made from the sides when first asked.
        /// </summary>
        public ArmSleeves Sleeves => _sleeves ??= new ArmSleeves { UpperArm = UpperArm?.AsSlot(), Forearm = Forearm?.AsSlot() };
    }

    /// <summary>
    /// armPieceOf's piece: `{ kind, design, spec, table, regions, handCover, fists, hands, gaps, extraMass, armour, integral, coverKnown, tier }`;
    /// NO_ARMS (no arm guard) has `{ table, regions, handCover, fists, hands, gaps, extraMass, armour, tier }`.
    /// </summary>
    public sealed class ArmPiece : KitRecord
    {
        private static string[] All() => new[]
        {
            "kind", "design", "spec", "table", "regions", "handCover", "fists", "hands", "gaps", "extraMass", "armour", "integral", "coverKnown", "tier",
        };

        public readonly string Kind;
        public readonly double Design;
        public readonly OutfitSpec Spec;
        public readonly ArmTable Table;
        public readonly TableMap<OutfitGuard> Regions;
        public readonly HandCover HandCover;
        public readonly string Fists;
        public readonly string Hands;
        public readonly OutfitGaps Gaps;
        public readonly double ExtraMass;
        public readonly bool Armour;
        public readonly bool Integral;
        public readonly bool CoverKnown;
        public readonly string Tier;

        public ArmPiece(string kind, double design, OutfitSpec spec, ArmTable table, TableMap<OutfitGuard> regions, HandCover handCover, string fists, string hands,
            OutfitGaps gaps, double extraMass, bool armour, bool integral, bool coverKnown, string tier) : base(All(), null)
        {
            Kind = kind;
            Design = design;
            Spec = spec;
            Table = table;
            Regions = regions;
            HandCover = handCover;
            Fists = fists;
            Hands = hands;
            Gaps = gaps;
            ExtraMass = extraMass;
            Armour = armour;
            Integral = integral;
            CoverKnown = coverKnown;
            Tier = tier;
        }

        /// <summary>NO_ARMS's keys.</summary>
        public ArmPiece(ArmTable table, TableMap<OutfitGuard> regions, HandCover handCover, OutfitGaps gaps)
            : base(All(), new[] { "table", "regions", "handCover", "fists", "hands", "gaps", "extraMass", "armour", "tier" })
        {
            Table = table;
            Regions = regions;
            HandCover = handCover;
            Gaps = gaps;
            ExtraMass = 0;
            Tier = "none";
        }

        protected override object Field(string key)
        {
            switch (key)
            {
                case "kind": return Kind;
                case "design": return Design;
                case "spec": return Spec;
                case "table": return Table;
                case "regions": return Regions;
                case "handCover": return HandCover;
                case "fists": return Fists;
                case "hands": return Hands;
                case "gaps": return Gaps;
                case "extraMass": return ExtraMass;
                case "armour": return Armour;
                case "integral": return Integral;
                case "coverKnown": return CoverKnown;
                case "tier": return Tier;
                default: return null;
            }
        }
    }

    /// <summary>armSlotPieces' result: `{ worn, own }`.</summary>
    public sealed class ArmSlotPieces : KitRecord
    {
        private static string[] All() => new[] { "worn", "own" };

        public readonly ArmPiece Worn;
        public readonly ArmPiece Own;

        public ArmSlotPieces(ArmPiece worn, ArmPiece own) : base(All(), null)
        {
            Worn = worn;
            Own = own;
        }

        protected override object Field(string key) => key == "worn" ? Worn : key == "own" ? (object)Own : null;
    }

    /// <summary>finishOptions' result: `{ steel, decor }`, each a list of [value, label] (null for a kit that offers none).</summary>
    public sealed class FinishOptions : KitRecord
    {
        private static string[] All() => new[] { "steel", "decor" };

        public readonly string[][] Steel;
        public readonly string[][] Decor;

        public FinishOptions(string[][] steel, string[][] decor) : base(All(), null)
        {
            Steel = steel;
            Decor = decor;
        }

        protected override object Field(string key) => key == "steel" ? Steel : key == "decor" ? (object)Decor : null;
    }

    /// <summary>ragStrips' strip: `{ u, angle, length }`.</summary>
    public sealed class RagStrip : KitRecord
    {
        private static string[] All() => new[] { "u", "angle", "length" };

        public readonly double U;
        public readonly double Angle;
        public readonly double Length;

        public RagStrip(double u, double angle, double length) : base(All(), null)
        {
            U = u;
            Angle = angle;
            Length = length;
        }

        protected override object Field(string key) => key == "u" ? U : key == "angle" ? Angle : key == "length" ? (object)Length : null;
    }

    /// <summary>
    /// outfits.js's per-process objects, held per world on world.Memo.Outfits (D16): `setsByKind` (:3752), `armPieces` (:3995), `helmChoiceList`
    /// (:3883) and `armChoiceList` (:4114), all transparent; and the module's constant objects the source hands out by reference: NO_PROTECTION
    /// (:38), NO_HELMET (:4308), NO_ARMS (:4069, made at first use: it holds HAND_COVERS.bare). `setSpecs` (:3778, an identity memo) is E0's
    /// [Memo] MemoTables.SetSpecs. Only Outfits reads and writes these: callers get the objects, never the lists that hold them.
    /// </summary>
    public sealed class OutfitsMemo
    {
        internal readonly OrderedMap<string, ReadOnlyCollection<OutfitSet>> SetsByKind = new OrderedMap<string, ReadOnlyCollection<OutfitSet>>();
        internal readonly OrderedMap<string, ArmPiece> ArmPieces = new OrderedMap<string, ArmPiece>();
        internal ReadOnlyCollection<SlotChoice> HelmChoiceList;
        internal ReadOnlyCollection<SlotChoice> ArmChoiceList;

        /// <summary>outfits.js:38 NO_PROTECTION: `{ blunt: 0, cut: 0, pierce: 0, bullet: { head: 0, torso: 0, limb: 0 } }`.</summary>
        public readonly OutfitProtection NoProtection = OutfitProtection.JsLiteral(("blunt", 0.0), ("cut", 0.0), ("pierce", 0.0),
            ("bullet", OutfitProtectionBullet.JsLiteral(("head", 0.0), ("torso", 0.0), ("limb", 0.0))));

        /// <summary>outfits.js:4308 NO_HELMET: `{ mass: 0, padding: 0, curve: 0 }`.</summary>
        public readonly HelmetSpec NoHelmet = HelmetSpec.JsLiteral(("mass", 0.0), ("padding", 0.0), ("curve", 0.0));

        internal ArmPiece NoArms;

        // FactionOf's answers by (kind, set key), in step with SetSpecs (the faction of the spec a set makes never changes in a world).
        internal readonly System.Collections.Generic.List<string> FactionKinds = new System.Collections.Generic.List<string>();
        internal readonly System.Collections.Generic.List<string> FactionKeys = new System.Collections.Generic.List<string>();
        internal readonly System.Collections.Generic.List<string> FactionNames = new System.Collections.Generic.List<string>();
    }
}
