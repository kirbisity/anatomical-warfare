// What a man's kit weighs, place by place (Unity's own: the web spread a kit's weight evenly over the body). The weights are data, the content pack's
// tables/armourbuild.json, by the armour kind a design draws; outfits.json's `extraMass` stays what the whole kit weighs, as a share of the body.
// The same table holds what the arrow lane fills: each place's thickness, metal, backing and cover.
using System;
using System.Collections.Generic;
using Hacs.Sim.Armour;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    /// <summary>The places of a man's armour, in the table's order. A pair's place is both sides together.</summary>
    public static class ArmourPlace
    {
        public const int Head = 0, Neck = 1, Trunk = 2, Shoulder = 3, UpperArm = 4, Forearm = 5, Hand = 6, Hips = 7, Thigh = 8, Shank = 9, Foot = 10;

        public const int Count = 11;

        public static string Name(int place)
        {
            switch (place)
            {
                case Head: return "head";
                case Neck: return "neck";
                case Trunk: return "trunk";
                case Shoulder: return "shoulder";
                case UpperArm: return "upperArm";
                case Forearm: return "forearm";
                case Hand: return "hand";
                case Hips: return "hips";
                case Thigh: return "thigh";
                case Shank: return "shank";
                case Foot: return "foot";
                default: throw new ArgumentOutOfRangeException(nameof(place));
            }
        }

        public static int Of(string name)
        {
            for (int i = 0; i < Count; i++) if (Name(i) == name) return i;
            return -1;
        }

        /// <summary>The places of the arm slot: what comes off, and goes on, with another arm guard (its sode and spaulders too).</summary>
        internal static bool OfArm(int place) => place >= Shoulder && place <= Hand;
    }

    /// <summary>One place of an armour kind: its weight, and what it is made of there (null where the table does not say).</summary>
    public sealed class ArmourPiece
    {
        /// <summary>kg on a man of <see cref="ArmourBuildTables.RefBodyKg"/>, both sides together.</summary>
        public readonly double Kg;

        /// <summary>The left side's share of a pair's weight.</summary>
        public readonly double Left;

        /// <summary>The plate's thickness at its middle (mail: its wire's); its metal (ARMOUR_METALS, or mail, butted, leather, paper), null for the kit's own.</summary>
        public readonly double? Mm;
        public readonly string Metal;

        /// <summary>How many plates lie over a point of it on the mean: over 1 for lapped plates, under 1 for splints and mirrors with room between.</summary>
        public readonly double Overlap = 1;

        /// <summary>What is behind it, and how thick (mm).</summary>
        public readonly string Backing;
        public readonly double BackingMm;

        /// <summary>Whether a mail shirt is worn under its plates.</summary>
        public readonly bool OverMail;

        /// <summary>What it asks of a 10 mm point, square on (J), in this metal of the kit's where it names none of its own.</summary>
        public double PointJoules(string kitMetal) =>
            ArmourProof.PointJoules(Mm ?? 0, Mm > 0 ? Metal ?? kitMetal : null, Overlap, BackingMm) + (OverMail ? ArmourProof.MailJoules : 0);

        /// <summary>The share of the place's surface that is armoured.</summary>
        public readonly double? Cover;

        /// <summary>Two pieces on one place (a neck curtain and the collar under it): their weights together, the heavier's stuff.</summary>
        private ArmourPiece(ArmourPiece more, ArmourPiece less)
        {
            Kg = more.Kg + less.Kg;
            Left = Kg > 0 ? (more.Left * more.Kg + less.Left * less.Kg) / Kg : 0.5;
            Mm = more.Mm;
            Metal = more.Metal;
            Overlap = more.Overlap;
            Backing = more.Backing;
            BackingMm = more.BackingMm;
            OverMail = more.OverMail;
            Cover = more.Cover;
        }

        internal static ArmourPiece Both(ArmourPiece a, ArmourPiece b) => a == null ? b : b == null ? a : a.Kg >= b.Kg ? new ArmourPiece(a, b) : new ArmourPiece(b, a);

        internal ArmourPiece(DataNode n)
        {
            Left = 0.5;
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "kg": Kg = v.Number(); break;
                    case "left": Left = v.Number(); break;
                    case "mm": Mm = v.Number(); break;
                    case "metal": Metal = v.Text(); break;
                    case "overlap": Overlap = v.Number(); break;
                    case "backing": Backing = v.Text(); break;
                    case "backingMm": BackingMm = v.Number(); break;
                    case "over": OverMail = v.Text() == "mail" ? true : throw new FormatException(v.Path + ": only mail is worn under plates here"); break;
                    case "cover": Cover = v.Number(); break;
                    case "note": break;
                    default: throw new FormatException(v.Path + ": a place of an armour build has no such key");
                }
            }
        }
    }

    /// <summary>An armour kind place by place (null where it has nothing).</summary>
    public sealed class ArmourBuild
    {
        private readonly ArmourPiece[] _places = new ArmourPiece[ArmourPlace.Count];

        /// <summary>The layers of stiff stuff (padding, mail, plate, a hanging skirt) over his hips and knees beyond his clothes.</summary>
        public readonly double Layers;

        /// <summary><paramref name="parts"/>: the pieces kinds share (the table's `parts`); a kind that names its own is their sum, with what it has besides.</summary>
        internal ArmourBuild(DataNode n, OrderedMap<string, ArmourBuild> parts = null)
        {
            if (n.Has("layers")) Layers = n["layers"].Number();
            if (n.Has("parts"))
            {
                foreach (DataNode name in n["parts"].Items) // js-for-of
                {
                    if (parts == null || !parts.TryGetValue(name.Text(), out ArmourBuild part)) throw new FormatException(name.Path + ": no part of that name");
                    Layers += part.Layers;
                    for (int i = 0; i < ArmourPlace.Count; i++) _places[i] = ArmourPiece.Both(_places[i], part._places[i]);
                }
            }
            if (!n.Has("places")) return;
            foreach (KeyValuePair<string, DataNode> member in n["places"].Members) // js-for-of
            {
                int place = ArmourPlace.Of(member.Key);
                if (place < 0) throw new FormatException(member.Value.Path + ": no such place");
                _places[place] = ArmourPiece.Both(_places[place], new ArmourPiece(member.Value));
            }
        }

        public ArmourPiece At(int place) => _places[place];

        public double KgAt(int place) => _places[place]?.Kg ?? 0;

        public double LeftAt(int place) => _places[place]?.Left ?? 0.5;

        /// <summary>
        /// The room it takes over his flesh at a place (m): its plates as they lap (mail lies some two and a half wires thick), what is behind them, and a
        /// mail shirt under them. What his own limbs are kept out of (Body/BodyVolume.cs).
        /// </summary>
        public double RoomAt(int place)
        {
            ArmourPiece piece = _places[place];
            if (piece == null) return 0;
            double mm = piece.Mm ?? 0;
            double stuff = piece.Metal == "mail" || piece.Metal == "butted" ? mm * MailWires : mm * Js.Max(1, piece.Overlap);
            return (stuff + piece.BackingMm + (piece.OverMail ? ArmourBuildTables.MailShirtMm : 0)) / 1000;
        }

        private const double MailWires = 2.5;
    }

    /// <summary>tables/armourbuild.json.</summary>
    public sealed class ArmourBuildTables
    {
        public const string File = "tables/armourbuild.json";

        /// <summary>The kind that stands for a kit with no armour kind of its own, or one the table does not list.</summary>
        public const string NoKind = "none";

        /// <summary>How thick a mail shirt lies under plates (mm).</summary>
        public const double MailShirtMm = 3;

        public readonly double RefBodyKg;

        /// <summary>`carry`: what a kilo at a place costs to walk and to run with, in kilos of his own body; and what a stiff layer over the legs adds, as a share of moving his body.</summary>
        private readonly double[] _walk = new double[ArmourPlace.Count], _run = new double[ArmourPlace.Count];
        public readonly double PerLayer;
        private readonly OrderedMap<string, ArmourBuild> _kinds = new OrderedMap<string, ArmourBuild>();
        private readonly OrderedMap<string, ArmourBuild> _parts = new OrderedMap<string, ArmourBuild>();
        private readonly OrderedMap<string, ArmourBuild> _under = new OrderedMap<string, ArmourBuild>();
        private readonly OrderedMap<string, ArmourPiece> _heads = new OrderedMap<string, ArmourPiece>();

        private ArmourBuildTables(DataNode root)
        {
            if (root["version"].Int() != 1 || root["kind"].Text() != "armour-build") throw new FormatException(root.Path + ": not an armour build of version 1");
            RefBodyKg = root["refBodyKg"].Number();
            DataNode carry = root["carry"];
            for (int i = 0; i < ArmourPlace.Count; i++)
            {
                _walk[i] = carry["walk"][ArmourPlace.Name(i)].Number();
                _run[i] = carry["run"][ArmourPlace.Name(i)].Number();
            }
            PerLayer = carry["perLayer"].Number();
            foreach (KeyValuePair<string, DataNode> member in root["parts"].Members) _parts[member.Key] = new ArmourBuild(member.Value); // js-for-of
            foreach (KeyValuePair<string, DataNode> member in root["kinds"].Members) _kinds[member.Key] = new ArmourBuild(member.Value, _parts); // js-for-of
            foreach (KeyValuePair<string, DataNode> member in root["under"].Members) _under[member.Key] = new ArmourBuild(member.Value); // js-for-of
            foreach (KeyValuePair<string, DataNode> member in root["heads"].Members) _heads[member.Key] = new ArmourPiece(member.Value); // js-for-of
        }

        public double WalkCost(int place) => _walk[place];

        public double RunCost(int place) => _run[place];

        public static ArmourBuildTables Load(DataFolder items) => new ArmourBuildTables(items.Parse(File));

        public bool Has(string kind) => kind != null && _kinds.ContainsKey(kind);

        /// <summary>An armour kind's build (ARMOR_KINDS' names, and those of the kits drawn whole).</summary>
        public ArmourBuild Of(string kind) => _kinds[Has(kind) ? kind : NoKind];

        /// <summary>A piece many kinds wear (the table's `parts`).</summary>
        public ArmourBuild Part(string name) => _parts[name];

        /// <summary>What a helmet is made of, by the head piece drawn; null where the table does not say (its weight is HELMETS').</summary>
        public ArmourPiece HeadOf(string head) => head != null && _heads.TryGetValue(head, out ArmourPiece piece) ? piece : null;

        /// <summary>The build of a layer under a kit (UNDER_ARMOUR's names).</summary>
        public ArmourBuild Under(string name) => _under[name];
    }

    /// <summary>What a man wears, place by place, as shares of his body's mass; and what he only carries.</summary>
    public sealed class WornLoad
    {
        /// <summary>Each place's weight over the body's mass, both sides together (ArmourPlace).</summary>
        public readonly double[] Share = new double[ArmourPlace.Count];

        /// <summary>The left side's share of each pair.</summary>
        public readonly double[] Left = new double[ArmourPlace.Count];

        /// <summary>A pack, a belt's load: not armour, on the trunk.</summary>
        public double Carried;

        /// <summary>ArmourBuild.Layers of his kit.</summary>
        public double Layers;

        internal void Add(int place, double share, double left)
        {
            double sum = Share[place] + share;
            if (sum > 0) Left[place] = (Left[place] * Share[place] + left * share) / sum;
            Share[place] = sum;
        }

        internal double Armour()
        {
            double sum = 0;
            for (int i = 0; i < ArmourPlace.Count; i++) sum += Share[i];
            return sum;
        }

        /// <summary>
        /// The weight each particle carries, over the body's mass, added to <paramref name="into"/>. A limb's piece hangs half on each of its ends; a cuirass on the
        /// shoulders, the neck's foot and the waist (its middle is the trunk's own); a pauldron or a sode mostly on the shoulder. Estimates from the pieces' middles.
        /// </summary>
        public void AddTo(double[] into)
        {
            into[P.Head] += Share[ArmourPlace.Head];
            into[P.Neck] += Share[ArmourPlace.Neck];
            double trunk = Share[ArmourPlace.Trunk] + Carried;
            into[P.Neck] += trunk * 0.1;
            into[P.Pelvis] += trunk * 0.3 + Share[ArmourPlace.Hips] * 0.3;
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                double Side(int place) => Share[place] * (left ? Left[place] : 1 - Left[place]);
                double shoulder = Side(ArmourPlace.Shoulder), upper = Side(ArmourPlace.UpperArm), fore = Side(ArmourPlace.Forearm);
                double thigh = Side(ArmourPlace.Thigh), shank = Side(ArmourPlace.Shank);
                into[left ? P.LShoulder : P.RShoulder] += trunk * 0.2 + shoulder * 0.75 + upper * 0.5;
                into[left ? P.LElbow : P.RElbow] += shoulder * 0.25 + upper * 0.5 + fore * 0.5;
                into[left ? P.LHand : P.RHand] += fore * 0.5 + Side(ArmourPlace.Hand);
                into[left ? P.LHip : P.RHip] += trunk * 0.1 + Side(ArmourPlace.Hips) * 0.7 + thigh * 0.5;
                into[left ? P.LKnee : P.RKnee] += thigh * 0.5 + shank * 0.5;
                into[left ? P.LFoot : P.RFoot] += shank * 0.5 + Side(ArmourPlace.Foot);
            }
        }
    }

    public static partial class Outfits
    {
        /// <summary>
        /// A kit's own weight by place (kg on the table's reference body): its helmet's on the head, the rest as its armour kind's, in proportion to what the
        /// kit weighs in all. <paramref name="load"/> gets it as shares of the body.
        /// </summary>
        private static void AddKit(Tables t, MemoTables memo, OutfitSpec spec, string kind, double design, WornLoad load, bool armsOnly, bool noArms)
        {
            OutfitDesign look = JsObj.At(DesignsOf(t, kind), design);
            ArmourBuild build = t.ArmourBuild.Of(look?.Armor?.Kind);
            double helmet = OwnHelmet(t, memo, spec, kind, design).Mass / HelmSlotBodyKg;
            double rest = Js.Max(0, (spec.ExtraMass ?? 0) - (spec.CarriedShare ?? 0) - helmet);
            double table = 0;
            for (int i = 0; i < ArmourPlace.Count; i++) if (i != ArmourPlace.Head || helmet == 0) table += build.KgAt(i);
            if (helmet > 0 && !armsOnly) load.Add(ArmourPlace.Head, helmet, 0.5);
            for (int i = 0; i < ArmourPlace.Count && table > 0; i++)
            {
                if ((i == ArmourPlace.Head && helmet > 0) || (armsOnly && !ArmourPlace.OfArm(i)) || (noArms && ArmourPlace.OfArm(i))) continue;
                load.Add(i, rest * build.KgAt(i) / table, build.LeftAt(i));
            }
        }

        /// <summary>What a kit's arm guard weighs, as a share of the body: its shoulder, arm and hand pieces.</summary>
        private static double ArmsShare(Tables t, MemoTables memo, OutfitSpec spec, string kind, double design)
        {
            var arms = new WornLoad();
            AddKit(t, memo, spec, kind, design, arms, true, false);
            return arms.Armour();
        }

        /// <summary>
        /// What a man wears place by place: his kit, with the helmet and the arm guard he changed, the layer under it, and what he carries; in all what gearTraits says his gear
        /// weighs (a man's own `outfit.extraMass` too: every place in proportion). Null for a machine or a powered frame, whose weight is of its whole body.
        /// </summary>
        public static WornLoad WornLoadOf(Tables t, MemoTables memo, IOutfitInputs inputs, GearTraits gear, double packShare = 0)
        {
            if (gear.Machine || gear.Assist != null || !(gear.ExtraMass > 0)) return null;
            OutfitWorn worn = OutfitOf(t, memo, inputs);
            var load = new WornLoad();
            ArmPiece arms = ArmsChanged(t, memo, inputs, worn.Kind, worn.Design);
            bool ownArmsOff = arms != null && ArmPieceOf(t, memo, worn.Kind, worn.Design).ExtraMass > 0;
            AddKit(t, memo, worn.Spec, worn.Kind, worn.Design, load, false, ownArmsOff);
            if (arms != null && arms.ExtraMass > 0) AddKit(t, memo, arms.Spec, arms.Kind, arms.Design, load, true, false);
            HelmPiece helm = WornHelm(t, memo, inputs);
            if (helm != null || inputs.Outfit?.BareHead == true)
            {
                load.Share[ArmourPlace.Head] = 0;
                if (helm != null && inputs.Outfit?.BareHead != true) load.Add(ArmourPlace.Head, helm.Helmet.Mass / HelmSlotBodyKg, 0.5);
            }
            if (gear.Under != null)
            {
                string name = inputs.Outfit?.Under ?? worn.Spec.Under;
                ArmourBuild under = t.ArmourBuild.Under(name);
                double table = 0;
                for (int i = 0; i < ArmourPlace.Count; i++) table += under.KgAt(i);
                for (int i = 0; i < ArmourPlace.Count; i++) load.Add(i, gear.Under.ExtraMass * under.KgAt(i) / table, under.LeftAt(i));
            }
            load.Layers = t.ArmourBuild.Of(worn.Look?.Armor?.Kind).Layers;
            load.Carried = Js.Max(0, Js.Min(gear.ExtraMass, gear.CarriedShare + packShare));
            double armour = load.Armour(), all = gear.ExtraMass - load.Carried;
            if (armour > 0) for (int i = 0; i < ArmourPlace.Count; i++) load.Share[i] *= all / armour;
            else load.Carried = gear.ExtraMass;
            return load;
        }

        /// <summary>
        /// What that weight does where it hangs, on a body of these lengths and segments. A limb's own inertia is Winter's (Biomechanics and Motor Control: each segment's middle and
        /// radius of gyration); a piece's is a point's at its middle. A stiff layer over the legs costs by itself, whatever it weighs (Dorman and Havenith 2007: about 2% a layer against one layer of the same weight).
        /// </summary>
        public static BodyLoad LoadOf(Tables t, WornLoad worn, Lengths lengths, OrderedMap<string, Segment> segments, double massKg)
        {
            ArmourBuildTables build = t.ArmourBuild;
            var load = new BodyLoad { WalkKg = worn.Carried, RunKg = worn.Carried };
            for (int i = 0; i < ArmourPlace.Count; i++)
            {
                load.WalkKg += worn.Share[i] * build.WalkCost(i);
                load.RunKg += worn.Share[i] * build.RunCost(i);
            }
            load.WalkKg = (load.WalkKg + build.PerLayer * worn.Layers) * massKg;
            load.RunKg = (load.RunKg + build.PerLayer * worn.Layers) * massKg;
            // One arm's, one leg's: the mean of the two.
            double Kg(int place) => worn.Share[place] * massKg / 2;
            double upper = lengths.UpperArm, fore = upper + lengths.ElbowToWrist * 0.45, hand = upper + lengths.ElbowToWrist + lengths.WristToFist * 0.5, cap = upper * 0.3;
            load.ArmKgm = Kg(ArmourPlace.Shoulder) * cap + Kg(ArmourPlace.UpperArm) * upper * 0.5 + Kg(ArmourPlace.Forearm) * fore + Kg(ArmourPlace.Hand) * hand;
            load.ArmKgm2 = Kg(ArmourPlace.Shoulder) * cap * cap + Kg(ArmourPlace.UpperArm) * upper * upper * 0.25 + Kg(ArmourPlace.Forearm) * fore * fore + Kg(ArmourPlace.Hand) * hand * hand;
            load.ArmKg = Kg(ArmourPlace.Forearm) * 0.5 + Kg(ArmourPlace.Hand);
            double thigh = lengths.Thigh, shank = lengths.Shank, down = thigh + 0.606 * shank;
            double bare = segments["lThigh"].Mass * thigh * thigh * (0.433 * 0.433 + 0.323 * 0.323) + segments["lShank"].Mass * (down * down + 0.416 * 0.416 * shank * shank);
            double greave = thigh + 0.45 * shank, foot = thigh + shank;
            double armour = Kg(ArmourPlace.Hips) * 0.09 * thigh * thigh + Kg(ArmourPlace.Thigh) * 0.25 * thigh * thigh + Kg(ArmourPlace.Shank) * greave * greave + Kg(ArmourPlace.Foot) * foot * foot;
            load.Leg = bare / (bare + armour);
            // About the upright, standing: each part's square of its distance from his middle. The trunk a slab as wide as his shoulders, its armour a shell round it (half the sum of the
            // squares of its half-width and half-depth); an arm at rest beside him, his forearms and hands before him as in a guard; his legs under his hips, a step apart. Estimates.
            double wide = lengths.ShoulderSpan / 2, shell = (0.85 * 0.85 * wide * wide + 0.12 * 0.12) / 2, before = 0.35 * 0.35, stand = 0.15 * 0.15;
            double self = segments["trunk"].Mass * wide * wide / 3 + segments["head"].Mass * 0.008
                + 2 * (segments["lUpperArm"].Mass * 1.44 * wide * wide + segments["lForearm"].Mass * before + (segments["lThigh"].Mass + segments["lShank"].Mass) * stand);
            double worn2 = 2 * (Kg(ArmourPlace.Trunk) + Kg(ArmourPlace.Hips)) * shell + worn.Carried * massKg * shell + 2 * (Kg(ArmourPlace.Head) + Kg(ArmourPlace.Neck)) * 0.013
                + 2 * (Kg(ArmourPlace.Shoulder) * wide * wide + Kg(ArmourPlace.UpperArm) * 1.44 * wide * wide + (Kg(ArmourPlace.Forearm) + Kg(ArmourPlace.Hand)) * before
                + (Kg(ArmourPlace.Thigh) + Kg(ArmourPlace.Shank) + Kg(ArmourPlace.Foot)) * stand);
            load.Turn = self / (self + worn2);
            return load;
        }
    }
}
