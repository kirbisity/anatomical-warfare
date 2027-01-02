using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Game.Control;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>A man getting up in a fight with weapons is struck at (AiFns.Rising.cs), and rolls away or wards; in a bout of fists he is given his room.</summary>
    public class RisingStruckTests
    {
        private static World Two(string kit, bool? armed, double apart, out Fighter man, out Fighter foe)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[kit]), Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[kit]), Corner = "blue" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[kit]), Corner = "red" },
            };
            World world = Engine.Sim.CreateWorld(T, entries, WorldContent.Load(T).Given(new WorldOptions { Seed = 1, Arena = new Arena { HalfX = 40, HalfZ = 40 } }));
            if (armed != null) world.Armed = armed.Value;
            man = world.Fighters[0];
            foe = world.Fighters[1];
            Engine.Sim.PlaceFighter(man, 0, 0);
            Engine.Sim.PlaceFighter(foe, apart, 0);
            Engine.Sim.PlaceFighter(world.Fighters[2], -30, 30);
            return world;
        }

        private static int BlowsWhileHeGetsUp(string kit, bool? armed) => BlowsWhileHeGetsUp(kit, armed, out _);

        private static int BlowsWhileHeGetsUp(string kit, bool? armed, out string told)
        {
            // (From 5 m: one beside him has him with the finisher while he still lies, before he is getting up at all.)
            World world = Two(kit, armed, 5, out Fighter man, out Fighter foe);
            Fighter down = man, other = foe;
            Balance.Fall(world, man, "knocked down");
            int blows = 0;
            Punch last = null;
            var seen = new SortedDictionary<string, int>();
            double nearest = 99;
            // (He never gets off the floor here, so that the blows can be counted: he is laid down again each time.)
            Engine.Sim.Advance(world, 12, (w, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, w, dt, new OrderedSet<double> { 2 });
                if (down.State == "rising" && other.Punch != null && other.Punch != last && other.Punch.Target == down.Id) blows++;
                last = other.Punch;
                nearest = System.Math.Min(nearest, Apart(At(down), At(other)));
                foreach (string one in new[] { "he is " + down.State, "foe " + other.State, !other.LowStrike.IsNullish ? "low blow" : null, other.Finisher != null ? "finisher" : null }) if (one != null) seen[one] = (seen.TryGetValue(one, out int n) ? n : 0) + 1;
                if (down.State == "up") Balance.Fall(w, down, "again");
            });
            told = blows + " blows; " + string.Join(", ", seen.Select(s => s.Key + " " + s.Value)) + "; nearest " + nearest.ToString("0.00");
            return blows;
        }

        [Test]
        public void WithWeaponsHeIsStruckAt([Values("samurai", "mingSpear")] string kit) 
        {
            int blows = BlowsWhileHeGetsUp(kit, null, out string told);
            Assert.That(blows, Is.GreaterThan(0), told);
        }

        [Test]
        public void InABoutOfFistsHeIsGivenHisRoom() => Assert.That(BlowsWhileHeGetsUp("light", false), Is.EqualTo(0));

        [Test]
        public void TheManPlayedRollsAwayFromTheFloor_AndGetsUpFromWhereHeLiesThen()
        {
            World world = Two("samurai", null, 30, out Fighter man, out Fighter _);
            man.Player = true;
            var orders = new ControlOrders();
            ControlPlay play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai).Fresh();
            var stand = new OrderedSet<double> { 0, 1, 2 };
            void Step(double seconds) => Engine.Sim.Advance(world, seconds, (w, dt) => { Hacs.Sim.AI.Think.ThinkAll(Ai, w, dt, stand); ControlFns.DirectFighter(play, w, man, orders, dt); });
            Balance.Fall(world, man, "knocked down");
            for (int i = 0; i < 400 && man.State != "rising"; i++) Step(0.02);
            Assert.That(man.State, Is.EqualTo("rising"));
            Step(0.05);
            double[] lay = At(man);
            double wind = man.Stamina;
            orders.StepOut = true;
            Step(1.6);
            Assert.That(Apart(At(man), lay), Is.InRange(0.5, 1.6), "he has rolled once round");
            Assert.That(man.Stamina, Is.LessThan(wind), "and paid for it");
            for (int i = 0; i < 1000 && man.State != "up"; i++) Step(0.02);
            Assert.That(man.State, Is.EqualTo("up"), "and he gets up");
        }

        [Test]
        public void OnOneKneeHisGuardComesUp()
        {
            World world = Two("samurai", null, 1.8, out Fighter man, out Fighter _);
            man.Player = true;
            var orders = new ControlOrders { Guard = true };
            ControlPlay play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai).Fresh();
            Balance.Fall(world, man, "knocked down");
            bool warded = false, onFloor = false;
            for (int i = 0; i < 600 && man.State != "up" && !warded; i++)
                Engine.Sim.Advance(world, 0.02, (w, dt) =>
                {
                    Hacs.Sim.AI.Think.ThinkAll(Ai, w, dt, new OrderedSet<double> { 0, 1, 2 });
                    ControlFns.DirectFighter(play, w, man, orders, dt);
                    if (man.State != "rising" || man.Defence == null) return;
                    if (man.Rise.Stage == "kneel" || man.Rise.Stage == "stand") warded = true;
                    else onFloor = true;
                });
            Assert.That(onFloor, Is.False, "not with his hands on the floor");
            Assert.That(warded, Is.True, "but once he is on one knee");
        }

        /// <summary>A knee on him, he heaves (the step out): the fresher man throws the other off, the blown one stays under him.</summary>
        [Test]
        public void UnderTheKneeTheFresherManThrowsHimOff([Values(true, false)] bool fresh)
        {
            World world = Two("samurai", null, 1.2, out Fighter man, out Fighter foe);
            man.Player = true;
            var orders = new ControlOrders();
            ControlPlay play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai).Fresh();
            Balance.Fall(world, man, "knocked down");
            bool knelt = false, off = false;
            for (int i = 0; i < 150 && man.State == "down" && !off; i++)
                Engine.Sim.Advance(world, 0.02, (w, dt) =>
                {
                    man.Stamina = fresh ? 1 : 0.1;
                    foe.Stamina = fresh ? 0.1 : 1;
                    Hacs.Sim.AI.Think.ThinkAll(Ai, w, dt, new OrderedSet<double> { 0, 2 });
                    if (foe.Finisher != null && foe.Finisher.Phase != "approach") { knelt = true; orders.StepOut = true; }
                    ControlFns.DirectFighter(play, w, man, orders, dt);
                    off |= knelt && foe.State == "down";
                });
            Assert.That(knelt, Is.True, "he kneels on him");
            Assert.That(off, Is.EqualTo(fresh));
        }

        /// <summary>A man going down on one already getting up, his hands on the floor, does not let him go: he was given up as "up" the moment he stirred.</summary>
        [Test]
        public void HisHandsStillOnTheFloorHeIsNotUpYet()
        {
            World world = Two("samurai", null, 1.2, out Fighter man, out Fighter foe);
            Balance.Fall(world, man, "knocked down");
            bool stirred = false;
            for (int i = 0; i < 400 && man.State != "out"; i++)
                Engine.Sim.Advance(world, 0.02, (w, dt) =>
                {
                    man.Stamina = 0.1;
                    foe.Stamina = 1;
                    Hacs.Sim.AI.Think.ThinkAll(Ai, w, dt, new OrderedSet<double> { 0, 2 });
                    if (!stirred && foe.Finisher != null) { man.DownTimer = 0; stirred = true; }
                });
            Assert.That(stirred, Is.True);
            Assert.That(man.State, Is.EqualTo("out"), "borne down again and finished");
            Assert.That(world.Events.Any(e => e.Kind == "finisherAborted"), Is.False, "never let go");
        }
    }
}
