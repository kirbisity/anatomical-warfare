using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice LS4, the follow camera (Live/FollowCam.cs) against Tests/Golden/followcam.json (unity/Tools~/golden/followcam.mjs): src/followcam.js's own
    /// createFollowCam run on fixed runs of frames (walking a curve and the player's drag, a sprint's hairpin, locked on near and far with the viewpoints
    /// and the zoom, knocked down, a narrow screen hemmed in with less motion asked, a reset and odd dts), and its helpers on fixed inputs.
    /// </summary>
    public class FollowCamTests
    {
        private const double Close = 1e-9;

        [Serializable] private class Golden
        {
            public int frameIn;
            public Run[] runs;
            public string springs, turns, leads, frames, locks;
        }

        [Serializable] private class Run { public string name, inputs, outputs; public int frames, reduced; }

        private static readonly Golden G = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Golden", "followcam.json")));

        private static double[] F64(string b64)
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var values = new double[bytes.Length / 8];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        private static void Near(double want, double got, string what)
        {
            if (double.IsNaN(want)) { Assert.IsTrue(double.IsNaN(got), what + ": want NaN, got " + got); return; }
            Assert.LessOrEqual(Math.Abs(want - got), Close * Math.Max(1, Math.Abs(want)), what + ": want " + want.ToString("R") + ", got " + got.ToString("R"));
        }

        private static double[] Three(double[] v, int at) => double.IsNaN(v[at]) ? null : new[] { v[at], v[at + 1], v[at + 2] };

        [Test]
        public void The_runs_frame_for_frame_as_the_JS()
        {
            Assert.AreEqual(28, G.frameIn);
            Assert.AreEqual(6, G.runs.Length);
            foreach (Run run in G.runs)
            {
                double[] inputs = F64(run.inputs), outputs = F64(run.outputs);
                Assert.AreEqual(run.frames * G.frameIn, inputs.Length, run.name);
                Assert.AreEqual(run.frames * 9, outputs.Length, run.name);
                var cam = new FollowCam(run.reduced != 0);
                for (int f = 0; f < run.frames; f++)
                {
                    int i = f * G.frameIn;
                    var input = new FollowCam.Input
                    {
                        Me = new[] { inputs[i], inputs[i + 1], inputs[i + 2] },
                        Facing = inputs[i + 3],
                        Down = inputs[i + 4] != 0,
                        Foe = Three(inputs, i + 5),
                        Running = inputs[i + 8] != 0,
                        Speed = inputs[i + 9],
                        Velocity = Three(inputs, i + 10),
                        Room = inputs[i + 13],
                        Moving = inputs[i + 14] != 0,
                        Intent = double.IsNaN(inputs[i + 15]) ? null : new[] { inputs[i + 15], inputs[i + 16] },
                        Aspect = inputs[i + 17],
                    };
                    double now = inputs[i + 18], dt = inputs[i + 19];
                    double lookYaw = inputs[i + 20], lookPitch = inputs[i + 21];
                    bool lookLocked = inputs[i + 22] != 0;
                    double zoom = inputs[i + 23];
                    int view = (int)inputs[i + 24];
                    if (inputs[i + 25] != 0) cam.Reset();
                    if (view >= 0) cam.SetView(view);
                    if (!double.IsNaN(zoom)) cam.Zoom(zoom);
                    if (!double.IsNaN(lookYaw)) cam.Look(lookYaw, lookPitch, now, lookLocked);
                    FollowCam.Orbit o = cam.Update(input, now, dt);
                    string at = run.name + " frame " + f;
                    int k = f * 9;
                    Near(outputs[k], o.Target[0], at + " target x");
                    Near(outputs[k + 1], o.Target[1], at + " target y");
                    Near(outputs[k + 2], o.Target[2], at + " target z");
                    Near(outputs[k + 3], o.Yaw, at + " yaw");
                    Near(outputs[k + 4], o.Pitch, at + " pitch");
                    Near(outputs[k + 5], o.Distance, at + " distance");
                    Near(outputs[k + 6], o.Subject[0], at + " subject x");
                    Near(outputs[k + 7], o.Subject[1], at + " subject y");
                    Near(outputs[k + 8], o.Subject[2], at + " subject z");
                }
            }
        }

        [Test]
        public void The_helpers_as_the_JS()
        {
            double[] s = F64(G.springs);
            for (int i = 0; i < s.Length; i += 7)
            {
                var (value, velocity) = FollowCam.Spring(s[i], s[i + 1], s[i + 2], s[i + 3], s[i + 4]);
                Near(s[i + 5], value, "spring " + i / 7 + " value");
                Near(s[i + 6], velocity, "spring " + i / 7 + " velocity");
            }
            double[] t = F64(G.turns);
            for (int i = 0; i < t.Length; i += 6)
            {
                Near(t[i + 3], FollowCam.BehindYaw(t[i + 1]), "behindYaw " + i / 6);
                Near(t[i + 4], FollowCam.RunFollowRate(t[i + 2]), "runFollowRate " + i / 6);
                Near(t[i + 5], FollowCam.RunFollowGoal(t[i], t[i + 1]), "runFollowGoal " + i / 6);
            }
            double[] l = F64(G.leads);
            for (int i = 0; i < l.Length; i += 5) Near(l[i + 4], FollowCam.AheadLead(l[i], l[i + 1], l[i + 2], l[i + 3]), "aheadLead " + i / 5);
            double[] p = F64(G.frames);
            for (int i = 0; i < p.Length; i += 16)
            {
                double[] target = { p[i], p[i + 1], p[i + 2] };
                double[] eye = FollowCam.OrbitCamera(target, p[i + 3], p[i + 4], p[i + 5]);
                var shot = FollowCam.FramePoint(target, p[i + 3], p[i + 4], p[i + 5], new[] { p[i + 6], p[i + 7], p[i + 8] }, p[i + 9]);
                for (int a = 0; a < 3; a++) Near(p[i + 10 + a], eye[a], "orbitCamera " + i / 16);
                Near(p[i + 13], shot.x, "framePoint x " + i / 16);
                Near(p[i + 14], shot.y, "framePoint y " + i / 16);
                Near(p[i + 15], shot.ahead, "framePoint ahead " + i / 16);
            }
            double[] k = F64(G.locks);
            for (int i = 0; i < k.Length; i += 16)
            {
                var framed = FollowCam.LockFraming(new[] { k[i], k[i + 1], k[i + 2] }, new[] { k[i + 3], k[i + 4], k[i + 5] }, k[i + 6], k[i + 7], FollowCam.ViewSpecs[(int)k[i + 8]]);
                for (int a = 0; a < 3; a++) Near(k[i + 9 + a], framed.target[a], "lockFraming target " + i / 16);
                Near(k[i + 12], framed.yaw, "lockFraming yaw " + i / 16);
                Near(k[i + 13], framed.pitch, "lockFraming pitch " + i / 16);
                Near(k[i + 14], framed.distance, "lockFraming distance " + i / 16);
                Near(k[i + 15], framed.far, "lockFraming far " + i / 16);
            }
        }
    }
}
