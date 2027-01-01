using System;
using System.IO;
using System.Text.Json;
using Hacs.Game.Host;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Viewer;
using NUnit.Framework;

namespace Hacs.Kits.Tests
{
    /// <summary>What a bare body shows of its muscle and bone (the owner, 12-26: "muscle lines and bone contours when starved"), from the sim's own bodies (dotnet only: it reads its files).</summary>
    public class SkinReliefTests
    {
        private static LiveHostData _data;

        private static LiveHostData Host
        {
            get
            {
                if (_data != null) return _data;
                string at = AppContext.BaseDirectory;
                while (!Directory.Exists(Path.Combine(at, "unity", "Assets", "Hacs", "Sim", "Data"))) at = Path.GetDirectoryName(at);
                return _data = new LiveHostData(n => File.ReadAllText(Path.Combine(at, "unity", "Assets", "Hacs", "Sim", "Data", n)), p => File.ReadAllText(Path.Combine(at, "assets", p)));
            }
        }

        /// <param name="calories">What he eats, or (1 and under) the share of him that is fat.</param>
        private static SkinBuild Build(double calories, double exercise)
        {
            string json = "{\"value\":{\"sex\":\"male\",\"heightCm\":178,\"age\":30,\"frame\":\"medium\",\"exercise\":" + JsonSerializer.Serialize(exercise) + (calories > 1 ? ",\"calories\":" : ",\"bodyFat\":") + JsonSerializer.Serialize(calories) + "}}";
            BodyInputs raw = BodyInputs.Read(Data.ParseJson(json, "a body")["value"], new TableLinks());
            if (calories <= 1) raw = Bodies.NormaliseInputs(Host.T, raw);
            BodyModel model = Bodies.BuildBody(Host.T, Host.T.Moves, new MemoTables(), raw);
            var body = new BodyRecord { HeightM = (double)model.HeightM };
            string[] names = { "trunk", "lUpperArm", "rUpperArm", "lForearm", "rForearm", "lThigh", "rThigh", "lShank", "rShank" };
            for (int s = 0; s < names.Length; s++)
            {
                body.Segments[s * 4] = (double)model.Segments[names[s]].SkinRadius;
                body.Segments[s * 4 + 1] = (double)model.Segments[names[s]].MuscleRadius;
            }
            // (BaseShape.Starvation, for a man)
            double starved = (1 - SkinBuild.Smooth(14, 18.5, (double)(model.BodyMassKg / (model.StatureM * model.StatureM)))) * (1 - SkinBuild.Smooth(0.06, 0.16, (double)(model.FatKg / model.BodyMassKg)));
            SkinBuild build = SkinBuild.Of(ArmourSculpt.SculptTraits(body, (double)model.MuscleKg, (double)model.StatureM, exercise), starved);
            TestContext.Out.WriteLine($"{calories} kcal, training {exercise}: {model.MuscleKg:0.0} kg muscle, {model.FatKg:0.0} kg fat; trunk's fat {(body.SkinRadius(0) - body.MuscleRadius(0)) * 1000:0.0} mm; muscle "
                + string.Join(" ", Array.ConvertAll(build.Muscle, m => m.ToString("0.00"))) + "; bone " + string.Join(" ", Array.ConvertAll(build.Bone, b => b.ToString("0.00"))));
            return build;
        }

        [Test]
        public void AStarvedManShowsBoneATrainedOneMuscleAndAFatOneNeither()
        {
            SkinBuild starved = Build(1500, 0.4), trained = Build(3600, 0.95), plain = Build(2500, 0.4), fat = Build(4200, 0.1);
            Assert.That(starved.Bone[0], Is.GreaterThan(0.6).And.GreaterThan(2 * trained.Bone[0]));
            Assert.That(Math.Max(plain.Bone[0], trained.Bone[0]), Is.LessThan(0.15), "no ribs on a man who eats");
            Assert.That(trained.Muscle[0], Is.GreaterThan(0.6).And.GreaterThan(2 * starved.Muscle[0]).And.GreaterThan(plain.Muscle[0]));
            Assert.That(Math.Max(fat.Bone[0], fat.Muscle[0]), Is.LessThan(0.1));
        }

        [Test]
        public void WhatIsShownFollowsTheBodyWithoutAStep()
        {
            SkinBuild last = null;
            for (double calories = 1300; calories <= 4200; calories += 50)
            {
                SkinBuild now = Build(calories, 0.5);
                for (int r = 0; last != null && r < SkinBuild.Regions; r++)
                {
                    Assert.That(Math.Abs(now.Bone[r] - last.Bone[r]), Is.LessThan(0.2), "bone at " + calories);
                    Assert.That(Math.Abs(now.Muscle[r] - last.Muscle[r]), Is.LessThan(0.15), "muscle at " + calories);
                }
                last = now;
            }
        }

        /// <summary>A pipe whose points were moved up and down it by turns, their coordinates left as they were: the map runs level round it again, and climbs along it as it should.</summary>
        [Test]
        public void AMapLeftCrookedByABodysShapeIsMadeEven()
        {
            const int round = 24, rows = 20;
            var at = new float[round * rows * 3]; var normals = new float[at.Length]; var uvs = new float[round * rows * 2]; var skin = new bool[round * rows];
            var triangles = new System.Collections.Generic.List<int>();
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < round; c++)
                {
                    int v = r * round + c; double a = 2 * Math.PI * c / round, t = c / (round + 1.0);
                    at[v * 3] = normals[v * 3] = (float)Math.Cos(a); at[v * 3 + 2] = normals[v * 3 + 2] = (float)Math.Sin(a);
                    at[v * 3] *= 0.1f; at[v * 3 + 2] *= 0.1f; at[v * 3 + 1] = r * 0.02f + (r > 0 && r < rows - 1 ? 0.006f * (c % 2 * 2 - 1) : 0);
                    uvs[v * 2] = (float)((20 + 400 * t) / 1024); uvs[v * 2 + 1] = (20 + 10f * r) / 512; skin[v] = true;
                    if (r == rows - 1 || c == round - 1) continue;
                    triangles.AddRange(new[] { v, v + round, v + 1, v + 1, v + round, v + round + 1 });
                }
            double Crooked() { double most = 0; for (int r = 6; r < rows - 6; r++) for (int c = 6; c < round - 6; c++) { int v = r * round + c; most = Math.Max(most, Math.Abs((uvs[v * 2 + 1] * 512 - 20) / 500 - at[v * 3 + 1])); } return most; }
            double before = Crooked();
            float[] lies = SkinCoords.Even(round * rows, at, normals, triangles.ToArray(), skin, uvs);
            TestContext.Out.WriteLine($"off its height by {before * 1000:0.0} mm at most, then {Crooked() * 1000:0.0}");
            Assert.That(Crooked(), Is.LessThan(before / 3));
            int mid = (10 * round + 12) * 4;
            Assert.That(Math.Abs(lies[mid + 1]), Is.LessThan(0.05 * Math.Sqrt(lies[mid] * lies[mid] + lies[mid + 2] * lies[mid + 2])), "round it, not up it");
        }

        /// <summary>The slopes in degrees on a body of ordinary size: enough to be seen, none a wall; the map closes round each part.</summary>
        [Test]
        public void TheMapsHoldRibsAndMusclesThatLightCanCatch()
        {
            SkinRelief.Maps maps = SkinRelief.Of(false).Result;
            string dump = Environment.GetEnvironmentVariable("HACS_SKIN_DUMP");
            if (!string.IsNullOrEmpty(dump))
            {
                var bytes = new byte[maps.Slopes.Length * 4];
                Buffer.BlockCopy(maps.Slopes, 0, bytes, 0, bytes.Length);
                File.WriteAllBytes(dump, bytes);
                File.WriteAllBytes(dump + ".form", maps.Form);
            }
            // (the trunk's tile: 380 texels up 1.35 of a trunk of 0.47 m, 508 round 0.9 m)
            double up = 1.35 * 0.47 / 379, across = 0.9 / 507;
            double Steepest(double t0, double t1, double a0, double a1, int layer)
            {
                double most = 0;
                for (int row = 2 + (int)((t0 + 0.2) / 1.35 * 379); row < 2 + (t1 + 0.2) / 1.35 * 379; row++)
                    for (int c = 2 + (int)(a0 / (2 * Math.PI) * 507); c < 2 + a1 / (2 * Math.PI) * 507; c++)
                    {
                        int i = (row * SkinRelief.Width + c) * 4 + layer * 2;
                        most = Math.Max(most, Math.Atan(Math.Sqrt(Math.Pow(maps.Slopes[i] / across, 2) + Math.Pow(maps.Slopes[i + 1] / up, 2))) * 180 / Math.PI);
                    }
                return most;
            }
            double ribs = Steepest(0.55, 0.75, 0.9, 1.4, 1), abs = Steepest(0.25, 0.55, 0.02, 0.5, 0), blades = Steepest(0.65, 0.9, 2.1, 2.8, 1);
            TestContext.Out.WriteLine($"steepest: ribs {ribs:0} degrees, belly's blocks {abs:0}, shoulder blade {blades:0}");
            Assert.That(ribs, Is.InRange(15, 55));
            Assert.That(abs, Is.InRange(12, 55));
            Assert.That(blades, Is.InRange(10, 55));
            for (int row = 10; row < 370; row += 7)
                Assert.That(maps.Slopes[(row * SkinRelief.Width + 2) * 4], Is.EqualTo(maps.Slopes[(row * SkinRelief.Width + 2 + 507) * 4]).Within(1e-6), "the seam");
        }
    }
}
