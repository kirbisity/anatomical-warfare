// env/config.js PLACE_ENV[place] as createWorld's arenaOnItsGround reads it (slice C9m): env/lie.js envLieOf (:76) takes the place's `own` and
// `terrain`, which are HACS's content (the places are a game's); the engine takes them as WorldOptions.PlaceLie (Physics/EnvLie.cs PlaceLie). The
// values are PlaceLieTables.g.cs's (gen-placelie.mjs, from the live module), for the places it names; every key of PLACE_ENV is held too, so a
// place with an entry whose lie is not generated is refused by name, and a place with no entry has no lie (envLieOf: null), as in the source.
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    public sealed partial class PlaceLieTables
    {
        /// <summary>
        /// `PLACE_ENV[place]` as WorldOptions.PlaceLie takes it: the place's lie (the same object every time), or null where PLACE_ENV has no
        /// entry (JS undefined). A place PLACE_ENV holds whose lie gen-placelie.mjs does not write throws NotPortedException.
        /// </summary>
        public PlaceLie Of(string place)
        {
            int held = Array.IndexOf(_held, place);
            if (held >= 0) return _lies[held];
            if (place == null || Array.IndexOf(_placeEnvKeys, place) < 0) return null;
            throw new NotPortedException("env/config.js PLACE_ENV." + place + "'s lie: not generated (unity/Tools~/gen-placelie.mjs PLACES holds " + string.Join(", ", _held) + "; a place is one more name there and a rerun)");
        }

        /// <summary>Whether `PLACE_ENV[place]` is an entry (JS: a key of the table).</summary>
        public bool HasEntry(string place) => place != null && Array.IndexOf(_placeEnvKeys, place) >= 0;

        /// <summary>The places whose lie is held, in gen-placelie.mjs PLACES' order.</summary>
        public string[] Held() => (string[])_held.Clone();
    }
}
