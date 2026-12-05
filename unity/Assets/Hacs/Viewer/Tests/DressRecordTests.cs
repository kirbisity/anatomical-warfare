using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice G4-W0, the dress record (HRPL v7's OUTFIT block): every man of every pilot fight, read from the replay, matches what the JS
    /// recorder's dress code holds for him (Tests/Golden/dress.json, written by unity/Tools~/golden/dress.mjs from the JS's own inputs), leaf for
    /// leaf and bit for bit, key order included; the dress events (a plume or crest knocked off, a limb cut) are where the JS world pushed them;
    /// and an older replay still reads.
    /// </summary>
    public class DressRecordTests
    {
        [Serializable] private class Golden { public Man[] men; public Event[] events; }
        [Serializable] private class Man { public string fight, name, faction, second; public int index; public Leaf[] leaves; }
        [Serializable] private class Leaf { public string path, kind, text; }
        [Serializable] private class Event { public string fight, kind, piece; public int frame, fighter; }

        private static readonly string[] Pilots = { "duel", "staff", "2v2", "mounted", "sarhu60" };
        private static readonly string[] Small = { "duel", "staff", "2v2", "mounted" };
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static Golden _golden;
        private static Golden LoadGolden() => _golden ??= JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "dress.json")));
        private static RecordedJsFrames Load(string key) => RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", key + ".bytes"));

        [TestCaseSource(nameof(Pilots))]
        public void EveryManOfThePilotMatchesTheJsInputsLeafForLeaf(string key)
        {
            RecordedJsFrames replay = Load(key);
            Assert.AreEqual(RecordedJsFrames.Version, replay.FileVersion, key + " is the current version");
            int men = 0, leaves = 0;
            var got = new List<(string path, string kind, string text)>();
            foreach (Man want in LoadGolden().men)
            {
                if (want.fight != key) continue;
                men++;
                DressInputs dress = replay.Fighter(want.index).Dress;
                Assert.NotNull(dress, key + " man " + want.index + " has his OUTFIT block");
                string who = key + " man " + want.index + " (" + want.name + ")";
                Assert.AreEqual(want.name, replay.Fighter(want.index).Name, who);
                Assert.AreEqual(want.faction, dress.Faction, who + " faction");
                Assert.AreEqual(want.second, dress.Second, who + " second weapon");
                got.Clear();
                dress.Inputs.Leaves("", got);
                Assert.AreEqual(want.leaves.Length, got.Count, who + " leaves");
                for (int i = 0; i < got.Count; i++)
                {
                    Leaf leaf = want.leaves[i];
                    Assert.AreEqual(leaf.path, got[i].path, who + " leaf " + i + " path (key order)");
                    Assert.AreEqual(leaf.kind, got[i].kind, who + " " + leaf.path);
                    if (leaf.kind == "number")
                    {
                        // "<JS text> <16 hex digits of bits>": the bits are the truth, and the text parses to the same double
                        int space = leaf.text.LastIndexOf(' ');
                        Assert.AreEqual(leaf.text.Substring(space + 1), got[i].text, who + " " + leaf.path + " bits");
                        double parsed = double.Parse(leaf.text.Substring(0, space), CultureInfo.InvariantCulture);
                        Assert.AreEqual(BitConverter.DoubleToInt64Bits(parsed).ToString("x16"), got[i].text, who + " " + leaf.path + " text");
                    }
                    else Assert.AreEqual(leaf.text, got[i].text, who + " " + leaf.path);
                }
                leaves += got.Count;
            }
            Assert.AreEqual(replay.FighterCount, men, key + ": the golden has every man");
            Assert.Greater(leaves, men * 10, "real inputs, not empty objects");
        }

        [TestCaseSource(nameof(Small))]
        public void TheDressEventsAreWhereTheJsWorldPushedThem(string key)
        {
            RecordedJsFrames replay = Load(key);
            var want = new List<Event>();
            foreach (Event e in LoadGolden().events) if (e.fight == key) want.Add(e);
            List<DressEvent> got = DressEvents.Of(replay.Events);
            Assert.AreEqual(want.Count, got.Count, key + " dress events");
            for (int i = 0; i < want.Count; i++)
            {
                Assert.AreEqual(want[i].frame, got[i].Frame, key + " event " + i);
                Assert.AreEqual(want[i].kind == "accessory" ? DressEventKind.Accessory : DressEventKind.Severed, got[i].Kind);
                Assert.AreEqual(want[i].fighter, got[i].Fighter);
                Assert.AreEqual(want[i].piece, got[i].Piece);
            }
        }

        [Test]
        public void TheDuelLosesItsPlumeItsCrestAndTheSamuraisForearm()
        {
            // (the page's world.events, read off a run of the fight: the knight's plume at 1.58 s, the samurai's crest at 9.48 s, his left forearm at 12.40 s)
            List<DressEvent> events = DressEvents.Of(Load("duel").Events);
            Assert.AreEqual(3, events.Count);
            Assert.AreEqual(DressEventKind.Accessory, events[0].Kind);
            Assert.AreEqual(0, events[0].Fighter);
            Assert.AreEqual("plume", events[0].Item);
            Assert.IsFalse(events[0].Helmet);
            Assert.AreEqual(96, events[0].Frame);
            Assert.AreEqual(1, events[1].Fighter);
            Assert.AreEqual("crest", events[1].Item);
            Assert.AreEqual(570, events[1].Frame);
            Assert.AreEqual(DressEventKind.Severed, events[2].Kind);
            Assert.AreEqual(1, events[2].Fighter);
            Assert.AreEqual("elbow", events[2].Joint);
            Assert.AreEqual("l", events[2].Side);
            Assert.IsFalse(events[2].Trunk);
            Assert.AreEqual(745, events[2].Frame);
        }

        [Test]
        public void TheDuelsMenAreDressedAsTheirInputsSay()
        {
            RecordedJsFrames replay = Load("duel");
            DressInputs knight = replay.Fighter(0).Dress, samurai = replay.Fighter(1).Dress;
            Assert.AreEqual("knight", knight.Kind);
            Assert.AreEqual(0.0, knight.Design);
            Assert.AreEqual("knights", knight.Faction);
            Assert.AreEqual("dagger", knight.Second, "the sheath at his hip");
            Assert.IsTrue(knight.HasAccessory("plume"));
            Assert.IsFalse(knight.HasAccessory("crest"));
            Assert.IsFalse(knight.Female);
            Assert.AreEqual("samuraiTosei", samurai.Kind);
            Assert.AreEqual(2.0, samurai.Design);
            Assert.IsTrue(samurai.HasAccessory("crest"));
            Assert.AreEqual("sakayaki", samurai.Raw("look").Get("hairStyle").AsString());
            Assert.AreEqual("sakayaki", samurai.Inputs.Find("look.hairStyle").AsString());
            Assert.IsTrue(samurai.Colors.IsNull && samurai.Tint.IsNull, "no colours of his own: the design's");
            Assert.IsTrue(samurai.Inputs.Find("look.nothing.at.all").IsNull);
            // the JS's key order, whole: the first key of a man's inputs is his name
            Assert.AreEqual("name", knight.Inputs.Keys[0]);
        }

        [Test]
        public void AVersion7BlockReadsEveryKindOfValue_AMissingKeyIsNull()
        {
            RecordedJsFrames replay = RecordedJsFrames.FromBytes(ReplayReaderTests.Stream(7));
            Assert.AreEqual(7, replay.FileVersion);
            DressInputs d = replay.Fighter(0).Dress;
            Assert.AreEqual("knights", d.Faction);
            Assert.AreEqual("dagger", d.Second);
            Assert.AreEqual("knight", d.Kind);
            Assert.AreEqual(2.0, d.Design);
            Assert.AreEqual(2, d.Accessories.Count);
            Assert.AreEqual("plume", d.Accessories[0].Text);
            Assert.IsTrue(d.Accessories[1].IsNull);
            Assert.IsTrue(d.Raw("big").AsBool());
            Assert.IsFalse(d.Raw("off").AsBool(true), "false is not the fallback");
            Assert.IsTrue(d.Raw("big").IsBool && d.Raw("off").IsBool);
            Assert.AreEqual("ä", d.Raw("name").AsString());
            CollectionAssert.AreEqual(new[] { "outfit", "accessories", "big", "off", "name" }, d.Inputs.Keys);
            DressInputs bare = replay.Fighter(1).Dress;
            Assert.AreEqual("ring", bare.Faction);
            Assert.AreEqual("", bare.Second);
            Assert.AreEqual("", bare.Kind);
            Assert.AreEqual(0, bare.Inputs.Count);
            Assert.IsFalse(bare.Female);
            // the rest of the file reads on past the block: the frames and the event
            FrameBuffer a = replay.CreateBuffer();
            replay.ReadFrame(1, a);
            Assert.AreEqual("hit", replay.Events[0].Kind);
            // a cut file is refused
            byte[] file = ReplayReaderTests.Stream(7);
            Array.Resize(ref file, 400);
            Assert.Throws<InvalidDataException>(() => RecordedJsFrames.FromBytes(file));
        }

        [Test]
        public void ARealVersion6ReplayStillReadsWithNoDress_ItsFramesAreTheCurrentOnes()
        {
            RecordedJsFrames old = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Tests", "Fixtures", "staff-v6.bytes"));
            RecordedJsFrames now = Load("staff");
            Assert.AreEqual(6, old.FileVersion);
            Assert.AreEqual(RecordedJsFrames.Version, now.FileVersion);
            Assert.IsNull(old.Fighter(0).Dress, "v6 has no OUTFIT block");
            Assert.NotNull(now.Fighter(0).Dress);
            Assert.AreEqual(0, DressEvents.Of(old.Events).Count);
            Assert.AreEqual(old.Events.Count, now.Events.Count, "the staff fight loses no prop and no limb");
            Assert.AreEqual(old.FrameCount, now.FrameCount);
            Assert.AreEqual(old.Fighter(1).Body.HeightM, now.Fighter(1).Body.HeightM);
            foreach (int frame in new[] { 0, 150, 300 }) CollectionAssert.AreEqual(old.AbsoluteChannels(frame), now.AbsoluteChannels(frame), "frame " + frame);
        }
    }
}
