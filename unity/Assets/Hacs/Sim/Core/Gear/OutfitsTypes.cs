// The values src/outfits.js's functions take and return that are not its tables (slice C6b.2), the seam through which they read a man's inputs
// (D10: named after the JS fields read), and the module's per-process objects, held per world (D7, D15).
//
// The source's results are objects made by spreading table objects of different kinds into one (`{ ...spec, ...patch }`, `{ ...NO_PROTECTION,
// ...spec.protection }`, `{ ...look, head }`), or handing out a table's own object where nothing changed. A result is therefore a JsRecord: a
// fresh JS object (TableRecord's face: its keys in Object.keys order, a key holding `undefined` told from one holding null, `Get` by key),
// whose values are the table objects themselves where the source's are (so identity is kept), boxed numbers and booleans, strings and arrays.
// The named results (OutfitWorn, KitTraits, ArmPiece ...) are JsRecords with typed getters for the keys callers read. A value read where the
// source may hold a table object of one kind or a fresh object of another (a set's spec, a protection, a guard, gaps, a helmet, a look) is a
// TableRecord, read by key through JsObj. Each is compared by reference (ENGINE-DESIGN 3.1).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    /// <summary>JS `undefined` as a value of a JsRecord (Set(key, JsUndefined.Value) makes a key that holds undefined). Immutable: one instance.</summary>
    public sealed class JsUndefined
    {
        public static readonly JsUndefined Value = new JsUndefined();

        private JsUndefined() { }
    }

    /// <summary>
    /// A fresh JS object: its own keys in Object.keys order (integer-like keys first, as JS orders them), each value a boxed double or bool, a string,
    /// a TableRecord (a table's own object, or another JsRecord), an array, or null (JS null); a key may hold undefined (IsUndefined, Get null).
    /// Made by a function in the source's order of `{ ...a, k: v }` (Spread, Set); the source then changes some it has just made (`regions[k] = v`,
    /// `delete out.hung`), and so may the port while it builds one. Once handed out it is read-only, as the tables are: memoised results are shared.
    /// </summary>
    public class JsRecord : TableRecord
    {
        private readonly OrderedMap<string, object> _values = new OrderedMap<string, object>(true);
        private readonly List<string> _undefined = new List<string>();

        /// <summary>`o[key] = value` (an existing key keeps its place); JsUndefined.Value makes it hold undefined.</summary>
        public JsRecord Set(string key, object value)
        {
            if (value is JsUndefined)
            {
                _values[key] = null;
                if (!_undefined.Contains(key)) _undefined.Add(key);
            }
            else
            {
                _values[key] = value;
                _undefined.Remove(key);
            }
            Sync();
            return this;
        }

        /// <summary>`delete o[key]`.</summary>
        public bool Delete(string key)
        {
            _undefined.Remove(key);
            bool had = _values.Remove(key);
            Sync();
            return had;
        }

        /// <summary>
        /// `{ ...this, ...source }`: every own key of the source over this one's, in the source's order (undefined ones too). A null source (undefined,
        /// null) adds nothing. An array spreads its indices ('0', '1', ...); a string or a number adds nothing here (no caller spreads one).
        /// </summary>
        public JsRecord Spread(object source)
        {
            if (source is TableRecord record)
            {
                IReadOnlyList<string> keys = record.Keys;
                for (int i = 0; i < keys.Count; i++) Set(keys[i], JsObj.Raw(record, keys[i]));
            }
            else if (source is Array array)
            {
                for (int i = 0; i < array.Length; i++) Set(Js.NumberToString(i), array.GetValue(i));
            }
            return this;
        }

        /// <summary>`{ ...source }`: a new object.</summary>
        public static JsRecord Copy(object source) => new JsRecord().Spread(source);

        protected override object Field(string key) => _values.TryGetValue(key, out object value) ? value : null;

        private void Sync()
        {
            var keys = new string[_values.Count];
            int i = 0;
            foreach (KeyValuePair<string, object> entry in _values) keys[i++] = entry.Key; // js-for-of
            SetKeys(keys, _undefined.Count > 0 ? _undefined.ToArray() : null);
        }
    }

    /// <summary>JS reads of a value by key on a table object or a JsRecord, as the source writes them (`o?.key`, `x ?? d`, `Boolean(x)`).</summary>
    public static class JsObj
    {
        /// <summary>`o?.[key]` as it is: JsUndefined.Value where the key is absent or holds undefined (or o is nullish), null for null, else the value.</summary>
        public static object Raw(TableRecord o, string key)
        {
            if (o == null || key == null || o.IsUndefined(key)) return JsUndefined.Value;
            return o.Get(key);
        }

        /// <summary>`o?.[key]`, undefined and null alike as null.</summary>
        public static object Val(TableRecord o, string key) => o == null || key == null ? null : o.Get(key);

        /// <summary>`o?.[key]` as a number; null where it is undefined, null or not a number.</summary>
        public static double? Num(TableRecord o, string key) => Val(o, key) is double d ? d : (double?)null;

        /// <summary>`o?.[key]` in arithmetic: undefined (and null, which no table holds where a number is read) as NaN.</summary>
        public static double NaNum(TableRecord o, string key) => Num(o, key) ?? double.NaN;

        public static string Str(TableRecord o, string key) => Val(o, key) as string;

        public static TableRecord Rec(TableRecord o, string key) => Val(o, key) as TableRecord;

        /// <summary>`Boolean(o?.[key])`.</summary>
        public static bool Truthy(TableRecord o, string key) => Truthy(Val(o, key));

        /// <summary>JS truthiness of a value as JsRecord holds it: null, undefined, false, 0, NaN and '' are false; any object is true.</summary>
        public static bool Truthy(object v)
        {
            switch (v)
            {
                case null: return false;
                case JsUndefined _: return false;
                case bool b: return b;
                case double d: return d != 0 && !double.IsNaN(d);
                case string s: return s.Length != 0;
                default: return true;
            }
        }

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

        /// <summary>`map[key]` for a key that may be undefined (null): TableMap's lookup takes no null.</summary>
        public static V At<V>(TableMap<V> map, string key) => key == null || map == null ? default : map[key];

        /// <summary>
        /// JSON.stringify(value) of what outfits.js stringifies (a region's figures): an object's keys in order, a key holding undefined left out,
        /// numbers as Number::toString (NaN and the infinities as null), strings quoted.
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
                case JsUndefined _: text.Append("null"); return;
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

    /// <summary>
    /// `inputs.outfit`: what a man wears, by name (`{ kind, design }`), and what he chose over it: the helmet slot (`helm` { kind, design }, `bareHead`),
    /// the arm slot (`arms` { kind, design }, `bareArms`), a layer under it (`under`), the finish (`steel`, `decor`), an army's paint (`paint`), the rags'
    /// tear (`tear`), and a man's own figures over the kit's (`balance`, `extraMass`, `carriedShare`, `poise`, `courage`, `frenzy`). A JS object: its keys
    /// in order (withFinish spreads it), set and deleted as the source does (setHelmSlot, setArmSlot).
    /// </summary>
    public sealed class OutfitChoice : JsRecord
    {
        public string Kind => JsObj.Str(this, "kind");

        /// <summary>`outfit.design` (a number, or null where undefined).</summary>
        public double? Design => JsObj.Num(this, "design");

        public bool BareHead => JsObj.Truthy(this, "bareHead");
        public bool BareArms => JsObj.Truthy(this, "bareArms");

        /// <summary>`outfit.helm`: `{ kind, design }` of the kit whose helm he wears, or null.</summary>
        public TableRecord Helm => JsObj.Rec(this, "helm");

        /// <summary>`outfit.arms`: `{ kind, design }` of the kit whose arm guard he wears, or null.</summary>
        public TableRecord Arms => JsObj.Rec(this, "arms");

        public string Under => JsObj.Str(this, "under");
        public string Steel => JsObj.Str(this, "steel");
        public string Decor => JsObj.Str(this, "decor");
        public TableRecord Paint => JsObj.Rec(this, "paint");
        public TableRecord Tear => JsObj.Rec(this, "tear");

        /// <summary>`{ kind, design }` as setHelmSlot and setArmSlot write it, and as callers name a kit.</summary>
        public static JsRecord KitRef(string kind, double design) => new JsRecord().Set("kind", kind).Set("design", design);

        /// <summary>`{ ...source }` as an OutfitChoice (its keys and values as they are).</summary>
        public static OutfitChoice From(TableRecord source)
        {
            var choice = new OutfitChoice();
            choice.Spread(source);
            return choice;
        }
    }

    /// <summary>
    /// What outfits.js reads of a man's inputs (body.js normaliseInputs' object, or a builder's or a cast's object): `outfit`, `faction`, `sex`,
    /// `heightCm`, `sidearm`, `throwable`, `pistol`, `endlessAmmo`, `gloves`; and for loadout.js (gearTraits :4438) the inputs with the outfit's
    /// kind resolved. `throwable`, `pistol` and `gloves` are tested against undefined (`!== undefined`), so they are JsValues (Undefined, Null, a value).
    /// </summary>
    // SEAM (C6b.3): body.js's inputs (BodyInputs) implement this, with ILoadoutInputs.
    public interface IOutfitInputs
    {
        /// <summary>`inputs.outfit`, null where undefined or null; set by setHelmSlot and setArmSlot's `inputs.outfit ??= { kind: 'boxing', design: 0 }`.</summary>
        OutfitChoice Outfit { get; set; }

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

    /// <summary>One of an outfit's sets (outfitSets): `{ key, designs, name, blurb, patch }` (a listed set's own key order; its own set's `{ key, name, blurb, designs, patch }`).</summary>
    public sealed class KitSet : JsRecord
    {
        public string Key => JsObj.Str(this, "key");
        public double[] Designs => JsObj.Val(this, "designs") as double[];
        public string Name => JsObj.Str(this, "name");

        /// <summary>The set's blurb: an OutfitBlurb, or the empty string ''.</summary>
        public object Blurb => JsObj.Val(this, "blurb");

        /// <summary>The set's patch: OutfitSetPatch, or a fresh empty object (its own set).</summary>
        public TableRecord Patch => JsObj.Rec(this, "patch");
    }

    /// <summary>outfitOf's result: `{ kind, design, set, spec, look }`; `Spec` the set's spec (setSpec), `Look` the design as drawn (the table's own where unchanged).</summary>
    public sealed class OutfitWorn : JsRecord
    {
        public string Kind => JsObj.Str(this, "kind");
        public double Design => JsObj.NaNum(this, "design");
        public string SetKey => JsObj.Str(this, "set");
        public TableRecord Spec => JsObj.Rec(this, "spec");
        public TableRecord Look => JsObj.Rec(this, "look");
    }

    /// <summary>An entry of pickableSets: `{ kind, key, name, faction }`.</summary>
    public sealed class PickableSet : JsRecord
    {
        public string Kind => JsObj.Str(this, "kind");
        public string Key => JsObj.Str(this, "key");
        public string Name => JsObj.Str(this, "name");
        public string Faction => JsObj.Str(this, "faction");
    }

    /// <summary>An entry of helmChoices or armChoices: `{ kind, design, key, name, faction, kg, tier }`.</summary>
    public sealed class SlotChoice : JsRecord
    {
        public string Kind => JsObj.Str(this, "kind");
        public double Design => JsObj.NaNum(this, "design");
        public string Key => JsObj.Str(this, "key");
        public string Name => JsObj.Str(this, "name");
        public string Faction => JsObj.Str(this, "faction");
        public double Kg => JsObj.NaNum(this, "kg");
        public string Tier => JsObj.Str(this, "tier");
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
    /// A set's card (setCard), and the worn card (wornCard): `{ kind, key, name, blurb, faction, kg, movement, torso, head, arm, helmetKg, face, finishes }`,
    /// and after them a changed arm slot's `arms`, `armsSlot` and a changed helm's `helm`.
    /// </summary>
    public sealed class KitCard : JsRecord
    {
        public double Kg => JsObj.NaNum(this, "kg");
        public string Name => JsObj.Str(this, "name");
        public string Movement => JsObj.Str(this, "movement");
        public TableRecord Torso => JsObj.Rec(this, "torso");
        public TableRecord Head => JsObj.Rec(this, "head");
        public TableRecord Arm => JsObj.Rec(this, "arm");
        public double HelmetKg => JsObj.NaNum(this, "helmetKg");
        public string Face => JsObj.Str(this, "face");
        public string Helm => JsObj.Str(this, "helm");
        public string Arms => JsObj.Str(this, "arms");
    }

    /// <summary>helmCardOf's result: `{ name, kg, face, head }`.</summary>
    public sealed class HelmCard : JsRecord
    {
        public string Name => JsObj.Str(this, "name");
        public double Kg => JsObj.NaNum(this, "kg");
        public string Face => JsObj.Str(this, "face");
        public TableRecord Head => JsObj.Rec(this, "head");
    }

    /// <summary>
    /// An arm piece's `table`: `{ upperArm: { l, r }, forearm: { l, r } }`, each side the pieces of its armour kind's slot (DataNode[], each a piece
    /// [from, to, inflate, paint] of ARMOR_KINDS) or null. <see cref="Sleeves"/> is the same for coverage.js (its slot values as the table writes them:
    /// coverageOf reads them side by side exactly as it reads this object).
    /// </summary>
    public sealed class ArmTable : JsRecord
    {
        /// <summary>For Coverage.CoverageOf's `arms` (not a JS key).</summary>
        public Armour.ArmSleeves Sleeves;
    }

    /// <summary>
    /// armPieceOf's piece: `{ kind, design, spec, table, regions, handCover, fists, hands, gaps, extraMass, armour, integral, coverKnown, tier }`; NO_ARMS
    /// (no arm guard) has `{ table, regions, handCover, fists, hands, gaps, extraMass, armour, tier }`.
    /// </summary>
    public sealed class ArmPiece : JsRecord
    {
        public string Kind => JsObj.Str(this, "kind");
        public double Design => JsObj.NaNum(this, "design");
        public TableRecord Spec => JsObj.Rec(this, "spec");
        public ArmTable Table => JsObj.Val(this, "table") as ArmTable;
        public TableRecord Regions => JsObj.Rec(this, "regions");
        public TableRecord HandCover => JsObj.Rec(this, "handCover");
        public string Fists => JsObj.Str(this, "fists");
        public string Hands => JsObj.Str(this, "hands");
        public TableRecord Gaps => JsObj.Rec(this, "gaps");
        public double ExtraMass => JsObj.NaNum(this, "extraMass");
        public bool Armour => JsObj.Truthy(this, "armour");
        public bool Integral => JsObj.Truthy(this, "integral");
        public bool CoverKnown => JsObj.Truthy(this, "coverKnown");
        public string Tier => JsObj.Str(this, "tier");
    }

    /// <summary>armSlotPieces' result: `{ worn, own }`.</summary>
    public sealed class ArmSlotPieces
    {
        public readonly ArmPiece Worn;
        public readonly ArmPiece Own;

        public ArmSlotPieces(ArmPiece worn, ArmPiece own)
        {
            Worn = worn;
            Own = own;
        }
    }

    /// <summary>finishOptions' result: `{ steel, decor }`, each a list of [value, label] (null for a kit that offers none).</summary>
    public sealed class FinishOptions : JsRecord
    {
        public string[][] Steel => JsObj.Val(this, "steel") as string[][];
        public string[][] Decor => JsObj.Val(this, "decor") as string[][];
    }

    /// <summary>
    /// gearTraits' result: the outfit's effect on the fighter (outfits.js:4442-4539, its keys in that order: MOVEMENT's three first). Values a caller reads
    /// by kind: `protection`, `gaps`, `helmet`, `handCover`, `footCover`, `under`, `drill`, `fireproof`, `mounted`, `assist` are table objects or fresh
    /// ones (TableRecord); `cover` and `damageDealt` fresh.
    /// </summary>
    public sealed class KitTraits : JsRecord
    {
        public double Foot => JsObj.NaNum(this, "foot");
        public double Accel => JsObj.NaNum(this, "accel");
        public double Swing => JsObj.NaNum(this, "swing");
        public double Balance => JsObj.NaNum(this, "balance");
        public double HeelLift => JsObj.NaNum(this, "heelLift");
        public double Kick => JsObj.NaNum(this, "kick");
        public double ExtraMass => JsObj.NaNum(this, "extraMass");
        public double CarriedShare => JsObj.NaNum(this, "carriedShare");
        public TableRecord Protection => JsObj.Rec(this, "protection");
        public string Metal => JsObj.Str(this, "metal");
        public UnderArmourSpec Under => JsObj.Val(this, "under") as UnderArmourSpec;
        public bool Deflects => JsObj.Truthy(this, "deflects");
        public TableRecord HandCover => JsObj.Rec(this, "handCover");
        public TableRecord FootCover => JsObj.Rec(this, "footCover");
        public TableRecord Cover => JsObj.Rec(this, "cover");
        public bool HeadLocked => JsObj.Truthy(this, "headLocked");
        public double SkillFactor => JsObj.NaNum(this, "skillFactor");
        public double Poise => JsObj.NaNum(this, "poise");
        public double Courage => JsObj.NaNum(this, "courage");
        public bool Frenzy => JsObj.Truthy(this, "frenzy");
        public bool Machine => JsObj.Truthy(this, "machine");
        public TableRecord Drill => JsObj.Rec(this, "drill");
        public bool CutProof => JsObj.Truthy(this, "cutProof");
        public TableRecord Fireproof => JsObj.Rec(this, "fireproof");
        public double? Sight => JsObj.Num(this, "sight");
        public TableRecord Gaps => JsObj.Rec(this, "gaps");
        public double HeadBulk => JsObj.NaNum(this, "headBulk");
        public TableRecord Helmet => JsObj.Rec(this, "helmet");
        public string HelmetHold => JsObj.Str(this, "helmetHold");
        public double Breastplate => JsObj.NaNum(this, "breastplate");
        public string HelmFace => JsObj.Str(this, "helmFace");
        public string Sidearm => JsObj.Str(this, "sidearm");
        public string Saddle => JsObj.Str(this, "saddle");
        public object Throwable => JsObj.Val(this, "throwable");
        public object Pistol => JsObj.Val(this, "pistol");
        public TableRecord Mounted => JsObj.Rec(this, "mounted");
        public bool Unarmed => JsObj.Truthy(this, "unarmed");
        public bool Bolted => JsObj.Truthy(this, "bolted");
        public string Spare => JsObj.Str(this, "spare");
        public double? Quiver => JsObj.Num(this, "quiver");
        public bool EndlessAmmo => JsObj.Truthy(this, "endlessAmmo");
        public TableRecord DamageDealt => JsObj.Rec(this, "damageDealt");
        public TableRecord Assist => JsObj.Rec(this, "assist");
        public double LimbsCarry => JsObj.NaNum(this, "limbsCarry");
        public double FistBones => JsObj.NaNum(this, "fistBones");
    }

    /// <summary>ragStrips' strip: `{ u, angle, length }`.</summary>
    public sealed class RagStrip
    {
        public readonly double U;
        public readonly double Angle;
        public readonly double Length;

        public RagStrip(double u, double angle, double length)
        {
            U = u;
            Angle = angle;
            Length = length;
        }
    }

    /// <summary>
    /// outfits.js's per-process objects, held per world on world.Memo.Outfits (D7; the proposed D16). Its memos (ENGINE-DESIGN 1.4): `setsByKind`
    /// (:3752, transparent), `setSpecs` (:3778, an identity memo: the spec a fighter's gear was made from; E0's [Memo] MemoTables.SetSpecs is typed with
    /// the provisional Engine.OutfitSpec, which cannot hold a patched set's spec, so E1 binds that one to this), `armPieces` (:3995), `helmChoiceList`
    /// (:3883) and `armChoiceList` (:4114) (transparent); and the module's constant objects the source hands out by reference: NO_PROTECTION (:38: its
    /// `bullet` is a kit's without one), NO_HELMET (:4308), NO_ARMS (:4069, made at first use: it holds HAND_COVERS.bare).
    /// </summary>
    public sealed class OutfitsMemo
    {
        public readonly OrderedMap<string, KitSet[]> SetsByKind = new OrderedMap<string, KitSet[]>();

        /// <summary>A set's spec by `kind/key`: the OUTFITS object itself, a fresh patched JsRecord, or null (undefined).</summary>
        public readonly OrderedMap<string, TableRecord> SetSpecs = new OrderedMap<string, TableRecord>();

        public readonly OrderedMap<string, ArmPiece> ArmPieces = new OrderedMap<string, ArmPiece>();

        /// <summary>`helmChoiceList`, null until helmChoices first runs.</summary>
        public SlotChoice[] HelmChoiceList;

        /// <summary>`armChoiceList`, null until armChoices first runs.</summary>
        public SlotChoice[] ArmChoiceList;

        /// <summary>outfits.js:38 NO_PROTECTION: `{ blunt: 0, cut: 0, pierce: 0, bullet: { head: 0, torso: 0, limb: 0 } }`.</summary>
        public readonly JsRecord NoProtection = new JsRecord().Set("blunt", 0.0).Set("cut", 0.0).Set("pierce", 0.0)
            .Set("bullet", new JsRecord().Set("head", 0.0).Set("torso", 0.0).Set("limb", 0.0));

        /// <summary>outfits.js:4308 NO_HELMET: `{ mass: 0, padding: 0, curve: 0 }`.</summary>
        public readonly JsRecord NoHelmet = new JsRecord().Set("mass", 0.0).Set("padding", 0.0).Set("curve", 0.0);

        /// <summary>outfits.js:4069 NO_ARMS, made by Outfits.NoArms at its first use.</summary>
        public ArmPiece NoArms;
    }
}
