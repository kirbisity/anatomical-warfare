using System;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// Compiles a shader's every variant now (Unity 6 compiles on first use, so a shader with an error in it imports without a word) and reports what the compiler said.
    /// Used by the shader test, and from the command line: <c>-executeMethod Hacs.Viewer.Showcase.Editor.ShaderCompile.All</c>.
    /// </summary>
    public static class ShaderCompile
    {
        /// <summary>The compiler's errors for a shader (empty when it compiles), over all its variants for the editor's platform.</summary>
        public static string Errors(Shader shader)
        {
            // Every pass compiled now for the editor's platform, through ShaderData (no editor window: OpenCompiledShader opened Visual Studio on each shader).
            var errors = new StringBuilder();
            ShaderData data = ShaderUtil.GetShaderData(shader);
            for (int s = 0; s < data.SubshaderCount; s++)
            {
                ShaderData.Subshader sub = data.GetSubshader(s);
                for (int p = 0; p < sub.PassCount; p++)
                {
                    ShaderData.Pass pass = sub.GetPass(p);
                    foreach (UnityEditor.Rendering.ShaderType stage in new[] { UnityEditor.Rendering.ShaderType.Vertex, UnityEditor.Rendering.ShaderType.Fragment })
                    {
                        ShaderData.VariantCompileInfo info = pass.CompileVariant(stage, Array.Empty<string>(), UnityEditor.Rendering.ShaderCompilerPlatform.D3D11, BuildTarget.StandaloneWindows64);
                        foreach (ShaderMessage message in info.Messages)
                            if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                                errors.Append(message.file).Append(" (").Append(message.line).Append("): ").Append(message.message).Append('\n');
                    }
                }
            }
            foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(shader))
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                    errors.Append(message.file).Append(" (").Append(message.line).Append("): ").Append(message.message).Append('\n');
            return errors.ToString();
        }

        public static void All()
        {
            int bad = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Hacs/Viewer/Showcase/Shaders" }))
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                string errors = Errors(shader);
                Debug.Log("[showcase] " + shader.name + (errors.Length == 0 ? " compiles" : " ERRORS:\n" + errors));
                if (errors.Length > 0) bad++;
            }
            global::Hacs.Prefs.EditorArgs.Exit(bad == 0 ? 0 : 1);
        }
    }
}
