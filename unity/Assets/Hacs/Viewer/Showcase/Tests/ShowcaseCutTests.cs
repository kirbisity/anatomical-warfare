using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>
    /// The flagship's cut (slice F1): planned from the record's own key moments, of the clip's length, in order, its shots' fight stretches inside the fight and after one
    /// another, the same each time it is planned, and its cameras clear of the ground and of the two men's heads. And the sparks' point where two blades come nearest.
    /// </summary>
    public sealed class ShowcaseCutTests
    {
        private static IFrameSource Field()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Replays/duel-field.bytes");
            Assert.NotNull(asset, "the flagship's replay, duel-field");
            return RecordedJsFrames.FromBytes(asset.bytes);
        }

        [Test]
        public void TheCutIsPlannedFromTheRecordsMomentsAndKeepsTime()
        {
            IFrameSource source = Field();
            ShowcaseCut cut = ShowcaseCut.Plan(source, new Vector3(1, 0.12f, 0.3f));
            Assert.AreEqual("duel-field", source.Key);
            Assert.That(cut.All.Count, Is.GreaterThan(0), "the record's events give moments");
            Assert.That(cut.Moments.Count, Is.InRange(2, 5));
            Assert.That(cut.Shots.Count, Is.InRange(4, 7));
            Assert.That(cut.ClipSeconds, Is.InRange(15f, 25f), "a clip of 15 to 25 s");
            Assert.AreEqual(CutKind.Crane, cut.Shots[0].Kind);
            Assert.AreEqual(CutKind.WideEnd, cut.Shots[cut.Shots.Count - 1].Kind);
            for (int i = 0; i < cut.Shots.Count; i++)
            {
                ShowcaseCut.Shot s = cut.Shots[i];
                Assert.That(s.ClipTo, Is.GreaterThan(s.ClipFrom));
                Assert.That(s.FightFrom, Is.GreaterThanOrEqualTo(0f));
                Assert.That(s.FightTo, Is.LessThanOrEqualTo(cut.FightSeconds + 1e-3f), s.Kind + " inside the fight");
                if (i > 0)
                {
                    Assert.AreEqual(cut.Shots[i - 1].ClipTo, s.ClipFrom, 1e-5f, "the shots follow one another in the clip");
                    Assert.That(s.FightFrom, Is.GreaterThanOrEqualTo(cut.Shots[i - 1].FightTo - 1e-3f), "the fight's time never goes back at a cut");
                }
                if (s.Moment >= 0) Assert.That(s.Moment, Is.InRange(s.FightFrom, s.FightTo), s.Kind + " shows its moment");
            }
            for (int i = 1; i < cut.Moments.Count; i++) Assert.That(cut.Moments[i].Seconds, Is.GreaterThan(cut.Moments[i - 1].Seconds));
        }

        [Test]
        public void TheCutIsTheSameEachTimeAndItsCamerasAreClear()
        {
            IFrameSource source = Field();
            ShowcaseCut a = ShowcaseCut.Plan(source, new Vector3(1, 0.12f, 0.3f)), b = ShowcaseCut.Plan(source, new Vector3(1, 0.12f, 0.3f));
            Assert.AreEqual(a.Describe(), b.Describe());
            FrameBuffer frame = source.CreateBuffer();
            for (float t = 0; t < a.ClipSeconds; t += 1f / 30f)
            {
                CutCamera x = a.Camera(t, 1f / 30f), y = b.Camera(t, 1f / 30f);
                Assert.AreEqual(x.Eye, y.Eye);
                Assert.AreEqual(x.Aim, y.Aim);
                Assert.That(x.Eye.y, Is.GreaterThanOrEqualTo(0.29f), "above the ground at " + t);
                Assert.That((x.Aim - x.Eye).magnitude, Is.GreaterThan(0.5f));
                Assert.That(x.Fov, Is.InRange(20f, 60f));
                // never inside a man's head
                source.ReadFrame(Mathf.Clamp(Mathf.RoundToInt(a.FightAt(t) / source.FrameSeconds), 0, source.FrameCount - 1), frame);
                for (int m = 0; m < source.FighterCount; m++)
                    Assert.That((frame.Particle(m, P.Head) - x.Eye).magnitude, Is.GreaterThan(0.3f), x.Kind + " at clip " + t + " in man " + m + "'s head");
            }
        }


        [Test]
        public void TheFlagshipsMenWearTheirOwnBake()
        {
            // (F2: D28 retired: the helmets golden bakes every replay the recorder keeps, so duel-field's men wear their own fight's pieces, no longer the duel's under its key)
            HelmetMeshFile meshes = HelmetMeshFile.FromBytes(System.IO.File.ReadAllBytes("Assets/Hacs/Viewer/Resources/hacs-helmets.bytes"));
            foreach (string man in new[] { "duel-field/0", "duel-field/1", "duel-sengoku/0", "duel-sengoku/1" })
                Assert.IsTrue(System.Array.Exists(meshes.Pieces, p => p.Key.StartsWith(man + ":headgear:")), man + " has his own headgear in the bake");
        }

        [Test]
        public void SparksStrikeWhereTheBladesComeNearest()
        {
            var f = new FrameBuffer(2, new[] { 0, 0 });
            // two blades crossing: one along x at y 1.5, one along z at y 1.6, crossing over (0.5, -, 0.2)
            float[] a = { -0.5f, 1.5f, 0.2f, 1.5f, 1.5f, 0.2f }, b = { 0.5f, 1.6f, -1f, 0.5f, 1.6f, 1f };
            System.Array.Copy(a, 0, f.Main, 0, 6);
            System.Array.Copy(b, 0, f.Main, 6, 6);
            Vector3 at = ShowcaseSparks.BladesMeet(f, 0, 1);
            Assert.AreEqual(0.5f, at.x, 1e-5f);
            Assert.AreEqual(1.55f, at.y, 1e-5f);
            Assert.AreEqual(0.2f, at.z, 1e-5f);
        }
    }
}
