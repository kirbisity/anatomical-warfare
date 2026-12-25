using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Game.Tutorial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// HRPL v14 (the REBUILT packet) round trip: the hub's <see cref="LiveHost"/> speaks 14 over the tutorial's yard, its packets go through a
    /// <see cref="LiveReceiver"/> into <see cref="LiveJsFrames"/>; when the yard makes a man over (the harness put on the trainee, the knight swapped
    /// in) the viewer's <see cref="IFrameSource.RebuiltSerial"/> for him goes up, <see cref="IFrameSource.Fighter"/> is his new record, and a man not
    /// remade, and a stream of 13, keep serial 0.
    /// </summary>
    public class V14RebuiltTests
    {
        private static LiveHostData Data => CSharpSim.Data;

        private sealed class Yard
        {
            public readonly LiveHost Host;
            public readonly LiveReceiver Receiver = new LiveReceiver { Name = "v14 test" };
            private double _clock;

            public Yard(int version)
            {
                Host = new LiveHost(Data, () => 0, (kind, payload, length) => Receiver.Apply(kind, payload, length), version);
                byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"tutorial\",\"key\":\"yard\"},\"seed\":1,\"playAs\":0}");
                Host.Receive(LivePackets.Start, start, start.Length);
            }

            public void Tick()
            {
                var w = new HrplWriter(64);
                w.F64(0.02);
                w.F64(1);
                w.F64(_clock += 0.02);
                w.U8(0);
                w.Bytes(Encoding.UTF8.GetBytes("{\"view\":{\"eye\":[-5,0],\"at\":[-1,0],\"half\":0.6}}"));
                byte[] payload = w.Done();
                Host.Receive(LivePackets.Tick, payload, payload.Length);
            }

            public void SkipTo(string key)
            {
                for (int i = 0; i < TutorialSteps.All.Count && Data.Tutorial.Current.Key != key; i++)
                {
                    Data.Tutorial.RequestSkip();
                    Tick();
                }
                Assert.AreEqual(key, Data.Tutorial.Current.Key);
            }
        }

        [TearDown]
        public void Clear() => Data.Tutorial.Publish(null);

        [Test]
        public void ARemadeMan_BumpsHisSerial_AndFighterIsHisNewRecord()
        {
            var yard = new Yard(RecordedJsFrames.RebuiltVersion);
            Assert.IsNull(yard.Receiver.Failure);
            Assert.AreEqual(RecordedJsFrames.RebuiltVersion, yard.Receiver.HrplVersion);
            LiveJsFrames frames = yard.Receiver.Frames;
            IFrameSource source = frames;
            var rebuilt = new System.Collections.Generic.List<int>();
            frames.FighterRebuilt += who => rebuilt.Add(who);
            yard.SkipTo("armour");
            Assert.AreEqual(0, source.RebuiltSerial(0));
            FighterInfo before = source.Fighter(0);
            yard.SkipTo("deflect");
            yard.Tick();
            Assert.IsNull(yard.Receiver.Failure);
            Assert.GreaterOrEqual(source.RebuiltSerial(0), 1, "the trainee was remade");
            Assert.GreaterOrEqual(source.RebuiltSerial(1), 1, "the knight was swapped in");
            Assert.AreNotSame(before, source.Fighter(0));
            Assert.AreEqual(source.RebuiltSerial(0) + source.RebuiltSerial(1), rebuilt.Count, "one event for each");
            // the frame it applies from is one the stream has, and the frames still read (the layout is unchanged)
            Assert.LessOrEqual(source.RebuiltFrame(0), source.FrameCount);
            FrameBuffer buffer = source.CreateBuffer();
            Assert.DoesNotThrow(() => source.ReadFrame(source.FrameCount - 1, buffer));
            Assert.AreEqual(0, source.RebuiltSerial(source.FighterCount), "no such man: 0");
        }

        [Test]
        public void ARecordedFileOrAStreamBelow14_NeverRebuilds()
        {
            var yard = new Yard(RecordedJsFrames.EraVersion);
            yard.SkipTo("deflect");
            yard.Tick();
            Assert.IsNull(yard.Receiver.Failure);
            for (int i = 0; i < yard.Receiver.Frames.FighterCount; i++) Assert.AreEqual(0, ((IFrameSource)yard.Receiver.Frames).RebuiltSerial(i));
            IFrameSource recorded = RecordedJsFrames.FromFile(System.IO.Path.Combine(Application.dataPath, "Hacs", "Viewer", "Replays", "duel-sengoku.bytes"));
            Assert.AreEqual(0, recorded.RebuiltSerial(0));
            Assert.AreEqual(0, recorded.RebuiltFrame(0));
        }

        /// <summary>A weapon let go is loose from the drawn frame it was let go at, not from the answer that told of it; between two answers it is drawn between them.</summary>
        [Test]
        public void ALooseWeaponIsOfTheFrameDrawn()
        {
            var yard = new Yard(RecordedJsFrames.RebuiltVersion);
            LiveJsFrames frames = yard.Receiver.Frames;
            IFrameSource source = frames;
            for (int k = 0; k < 4; k++) yard.Tick();
            void Tell(double along)
            {
                var loose = new Hacs.Game.Frames.LooseFrame();
                loose.LooseArms.Add(new Hacs.Game.Frames.LooseFrame.ArmRow { Kind = "guandao", Ox = along, Yy = 1, Zz = 1 });
                frames.Apply(LivePackets.Loose, System.Array.Empty<byte>(), 0, null, loose);
            }
            int first = frames.FrameCount - 1;
            Tell(1);
            frames.DrawnFrame = first - 1;
            Assert.AreEqual(0, source.Loose.Count, "a frame before he let it go");
            frames.DrawnFrame = first;
            Assert.AreEqual(1, source.Loose.Count);
            while (frames.FrameCount - 1 == first) yard.Tick();
            int second = frames.FrameCount - 1;
            Tell(1.5);
            frames.DrawnFrame = first;
            Assert.AreEqual(1f, source.Loose[0].Arms[0], 1e-4f, "where it was at the frame drawn");
            frames.DrawnFrame = (first + second) / 2.0;
            Assert.AreEqual(1.25f, source.Loose[0].Arms[0], 1e-4f, "between the two");
            frames.DrawnFrame = second;
            Assert.AreEqual(1.5f, source.Loose[0].Arms[0], 1e-4f);
        }

        /// <summary>A shield let go is among the loose things, told apart from the weapons and whose it was; it lies as it was held.</summary>
        [Test]
        public void ALostShieldIsLoose_AndTurnedAsItWasHeld()
        {
            var yard = new Yard(RecordedJsFrames.RebuiltVersion);
            LiveJsFrames frames = yard.Receiver.Frames;
            for (int k = 0; k < 4; k++) yard.Tick();
            var loose = new Hacs.Game.Frames.LooseFrame();
            loose.LooseArms.Add(new Hacs.Game.Frames.LooseFrame.ArmRow { Kind = "guandao", Yy = 1, Zz = 1 });
            loose.Shields.Add(new Hacs.Game.Frames.LooseFrame.ShieldRow { Kind = "heater", Bearer = 1, Ox = 2, Oy = 1, Oz = 3, Yy = 1, Zx = 0.6, Zz = 0.8 });
            frames.Apply(LivePackets.Loose, System.Array.Empty<byte>(), 0, null, loose);
            frames.DrawnFrame = frames.FrameCount - 1;
            var lies = ((IFrameSource)frames).Loose;
            Assert.AreEqual(2, lies.Count);
            Assert.AreEqual(0, lies[0].Shield);
            Assert.AreEqual(2, lies[1].Shield, "the second man's");
            var facing = new[] { lies[1].Arms[6], lies[1].Arms[7], lies[1].Arms[8] };
            Assert.IsTrue(WeaponPlacement.Shield(facing, 0, new Vector3(2, 1, SimDrawn.Z(3f)), out Matrix4x4 held));
            Matrix4x4 lying = WeaponPlacement.Lying(lies[1].Arms);
            for (int k = 0; k < 16; k++) Assert.AreEqual(held[k], lying[k], 1e-4f, "upright, it is turned as in his hand");
        }

        /// <summary>A live fight's tables grow: a lost shield of a kind that came after the meshes were tied is drawn, and does not break the frame off (Hattin, 12-25).</summary>
        [Test]
        public void ALostShieldOfAKindThatCameLater_IsDrawn()
        {
            var yard = new Yard(RecordedJsFrames.RebuiltVersion);
            LiveJsFrames frames = yard.Receiver.Frames;
            for (int k = 0; k < 4; k++) yard.Tick();
            var arms = new WeaponRenderer(new WeaponMeshes(WeaponMeshFile.FromBytes(File.ReadAllBytes(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Weapons", "weaponmeshes.bytes")))), new Material(Shader.Find(BattleViewer.PropShader)));
            arms.Bind(frames);
            ((List<ShieldInfo>)frames.Shields).Add(new ShieldInfo { Kind = "heater" });
            arms.Bind(frames);
            var loose = new Hacs.Game.Frames.LooseFrame();
            loose.Shields.Add(new Hacs.Game.Frames.LooseFrame.ShieldRow { Kind = "heater", Bearer = 1, Ox = 2, Oy = 1, Oz = 3, Yy = 1, Zx = 0.6, Zz = 0.8 });
            frames.Apply(LivePackets.Loose, System.Array.Empty<byte>(), 0, null, loose);
            Assert.AreEqual(1, ((IFrameSource)frames).Loose.Count);
            Assert.DoesNotThrow(() => arms.AddLoose(frames));
            Assert.IsTrue(arms.DrawsShield((byte)frames.Shields.Count), "the later kind has its mesh");
        }

        [Test]
        public void ARebuiltPacketForNoSuchMan_IsRefused()
        {
            var yard = new Yard(RecordedJsFrames.RebuiltVersion);
            LiveJsFrames frames = yard.Receiver.Frames;
            // (the layout checks, a man given a horse or taken out of the EXPR block, are the same refusal: InvalidDataException) a packet for a man that is not there
            var o = new HrplWriter(64);
            o.U32(1);
            o.U16(40);
            byte[] bad = o.Done();
            Assert.Throws<System.IO.InvalidDataException>(() => frames.Apply(LiveJsFrames.RebuiltKind, bad, bad.Length));
        }
    }
}
