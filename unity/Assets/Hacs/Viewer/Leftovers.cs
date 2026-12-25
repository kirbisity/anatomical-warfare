using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using Object = UnityEngine.Object;

namespace Hacs.Viewer
{
    /// <summary>
    /// What battles leave behind. A scene change frees by itself every mesh, texture and material nobody holds; not those marked DontSave or HideAndDontSave, nor those a static still
    /// holds: their makers must let them go (<see cref="Lose"/>). <see cref="Log"/> counts what is there as a battle opens, so that a run of many battles shows what grows.
    /// </summary>
    public static class Leftovers
    {
        private static int _battles;
        private static Dictionary<string, int> _before;

        /// <summary>Destroy a thing made in code (at once outside play).</summary>
        public static void Lose(Object made)
        {
            if (made == null) return;
            if (Application.isPlaying) Object.Destroy(made); else Object.DestroyImmediate(made);
        }

        /// <summary>One line as a live battle opens, before it makes anything: the meshes, textures, render textures and materials there are, the memory, and the names more of which are there than at the
        /// last battle's opening.</summary>
        public static void Log()
        {
            long since = System.Diagnostics.Stopwatch.GetTimestamp();
            var names = new Dictionary<string, int>();
            int meshes = Count<Mesh>(names, "mesh"), materials = Count<Material>(names, "material"), renderTextures = Count<RenderTexture>(names, "render texture"), textures = Count<Texture>(names, "texture");
            var ci = CultureInfo.InvariantCulture;
            var line = new StringBuilder();
            line.AppendFormat(ci, "[leftovers] battle {0} opens: {1} meshes, {2} textures, {3} render textures, {4} materials; memory {5:F0} MB in use by Unity of {6:F0} reserved, C# {7:F0} of {8:F0}",
                ++_battles, meshes, textures - renderTextures, renderTextures, materials, Mb(Profiler.GetTotalAllocatedMemoryLong()), Mb(Profiler.GetTotalReservedMemoryLong()),
                Mb(Profiler.GetMonoUsedSizeLong()), Mb(Profiler.GetMonoHeapSizeLong()));
            if (_before != null)
            {
                var grown = new List<KeyValuePair<string, int>>();
                foreach (KeyValuePair<string, int> one in names)
                {
                    int more = one.Value - (_before.TryGetValue(one.Key, out int had) ? had : 0);
                    if (more > 0) grown.Add(new KeyValuePair<string, int>(one.Key, more));
                }
                grown.Sort((a, b) => a.Value != b.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
                line.Append("; more than at the last: ").Append(grown.Count == 0 ? "none" : "");
                for (int i = 0; i < grown.Count && i < 8; i++) line.Append(i > 0 ? ", " : "").Append(grown[i].Key).Append(" +").Append(grown[i].Value.ToString(ci));
                if (grown.Count > 8) line.Append(" and ").Append((grown.Count - 8).ToString(ci)).Append(" names more");
            }
            _before = names;
            line.AppendFormat(ci, " ({0:F0} ms)", (System.Diagnostics.Stopwatch.GetTimestamp() - since) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
            Debug.Log(line.ToString());
        }

        private static double Mb(long bytes) => bytes / 1048576.0;

        private static int Count<T>(Dictionary<string, int> names, string kind) where T : Object
        {
            T[] all = Resources.FindObjectsOfTypeAll<T>();
            foreach (T one in all)
            {
                if (typeof(T) == typeof(Texture) && one is RenderTexture) continue;
                string key = kind + " '" + one.name + "'";
                names[key] = names.TryGetValue(key, out int n) ? n + 1 : 1;
            }
            return all.Length;
        }
    }
}
