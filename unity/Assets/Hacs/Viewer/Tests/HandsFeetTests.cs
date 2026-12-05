using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using Hacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Armoured hands and feet and the cloth's sway against the JS (Tests/Golden/handsfeet.json, written by unity/Tools~/golden/handsfeet.mjs from
    /// src/handform.js, footwear.js, clothsway.js, wind.js, clothwind.js on the duel's two men): handPose and handBlend, handParts and footwearParts
    /// (counts and triangles exactly, points and normals within 1e-5; the main covers and kinds whole, the rest by digests), wristFit, ankleFit and
    /// footFit on the page's own loft, ClothSwing stepped over the duel's recorded bone frames, windNow, placeWind and updateClothWind.
    /// </summary>
    public class HandsFeetTests
    {
        private const double Tolerance = 1e-5;

        [Serializable] private class Golden { public int version; public GSpec spec; public GMan[] men; public GPose[] poses; public GBlend[] blends; public GHand[] hands; public GFoot[] feet; public GWind[] wind; public GClothWind[] clothWind; public GParticleMan[] particleSamples; public GSway[] sway; }
        [Serializable] private class GSpec { public string sway, windTimes; public int sample; }
        [Serializable] private class GBuild { public string frameBone, bodyFat, age, girth, relief; public int female; }
        [Serializable] private class GMan { public string key, name, kind, cover, feetKind, heelM, face, girth, scale, ground; public int vertices; public GBuild build; public GWrist[] wrists; public GAnkle[] ankles; public GFeet feet; }
        [Serializable] private class GWrist { public string side, positions, onArm, isSkin, frame, at, heel, scale, fit; public int points; }
        [Serializable] private class GFootFit { public string kind, fit; }
        [Serializable] private class GAnkle { public string side, positions, region, frame, scale, skin, boot, outer; public int points; public GFootFit[] footFits; }
        [Serializable] private class GDesign { public string point; public int lames, rivets, laced, socks; }
        [Serializable] private class GPalette { public int upper, accent, skin, gold, trim; }
        [Serializable] private class GFeet { public GDesign design; public GPalette palette; public string stuff; }
        [Serializable] private class GHold { public string name, radius, slant; }
        [Serializable] private class GPose { public int man; public GHold hold; public string heel, face, girth, pose; }
        [Serializable] private class GBlend { public GHold @from, to; public string t, pose; }
        [Serializable] private class GPart { public string role, positions, normals, uvs, colors, indices, indexSha; public int vertices, triangles; }
        [Serializable] private class GHand { public string id, cover, side, detail, turn; public int man, fitted, triangles, full; public GHold hold; public GPart[] parts; }
        [Serializable] private class GHeels { public string point, platform, pitch; public int straps, round, block; }
        [Serializable] private class GFoot { public string id, kind, side, detail, ground, fit, rise, stuff; public int triangles, full; public GDesign design; public GHeels heels; public GPalette palette; public GPart[] parts; }
        [Serializable] private class GWind { public string place, @base, now; public int weather; }
        [Serializable] private class GClothWind { public string place, rows; }
        [Serializable] private class GParticleFrame { public int frame; public string values; }
        [Serializable] private class GParticleMan { public int man; public GParticleFrame[] frames; }
        [Serializable] private class GState { public string at, speed, was, pace, chain, chainSpeed; }
        [Serializable] private class GSway { public string key, dts, soft, wet, jump, swing, hem, clocks, targets; public int man, frames, stride, softFlip, jumpAt; public GState state; }

        private static Golden _golden;
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static Golden Load() => _golden ?? (_golden = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "handsfeet.json"))));

        // ---- the golden's buffers

        private static double F64(string text) => string.IsNullOrEmpty(text) ? double.NaN : BitConverter.Int64BitsToDouble((long)ulong.Parse(text.Substring(text.IndexOf(' ') + 1), NumberStyles.HexNumber));
        private static byte[] Bytes(string b64) => Convert.FromBase64String(b64);
        private static float[] F32s(string b64) { byte[] b = Bytes(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static double[] F64s(string b64) { byte[] b = Bytes(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static int[] U16s(string b64) { byte[] b = Bytes(b64); var o = new int[b.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = b[i * 2] | (b[i * 2 + 1] << 8); return o; }
        private static bool[] Flags(string b64) { byte[] b = Bytes(b64); var o = new bool[b.Length]; for (int i = 0; i < o.Length; i++) o[i] = b[i] != 0; return o; }

        private static D3 Vec(double[] v, int at) => new D3(v[at], v[at + 1], v[at + 2]);

        private static BoneFrame FrameOf(double[] v) => new BoneFrame { Origin = Vec(v, 0), X = Vec(v, 3), Y = Vec(v, 6), Z = Vec(v, 9), End = Vec(v, 12) };

        // ---- what was compared (printed, so the docs can quote it)

        private static double _most;
        private static int _exact, _total;

        private static double Diff(double want, double got)
        {
            if (double.IsNaN(want) && double.IsNaN(got)) return 0;
            return Math.Abs(want - got);
        }

        private static double MaxDiff(float[] want, float[] got, string what)
        {
            Assert.AreEqual(want.Length, got.Length, what + ": lengths");
            double most = 0;
            for (int i = 0; i < want.Length; i++)
            {
                double d = Math.Abs((double)want[i] - got[i]);
                _total++;
                if (d == 0) _exact++;
                if (d > most) most = d;
            }
            if (most > _most) _most = most;
            return most;
        }

        private static double MaxDiff(double[] want, double[] got, string what)
        {
            Assert.AreEqual(want.Length, got.Length, what + ": lengths");
            double most = 0;
            for (int i = 0; i < want.Length; i++)
            {
                double d = Diff(want[i], got[i]);
                _total++;
                if (d == 0) _exact++;
                if (d > most) most = d;
            }
            if (most > _most) _most = most;
            return most;
        }

        private static void Report(string what)
        {
            TestContext.WriteLine(what + ": " + _exact + " of " + _total + " values bit-exact, largest difference " + _most);
            _most = 0; _exact = 0; _total = 0;
        }

        private static void Exactly(int[] want, int[] got, string what)
        {
            Assert.AreEqual(want.Length, got.Length, what + ": count");
            for (int i = 0; i < want.Length; i++) if (want[i] != got[i]) Assert.Fail(what + " differ at " + i + ": " + want[i] + " vs " + got[i]);
        }

        // ---- the men

        private static GMan Man(int index) => Load().men[index];

        private static float[] _none = new float[0];

        private static readonly Dictionary<string, HandForm.WristFitResult> Wrists = new Dictionary<string, HandForm.WristFitResult>();

        private static HandForm.WristFitResult WristOf(GMan man, string side)
        {
            string key = man.key + side;
            if (Wrists.TryGetValue(key, out HandForm.WristFitResult found)) return found;
            foreach (GWrist w in man.wrists)
            {
                if (w.side != side) continue;
                bool[] onArm = Flags(w.onArm), skin = Flags(w.isSkin);
                double[] frame = F64s(w.frame), at = F64s(w.at);
                BoneFrame f = FrameOf(frame);
                return Wrists[key] = HandForm.WristFit(F32s(w.positions), in f, Vec(at, 0), F64(w.heel), F64(w.scale), v => onArm[v], v => skin[v]);
            }
            throw new ArgumentException(key);
        }

        private static HandForm.Hold HoldOf(GHold h) => new HandForm.Hold(h.name, F64(h.radius), F64(h.slant));

        private static double[] PoseDoubles(HandForm.Pose pose)
        {
            var o = new List<double>();
            foreach (double[] finger in pose.Fingers) o.AddRange(finger);
            o.AddRange(pose.Thumb);
            o.Add(pose.Cup); o.Add(pose.Drop); o.Add(pose.Lean);
            o.AddRange(pose.At);
            return o.ToArray();
        }

        // ---- postures

        [Test]
        public void EveryPostureOfTheHandIsThePosesTheJsGives()
        {
            Golden g = Load();
            Assert.Greater(g.poses.Length, 30);
            foreach (GPose p in g.poses)
            {
                double heel, face, girth;
                if (p.man >= 0) { GMan m = g.men[p.man]; heel = F64(m.heelM); face = F64(m.face); girth = F64(m.girth); }
                else { heel = F64(p.heel); face = F64(p.face); girth = F64(p.girth); }
                double d = MaxDiff(F64s(p.pose), PoseDoubles(HandForm.HandPose(HoldOf(p.hold), heel, face, girth)), "pose " + p.hold.name);
                Assert.LessOrEqual(d, 1e-12, "pose " + p.hold.name + " " + p.hold.radius + " of man " + p.man);
            }
            Report("postures");
        }

        [Test]
        public void ABlendOfTwoPosturesIsTheJs()
        {
            Golden g = Load();
            GMan m = g.men[0];
            double heel = F64(m.heelM), face = F64(m.face), girth = F64(m.girth);
            foreach (GBlend b in g.blends)
            {
                HandForm.Pose a = HandForm.HandPose(HoldOf(b.@from), heel, face, girth), c = HandForm.HandPose(HoldOf(b.to), heel, face, girth);
                double d = MaxDiff(F64s(b.pose), PoseDoubles(HandForm.HandBlend(a, c, F64(b.t))), "blend");
                Assert.LessOrEqual(d, 1e-12, "blend at " + b.t);
            }
            Report("blends");
        }

        // ---- the hands

        private static string Sha(int[] indices)
        {
            var bytes = new byte[indices.Length * 2];
            for (int i = 0; i < indices.Length; i++) { bytes[i * 2] = (byte)(indices[i] & 255); bytes[i * 2 + 1] = (byte)(indices[i] >> 8); }
            using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        private static float[] Sampled(float[] values, int width, int sample)
        {
            var o = new List<float>();
            for (int at = 0; at * width < values.Length; at += sample) for (int k = 0; k < width; k++) o.Add(values[at * width + k]);
            return o.ToArray();
        }

        /// <summary>The largest difference between a built part and the golden's (whole, or its digest); counts, triangles and the digest's hash exactly.</summary>
        private static double PartDiff(GPart want, float[] positions, float[] second, float[] third, int width3, int[] indices, string what, bool foot, int sample)
        {
            Assert.AreEqual(want.vertices, positions.Length / 3, what + ": vertices");
            double most = 0;
            if (!string.IsNullOrEmpty(want.indices))
            {
                Exactly(U16s(want.indices), indices, what + " triangles");
                most = Math.Max(most, MaxDiff(F32s(want.positions), positions, what + " positions"));
                if (foot) { most = Math.Max(most, MaxDiff(F32s(want.colors), second, what + " colours")); most = Math.Max(most, MaxDiff(F32s(want.normals), third, what + " normals")); }
                else { most = Math.Max(most, MaxDiff(F32s(want.normals), second, what + " normals")); most = Math.Max(most, MaxDiff(F32s(want.uvs), third, what + " uvs")); }
            }
            else
            {
                Assert.AreEqual(want.triangles, indices.Length / 3, what + ": triangles");
                Assert.AreEqual(want.indexSha, Sha(indices), what + ": the triangles' corners");
                most = Math.Max(most, MaxDiff(F32s(want.positions), Sampled(positions, 3, sample), what + " sampled positions"));
                most = Math.Max(most, MaxDiff(F32s(foot ? want.colors : want.normals), Sampled(second, 3, sample), what + " sampled " + (foot ? "colours" : "normals")));
                most = Math.Max(most, MaxDiff(F32s(foot ? want.normals : want.uvs), Sampled(third, foot ? 3 : 2, sample), what + " sampled " + (foot ? "normals" : "uvs")));
            }
            return most;
        }

        private static HandForm.Parts BuildHand(GHand job, double heelScale = 1)
        {
            Golden g = Load();
            GMan man = g.men[job.man];
            double heel = F64(man.heelM) * heelScale, face = F64(man.face), girth = F64(man.girth);
            HandForm.Pose pose = HandForm.HandPose(HoldOf(job.hold), heel, face, girth);
            HandForm.WristFitResult fit = job.fitted == 1 ? WristOf(man, job.side).Coarse(heel) : null;
            return HandForm.HandParts(pose, job.side[0], fit, job.detail == "low", girth, job.cover, F64(job.turn));
        }

        private static double HandDiff(GHand job, HandForm.Parts got, int sample)
        {
            Assert.AreEqual(job.triangles, got.Triangles, job.id + ": triangles");
            Assert.AreEqual(job.parts.Length, got.List.Count, job.id + ": parts");
            double most = 0;
            for (int i = 0; i < job.parts.Length; i++)
            {
                HandForm.Part part = got.List[i];
                Assert.AreEqual(job.parts[i].role, part.Role, job.id + ": the part's role");
                most = Math.Max(most, PartDiff(job.parts[i], part.Positions, part.Normals, part.Uvs, 3, part.Indices, job.id + "/" + part.Role, false, sample));
            }
            return most;
        }

        [Test]
        public void EveryHandIsTheJsHandOnBothMen()
        {
            Golden g = Load();
            int whole = 0;
            foreach (GHand job in g.hands)
            {
                double d = HandDiff(job, BuildHand(job), g.spec.sample);
                Assert.LessOrEqual(d, Tolerance, job.id);
                if (job.full == 1) whole++;
            }
            Assert.GreaterOrEqual(whole, 10, "the main hands are whole");
            Report("hands (" + g.hands.Length + ", " + whole + " whole)");
        }

        [Test]
        public void TheDressedMenWearTheirOwnCovers()
        {
            Golden g = Load();
            Assert.AreEqual("gothic", g.men[0].cover);
            Assert.AreEqual("tekko", g.men[1].cover);
            foreach (GMan m in g.men) Assert.IsTrue(HandForm.HandWear.ContainsKey(m.cover), m.cover);
        }

        // ---- the fits

        [Test]
        public void TheWristAndTheAnkleFitTheLoftsOfTheJs()
        {
            Golden g = Load();
            foreach (GMan man in g.men)
            {
                foreach (GWrist w in man.wrists)
                {
                    HandForm.WristFitResult f = WristOf(man, w.side);
                    double[] want = F64s(w.fit);
                    Assert.AreEqual(1, want[0], man.key + w.side + " has a wrist");
                    double[] got = { 1, f.FarA, f.FarB, f.FarX, f.FarZ, f.NearA, f.NearB, f.NearX, f.NearZ, f.Sleeved ? 1 : 0, f.OuterA, f.OuterB, f.Heel };
                    Assert.LessOrEqual(MaxDiff(want, got, "wrist"), 1e-9, man.key + " " + w.side + " wrist fit");
                }
                foreach (GAnkle a in man.ankles)
                {
                    float[] positions = F32s(a.positions);
                    bool[] boot = new bool[a.points];
                    byte[] region = Bytes(a.region);
                    for (int i = 0; i < boot.Length; i++) boot[i] = region[i] == 1;
                    BoneFrame frame = FrameOf(F64s(a.frame));
                    double scale = F64(a.scale);
                    Func<string, Footwear.Fit?> measure = which => Footwear.AnkleFit(positions, v => boot[v], in frame, a.side[0], which, scale);
                    foreach (var pair in new[] { ("skin", a.skin), ("boot", a.boot), ("outer", a.outer) })
                        Assert.LessOrEqual(MaxDiff(F64s(pair.Item2), Doubles(measure(pair.Item1)), "ankle"), 1e-9, man.key + " " + a.side + " ankle " + pair.Item1);
                    foreach (GFootFit ff in a.footFits)
                        Assert.LessOrEqual(MaxDiff(F64s(ff.fit), Doubles(Footwear.FootFit(ff.kind, measure)), "footFit"), 1e-9, man.key + " " + a.side + " fit for " + ff.kind);
                }
            }
            Report("fits");
        }

        private static double[] Doubles(Footwear.Fit? fit) => fit == null ? new double[] { 0 } : new[] { 1, fit.Value.V, fit.Value.Front, fit.Value.Back, fit.Value.Inner, fit.Value.Outer };

        // ---- the feet

        private static Footwear.Parts BuildFoot(GFoot job)
        {
            var design = new Footwear.Design { Point = F64(job.design.point), Lames = job.design.lames, Rivets = job.design.rivets == 1, Laced = job.design.laced == 1, Socks = job.design.socks == 1 };
            Footwear.Heels heels = string.IsNullOrEmpty(job.heels.point) ? null : new Footwear.Heels { Point = F64(job.heels.point), Platform = F64(job.heels.platform), Pitch = F64(job.heels.pitch), Straps = job.heels.straps, Round = job.heels.round == 1, Block = job.heels.block == 1 };
            double[] fitValues = F64s(job.fit);
            Footwear.Fit? fit = fitValues.Length == 5 ? new Footwear.Fit { V = fitValues[0], Front = fitValues[1], Back = fitValues[2], Inner = fitValues[3], Outer = fitValues[4] } : (Footwear.Fit?)null;
            GPalette p = job.palette;
            return Footwear.FootwearParts(job.kind, design, heels, job.side[0], F64(job.ground), fit, job.detail == "low", Footwear.Palette.Of(p.upper, p.accent, p.skin, p.gold, p.trim), string.IsNullOrEmpty(job.stuff) ? null : job.stuff);
        }

        private static double FootDiff(GFoot job, Footwear.Parts got, int sample)
        {
            Assert.AreEqual(job.triangles, got.Triangles, job.id + ": triangles");
            Assert.AreEqual(F64(job.rise), got.Rise, 1e-9, job.id + ": rise");
            Assert.AreEqual(job.parts.Length, got.List.Count, job.id + ": parts");
            double most = 0;
            for (int i = 0; i < job.parts.Length; i++)
            {
                Footwear.Part part = got.List[i];
                Assert.AreEqual(job.parts[i].role, part.Role, job.id + ": the part's role");
                float[] normals = Footwear.ComputeVertexNormals(part.Positions, part.Indices);
                most = Math.Max(most, PartDiff(job.parts[i], part.Positions, part.Colors, normals, 3, part.Indices, job.id + "/" + part.Role, true, sample));
            }
            return most;
        }

        [Test]
        public void EveryFootIsTheJsFootOfBothMenAndEveryKind()
        {
            Golden g = Load();
            int whole = 0;
            foreach (GFoot job in g.feet)
            {
                double d = FootDiff(job, BuildFoot(job), g.spec.sample);
                Assert.LessOrEqual(d, Tolerance, job.id);
                if (job.full == 1) whole++;
            }
            Assert.Greater(whole, 8, "the main feet are whole");
            Report("feet (" + g.feet.Length + ", " + whole + " whole)");
        }

        [Test]
        public void EveryKindOfFootwearIsInTheGolden()
        {
            var seen = new HashSet<string>();
            foreach (GFoot job in Load().feet) seen.Add(job.kind);
            var known = new HashSet<string>(Footwear.KindNames);
            foreach (string kind in seen) Assert.IsTrue(known.Contains(kind), kind + " is a kind of the port");
            Assert.GreaterOrEqual(seen.Count, 25, "FOOTWEAR's kinds (and the bare foot) are in the golden");
        }

        // ---- the sway

        private static readonly Dictionary<string, RecordedJsFrames> Replays = new Dictionary<string, RecordedJsFrames>();

        private static RecordedJsFrames Replay(string key) =>
            Replays.TryGetValue(key, out RecordedJsFrames r) ? r : Replays[key] = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", key + ".bytes"));

        [Test]
        public void TheDuelsParticlesAreTheOnesTheGoldenSwungOver()
        {
            RecordedJsFrames source = Replay("duel");
            FrameBuffer buffer = source.CreateBuffer();
            foreach (GParticleMan m in Load().particleSamples)
            {
                foreach (GParticleFrame f in m.frames)
                {
                    source.ReadFrame(f.frame, buffer);
                    double[] want = F64s(f.values);
                    for (int p = 0; p < P.Count; p++)
                    {
                        int at = m.man * FrameBuffer.ParticleFloats + p * 3;
                        Assert.AreEqual(want[p * 3], buffer.Particles[at], 0, "man " + m.man + " frame " + f.frame + " particle " + p + " x");
                        Assert.AreEqual(want[p * 3 + 1], buffer.Particles[at + 1], 0, "y");
                        Assert.AreEqual(want[p * 3 + 2], -buffer.Particles[at + 2], 0, "z");
                    }
                }
            }
        }

        /// <summary>One run of the golden: ClothSwing over the replay's frames; the largest difference of what the cloth would read (swing, hem), the clock and the soft share, the bones' ends, and the final state.</summary>
        private static double Sway(GSway run, double wetOverride = double.NaN, bool compareState = true)
        {
            RecordedJsFrames source = Replay("duel");
            FrameBuffer buffer = source.CreateBuffer();
            BodyRecord body = source.Fighter(run.man).Body;
            var rig = new Rig(body);
            var swing = new ClothSwing(Rig.BoneCount) { Wet = double.IsNaN(wetOverride) ? F64(run.wet) : wetOverride, SoftWanted = F64(run.soft) };
            double[] dts = F64s(run.dts), clocks = F64s(run.clocks), targets = F64s(run.targets);
            float[] wantSwing = F32s(run.swing), wantHem = F32s(run.hem);
            BoneFrame[] now = new BoneFrame[Rig.BoneCount], previous = new BoneFrame[Rig.BoneCount];
            var points = new D3[P.Count];
            double most = 0;
            int kept = 0;
            const int Per = Rig.BoneCount * 3;
            for (int frame = 0; frame < run.frames; frame++)
            {
                source.ReadFrame(frame, buffer);
                for (int p = 0; p < P.Count; p++)
                {
                    int at = run.man * FrameBuffer.ParticleFloats + p * 3;
                    points[p] = new D3(buffer.Particles[at] + (run.jumpAt >= 0 && frame >= run.jumpAt ? F64(run.jump) : 0), buffer.Particles[at + 1], -buffer.Particles[at + 2]);
                }
                rig.BoneFrames(points, now);
                Rig.CoherentFrames(now, frame > 0 ? previous : null);
                Array.Copy(now, previous, Rig.BoneCount);
                if (run.softFlip >= 0 && frame == run.softFlip) swing.SoftWanted = 0;
                swing.Update(now, dts[frame % dts.Length]);
                if (frame % 100 == 0)
                {
                    for (int b = 0; b < Rig.BoneCount; b++)
                    {
                        int t = frame / 100 * Per + b * 3;
                        most = Math.Max(most, Math.Max(Diff(targets[t], now[b].End.X), Math.Max(Diff(targets[t + 1], now[b].End.Y), Diff(targets[t + 2], now[b].End.Z))));
                    }
                }
                if (frame % run.stride != 0) continue;
                for (int i = 0; i < Per; i++)
                {
                    double ds = Math.Abs((double)wantSwing[kept * Per + i] - swing.Swing[i]), dh = Math.Abs((double)wantHem[kept * Per + i] - swing.Hem[i]);
                    _total += 2;
                    if (ds == 0) _exact++;
                    if (dh == 0) _exact++;
                    most = Math.Max(most, Math.Max(ds, dh));
                }
                most = Math.Max(most, Math.Max(Diff(clocks[kept * 2], swing.Clock) / 1e4, Diff(clocks[kept * 2 + 1], swing.Soft)));
                kept++;
            }
            if (compareState)
            {
                GState s = run.state;
                most = Math.Max(most, MaxDiff(F32s(s.at), swing.StateAt, "at"));
                most = Math.Max(most, MaxDiff(F32s(s.speed), swing.StateSpeed, "speed"));
                most = Math.Max(most, MaxDiff(F32s(s.was), swing.StateWas, "was"));
                most = Math.Max(most, MaxDiff(F32s(s.pace), swing.StatePace, "pace"));
                most = Math.Max(most, MaxDiff(F32s(s.chain), swing.StateChain, "chain"));
                most = Math.Max(most, MaxDiff(F32s(s.chainSpeed), swing.StateChainSpeed, "chainSpeed"));
            }
            return most;
        }

        [Test]
        public void TheSwayOfBothMenIsTheJsFrameByFrame()
        {
            foreach (GSway run in Load().sway)
            {
                double most = Sway(run);
                Assert.LessOrEqual(most, Tolerance, run.key);
            }
            Report("sway");
        }

        [Test]
        public void ADifferentWetnessIsNotTheGolden()
        {
            // The mutation: the third run soaked 0.6 in the golden; run dry it must differ well past the tolerance (the comparison is not blind).
            GSway run = null;
            foreach (GSway r in Load().sway) if (F64(r.wet) > 0.5) run = r;
            Assert.NotNull(run);
            Assert.Greater(Sway(run, 0, false), 100 * Tolerance, "a dry man's cloth is not the soaked man's");
            _most = 0; _exact = 0; _total = 0;
        }

        [Test]
        public void ADifferentHeelIsNotTheGolden()
        {
            // The mutation: a wrist 2% longer must move the hand's points well past the tolerance.
            foreach (GHand job in Load().hands)
            {
                if (job.full != 1 || job.fitted != 1) continue;
                HandForm.Parts mutant = BuildHand(job, 1.02);
                double most = 0;
                for (int i = 0; i < job.parts.Length && i < mutant.List.Count; i++)
                {
                    float[] want = F32s(job.parts[i].positions), got = mutant.List[i].Positions;
                    if (want.Length != got.Length) { most = double.MaxValue; break; }
                    for (int k = 0; k < want.Length; k++) most = Math.Max(most, Math.Abs((double)want[k] - got[k]));
                }
                Assert.Greater(most, 100 * Tolerance, job.id + ": a longer wrist moves the hand");
                return;
            }
            Assert.Fail("no whole fitted hand");
        }

        [Test]
        public void SwingingClothAllocatesNothing()
        {
            RecordedJsFrames source = Replay("duel");
            FrameBuffer buffer = source.CreateBuffer();
            var rig = new Rig(source.Fighter(0).Body);
            var swing = new ClothSwing(Rig.BoneCount) { SoftWanted = 1, Wet = 0.3 };
            BoneFrame[] now = new BoneFrame[Rig.BoneCount], previous = new BoneFrame[Rig.BoneCount];
            var points = new D3[P.Count];
            for (int frame = 0; frame < 300; frame++)
            {
                source.ReadFrame(frame, buffer);
                for (int p = 0; p < P.Count; p++) points[p] = new D3(buffer.Particles[p * 3], buffer.Particles[p * 3 + 1], -buffer.Particles[p * 3 + 2]);
                rig.BoneFrames(points, now);
                Rig.CoherentFrames(now, frame > 0 ? previous : null);
                Array.Copy(now, previous, Rig.BoneCount);
                if (frame == 100) { long before = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 200; i++) swing.Update(now, 1.0 / 60); Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "two hundred updates allocate nothing"); }
                else swing.Update(now, 1.0 / 60);
            }
        }

        // ---- the wind

        private static WeatherWind Weather(int index)
        {
            switch (index)
            {
                case 1: return WeatherWind.Wind(9, 0.7, new[] { 0.0, -2 });
                case 2: return WeatherWind.Wind(double.NaN, 0.1);
                case 3: return WeatherWind.Foggy;
                default: return WeatherWind.None;
            }
        }

        [Test]
        public void TheWindOfEveryPlaceIsTheJs()
        {
            Golden g = Load();
            double[] times = F64s(g.spec.windTimes);
            double most = 0;
            foreach (GWind w in g.wind)
            {
                PlaceWindBase b = ClothWind.PlaceWind(w.place, Weather(w.weather));
                double[] want = F64s(w.@base);
                most = Math.Max(most, MaxDiff(want, new[] { b.X, b.Z, b.Speed, b.Gust }, "base " + w.place));
                double[] now = F64s(w.now);
                for (int t = 0; t < times.Length; t++)
                {
                    ClothWind.WindNow(b, times[t], out double x, out double z, out double speed);
                    most = Math.Max(most, MaxDiff(new[] { now[t * 3], now[t * 3 + 1], now[t * 3 + 2] }, new[] { x, z, speed }, "now " + w.place));
                }
            }
            Assert.LessOrEqual(most, 1e-9);
            Assert.AreEqual(29, ClothWind.PlaceKeys.Count, "PLACE_WIND's places");
            Report("wind");
        }

        [Test]
        public void TheSharedClothWindIsTheJsAtEveryPlace()
        {
            double[] times = { 0, 0.37, 1, 7.7, 30, 123.4, 599.9 };
            ClothWind.WayX = 1; ClothWind.WayZ = 0;
            double most = 0;
            foreach (GClothWind w in Load().clothWind)
            {
                double[] rows = F64s(w.rows);
                PlaceWindBase cache = default;
                string cached = null;
                for (int t = 0; t < times.Length; t++)
                {
                    ClothWind.Update(ref cache, ref cached, w.place, WeatherWind.None, times[t]);
                    double[] got = { ClothWind.Strength, ClothWind.WayX, ClothWind.WayZ, ClothWind.Time, ClothWind.AirX, ClothWind.AirZ, ClothWind.AirSpeed };
                    double[] want = new double[7];
                    Array.Copy(rows, t * 7, want, 0, 7);
                    most = Math.Max(most, MaxDiff(want, got, "cloth wind " + w.place));
                }
            }
            Assert.LessOrEqual(most, 1e-9);
            Report("cloth wind");
        }
    }
}
