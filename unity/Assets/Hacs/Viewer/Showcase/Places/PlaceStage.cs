using System;
using Hacs.Viewer.Env;
using Hacs.Viewer.Land;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A place the parity look does not draw, stood for the showcase (slice L0): the open air put on for a place it draws (EnvRig: the place's own day under its own
    /// weather, so the sun, the haze and the sky's light are the place's, and the director's look takes its sun from there as it does on the field), and the ground as two
    /// Unity Terrains (PlaceRelief: DESIGN-TERRAIN's near one, 513 samples over 512 m centred on the floor, and a far one to the source's reach). Over the fought floor and
    /// the margin the sim reads, the near Terrain is the sim's own ground to the bit (the lie of LandView's height field where the source has a land, else level); beyond,
    /// the source's land itself (its swells, ridges, scarps, mountains and fall) worn by the family's erosion, or for a place without one its family's hills; painted with
    /// the family's scanned layers in the place's own colours, laid as the source's land shader lays them (PlaceGround); and on it what the source
    /// plants there and its grass, in the flagship wood's models (PlacePlants). Decoration only: the Terrains have no collider, the plants are no solids, and the sim
    /// is never asked.
    /// </summary>
    public sealed class PlaceStage : IDisposable
    {
        public readonly string Key;
        public EnvRig Rig { get; private set; }
        public LandView Land { get; private set; }
        public Terrain Terrain { get; private set; }
        /// <summary>The far Terrain (PlaceRelief's far layout: the land to the source's reach), under and round the near one.</summary>
        public Terrain FarTerrain { get; private set; }
        /// <summary>The Terrains' heights (m, PlaceRelief's order) and the family whose relief and layers they have.</summary>
        public double[] Heights { get; private set; }
        public double[] FarHeights { get; private set; }
        /// <summary>The Terrains' grids, sized by the floor (PlaceRelief.NearFor and FarFor).</summary>
        public PlaceRelief.Grid Near { get; private set; }
        public PlaceRelief.Grid Far { get; private set; }
        /// <summary>The Terrains are a person's authored land (PlaceAuthoredLand), not made here.</summary>
        public bool Authored { get; private set; }
        public string Family { get; private set; }
        /// <summary>The plants stood on the near Terrain (PlacePlants: the source's planting and grass in the wood's models), or null where the place has no land.</summary>
        public PlacePlants Plants { get; private set; }
        /// <summary>The place's set dressing (PlaceDressing), or null.</summary>
        public PlaceDressing Dressing { get; private set; }
        /// <summary>The indirect blades (PlaceBlades, terrain design S1), or null: off until proven in Unity (PlaceBlades.Enabled).</summary>
        public PlaceBlades Blades { get; private set; }
        /// <summary>(next20) The dry ground's pebbles and stones (PlacePebbles: the weather's finish lays them), or null.</summary>
        public PlacePebbles Pebbles { get; private set; }
        /// <summary>(final) The meadow flowers' drifts (PlaceFlowerDrifts: the weather's finish lays them), or null.</summary>
        public PlaceFlowerDrifts Flowers { get; private set; }
        /// <summary>The landscape layer's plan (PlaceLandscape: relief, water, trees and rocks, buildings beyond the floor), or null where no piece is on for the place.</summary>
        public PlaceLandscape.Plan Landscape { get; private set; }
        /// <summary>The landscape layer stood (its water's surfaces, its trees and rocks), or null.</summary>
        public PlaceLandscapeStage Scenery { get; private set; }
        /// <summary>The landscape's trunks near the field for the camera arm and the sound (ShowcaseForest.Posts' form), empty without its trees.</summary>
        public System.Collections.Generic.List<double[]> Posts => Scenery?.Posts ?? new System.Collections.Generic.List<double[]>();
        private TerrainData _data, _farData;
        private Material _material;
        private TerrainLayer[] _layers = Array.Empty<TerrainLayer>();
        private Camera _camera;
        private GameObject _viewerFloor;

        /// <summary>The open air is on for the place (its sun and haze are the env's).</summary>
        public bool OpenAir => Rig != null && Rig.OpenAir;

        private PlaceStage(string key) => Key = key;

        /// <summary>
        /// The place's open air put on: as it is stood, and again when another bout opens on the place still standing (a story's waking, a bout begun anew). The viewer, opening a place it does not
        /// draw, switches the open air off for everybody (ArenaView): without this the second bout was fought under a flat blue sky on black ground.
        /// </summary>
        public void LightAir(Light sun)
        {
            // (12-22: an asked hour's day, or Pyongyang's own open air, which the page's tables do not hold)
            EnvPlace air = PlaceLookApplier.AirOf(Key);
            if (air != null || EnvPlaces.Place(Key) != null)
            {
                Rig ??= new EnvRig(Shader.Find("Hacs/SkyEnv"), Shader.Find("Hacs/SteelCube"));
                // (the open air under the weather the place is drawn under: the one weather's, its own or a level's or a preset's)
                PlaceData lit = PlaceLookApplier.Resolve(Key)?.Data;
                Rig.SunTurn = PlaceLookApplier.WeatherLook(Key)?.SunTurn ?? 0f;
                Rig.SunHeight = PlaceLookApplier.WeatherLook(Key)?.SunHeight ?? 0f;
                Rig.CloudGain = PlaceLookApplier.WeatherLook(Key)?.CloudGain ?? 1f;
                Rig.Apply(Key, _camera, sun, lit?.Weather, lit?.Variant, air);
                // (round 12: the place's own haze gain over the open air's, PlaceDress.HazeGain: the Last Gate's mist thinned so the gate stands in it)
                float gain = PlaceDress.For(Key).HazeGain * PlaceDress.HazeKnob;
                if (gain != 1f)
                {
                    Vector4 haze = Shader.GetGlobalVector(EnvGlobals.Haze), rayleigh = Shader.GetGlobalVector(EnvGlobals.Rayleigh);
                    EnvGlobals.SetHazeExtinction(new Vector3(haze.x, haze.y, haze.z) * gain, rayleigh.w * gain);
                }
            }
        }

        /// <summary>Stand <paramref name="key"/> round a floor of half sizes (m), lit for <paramref name="camera"/> with <paramref name="sun"/>, under <paramref name="parent"/>;
        /// <paramref name="viewerFloor"/> (the viewer's own floor for a place it does not draw: ArenaView's slab and field) is hidden while the stage stands.
        /// <paramref name="live"/> false: the ground only, without the open air and the plants (PlaceAuthoring's, to save).</summary>
        /// <summary>
        /// The share of the wood's tufts a stood place sows on the PC tier (round 5): the whole wood's count put 54M triangles of grass in the plain's tracking frame
        /// (169k tufts, 110M with the shadows' passes); a stood place's grass is a backdrop to the fight, not the wood's floor, so a twentieth of its density, out to PlacePlants.StoodReach.
        /// </summary>
        public static float PcGrassShare = 0.06f;

        public static PlaceStage Stand(string key, double halfX, double halfZ, Camera camera, Light sun, Transform parent, GameObject viewerFloor = null, bool live = true)
        {
            PlaceStage stands = null;
            LoadSteps.Drain(StandSteps(made => stands = made, key, halfX, halfZ, camera, sun, parent, viewerFloor, live));
            return stands;
        }

        /// <summary>The same in steps (LoadSteps). <paramref name="mine"/> is given the stage before its first piece stands, so that whoever leaves off can take it down.</summary>
        public static System.Collections.IEnumerator StandSteps(Action<PlaceStage> mine, string key, double halfX, double halfZ, Camera camera, Light sun, Transform parent, GameObject viewerFloor = null, bool live = true)
        {
            // (desert 4: the level fought here, for what it alone stands on a shared place (PlaceVariants): the look's own level; none in the editor's authoring)
            PlaceVariants.Level = live ? PlaceLookApplier.Level : null;
            var stage = new PlaceStage(key) { _camera = camera };
            mine(stage);
            long lap = LoadLap.Now;
            if (viewerFloor != null && viewerFloor.activeSelf) { viewerFloor.SetActive(false); stage._viewerFloor = viewerFloor; }
            if (live) stage.LightAir(sun);
            LoadLap.Add("stands: stage: the open air", lap);
            yield return "stage: the open air";
            lap = LoadLap.Now;
            Func<double, double, double> ground = (x, z) => 0;
            Shader landShader = ShaderLookup.Find("Hacs/Land");
            if (LandPlaces.Find(key) != null && landShader != null)
            {
                // (the source's land: its height field holds the fought floor's lie (EnvLie) and the land beyond; its near map and globals stay on. Its own mesh is
                // hidden: the Terrain draws the ground)
                var making = new LandView.Making(key, LieArena.Of(halfX, halfZ), stage.OpenAir ? stage.Rig.Air.Sun : null);
                yield return making.Work;
                stage.Land = new LandView(making, landShader, parent);
                stage.Land.Activate();
                if (stage.Land.Root.TryGetComponent(out MeshRenderer landMesh)) landMesh.enabled = false;
                // (the source's (x, z) is Unity's (x, -z): LandMeshes turns z over)
                HeightField height = stage.Land.Height;
                ground = (x, z) => height.At(x, -z);
            }
            LoadLap.Add("stands: stage: the source's land", lap);
            yield return "stage: the source's land";
            LoadSteps.Mark(0.62f);
            lap = LoadLap.Now;
            // (Pyongyang: the sim's own fields of ground under the town drawn from its solids, and the web's far country beyond them (KoreaGround))
            KoreaTown korea = KoreaTown.For(key);
            if (korea != null) ground = korea.Ground.At;
            // (12-22: the canal town: level paving and its canal, as its plan has them)
            CanalTown canal = CanalTown.For(key);
            if (canal != null) ground = canal.GroundAt;
            // (12-22: the coasts: level where the fight is, falling to their sea: CoastGround)
            CoastPlace coast = CoastPlace.For(key, PlaceLookApplier.Level);
            if (coast != null) ground = coast.GroundAt;
            stage.Family = PlaceLookApplier.Resolve(key).Family;
            // (the landscape layer, by the place's switches (PlaceLandscape.On, -hacsLandscape): planned on the ground as given, so its relief is 0 over the floor and the
            // margin the sim reads; never indoors)
            PlaceLandscapeStage.ReadArgs();
            if (PlaceLandscape.For(key) != PlaceLandscape.Piece.None && !PlaceDress.For(key).Indoor)
            {
                // (next17: the landscape is the place's planned family's (PLAN-PLACES: the snow towns', the coasts', the towns'), not its look's stand-in: Edo's and
                // Pyongyang's snow, drawn by the Field's look until the Snow family is built, stood the field's broadleaf woods, black on the snow)
                string planned = PlaceLookApplier.Resolve(key).Planned;
                stage.Landscape = PlaceLandscape.Make(key, string.IsNullOrEmpty(planned) ? stage.Family : planned, halfX, halfZ, ground, null, stage.Land != null || korea != null || canal != null || coast != null);
                if (coast != null) stage.Landscape.Held = coast.Held;
                if (canal != null) stage.Landscape.Held = (x, z) => CanalTown.Held(x, z);
                // (12-22: the woods and the hedges a battle card's walls stand for, in the landscape's own trees)
                stage.Landscape.Planted.AddRange(PlaceWorks.Woods(PlaceLookApplier.Level));
                // (final: a place's garden, in the landscape's own pines and scanned rocks)
                stage.Landscape.Planted.AddRange(PlaceDressing.Garden(key, halfX, halfZ));
                PlaceLandscapeStage.GardenWholeTo = key == "edoMansion" ? 42.0f : 0f;
                // (the landscape gives way to the town, its river and its far streets, and stands the town's own trees with its own)
                if (korea != null)
                {
                    stage.Landscape.Held = (x, z) => korea.Held(x, z);
                    foreach (KoreaTown.Planted t in korea.Trees())
                        stage.Landscape.Planted.Add(new PlaceScatter.Thing { Kind = t.Pine ? PlaceScatter.Kind.Pine : PlaceScatter.Kind.Dead, X = t.X, Z = t.Z, Height = t.High, Turn = t.Turn });
                }
            }
            LoadLap.Add("stands: stage: the landscape planned", lap);
            yield return "stage: the landscape planned";
            lap = LoadLap.Now;
            // (a place a person has authored (PARITY D57) is its saved land as painted; the ground is made only for a place without one)
            if (ShowcaseForest.Load?.Invoke(PlaceAuthored.LandPath(key), typeof(PlaceAuthoredLand)) is PlaceAuthoredLand authored && authored.Near != null)
                stage.StandAuthored(authored, parent);
            else
                yield return stage.TerrainSteps(ground, halfX, halfZ, parent);
            LoadSteps.Mark(0.76f);
            LoadLap.Add("stands: stage: the ground, all", lap);
            yield return "stage: the ground, all";
            lap = LoadLap.Now;
            PlaceDress dress = PlaceDress.For(key);
            Terrain drawn = stage.Terrain;
            float share = PcGrassShare * (PlaceLookApplier.Tier == PlaceTier.Phone ? PlaceLookApplier.Family(stage.Family).PhoneCaps.GrassShare : 1f) * dress.Cover;  // (the phone's cap a share of the PC's)
            if (live && stage.Land != null && PlacePlants.PlantedOf(key) is Hacs.Viewer.Env.Plants.PlantPlace planted)
            {
                // (the day's sun the source plants for: the open air's, else the place's own)
                double[] day = stage.OpenAir ? stage.Rig.Air.Sun : EnvAir.SunWay(planted.SunAzimuth, planted.SunElevation);
                stage.Plants = new PlacePlants();
                yield return stage.Plants.StandSteps(key, stage.Land.Height, stage.Land.Map, day, halfX, halfZ, at => drawn.SampleHeight(at) + drawn.GetPosition().y, share);
            }
            else if (live && share > 0 && drawn != null && !dress.Indoor && PlaceDress.Enabled)
            {
                // (lane 4: a place without a land of its own still has its ground cover, through the fight: the dressed land's blades, thinned where the ground is bare)
                Func<double, double, double> bare = dress.Bare;
                // (thinner than a land's meadow: a town's or a shore's grass is its verges and waste ground, and the phone pays for every tuft)
                stage.Plants = new PlacePlants();
                yield return stage.Plants.StandSteps(key, null, null, null, halfX, halfZ, at => drawn.SampleHeight(at) + drawn.GetPosition().y, share * 0.4f,
                    PlaceGround.DressedLand(key, stage.Family), bare == null ? (Func<double, double, double>)null : (x, z) => 1 - 0.85 * bare(x, -z));
            }
            LoadLap.Add("stands: stage: the plants", lap);
            yield return "stage: the plants";
            lap = LoadLap.Now;
            if (live && drawn != null && PlaceBlades.For(key) && !dress.Indoor)
            {
                // (terrain design S1: the page's sward grown on the graphics card to about 40 m, over the near map's sward; the tufts above stay as accents)
                stage.Blades = PlaceBlades.Stand(key, drawn, PlaceGround.CoverLand(key) ?? PlaceGround.DressedLand(key, stage.Family), PlacePlants.PlantedOf(key), stage.Land?.Map,
                    PlaceLookApplier.CapsFor(key), stage.Landscape != null && stage.Landscape.Has(PlaceLandscape.Piece.Water) ? (x, z) => stage.Landscape.Wet(x, z) : (Func<double, double, bool>)null);
            }
            LoadLap.Add("stands: stage: the blades", lap);
            yield return "stage: the blades";
            lap = LoadLap.Now;
            // (final: the meadow flowers' drifts, the blades' petals near and the Terrain's own details far, where the weather's finish asks for them and the place flowers)
            PlaceFlowerDrifts.Clear();
            if (live && drawn != null && !dress.Indoor && !stage.Authored && PlaceLookApplier.WeatherLook(key) is PlaceWeatherLook flowery && flowery.Flowers > 0f
                && PlacePlants.PlantedOf(key) is Hacs.Viewer.Env.Plants.PlantPlace flowers && flowers.GrassFlowers > 0 && flowers.FlowerColours != null && flowers.FlowerColours.Length > 0)
                stage.Flowers = PlaceFlowerDrifts.Lay(drawn, flowery.Flowers, PlaceGround.Hex(flowers.FlowerColours[0]), PlaceGround.Hex(flowers.FlowerColours[Math.Min(1, flowers.FlowerColours.Length - 1)]));
            if (live && drawn != null && !dress.Indoor && PlaceLookApplier.WeatherLook(key) is PlaceWeatherLook dry && dry.Pebbles > 0f)
            {
                // (next20: the steppe's loose gravel and stones over its dun earth, in the land's rock and soil colours warmed as the ground is)
                Color[] colours = PlaceGround.ColoursOf(PlaceGround.CoverLand(key) ?? PlaceGround.DressedLand(key, stage.Family));
                stage.Pebbles = PlacePebbles.Lay(key, (x, z) => drawn.SampleHeight(new Vector3(x, 0f, z)) + drawn.GetPosition().y,
                    PlaceLookApplier.Warmed(key, colours[PlaceGround.Rock]), PlaceLookApplier.Warmed(key, colours[PlaceGround.Soil]), dry.Pebbles);
            }
            LoadLap.Add("stands: stage: flowers and pebbles", lap);
            yield return "stage: flowers and pebbles";
            lap = LoadLap.Now;
            if (live && drawn != null && PlaceDress.Enabled)
            {
                // (lane 4: the set dressing, on the ground as drawn, outside the floor and its margin; the landscape's buildings with it, on their pads, the far Terrain's ground past the near one)
                Func<double, double, double> laid = PlaceLandscapeStage.HeightOn(drawn, stage.FarTerrain);
                stage.Dressing = new PlaceDressing(key, halfX, halfZ, (x, z) => (float)laid(x, z), stage.Landscape, PlaceVariants.Level);
                stage.Dressing.Stand(parent);
            }
            LoadLap.Add("stands: stage: the dressing and its buildings", lap);
            yield return "stage: the dressing and its buildings";
            LoadSteps.Mark(0.81f);
            lap = LoadLap.Now;
            if (live && drawn != null && coast != null && PlaceDress.Enabled) stage.Sea = PlaceSea.Stand(coast, parent);
            // (12-22: and what the open battle card stands on its floor: stakes, a palisade, a breach, a stream)
            if (live && drawn != null)
                stage.Works = PlaceWorksStand.Stand(PlaceLookApplier.Level, key, halfX, halfZ,
                    stage.Authored ? PlaceLandscapeStage.HeightOn(drawn, stage.FarTerrain) : PlaceTrench.On(stage.Heights, stage.Near), parent);
            LoadLap.Add("stands: stage: the sea and the works", lap);
            yield return "stage: the sea and the works";
            lap = LoadLap.Now;
            if (live && drawn != null && stage.Landscape != null)
            {
                // (the landscape layer: its water's surfaces, its trees and rocks in the Terrains' own store)
                yield return PlaceLandscapeStage.StandSteps(made => stage.Scenery = made, stage.Landscape, drawn, stage.FarTerrain, parent);
                LoadLap.Add("stands: stage: the landscape stood, all", lap);
            yield return "stage: the landscape stood, all";
            lap = LoadLap.Now;
                if (!stage.Authored && stage.Scenery != null) stage.LitterUnder(stage.Scenery.Things);
                LoadLap.Add("stands: stage: the litter under the trees", lap);
                yield return "stage: the litter under the trees";
            }
        }

        /// <summary>(live3) The leaf litter and bare earth at each trunk's foot on the near Terrain (its soil layer, <see cref="Litter"/> of it at the trunk, out to
        /// <see cref="LitterReach"/> m), so a tree stands in its own litter and shade, not straight out of the lawn.</summary>
        public static float Litter = 0.75f, LitterReach = 3.2f;

        private void LitterUnder(System.Collections.Generic.List<PlaceScatter.Thing> things)
        {
            if (_data == null || Litter <= 0f || things == null) return;
            int soil = Array.FindIndex(_data.terrainLayers, l => l != null && l.name == "soil");
            if (soil < 0) return;
            int a = _data.alphamapResolution, n = _data.alphamapLayers;
            float[,,] splat = _data.GetAlphamaps(0, 0, a, a);
            double size = _data.size.x, half = size / 2, texel = size / (a - 1);
            bool any = false;
            foreach (PlaceScatter.Thing t in things)
            {
                if (!PlaceScatter.IsTree(t.Kind) || Math.Abs(t.X) > half || Math.Abs(t.Z) > half) continue;
                double reach = LitterReach * (t.Kind == PlaceScatter.Kind.Shrub ? 0.6 : 1);
                int r = (int)Math.Ceiling(reach / texel);
                int cx = (int)Math.Round((t.X + half) / texel), cz = (int)Math.Round((t.Z + half) / texel);
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int ix = cx + dx, iz = cz + dz;
                        if (ix < 0 || iz < 0 || ix >= a || iz >= a) continue;
                        double d = Math.Sqrt(dx * dx + dz * dz) * texel / reach;
                        if (d >= 1) continue;
                        float w = (float)(Litter * (1 - PlaceLandscape.Smooth(d)) * (0.75 + 0.25 * Math.Sin(ix * 1.7 + iz * 2.3)));
                        if (w <= splat[iz, ix, soil]) continue;
                        float rest = 1f - splat[iz, ix, soil], keep = rest > 1e-4f ? (1f - w) / rest : 0f;
                        for (int k = 0; k < n; k++) splat[iz, ix, k] = k == soil ? w : splat[iz, ix, k] * keep;
                        any = true;
                    }
            }
            if (any) _data.SetAlphamaps(0, 0, splat);
        }

        /// <summary>The authored land stood as it is: copies of its saved Terrains' data (the stage never writes the assets), where they were saved to lie.</summary>
        private void StandAuthored(PlaceAuthoredLand authored, Transform parent)
        {
            Authored = true;
            bool phone = PlaceLookApplier.Tier == PlaceTier.Phone;
            _data = UnityEngine.Object.Instantiate(authored.Near);
            _data.hideFlags = HideFlags.DontSave;
            Terrain = Place("Place stage terrain " + Key + " (authored)", _data, authored.NearAt, phone ? 8 : 3, true, parent);
            if (authored.Far != null)
            {
                _farData = UnityEngine.Object.Instantiate(authored.Far);
                _farData.hideFlags = HideFlags.DontSave;
                FarTerrain = Place("Place stage far terrain " + Key + " (authored)", _farData, authored.FarAt, phone ? 16 : 6, false, parent);
            }
        }

        private System.Collections.IEnumerator TerrainSteps(Func<double, double, double> ground, double halfX, double halfZ, Transform parent)
        {
            LandPlace land = PlaceGround.DressedLand(Key, Family);
            PlaceDress dress = PlaceDress.For(Key);
            PlaceRelief.Recipe recipe = PlaceRelief.For(Family, Land != null);
            // (the grids are the floor's (PlaceRelief.NearFor, FarFor), not fixed: a larger place a larger grid at the same metres a sample, and its splat at the same
            // metres a texel: one a metre near, two samples' worth far)
            Near = PlaceRelief.NearFor(halfX, halfZ, EnvLie.Margin);
            // (the landscape layer's relief and forts' mounds added to the ground beyond the floor (0 over it and the margin: PlaceLandscape.Plan.Extra))
            Func<double, double, double> shaped = Landscape != null ? Landscape.Shaped : ground;
            // (Pyongyang's near ground is the town's to its edges: no family hills on it, and no erosion wearing down the wall's bank and the terraces' hill)
            PlaceRelief.Recipe near = recipe;
            if (KoreaTown.Has(Key) || CanalTown.Has(Key) || CoastPlace.Has(Key)) { recipe.Amplitude = near.Amplitude = 0; near.Erosion = 0; }
            // (final: Pyongyang's mountains are crags, not downs: the field family's erosion wore every far slope to 26 degrees, smooth white dunes with no rock to show)
            if (KoreaTown.Has(Key)) { recipe.Talus = 50; recipe.Erosion = 4; }
            long lap = LoadLap.Now;
            // (plain arithmetic over plain arrays: a worker's, while the card goes on)
            double[] nearHeights = null, farHeights = null;
            yield return System.Threading.Tasks.Task.Run(() => { nearHeights = PlaceRelief.Heights(shaped, halfX, halfZ, EnvLie.Margin, near); });
            Heights = nearHeights;
            LoadLap.Add("stands: stage: ground: near heights", lap);
            yield return "stage: ground: near heights";
            LoadSteps.Mark(0.64f);
            lap = LoadLap.Now;
            // (lane 4: the sea or the canal carved into the land past the floor (PlaceDress.Carve never touches the floor and its margin))
            if (dress.SeaSide != 0 && !PlaceLandscape.SeaGivesWay(Key)) Carve(Heights, Near, dress, halfX, halfZ, 0);
            if (Landscape != null)
            {
                // (the landscape's rivers, ponds, paddies and building pads, outside the kept rectangle; the seam laid again so the far Terrain meets the near one)
                Landscape.Apply(Heights, Near);
                PlaceRelief.SeamEdge(Heights);
            }
            // (12-22: a card's own ditch (Cerignola's), a mesh finer than the Terrain, which is let down out of its way)
            (double nearZ, double farZ) = PlaceTrench.Range(halfZ);
            foreach (PlaceTrench trench in PlaceTrench.Of(PlaceLookApplier.Level, nearZ, farZ))
            {
                trench.Ground = PlaceTrench.On((double[])Heights.Clone(), Near);
                trench.Lower(Heights, Near);
                var dug = new TownMesh();
                trench.Lay(dug);
                _trenches ??= new PlaceKit();
                _trenches.Lay("trench", dug, low: true);
            }
            if (_trenches != null)
            {
                _trenchRoot = new GameObject("Place trenches " + Key) { hideFlags = HideFlags.DontSave };
                _trenchRoot.transform.SetParent(parent, false);
                _trenches.Build(_trenchRoot.transform);
            }
            // (12-22: past a floor's edge (the subway's platform) the Terrain is let down under the track bed: level at the platform's height, it lay over the pit and hid it)
            PlaceWorks.LowerPast(PlaceWorks.DropOf(Key, halfZ), Heights, Near);
            LoadLap.Add("stands: stage: ground: the landscape laid into it, trenches", lap);
            yield return "stage: ground: the landscape laid into it, trenches";
            lap = LoadLap.Now;
            yield return System.Threading.Tasks.Task.Run(() => { farHeights = PlaceRelief.FarHeights(shaped, Heights, recipe); });
            FarHeights = farHeights;
            LoadLap.Add("stands: stage: ground: far heights", lap);
            yield return "stage: ground: far heights";
            LoadSteps.Mark(0.71f);
            lap = LoadLap.Now;
            Far = PlaceRelief.FarFor(Near);
            if (dress.SeaSide != 0 && !PlaceLandscape.SeaGivesWay(Key)) Carve(FarHeights, Far, dress, halfX, halfZ, Near.Half);
            Landscape?.Apply(FarHeights, Far, Near.Half);
            LoadLap.Add("stands: stage: ground: the landscape laid into the far one", lap);
            yield return "stage: ground: the landscape laid into the far one";
            lap = LoadLap.Now;
            int nearSplat = Near.Samples, farSplat = (Far.Samples - 1) / 2 + 1;
            _layers = PlaceGround.Layers(Family, land, PlaceGround.RolesFor(Key, Family), PlaceLookApplier.WeatherLook(Key)?.DryGreen ?? 0f, PlaceLookApplier.WeatherLook(Key)?.GroundTile ?? 1f,
                PlaceLookApplier.WeatherLook(Key)?.GroundNormal ?? 1f);
            PlaceGround.Wetten(_layers, PlaceLookApplier.Resolve(Key)?.Data?.Wet ?? 0, dress.WetDark, PlaceDress.SheenKnob >= 0f && dress.WetSheen > 0f ? PlaceDress.SheenKnob : dress.WetSheen > 0f && PlaceLookApplier.WeatherLook(Key) is PlaceWeatherLook film && film.PavedSheen > 0f ? film.PavedSheen : dress.WetSheen);
            // (next20: the weather's warmth on the ground, not on the frame: the steppe's dun earth under a pale sky)
            PlaceGround.Warm(_layers, PlaceLookApplier.GroundTint(Key), PlaceLookApplier.WeatherLook(Key)?.SoilWarm ?? 1f);
            LoadLap.Add("stands: stage: ground: its layers", lap);
            yield return "stage: ground: its layers";
            lap = LoadLap.Now;
            bool phone = PlaceLookApplier.Tier == PlaceTier.Phone;
            NearMapData map = Land?.Map;
            // (live3: the woods past the planted trees painted on the far ground, a dark canopy where the scatter's woods stand: the meadow's far hills, bare and pale
            // beyond the nearest 24000 trees, where the page's are dark with wood; their dark masses give the far land its shape in the haze)
            TerrainLayer[] farLayers = _layers;
            Func<double, double, double> farWood = null;
            if (Landscape != null && Landscape.Has(PlaceLandscape.Piece.Trees) && Landscape.Recipe.Woods > 0.1 && PlaceGround.FarWood > 0f && _layers.Length > 0)
            {
                farLayers = PlaceGround.WithWood(_layers, Landscape.Recipe.Canopy);
                PlaceLandscape.Recipe r = Landscape.Recipe;
                int seed = Landscape.Seed;
                farWood = (x, z) =>
                {
                    double ring = Math.Sqrt(x * x + z * z);
                    double reach = PlaceLandscape.Smooth((ring - PlaceGround.FarWoodFrom) / PlaceGround.FarWoodFrom);
                    if (reach <= 0) return 0;
                    double edge = 1 - r.Woods;
                    return reach * PlaceLandscape.Smooth((PlaceScatter.WoodAt(r, seed, x, z) - edge) / 0.06) * PlaceGround.FarWood;
                };
            }
            // (the layers' names are Unity's, read here; the rest is a worker's)
            int[] nearAt = PlaceGround.LayersAt(_layers), farAt = PlaceGround.LayersAt(farLayers);
            int wood = PlaceGround.WoodLayer(farLayers), nearLayers = _layers.Length, farCount = farLayers.Length;
            Laid nearLaid = null, farLaid = null;
            yield return System.Threading.Tasks.Task.Run(() =>
            {
                float[,,] nearRoles = PlaceGround.Splat(nearSplat, Near.Samples, Near.Size, Heights, land, map, dress.BladeShare, dress.RockFrom, dress.RockTo, dress.Drift, dress.Track);
                PlaceGround.Paint(nearRoles, Near.Size, dress.Bare);
                nearLaid = LaidOf(Heights, Near, nearRoles, nearAt, nearLayers, null, -1);
                float[,,] farRoles = PlaceGround.Splat(farSplat, Far.Samples, Far.Size, FarHeights, land, null, 1, dress.RockFrom, dress.RockTo, dress.Drift, dress.Track);
                farLaid = LaidOf(FarHeights, Far, farRoles, farAt, farCount, farWood, wood);
            });
            LoadLap.Add("stands: stage: ground: near and far splat (worker)", lap);
            yield return "stage: ground: near and far splat";
            lap = LoadLap.Now;
            Terrain = Lay("Place stage terrain " + Key, nearLaid, Near, nearSplat, phone ? 8 : 5, true, parent, out _data);  // (round 5: PC 5, was 3: the near terrain's share of a stood frame)
            LoadLap.Add("stands: stage: ground: near Terrain laid", lap);
            yield return "stage: ground: near Terrain laid";
            lap = LoadLap.Now;
            FarTerrain = Lay("Place stage far terrain " + Key, farLaid, Far, farSplat, phone ? 16 : 6, false, parent, out _farData, farLayers);
            // (next17: the rain standing in the worn ground's hollows, as the page's terrain draws it: Agincourt's plough)
            LoadLap.Add("stands: stage: ground: far Terrain laid", lap);
            yield return "stage: ground: far Terrain laid";
            lap = LoadLap.Now;
            double wet = PlaceLookApplier.Resolve(Key)?.Data?.Wet ?? 0;
            if (wet > 0 && Land?.Map != null && Terrain != null) _puddles = PlacePuddles.Lay(Terrain, Land.Map, wet, halfX, halfZ, parent, PlaceWorks.MudOf(PlaceLookApplier.Level, halfX, halfZ));
        }

        private GameObject _puddles;
        private PlaceKit _trenches;
        /// <summary>(12-22) The open battle card's works, stood (null: none).</summary>
        public PlaceWorksStand Works { get; private set; }
        /// <summary>(12-22) A coast's sea (null: no coast).</summary>
        public PlaceSea Sea { get; private set; }
        private GameObject _trenchRoot;

        /// <summary>The sea carved into a grid's heights (row by Unity z, column by x), past <paramref name="inside"/> m of the middle (the far grid leaves the near square alone).</summary>
        public static void Carve(double[] heights, PlaceRelief.Grid grid, PlaceDress dress, double halfX, double halfZ, double inside)
        {
            int n = grid.Samples;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    double x = grid.X(i), z = grid.X(j);
                    if (inside > 0 && Math.Abs(x) <= inside && Math.Abs(z) <= inside) continue;
                    heights[j * n + i] = dress.Carve(heights[j * n + i], x, z, halfX, halfZ);
                }
        }

        /// <summary>
        /// A Terrain of <paramref name="grid"/>'s heights (m), centred on the floor, its layers the stage's with <paramref name="roles"/>' splat. One Terrain a grid, up to
        /// Unity's largest heightmap (4097 a side, 4 km at a metre a sample); a grid past it is the place to cut into tiles of the same heights (their shared edges, and
        /// Terrain.SetNeighbors), nothing above this needing to change.
        /// </summary>
        /// <summary>A Terrain's arrays: its heights over their range, and its layers' shares (null: no layers).</summary>
        private sealed class Laid { public float[,] Unit; public double Low, Range; public float[,,] Splat; }

        private static Laid LaidOf(double[] heights, PlaceRelief.Grid grid, float[,,] roles, int[] at, int layers, Func<double, double, double> wood, int woodAt)
        {
            int samples = grid.Samples;
            double low = double.MaxValue, high = double.MinValue;
            foreach (double h in heights) { low = Math.Min(low, h); high = Math.Max(high, h); }
            double range = Math.Max(1, high - low);
            var unit = new float[samples, samples];
            for (int j = 0; j < samples; j++)
                for (int i = 0; i < samples; i++) unit[j, i] = (float)((heights[j * samples + i] - low) / range);
            var laid = new Laid { Unit = unit, Low = low, Range = range };
            if (layers == 0) return laid;
            laid.Splat = PlaceGround.ToLayers(roles, at, layers);
            if (wood != null && woodAt >= 0) PlaceGround.PaintWood(laid.Splat, grid.Size, woodAt, wood);
            return laid;
        }

        private Terrain Lay(string name, Laid laid, PlaceRelief.Grid grid, int splatSize, float pixelError, bool shadows, Transform parent, out TerrainData data, TerrainLayer[] layers = null)
        {
            layers ??= _layers;
            int samples = grid.Samples;
            double size = grid.Size;
            data = new TerrainData { name = name, hideFlags = HideFlags.DontSave, heightmapResolution = samples, alphamapResolution = splatSize, baseMapResolution = 512 };
            data.size = new Vector3((float)size, (float)laid.Range, (float)size);
            data.SetHeights(0, 0, laid.Unit);
            if (layers.Length > 0)
            {
                data.terrainLayers = layers;
                data.SetAlphamaps(0, 0, laid.Splat);
            }
            return Place(name, data, new Vector3((float)(-size / 2), (float)laid.Low, (float)(-size / 2)), pixelError, shadows, parent);
        }

        /// <summary>
        /// The ground's URP Terrain/Lit material, with the instanced per-pixel normal on (iPhone round, 2026-12-14). Without it, a terrain whose layers carry normal
        /// maps (_NORMALMAP) builds its frame from the vertex and URP sets its vertex ambient to nothing; where the ambient is sampled per vertex (the phone: SH
        /// evaluation Auto means per vertex on mobile), the ground got no ambient at all: Kira's snow at night drew near-black and the town's square dark on the
        /// iPhone target, the same frames full-lit on the Mac. With it, the vertex ambient is kept and the layers' normals ride the heightmap's per-pixel frame.
        /// Null without URP's terrain shader.
        /// </summary>
        public static Material TerrainMaterial()
        {
            // (round 11: a copy of the saved asset under Places/Resources (PlaceLookBuilder.BuildTerrain), so a player build holds the shader_feature variants
            // with the per-pixel normal and the normal maps on; the copy is the stage's own and is destroyed with it)
            Material saved = Resources.Load<Material>(TerrainResource);
            Material m;
            if (saved != null) m = new Material(saved) { hideFlags = HideFlags.DontSave };
            else
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                if (lit == null) return null;
                m = new Material(lit) { hideFlags = HideFlags.DontSave };
            }
            Keywords(m);
            return m;
        }

        /// <summary>The terrain material's switches: the instanced per-pixel normal and the layers' normal maps.</summary>
        public static void Keywords(Material m)
        {
            m.SetFloat("_EnableInstancedPerPixelNormal", 1f);
            foreach (string k in TerrainKeywords) m.EnableKeyword(k);
        }

        /// <summary>URP Terrain/Lit's keyword for the instanced per-pixel normal (a shader_feature: set on the material, it is not on by default from code).</summary>
        public const string PerPixelNormal = "_TERRAIN_INSTANCED_PERPIXEL_NORMAL";
        /// <summary>The saved terrain material's keywords (both shader_features a player build keeps only from a saved material).</summary>
        public static readonly string[] TerrainKeywords = { PerPixelNormal, "_NORMALMAP" };
        /// <summary>The saved terrain material under Places/Resources.</summary>
        public const string TerrainResource = "PlaceTerrain";

        /// <summary>A Terrain of <paramref name="data"/> with its corner at <paramref name="at"/> (m from the floor's middle) under <paramref name="parent"/>.</summary>
        private Terrain Place(string name, TerrainData data, Vector3 at, float pixelError, bool shadows, Transform parent)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            Terrain terrain = go.AddComponent<Terrain>();
            terrain.terrainData = data;
            if (_material == null) _material = TerrainMaterial();
            if (_material != null) terrain.materialTemplate = _material;
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = pixelError;
            terrain.basemapDistance = 400;
            terrain.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return terrain;
        }

        public void Dispose()
        {
            Scenery?.Dispose();
            Scenery = null;
            Blades?.Dispose();
            Blades = null;
            Pebbles?.Dispose();
            Pebbles = null;
            Flowers?.Dispose();
            Flowers = null;
            Dressing?.Dispose();
            Dressing = null;
            Plants?.Dispose();
            Plants = null;
            if (_viewerFloor != null) _viewerFloor.SetActive(true);
            _viewerFloor = null;
            Land?.Dispose();
            Land = null;
            Rig?.Off(_camera);
            Rig?.Dispose();
            Rig = null;
            PlacePuddles.Remove(_puddles);
            _puddles = null;
            Works?.Dispose();
            Works = null;
            Sea?.Dispose();
            Sea = null;
            _trenches?.Dispose();
            _trenches = null;
            if (_trenchRoot != null) UnityEngine.Object.DestroyImmediate(_trenchRoot);
            _trenchRoot = null;
            if (Terrain != null) UnityEngine.Object.DestroyImmediate(Terrain.gameObject);
            if (FarTerrain != null) UnityEngine.Object.DestroyImmediate(FarTerrain.gameObject);
            Terrain = FarTerrain = null;
            if (_data != null) UnityEngine.Object.DestroyImmediate(_data);
            if (_farData != null) UnityEngine.Object.DestroyImmediate(_farData);
            if (_material != null) UnityEngine.Object.DestroyImmediate(_material);
            if (_farData != null) foreach (TerrainLayer layer in _farData.terrainLayers) if (layer != null && Array.IndexOf(_layers, layer) < 0) { UnityEngine.Object.DestroyImmediate(layer.diffuseTexture); UnityEngine.Object.DestroyImmediate(layer); }
            foreach (TerrainLayer layer in _layers) if (layer != null) UnityEngine.Object.DestroyImmediate(layer);
            _layers = Array.Empty<TerrainLayer>();
        }
    }
}
