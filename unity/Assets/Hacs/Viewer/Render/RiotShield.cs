using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The riot shield as the police carry it (Fable review 1, B #4; reference-images: modern riot police): a clear polycarbonate board, a black band
    /// across its upper third with POLICE in white, the dark rim and the handle behind. The bake draws the board opaque pale blue-white (the page's
    /// colour 0xcfe0ea, smooth) and the band tan; here the board's own vertices become a second mesh drawn see-through (<c>Hacs/PropsGlass</c>), the
    /// band black, the letters white blocks a hair in front of it (a 5x7 pixel face). In the JS axes, facing +z, as a baked entry is.
    /// </summary>
    public static class RiotShield
    {
        public const string Key = "riotShield";
        public static readonly Color32 Board = new Color32(207, 224, 234, 0), BakedBand = new Color32(176, 160, 144, 0), Band = new Color32(16, 16, 18, 0),
            Letter = new Color32(236, 236, 232, 0);
        public const string Word = "POLICE";

        // 5 x 7 block letters, rows from the top
        private static readonly Dictionary<char, string[]> Font = new Dictionary<char, string[]>
        {
            ['P'] = new[] { "1111.", "1...1", "1...1", "1111.", "1....", "1....", "1...." },
            ['O'] = new[] { ".111.", "1...1", "1...1", "1...1", "1...1", "1...1", ".111." },
            ['L'] = new[] { "1....", "1....", "1....", "1....", "1....", "1....", "11111" },
            ['I'] = new[] { "11111", "..1..", "..1..", "..1..", "..1..", "..1..", "11111" },
            ['C'] = new[] { ".1111", "1....", "1....", "1....", "1....", "1....", ".1111" },
            ['E'] = new[] { "11111", "1....", "1....", "1111.", "1....", "1....", "11111" },
        };

        private static bool Is(WeaponMeshFile.Entry e, int v, Color32 c) => e.Rgba[v * 4] == c.r && e.Rgba[v * 4 + 1] == c.g && e.Rgba[v * 4 + 2] == c.b;

        /// <summary>The board's clear face alone (null where the entry has none): the vertices of the baked board colour and their triangles.</summary>
        public static WeaponMeshFile.Entry Glass(WeaponMeshFile.Entry baked) => Pick(baked, true);

        /// <summary>The rest, opaque: the rim, the handle, the band in black with the white letters on it.</summary>
        public static WeaponMeshFile.Entry Opaque(WeaponMeshFile.Entry baked)
        {
            WeaponMeshFile.Entry rest = Pick(baked, false);
            var P = new List<float>(rest.Positions); var N = new List<float>(rest.Normals); var C = new List<byte>(rest.Rgba);
            var S = new List<byte>(rest.Smooth); var M = new List<byte>(rest.Metal); var I = new List<int>(rest.Indices);
            float bandLow = float.MaxValue, bandHigh = float.MinValue;
            var bandX = new List<float>(); var bandZ = new List<float>();
            for (int v = 0; v < rest.Vertices; v++)
            {
                if (!Is(rest, v, BakedBand)) continue;
                C[v * 4] = Band.r; C[v * 4 + 1] = Band.g; C[v * 4 + 2] = Band.b;
                S[v] = 90;
                float y = rest.Positions[v * 3 + 1];
                bandLow = Math.Min(bandLow, y);
                bandHigh = Math.Max(bandHigh, y);
                bandX.Add(rest.Positions[v * 3]);
                bandZ.Add(rest.Positions[v * 3 + 2]);
            }
            if (bandX.Count > 0)
            {
                // the band's front at x: the frontmost band point nearest across
                float FrontAt(float x)
                {
                    float best = float.MaxValue, z = 0;
                    for (int k = 0; k < bandX.Count; k++)
                    {
                        float d = Math.Abs(bandX[k] - x);
                        if (d < best - 1e-4f || (Math.Abs(d - best) <= 1e-4f && bandZ[k] > z)) { best = d; z = bandZ[k]; }
                    }
                    return z;
                }
                float height = (bandHigh - bandLow) * 0.62f, px = height / 7, gap = px * 1.6f;
                float width = Word.Length * 5 * px + (Word.Length - 1) * gap;
                float left = -width / 2, top = (bandLow + bandHigh) / 2 + height / 2;
                for (int l = 0; l < Word.Length; l++)
                {
                    string[] rows = Font[Word[l]];
                    for (int r = 0; r < 7; r++)
                        for (int c = 0; c < 5; c++)
                        {
                            if (rows[r][c] != '1') continue;
                            float x0 = left + l * (5 * px + gap) + c * px, y1 = top - r * px;
                            // (read from before him: from his right to his left as the board is held)
                            if (Hacs.Sim.SimSpace.True) x0 = -x0 - px;
                            Quad(P, N, C, S, M, I, x0, y1 - px, x0 + px, y1, FrontAt);
                        }
                }
            }
            return new WeaponMeshFile.Entry
            {
                Key = baked.Key, Kind = baked.Kind, DefaultTint = baked.DefaultTint, Vertices = P.Count / 3,
                Positions = P.ToArray(), Normals = N.ToArray(), Rgba = C.ToArray(), Smooth = S.ToArray(), Metal = M.ToArray(), Indices = I.ToArray(),
            };
        }

        private static void Quad(List<float> P, List<float> N, List<byte> C, List<byte> S, List<byte> M, List<int> I, float x0, float y0, float x1, float y1, Func<float, float> frontAt)
        {
            int first = P.Count / 3;
            foreach (var (x, y) in new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) })
            {
                P.Add(x); P.Add(y); P.Add(frontAt(x) + 0.0015f);
                N.Add(0); N.Add(0); N.Add(1);
                C.Add(Letter.r); C.Add(Letter.g); C.Add(Letter.b); C.Add(0);
                S.Add(90); M.Add(0);
            }
            // (counter-clockwise seen from +z, the front)
            I.Add(first); I.Add(first + 1); I.Add(first + 2);
            I.Add(first); I.Add(first + 2); I.Add(first + 3);
        }

        private static WeaponMeshFile.Entry Pick(WeaponMeshFile.Entry e, bool glass)
        {
            var map = new int[e.Vertices];
            int count = 0;
            for (int v = 0; v < e.Vertices; v++) map[v] = Is(e, v, Board) == glass ? count++ : -1;
            if (glass && count == 0) return null;
            var P = new float[count * 3]; var N = new float[count * 3]; var C = new byte[count * 4]; var S = new byte[count]; var M = new byte[count];
            for (int v = 0; v < e.Vertices; v++)
            {
                int to = map[v];
                if (to < 0) continue;
                Array.Copy(e.Positions, v * 3, P, to * 3, 3);
                Array.Copy(e.Normals, v * 3, N, to * 3, 3);
                Array.Copy(e.Rgba, v * 4, C, to * 4, 4);
                S[to] = e.Smooth[v];
                M[to] = e.Metal[v];
            }
            var I = new List<int>();
            for (int t = 0; t < e.Indices.Length; t += 3)
            {
                int a = map[e.Indices[t]], b = map[e.Indices[t + 1]], c = map[e.Indices[t + 2]];
                if (a < 0 || b < 0 || c < 0) continue;
                I.Add(a); I.Add(b); I.Add(c);
            }
            return new WeaponMeshFile.Entry
            {
                Key = e.Key + (glass ? ":glass" : ""), Kind = e.Kind, DefaultTint = e.DefaultTint, Vertices = count,
                Positions = P, Normals = N, Rgba = C, Smooth = S, Metal = M, Indices = I.ToArray(),
            };
        }
    }
}
