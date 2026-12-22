namespace Hacs.Menu
{
    /// <summary>A custom battle's ground by the name it goes by now (Prefs' PlaceAlias: the old water town is the canal town), for the setup's view-models, which see the menu's core and not the prefs.</summary>
    public static class Grounds
    {
        public static string Of(string map) => Hacs.Prefs.PlaceAlias.Of(map);
        public static bool IsOld(string map) => Hacs.Prefs.PlaceAlias.IsOld(map);
    }
}
