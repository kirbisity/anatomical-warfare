using Hacs.Viewer.Env;

namespace Hacs.Viewer.Showcase.Places
{
    // The shapes PlaceLevels.g.cs (unity/Tools~/gen-place-looks.mjs) fills: what the page knows of each place and each level's weather, read from the
    // source's live modules. Pure data, no Unity types (the resolver's tests run in dotnet: unity/dotnet-places). A null is a key the JS leaves out.

    /// <summary>render.js PLACE_LIGHT: a place's light in the older looks (and the only light of the places the open air does not draw).</summary>
    public sealed class PlaceLightEntry
    {
        public string Key;
        public int Background;
        public double FogNear, FogFar;
        public double? Far;
        public int KeyColour;
        public double KeyIntensity;
        public int Rim;
        public double? Sun, Hemi;
        /// <summary>The town kits' `sky` (probe-lite's own kind: display colours); null for the others.</summary>
        public double[] SkyZenith, SkyHaze, SkySunColour, SkyGround;
    }

    /// <summary>props/arenasize.js PLACE_ARENAS: the fought floor of a place (half sizes, m), whether it is a ring, whether the place draws itself (`own`).</summary>
    public sealed class PlaceArenaEntry
    {
        public string Key;
        public double HalfX, HalfZ;
        public bool Ring, Own;
    }

    /// <summary>
    /// A level's `weather` (scenarios.js, lastgate.js, the level-mode stages): `Fog` [near, far] m, `Sky`, `Pale`, `Sun` the older looks' shares, `Env` a weather named
    /// from ENV_WEATHER, `Variant` the place as that battle saw it (config.js `variants`), `Colour`, `Halos` and `Dim` the older looks' night (the open air stands
    /// aside), `MistLine` the mist's band, the level's wind, and a stage's `Kind` (the storm) and its seed.
    /// </summary>
    public sealed class LevelWeather
    {
        public double[] Fog, MistLine;
        public double? Sky, Pale, Sun, Dim, WindSpeed, WindGust;
        public string Env, Variant, Kind;
        public int? Colour, Seed;
        public bool Halos;
    }

    /// <summary>
    /// What the open air makes of a place under a weather, worked by the JS's own code as the generator runs it (env/index.js envWeatherOf and envPlaceIn, air.js
    /// envKeyOf and envAirState): the weather's name and the variant carried, the key light's azimuth (rad, from +x toward +z) and elevation (degrees), the unit way
    /// to it, the visibility (m) and the haze's height (m), and the sun's light on the ground (display). Null where the open air stands aside.
    /// </summary>
    public sealed class LevelAir
    {
        public string Weather, Variant;
        public double SunAzimuth, SunElevation, Visibility, HazeHeight;
        public double[] SunWay, SunColour;
    }

    /// <summary>A level of SCENARIOS: its key, the place it is fought in (`scene`), its climate (physics/heat.js), its weather, and the open air's verdict on it.</summary>
    public sealed class LevelEntry
    {
        public string Key, Scene, Climate;
        public LevelWeather Weather;
        public LevelAir Air;
    }

    /// <summary>A mode's place (the Last Gate, the level-mode stages): its key, its place, its weather or the town kit's weather it brings, the open air's verdict.</summary>
    public sealed class ModeEntry
    {
        public string Key, Place;
        public LevelWeather Weather;
        public TownWeatherEntry TownWeather;
        public LevelAir Air;
    }

    /// <summary>A place alone (no level): its key and the open air's verdict on its own weather.</summary>
    public sealed class KeyAir
    {
        public string Key;
        public LevelAir Air;
    }

    /// <summary>
    /// A town kit's weather (places/canaltown.js CANAL_TOWN_WEATHER, places/pyongyang.js PYONGYANG_WEATHER): the wet, the standing water, the rain and the snow (0..1),
    /// the mist [share lost per m where thickest, the height it lies below (m), how fast it thins above (per m)], the haze's fog [near, far] m, and the night's lamps.
    /// </summary>
    public sealed class TownWeatherEntry
    {
        public string Place, Name;
        public double Wet, Pool, Rain, Snow;
        public double[] Mist, Fog;
        public double? Lit, Smoulder, Rime;
    }

    /// <summary>levelmode/stagelooks.js STAGE_LOOKS: one look of Dunnottar's storm: its sun (az, el degrees: az 0 east, 90 south), the fog, the exposure, the wet, the rain and the wind.</summary>
    public sealed class StageLookEntry
    {
        public string Name, Label;
        public bool SandboxOnly;
        public double SunAz, SunEl, SunIntensity;
        public double[] SunColour;
        public int FogColour;
        public double FogNear, FogFar;
        public double? MistDensity, MistBase, MistFalloff;
        public double Exposure, Wet;
        public double? RainOpacity, RainShare, WindSpeed, WindGust;
    }

    /// <summary>places/pyongyang.js PY_NIGHT.moon: where the night's moon stands (`bearing` degrees west of south, elevation degrees) and its azimuth in the open air's measure (pyMoon).</summary>
    public sealed class MoonEntry
    {
        public double Bearing, Elevation, Azimuth;
    }

    /// <summary>Lookups over the generated tables (each by key; null where the table has none).</summary>
    public static partial class PlaceLevels
    {
        public static PlaceLightEntry Light(string key)
        {
            foreach (PlaceLightEntry e in Lights) if (e.Key == key) return e;
            return null;
        }

        /// <summary>
        /// (12-25, the coordinator: Agincourt's field 15 m deeper at each end, so the French can fall back) A fought floor Unity has made deeper than the page's
        /// (the table above is the frozen page's, src/props/arenasize.js): its half length (m), as the simulation's scenarios.json has it. The landscape keeps its
        /// trees out of the floor by this, and the plough and the woods' edges follow the card's own works.
        /// </summary>
        public static readonly System.Collections.Generic.Dictionary<string, double> Deeper = new System.Collections.Generic.Dictionary<string, double> { ["agincourt"] = 65 };

        public static PlaceArenaEntry Arena(string key)
        {
            foreach (PlaceArenaEntry e in Arenas)
                if (e.Key == key)
                {
                    if (Deeper.TryGetValue(key, out double halfX) && e.HalfX < halfX) e.HalfX = halfX;
                    return e;
                }
            return null;
        }

        public static LevelEntry Level(string key)
        {
            foreach (LevelEntry e in Levels) if (e.Key == key) return e;
            return null;
        }

        public static ModeEntry Mode(string key)
        {
            foreach (ModeEntry e in Modes) if (e.Key == key) return e;
            return null;
        }

        public static LevelAir OwnAir(string key)
        {
            foreach (KeyAir e in Own) if (e.Key == key) return e.Air;
            return null;
        }

        /// <summary>A town kit's place as the open air has it once the kit has described it (townkit/place.js tkKeep): null for any other.</summary>
        public static EnvPlace TownPlace(string key)
        {
            foreach (EnvPlace p in TownPlaces) if (p.Key == key) return p;
            return null;
        }

        /// <summary>A weather a town kit made of its own (env/index.js envRegisterWeather), or null.</summary>
        public static EnvWeather TownWeather(string name)
        {
            foreach (EnvWeather w in TownWeathers) if (w.Name == name) return w;
            return null;
        }

        public static StageLookEntry StageLook(string name)
        {
            foreach (StageLookEntry e in StageLooks) if (e.Name == name) return e;
            return null;
        }

        public static bool IsKey(string key)
        {
            foreach (string k in Keys) if (k == key) return true;
            return false;
        }
    }
}
