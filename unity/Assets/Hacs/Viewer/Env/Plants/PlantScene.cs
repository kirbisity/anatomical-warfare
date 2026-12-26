using System;
using System.Collections.Generic;
using Hacs.Viewer.Land;
using UnityEngine;

namespace Hacs.Viewer.Env.Plants
{
    /// <summary>
    /// The open air's plants of a place standing (index.js envFillSteps, slice L3): the footprints read off the place as built, the fought ground and the height (L2's code), the
    /// trees and rocks planted for the day's sun, the shadows and footprints the near map is made with (handed to the place's one <see cref="LandView"/> when it is made: the page's order,
    /// planting before the near map), the skyline, and the instanced grass, crowns, trunks and rocks (<see cref="PlantField"/>). Built when a fight is loaded, never in a frame. It makes
    /// no land of its own: the place's land (L2's) is drawn and its near map shared through EnvGlobals.
    /// </summary>
    public sealed class PlantScene : IDisposable
    {
        public PlantField Field { get; private set; }
        /// <summary>What the trees and rocks cast over the ground and what stands on it: the near map's standing (the LandView ctor or SetStanding).</summary>
        public NearShadow[] Shadows { get; private set; }
        public NearFootprint[] Footprints { get; private set; }
        private HeightField _height;
        public List<PlantedTree> Trees { get; private set; }
        public List<PlantedRock> Rocks { get; private set; }
        private Texture2D _skyline;

        /// <summary>The places this makes plants for (the open places that draw no land of their own: the field and Sarhu).</summary>
        public static bool Has(string place) => place != null && LandPlaces.Find(place) != null && Array.Exists(PlantTables.Places, p => p.Name == place);

        /// <summary>
        /// What stands on the ground of a place and is kept (index.js envFootprints): here the field's rail, a post a footprint (a post is a box of ~0.1 m, 0.9 m high); the places
        /// the viewer draws have nothing else that stands (the page reads boxes off the built meshes; the rail's sticks are above the half metre, the lowest one is not a footprint a tree can stand on).
        /// </summary>
        public static List<Footprint> FootprintsOf(PlaceSpec spec)
        {
            var prints = new List<Footprint>();
            if (spec == null || !spec.HasRail) return prints;
            PlaceGeometry.Rail(spec.HalfX, spec.HalfZ, out RailPost[] posts, out RailStick[] sticks);
            foreach (RailPost post in posts) prints.Add(new Footprint { X = post.X, Z = post.Z, HalfX = 0.1, HalfZ = 0.1, Top = 0.9 });
            return prints;
        }

        /// <summary>The scene of <paramref name="spec"/>'s place for the day's <paramref name="sun"/> (the JS's axes, EnvRig.Air.Sun); null where the place has no land and plants to make.</summary>
        public static PlantScene Build(PlaceSpec spec, double[] sun)
        {
            PlantScene scene = null;
            LoadSteps.Drain(BuildSteps(spec, sun, made => scene = made));
            return scene;
        }

        /// <summary>The same in steps (LoadSteps): the planting on a worker, its buffers here. <paramref name="made"/> is given the scene whole, or nothing.</summary>
        public static System.Collections.IEnumerator BuildSteps(PlaceSpec spec, double[] sun, Action<PlantScene> made)
        {
            if (spec == null || !Has(spec.Place)) yield break;
            var scene = new PlantScene();
            // (the lies are kept in a table made as they are asked for: this thread's)
            EnvLie.Of(LandPlaces.Find(spec.Place), LieArena.Of(spec.HalfX, spec.HalfZ));
            yield return System.Threading.Tasks.Task.Run(() => scene.Make(spec, sun));
            scene.Load();
            made(scene);
        }

        private PlantPlace _place;
        private byte[] _skylineMade;
        private List<TreeBand> _bands;
        private RockMesh _rockMesh;
        private GrassRing[] _grass;

        private void Make(PlaceSpec spec, double[] sun)
        {
            PlantPlace place = PlantTables.Place(spec.Place);
            LandPlace landPlace = LandPlaces.Find(spec.Place);
            LieArena arena = LieArena.Of(spec.HalfX, spec.HalfZ);
            // (index.js envFillSteps: the level ground is the scenery's own, and never less than the floor fought on.)
            double keepX = Math.Max(double.IsNaN(landPlace.KeepX) ? 0 : landPlace.KeepX, arena.HalfX + 2);
            double keepZ = Math.Max(double.IsNaN(landPlace.KeepZ) ? 0 : landPlace.KeepZ, arena.HalfZ + 2);
            var height = _height = new HeightField(landPlace, keepX, keepZ, EnvLie.Of(landPlace, arena));
            List<Footprint> prints = FootprintsOf(spec);

            Trees = Planting.PlantTrees(place, height, sun, keepX, keepZ, prints);
            Rocks = Planting.PlantRocks(place, height, sun, keepX, keepZ, prints);
            // (the floor's natural edges, where the web had a rail: the owner, 2026-12-18)
            NaturalEdges.Plant(spec.Place, spec.HalfX, spec.HalfZ, height, sun, Trees, Rocks);
            var shadows = new List<NearShadow>();
            foreach (MapShadow s in Planting.TreeShadows(Trees, sun)) shadows.Add(Near(s));
            foreach (MapShadow s in Planting.RockShadows(Rocks, sun)) shadows.Add(Near(s));
            var footprints = new NearFootprint[prints.Count];
            for (int i = 0; i < footprints.Length; i++) footprints[i] = new NearFootprint { X = prints[i].X, Z = prints[i].Z, HalfX = prints[i].HalfX, HalfZ = prints[i].HalfZ };
            Shadows = shadows.ToArray();
            Footprints = footprints;

            _place = place;
            _skylineMade = Planting.BuildSkyline(Trees, prints);
            _bands = PlantBuild.BuildTrees(place, Trees);
            _rockMesh = PlantBuild.BuildRocks(place, Rocks, height);
            _grass = PlantBuild.BuildGrass(place);
        }

        /// <summary>Its texture and buffers, of what <see cref="Make"/> made (the main thread).</summary>
        private void Load()
        {
            _skyline = new Texture2D(PlantTables.Skyline, 1, TextureFormat.RGBA32, false, true) { name = "uEnvSkyline", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            _skyline.SetPixelData(_skylineMade, 0);
            _skyline.Apply(false, false);
            Shader.SetGlobalTexture("uEnvSkyline", _skyline);

            Field = new PlantField();
            Field.Load(_place, _bands, _rockMesh, _grass, null);
            _skylineMade = null; _bands = null; _rockMesh = null; _grass = null;
        }

        private static NearShadow Near(MapShadow s) => new NearShadow
        {
            Band = !s.Round, X = s.X, Z = s.Z,
            Radius = s.Radius, Depth = s.Depth, SunX = s.SunX, SunZ = s.SunZ, Stretch = s.Stretch,
            HasOver = s.HasOver, OverX = s.OverX, OverZ = s.OverZ, OverRadius = s.OverRadius,
            ToX = s.ToX, ToZ = s.ToZ, Half = s.Half, Tall = s.Tall,
        };

        /// <summary>The ground's height (m) where the JS's (x, z) is (what the land stands at).</summary>
        public double GroundAt(double x, double z) => _height != null ? _height.At(x, z) : 0;

        /// <summary>Queue the plants for this frame (once a frame, after the air's frame state is set).</summary>
        public void Draw() => Field?.Draw();

        public void Dispose()
        {
            Field?.Dispose();
            Field = null;
            if (_skyline != null) UnityEngine.Object.DestroyImmediate(_skyline);
            _skyline = null;
        }
    }
}
