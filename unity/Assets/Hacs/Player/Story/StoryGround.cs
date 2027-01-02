// A story's ground as the screen draws it: the place's own solids (Content stories/<id>/place.json: the same slabs, walls and ramps the
// simulation stands the men on, so nothing is walked that is not seen), in the coastal fort's rock and rubble (PlaceKit's surfaces), on a
// coast of its own (CoastGround: the shared sea, the Terrain under and round the rock), with the place's lights where its data has them:
// the light that shows a man to the watch is the light the player sees. The place's file is in the simulation's space; the picture's is
// Unity's, and At() below is the one place that says how the one lies in the other (SimSpace: as it is, since men are drawn as they are).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Story;
using Hacs.Viewer.Showcase.Places;
using UnityEngine;
using Light = UnityEngine.Light;

namespace Hacs.Player
{
    public sealed class StoryGround : MonoBehaviour
    {
        public string Story;

        /// <summary>The sea's level under the story's rock (m; the mainland's neck is 0, the Fiddle Head 18 over it).</summary>
        public const double Sea = -7;
        /// <summary>How far down a solid that stands on the world's floor is drawn: under the sea's bed, so nothing floats.</summary>
        public const float Deep = -16f;

        private PlaceKit _kit;
        private readonly List<ScotsMoor> _moors = new List<ScotsMoor>();
        private ScotsCrag _crag;
        private readonly List<ScotsMoorTerrain> _moorGrounds = new List<ScotsMoorTerrain>();
        private readonly Dictionary<string, PlaceKit.Piece> _doors = new Dictionary<string, PlaceKit.Piece>();
        private readonly List<Light> _flames = new List<Light>();
        // (where a fire burns: the torches' own flame is stood there, the director's FireFx, once it has one)
        private readonly List<Vector3> _fires = new List<Vector3>();
        private readonly List<float> _fireSizes = new List<float>();
        // (12-25) the smoke over each (0: none): a chimney's thin column, leaning with the wind, where a house's hearths burn
        private readonly List<float> _fireColumns = new List<float>();
        /// <summary>A chimney's smoke against a burning house's column, and its colour under the night (the particles are unlit). First values, NOT SEEN.</summary>
        public static float ChimneySmoke = 0.12f;
        public static Color ChimneySmokeColour = new Color(0.13f, 0.135f, 0.15f);
        // the lanterns the watch carries: a light each, moved to where the story has them
        private readonly List<Light> _lanterns = new List<Light>();
        private Hacs.Viewer.Showcase.ShowcaseDirector _director;
        private readonly List<float> _bright = new List<float>();
        private StoryPlace _place;
        private readonly List<DataNode> _airs = new List<DataNode>();
        private Hacs.Viewer.Showcase.Fx.FireFx _stoodOn;
        private int _stoodAt = -1;

        /// <summary>The simulation's point in the picture.</summary>
        /// <summary>(12-25) A moor's ground as Unity's Terrain with the sward on it (off: the kit's skin of turf and stood tufts, as before).</summary>
        public static bool MoorTerrain = true;

        public static Vector3 At(double x, double y, double z) => new Vector3((float)x, (float)y, (float)Hacs.Sim.SimSpace.Z(z));

        private static double[] V(double x, double z) => new[] { x, Hacs.Sim.SimSpace.Z(z) };

        /// <summary>
        /// The coast Dunnottar's first night stands on (the simulation's plan, east and north, given through V): the mainland to the west with
        /// the Black Hill a plateau on it, the low neck, the castle's rock in the sea. Every land lies under the story's own ground (the
        /// hill 48, the Fiddle Head 18, the court 26), which is drawn over it.
        /// </summary>
        public static CoastGround Coast() =>
            new CoastGround(CoastGround.Kind.Cliff, Sea)
                // (rings go round with the water on their right in Unity's frame)
                .Add(Ring(new[] { V(-40, -3000), V(-6000, -3000), V(-6000, 3000), V(-40, 3000), V(-60, 400), V(-34, 120), V(-26, 40), V(-22, 0), V(-28, -46), V(-40, -130), V(-70, -420) }), 0, 0, 0.3, 61)
                .Add(Ring(new[] { V(-96, -300), V(-700, -420), V(-700, 420), V(-96, 300), V(-92, 60), V(-92, -60) }), 46, 55, 0.2, 67)
                .Add(Ring(new[] { V(100, -34), V(40, -36), V(8, -26), V(2, 0), V(8, 30), V(50, 52), V(110, 57), V(214, 57), V(228, 10), V(214, -44), V(110, -44) }), 15, 8, 0.3, 71);

        // A shore's corners, written going round with the water on their LEFT in the plan (east right, north up), turned to go with the
        // water on their right in the picture when the picture is the plan as it is (SimSpace.True), as CoastGround's rings go.
        private static double[][] Ring(double[][] corners)
        {
            if (Hacs.Sim.SimSpace.True) Array.Reverse(corners);
            return corners;
        }

        /// <summary>The open ground's height over a story's place, and its sea floor's, at Unity's (x, z): the highest of its solids that stand on the world's floor; NaN past its bounds. For the sea (PlaceSea.StoryFloor).</summary>
        public static Func<double, double, double> SeaFloor(StoryPlace place)
        {
            const double cell = 6, deep = -6;
            var bins = new Dictionary<(int, int), List<SectionTerrain>>();
            double x0 = double.PositiveInfinity, x1 = double.NegativeInfinity, z0 = double.PositiveInfinity, z1 = double.NegativeInfinity;
            foreach (SectionTerrain solid in place.Ground)
            {
                if (solid.At == null || solid.Size == null || solid.Bottom > 0.01) continue;
                // (a beach's ramp is turned by a quarter: its reach either way)
                double half = Math.Max(solid.Size[0], solid.Size[1]) / 2, hx = Math.Abs(solid.Yaw) > 1e-9 ? half : solid.Size[0] / 2, hz = Math.Abs(solid.Yaw) > 1e-9 ? half : solid.Size[1] / 2;
                double ax = solid.At[0] - hx, bx = solid.At[0] + hx, az = solid.At[1] - hz, bz = solid.At[1] + hz;
                x0 = Math.Min(x0, ax); x1 = Math.Max(x1, bx); z0 = Math.Min(z0, az); z1 = Math.Max(z1, bz);
                for (int i = (int)Math.Floor(ax / cell); i <= (int)Math.Floor(bx / cell); i++)
                    for (int j = (int)Math.Floor(az / cell); j <= (int)Math.Floor(bz / cell); j++)
                    {
                        if (!bins.TryGetValue((i, j), out List<SectionTerrain> list)) bins[(i, j)] = list = new List<SectionTerrain>();
                        list.Add(solid);
                    }
            }
            return (x, unityZ) =>
            {
                double z = Hacs.Sim.SimSpace.Z(unityZ);
                if (!(x > x0 && x < x1 && z > z0 && z < z1)) return double.NaN;
                double high = deep;
                if (bins.TryGetValue(((int)Math.Floor(x / cell), (int)Math.Floor(z / cell)), out List<SectionTerrain> near))
                    foreach (SectionTerrain solid in near)
                    {
                        double dx = x - solid.At[0], dz = z - solid.At[1], c = Math.Cos(solid.Yaw), s = Math.Sin(solid.Yaw), u = dx * c - dz * s, v = dx * s + dz * c;
                        if (Math.Abs(u) > solid.Size[0] / 2 || Math.Abs(v) > solid.Size[1] / 2) continue;
                        double top = solid.Kind == "ramp" ? solid.From.Value + (solid.To.Value - solid.From.Value) * (u / solid.Size[0] + 0.5) : solid.Top ?? 0;
                        high = Math.Max(high, top);
                    }
                return high;
            };
        }

        private void Start()
        {
            DataFolder content = DataFolder.Content();
            _place = StoryPlace.Load(content, Story);
            // (no print on boards, ash, stone or trodden street: the picture shows what the tracker goes by, StoryTracks)
            Hacs.Viewer.Showcase.Fx.ImpactFx.KeepsMarks = at => _place.KeepsPrint(at.x, Hacs.Sim.SimSpace.Z(at.z), at.y);
            _kit = new PlaceKit();
            _kit.Begin("story ground");
            // (the first file's solids as plain rock and rubble; each further part of the place in its own masonry, by its stones: ScotsPlace)
            var files = new List<string> { "place.json" };
            files.AddRange(StoryPlace.Parts());
            var moorGrounds = new List<ScotsMoorGround>();
            // (the living rock as one baked mass, and what boxes are left of it in the same stone)
            ScotsCrag.Baked rock = ScotsCrag.Of(Story);
            if (rock != null && (_crag = ScotsCrag.Make()) != null) _kit.Use(new ScotsStyle().Rock, _crag.Material);
            int number = -1;
            foreach (string part in files)
            {
                number++;
                if (!content.Has("stories/" + Story + "/" + part)) continue;
                // (a part in the Korean houses' kit: GiwaPlace, with its own air once the fire is there; the town round it is the viewer's)
                DataNode own = content.Parse("stories/" + Story + "/" + part);
                if (own.Has("kit") && own["kit"].Text() == "giwa")
                {
                    var houses = new TownMesh();
                    // (the file is in the story's plan, which for this kit is the town's: drawn where the story's space rule puts it, so the houses stand in the town
                    // that is drawn round them. StorySpace says where; no sign here)
                    GiwaPlace.Build(houses, own, z => Hacs.Sim.SimSpace.Z(StorySpace.Ground(0, z)[1]), GiwaPlace.Burnt(), Deep, null, -StorySpace.Ground(0, 0)[0]);
                    // (by squares of the ground, so that each piece is lit by the coals near it: TownMesh.Cut)
                    int piece = 0;
                    foreach (TownMesh cut in houses.Cut(HouseCell)) _kit.Lay("story " + part + " " + piece++, cut);
                    _airs.Add(own);
                    continue;
                }
                if (!StoryHost.Setting(Story).Solids) continue;
                var mesh = new TownMesh();
                DataNode partFile = content.Parse("stories/" + Story + "/" + part);
                // (12-25: a part's moors as Terrain, their ways worn into it and the sward grown on it (ScotsMoorTerrain): the kit's skin of turf and
                // its ribbons of earth are left out of the mesh, and of the stood plants only bracken and heather are kept)
                var style = new ScotsStyle { Mass = _crag != null };
                List<ScotsMoorGround> grounds = MoorTerrain ? ScotsMoorGround.Of(partFile) : new List<ScotsMoorGround>();
                if (grounds.Count > 0)
                {
                    style.Skip = new HashSet<string>();
                    foreach (ScotsMoorGround ground in grounds) { style.Skip.UnionWith(ground.Draws()); moorGrounds.Add(ground); }
                }
                // (the smoke over the chimneys of the roofed houses: in a whole minute on the moor nothing moved but the rain)
                if (partFile.Has("dress"))
                    foreach (DataNode piece in partFile["dress"].Items)
                    {
                        if (piece["kind"].Text() != "roof" || !piece.Has("chimneys")) continue;
                        foreach (DataNode c in piece["chimneys"].Items)
                        {
                            _fires.Add(At(c[0].Number(), c[2].Number() + 0.1, c[1].Number()));
                            _fireSizes.Add(0f);
                            _fireColumns.Add(ChimneySmoke);
                        }
                    }
                ScotsPlace.Build(mesh, partFile, Hacs.Sim.SimSpace.Z, style, Deep, id => id.StartsWith("leaguer-") || id.StartsWith("roof-mass") || id.StartsWith("crag-"), _crag != null ? rock.GoneOf(number, partFile["ground"].Count) : null);
                _kit.Lay("story " + part, mesh);
                // (a part's moors: the game's own grass, bracken and heather stood where its file says)
                List<ScotsPlant> plants = ScotsPlace.Plants(partFile);
                // (bracken and heather on a moor drawn as Terrain stand on its ground, not on the kit's heave)
                for (int i = 0; i < plants.Count; i++)
                    foreach (ScotsMoorGround ground in grounds)
                        if (ground.Holds(plants[i].X, plants[i].Z)) { ScotsPlant p = plants[i]; p.Y = ground.High(p.X, p.Z) - 0.02; plants[i] = p; }
                var moor = new ScotsMoor(plants, Hacs.Sim.SimSpace.Z, grounds.Count == 0);
                if (moor.Plants > 0) _moors.Add(moor); else moor.Dispose();
            }
            DataNode file = content.Parse("stories/" + Story + "/place.json");
            if (file.Has("seen")) Seen(file["seen"]);
            foreach (StoryDoor door in _place.Doors)
            {
                // (a door of planks in its opening, drawn while its way is shut)
                _doors[door.Link] = _kit.Begin("story door " + door.Link);
                float thick = (float)Math.Min(door.Size[0], door.Size[1]) > 0.4f ? 0.22f : (float)Math.Min(door.Size[0], door.Size[1]);
                bool alongZ = door.Size[1] >= door.Size[0];
                _kit.Box(door.Stone != null ? new ScotsStyle().Of(door.Stone) : "darkwood", At(door.At[0], door.Bottom, door.At[1]), new Vector3(alongZ ? thick : (float)door.Size[0], (float)(door.Top - door.Bottom), alongZ ? (float)door.Size[1] : thick), 0f);
            }
            _kit.Begin("story lights");
            for (int i = 0; i < _place.Lights.Count; i++) Lamp(_place.Lights[i], i);
            // (the windlass where the story has one: two oak cheeks, the drum between them with its bars, by the wall)
            foreach (StorySpot spot in _place.Spots)
            {
                if (spot.Kind != "act" || spot.Id != "windlass") continue;
                // (the kit's windlass against the wall east of the spot: frame, drum with its chain's turns and hand bars, the chain going up to its sheave under the vault;
                // drawn whole and still: the turning drum is a later look)
                double wz = spot.At[1], wy = spot.Y ?? FloorAt(spot.At[0], wz), wall = spot.At[0] + 1.4;
                _iron ??= new TownMesh();
                ScotsKit.Windlass(_iron, Hacs.Sim.SimSpace.Z, new ScotsStyle(), wall, wy, wz, Math.PI, 4.0, drum: true);
            }
            if (_iron != null) _kit.Lay("story ironwork", _iron);
            _kit.Build(transform);
            _crag?.Stand(rock, Hacs.Sim.SimSpace.Z, transform);
            PlaceSea.StoryRocks = _crag != null ? ScotsCrag.Waterline(rock, Hacs.Sim.SimSpace.Z, (float)Sea) : null;
            foreach (ScotsMoorGround ground in moorGrounds)
                if (ScotsMoorTerrain.Stand(ground, Hacs.Sim.SimSpace.Z, transform, StoryHost.Setting(Story).Place, PlaceHours.Hour == "night") is ScotsMoorTerrain stood) _moorGrounds.Add(stood);
            // (the night's low cloud: a plain unlit layer over the place)
            if (PlaceHours.Hour == "night" && PlaceHours.Weather != "storm") ScotsSky.Stand(transform);   // (the storm has its own deck, which the lightning lights)
            Debug.Log("[story] " + Story + ": ground drawn, " + _place.Ground.Count + " solids, " + _kit.Triangles + " triangles, " + (_crag?.Triangles ?? 0) + " of the rock, " + _place.Lights.Count + " lights");
        }

        // One solid of the simulation's, drawn as it stands: a slab or a wall a box from its bottom to its top, a ramp a wedge.
        private void Solid(SectionTerrain solid)
        {
            if (solid.At == null || solid.Size == null) return;
            if (Math.Abs(solid.Yaw) > 1e-9) throw new NotSupportedException("story ground: " + solid.Id + " is turned; the drawing has only square-on solids yet");
            double low = solid.Bottom ?? 0;
            float bottom = low <= 0.01 ? Deep : (float)low;
            float sx = (float)solid.Size[0], sz = (float)solid.Size[1];
            if (solid.Kind == "ramp")
            {
                double from = solid.From ?? 0, to = solid.To ?? 0;
                double x0 = solid.At[0] - solid.Size[0] / 2, x1 = solid.At[0] + solid.Size[0] / 2, z0 = solid.At[1] - solid.Size[1] / 2, z1 = solid.At[1] + solid.Size[1] / 2;
                Vector3 a = At(x0, from, z0), b = At(x1, to, z0), c = At(x1, to, z1), d = At(x0, from, z1);
                Vector3 al = At(x0, bottom, z0), bl = At(x1, bottom, z0), cl = At(x1, bottom, z1), dl = At(x0, bottom, z1);
                _kit.Face("earth", a, b, c, d, Vector3.up);
                _kit.Face("cliff", al, bl, b, a, At(0, 0, -1));
                _kit.Face("cliff", dl, cl, c, d, At(0, 0, 1));
                _kit.Face("cliff", al, dl, d, a, Vector3.left);
                _kit.Face("cliff", bl, cl, c, b, Vector3.right);
                return;
            }
            if (solid.Top == null) return;
            float top = (float)solid.Top.Value;
            if (top - bottom < 0.01f) return;
            bool wall = solid.Kind == "wall";
            // (the living rock: what stands on the world's floor and is broad; the built: walls, steps, floors)
            bool rock = !wall && low <= 0.01 && sx >= 8f && sz >= 8f;
            string surface = wall ? "dun-rubble" : rock ? "cliff" : "dunstone";
            Vector3 foot = At(solid.At[0], bottom, solid.At[1]);
            if (solid.Id == "hill")
            {
                // (the moor's turf over its rock)
                _kit.Box("cliff", foot, new Vector3(sx, top - 0.06f - bottom, sz), 0f);
                _kit.Box("turf", At(solid.At[0], top - 0.06, solid.At[1]), new Vector3(sx, 0.06f, sz), 0f);
                return;
            }
            _kit.Box(surface, foot, new Vector3(sx, top - bottom, sz), 0f);
        }

        // What is only seen: the dark masses beyond the walked ground, and the lit windows in them.
        private void Seen(DataNode seen)
        {
            if (seen.Has("blocks"))
                foreach (DataNode block in seen["blocks"].Items)
                {
                    double[] at = StoryPlace.Numbers(block["at"]), size = StoryPlace.Numbers(block["size"]);
                    double bottom = block["bottom"].Number(), top = block["top"].Number();
                    _kit.Box("dun-rubble", At(at[0], bottom, at[1]), new Vector3((float)size[0], (float)(top - bottom), (float)size[1]), 0f);
                }
            if (!seen.Has("windows")) return;
            foreach (DataNode window in seen["windows"].Items)
            {
                double[] at = StoryPlace.Numbers(window["at"]), y = StoryPlace.Numbers(window["y"]);
                double wide = window["width"].Number(), facing = window["facing"].Number();
                // (a pane just proud of its wall, glowing as a lamp behind glass does: the one light everybody looks at)
                bool alongZ = Math.Abs(Math.Cos(facing)) > 0.5;
                _kit.Box("shoji", At(at[0], y[0], at[1]), new Vector3(alongZ ? 0.12f : (float)wide, (float)(y[1] - y[0]), alongZ ? (float)wide : 0.12f), 0f);
                var glow = new GameObject("story window light") { hideFlags = HideFlags.DontSave };
                glow.transform.SetParent(transform, false);
                glow.transform.localPosition = At(at[0] + 1.2 * Math.Cos(facing), (y[0] + y[1]) / 2, at[1] + 1.2 * Math.Sin(facing));
                Light light = glow.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.78f, 0.46f);
                light.range = 9f;
                light.intensity = 3f;
                light.shadows = LightShadows.None;
            }
        }

        // The ground's height under a point, as the solids have it (the highest top there).
        private double FloorAt(double x, double z)
        {
            double high = 0;
            foreach (SectionTerrain solid in _place.Ground)
            {
                if (solid.At == null || solid.Size == null || solid.Kind == "wall") continue;
                if (Math.Abs(x - solid.At[0]) > solid.Size[0] / 2 || Math.Abs(z - solid.At[1]) > solid.Size[1] / 2) continue;
                double top = solid.Kind == "ramp"
                    ? (solid.From ?? 0) + ((solid.To ?? 0) - (solid.From ?? 0)) * (x - (solid.At[0] - solid.Size[0] / 2)) / solid.Size[0]
                    : solid.Top ?? 0;
                // (a room's upper floors are not the ground a lamp of the yard stands on)
                if ((solid.Bottom ?? 0) > 0.01 && top > high + 2.6 && high > 0) continue;
                high = Math.Max(high, top);
            }
            return high;
        }

        // A light of the place: a lantern on its post where men stand, a fire where one is rested at; the light itself where the data has it.
        private TownMesh _iron;

        /// <summary>A coal bed's light on what is near it, at its full glow (seen 12-25: at 4 the soot round it stayed black).</summary>
        public static float EmberLight = 26f;
        /// <summary>The width of the squares a story's houses are laid by, metres (a house and its yard).</summary>
        public const double HouseCell = 9;

        private void Lamp(StoryLight lamp, int index)
        {
            double floor = lamp.Y ?? FloorAt(lamp.At[0], lamp.At[1] + 0.0);
            // (an ember, a hung lantern, a candle indoors: no post and no lamp of this drawing's, the light alone; the place's own dress shows it)
            if (lamp.Show == "brazier")
            {
                // (an iron basket of fire on three legs, knee high: the torches' own flame in it, its light low and warm)
                double bx = lamp.At[0], bz = lamp.At[1];
                _iron ??= new TownMesh();
                ScotsKit.Brazier(_iron, Hacs.Sim.SimSpace.Z, new ScotsStyle(), bx, floor, bz, true);
                _fires.Add(At(bx, floor + 0.78, bz));
                _fireSizes.Add(0.9f);
                _fireColumns.Add(0f);
                var basket = new GameObject("story light " + index + " brazier") { hideFlags = HideFlags.DontSave };
                basket.transform.SetParent(transform, false);
                basket.transform.localPosition = At(bx, floor + 1.15, bz);
                Light fireLight = basket.AddComponent<Light>();
                fireLight.type = LightType.Point;
                fireLight.color = new Color(1f, 0.55f, 0.24f);
                fireLight.range = (float)lamp.Reach * 1.25f;
                fireLight.intensity = 5f * (float)lamp.Lit;
                fireLight.shadows = LightShadows.Soft;
                _flames.Add(fireLight);
                _bright.Add(fireLight.intensity);
                return;
            }
            if (lamp.Show == "cresset")
            {
                // (an iron cup on a bracket at head height, its fire burnt low: a small flame and a short warm light, with shadows, so what stands by it has a shape)
                double cx = lamp.At[0], cz = lamp.At[1];
                // (the kit's own cresset, hung from the wall the light's "facing" looks out of: pi, a wall east of it, where the data says nothing)
                _iron ??= new TownMesh();
                ScotsKit.Cresset(_iron, Hacs.Sim.SimSpace.Z, new ScotsStyle(), cx + 0.42, floor + 1.9, cz, Math.PI, true);
                _fires.Add(At(cx, floor + 2.05, cz));
                _fireSizes.Add(0.3f);
                _fireColumns.Add(0f);
                var cup = new GameObject("story light " + index + " cresset") { hideFlags = HideFlags.DontSave };
                cup.transform.SetParent(transform, false);
                cup.transform.localPosition = At(cx - 0.3, floor + 2.1, cz);
                Light low = cup.AddComponent<Light>();
                low.type = LightType.Point;
                low.color = new Color(1f, 0.5f, 0.2f);
                low.range = (float)lamp.Reach * 1.6f;
                low.intensity = 6f * (float)lamp.Lit;
                low.shadows = LightShadows.Soft;
                _flames.Add(low);
                _bright.Add(low.intensity);
                return;
            }
            if (lamp.Show != null && lamp.Show != "watchfire")
            {
                var bare = new GameObject("story light " + index + " " + lamp.Show) { hideFlags = HideFlags.DontSave };
                bare.transform.SetParent(transform, false);
                bare.transform.localPosition = At(lamp.At[0], lamp.Show == "ember" ? Math.Max(0.25, floor - 0.35) : floor + 1.6, lamp.At[1]);
                Light glow = bare.AddComponent<Light>();
                glow.type = LightType.Point;
                // (sea: the night's light come in off the water, cold and still)
                glow.color = lamp.Show == "ember" ? new Color(1f, 0.36f, 0.12f) : lamp.Show == "sea" ? new Color(0.35f, 0.75f, 0.65f) : new Color(1f, 0.8f, 0.5f);
                glow.range = (float)lamp.Reach * (lamp.Show == "ember" ? 1.1f : 1f);
                glow.intensity = (lamp.Show == "ember" ? EmberLight : 4f) * (float)lamp.Lit;
                glow.shadows = LightShadows.None;
                // (coals breathe, they do not flicker)
                if (lamp.Show == "ember" && _airs.Count > 0) { PlaceEmbers.Add(glow, index); return; }
                if (lamp.Show == "sea") return;
                _flames.Add(glow);
                _bright.Add(glow.intensity);
                return;
            }
            bool fire = lamp.Show == "watchfire" || _place.Spots.Exists(s => s.Kind == "rest" && Math.Abs(s.At[0] - lamp.At[0]) < 0.5 && Math.Abs(s.At[1] - lamp.At[1]) < 0.5);
            float high = fire ? 0.5f : 2.3f;
            // (the lantern's post a little aside of the way, so nobody walks through it; the light itself where the data has it)
            double x = lamp.At[0], z = lamp.At[1] + (fire ? 0 : 1.8);
            if (fire)
            {
                // (the kit's camp fire: a ring of stones, half-burnt logs, embers)
                var hearth = new TownMesh();
                ScotsKit.CampFire(hearth, Hacs.Sim.SimSpace.Z, new ScotsStyle(), x, floor, z, true);
                _kit.Lay("story fire " + index, hearth);
                _fires.Add(At(x, floor + 0.1, z));
                _fireSizes.Add(1.6f);
                _fireColumns.Add(0f);
            }
            else
            {
                _kit.Box("darkwood", At(x, floor, z), new Vector3(0.09f, high - 0.1f, 0.09f), 0f);
                _kit.Box("shoji", At(x, floor + high - 0.12, z), new Vector3(0.2f, 0.26f, 0.2f), 0f);
            }
            var go = new GameObject("story light " + index) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            go.transform.localPosition = At(lamp.At[0], floor + high + 0.25, lamp.At[1] + (fire ? 0 : 1.2));
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = fire ? new Color(1f, 0.62f, 0.3f) : new Color(1f, 0.8f, 0.5f);
            // (as far as the watch's eyes have it lit, and a little past: the edge of the light is the edge of being seen)
            light.range = (float)lamp.Reach * 1.25f;
            light.intensity = 5f * (float)lamp.Lit;
            light.shadows = index < 2 ? LightShadows.Soft : LightShadows.None;
            _flames.Add(light);
            _bright.Add(light.intensity);
        }

        // the heads of the torches carried now, and whether any burned the frame before
        private readonly List<Vector3> _heads = new List<Vector3>();
        private bool _burned;
        /// <summary>A carried torch's light at its mean (seen 12-25 at the planted torches' 9: the snow under it blown out to a white disc at the night's exposure, 1.25; this is reckoned so that the snow there stays warm and a floor 6 m off still shows. Not yet seen).</summary>
        public static float TorchLight = 3.3f;
        /// <summary>The least a carried torch's light reaches on the screen, metres: from a dark room one sees where its bearer walks by the light on walls and snow before one sees him (lead, 12-25).</summary>
        public static float TorchReach = 6f;
        /// <summary>How many of the carried lights cast shadows, the nearest the camera first: each is six views of every man near it.</summary>
        public static int CarriedShadows = 2;

        // (seen 12-25: a torch-bearer's hands drawn empty, his light there and no flame, where every frame read offline has torch and sword in place: what is drawn, said in the log)
        private float _saidTorches = -99f;
        private void SayTorches()
        {
            if (_heads.Count == 0 || Time.unscaledTime - _saidTorches < 20f || Camera.main == null) return;
            _saidTorches = Time.unscaledTime;
            Vector3 eye = Camera.main.transform.position, near = _heads[0];
            foreach (Vector3 head in _heads) if ((head - eye).sqrMagnitude < (near - eye).sqrMagnitude) near = head;
            Hacs.Viewer.Showcase.Fx.FireFx fire = _director != null ? _director.Fire : null;
            var viewer = FindAnyObjectByType<Hacs.Viewer.BattleViewer>();
            Debug.Log("[story] torches carried " + _heads.Count + ", the nearest " + (near - eye).magnitude.ToString("F1") + " m from the camera at " + near + "; fire " + (fire == null ? "NONE" : (fire.On ? "on" : "OFF") + ", particles " + fire.Alive)
                + "; figures drawn " + (viewer != null && viewer.Figures != null ? viewer.Figures.Instances + " in " + viewer.Figures.Calls + " calls" : "NONE") + "; parts " + (Hacs.Viewer.DrawParts.Kit ? "with" : "WITHOUT") + " weapons");
        }

        private void ShadowNearest(int carried)
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            Vector3 eye = camera.transform.position;
            for (int i = 0; i < carried; i++)
            {
                float far = (_lanterns[i].transform.position - eye).sqrMagnitude;
                int nearer = 0;
                for (int k = 0; k < carried; k++)
                {
                    float other = (_lanterns[k].transform.position - eye).sqrMagnitude;
                    if (other < far || other == far && k < i) nearer++;
                }
                LightShadows cast = nearer < CarriedShadows ? LightShadows.Soft : LightShadows.None;
                if (_lanterns[i].shadows != cast) _lanterns[i].shadows = cast;
            }
        }

        private const float CountEvery = 30f;
        private float _counted;

        private void Update()
        {
            if (_airs.Count > 0 || _fires.Count > 0)
            {
                if (_director == null) _director = FindAnyObjectByType<Hacs.Viewer.Showcase.ShowcaseDirector>();
                Hacs.Viewer.Showcase.Fx.FireFx stood = _director != null ? _director.Fire : null;
                // (the story's smoke and fires are stood among the place's own, which the director takes away whenever the place's dressing is another: on its first
                // frame too, a frame after the banks were first stood here, and they were in no still. So: stood again whenever the place's have been cleared, or
                // the fire itself is a new one)
                if (stood != null && (!ReferenceEquals(stood, _stoodOn) || stood.Cleared != _stoodAt))
                {
                    int banks = 0;
                    foreach (DataNode air in _airs) banks += GiwaNight.Air(stood, air, (x, y, z) => { double[] g = StorySpace.Ground(x, z); return At(g[0], y, g[1]); });
                    for (int i = 0; i < _fires.Count; i++) stood.AddPlace(_fires[i], _fireSizes[i], _fireColumns[i], _fireColumns[i] > 0f ? ChimneySmokeColour : new Color(0.08f, 0.08f, 0.08f));
                    _stoodOn = stood; _stoodAt = stood.Cleared;
                    Debug.Log("[story] the air stood: " + banks + " banks and threads of smoke, " + _fires.Count + " fires (the place's cleared " + stood.Cleared + " times)");
                }
            }
            _counted += Time.unscaledDeltaTime;
            if (_counted >= CountEvery)
            {
                _counted = 0f;
                string steps = StoryHost.StepsLine();
                if (steps != null) Debug.Log(steps);
            }
            // the doors as the story has them: drawn where shut
            StoryView view = StoryHost.Wire.Current;
            if (view != null && view.Story == Story && view.Open != null)
                foreach (KeyValuePair<string, PlaceKit.Piece> door in _doors)
                {
                    bool shut = Array.IndexOf(view.Open, door.Key) < 0;
                    foreach (Renderer renderer in door.Value.Renderers) if (renderer != null && renderer.enabled != shut) renderer.enabled = shut;
                }
            // the watch's lanterns and torches, where the men carry them now
            _heads.Clear();
            int carried = view != null && view.Story == Story && view.Lanterns != null ? view.Lanterns.Length : 0;
            for (int i = 0; i < Mathf.Max(carried, _lanterns.Count); i++)
            {
                if (i >= _lanterns.Count)
                {
                    var go = new GameObject("story lantern " + i) { hideFlags = HideFlags.DontSave };
                    go.transform.SetParent(transform, false);
                    Light lantern = go.AddComponent<Light>();
                    lantern.type = LightType.Point;
                    lantern.color = new Color(1f, 0.78f, 0.46f);
                    lantern.shadows = LightShadows.Soft;
                    _lanterns.Add(lantern);
                }
                _lanterns[i].enabled = i < carried;
                if (i >= carried) continue;
                double[] l = view.Lanterns[i];
                bool torch = l.Length > 5 && l[5] > 0.5;
                Vector3 at = At(l[0], l[1], l[2]);
                if (torch) _heads.Add(transform.TransformPoint(at));
                // (a torch's light is its flame's, a hand over the burning head)
                _lanterns[i].transform.localPosition = torch ? at + new Vector3(0f, 0.12f, 0f) : at;
                // (the light ends where the watch's eyes have it end: a torch of 6.5 m shows a floor at 6 and none at 8)
                _lanterns[i].range = torch ? Mathf.Max((float)l[3] * 1.25f, TorchReach) : (float)l[3] * 1.25f;
                _lanterns[i].color = torch ? new Color(1f, 0.5f, 0.17f) : new Color(1f, 0.78f, 0.46f);
                _lanterns[i].intensity = torch ? TorchLight * (float)l[4] * Hacs.Viewer.Showcase.Fx.FireRules.Flicker(Time.time, i)
                    : 5f * (float)l[4] * (0.9f + 0.1f * Mathf.PerlinNoise(Time.time * 2.3f, i * 5.1f));
            }
            ShadowNearest(carried);
            if (_heads.Count > 0 || _burned)
            {
                if (_director == null) _director = FindAnyObjectByType<Hacs.Viewer.Showcase.ShowcaseDirector>();
                _director?.Fire?.Carry(_heads);
                SayTorches();
                _burned = _heads.Count > 0;
            }
            // flames are never still
            float t = Time.time;
            for (int i = 0; i < _flames.Count; i++)
                if (_flames[i] != null) _flames[i].intensity = _bright[i] * (0.86f + 0.1f * Mathf.PerlinNoise(t * 3.1f, i * 7.3f) + 0.06f * Mathf.PerlinNoise(t * 11f, i * 3.7f));
        }

        private void OnDestroy()
        {
            Hacs.Viewer.Showcase.Fx.ImpactFx.KeepsMarks = null;
            _kit?.Dispose();
            _crag?.Dispose();
            PlaceSea.StoryRocks = null;
            foreach (ScotsMoor moor in _moors) moor.Dispose();
            _moors.Clear();
            foreach (ScotsMoorTerrain ground in _moorGrounds) ground.Dispose();
            _moorGrounds.Clear();
        }
    }
}
