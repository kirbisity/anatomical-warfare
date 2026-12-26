using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// Shader variant stripping for the iPhone build (lane 6), after URP's own (which already drops what no URP asset of the build asks for). It drops the variants of
    /// features the iPhone tier never draws whatever an asset says: SSAO read in the lit shaders (the tier's is laid over the opaque picture), the soft shadows' low and high filters (the tier's is medium), the decals'
    /// DBuffer (the blood's decals are screen space), light layers (off) and the rendering debugger. Only when the build's target is iOS. It counts what each shader
    /// had and kept, for the build report (<see cref="WriteStats"/>).
    /// </summary>
    public sealed class IosShaderStrip : IPreprocessShaders
    {
        public static readonly string[] Dropped =
        {
            "_SCREEN_SPACE_OCCLUSION", "_SHADOWS_SOFT_LOW", "_SHADOWS_SOFT_HIGH", "_DBUFFER_MRT1", "_DBUFFER_MRT2", "_DBUFFER_MRT3", "_LIGHT_LAYERS", "DEBUG_DISPLAY", "_HACS_FADE",
        };

        private static readonly HashSet<string> DroppedSet = new HashSet<string>(Dropped);
        private static readonly Dictionary<string, (int had, int kept)> Stats = new Dictionary<string, (int had, int kept)>();

        public int callbackOrder => 1000;

        /// <summary>Does a variant with these keywords go from the iPhone build?</summary>
        public static bool Strips(IEnumerable<string> keywords)
        {
            if (keywords == null) return false;
            foreach (string k in keywords) if (DroppedSet.Contains(k)) return true;
            return false;
        }

        public static void Reset() { lock (Stats) Stats.Clear(); }

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS) return;
            int had = data.Count;
            for (int i = data.Count - 1; i >= 0; i--)
            {
                ShaderKeyword[] keywords = data[i].shaderKeywordSet.GetShaderKeywords();
                if (Strips(keywords.Select(k => k.name))) data.RemoveAt(i);
            }
            string name = shader != null ? shader.name : "?";
            lock (Stats)
            {
                Stats.TryGetValue(name, out var s);
                Stats[name] = (s.had + had, s.kept + data.Count);
            }
        }

        /// <summary>The shaders by variants kept (most first): shader, had, kept, as a TSV.</summary>
        public static void WriteStats(string path)
        {
            var text = new StringBuilder("shader\thad\tkept\n");
            lock (Stats)
                foreach (var kv in Stats.OrderByDescending(k => k.Value.kept)) text.Append(kv.Key).Append('\t').Append(kv.Value.had).Append('\t').Append(kv.Value.kept).Append('\n');
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text.ToString());
            Debug.Log("[build] shader variants: " + Stats.Values.Sum(v => v.had) + " after URP's stripping, " + Stats.Values.Sum(v => v.kept) + " kept, in " + Stats.Count + " shaders");
        }
    }
}
