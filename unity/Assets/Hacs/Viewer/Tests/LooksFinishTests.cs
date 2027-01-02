using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Fable review 1, part B (second pass): the Unity look's finish on the kits. Behaviour, not pixels: the decals land on their shells, the riot helmet's
    /// guard is off the face and it has its visor, the Ming cone is lower, the gear joins the skinned mesh consistently, the polymer, lacquer and
    /// overlap numbers, the scutum's motif and the rattan face, the segmentata tile's hoops, the boot's colour.
    /// </summary>
    public class LooksFinishTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static HelmetLooks FreshLooks() => HelmetLooks.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmlooks.bytes")), File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmlooks-paint.bytes")));

        private static int PieceOf(HelmetLooks looks, string key)
        {
            for (int p = 0; p < looks.File.Pieces.Length; p++) if (looks.File.Pieces[p].Key == key) return p;
            return -1;
        }

        private static void AssertConsistent(HelmetLooks looks, int p)
        {
            HelmetPiece piece = looks.File.Pieces[p];
            int n = piece.Vertices;
            Assert.AreEqual(n * 3, piece.Positions.Length, piece.Key + " positions");
            Assert.AreEqual(n * 3, piece.Normals.Length, piece.Key + " normals");
            Assert.AreEqual(n * 2, piece.Uv.Length, piece.Key + " uv");
            Assert.AreEqual(n * 4, piece.Rgba.Length, piece.Key + " colours");
            Assert.AreEqual(n, piece.Rough.Length);
            Assert.AreEqual(n, piece.Metal.Length);
            Assert.AreEqual(n, looks.Role[p].Length, piece.Key + " roles");
            Assert.AreEqual(n * 3, looks.A[p].Length);
            Assert.AreEqual(n * 3, looks.W[p].Length);
            Assert.AreEqual(0, piece.Indices.Length % 3);
            foreach (int i in piece.Indices) Assert.That(i >= 0 && i < n, piece.Key + " index in range");
            for (int k = 0; k < piece.Positions.Length; k++) Assert.IsFalse(float.IsNaN(piece.Positions[k]), piece.Key + " no NaN");
        }

        // ---- ShellDecal -----------------------------------------------------------------------------------------------------------------------------------

        /// <summary>A UV sphere of radius <paramref name="r"/> (x, y, z points, triangles).</summary>
        private static (float[] p, int[] i) Sphere(float r, int across = 24, int down = 16)
        {
            var p = new List<float>();
            var idx = new List<int>();
            for (int j = 0; j <= down; j++)
                for (int k = 0; k <= across; k++)
                {
                    float th = Mathf.PI * j / down, ph = 2 * Mathf.PI * k / across;
                    p.Add(r * Mathf.Sin(th) * Mathf.Cos(ph)); p.Add(r * Mathf.Cos(th)); p.Add(r * Mathf.Sin(th) * Mathf.Sin(ph));
                }
            for (int j = 0; j < down; j++)
                for (int k = 0; k < across; k++)
                {
                    int a = j * (across + 1) + k, b = a + 1, c = a + across + 1, d = c + 1;
                    idx.Add(a); idx.Add(c); idx.Add(b); idx.Add(b); idx.Add(c); idx.Add(d);
                }
            return (p.ToArray(), idx.ToArray());
        }

        [Test]
        public void ADecalLandsOnTheShellAHairOffIt()
        {
            var (p, i) = Sphere(0.1f);
            var shell = new ShellDecal(p, i);
            Assert.IsTrue(shell.Cast(new Vector3(1, 0, 0), Vector3.left, out Vector3 hit, out Vector3 n));
            Assert.AreEqual(0.1f, hit.x, 0.002f, "the sphere's front");
            Assert.Greater(n.x, 0.95f, "the normal faces the ray's origin");
            var mesh = new ShellDecal.Mesh();
            ShellDecal.Projection front = shell.Planar(new Vector3(1, 0, 0), Vector3.left);
            Assert.NotNull(front);
            Assert.IsTrue(ShellDecal.Stroke(mesh, front, new List<Vector2> { new Vector2(-0.03f, 0), new Vector2(0, 0.02f), new Vector2(0.03f, 0) }, 0.006f, 0.001f, Color.white, 30, 200));
            Assert.IsTrue(ShellDecal.Boss(mesh, shell.Radial(0.1f), 0.01f, 0.02f, 0.004f, 0.002f, 0.0005f, Color.white, 30, 200));
            Assert.Greater(mesh.Count, 10);
            foreach (Vector3 v in mesh.Points) Assert.AreEqual(0.1f, v.magnitude, 0.0045f, "on the shell, a hair off it");
            foreach (int t in mesh.Triangles) Assert.Less(t, mesh.Count);
            // every triangle faces out
            for (int t = 0; t < mesh.Triangles.Count; t += 3)
            {
                Vector3 a = mesh.Points[mesh.Triangles[t]], b = mesh.Points[mesh.Triangles[t + 1]], c = mesh.Points[mesh.Triangles[t + 2]];
                Vector3 face = Vector3.Cross(b - a, c - a);
                if (face.sqrMagnitude < 1e-14f) continue;
                Assert.Greater(Vector3.Dot(face, (a + b + c) / 3), 0, "wound outward");
            }
            Assert.IsFalse(shell.Cast(new Vector3(1, 0.5f, 0), Vector3.left, out _, out _), "a miss is a miss");
        }

        // ---- the headgear -------------------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// (round 23, the Mono heap) Looks read lazily: a piece is read and finished on its first use, the same arrays as the whole file finished at once
        /// (the looks identical), every finished kind checked and plain pieces too; pieces no one asks for stay unread; a piece's paint comes with it.
        /// </summary>
        [Test]
        public void ALazyPieceIsReadAndFinishedOnFirstUseAsTheWholeFileIs()
        {
            byte[] meshes = File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmlooks.bytes"));
            byte[] paint = File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmlooks-paint.bytes"));
            HelmetLooks eager = HelmetLooks.FromBytes(meshes, paint);
            HelmetLookDress.Apply(eager);
            HelmetLooks lazy = HelmetLooks.Lazily(meshes, paint);
            Assert.IsTrue(lazy.Lazy, "the looks file is packed, so read lazily");
            HelmetLookDress.Apply(lazy);
            foreach (HelmetPiece piece in lazy.File.Pieces) Assert.IsTrue(piece.Unread, piece.Key + " unread before use");
            var asked = new List<int>();
            var finished = new HashSet<string>();
            for (int p = 0; p < lazy.File.Pieces.Length; p++)
            {
                if (!HelmetLookDress.Finished(lazy, p)) continue;
                string kind = HelmetLookDress.LookOf(lazy.File.Pieces[p].Key, lazy.File.Pieces[p].Group);
                kind = kind.Substring(0, Math.Max(kind.IndexOf('.'), 0));
                if (finished.Add(kind)) asked.Add(p);
            }
            Assert.GreaterOrEqual(asked.Count, 6, "a piece of each finish");
            for (int p = 0, plain = 0; p < lazy.File.Pieces.Length && plain < 4; p += 97) if (!HelmetLookDress.Finished(lazy, p)) { asked.Add(p); plain++; }
            // (half asked one by one, the rest warmed on workers, as a battle's open does)
            int half = asked.Count / 2;
            for (int k = 0; k < half; k++) Assert.AreEqual(eager.File.Pieces[asked[k]].Vertices, lazy.File.Pieces[asked[k]].Vertices);
            lazy.Warm(asked.GetRange(half, asked.Count - half));
            lazy.Settle();
            foreach (int p in asked)
            {
                HelmetPiece a = eager.File.Pieces[p], b = lazy.File.Pieces[p];
                Assert.IsFalse(b.Unread, b.Key + " read");
                CollectionAssert.AreEqual(a.Positions, b.Positions, b.Key + " positions");
                CollectionAssert.AreEqual(a.Normals, b.Normals, b.Key + " normals");
                CollectionAssert.AreEqual(a.Uv, b.Uv, b.Key + " uv");
                CollectionAssert.AreEqual(a.Rgba, b.Rgba, b.Key + " colours");
                CollectionAssert.AreEqual(a.Rough, b.Rough, b.Key + " rough");
                CollectionAssert.AreEqual(a.Metal, b.Metal, b.Key + " metal");
                CollectionAssert.AreEqual(a.Indices, b.Indices, b.Key + " indices");
                CollectionAssert.AreEqual(a.Exact, b.Exact, b.Key + " exact");
                // (a tied hat's cords, cut out as it is finished: the same eager or lazy)
                HelmetPiece ca = ChinCord.CordOf(a), cb = ChinCord.CordOf(b);
                Assert.AreEqual(ca == null, cb == null, b.Key + " cords cut");
                if (ca != null)
                {
                    CollectionAssert.AreEqual(ca.Positions, cb.Positions, b.Key + " cord positions");
                    CollectionAssert.AreEqual(ca.Normals, cb.Normals, b.Key + " cord normals");
                    CollectionAssert.AreEqual(ca.Rgba, cb.Rgba, b.Key + " cord colours");
                    CollectionAssert.AreEqual(ca.Indices, cb.Indices, b.Key + " cord indices");
                }
                CollectionAssert.AreEqual(eager.Role[p], lazy.Role[p], b.Key + " roles");
                CollectionAssert.AreEqual(eager.A[p], lazy.A[p], b.Key + " black");
                CollectionAssert.AreEqual(eager.W[p], lazy.W[p], b.Key + " white");
                Assert.AreEqual(eager.TintRole[p], lazy.TintRole[p]);
                AssertConsistent(lazy, p);
            }
            int unread = 0;
            foreach (HelmetPiece piece in lazy.File.Pieces) if (piece.Unread) unread++;
            Assert.AreEqual(lazy.File.Pieces.Length - asked.Count, unread, "only the pieces asked for are read");
            Assert.NotNull(HelmetLookDress.VisorOf(lazy, "look=riot.0"), "the riot visor, made without its piece read");
            // (the packed bytes let go at a settle where they can be had again, and fetched for a piece read after it)
            int fetched = 0;
            HelmetLooks again = HelmetLooks.Lazily(meshes, paint, () => { fetched++; return meshes; });
            HelmetLookDress.Apply(again);
            again.Warm(new[] { asked[0] });
            again.Settle();
            int late = asked[asked.Count - 1];
            CollectionAssert.AreEqual(eager.File.Pieces[late].Positions, again.File.Pieces[late].Positions, "a piece read after the settle");
            Assert.AreEqual(1, fetched, "the packed file fetched again once");
            Debug.Log("[looks] lazy: " + asked.Count + " pieces read and finished (" + string.Join(", ", finished) + "), " + unread + " unread, equal to the whole file finished");
        }

        [Test]
        public void TheRiotHelmetIsOpenAtTheFaceAndHasAClearVisor()
        {
            HelmetLooks looks = FreshLooks();
            int p = PieceOf(looks, "look=riot.0:headgear:0");
            Assert.GreaterOrEqual(p, 0, "the riot look");
            HelmetPiece before = FreshLooks().File.Pieces[p];
            HelmetLookDress.Apply(looks);
            HelmetPiece after = looks.File.Pieces[p];
            AssertConsistent(looks, p);
            float r = (float)looks.RadiusOf("look=riot.0");
            int Front(HelmetPiece piece)
            {
                int n = 0;
                for (int t = 0; t < piece.Indices.Length; t += 3)
                {
                    Vector3 c = Vector3.zero;
                    for (int k = 0; k < 3; k++) { int v = piece.Indices[t + k]; c += new Vector3(piece.Positions[v * 3], piece.Positions[v * 3 + 1], piece.Positions[v * 3 + 2]); }
                    c /= 3;
                    // over the face: in front, under the brow
                    if (c.x > 0.06f && Mathf.Abs(c.z) < 0.06f && c.y < -0.05f * r) n++;
                }
                return n;
            }
            Assert.Greater(Front(before), 0, "the baked guard closes over the face");
            Assert.AreEqual(0, Front(after), "nothing over the face now");
            ShellDecal.Mesh visor = HelmetLookDress.VisorOf(looks, "look=riot.0");
            Assert.NotNull(visor, "the visor");
            Assert.NotNull(HelmetLookDress.VisorOf(looks, "look=swat.0"), "the SWAT's too");
            Assert.Greater(visor.Triangles.Count, 100);
            foreach (Vector3 v in visor.Points) Assert.Greater(v.x, 0f, "the visor is in front");
            Assert.IsNull(HelmetLookDress.VisorOf(looks, "look=legionary.0"));
            // once only
            int vertices = after.Vertices, indices = after.Indices.Length;
            HelmetLookDress.Apply(looks);
            Assert.AreEqual(vertices, looks.File.Pieces[p].Vertices);
            Assert.AreEqual(indices, looks.File.Pieces[p].Indices.Length);
        }

        [Test]
        public void TheMingConeIsLower_AndTheRegularsBrimmedHelmetIsTheIronDouli()
        {
            HelmetLooks fresh = FreshLooks(), looks = FreshLooks();
            HelmetLookDress.Apply(looks);
            foreach (string key in new[] { "look=mingElite.0:headgear:0", "look=mingElite.3:headgear:0" })
            {
                int p = PieceOf(looks, key);
                Assert.GreaterOrEqual(p, 0, key);
                AssertConsistent(looks, p);
                float Top(HelmetPiece piece, int count) { float top = float.MinValue; for (int v = 0; v < count; v++) top = Math.Max(top, piece.Positions[v * 3 + 1]); return top; }
                float was = Top(fresh.File.Pieces[p], fresh.File.Pieces[p].Vertices), now = Top(looks.File.Pieces[p], fresh.File.Pieces[p].Vertices);
                Assert.Less(now, was - 0.05f, key + ": the cone lowered");
                Assert.Greater(looks.File.Pieces[p].Vertices, fresh.File.Pieces[p].Vertices + 200, key + ": seams, rivets, brim");
            }
            // (the owner's rule 12-23: every regular in the iron douli; the vermilion helmet with the 勇 was this look's)
            Assert.IsTrue(HelmetLookDress.Douli("look=mingBrigandine.0"));
            Assert.IsFalse(HelmetLookDress.YongHelmet("look=mingBrigandine.0"));
            int hat = PieceOf(looks, "look=mingBrigandine.0:headgear:0");
            AssertConsistent(looks, hat);
            HelmetPiece y = looks.File.Pieces[hat];
            for (int v = 0; v < y.Vertices; v++) Assert.IsFalse(y.Rgba[v * 4] == 236 && y.Rgba[v * 4 + 1] == 210, "no gilt glyph");
        }

        [Test]
        public void TheGaleaCheeksHugTheJawAndTheJapaneseAreGilt()
        {
            HelmetLooks fresh = FreshLooks(), looks = FreshLooks();
            HelmetLookDress.Apply(looks);
            int g = PieceOf(looks, "look=legionary.0:headgear:0");
            AssertConsistent(looks, g);
            float Widest(HelmetPiece piece) { float w = 0; for (int v = 0; v < piece.Vertices; v++) if (piece.Positions[v * 3 + 1] < -0.08f) w = Math.Max(w, Math.Abs(piece.Positions[v * 3 + 2])); return w; }
            Assert.Less(Widest(looks.File.Pieces[g]), Widest(fresh.File.Pieces[g]) * 0.85f, "the cheek guards drawn in at the jaw");
            int jingasa = PieceOf(looks, "look=ashigaru.0:headgear:0");
            AssertConsistent(looks, jingasa);
            Assert.Greater(looks.File.Pieces[jingasa].Vertices, fresh.File.Pieces[jingasa].Vertices, "the mon");
            int kabuto = PieceOf(looks, "look=samurai.0:headgear:0");
            AssertConsistent(looks, kabuto);
            HelmetPiece k = looks.File.Pieces[kabuto];
            for (int v = 0; v < fresh.File.Pieces[kabuto].Vertices; v++)
                if (looks.Role[kabuto][v] != HelmetLooks.NoRole && looks.Roles[looks.Role[kabuto][v]] == "head.color") Assert.AreEqual(30, k.Rough[v], "lacquer at smoothness 0.7");
            int crest = PieceOf(looks, "prop=crest@samurai.0:prop:crest:0");
            if (crest >= 0)
            {
                HelmetPiece c = looks.File.Pieces[crest];
                for (int v = 0; v < c.Vertices; v++)
                {
                    Assert.AreEqual(HelmetLooks.NoRole, looks.Role[crest][v], "the crest gilt whatever the kit's gold");
                    Assert.AreEqual(HelmetLookDress.Gilt.r, c.Rgba[v * 4]);
                }
            }
            Assert.AreEqual("prop=crest@samurai.0", HelmetLookDress.LookOf("prop=crest@samurai.0:prop:crest:0", "prop:crest"));
            Assert.AreEqual("look=riot.0", HelmetLookDress.LookOf("look=riot.0:headgear:0", "headgear"));
        }

        // ---- the armour ---------------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void PolymerPadsLacquerAndTheirNumbers()
        {
            SplitMaterials.Look steel = SplitMaterials.LookOf(SplitRole.Steel, null, false, false);
            SplitMaterials.Look pad = ArmourFinish.Finish(steel, SplitRole.Steel, "riot", false, out double official);
            Assert.AreEqual(0, pad.Metalness);
            Assert.AreEqual(0.5, pad.Roughness, 1e-9, "smoothness 0.5");
            Assert.AreEqual(0.5, official, 1e-9);
            SplitMaterials.Look plate = ArmourFinish.Finish(steel, SplitRole.Steel, "plate", false, out double none);
            Assert.AreEqual(steel.Metalness, plate.Metalness, "plate stays steel");
            Assert.IsTrue(double.IsNaN(none));
            var tile = new SplitMaterials.Look { Mode = 2, Metalness = 1, Roughness = SplitMaterials.Polish };
            SplitMaterials.Look lacquer = ArmourFinish.Finish(tile, SplitRole.Tile, "samurai", false, out _, "kozane");
            Assert.AreEqual(0.3, lacquer.Roughness, 1e-9, "lacquer at smoothness 0.7");
            Assert.LessOrEqual(lacquer.Metalness, SplitMaterials.LacquerMetalness);
            var matte = new SplitMaterials.Look { Mode = 2, Metalness = 0, Roughness = 1 };
            Assert.AreEqual(1, ArmourFinish.Finish(matte, SplitRole.Tile, "samurai", false, out _, "kozane").Roughness, "a matte kit is left");
            Assert.AreEqual(SplitMaterials.Polish, ArmourFinish.Finish(tile, SplitRole.Tile, "plate", false, out _, "plate").Roughness, "a steel tile is left");
        }

        [Test]
        public void APointUnderAnotherLayerIsShadedAndAnOpenOneIsNot()
        {
            // two flat 5 x 5 grids 1 cm apart, both facing +z, the upper over the lower's left half only
            var p = new List<float>();
            var n = new List<float>();
            for (int layer = 0; layer < 2; layer++)
                for (int i = 0; i < 9; i++)
                    for (int j = 0; j < 9; j++)
                    {
                        float x = (i - 4) * 0.01f + (layer == 1 ? -0.05f : 0), y = (j - 4) * 0.01f;
                        p.Add(x); p.Add(y); p.Add(layer * 0.01f);
                        n.Add(0); n.Add(0); n.Add(1);
                    }
            float[] occlusion = ArmourFinish.Overlap(p.ToArray(), n.ToArray());
            int Lower(int i, int j) => i * 9 + j;
            Assert.Less(occlusion[Lower(1, 4)], 0.6f, "under the upper layer");
            Assert.AreEqual(1f, occlusion[Lower(8, 4)], 1e-6f, "in the open");
            Assert.AreEqual(1f, occlusion[81 + 4 * 9 + 4], 1e-6f, "the upper layer itself is open");
            foreach (float o in occlusion) Assert.That(o >= ArmourFinish.Darkest - 1e-6f && o <= 1f);
            // a point's own sheet's far side (a thin shell's back, facing away) does not shade it
            float[] shell = ArmourFinish.Overlap(new float[] { 0, 0, 0, 0, 0, 0.005f }, new float[] { 0, 0, 1, 0, 0, -1 });
            Assert.AreEqual(1f, shell[0], 1e-6f);
        }

        /// <summary>A plain body for the gear: a cylinder torso (radius 0.15 m from y 0.9 to 1.5), a belt band at 1.0, the skin region at the neck.</summary>
        private static ArmourPaint Torso(string kind)
        {
            var pos = new List<float>(); var nor = new List<float>(); var regions = new List<string>(); var idx = new List<int>();
            const int around = 24, up = 12;
            for (int j = 0; j <= up; j++)
                for (int k = 0; k <= around; k++)
                {
                    float a = 2 * Mathf.PI * k / around, y = 0.9f + 0.6f * j / up;
                    pos.Add(0.15f * Mathf.Cos(a)); pos.Add(y); pos.Add(0.15f * Mathf.Sin(a));
                    nor.Add(Mathf.Cos(a)); nor.Add(0); nor.Add(Mathf.Sin(a));
                    regions.Add(j == up ? "skin" : Mathf.Abs(y - 1.0f) < 0.03f ? (kind == "segmentata" ? "gold" : "belt") : "kit");
                }
            for (int j = 0; j < up; j++)
                for (int k = 0; k < around; k++)
                {
                    int a = j * (around + 1) + k, b = a + 1, c = a + around + 1, d = c + 1;
                    idx.Add(a); idx.Add(b); idx.Add(c); idx.Add(b); idx.Add(d); idx.Add(c);
                }
            int n = regions.Count;
            var bones = new int[n * 4]; var weights = new float[n * 4];
            for (int v = 0; v < n; v++) { bones[v * 4] = v % 7; weights[v * 4] = 1; }
            var final = new FitFinal
            {
                Vertices = n, Positions = pos.ToArray(), Normals = nor.ToArray(), Uvs = new float[n * 2], Indices = idx.ToArray(), Regions = regions.ToArray(),
                SkinIndex = bones, SkinWeight = weights,
            };
            var colours = new float[n * 3];
            for (int i = 0; i < colours.Length; i++) colours[i] = 0.5f;
            var steel = new bool[n]; var skin = new bool[n];
            for (int v = 0; v < n; v++) skin[v] = regions[v] == "skin";
            return new ArmourPaint { Final = final, Kind = kind, Colors = colours, SteelMask = steel, SkinMask = skin, Parts = SplitParts.Of(final.Indices, final.Uvs, steel, skin) };
        }

        [Test]
        public void TheGearJoinsTheSkinnedMeshWholeAndRidesItsNearestBones()
        {
            foreach (string kind in new[] { "plateCarrier", "riot", "heavyRiot", "segmentata" })
            {
                ArmourPaint paint = Torso(kind);
                int n0 = paint.Final.Vertices, parts0 = paint.Parts.Worn.Length + paint.Parts.Steel.Length;
                int added = KitGear.Add(paint, 1.8f);
                Assert.Greater(added, 0, kind + ": gear laid");
                FitFinal f = paint.Final;
                Assert.AreEqual(n0 + added, f.Vertices, kind);
                Assert.AreEqual(f.Vertices * 3, f.Positions.Length);
                Assert.AreEqual(f.Vertices * 3, f.Normals.Length);
                Assert.AreEqual(f.Vertices * 2, f.Uvs.Length);
                Assert.AreEqual(f.Vertices * 4, f.SkinIndex.Length);
                Assert.AreEqual(f.Vertices * 4, f.SkinWeight.Length);
                Assert.AreEqual(f.Vertices, f.Regions.Length);
                Assert.AreEqual(f.Vertices * 3, paint.Colors.Length);
                Assert.AreEqual(f.Vertices, paint.SteelMask.Length);
                Assert.AreEqual(f.Vertices, paint.SkinMask.Length);
                Assert.AreEqual(f.Indices.Length / 3, paint.Parts.TriangleTarget.Length);
                Assert.Greater(paint.Parts.Worn.Length + paint.Parts.Steel.Length, parts0, kind + ": in the parts");
                foreach (int i in paint.Parts.Worn) Assert.Less(i, f.Vertices);
                for (int v = n0; v < f.Vertices; v++)
                {
                    Assert.AreEqual("gear", f.Regions[v]);
                    Assert.AreEqual(1f, f.SkinWeight[v * 4], 1e-6f, "an armour point's weights");
                    // on or near the body's surface (pouches stand out a few cm; the straps hang to the thighs)
                    float r = Mathf.Sqrt(f.Positions[v * 3] * f.Positions[v * 3] + f.Positions[v * 3 + 2] * f.Positions[v * 3 + 2]);
                    Assert.That(r > 0.13f && r < 0.25f, kind + ": on the body, " + r);
                }
            }
            Assert.AreEqual(0, KitGear.Add(Torso("plate"), 1.8f), "plate carries none here");
        }

        [Test]
        public void TheRiotKitIsMattBlack()
        {
            ArmourPaint paint = Torso("riot");
            ArmourFinish.Darken(paint);
            Assert.AreEqual(0.5f * ArmourFinish.RiotBlack, paint.Colors[0], 1e-6f);
            int skin = Array.IndexOf(paint.Final.Regions, "skin");
            Assert.AreEqual(0.5f, paint.Colors[skin * 3], 1e-6f, "the skin is left");
            ArmourPaint plate = Torso("plate");
            ArmourFinish.Darken(plate);
            Assert.AreEqual(0.5f, plate.Colors[0], 1e-6f, "other kits are left");
        }

        // ---- shields, tile, boots ---------------------------------------------------------------------------------------------------------------------

        [Test]
        public void TheScutumHasItsMotifAndTheRattanFaceIsApart()
        {
            WeaponMeshFile file = WeaponMeshFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Weapons", "weaponmeshes.bytes")));
            WeaponMeshFile.Entry scutum = file.Entries[file.IndexOf(ShieldFaces.Scutum, 1)];
            WeaponMeshFile.Entry drawn = WeaponMeshes.Drawn(scutum);
            Assert.Greater(drawn.Vertices, scutum.Vertices + 100, "the wings and bolt");
            int yellow = 0;
            for (int v = scutum.Vertices; v < drawn.Vertices; v++)
            {
                if (drawn.Rgba[v * 4] == ShieldFaces.Yellow.r && drawn.Rgba[v * 4 + 1] == ShieldFaces.Yellow.g) yellow++;
                Assert.Greater(drawn.Normals[v * 3 + 2], 0f, "on the front, facing out");
            }
            Assert.AreEqual(drawn.Vertices - scutum.Vertices, yellow);
            foreach (int i in drawn.Indices) Assert.Less(i, drawn.Vertices);

            WeaponMeshFile.Entry round = file.Entries[file.IndexOf(ShieldFaces.Tengpai, 1)];
            WeaponMeshFile.Entry face = ShieldFaces.RattanFaceOf(round), rest = WeaponMeshes.Drawn(round);
            Assert.NotNull(face, "the rattan face");
            Assert.AreEqual(round.Vertices, face.Vertices + rest.Vertices, "split whole");
            Assert.AreEqual(round.Indices.Length, face.Indices.Length + rest.Indices.Length, "no triangle lost");
            Assert.NotNull(Shader.Find(WeaponRenderer.CoilShader), "Hacs/PropsCoil compiles");
        }

        [Test]
        public void EveryStandardsClothCarriesItsPainting_OnBothFaces()
        {
            // (the bake keeps a canvas' first fill only: every standard was a plain sheet of its side's colour, close up untextured)
            WeaponMeshFile file = WeaponMeshFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Weapons", "weaponmeshes.bytes")));
            foreach (string key in StandardCloths.Kinds)
            {
                WeaponMeshFile.Entry baked = file.Entries[file.IndexOf(key, 0)];
                WeaponMeshFile.Entry drawn = WeaponMeshes.Drawn(baked);
                Assert.Greater(drawn.Vertices, baked.Vertices + 2, key + ": its painting laid on");
                int front = 0, back = 0;
                for (int v = baked.Vertices; v < drawn.Vertices; v++)
                {
                    Assert.AreEqual(0, drawn.Rgba[v * 4 + 3], key + ": the painting keeps its own colours, not the side's");
                    if (drawn.Normals[v * 3] > 0.9f) front++;
                    else if (drawn.Normals[v * 3] < -0.9f) back++;
                }
                Assert.AreEqual(drawn.Vertices - baked.Vertices, front + back, key + ": all of it on the cloth's two faces");
                Assert.AreEqual(front, back, key + ": the same on both faces");
                foreach (int i in drawn.Indices) Assert.Less(i, drawn.Vertices);
            }
            Assert.AreSame(file.Entries[file.IndexOf("tug", 0)], WeaponMeshes.Drawn(file.Entries[file.IndexOf("tug", 0)]), "the tug has no cloth");
        }

        [Test]
        public void TheSegmentataTileHasThreeHoopsAndDarkGaps()
        {
            var t = new Texture2D(2, 2);
            Assert.IsTrue(t.LoadImage(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "Armour", "tile-segmentata-albedo.png"))));
            int dark = 0;
            bool inDark = false;
            for (int y = 0; y < t.height; y++)
            {
                float row = 0;
                for (int x = 0; x < t.width; x += 8) row += t.GetPixel(x, y).r;
                row /= t.width / 8;
                bool d = row < 0.5f;
                if (d && !inDark) dark++;
                inDark = d;
            }
            Assert.AreEqual(3, dark, "three gap lines a tile: a hoop each");
            UnityEngine.Object.DestroyImmediate(t);
        }

        [Test]
        public void ATacticalBootIsDrawnInItsNamedColour()
        {
            int coyote = HandsFeetDress.SrgbToLinearHex(0x5a4a32);
            Assert.AreEqual(0x1a, (coyote >> 16) & 255);
            Assert.Less(coyote & 255, (coyote >> 16) & 255);
            Assert.AreEqual(0, HandsFeetDress.SrgbToLinearHex(0));
            Assert.AreEqual(0xffffff, HandsFeetDress.SrgbToLinearHex(0xffffff));
            Assert.AreEqual(-1, HandsFeetDress.SrgbToLinearHex(-1));
        }
    }
}
