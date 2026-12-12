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

        /// <summary>The render tier (the command line's <c>-placeTier phone</c>, else the PC's). Set it before the showcase begins: the pipeline is chosen then.</summary>
        public static PlaceTier Tier
        {
            get => _tier ??= TierFromCommandLine();
            set { _tier = value; Forget(); }
        }

        /// <summary>A level whose weather its place is shown under (a SCENARIOS key; null: each place under its own weather). The contact sheet and a level's loader set it.</summary>
        public static string Level
        {
            get => _level;
            set { _level = value; Forget(); }
        }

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
        private static Material _sky;
        private static string _skyMade = "";

        private static PlaceTier TierFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-placeTier") return args[i + 1].Equals("phone", StringComparison.OrdinalIgnoreCase) ? PlaceTier.Phone : PlaceTier.Pc;
            return PlaceTier.Pc;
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
        public static ResolvedLook Resolve(string place)
        {
            string key = (place ?? "") + "|" + _level + "|" + (int)Tier;
            if (_resolved.TryGetValue(key, out ResolvedLook r)) return r;
            LevelEntry level = _level != null ? PlaceLevels.Level(_level) : null;
            ModeEntry mode = _level != null && level == null ? PlaceLevels.Mode(_level) : null;
            if (level != null && level.Scene == place) r = PlaceLookResolver.ResolveLevel(_level, Tier, Data);
            else if (mode != null && mode.Place == place) r = PlaceLookResolver.ResolveMode(_level, Tier, Data);
            else r = PlaceLookResolver.Resolve(place, Tier, null, Data);
            _resolved[key] = r;
            return r;
        }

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
        public static ShowcaseLook Spec(int look, string place)
        {
            if (_bypass) return ShowcaseLooks.Spec(look);
            ResolvedLook r = Resolve(place);
            if (look != r.RootLook) return ShowcaseLooks.Spec(look);
            PlaceFamily family = Family(r.Family);
            ShowcaseLook spec = family.Look != null && !string.IsNullOrEmpty(family.Look.Name) ? family.Look.Clone() : ShowcaseLooks.Untuned(look);
            ShowcaseLooks.Tune?.Invoke(look, spec);
            if (r.DeltasFromData) Move(spec, r, family.HazeFollow);
            if (!r.Override.IsIdentity) Override(spec, r.Override);
            return spec;
        }

        /// <summary>
        /// What a place's data does to its family's look (PlaceLookResolver's deltas): the root's drawn sun moved by the place's own (elevation and turn; in the open air the
        /// director takes the place's own sun as before, this the way it falls back to), the sun's colour and strength as the page shows them, and the men's fog by the
        /// haze. The march's air is the open air's own haze where the open air is on (ShowcaseDirector.OnBeginCamera): not moved here.
        /// </summary>
        public static void Move(ShowcaseLook spec, ResolvedLook r, float hazeFollow = 1f)
        {
            PlaceDeltas d = r.Deltas;
            PlaceLookResolver.SunFor(spec.SunFromAir, spec.SunLift, spec.SunElevation, spec.SunAzimuth, r.RootData, r.Data, out double elevation, out double yaw);
            spec.SunElevation = (float)elevation;
            spec.SunAzimuth = (float)yaw;
            spec.SunColour = new Color(spec.SunColour.r * (float)d.SunTint[0], spec.SunColour.g * (float)d.SunTint[1], spec.SunColour.b * (float)d.SunTint[2], spec.SunColour.a);
            spec.SunIntensity *= (float)d.SunGain;
            spec.FogDensity *= (float)Math.Pow(d.FogGain, hazeFollow);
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
            if (_bypass || !look.SunFromAir) return air;
            PlaceData data = Resolve(place).Data;
            air.Extinction *= (float)(Hacs.Viewer.Env.EnvConfig.Air.Koschmieder / data.Visibility);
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
                double warm = 1 + r.Data.Warmth, cool = 1 - r.Data.Warmth, rootWarm = 1 + r.RootData.Warmth, rootCool = 1 - r.RootData.Warmth;
                filter = new Color(filter.r * (float)(warm / rootWarm), filter.g, filter.b * (float)(cool / rootCool), filter.a);
            }
            if (!r.Override.IsIdentity) exposure += r.Override.ExposureStops;
        }

        /// <summary>
        /// The sky a family lends a place that is not its root (null: the director's own for the look, as before): the scene's skybox for a procedural or mist family
        /// (the asset's material, if it names one), the HDRI on Skybox/Panoramic for the dust (the kept file's sky: <paramref name="hdri"/>, turn, exposure, tint).
        /// </summary>
        public static Material SkyFor(int look, string place, string hdri, float turn, float exposure, Color tint)
        {
            if (_bypass) return null;
            ResolvedLook r = Resolve(place);
            if (r.IsRoot || look != r.RootLook) return null;
            PlaceFamily family = Family(r.Family);
            if (family.Sky.Kind != PlaceSkyKind.Hdri) return family.Sky.Material;
            string id = !string.IsNullOrEmpty(hdri) ? hdri : family.Sky.Hdri;
            if (string.IsNullOrEmpty(id) || ShowcaseForest.Load == null) return null;
            if (_skyMade != id || _sky == null)
            {
                if (!(ShowcaseForest.Load(ShowcaseForest.Root + id + "/" + id + "_4k.hdr", typeof(Texture)) is Texture map)) return null;
                Shader panoramic = Shader.Find("Skybox/Panoramic");
                if (panoramic == null) return null;
                if (_sky == null) _sky = new Material(panoramic) { hideFlags = HideFlags.DontSave };
                _sky.SetTexture("_MainTex", map);
                _skyMade = id;
            }
            _sky.SetFloat("_Rotation", Mathf.Repeat(turn, 360f));
            _sky.SetFloat("_Exposure", exposure);
            _sky.SetColor("_Tint", tint);
            return _sky;
        }

        /// <summary>The URP asset for the tier: the table's phone asset at the iPhone tier, else <paramref name="pc"/> (the director's).</summary>
        public static RenderPipelineAsset PipelineFor(RenderPipelineAsset pc) =>
            !_bypass && Tier == PlaceTier.Phone && Table != null && Table.PhonePipeline != null ? Table.PhonePipeline : pc;

        /// <summary>The tier's caps for a place (its family's phone caps at the iPhone tier; nothing at the PC's).</summary>
        public static PlaceCaps CapsFor(string place) => _bypass || Tier == PlaceTier.Pc ? PlaceCaps.For(PlaceTier.Pc) : FamilyFor(place).PhoneCaps;
    }
}
