using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Hacs.Game;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Frames
{
    /// <summary>
    /// Slice B2's harness (the frame producer, Core/Game/Frames): for the chosen frames of the eight replays, the world in ORC's form and the
    /// bytes replay.mjs's encoder wrote for that frame, with its state before it (Tools~/golden/frames.mjs -> Probes~/b2-frames). Each record the
    /// producer makes from the C# world, through the engine contract (IBoutView), is compared byte for byte with the JS's; a record not ported
    /// stops at its NotPortedException. The table of kinds is the work list: every record is equal or not ported, never different.
    /// </summary>
    public class FrameRecordTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static string Dir(params string[] parts) => Path.Combine(SimFiles.Root, "Tests", "Probes~", "b2-frames", Path.Combine(parts));

        private static string Gunzip(string path)
        {
            using (var file = File.OpenRead(path))
            using (var gz = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gz, Encoding.UTF8)) return reader.ReadToEnd();
        }

        public sealed class Tally
        {
            public int Equal;
            public int Differs;
            public int NotPorted;
            public int Threw;
            public string Site;
            public readonly List<string> First = new List<string>();
        }

        private sealed class Outcomes
        {
            public readonly Dictionary<string, Tally> Kinds = new Dictionary<string, Tally>();
            public readonly List<string> Fights = new List<string>();
            public int Frames;

            public Tally Of(string kind)
            {
                if (!Kinds.TryGetValue(kind, out Tally tally)) Kinds[kind] = tally = new Tally();
                return tally;
            }

            /// <summary>Runs `make` (the C# record's bytes) against the JS's, and tallies it under its kind.</summary>
            public void Compare(string kind, string where, byte[] expected, Func<byte[]> make)
            {
                Tally tally = Of(kind);
                byte[] actual;
                try
                {
                    actual = make();
                }
                catch (NotPortedException e)
                {
                    tally.NotPorted++;
                    tally.Site = e.Message;
                    return;
                }
                catch (Exception e)
                {
                    tally.Threw++;
                    if (tally.First.Count < 5) tally.First.Add(where + ": threw " + e.GetType().Name + ": " + e.Message);
                    return;
                }
                if (actual.SequenceEqual(expected)) { tally.Equal++; return; }
                tally.Differs++;
                if (tally.First.Count < 5)
                {
                    int at = 0;
                    while (at < Math.Min(actual.Length, expected.Length) && actual[at] == expected[at]) at++;
                    tally.First.Add(where + ": " + actual.Length + " bytes against " + expected.Length + ", first difference at byte " + at);
                }
            }
        }

        private static Outcomes _outcomes;

        private static byte[] Slice(byte[] bytes, int at, int length)
        {
            var slice = new byte[length];
            Buffer.BlockCopy(bytes, at, slice, 0, length);
            return slice;
        }

        /// <summary>Every chosen frame of every fight, each record made and compared (once, for every test here).</summary>
        private static Outcomes Run()
        {
            if (_outcomes != null) return _outcomes;
            var outcomes = new Outcomes();
            DataNode index = Data.Parse(File.ReadAllText(Dir("index.json")), "index.json");
            foreach (DataNode entry in index["fights"].Items)
            {
                string fight = entry["fight"].Text();
                outcomes.Fights.Add(fight);
                DataNode doc = Data.Parse(Gunzip(Dir(fight, "frames.json.gz")), fight + "/frames.json.gz");
                int fighters = doc["fighters"].Int();
                int[] mounts = doc["mounts"].Items.Select(item => item.Int()).ToArray();
                int men = doc["men"].Count;
                foreach (DataNode chosen in doc["chosen"].Items)
                {
                    int frame = chosen["frame"].Int();
                    string where = fight + " frame " + frame;
                    World world = new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(Gunzip(Dir(fight, chosen["world"].Text()))));
                    IBoutView bout = world;
                    outcomes.Frames++;
                    DataNode stateNode = chosen["state"];
                    var state = new HrplFrameState { MountOf = mounts };
                    foreach (DataNode key in stateNode["weapons"].Items) state.WeaponKeys.Add(key.Text());
                    foreach (DataNode key in stateNode["shields"].Items) state.ShieldKeys.Add(key.Text());
                    bool absolute = frame == 0;
                    DataNode bytesNode = chosen["bytes"];
                    byte[] frameBytes = Convert.FromBase64String(bytesNode["frame"].Text());
                    IReadOnlyList<DataNode> records = bytesNode["records"].Items;
                    for (int i = 0; i < fighters; i++)
                    {
                        int at = records[i]["at"].Int();
                        string man = where + " fighter " + i;
                        int[] previous = absolute ? null : stateNode["previous"][i].Items.Select(item => item.Int()).ToArray();
                        int[] layout = HrplFrames.Layout(bout, state, i);
                        int index_ = i;
                        outcomes.Compare("HEAD", man, Slice(frameBytes, at, 11), () =>
                        {
                            var out_ = new HrplWriter(16);
                            HrplFrames.WriteHead(out_, HrplFrames.Head(bout, state, index_));
                            return out_.Done();
                        });
                        at += 11;
                        int offset = 0;
                        string[] kinds = { "PARTICLES", "HELD", "SHIELD", "MOUNT", "ARMS" };
                        for (int s = 0; s < 5; s++)
                        {
                            int count = layout[s];
                            int size = count * (absolute ? 4 : 2);
                            var section = (HrplSection)s;
                            int from = offset;
                            if (count > 0 || s != (int)HrplSection.Horse)
                            {
                                outcomes.Compare(kinds[s], man, Slice(frameBytes, at, size), () =>
                                {
                                    var out_ = new HrplWriter(size + 1);
                                    int[] base_ = previous == null ? new int[from + count] : (int[])previous.Clone();
                                    HrplFrames.WriteChannels(out_, HrplFrames.Channels(bout, state, index_, section), base_, from, absolute);
                                    return out_.Done();
                                });
                            }
                            at += size;
                            offset += count;
                        }
                    }
                    DataNode expr = bytesNode["expr"];
                    for (int m = 0; m < men; m++)
                    {
                        int man = m;
                        outcomes.Compare("EXPR", where + " man " + m, Slice(frameBytes, expr["at"].Int() + 15 * m, 15), () =>
                        {
                            var out_ = new HrplWriter(16);
                            HrplFrames.WriteExpr(out_, bout, man, absolute ? 0 : 1.0 / 60);
                            return out_.Done();
                        });
                    }
                    // The frame's new events (each record kind once a frame: its bytes for all of them together).
                    var eventState = new HrplEventState { Seen = stateNode["seen"].Int() };
                    eventState.Kinds.Clear();
                    eventState.Texts.Clear();
                    foreach (DataNode kind in stateNode["kinds"].Items) eventState.Kinds.Add(kind.Text());
                    foreach (DataNode text in stateNode["texts"].Items) eventState.Texts.Add(text.Text());
                    var fresh = new List<SimEvent>();
                    for (int e = eventState.Seen; e < bout.Events.Count; e++) fresh.Add(bout.Events[e]);
                    int frameNow = frame;
                    outcomes.Compare("EVENTS", where, Convert.FromBase64String(bytesNode["events"].Text()), () =>
                    {
                        var out_ = new HrplWriter(256);
                        foreach (HrplEvent e in HrplEvents.Collect(bout, eventState, frameNow)) HrplEvents.WriteEvent(out_, e);
                        return out_.Done();
                    });
                    outcomes.Compare("IMPACT", where, Convert.FromBase64String(bytesNode["impacts"].Text()), () =>
                    {
                        var out_ = new HrplWriter(256);
                        foreach (SimEvent e in fresh) if (HrplEvents.IsKept(e.Kind)) HrplEvents.WriteImpact(out_, e);
                        return out_.Done();
                    });
                    outcomes.Compare("WNDS", where, Convert.FromBase64String(bytesNode["wounds"].Text()), () =>
                    {
                        var out_ = new HrplWriter(256);
                        foreach (SimEvent e in fresh) if (HrplEvents.IsWoundEvent(e.Kind)) HrplEvents.WriteWound(out_, e, frameNow);
                        return out_.Done();
                    });
                    outcomes.Compare("FEEL", where, Encoding.UTF8.GetBytes(string.Join("\n", chosen["feel"].Items.Select(item => item.IsNull ? "" : item.Text()))), () =>
                        Encoding.UTF8.GetBytes(string.Join("\n", fresh.Select(e => HrplFeel.Record(T, e) ?? ""))));
                    outcomes.Compare("LOOK", where, Encoding.UTF8.GetBytes(string.Join("\n", chosen["look"].Items.Select(item => item.IsNull ? "" : item.Text()))), () =>
                        Encoding.UTF8.GetBytes(string.Join("\n", fresh.Select(e => HrplLook.Blow(e) ?? ""))));
                    if (frame != 0) continue;
                    // The header, from the world as made (frame 0): each block the encoder wrote, found by the harness.
                    DataNode header = doc["header"];
                    byte[] headerBytes = Convert.FromBase64String(header["bytes"].Text());
                    foreach (DataNode block in header["blocks"].Items)
                    {
                        string kind = block["kind"].Text();
                        int who = block["fighter"].Int();
                        string blockWhere = where + " " + kind + (who >= 0 ? " fighter " + who : "");
                        outcomes.Compare(kind, blockWhere, Slice(headerBytes, block["at"].Int(), block["length"].Int()), () =>
                        {
                            var out_ = new HrplWriter(64);
                            if (kind == "COUNT") HrplHeader.WriteCount(out_, bout);
                            else if (kind == "HORSE") HrplHeader.WriteHorse(out_, bout.Mounts[mounts[who]]);
                            else if (kind == "TACK") HrplHeader.WriteTack(out_, bout.Mounts[mounts[who]]);
                            else HrplRecords.Ported(kind);
                            return out_.Done();
                        });
                    }
                }
            }
            return _outcomes = outcomes;
        }

        private static string Table(Outcomes outcomes)
        {
            var text = new StringBuilder();
            text.AppendLine("kind | equal | differs | not ported | threw | site");
            foreach (string kind in HrplRecords.Header().Concat(HrplRecords.Frame()).Concat(HrplRecords.Events()))
            {
                Tally t = outcomes.Of(kind);
                text.AppendLine(kind + " | " + t.Equal + " | " + t.Differs + " | " + t.NotPorted + " | " + t.Threw + " | " + (t.Site ?? ""));
                foreach (string first in t.First) text.AppendLine("    " + first);
            }
            return text.ToString();
        }

        [Test]
        public void TheHarnessHoldsTheEightReplays()
        {
            Outcomes outcomes = Run();
            TestContext.WriteLine(outcomes.Frames + " frames of " + string.Join(", ", outcomes.Fights));
            Assert.That(outcomes.Fights, Is.EquivalentTo(new[] { "duel", "staff", "2v2", "mounted", "sarhu60", "duel-field", "duel-sengoku", "duel-colosseum" }));
            Assert.That(outcomes.Frames, Is.GreaterThanOrEqualTo(8 * 4));
            // Every kind was met: the header's at frame 0, the frame's at every frame, the events' at every frame.
            foreach (string kind in HrplRecords.Header().Concat(HrplRecords.Frame()).Concat(HrplRecords.Events()))
            {
                Tally t = outcomes.Of(kind);
                Assert.That(t.Equal + t.Differs + t.NotPorted + t.Threw, Is.GreaterThan(0), kind + " was never met");
            }
        }

        /// <summary>The work list: every record of every chosen frame is byte-equal, or stopped by a NotPortedException naming its source.</summary>
        [Test]
        public void EveryRecordIsEqualOrNotPorted()
        {
            Outcomes outcomes = Run();
            string table = Table(outcomes);
            TestContext.WriteLine(table);
            foreach (KeyValuePair<string, Tally> kind in outcomes.Kinds)
            {
                Assert.That(kind.Value.Differs, Is.EqualTo(0), kind.Key + " differs\n" + table);
                Assert.That(kind.Value.Threw, Is.EqualTo(0), kind.Key + " threw\n" + table);
            }
        }

        /// <summary>The page's constants the producer holds typed are the JS's (the harness writes them beside every fight).</summary>
        [Test]
        public void TheConstantsHeldAreTheSources()
        {
            DataNode doc = Data.Parse(Gunzip(Dir("duel", "frames.json.gz")), "duel/frames.json.gz");
            DataNode constants = doc["constants"];
            Assert.That(HrplEvents.SteelParts(), Is.EqualTo(constants["steel"].Items.Select(item => item.Text()).ToArray()), "hitfeel.js HITFEEL.sparks.steel");
            Assert.That(new[] { HrplFeel.ImpulseLight, HrplFeel.ImpulseHeavy }, Is.EqualTo(new[] { constants["impulse"]["light"].Number(), constants["impulse"]["heavy"].Number() }), "hitfeel.js HITFEEL.impulse");
            Assert.That(new[] { HrplFeel.EnergyLight, HrplFeel.EnergyHeavy }, Is.EqualTo(new[] { constants["energy"]["light"].Number(), constants["energy"]["heavy"].Number() }), "hitfeel.js HITFEEL.energy");
        }

        /// <summary>The records ported: byte-equal on every chosen frame of the eight replays, none stopped.</summary>
        [TestCase("HEAD")]
        [TestCase("PARTICLES")]
        [TestCase("HELD")]
        [TestCase("SHIELD")]
        [TestCase("MOUNT")]
        [TestCase("EVENTS")]
        [TestCase("IMPACT")]
        [TestCase("WNDS")]
        [TestCase("FEEL")]
        [TestCase("LOOK")]
        [TestCase("COUNT")]
        [TestCase("HORSE")]
        [TestCase("TACK")]
        public void ARecordPortedIsByteEqualEverywhere(string kind)
        {
            Tally t = Run().Of(kind);
            TestContext.WriteLine(kind + ": " + t.Equal + " equal");
            Assert.That(t.NotPorted + t.Differs + t.Threw, Is.EqualTo(0), string.Join("\n", t.First));
            Assert.That(t.Equal, Is.GreaterThan(0));
        }
    }
}
