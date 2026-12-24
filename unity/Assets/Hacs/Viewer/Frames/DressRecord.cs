using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Hacs.Viewer
{
    /// <summary>What kind of value a <see cref="DressValue"/> is (the HRPL v7 OUTFIT block's tags, unity/Tools~/dressrecord.mjs).</summary>
    public enum DressKind { Null, False, True, Number, String, Array, Object }

    /// <summary>
    /// One value of a man's recorded inputs, as the JS had it (JSON's shapes: null, bool, number (a double), string, array, object). An object
    /// keeps its keys in the JS's insertion order. Raw access to every key of the record: <see cref="Get(string)"/>, <see cref="Find"/>.
    /// </summary>
    public sealed class DressValue
    {
        public static readonly DressValue Null = new DressValue(DressKind.Null);

        public readonly DressKind Kind;
        public double Number;
        public string Text;
        /// <summary>An array's items, or an object's values (parallel to <see cref="Keys"/>).</summary>
        public DressValue[] Items;
        /// <summary>An object's keys, in the JS's order.</summary>
        public string[] Keys;

        public DressValue(DressKind kind) { Kind = kind; }

        public bool IsNull => Kind == DressKind.Null;
        public bool IsBool => Kind == DressKind.False || Kind == DressKind.True;
        public bool IsNumber => Kind == DressKind.Number;
        public bool IsString => Kind == DressKind.String;
        public bool IsArray => Kind == DressKind.Array;
        public bool IsObject => Kind == DressKind.Object;
        /// <summary>An array's length, an object's key count, else 0.</summary>
        public int Count => Items?.Length ?? 0;
        public DressValue this[int index] => Items[index];

        /// <summary>An object's value for <paramref name="key"/>; <see cref="Null"/> when it is not an object or has no such key (the JS's undefined and null alike).</summary>
        public DressValue Get(string key)
        {
            if (Kind == DressKind.Object)
                for (int i = 0; i < Keys.Length; i++)
                    if (Keys[i] == key) return Items[i];
            return Null;
        }

        public bool Has(string key)
        {
            if (Kind == DressKind.Object)
                for (int i = 0; i < Keys.Length; i++)
                    if (Keys[i] == key) return true;
            return false;
        }

        /// <summary>The value at a dotted path of keys ('outfit.colors.top'); <see cref="Null"/> where a key is missing. (An array is not indexed by path: use [i].)</summary>
        public DressValue Find(string path)
        {
            DressValue at = this;
            int start = 0;
            while (start <= path.Length)
            {
                int dot = path.IndexOf('.', start);
                if (dot < 0) dot = path.Length;
                at = at.Get(path.Substring(start, dot - start));
                if (at.IsNull) return Null;
                start = dot + 1;
            }
            return at;
        }

        public bool AsBool(bool fallback = false) => Kind == DressKind.True ? true : Kind == DressKind.False ? false : fallback;
        public double AsNumber(double fallback = 0) => Kind == DressKind.Number ? Number : fallback;
        public string AsString(string fallback = null) => Kind == DressKind.String ? Text : fallback;

        /// <summary>
        /// The leaves of the value in the encoding's order, as golden/dress.mjs lists them (dressLeaves): its path ('' for the root, keys joined
        /// by '.', an item as '[i]'), kind ('null', 'bool', 'number', 'string', 'array', 'object') and text (a number as its 16 hex digits of
        /// bits; a string as it is; 'true' or 'false'; an array's or object's count; null: '').
        /// </summary>
        public void Leaves(string path, List<(string path, string kind, string text)> into)
        {
            switch (Kind)
            {
                case DressKind.Null: into.Add((path, "null", "")); break;
                case DressKind.False: into.Add((path, "bool", "false")); break;
                case DressKind.True: into.Add((path, "bool", "true")); break;
                case DressKind.Number: into.Add((path, "number", BitConverter.DoubleToInt64Bits(Number).ToString("x16", CultureInfo.InvariantCulture))); break;
                case DressKind.String: into.Add((path, "string", Text)); break;
                case DressKind.Array:
                    into.Add((path, "array", Items.Length.ToString(CultureInfo.InvariantCulture)));
                    for (int i = 0; i < Items.Length; i++) Items[i].Leaves(path + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", into);
                    break;
                default:
                    into.Add((path, "object", Items.Length.ToString(CultureInfo.InvariantCulture)));
                    for (int i = 0; i < Items.Length; i++) Items[i].Leaves(path.Length == 0 ? Keys[i] : path + "." + Keys[i], into);
                    break;
            }
        }
    }

    /// <summary>
    /// What the JS dress code reads of one man (HRPL v7's OUTFIT block, unity/Tools~/dressrecord.mjs): his whole `inputs` object (in the JS's key
    /// order: <see cref="Inputs"/>), his faction (outfits.js factionOf) and his second weapon (loadout.js resolveArms). Typed accessors for what the
    /// dress draws from; <see cref="Inputs"/> holds every other key.
    /// </summary>
    public sealed class DressInputs
    {
        public string Faction = "";
        /// <summary>The weapon at his belt (the sheath's), '' for none.</summary>
        public string Second = "";
        public DressValue Inputs = DressValue.Null;

        public DressValue Outfit => Inputs.Get("outfit");
        /// <summary>The outfit's kind ('knight', 'samuraiTosei'), '' where the man has none.</summary>
        public string Kind => Outfit.Get("kind").AsString("");
        /// <summary>The outfit's design (an index; a double as the JS has it).</summary>
        public double Design => Outfit.Get("design").AsNumber(0);
        /// <summary>The man's own colours for his garments (`outfit.colors`: top, bottom, ...), Null when none.</summary>
        public DressValue Colors => Outfit.Get("colors");
        /// <summary>A side's colours over any design (`outfit.tint`: armor, lace), Null when none.</summary>
        public DressValue Tint => Outfit.Get("tint");
        public DressValue Paint => Outfit.Get("paint");
        public DressValue Helm => Outfit.Get("helm");
        /// <summary>`outfit.bareHead`: the helmet is left off.</summary>
        public bool BareHead => Outfit.Get("bareHead").AsBool();
        public DressValue Banner => Outfit.Get("banner");
        public DressValue Crest => Outfit.Get("crest");
        public DressValue Badge => Outfit.Get("badge");
        public DressValue Sash => Outfit.Get("sash");
        /// <summary>'male' or 'female' ('male' where not recorded: the JS's `sex === 'female'` test).</summary>
        public string Sex => Inputs.Get("sex").AsString("male");
        public bool Female => Sex == "female";
        public DressValue Accessories => Inputs.Get("accessories");
        public bool HasAccessory(string name)
        {
            DressValue list = Accessories;
            for (int i = 0; i < list.Count; i++)
                if (list[i].IsString && list[i].Text == name) return true;
            return false;
        }

        /// <summary>Any key of the man's inputs, raw.</summary>
        public DressValue Raw(string key) => Inputs.Get(key);

        /// <summary>The block at <paramref name="at"/> of <paramref name="b"/> (the encoding of unity/Tools~/dressrecord.mjs); at is left past it.</summary>
        public static DressInputs Read(byte[] b, ref int at)
        {
            var d = new DressInputs { Faction = ShortString(b, ref at), Second = ShortString(b, ref at) };
            d.Inputs = ReadValue(b, ref at, 0);
            return d;
        }

        private static string ShortString(byte[] b, ref int at)
        {
            int n = b[at++];
            string s = Encoding.UTF8.GetString(b, at, n);
            at += n;
            return s;
        }

        private const int MaxDepth = 64;

        private static DressValue ReadValue(byte[] b, ref int at, int depth)
        {
            if (depth > MaxDepth) throw new InvalidDataException("the dress record nests too deep");
            int tag = b[at++];
            switch (tag)
            {
                case 0: return DressValue.Null;
                case 1: return new DressValue(DressKind.False);
                case 2: return new DressValue(DressKind.True);
                case 3:
                {
                    var v = new DressValue(DressKind.Number) { Number = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(b.AsSpan(at))) };
                    at += 8;
                    return v;
                }
                case 4:
                {
                    int n = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
                    at += 2;
                    var v = new DressValue(DressKind.String) { Text = Encoding.UTF8.GetString(b, at, n) };
                    at += n;
                    return v;
                }
                case 5:
                {
                    int n = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
                    at += 2;
                    var v = new DressValue(DressKind.Array) { Items = new DressValue[n] };
                    for (int i = 0; i < n; i++) v.Items[i] = ReadValue(b, ref at, depth + 1);
                    return v;
                }
                case 6:
                {
                    int n = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
                    at += 2;
                    var v = new DressValue(DressKind.Object) { Items = new DressValue[n], Keys = new string[n] };
                    for (int i = 0; i < n; i++)
                    {
                        v.Keys[i] = ShortString(b, ref at);
                        v.Items[i] = ReadValue(b, ref at, depth + 1);
                    }
                    return v;
                }
                default: throw new InvalidDataException("the dress record has a value tagged " + tag);
            }
        }
    }

    /// <summary>What a dress event is: a prop or helmet knocked off, or a limb or the trunk cut (the 'accessory' and 'severed' events of HRPL v7).</summary>
    public enum DressEventKind { Accessory, Severed }

    /// <summary>
    /// One event the dress draws (a plume knocked off, a crest cut away, a helmet off, a limb severed): when, to whom, and what piece. Made from the
    /// replay's <see cref="FightEvent"/>s by <see cref="DressEvents.Of"/>.
    /// </summary>
    public struct DressEvent
    {
        public int Frame;
        public DressEventKind Kind;
        /// <summary>The man it happened to.</summary>
        public int Fighter;
        /// <summary>The event's text as recorded: the prop's item ('plume', 'crest'), 'helmet:name', 'joint:side' ('elbow:l'), or 'trunk:joint'.</summary>
        public string Piece;
        /// <summary>Accessory: the prop's item (or the helmet's name). Severed: ''.</summary>
        public string Item;
        /// <summary>Accessory: a helmet (a head piece), not a plume or a crest.</summary>
        public bool Helmet;
        /// <summary>Severed: the joint cut at ('elbow', 'knee', 'neck', ...), and its side ('l', 'r' or '').</summary>
        public string Joint, Side;
        /// <summary>Severed: the trunk cut through (dressrecord.mjs dressEventText 'trunk:joint'), not a limb.</summary>
        public bool Trunk;
    }

    public static class DressEvents
    {
        /// <summary>The props that cover the hair, as a helmet does: a plume or a crest off leaves his hair as it was. (A straw hat, a hat and a wrap are props, not helmets.)</summary>
        private static readonly HashSet<string> Hats = new HashSet<string> { "kasa", "hat", "headWrap" };

        /// <summary>Whether a man (<paramref name="his"/>, his own events; null: none) is bareheaded at <paramref name="frame"/>: by the frame alone, so the same live, watched again or wound back.</summary>
        public static bool Bareheaded(IReadOnlyList<DressEvent> his, int frame)
        {
            for (int e = 0; his != null && e < his.Count; e++)
                if (his[e].Kind == DressEventKind.Accessory && his[e].Frame <= frame && (his[e].Helmet || Hats.Contains(his[e].Item))) return true;
            return false;
        }

        /// <summary>The dress events among a replay's events, in order. A file older than v7 has none.</summary>
        public static List<DressEvent> Of(IReadOnlyList<FightEvent> events)
        {
            var list = new List<DressEvent>();
            for (int i = 0; i < events.Count; i++)
            {
                FightEvent e = events[i];
                if (e.Kind != "accessory" && e.Kind != "severed") continue;
                var d = new DressEvent { Frame = e.Frame, Fighter = e.A, Piece = e.Text ?? "", Item = "", Joint = "", Side = "" };
                if (e.Kind == "accessory")
                {
                    d.Kind = DressEventKind.Accessory;
                    d.Helmet = d.Piece.StartsWith("helmet:", StringComparison.Ordinal);
                    d.Item = d.Helmet ? d.Piece.Substring(7) : d.Piece;
                }
                else
                {
                    d.Kind = DressEventKind.Severed;
                    int colon = d.Piece.IndexOf(':');
                    string head = colon < 0 ? d.Piece : d.Piece.Substring(0, colon);
                    string tail = colon < 0 ? "" : d.Piece.Substring(colon + 1);
                    d.Trunk = head == "trunk";
                    d.Joint = d.Trunk ? tail : head;
                    d.Side = d.Trunk ? "" : tail;
                }
                list.Add(d);
            }
            return list;
        }
    }
}
