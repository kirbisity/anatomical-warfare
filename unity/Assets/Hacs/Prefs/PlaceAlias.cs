// One place under the names it has had (owner, 2026-12-22: "Consolidate jiangnan into canal town"). The source has two Jiangnan water towns, `jiangnan` (a duel's floor and two
// battle cards') and `canaltown`; the game has one, the canal town. This is the only place that says so: the menu reads a kept battle's ground through it, the viewer a fight's
// place (ArenaInfo.Place) and a card's scene. The sim keeps its own names: a card's floor, footing and climate are its data's, and `jiangnan` is also a climate there.
namespace Hacs.Prefs
{
    public static class PlaceAlias
    {
        /// <summary>The name a place goes by now: the canal town for the old water town, any other its own.</summary>
        public static string Of(string place) => place == "jiangnan" ? "canaltown" : place;

        /// <summary>Whether <paramref name="place"/> is an old name of another place.</summary>
        public static bool IsOld(string place) => Of(place) != place;
    }
}
