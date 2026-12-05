using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Env.Drift
{
    /// <summary>
    /// What falls and drifts in the air of a place (slice P1, src/env/particles.js envBuildParticles / envParticlesSet / envParticlesPixel): one instanced mesh of quads a kind, each filling a box
    /// that follows the camera, drawn through Hacs/Drift. The seeds and what is wanted are <see cref="DriftSet"/>'s (golden-checked); the motion is the shader's, from the air's wind travel and time.
    /// Built when a place is lit in the open air, never in a frame.
    /// </summary>
    public sealed class EnvDrift : IDisposable
    {
        private sealed class Kind
        {
            public DriftKind Table;
            public Material Material;
            public ComputeBuffer Seeds;
            public int Count;
        }

        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, new Vector3(1e5f, 1e5f, 1e5f));
        private static readonly int Colours = Shader.PropertyToID("uColours");
        private static readonly int Drawn = Shader.PropertyToID("uDrawn");
        private readonly List<Kind> _kinds = new List<Kind>();
        private readonly Mesh _quad;

        /// <summary>The kinds in the air now (the shader names), for the captures' log and the tests.</summary>
        public IEnumerable<string> Names { get { foreach (Kind k in _kinds) yield return k.Table.Name; } }
        public int ParticleCount { get { int n = 0; foreach (Kind k in _kinds) n += k.Count; return n; } }

        public EnvDrift(Shader shader, DriftEntry[] drift, EnvWeather weather, double share = 1, int[] fallColours = null)
        {
            _quad = new Mesh { name = "DriftQuad" };
            _quad.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0), new Vector3(-1, 1, 0) };
            _quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            _quad.bounds = Everywhere;
            float[][] seeds = null;
            foreach (DriftWanted want in DriftSet.Wanted(drift, weather, share, fallColours))
            {
                seeds ??= DriftSet.Seeds();
                int index = Array.FindIndex(DriftTables.Kinds, k => k.Name == want.Kind);
                DriftKind t = DriftTables.Kinds[index];
                var buffer = new ComputeBuffer(t.Count, 4 * sizeof(float));
                buffer.SetData(seeds[index]);
                var material = new Material(shader) { name = "Drift " + t.Name, hideFlags = HideFlags.HideAndDontSave };
                bool solid = t.Style == 2;
                // (three: a solid kind is not blended at all (its opacity is not drawn), a see-through one blends over, a glowing one adds.)
                material.SetFloat("_SrcBlend", solid ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", solid ? (float)BlendMode.Zero : t.Glow ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", solid ? 1f : 0f);
                material.renderQueue = solid ? 2010 : 3000;
                material.SetVector("uStyle", new Vector4(t.Style, t.Glow ? 1 : 0, t.Lift != null ? 1 : 0, t.Low ? 0f : 0.35f));
                double[] lift = t.Lift ?? new double[] { 0, 0, 0, 0 };
                material.SetVector("uLift", new Vector4((float)lift[0], (float)lift[1], (float)lift[2], (float)lift[3]));
                double[] gusts = t.Gusts ?? new double[] { 1, 0, 0 };
                material.SetVector("uGusts", new Vector4((float)gusts[0], (float)gusts[1], (float)gusts[2], t.OfMean ? 1 : 0));
                material.SetVector("uBox", new Vector4((float)t.Box[0], (float)t.Box[1], (float)t.Box[2], 0));
                material.SetVector("uMove", new Vector4((float)t.Fall, (float)t.Ride, (float)t.Size, (float)t.Streak));
                material.SetVector(Drawn, new Vector4((float)t.Wander, (float)t.Alpha, 0.001f, t.Low ? 1 : 0));
                material.SetVector("uThrough", new Vector4((float)t.Through, (float)t.Sizes, 0, 0));
                var colours = new Vector4[4];
                for (int i = 0; i < 4; i++)
                {
                    int hex = want.Colours[Math.Min(i, want.Colours.Length - 1)];
                    colours[i] = new Vector4(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1f);
                }
                material.SetVectorArray(Colours, colours);
                material.SetFloat("uColourCount", Math.Min(4, want.Colours.Length));
                material.SetBuffer("bSeed", buffer);
                _kinds.Add(new Kind { Table = t, Material = material, Seeds = buffer, Count = want.Count });
            }
        }

        /// <summary>Once a frame, after the air's frame state is set: the pixel's size at 1 m (envParticlesPixel) and the draw.</summary>
        public void Draw(Camera camera)
        {
            float pixel = 2f * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f) / Mathf.Max(1, camera.pixelHeight);
            foreach (Kind k in _kinds)
            {
                Vector4 drawn = k.Material.GetVector(Drawn);
                drawn.z = pixel;
                k.Material.SetVector(Drawn, drawn);
                Graphics.DrawMeshInstancedProcedural(_quad, 0, k.Material, Everywhere, k.Count, null, ShadowCastingMode.Off, false);
            }
        }

        public void Dispose()
        {
            foreach (Kind k in _kinds)
            {
                k.Seeds.Release();
                UnityEngine.Object.DestroyImmediate(k.Material);
            }
            _kinds.Clear();
            if (_quad != null) UnityEngine.Object.DestroyImmediate(_quad);
        }
    }
}
