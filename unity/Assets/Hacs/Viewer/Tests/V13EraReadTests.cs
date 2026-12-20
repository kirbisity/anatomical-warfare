using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// HRPL v13 (K-ERA) on the read side: what the hub's <see cref="LiveEncoder"/> writes in v13 (face colour, stirrups, head side and out) the viewer's
    /// <see cref="HrplHeader"/> reads back, and what a v12 stream or file holds reads as it did, with the defaults (no face colour, stirrups drawn, side 0, out 0).
    /// The bout is Guan Yu, a Han lancer (both before the stirrup) and a knight (after it), each mounted, from the roster's own inputs.
    /// </summary>
    public class V13EraReadTests
    {
        private static LiveHostData Data => CSharpSim.Data;
        private const uint GuanYuFaceColour = 0xffb06c48;

        private static World Riders()
        {
            DataNode roster = Hacs.Sim.Foundation.Data.ParseJson(Data.ReadData("roster.json"), "roster");
            var entries = new StringBuilder();
            foreach (DataNode unit in roster["tables"]["WARRIORS"].Items)
            {
                string key = unit["key"].Text();
                if (key != "guanYu" && key != "hanLancer" && key != "kirbis") continue;
                string inputs = HostRecorder.Json(unit["inputs"]);
                Assert.IsFalse(inputs.Contains("\"mounted\""), key + " is not already mounted");
                if (entries.Length > 0) entries.Append(',');
                entries.Append("{\"inputs\":{\"mounted\":true,").Append(inputs, 1, inputs.Length - 1).Append(",\"corner\":\"").Append(key == "kirbis" ? "blue" : "red").Append("\"}");
            }
            string setup = "{\"mode\":\"sandbox\",\"scenario\":null,\"muster\":null,\"entries\":[" + entries + "],\"seed\":3,\"place\":null}";
            return LiveSetup.CreateSim(LiveSetup.Read(Hacs.Sim.Foundation.Data.ParseJson(setup, "v13"), null), Data.T, Data.Ai, Data.ReadData);
        }

        private static LiveEncoder Encoder(World world, int version) =>
            new LiveEncoder(Data.T, world, new HrplSpec { Title = "v13", Key = "v13", Stride = 1 }, Data.Faces, version, version >= 13 ? Data.Era : null);

        private static HrplHeader Header(LiveEncoder encoder)
        {
            var out_ = new HrplWriter(1 << 16);
            encoder.WriteHeader(out_, 0);
            return HrplHeader.Read(out_.Done());
        }

        private static int Guan(HrplHeader h)
        {
            int found = -1;
            for (int i = 0; i < h.FighterCount; i++)
                if (h.Fighters[i].FaceColor != 0) { Assert.AreEqual(-1, found, "only one man wears a face colour"); found = i; }
            return found;
        }

        [Test]
        public void GuanYusFaceColourRidesInTheV13FaceRecord_AndNoOneElsesDoes()
        {
            HrplHeader h = Header(Encoder(Riders(), 13));
            Assert.AreEqual(13, h.Version);
            int guan = Guan(h);
            Assert.GreaterOrEqual(guan, 0, "a man has a face colour");
            Assert.AreEqual(GuanYuFaceColour, h.Fighters[guan].FaceColor);
            Assert.IsNotNull(h.Fighters[guan].Body.Face.Cast, "and he has his photo cast beside it");
        }

        [Test]
        public void ARiderBeforeTheStirrupHasNoIrons_AKnightHasThem()
        {
            HrplHeader h = Header(Encoder(Riders(), 13));
            int guan = Guan(h), iron = 0, bare = 0;
            for (int i = 0; i < h.FighterCount; i++)
            {
                Assert.IsNotNull(h.Fighters[i].Horse, "all three ride");
                if (h.Fighters[i].Horse.Stirrups) iron++; else bare++;
            }
            Assert.IsFalse(h.Fighters[guan].Horse.Stirrups, "Guan Yu's era rode without stirrups");
            Assert.AreEqual(1, iron, "the knight alone has them");
            Assert.AreEqual(2, bare, "Guan Yu and the Han lancer do not");
        }

        [Test]
        public void AnExprRecordsHeadSideAndOutAreRead_AfterItsFifteenBytes()
        {
            World world = Riders();
            LiveEncoder encoder = Encoder(world, 13);
            HrplHeader h = Header(encoder);
            Assert.AreEqual(FaceExprFrame.Bytes + EraExpr.Extra, h.ExprStride);
            Assert.AreEqual(h.FighterCount, h.ExprCount, "each man is drawn in full");
            int a = 0, b = 1, c = 2;
            // (a blow to a's head from his own left: Yaw.Rotate's left is (sin, 0, cos); b knocked out; c dead)
            Fighter man = world.Fighters[a];
            world.Events.Add(new SimEvent
            {
                Time = 0, Kind = "landed", Attacker = 1, Defender = man.Id, Target = JsValue.Of("head"),
                Normal = new[] { Math.Sin(man.Yaw), 0, Math.Cos(man.Yaw) }, Effects = new List<string>(),
            });
            world.Fighters[b].State = "out";
            world.Fighters[c].State = "out";
            world.Fighters[c].DiedAt = 1.5;
            var frame = new HrplWriter(1 << 16);
            encoder.WriteFrame(0, frame, true);
            byte[] bytes = frame.Done();
            int block = HrplReader.ExprAt(h, 0, true);
            Assert.AreEqual(bytes.Length, block + h.ExprBytes, "the EXPR block ends the frame, stride by stride");
            EraExpr x = EraExpr.At(bytes, block + h.ExprSlot[a] * h.ExprStride);
            EraExpr y = EraExpr.At(bytes, block + h.ExprSlot[b] * h.ExprStride);
            EraExpr z = EraExpr.At(bytes, block + h.ExprSlot[c] * h.ExprStride);
            Assert.AreEqual(EraExpr.SideLeft, x.HeadSide);
            Assert.AreEqual(EraExpr.OutNone, x.Out);
            Assert.AreEqual(EraExpr.SideNone, y.HeadSide);
            Assert.AreEqual(EraExpr.OutKnockedOut, y.Out);
            Assert.AreEqual(EraExpr.SideNone, z.HeadSide);
            Assert.AreEqual(EraExpr.OutDead, z.Out);
        }

        [Test]
        public void AV12StreamReadsAsBefore_WithTheDefaults()
        {
            LiveEncoder encoder = Encoder(Riders(), 12);
            HrplHeader h = Header(encoder);
            Assert.AreEqual(12, h.Version);
            Assert.AreEqual(FaceExprFrame.Bytes, h.ExprStride);
            for (int i = 0; i < h.FighterCount; i++)
            {
                Assert.AreEqual(0u, h.Fighters[i].FaceColor);
                Assert.IsTrue(h.Fighters[i].Horse.Stirrups, "stirrups drawn, as v12 always did");
            }
            var frame = new HrplWriter(1 << 16);
            encoder.WriteFrame(0, frame, true);
            Assert.AreEqual(HrplReader.ExprAt(h, 0, true) + h.ExprBytes, frame.Done().Length);
        }

        [Test]
        public void AV12ReplayFileReadsAsBefore_WithTheDefaults()
        {
            RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Replays", "duel-sengoku.bytes"));
            Assert.AreEqual(12, replay.FileVersion);
            for (int i = 0; i < replay.FighterCount; i++)
            {
                Assert.AreEqual(0u, replay.Fighter(i).FaceColor);
                if (replay.Fighter(i).Horse != null) Assert.IsTrue(replay.Fighter(i).Horse.Stirrups);
                EraExpr e = replay.ReadEraExpr(10, i);
                Assert.AreEqual(0, e.HeadSide);
                Assert.AreEqual(0, e.Out);
            }
        }

        private static byte[] Hello(int hrpl)
        {
            var o = new HrplWriter(64);
            o.U16(1);
            o.U16(hrpl);
            o.F64(0);
            o.Str("hacs-csharp");
            o.Str("");
            return o.Done();
        }

        [Test]
        public void TheReceiverTakesAHelloOfV12AndV13_AndRefusesOthers()
        {
            foreach (int version in new[] { 12, 13 })
            {
                var receiver = new LiveReceiver();
                byte[] hello = Hello(version);
                receiver.Apply(LiveJsFrames.Hello, hello, hello.Length);
                Assert.IsNull(receiver.Failure, "HRPL " + version);
                Assert.AreEqual(version, receiver.HrplVersion);
            }
            // (a version this side does not speak: the next after the newest, v15's sculpt, which was this probe's 15 before it)
            LogAssert.Expect(LogType.Error, new Regex("the producer speaks protocol 1 and HRPL 16"));
            var refusing = new LiveReceiver();
            byte[] later = Hello(RecordedJsFrames.SculptVersion + 1);
            refusing.Apply(LiveJsFrames.Hello, later, later.Length);
            Assert.IsNotNull(refusing.Failure);
        }
    }
}
