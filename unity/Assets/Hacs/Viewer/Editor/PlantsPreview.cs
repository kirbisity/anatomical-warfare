using System.Collections.Generic;
using System.IO;
using Hacs.Viewer.Env.Plants;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// A look at the plants of one place with no battle and no other renderer (slice L3 phase 1): the planting of the place on a flat floor, drawn by PlantField through
    /// its four shaders (haze neutral, near map neutral), from a camera standing 30 m behind the middle, into a PNG. Needs a graphics device (no -nographics):
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.PlantsPreview.Capture -captureOut DIR [-place field]
    /// It stops with an error if any of the four shaders has a compile error. The same method times 120 frames (PlantsPreview.Bench).
    /// </summary>
    public static class PlantsPreview
    {
        private const int Width = 1600, Height = 900;
        private static readonly string[] Shaders = { "Hacs/Grass", "Hacs/Crowns", "Hacs/Trunks", "Hacs/Rocks" };

        private static string Arg(string name, string fallback)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return fallback;
        }

        private static PlantField Make(string placeName, out PlantPlace place)
        {
            place = PlantTables.Place(placeName);
            double[] sun = PlantLand.SunWay(place.SunAzimuth, place.SunElevation);
            var height = PlantLand.HeightField(place, 40, 24, PlantLand.MakeLieField(place, 40, 24));
            List<PlantedTree> trees = Planting.PlantTrees(place, height, sun, 40, 24, new List<Footprint>());
            List<PlantedRock> rocks = Planting.PlantRocks(place, height, sun, 40, 24, new List<Footprint>());
            List<TreeBand> bands = PlantBuild.BuildTrees(place, trees);
            RockMesh rockMesh = PlantBuild.BuildRocks(place, rocks, height);
            GrassRing[] grass = PlantBuild.BuildGrass(place);
            var field = new PlantField();
            field.Load(place, bands, rockMesh, grass, null);
            field.SetSun(new Vector3((float)sun[0], (float)sun[1], (float)sun[2]), new Color(1.0f, 0.95f, 0.85f), new Color(0.35f, 0.32f, 0.28f), new Color(0.38f, 0.5f, 0.7f));
            field.SetWind(0f, new Vector2(0.4f, 0.1f), 2.5f);
            return field;
        }

        private static bool ShadersOk()
        {
            bool ok = true;
            foreach (string name in Shaders)
            {
                Shader shader = Shader.Find(name);
                if (shader == null || ShaderUtil.ShaderHasError(shader)) { Debug.LogError("PlantsPreview: shader " + name + " is missing or has errors"); ok = false; }
            }
            return ok;
        }

        public static void Capture()
        {
            string dir = Arg("-captureOut", "plants-capture");
            string placeName = Arg("-place", "field");
            Directory.CreateDirectory(dir);
            if (!ShadersOk()) { EditorApplication.Exit(1); return; }
            PlantField field = Make(placeName, out PlantPlace place);
            var go = new GameObject("PlantsPreviewCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.74f, 0.9f);
            cam.fieldOfView = 50;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 4000;
            cam.transform.position = new Vector3(0, 1.7f, -30);
            cam.transform.rotation = Quaternion.Euler(4, 0, 0);
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = target;
            field.Draw();
            cam.Render();
            RenderTexture.active = target;
            var shot = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, "plants-" + placeName + ".png"), shot.EncodeToPNG());
            Debug.Log("PlantsPreview: " + placeName + " drew " + field.InstanceCount + " instances");
            field.Dispose();
            Object.DestroyImmediate(go);
            target.Release();
            EditorApplication.Exit(0);
        }

        public static void Bench()
        {
            string placeName = Arg("-place", "field");
            if (!ShadersOk()) { EditorApplication.Exit(1); return; }
            PlantField field = Make(placeName, out PlantPlace place);
            var go = new GameObject("PlantsPreviewCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.position = new Vector3(0, 1.7f, -30);
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = target;
            var read = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var watch = new System.Diagnostics.Stopwatch();
            const int frames = 120;
            for (int i = -10; i < frames; i++)
            {
                if (i == 0) watch.Start();
                field.SetWind(i * 0.016f, new Vector2(0.4f, 0.1f), 2.5f);
                field.Draw();
                cam.Render();
                RenderTexture.active = target;
                read.ReadPixels(new Rect(Width / 2, Height / 2, 1, 1), 0, 0);
                RenderTexture.active = null;
            }
            watch.Stop();
            Debug.Log("PlantsPreview bench: " + placeName + " " + (watch.Elapsed.TotalMilliseconds / frames).ToString("F2") + " ms a frame at 1600x900 (" + field.InstanceCount + " instances)");
            field.Dispose();
            Object.DestroyImmediate(go);
            target.Release();
            EditorApplication.Exit(0);
        }
    }
}
