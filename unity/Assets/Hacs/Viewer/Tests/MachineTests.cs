using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using UnityEngine;
using SimArena = Hacs.Sim.Engine.Arena;
using SimWorld = Hacs.Sim.Engine.World;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The machines (lane 1, mac/units-set): the stock solids are closed and wound outward; a machine's look is read from its outfit; the humanoid
    /// robots are drawn in shells on their bones and no skin, the exoframe beside the man, the robot dogs in place of their loads and G1's capsules; a
    /// primate's skin is its look's own colour. The last cases record the custom battle's machines and primates in the Sim and open them in the
    /// renderers, as UnitSheets does, with no graphics device.
    /// </summary>
    public class MachineTests
    {
        private static readonly MachineParts.Finish White = new MachineParts.Finish(0xffffff, 0.5f, 0f);

        [Test]
        public void TheSolidsAreWoundOutward()
        {
            var g = new MachineParts();
            g.Tube(White, 0.1f, 0.06f, 0, 0.3f, 16, 1.5f, 0.7f);
            g.Tube(White, 0.05f, 0.08f, 0.2f, -0.1f, 12);
            g.Drum(White, 0.04f, 0.02f, new Vector3(0.1f, 0, 0), 'z');
            g.Drum(White, 0.04f, 0.02f, new Vector3(0, 0.1f, 0), 'x');
            g.Ring(White, 0.05f, 0.01f, 0.1f);
            g.Ball(White, 0.05f, new Vector3(0, 0.3f, 0), new Vector3(1, 0.8f, 1.2f));
            g.Ball(White, 0.05f, Vector3.zero, null, dome: true);
            g.Box(White, new Vector3(0.2f, 0.1f, 0.05f), new Vector3(0, 0, 0.2f), Quaternion.Euler(10, 20, 30), 0.3f);
            g.Link(White, new Vector3(0, 0, 0), new Vector3(0.3f, -0.2f, 0.1f), 0.02f, 0.7f);
            Assert.Greater(g.VertexCount, 500);
            Assert.AreEqual(0, g.Inverted(), "triangles wound against their normals");
            Assert.AreEqual(0, g.Triangles.Count % 3);
            foreach (int index in g.Triangles) Assert.That(index, Is.InRange(0, g.VertexCount - 1));
        }

        [Test]
        public void ABoxIsClosed_EveryEdgeSharedTwice()
        {
            var g = new MachineParts();
            g.Box(White, new Vector3(0.3f, 0.2f, 0.1f), Vector3.zero, null, 0.25f);
            // (welded by position: each edge of a closed surface belongs to exactly two triangles)
            var key = new Dictionary<Vector3, int>();
            int Weld(int v) { Vector3 p = g.Points[v]; p = new Vector3(Mathf.Round(p.x * 1e5f), Mathf.Round(p.y * 1e5f), Mathf.Round(p.z * 1e5f)); if (!key.TryGetValue(p, out int k)) key[p] = k = key.Count; return k; }
            var edges = new Dictionary<long, int>();
            for (int t = 0; t < g.Triangles.Count; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = Weld(g.Triangles[t + e]), b = Weld(g.Triangles[t + (e + 1) % 3]);
                    long k = Math.Min(a, b) * 100000L + Math.Max(a, b);
                    edges[k] = edges.TryGetValue(k, out int c) ? c + 1 : 1;
                }
            foreach (KeyValuePair<long, int> edge in edges) Assert.AreEqual(2, edge.Value, "an open or doubled edge");
        }

        [Test]
        public void TheFrameMirrorsBackTheMirroredMesh()
        {
            Matrix4x4 m = MachineRenderer.Frame(new Vector3(1, 2, 3), new Vector3(0, 0, 2), new Vector3(0.1f, 1, 0));
            Assert.AreEqual(-1f, m.determinant, 1e-4f);
            Assert.That(Vector3.Distance(m.MultiplyVector(Vector3.right), new Vector3(0, 0, 1)), Is.LessThan(1e-5f));
            Assert.Greater(m.MultiplyVector(Vector3.up).y, 0.99f);
            Assert.That(Vector3.Distance(m.MultiplyPoint3x4(Vector3.zero), new Vector3(1, 2, 3)), Is.LessThan(1e-5f));
        }

        private static DressValue Look(string json) => PaintJson.Parse(json);

        [Test]
        public void AMachinesLookIsReadFromItsArmour()
        {
            MachineLook robot = MachineLook.FromLook(Look("{\"armor\":{\"kind\":\"robot\",\"color\":\"#43464c\",\"mail\":\"#2a2b2f\",\"cloth\":\"#d97757\",\"backBox\":true,\"robot\":{\"bulk\":1.3,\"led\":\"#ff8a5c\"}}}"));
            Assert.AreEqual(MachineKind.Robot, robot.Kind);
            Assert.AreEqual(0x43464c, robot.Shell);
            Assert.AreEqual(0x2a2b2f, robot.Panel);
            Assert.AreEqual(0xd97757, robot.Accent);
            Assert.AreEqual(0xff8a5c, robot.Led);
            Assert.AreEqual(1.3, robot.Bulk, 1e-9);
            Assert.IsTrue(robot.BackBox);
            Assert.IsFalse(robot.Metal);
            Assert.AreEqual(MachineKind.Exo, MachineLook.FromLook(Look("{\"armor\":{\"kind\":\"plateCarrier\"},\"exo\":{\"cover\":\"armoured\"}}")).Kind);
            Assert.AreEqual(MachineKind.None, MachineLook.FromLook(Look("{\"armor\":{\"kind\":\"silverback\",\"color\":\"#636366\"}}")).Kind);
            Assert.AreEqual(0x112233, MachineLook.Hex(Look("\"#123\""), -1));
            Assert.AreEqual(-1, MachineLook.Hex(Look("\"red\""), -1));
        }

        // ---- the custom battle's machines and primates, recorded and opened

        private static RecordedJsFrames _machines, _primates;

        /// <summary>The custom battle's units of the factions named, their first man each on foot (or on his mount), recorded 3 steps.</summary>
        private static RecordedJsFrames Recorded(params string[] factionKeys)
        {
            LiveHostData data = CSharpSim.Data;
            Tables t = data.T;
            var factions = new FactionBook(t, FactionsTables.Load());
            var roster = new RosterCards(t, factions, RosterCardsTables.Load(), data.ReadData);
            var themes = new ArmyThemes(t, ArmyThemesTables.Load());
            var cast = new CastMakers(t, CastTables.Load());
            var scenarios = new Scenarios(t, cast, ScenariosTables.Load(), themes);
            var cost = new ArmyCost(t, ArmyCostTables.Load());
            var muster = new Muster(t, factions, scenarios, themes, MusterTables.Load());
            var armies = new RandomArmy(t, factions, roster, scenarios, cost, themes, muster, RandomArmyTables.Load());
            var editor = new UnitEditor(t, cost, cast, UnitEditTables.Load());
            var custom = new CustomBattles(t, factions, roster, scenarios, cost, themes, muster, armies, editor, CustomBattleTables.Load());
            var content = new WorldContent(PlaceLieTables.Load(), cost);
            var entries = new List<WorldEntry>();
            var seen = new HashSet<string>();
            foreach (string key in factionKeys)
                foreach (SetupUnit unit in custom.CustomUnitsOf(key))
                {
                    if (!seen.Add(unit.Id)) continue;
                    try { entries.Add(new WorldEntry { Inputs = unit.MakeAt(0), Corner = "red" }); }
                    catch (Exception) { }
                }
            var layout = new double[entries.Count][];
            for (int i = 0; i < entries.Count; i++) layout[i] = new[] { 0.0, (i - (entries.Count - 1) / 2.0) * 7 };
            var arena = new SimArena { HalfX = 24, HalfZ = Math.Max(14, entries.Count * 7 / 2.0 + 8) };
            arena.JsKeysFrom("halfX", "halfZ");
            var formation = new OrderedMap<string, SideOrder>();
            formation["red"] = new SideOrder { Layout = layout, Front = 0 };
            var options = new WorldOptions { Seed = 1, Arena = arena, Rules = new Rules { NoStandards = true }, Place = "field", Formation = formation };
            SimWorld world = Hacs.Sim.Engine.Sim.CreateWorld(t, entries, content.Given(options));
            world.LargeBattle = false;
            var none = new OrderedSet<double>();
            var start = new BattleStart
            {
                Key = "machines-test", Title = "machines", Place = "field", Made = "createWorld", Driver = "replay",
                Make = () => world,
                Step = w => { Hacs.Game.SimStep.ThinkAll(data.Ai, w, 1.0 / 60, none); Stepping.Step(w, 1.0 / 60); },
            };
            byte[] bytes = BattleRecorder.RecordBytes(t, data.Faces, start, new Hacs.Viewer.BattleRun { Steps = 3, Stride = 1 }, out _);
            return RecordedJsFrames.FromBytes(bytes);
        }

        private static RecordedJsFrames Machines() => _machines ??= Recorded("machines");
        private static RecordedJsFrames Primates() => _primates ??= Recorded("primates");

        private static int Find(RecordedJsFrames r, Func<FighterInfo, bool> what)
        {
            for (int i = 0; i < r.FighterCount; i++) if (what(r.Fighter(i))) return i;
            return -1;
        }

        [Test]
        public void TheMachinesAreDrawnAsMachines_AndThePrimatesInTheirCoats()
        {
            RecordedJsFrames r = Machines();
            var bodies = new BodyRenderer(null);
            bodies.Build(r);
            var machines = new MachineRenderer(null);
            machines.Build(r, bodies);
            int robots = 0, dogs = 0, exos = 0;
            for (int i = 0; i < r.FighterCount; i++)
            {
                FighterInfo info = r.Fighter(i);
                string kind = info.Dress?.Kind ?? "";
                MachineKind m = bodies.Machine(i);
                if (kind == "humanoid" || kind == "miniHumanoid" || kind == "combatBot")
                {
                    robots++;
                    Assert.AreEqual(MachineKind.Robot, m, kind);
                    var meshes = new List<Mesh>(machines.PieceMeshes(i));
                    Assert.AreEqual(11, meshes.Count, kind + ": chest, neck, pelvis and two arms' and legs' four");
                    foreach (Mesh mesh in meshes)
                    {
                        Assert.Greater(mesh.vertexCount, 20, mesh.name);
                        // (each piece lies near its bone: no shell more than 0.6 m from its joint)
                        Assert.Less(mesh.bounds.max.magnitude, 0.6f * (float)(info.Body.HeightM / 1.8) + 0.1f, mesh.name);
                    }
                }
                else if (info.Horse != null && info.Horse.Robot)
                {
                    dogs++;
                    Assert.AreEqual(MachineKind.Dog, m, kind);
                    Assert.AreEqual(MachineKind.Dog, machines.KindOf(i));
                }
                else if (kind == "exoArmoured")
                {
                    exos++;
                    Assert.AreEqual(MachineKind.Exo, m);
                    Assert.Greater(new List<Mesh>(machines.PieceMeshes(i)).Count, 8);
                }
                else Assert.AreEqual(MachineKind.None, m, kind);
            }
            Assert.AreEqual(3, robots, "the humanoid, the mini humanoid and the combat bot");
            Assert.AreEqual(3, dogs, "Go2, Spot and the Vision 60");
            Assert.AreEqual(1, exos);
            machines.Dispose();
            bodies.Dispose();
            // (a primate's skin is its look's own: the silverback's black, not a man's tone)
            r = Primates();
            int gorilla = Find(r, f => f.Dress?.Kind == "silverback");
            Assert.GreaterOrEqual(gorilla, 0);
            Color32 coat = MachineLook.SkinOf(r.Fighter(gorilla));
            Assert.Less(coat.r + coat.g + coat.b, 3 * 48, "the silverback's coat is near black");
            int hunter = Find(r, f => f.Dress?.Kind == "hides");
            Assert.AreEqual(r.Fighter(hunter).Skin, MachineLook.SkinOf(r.Fighter(hunter)), "a man keeps his own skin");
        }

        [Test]
        public void TheSilverbackIsAnApe_ItsCoatAndSaddleInItsSkin()
        {
            RecordedJsFrames r = Primates();
            int gorilla = Find(r, f => f.Dress?.Kind == "silverback" && f.Dress.Raw("look").Get("bodyStyle").AsString() == "ape");
            Assert.GreaterOrEqual(gorilla, 0, "the silverback's look is the ape's");
            ApeBody.Built ape = BodyRenderer.ApeOf(r.Fighter(gorilla));
            Assert.IsNotNull(ape);
            LoftMesh m = ape.Mesh;
            Assert.That(m.Vertices, Is.InRange(4000, 80000));
            Assert.AreEqual(0, m.Indices.Length % 3);
            float top = float.MinValue, bottom = float.MaxValue;
            for (int v = 0; v < m.Vertices; v++)
            {
                float y = m.Positions[v * 3 + 1];
                Assert.IsFalse(float.IsNaN(y));
                top = Math.Max(top, y);
                bottom = Math.Min(bottom, y);
                float sum = m.SkinWeight[v * 4] + m.SkinWeight[v * 4 + 1] + m.SkinWeight[v * 4 + 2] + m.SkinWeight[v * 4 + 3];
                Assert.AreEqual(1f, sum, 1e-3f);
            }
            double h = r.Fighter(gorilla).Body.HeightM;
            // (the coat from the neck's root down to the ankles: the head and the hands and feet are the head's and the kit's)
            Assert.That(top - bottom, Is.InRange(0.55 * h, 0.95 * h));
            // (the saddle silver: a tint well over the black coat's somewhere, and most of the coat near its own colour)
            int silver = 0;
            for (int v = 0; v < m.Vertices; v++) if (ape.Tint[v * 3] > 1.6f) silver++;
            Assert.Greater(silver, m.Vertices / 20, "the saddle");
            Assert.Less(silver, m.Vertices / 2);
            // (the renderer draws it in place of the man's skin, and no lofted armour over it)
            var bodies = new BodyRenderer(null);
            bodies.Build(r);
            Assert.AreEqual(m.Vertices, bodies.LoftOf(gorilla).Vertices);
            Assert.IsNull(bodies.ArmourOf(gorilla));
            bodies.Dispose();
        }

        [Test]
        public void ThePrimatesSkinsReachTheShaderLinear()
        {
            // (D61: the silverback's #1f1e22 reaches Hacs/Skinned's _Color as its linear value, not as sRGB read as linear, which drew it mid grey)
            RecordedJsFrames r = Primates();
            int gorilla = Find(r, f => f.Dress?.Kind == "silverback" && f.Dress.Raw("look").Get("bodyStyle").AsString() == "ape");
            Assert.GreaterOrEqual(gorilla, 0);
            Color32 coat = MachineLook.SkinOf(r.Fighter(gorilla));
            Assert.AreEqual(new Color32(0x1f, 0x1e, 0x22, coat.a), coat, "the silverback's coat in the roster");
            var bodies = new BodyRenderer(null);
            try
            {
                bodies.Build(r);
                Vector4 drawn = bodies.ColourOf(gorilla);
                Assert.AreEqual(Mathf.GammaToLinearSpace(0x1f / 255f), drawn.x, 1e-5f);
                Assert.AreEqual(Mathf.GammaToLinearSpace(0x1e / 255f), drawn.y, 1e-5f);
                Assert.AreEqual(Mathf.GammaToLinearSpace(0x22 / 255f), drawn.z, 1e-5f);
                Assert.AreEqual(1f, drawn.w);
                for (int i = 0; i < r.FighterCount; i++)
                    if (bodies.Lofted(i)) Assert.AreEqual(LookColor.ToLinear(MachineLook.SkinOf(r.Fighter(i))).r, bodies.ColourOf(i).x, 1e-5f, r.Fighter(i).Name);
            }
            finally { bodies.Dispose(); }
            // (the ape's coat tint, a multiple of the coat, goes to the mesh so that coat x tint is drawn at its linear value: the saddle's silver too)
            ApeBody.Built ape = BodyRenderer.ApeOf(r.Fighter(gorilla));
            float red = 0x1f / 255f;
            float[] tints = LookColor.Multiples(ape.Tint, new Color(red, 0x1e / 255f, 0x22 / 255f));
            for (int v = 0; v < ape.Mesh.Vertices; v += 97)
                Assert.AreEqual(Mathf.GammaToLinearSpace(red * ape.Tint[v * 3]), Mathf.GammaToLinearSpace(red) * tints[v * 3], 1e-5f);
        }

        [Test]
        public void ADogsLoadIsNeverDrawnAsAMan_AndItsDogIsDrawn()
        {
            RecordedJsFrames r = Machines();
            var bodies = new BodyRenderer(null);
            bodies.Build(r);
            var machines = new MachineRenderer(null);
            machines.Build(r, bodies);
            FrameBuffer frame = r.CreateBuffer();
            r.ReadFrame(r.FrameCount - 1, frame);
            var go = new GameObject("machines-test camera");
            Camera camera = go.AddComponent<Camera>();
            camera.transform.position = new Vector3(0, 120, -120);
            camera.farClipPlane = 1000;
            camera.transform.LookAt(Vector3.zero);
            try
            {
                bodies.BudgetOn = false;
                bodies.Draw(r, frame, camera);
                machines.Draw(r, bodies.Posed, bodies);
                int dog = Find(r, f => f.Horse != null && f.Horse.Robot);
                Assert.GreaterOrEqual(dog, 0);
                Assert.IsTrue(bodies.Culled(dog), "the load is left out of every man's draw");
                Assert.IsFalse(bodies.OffScreen(dog));
                // (three dogs: a body, four legs of four parts each; Spot's arm five more, the Vision 60's turret two)
                Assert.GreaterOrEqual(machines.Instances, 3 * 17 + 5 + 2 + 3 * 11);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                machines.Dispose();
                bodies.Dispose();
            }
        }
    }
}
