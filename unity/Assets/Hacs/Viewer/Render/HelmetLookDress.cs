using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The Unity look's finish on the baked headgear looks (Fable review 1, part B; owner rule D61: the look built the Unity way, the web's a reference),
    /// done once on <see cref="HelmetLooks"/> as it is loaded, before any piece is made a mesh. Judged against reference-images/armour and clothing:
    /// <list type="bullet">
    /// <item>riot and SWAT (B #4; clothing/modern-uniforms riot-police-clear-shields-line-01): the round shell's front edge lifted to the brow and the neck
    /// guard kept behind and at the sides only, not flared round the face (the film-villain helmet); the clear visor the bake leaves out is
    /// <see cref="Visor"/>, drawn see-through by <see cref="HelmetDresser"/>;</item>
    /// <item>Ming (B #8; armour/ming-china-armour early-ming-imperial-guard-*, red-brimmed-helmet-yong-character-01, iron-bowl-helmets-red-lacquer-yong-04):
    /// the elite's cone lowered 30%, with plate seams, rivets and a narrow brim; 勇 in gold on the vermilion brimmed helmet;</item>
    /// <item>Roman (B #7; armour/roman-armour roman-legionaries-segmented-armour-pair-01): the galea's cheek guards drawn in to the jaw;</item>
    /// <item>Japanese (B #6; armour/japanese-armour jingasa-conical-war-hat-18, kabuto-gilt-dragon-kuwagata-08): a mon in gold on the ashigaru's jingasa
    /// (the bake's own flat disc, set inside the hat, left out), the kabuto's lacquer at smoothness 0.7, its gilt smoother, and a row of gilt rivets.</item>
    /// </list>
    /// Decal geometry is laid by <see cref="ShellDecal"/> and joins the piece (no colour role: every man wears it as laid). In the bake's axes (+x the face).
    /// </summary>
    public static class HelmetLookDress
    {
        public static readonly Color32 Gilt = new Color32(226, 182, 84, 0), Brass = new Color32(201, 162, 58, 0), SeamSteel = new Color32(38, 39, 42, 0);
        private static readonly ConditionalWeakTable<HelmetLooks, object> Done = new ConditionalWeakTable<HelmetLooks, object>();
        private static readonly ConditionalWeakTable<HelmetLooks, Dictionary<string, ShellDecal.Mesh>> Visors = new ConditionalWeakTable<HelmetLooks, Dictionary<string, ShellDecal.Mesh>>();

        /// <summary>What was done to each look (for the tests and the needs notes).</summary>
        public static readonly Dictionary<string, string> Log = new Dictionary<string, string>();

        /// <summary>The look keys of each finish.</summary>
        public static bool Riot(string look) => look == "look=riot.0" || look == "look=swat.0";
        /// <summary>The Ming elite's jiandingkui and hood: the guard's looks and the frontier horse's (mingIronLamellar wears the same elite set, the owner's rule 12-23).</summary>
        public static bool MingElite(string look) => look.StartsWith("look=mingElite.", StringComparison.Ordinal) || look.StartsWith("look=mingIronLamellar.", StringComparison.Ordinal);
        /// <summary>The vermilion brimmed helmet with the 勇: the look it was baked for wears the iron douli now (every regular does, the owner's rule 12-23), so none, unless its design is given back.</summary>
        public static bool YongHelmet(string look) => look == "look=mingBrigandine.0" && !Douli(look);

        /// <summary>
        /// Whether the look's head is the Ming regular's iron douli (its outfit design's head: kind mingHat, design "douli", outfits.json): the look key
        /// "look=kind.design" names the outfit design the head is from (HelmetLooks.HeadSource).
        /// </summary>
        public static bool Douli(string look)
        {
            var head = MingHead(look);
            return head != null && head.Kind == "mingHat" && head.Design == "douli";
        }

        /// <summary>Whether the look's head is a Ming soldier's cloth wrap (kind clothWrap: the garrison's madder turban and hood, <see cref="HeadWrap"/>).</summary>
        public static bool MingWrap(string look) => MingHead(look)?.Kind == "clothWrap";

        /// <summary>The head of the Ming outfit design a look key names ("look=kind.design"), or null.</summary>
        private static Hacs.Sim.OutfitDesignHead MingHead(string look)
        {
            if (!look.StartsWith("look=ming", StringComparison.Ordinal)) return null;
            int dot = look.LastIndexOf('.');
            if (dot < 0 || !int.TryParse(look.Substring(dot + 1), out int design)) return null;
            if (!DressTables.Get(out Hacs.Sim.Engine.Tables t, out _)) return null;
            string kind = look.Substring(5, dot - 5);
            var spec = t.Outfits.Outfits.ContainsKey(kind) ? t.Outfits.Outfits[kind] : null;
            if (spec == null || design < 0 || design >= spec.Designs.Length) return null;
            return spec.Designs[design].Head;
        }
        /// <summary>The Eight Banners' helmet (outfits.js bannerArmour: kind qingHelm), its neck guard of three flaps.</summary>
        public static bool QingBanner(string look) => look.StartsWith("look=bannerArmour.", StringComparison.Ordinal);
        public static bool Galea(string look) => look == "look=legionary.0" || look == "look=centurion.0";
        public static bool Jingasa(string look) => look.StartsWith("look=ashigaru.", StringComparison.Ordinal);
        public static bool Kabuto(string look) => look.StartsWith("look=samurai.", StringComparison.Ordinal) || look.StartsWith("look=samuraiTosei.", StringComparison.Ordinal);

        public static bool KabutoCrest(string look) => look.StartsWith("prop=crest@samurai", StringComparison.Ordinal);

        /// <summary>
        /// Finish the looks of <paramref name="looks"/> (once; a second call does nothing): every piece now, or, for looks read lazily
        /// (<see cref="HelmetLooks.Lazily"/>, round 23), each piece as it is first read, so only the pieces a battle's men wear are finished.
        /// </summary>
        public static void Apply(HelmetLooks looks)
        {
            if (looks == null) return;
            lock (Done) { if (Done.TryGetValue(looks, out _)) return; Done.Add(looks, null); }
            if (looks.Lazy)
            {
                looks.OnRead = p => Finish(looks, p);
                // (a piece read before this: finished now)
                for (int p = 0; p < looks.File.Pieces.Length; p++) if (!looks.File.Pieces[p].Unread) Finish(looks, p);
                return;
            }
            // (the load split: each finish is its own piece's, so the pieces are finished on worker threads (5.6 s on one: the Ming cones' and the kabutos'
            // decals), the same pieces made; the log under a lock)
            System.Threading.Tasks.Parallel.For(0, looks.File.Pieces.Length, ViewerWorkers.Parallel, p => Finish(looks, p));
        }

        /// <summary>A head's half breadth and half length at the band, over the hair at the temples (m, on the bake's own head of 98 mm).</summary>
        private const float BandAside = 0.081f, BandAhead = 0.103f;

        /// <summary>
        /// A headband (hachimaki) bound on the head: baked a round ring of cord 25 mm thick for the page's ball of a head, it stood three fingers off a man's temples. The ring is drawn in
        /// to the head's own oval, flattened to a folded cloth and set a little up the brow; its knot and tails go in with the back of it.
        /// </summary>
        public static void HeadBand(HelmetPiece p)
        {
            int n = p.Vertices;
            if (n == 0) return;
            // the ring: the part of the piece that reaches the farthest across
            var part = new int[n];
            for (int v = 0; v < n; v++) part[v] = v;
            int Root(int v) { while (part[v] != v) v = part[v] = part[part[v]]; return v; }
            for (int t = 0; t + 2 < p.Indices.Length; t += 3) { part[Root(p.Indices[t])] = Root(p.Indices[t + 1]); part[Root(p.Indices[t + 1])] = Root(p.Indices[t + 2]); }
            // (points doubled along a seam are one)
            var seen = new Dictionary<(int, int, int), int>();
            for (int v = 0; v < n; v++)
            {
                var at = (Mathf.RoundToInt(X(p, v) * 20000), Mathf.RoundToInt(Y(p, v) * 20000), Mathf.RoundToInt(Z(p, v) * 20000));
                if (seen.TryGetValue(at, out int first)) part[Root(v)] = Root(first); else seen.Add(at, v);
            }
            int ring = 0;
            for (int v = 1; v < n; v++) if (Horizontal(p, v) * Mathf.Abs(Mathf.Sin(Mathf.Atan2(Z(p, v), X(p, v)))) > Horizontal(p, ring) * Mathf.Abs(Mathf.Sin(Mathf.Atan2(Z(p, ring), X(p, ring))))) ring = v;
            ring = Root(ring);
            float least = float.MaxValue, most = 0, wide = 0, deep = 0;
            for (int v = 0; v < n; v++)
            {
                if (Root(v) != ring) continue;
                least = Mathf.Min(least, Horizontal(p, v)); most = Mathf.Max(most, Horizontal(p, v));
                wide = Mathf.Max(wide, Mathf.Abs(Z(p, v))); deep = Mathf.Max(deep, X(p, v));
            }
            // (fitted already: a piece worn by two looks)
            if (deep > wide * 1.1f) return;
            float middle = (least + most) / 2;
            for (int v = 0; v < n; v++)
            {
                float x = X(p, v), z = Z(p, v), r = Horizontal(p, v);
                if (Root(v) == ring && r > 1e-5f)
                {
                    float c = x / r, s = z / r, oval = 1f / Mathf.Sqrt(c * c / (BandAhead * BandAhead) + s * s / (BandAside * BandAside)), to = oval + (r - middle) * 0.35f;
                    p.Positions[v * 3] = c * to;
                    p.Positions[v * 3 + 2] = s * to;
                    p.Positions[v * 3 + 1] += 0.007f * c;
                }
                else { p.Positions[v * 3] = x + (middle - BandAhead); p.Positions[v * 3 + 1] -= 0.007f; }
            }
            p.Exact = null;
        }

        /// <summary>
        /// The straw hat: the pad ring it rests by drawn in on the head (a hand wider than it, it stood out before the forehead as a black slab), and its stitches near the straw's own colour,
        /// a hairline each: dark, a few metres off they broke up into rows of holes.
        /// </summary>
        public static void Straw(HelmetPiece p)
        {
            for (int v = 0; v < p.Vertices; v++)
            {
                byte r = p.Rgba[v * 4], g = p.Rgba[v * 4 + 1];
                if (r == 42 && g == 36) { p.Positions[v * 3] *= 0.78f; p.Positions[v * 3 + 2] *= 0.7f; }
                else if (r == 124 && g == 104) { p.Rgba[v * 4] = 178; p.Rgba[v * 4 + 1] = 149; p.Rgba[v * 4 + 2] = 92; }
                else if (r == 216 && g == 208) Cord(p.Positions, v * 3);
            }
            p.Exact = null;
        }

        // (by a point's height on the cord as made: how much lower, and how much further out, it goes)
        private static readonly float[] CordAt = { -0.113f, -0.105f, -0.094f, -0.083f, -0.070f, -0.055f, -0.038f, -0.021f, 0f }, CordDown = { 0.022f, 0.022f, 0.026f, 0.024f, 0.020f, 0.015f, 0.010f, 0.004f, 0f },
            CordOut = { 0f, 0.001f, 0.005f, 0.009f, 0.009f, 0.008f, 0.005f, 0.002f, 0f };

        /// <summary>A point of the hat's chin cord, down outside the jaw and knotted under the chin: it was made for a narrower one, ran into his cheeks and ended there.</summary>
        private static void Cord(float[] at, int v)
        {
            float y = at[v + 1];
            if (y >= 0f) return;
            int k = 1;
            while (k < CordAt.Length - 1 && CordAt[k] < y) k++;
            float share = Mathf.Clamp01((y - CordAt[k - 1]) / (CordAt[k] - CordAt[k - 1]));
            at[v + 1] = y - Mathf.Lerp(CordDown[k - 1], CordDown[k], share);
            at[v + 2] += Mathf.Clamp(at[v + 2] / 0.01f, -1f, 1f) * Mathf.Lerp(CordOut[k - 1], CordOut[k], share);
        }

        /// <summary>Whether piece <paramref name="index"/> of the looks takes a finish.</summary>
        public static bool Finished(HelmetLooks looks, int index)
        {
            HelmetPiece piece = looks.File.Pieces[index];
            string look = LookOf(piece.Key, piece.Group);
            bool first = piece.Key.EndsWith(":headgear:0", StringComparison.Ordinal);
            return piece.FitKind == "hachimaki" || piece.FitKind == "kasa" || first && (Riot(look) || QingBanner(look) || Douli(look) || MingWrap(look) || YongHelmet(look) || Galea(look) || Jingasa(look) || Kabuto(look)) || MingElite(look) || KabutoCrest(look);
        }

        /// <summary>The finish each piece truly took, by its key: "douli", "yong", "wrap", "spire" (the Ming heads only): for the tests, which read the tables and not the drawing till 12-23.</summary>
        public static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> MingDrawn = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();

        /// <summary>The finish of one piece.</summary>
        private static void Finish(HelmetLooks looks, int p)
        {
            HelmetPiece piece = looks.File.Pieces[p];
            string look = LookOf(piece.Key, piece.Group);
            bool first = piece.Key.EndsWith(":headgear:0", StringComparison.Ordinal);
            try
            {
                if (Riot(look) && first) RiotShell(looks, p);
                else if (piece.FitKind == "hachimaki") HeadBand(piece);
                else if (piece.FitKind == "kasa") Straw(piece);
                else if (YongHelmet(look) && first) { Yong(looks, p); MingDrawn[piece.Key] = "yong"; }
                else if (Douli(look) && first) { DouliShell(looks, p); MingDrawn[piece.Key] = "douli"; }
                else if (MingWrap(look) && first) { HeadWrap.Shell(looks, p, MingHead(look).Color); MingDrawn[piece.Key] = "wrap"; }
                else if (MingElite(look) && first) { MingCone(looks, p); MingHood(looks, p); MingDrawn[piece.Key] = "spire"; }
                else if (MingElite(look)) MingHood(looks, p);
                else if (Galea(look) && first) CheekGuards(looks, p);
                else if (QingBanner(look) && first) LappedFlaps(looks, p);
                else if (Jingasa(look) && first) Mon(looks, p);
                else if (Kabuto(look) && first) KabutoFinish(looks, p);
                else if (KabutoCrest(look)) Gild(looks, p);
            }
            catch (Exception e) { Debug.LogWarning("[helmets] the finish of " + piece.Key + " failed: " + e.Message); }
        }

        /// <summary>The clear visor of a look (null: none), in the bake's axes.</summary>
        public static ShellDecal.Mesh VisorOf(HelmetLooks looks, string look)
        {
            // (made on first asking, round 23: a riot look whose shell the file has; the visor is the look's radius's alone, not its piece's)
            if (looks == null || !Riot(look)) return null;
            lock (Visors)
            {
                if (!Visors.TryGetValue(looks, out var visors)) { visors = new Dictionary<string, ShellDecal.Mesh>(); Visors.Add(looks, visors); }
                if (!visors.TryGetValue(look, out ShellDecal.Mesh mesh))
                    visors[look] = mesh = looks.File.IndexOf(look + ":headgear:0") >= 0 ? Visor(looks.RadiusOf(look)) : null;
                return mesh;
            }
        }

        /// <summary>The look a piece is of: "look=riot.0" of "look=riot.0:headgear:0", "prop=crest@samurai.0" of "prop=crest@samurai.0:prop:crest:0".</summary>
        public static string LookOf(string pieceKey, string group = null)
        {
            int at = group != null ? pieceKey.LastIndexOf(":" + group + ":", StringComparison.Ordinal) : -1;
            if (at < 0) at = pieceKey.IndexOf(":headgear:", StringComparison.Ordinal);
            if (at < 0) at = pieceKey.IndexOf(":prop:", StringComparison.Ordinal);
            return at < 0 ? pieceKey : pieceKey.Substring(0, at);
        }

        // ---- editing a piece --------------------------------------------------------------------------------------------------------------------------

        private static float X(HelmetPiece p, int v) => p.Positions[v * 3];
        private static float Y(HelmetPiece p, int v) => p.Positions[v * 3 + 1];
        private static float Z(HelmetPiece p, int v) => p.Positions[v * 3 + 2];
        private static float Angle(HelmetPiece p, int v) => (float)Math.Atan2(Z(p, v), X(p, v));

        /// <summary>The piece without the triangles <paramref name="drop"/> names (by their three corners).</summary>
        private static int Drop(HelmetPiece p, Func<int, int, int, bool> drop)
        {
            var kept = new List<int>(p.Indices.Length);
            int dropped = 0;
            for (int t = 0; t + 2 < p.Indices.Length; t += 3)
            {
                if (drop(p.Indices[t], p.Indices[t + 1], p.Indices[t + 2])) { dropped++; continue; }
                kept.Add(p.Indices[t]); kept.Add(p.Indices[t + 1]); kept.Add(p.Indices[t + 2]);
            }
            p.Indices = kept.ToArray();
            return dropped;
        }

        /// <summary>Move a vertex (its normal left: the moves are small or along the surface).</summary>
        private static void Move(HelmetPiece p, int v, float x, float y, float z)
        {
            p.Positions[v * 3] = x; p.Positions[v * 3 + 1] = y; p.Positions[v * 3 + 2] = z;
        }

        /// <summary>Lay decal geometry into the piece: its points join the piece's, front faces (colour alpha 0), uv 0 unless <paramref name="uvs"/> gives them, no colour role.</summary>
        public static void Append(HelmetLooks looks, int index, ShellDecal.Mesh mesh, List<Vector2> uvs = null)
        {
            if (mesh == null || mesh.Count == 0) return;
            HelmetPiece p = looks.File.Pieces[index];
            int n0 = p.Vertices, n = n0 + mesh.Count;
            var pos = new float[n * 3]; Array.Copy(p.Positions, pos, n0 * 3);
            var nor = new float[n * 3]; Array.Copy(p.Normals, nor, n0 * 3);
            var uv = new float[n * 2]; Array.Copy(p.Uv, uv, n0 * 2);
            var rgba = new byte[n * 4]; Array.Copy(p.Rgba, rgba, n0 * 4);
            var rough = new byte[n]; Array.Copy(p.Rough, rough, n0);
            var metal = new byte[n]; Array.Copy(p.Metal, metal, n0);
            for (int i = 0; i < mesh.Count; i++)
            {
                int v = n0 + i;
                pos[v * 3] = mesh.Points[i].x; pos[v * 3 + 1] = mesh.Points[i].y; pos[v * 3 + 2] = mesh.Points[i].z;
                Vector3 nn = mesh.Normals[i].normalized;
                nor[v * 3] = nn.x; nor[v * 3 + 1] = nn.y; nor[v * 3 + 2] = nn.z;
                Color32 c = mesh.Colours[i];
                rgba[v * 4] = c.r; rgba[v * 4 + 1] = c.g; rgba[v * 4 + 2] = c.b; rgba[v * 4 + 3] = 0;
                rough[v] = mesh.Rough[i]; metal[v] = mesh.Metal[i];
                if (uvs != null) { uv[v * 2] = uvs[i].x; uv[v * 2 + 1] = uvs[i].y; }
            }
            var indices = new int[p.Indices.Length + mesh.Triangles.Count];
            Array.Copy(p.Indices, indices, p.Indices.Length);
            for (int i = 0; i < mesh.Triangles.Count; i++) indices[p.Indices.Length + i] = n0 + mesh.Triangles[i];
            p.Positions = pos; p.Normals = nor; p.Uv = uv; p.Rgba = rgba; p.Rough = rough; p.Metal = metal; p.Indices = indices; p.Vertices = n;
            p.Exact = null;
            // (the look's paint: the new points take no role, every man wears them as laid)
            var roles = new byte[n];
            for (int v = 0; v < n; v++) roles[v] = v < n0 ? looks.Role[index][v] : HelmetLooks.NoRole;
            var a = new short[n * 3]; Array.Copy(looks.A[index], a, n0 * 3);
            var w = new short[n * 3]; Array.Copy(looks.W[index], w, n0 * 3);
            looks.Role[index] = roles; looks.A[index] = a; looks.W[index] = w;
        }

        private static string RoleOf(HelmetLooks looks, int index, int v)
        {
            byte r = looks.Role[index][v];
            return r == HelmetLooks.NoRole ? null : looks.Roles[r];
        }

        private static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3 - 2 * t);
        }

        // ---- riot and SWAT -----------------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The riot helmet (wardrobe.js riotHelmet: a dome of 1.26 head radii to 0.6 pi, a neck guard flaring from 1.12 to 1.45 under it all round): the guard
        /// cut away over the face and the cheeks (kept from 112 degrees round from the front: the back and the nape), its flare drawn in to 1.27 radii; the dome's front edge lifted to the brow.
        /// </summary>
        public static void RiotShell(HelmetLooks looks, int index)
        {
            HelmetPiece p = looks.File.Pieces[index];
            float r = (float)looks.RadiusOf(LookOf(p.Key));
            if (r <= 0) r = 0.098f;
            float guardTop = -0.325f * r, guardBottom = -1.575f * r;
            bool Guard(int v) => Y(p, v) < guardTop - 0.25f * r || (Math.Abs(Y(p, v) - guardTop) < 0.003f && Horizontal(p, v) < 1.16f * r);
            int dropped = Drop(p, (a, b, c) =>
            {
                if (!(Guard(a) || Guard(b) || Guard(c))) return false;
                float th = Math.Abs((float)Math.Atan2(Z(p, a) + Z(p, b) + Z(p, c), X(p, a) + X(p, b) + X(p, c)));
                return th < 112f * Mathf.Deg2Rad;
            });
            for (int v = 0; v < p.Vertices; v++)
            {
                float y = Y(p, v);
                if (y < guardTop - 0.25f * r)
                {
                    // the guard's foot: 1.45 r drawn in to 1.27 r
                    float k = 1.27f / 1.45f;
                    Move(p, v, X(p, v) * k, y, Z(p, v) * k);
                }
                else if (!Guard(v) && y < 0.15f * r)
                {
                    // the dome's front edge to the brow: up to 0.12 r over the face, the sides and back as they were
                    float th = Math.Abs(Angle(p, v));
                    float rim = Mathf.Lerp(-0.34f * r, 0.12f * r, Smooth(80f * Mathf.Deg2Rad, 35f * Mathf.Deg2Rad, th));
                    if (y < rim) Move(p, v, X(p, v), rim, Z(p, v));
                }
            }
            p.Exact = null;
            lock (Log) Log[p.Key] = "riot shell: " + dropped + " guard triangles cut from the face, the flare drawn in, the brow lifted";
        }

        private static float Horizontal(HelmetPiece p, int v) => (float)Math.Sqrt(X(p, v) * X(p, v) + Z(p, v) * Z(p, v));

        /// <summary>
        /// The clear visor (wardrobe.js riotHelmet: a sphere of 1.3 head radii, 0.84 pi round the face, from 0.35 to 0.68 pi down, 0.02 r low; three's
        /// SphereGeometry), drawn see-through.
        /// </summary>
        public static ShellDecal.Mesh Visor(double radius)
        {
            float r = radius > 0 ? (float)radius : 0.098f, R = 1.3f * r;
            var mesh = new ShellDecal.Mesh();
            const int across = 20, down = 12;
            var tint = new Color32(159, 182, 214, 0);
            for (int j = 0; j <= down; j++)
                for (int i = 0; i <= across; i++)
                {
                    float phi = Mathf.PI * 0.58f + Mathf.PI * 0.84f * i / across, theta = Mathf.PI * 0.35f + Mathf.PI * 0.33f * j / down;
                    var n = new Vector3(-Mathf.Cos(phi) * Mathf.Sin(theta), Mathf.Cos(theta), Mathf.Sin(phi) * Mathf.Sin(theta));
                    mesh.Add(n * R + new Vector3(0, -0.02f * r, 0), n, tint, 5, 0);
                }
            for (int j = 0; j < down; j++)
                for (int i = 0; i < across; i++)
                {
                    int a = j * (across + 1) + i, b = a + 1, c = a + across + 1, d = c + 1;
                    Vector3 outward = mesh.Normals[a];
                    mesh.Tri(a, c, b, outward);
                    mesh.Tri(b, c, d, outward);
                }
            return mesh;
        }

        // ---- Ming ---------------------------------------------------------------------------------------------------------------------------------------

        /// <summary>The elite's bowl: its cone lowered 30% over the brim, eight plate seams up it with rivets, a rivet band round its foot, and a narrow brim.</summary>
        public static void MingCone(HelmetLooks looks, int index)
        {
            HelmetPiece p = looks.File.Pieces[index];
            // the bowl: the helm's own colour (and its tassel and finial over it), the coif or lace under it left
            bool Bowl(int v) { string role = RoleOf(looks, index, v); return role == "head.color" || role == "head.tassel" || role == null; }
            float foot = float.MaxValue, top = float.MinValue;
            for (int v = 0; v < p.Vertices; v++)
            {
                if (!Bowl(v)) continue;
                if (Y(p, v) > -0.05f && Horizontal(p, v) < 0.125f) foot = Math.Min(foot, Y(p, v));
                top = Math.Max(top, Y(p, v));
            }
            if (foot == float.MaxValue) return;
            float pivot = foot + 0.012f;
            for (int v = 0; v < p.Vertices; v++)
                if (Bowl(v) && Y(p, v) > pivot) Move(p, v, X(p, v), pivot + (Y(p, v) - pivot) * 0.7f, Z(p, v));
            p.Exact = null;
            float apex = pivot + (top - pivot) * 0.7f;
            var shell = new ShellDecal(p.Positions, p.Indices, Bowl);
            var mesh = new ShellDecal.Mesh();
            ShellDecal.Projection round = shell.Radial(0.1f);
            // the seams: eight, between the plates, from the foot band up to where the bowl narrows to its finial
            float seamTop = pivot + (apex - pivot) * 0.62f;
            for (int s = 0; s < 8; s++)
            {
                float a = (s + 0.5f) * Mathf.PI / 4 * 0.1f;
                var line = new List<Vector2>();
                for (float y = pivot + 0.018f; y <= seamTop; y += 0.008f) line.Add(new Vector2(a, y));
                ShellDecal.Stroke(mesh, round, line, 0.006f, 0.0007f, SeamSteel, 60, 160);
                for (float y = pivot + 0.03f; y <= seamTop - 0.005f; y += 0.022f) ShellDecal.Boss(mesh, round, a, y, 0.0032f, 0.0018f, 0.0004f, Brass, 30, 230);
            }
            // the foot band's rivets
            for (int k = 0; k < 24; k++) ShellDecal.Boss(mesh, round, k * Mathf.PI / 12 * 0.1f, pivot + 0.012f, 0.003f, 0.0016f, 0.0004f, Brass, 30, 230);
            // the brim: a narrow steel lip round the foot, a little down-turned
            Brim(mesh, shell, foot + 0.004f, 0.02f, 0.006f, new Color32(150, 154, 160, 0));
            Append(looks, index, mesh);
            lock (Log) Log[p.Key] = "ming cone: lowered 30% over y " + pivot.ToString("F3") + ", " + mesh.Count + " decal points (seams, rivets, brim)";
        }

        /// <summary>
        /// The elite's hood (the owner's photos: ming-red-mannequin, ming-split-panels-green): the brigandine hood under the cone, cloth in the coat's
        /// colour, made the Unity way over the baked flap: matte (roughness 0.9, metal 0) where the bake had it smooth; rows of round steel stud
        /// heads over it, each row set half a stud on from the last; a round coin badge on each cheek with its square hole; and a lining of a
        /// contrasting blue on its inside (the flap's own faces turned in, a hair under it), seen where the hood turns back from the face.
        /// </summary>
        public static void MingHood(HelmetLooks looks, int index)
        {
            HelmetPiece p = looks.File.Pieces[index];
            bool Hood(int v)
            {
                string role = RoleOf(looks, index, v);
                return role != null && (role.EndsWith("coif", StringComparison.Ordinal) || role.EndsWith("aventail", StringComparison.Ordinal));
            }
            int count = 0;
            float low = float.MaxValue, high = float.MinValue;
            for (int v = 0; v < p.Vertices; v++)
            {
                if (!Hood(v)) continue;
                count++;
                low = Math.Min(low, Y(p, v));
                high = Math.Max(high, Y(p, v));
                p.Rough[v] = 90;
                p.Metal[v] = 0;
            }
            if (count == 0) return;
            int hoodTris = 0;
            for (int t = 0; t + 2 < p.Indices.Length; t += 3) if (Hood(p.Indices[t]) && Hood(p.Indices[t + 1]) && Hood(p.Indices[t + 2])) hoodTris++;
            var shell = new ShellDecal(p.Positions, p.Indices, Hood);
            var mesh = new ShellDecal.Mesh();
            ShellDecal.Projection round = shell.Radial(0.1f);
            // (only the hood's outside: a ray that passes the face's opening and meets the far flap from within is not a place on it)
            ShellDecal.Projection outside = (float a, float b, out Vector3 point, out Vector3 normal) =>
            {
                float th = a / 0.1f;
                if (!round(a, b, out point, out normal)) return false;
                return point.x * Mathf.Cos(th) + point.z * Mathf.Sin(th) > 0 && normal.x * Mathf.Cos(th) + normal.z * Mathf.Sin(th) > 0;
            };
            // the studs: rows 13.5 mm apart down the hood, a stud every 8.3 degrees round (about 17 mm on the hood), 5 mm across, polished steel
            var stud = new Color32(200, 204, 210, 0);
            int studs = 0, row = 0;
            for (float y = low + 0.012f; y <= high - 0.01f; y += 0.0135f, row++)
                for (float a = -Mathf.PI * 0.1f; a < Mathf.PI * 0.1f; a += 0.0145f)
                    if (ShellDecal.Boss(mesh, outside, a + (row % 2) * 0.00725f, y, 0.0025f, 0.0016f, 0.0004f, stud, 22, 235, 6)) studs++;
            // the coin badge on each cheek: a round steel boss 24 mm across, its square hole dark
            var coin = new Color32(214, 216, 220, 0);
            float cheek = low + (high - low) * 0.42f;
            int coins = 0;
            foreach (float side in new[] { 1f, -1f })
            {
                float a = side * 1.2f * 0.1f;
                if (!ShellDecal.Boss(mesh, outside, a, cheek, 0.012f, 0.0018f, 0.0009f, coin, 18, 240, 16)) continue;
                coins++;
                const float hole = 0.0034f;
                ShellDecal.Fill(mesh, outside, new[] { new Vector2(a - hole, cheek - hole), new Vector2(a + hole, cheek - hole), new Vector2(a + hole, cheek + hole), new Vector2(a - hole, cheek + hole) },
                    0.0029f, new Color32(34, 34, 36, 0), 60, 120);
            }
            // the lining: every hood face again, a hair inside it and turned in, blue
            var lining = new Color32(74, 116, 146, 0);
            for (int t = 0; t + 2 < p.Indices.Length; t += 3)
            {
                int i0 = p.Indices[t], i1 = p.Indices[t + 1], i2 = p.Indices[t + 2];
                if (!(Hood(i0) && Hood(i1) && Hood(i2))) continue;
                Vector3 v0 = new Vector3(X(p, i0), Y(p, i0), Z(p, i0)), v1 = new Vector3(X(p, i1), Y(p, i1), Z(p, i1)), v2 = new Vector3(X(p, i2), Y(p, i2), Z(p, i2));
                Vector3 n = Vector3.Cross(v1 - v0, v2 - v0);
                if (n.sqrMagnitude < 1e-14f) continue;
                n.Normalize();
                // (the outward side: away from the head's axis)
                Vector3 mid = (v0 + v1 + v2) / 3f;
                if (n.x * mid.x + n.z * mid.z < 0) n = -n;
                int a0 = mesh.Add(v0 - n * 0.0012f, -n, lining, 90, 0), a1 = mesh.Add(v1 - n * 0.0012f, -n, lining, 90, 0), a2 = mesh.Add(v2 - n * 0.0012f, -n, lining, 90, 0);
                mesh.Tri(a0, a1, a2, -n);
            }
            Append(looks, index, mesh);
            lock (Log) Log[p.Key + "#hood"] = "ming hood: " + count + " points, " + hoodTris + " faces, y " + low.ToString("F3") + ".." + high.ToString("F3") + ", " + studs + " studs, " + coins + " coins";
        }

        /// <summary>
        /// The regular's douli (斗笠盔; the owner's rule, ming-* photos): the bake's round bowl, tuft and rolled brim replaced by a tall, steep iron
        /// kettle cone over a narrow flat brim, a riveted band round its foot and a small knob at its point, no plume. Sized from the baked bowl: the
        /// cone's foot on the bowl's at the brim, its point at least 0.165 m up the head, its brim reaching 45 mm out. Iron, a little dark and dull from the forge, both faces of the brim.
        /// </summary>
        public static void DouliShell(HelmetLooks looks, int index)
        {
            HelmetPiece p = looks.File.Pieces[index];
            if (p.Vertices == 0) return;
            // the baked brim: the widest points; the bowl just above it
            float outer = 0;
            for (int v = 0; v < p.Vertices; v++) outer = Math.Max(outer, Horizontal(p, v));
            float brimY = 0, n = 0;
            for (int v = 0; v < p.Vertices; v++) if (Horizontal(p, v) > outer * 0.92f) { brimY += Y(p, v); n++; }
            brimY /= Math.Max(1, n);
            float foot = 0;
            for (int v = 0; v < p.Vertices; v++) if (Y(p, v) > brimY + 0.012f && Y(p, v) < brimY + 0.035f) foot = Math.Max(foot, Horizontal(p, v));
            // (a hooded look's bake sits its brim 2 cm lower on the head than a bare one's: the cone is made to clear the head's crown and hair
            // either way, its point at least 0.118 up the head, over a topknot and its foot at least 0.126 out)
            if (foot < 0.08f || foot > 0.14f) foot = 0.122f;
            foot = Math.Max(foot, 0.126f);
            // (and its brim no lower than 8 mm up the head: under the hood's bake it stood a little below, and the crown came through the cone)
            brimY = Math.Max(brimY, 0.008f);
            int dropped = Drop(p, (a, b, c) => true);
            p.Exact = null;

            var iron = new Color32(122, 126, 132, 0);
            var band = new Color32(96, 99, 104, 0);
            const byte rough = 42, metal = 215;
            var mesh = new ShellDecal.Mesh();
            const int sides = 32;
            float height = Math.Max(0.125f, 0.165f - brimY), reach = 0.045f, droop = 0.006f;
            Vector3 Way(int s) { float th = 2 * Mathf.PI * s / sides; return new Vector3(Mathf.Cos(th), 0, Mathf.Sin(th)); }
            // the cone: a little full in its sides (a hammered cone, not a pyramid; at 0.3 of it the back of a crown came through half way up), from the foot to the knob's neck
            const int rings = 7;
            float[] r = new float[rings + 1], y = new float[rings + 1];
            for (int k = 0; k <= rings; k++)
            {
                float u = k / (float)rings * 0.9f;
                r[k] = foot * (1 - u);
                y[k] = brimY + height * (u + 0.5f * u * (1 - u));
            }
            int coneFirst = mesh.Count;
            for (int k = 0; k <= rings; k++)
                for (int s = 0; s < sides; s++)
                {
                    float dr = k < rings ? r[k + 1] - r[k] : r[k] - r[k - 1], dy = k < rings ? y[k + 1] - y[k] : y[k] - y[k - 1];
                    Vector3 normal = (Way(s) * dy - Vector3.up * dr).normalized;
                    mesh.Add(Way(s) * r[k] + Vector3.up * y[k], normal, iron, rough, metal);
                }
            for (int k = 0; k < rings; k++)
                for (int s = 0; s < sides; s++)
                {
                    int a = coneFirst + k * sides + s, b = coneFirst + k * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                    Vector3 outward = mesh.Normals[a];
                    mesh.Tri(a, b, d, outward);
                    mesh.Tri(a, d, c, outward);
                }
            // the knob: a small iron ball on the point, closing the cone
            Vector3 knob = Vector3.up * (y[rings] + 0.008f);
            int top = mesh.Count;
            for (int k = 0; k <= 4; k++)
                for (int s = 0; s < sides; s++)
                {
                    float ph = Mathf.PI * (0.85f - k * 0.85f / 4);
                    Vector3 nrm = Way(s) * Mathf.Sin(ph) + Vector3.up * Mathf.Cos(ph);
                    mesh.Add(knob + nrm * 0.011f, nrm, iron, rough, metal);
                }
            for (int k = 0; k < 4; k++)
                for (int s = 0; s < sides; s++)
                {
                    int a = top + k * sides + s, b = top + k * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                    mesh.Tri(a, b, d, mesh.Normals[a]);
                    mesh.Tri(a, d, c, mesh.Normals[a]);
                }
            // the brim: flat and wide, its edge a little down; both faces, the underside a hair below
            foreach (float face in new[] { 1f, -1f })
            {
                int first = mesh.Count;
                for (int s = 0; s < sides; s++)
                {
                    Vector3 up = Vector3.up * face;
                    float under = face < 0 ? -0.0025f : 0;
                    mesh.Add(Way(s) * (foot - 0.002f) + Vector3.up * (brimY + under), up, iron, rough, metal);
                    mesh.Add(Way(s) * (foot + reach) + Vector3.up * (brimY - droop + under), up, iron, rough, metal);
                }
                for (int s = 0; s < sides; s++)
                {
                    int a = first + s * 2, b = a + 1, c = first + ((s + 1) % sides) * 2, d = c + 1;
                    mesh.Tri(a, b, d, Vector3.up * face);
                    mesh.Tri(a, d, c, Vector3.up * face);
                }
            }
            // the brim's rolled edge: a thin band round it, out-facing
            {
                int first = mesh.Count;
                for (int s = 0; s < sides; s++)
                {
                    Vector3 rim = Way(s) * (foot + reach + 0.0012f);
                    mesh.Add(rim + Vector3.up * (brimY - droop + 0.0015f), Way(s), iron, rough, metal);
                    mesh.Add(rim + Vector3.up * (brimY - droop - 0.004f), Way(s), iron, rough, metal);
                }
                for (int s = 0; s < sides; s++)
                {
                    int a = first + s * 2, b = a + 1, c = first + ((s + 1) % sides) * 2, d = c + 1;
                    mesh.Tri(a, b, d, Way(s));
                    mesh.Tri(a, d, c, Way(s));
                }
            }
            // the band round the cone's foot, 14 mm, darker, with 16 rivets
            {
                int first = mesh.Count;
                for (int s = 0; s < sides; s++)
                {
                    mesh.Add(Way(s) * (foot + 0.0018f) + Vector3.up * (brimY + 0.0005f), Way(s), band, 55, 200);
                    float rr = foot * (1 - 0.014f / height * 0.9f) + 0.0018f;
                    mesh.Add(Way(s) * rr + Vector3.up * (brimY + 0.014f), Way(s), band, 55, 200);
                }
                for (int s = 0; s < sides; s++)
                {
                    int a = first + s * 2, b = a + 1, c = first + ((s + 1) % sides) * 2, d = c + 1;
                    mesh.Tri(a, b, d, Way(s));
                    mesh.Tri(a, d, c, Way(s));
                }
                var shell = new ShellDecal(ToArray(mesh.Points), mesh.Triangles.ToArray(), null);
                ShellDecal.Projection round = shell.Radial(0.1f);
                for (int k = 0; k < 16; k++) ShellDecal.Boss(mesh, round, k * Mathf.PI / 8 * 0.1f, brimY + 0.007f, 0.0026f, 0.0014f, 0.0003f, new Color32(150, 154, 160, 0), 35, 225, 6);
            }
            Append(looks, index, mesh);
            lock (Log) Log[p.Key] = "douli: the bake's " + dropped + " triangles replaced by a cone of foot " + foot.ToString("F3") + " at y " + brimY.ToString("F3") + ", " + mesh.Count + " points";
        }

        private static float[] ToArray(List<Vector3> points)
        {
            var a = new float[points.Count * 3];
            for (int i = 0; i < points.Count; i++) { a[i * 3] = points[i].x; a[i * 3 + 1] = points[i].y; a[i * 3 + 2] = points[i].z; }
            return a;
        }

        /// <summary>A brim round a bowl at height <paramref name="y"/>: <paramref name="reach"/> out from the bowl, <paramref name="fall"/> down at its edge; both faces.</summary>
        private static void Brim(ShellDecal.Mesh mesh, ShellDecal shell, float y, float reach, float fall, Color32 colour)
        {
            const int sides = 40;
            var inner = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float th = 2 * Mathf.PI * s / sides;
                var way = new Vector3(Mathf.Cos(th), 0, Mathf.Sin(th));
                inner[s] = shell.Cast(new Vector3(0, y, 0) + way, -way, out Vector3 hit, out _) ? hit : way * 0.11f + Vector3.up * y;
            }
            foreach (float face in new[] { 1f, -1f })
            {
                int first = mesh.Count;
                for (int s = 0; s < sides; s++)
                {
                    Vector3 way = new Vector3(inner[s].x, 0, inner[s].z).normalized;
                    Vector3 up = (Vector3.up * 0.95f + way * 0.3f * 1).normalized * face;
                    mesh.Add(inner[s] - way * 0.001f, up, colour, 40, 220);
                    mesh.Add(inner[s] + way * reach + Vector3.down * fall, up, colour, 40, 220);
                }
                for (int s = 0; s < sides; s++)
                {
                    int a = first + s * 2, b = a + 1, c = first + ((s + 1) % sides) * 2, d = c + 1;
                    Vector3 outward = Vector3.up * face;
                    mesh.Tri(a, b, d, outward);
                    mesh.Tri(a, d, c, outward);
                }
            }
        }

        /// <summary>勇 ("brave") in strokes on a 10 x 10 grid, x to the right, y down (the arsenals' 朱红油贴金勇字盔): マ, the box of 甬 with its stem, 力.</summary>
        public static readonly float[][] YongStrokes =
        {
            new[] { 2.6f, 0.7f, 7.2f, 0.7f, 5.4f, 2.0f },
            new[] { 4.0f, 1.5f, 5.3f, 2.3f },
            new[] { 2.6f, 2.6f, 2.6f, 5.8f },
            new[] { 2.6f, 2.6f, 7.4f, 2.6f, 7.4f, 5.8f },
            new[] { 2.6f, 4.2f, 7.4f, 4.2f },
            new[] { 5.0f, 2.6f, 5.0f, 6.9f },
            new[] { 2.6f, 5.8f, 7.4f, 5.8f },
            new[] { 1.9f, 7.0f, 8.1f, 7.0f, 7.7f, 9.5f, 6.8f, 9.1f },
            new[] { 5.0f, 7.0f, 4.6f, 8.3f, 2.2f, 9.7f },
        };

        /// <summary>勇 in gold on the front of the vermilion brimmed helmet (chinahelms.js finishes red: glyph #ecd28c).</summary>
        public static void Yong(HelmetLooks looks, int index)
        {
            HelmetPiece p = looks.File.Pieces[index];
            // the bell: above its brim
            float brim = float.MaxValue;
            for (int v = 0; v < p.Vertices; v++) if (Horizontal(p, v) > 0.14f) brim = Math.Min(brim, Y(p, v));
            float floor = (brim == float.MaxValue ? 0 : brim) + 0.012f;
            var shell = new ShellDecal(p.Positions, p.Indices, v => Y(p, v) > floor && Horizontal(p, v) < 0.125f);
            ShellDecal.Projection front = shell.Planar(new Vector3(1, floor + 0.062f, 0), Vector3.left);
            var mesh = new ShellDecal.Mesh();
            const float cell = 0.0088f;
            var glyph = new Color32(236, 210, 140, 0);
            foreach (float[] s in YongStrokes)
            {
                var line = new List<Vector2>();
                for (int k = 0; k + 1 < s.Length; k += 2) line.Add(new Vector2(-Hacs.Sim.SimSpace.Side * (s[k] - 5) * cell, (5 - s[k + 1]) * cell));   // (from his left to his right, as it is read)
                ShellDecal.Stroke(mesh, front, Dense(line, 0.004f), 0.75f * cell, 0.0007f, glyph, 35, 230);
            }
            Append(looks, index, mesh);
            lock (Log) Log[p.Key] = "勇: " + mesh.Count + " decal points";
        }

        /// <summary>A polyline with points put in so no step is over <paramref name="step"/> (each point then lands on the curved shell).</summary>
        public static List<Vector2> Dense(List<Vector2> line, float step)
        {
            var dense = new List<Vector2> { line[0] };
            for (int i = 1; i < line.Count; i++)
            {
                int n = Math.Max(1, (int)Math.Ceiling((line[i] - line[i - 1]).magnitude / step));
                for (int k = 1; k <= n; k++) dense.Add(Vector2.Lerp(line[i - 1], line[i], k / (float)n));
            }
            return dense;
        }

        // ---- Roman --------------------------------------------------------------------------------------------------------------------------------------

        /// <summary>The galea's cheek guards drawn in to the jaw: below the brow, at the sides, in up to 26% at their foot, and a little forward round the cheek.</summary>
        public static void CheekGuards(HelmetLooks looks, int index)
        {
            HelmetPiece p = looks.File.Pieces[index];
            int moved = 0;
            for (int v = 0; v < p.Vertices; v++)
            {
                float x = X(p, v), y = Y(p, v), z = Z(p, v);
                if (y > -0.004f || x < -0.07f || Math.Abs(z) < 0.05f) continue;
                float t = Smooth(-0.004f, -0.115f, y);
                float k = 1 - 0.26f * t;
                Move(p, v, x + 0.01f * t, y, z * k);
                moved++;
            }
            p.Exact = null;
            lock (Log) Log[p.Key] = "cheek guards: " + moved + " points drawn in";
        }

        // ---- Qing ----------------------------------------------------------------------------------------------------------------------------------------

        /// <summary>How far (degrees round the head) a flap is drawn over the one beside it, and over what width of its own edge it is drawn round.</summary>
        private const float FlapLap = 2.5f, FlapBand = 9f;

        /// <summary>
        /// The banner helmet's neck guard: its three flaps (behind and over each ear) lapped over one another, as on the helmets themselves
        /// (reference-images armour/qing-china-armour gilt-helmet-script-band-*: each ear flap lies over the back flap's edge, and the back flap's halves
        /// over each other). The bake cuts them a few degrees apart, and through the slits the ear and the neck showed from behind (12-19 audit). Each
        /// slit found round the coif (an uncovered run under 10 degrees; the face's opening is far wider) is closed by drawing the flap nearer the face
        /// round past it by <see cref="FlapLap"/>, its moved edge 2 mm out so it lies over the other.
        /// </summary>
        public static void LappedFlaps(HelmetLooks looks, int index)
        {
            HelmetPiece p = looks.File.Pieces[index];
            bool Coif(int v) => RoleOf(looks, index, v) == "head.coif";
            float Deg(int v) => Angle(p, v) * Mathf.Rad2Deg;
            // the coif's cover round the head, in half degrees, level by level (a centimetre apart) by the triangles crossing each level: the slits are
            // its uncovered runs under 10 degrees (the face's opening is far wider), as (from, to) in degrees, `to` past `from` going round
            const int Bins = 720;
            int Bin(float deg) => ((int)Math.Floor((deg + 180f) * 2f) % Bins + Bins) % Bins;
            float top = float.MinValue, bottom = float.MaxValue;
            for (int v = 0; v < p.Vertices; v++) if (Coif(v)) { top = Math.Max(top, Y(p, v)); bottom = Math.Min(bottom, Y(p, v)); }
            var slits = new List<(float from, float to)>();
            var cover = new bool[Bins];
            for (float level = top - 0.005f; level > bottom; level -= 0.01f)
            {
                Array.Clear(cover, 0, Bins);
                int covered = 0;
                for (int t = 0; t + 2 < p.Indices.Length; t += 3)
                {
                    int a = p.Indices[t], b = p.Indices[t + 1], c = p.Indices[t + 2];
                    if (!Coif(a) || !Coif(b) || !Coif(c)) continue;
                    float ya = Y(p, a), yb = Y(p, b), yc = Y(p, c);
                    if (Math.Min(ya, Math.Min(yb, yc)) > level || Math.Max(ya, Math.Max(yb, yc)) < level) continue;
                    float da = Deg(a), db = Deg(b), dc = Deg(c);
                    float lo = Math.Min(da, Math.Min(db, dc)), hi = Math.Max(da, Math.Max(db, dc));
                    if (hi - lo > 30f) continue;
                    for (int k = Bin(lo); ; k = (k + 1) % Bins) { if (!cover[k]) { cover[k] = true; covered++; } if (k == Bin(hi)) break; }
                }
                if (covered < Bins / 2) continue;
                int start = Array.IndexOf(cover, true);
                for (int i = 1; i <= Bins; i++)
                {
                    int k = (start + i) % Bins;
                    if (cover[k]) continue;
                    int run = 0;
                    while (!cover[(k + run) % Bins] && run < Bins) run++;
                    if (run < 20)
                    {
                        float from = k / 2f - 180f, to = from + run / 2f;
                        if (!slits.Exists(g => Math.Abs(Wrap((g.from + g.to) / 2f - (from + to) / 2f)) < 2f)) slits.Add((from, to));
                    }
                    i += run;
                }
            }
            int moved = 0;
            foreach (var (from, to) in slits)
            {
                float middle = (from + to) / 2f;
                float width = to - from;
                // (the flap nearer the face laps over: the one at `from` if it lies nearer the front, else the one at `to`; straight behind, the one at `from`)
                float edge = Math.Abs(Wrap(from)) < Math.Abs(Wrap(to)) - 0.1f || Math.Abs(Math.Abs(Wrap(middle)) - 180f) < 3f ? from : to;
                float way = edge == from ? 1f : -1f;
                // (the flap only, down to its edge's foot: the collar under the flaps is whole round there)
                float foot = float.MaxValue;
                for (int v = 0; v < p.Vertices; v++) if (Coif(v) && Math.Abs(Wrap(Deg(v) - edge)) < 0.6f) foot = Math.Min(foot, Y(p, v));
                for (int v = 0; v < p.Vertices; v++)
                {
                    if (!Coif(v) || Y(p, v) < foot - 0.002f) continue;
                    float off = Wrap(Deg(v) - edge) * way; // how far round the flap's own edge, back into it (negative inside the flap)
                    if (off > 0.5f || off < -FlapBand) continue;
                    float w = Smooth(-FlapBand, 0f, Math.Min(0f, off));
                    float turn = way * (width + FlapLap) * w * Mathf.Deg2Rad;
                    float x = X(p, v), z = Z(p, v);
                    float r = (float)Math.Sqrt(x * x + z * z), a = (float)Math.Atan2(z, x) + turn;
                    float rr = r + 0.002f * w;
                    Move(p, v, rr * (float)Math.Cos(a), Y(p, v), rr * (float)Math.Sin(a));
                    moved++;
                }
            }
            p.Exact = null;
            lock (Log) Log[p.Key] = "lapped flaps: " + slits.Count + " slits closed, " + moved + " points drawn round";
        }

        private static float Wrap(float deg) => ((deg + 180f) % 360f + 360f) % 360f - 180f;

        // ---- Japanese ----------------------------------------------------------------------------------------------------------------------------------

        /// <summary>A mon in gold on the jingasa's front (Takeda-bishi: four lozenges in a lozenge), the bake's flat disc inside the hat left out.</summary>
        public static void Mon(HelmetLooks looks, int index)
        {
            HelmetPiece p = looks.File.Pieces[index];
            bool Disc(int v) => RoleOf(looks, index, v) == "head.gold";
            Drop(p, (a, b, c) => Disc(a) && Disc(b) && Disc(c));
            // the hat's shell: its own colour (the cone)
            var shell = new ShellDecal(p.Positions, p.Indices, v => RoleOf(looks, index, v) == "head.color");
            float top = float.MinValue;
            for (int v = 0; v < p.Vertices; v++) if (RoleOf(looks, index, v) == "head.color") top = Math.Max(top, Y(p, v));
            // (the decal's centre: the cone met from in front and above, half way out)
            ShellDecal.Projection front = shell.Planar(new Vector3(0.1f, top + 0.3f, 0), new Vector3(0, -1, 0));
            var mesh = new ShellDecal.Mesh();
            const float W = 0.042f, H = 0.028f, g = 0.003f;
            foreach (Vector2 c in new[] { new Vector2(0, H / 2), new Vector2(0, -H / 2), new Vector2(W / 2, 0), new Vector2(-W / 2, 0) })
            {
                float hw = W / 2 - g, hh = H / 2 - g * H / W;
                var lozenge = new List<Vector2> { c + new Vector2(0, hh), c + new Vector2(-hw, 0), c + new Vector2(0, -hh), c + new Vector2(hw, 0) };
                ShellDecal.Fill(mesh, front, lozenge, 0.0008f, Gilt, 30, 230);
            }
            Append(looks, index, mesh);
            lock (Log) Log[p.Key] = "mon: " + mesh.Count + " decal points";
        }

        /// <summary>A kabuto's crest (maedate, kuwagata) gilt whatever the kit's gold (B #6: gilt rivets and crest): no colour role, gold, smooth.</summary>
        public static void Gild(HelmetLooks looks, int index)
        {
            HelmetPiece p = looks.File.Pieces[index];
            for (int v = 0; v < p.Vertices; v++)
            {
                looks.Role[index][v] = HelmetLooks.NoRole;
                p.Rgba[v * 4] = Gilt.r; p.Rgba[v * 4 + 1] = Gilt.g; p.Rgba[v * 4 + 2] = Gilt.b;
                p.Rough[v] = 30; p.Metal[v] = 240;
            }
            lock (Log) Log[p.Key] = "crest gilt";
        }

        /// <summary>The kabuto: its lacquer at smoothness 0.7, its gilt at 0.65, and a row of gilt rivets round the bowl over the brim.</summary>
        public static void KabutoFinish(HelmetLooks looks, int index)
        {
            HelmetPiece p = looks.File.Pieces[index];
            float bowlTop = float.MinValue;
            for (int v = 0; v < p.Vertices; v++)
            {
                string role = RoleOf(looks, index, v);
                if (role == "head.color") p.Rough[v] = 30;
                else if (role == "head.gold") { p.Rough[v] = 35; p.Metal[v] = 240; }
                if (role == "head.color" || role == "head.gold") bowlTop = Math.Max(bowlTop, Y(p, v));
            }
            var shell = new ShellDecal(p.Positions, p.Indices, v => Y(p, v) > -0.03f && Horizontal(p, v) < 0.13f);
            ShellDecal.Projection round = shell.Radial(0.1f);
            var mesh = new ShellDecal.Mesh();
            // (the hoshi: rows of rivet heads up the bowl's plates, gilt)
            for (int row = 0; row < 3; row++)
                for (int k = 0; k < 32; k++)
                    ShellDecal.Boss(mesh, round, (k + row * 0.5f) * Mathf.PI / 16 * 0.1f, bowlTop - 0.07f + row * 0.022f, 0.0026f, 0.0016f, 0.0004f, Gilt, 30, 235, 6);
            Append(looks, index, mesh);
            lock (Log) Log[p.Key] = "kabuto: lacquer 0.7, gilt 0.65, " + mesh.Count + " rivet points";
        }
    }
}
