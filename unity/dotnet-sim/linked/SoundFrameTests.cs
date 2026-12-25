#if !UNITY_5_3_OR_NEWER // dotnet-sim only: it links the viewer's AudioJson and SoundTypes (Hacs.Sim.Tests.csproj), which Unity's Hacs.Sim.Tests assembly does not see
using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Tests.Bench;
using Hacs.Viewer.Audio;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice P-SOUND: the live path's typed sound frame (Game/Frames/SoundFrame.cs) carries what the JSON sound packet carries. Two hosts fight the same
    /// 120-man battle on the same ticks, one writing the whole JSON packet (as replays, fixtures and the twin read it), one filling a SoundFrame beside a
    /// packet without the men. Each tick (a sound packet is a tick's, of several steps) the frame's men must read as AudioJson.Parse + AudioFighter.Read
    /// of the JSON packet's do (every field, bit for bit, NaN as NaN), and the rest of the packet (time, events, winner, voices, corners, place) must hold
    /// the same JSON values. The run goes on past 300 steps.
    /// </summary>
    public class SoundFrameTests
    {
        private sealed class Side
        {
            public readonly BigBattleBench.Run Run = new BigBattleBench.Run();
            public readonly List<string> Sound = new List<string>();
            public readonly List<SoundFrame> Frames = new List<SoundFrame>();
            private SoundFrame _pending;

            public Side(bool typed, bool events = false)
            {
                Run.Host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) =>
                {
                    if (kind == LivePackets.Error) Run.Errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
                    if (kind != HrplCues.Kind) return;
                    Sound.Add(Encoding.UTF8.GetString(payload, 0, length));
                    Frames.Add(_pending);
                    _pending = null;
                });
                if (typed)
                {
                    // (a new frame each tick: the test keeps every tick's; the viewer's pool reuses)
                    Run.Host.SoundRent = () => new SoundFrame { TakesEvents = events };
                    Run.Host.SoundSend = frame => _pending = frame;
                }
                byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"custom\",\"battle\":" + BigBattleBench.CustomFile(60) + "},\"seed\":1,\"playAs\":-1}");
                Run.Host.Receive(LivePackets.Start, start, start.Length);
                Assert.That(Run.Errors, Is.Empty, "the start");
            }
        }

        [Test]
        public void TheTypedFrameReadsAsTheJsonPacketDoesAtEveryTick()
        {
            var json = new Side(false);
            var typed = new Side(true);
            for (int i = 0; json.Run.Host.Host.Steps < 300 && i < 400; i++)
            {
                BigBattleBench.Tick(json.Run, i, BigBattleBench.CameraView);
                BigBattleBench.Tick(typed.Run, i, BigBattleBench.CameraView);
                Assert.That(json.Run.Errors, Is.Empty);
                Assert.That(typed.Run.Errors, Is.Empty);
                Assert.That(typed.Sound.Count, Is.EqualTo(json.Sound.Count), "a packet each");
            }
            Assert.That(json.Run.Host.Host.Steps, Is.GreaterThanOrEqualTo(300));
            Assert.That(typed.Run.Host.Host.Steps, Is.EqualTo(json.Run.Host.Host.Steps), "the same steps with the typed path on");
            Assert.That(json.Sound.Count, Is.GreaterThan(10));
            var fromJson = new AudioFighter();
            var fromFrame = new AudioFighter();
            int checkedMen = 0;
            for (int p = 0; p < json.Sound.Count; p++)
            {
                AudioJson whole = AudioJson.Parse(json.Sound[p]);
                AudioJson rest = AudioJson.Parse(typed.Sound[p]);
                SoundFrame frame = typed.Frames[p];
                Assert.That(frame, Is.Not.Null, "packet " + p + " carries its frame");
                Assert.That(rest["fighters"], Is.Null, "the typed packet leaves the men out");
                AudioJson men = whole["fighters"];
                Assert.That(frame.Count, Is.EqualTo(men.Count), "packet " + p + ": the men");
                for (int i = 0; i < men.Count; i++)
                {
                    fromJson.Read(men[i]);
                    fromFrame.Read(frame, i);
                    string at = "packet " + p + " man " + i + ": ";
                    Assert.That(fromFrame.Id, Is.EqualTo(fromJson.Id), at + "id");
                    Assert.That(fromFrame.State, Is.EqualTo(fromJson.State), at + "state");
                    Assert.That(fromFrame.Dormant, Is.EqualTo(fromJson.Dormant), at + "dormant");
                    Assert.That(fromFrame.Crawling, Is.EqualTo(fromJson.Crawling), at + "crawling");
                    Assert.That(fromFrame.Panicked, Is.EqualTo(fromJson.Panicked), at + "panicked");
                    Same(fromJson.Fear, fromFrame.Fear, at + "fear");
                    Same(fromJson.Adrenaline, fromFrame.Adrenaline, at + "adrenaline");
                    Same(fromJson.Exertion, fromFrame.Exertion, at + "exertion");
                    for (int k = 0; k < 3; k++)
                    {
                        Same(fromJson.Head[k], fromFrame.Head[k], at + "head " + k);
                        Same(fromJson.Pelvis[k], fromFrame.Pelvis[k], at + "pelvis " + k);
                    }
                    checkedMen++;
                }
                foreach (string key in new[] { "time", "events", "winner", "voices", "corners", "place" })
                    Assert.That(Text(rest[key]), Is.EqualTo(Text(whole[key])), "packet " + p + ": " + key);
            }
            Assert.That(checkedMen, Is.GreaterThan(120 * 10), "a good many ticks of men were compared");
        }

        /// <summary>A frame that takes the events carries, with an empty packet, every event and the winner that the JSON packet does; a bout's first packet stays JSON (the voices).</summary>
        [Test]
        public void TheTypedEventsAreTheJsonPacketsAtEveryTick()
        {
            var json = new Side(false);
            var typed = new Side(true, true);
            for (int i = 0; json.Run.Host.Host.Steps < 300 && i < 400; i++)
            {
                BigBattleBench.Tick(json.Run, i, BigBattleBench.CameraView);
                BigBattleBench.Tick(typed.Run, i, BigBattleBench.CameraView);
            }
            Assert.That(typed.Run.Errors, Is.Empty);
            Assert.That(typed.Sound.Count, Is.EqualTo(json.Sound.Count).And.GreaterThan(10));
            Assert.That(typed.Frames[0].HasEvents, Is.False);
            Assert.That(AudioJson.Parse(typed.Sound[0])["voices"], Is.Not.Null);
            int events = 0;
            for (int p = 1; p < json.Sound.Count; p++)
            {
                AudioJson whole = AudioJson.Parse(json.Sound[p]);
                SoundFrame frame = typed.Frames[p];
                Assert.That(typed.Sound[p], Is.Empty, "packet " + p);
                Assert.That(frame.HasEvents, Is.True, "packet " + p);
                Assert.That(frame.Winner, Is.EqualTo(whole.Str("winner")));
                Assert.That(frame.Time, Is.EqualTo(whole.Num("time")), "packet " + p + ": the fight's clock");
                List<AudioJson> want = whole["events"].Items;
                Assert.That(frame.Events.Count, Is.EqualTo(want.Count), "packet " + p + ": the events");
                for (int i = 0; i < want.Count; i++, events++)
                {
                    SoundEvent a = SoundEvent.FromJson(want[i]), b = SoundEvent.FromCue(frame.Events[i]);
                    foreach (System.Reflection.FieldInfo field in typeof(SoundEvent).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
                        Assert.That(field.GetValue(b), Is.EqualTo(field.GetValue(a)), "packet " + p + " event " + i + " (" + a.Type + "): " + field.Name);
                }
            }
            Assert.That(events, Is.GreaterThan(100), "a good many events were compared");
        }

        private static void Same(double want, double got, string what)
        {
            Assert.That(BitConverter.DoubleToInt64Bits(got), Is.EqualTo(BitConverter.DoubleToInt64Bits(want)), what + " " + want + " vs " + got);
        }

        private static string Text(AudioJson v)
        {
            if (v == null) return "<absent>";
            switch (v.Kind)
            {
                case AudioJsonKind.Number: return "n" + v.Number.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                case AudioJsonKind.Bool: return v.Bool ? "true" : "false";
                case AudioJsonKind.String: return "s" + v.Text;
                case AudioJsonKind.Null: return "null";
                case AudioJsonKind.Array:
                {
                    var o = new StringBuilder("[");
                    for (int i = 0; i < v.Items.Count; i++) o.Append(Text(v.Items[i])).Append(',');
                    return o.Append(']').ToString();
                }
                default:
                {
                    var o = new StringBuilder("{");
                    for (int i = 0; i < v.Fields.Count; i++) o.Append(v.Fields[i].Key).Append(':').Append(Text(v.Fields[i].Value)).Append(',');
                    return o.Append('}').ToString();
                }
            }
        }
    }
}
#endif
