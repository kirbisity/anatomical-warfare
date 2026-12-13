using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// HRPL v14 REBUILT on the drawing side (Mac seam): a watcher that compares each man's rebuild serial every frame, and a rebuilder that remakes his model
    /// from the source's latest record. Driven by a fake source (the recorded mounted fight) whose serial the test bumps.
    /// </summary>
    public class FighterRebuildTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        /// <summary>A recorded fight with a rebuild serial a test can bump.</summary>
        private sealed class Bumping : IFrameSource, IRebuildSerials
        {
            private readonly IFrameSource _inner;
            public readonly int[] Serials;
            public Bumping(IFrameSource inner) { _inner = inner; Serials = new int[inner.FighterCount]; }
            public int RebuiltSerial(int fighter) => Serials[fighter];
            public string Title => _inner.Title;
            public string Key => _inner.Key;
            public int FrameCount => _inner.FrameCount;
            public bool Live => _inner.Live;
            public int FighterCount => _inner.FighterCount;
            public float FrameSeconds => _inner.FrameSeconds;
            public ArenaInfo Arena => _inner.Arena;
            public FighterInfo Fighter(int index) => _inner.Fighter(index);
            public IReadOnlyList<WeaponInfo> Weapons => _inner.Weapons;
            public IReadOnlyList<FightEvent> Events => _inner.Events;
            public bool HasArms => _inner.HasArms;
            public bool HasExprFor(int fighter) => _inner.HasExprFor(fighter);
            public bool ReadExpr(int frame, int fighter, FaceExprFrame into) => _inner.ReadExpr(frame, fighter, into);
            public EraExpr ReadEraExpr(int frame, int fighter) => _inner.ReadEraExpr(frame, fighter);
            public IReadOnlyList<ShieldInfo> Shields => _inner.Shields;
            public double DrawAt => _inner.DrawAt;
            public FrameBuffer CreateBuffer() => _inner.CreateBuffer();
            public void ReadFrame(int frame, FrameBuffer into) => _inner.ReadFrame(frame, into);
        }

        private static Bumping Mounted() => new Bumping(RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "mounted.bytes")));

        [Test]
        public void TheWatchSeesOnlyAChangedSerial_AndANewSourceStartsAfresh()
        {
            Bumping source = Mounted();
            var watch = new RebuildWatch();
            var changed = new List<int>();
            watch.Reset(source);
            Assert.IsFalse(watch.Changed(source, changed), "nothing changed");
            source.Serials[1] = 1;
            Assert.IsTrue(watch.Changed(source, changed));
            CollectionAssert.AreEqual(new[] { 1 }, changed);
            Assert.IsFalse(watch.Changed(source, changed), "seen once");
            source.Serials[0] = 1;
            source.Serials[1] = 2;
            Assert.IsTrue(watch.Changed(source, changed));
            CollectionAssert.AreEqual(new[] { 0, 1 }, changed);
            // a source opened with serials already up (a live bout joined late) is not rebuilt at once
            Bumping other = Mounted();
            other.Serials[0] = 5;
            Assert.IsFalse(watch.Changed(other, changed), "a new source starts from its own serials");
            Assert.IsFalse(watch.Changed(other, changed));
        }

        [Test]
        public void ARecordedSourceIsSerialZero()
        {
            var recorded = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "mounted.bytes"));
            for (int i = 0; i < recorded.FighterCount; i++) Assert.AreEqual(0, RebuildSeam.SerialOf(recorded, i));
        }

        [Test]
        public void ABumpedSerialRemakesTheManFromHisLatestRecord()
        {
            var baked = TackFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-horsetack.bytes")));
            Bumping source = Mounted();
            var tack = new HorseTackRenderer(baked, null);
            var horses = new HorseRenderer(null, tack);
            horses.Build(source);
            var rebuilder = new FighterRebuilder(null, null, null, horses, null);
            rebuilder.Opened(source);
            var seen = new List<int>();
            rebuilder.Rebuilt += seen.Add;
            int before = tack.Vertices;
            Assert.IsFalse(rebuilder.Watch(source), "no serial changed: nothing remade");
            Assert.AreEqual(before, tack.Vertices);
            // the man is remade: his new record has no stirrups (a remake never adds or removes a horse)
            source.Fighter(0).Horse.Stirrups = false;
            source.Serials[0] = 1;
            Assert.IsTrue(rebuilder.Watch(source));
            Assert.Less(tack.Vertices, before, "the remade man's horse is drawn from his latest record: no irons");
            Assert.IsTrue(tack.Has(0) && tack.Has(1), "both horses still drawn");
            CollectionAssert.AreEqual(new[] { 0 }, seen);
            Assert.AreEqual(1, rebuilder.Rebuilds);
            Assert.AreEqual(0, rebuilder.LastRebuilt);
            // RebuildFighter remakes on demand
            source.Fighter(0).Horse.Stirrups = true;
            rebuilder.RebuildFighter(source, 0);
            Assert.AreEqual(before, tack.Vertices);
            Assert.AreEqual(2, rebuilder.Rebuilds);
        }
    }
}
