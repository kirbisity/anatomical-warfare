// src/horses.js's functions (slice C4d), line for line, in the source's order. Its tables are HorsesTables (t.Horses) and, for robot dogs,
// RobotDogsTables (t.RobotDogs), both generated; the outfits it asks are C6b.2's (Outfits.OutfitOf, FactionOf), which take the world's memo.
// robotdogs.js has no function the port needs: dogShape, dogHarmAt and dogTurning run at its load and their results are its tables.
// Port differences, unreachable from callers (PARITY, quirks): an Object.prototype name ('constructor') as a breed or barding key is an unknown key
// here (JS finds a function); `inputs.mounted` null and undefined are both JsValue (the seam keeps them apart); a `on` that is no boolean is a bool.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public static class HorsesFns
    {
        // ---- horses.js:135-144 NONE: the module's own object, which is also every `legs: NONE` of BARDING (the bare horse's parts are all it) ---------

        private static BardingPart None(Tables t) => t.Horses.Barding["bare"].Parts["head"];

        // ---- horses.js:160 bardingAt ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// What a horse's armour keeps out at one of its parts, struck at `height` (m above the ground under it; the default, Infinity: anywhere the armour
        /// covers): the part's protection (the table's own object), or none (NONE, the table's own too) below the armour's reach (`from`, of the withers'
        /// height). `withers` defaults to 1.5, `facing` to null.
        /// </summary>
        public static BardingPart BardingAt(Tables t, string barding, string part, double height = double.PositiveInfinity, double withers = 1.5, BardingFacing facing = null)
        {
            BardingKit kit = JsObj.At(t.Horses.Barding, barding);
            BardingPart protection = (kit != null ? JsObj.At(kit.Parts, part) : null) ?? None(t);
            if (protection.From.HasValue && height < protection.From.Value * withers) return None(t);
            // (A piece hung on one side of the part, `faces` [forward, up] in the horse's frame, covers within `within` rad of that
            // way: struck where the part's surface faces further off (`facing`: { normal, yaw }, the struck surface's outward normal
            // and the horse's heading), the bare horse.)
            if (protection.Faces != null && facing != null)
            {
                double ahead = facing.Normal[0] * JsMath.Cos(facing.Yaw) - facing.Normal[2] * JsMath.Sin(facing.Yaw);
                double forward = protection.Faces[0];
                double up = protection.Faces[1];
                if ((ahead * forward + facing.Normal[1] * up) / JsMath.Hypot(forward, up) < JsMath.Cos(protection.Within ?? double.NaN)) return None(t);
            }
            return protection;
        }

        // ---- horses.js:175 breedOf -----------------------------------------------------------------------------------------------------------

        /// <summary>A mount's breed: a horse, or a robot dog (robotdogs.js): the table's own object, null (undefined) for a key that is neither.</summary>
        public static IBreed BreedOf(Tables t, string key) => (IBreed)JsObj.At(t.Horses.Horses, key) ?? JsObj.At(t.RobotDogs.RobotDogs, key);

        // ---- horses.js:181 breedKeyOf ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The breed he rides: his own (`outfit.horse`, a breed key: a man of an army that bought its horses bigger than his kit's
        /// people rode, the Ming border cavalry in a Mongol-cut coat) before his kit's; null if he does not ride.
        /// </summary>
        public static string BreedKeyOf(Tables t, MemoTables memo, IOutfitInputs inputs)
        {
            string own = inputs.Outfit?.Horse;
            OutfitSpec spec = Outfits.OutfitOf(t, memo, inputs).Spec;
            string kit = spec.Horse ?? PeopleHorse(t, spec, inputs.Outfit?.Kind);
            if (BreedOf(t, kit) == null) return null;
            return JsObj.At(t.Horses.Horses, own) != null ? own : kit;
        }

        // ---- horses.js:190 HORSELESS_FACTIONS, :199 peopleHorse --------------------------------------------------------------------------------------

        /// <summary>`/^[a-z]+/.exec(text)?.[0]`: the run of lower-case ASCII letters a text begins with, null for none (or for null).</summary>
        private static string LeadingLetters(string text)
        {
            if (text == null) return null;
            int end = 0;
            while (end < text.Length && text[end] >= 'a' && text[end] <= 'z') end++;
            return end == 0 ? null : text.Substring(0, end);
        }

        /// <summary>
        /// The horse a man of a kit that names none rides (2026-11-13, the user's call: any man may be put on a horse, a bannerman
        /// or a Ming line soldier as readily as a born horseman): the breed his own army's riders ride (the riding kits of his
        /// faction whose names begin as his kit's does: a Ming garrison man on the Ming riders' horse, not the Han cavalry's), else
        /// the commonest among all his faction's riding kits, else the riding warhorse (a people with no horses of its own mounted
        /// on bought or taken ones, as the Spanish horses came to the Mexica and the Inca); none for a beast or a machine.
        /// </summary>
        private static string PeopleHorse(Tables t, OutfitSpec spec, string kind)
        {
            if (spec.Faction == "primates" || spec.Faction == "machines" || spec.Machine == true) return null;
            string line = LeadingLetters(kind ?? "");
            TableMap<OutfitSpec> outfits = t.Outfits.Outfits;
            var riders = new List<int>(); // the indices of Object.entries(OUTFITS) that ride (filter keeps their order)
            for (int i = 0; i < outfits.Count; i++)
            {
                OutfitSpec kit = outfits.ValueAt(i);
                if (kit.Faction == spec.Faction && JsObj.At(t.Horses.Horses, kit.Horse) != null) riders.Add(i);
            }
            var own = new List<int>();
            for (int i = 0; i < riders.Count; i++)
                if (line != null && LeadingLetters(outfits.KeyAt(riders[i])) == line) own.Add(riders[i]);
            // (Map insertion order: a breed's place is where it first came.)
            List<int> from = own.Count > 0 ? own : riders;
            var breeds = new List<string>();
            var counts = new List<double>();
            for (int i = 0; i < from.Count; i++)
            {
                string breed = outfits.ValueAt(from[i]).Horse;
                int at = breeds.IndexOf(breed);
                if (at < 0)
                {
                    breeds.Add(breed);
                    counts.Add(1);
                }
                else counts[at] = counts[at] + 1;
            }
            // (The commonest; a tie goes to the kit listed first.)
            string best = null;
            double bestCount = 0;
            for (int i = 0; i < breeds.Count; i++)
                if (best == null || counts[i] > bestCount)
                {
                    best = breeds[i];
                    bestCount = counts[i];
                }
            return best ?? "warhorse";
        }

        // ---- horses.js:213 canRide, :218 kitRides ------------------------------------------------------------------------------------------------

        /// <summary>Whether a character can ride: any man (his kit's horse, or his people's: peopleHorse); not a beast or a machine.</summary>
        public static bool CanRide(Tables t, MemoTables memo, IOutfitInputs inputs) => BreedKeyOf(t, memo, inputs) != null;

        /// <summary>Whether his kit itself is a rider's (names its horse): what a story's coat for a mounted place is chosen by (story/battles/north.js).</summary>
        public static bool KitRides(Tables t, MemoTables memo, IOutfitInputs inputs) => BreedOf(t, Outfits.OutfitOf(t, memo, inputs).Spec.Horse) != null;

        // ---- horses.js:228 mountOf -----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// His horse and its armour (null if he does not ride): { breed, barding, finish }. The bard is finished as his own
        /// harness is (`finish`: `style` fluted, etched or plain plate; `steel` its colour; `lace` a laced bard's lacing, as his
        /// lamellar's: his kit's cord, else his people's, else his lace; `cloth` and `gold` a brigandine bard's facing and its
        /// studs, his own coat's: its cloth, else its colour, and its gilt).
        /// </summary>
        public static MountKit MountOf(Tables t, MemoTables memo, IOutfitInputs inputs)
        {
            OutfitWorn worn = Outfits.OutfitOf(t, memo, inputs);
            OutfitSpec spec = worn.Spec;
            OutfitDesignArmor armor = worn.Look?.Armor; // (`look?.armor ?? {}`: an absent armour has none of the keys read below)
            string breed = BreedKeyOf(t, memo, inputs);
            if (breed == null) return null;
            var finish = new Finish
            {
                Style = Truthy(armor?.Fluted ?? JsValue.Undefined) ? "fluted" : armor?.Joust == true ? "etched" : "plain",
                Steel = armor?.Color,
                Lace = armor?.Cord ?? JsObj.At(t.Outfits.Factions, Outfits.FactionOf(t, memo, inputs))?.LamellarCord ?? armor?.Lace,
                Cloth = armor?.Cloth ?? armor?.Color,
                Gold = armor?.Gold,
            };
            // (His own word over his kit's: `outfit.barding`, a level's cast.)
            string barding = inputs.Outfit?.Barding ?? spec.Barding;
            return new MountKit(breed, JsObj.At(t.Horses.Barding, barding) != null ? barding : "bare", finish);
        }

        /// <summary>JS truthiness of a value: false, 0, -0, NaN, '', null and undefined are falsy; anything else is not.</summary>
        private static bool Truthy(JsValue v)
        {
            switch (v.Kind)
            {
                case JsKind.Bool: return v.Number != 0;
                case JsKind.Number: return v.Number != 0 && !double.IsNaN(v.Number);
                case JsKind.String: return v.Text.Length > 0;
                case JsKind.Object:
                case JsKind.Function: return true;
                default: return false;
            }
        }

        private static bool TruthyObject(object v) =>
            v != null && (v is bool b ? b : v is double d ? d != 0 && !double.IsNaN(d) : !(v is string s) || s.Length > 0);

        // ---- horses.js:244 boltedOn, :249 isMounted, :254 mountAll --------------------------------------------------------------------------------

        /// <summary>Whether his kit is bolted to its mount (a robot dog's: robotdogs.js): he is always on it, never on foot.</summary>
        public static bool BoltedOn(Tables t, MemoTables memo, IOutfitInputs inputs) => Outfits.OutfitOf(t, memo, inputs).Spec.Bolted == true;

        /// <summary>Whether he is on a horse: set to ride (`inputs.mounted`) and his kit rides; or bolted to his mount (boltedOn).</summary>
        public static bool IsMounted(Tables t, MemoTables memo, IHorseInputs inputs) =>
            (Truthy(inputs.Mounted) || BoltedOn(t, memo, inputs)) && CanRide(t, memo, inputs);

        /// <summary>The fighters of a roster who can ride, set to ride (`on`) or to fight on foot; the rest are left as they are. Returns how many ride.</summary>
        public static double MountAll(Tables t, MemoTables memo, IReadOnlyList<IHorseInputs> roster, bool on)
        {
            double riders = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                IHorseInputs inputs = roster[i];
                if (!CanRide(t, memo, inputs)) continue;
                inputs.Mounted = JsValue.Of(on || BoltedOn(t, memo, inputs));
                riders += 1;
            }
            return riders;
        }

        // ---- horses.js:265 sidesMounted, :278 mountedTeams ----------------------------------------------------------------------------------------

        /// <summary>
        /// The sides an older setup's side-level `mounted` ('red', 'blue', 'both', true for both, or { red: bool, blue: bool }) names. An object is an
        /// OrderedMap&lt;string, JsValue&gt; (a record as the codec holds one untyped); any other object (an array) has neither key.
        /// </summary>
        public static string[] SidesMounted(JsValue value)
        {
            if ((value.Kind == JsKind.String && value.Text == "both") || (value.Kind == JsKind.Bool && value.Bool)) return new[] { "red", "blue" };
            if (value.Kind == JsKind.String && (value.Text == "red" || value.Text == "blue")) return new[] { value.Text };
            if (Truthy(value) && value.Kind == JsKind.Object)
            {
                var named = new List<string>();
                var record = value.Object as OrderedMap<string, JsValue>;
                var table = value.Object as TableRecord;
                string[] corners = { "red", "blue" };
                for (int i = 0; i < corners.Length; i++)
                {
                    if (record != null && record.TryGetValue(corners[i], out JsValue held) && Truthy(held)) named.Add(corners[i]);
                    else if (table != null && TruthyObject(table.Get(corners[i]))) named.Add(corners[i]);
                }
                return named.ToArray();
            }
            return new string[0];
        }

        /// <summary>
        /// A setup file's fighters with each one's own `mounted` set. A fighter's own
        /// `mounted` wins; one with none rides if his side was named in the file's
        /// side-level `mounted` (or `mountedSides`: an older setup) and his kit rides.
        /// Returns { red: [inputs...], blue: [inputs...] } as copies.
        /// </summary>
        public static MountedTeams MountedTeamsOf(Tables t, MemoTables memo, IMountedFile file)
        {
            JsValue sides = file.Mounted;
            if (sides.IsNullish) sides = file.MountedSides;
            if (sides.IsNullish) sides = file.TeamsMounted;
            if (sides.IsNullish) sides = file.TeamsMountedSides;
            string[] named = SidesMounted(sides);
            return new MountedTeams(Team(t, memo, file, named, "red"), Team(t, memo, file, named, "blue"));
        }

        private static List<IHorseInputs> Team(Tables t, MemoTables memo, IMountedFile file, string[] named, string corner)
        {
            IReadOnlyList<IHorseInputs> entries = file.Team(corner) ?? throw new InvalidOperationException("horses.js mountedTeams: file.teams." + corner + " is undefined (TypeError in JS)");
            var team = new List<IHorseInputs>();
            for (int i = 0; i < entries.Count; i++)
            {
                IHorseInputs inputs = entries[i].Spread();
                if (inputs.Mounted.Kind == JsKind.Undefined && JsObj.Includes(named, corner) && CanRide(t, memo, inputs)) inputs.Mounted = JsValue.True;
                team.Add(inputs);
            }
            return team;
        }
    }
}
