using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// (live9) What the scene's reflection (the fight's probe, the steel's mirror) holds: a tune command's <c>"call":"Hacs.Viewer.Showcase.Editor.LiveProbeDump.Dump"</c>
    /// writes Live/tune/probe.txt (each face's mean, the side faces' upper and lower halves: the sky's and the ground's share of a plate's mirror) and
    /// Live/tune/probe.png (the six faces at 32 texels, +X -X +Y -Y +Z -Z, a simple exposure).
    /// </summary>
    public static class LiveProbeDump
    {
        public static void Dump()
        {
            Texture cube = RenderSettings.customReflectionTexture;
            var sb = new StringBuilder();
            if (cube == null) { File.WriteAllText("Live/tune/probe.txt", "no custom reflection (" + RenderSettings.defaultReflectionMode + ")\n"); return; }
            int level = 0, size = cube.width;
            while (size > 32 && level < cube.mipmapCount - 1) { level++; size >>= 1; }
            sb.AppendLine($"cube {cube.name} {cube.width} mips {cube.mipmapCount} read level {level} ({size}) intensity {RenderSettings.reflectionIntensity:F2}");
            var sheet = new Texture2D(size * 6, size, TextureFormat.RGBA32, false);
            Vector4 up = Vector4.zero, down = Vector4.zero;
            for (int f = 0; f < 6; f++)
            {
                var req = AsyncGPUReadback.Request(cube, level, 0, size, 0, size, f, 1, TextureFormat.RGBAFloat);
                req.WaitForCompletion();
                if (req.hasError) { sb.AppendLine($"face {f}: read error"); continue; }
                var data = req.GetData<Color>();
                Color all = Color.clear, top = Color.clear, bottom = Color.clear;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        Color c = data[y * size + x];
                        all += c;
                        // (the readback's rows run up the face's picture: row 0 is the face's bottom)
                        if (y >= size / 2) top += c; else bottom += c;
                        Color t = new Color(c.r / (1 + c.r), c.g / (1 + c.g), c.b / (1 + c.b), 1);
                        sheet.SetPixel(f * size + x, y, new Color(Mathf.Pow(t.r, 1 / 2.2f), Mathf.Pow(t.g, 1 / 2.2f), Mathf.Pow(t.b, 1 / 2.2f), 1));
                    }
                float n = size * size;
                all /= n; top /= n / 2; bottom /= n / 2;
                sb.AppendLine($"face {(CubemapFace)f}: mean {Fmt(all)}  upper {Fmt(top)}  lower {Fmt(bottom)}");
                if (f != 2 && f != 3) { up += (Vector4)top; down += (Vector4)bottom; }
            }
            sb.AppendLine($"sides upper {Fmt((Color)(up / 4))}  lower {Fmt((Color)(down / 4))}");
            sheet.Apply();
            File.WriteAllBytes("Live/tune/probe.png", sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            File.WriteAllText("Live/tune/probe.txt", sb.ToString());
        }

        private static string Fmt(Color c) => $"({c.r:F3} {c.g:F3} {c.b:F3}) sat {(Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b))) / Mathf.Max(1e-4f, Mathf.Max(c.r, Mathf.Max(c.g, c.b))):F2}";
    }
}
