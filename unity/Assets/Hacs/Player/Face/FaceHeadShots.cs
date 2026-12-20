#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Menu.Setup;
using Hacs.Prefs;
using UnityEngine;

namespace Hacs.Player.FaceMaker
{
    /// <summary>
    /// The made head drawn as the face customiser's preview draws it (<see cref="FacePreview"/>: the viewer's head renderer, the fight's mesh, face and shader) for a few
    /// sculpts, front, three-quarter and side, to PNGs and one sheet (a row a sculpt), so the head's shape, expressions and makeup are judged in one call:
    /// <c>Unity -batchmode -projectPath unity -executeMethod Hacs.Player.FaceMaker.FaceHeadShots.Shoot -faceShotsOut DIR -quit</c> (a graphics device is needed: not
    /// -nographics; the live bridge runs it too). The first row is the same face with no sculpt (the head as it always was), the second its neutral sculpt.
    /// </summary>
    public static class FaceHeadShots
    {
        private static readonly (string Name, float Yaw)[] Views = { ("front", 0f), ("three-quarter", 35f), ("side", 90f) };

        /// <summary>The shots: a name, the face (null sculpt: the plain face), and the pose.</summary>
        public static List<(string Name, CustomFace Face, string Pose)> Cases()
        {
            var list = new List<(string, CustomFace, string)>();
            FaceSculpt neutral = FaceSculpt.Default();
            CustomFace plain = CustomFace.FromSculpt(neutral);
            plain.Sculpt = null;
            list.Add(("1-no-sculpt", plain, "neutral"));
            list.Add(("2-neutral-sculpt", CustomFace.FromSculpt(neutral), "neutral"));
            FaceSculpt extreme = neutral.With("jawWidth", 255).With("jawProtrusion", 230).With("chinLength", 255).With("chinProtrusion", 220)
                .With("noseProtrusion", 255).With("noseHeight", 40).With("nostrilWidth", 230).With("bridgeDepth", 40).With("browHeight", 70).With("eyeSize", 200)
                .With("mouthWidth", 220).With("lipFullness", 230);
            list.Add(("3-extreme-jaw-nose", CustomFace.FromSculpt(extreme), "neutral"));
            list.Add(("4-extreme-shout", CustomFace.FromSculpt(extreme), "shout"));
            FaceSculpt glam = FaceSculpt.Default("eastAsian", "female");
            glam.Makeup = glam.Makeup.WithLook("fullGlam").WithStrength(1);
            list.Add(("5-heavy-makeup", CustomFace.FromSculpt(glam), "neutral"));
            FaceSculpt soft = FaceSculpt.Default("northEuropean", "female");
            soft.Makeup = soft.Makeup.WithLook("korean").WithStrength(0.35);
            list.Add(("6-light-makeup-0.35", CustomFace.FromSculpt(soft), "neutral"));
            FaceSculpt smokey = FaceSculpt.Default("westAfrican", "female");
            smokey.Makeup = smokey.Makeup.WithLook("smokeyEye").WithStrength(1);
            list.Add(("7-smokey-deep-skin", CustomFace.FromSculpt(smokey), "neutral"));
            // (a dark tone: the slider darkens upward, skin.js surfaceValues 2^(-1.5 x offset); 60 had drawn him pale)
            FaceSculpt surface = FaceSculpt.Default("northEuropean", "male").With("skinTone", 200).With("roughness", 50).With("luster", 230).With("normalStrength", 230).With("age", 235);
            list.Add(("8-surface-tone-gloss-age", CustomFace.FromSculpt(surface), "neutral"));
            return list;
        }

        public static void Shoot()
        {
            int code;
            try { code = Run(Argument("-faceShotsOut") ?? Path.Combine(Application.dataPath, "..", "Temp", "face-head-shots")); }
            catch (Exception e) { Debug.LogError("[faceshots] " + e); code = 1; }
            EditorArgs.Exit(code);
        }

        private static string Argument(string name)
        {
            string[] args = EditorArgs.Get();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        private static int Run(string dir)
        {
            Directory.CreateDirectory(dir);
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
            MadeFaceReader.Install();
            FacePreview preview = FacePreview.TryCreate();
            if (preview == null) { Debug.LogError("[faceshots] no preview (face data, face material or manifest missing)"); return 2; }
            List<(string Name, CustomFace Face, string Pose)> cases = Cases();
            int size = FacePreview.Size;
            var shot = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var sheet = new Texture2D(size * Views.Length, size * cases.Count, TextureFormat.RGBA32, false);
            try
            {
                for (int row = 0; row < cases.Count; row++)
                {
                    (string name, CustomFace face, string pose) = cases[row];
                    float started = Time.realtimeSinceStartup;
                    preview.Show(face, pose);
                    float built = (Time.realtimeSinceStartup - started) * 1000f;
                    for (int v = 0; v < Views.Length; v++)
                    {
                        preview.Yaw = Views[v].Yaw;
                        preview.Render();
                        RenderTexture was = RenderTexture.active;
                        RenderTexture.active = preview.Texture;
                        shot.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                        shot.Apply();
                        RenderTexture.active = was;
                        File.WriteAllBytes(Path.Combine(dir, "face-" + name + "-" + Views[v].Name + ".png"), shot.EncodeToPNG());
                        // (the sheet's first row at its top)
                        sheet.SetPixels(v * size, (cases.Count - 1 - row) * size, size, size, shot.GetPixels());
                    }
                    Debug.Log("[faceshots] " + name + " (" + pose + "): face " + face.FaceId + ", sculpt " + (face.Sculpt != null ? face.Sculpt.ShapeKey() : "none") + ", built in " + built.ToString("F0") + " ms");
                }
                sheet.Apply();
                string path = Path.Combine(dir, "face-head-sheet.png");
                File.WriteAllBytes(path, sheet.EncodeToPNG());
                Debug.Log("[faceshots] " + cases.Count + " faces x " + Views.Length + " views; sheet " + path + "; sculpts compiled " + MadeFaceReader.Compiles);
            }
            finally
            {
                preview.Dispose();
                UnityEngine.Object.DestroyImmediate(shot);
                UnityEngine.Object.DestroyImmediate(sheet);
            }
            return 0;
        }
    }
}
#endif
