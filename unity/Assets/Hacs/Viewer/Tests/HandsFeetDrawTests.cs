using System;
using System.Globalization;
using System.IO;
using Hacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice G4-W3 phase 2, the armoured hands and feet drawn from the dress record. Against the JS (Tests/Golden/handsfeetdress.json, written by
    /// unity/Tools~/golden/handsfeetdress.mjs from wardrobe.js, handview.js and the pilots' own men): what each of the 70 men's hands and feet are
    /// made of and wear (the resolver), and handHold on 160 made-up hands. Then the drawing itself on the duel: the meshes the renderer builds, where
    /// they stand, the postures a hand takes, the cloth's springs a man carries, and that a frame of it allocates nothing.
    /// </summary>
    public class HandsFeetDrawTests
    {
        [Serializable] private class Golden { public GMan[] men; public GHold[] holds; }
        [Serializable] private class GDesign { public string point; public int lames, rivets, laced, socks; }
        [Serializable] private class GHeels { public string point, platform, pitch; public int straps, round, block; }
        [Serializable] private class GPalette { public int upper, accent, skin, gold, trim; }
        [Serializable]
        private class GMan
        {
            public string fight, name, handKind, cover, girth, relief, heel, face, handScale, ground, footScale, feetKind, stuff;
            public int index, corner, skin, glove, steel, lacquer;
            public GDesign design; public GHeels heels; public GPalette palette;
        }
        [Serializable] private class GHold { public int[] flags; public string numbers, hold, want; }

        private static readonly string[] Pilots = { "duel", "staff", "2v2", "mounted", "sarhu60" };
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static Golden _golden;
        private static Golden Load() => _golden ??= JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "handsfeetdress.json")));
        private static RecordedJsFrames Replay(string key) => RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", key + ".bytes"));

        private static long Bits(string text) => (long)ulong.Parse(text.Substring(text.LastIndexOf(' ') + 1), NumberStyles.HexNumber);
        private static double F64(string text) => string.IsNullOrEmpty(text) ? double.NaN : BitConverter.Int64BitsToDouble(Bits(text));
        private static double[] F64s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static int HexOf(Color32 c) => (c.r << 16) | (c.g << 8) | c.b;

        // ---- the resolver

        [TestCaseSource(nameof(Pilots))]
        public void EveryMansHandsAndFeetAreWhatThePageMakesOfHisDress(string key)
        {
            RecordedJsFrames replay = Replay(key);
            int men = 0, based = 0;
            foreach (GMan want in Load().men)
            {
                if (want.fight != key) continue;
                men++;
                FighterInfo info = replay.Fighter(want.index);
                string who = key + " man " + want.index + " (" + want.name + ")";
                // (a man with a cast is drawn in the cast's skin from HRPL v9 on, G5a; the page's lookSkinHex the resolver is given is the golden's)
                Assert.AreEqual(info.Body?.Face?.Cast != null ? HexOf(info.Body.Face.Cast.Skin) : want.skin, HexOf(info.Skin), who + " skin");
                Assert.AreEqual(want.corner, HexOf(info.CornerColour), who + " corner");
                HandsFeetDress got = HandsFeetDress.Resolve(info.Dress, info.Body, want.skin, want.corner);
                Assert.NotNull(got, who + " resolves (" + DressTables.Error + ")");
                Assert.AreEqual(want.handKind, got.HandKind, who + " hand kind");
                Assert.AreEqual(want.cover, got.Cover, who + " cover");
                Assert.AreEqual(want.glove, got.GloveHex, who + " glove");
                Assert.AreEqual(Bits(want.girth), BitConverter.DoubleToInt64Bits(got.Girth), who + " girth " + want.girth);
                Assert.AreEqual(Bits(want.relief), BitConverter.DoubleToInt64Bits(got.Relief), who + " relief " + want.relief);
                Assert.AreEqual(Bits(want.face), BitConverter.DoubleToInt64Bits(got.Face), who + " face " + want.face);
                Assert.AreEqual(Bits(want.handScale), BitConverter.DoubleToInt64Bits(got.HandScale), who + " hand scale");
                Assert.AreEqual(Bits(want.ground), BitConverter.DoubleToInt64Bits(got.Ground), who + " ground " + want.ground);
                Assert.AreEqual(Bits(want.footScale), BitConverter.DoubleToInt64Bits(got.FootScale), who + " foot scale");
                // (the wrist behind the hand point is the BASE block's: a man on the crowd's skin has none)
                if (info.Body.Base != null) { Assert.AreEqual(Bits(want.heel), BitConverter.DoubleToInt64Bits(got.Heel), who + " heel " + want.heel); based++; }
                Assert.AreEqual(want.feetKind, got.FeetKind, who + " feet kind");
                Assert.AreEqual(F64(want.design.point), got.Design.Point, who + " sabaton point");
                Assert.AreEqual(want.design.lames, got.Design.Lames, who + " lames");
                Assert.AreEqual(want.design.rivets == 1, got.Design.Rivets, who + " rivets");
                Assert.AreEqual(want.design.laced == 1, got.Design.Laced, who + " laced");
                Assert.AreEqual(want.design.socks == 1, got.Design.Socks, who + " socks");
                if (want.heels == null || string.IsNullOrEmpty(want.heels.point)) Assert.IsNull(got.Heels, who + " no heels");
                else
                {
                    Assert.NotNull(got.Heels, who + " heels");
                    Assert.AreEqual(F64(want.heels.point), got.Heels.Point, who + " heel point");
                    Assert.AreEqual(F64(want.heels.platform), got.Heels.Platform, who + " platform");
                    Assert.AreEqual(F64(want.heels.pitch), got.Heels.Pitch, who + " pitch");
                    Assert.AreEqual(want.heels.straps, got.Heels.Straps, who + " straps");
                    Assert.AreEqual(want.heels.round == 1, got.Heels.Round, who + " round");
                    Assert.AreEqual(want.heels.block == 1, got.Heels.Block, who + " block");
                }
                Assert.AreEqual(want.palette.upper, got.Palette.Upper, who + " boot");
                Assert.AreEqual(want.palette.accent, got.Palette.Accent, who + " accent");
                Assert.AreEqual(want.palette.skin, got.Palette.Skin, who + " palette skin");
                Assert.AreEqual(want.palette.gold, got.Palette.Gold, who + " gold");
                Assert.AreEqual(want.palette.trim, got.Palette.Trim, who + " trim");
                Assert.AreEqual(want.stuff, got.Stuff, who + " cloth tile");
                Assert.AreEqual(want.steel, got.SteelHex, who + " steel");
                Assert.AreEqual(want.lacquer == 1, got.Lacquer, who + " lacquer");
            }
            Assert.AreEqual(replay.FighterCount, men, key + ": the golden has every man");
            if (key == "duel")
            {
                Assert.AreEqual(2, based);
                HandsFeetDress knight = HandsFeetDress.Resolve(replay.Fighter(0).Dress, replay.Fighter(0).Body, HexOf(replay.Fighter(0).Skin), HexOf(replay.Fighter(0).CornerColour));
                HandsFeetDress samurai = HandsFeetDress.Resolve(replay.Fighter(1).Dress, replay.Fighter(1).Body, HexOf(replay.Fighter(1).Skin), HexOf(replay.Fighter(1).CornerColour));
                Assert.AreEqual("gothic", knight.Cover);
                Assert.AreEqual("sabaton", knight.FeetKind);
                Assert.AreEqual("tekko", samurai.Cover);
                Assert.AreEqual("kogake", samurai.FeetKind);
            }
        }

        // ---- handHold

        private static HandView.Weapon WeaponOf(int[] f, int at, double[] n, int dirAt, double radius, double draw)
        {
            if (f[at] == 0) return default;
            return new HandView.Weapon
            {
                Held = f[at + 1] == 1,
                Main = f[at + 2] == 0 ? 'l' : 'r',
                Off = f[at + 3] < 0 ? '\0' : f[at + 3] == 0 ? 'l' : 'r',
                TwoHanded = f[at + 4] == 1,
                Bow = f[at + 5] == 1,
                Mounted = f[at + 6] == 1,
                Dir = new D3(n[dirAt], n[dirAt + 1], n[dirAt + 2]),
                // (handleRadius with no drawing to measure: its fallback, the shaft's radius to the most a hand closes round)
                Radius = Math.Min(HandView.HandleMost, radius),
                Draw = draw,
            };
        }

        [Test]
        public void HandHoldIsThePagesOnAHundredAndSixtyMadeUpHands()
        {
            Golden g = Load();
            Assert.GreaterOrEqual(g.holds.Length, 160);
            var kinds = new System.Collections.Generic.HashSet<string>();
            double most = 0;
            foreach (GHold h in g.holds)
            {
                int[] f = h.flags;
                double[] n = F64s(h.numbers), want = F64s(h.want);
                char side = f[0] == 0 ? 'l' : 'r';
                var left = new D3(n[0], n[1], n[2]);
                var right = new D3(n[3], n[4], n[5]);
                HandView.Weapon w0 = WeaponOf(f, 10, n, 6, n[21], n[23]), w1 = WeaponOf(f, 17, n, 9, n[22], n[24]);
                var facts = new HandView.Facts
                {
                    Limp = f[2] == 3 || f[3] == 1 || f[4] == 1,
                    Fighting = f[2] == 0 || f[2] == 1,
                    Armed = w0.Held || w1.Held,
                    Clinching = f[7] == 1,
                    Striking = f[8] == 1,
                    HandsDown = f[9] == 1,
                };
                facts.Held = HandView.HeldInOf(side, in left, in right, in w0, in w1, f[5] == 1, f[6] == 1);
                var frame = new BoneFrame { X = new D3(n[12], n[13], n[14]), Y = new D3(n[15], n[16], n[17]), Z = new D3(n[18], n[19], n[20]) };
                HandView.Now got = HandView.HandHold(in facts, side, in frame, f[1] == 1);
                Assert.AreEqual(h.hold, got.Hold, "the posture of case " + Array.IndexOf(g.holds, h));
                kinds.Add(got.Hold);
                double[] have = { got.Radius, got.Slant, got.Turn };
                for (int k = 0; k < 3; k++)
                {
                    if (double.IsNaN(want[k])) { Assert.IsTrue(double.IsNaN(have[k]), "case " + Array.IndexOf(g.holds, h) + " value " + k + " is none"); continue; }
                    double d = Math.Abs(want[k] - have[k]);
                    if (d > most) most = d;
                    Assert.LessOrEqual(d, 1e-12, "case " + Array.IndexOf(g.holds, h) + " value " + k);
                }
            }
            foreach (string kind in new[] { "limp", "grip", "slant", "fist", "rest" }) Assert.IsTrue(kinds.Contains(kind), "the cases hold a " + kind);
            TestContext.WriteLine("handHold: " + g.holds.Length + " hands, largest difference " + most);
        }

        [Test]
        public void ANewPostureBlendsInOverThreeFramesAndTheHandKeepsItsTurn()
        {
            var state = new HandView.HandState();
            var rest = new HandView.Now { Hold = "rest", Radius = double.NaN, Slant = double.NaN, Turn = 0 };
            state.Update(in rest);
            Assert.IsFalse(state.HasFrom, "the first posture is shown at once");
            Assert.IsFalse(state.Blending);
            var fist = new HandView.Now { Hold = "fist", Radius = double.NaN, Slant = double.NaN, Turn = 0 };
            state.Update(in fist);
            Assert.IsTrue(state.HasFrom);
            Assert.AreEqual("rest", state.From.Name);
            Assert.AreEqual(1, state.Step, "a new posture starts its blend and the frame counts one");
            Assert.IsTrue(state.Blending);
            state.Update(in fist);
            state.Update(in fist);
            Assert.IsFalse(state.Blending, "three frames, then the posture is whole");
            int version = state.Version;
            state.Update(in fist);
            Assert.AreEqual(version, state.Version, "the same posture is no change");
            var grip = new HandView.Now { Hold = "grip", Radius = 0.02, Slant = 0, Turn = 1.25 };
            state.Update(in grip);
            Assert.AreEqual(1.25, state.Turn, 1e-15);
            var noTurn = new HandView.Now { Hold = "grip", Radius = 0.02, Slant = 0, Turn = double.NaN };
            state.Update(in noTurn);
            Assert.AreEqual(1.25, state.Turn, 1e-15, "a hand with no turn to give keeps the one it had");
        }

        // ---- the drawing, on the duel

        private static void WithDuel(Action<RecordedJsFrames, BodyRenderer, HandsFeetRenderer, FrameBuffer, Camera> act, bool background = false)
        {
            RecordedJsFrames source = Replay("duel");
            var bodies = new BodyRenderer(null);
            var hf = new HandsFeetRenderer(null, null) { Background = background };
            var cameraObject = new GameObject("test camera");
            try
            {
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.fieldOfView = OrbitRig.FieldOfView;
                camera.aspect = 16f / 9f;
                bodies.Build(source);
                hf.Build(source, bodies);
                FrameBuffer frame = source.CreateBuffer();
                source.ReadFrame(0, frame);
                camera.transform.position = frame.Particle(0, P.Pelvis) + new Vector3(0, 2, -6);
                camera.transform.LookAt(frame.Particle(0, P.Pelvis));
                act(source, bodies, hf, frame, camera);
            }
            finally
            {
                hf.Dispose();
                bodies.Dispose();
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void TheDuelsTwoMenAreDrawnWithTheirOwnHandsAndFeet()
        {
            WithDuel((source, bodies, hf, frame, camera) =>
            {
                Assert.IsTrue(hf.DrawsHands(0) && hf.DrawsFeet(0) && hf.DrawsHands(1) && hf.DrawsFeet(1));
                Assert.AreEqual("gothic", hf.DressOf(0).Cover);
                Assert.AreEqual("tekko", hf.DressOf(1).Cover);
                bodies.Draw(source, frame, camera);
                hf.Begin();
                for (int i = 0; i < 2; i++) hf.Add(source, bodies.Posed, bodies, i);
                Assert.AreEqual(8, hf.Instances, "two hands and two feet of two men");
                Assert.Greater(hf.Built, 0);
                Assert.Greater(hf.Cached, 0);
            });
        }

        [Test]
        public void AFrameOfHandsAndFeetAllocatesNothingOnceTheirMeshesAreMade()
        {
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Inconclusive("needs the null graphics device (-nographics)");
            WithDuel((source, bodies, hf, frame, camera) =>
            {
                bodies.Draw(source, frame, camera);
                for (int k = 0; k < 6; k++) { hf.Begin(); for (int i = 0; i < 2; i++) hf.Add(source, bodies.Posed, bodies, i); }
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int k = 0; k < 200; k++) { hf.Begin(); for (int i = 0; i < 2; i++) hf.Add(source, bodies.Posed, bodies, i); }
                Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "two hundred frames of both men's hands and feet");
            });
        }

        private static void Run(RecordedJsFrames source, BodyRenderer bodies, HandsFeetRenderer hf, FrameBuffer frame, Camera camera, int from, int to)
        {
            for (int f = from; f < to; f++)
            {
                source.ReadFrame(f, frame);
                bodies.Draw(source, frame, camera);
                hf.Begin();
                for (int i = 0; i < 2; i++) hf.Add(source, bodies.Posed, bodies, i);
            }
        }

        /// <summary>The standard of PosingAManAllocatesNothing, over a fight's own frames: the postures and turns of the first 150 frames made, the same 150 again make nothing and allocate nothing.</summary>
        [Test]
        public void ReplayingFramesWhoseMeshesAreMadeBuildsAndAllocatesNothing()
        {
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Inconclusive("needs the null graphics device (-nographics)");
            WithDuel((source, bodies, hf, frame, camera) =>
            {
                Run(source, bodies, hf, frame, camera, 0, 150);
                Assert.Greater(hf.Built, 8, "the first pass made hand meshes");
                Run(source, bodies, hf, frame, camera, 0, 150);
                int built = hf.Built;
                long before = GC.GetAllocatedBytesForCurrentThread();
                Run(source, bodies, hf, frame, camera, 0, 150);
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                Assert.AreEqual(built, hf.Built, "no mesh is made on a frame seen before");
                Assert.AreEqual(0, allocated, "a hundred and fifty frames of both men's hands and feet");
            });
        }


        /// <summary>
        /// The lists a hand's mesh is gathered in are kept and used again for the next (no garbage a mesh): a mesh gathered in lists that held other
        /// postures' is the mesh gathered in new ones, to the last point, normal, colour, finish and triangle.
        /// </summary>
        [Test]
        public void AHandMeshGatheredInListsUsedBeforeIsTheSameMesh()
        {
            var first = new System.Collections.Generic.List<Array>();
            var again = new System.Collections.Generic.List<Array>();
            void Take(HandsFeetRenderer hf, System.Collections.Generic.List<Array> into)
            {
                for (int i = 0; i < 2; i++)
                    for (int s = 0; s < 2; s++)
                    {
                        Mesh m = hf.HandMeshOf(i, s);
                        into.Add(m.vertices); into.Add(m.normals); into.Add(m.colors); into.Add(m.uv); into.Add(m.GetTriangles(0)); into.Add(m.GetTriangles(1));
                    }
            }
            WithDuel((source, bodies, hf, frame, camera) => { Run(source, bodies, hf, frame, camera, 90, 100); Take(hf, first); });
            WithDuel((source, bodies, hf, frame, camera) =>
            {
                // (other postures first, through the same lists)
                Run(source, bodies, hf, frame, camera, 200, 260);
                Assert.Greater(hf.Built, 4);
            });
            WithDuel((source, bodies, hf, frame, camera) => { Run(source, bodies, hf, frame, camera, 90, 100); Take(hf, again); });
            Assert.AreEqual(first.Count, again.Count);
            for (int k = 0; k < first.Count; k++) CollectionAssert.AreEqual(first[k], again[k], "array " + k % 6 + " of hand " + k / 6);
        }

        /// <summary>On a worker thread a posture's mesh is made while the hand keeps its last; once it is made the hand shows the very mesh the page's way makes.</summary>
        [Test]
        public void ABackgroundMeshIsTheMeshMadeAtOnceOnceItIsMade()
        {
            Vector3[][] exact = new Vector3[4][];
            WithDuel((source, bodies, hf, frame, camera) =>
            {
                Run(source, bodies, hf, frame, camera, 0, 100);
                for (int k = 0; k < 6; k++) Run(source, bodies, hf, frame, camera, 99, 100);
                for (int i = 0; i < 2; i++) for (int s = 0; s < 2; s++) exact[i * 2 + s] = hf.HandMeshOf(i, s).vertices;
            });
            WithDuel((source, bodies, hf, frame, camera) =>
            {
                Run(source, bodies, hf, frame, camera, 0, 100);
                var wait = System.Diagnostics.Stopwatch.StartNew();
                // (the same last frame again, until the workers are done and the hands have the meshes they were waiting for)
                while (wait.ElapsedMilliseconds < 30000)
                {
                    Run(source, bodies, hf, frame, camera, 99, 100);
                    if (hf.Pending == 0) { Run(source, bodies, hf, frame, camera, 99, 100); break; }
                    System.Threading.Thread.Sleep(20);
                }
                Assert.AreEqual(0, hf.Pending, "the workers finish");
                for (int i = 0; i < 2; i++)
                    for (int s = 0; s < 2; s++)
                        CollectionAssert.AreEqual(exact[i * 2 + s], hf.HandMeshOf(i, s).vertices, "man " + i + " hand " + s);
            }, true);
        }

        [Test]
        public void TheHandsTakeTheirPosturesAsTheFightGoes()
        {
            WithDuel((source, bodies, hf, frame, camera) =>
            {
                var seen = new System.Collections.Generic.HashSet<string>();
                for (int f = 0; f < 420; f += 3)
                {
                    source.ReadFrame(f, frame);
                    bodies.Draw(source, frame, camera);
                    hf.Begin();
                    for (int i = 0; i < 2; i++) hf.Add(source, bodies.Posed, bodies, i);
                    for (int i = 0; i < 2; i++) for (int s = 0; s < 2; s++) seen.Add(hf.HandStateOf(i, s).Spec.Name);
                }
                // (the men fight armed: a hand holds the weapon, the other is free)
                Assert.IsTrue(seen.Contains("grip") || seen.Contains("slant"), "a hand is closed on a weapon: " + string.Join(",", seen));
                Assert.IsTrue(seen.Count >= 2, "more than one posture is shown: " + string.Join(",", seen));
            });
        }

        [Test]
        public void TheHandAndTheFootStandWhereTheirParticlesAre()
        {
            WithDuel((source, bodies, hf, frame, camera) =>
            {
                source.ReadFrame(150, frame);
                bodies.Draw(source, frame, camera);
                BoneFrame[] frames = bodies.FramesOf(0);
                // the meshes are in the forearm's and the foot's frames at the hand and foot points: no vertex is far from its own origin
                hf.Begin();
                hf.Add(source, bodies.Posed, bodies, 0);
                Assert.AreEqual(4, hf.Instances);
                foreach (Mesh mesh in hf.Meshes())
                {
                    Assert.Greater(mesh.vertexCount, 100, mesh.name);
                    Assert.Less(mesh.bounds.extents.magnitude, 0.35f, mesh.name + " is a hand or a foot, not a limb");
                    Assert.Greater(mesh.triangles.Length, 300, mesh.name);
                    Assert.AreEqual(mesh.vertexCount, mesh.colors32.Length, mesh.name + " has a colour a vertex");
                }
                Assert.IsNotNull(frames);
            });
        }

        [Test]
        public void TheClothSwingIsCarriedPerManAndMovesWithTheFight()
        {
            WithDuel((source, bodies, hf, frame, camera) =>
            {
                ClothSwing sway = bodies.SwayOf(0);
                Assert.NotNull(sway);
                float most = 0;
                for (int f = 0; f < 300; f++)
                {
                    source.ReadFrame(f, frame);
                    bodies.Draw(source, frame, camera);
                    for (int k = 0; k < sway.Swing.Length; k++) most = Mathf.Max(most, Mathf.Abs(sway.Swing[k]));
                }
                Assert.Greater(most, 0.002f, "the springs move over a fight");
                Assert.LessOrEqual(most, (float)ClothSwing.Spec.Reach * 1.0001f, "never beyond the reach");
                Assert.AreEqual(1.0, sway.SoftWanted, "the two of a duel have the soft swing (main.js :2235)");
                Assert.Greater(sway.Soft, 0.9, "eased in over half a second");
            });
        }
    }
}
