using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Hacs.Game.Frames;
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
        /// <summary>The faces' manifest from the pack, as the page fetches it (the repository's assets/faces/manifest.json: PHOTO_FACES.base), read once.</summary>
        private static readonly Lazy<HrplFaceManifest> Faces = new Lazy<HrplFaceManifest>(() =>
            HrplFaceManifest.Read(path => File.ReadAllText(Path.Combine(SimFiles.Root, "..", "..", "..", "..", "assets", path))));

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
            /// <summary>ARMS unquantised (B2-3): the matrices compared with the JS's (`arms`, hrpl.mjs's `view.exact`), their largest difference, and where they differ in kind.</summary>
            public int ArmsMatrices;
            public double ArmsLargest;
            public readonly List<string> ArmsOdd = new List<string>();
            /// <summary>ARMS's state carried (B2-3): the men whose drawing state after a frame was compared with the encoder's before the next, and where it differs.</summary>
            public int ArmsCarried;
            public readonly List<string> ArmsCarriedOdd = new List<string>();
            /// <summary>The JS's IMPACT records over the chosen frames whose flags say a deflect's clash (8): B2's hole, a frame chosen for it (frames.mjs edition 3).</summary>
            public int DeflectImpacts;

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

        /// <summary>A number the harness wrote exactly (`#` and its sixteen hex digits of IEEE bits).</summary>
        private static double Exact(DataNode node)
        {
            string text = node.Text();
            if (text.Length != 17 || text[0] != '#') throw new FormatException(node.Path + " is not an exact number: " + text);
            return BitConverter.Int64BitsToDouble(Convert.ToInt64(text.Substring(1), 16));
        }

        /// <summary>A face's state as the harness recorded it (faceexpr.js createExpression's object, its numbers exact).</summary>
        private static HrplFaceState FaceState(DataNode face)
        {
            var state = new HrplFaceState
            {
                Seed = Exact(face["seed"]), Draws = Exact(face["draws"]), Clock = Exact(face["clock"]), MicroIn = Exact(face["microIn"]),
                VoiceAt = Exact(face["voiceAt"]), VoiceUntil = Exact(face["voiceUntil"]), VoiceStrength = Exact(face["voiceStrength"]),
                VoiceKind = face["voiceKind"].IsNull ? null : face["voiceKind"].Text(), OrderSerial = face["orderSerial"].IsNull ? (double?)null : Exact(face["orderSerial"]),
                FearParts = face["fearParts"].Bool(),
            };
            string[] channels = HrplFace.Channels();
            for (int c = 0; c < channels.Length; c++) state.Weights[c] = Exact(face["weights"][channels[c]]);
            string[] idle = HrplFace.IdleChannels();
            for (int i = 0; i < idle.Length; i++) state.Waves[i] = face["waves"][idle[i]].Items.Select(wave => new[] { Exact(wave["period"]), Exact(wave["phase"]) }).ToArray();
            DataNode micro = face["micro"];
            if (!micro.IsNull) state.Micro = new HrplMicro { Kind = micro["kind"].Text(), Age = Exact(micro["age"]), Seconds = Exact(micro["seconds"]), Peak = Exact(micro["peak"]) };
            return state;
        }

        private static double[] ExactVector(DataNode node) => node.IsNull ? null : node.Items.Select(Exact).ToArray();

        /// <summary>A man's arms state as the harness recorded it before a frame (hrpl.mjs armsView's: frames, stale, each slot's edge and edgeAt).</summary>
        private static HrplArmsState ArmsState(DataNode node)
        {
            var state = new HrplArmsState();
            if (!node["made"].Bool()) return state;
            state.Stale = node["stale"].Bool();
            DataNode frames = node["frames"];
            if (!frames.IsNull)
            {
                state.Frames = frames.Items.Select(bone => new HrplBone
                {
                    Origin = ExactVector(bone["origin"]), X = ExactVector(bone["x"]), Y = ExactVector(bone["y"]), Z = ExactVector(bone["z"]), End = bone.Has("end") ? ExactVector(bone["end"]) : null,
                }).ToArray();
            }
            foreach ((string key, HrplArmsSlot slot) in new[] { ("main", state.Main), ("off", state.Second) })
            {
                DataNode recorded = node[key];
                if (recorded.IsNull) continue;
                slot.Edge = ExactVector(recorded["edge"]);
                slot.EdgeAt = recorded["edgeAt"].IsNull ? (double?)null : Exact(recorded["edgeAt"]);
            }
            return state;
        }

        /// <summary>Where two arms states differ (null: the same, bit for bit): the C#'s after a frame against the encoder's before the next.</summary>
        private static string ArmsStateDiffers(HrplArmsState made, HrplArmsState recorded)
        {
            string Vector(string what, double[] a, double[] b)
            {
                if (a == null || b == null) return a == b ? null : what + (a == null ? " is none" : " is not none");
                if (a.Length != b.Length) return what + " has " + a.Length + " parts, not " + b.Length;
                for (int i = 0; i < a.Length; i++) if (BitConverter.DoubleToInt64Bits(a[i]) != BitConverter.DoubleToInt64Bits(b[i])) return what + "[" + i + "] is " + a[i].ToString("R") + ", not " + b[i].ToString("R");
                return null;
            }
            if (made.Stale != recorded.Stale) return "stale is " + made.Stale;
            if ((made.Frames == null) != (recorded.Frames == null)) return "frames " + (made.Frames == null ? "none" : "made");
            if (made.Frames != null)
            {
                if (made.Frames.Length != recorded.Frames.Length) return made.Frames.Length + " frames, not " + recorded.Frames.Length;
                string[] names = HrplRig.Names();
                for (int b = 0; b < made.Frames.Length; b++)
                {
                    HrplBone m = made.Frames[b], r = recorded.Frames[b];
                    string odd = Vector(names[b] + ".origin", m.Origin, r.Origin) ?? Vector(names[b] + ".x", m.X, r.X) ?? Vector(names[b] + ".y", m.Y, r.Y) ?? Vector(names[b] + ".z", m.Z, r.Z) ?? Vector(names[b] + ".end", m.End, r.End);
                    if (odd != null) return odd;
                }
            }
            foreach ((string key, HrplArmsSlot m, HrplArmsSlot r) in new[] { ("main", made.Main, recorded.Main), ("off", made.Second, recorded.Second) })
            {
                string odd = Vector(key + ".edge", m.Edge, r.Edge);
                if (odd != null) return odd;
                if (m.EdgeAt.HasValue != r.EdgeAt.HasValue || (m.EdgeAt.HasValue && BitConverter.DoubleToInt64Bits(m.EdgeAt.Value) != BitConverter.DoubleToInt64Bits(r.EdgeAt.Value))) return key + ".edgeAt is " + m.EdgeAt + ", not " + r.EdgeAt;
            }
            return null;
        }

        /// <summary>The matrices of a man's arms against the JS's (`arms[i]`: main, off, shield, each 16 elements or null): their largest difference, or why they cannot be compared.</summary>
        private static void CompareMatrices(Outcomes outcomes, string where, HrplArmsMatrices made, DataNode recorded)
        {
            foreach ((string key, double[] matrix) in new[] { ("main", made.Main), ("off", made.Off), ("shield", made.Shield) })
            {
                double[] js = ExactVector(recorded[key]);
                if (js == null || matrix == null)
                {
                    if (js != matrix) outcomes.ArmsOdd.Add(where + " " + key + ": " + (js == null ? "the JS drew none" : "the C# drew none"));
                    continue;
                }
                outcomes.ArmsMatrices++;
                for (int i = 0; i < 16; i++)
                {
                    double difference = Math.Abs(matrix[i] - js[i]);
                    if (double.IsNaN(difference)) { if (!(double.IsNaN(matrix[i]) && double.IsNaN(js[i]))) outcomes.ArmsOdd.Add(where + " " + key + "[" + i + "]: NaN on one side"); }
                    else if (difference > outcomes.ArmsLargest) outcomes.ArmsLargest = difference;
                }
            }
        }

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
                // (the weapon and shield tables as the producer makes them, kept across the chosen frames: the harness chooses every frame that grew
                // the encoder's tables, so each entry is made here from the weapon or shield where it was first seen)
                var tables = new HrplFrameState { MountOf = mounts };
                bool tablesFollow = true;
                var tableBlocks = new List<DataNode>();
                byte[] headerAt = null;
                // (ARMS: each man's drawing state after the last chosen frame, as the C# left it: compared with the encoder's before the next, if it is the next)
                HrplArmsState[] carried = null;
                int carriedAfter = -2;
                foreach (DataNode chosen in doc["chosen"].Items)
                {
                    int frame = chosen["frame"].Int();
                    string where = fight + " frame " + frame;
                    World world = new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(Gunzip(Dir(fight, chosen["world"].Text()))));
                    IBoutView bout = world;
                    outcomes.Frames++;
                    DataNode stateNode = chosen["state"];
                    var state = new HrplFrameState { MountOf = mounts, Arms = stateNode["arms"].Items.Select(ArmsState).ToArray() };
                    foreach (DataNode key in stateNode["weapons"].Items) state.KnownWeapon(key.Text());
                    foreach (DataNode key in stateNode["shields"].Items) state.KnownShield(key.Text());
                    if (tablesFollow && (!tables.WeaponKeys.SequenceEqual(state.WeaponKeys) || !tables.ShieldKeys.SequenceEqual(state.ShieldKeys)))
                    {
                        // (the tables' keys before this frame are the encoder's state before it: else each table's block differs)
                        tablesFollow = false;
                        foreach (string table in new[] { "WEAPONS", "SHIELDS" })
                        {
                            outcomes.Of(table).Differs++;
                            outcomes.Of(table).First.Add(where + ": the tables made over the chosen frames are not the encoder's before it (" + string.Join(",", tables.WeaponKeys) + " / " + string.Join(",", tables.ShieldKeys) + ")");
                        }
                    }
                    try
                    {
                        for (int i = 0; i < fighters; i++)
                        {
                            HrplFrames.Head(bout, tables, i);
                            HrplFrames.ShieldIndex(bout, tables, i);
                        }
                    }
                    catch (Exception e)
                    {
                        if (tablesFollow)
                        {
                            outcomes.Of("WEAPONS").Threw++;
                            outcomes.Of("WEAPONS").First.Add(where + ": the tables threw " + e.GetType().Name + ": " + e.Message);
                        }
                        tablesFollow = false;
                    }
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
                    // ARMS unquantised and carried: each man's arms drawn from the encoder's state before the frame (a state of its own, apart from the
                    // bytes' above), the matrices against the JS's (`view.exact`), the state left against the encoder's before the next frame.
                    if (chosen.Has("arms"))
                    {
                        var after = new HrplArmsState[fighters];
                        for (int i = 0; i < fighters; i++)
                        {
                            string man = where + " fighter " + i;
                            if (carriedAfter == frame - 1)
                            {
                                outcomes.ArmsCarried++;
                                // (the recorded state read afresh: the ARMS bytes above drew from `state.Arms` and moved it on)
                                string odd = ArmsStateDiffers(carried[i], ArmsState(stateNode["arms"][i]));
                                if (odd != null) outcomes.ArmsCarriedOdd.Add(man + ": " + odd);
                            }
                            after[i] = ArmsState(stateNode["arms"][i]);
                            try
                            {
                                CompareMatrices(outcomes, man, HrplArms.Update(bout, bout.Men[i], after[i]), chosen["arms"][i]);
                            }
                            catch (Exception e)
                            {
                                outcomes.ArmsOdd.Add(man + ": threw " + e.GetType().Name + ": " + e.Message);
                            }
                        }
                        carried = after;
                        carriedAfter = frame;
                    }
                    // EXPR: each man drawn in full, his face's state before the frame (the encoder's, the harness's) stepped by the frame's dt.
                    DataNode expr = bytesNode["expr"];
                    IReadOnlyList<DataNode> faces = stateNode["expr"].Items;
                    for (int m = 0; m < men; m++)
                    {
                        int fighter = doc["men"][m].Int();
                        DataNode face = faces[m];
                        outcomes.Compare("EXPR", where + " man " + m, Slice(frameBytes, expr["at"].Int() + HrplFace.Bytes * m, HrplFace.Bytes), () =>
                        {
                            var out_ = new HrplWriter(16);
                            HrplFace.WriteFrame(out_, T, bout, FaceState(face), fighter, absolute ? 0 : 1.0 / 60);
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
                    // (each IMPACT record 37 bytes: u8 flags, f32 impulse, edge, harm, normal[3], slide[3])
                    byte[] impactBytes = Convert.FromBase64String(bytesNode["impacts"].Text());
                    for (int r = 0; r + 37 <= impactBytes.Length; r += 37) if ((impactBytes[r] & 8) != 0) outcomes.DeflectImpacts++;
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
                    // The header, from the world as made (frame 0): each block the encoder wrote, found by the harness (the tables', WEAPONS and
                    // SHIELDS, are written after the last frame: they are compared below, from the tables made over the chosen frames).
                    DataNode header = doc["header"];
                    byte[] headerBytes = Convert.FromBase64String(header["bytes"].Text());
                    DataNode specNode = doc["spec"];
                    var spec = new HrplSpec { Title = specNode["title"].Text(), Key = specNode["key"].Text(), Place = specNode["place"].IsNull ? null : specNode["place"].Text() };
                    double frameCount = doc["frames"].Number();
                    var crowdKeys = new HrplCrowdKeys(T);
                    var templates = new Lazy<int[]>(() => HrplBody.Firsts(bout, crowdKeys, true));
                    var faceRecords = new Lazy<HrplFaceRecord[]>(() => HrplFaceRecords.Records(T, bout, Faces.Value, crowdKeys));
                    foreach (DataNode block in header["blocks"].Items)
                    {
                        string kind = block["kind"].Text();
                        if (kind == "WEAPONS" || kind == "SHIELDS")
                        {
                            tableBlocks.Add(block);
                            continue;
                        }
                        int who = block["fighter"].Int();
                        string blockWhere = where + " " + kind + (who >= 0 ? " fighter " + who : "");
                        outcomes.Compare(kind, blockWhere, Slice(headerBytes, block["at"].Int(), block["length"].Int()), () =>
                        {
                            var out_ = new HrplWriter(64);
                            IFighterView man = who >= 0 ? bout.Men[who] : null;
                            if (kind == "ARENA") HrplHeaderRecords.WriteArena(out_, spec, frameCount, HrplHeaderRecords.Arena(bout, spec));
                            else if (kind == "COUNT") HrplHeader.WriteCount(out_, bout);
                            else if (kind == "FIGHTER") HrplHeaderRecords.WriteFighter(out_, bout, man, mounts[who] >= 0 ? bout.Mounts[mounts[who]] : null);
                            else if (kind == "BODY") HrplBody.Write(out_, HrplBody.Record(bout, man), templates.Value[who]);
                            else if (kind == "BASE") HrplBody.WriteBase(out_, bout, who);
                            else if (kind == "HORSE") HrplHeader.WriteHorse(out_, bout.Mounts[mounts[who]]);
                            else if (kind == "OUTFIT") HrplDress.Write(out_, bout, man);
                            else if (kind == "TACK") HrplHeader.WriteTack(out_, bout.Mounts[mounts[who]]);
                            else if (kind == "CROWD") HrplBody.WriteCrowd(out_, bout, crowdKeys, who);
                            else if (kind == "FACE") HrplFaceRecords.Write(out_, faceRecords.Value[who]);
                            else HrplRecords.Ported(kind);
                            return out_.Done();
                        });
                    }
                    headerAt = headerBytes;
                }
                // The tables' blocks: the entries made over the chosen frames, as the encoder writes them after the last.
                foreach (DataNode block in tableBlocks)
                {
                    string kind = block["kind"].Text();
                    outcomes.Compare(kind, fight + " " + kind, Slice(headerAt, block["at"].Int(), block["length"].Int()), () =>
                    {
                        if (!tablesFollow) throw new InvalidOperationException("the tables did not follow the encoder's");
                        var out_ = new HrplWriter(256);
                        if (kind == "WEAPONS") HrplHeaderRecords.WriteWeapons(out_, tables);
                        else HrplHeaderRecords.WriteShields(out_, tables);
                        return out_.Done();
                    });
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
            // (part 2: the body's, the crowd's and the hair's)
            Assert.That(HrplBody.PlateBreastplate(), Is.EqualTo(Numbers(constants["plateBreastplate"])), "loftbody.js LOFT.plateBreastplate");
            Assert.That(HrplBody.RibFrom, Is.EqualTo(constants["ribFrom"].Number()), "loftbody.js LOFT.ribBand.from");
            DataNode armour = constants["armour"];
            Assert.That(HrplBody.ArmourKindsRead(), Is.EquivalentTo(Keys(armour)), "armourkinds.js ARMOR_KINDS' kinds with a cinch or a rigid breastplate");
            foreach (string kind in Keys(armour))
            {
                Assert.That(HrplBody.Cinch(kind), Is.EqualTo(armour[kind]["cinch"].Bool()), "ARMOR_KINDS." + kind + ".cinch");
                DataNode rigid = armour[kind]["rigidBreastplate"];
                Assert.That(HrplBody.RigidBreastplate(kind), Is.EqualTo(rigid.IsNull ? null : Numbers(rigid)), "ARMOR_KINDS." + kind + ".rigidBreastplate");
            }
            foreach (string name in Keys(constants["sculpt"])) Assert.That(HrplBody.Sculpt(name), Is.EqualTo(constants["sculpt"][name].Number()), "sculpt.js SCULPT." + name);
            Assert.That(new[] { HrplBody.HeightStep, HrplBody.BmiStep }, Is.EqualTo(new[] { constants["crowd"]["heightStep"].Number(), constants["crowd"]["bmiStep"].Number() }), "crowdview.js CROWD_VIEW's steps");
            DataNode tones = constants["skinTones"];
            Assert.That(HrplHeaderRecords.SkinLadder(), Is.EqualTo(Keys(tones).ToArray()), "skintones.js SKIN_LADDER");
            foreach (string tone in Keys(tones)) Assert.That(HrplHeaderRecords.SkinTone(tone), Is.EqualTo(tones[tone].Int()), "skintones.js SKIN_TONES." + tone);
            DataNode hair = constants["hair"];
            Assert.That(HrplHair.ShapeKeys(), Is.EqualTo(Keys(hair["shapes"]).ToArray()), "hairmass.js HAIR_SHAPES' styles");
            foreach (string style in Keys(hair["shapes"]))
            {
                DataNode shape = hair["shapes"][style];
                HrplHairShape held = HrplHair.Shape(style);
                Assert.That(new object[] { held.Length, held.Scalp, held.Stubble }, Is.EqualTo(new object[] { Text(shape["length"]), Text(shape["scalp"]), shape["stubble"].IsNull ? (double?)null : shape["stubble"].Number() }), "HAIR_SHAPES." + style);
            }
            Assert.That(HrplHair.AliasKeys(), Is.EqualTo(Keys(hair["aliases"]).ToArray()), "hairmass.js HAIR_ALIASES' styles");
            foreach (string style in Keys(hair["aliases"])) Assert.That(HrplHair.Alias(style), Is.EqualTo(hair["aliases"][style].Text()), "HAIR_ALIASES." + style);
            Assert.That(HrplHair.CustomKeys(), Is.EqualTo(Keys(hair["customs"]).ToArray()), "haircustoms.js HAIR_CUSTOMS' customs");
            foreach (string custom in Keys(hair["customs"]))
            {
                foreach (string sex in new[] { "male", "female" })
                {
                    DataNode shares = hair["customs"][custom][sex];
                    Assert.That(HrplHair.Custom(custom, sex == "female").Select(s => s.Style + "=" + Js.NumberToString(s.Share)), Is.EqualTo(Keys(shares).Select(k => k + "=" + Js.NumberToString(shares[k].Number()))), "HAIR_CUSTOMS." + custom + "." + sex);
                }
            }
            Assert.That(HrplHair.KitKeys(), Is.EqualTo(Keys(hair["kit"]).ToArray()), "haircustoms.js KIT_HAIR's kinds");
            foreach (string kind in Keys(hair["kit"])) Assert.That(HrplHair.KitHair(kind), Is.EqualTo(hair["kit"][kind].Text()), "KIT_HAIR." + kind);
            Assert.That(HrplHair.FactionKeys(), Is.EqualTo(Keys(hair["faction"]).ToArray()), "haircustoms.js FACTION_HAIR's factions");
            foreach (string faction in Keys(hair["faction"])) Assert.That(HrplHair.FactionHair(faction), Is.EqualTo(hair["faction"][faction].Text()), "FACTION_HAIR." + faction);
            // (the face's: faceexpr.js FACE_EXPRESSION, the parts read, and EXPRESSION_CHANNELS; exprrecord.mjs FACE; ai.js AI.panic.perKnockdown)
            DataNode face = constants["face"], fe = face["expression"];
            Assert.That(HrplFace.Channels(), Is.EqualTo(face["channels"].Items.Select(item => item.Text()).ToArray()), "faceexpr.js EXPRESSION_CHANNELS");
            Assert.That(HrplFace.IdleChannels(), Is.EqualTo(HrplFace.Channels().Skip(5).ToArray()), "faceexpr.js IDLE_CHANNELS");
            Assert.That(new[] { HrplFace.RunFrom, HrplFace.RunFull, HrplFace.RunWithin, HrplFace.RunUnordered }, Is.EqualTo(Members(fe["run"], "from", "full", "within", "unordered")), "FACE_EXPRESSION.run");
            Assert.That(new[] { HrplFace.FuryBase, HrplFace.FuryAdrenaline, HrplFace.FuryAlone, HrplFace.FuryRage }, Is.EqualTo(Members(fe["fury"], "base", "adrenaline", "alone", "rage")), "FACE_EXPRESSION.fury");
            Assert.That(new[] { HrplFace.FearFrom, HrplFace.FearFull, HrplFace.FearPanicked, HrplFace.FearShock }, Is.EqualTo(Members(fe["fear"], "from", "full", "panicked", "shock")), "FACE_EXPRESSION.fear");
            Assert.That(new[] { HrplFace.PainSeconds, HrplFace.PainWounds, HrplFace.PainShock, HrplFace.PainMask }, Is.EqualTo(Members(fe["pain"], "seconds", "wounds", "shock", "mask")), "FACE_EXPRESSION.pain");
            Assert.That(new[] { HrplFace.VoiceOrderSeconds, HrplFace.VoiceCallSeconds, HrplFace.VoiceStale }, Is.EqualTo(Members(fe["voice"], "orderSeconds", "callSeconds", "stale")), "FACE_EXPRESSION.voice");
            foreach (string kind in Keys(fe["voice"]["strength"])) Assert.That(HrplFace.VoiceStrengthOf(kind), Is.EqualTo(fe["voice"]["strength"][kind].Number()), "FACE_EXPRESSION.voice.strength." + kind);
            Assert.That(new[] { HrplFace.MostFury, HrplFace.MostFear, HrplFace.MostShout, HrplFace.MostPain }, Is.EqualTo(Members(fe["most"], "fury", "fear", "shout", "pain")), "FACE_EXPRESSION.most");
            string[] eased = Keys(fe["ease"]);
            Assert.That(eased, Is.EqualTo(new[] { "fury", "fear", "shout", "pain", "calm", "idle" }), "FACE_EXPRESSION.ease's channels");
            for (int channel = 0; channel < 6; channel++) Assert.That(HrplFace.Ease(channel), Is.EqualTo(Members(fe["ease"][eased[channel]], "rise", "fall")), "FACE_EXPRESSION.ease." + eased[channel]);
            Assert.That(HrplFace.DriftPeriods(), Is.EqualTo(Numbers(fe["drift"]["periods"])), "FACE_EXPRESSION.drift.periods");
            Assert.That(HrplFace.DriftAmplitude, Is.EqualTo(fe["drift"]["amplitude"].Number()), "FACE_EXPRESSION.drift.amplitude");
            Assert.That(new[] { HrplFace.MicroEvery(), HrplFace.MicroSeconds(), HrplFace.MicroPeak() }, Is.EqualTo(new[] { Numbers(fe["micro"]["every"]), Numbers(fe["micro"]["seconds"]), Numbers(fe["micro"]["peak"]) }), "FACE_EXPRESSION.micro");
            Assert.That(HrplFace.MicroBusy, Is.EqualTo(fe["micro"]["busy"].Number()), "FACE_EXPRESSION.micro.busy");
            Assert.That(HrplFace.MicroKinds(), Is.EqualTo(fe["micro"]["kinds"].Items.Select(item => item.Text()).ToArray()), "FACE_EXPRESSION.micro.kinds");
            Assert.That(HrplFace.FearParts, Is.EqualTo(fe["fearParts"].Number()), "FACE_EXPRESSION.fearParts");
            Assert.That(new[] { HrplFace.WinceSeconds, HrplFace.LidWidest }, Is.EqualTo(Members(face["rig"], "winceSeconds", "lidWidest")), "exprrecord.mjs FACE");
            Assert.That(HrplFace.PerKnockdown, Is.EqualTo(face["perKnockdown"].Number()), "ai.js AI.panic.perKnockdown");
        }

        private static double[] Members(DataNode node, params string[] keys) => keys.Select(key => node[key].Number()).ToArray();

        /// <summary>A face as created (faceexpr.js createExpression) is the source's: each man's state before frame 0, in every fight.</summary>
        [Test]
        public void TheFaceAsCreatedIsTheSources()
        {
            DataNode index = Data.Parse(File.ReadAllText(Dir("index.json")), "index.json");
            int faces = 0;
            foreach (DataNode entry in index["fights"].Items)
            {
                string fight = entry["fight"].Text();
                DataNode doc = Data.Parse(Gunzip(Dir(fight, "frames.json.gz")), fight + "/frames.json.gz");
                DataNode first = doc["chosen"][0];
                Assert.That(first["frame"].Int(), Is.EqualTo(0), fight + ": the first chosen frame");
                IReadOnlyList<DataNode> states = first["state"]["expr"].Items;
                for (int m = 0; m < states.Count; m++)
                {
                    HrplFaceState recorded = FaceState(states[m]);
                    HrplFaceState made = HrplFace.Create(doc["men"][m].Int());
                    string where = fight + " man " + m;
                    Assert.That(made.Seed, Is.EqualTo(recorded.Seed), where + " seed");
                    Assert.That(made.Draws, Is.EqualTo(recorded.Draws), where + " draws");
                    Assert.That(made.MicroIn, Is.EqualTo(recorded.MicroIn), where + " microIn");
                    Assert.That(made.FearParts, Is.EqualTo(recorded.FearParts), where + " fearParts");
                    Assert.That(made.Waves, Is.EqualTo(recorded.Waves), where + " waves");
                    Assert.That(made.Weights, Is.EqualTo(recorded.Weights), where + " weights");
                    faces++;
                }
            }
            TestContext.WriteLine(faces + " faces as created");
            Assert.That(faces, Is.GreaterThan(8));
        }

        private static string[] Keys(DataNode node) => node.Members.Select(member => member.Key).ToArray();

        private static double[] Numbers(DataNode node) => node.Items.Select(item => item.Number()).ToArray();

        private static string Text(DataNode node) => node.IsNull ? null : node.Text();

        /// <summary>The records ported: byte-equal on every chosen frame of the eight replays, none stopped.</summary>
        [TestCase("HEAD")]
        [TestCase("PARTICLES")]
        [TestCase("HELD")]
        [TestCase("SHIELD")]
        [TestCase("MOUNT")]
        [TestCase("EXPR")]
        [TestCase("EVENTS")]
        [TestCase("IMPACT")]
        [TestCase("WNDS")]
        [TestCase("FEEL")]
        [TestCase("LOOK")]
        [TestCase("ARENA")]
        [TestCase("WEAPONS")]
        [TestCase("SHIELDS")]
        [TestCase("COUNT")]
        [TestCase("FIGHTER")]
        [TestCase("BODY")]
        [TestCase("HORSE")]
        [TestCase("OUTFIT")]
        [TestCase("TACK")]
        [TestCase("ARMS")]
        [TestCase("FACE")]
        [TestCase("BASE")]
        [TestCase("CROWD")]
        public void ARecordPortedIsByteEqualEverywhere(string kind)
        {
            Tally t = Run().Of(kind);
            TestContext.WriteLine(kind + ": " + t.Equal + " equal");
            Assert.That(t.NotPorted + t.Differs + t.Threw, Is.EqualTo(0), string.Join("\n", t.First));
            Assert.That(t.Equal, Is.GreaterThan(0));
            Assert.That(HrplRecords.NotPortedSite(kind), Is.Null, kind + " is listed as not ported");
        }

        /// <summary>
        /// The records made per man (BASE: a man drawn in full's base record, u8 0 for a crowd man's; CROWD: every man's colouring, and the
        /// crowd's base record for the first man of a colouring): byte-equal for every man. The counts are pinned (the engine director's review 4,
        /// section 3, C3): ported in part until B2b (58 equal and 18 stopped, 18 and 58), every man's now. A slip that sent a record to a stop, or
        /// left a man's unmet, moves a count off its pin.
        /// </summary>
        [TestCase("BASE", 76, 0)]
        [TestCase("CROWD", 76, 0)]
        public void ARecordMadePerManIsByteEqualForEveryMan(string kind, int equalPinned, int stoppedPinned)
        {
            Tally t = Run().Of(kind);
            TestContext.WriteLine(kind + ": " + t.Equal + " equal, " + t.NotPorted + " not ported (" + t.Site + ")");
            Assert.That(t.Differs + t.Threw, Is.EqualTo(0), string.Join("\n", t.First));
            Assert.That(t.Equal, Is.GreaterThan(0));
            Assert.That(t.NotPorted, Is.LessThanOrEqualTo(stoppedPinned), kind + ": more records stopped than the " + stoppedPinned + " pinned (a record made before stops now)");
            Assert.That(t.Equal, Is.GreaterThanOrEqualTo(equalPinned), kind + ": fewer records equal than the " + equalPinned + " pinned");
            Assert.That(t.Equal + t.NotPorted, Is.EqualTo(equalPinned + stoppedPinned), kind + ": every man's record is met, equal or stopped");
        }

        /// <summary>
        /// The kinds with a NotPorted site (HrplRecords.NotPortedSite), pinned (C3's second tripwire, in EngineArchitectureTests' ratchet form): a
        /// kind new to the list fails, and so does a kind ported and still pinned; and a record stops only at a listed kind's site.
        /// </summary>
        [Test]
        public void TheKindsNotPortedArePinned()
        {
            string[] pinned = { }; // (BASE and CROWD left it at B2b: their base records are made)
            Outcomes outcomes = Run();
            string[] kinds = HrplRecords.Header().Concat(HrplRecords.Frame()).Concat(HrplRecords.Events()).ToArray();
            string[] listed = kinds.Where(kind => HrplRecords.NotPortedSite(kind) != null).ToArray();
            Assert.That(listed, Is.EquivalentTo(pinned), "the kinds with a NotPorted site (take a kind ported off the pinned list; never add one)");
            foreach (string kind in kinds)
            {
                Tally t = outcomes.Of(kind);
                if (t.NotPorted > 0) Assert.That(listed, Does.Contain(kind), kind + " stopped at " + t.Site + " but is not listed as not ported");
            }
        }

        /// <summary>A weapon in the hand whose spec names no handle (spec.handle undefined): the rest as the weapon's own.</summary>
        private sealed class WithoutHandle : IHeldView
        {
            private readonly IHeldView _held;
            public WithoutHandle(IHeldView held) { _held = held; }
            public string Kind => _held.Kind;
            public string Colour => _held.Colour;
            public bool InHand => _held.InHand;
            public string Hand => _held.Hand;
            public IReadOnlyList<double> Along => _held.Along;
            public IReadOnlyList<double> Tip => _held.Tip;
            public double? Length => _held.Length;
            public double? Handle => null;
            public double? Radius => _held.Radius;
            public IWieldView Wield => _held.Wield;
        }

        /// <summary>A man as he is, holding `main` in his main hand.</summary>
        private sealed class Holding : IFighterView
        {
            private readonly IFighterView _man;
            private readonly IHeldView _main;
            public Holding(IFighterView man, IHeldView main) { _man = man; _main = main; }
            public int Id => _man.Id;
            public string Side => _man.Side;
            public string Condition => _man.Condition;
            public IReadOnlyList<double> Joints => _man.Joints;
            public IReadOnlyList<double> Radii => _man.Radii;
            public IRigView Rig => _man.Rig;
            public IHeldView MainHeld => _main;
            public IHeldView OffHeld => _man.OffHeld;
            public IShieldView ShieldWorn => _man.ShieldWorn;
            public int? RidingId => _man.RidingId;
            public string Move => _man.Move;
            public double? MoveTime => _man.MoveTime;
            public string Defence => _man.Defence;
            public double Stamina => _man.Stamina;
            public IReadOnlyList<double> Velocities => _man.Velocities;
            public IReadOnlyList<double> HitAt => _man.HitAt;
            public string CommandArm => _man.CommandArm;
            public double? BloodLost => _man.BloodLost;
            public IEnumerable<string> BrokenBones => _man.BrokenBones;
            public double? DiedAt => _man.DiedAt;
            public double Yaw => _man.Yaw;
        }

        /// <summary>A bout as it is, its men those given.</summary>
        private sealed class WithMen : IBoutView
        {
            private readonly IBoutView _bout;
            private readonly IReadOnlyList<IFighterView> _men;
            public WithMen(IBoutView bout, IReadOnlyList<IFighterView> men) { _bout = bout; _men = men; }
            public double Time => _bout.Time;
            public IArenaView Arena => _bout.Arena;
            public IReadOnlyList<IFighterView> Men => _men;
            public IReadOnlyList<IMountView> Mounts => _bout.Mounts;
            public IReadOnlyList<SimEvent> Events => _bout.Events;
            public ShieldFace ShieldFaceOf(IFighterView man) => throw new NotSupportedException("not read by HELD");
            public IWornView WornBy(IFighterView man) => throw new NotSupportedException("not read by HELD");
            public IMoodView MoodOf(IFighterView man) => throw new NotSupportedException("not read by HELD");
            public Hacs.Sim.Foundation.OrderedMap<string, JsValue> MadeFaceOf(IFighterView man) => null;
            public IOrdersView Orders => _bout.Orders;
        }

        /// <summary>
        /// HELD of a weapon whose spec names no handle (B2's hole, findings/b2.md; no replay holds one): its tail `spec.handle ?? 0.12` behind the hand
        /// along it (hrpl.mjs:390), its tip as the weapon's. A weapon of the duel's, with its handle taken away.
        /// </summary>
        [Test]
        public void AHeldWeaponWithoutAHandleHasItsTailTwelveCentimetresBack()
        {
            DataNode doc = Data.Parse(Gunzip(Dir("duel", "frames.json.gz")), "duel/frames.json.gz");
            DataNode chosen = doc["chosen"].Items.First(item => item["frame"].Int() > 2);
            IBoutView bout = new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(Gunzip(Dir("duel", chosen["world"].Text()))));
            int index = Enumerable.Range(0, bout.Men.Count).First(i => bout.Men[i].MainHeld != null && bout.Men[i].MainHeld.InHand && bout.Men[i].MainHeld.Along != null);
            IFighterView man = bout.Men[index];
            Assert.That(man.MainHeld.Handle, Is.Not.Null.And.Not.EqualTo(0.12), "the weapon chosen has a handle of its own, so the test tells the two apart");
            var men = bout.Men.ToArray();
            men[index] = new Holding(man, new WithoutHandle(man.MainHeld));
            var state = new HrplFrameState { MountOf = new int[men.Length] };
            double[] handled = HrplFrames.Channels(bout, state, index, HrplSection.Held);
            double[] bare = HrplFrames.Channels(new WithMen(bout, men), state, index, HrplSection.Held);
            int hand = (man.MainHeld.Hand == "l" ? P.LHand : P.RHand) * 3;
            for (int axis = 0; axis < 3; axis++)
            {
                Assert.That(bare[axis], Is.EqualTo(Js.Round((man.Joints[hand + axis] - man.MainHeld.Along[axis] * 0.12) / HrplFrames.Quantum)), "the tail, axis " + axis);
                Assert.That(bare[3 + axis], Is.EqualTo(handled[3 + axis]), "the tip, axis " + axis);
            }
            Assert.That(bare.Skip(6), Is.EqualTo(handled.Skip(6)), "the off hand's");
        }

        /// <summary>
        /// ARMS unquantised (B2-3): the matrices updateArms left, the weapon's, the second's and the shield's, as the C# draws them from the encoder's
        /// state before each chosen frame, against the JS's (`arms`: hrpl.mjs's golden `view.exact`): drawn alike, and their largest difference 0
        /// (every transcendental V8's, JsMath).
        /// </summary>
        [Test]
        public void TheArmsMatricesAreTheSourcesUnquantised()
        {
            Outcomes outcomes = Run();
            TestContext.WriteLine(outcomes.ArmsMatrices + " matrices compared, the largest difference " + outcomes.ArmsLargest.ToString("R"));
            Assert.That(outcomes.ArmsMatrices, Is.GreaterThan(0), "the harness lists no arms (frames.mjs edition 3 records them)");
            Assert.That(outcomes.ArmsOdd, Is.Empty, "drawn where the JS drew none, or none where it drew");
            Assert.That(outcomes.ArmsLargest, Is.EqualTo(0), "the largest difference of an element");
        }

        /// <summary>B2's hole (findings/b2.md): a chosen frame writes a deflected impact (IMPACT's flag 8), so the flag's bytes are compared.</summary>
        [Test]
        public void TheChosenFramesHoldADeflectedImpact()
        {
            Outcomes outcomes = Run();
            TestContext.WriteLine(outcomes.DeflectImpacts + " IMPACT records of a deflect's clash (flag 8) over the chosen frames");
            Assert.That(outcomes.DeflectImpacts, Is.GreaterThan(0), "no chosen frame writes a deflected impact (frames.mjs chooses the first)");
        }

        /// <summary>
        /// ARMS's state carried (B2-3): the drawing state the C# leaves after a chosen frame (the bones' frames, stale, each slot's edge and its time)
        /// is the encoder's before the next frame, bit for bit, wherever the next frame is chosen too.
        /// </summary>
        [Test]
        public void TheArmsStateCarriedIsTheEncoders()
        {
            Outcomes outcomes = Run();
            TestContext.WriteLine(outcomes.ArmsCarried + " men's states carried to the next frame");
            Assert.That(outcomes.ArmsCarried, Is.GreaterThan(0), "no two chosen frames in a row");
            Assert.That(outcomes.ArmsCarriedOdd, Is.Empty);
        }
    }
}
