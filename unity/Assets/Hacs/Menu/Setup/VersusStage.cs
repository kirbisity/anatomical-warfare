using System;
using System.Collections.Generic;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// How a Deadliest Warrior bout is played, beside who fights: the place it is fought in (the places the sandbox stages; unless one is chosen the fighters pick it: VersusFighters.PlaceFor), and
    /// the side played (<see cref="PlayAs"/>: -1 watch both, 0 red, 1 blue). It also remembers the two picks of the last bout, so a return to the versus
    /// screen from the end of a fight finds them kept (<see cref="Kept"/>, for the session).
    /// </summary>
    public sealed class VersusStage
    {
        /// <summary>
        /// The places a duel may be fought in: each a place the engine makes a floor for. (The versus lane's own list for now; the sandbox's is the
        /// content's, tables/sandbox.json, and this should read it too when that lane moves.)
        /// </summary>
        public static readonly IReadOnlyList<string> PlaceKeys = new[]
        {
            "ring", "colosseum", "subway", "meadow", "stadium", "town", "port", "sengoku", "plain", "coastFort", "coastVillage", "field", "canaltown", "pyongyang", "pyongyangtown",
        };

        /// <summary>The stage the screen shows, kept for the session (the menu scene is rebuilt after a fight; this is not).</summary>
        public static VersusStage Kept { get; } = new VersusStage();

        /// <summary>Set when a bout was started from the versus screen: the menu opens it again on return, with the picks kept.</summary>
        public static bool ReturnPending;

        public string Place = VersusFighters.Place;

        /// <summary>
        /// Whether the player picked <see cref="Place"/> (a manual override). Until then the bout picks its place as the page does (field for a rider, Colosseum
        /// for a weapon, ring for bare hands: <see cref="VersusFighters.PlaceFor"/>) and <see cref="Place"/> is only the screen's default mark.
        /// </summary>
        public bool PlaceChosen { get; private set; }

        /// <summary>The weather and the hour picked for the place (Prefs' BattleSky: the picture's only), each null: as the place has it. Another place forgets them.</summary>
        public string Weather, Hour;

        /// <summary>Seconds the two stand and look at each other before the first blow (GameEntry.FaceOff); a key begins at once.</summary>
        public const double FaceOff = 3;

        /// <summary>-1 watch (both sides AI), 0 play red, 1 play blue.</summary>
        public int PlayAs;

        /// <summary>The picks of the last bout (null before one).</summary>
        public FighterPick Red, Blue;

        /// <summary>
        /// Where each corner stood on its carousel when the bout began ("faction/card" keys), or null where a saved, pasted or made man stood in the card's place. A card in
        /// its faction's own look (the English Knight) fights as a kept copy of the roster's man, so the pick alone cannot tell him from a saved fighter: this brings
        /// the return back to the same card.
        /// </summary>
        public string RedCard, BlueCard;

        public int PlaceIndex
        {
            get
            {
                for (int i = 0; i < PlaceKeys.Count; i++) if (PlaceKeys[i] == Place) return i;
                return -1;
            }
        }

        /// <summary>Sets the place by index in <see cref="PlaceKeys"/>.</summary>
        public void SetPlace(int index)
        {
            if (index < 0 || index >= PlaceKeys.Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (Place != PlaceKeys[index]) Weather = Hour = null;
            Place = PlaceKeys[index];
            PlaceChosen = true;
        }

        /// <summary>Sets the place by its key; a key the stage does not offer is refused.</summary>
        public void SetPlace(string key)
        {
            for (int i = 0; i < PlaceKeys.Count; i++) if (PlaceKeys[i] == key) { SetPlace(i); return; }
            throw new ArgumentException("no place '" + key + "'", nameof(key));
        }

        /// <summary>Gives the place back to the fighters (Auto): <see cref="PlaceChosen"/> is false again.</summary>
        public void ClearPlace()
        {
            Place = VersusFighters.Place;
            Weather = Hour = null;
            PlaceChosen = false;
        }

        /// <summary>Sets who is played: -1 watch, 0 red, 1 blue.</summary>
        public void SetPlayAs(int side)
        {
            if (side < -1 || side > 1) throw new ArgumentOutOfRangeException(nameof(side));
            PlayAs = side;
        }

        /// <summary>The weather and the hour the bout is asked in (null: the place's own), for the menu to hand to the picture (Prefs' BattleSky): no part of the request.</summary>
        public string WeatherAsked => PlaceChosen ? Weather : null;
        public string HourAsked => PlaceChosen ? Hour : null;

        /// <summary>The versus request for the two picks in this place and this side; the picks are kept for the return.</summary>
        public GameRequest Request(VersusFighters fighters, FighterPick red, FighterPick blue, int seed)
        {
            if (fighters == null) throw new ArgumentNullException(nameof(fighters));
            GameRequest request = fighters.Request(red, blue, seed, PlaceChosen ? Place : null, PlayAs);
            request.FaceOff = FaceOff;
            Red = red;
            Blue = blue;
            return request;
        }
    }
}
