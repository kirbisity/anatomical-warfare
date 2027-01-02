using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// Who wears which modelled kit. An entry is an outfit's "kind/design", anywhere; or "kind/design@KEY" or "kind/*@KEY", only in the fight KEY names: a battle's key, or a duel card's, for the man
    /// that card put in the ring. So a harness of 1480 goes to the duel's knight and not to an English one at Agincourt in the same outfit. What a man is drawn in only: his gear, his cover and his
    /// fight are his outfit's. A kit's name may be followed by parts of it left off him ("Kit-helmet.crest"). No UnityEngine here.
    /// </summary>
    public sealed partial class KitWearers
    {
        private readonly Dictionary<string, string> _kits;

        public KitWearers(Dictionary<string, string> kits) { _kits = kits; }

        /// <summary>The battle's key, and each corner's card (red, blue); null for none.</summary>
        private string _level;
        private readonly string[] _cards = new string[2];
        // (the player picked his armour himself: a card's "any design" is for the design the bout's dice gave him)
        private readonly bool[] _chosen = new bool[2];

        public void Fight(string level = null, string red = null, bool redChosen = false, string blue = null, bool blueChosen = false)
        {
            _level = string.IsNullOrEmpty(level) ? null : level;
            _cards[0] = string.IsNullOrEmpty(red) ? null : red;
            _cards[1] = string.IsNullOrEmpty(blue) ? null : blue;
            _chosen[0] = redChosen;
            _chosen[1] = blueChosen;
        }

        /// <summary>The kit of a man in this outfit, or null; <paramref name="corner"/>: whose card's man he is (0 red, 1 blue, -1 no card's); <paramref name="roster"/>: the roster man he is, in a battle; <paramref name="man"/>: his name.</summary>
        public string Of(string kind, int design, int corner = -1, string roster = null, string man = null)
        {
            string look = kind + "/" + design, any = kind + "/*", kit;
            string card = corner < 0 ? null : _cards[corner];
            if (man != null && Waiting.Contains(man)) return null;
            if (man != null && kind == "knight" && Named.TryGetValue(man, out kit)) return kit;
            if (card != null && (_kits.TryGetValue(look + "@" + card, out kit) || !_chosen[corner] && _kits.TryGetValue(any + "@" + card, out kit))) return kit;
            if (corner < 0 && !string.IsNullOrEmpty(roster) && (_kits.TryGetValue(look + "@" + roster, out kit) || _kits.TryGetValue(any + "@" + roster, out kit))) return kit;
            if (_level != null && (_kits.TryGetValue(look + "@" + _level, out kit) || _kits.TryGetValue(any + "@" + _level, out kit))) return kit;
            return _kits.TryGetValue(look, out kit) ? kit : null;
        }

        /// <summary>The design whose headgear a man has in place of his own design's (<see cref="Headgear"/>), or null. An armour the player picked for a card keeps its own.</summary>
        public int? HeadOf(string kind, int corner = -1, string roster = null, string man = null)
        {
            if (kind != "conquistadorPlate" && kind != "conquistadorQuilted") return null;
            string card = corner < 0 || _chosen[corner] ? null : _cards[corner];
            foreach (string key in new[] { card, corner < 0 ? roster : null, man }) if (!string.IsNullOrEmpty(key) && Headgear.TryGetValue(key, out int design)) return design;
            return null;
        }
    }
}
