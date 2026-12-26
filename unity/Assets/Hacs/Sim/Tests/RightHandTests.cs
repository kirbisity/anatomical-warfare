using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The men are drawn as they are, not as in a mirror (SimSpace): a right-handed man's sword is in his right hand on the screen, his shield, his bow and his reins on his left; and the ground
    /// he stands on, turned over once, is where the place is drawn.
    /// </summary>
    public class RightHandTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        /// <summary>How far a point of the simulation lies to the right of a man as the picture has them (Unity: x, y up, z; its right is up x ahead).</summary>
        private static double ToHisRight(Fighter man, double[] point)
        {
            double ax = Math.Cos(man.Yaw), az = SimSpace.Z(-Math.Sin(man.Yaw));   // (ahead, drawn)
            double dx = point[0] - man.X[P.Pelvis * 3], dz = SimSpace.Z(point[2]) - SimSpace.Z(man.X[P.Pelvis * 3 + 2]);
            // Unity's cross product up x ahead = (az, 0, -ax)
            return dx * az - dz * ax;
        }

        private static double[] At(Fighter man, int particle) => new[] { man.X[particle * 3], man.X[particle * 3 + 1], man.X[particle * 3 + 2] };

        private static World Pair(string preset)
        {
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[preset]), Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[preset]), Corner = "blue" } };
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 1, KitLevel = _ => 0 });
            Engine.Sim.Advance(world, 0.5);
            return world;
        }

        [Test]
        public void HisRightIsOnHisRight()
        {
            foreach (Fighter man in Pair("ronin").Fighters)
            {
                Assert.That(ToHisRight(man, At(man, P.RHip)), Is.GreaterThan(0.03), "right hip");
                Assert.That(ToHisRight(man, At(man, P.LHip)), Is.LessThan(-0.03), "left hip");
                Assert.That(ToHisRight(man, At(man, P.RShoulder)), Is.GreaterThan(0.05), "right shoulder");
            }
        }

        [TestCase("ronin")]
        [TestCase("knight")]
        [TestCase("templar")]
        [TestCase("legionary")]
        [TestCase("mingElite")]
        public void TheSwordHandIsTheRight(string preset)
        {
            if (!T.Body.Presets.ContainsKey(preset)) Assert.Ignore("no preset " + preset);
            foreach (Fighter man in Pair(preset).Fighters)
            {
                Assert.That(man.Weapon?.Held, Is.True, "armed");
                Assert.That(man.Weapon.Main, Does.StartWith("r"), "the hand by its end");
                if (man.Shield == null) continue;
                ShieldDisc disc = WeaponPose.ShieldDisc(T, man);
                Assert.That(ToHisRight(man, disc.Centre), Is.LessThan(ToHisRight(man, At(man, P.RHand))), "the shield is left of the sword hand");
            }
        }

        [Test]
        public void TheBowIsInHisLeftHand()
        {
            foreach (Fighter man in Pair("tametomo").Fighters)
            {
                Assert.That(man.Weapon.Spec.Ranged, Is.True);
                Assert.That(man.Weapon.Main, Does.StartWith("l"));
                Assert.That(ToHisRight(man, At(man, P.LHand)), Is.LessThan(ToHisRight(man, At(man, P.RHand))), "it is held on his left");
            }
        }

        [Test]
        public void TheGroundLiesWhereThePlaceIsDrawn()
        {
            WorldContent content = WorldContent.Load(T);
            foreach (string place in new[] { "agincourt", "meadow", "sarhu", "sengoku" })
            {
                World Made(bool turned)
                {
                    var entries = new List<WorldEntry> { new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["ronin"]), Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["ronin"]), Corner = "blue" } };
                    var arena = new Arena { HalfX = 40, HalfZ = 30, Works = new Works
                    {
                        Soft = new List<Soft> { new Soft { X = new[] { -4.0, 6 }, Z = new[] { 5.0, 12 }, Depth = 0.2, Firm = 0.5, Viscosity = 2, Footing = 0.7, Surface = "mud", Edge = 1, Water = 0 } },
                        Ditches = new List<Ditch> { new Ditch { Points = new List<double[]> { new[] { -10.0, -20 }, new[] { -8.0, 3 }, new[] { -12.0, 22 } }, Profile = new List<double[]> { new[] { -2.0, 0 }, new[] { -1.0, -1 }, new[] { 0.5, -1.2 }, new[] { 2.5, 0.3 }, new[] { 4.0, 0 } } } },
                        Walls = new List<WorksWall> { new WorksWall { Points = new List<double[]> { new[] { 10.0, -20 }, new[] { 12.0, 4 }, new[] { 9.0, 20 } }, Height = 2, Gaps = new List<double[]> { new[] { 6.0, 9 } } } },
                    } };
                    return Engine.Sim.CreateWorld(T, entries, content.Given(new WorldOptions { Seed = 1, Arena = arena, Place = place, TurnGround = turned }));
                }
                World plan = Made(false), sim = Made(true);
                GridWorks a = FieldWorks.WorksOf(plan.Memo, plan.Arena), b = FieldWorks.WorksOf(sim.Memo, sim.Arena);
                for (double x = -38; x <= 38; x += 3.7)
                    for (double z = -28; z <= 28; z += 2.3)
                        Assert.That(FieldWorks.ReliefAt(b, x, -z), Is.EqualTo(FieldWorks.ReliefAt(a, x, z)).Within(1e-6), place + " at " + x + ", " + z);
                Assert.That(b.Walls.Count, Is.EqualTo(a.Walls.Count), "the wall's gap");
                foreach (Wall wall in a.Walls)
                    Assert.That(b.Walls.Exists(w => Math.Abs(w.A[0] - wall.B[0]) < 1e-9 && Math.Abs(w.A[1] + wall.B[1]) < 1e-9 && Math.Abs(w.B[0] - wall.A[0]) < 1e-9 && Math.Abs(w.B[1] + wall.A[1]) < 1e-9), "a piece of the wall at " + wall.A[0] + ", " + wall.A[1]);
                // what is drawn is the plan with its z turned over, the simulation as it is: the same place for the same ground
                Func<double, double, double, double> floor = PlaceFxReader.FloorOf(sim);
                if (SimSpace.True) Assert.That(floor(5, SimSpace.Plan(7), 1), Is.EqualTo(FieldWorks.ReliefAt(a, 5, 7)).Within(1e-6));
            }
        }

        [Test]
        public void HousesAndTheEdgeAreTurnedOverToo()
        {
            var solids = new List<SolidSpec>
            {
                new SolidSpec { Kind = "slab", At = new[] { 0.0, 0 }, Size = new[] { 60.0, 60 }, Top = 0, Bottom = -1 },
                new SolidSpec { Kind = "ramp", At = new[] { 4.0, 6 }, Size = new[] { 6.0, 3 }, Yaw = 0.6, From = 0, To = 2, Bottom = -1 },
                new SolidSpec { Kind = "wall", At = new[] { -5.0, 9 }, Size = new[] { 8.0, 0.4 }, Yaw = 0.3, Bottom = 0, Top = 3 },
            };
            var plan = new Arena { HalfX = 20, HalfZ = 20, Terrain = Terrain.CreateTerrain(T.Config, solids), Drop = new Drop { At = 4, Floor = -1.1, To = 7, Reason = "the track" } };
            Arena sim = TurnedGround.Of(T.Config, plan), back = TurnedGround.Of(T.Config, sim);
            for (double x = -15; x <= 15; x += 1.3)
                for (double z = -15; z <= 15; z += 1.1)
                {
                    Assert.That(Terrain.FloorAt(sim.Terrain, x, -z), Is.EqualTo(Terrain.FloorAt(plan.Terrain, x, z)).Within(1e-9), x + ", " + z);
                    Assert.That(Terrain.SolidAt(sim.Terrain, x, 1.5, -z) != null, Is.EqualTo(Terrain.SolidAt(plan.Terrain, x, 1.5, z) != null), x + ", " + z);
                }
            var flat = new Arena { HalfX = 9, HalfZ = 4, Drop = plan.Drop };
            Arena over = TurnedGround.Of(T.Config, flat);
            var memo = new MemoTables();
            Assert.That(GroundContact.FloorUnder(T.Config, over, -5, 0, 0, memo), Is.EqualTo(-1.1));
            Assert.That(GroundContact.FloorUnder(T.Config, over, 5, 0, 0, memo), Is.EqualTo(0));
            Assert.That(GroundContact.FloorUnder(T.Config, flat, 5, 0, 0, memo), Is.EqualTo(-1.1));
            Assert.That(back.Terrain.Solids[1].Cz, Is.EqualTo(6));
            var bare = new Arena { HalfX = 9, HalfZ = 4 };
            Assert.That(TurnedGround.Of(T.Config, bare), Is.SameAs(bare), "a bare floor is itself");
        }

        [Test]
        public void HisPlaceInThePlanIsHisPlaceInThePicture()
        {
            var plan = new OrderedMap<string, SideOrder> { ["red"] = new SideOrder { Layout = new[] { new[] { 1.0, 3 }, null, new[] { 2.0, -4 } }, Wings = new WingsOrder { Side = 1 }, Train = new TrainOrder { Back = 2, Across = 5 } } };
            SideOrder turned = TurnedGround.Of(plan)["red"];
            Assert.That(turned.Layout[0], Is.EqualTo(new[] { 1.0, -3 }));
            Assert.That(turned.Layout[1], Is.Null);
            Assert.That(turned.Layout[2], Is.EqualTo(new[] { 2.0, 4 }));
            Assert.That(turned.Wings.Side, Is.EqualTo(-1));
            Assert.That(turned.Train.Across, Is.EqualTo(-5));
            Assert.That(plan["red"].Layout[0][1], Is.EqualTo(3), "the plan is left as it was");
        }

        /// <summary>
        /// Nobody turns the simulation's z over by hand: the sources that take men, arms, horses, shots, blood and sound from the simulation into the picture do it through SimSpace (or SimDrawn).
        /// What is left in them with a sign of its own is a place's plan, or no conversion, and is named here.
        /// </summary>
        [Test]
        public void NobodyTurnsItOverByHand()
        {
            string viewer = Path.Combine(SimFiles.Root, "..", "Viewer"), player = Path.Combine(SimFiles.Root, "..", "Player");
            var sources = new List<string>();
            foreach (string folder in new[] { "Frames", "Render", "Face", "FaceLife", "Cloth", "Guides", "Live", Path.Combine("Audio", "Play"), Path.Combine("Showcase", "Fx", "Blood"), Path.Combine("Showcase", "Fx", "Impact") })
                sources.AddRange(Directory.GetFiles(Path.Combine(viewer, folder), "*.cs"));
            sources.AddRange(Directory.GetFiles(Path.Combine(player, "Hud"), "*.cs"));
            var hand = new Regex(@"(?<=[,(=?:]\s?|\(float\))-(?:\((?:float|double)\))?[A-Za-z_]\w*(?:\.\w+|\[[^\[\]]*\])*?(?:\.[zZ]\b|\[[^\[\]]*\+ ?2\]|\b[zZ]\b)(?=\s*[,);*])");
            var allowed = new[] { "PlaceMeshes.cs", "PlaceView.cs", "ArenaView.cs", "HrplReader.cs:feature.P1.z = -feature.P1.z", "HrplReader.cs:return new Vector3(x, y, -z)", "HeadLattice.cs", "FaceSolver.cs", "HeadRendererBank.cs", "ShotMeshes.cs",
                "HandView.cs", "FollowCam.cs", "CameraArm.cs", "LivePad.cs", "WeaponRenderer.cs:shape.", "BloodSim.cs", "SteamAudioBridge.cs", "BodyRenderer.cs:ClothWind.WayZ", "BodyRendererCloth.cs:ClothWind.AirZ",
                // (no conversion: the flag's air is the picture's already, turned once through SimDrawn.Z where FlagCloths.cs makes it; this is the level right angle to it, the way the eddies swing, and they swing to both sides alike)
                "FlagCloth.cs:cx = -air.Z, cz = air.X" };
            var found = new StringBuilder();
            foreach (string file in sources)
            {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].TrimStart().StartsWith("//") || !hand.IsMatch(lines[i])) continue;
                    string name = Path.GetFileName(file);
                    bool known = false;
                    foreach (string a in allowed) { int cut = a.IndexOf(':'); if (cut < 0 ? a == name : a.Substring(0, cut) == name && lines[i].Contains(a.Substring(cut + 1))) known = true; }
                    if (!known) found.AppendLine(name + ":" + (i + 1) + " " + lines[i].Trim());
                }
            }
            Assert.That(found.ToString(), Is.Empty);
        }
    }
}
