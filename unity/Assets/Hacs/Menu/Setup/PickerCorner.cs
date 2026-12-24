using System;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// One Deadliest Warrior corner as the picker has it (menu.js versus: `faction[corner]`, `at[corner]`, `custom[corner]`): the faction picked, the card the
    /// carousel stands on, and the fighter adjusted, pasted, kept or made that stands in his place. Turning, or picking another faction or region, puts the
    /// roster's cards back. An adjusted fighter is NOT kept in My fighters: only <see cref="Keep"/> (the player's Keep) writes the store, as the web does.
    /// </summary>
    public sealed class PickerCorner
    {
        private readonly VersusPicker _picker;
        private PickerFaction _faction;
        private FighterPick _custom;
        private bool _adjusted, _ofCard;

        public PickerCorner(VersusPicker picker, string faction)
        {
            _picker = picker ?? throw new ArgumentNullException(nameof(picker));
            PickFaction(picker.Faction(faction) != null ? faction : picker.Regions[0].Factions[0].Key);
        }

        public PickerFaction Faction => _faction;
        public PickerRegion Region => _picker.Region(_faction.Region);

        /// <summary>The card the carousel stands on.</summary>
        public int At { get; private set; }

        public PickerCard Card => _faction.Cards[At];

        /// <summary>The fighter that stands in the card's place (adjusted, pasted, kept, made), or null.</summary>
        public FighterPick Custom => _custom;

        /// <summary>Whether the fighter in the card's place is one adjusted from the roster's (the web's "Adjusted", else "Yours").</summary>
        public bool Adjusted => _custom != null && _adjusted;

        /// <summary>The card pictures the man standing here: his own, or he is the card's man with other arms (not one kept, pasted or made).</summary>
        public bool OnCard => _custom == null || _adjusted && _ofCard;

        /// <summary>What the corner fights with, before any kit chosen for him: the custom fighter, else the card's.</summary>
        public FighterPick Choice => _custom ?? _picker.PickOf(Card);

        /// <summary>A region's tab pressed: the region opens on its first faction (nothing happens on the one already open).</summary>
        public bool PickRegion(string key)
        {
            PickerRegion region = _picker.Region(key);
            if (region == null || region.Key == _faction.Region) return false;
            PickFaction(region.Factions[0].Key);
            return true;
        }

        /// <summary>A faction's tab pressed: its carousel opens on its flagship, and the custom fighter goes.</summary>
        public bool PickFaction(string key)
        {
            PickerFaction faction = _picker.Faction(key);
            if (faction == null) return false;
            _faction = faction;
            At = faction.Opening;
            _custom = null;
            return true;
        }

        /// <summary>The carousel turned by <paramref name="by"/> cards (it wraps); the custom fighter goes.</summary>
        public void Turn(int by)
        {
            int count = _faction.Cards.Count;
            _custom = null;
            At = ((At + by) % count + count) % count;
        }

        /// <summary>The carousel stood on a card (what pressing it does).</summary>
        public bool PickCard(int index)
        {
            if (index < 0 || index >= _faction.Cards.Count) return false;
            _custom = null;
            At = index;
            return true;
        }

        /// <summary>The roster's fighter put in the corner, in the faction that shows him (the corner's own if it does).</summary>
        public bool PickWarrior(string key)
        {
            PickerFaction faction = _picker.FactionOf(key, _faction.Key);
            if (faction == null) return false;
            _faction = faction;
            At = VersusPicker.Find(faction, key);
            _custom = null;
            return true;
        }

        /// <summary>A fighter kept, pasted or made put in the corner (stands in the card's place).</summary>
        public void PickKept(FighterPick fighter)
        {
            _custom = fighter ?? throw new ArgumentNullException(nameof(fighter));
            _adjusted = false;
        }

        /// <summary>A fighter adjusted in the corner's kit panel: stands in the card's place and is NOT saved (only <see cref="Keep"/> saves).</summary>
        public void Adjust(FighterPick fighter)
        {
            _ofCard = OnCard;
            _custom = fighter ?? throw new ArgumentNullException(nameof(fighter));
            _adjusted = true;
        }

        /// <summary>The player's Keep: the corner's fighter put in My fighters under his title. The name kept, or null where the store will not keep it.</summary>
        public string Keep(MyFighters mine, FighterPick shown) => mine?.Save(shown ?? Choice);
    }
}
