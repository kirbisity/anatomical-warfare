using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using UnityEngine;
using Hacs.Viewer.Audio;
using Hacs.Viewer.Showcase.Fx;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>
    /// Slice V3b: the retiarius's net against the page (Golden/duel-colosseum-nets.json, made by unity/Tools~/live/nets.mjs from src/netcloth.js and the bout's own world):
    /// the weave, the cloth knot for knot through a set scene (hung, thrown, fouled on a man, shed, lying), and over the Colosseum flagship's 1140 steps the net held,
    /// in the air, on the murmillo and on the sand in the steps the page's physics has it so.
    /// </summary>
    public class NetClothTests
    {
        /// <summary>The port's own bound on a knot against the page's, m (the arithmetic is the page's, JsMath; what is left is the text of a double read back).</summary>
        private const double KnotTolerance = 1e-9;

        [Serializable] private class Said { public int step; public int[] held; public LookNet[] nets; }
        [Serializable] private class GoldenSaid { public string hash; public int steps; public Said[] said; public LookBody[] bodies; }

        private static string GoldenPath([CallerFilePath] string here = "")
        {
            string dir = Path.GetDirectoryName(here) ?? "";
            if (!Path.IsPathRooted(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), dir);
            string path = Path.Combine(dir, "Golden", "duel-colosseum-nets.json");
            return File.Exists(path) ? path : Path.Combine("Assets", "Hacs", "Viewer", "Showcase", "Tests", "Golden", "duel-colosseum-nets.json");
        }

        private static string _text;
        private static string Text => _text ??= File.ReadAllText(GoldenPath());
        private static AudioJson _golden;
        private static AudioJson Golden => _golden ??= AudioJson.Parse(Text);

        private static double[] Numbers(AudioJson list)
        {
            var values = new double[list.Count];
            for (int i = 0; i < values.Length; i++) values[i] = list[i].Number;
            return values;
        }

        /// <summary>The scene's men: their points and capsules in full doubles, as the page's cloth had them.</summary>
        private static List<NetMan> Men()
        {
            var men = new List<NetMan>();
            foreach (AudioJson m in Golden["cloth"]["men"].Items)
            {
                var man = new NetMan { Id = m.Int("id", -1) };
                Array.Copy(Numbers(m["x"]), man.X, 45);
                var capsules = new List<LookCapsule>();
                foreach (AudioJson c in m["capsules"].Items) capsules.Add(new LookCapsule { key = c.Str("key"), a = c.Int("a", 0), b = c.Int("b", 0), share = c.Num("share"), radius = c.Num("radius") });
                man.Capsules = capsules.ToArray();
                men.Add(man);
            }
            return men;
        }

        [Test]
        public void The_weave_is_the_pages()
        {
            AudioJson scene = Golden["cloth"];
            var cloth = new NetCloth();
            Assert.AreEqual(scene.Int("knots", -1), cloth.Count, "knots");
            Assert.AreEqual(scene.Int("cords", -1), cloth.CordA.Length, "cords");
            Assert.AreEqual(scene.Int("rim", -1), cloth.RimKnots.Length, "rim knots");
            Assert.AreEqual(scene.Int("middle", -1), cloth.MiddleKnot(), "the knot a hand holds it by");
            AudioJson design = scene["design"];
            Assert.AreEqual(design.Int("cells", -1), NetCloth.Cells);
            Assert.AreEqual(design.Num("cord"), NetCloth.Cord);
            Assert.AreEqual(design.Num("knot"), NetCloth.Knot);
            Assert.AreEqual(design.Num("rim"), NetCloth.Rim);
            Assert.AreEqual(design.Num("drag"), NetCloth.Drag);
            Assert.AreEqual((uint)design.Num("color"), NetCloth.Colour);
            Assert.AreEqual(scene.Num("radius"), NetCloth.Radius);
        }

        [Test]
        public void The_cloth_through_the_set_scene_is_the_pages_knot_for_knot()
        {
            AudioJson scene = Golden["cloth"];
            List<NetMan> men = Men();
            NetMan murmillo = men[0];
            double[] hand = Numbers(scene["hand"]), velocity = Numbers(scene["velocity"]), on = Numbers(scene["on"]);
            const double dt = 1.0 / 60;
            var cloth = new NetCloth();
            int moment = 0;
            double worst = 0;
            void Meet()
            {
                AudioJson want = scene["moments"][moment++];
                string name = want.Str("name");
                double[] x = Numbers(want["x"]);
                Assert.AreEqual(x.Length, cloth.X.Length, name);
                double most = 0;
                for (int i = 0; i < x.Length; i++) most = Math.Max(most, Math.Abs(x[i] - cloth.X[i]));
                worst = Math.Max(worst, most);
                Assert.LessOrEqual(most, KnotTolerance, name + ": the knot furthest from the page's, m");
                Assert.AreEqual(want.Num("still"), cloth.Still, 1e-12, name + ": how long it has lain still");
                AudioJson fouled = want["tangled"];
                if (fouled == null || fouled.IsNull) Assert.IsNull(cloth.Tangled, name + ": on nobody");
                else
                {
                    Assert.AreSame(murmillo, cloth.Tangled, name + ": on the murmillo");
                    Assert.AreEqual(fouled.Count, cloth.Fouled.Count, name + ": knots fouled");
                    for (int k = 0; k < fouled.Count; k++) Assert.AreEqual((int)fouled[k].Number, cloth.Fouled[k].Knot, name + ": fouled knot " + k);
                }
            }

            cloth.Lay(hand, hang: true);
            cloth.Pin(hand);
            for (int step = 0; step < 90; step++) cloth.Step(dt, men);
            Meet();
            const int flight = 20;
            cloth.Lay(hand, gather: NetField.Gather, velocity: velocity, spread: (NetCloth.Radius * (1 - NetField.Gather)) / NetField.Open, yaw: 1.3, dt: dt);
            cloth.Pin(null);
            for (int step = 1; step <= flight; step++)
            {
                cloth.Steer(new[] { hand[0] + velocity[0] * dt * step, hand[1] + velocity[1] * dt * step, hand[2] + velocity[2] * dt * step }, dt, 0.06);
                cloth.Step(dt, men);
            }
            Meet();
            cloth.Tangle(murmillo);
            for (int step = 0; step < 120; step++)
            {
                if (cloth.Fouled.Count == 0) cloth.Steer(new[] { on[0], on[1] + 0.35, on[2] }, dt, 0.12);
                cloth.Step(dt, men);
            }
            Meet();
            cloth.Shed(murmillo);
            for (int step = 0; step < 45; step++) cloth.Step(dt, men);
            Meet();
            for (int step = 0; step < 400; step++) cloth.Step(dt, men);
            Meet();
            Assert.AreEqual(scene["moments"].Count, moment);
            Debug.Log("the net's cloth against the page's, 5 moments of " + cloth.Count + " knots: the furthest knot is " + worst.ToString("R") + " m off");
        }

        [Test]
        public void Over_the_bout_the_net_is_held_thrown_on_the_murmillo_and_on_the_sand_when_the_page_has_it_so()
        {
            GoldenSaid golden = JsonUtility.FromJson<GoldenSaid>(Text);
            Assert.AreEqual("eef58a47", golden.hash, "the bout the golden was made from");
            Assert.AreEqual(1140, golden.steps);
            Assert.AreEqual(2, golden.bodies.Length);
            Assert.Greater(golden.bodies[0].capsules.Length, 5);
            List<NetMan> men = Men();
            foreach (LookBody body in golden.bodies) men[body.id].Capsules = body.capsules;
            var field = new NetField();
            int at = -1;
            LookNets said = null;
            int held = 0, flying = 0, wrapped = 0, ground = 0;
            var middle = new NetCloth().MiddleKnot();
            for (int step = 1; step <= golden.steps; step++)
            {
                while (at + 1 < golden.said.Length && golden.said[at + 1].step <= step) { at++; said = new LookNets { held = golden.said[at].held, nets = golden.said[at].nets }; }
                field.Update(said, men, 1.0 / 60);
                string where = "step " + step;
                Assert.AreEqual(1, field.Nets.Count, where + ": one net, his");
                NetField.Net net = field.Nets[0];
                if (said.nets.Length == 0)
                {
                    held++;
                    Assert.AreEqual("held:1", net.Key, where);
                    Assert.IsTrue(net.Cloth.Pinned, where);
                    Assert.AreEqual(middle, net.Cloth.PinKnot, where);
                    // (pinned at the retiarius's left hand: the middle knot is there)
                    for (int axis = 0; axis < 3; axis++) Assert.AreEqual(men[1].X[Hacs.Sim.P.LHand * 3 + axis], net.Cloth.X[middle * 3 + axis], 0, where);
                    continue;
                }
                LookNet thrown = said.nets[0];
                Assert.AreEqual("net:0", net.Key, where);
                Assert.IsTrue(net.Thrown, where);
                Assert.IsFalse(net.Cloth.Pinned, where + ": let go");
                Assert.AreEqual(1, field.Made, where + ": the net in his hand is the one thrown");
                double[] centre = net.Cloth.Centre();
                if (thrown.state == "flying")
                {
                    flying++;
                    Assert.IsNull(net.Cloth.Tangled, where);
                    double off = Math.Sqrt(Math.Pow(centre[0] - thrown.x[0], 2) + Math.Pow(centre[1] - thrown.x[1], 2) + Math.Pow(centre[2] - thrown.x[2], 2));
                    // (the page's cloth runs ahead of the physics' net: layCloth gives the knots the throw's velocity as a 60 Hz step's motion and the solver takes it in each of
                    // its 4 substeps, steerCloth drawing it back each frame; the set scene's flight is held knot for knot above, so here only that it stays about the net)
                    Assert.Less(off, 2 * NetCloth.Radius, where + ": the cloth flies about the physics' net (m from it, under the net's own width)");
                }
                else if (thrown.state == "wrapped")
                {
                    wrapped++;
                    Assert.AreEqual(0, thrown.target, where);
                    Assert.AreSame(men[0], net.Cloth.Tangled, where + ": caught on the murmillo");
                }
                else
                {
                    ground++;
                    Assert.AreEqual("ground", thrown.state, where);
                    Assert.IsNull(net.Cloth.Tangled, where + ": thrown off");
                }
            }
            Assert.AreEqual(Golden["stepsIn"].Int("held", -1), held, "steps held");
            Assert.AreEqual(Golden["stepsIn"].Int("flying", -1), flying, "steps in the air");
            Assert.AreEqual(Golden["stepsIn"].Int("wrapped", -1), wrapped, "steps on the murmillo");
            Assert.AreEqual(Golden["stepsIn"].Int("ground", -1), ground, "steps on the sand");
            Assert.AreEqual(97, wrapped, "the murmillo is netted for 97 steps of this bout");
            Assert.AreEqual(held, field.HeldUpdates);
            Assert.AreEqual(flying, field.FlyingUpdates);
            Assert.AreEqual(wrapped, field.WrappedUpdates);
            Assert.AreEqual(ground, field.GroundUpdates);
            // (it ends lying in the sand, still)
            NetCloth last = field.Nets[0].Cloth;
            double highest = 0;
            for (int k = 0; k < last.Count; k++) highest = Math.Max(highest, last.X[k * 3 + 1]);
            Assert.Less(highest, 0.05, "the net lies on the sand at the end (its highest knot, m)");
            Assert.Greater(last.Still, 1, "and lies still");
        }

        [Test]
        public void The_look_packet_carries_the_nets_and_the_bodies_only_when_said()
        {
            // (as livesim.mjs lookPacket writes it)
            const string with = "{\"blows\":[],\"has\":false,\"me\":{\"none\":true},\"netsSaid\":true,\"nets\":{\"held\":[],\"nets\":[{\"id\":0,\"owner\":1,\"state\":\"wrapped\",\"target\":0,\"out\":true,\"x\":[1.5,1.25,-0.5],\"v\":[8,2,-1]}]},\"bodiesSaid\":true,\"bodies\":[{\"id\":0,\"capsules\":[{\"key\":\"trunk\",\"a\":7,\"b\":1,\"share\":0.5,\"radius\":0.151234}]}]}";
            LookPacket look = JsonUtility.FromJson<LookPacket>(with);
            Assert.IsTrue(look.netsSaid);
            Assert.IsTrue(look.bodiesSaid);
            Assert.AreEqual(0, look.nets.held.Length);
            LookNet net = look.nets.nets[0];
            Assert.AreEqual("wrapped", net.state);
            Assert.AreEqual(1, net.owner);
            Assert.AreEqual(0, net.target);
            Assert.IsTrue(net.@out);
            Assert.AreEqual(new[] { 1.5, 1.25, -0.5 }, net.x);
            Assert.AreEqual(new[] { 8.0, 2.0, -1.0 }, net.v);
            LookCapsule capsule = look.bodies[0].capsules[0];
            Assert.AreEqual("trunk", capsule.key);
            Assert.AreEqual(7, capsule.a);
            Assert.AreEqual(0.5, capsule.share);
            Assert.AreEqual(0.151234, capsule.radius, 1e-12);
            // (a packet of a world with no net, as before V3b)
            LookPacket bare = JsonUtility.FromJson<LookPacket>("{\"blows\":[],\"has\":true,\"me\":{\"none\":true}}");
            Assert.IsFalse(bare.netsSaid);
            Assert.IsFalse(bare.bodiesSaid);
        }
    }
}
