// duel-sight (the port's own): a blow is seen through the opening of the head piece.
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class SightTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);

        /// <summary>Two men standing before each other, turned to each other; red wears a head piece with this opening (null: an open face).</summary>
        private static World Stood(double[] opening)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["samurai"]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["heavy"]), Corner = "blue" },
            };
            string kind = entries[0].Inputs.Outfit.Kind;
            Assert.That(entries[1].Inputs.Outfit?.Kind, Is.Not.EqualTo(kind), "the two wear different kit");
            WorldOptions options = Content.Given(new WorldOptions { Seed = 1 });
            options.HelmetSight = inputs => inputs?.Outfit?.Kind == kind ? opening : null;
            World world = Engine.Sim.CreateWorld(T, entries, options);
            var still = new OrderedSet<double> { 0, 1 };
            Engine.Sim.Advance(world, 0.5, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(Hacs.Sim.AI.AiData.Load(name => SimFiles.Read("Data", name)), current, dt, still));
            Fighter me = world.Fighters[0], him = world.Fighters[1];
            // (Turned to him, whatever the stand left him at.)
            // (yawRotate: his facing is (cos yaw, -sin yaw).)
            me.Yaw = Math.Atan2(-(him.X[P.Pelvis * 3 + 2] - me.X[P.Pelvis * 3 + 2]), him.X[P.Pelvis * 3] - me.X[P.Pelvis * 3]);
            me.Focus = him.Id;
            return world;
        }

        private static bool Sees(World world, int limb) => Sight.SeesBlow(world, world.Fighters[0], world.Fighters[1], new Punch { Limb = limb });

        [Test]
        public void AnOpenFaceSeesTheHandAndTheFoot()
        {
            World world = Stood(null);
            Assert.That(Sees(world, P.RHand), Is.True);
            Assert.That(Sees(world, P.LFoot), Is.True);
        }

        [Test]
        public void ThroughASlitTheFootOfAKickIsNotSeenAndThroughAWideOpeningItIs()
        {
            // (His eyes on the other's neck: the other's foot lies far below that line, at any distance two men fight at.)
            World slit = Stood(new[] { 1.0, 0.15, 0.15 });
            Assert.That(Sees(slit, P.LFoot), Is.False, "a slit 0.15 rad down: the foot is under it");
            World wide = Stood(new[] { 1.0, 0.15, 1.4 });
            Assert.That(Sees(wide, P.LFoot), Is.True, "open downwards: the foot is seen");
        }

        [Test]
        public void TheHelmetKnockedOffHeSeesAsABareHead()
        {
            World world = Stood(new[] { 1.0, 0.15, 0.15 });
            world.Fighters[0].HelmetOff = new HelmetOff();
            Assert.That(Sees(world, P.LFoot), Is.True);
        }

        [Test]
        public void AManBesideHimOutsideTheOpeningIsNotSeen()
        {
            World world = Stood(new[] { 0.3, 1.4, 1.4 });
            Fighter me = world.Fighters[0];
            Assert.That(Sees(world, P.RHand), Is.True, "before him");
            me.Yaw += Math.PI / 2;
            Assert.That(Sees(world, P.RHand), Is.False, "a quarter turn away, through an opening 0.3 rad to each side");
        }
    }
}
