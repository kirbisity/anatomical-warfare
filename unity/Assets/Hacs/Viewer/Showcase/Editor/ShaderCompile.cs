using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// Compiles a shader's every variant now (Unity 6 compiles on first use, so a shader with an error in it imports without a word) and reports what the compiler said.
    /// Every pass, every stage, every combination of the keywords the pass declares for that stage, one <c>ShaderData.Pass.CompileVariant</c> each, for D3D11 on the
    /// editor's platform (StandaloneWindows64). CompileVariant hands the compiler's messages back and records them on the shader (<see cref="ShaderUtil.ShaderHasError"/>
    /// sees them), and writes nothing for an external code editor to open: the internal ShaderUtil.OpenCompiledShader this replaces did, and every EditMode run
    /// started Visual Studio (A12 W2d). Its cost: CompileVariant runs on the main thread only, through one shader compiler, so the 38,872 variants of the fifteen
    /// showcase shaders go one at a time, about 0.24 s each for a forward pass's fragment when Unity's shader cache does not have it (2.6 h for the whole space) and
    /// about 0.1 ms when it does (the cache is Library/ShaderCache, kept between sessions).
    /// Used by the shader test, and from the command line: <c>-executeMethod Hacs.Viewer.Showcase.Editor.ShaderCompile.All</c>.
    /// </summary>
    public static class ShaderCompile
    {
        public const ShaderCompilerPlatform Platform = ShaderCompilerPlatform.D3D11;
        public const BuildTarget Target = BuildTarget.StandaloneWindows64;

        private static readonly ShaderType[] Stages = { ShaderType.Vertex, ShaderType.Fragment, ShaderType.Geometry, ShaderType.Hull, ShaderType.Domain };

        /// <summary>The compiler's errors for a shader (empty when it compiles), over all its variants for the editor's platform.</summary>
        public static string Errors(Shader shader) => Errors(shader, out _);

        /// <summary>As <see cref="Errors(Shader)"/>, and how many variants (one stage of one pass under one keyword combination) were compiled.</summary>
        public static string Errors(Shader shader, out int variants)
        {
            variants = 0;
            var lines = new List<string>();
            var seen = new HashSet<string>();
            void Add(string line) { if (seen.Add(line)) lines.Add(line); }
            void AddErrors(IEnumerable<ShaderMessage> messages)
            {
                foreach (ShaderMessage message in messages)
                    if (message.severity == ShaderCompilerMessageSeverity.Error)
                        Add(message.file + " (" + message.line + "): " + message.message);
            }
            AddErrors(ShaderUtil.GetShaderMessages(shader));   // (what the import said: an error in the ShaderLab itself)
            ShaderData data = ShaderUtil.GetShaderData(shader);
            for (int si = 0; si < data.SubshaderCount; si++)
            {
                ShaderData.Subshader subshader = data.GetSubshader(si);
                for (int pi = 0; pi < subshader.PassCount; pi++)
                {
                    ShaderData.Pass pass = subshader.GetPass(pi);
                    if (pass.IsGrabPass) continue;
                    var id = new PassIdentifier((uint)si, (uint)pi);
                    foreach (ShaderType stage in Stages)
                    {
                        if (!pass.HasShaderStage(stage)) continue;
                        List<string[]> sets = KeywordSets(pass.SourceCode, stage);
                        string differ = Differ(sets, ShaderUtil.GetPassKeywords(shader, in id, stage));
                        if (differ != null) { Add(shader.name + " (0): pass " + pass.Name + ", " + stage + ": " + differ); continue; }
                        foreach (string[] keywords in Combinations(sets))
                        {
                            variants++;
                            ShaderData.VariantCompileInfo compiled = pass.CompileVariant(stage, keywords, Platform, Target);
                            AddErrors(compiled.Messages);
                            if (!compiled.Success && !compiled.Messages.Any(m => m.severity == ShaderCompilerMessageSeverity.Error))
                                Add(shader.name + " (0): pass " + pass.Name + ", " + stage + " [" + string.Join(" ", keywords) + "]: the compiler failed without a message");
                        }
                    }
                }
            }
            var errors = new StringBuilder();
            foreach (string line in lines) errors.Append(line).Append('\n');
            return errors.ToString();
        }

        private static readonly Regex Declaration = new Regex(@"^(multi_compile|shader_feature)(_local)?(_vertex|_fragment|_geometry|_hull|_domain|_raytracing)?(\s+.*)?$");

        /// <summary>
        /// The keyword sets a stage of a pass declares: one array of options per #pragma multi_compile / shader_feature line of the pass's program that reaches the
        /// stage ("" is a set's "off"; multi_compile_fog and multi_compile_instancing as Unity expands them; a duplicate line once, as Unity takes it).
        /// </summary>
        internal static List<string[]> KeywordSets(string source, ShaderType stage)
        {
            var sets = new List<string[]>();
            var keys = new HashSet<string>();
            foreach (string raw in source.Split('\n'))
            {
                string line = raw.Trim();
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                if (comment >= 0) line = line.Substring(0, comment).TrimEnd();
                if (!line.StartsWith("#")) continue;
                line = line.Substring(1).Trim();
                if (!line.StartsWith("pragma ")) continue;
                line = line.Substring("pragma ".Length).Trim();
                string[] options;
                if (line == "multi_compile_fog") options = new[] { "", "FOG_LINEAR", "FOG_EXP", "FOG_EXP2" };
                else if (line == "multi_compile_instancing") options = new[] { "", "INSTANCING_ON" };
                else
                {
                    Match m = Declaration.Match(line);
                    if (!m.Success) continue;
                    string only = m.Groups[3].Value;
                    if (only.Length > 0 && !string.Equals(only.Substring(1), stage.ToString(), StringComparison.OrdinalIgnoreCase)) continue;
                    List<string> list = m.Groups[4].Value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Select(w => w.Trim('_').Length == 0 ? "" : w).ToList();
                    if (m.Groups[1].Value == "shader_feature" && list.Count == 1 && list[0].Length > 0) list.Insert(0, "");
                    options = list.Distinct().ToArray();
                }
                if (keys.Add(string.Join(" ", options))) sets.Add(options);
            }
            return sets;
        }

        /// <summary>
        /// Null when the sets read from the pragmas name exactly the keywords Unity has for the stage (its built-in XR keywords aside, which no pragma here declares and
        /// Unity's own variant count leaves out; a dynamic_branch keyword makes no variant), else what differs: then the variants cannot be listed, and that is an error.
        /// </summary>
        internal static string Differ(List<string[]> sets, LocalKeyword[] unitys)
        {
            var read = new HashSet<string>(sets.SelectMany(s => s).Where(k => k.Length > 0));
            var declared = new HashSet<string>(unitys.Where(k => k.type != ShaderKeywordType.BuiltinDefault && !k.isDynamic).Select(k => k.name));
            if (read.SetEquals(declared)) return null;
            return "the keywords read from its pragmas (" + string.Join(" ", read.OrderBy(k => k, StringComparer.Ordinal)) + ") are not Unity's ("
                   + string.Join(" ", declared.OrderBy(k => k, StringComparer.Ordinal)) + "), so its variants cannot be listed";
        }

        /// <summary>Every combination of one option from each set (one empty combination when there are none).</summary>
        internal static IEnumerable<string[]> Combinations(List<string[]> sets)
        {
            var at = new int[sets.Count];
            while (true)
            {
                var keywords = new List<string>();
                for (int i = 0; i < sets.Count; i++) if (sets[i][at[i]].Length > 0) keywords.Add(sets[i][at[i]]);
                yield return keywords.ToArray();
                int d = 0;
                while (d < sets.Count && ++at[d] == sets[d].Length) { at[d] = 0; d++; }
                if (d == sets.Count) yield break;
            }
        }

        public static void All()
        {
            int bad = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Hacs/Viewer/Showcase/Shaders" }))
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                string errors = Errors(shader, out int variants);
                Debug.Log("[showcase] " + shader.name + ", " + variants + " variants" + (errors.Length == 0 ? ": compiles" : ": ERRORS:\n" + errors));
                if (errors.Length > 0) bad++;
            }
            EditorApplication.Exit(bad == 0 ? 0 : 1);
        }
    }
}
