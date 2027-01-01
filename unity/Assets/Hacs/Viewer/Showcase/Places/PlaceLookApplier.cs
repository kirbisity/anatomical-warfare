using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The look preset system's Unity half (slice L0): a place's key to the look the showcase draws it with. The director asks here (not ShowcaseLooks.ForPlace's
    /// fixed rule) which look a place has, its numbers (<see cref="Spec"/>: the family's look, the kept file's values over it as before, then what the place's
    /// data moves), the kept file it reads, the sky a family lends a place that is not its root, the grade's moves, the tier's pipeline and caps.
    /// A family's root under its own weather is the family's look as it is: <see cref="Spec"/> of the forest, the Colosseum and the field is ShowcaseLooks.Spec's,
    /// value for value (PlaceLookApplierTests).
    /// </summary>
    public static class PlaceLookApplier
    {
        public const string TableResource = "PlaceLookTable";

        /// <summary>The render tier (the command line's <c>-placeTier phone</c>, else the phone's on a mobile player, else the PC's). Set it before the showcase begins: the pipeline is chosen then.</summary>
        public static PlaceTier Tier
        {
            get => _tier ??= TierFromCommandLine();
            set { _tier = value; LoweredForPicture = false; Forget(); }
        }

        /// <summary>The phone's tier is in force only because the picture is set to Low on a PC: no phone, and taken back when a scene begins at another picture.</summary>
        public static bool LoweredForPicture { get; private set; }

        /// <summary>At a scene's beginning: a Low picture draws at the phone's tier, any other at the tier there was.</summary>
        public static void TierForPicture(bool low)
        {
            if (low && Tier != PlaceTier.Phone) { Tier = PlaceTier.Phone; LoweredForPicture = true; }
            else if (!low && LoweredForPicture) Tier = PlaceTier.Pc;
        }

        /// <summary>A level whose weather its place is shown under (a SCENARIOS key; null: each place under its own weather). The contact sheet and a level's loader set it.</summary>
        public static string Level
        {
            get => _level;
            set { _level = value; Forget(); }
        }

        /// <summary>
        /// The weather key the bout is fought in (a custom battle's pick: level.Data["weather"]["town"]["name"], custombattle.js :303; null: each place under its own
        /// weather). The place it names is drawn under that key's preset of the one weather (<see cref="WeatherPresets.For"/>); an unknown key is the place's default.
        /// </summary>
        public static string WeatherKey
        {
            get => _weatherKey;
            set { if (_weatherKey == value) return; _weatherKey = value; Forget(); }
        }

        /// <summary>(12-22) The hour the bout is seen at (the custom battle picker's, Prefs' BattleSky; null: as its weather has it). The command line's or the tuner's goes over it (PlaceHours.Hour).</summary>
        public static string HourKey
        {
            get => _hourKey;
            set { if (_hourKey == value) return; _hourKey = value; Forget(); }
        }
        private static string _hourKey, _lastHour, _lastWeather;
        private static bool _argsRead;

        /// <summary>(12-22) What the sky is asked to be now, as one key: a stage stood under another is stood again.</summary>
        public static string SkyKey => (PlaceHours.Hour ?? _hourKey) + "|" + (PlaceHours.Weather ?? _weatherKey) + "|" + _level;

        /// <summary>(12-22) The open air <paramref name="place"/> is lit by where it is not the page's own of that place: an asked hour's day, or Pyongyang's; null: the page's (EnvPlaces).</summary>
        public static Hacs.Viewer.Env.EnvPlace AirOf(string place)
        {
            if (_bypass || string.IsNullOrEmpty(place)) return null;
            ResolvedLook r = Resolve(place);
            return r?.Data == null || r.Data.Source != PlaceSource.OpenAir ? null : r.Preset?.Air ?? WeatherPresets.AirOf(place);
        }

        /// <summary>The battle card a live bout is (its key "battle-KEY", LiveHost's mode and key), or null for a bout of any other mode or a card with no look of its own (PlaceLevels).</summary>
        public static string LevelOfBout(string boutKey)
        {
            const string battle = "battle-";
            if (boutKey == null || !boutKey.StartsWith(battle, System.StringComparison.Ordinal)) return null;
            string level = boutKey.Substring(battle.Length);
            return PlaceLevels.Level(level) != null ? level : null;
        }

        /// <summary>
        /// The open air of a place the viewer draws itself (PlaceView: the wood, the field) is lit under the weather resolved here, its variant too, as a stood place's is
        /// (PlaceStage): a battle card's (Shiroyama's mist and 15-degree sun, Nanjing's dawn), a custom battle's pick; the place's own where nothing is picked.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        private static void LightTheViewersAir() { Hacs.Viewer.PlaceView.WeatherOf = WeatherOfOpenAir; Hacs.Viewer.PlaceView.AirOf = AirOf; PlaceDress.Thawed = Bared; }

        /// <summary>(12-22) Whether <paramref name="place"/>'s weather lays no snow (PlaceDress.Thaws: a snow town's ground on a bare day).</summary>
        private static bool Bared(string place) => !_bypass && Resolve(place)?.Data is PlaceData d && d.Open && d.Snow <= 0;

        /// <summary>The weather and variant <paramref name="place"/>'s open air is drawn under (<see cref="Resolve"/>'s), or none (its own: under the bypass, or a place not in the open air).</summary>
        public static (Hacs.Viewer.Env.EnvWeather Weather, string Variant) WeatherOfOpenAir(string place)
        {
            if (_bypass || string.IsNullOrEmpty(place)) return default;
            PlaceData d = Resolve(place)?.Data;
            return d != null && d.Source == PlaceSource.OpenAir && d.Weather != null ? (d.Weather, d.Variant) : default;
        }

        /// <summary>Takes the bout's weather key from its level's data (<see cref="WeatherPresets.KeyOf"/>: defensive; null data or no key is each place's own weather).</summary>
        public static void PickFrom(Hacs.Content.LevelPlain levelData) => WeatherKey = WeatherPresets.KeyOf(levelData);

        /// <summary>The preset <paramref name="place"/> is drawn under now: <see cref="WeatherKey"/>'s on it, or a mode's town weather, or null (its own weather).</summary>
        public static WeatherPreset PresetFor(string place) => Resolve(place)?.Preset;

        private static string _weatherKey;

        /// <summary>The A/B's "before": every look as it was before the place families (ShowcaseLooks.Spec, the old ForPlace rule, the old kept file rule).</summary>
        public static bool Bypass
        {
            get => _bypass;
            set { _bypass = value; Forget(); }
        }

        private static PlaceTier? _tier;
        private static string _level;
        private static bool _bypass;
        private static PlaceLookTable _table;
        private static bool _tableRead;
        private static PlaceTableData _data;
        private static readonly Dictionary<string, ResolvedLook> _resolved = new Dictionary<string, ResolvedLook>();
        private static readonly Dictionary<string, PlaceFamily> _made = new Dictionary<string, PlaceFamily>();
        private static string _skyMade = "";

        private static PlaceTier TierFromCommandLine() => TierFor(global::Hacs.Prefs.EditorArgs.Get(), Application.isMobilePlatform);

        /// <summary>The tier a command line asks for (<c>-placeTier phone|pc</c>); with none, the phone's on a mobile player (the iPhone build has no command line), else the PC's.</summary>
        public static PlaceTier TierFor(string[] args, bool mobile)
        {
            for (int i = 0; args != null && i + 1 < args.Length; i++)
                if (args[i] == "-placeTier") return args[i + 1].Equals("phone", StringComparison.OrdinalIgnoreCase) ? PlaceTier.Phone : PlaceTier.Pc;
            return mobile ? PlaceTier.Phone : PlaceTier.Pc;
        }

        /// <summary>The place table (Places/Resources/PlaceLookTable.asset), or null before PlaceLookBuilder has made it. Setting it (a test) forgets what was resolved.</summary>
        public static PlaceLookTable Table
        {
            get
            {
                if (!_tableRead) { _tableRead = true; _table = Resources.Load<PlaceLookTable>(TableResource); }
                return _table;
            }
            set { _table = value; _tableRead = true; Forget(); }
        }

        /// <summary>Forget what was resolved and read (the table, a tier or a level changed; the builder made new assets).</summary>
        public static void Forget()
        {
            _resolved.Clear();
            _lastSet = false;
            _data = null;
        }

        /// <summary>Read the table again from Resources (after PlaceLookBuilder).</summary>
        public static void Reload()
        {
            _tableRead = false;
            _table = null;
            Forget();
        }

        private static PlaceTableData Data => _data ??= Table != null ? Table.ToData() : PlaceTableData.Default();

        /// <summary>A place resolved (under <see cref="Level"/>'s weather when the level is fought there), at <see cref="Tier"/>.</summary>
        /// <summary>Round 19: what a land whose record names no place (a battle's header before P-PLACE) is resolved as: the open field, not the ring's hall.</summary>
        public const string BarePlace = "field";

        public static ResolvedLook Resolve(string place)
        {
            // (round 19: an empty place resolved as the ring's hall: its PLACE_LIGHT fog read as an 87 m mist, the march's haze over the whole frame (Carrhae and
            // Mobei white), and the hall's lamps. A bare land is lit as the open field's day)
            if (string.IsNullOrEmpty(place)) place = BarePlace;
            place = global::Hacs.Prefs.PlaceAlias.Of(place);
            // (round 24: the place asked for a frame, its key not joined again: the last one kept; a level, tier or table change forgets it)
            if (!_argsRead)
            {
                _argsRead = true;
                if (PlaceHours.ReadArgs(global::Hacs.Prefs.EditorArgs.Get()) is string unknown) Debug.LogWarning("[places] -hacsHour " + unknown + " is none of " + string.Join(", ", PlaceHours.Hours));
            }
            if (_lastSet && string.Equals(place, _lastPlace, StringComparison.Ordinal) && _lastHour == PlaceHours.Hour && _lastWeather == PlaceHours.Weather) return _last;
            _lastHour = PlaceHours.Hour; _lastWeather = PlaceHours.Weather;
            string hour = PlaceHours.Hour ?? _hourKey;
            string key = (place ?? "") + "|" + (int)Tier + "|" + SkyKey;
            if (_resolved.TryGetValue(key, out ResolvedLook r)) { _lastPlace = place; _last = r; _lastSet = true; return r; }
            LevelEntry level = _level != null ? PlaceLevels.Level(_level) : null;
            ModeEntry mode = _level != null && level == null ? PlaceLevels.Mode(_level) : null;
            // (the bout's pick of the one weather's presets: a custom battle's weather key on its ground)
            WeatherPreset picked = _weatherKey != null ? WeatherPresets.For(place, _weatherKey) : null;
            if (picked != null) r = PlaceLookResolver.ResolvePreset(place, picked, Tier, Data);
            else if (level != null && global::Hacs.Prefs.PlaceAlias.Of(level.Scene) == place) r = PlaceLookResolver.ResolveLevel(_level, Tier, Data);
            else if (mode != null && mode.Place == place) r = PlaceLookResolver.ResolveMode(_level, Tier, Data);
            else r = PlaceLookResolver.Resolve(place, Tier, null, Data);
            // (12-22: an hour, or a weather over the battle's own, asked: the place under the three together (PlaceHours); nothing asked, as it was)
            // (pass 2, the coasts: their own day is the fair day (PlaceHours "fair": the dome's sky with its photographed small clouds; their stand-in family's own sky
            // was a bare gradient with a yellow band at the horizon), unless a weather or the night is asked)
            string asked = PlaceHours.Weather ?? _weatherKey;
            bool coastDay = asked == null && hour != "night" && System.Array.IndexOf(PlaceWeatherLook.Coasts, place) >= 0;
            if ((hour != null || PlaceHours.Weather != null || coastDay) && PlaceHours.Compose(place, hour, coastDay ? "fair" : asked, r.Data?.Weather) is WeatherPreset sky)
            {
                string level_ = r.Level;
                ResolvedLook own = r;
                r = PlaceLookResolver.ResolvePreset(place, sky, Tier, Data);
                r.Level = level_;
                r.Hour = PlaceHours.LightFor(place, hour, coastDay ? "fair" : asked, own, r);
            }
            _resolved[key] = r;
            _lastPlace = place; _last = r; _lastSet = true;
            return r;
        }

        private static string _lastPlace;
        private static ResolvedLook _last;
        private static bool _lastSet;

        /// <summary>The ShowcaseLooks index a place is drawn with: its family's root look.</summary>
        public static int LookFor(string place) => _bypass ? ShowcaseLooks.ForPlaceBefore(place) : Resolve(place).RootLook;

        /// <summary>A built family's asset (the table's), or the family as code has it.</summary>
        public static PlaceFamily Family(string id)
        {
            PlaceFamily f = Table != null ? Table.Family(id) : null;
            if (f != null) return f;
            if (!_made.TryGetValue(id, out f) || f == null) _made[id] = f = PlaceFamily.FromRoot(PlaceFamilies.IsBuilt(id) ? id : PlaceFamilies.Field);
            return f;
        }

        public static PlaceFamily FamilyFor(string place) => Family(Resolve(place).Family);

        /// <summary>The kept look file a place reads (its family's: Showcase/Looks/).</summary>
        public static string TuningFileFor(string place)
        {
            string file = _bypass ? (place == "colosseum" ? "colosseum-look.json" : "mist-look.json") : FamilyFor(place).KeptLook;
            return System.IO.Path.Combine(Application.dataPath, "Hacs/Viewer/Showcase/Looks", string.IsNullOrEmpty(file) ? "mist-look.json" : file);
        }

        /// <summary>
        /// The numbers <paramref name="look"/> has at <paramref name="place"/>. A look that is not the place's family's (a look chosen by hand) is ShowcaseLooks.Spec's as
        /// it was. The family's look is its asset's (made from ShowcaseLooks.Untuned), the kept file's values put over it (ShowcaseLooks.Tune, as before), and, for a place
        /// that is not the root, moved by its data (<see cref="Move"/>) and its override.
        /// </summary>
        public static ShowcaseLook Spec(int look, string place) => Spec(look, place, null);

        /// <summary>
        /// (round 24) <see cref="Spec(int, string)"/> made in <paramref name="into"/> where it is a family's look (the director's each frame: no new look a frame); null
        /// <paramref name="into"/>: a new one. The numbers are the same; what is returned is only good until the next call with the same <paramref name="into"/>.
        /// </summary>
        public static ShowcaseLook Spec(int look, string place, ShowcaseLook into)
        {
            if (_bypass) return ShowcaseLooks.Spec(look);
            ResolvedLook r = Resolve(place);
            if (look != r.RootLook) return ShowcaseLooks.Spec(look);
            PlaceFamily family = Family(r.Family);
            ShowcaseLook spec = family.Look != null && !string.IsNullOrEmpty(family.Look.Name) ? (into != null ? into.CopyFrom(family.Look) : family.Look.Clone()) : ShowcaseLooks.Untuned(look);
            ShowcaseLooks.Tune?.Invoke(look, spec);
            if (r.DeltasFromData) Move(spec, r, family.HazeFollow);
            if (!r.Override.IsIdentity) Override(spec, r.Override);
            return spec;
        }

        /// <summary>
        /// What a place's data does to its family's look (PlaceLookResolver's deltas): the root's drawn sun moved by the place's own (elevation and turn; in the open air the
        /// director takes the place's own sun as before, this the way it falls back to), the sun's colour and strength as the page shows them, and the men's fog by the
        /// haze (<see cref="PlaceLookResolver.FogFor"/>: never past the place's own air). The march's air is the open air's own haze where the open air is on
        /// (ShowcaseDirector.OnBeginCamera): not moved here. The sun keeps its strength: a place lit more or less than its root (no canopy over it, a brighter sky) is
        /// exposed for its own light (<see cref="KeyFor"/>), as a camera is.
        /// </summary>
        private static readonly double[] _rootTint = new double[3];

        public static void Move(ShowcaseLook spec, ResolvedLook r, float hazeFollow = 1f)
        {
            PlaceDeltas d = r.Deltas;
            PlaceLookResolver.SunFor(spec.SunFromAir, spec.SunLift, spec.SunElevation, spec.SunAzimuth, r.RootData, r.Data, out double elevation, out double yaw);
            spec.SunElevation = (float)elevation;
            spec.SunAzimuth = (float)yaw;
            spec.SunColour = new Color(spec.SunColour.r * (float)d.SunTint[0], spec.SunColour.g * (float)d.SunTint[1], spec.SunColour.b * (float)d.SunTint[2], spec.SunColour.a);
            spec.SunIntensity *= (float)d.SunGain;
            // (round 4: the men's fog is the air lit by the same sun, so its colour moves with the sun's: the field's 7-degree fog is orange, and on a place whose
            // sun stands at 38 degrees (the plain) the far ridges, wholly in that fog, drew orange under a blue sky. Its lightness is kept)
            // (half the sun's move, its square root: the whole move drew the ridges lavender, the air's own blue and the grade's magenta on top of it)
            // (round 25: the tint's square roots into a kept array, not a new one each frame; main thread only)
            double[] root = _rootTint;
            root[0] = Math.Sqrt(d.SunTint[0]); root[1] = Math.Sqrt(d.SunTint[1]); root[2] = Math.Sqrt(d.SunTint[2]);
            spec.FogColour = TintKeepingLight(spec.FogColour, root);
            // (round 6: and no magenta in it: where red and blue both stand over green (a high sun's fog under the grade's tint, the ridges mauve) green is lifted to
            // their mean, its lightness kept. A low sun's orange fog (green over the mean of red and blue) is as it was)
            spec.FogColour = NoMagenta(spec.FogColour);
            // (12-20: under a closed sky (a wet gloom or a full cover: PlaceData.Lid) a staged place's air is the cloud's grey, not its family's sunlit one; the director
            // clears the view to this colour there (ShowcaseDirector.UnderLid), so it is the sky as well. The open air's own dome and haze draw it there: not moved)
            if (r.Data.Source != PlaceSource.OpenAir && r.Data.Lid > 0) spec.FogColour = Overcast(spec.FogColour, (float)r.Data.Lid);
            spec.FogDensity = (float)PlaceLookResolver.FogFor(spec.FogDensity, d.FogGain, hazeFollow, r.Data.Visibility, PlaceLookResolver.HazedAsThePage(r));
        }

        /// <summary>How far a closed sky takes a staged place's air to the cloud's grey (at a full lid).</summary>
        public const float OvercastGrey = 0.75f;

        /// <summary>The air's colour under a lid of <paramref name="lid"/> (0..1): toward a cool grey of its own lightness, <see cref="OvercastGrey"/> of the way at a full lid.</summary>
        public static Color Overcast(Color c, float lid)
        {
            float y = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            return Color.Lerp(c, new Color(y * 0.97f, y, y * 1.04f, c.a), OvercastGrey * Mathf.Clamp01(lid));
        }

        /// <summary>A colour with its green lifted to the mean of its red and blue where it is under it (no magenta cast), its lightness kept.</summary>
        public static Color NoMagenta(Color c)
        {
            float mean = (c.r + c.b) * 0.5f;
            if (c.g >= mean) return c;
            var t = new Color(c.r, mean, c.b, c.a);
            float was = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b, now = 0.2126f * t.r + 0.7152f * t.g + 0.0722f * t.b;
            return now > 1e-5f ? new Color(t.r * was / now, t.g * was / now, t.b * was / now, c.a) : c;
        }

        /// <summary>The most a weather's warmth moves the grade's colour filter either way.</summary>
        public const double WarmthHeld = 0.1;

        /// <summary>A colour times a tint per channel, scaled back to the colour's own lightness (Rec. 709 weights).</summary>
        public static Color TintKeepingLight(Color c, double[] tint)
        {
            var t = new Color(c.r * (float)tint[0], c.g * (float)tint[1], c.b * (float)tint[2], c.a);
            float was = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b, now = 0.2126f * t.r + 0.7152f * t.g + 0.0722f * t.b;
            return now > 1e-5f ? new Color(t.r * was / now, t.g * was / now, t.b * was / now, c.a) : c;
        }

        /// <summary>
        /// The march's air where the open air is off (a hall, a town kit, a place the parity look does not draw): a look whose sun is the open air's
        /// (<see cref="ShowcaseLook.SunFromAir"/>) holds its air's extinction as a share of the place's own haze, which the director takes from the env where the open air is
        /// on; here the same share of the place's own haze from its data (Koschmieder over its visibility, over its haze's height). A look with an air of its own (the dust's,
        /// the others) is as it was.
        /// </summary>
        public static ShowcaseAir AirOffTheOpenAir(ShowcaseLook look, string place)
        {
            ShowcaseAir air = look.Air;
            // (a family whose root the parity look draws in the open air (the wood, the field) tuned its air as a share of the place's haze; the dust's root, the
            // Colosseum, is not drawn in the open air, so its air is its own, in metres)
            if (_bypass || !look.SunFromAir || !PlaceSpec.Drawn(PlaceFamilies.RootOf(Resolve(place).Family))) return air;
            PlaceData data = Resolve(place).Data;
            air.Extinction *= (float)(Hacs.Viewer.Env.EnvConfig.Air.Koschmieder / data.Visibility);
            air.Extinction *= PlaceDress.For(place).HazeGain * PlaceDress.HazeKnob;   // (round 12: a place's own haze gain, PlaceDress.HazeGain)
            air.Height = (float)data.HazeHeight;
            return air;
        }

        private static void Override(ShowcaseLook spec, PlaceOverrideData o)
        {
            spec.SunElevation = Mathf.Clamp(spec.SunElevation + o.SunLift, 2f, 85f);
            spec.SunAzimuth = Mathf.Repeat(spec.SunAzimuth + o.SunTurn, 360f);
            if (spec.SunFromAir) spec.SunLift += o.SunLift;
            spec.SunIntensity *= Mathf.Pow(2f, o.SunStops);
            spec.FogDensity *= Mathf.Pow(2f, o.FogStops);
        }

        /// <summary>
        /// The grade's moves for a place that is not its root (the weathers' grades, the place's less the root's, PlaceLookResolver): stops added to the exposure, the
        /// contrast and the saturation as URP's factors times the ratios (the page's curve exponent and saturation mix are the same factors), the warmth as the colour
        /// filter (post.js envFilm: light times (1 + w, 1, 1 - w)). Values that are none of a place's are left as they are.
        /// </summary>
        public static void Grade(int look, string place, ref float exposure, ref float contrast, ref float saturation, ref Color filter)
        {
            if (_bypass) return;
            ResolvedLook r = Resolve(place);
            if (look != r.RootLook) return;
            if (r.DeltasFromData)
            {
                PlaceDeltas d = r.Deltas;
                exposure += (float)d.Ev;
                contrast = Mathf.Clamp((contrast + 100f) * (float)d.ContrastGain - 100f, -100f, 100f);
                saturation = Mathf.Clamp((saturation + 100f) * (float)d.SaturationGain - 100f, -100f, 100f);
                // (round 6: a weather's warmth held to +-0.1 against the family's look: the heavy weather's -0.27 (a storm's cold grade, over the page's own grey storm
                // light) put over the Field's golden hour turned the meadow's grass teal. Every other weather's is within 0.04: unchanged)
                double w = Math.Max(-WarmthHeld, Math.Min(WarmthHeld, r.Data.Warmth));
                double warm = 1 + w, cool = 1 - w, rootWarm = 1 + r.RootData.Warmth, rootCool = 1 - r.RootData.Warmth;
                filter = new Color(filter.r * (float)(warm / rootWarm), filter.g, filter.b * (float)(cool / rootCool), filter.a);
            }
            if (!r.Override.IsIdentity) exposure += r.Override.ExposureStops;
            // (next18) under the page's own sky in the open air (the meadow's heavy cloud, a brought weather) the frame graded to the page's at the same pose
            PlaceWeatherLook finish = WeatherLookOf(r);
            if (finish != null)
            {
                // (next18: the weather's finish, shared by every place under it (PlaceWeatherLook), the place's own colour and light over it)
                exposure += finish.Exposure;
                contrast = Mathf.Clamp(Mathf.Min(contrast + finish.Contrast, finish.ContrastMost), -100f, 100f);
                saturation = Mathf.Clamp(Mathf.Max(saturation + finish.Saturation, finish.SaturationLeast), -100f, 100f);
                filter = new Color(filter.r * finish.Red, filter.g, filter.b * finish.Blue, filter.a);
            }
        }

        /// <summary>(next18) The land's haze under any other open sky whose look draws no fog: the share of the page's haze for the place's visibility.</summary>
        public static float LandHaze = 1f;

        /// <summary>(next18) Whether <paramref name="place"/> has a weather's finish (<see cref="WeatherLook"/>): the grade's, the dome's, the haze's and the clouds' moves.</summary>
        public static bool UnderPageSky(string place) => WeatherLook(place) != null;

        /// <summary>(next18) The weather's finish at <paramref name="place"/> in the open air (PlaceWeatherLook.For: its weather's own, or the one for a weather of its own
        /// unlike its root's), or null: its look as tuned.</summary>
        public static PlaceWeatherLook WeatherLook(string place)
        {
            if (_bypass || string.IsNullOrEmpty(place)) return null;
            return WeatherLookOf(Resolve(place));
        }

        /// <summary>(live5) The ground kit at <paramref name="place"/>: its weather's finish where it has one, else the shared kit (PlaceWeatherLook.KitFor): the
        /// aerial perspective, the sward's shading and the ambient occlusion, read by every open-air place.</summary>
        public static PlaceWeatherLook GroundKit(string place)
        {
            if (_bypass || string.IsNullOrEmpty(place)) return null;
            ResolvedLook r = Resolve(place);
            if (r == null || r.Data == null || r.Data.Source != PlaceSource.OpenAir || r.IsRoot) return null;
            return WeatherLookOf(r) ?? PlaceWeatherLook.KitFor(r.Key, r.Data.WeatherName);
        }

        /// <summary>(next20) The weather's warmth on the ground at <paramref name="place"/> (PlaceWeatherLook.GroundRed, GroundBlue: linear scales; white where none).</summary>
        public static Color GroundTint(string place)
        {
            PlaceWeatherLook finish = WeatherLook(place);
            return finish == null ? Color.white : new Color(finish.GroundRed * finish.GroundLight, finish.GroundLight, finish.GroundBlue * finish.GroundLight, 1f);
        }

        /// <summary>(next20) An sRGB ground colour warmed as the weather warms the ground at <paramref name="place"/> (<see cref="GroundTint"/>, in linear light).</summary>
        public static Color Warmed(string place, Color colour)
        {
            Color t = GroundTint(place);
            if (t == Color.white) return colour;
            Color l = colour.linear;
            return new Color(l.r * t.r, l.g * t.g, l.b * t.b, colour.a).gamma;
        }

        private static PlaceWeatherLook WeatherLookOf(ResolvedLook r)
        {
            if (r == null || r.Data == null || r.Data.Source != PlaceSource.OpenAir || r.IsRoot) return null;
            // (next19: a dry ground (a place planned in the Dust family: the steppe's gravel and sand) under a clear or dusty sky takes the steppe's finish; an open-air
            // night the blue hour's)
            return PlaceHours.Lamped(PlaceWeatherLook.ForLevel(PlaceWeatherLook.For(r.Key, r.Data.WeatherName, r.OwnWeather, r.Planned == PlaceFamilies.Dust, r.Data.Night, (PlaceHours.Hour ?? _hourKey) != null),
                r.Data.Night ? null : Level), r);
        }

        /// <summary>The exposure key held at one value while set (EV), whatever the ground's light: a night seen by its fires (GiwaNight).</summary>
        public static float? KeyFixed;

        /// <summary>
        /// The exposure (EV) a place's light asks over its family's root's (PlaceLookResolver.KeyEv: incident metering): <paramref name="levelLight"/> is the light on level
        /// ground the director meters there (ShowcaseDirector.LevelLight), the root's is the family's measured one (PlaceFamily.RootLight). 0 at the root itself, for a
        /// look that is not the place's family's, before the root is measured, and under the bypass.
        /// </summary>
        public static float KeyFor(int look, string place, float levelLight)
        {
            if (_bypass) return 0f;
            // (a place lit by its own fires: metered on the ground it would swim between a view of the coals and one of the snow. One value for it)
            if (KeyFixed.HasValue) return KeyFixed.Value;
            ResolvedLook r = Resolve(place);
            if (look != r.RootLook || r.IsRoot) return 0f;
            // (12-20: and the haze's own light, as the page's meter takes it: Nanjing's dawn mist, a frame full of its cream airlight, at the root's exposure plus 0.3)
            float rootLight = Family(r.Family).RootLight;
            if (rootLight <= 0f || levelLight <= 0f) return 0f;
            return (float)(PlaceLookResolver.KeyEv(rootLight, levelLight) + PlaceLookResolver.HazeKeyEv(r.RootData, r.Data));
        }

        /// <summary>
        /// The share of the open air's haze the director's volumetric march takes at <paramref name="place"/> for <paramref name="look"/> (PlaceLookResolver.MarchShare): 1 at a root,
        /// for a look that is not the place's family's and under the bypass. 12-20: the field's march, tuned where its 18 km air left it all but unseen, took Nanjing's and
        /// Pavia's 372 m and 282 m mists whole, sunlit at 0.6, on top of the open air's own haze: the frame a cream-white wall.
        /// </summary>
        public static float MarchShare(int look, string place)
        {
            if (_bypass) return 1f;
            ResolvedLook r = Resolve(place);
            if (look != r.RootLook || r.IsRoot) return 1f;
            return (float)PlaceLookResolver.MarchShare(r.RootData, r.Data);
        }

        /// <summary>
        /// Whether the renderer's fog is on for <paramref name="look"/> at <paramref name="place"/> (ShowcaseDirector: RenderSettings.fog): only where the men are hazed as the
        /// page hazes them (<see cref="PlaceLookResolver.HazedAsThePage"/>). (12-20: the player's builds stripped every fog variant, the scenes having fog off, so the men's
        /// fog the families' numbers name was never drawn there and every look was judged without it; it stays off where it was tuned off)
        /// </summary>
        public static bool MensFog(int look, string place)
        {
            if (_bypass || string.IsNullOrEmpty(place)) return false;
            ResolvedLook r = Resolve(place);
            return look == r.RootLook && PlaceLookResolver.HazedAsThePage(r);
        }

        /// <summary>The post's numbers a look has at a place (its family's, for the family's look: the director's one stack), or null (the look's own profile, as before).</summary>
        public static ShowcasePost? PostFor(int look, string place)
        {
            if (_bypass) return null;
            ResolvedLook r = Resolve(place);
            if (look != r.RootLook) return null;
            ShowcasePost post = Family(r.Family).Post;
            // (12-21: in the open air under a brought weather the sky is the page's (ShowcaseDirector.DomeSky) and the sun's colour the place's own (Move's tint): the family's
            // golden-hour colour over them is a second sun's. Canton under the page's grey cumulus drew its grass olive, Tumu's steppe yellow. The page grades a brought
            // weather by that weather alone (Grade's filter), as under a lid)
            if (r.Data != null && r.PageSky && r.Data.Source == PlaceSource.OpenAir) return UnderLid(post, 1f);
            return r.Data != null && r.Data.Lid > 0 ? UnderLid(post, (float)r.Data.Lid) : post;
        }

        /// <summary>
        /// (12-20) A family's post under a lid of <paramref name="lid"/> (0..1, PlaceData.Lid): its colour (the filter, white balance, the three tones, the bloom's tint) moved
        /// toward none, all the way at a full lid; its exposure, contrast, saturation, bloom, vignette and grain as they were. The Field's golden hour (warm highlights, a warm
        /// filter and white balance) over a grey wet sky made the canal town's damp morning sepia: the grade was the sun's, and the sun is behind the cloud.
        /// (12-21: toward none, not toward the overcast morning's look (cool, -9 of white balance, blue shadows): the page grades a closed sky by its weather alone (config.js
        /// ENV_WEATHERS: rain's warmth -0.03, overcast's -0.015), which <see cref="Grade"/> puts on as the filter; the morning's own cold on top of it drew Sanyuanli's wet
        /// grass blue-green, hue 126 against the page's 76 to 95 from the same pose)
        /// </summary>
        public static ShowcasePost UnderLid(ShowcasePost post, float lid)
        {
            float t = Mathf.Clamp01(lid);
            if (t <= 0f) return post;
            post.Filter = Color.Lerp(post.Filtered ? post.Filter : Color.white, Color.white, t);
            post.Filtered = true;
            post.BloomTint = Color.Lerp(post.BloomTinted ? post.BloomTint : Color.white, Color.white, t);
            post.BloomTinted = true;
            post.Temperature = Mathf.Lerp(post.Temperature, 0f, t);
            post.Tint = Mathf.Lerp(post.Tint, 0f, t);
            post.Shadows = Vector4.Lerp(post.Shadows, Untoned, t);
            post.Midtones = Vector4.Lerp(post.Midtones, Untoned, t);
            post.Highlights = Vector4.Lerp(post.Highlights, Untoned, t);
            return post;
        }

        /// <summary>A tone (shadows, midtones, highlights) that moves nothing.</summary>
        public static readonly Vector4 Untoned = new Vector4(1f, 1f, 1f, 0f);

        /// <summary>The sun's cookie at a place: its family's kind where that kind's stand stands (the canopy where the wood does, the awning where the Colosseum does), else
        /// none; a look chosen by hand and the A/B's before keep the rule they had (the awning with the Colosseum, else the canopy with the wood).</summary>
        public static PlaceGoboKind GoboFor(int look, string place, bool woodStands, bool colosseumStands)
        {
            PlaceGoboKind before = colosseumStands ? PlaceGoboKind.Awning : woodStands ? PlaceGoboKind.Canopy : PlaceGoboKind.None;
            if (_bypass) return before;
            ResolvedLook r = Resolve(place);
            if (look != r.RootLook) return before;
            PlaceGoboKind kind = Family(r.Family).Gobo;
            return kind == PlaceGoboKind.Canopy && woodStands || kind == PlaceGoboKind.Awning && colosseumStands ? kind : PlaceGoboKind.None;
        }

        /// <summary>The sky's numbers a place's family has now: the asset's, with the kept file's live values for the families whose root a stand tunes (the wood's sky for the
        /// mist, the Colosseum's for the dust; a kept file that turns the HDRI off gives the mist's own sky and the procedural one).</summary>
        public static PlaceSky SkyNumbers(string place, ForestLook wood, Colosseum.ColosseumLook colosseum)
        {
            PlaceSky sky = FamilyFor(place).Sky;
            string family = Resolve(place).Family;
            if (family == PlaceFamilies.Mist && wood != null)
                return wood.HdriSky ? new PlaceSky { Kind = PlaceSkyKind.Hdri, Hdri = ShowcaseForest.SkyMap, Turn = wood.SkyTurn, Exposure = wood.SkyExposure, Tint = wood.SkyTint } : new PlaceSky { Kind = PlaceSkyKind.Mist };
            if (family == PlaceFamilies.Dust && colosseum != null)
                return colosseum.HdriSky ? new PlaceSky { Kind = PlaceSkyKind.Hdri, Hdri = colosseum.SkyMap, Turn = colosseum.SkyTurn, Exposure = colosseum.SkyExposure, Tint = colosseum.SkyTint } : new PlaceSky { Kind = PlaceSkyKind.Procedural };
            return sky;
        }

        private static Material _panoramic, _procedural, _mist;

        /// <summary>
        /// The one sky (L0): a place's sky made from its family's numbers <paramref name="sky"/> (<see cref="SkyNumbers"/>) and its look <paramref name="l"/>, the same way for every
        /// place: a Poly Haven HDRI on Skybox/Panoramic (its turn, exposure and tint), Unity's Skybox/Procedural (the look's sun size, atmosphere, tints and exposure, as
        /// ShowcaseBuilder made the scene's), or the mist's (Shaders/MistSky, its colours the look's globals). Null: a look chosen by hand, or the A/B's before (the scene's sky
        /// and the stands', as before).
        /// </summary>
        public static Material SkyFor(int look, string place, ShowcaseLook l, PlaceSky sky)
        {
            if (_bypass) return null;
            ResolvedLook r = Resolve(place);
            if (look != r.RootLook) return null;
            if (sky.Kind == PlaceSkyKind.Hdri && !string.IsNullOrEmpty(sky.Hdri) && ShowcaseForest.Load != null)
            {
                Shader panoramic = ShowcaseForest.SkyShader();
                if (panoramic != null && (_skyMade == sky.Hdri && _panoramic != null || ShowcaseForest.Load(ShowcaseForest.Root + sky.Hdri + "/" + sky.Hdri + "_4k.hdr", typeof(Texture)) is Texture))
                {
                    if (_panoramic == null) _panoramic = new Material(panoramic) { hideFlags = HideFlags.DontSave };
                    if (_skyMade != sky.Hdri) { _panoramic.SetTexture("_MainTex", (Texture)ShowcaseForest.Load(ShowcaseForest.Root + sky.Hdri + "/" + sky.Hdri + "_4k.hdr", typeof(Texture))); _skyMade = sky.Hdri; }
                    _panoramic.SetFloat("_Rotation", Mathf.Repeat(sky.Turn, 360f));
                    _panoramic.SetFloat("_Exposure", sky.Exposure);
                    _panoramic.SetColor("_Tint", sky.Tint);
                    return _panoramic;
                }
            }
            if (sky.Kind == PlaceSkyKind.Mist && Shader.Find("Hacs/Showcase/MistSky") is Shader mist)
                return _mist != null ? _mist : _mist = new Material(mist) { hideFlags = HideFlags.DontSave, enableInstancing = true };
            if (!(Shader.Find("Skybox/Procedural") is Shader procedural)) return null;
            if (_procedural == null) _procedural = new Material(procedural) { hideFlags = HideFlags.DontSave, enableInstancing = true };
            _procedural.SetFloat("_SunSize", l.SunSize);
            _procedural.SetFloat("_SunSizeConvergence", 5f);
            _procedural.SetFloat("_AtmosphereThickness", l.Atmosphere);
            _procedural.SetColor("_SkyTint", l.SkyTint);
            _procedural.SetColor("_GroundColor", l.SkyGround);
            _procedural.SetFloat("_Exposure", l.Exposure);
            return _procedural;
        }

        /// <summary>The URP asset for the tier: the table's phone asset at the iPhone tier, else <paramref name="pc"/> (the director's).</summary>
        public static RenderPipelineAsset PipelineFor(RenderPipelineAsset pc) =>
            !_bypass && Tier == PlaceTier.Phone && Table != null && Table.PhonePipeline != null ? Table.PhonePipeline : pc;

        /// <summary>The tier's caps for a place (its family's phone caps at the iPhone tier; nothing at the PC's).</summary>
        public static PlaceCaps CapsFor(string place) => _bypass || Tier == PlaceTier.Pc ? PlaceCaps.For(PlaceTier.Pc) : FamilyFor(place).PhoneCaps;
    }
}
