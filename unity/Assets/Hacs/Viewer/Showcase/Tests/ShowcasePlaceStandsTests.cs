using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>
    /// DW-STANDS: fights played one after another (Deadliest Warrior) must never keep a place's dressing into the next place. The director's stands (the ring's crowd,
    /// Sekigahara's wood and camps, the Colosseum's amphitheatre, the stage) are driven through the open's own StandPlace, whichever kept look file the places read.
    /// What needs the player (the look, the sky, the first frames) is not covered: this is the stands only.
    /// </summary>
    public sealed class ShowcasePlaceStandsTests
    {
        /// <summary>A recorded fight shown as another place: its arena's place key changed, nothing else.</summary>
        private sealed class AsPlace : IFrameSource
        {
            private readonly IFrameSource _all;
            public AsPlace(IFrameSource all, string place)
            {
                _all = all;
                var a = all.Arena;
                Arena = new ArenaInfo { HalfX = a.HalfX, HalfZ = a.HalfZ, Ring = place == "ring", GroundY = a.GroundY, Ground = a.Ground, Sky = a.Sky, Features = a.Features, Place = place };
                Key = "duel-" + place;
            }
            public string Title => _all.Title;
            public string Key { get; }
            public int FrameCount => _all.FrameCount;
            public bool Live => false;
            public int FighterCount => _all.FighterCount;
            public float FrameSeconds => _all.FrameSeconds;
            public ArenaInfo Arena { get; }
            public FighterInfo Fighter(int index) => _all.Fighter(index);
            public IReadOnlyList<WeaponInfo> Weapons => _all.Weapons;
            public IReadOnlyList<FightEvent> Events => _all.Events;
            public FrameBuffer CreateBuffer() => _all.CreateBuffer();
            public void ReadFrame(int frame, FrameBuffer into) => _all.ReadFrame(frame, into);
        }

        private static void Set(object on, string field, object value)
        {
            var f = on.GetType().GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(f, field);
            f.SetValue(on, value);
        }

        [Test]
        public void A_place_keeps_none_of_the_last_places_dressing_ring_sengoku_colosseum_ring()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Replays/duel-sengoku.bytes");
            Assert.NotNull(asset);
            IFrameSource recorded = RecordedJsFrames.FromBytes(asset.bytes);
            var root = new GameObject("dw-stands");
            try
            {
                var cam = new GameObject("cam").AddComponent<Camera>();
                cam.transform.SetParent(root.transform);
                var sun = new GameObject("sun").AddComponent<Light>();
                sun.transform.SetParent(root.transform);
                var viewer = new GameObject("viewer").AddComponent<BattleViewer>();
                viewer.transform.SetParent(root.transform);
                Set(viewer, "viewCamera", cam);
                var director = new GameObject("director").AddComponent<ShowcaseDirector>();
                director.transform.SetParent(root.transform);
                director.Configure(viewer, sun, null, null, new UnityEngine.Rendering.VolumeProfile[0], new Material[0]);
                director.Profile.Forest = true;
                director.Profile.Camps = true;

                foreach (string place in new[] { "ring", "sengoku", "colosseum", "ring" })
                {
                    Set(viewer, "_source", new AsPlace(recorded, place));
                    director.StandPlaceNow();
                    bool ring = place == "ring", sengoku = place == "sengoku", colosseum = place == "colosseum";
                    Assert.AreEqual(ring && Places.PlaceDress.Enabled, director.RingCrowd != null, place + ": the ring's crowd stands at the ring and nowhere else");
                    Assert.IsFalse(!sengoku && director.Forest != null, place + ": no wood outside Sekigahara");
                    Assert.IsFalse(!sengoku && director.Camps != null, place + ": no camps outside Sekigahara");
                    Assert.IsFalse(!colosseum && director.Colosseum != null, place + ": no amphitheatre outside the Colosseum");
                    if (director.Stage != null) Assert.AreEqual(place, director.Stage.Key, place + ": the stage is this place's");
                    if (sengoku && ShowcaseForest.Available) Assert.NotNull(director.Forest, "the wood stands at Sekigahara");
                    if (colosseum && Colosseum.ShowcaseColosseum.Available) Assert.NotNull(director.Colosseum, "the amphitheatre stands at the Colosseum");
                    // (what stands under the director is active)
                    foreach (Transform child in director.transform) Assert.IsTrue(child.gameObject.activeInHierarchy, place + ": " + child.name + " is active");
                }
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void A_rematch_at_the_colosseum_hides_the_viewers_rebuilt_floor_again()
        {
            if (!Colosseum.ShowcaseColosseum.Available) Assert.Ignore("the Colosseum's textures are not loaded here");
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Replays/duel-sengoku.bytes");
            IFrameSource recorded = RecordedJsFrames.FromBytes(asset.bytes);
            var root = new GameObject("dw-rematch");
            try
            {
                var cam = new GameObject("cam").AddComponent<Camera>();
                cam.transform.SetParent(root.transform);
                var sun = new GameObject("sun").AddComponent<Light>();
                sun.transform.SetParent(root.transform);
                var viewer = new GameObject("viewer").AddComponent<BattleViewer>();
                viewer.transform.SetParent(root.transform);
                Set(viewer, "viewCamera", cam);
                var director = new GameObject("director").AddComponent<ShowcaseDirector>();
                director.transform.SetParent(root.transform);
                director.Configure(viewer, sun, null, null, new UnityEngine.Rendering.VolumeProfile[0], new Material[0]);
                director.Profile.Forest = true;
                // (the viewer's Arena object stays; its children are destroyed and made again at every open, enabled)
                var arena = new GameObject("Arena");
                arena.transform.SetParent(viewer.transform, false);
                for (int bout = 0; bout < 3; bout++)
                {
                    for (int i = arena.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(arena.transform.GetChild(i).gameObject);
                    var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    floor.transform.SetParent(arena.transform, false);
                    // (flat and at the ground, as the viewer's own floors are, and how the director knows one)
                    floor.transform.localScale = new Vector3(30f, 0.1f, 30f);
                    floor.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                    Set(viewer, "_source", new AsPlace(recorded, "colosseum"));
                    director.StandPlaceNow();
                    Assert.NotNull(director.Colosseum, "bout " + bout + ": the amphitheatre stands");
                    // (as its first drawn frame does)
                    director.Colosseum.HideViewerArena();
                    Assert.IsFalse(floor.GetComponent<Renderer>().enabled, "bout " + bout + ": the viewer's own floor is not drawn under the amphitheatre");
                }
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
