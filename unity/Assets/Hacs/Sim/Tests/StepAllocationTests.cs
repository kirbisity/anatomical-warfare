using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Hacs.Game;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// What a step may allocate, so that it does not creep back (at 500 men the steps' garbage was the player's long frames), and that what the step
    /// writes over is never read after its time: the same battle with every slot made NaN as it is given back comes to the same hash.
    /// </summary>
    public class StepAllocationTests
    {
        private const int Ticks = 60, Warm = 40;

        /// <summary>The most a step of the 150-man battle may allocate on average, in KB (some 108 as this is written, the first volleys and blows in it), its frame's packets left out (their arrays lent, as the player lends them).</summary>
        private const double MostKb = 130;

        private static byte[] TickOf(int i)
        {
            double dt = HostSpec.MostSteps * SimStep.Step;
            var o = new HrplWriter(128);
            o.F64(dt); o.F64(1); o.F64(i * dt); o.U8(0); o.Bytes(Encoding.UTF8.GetBytes(BigBattleBench.CameraView));
            return o.Done();
        }

        private static string Fought(int ticks, bool poison)
        {
            BigBattleBench.Run run = BigBattleBench.Start(150);
            run.Host.World.Engine.Physics.Vec.Poison = poison;
            for (int i = 0; i < ticks; i++)
            {
                byte[] tick = TickOf(i);
                run.Host.Receive(LivePackets.Tick, tick, tick.Length);
            }
            Assert.That(run.Errors, Is.Empty);
            return WorldHash.Of(run.Host.World);
        }

        [Test, Timeout(300000)]
        public void NothingLentIsReadAfterItIsGivenBack() => Assert.That(Fought(Ticks, true), Is.EqualTo(Fought(Ticks, false)));

        [Test, Timeout(300000)]
        public void AStepOfABattleAllocatesLittle()
        {
            BigBattleBench.Run run = BigBattleBench.Start(150);
            LiveHost host = run.Host;
            var sound = new SoundFrame();
            var loose = new LooseFrame();
            var lent = new byte[1 << 20];
            host.SoundRent = () => sound;
            host.SoundSend = frame => { };
            host.LooseRent = () => loose;
            host.LooseSend = frame => { };
            host.PayloadRent = bytes => lent;
            long before = 0;
            int steps = 0;
            for (int i = 0; i < Warm + Ticks; i++)
            {
                byte[] tick = TickOf(i);
                if (i == Warm) { before = GC.GetAllocatedBytesForCurrentThread(); steps = host.Host.Steps; }
                host.Receive(LivePackets.Tick, tick, tick.Length);
            }
            double kb = (GC.GetAllocatedBytesForCurrentThread() - before) / 1024.0 / (host.Host.Steps - steps);
            Assert.That(run.Errors, Is.Empty);
            TestContext.WriteLine(kb.ToString("0.0") + " KB a step");
            Assert.That(kb, Is.LessThan(MostKb), "KB allocated a step (unity/bench/count names the sites: a slot of the engine's or of the man's room is the usual cure)");
        }

        /// <summary>An intent is made again in place: Blank must put back every field a new one has, one added since included.</summary>
        [Test]
        public void AnIntentEmptiedIsAsNew()
        {
            var used = new Intent();
            FieldInfo[] fields = typeof(Intent).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (FieldInfo field in fields) field.SetValue(used, Filled(field.FieldType));
            Hidden(used, "Blank");
            var fresh = new Intent();
            foreach (FieldInfo field in fields) Assert.That(field.GetValue(used), Is.EqualTo(field.GetValue(fresh)), field.Name);
        }

        /// <summary>A stance copied into a used one is the copy made anew: every field, and the key log's keys.</summary>
        [Test]
        public void AStanceCopiedIntoAnotherIsItsCopy()
        {
            var from = new Stance();
            foreach (FieldInfo field in typeof(Stance).GetFields(BindingFlags.Instance | BindingFlags.Public)) field.SetValue(from, Filled(field.FieldType));
            from.JsKeysFrom("blade", "lean");
            var into = new Stance { Blade = 9, Even = 3 };
            into.JsKeysFrom("width", "crouch", "even");
            Hidden(from, "CopyInto", into);
            Stance copy = from.Copy();
            foreach (FieldInfo field in typeof(Stance).GetFields(BindingFlags.Instance | BindingFlags.Public)) Assert.That(field.GetValue(into), Is.EqualTo(field.GetValue(copy)), field.Name);
            JsKeyLog a = ((IJsKeyLogged)into).KeyLog, b = ((IJsKeyLogged)copy).KeyLog;
            Assert.That(a, Is.Not.SameAs(((IJsKeyLogged)from).KeyLog));
            Assert.That(a.Count, Is.EqualTo(b.Count));
            for (int i = 0; i < a.Count; i++) Assert.That(a.KeyAt(i), Is.EqualTo(b.KeyAt(i)));
        }

        /// <summary>The loose things sent as rows are the packet's JSON's, row for row and to the same places.</summary>
        [Test, Timeout(300000)]
        public void LooseRowsAreTheJsonsRows()
        {
            BigBattleBench.Run run = BigBattleBench.Start(150);
            for (int i = 0; i < 80; i++) { byte[] tick = TickOf(i); run.Host.Receive(LivePackets.Tick, tick, tick.Length); }
            World world = run.Host.World;
            var rows = new LooseFrame();
            int count = LooseWeapons.Fill(world.Tables, world, rows, new V3Pool());
            Foundation.DataNode json = Foundation.Data.ParseJson(LooseWeapons.Json(world.Tables, world, true, out int written), "loose");
            Assert.That(count, Is.EqualTo(written).And.GreaterThan(0));
            Assert.That(json["w"].Items.Count, Is.EqualTo(rows.LooseArms.Count));
            for (int i = 0; i < rows.LooseArms.Count; i++)
            {
                LooseFrame.ArmRow w = rows.LooseArms[i];
                Foundation.DataNode n = json["w"].Items[i];
                Assert.That(n["k"].Text(), Is.EqualTo(w.Kind));
                Assert.That(n.Has("d"), Is.EqualTo(w.Dropped));
                Assert.That(Three(n["o"]).Concat(Three(n["y"]), Three(n["z"])), Is.EqualTo(new[] { w.Ox, w.Oy, w.Oz, w.Yx, w.Yy, w.Yz, w.Zx, w.Zy, w.Zz }));
            }
            Assert.That(json.Has("a") ? json["a"].Items.Count : 0, Is.EqualTo(rows.Shots.Count));
            for (int i = 0; i < rows.Shots.Count; i++)
            {
                LooseFrame.ShotRow s = rows.Shots[i];
                Foundation.DataNode n = json["a"].Items[i];
                Assert.That(Three(n["o"]).Concat(Three(n["v"])), Is.EqualTo(new[] { s.Ox, s.Oy, s.Oz, s.Vx, s.Vy, s.Vz }));
                Assert.That(n["l"].Number() != 0, Is.EqualTo(s.Landed));
                Assert.That(n["n"].Number(), Is.EqualTo(s.Length));
            }
            Assert.That(json.Has("b") ? json["b"].Items.Count : 0, Is.EqualTo(rows.Bows.Count));
            for (int i = 0; i < rows.Bows.Count; i++)
            {
                LooseFrame.BowRow b = rows.Bows[i];
                Foundation.DataNode n = json["b"].Items[i];
                Assert.That(new[] { n["f"].Number(), n["d"].Number(), n["hd"].Number(), n["ln"].Number() }, Is.EqualTo(new[] { b.Fighter, b.Draw, b.Handle, b.Length }));
                Assert.That(Three(n["h"]), Is.EqualTo(new[] { b.Hx, b.Hy, b.Hz }));
            }
        }

        /// <summary>A number rounded to its places with no text made is the number its toFixed text reads back as, to the bit.</summary>
        [Test]
        public void ANumberRoundedIsItsTextsNumber()
        {
            var random = new System.Random(7);
            void Same(double x)
            {
                for (int digits = 0; digits <= 7; digits++)
                {
                    double text = Foundation.Js.ParseNumber(Foundation.Js.ToFixed(x, digits)), number = Foundation.Js.ToFixedNumber(x, digits);
                    Assert.That(BitConverter.DoubleToInt64Bits(number), Is.EqualTo(BitConverter.DoubleToInt64Bits(text)), x.ToString("R") + " to " + digits);
                }
            }
            foreach (double x in new[] { 0, -0.0, 5e-5, -5e-5, 4.9999999999999996e-5, 1.00005, 0.00015, 0.5, 1.5, -2.5, double.Epsilon, 450359962737.0496, 4503599627370496, 1e15, 1e21, -1e300 }) Same(x);
            for (int i = 0; i < 20000; i++)
            {
                Same((random.NextDouble() - 0.5) * 1000);
                Same(random.Next(-2000000, 2000000) / 20000.0);
                Same((random.NextDouble() - 0.5) * Math.Pow(10, random.Next(-12, 14)));
            }
        }

        /// <summary>A loop over a map or a set sees what a JS one does: what is added in it, not what is removed; an object's keys as they were at its start.</summary>
        [Test]
        public void ALoopOverAMapIsLive()
        {
            var map = new Foundation.OrderedMap<string, int> { };
            map["a"] = 1; map["b"] = 2; map["c"] = 3;
            var seen = new List<string>();
            foreach (KeyValuePair<string, int> each in map)
            {
                seen.Add(each.Key + each.Value);
                if (each.Key == "a") { map.Remove("b"); map["d"] = 4; map["c"] = 9; }
                if (each.Key == "c") { foreach (KeyValuePair<string, int> inner in map) if (inner.Key == "c") break; map["b"] = 5; }
            }
            Assert.That(seen, Is.EqualTo(new[] { "a1", "c9", "d4", "b5" }));
            for (int i = 0; i < 100; i++) { map["x"] = i; map.Remove("x"); }
            Assert.That(map.Slots, Is.LessThan(40), "compacted again once no loop is open");
            var made = new Foundation.OrderedMap<string, int>(jsObjectKeys: true);
            made["z"] = 1; made["10"] = 2; made["2"] = 3; made["y"] = 4;
            seen.Clear();
            foreach (KeyValuePair<string, int> each in made) { seen.Add(each.Key); if (each.Key == "2") { made["w"] = 1; made.Remove("z"); } }
            Assert.That(seen, Is.EqualTo(new[] { "2", "10", "y" }));
            made.Remove("2"); made.Remove("10");
            seen.Clear();
            foreach (KeyValuePair<string, int> each in made) seen.Add(each.Key);
            Assert.That(seen, Is.EqualTo(new[] { "y", "w" }));
        }

        // (the simulation shows its tests no internals: the two are called by name)
        private static void Hidden(object on, string name, params object[] with) => on.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(on, with);

        private static double[] Three(Foundation.DataNode n) => new[] { n[0].Number(), n[1].Number(), n[2].Number() };

        private static object Filled(Type type)
        {
            Type of = Nullable.GetUnderlyingType(type) ?? type;
            if (of == typeof(double)) return 1.5;
            if (of == typeof(bool)) return true;
            if (of == typeof(uint)) return 5u;
            if (of == typeof(string)) return "l";
            if (of == typeof(double[])) return new double[3];
            if (of == typeof(JsKeyLog)) return JsKeyLog.Of("twist");
            return Activator.CreateInstance(of);
        }
    }

    internal static class ArraysJoined
    {
        public static double[] Concat(this double[] first, params double[][] more)
        {
            var all = new List<double>(first);
            foreach (double[] each in more) all.AddRange(each);
            return all.ToArray();
        }
    }
}
