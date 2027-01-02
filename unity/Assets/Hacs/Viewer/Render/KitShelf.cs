using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>One level of a kit made ready to draw: its file, its bones, and its mesh and material once a man wears it (the main thread's).</summary>
    public sealed class KitModel
    {
        public readonly KitFile File;
        public readonly KitBones Bones;
        /// <summary>The bits (a part's place among the first 24) of what goes with a helmet knocked off.</summary>
        public readonly int HelmetBits;
        /// <summary>The bits of its two hands.</summary>
        public readonly int HandBits;
        private Mesh _mesh;
        private Material _material;

        public KitModel(KitFile file, BoneFrame[] bind)
        {
            File = file;
            Bones = new KitBones(bind, file.Bones, file.Kit + "." + file.Level);
            for (int part = 0; part < file.Parts.Length && part < KitMeshes.MaskedParts; part++) if (file.Parts[part].StartsWith("helmet.", StringComparison.Ordinal)) HelmetBits |= 1 << part;
                else if (file.Parts[part].StartsWith("lHand", StringComparison.Ordinal) || file.Parts[part].StartsWith("rHand", StringComparison.Ordinal)) HandBits |= 1 << part;   // ("lHand.k80": a family has more than one pair)
        }

        /// <summary>The bits of the parts named ("surcoat": its "surcoat.skirt" too), of those that can be hidden; a neck guard's hair goes with it.</summary>
        public int BitsOf(string[] parts)
        {
            int bits = 0;
            for (int part = 0; parts != null && part < File.Parts.Length && part < KitMeshes.MaskedParts; part++) if (Array.Exists(parts, p => p == File.Parts[part] || File.Parts[part].StartsWith(p + ".", StringComparison.Ordinal)) || File.Parts[part] == "helmet.plume" && Array.IndexOf(parts, "helmet.nape") >= 0) bits |= 1 << part;
            return bits;
        }

        public Mesh Mesh => _mesh != null ? _mesh : _mesh = KitMeshes.Of(File);
        public Material Material => _material != null ? _material : _material = KitMeshes.MaterialOf(File);
        /// <summary>Its material for a man whose kit is fading from one level into another (null where it has none).</summary>
        public Material Fading => _fading != null ? _fading : Material == null ? null : _fading = BodyRenderer.FadeOf(Material);
        private Material _fading;
    }

    /// <summary>A kit's levels, near to far. One it has no file for is drawn at the nearest it has.</summary>
    public sealed class KitSet
    {
        public string Name;
        public readonly KitModel[] Levels = new KitModel[3];
        public BoneFrame[] Bind;
        /// <summary>Whether it is modelled on the mended body (<see cref="KitBodies.Mended"/>): its wearer's skin is then mended as any man's, else it keeps the old shape.</summary>
        public bool OnMended;
        public double HeadRadius;
        /// <summary>The girths of the body it was made on (<see cref="KitBodies.GirthOf"/>).</summary>
        public double[] Girths;
        public string[] Replaces;
        public KitCover[] Covers;
        /// <summary>How far it is let out for a stout man, over its own body.</summary>
        /// <summary>Whether its loose cloth is simulated on the few men drawn with it (BodyRendererCloth): not the soldiers' of the family, whose cloth hangs on hinges.</summary>
        public bool Cloth => !KitRecipes.All.TryGetValue(Name, out KitRecipe recipe) || recipe.Cloth;
        public double Most => Name == "KnightBascinet" ? 1.10 : KitRecipes.All.TryGetValue(Name, out KitRecipe recipe) && recipe.Most > 0 ? recipe.Most : KitWearer.GirthMost;   // (its elbows go into its jupon beyond that)

        /// <summary>Whether a man posed for the crowd's level can be drawn on the far one's mesh too (its shadow's, <see cref="BodyRenderer.KitShadowsFar"/>): it rides the rig's bones alone, the first of any level's, and has the same parts.</summary>
        public bool FarOnCrowd => _farOnCrowd ??= Levels[KitLevels.Far] != Levels[KitLevels.Crowd] && Levels[KitLevels.Far].Bones.Bones.Length == 0 && string.Join("|", Levels[KitLevels.Far].File.Parts) == string.Join("|", Levels[KitLevels.Crowd].File.Parts);
        private bool? _farOnCrowd;

        public bool Takes(string piece) => Array.IndexOf(Replaces, piece) >= 0;
    }

    /// <summary>
    /// The modelled armour kits (Resources/Armour/Kits/&lt;Kit&gt;.&lt;level&gt;.kit.bytes) and who wears which: by his outfit's kind and design. A man with none, or with the switch
    /// off, is drawn in the lofted armour as ever.
    /// </summary>
    public static class KitShelf
    {
        /// <summary>The switch, on; <c>-hacsNoKits</c> turns it off.</summary>
        public static bool On = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsNoKits") < 0;

        /// <summary>Necks drawn in under what is worn round them (<see cref="NeckCap"/>), on; <c>-hacsNoNeckCap</c> turns it off.</summary>
        public static bool NecksIn = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsNoNeckCap") < 0;

        /// <summary><c>-hacsKitFolder DIR</c>: kit files are looked for there first (a modeller's, not yet imported).</summary>
        public static string Folder = Asked("-hacsKitFolder");

        private static string Asked(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        /// <summary>Whose outfit wears a kit, and in which fights (<see cref="KitWearers.Table"/>).</summary>
        public static Dictionary<string, string> Wearers => KitWearers.Table;
        /// <summary>The kits made on a woman's body: a woman wears these and no other, a man none of them.</summary>
        private static readonly HashSet<string> Womens = new HashSet<string> { "FugitiveDaughter" };
        private static readonly KitWearers Worn = new KitWearers(KitWearers.Table);
        // (each duellist's corner by his dress record: the shelf is asked with that alone)
        private static readonly Dictionary<DressInputs, int> Carded = new Dictionary<DressInputs, int>();

        /// <summary>The fight about to open, from its request (LiveGameFlow): a battle's key, or a duel's cards and whether the player picked each man's armour. None of it: a fight without a key.</summary>
        public static void Fight(string level = null, string red = null, bool redChosen = false, string blue = null, bool blueChosen = false) => Worn.Fight(level, red, redChosen, blue, blueChosen);

        /// <summary>The men of a source about to be built: the first of each corner is his card's.</summary>
        public static void Men(IFrameSource source)
        {
            Carded.Clear();
            for (int i = 0; i < source.FighterCount && Carded.Count < 2; i++)
            {
                FighterInfo info = source.Fighter(i);
                if (info.Dress != null && info.Corner >= 0 && info.Corner < 2 && !Carded.ContainsValue(info.Corner)) Carded[info.Dress] = info.Corner;
            }
        }

        /// <summary>Whose colours a kit's four tints are (KitZones), by the roles of the wearer's own look: its cloth, the lighter cloth and sleeves, the sash and tufts, the lacquer; "corner" his side's. The first of them that he has.</summary>
        private static readonly Dictionary<string, string[]> Roles = new Dictionary<string, string[]>
        {
            { "KnightGothic", new[] { "top", "top", "corner", "armor" } },
            // (his main cloth is the lacing of his lames; the white is his helmet's hair, his sash and cords)
            { "SamuraiTosei", new[] { "lace", "top", "cloth2", "armor" } },
            { "NightPatrol", new[] { "lace", "top", "cloth2", "armor" } },
            // (the jupon in his side's colour and, in its shade, the arming cotte; the jupon's sleeves; his belt)
            { "KnightBascinet", new[] { "cloth", "cloth2", "leather", "armor" } },
            // (his jacket; his shirt; -; his breeches)
            { "ScotsFisher", new[] { "cloth", "cloth2", "leather", "kit" } },
        };
        /// <summary>
        /// The kits whose hands are whole and closed, and what the game's own jointed ones wear in their place (HandForm.HandWear) on a man it draws those of: the gauntlets of the kit's
        /// harness, whichever his outfit's design has.
        /// </summary>
        private static readonly Dictionary<string, string> Hands = new Dictionary<string, string> { { "KnightGothic", "gothic" }, { "SamuraiTosei", "tekko" }, { "NightPatrol", "tekko" }, { "KnightBascinet", "hourglass" }, { "KnightHarness", "gothic" }, { "KnightArmet", "gothic" }, { "KnightWhite", "hourglass" }, { "KnightCovered", "hourglass" }, { "KnightMaid", "hourglass" } };
        public static string HandsOf(string kit) => Hands.TryGetValue(MadeAs(kit), out string worn) || Hands.TryGetValue(kit, out worn) ? worn : KitRecipes.IsSamurai(kit) ? "tekko" : null;

        /// <summary>
        /// Stretches a kit covers past what its file says: the knight's fauld comes down to a sixth of the pelvis, and the hose of a big man stood out through its hoops; the officer's
        /// coat closes at the collar, and a broad man's shoulder blades stood out through its back.
        /// </summary>
        private static readonly Dictionary<string, KitCover[]> Hidden = new Dictionary<string, KitCover[]>
        {
            { "KnightGothic", new[] { Round(Rig.Pelvis, 0.24, 0.45), Round(Rig.LThigh, -0.4, -0.08), Round(Rig.RThigh, -0.4, -0.08) } },
            // (the nape beside his spine rides the collar bones, and stood out through the under-dress's collar)
            { "SamuraiTosei", new[] { Round(Rig.LClavicle, -0.6, 0.4), Round(Rig.RClavicle, -0.6, 0.4) } },
            { "NightPatrol", new[] { Round(Rig.LClavicle, -0.6, 0.4), Round(Rig.RClavicle, -0.6, 0.4) } },
        };
        // (the family's, the officer's and all: a coat closed at the collar, and bare wrists inside the sleeves' ends)
        private static readonly KitCover[] FamilyHidden = { Round(Rig.LClavicle, 0.12, 0.45), Round(Rig.RClavicle, 0.12, 0.45), Behind(Rig.Chest, 0.8, 0.97) };
        private static KitCover Round(int bone, double from, double to) => new KitCover { Bone = bone, From = from, To = to, ArcFrom = -Math.PI, ArcTo = Math.PI, Clothes = true };
        private static KitCover Behind(int bone, double from, double to) => new KitCover { Bone = bone, From = from, To = to, ArcFrom = Math.PI * 0.6, ArcTo = Math.PI * 1.4, Clothes = true };

        /// <summary>
        /// What is left of the wearer's own clothes drawn in under the plates (<see cref="KitTuck"/>): the knight's hose, which stood out through the last hoop of the fauld over a raised thigh,
        /// and at the edges of the cuisse and the greave.
        /// </summary>
        private static readonly Dictionary<string, KitTuck[]> Tucked = new Dictionary<string, KitTuck[]>
        {
            { "KnightGothic", Both(Rig.LThigh, Rig.RThigh, -0.14, 0.34, 0.020).Concat(Both(Rig.LThigh, Rig.RThigh, 0.26, 1.1, 0.008)).Concat(Both(Rig.LShin, Rig.RShin, -0.1, 0.36, 0.010))
                // (his legs and hips whole, where he is wider than the harness is ever let out)
                .Concat(Both(Rig.LThigh, Rig.RThigh, -0.4, 1.3, 0, true)).Concat(Both(Rig.LShin, Rig.RShin, -0.3, 1.3, 0, true)).Append(new KitTuck { Bone = Rig.Pelvis, From = -2, To = 1.3, Whole = true }).ToArray() },
            // (his own trousers over the seat, in that harness's most, and clear of the jupon's skirt at the hips)
            { "KnightBascinet", Both(Rig.LThigh, Rig.RThigh, -0.4, 1.3, 0, true).Concat(Both(Rig.LThigh, Rig.RThigh, -0.4, 0.5, 0.045)).Append(new KitTuck { Bone = Rig.Pelvis, From = -2, To = 1.3, By = 0.045, Whole = true }).ToArray() },
        };
        /// <summary>The kit whose limbs a knight's recipe has: what is hidden and drawn in under them is the same.</summary>
        private static string MadeAs(string kit) => KitRecipes.All.TryGetValue(kit, out KitRecipe one) && one.As != null ? one.As : kit == "KnightHarness" || kit == "KnightArmet" ? "KnightGothic" : kit == "KnightWhite" || kit == "KnightCovered" || kit == "KnightMaid" ? "KnightBascinet" : kit;

        // (and a man stouter than the family is let out, his legs and hips whole, down to that, as the knight's: a heavy man's thigh stood out bare over the top of his front skirt as he
        // lunged, knelt and rode. Nobody up to that girth is touched: KitCovers.TuckIn takes in by how much he is over it, and by nothing else here)
        private static readonly KitTuck[] FamilyTucked = Both(Rig.LForearm, Rig.RForearm, 0.6, 1.02, 0.009).Concat(Both(Rig.LThigh, Rig.RThigh, -0.4, 1.3, 0, true)).Concat(Both(Rig.LShin, Rig.RShin, -0.3, 1.3, 0, true))
            .Append(new KitTuck { Bone = Rig.Pelvis, From = -2, To = 1.3, Whole = true }).ToArray();
        // (the Ming and Qing foot's hose besides, clear of the long skirt at the hips and the seat: as he marched a buttock came through it below the belt at every other step. It runs out down the
        // thigh in small steps: it is seen in the open side of the skirt. Not the other families': there hose is worn with nothing over it)
        private static readonly KitTuck[] SkirtTucked = FamilyTucked.Concat(Both(Rig.LThigh, Rig.RThigh, -0.4, 0.3, 0.013)).Concat(Both(Rig.LThigh, Rig.RThigh, -0.4, 0.42, 0.011))
            .Concat(Both(Rig.LThigh, Rig.RThigh, -0.4, 0.54, 0.008)).Append(new KitTuck { Bone = Rig.Pelvis, From = -2, To = 1.3, By = 0.032 }).ToArray();
        private static KitTuck[] Both(int left, int right, double from, double to, double by, bool whole = false) =>
            new[] { new KitTuck { Bone = left, From = from, To = to, By = by, Whole = whole }, new KitTuck { Bone = right, From = from, To = to, By = by, Whole = whole } };

        /// <summary>How much brighter (linear) than his dye a kit's first tint is worn: the samurai's lacing, narrow cords over dark lacquer, was lost in shade.</summary>
        public static float LiftOf(string kit) => kit == "SamuraiTosei" ? 2.2f : KitRecipes.All.TryGetValue(kit, out KitRecipe recipe) && recipe.Lift > 0 ? recipe.Lift : 1f;

        /// <summary>The parts a side's badge is worn on, laid in the surface itself (HacsBadge.hlsl).</summary>
        private static readonly string[] BadgeParts = { "surcoat", "breast", "back", "coat", "coat.padded", "coat.plain", "coat.boxed", "coat.dense", "coat.vest", "cuirass", "brigandine", "jack", "mail.coat", "k80.breast", "k80.back", "k00.breast", "k00.back", "k00.covered" };
        public static bool Bears(string part, string kit = null) => Array.IndexOf(BadgeParts, part) >= 0 && !(kit != null && KitRecipes.All.TryGetValue(kit, out KitRecipe recipe) && recipe.OneMans);

        private static readonly string[] CoatRoles = { "cloth", "cloth2", "strap", "armor" };
        private static readonly string[] BareRoles = { "top", "top", "leather", "armor" };
        /// <summary>The roles of a kit's tints on a man of this dress: without the jupon the knight's first is his own cotte's.</summary>
        public static string[] RolesOf(string kit, DressInputs dress) => LessOf(dress) is string[] less && Array.IndexOf(less, "surcoat") >= 0 ? BareRoles : RolesOf(kit);
        public static string[] RolesOf(string kit) => Roles.TryGetValue(kit, out string[] his) ? his : KitRecipes.All.TryGetValue(kit, out KitRecipe recipe) ? recipe.Roles : CoatRoles;

        private static readonly string[] LevelNames = { "near", "crowd", "far" };
        private static readonly Dictionary<string, KitSet> Sets = new Dictionary<string, KitSet>();

        /// <summary>The kit a man of this dress wears, or null (none for his outfit, no file, one that cannot be read, or the switch off). The main thread's.</summary>
        public static KitSet Of(DressInputs dress)
        {
            if (!On || dress == null) return null;
            string name = NameOf(dress);
            if (dress.Female && (name == null || !KitRecipes.All.TryGetValue(name, out KitRecipe hers) || !hers.Women)) return null;
            if (name == null) return null;
            int less = name.IndexOf('-');
            if (less >= 0) name = name.Substring(0, less);
            // (the harnesses are made on a man's body)
            if (dress.Female != Womens.Contains(name)) return null;
            if (!Sets.TryGetValue(name, out KitSet set)) Sets[name] = set = Load(name);
            return set;
        }

        /// <summary>The design whose headgear a man has, his own or the one he was shown to the owner in (<see cref="KitWearers.Headgear"/>).</summary>
        public static double HeadDesignOf(DressInputs dress) => Worn.HeadOf(dress.Kind, Carded.TryGetValue(dress, out int corner) ? corner : -1, dress.Raw("rosterKey").AsString(""), NameOfMan(dress)) ?? dress.Design;

        private static string NameOf(DressInputs dress)
        {
            string roster = dress.Raw("rosterKey").AsString("");
            string kit = KitRecipes.Armed(Worn.Of(dress.Kind, (int)dress.Design, Carded.TryGetValue(dress, out int corner) ? corner : -1, roster, NameOfMan(dress)), dress.Inputs.Get("style").AsString());
            // (BareHeaded: a samurai who fights without his helmet has neither it nor its mask)
            if (kit != null && dress.BareHead && KitRecipes.IsSamurai(kit.Split('-')[0])) kit += "-helmet";
            return kit ?? StandIn(dress);
        }

        /// <summary>What the kit a man of this dress is drawn in puts on his head (<see cref="KitRecipes.OnHead"/>); none where he wears no kit.</summary>
        public static HeadCover CoverOf(DressInputs dress) => KitRecipes.OnHead(Array.Find(Of(dress)?.Levels ?? Array.Empty<KitModel>(), l => l != null)?.File.Parts, LessOf(dress));

        private static readonly Dictionary<string, Task<HeadCap>> Caps = new Dictionary<string, Task<HeadCap>>();

        /// <summary>The cap or hood of the kit a man of this dress is drawn in, as it lies round the head (<see cref="HeadCap"/>); null where he has none. Made once for each kit and choice of parts; the main thread's.</summary>
        public static Task<HeadCap> CapOf(DressInputs dress)
        {
            KitSet set = Of(dress);
            KitFile file = set == null ? null : Array.Find(set.Levels, l => l != null)?.File;
            if (file == null || !Array.Exists(file.Parts, KitRecipes.IsCap)) return null;
            string[] off = LessOf(dress);
            string key = set.Name + (off == null ? "" : "-" + string.Join("-", off));
            if (Caps.TryGetValue(key, out Task<HeadCap> cap)) return cap;
            var head = new double[16];
            HelmetPlacement.Head(set.Bind[Rig.Head], set.HeadRadius, head);
            double radius = set.HeadRadius;
            return Caps[key] = Task.Run(() => HeadCap.Of(file, part => KitRecipes.IsCap(part) && (off == null || Array.IndexOf(off, part) < 0), head, radius));
        }

        /// <summary>A man's head told what his kit puts on it: for his hair, and for the head under it.</summary>
        public static void Tell(FaceRecord face, DressInputs dress, double headRadius = 0) { face.KitCover = CoverOf(dress); face.CapMade = CapOf(dress); face.NeckMade = NeckOf(dress, headRadius, out face.KitHead); }

        private static readonly Dictionary<string, Task<NeckCap>> Necks = new Dictionary<string, Task<NeckCap>>();

        /// <summary>What a man of this dress wears round his neck, for the skirt of his head (<see cref="NeckCap"/>), on the kit's own body with his head on it; <paramref name="head"/>: that head's matrix. Null where he wears no kit. The main thread's.</summary>
        private static Task<NeckCap> NeckOf(DressInputs dress, double radius, out double[] head)
        {
            head = null;
            KitSet set = Of(dress);
            KitFile file = set == null ? null : Array.Find(set.Levels, l => l != null)?.File;
            if (!NecksIn || file == null || radius <= 0) return null;
            // (a head's size in steps of two hundredths: men of one size share it)
            double ratio = Math.Round(radius / set.HeadRadius * 50) / 50;
            head = new double[16];
            HelmetPlacement.Head(set.Bind[Rig.Head], radius, head);
            string[] off = LessOf(dress);
            string key = set.Name + (off == null ? "" : "-" + string.Join("-", off)) + "|" + ratio.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Necks.TryGetValue(key, out Task<NeckCap> cap) ? cap : Necks[key] = Task.Run(() => NeckCap.Of(file, off, set.Bind, set.Bind, null, ratio, set.Most));
        }

        private static string NameOfMan(DressInputs dress) => dress.Raw("name").AsString("");

        /// <summary>What his kit's tint is multiplied by for the wear of his cloth (<see cref="KitRecipes.Wear"/>).</summary>
        public static float WearOf(string kit, DressInputs dress, int tint) => KitRecipes.All.TryGetValue(kit, out KitRecipe recipe) ? KitRecipes.Wear(recipe, NameOfMan(dress), tint) : 1f;

        /// <summary>How much of the field is on a man's legs (<see cref="KitRecipes.Mud"/>).</summary>
        public static float MudOf(string kit, DressInputs dress, bool muddy) => KitRecipes.All.TryGetValue(kit, out KitRecipe recipe) ? KitRecipes.Mud(recipe, NameOfMan(dress), muddy) : 0f;

        /// <summary>The parts of his kit a man of this dress goes without (a crest his helmet has not), null for none.</summary>
        public static string[] LessOf(DressInputs dress)
        {
            string name = NameOf(dress);
            int less = name == null ? -1 : name.IndexOf('-');
            if (less >= 0) return name.Substring(less + 1).Split('-');
            // (a plume on the man who has one, and on nobody else)
            if (name == "KnightHarness" || name == "KnightArmet" || name == "KnightWhite" || name == "KnightCovered")
                return dress.HasAccessory("plume") ? null : new[] { name == "KnightHarness" || name == "KnightArmet" ? "helmet.k80.plume" : "helmet.k00.plume" };
            if (name == null || !KitRecipes.All.TryGetValue(name, out KitRecipe recipe)) return null;
            return KitRecipes.LeftOff(recipe, NameOfMan(dress)) ?? KitRecipes.MarksOff(recipe, dress.Crest.Get("mark").AsString(), NameOfMan(dress), dress.Inputs.Get("leads").AsBool());
        }

        /// <summary>
        /// (a measure, <c>-hacsKitStandIn foot|all[:KIT]</c>) A kit to time in the place of ones not yet modelled: the Ming officer's, or the one named, on all the Ming foot, or on every man of a
        /// fight who has none of his own.
        /// </summary>
        public static string Standing = Asked("-hacsKitStandIn");
        private static string StandIn(DressInputs dress) =>
            Standing == null || !Standing.StartsWith("all") && !(Standing.StartsWith("foot") && (dress.Kind == "mingBrigandine" || dress.Kind == "mingGarrison" || dress.Kind == "mingEliteInfantry")) ? null
            : Standing.IndexOf(':') is int at && at > 0 ? Standing.Substring(at + 1) : "MingOfficer";

        /// <summary>Read the files again at the next battle (a kit just written).</summary>
        public static void Forget()
        {
            Sets.Clear();
            Families.Clear();
        }

        // (a family's file read once for all its recipes)
        private static readonly Dictionary<string, KitFile> Families = new Dictionary<string, KitFile>();

        private static KitFile FileOf(string name, string level)
        {
            if (!KitRecipes.All.TryGetValue(name, out KitRecipe recipe))
            {
                byte[] own = Bytes(name + "." + level);
                return own == null ? null : KitFile.Read(own, name + "." + level);
            }
            string file = recipe.File + "." + level;
            if (!Families.TryGetValue(file, out KitFile whole))
            {
                byte[] bytes = Bytes(file);
                Families[file] = whole = bytes == null ? null : KitFile.Read(bytes, file);
            }
            return whole?.Only(name, recipe.Parts);
        }

        private static KitSet Load(string name)
        {
            var set = new KitSet { Name = name };
            bool any = false;
            for (int level = 0; level < 3; level++)
            {
                string file = name + "." + LevelNames[level];
                try
                {
                    KitFile read = FileOf(name, LevelNames[level]);
                    if (read == null) continue;
                    set.Bind ??= KitBodies.Bind(read, out set.HeadRadius, out set.Girths) ?? throw new InvalidDataException(file + ": made on a body '" + read.Body + "' not known here");
                    if (read.Body == KitBodies.Mended) set.OnMended = true;
                    set.Levels[level] = new KitModel(read, set.Bind);
                    // (the nearest level's covers and what it brings are the kit's: its levels are one kit)
                    set.Covers ??= read.Covers;
                    set.Replaces ??= KitRecipes.All.TryGetValue(name, out KitRecipe left) && left.Leaves != null ? Array.FindAll(read.Replaces, piece => Array.IndexOf(left.Leaves, piece) < 0) : read.Replaces;
                    any = true;
                }
                catch (InvalidDataException e) { Debug.LogError("[kits] " + e.Message); }
            }
            if (!any) return null;
            KitCover[] more = KitRecipes.IsSamurai(name) ? Hidden["SamuraiTosei"] : Hidden.TryGetValue(MadeAs(name), out KitCover[] his) ? his : MadeAs(name) == name && KitRecipes.All.ContainsKey(name) ? FamilyHidden : null;
            if (more != null)
            {
                var covers = new List<KitCover>(set.Covers);
                covers.AddRange(more);
                set.Covers = covers.ToArray();
            }
            for (int level = 1; level < 3; level++) set.Levels[level] ??= set.Levels[level - 1];
            for (int level = 1; level >= 0; level--) set.Levels[level] ??= set.Levels[level + 1];
            return set;
        }

        private static byte[] Bytes(string file)
        {
            if (!string.IsNullOrEmpty(Folder))
            {
                string path = Path.Combine(Folder, file + ".kit.bytes");
                if (File.Exists(path)) return File.ReadAllBytes(path);
            }
            return ResourceBytes.Take("Armour/Kits/" + file + ".kit");
        }

        // ---- the loft under a kit

        /// <summary>The man's dress with what his kit brings taken out of his look, so the loft makes only the rest of him; his look as it was is kept beside it.</summary>
        public static ArmourDress Under(ArmourDress dress, DressInputs record)
        {
            KitSet kit = dress == null ? null : Of(record);
            if (kit == null) return dress;
            dress.Kit = kit;
            dress.KitOff = LessOf(record);
            dress.Worn = dress.Look;
            foreach (string piece in new[] { "armor", "top", "bottom", "feet" }) if (kit.Takes(piece)) dress.Look = Js2.With(dress.Look, piece, DressValue.Null);
            return dress;
        }

        /// <summary>
        /// What shows of the wearer's own clothes under a kit dyed to go with it, as drawn only: the bascinet knight's kit brings his hose as far as mid-thigh in a dark shade of its first
        /// tint, and his own trousers over the seat are the same.
        /// </summary>
        public static void Dye(RolePalette palette, ArmourDress dress, DressInputs record, int cornerHex, int skinHex)
        {
            if (MadeAs(dress.Kit.Name) != "KnightBascinet" || dress.Worn == null) return;
            string role0 = RolesOf(dress.Kit.Name, record)[0];
            R128Color tint = role0[0] == '#' ? new R128Color(Convert.ToInt32(role0.Substring(1), 16)) : PaintRoles.RoleColors(HandsFeetDress.DressFor(record, dress.Worn), cornerHex, new R128Color(skinHex)).Get(RolesOf(dress.Kit.Name, record)[0]);
            if (tint == null) return;
            // (KitZone's cloth_dark, a share of the linear colour)
            double dark = Math.Pow(KitZone.Named("cloth_dark").R, 1 / 2.2);
            foreach (string role in new[] { "kit", "trim2" })
            {
                int at = palette.Names.IndexOf(role);
                if (at < 0) continue;
                R128Color c = palette.Colors[at] = tint.Clone();
                c.R *= dark;
                c.G *= dark;
                c.B *= dark;
            }
        }

        /// <summary>The finished body less what the kit's covers hide (plain arrays: a worker's).</summary>
        /// <param name="off">The parts of it he goes without.</param><param name="head">His head's size over the kit's body's.</param><param name="crowd">A crowd man's: the coarser level is on him too.</param>
        public static FitFinal Cut(FitFinal f, KitSet kit, BoneFrame[] frames, double[] girth, string[] off = null, double head = 1, bool crowd = false)
        {
            if (kit.Covers == null || kit.Covers.Length == 0) return f;
            bool[] inside = KitCovers.Inside(f.Positions, f.Regions, f.SkinIndex, f.SkinWeight, frames, kit.Covers);
            var drawn = (float[])f.Positions.Clone();
            bool Arm(int v)
            {
                double rides = 0;
                for (int s = v * 4; s < v * 4 + 4; s++) if (f.SkinIndex[s] == Rig.LUpperArm || f.SkinIndex[s] == Rig.RUpperArm) rides += f.SkinWeight[s];
                return rides > 0.5;
            }
            if (NecksIn) NeckCap.Of(kit.Levels[KitLevels.Near].File, off, kit.Bind, frames, girth, head, kit.Most)?.TuckIn(drawn, f.Regions, inside, f.Indices, Arm);
            if (NecksIn && crowd && kit.Levels[KitLevels.Crowd] != kit.Levels[KitLevels.Near]) NeckCap.Of(kit.Levels[KitLevels.Crowd].File, off, kit.Bind, frames, girth, head, kit.Most)?.TuckIn(drawn, f.Regions, inside, f.Indices, Arm);
            int[] indices = KitCovers.Kept(f.Indices, inside, out int[] order);
            float[] positions = KitCovers.Pick(drawn, order, 3);
            KitTuck[] tucks = Tucked.TryGetValue(MadeAs(kit.Name), out KitTuck[] his) ? his : KitRecipes.All.TryGetValue(kit.Name, out KitRecipe recipe) ? recipe.Bare ? null : recipe.File == KitRecipes.Family ? SkirtTucked : FamilyTucked : null;
            if (tucks != null) KitCovers.TuckIn(positions, KitCovers.Pick(f.SkinIndex, order, 4), KitCovers.Pick(f.SkinWeight, order, 4), frames, tucks, girth, kit.Most);
            return new FitFinal
            {
                Vertices = order.Length, Indices = indices, Positions = positions, Normals = KitCovers.Pick(f.Normals, order, 3), Uvs = KitCovers.Pick(f.Uvs, order, 2),
                Regions = KitCovers.Pick(f.Regions, order, 1), Rigid = KitCovers.Pick(f.Rigid, order, 1), SkinIndex = KitCovers.Pick(f.SkinIndex, order, 4), SkinWeight = KitCovers.Pick(f.SkinWeight, order, 4),
                Sway = KitCovers.Pick(f.Sway, order, 1), Air = KitCovers.Pick(f.Air, order, 1), FallOff = KitCovers.Pick(f.FallOff, order, 4), FallWay = KitCovers.Pick(f.FallWay, order, 4),
                Covered = f.Covered, HiddenTriangles = f.HiddenTriangles + (f.Indices.Length - indices.Length) / 3, Skirt = f.Skirt,
            };
        }
    }

    /// <summary>A kit's level as a Unity mesh for <c>Hacs/Showcase/Kit</c> (Unity's axes: z as drawn), and its one material.</summary>
    public static class KitMeshes
    {
        /// <summary>How many of a file's first parts can be hidden for a man alone.</summary>
        public const int MaskedParts = 24;
        /// <summary>Added to the colour a vertex takes where the side's badge is worn (KIT_BADGE_SLOTS, HacsKitVert.hlsl).</summary>
        private const int BadgeSlots = 16;

        /// <summary>The mesh: colour a zone's (its alpha, on the coarse levels, ten times how far (m) a point is from its piece's edge: <see cref="KitEdges"/>), uv0 (metres, metalness, roughness), uv1 (the wearer's colour it takes or -1, its part, sway, its finish), uv2 its bones, uv3 their weights.</summary>
        public static Mesh Of(KitFile kit)
        {
            bool coarse = kit.Level != "near";
            KitEdges edges = coarse ? new KitEdges(kit) : null;
            int n = coarse ? edges.Distance.Length : kit.Vertices;
            float[] position = kit.Position, normal = kit.Normal, uv = kit.Uv, sway = kit.Sway, weight = kit.Weights;
            byte[] zoneOf = kit.Zone, partOf = kit.Part, sideOf = kit.Side, sootOf = kit.Soot;
            int[] boneOf = kit.BoneIndex, index = coarse ? edges.Index : kit.Index;
            if (coarse)
            {
                position = edges.Grown(position, 3);
                normal = edges.Grown(normal, 3);
                uv = edges.Grown(uv, 2);
                sway = edges.Grown(sway, 1);
                zoneOf = edges.Grown(zoneOf);
                partOf = edges.Grown(partOf);
                sideOf = edges.Grown(sideOf);
                if (sootOf != null) sootOf = edges.Grown(sootOf);
                edges.Grown(kit.BoneIndex, kit.Weights, out boneOf, out weight);
            }
            var points = new Vector3[n];
            var normals = new Vector3[n];
            var colours = new Color[n];
            var flat = new Vector2[n];
            var uv0 = new List<Vector4>(n);
            var uv1 = new List<Vector4>(n);
            var bones = new List<Vector4>(n);
            var weights = new List<Vector4>(n);
            var zones = new KitZone[kit.Zones.Length * kit.Parts.Length];
            for (int z = 0; z < zones.Length; z++) zones[z] = coarse ? KitZone.Coarse(kit.Kit, kit.Parts[z / kit.Zones.Length], kit.Zones[z % kit.Zones.Length]) : KitZone.Of(kit.Kit, kit.Zones[z % kit.Zones.Length]);
            if (KitRecipes.All.TryGetValue(kit.Kit, out KitRecipe recipe) && recipe.Finished)
                for (int z = 0; z < zones.Length; z++) zones[z] = KitZone.OfHarness(zones[z], kit.Zones[z % kit.Zones.Length]);
            for (int v = 0; v < n; v++)
            {
                KitZone zone = zones[partOf[v] * kit.Zones.Length + zoneOf[v]];
                points[v] = new Vector3(position[v * 3], position[v * 3 + 1], SimDrawn.Z(position[v * 3 + 2]));
                normals[v] = new Vector3(normal[v * 3], normal[v * 3 + 1], SimDrawn.Z(normal[v * 3 + 2])).normalized;
                // (an inner face, seen up a hem or into a sleeve, is in the piece's own shade)
                // (a brigandine's plates: their side is 2 and the mm to the panel's edge, 0.2 m in the colour's alpha)
                float shade = sideOf[v] == 1 ? 0.6f : 1f;
                if (sootOf != null) shade *= 1f - 0.78f * sootOf[v] / 255f;
                colours[v] = new Color(zone.R * shade, zone.G * shade, zone.B * shade, coarse ? edges.Distance[v] / KitEdges.Most : zone.Finish == KitZone.Plates && sideOf[v] > 1 ? (sideOf[v] - 2) * 0.005f : 1f);
                flat[v] = new Vector2(uv[v * 2], uv[v * 2 + 1]);
                float closer = zone.Closer > 0 ? zone.Closer : 1f;
                uv0.Add(new Vector4(flat[v].x * closer, flat[v].y * closer, zone.Metallic, zone.Roughness));
                uv1.Add(new Vector4(zone.Tint + (KitShelf.Bears(kit.Parts[partOf[v]], kit.Kit) ? BadgeSlots : 0), partOf[v], sway[v], zone.Finish));
                bones.Add(new Vector4(boneOf[v * 4], boneOf[v * 4 + 1], boneOf[v * 4 + 2], boneOf[v * 4 + 3]));
                weights.Add(new Vector4(weight[v * 4], weight[v * 4 + 1], weight[v * 4 + 2], weight[v * 4 + 3]));
            }
            var triangles = new int[index.Length];
            for (int t = 0; t < triangles.Length; t += 3)
            {
                triangles[t] = index[t];
                triangles[t + 1] = index[t + SimDrawn.B];
                triangles[t + 2] = index[t + SimDrawn.C];
            }
            var mesh = new Mesh { name = kit.Kit + "." + kit.Level, hideFlags = HideFlags.HideAndDontSave, indexFormat = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.colors = colours;
            mesh.tangents = SplitMeshes.Tangents(points, normals, flat, new List<int[]> { triangles });
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetUVs(2, bones);
            mesh.SetUVs(3, weights);
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return mesh;
        }

        /// <summary>The kits' material (Resources/Armour/Kits/HacsKit, which holds the shader for a build): one side drawn where the level has inner faces of its own, both where it is a single skin.</summary>
        public static Material MaterialOf(KitFile kit)
        {
            var asset = Resources.Load<Material>("Armour/Kits/HacsKit");
            if (asset == null) return null;
            bool inner = Array.IndexOf(kit.Side, (byte)1) >= 0;
            var material = new Material(asset) { name = "Kit " + kit.Kit + "." + kit.Level, hideFlags = HideFlags.HideAndDontSave, enableInstancing = true };
            material.SetFloat("_Cull", (float)(inner ? CullMode.Back : CullMode.Off));
            return material;
        }
    }
}
