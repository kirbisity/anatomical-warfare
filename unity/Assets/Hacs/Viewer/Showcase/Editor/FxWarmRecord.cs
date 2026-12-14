using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Hacs.Viewer.Showcase.Fx;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// Lane 5, round 5: records what the battle view draws into Resources/FxWarm (FxWarm warms it at load). Plays the Colosseum duel and sarhu60 at the
    /// command line's quality (<c>-lookQuality low -placeTier phone</c> for the demo), 240 frames each, while a GraphicsStateCollection traces the pipeline
    /// states and the editor tracks the shader variants (ShaderUtil's current collection); saves both.
    /// <c>-executeMethod Hacs.Viewer.Showcase.Editor.FxWarmRecord.Record -lookQuality low -placeTier phone</c>
    /// </summary>
    public static class FxWarmRecord
    {
        private const string Out = "Assets/Hacs/Viewer/Resources/" + FxWarm.Folder;

        private static void ShaderUtilCall(string name, params object[] args)
        {
            MethodInfo m = typeof(ShaderUtil).GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (m == null) { Debug.LogWarning("[fxwarm] no ShaderUtil." + name); return; }
            m.Invoke(null, args);
        }

        public static void Record()
        {
            FxWarm.On = false;
            string replays = "Assets/Hacs/Viewer/Replays/";
            var fights = new Queue<string>(new[] { replays + "duel-colosseum.bytes", replays + "sarhu60.bytes" });
            int frames = int.Parse(ShowcaseCapture.Argument("-warmFrames") ?? "240");
            ShowcaseDirector director = ShowcaseCapture.OpenScene();
            BattleViewer viewer = director.Viewer;
            int width = ShowcaseCapture.Width, height = ShowcaseCapture.Height;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = width / (float)height;
            var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            ShaderUtilCall("ClearCurrentShaderVariantCollection");
            var states = new GraphicsStateCollection();
            states.BeginTrace();
            Debug.Log($"[fxwarm] tracing {states.isTracing} on {SystemInfo.graphicsDeviceType}");
            IFrameSource source = null;
            int i = 0;
            ShowcaseCapture.RunPerTick(() =>
            {
                if (source == null || i >= frames)
                {
                    if (fights.Count == 0)
                    {
                        states.EndTrace();
                        Directory.CreateDirectory(Out);
                        string statesPath = Out + "/" + FxWarm.StatesName(SystemInfo.graphicsDeviceType) + ".graphicsstate";
                        states.SaveToFile(statesPath);
                        ShaderUtilCall("SaveCurrentShaderVariantCollection", Out + "/" + FxWarm.VariantsName + ".shadervariants");
                        AssetDatabase.Refresh();
                        var variants = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(Out + "/" + FxWarm.VariantsName + ".shadervariants");
                        var loaded = AssetDatabase.LoadAssetAtPath<GraphicsStateCollection>(statesPath);
                        Debug.Log($"[fxwarm] saved {statesPath}: {states.totalGraphicsStateCount} states, {states.variantCount} variants traced; as an asset: {(loaded != null ? loaded.totalGraphicsStateCount.ToString() : "not imported")}; " +
                                  $"variants collection: {(variants != null ? variants.variantCount + " variants of " + variants.shaderCount + " shaders" : "none")}");
                        viewer.ViewCamera.targetTexture = null; target.Release(); director.End();
                        return false;
                    }
                    string file = fights.Dequeue();
                    source = RecordedJsFrames.FromFile(file);
                    viewer.Open(source);
                    director.SetLook(ShowcaseLooks.For(source));
                    viewer.Playback.Playing = false;
                    i = 0;
                    Debug.Log("[fxwarm] playing " + Path.GetFileName(file));
                }
                viewer.Playback.SeekFrame((i * 3) % source.FrameCount);
                viewer.DrawFrame();
                viewer.ViewCamera.Render();
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                RenderTexture.active = null;
                i++;
                return true;
            });
        }
    }
}
