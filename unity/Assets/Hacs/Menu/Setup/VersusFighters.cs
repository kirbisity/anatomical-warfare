using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>A fighter a versus corner may be (roster.js WARRIORS): the key the bout is told by, his name, his short line and his faction. Plain data.</summary>
    public sealed class FighterOption
    {
        public readonly string Key, Name, Line, Faction;
        public readonly bool Flagship;

        /// <summary>His key in the portrait sheets' index (a Deadliest Warrior man's own key).</summary>
        public string PortraitKey => Key;

        public FighterOption(string key, string name, string line, string faction, bool flagship)
        {
            Key = key;
            Name = name;
            Line = line;
            Faction = faction;
            Flagship = flagship;
        }
    }

    /// <summary>What a versus corner fights with: a roster fighter (by index in <see cref="VersusFighters.Fighters"/>) or a saved/pasted one (his own inputs).</summary>
    public sealed class FighterPick
    {
        public readonly int Index;
        public readonly SavedFighter Saved;
        /// <summary>What was chosen for him on this side (mounted, armour: VersusKits), or null: he is as he is.</summary>
        public readonly KitChoice Kit;
        /// <summary>Whether a kit was chosen for him (for Menu.UI, which may not name Sim types).</summary>
        public bool HasKit => Kit != null;

        private FighterPick(int index, SavedFighter saved, KitChoice kit = null)
        {
            Index = index;
            Saved = saved;
            Kit = kit == null || kit.IsEmpty ? null : kit;
        }

        /// <summary>The same fighter with <paramref name="kit"/> chosen for him (null or empty: none).</summary>
        public FighterPick WithKit(KitChoice kit) => new FighterPick(Index, Saved, kit);

        public static FighterPick Roster(int index) => new FighterPick(index, null);

        public static FighterPick Kept(SavedFighter fighter) => new FighterPick(-1, fighter ?? throw new ArgumentNullException(nameof(fighter)));

        public bool IsSaved => Saved != null;
    }

    /// <summary>
    /// The fighters a Deadliest Warrior (versus) corner picks from: the roster's warriors in its order, each with his name and a short line of
    /// his kit (the roster's own `line`). The Unity menu has no content of its own, so <see cref="Load"/> makes it (once) from the sim's data.
    /// </summary>
    public sealed class VersusFighters
    {
        /// <summary>The place a versus bout is fought in from the menu (the Colosseum: the mode's default).</summary>
        public const string Place = GameEntries.DefaultPlace;

        private static GameContent _made;

        public readonly IReadOnlyList<FighterOption> Fighters;

        private readonly GameContent _content;

        private VersusFighters(GameContent content, IReadOnlyList<FighterOption> fighters)
        {
            _content = content;
            Fighters = fighters;
        }

        public static VersusFighters Of(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            var list = new List<FighterOption>();
            foreach (RosterCard card in content.Roster.Warriors) list.Add(new FighterOption(card.Key, card.Title, card.Line ?? "", card.Faction, card.Flagship)); // js-for-of
            return new VersusFighters(content, list);
        }

        /// <summary>The fighters of the content made from the sim's data files (<paramref name="readData"/>: a file of Sim/Data by its name), made once.</summary>
        public static VersusFighters Load(Func<string, string> readData)
        {
            if (readData == null) throw new ArgumentNullException(nameof(readData));
            if (_made == null) _made = GameContent.Load(readData);
            return Of(_made);
        }

        /// <summary>The content these fighters were made from (the picker reads regions, factions and cards from it).</summary>
        public GameContent Content => _content;

        /// <summary>How everything picked is grouped (PickBook).</summary>
        public PickBook Picks => PickBook.Of(_content);

        /// <summary>The rating, cost and Random fight of these fighters (<see cref="VersusMatch"/>).</summary>
        public VersusMatch Match => _match ??= new VersusMatch(_content, this);

        private VersusMatch _match;

        /// <summary>The index of a fighter by his key, -1 if none.</summary>
        public int IndexOf(string key)
        {
            for (int i = 0; i < Fighters.Count; i++) if (Fighters[i].Key == key) return i;
            return -1;
        }

        /// <summary>A fighter drawn by a seed (the Random button): the same seed draws the same fighter.</summary>
        public int Draw(int seed)
        {
            uint x = unchecked((uint)seed * 2654435761u + 40503u);
            x ^= x >> 15;
            x = unchecked(x * 2246822519u);
            x ^= x >> 13;
            return (int)(x % (uint)Fighters.Count);
        }

        // ---- My fighters and fighter codes ----

        /// <summary>The store of saved sides and fighters over the content (the screen hands PlayerPrefs in as <paramref name="read"/> and <paramref name="write"/>).</summary>
        public MyFighters Saves(Func<string> read, Action<string> write) => new MyFighters(this, new SavedSetupStore(_content, read, write));

        /// <summary>The character creator over these fighters, keeping what it makes in <paramref name="mine"/> (<see cref="Saves"/>), where the versus lists find it.</summary>
        public FighterCreator Creator(MyFighters mine) => new FighterCreator(this, mine, _content);

        /// <summary>A saved fighter's title, for the menu UI (which references no sim type).</summary>
        public string SavedTitle(int index) => Saved(index).Title;

        /// <summary>The roster fighter at <paramref name="index"/> as a saved fighter (what Save this fighter keeps).</summary>
        public SavedFighter Saved(int index)
        {
            if (index < 0 || index >= Fighters.Count) throw new ArgumentOutOfRangeException(nameof(index));
            return SavedFighters.OfRoster(_content, Fighters[index].Key);
        }

        /// <summary>The fighter's code to copy.</summary>
        public string Code(SavedFighter fighter) => SavedSetupStore.FighterCode(fighter);

        /// <summary>The fighter a code holds, or null for text that is not a fighter's code (a fighter of a style this game lacks included).</summary>
        public SavedFighter FromCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            SavedFighter fighter = SavedSetupStore.FighterFromCode(_content, code.Trim());
            if (fighter == null) return null;
            try { SavedFighters.InputsOf(fighter.Inputs); } catch (Exception) { return null; } // (a man this game cannot read starts no bout)
            return fighter;
        }

        /// <summary>The request for two picks (roster or saved), fought where <see cref="PlaceFor"/> says (unless a place is given) with the dice <paramref name="seed"/>; a saved fighter rides in the request as his own inputs.</summary>
        public GameRequest Request(FighterPick red, FighterPick blue, int seed = 1, string place = null, int playAs = 0)
        {
            if (red == null) throw new ArgumentNullException(nameof(red));
            if (blue == null) throw new ArgumentNullException(nameof(blue));
            if (!red.IsSaved && !blue.IsSaved && red.Kit == null && blue.Kit == null) return Request(red.Index, blue.Index, seed, place, playAs);
            string redName = red.IsSaved ? red.Saved.Title : Fighters[red.Index].Name;
            string blueName = blue.IsSaved ? blue.Saved.Title : Fighters[blue.Index].Name;
            var request = new GameRequest { Mode = GameModeKeys.Versus, Place = place, Seed = seed, PlayAs = playAs, Title = redName + " against " + blueName };
            var fighters = new System.Text.StringBuilder("{");
            if (red.IsSaved) fighters.Append("\"red\":[").Append(SavedFighters.JsonOf(red.Saved)).Append(']');
            else request.Red.Add(Fighters[red.Index].Key);
            if (blue.IsSaved) fighters.Append(red.IsSaved ? "," : "").Append("\"blue\":[").Append(SavedFighters.JsonOf(blue.Saved)).Append(']');
            else request.Blue.Add(Fighters[blue.Index].Key);
            if (fighters.Length > 1) request.FightersJson = fighters.Append('}').ToString();
            SayKits(request, red, blue);
            SayFaces(request, red, blue);
            return request;
        }

        // The face a made fighter shaped (his `look.faceCustom`, which the fight's inputs leave out) rides as the request's `faces`, for his own man only (as the web puts the face on the made fighter).
        private static void SayFaces(GameRequest request, FighterPick red, FighterPick blue)
        {
            string redFace = red.IsSaved ? FighterCreator.FaceJsonOf(red.Saved) : null, blueFace = blue.IsSaved ? FighterCreator.FaceJsonOf(blue.Saved) : null;
            if (redFace == null && blueFace == null) return;
            var faces = new System.Text.StringBuilder("{");
            if (redFace != null) faces.Append("\"red\":[").Append(redFace).Append(']');
            if (blueFace != null) faces.Append(redFace != null ? "," : "").Append("\"blue\":[").Append(blueFace).Append(']');
            request.FacesJson = faces.Append('}').ToString();
        }

        /// <summary>What each fighter brings (ride or not, armour, adjusting his weapons) over these fighters.</summary>
        public VersusKits Kits => VersusKits.Of(this, _content);

        /// <summary>The weathers a place offers a duel (its own as a custom battle's ground), or none.</summary>
        public CustomWeathers WeathersOf(string place)
        {
            foreach (string map in _content.Custom.MapKeys()) if (map == place) return CustomWeathers.Of(_content, place);
            return null;
        }

        /// <summary>The place horsemen fight in (the open field, with room to charge and wheel round).</summary>
        public const string RidersPlace = "field";

        // The picks' chosen kits (VersusKits) as the request's `kits`; the field in place of the default Colosseum where either rides.
        private void SayKits(GameRequest request, FighterPick red, FighterPick blue)
        {
            if (red.Kit != null || blue.Kit != null)
            {
                var kits = new System.Text.StringBuilder("{");
                if (red.Kit != null) kits.Append("\"red\":").Append(red.Kit.Json());
                if (blue.Kit != null) kits.Append(red.Kit != null ? "," : "").Append("\"blue\":").Append(blue.Kit.Json());
                request.KitsJson = kits.Append('}').ToString();
            }
            request.Place = PlaceFor(request.Place, red, blue);
        }

        /// <summary>The place of a fight with a weapon in it.</summary>
        public const string ArmedPlace = "colosseum";

        /// <summary>The place of two men with nothing in their hands.</summary>
        public const string UnarmedPlace = "ring";

        /// <summary>
        /// Where the two picks fight (menu.js:830): the open field if either rides, the Colosseum if either is armed, the ring if both are bare-handed.
        /// A place the player chose (<paramref name="chosen"/>, not null or empty) stands.
        /// </summary>
        public string PlaceFor(string chosen, FighterPick red, FighterPick blue)
        {
            if (!string.IsNullOrEmpty(chosen)) return chosen;
            if (Rides(red) || Rides(blue)) return RidersPlace;
            return Armed(red) || Armed(blue) ? ArmedPlace : UnarmedPlace;
        }

        /// <summary>Whether the pick, with what was chosen for him, fights with a weapon (his style has one).</summary>
        public bool Armed(FighterPick pick) => _content.Kits.Armed(SavedOf(pick), pick.Kit);

        /// <summary>Whether the pick rides, with what was chosen for him.</summary>
        public bool Rides(FighterPick pick) => _content.Kits.Rides(SavedOf(pick), pick.Kit);

        /// <summary>The pick as a saved fighter (a roster fighter made from the roster's own man).</summary>
        public SavedFighter SavedOf(FighterPick pick)
        {
            if (pick == null) throw new ArgumentNullException(nameof(pick));
            return pick.IsSaved ? pick.Saved : Saved(pick.Index);
        }

        /// <summary>The versus request for the two fighters picked (by index), fought where <see cref="PlaceFor"/> says (unless a place is given) with the dice <paramref name="seed"/>.</summary>
        public GameRequest Request(int red, int blue, int seed = 1, string place = null, int playAs = 0)
        {
            if (red < 0 || red >= Fighters.Count) throw new ArgumentOutOfRangeException(nameof(red));
            if (blue < 0 || blue >= Fighters.Count) throw new ArgumentOutOfRangeException(nameof(blue));
            GameRequest request = GameRequest.Versus(Fighters[red].Key, Fighters[blue].Key, PlaceFor(place, FighterPick.Roster(red), FighterPick.Roster(blue)), seed, playAs);
            request.Title = Fighters[red].Name + " against " + Fighters[blue].Name;
            return request;
        }
    }
}
