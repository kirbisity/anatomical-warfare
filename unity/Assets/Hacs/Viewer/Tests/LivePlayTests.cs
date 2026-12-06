using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice LS4, the duel played. The scripted key session that live-check.mjs played headless (Tools~/live/sessions/knight-closes.json: the knight
    /// walks in, locks on, guards, strikes, steps out, runs and strikes again behind the page's follow camera) sent again through the Unity path
    /// (its keys and views written by <see cref="LiveKeys"/>, its ticks by <see cref="LiveSim"/>) comes to the same world, hash for hash; W walks him
    /// the way Unity's camera (<see cref="LivePad"/>: <see cref="FollowCam"/>, its view handed over in JS axes) looks; the key map comes with hello.
    /// </summary>
    public class LivePlayTests
    {
        [Serializable] private class Session { public Start start; public Tick[] ticks; public Expect expect; }
        [Serializable] private class Start { public string fight; public int seed; public Command command; }
        [Serializable] private class Command { public int player; }
        [Serializable] private class Tick { public double dt, realNow; public TickJson json; }
        [Serializable] private class TickJson { public View view; public Key[] keys; }
        [Serializable] private class View { public double[] eye, at; public double half; }
        [Serializable] private class Key { public string key; public bool down; public double t; }
        [Serializable] private class Expect { public int steps; public string hash; public string[] hashes; }

        private static string SessionPath => Path.Combine(Application.dataPath, "..", "Tools~", "live", "sessions", "knight-closes.json");

        private static LiveSim Open()
        {
            if (!File.Exists(LiveSim.NodePath) && LiveSim.NodePath != "node") Assert.Ignore("no Node at " + LiveSim.NodePath);
            var sim = new LiveSim(Path.Combine(Path.GetTempPath(), "hacs-livesim-playtest.log"));
            Assert.IsTrue(sim.WaitHello(20000), "hello: " + sim.Failure);
            return sim;
        }

        [Test]
        public void The_key_session_through_the_Unity_path_is_the_headless_world()
        {
            var session = JsonUtility.FromJson<Session>(File.ReadAllText(SessionPath));
            Assert.AreEqual(222, session.ticks.Length);
            using LiveSim sim = Open();
            sim.StartBout("{\"fight\":\"" + session.start.fight + "\",\"seed\":" + session.start.seed + ",\"command\":{\"player\":" + session.start.command.player + "}}");
            Assert.IsTrue(sim.WaitStatus(20000), "the start's answer: " + sim.Failure);
            LiveJsFrames bout = sim.Frames;
            var keys = new LiveKeys();
            int steps = 0, events = 0;
            foreach (Tick tick in session.ticks)
            {
                View v = tick.json.view;
                keys.View(v.eye[0], v.eye[1], v.at[0], v.at[1], v.half);
                if (tick.json.keys != null)
                    foreach (Key k in tick.json.keys)
                    {
                        events++;
                        if (k.down) keys.Press(k.key, k.t); else keys.Release(k.key, k.t);
                    }
                Assert.IsTrue(sim.Tick(tick.dt, 1, tick.realNow, 0, keys.Json()), "a tick sent: " + sim.Failure);
                keys.Sent();
                Assert.IsTrue(sim.WaitStatus(10000), "a tick's answer: " + sim.Failure);
                steps += bout.Status.Steps;
            }
            Assert.IsNull(sim.Failure);
            Assert.AreEqual(34, events, "the session's key events");
            Assert.AreEqual(session.expect.steps, steps, "steps");
            Assert.AreEqual(session.expect.hash, bout.Status.HashText, "the world's hash after the session (headless: " + session.expect.hash + ")");
            Assert.AreEqual(0, bout.Player.Fighter, "the knight played");
            Assert.AreEqual(1, bout.Status.Lock, "locked on the samurai");
            sim.StopBout();
            string recording = sim.WaitRecording(10000);
            Assert.IsNotNull(recording, "the stop's recording");
            foreach (string hash in session.expect.hashes) StringAssert.Contains("\"h\":\"" + hash + "\"", recording, "the recording's hash " + hash);
            Debug.Log($"[ls4] the key session through LiveKeys and LiveSim: {session.ticks.Length} ticks, {events} key events, {steps} steps, hash {bout.Status.HashText}; the recording holds the headless run's {session.expect.hashes.Length} hashes");
        }

        [Test]
        public void W_walks_him_the_way_the_camera_looks()
        {
            using LiveSim sim = Open();
            sim.StartBout("{\"fight\":\"duel-sengoku\",\"seed\":11,\"command\":{\"player\":0}}");
            Assert.IsTrue(sim.WaitStatus(20000), "the start's answer: " + sim.Failure);
            LiveJsFrames bout = sim.Frames;
            var pad = new LivePad();
            pad.Begin(0);
            const double dt = 1.0 / 30;
            double now = 0;
            Assert.IsTrue(pad.Step(bout.Player, now, dt), "the camera placed on him from the start's player packet");
            double along = 0, total = 0;
            for (int frame = 0; frame < 60; frame++)
            {
                now += dt;
                if (frame == 3) pad.Keys.Press("w", now);
                if (frame == 50) pad.Keys.Release("w", now);
                Vector3 ahead = pad.Target - pad.Eye;
                ahead.y = 0;
                ahead.Normalize();
                LivePlayer before = bout.Player;
                Vector3 from = new Vector3((float)before.MeX, 0, (float)-before.MeZ);
                Assert.IsTrue(pad.Tick(sim, dt, 1, now), "a tick sent: " + sim.Failure);
                Assert.IsTrue(sim.WaitStatus(10000), "a tick's answer: " + sim.Failure);
                LivePlayer after = bout.Player;
                Vector3 to = new Vector3((float)after.MeX, 0, (float)-after.MeZ);
                pad.Step(after, now, dt);
                if (frame >= 15 && frame < 50)
                {
                    Vector3 moved = to - from;
                    along += Vector3.Dot(moved, ahead);
                    total += moved.magnitude;
                }
            }
            Assert.IsNull(sim.Failure);
            Assert.Greater(total, 0.3, "he walked (m)");
            Assert.Greater(along / total, 0.9, $"of {total:0.00} m walked, {along:0.00} m along the camera's ahead");
            Debug.Log($"[ls4] W: {total:0.00} m walked, {100 * along / total:0.0}% of it along Unity's camera's ahead");
        }

        [Test]
        public void Watch_then_play_then_watch_mid_bout()
        {
            using LiveSim sim = Open();
            sim.StartBout("duel-sengoku", 7);
            Assert.IsTrue(sim.WaitStatus(20000), "the start's answer: " + sim.Failure);
            LiveJsFrames bout = sim.Frames;
            var pad = new LivePad();
            pad.Begin(-1);
            const double dt = 1.0 / 30;
            double now = 0;
            for (int frame = 0; frame < 90; frame++)
            {
                now += dt;
                // (the page's #modes: Play blue at 1 s, Watch again at 2 s; until the follow camera is placed, the drawn camera's view goes with the keys)
                if (frame == 30) { pad.Switch(1); pad.Look(new Vector3(0, 1.6f, -6), new Vector3(0, 1, 0)); }
                if (frame == 60) pad.Switch(-1);
                if (frame == 35) pad.Keys.Press("t", now);
                if (frame == 50) pad.Keys.Release("t", now);
                Assert.IsTrue(pad.Tick(sim, dt, 1, now), "a tick sent: " + sim.Failure);
                Assert.IsTrue(sim.WaitStatus(10000), "a tick's answer: " + sim.Failure);
                pad.Step(bout.Player, now, dt);
                if (frame >= 31 && frame < 60) Assert.AreEqual(1, bout.Player?.Fighter ?? -1, "the samurai played at frame " + frame);
                if (frame == 40) Assert.IsTrue(bout.Player.Is(LivePlayer.Guard), "T held: his guard up");
                if (frame >= 31 && frame < 60) Assert.IsTrue(pad.Placed, "the follow camera on him");
            }
            Assert.IsNull(sim.Failure);
        }

        [Test]
        public void The_key_map_comes_with_hello()
        {
            using LiveSim sim = Open();
            Assert.IsNotNull(sim.KeyMapJson, "the hello's key map");
            StringAssert.Contains("\"attacks\"", sim.KeyMapJson);
            StringAssert.Contains("\"key\":\"j\"", sim.KeyMapJson);
            StringAssert.Contains("\"guardTap\"", sim.KeyMapJson);
        }

        [Test]
        public void The_keys_are_written_as_the_keys_form()
        {
            var keys = new LiveKeys();
            Assert.IsNull(keys.Json(), "nothing to say");
            keys.Press("w", 0.25);
            keys.Press("w", 0.5);
            keys.View(1.5, -2, 0, 0.1, 0.5);
            Assert.AreEqual("{\"view\":{\"eye\":[1.5,-2],\"at\":[0,0.10000000000000001],\"half\":0.5},\"keys\":[{\"key\":\"w\",\"down\":true,\"t\":0.25}]}", keys.Json());
            keys.Sent();
            keys.Release("w", 0.75);
            keys.Release("j", 0.8);
            keys.Blur();
            keys.Play(null);
            Assert.AreEqual("{\"play\":{\"player\":null},\"view\":{\"eye\":[1.5,-2],\"at\":[0,0.10000000000000001],\"half\":0.5},\"keys\":[{\"key\":\"w\",\"down\":false,\"t\":0.75}],\"blur\":true}", keys.Json());
        }
    }
}
