using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Hacs.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The lofted armour drawn (slice G4-W1 wire): from the duel replay alone the two men are painted and split as the page paints them
    /// (Tests/Golden/loftarmour.json: role colours, worn colours, steel mask, the triangles' parts); <see cref="BodyRenderer"/> draws them in it
    /// in place of the bare skin (their sway inputs on the mesh, a material a part), a man the pipeline does not draw yet keeps his bare skin,
    /// a steady frame allocates nothing; and the sway shader's figures are CLOTH_SWAY's.
    /// </summary>
    public class ArmourDrawTests
    {
        [Serializable] private class Golden { public GBody[] bodies; }
        [Serializable] private class GBody { public string key, sex; public int corner; public GPaint paint; }
        [Serializable] private class GPaint { public string[] roleNames; public string roleColors, wearAmount, colors, steelMask, split; public string[] splitKinds; }

        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static Golden _golden;
        private static Golden Gold => _golden ??= JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "loftarmour.json")));
        private static RecordedJsFrames Replay(string key) => RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", key + ".bytes"));
        private static int HexOf(Color32 c) => (c.r << 16) | (c.g << 8) | c.b;
        private static Shader ArmourShader => Shader.Find(BattleViewer.ArmourShader) ?? throw new InvalidOperationException("no Hacs/Armour");

        [Test]
        public void TheDuelMenArePaintedAndSplitFromTheReplayAsThePageDoes()
        {
            foreach (GBody g in Gold.bodies) PaintedAsThePage(g);
        }

        private static Golden _census;

        /// <summary>The census's men (slice G4-W1e: Tests/Golden/loftcensus.json) painted and split from their replays as the page does.</summary>
        [TestCase("2v2/1")]
        [TestCase("2v2/3")]
        [TestCase("mounted/0")]
        [TestCase("mounted/1")]
        [TestCase("sarhu60/0")]
        [TestCase("sarhu60/30")]
        [TestCase("staff/0")]
        [TestCase("duel-colosseum/0")]
        [TestCase("duel-colosseum/1")]
        public void TheCensusManIsPaintedAndSplitFromTheReplayAsThePageDoes(string key)
        {
            _census ??= JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "loftcensus.json")));
            GBody g = Array.Find(_census.bodies, b => b.key == key);
            Assert.NotNull(g, key + " in the golden");
            PaintedAsThePage(g);
        }

        private static void PaintedAsThePage(GBody g)
        {
            {
                string[] fightIndex = g.key.Split('/');
                FighterInfo man = Replay(fightIndex[0]).Fighter(int.Parse(fightIndex[1]));
                string k = g.key + " ";
                Assert.AreEqual(g.corner, HexOf(man.CornerColour), k + "the side's colour the golden painted with");
                // (the golden paints the skin 0xc89a78; the replay's own skin is logged; and the time it takes, the second time with every table loaded)
                var clock = System.Diagnostics.Stopwatch.StartNew();
                ArmourPaint paint = ArmourSkins.Paint(man.Body, man.Dress, BaseRig.Shared()[g.sex == "female" ? 1 : 0], 0xc89a78, g.corner);
                double first = clock.Elapsed.TotalMilliseconds;
                clock.Restart();
                ArmourSkins.Paint(man.Body, man.Dress, BaseRig.Shared()[g.sex == "female" ? 1 : 0], 0xc89a78, g.corner);
                Debug.Log($"ArmourDraw {g.key}: built and painted in {first:0} ms, again in {clock.Elapsed.TotalMilliseconds:0} ms");
                Assert.NotNull(paint, k + "tables: " + DressTables.Error);
                double[] roles = GoldenBuf.F64s(g.paint.roleColors);
                Assert.AreEqual(g.paint.roleNames, paint.Palette.Names.ToArray(), k + "roles");
                for (int i = 0; i < g.paint.roleNames.Length; i++)
                {
                    Assert.AreEqual(BitConverter.DoubleToInt64Bits(roles[i * 3]), BitConverter.DoubleToInt64Bits(paint.Palette.Colors[i].R), k + g.paint.roleNames[i] + " r");
                    Assert.AreEqual(BitConverter.DoubleToInt64Bits(roles[i * 3 + 1]), BitConverter.DoubleToInt64Bits(paint.Palette.Colors[i].G), k + g.paint.roleNames[i] + " g");
                    Assert.AreEqual(BitConverter.DoubleToInt64Bits(roles[i * 3 + 2]), BitConverter.DoubleToInt64Bits(paint.Palette.Colors[i].B), k + g.paint.roleNames[i] + " b");
                }
                float[] want = GoldenBuf.F32s(g.paint.colors);
                Assert.AreEqual(want.Length, paint.Colors.Length, k + "colours");
                double most = 0;
                int exact = 0;
                for (int i = 0; i < want.Length; i++)
                {
                    double d = Math.Abs((double)want[i] - paint.Colors[i]);
                    if (d == 0) exact++;
                    most = Math.Max(most, d);
                }
                Debug.Log($"ArmourDraw {g.key} from the replay: worn colours {want.Length} values, {exact} bit-exact, max diff {most:E3}; the replay's skin {HexOf(man.Skin):x6}");
                // (W1c's own bound for the worn colours: clothwear.js's arithmetic in float32 against the JS's doubles stored to float32)
                Assert.Less(most, 1e-6, k + "worn colours");
                int[] steel = GoldenBuf.U8s(g.paint.steelMask);
                for (int v = 0; v < steel.Length; v++) Assert.AreEqual(steel[v] == 1, paint.SteelMask[v], k + "steel mask " + v);
                int[] split = GoldenBuf.U8s(g.paint.split);
                Assert.AreEqual(split, Array.ConvertAll(paint.Parts.TriangleTarget, b => (int)b), k + "each triangle's part");
                Assert.AreEqual(g.paint.splitKinds, paint.Parts.Kinds, k + "tile kinds");
            }
        }

        private static void WithFight(string key, Action<RecordedJsFrames, BodyRenderer, FrameBuffer, Camera> act)
        {
            RecordedJsFrames source = Replay(key);
            var bodies = new BodyRenderer(null, ArmourShader);
            var cameraObject = new GameObject("test camera");
            try
            {
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.fieldOfView = OrbitRig.FieldOfView;
                camera.aspect = 16f / 9f;
                bodies.Build(source);
                FrameBuffer frame = source.CreateBuffer();
                source.ReadFrame(0, frame);
                camera.transform.position = frame.Particle(0, P.Pelvis) + new Vector3(0, 2, -6);
                camera.transform.LookAt(frame.Particle(0, P.Pelvis));
                act(source, bodies, frame, camera);
            }
            finally
            {
                bodies.Dispose();
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void TheDuelsTwoMenAreDrawnInTheirArmourInPlaceOfTheBareSkin()
        {
            WithFight("duel", (source, bodies, frame, camera) =>
            {
                int parts = 0;
                for (int i = 0; i < 2; i++)
                {
                    ArmourSkin armour = bodies.ArmourOf(i);
                    Assert.NotNull(armour, "duel/" + i + ": " + bodies.ArmourNote(i));
                    Assert.IsNull(bodies.ArmourNote(i));
                    Assert.NotNull(bodies.LoftOf(i), "the base skin is still his (the hands' and feet's fits read it)");
                    FitFinal final = armour.Paint.Final;
                    Mesh mesh = armour.Split.Mesh;
                    Assert.AreEqual(final.Vertices, mesh.vertexCount);
                    Assert.AreEqual(armour.Split.Parts.Length, mesh.subMeshCount);
                    Assert.AreEqual(mesh.subMeshCount, armour.Materials.Length, "a material a part");
                    foreach (Material m in armour.Materials) Assert.AreEqual(ArmourShader, m.shader);
                    // the sway's inputs: uv4 (clothSway, clothAir), as the finish made them
                    var loose = new List<Vector2>();
                    mesh.GetUVs(4, loose);
                    Assert.AreEqual(final.Vertices, loose.Count, "uv4");
                    int swaying = 0;
                    for (int v = 0; v < final.Vertices; v++)
                    {
                        Assert.AreEqual(final.Sway != null ? final.Sway[v] : 0f, loose[v].x, "clothSway " + v);
                        Assert.AreEqual(final.Air != null ? final.Air[v] : 0f, loose[v].y, "clothAir " + v);
                        if (loose[v].x != 0) swaying++;
                    }
                    Assert.Greater(swaying, 0, "duel/" + i + ": some of him sways");
                    // the fall's channels are always there (zeros where a part has no fall): an absent stream is not zeros on Metal
                    var fall = new List<Vector4>();
                    mesh.GetUVs(5, fall);
                    Assert.AreEqual(final.Vertices, fall.Count, "uv5");
                    mesh.GetUVs(6, fall);
                    Assert.AreEqual(final.Vertices, fall.Count, "uv6");
                    // the hidden skin is not drawn: no triangle of the mesh lies wholly in what the armour covers (the finish left them out)
                    Assert.Greater(final.HiddenTriangles, 0, "duel/" + i + ": the covered skin is hidden");
                    parts += mesh.subMeshCount;
                    Debug.Log($"ArmourDraw duel/{i}: {final.Vertices} vertices, {mesh.subMeshCount} parts, {final.HiddenTriangles} covered triangles hidden, {swaying} points sway");
                }
                bodies.Draw(source, frame, camera);
                Assert.AreEqual(parts, bodies.Calls, "a call a part of each man");
                Assert.AreEqual(2, bodies.Instances);
            });
        }

        [Test]
        public void AManTheArmourDoesNotDrawYetKeepsHisBareSkin()
        {
            WithFight("2v2", (source, bodies, frame, camera) =>
            {
                var census = new System.Text.StringBuilder();
                int armoured = 0;
                for (int i = 0; i < source.FighterCount; i++)
                {
                    ArmourSkin armour = bodies.ArmourOf(i);
                    string note = bodies.ArmourNote(i);
                    Assert.IsTrue((armour != null) ^ (note != null), "2v2/" + i + ": armour or a note why not");
                    if (armour != null) armoured++;
                    else StringAssert.Contains("not draw", note, "2v2/" + i + ": the pipeline's NotSupported");
                    census.Append("2v2/").Append(i).Append(' ').Append(source.Fighter(i).Name).Append(": ").Append(armour != null ? "armour" : note).Append('\n');
                }
                Debug.Log("ArmourDraw 2v2:\n" + census);
                Assert.AreEqual(4, armoured, "every man of the 2v2 (G4-W1e: the census as far as it is ported)");
                bodies.Draw(source, frame, camera);
                Assert.AreEqual(4, bodies.Instances, "every man drawn, armoured or bare");
            });
        }

        [Test]
        public void ASteadyFrameOfTheArmouredDuelAllocatesNothing()
        {
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) Assert.Inconclusive("needs the null graphics device (-nographics)");
            WithFight("duel", (source, bodies, frame, camera) =>
            {
                bodies.Draw(source, frame, camera);
                for (int f = 1; f < 4; f++) { source.ReadFrame(f, frame); bodies.Draw(source, frame, camera); }
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int f = 4; f < 200; f++)
                {
                    source.ReadFrame(f, frame);
                    bodies.Draw(source, frame, camera);
                }
                Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "196 frames of the two armoured men");
            });
        }

        [Test]
        public void TheSwayShadersFiguresAreClothSways()
        {
            string text = File.ReadAllText(Path.Combine(Viewer, "Shaders", "HacsArmour.shader"));
            var defined = new Dictionary<string, double>();
            foreach (Match m in Regex.Matches(text, @"#define (\w+) ([-0-9.]+)")) defined[m.Groups[1].Value] = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            // (the JS writes each in with toFixed(4))
            void Is(string name, double value) { Assert.IsTrue(defined.ContainsKey(name), name); Assert.AreEqual(Math.Round(value, 4), defined[name], name); }
            Is("SWAY_REACH", ClothSwing.Spec.Reach);
            Is("SWAY_BOW", ClothSwing.Spec.Bow);
            Is("SWAY_FLAP", ClothSwing.Spec.Flap);
            Is("SWAY_FLAP_HALF", ClothSwing.Spec.Flap * 0.5);
            Is("SWAY_WAVELENGTH", ClothSwing.Spec.Wavelength);
            Is("SWAY_INWARD_KEPT", 1 - ClothSwing.Spec.Inward);
            Is("SWAY_ARMOUR_AIR", ClothSwing.Spec.ArmourAir);
            Is("SWAY_ARMOUR_RIGID_AIR", ClothSwing.Spec.ArmourRigidAir);
            Is("SWAY_RIPPLE_AMP", ClothSwing.Spec.RippleAmp);
            Is("SWAY_RIPPLE_ROUND", ClothSwing.Spec.RippleWaves0 * 0.15);
            Is("SWAY_RIPPLE_DOWN", ClothSwing.Spec.RippleWaves1);
            Is("SWAY_SOFT_FLOOR", ClothSwing.Spec.SoftFloor);
            Is("SWAY_SOFT_WIND", ClothSwing.Spec.SoftWind);
            Is("SWAY_FLUTTER_AMP", ClothSwing.Spec.FlutterAmp);
            Is("SWAY_FLUTTER_DOWN", ClothSwing.Spec.FlutterWaves0);
            Is("SWAY_FLUTTER_ROUND", ClothSwing.Spec.FlutterWaves1 * 0.15);
            Is("SWAY_FLUTTER_REST", ClothSwing.Spec.FlutterRest);
            Is("SWAY_WET_FREE", ClothSwing.Spec.WetFree);
            Is("SWAY_FALL_NARROW", ClothSwing.Spec.FallNarrow);
            Is("SWAY_FALL_NARROW_LESS", ClothSwing.Spec.FallNarrow - 1);
            Is("SWAY_FALL_TILT_FROM", ClothSwing.Spec.FallTilt0);
            Is("SWAY_FALL_TILT_TO", ClothSwing.Spec.FallTilt1);
            Is("SWAY_FALL_TURN", ClothSwing.Spec.FallTurn);
            Is("SWAY_FALL_TURN_REST", 1 - ClothSwing.Spec.FallTurn);
            Is("SWAY_FALL_PLUMB", ClothSwing.Spec.FallPlumb);
            Is("WIND_FLUTTER_HZ", ClothWind.FlutterHz);
            Is("WIND_FULL_AT", ClothWind.FullAt);
            Is("WIND_GUST_LENGTH", ClothWind.GustLength);
            Is("BONE_CHEST", Rig.Chest);
        }
    }
}
