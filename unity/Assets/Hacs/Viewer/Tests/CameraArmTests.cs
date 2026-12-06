using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The camera spring arm (Live/CameraArm.cs) against Tests/Golden/cameraarm.json (unity/Tools~/golden/cameraarm.mjs): src/cameraarm.js's own createArm run on
    /// scripted runs (open air, no world, a ring of trees, a corridor under a low roof, a reset mid-run, the Colosseum's oval joined with a slab and with posts),
    /// and src/occluders.js's createVoxels asked the same reach and touches questions.
    /// </summary>
    public class CameraArmTests
    {
        private const double Close = 1e-9;

        [Serializable] private class Part { public string type, posts, tris, p; }
        [Serializable] private class Run { public string name, inputs, outputs, states; public int frames; public Part[] world; public string[] keys; }
        [Serializable] private class GridGolden { public Part world; public int occupied, posts; public string reach, touches; }
        [Serializable] private class Golden
        {
            public int frameIn, frameOut, stateEvery;
            public string[] stateKeys;
            public Run[] runs;
            public GridGolden[] grids;
        }

        private static readonly Golden G = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Golden", "cameraarm.json")));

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

        private static OccluderGrid BuildGrid(Part part)
        {
            var grid = new OccluderGrid();
            double[] posts = F64(part.posts), tris = F64(part.tris);
            for (int i = 0; i < posts.Length; i += 5) grid.AddPost(posts[i], posts[i + 1], posts[i + 2], posts[i + 3], posts[i + 4]);
            for (int i = 0; i < tris.Length; i += 9) grid.AddTriangle(tris[i], tris[i + 1], tris[i + 2], tris[i + 3], tris[i + 4], tris[i + 5], tris[i + 6], tris[i + 7], tris[i + 8]);
            return grid;
        }

        private static ICameraWorld BuildPart(Part part)
        {
            if (part.type == "grid") return BuildGrid(part);
            double[] p = F64(part.p);
            if (part.type == "slab") return new RoomWorld((x, z, y) => y > p[0] && y < p[1]);
            double rx = p[0], rz = p[1], margin = p[2];
            return new RoomWorld((x, z, y) =>
            {
                if ((x / (rx - margin)) * (x / (rx - margin)) + (z / (rz - margin)) * (z / (rz - margin)) >= 1) return false;
                for (int i = 3; i < p.Length; i += 3) if ((x - p[i]) * (x - p[i]) + (z - p[i + 1]) * (z - p[i + 1]) < p[i + 2] * p[i + 2]) return false;
                return true;
            });
        }

        private static ICameraWorld BuildWorld(Part[] parts)
        {
            if (parts.Length == 0) return null;
            var built = new ICameraWorld[parts.Length];
            for (int i = 0; i < parts.Length; i++) built[i] = BuildPart(parts[i]);
            return built.Length == 1 ? built[0] : new JoinedWorld(built);
        }

        [Test]
        public void The_runs_frame_for_frame_as_the_JS()
        {
            Assert.AreEqual(12, G.frameIn);
            Assert.AreEqual(7, G.frameOut);
            Assert.AreEqual(7, G.runs.Length);
            foreach (Run run in G.runs)
            {
                double[] inputs = F64(run.inputs), outputs = F64(run.outputs), states = F64(run.states);
                Assert.AreEqual(run.frames * G.frameIn, inputs.Length, run.name);
                Assert.AreEqual(run.frames * G.frameOut, outputs.Length, run.name);
                ICameraWorld world = BuildWorld(run.world);
                var arm = new CameraArm();
                int stateAt = 0;
                for (int f = 0; f < run.frames; f++)
                {
                    int i = f * G.frameIn;
                    var input = new CameraArm.Input
                    {
                        Target = new[] { inputs[i], inputs[i + 1], inputs[i + 2] },
                        Subject = double.IsNaN(inputs[i + 3]) ? null : new[] { inputs[i + 3], inputs[i + 4], inputs[i + 5] },
                        Yaw = inputs[i + 6], Pitch = inputs[i + 7], Distance = inputs[i + 8],
                    };
                    if (inputs[i + 11] != 0) arm.Reset();
                    CameraArm.Result o = arm.Solve(input, world, inputs[i + 9], inputs[i + 10] != 0);
                    string at = run.name + " frame " + f;
                    int k = f * G.frameOut;
                    for (int a = 0; a < 3; a++) Near(outputs[k + a], o.Position[a], at + " position " + a);
                    Near(outputs[k + 3], o.Yaw, at + " yaw");
                    Near(outputs[k + 4], o.Pitch, at + " pitch");
                    Near(outputs[k + 5], o.Distance, at + " distance");
                    Near(outputs[k + 6], o.Pulled, at + " pulled");
                    if (f % G.stateEvery == G.stateEvery - 1)
                    {
                        double[] got = { arm.Deficit, arm.DeficitV, arm.Yaw, arm.Pitch, arm.YawV, arm.PitchV, arm.Wanted, arm.Slack, arm.Kept, arm.Blocked };
                        for (int s = 0; s < got.Length; s++) Near(states[stateAt * got.Length + s], got[s], at + " state " + G.stateKeys[s]);
                        Assert.AreEqual(run.keys[stateAt], arm.Key, at + " key");
                        stateAt++;
                    }
                }
            }
        }

        [Test]
        public void The_grid_answers_reach_and_touches_as_the_JS()
        {
            Assert.AreEqual(3, G.grids.Length);
            for (int g = 0; g < G.grids.Length; g++)
            {
                GridGolden golden = G.grids[g];
                OccluderGrid grid = BuildGrid(golden.world);
                Assert.AreEqual(golden.occupied, grid.Occupied, "grid " + g + " occupied");
                Assert.AreEqual(golden.posts, grid.Posts, "grid " + g + " posts");
                double[] r = F64(golden.reach);
                for (int i = 0; i < r.Length; i += 9)
                {
                    double got = grid.Reach(new[] { r[i], r[i + 1], r[i + 2] }, new[] { r[i + 3], r[i + 4], r[i + 5] }, r[i + 6], r[i + 7]);
                    Near(r[i + 8], got, "grid " + g + " reach " + i / 9);
                }
                double[] t = F64(golden.touches);
                for (int i = 0; i < t.Length; i += 5) Assert.AreEqual(t[i + 4] != 0, grid.Touches(t[i], t[i + 1], t[i + 2], t[i + 3]), "grid " + g + " touches " + i / 5);
            }
        }

        [Test]
        public void A_post_between_the_camera_and_the_man_pulls_the_arm_in()
        {
            var grid = new OccluderGrid();
            // a tree 2 m out on the way to the camera (wanted 4 m out along +x); the view in the player's hand, so the arm only shortens
            grid.AddPost(2.0, 0.0, 0.4, 0, 8);
            var arm = new CameraArm();
            var input = new CameraArm.Input { Target = new[] { 0.0, 1.25, 0.0 }, Subject = new[] { 0.0, 1.25, 0.0 }, Yaw = 0, Pitch = 0, Distance = 4 };
            CameraArm.Result o = default;
            for (int f = 0; f < 120; f++) o = arm.Solve(input, grid, 1.0 / 60, true);
            Assert.Greater(o.Pulled, 0.5, "the arm is pulled in");
            // the camera stands short of the trunk's near face (x = 1.6) by at least the ball's radius
            Assert.LessOrEqual(o.Position[0], 2.0 - 0.4 - CameraArm.HardRadius + 1e-9, "the camera ends short of the post");
            // and with nothing in the way the same arm is not pulled at all
            var open = new CameraArm().Solve(input, new OccluderGrid(), 1.0 / 60);
            Assert.AreEqual(0, open.Pulled, 1e-12);
            Assert.AreEqual(4, open.Distance, 1e-12);
        }
    }
}
