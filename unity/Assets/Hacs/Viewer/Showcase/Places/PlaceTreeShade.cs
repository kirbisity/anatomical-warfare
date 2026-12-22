using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (live4) The landscape trees' shadows on the land beyond the sun's shadow maps (Hacs/Showcase/TreeShade): from the wide views the trees stood on the slopes with
    /// no shadow under them (the maps reach a few hundred metres at most), where the page's and the owner's reference lay a long dark shadow from each tree away from
    /// the low sun. A soft ellipse a tree, the crown's shadow: its middle the crown's height over the tangent of the sun's elevation away from the sun, as wide as the
    /// crown and drawn out by the sun's slant, laid on the land on a small grid that follows the ground. Built the first time a camera draws with a sun, and again when
    /// the sun turns. Each is multiplied over the land as strong as the real shadow has faded there and as the sun falls there (the clouds' cookie).
    /// </summary>
    internal sealed class PlaceTreeShade : IDisposable
    {
        /// <summary>Shadows laid at all; their strength; the grid's points across and along; the farthest tree that lays one (m from the middle).</summary>
        public static bool On = true;
        public static float Strength = 0.85f, Reach = 2000f;
        public static int Across = 7, Along = 9;
        /// <summary>The most the shadow is drawn out (times the crown's radius), and its middle's farthest from the trunk (times the tree's height).</summary>
        public static float Longest = 3.2f, Farthest = 3f;
        /// <summary>Drawn inside the shadow maps' reach too (a test of where they lie).</summary>
        public static float Always;
        /// <summary>(live7) The dark soil and litter under a tree (its contact with the ground, drawn whatever the sun does, near and far): its radius times the tree's
        /// height, its strength, and the farthest tree (m) that has one.</summary>
        public static float Contact = 0.26f, ContactStrength = 0.65f, ContactReach = 600f;
        /// <summary>(live7) How far over the ground (m) the contact lies: over the short grass's blades, so it darkens them as well as the soil.</summary>
        public static float ContactLift = 0.35f;

        private struct Tree { public Vector3 Foot; public float Height, Radius, CrownAt; }

        private readonly List<Tree> _trees = new List<Tree>();
        private readonly Func<double, double, double> _height;
        private Mesh _mesh;
        private Material _material;
        private Vector3 _sunBuilt;

        public PlaceTreeShade(Func<double, double, double> height) => _height = height;

        public void Add(Vector3 foot, float height, float radius, float crownAt)
        {
            if (new Vector2(foot.x, foot.z).magnitude > Reach) return;
            _trees.Add(new Tree { Foot = foot, Height = height, Radius = radius, CrownAt = crownAt });
        }

        public void Draw(Camera camera)
        {
            if (!On || _trees.Count == 0) return;
            Light sun = Sun();
            if (sun == null) return;
            Vector3 toSun = -sun.transform.forward;
            if (toSun.y < 0.05f) return;
            if (_mesh == null || Vector3.Dot(toSun, _sunBuilt) < 0.9995f) Build(toSun);
            if (_material == null)
            {
                Shader shader = Shader.Find("Hacs/Showcase/TreeShade");
                if (shader == null) return;
                _material = new Material(shader) { hideFlags = HideFlags.DontSave, name = "tree shade" };
            }
            _material.SetFloat("_Always", Always);
            Graphics.DrawMesh(_mesh, Matrix4x4.identity, _material, 0, camera, 0, null, ShadowCastingMode.Off, false);
        }

        private Light _sun;

        // the scene's sun: RenderSettings' if set, else the brightest directional light on
        private Light Sun()
        {
            if (RenderSettings.sun != null && RenderSettings.sun.isActiveAndEnabled) return RenderSettings.sun;
            if (_sun != null && _sun.isActiveAndEnabled) return _sun;
            _sun = null;
            foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.isActiveAndEnabled && (_sun == null || l.intensity > _sun.intensity)) _sun = l;
            return _sun;
        }

        private void Build(Vector3 toSun)
        {
            _sunBuilt = toSun;
            Vector2 away = -new Vector2(toSun.x, toSun.z).normalized;
            Vector2 side = new Vector2(-away.y, away.x);
            float sinE = toSun.y, tanE = toSun.y / Mathf.Max(0.05f, new Vector2(toSun.x, toSun.z).magnitude);
            var p = new List<Vector3>(_trees.Count * Across * Along);
            var c = new List<Color32>(p.Capacity);
            var tri = new List<int>(_trees.Count * (Across - 1) * (Along - 1) * 6);
            foreach (Tree t in _trees)
            {
                float r = t.Radius * 0.9f;
                float stretch = Mathf.Min(Longest, 1f / Mathf.Max(0.2f, sinE));
                float halfAlong = r * stretch, halfAcross = r;
                float mid = Mathf.Min(Farthest * t.Height, t.Height * t.CrownAt / Mathf.Max(0.05f, tanE));
                Vector2 centre = new Vector2(t.Foot.x, t.Foot.z) + away * mid;
                int first = p.Count;
                for (int j = 0; j < Along; j++)
                    for (int i = 0; i < Across; i++)
                    {
                        float u = i / (Across - 1f) * 2f - 1f, v = j / (Along - 1f) * 2f - 1f;
                        Vector2 at = centre + side * (u * halfAcross) + away * (v * halfAlong);
                        float y = (float)_height(at.x, at.y) + 0.2f;
                        float rr = u * u + v * v;
                        // (soft all over, a touch denser toward the trunk's end)
                        float k = Mathf.Pow(Mathf.Clamp01(1f - rr), 1.6f) * Mathf.Lerp(1f, 0.75f, (v + 1f) * 0.5f);
                        p.Add(new Vector3(at.x, y, at.y));
                        c.Add(new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(k * Strength) * 255f)));
                    }
                for (int j = 0; j < Along - 1; j++)
                    for (int i = 0; i < Across - 1; i++)
                    {
                        int a = first + j * Across + i, b = a + 1, d = a + Across, e = d + 1;
                        tri.Add(a); tri.Add(d); tri.Add(b); tri.Add(b); tri.Add(d); tri.Add(e);
                    }
            }
            // (live7) the contact under each near tree: a round soft patch about the trunk, its colour's red 0 (the shader's flag: drawn always, in the soil's colour)
            foreach (Tree t in _trees)
            {
                if (Contact <= 0f || new Vector2(t.Foot.x, t.Foot.z).magnitude > ContactReach) continue;
                float r = Mathf.Max(0.8f, t.Height * Contact);
                int first = p.Count;
                const int n = 7;
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        float u = i / (n - 1f) * 2f - 1f, v = j / (n - 1f) * 2f - 1f;
                        var at = new Vector2(t.Foot.x + u * r, t.Foot.z + v * r);
                        float y = (float)_height(at.x, at.y) + ContactLift;
                        float k = Mathf.Pow(Mathf.Clamp01(1f - (u * u + v * v)), 1.3f);
                        p.Add(new Vector3(at.x, y, at.y));
                        c.Add(new Color32(0, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(k * ContactStrength) * 255f)));
                    }
                for (int j = 0; j < n - 1; j++)
                    for (int i = 0; i < n - 1; i++)
                    {
                        int a = first + j * n + i, b = a + 1, d = a + n, e = d + 1;
                        tri.Add(a); tri.Add(d); tri.Add(b); tri.Add(b); tri.Add(d); tri.Add(e);
                    }
            }
            if (_mesh == null) _mesh = new Mesh { name = "tree shades", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            _mesh.Clear();
            _mesh.SetVertices(p);
            _mesh.SetColors(c);
            _mesh.SetTriangles(tri, 0, true);
            _mesh.RecalculateBounds();
        }

        public void Dispose()
        {
            if (_mesh != null) UnityEngine.Object.DestroyImmediate(_mesh);
            if (_material != null) UnityEngine.Object.DestroyImmediate(_material);
            _mesh = null; _material = null;
            _trees.Clear();
        }
    }
}
