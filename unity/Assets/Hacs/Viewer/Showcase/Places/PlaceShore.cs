using System;
using Hacs.Viewer.Showcase.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// Water against rock and shore, for every coast (<see cref="PlaceSea"/> stands one beside its sheet): the swash running up and draining off, its foam
    /// line and the lace behind it, the film that mirrors for a few seconds on what the water has just left, and rock and sand dark as far as the last
    /// waves reached, drying from the top (<see cref="ShoreRules"/>). Drawn as one slab about the eye over whatever is there (Shore.shader reads the
    /// frame's depth: terrain, cliff, wall, hull and pier alike, no surface's own shader is told), so it costs the pixels of the shore band near the eye
    /// and nothing where there is no sea. Still water has none; the simulation is not touched.
    /// </summary>
    public sealed class PlaceShore : IDisposable
    {
        /// <summary>Off: no swash, no wet line (the sea's own lace stays).</summary>
        public static bool On = true;
        /// <summary>How far from the eye it is drawn (m); how dark wet sand and wet rock are (the share of their light lost; sand loses little, rock half: the notes); the run-up times this (a knob).</summary>
        public static float Far = 220f, DarkSand = 0.22f, DarkRock = 0.5f, Gain = 1f;
        /// <summary>How much of a mirror the water's film is on a rock coast (sand: 1). By eye.</summary>
        public static float MirrorRock = 0.4f;

        private static readonly int ShoreId = Shader.PropertyToID("_Shore"), Shore2Id = Shader.PropertyToID("_Shore2"), Shore3Id = Shader.PropertyToID("_Shore3"), WayId = Shader.PropertyToID("_ShoreWay"), FoamId = Shader.PropertyToID("_ShoreFoam");

        private GameObject _root;
        private Material _material;
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private readonly bool _sand;
        private float _mark = float.NegativeInfinity;

        /// <summary>The swell's clock (periods gone by) now and a frame ago, the run-up (m) and the still water's level now: what strikes the rocks reads these.</summary>
        public float Clock { get; private set; }
        public float Before { get; private set; }
        public float RunUp { get; private set; }
        public float Level { get; private set; }

        private PlaceShore(bool sand) { _sand = sand; }

        /// <summary>A shore under <paramref name="parent"/> (the sea's own object), or null where its shader is not there.</summary>
        public static PlaceShore Stand(Transform parent, bool sand, Color foam)
        {
            Shader shader = PlaceSea.Surface("Hacs/Showcase/Shore");
            if (shader == null) { Debug.LogWarning("[places] the shore has no shader: no swash, no wet line"); return null; }
            var shore = new PlaceShore(sand);
            shore._material = new Material(shader) { hideFlags = HideFlags.DontSave, name = "Place shore" };
            shore._material.SetColor(FoamId, foam.gamma);
            // a box, seen from inside: its far faces are drawn wherever it stands before the eye
            var points = new Vector3[8];
            for (int k = 0; k < 8; k++) points[k] = new Vector3((k & 1) - 0.5f, ((k >> 1) & 1) - 0.5f, ((k >> 2) & 1) - 0.5f);
            int[] triangles = { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
            shore._mesh = new Mesh { name = "Place shore", hideFlags = HideFlags.DontSave, vertices = points, triangles = triangles };
            shore._mesh.RecalculateBounds();
            shore._root = new GameObject("Place shore") { hideFlags = HideFlags.DontSave };
            shore._root.transform.SetParent(parent, false);
            shore._root.AddComponent<MeshFilter>().sharedMesh = shore._mesh;
            shore._renderer = shore._root.AddComponent<MeshRenderer>();
            shore._renderer.sharedMaterial = shore._material;
            shore._renderer.shadowCastingMode = ShadowCastingMode.Off;
            shore._renderer.receiveShadows = false;
            shore._renderer.lightProbeUsage = LightProbeUsage.Off;
            shore._renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            return shore;
        }

        /// <summary>A frame: the still water at <paramref name="level"/> (the world's y), the sea's wind (0 calm .. 1 storm), the rain falling (0..1), the time gone (s), the eye.</summary>
        public void Drive(float level, float wind, float rain, float seconds, Vector3 eye)
        {
            if (_root == null) return;
            _renderer.enabled = On;
            float period = ShoreRules.Period(wind);
            Before = Clock;
            Clock += seconds / period;
            // (the clock kept small: its sines in the shader lose their fineness past a few thousand periods)
            if (Clock > 4096f) { Clock -= 4096f; Before -= 4096f; }
            RunUp = ShoreRules.RunUp(wind, _sand) * Gain;
            Level = level;
            _mark = float.IsNegativeInfinity(_mark) ? level + RunUp + 0.25f : ShoreRules.Mark(_mark, level, RunUp, seconds, ShoreRules.DrySeconds(wind, rain));
            if (!On) return;
            // the slab: about the eye, from under the water to above the wet line and what the spray keeps damp over it
            float damp = 0.3f + 1.2f * wind, low = level - 0.6f, high = _mark + damp + 0.4f;
            Transform t = _root.transform;
            t.position = new Vector3(eye.x, (low + high) * 0.5f, eye.z);
            t.rotation = Quaternion.identity;
            Vector3 parent = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(2f * Far / Mathf.Max(parent.x, 1e-3f), (high - low) / Mathf.Max(parent.y, 1e-3f), 2f * Far / Mathf.Max(parent.z, 1e-3f));
            _material.SetVector(ShoreId, new Vector4(level, RunUp, Clock, period));
            _material.SetVector(Shore2Id, new Vector4(_mark, wind, damp, Far));
            _material.SetVector(Shore3Id, new Vector4(DarkSand, DarkRock, rain, _sand ? 1f : MirrorRock));
            _material.SetVector(WayId, new Vector4(PlaceSea.WayX, PlaceSea.WayZ, 0f, 0f));
        }

        public void Dispose()
        {
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
            if (_mesh != null) UnityEngine.Object.DestroyImmediate(_mesh);
            if (_material != null) UnityEngine.Object.DestroyImmediate(_material);
            _root = null; _mesh = null; _material = null; _renderer = null;
        }
    }
}
