using System;
using System.Collections.Generic;
using Hacs.Viewer.Land;
using UnityEngine;

namespace Hacs.Viewer.Env.Plants
{
    /// <summary>
    /// The open air's land and plants of a place standing (index.js envFillSteps, slice L3): the footprints read off the place as built, the fought ground and the height (L2's code), the
    /// trees and rocks planted for the day's sun, the near map made with their shadows (L2's <see cref="LandView"/>, which binds uEnvMap and uEnvCover: L2's phase 2 owns that call),
    /// the skyline, and the instanced grass, crowns, trunks and rocks (<see cref="PlantField"/>). Built when a fight is loaded, never in a frame (a few seconds). The land is drawn by
    /// LandView's own mesh until L2 wires its phase 2 (then <see cref="Land"/> may be replaced by theirs and the near map read through EnvGlobals).
    /// </summary>
    public sealed class PlantScene : IDisposable
    {
        public PlantField Field { get; private set; }
        public LandView Land { get; private set; }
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
        public static PlantScene Build(PlaceSpec spec, double[] sun, Shader landShader, Transform parent)
        {
            if (spec == null || !Has(spec.Place)) return null;
            var scene = new PlantScene();
            scene.Make(spec, sun, landShader, parent);
            return scene;
        }

        private void Make(PlaceSpec spec, double[] sun, Shader landShader, Transform parent)
        {
            PlantPlace place = PlantTables.Place(spec.Place);
            LandPlace landPlace = LandPlaces.Find(spec.Place);
            LieArena arena = LieArena.Of(spec.HalfX, spec.HalfZ);
            // (index.js envFillSteps: the level ground is the scenery's own, and never less than the floor fought on.)
            double keepX = Math.Max(double.IsNaN(landPlace.KeepX) ? 0 : landPlace.KeepX, arena.HalfX + 2);
            double keepZ = Math.Max(double.IsNaN(landPlace.KeepZ) ? 0 : landPlace.KeepZ, arena.HalfZ + 2);
            var height = new HeightField(landPlace, keepX, keepZ, EnvLie.Of(landPlace, arena));
            List<Footprint> prints = FootprintsOf(spec);

            Trees = Planting.PlantTrees(place, height, sun, keepX, keepZ, prints);
            Rocks = Planting.PlantRocks(place, height, sun, keepX, keepZ, prints);
            var shadows = new List<NearShadow>();
            foreach (MapShadow s in Planting.TreeShadows(Trees, sun)) shadows.Add(Near(s));
            foreach (MapShadow s in Planting.RockShadows(Rocks, sun)) shadows.Add(Near(s));
            var footprints = new NearFootprint[prints.Count];
            for (int i = 0; i < footprints.Length; i++) footprints[i] = new NearFootprint { X = prints[i].X, Z = prints[i].Z, HalfX = prints[i].HalfX, HalfZ = prints[i].HalfZ };

            Land = new LandView(spec.Place, arena, landShader, parent, sun, shadows.ToArray(), footprints);
            byte[] skyline = Planting.BuildSkyline(Trees, prints);
            _skyline = new Texture2D(PlantTables.Skyline, 1, TextureFormat.RGBA32, false, true) { name = "uEnvSkyline", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            _skyline.SetPixelData(skyline, 0);
            _skyline.Apply(false, false);
            Shader.SetGlobalTexture("uEnvSkyline", _skyline);

            List<TreeBand> bands = PlantBuild.BuildTrees(place, Trees);
            RockMesh rockMesh = PlantBuild.BuildRocks(place, Rocks, height);
            GrassRing[] grass = PlantBuild.BuildGrass(place);
            Field = new PlantField();
            Field.Load(place, bands, rockMesh, grass, null);
        }

        private static NearShadow Near(MapShadow s) => new NearShadow
        {
            Band = !s.Round, X = s.X, Z = s.Z,
            Radius = s.Radius, Depth = s.Depth, SunX = s.SunX, SunZ = s.SunZ, Stretch = s.Stretch,
            HasOver = s.HasOver, OverX = s.OverX, OverZ = s.OverZ, OverRadius = s.OverRadius,
            ToX = s.ToX, ToZ = s.ToZ, Half = s.Half, Tall = s.Tall,
        };

        /// <summary>The ground's height (m) where the JS's (x, z) is (what the land stands at).</summary>
        public double GroundAt(double x, double z) => Land != null ? Land.GroundAt(x, z) : 0;

        /// <summary>Queue the plants for this frame (once a frame, after the air's frame state is set).</summary>
        public void Draw() => Field?.Draw();

        public void Dispose()
        {
            Field?.Dispose();
            Field = null;
            Land?.Dispose();
            Land = null;
            if (_skyline != null) UnityEngine.Object.DestroyImmediate(_skyline);
            _skyline = null;
        }
    }
}
