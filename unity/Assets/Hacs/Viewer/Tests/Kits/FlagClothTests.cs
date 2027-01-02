using System;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>A flag as cloth (<see cref="FlagCloth"/>): it hangs in still air, flies in wind, is not rubber, stays out of the ground. No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class FlagClothTests
    {
        private static FlagPose Upright(float x = 0, float y = 3, float z = 0) => new FlagPose { X = x, Y = y, Z = z, DownY = -1, OutX = 1 };

        /// <summary>The bench's wind: a mean along x with slow gusts.</summary>
        private static FlagAir Wind(float speed, float time, float wet = 0, float frost = 0) =>
            new FlagAir { X = speed * (1 + 0.3f * (float)Math.Sin(0.9 * time) + 0.18f * (float)Math.Sin(2.3 * time + 1)), Z = speed * 0.12f * (float)Math.Sin(0.5 * time), Wet = wet, Frost = frost, Time = time };

        private static void Run(FlagCloth cloth, float seconds, Func<float, FlagPose> pose, Func<float, FlagAir> air, FlagBodies bodies, int steps = 4, Action<float> each = null)
        {
            for (int frame = 1; frame <= (int)Math.Round(seconds * 60); frame++)
            {
                float t = frame / 60f;
                cloth.Step(1 / 60f, steps, pose(t), air(t), bodies);
                each?.Invoke(t);
            }
        }

        [Test]
        public void InStillAirItHangsDownTheStaff()
        {
            var cloth = new FlagCloth(1.2f, 1.2f, 0, FlagHold.Staff, FlagStuff.Linen, 13, 9, 1);
            Run(cloth, 6, t => Upright(), t => new FlagAir { Time = t }, new FlagBodies());
            // its far top corner has swung in under the staff's top: no more than a third of the cloth's width out
            int corner = (cloth.Across - 1) * 3;
            Assert.That(Math.Abs(cloth.At[corner]), Is.LessThan(0.4f), "the fly's top corner hangs in by the staff");
            Assert.That(cloth.At[corner + 1], Is.LessThan(3 - 0.9f), "and well below the top");
            Assert.That(cloth.Stretch(), Is.LessThan(1.03f), "no thread stretched");
        }

        [Test]
        public void InWindItFliesDownwindAndIsNotRubber()
        {
            var cloth = new FlagCloth(1.2f, 1.2f, 0, FlagHold.Staff, FlagStuff.Linen, 13, 9, 1);
            float most = 0, out_ = 0; int frames = 0;
            Run(cloth, 8, t => Upright(), t => Wind(9, t), new FlagBodies(), 4, t =>
            {
                if (t < 3) return;
                most = Math.Max(most, cloth.Stretch());
                out_ += cloth.At[(4 * cloth.Across + cloth.Across - 1) * 3]; frames++;
            });
            Assert.That(out_ / frames, Is.GreaterThan(0.75f), "the fly's middle stands out downwind");
            Assert.That(most, Is.LessThan(1.12f), "no thread stretched by more than a tenth, and that for a moment");
        }

        /// <summary>Washing over a rail, half frozen, in what a walled yard leaves of the wind of Pyongyang's town (HungWash.Lee of 4 m/s, with its gusts): its hem goes to and fro, its top stays on the rail.</summary>
        [Test]
        public void WashingOnARailMovesInTheWind()
        {
            var cloth = new FlagCloth(0.7f, 0.9f, 0, FlagHold.Bar, FlagStuff.Linen, 11, 9, 1);
            float least = float.MaxValue, most = float.MinValue, off = 0;
            // (the wind across the rail, a third of it along)
            Run(cloth, 20, t => Upright(0, 1.1f), t => { FlagAir w = Wind(1.1f, t, 0, 0.5f); return new FlagAir { X = w.X * 0.33f, Z = w.X * 0.94f, Frost = w.Frost, Time = t }; }, new FlagBodies { StaffRadius = 0, Ground = -10 }, 3, t =>
            {
                float hem = cloth.At[((cloth.Down - 1) * cloth.Across + cloth.Across / 2) * 3 + 2];
                off = Math.Max(off, Math.Abs(cloth.At[2]) + Math.Abs(cloth.At[1] - 1.1f));
                if (t > 4) { least = Math.Min(least, hem); most = Math.Max(most, hem); }
            });
            TestContext.Out.WriteLine("the hem's middle from " + least.ToString("0.00", CultureInfo.InvariantCulture) + " to " + most.ToString("0.00", CultureInfo.InvariantCulture) + " m off the rail's plumb");
            Assert.That(off, Is.LessThan(0.01f), "on its rail");
            Assert.That(most - least, Is.GreaterThan(0.06f), "it moves");
            Assert.That(most, Is.LessThan(0.55f), "and does not stream like a flag");
        }

        [Test]
        public void NoTwoFlagsMoveInStep()
        {
            var one = new FlagCloth(1.2f, 1.2f, 0, FlagHold.Staff, FlagStuff.Linen, 13, 9, 1);
            var two = new FlagCloth(1.2f, 1.2f, 0, FlagHold.Staff, FlagStuff.Linen, 13, 9, 2);
            var bodies = new FlagBodies();
            float apart = 0;
            for (int frame = 1; frame <= 300; frame++)
            {
                float t = frame / 60f;
                one.Step(1 / 60f, 4, Upright(), Wind(7, t), bodies);
                two.Step(1 / 60f, 4, Upright(), Wind(7, t), bodies);
                if (frame > 120) apart = Math.Max(apart, Math.Abs(one.At[one.At.Length - 1] - two.At[two.At.Length - 1]));
            }
            Assert.That(apart, Is.GreaterThan(0.05f));
        }

        [Test]
        public void FallenItLiesOnTheGroundAndOverABodyAndSleeps()
        {
            var cloth = new FlagCloth(1.2f, 1.2f, 0, FlagHold.Staff, FlagStuff.Linen, 13, 9, 1);
            var bodies = new FlagBodies { Capsules = new float[] { 2.5f, 0.14f, 0.25f, 2.5f, 0.14f, 1.6f, 0.14f }, Count = 1 };
            Run(cloth, 10, Falling, t => new FlagAir { Time = t }, bodies);
            float lowest = float.MaxValue, highest = 0;
            for (int p = 0; p < cloth.Points; p++) { lowest = Math.Min(lowest, cloth.At[p * 3 + 1]); highest = Math.Max(highest, cloth.At[p * 3 + 1]); }
            Assert.That(lowest, Is.GreaterThanOrEqualTo(0), "none of it under the ground");
            Assert.That(highest, Is.LessThan(0.6f), "all of it down");
            Assert.That(cloth.Step(1 / 60f, 4, Falling(11), new FlagAir { Time = 11 }, bodies), Is.False, "lying still, it is left alone: its fastest point at " + cloth.Creep + " m/s");
        }

        /// <summary>The staff upright for a second, falling over along x in a second and a quarter, then lying a hand above the ground.</summary>
        private static FlagPose Falling(float t)
        {
            float lean = Math.Min(1f, Math.Max(0f, (t - 1) / 1.25f)), angle = lean * lean * (float)(Math.PI / 2 - 0.02);
            float length = 3;
            // the butt stays; the top comes over toward +x
            float dx = (float)Math.Sin(angle), dy = (float)Math.Cos(angle);
            return new FlagPose { X = dx * length, Y = 0.03f + dy * length, Z = 0, DownX = -dx, DownY = -dy, OutX = dy, OutY = -dx };
        }

        /// <summary>The bench: each scene's cloth written out at a few moments, for the strip of pictures (HACS_FLAG_OUT: the file).</summary>
        [Test, Explicit("a bench: run by name")]
        public void Bench()
        {
            string file = Environment.GetEnvironmentVariable("HACS_FLAG_OUT");
            var o = new StringBuilder();
            string N(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            void Scene(string name, FlagCloth cloth, float seconds, Func<float, FlagPose> pose, Func<float, FlagAir> air, FlagBodies bodies, int steps, params float[] shots)
            {
                int shot = 0; float most = 0;
                Run(cloth, seconds, pose, air, bodies, steps, t =>
                {
                    most = Math.Max(most, cloth.Stretch());
                    if (shot >= shots.Length || t + 1e-4f < shots[shot]) return;
                    shot++;
                    FlagPose p = pose(t);
                    o.Append("SHOT ").Append(name).Append(' ').Append(N(t)).Append(' ').Append(cloth.Across).Append(' ').Append(cloth.Down).Append(' ').Append(N(p.X)).Append(' ').Append(N(p.Y)).Append(' ').Append(N(p.Z)).Append(' ')
                        .Append(N(p.DownX)).Append(' ').Append(N(p.DownY)).Append(' ').Append(N(p.DownZ)).Append(' ').Append(N(cloth.Height));
                    for (int k = 0; k < bodies.Count * 7; k++) o.Append(k == 0 ? " |" : "").Append(' ').Append(N(bodies.Capsules[k]));
                    o.Append(" ;");
                    for (int k = 0; k < cloth.At.Length; k++) o.Append(' ').Append(N(cloth.At[k]));
                    o.Append('\n');
                });
                o.Append("NOTE ").Append(name).Append(" longest thread ").Append(N(most)).Append('\n');
            }
            FlagCloth Banner(FlagStuff stuff, int seed = 1) => new FlagCloth(1.2f, 1.2f, 0, FlagHold.Staff, stuff, 13, 9, seed);
            var none = new FlagBodies();
            Scene("hanging (linen, still air)", Banner(FlagStuff.Linen), 6, t => Upright(), t => new FlagAir { Time = t }, none, 4, 1, 3, 6);
            Scene("breeze 4 m/s (linen)", Banner(FlagStuff.Linen), 9, t => Upright(), t => Wind(4, t), none, 4, 3, 5, 7, 9);
            Scene("fresh wind 9 m/s (linen)", Banner(FlagStuff.Linen), 9, t => Upright(), t => Wind(9, t), none, 4, 3, 5, 7, 9);
            Scene("storm 17 m/s, soaked (wool)", Banner(FlagStuff.Wool), 9, t => Upright(), t => Wind(17, t, 1), none, 4, 3, 5, 7, 9);
            Scene("painted banner, 9 m/s", Banner(FlagStuff.Painted), 9, t => Upright(), t => Wind(9, t), none, 4, 3, 5, 7, 9);
            Scene("frozen stiff, 9 m/s (linen)", Banner(FlagStuff.Linen), 9, t => Upright(), t => Wind(9, t, 0, 1), none, 4, 3, 5, 7, 9);
            // the bearer runs at 5 m/s along x for three seconds, stops; then turns the staff about
            FlagPose Running(float t)
            {
                float x = t < 1 ? 0 : t < 4 ? 5 * (t - 1) : 15;
                FlagPose p = Upright(x);
                float turn = t < 5.5f ? 0 : Math.Min(1, (t - 5.5f) / 0.6f) * (float)Math.PI;
                p.OutX = (float)Math.Cos(turn); p.OutZ = (float)Math.Sin(turn);
                return p;
            }
            Scene("carried at a run, still air (silk)", Banner(FlagStuff.Silk), 8, Running, t => new FlagAir { Time = t }, none, 4, 0.9f, 2, 3.9f, 4.4f, 5.4f, 8);
            var man = new FlagBodies { Capsules = new float[] { 2.5f, 0.14f, 0.25f, 2.5f, 0.14f, 1.6f, 0.14f }, Count = 1 };
            Scene("falling over a lying man (linen)", Banner(FlagStuff.Linen), 7, Falling, t => new FlagAir { Time = t }, man, 4, 1, 1.9f, 2.25f, 2.6f, 4, 7);
            // lifted again from lying: the staff raised in a second and a half
            FlagPose Lifted(float t) => Falling(Math.Max(1f, 2.25f - Math.Max(0, t - 3) * 0.85f));
            FlagCloth down = Banner(FlagStuff.Linen);
            Run(down, 3, t => Falling(t + 4), t => new FlagAir { Time = t }, man);
            Scene("picked up again (linen)", down, 6, t => t < 3 ? Falling(9) : Lifted(t), t => new FlagAir { Time = t }, man, 4, 3, 3.6f, 4.2f, 4.8f, 6);
            Scene("nobori on staff and bar, 6 m/s (silk)", new FlagCloth(0.62f, 2.6f, 0, FlagHold.StaffAndBar, FlagStuff.Silk, 7, 17, 3, 0, 0.07f), 9, t => Upright(0, 4.2f), t => Wind(6, t), none, 4, 3, 5, 7, 9);
            Scene("pennon at a lance, 9 m/s (silk)", new FlagCloth(0.95f, 0.34f, 0.9f, FlagHold.Staff, FlagStuff.Silk, 13, 4, 4), 9, t => Upright(), t => Wind(9, t), none, 4, 3, 5, 7, 9);
            Scene("vexillum from its bar, 5 m/s (linen)", new FlagCloth(0.6f, 0.6f, 0, FlagHold.Bar, FlagStuff.Linen, 7, 7, 5, 0.9f), 9, t => new FlagPose { X = -0.3f, Y = 2.6f, DownY = -1, OutX = 1 }, t => { FlagAir a = Wind(5, t); (a.X, a.Z) = (a.Z, a.X); return a; }, none, 4, 3, 5, 7, 9);
            Scene("nearest: 17 by 12 points, 9 m/s (linen)", new FlagCloth(1.2f, 1.2f, 0, FlagHold.Staff, FlagStuff.Linen, 17, 12, 1), 9, t => Upright(), t => Wind(9, t), none, 4, 3, 5, 7, 9);
            Scene("nearest: 17 by 12 points, storm 17 m/s (silk)", new FlagCloth(1.2f, 1.2f, 0, FlagHold.Staff, FlagStuff.Silk, 17, 12, 1), 9, t => Upright(), t => Wind(17, t), none, 4, 7, 7.1f, 7.2f, 9);
            Scene("far off: 5 by 4 points, one step, 9 m/s", new FlagCloth(1.2f, 1.2f, 0, FlagHold.Staff, FlagStuff.Linen, 5, 4, 1), 9, t => Upright(), t => Wind(9, t), none, 1, 3, 5, 7, 9);
            // the cost: a frame's step of each fineness
            foreach (var (across, downs, steps) in new[] { (17, 12, 4), (13, 9, 4), (9, 6, 2), (5, 4, 1) })
            {
                var cloth = new FlagCloth(1.2f, 1.2f, 0, FlagHold.Staff, FlagStuff.Linen, across, downs, 1);
                Run(cloth, 2, t => Upright(), t => Wind(9, t), none, steps);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                const int Frames = 6000;
                for (int frame = 0; frame < Frames; frame++) cloth.Step(1 / 60f, steps, Upright(), Wind(9, 2 + frame / 60f), none);
                o.Append("COST ").Append(across).Append('x').Append(downs).Append(" at ").Append(steps).Append(" steps: ").Append(N((float)(watch.Elapsed.TotalMilliseconds * 1000 / Frames))).Append(" microseconds a frame\n");
            }
            if (file != null) File.WriteAllText(file, o.ToString());
            Assert.Pass(o.Length + " characters");
        }
    }
}
