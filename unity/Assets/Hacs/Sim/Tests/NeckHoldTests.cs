using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game.Control;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>A man taken by the neck from behind (Physics/NeckHold.cs): who can cry, who faints of it and when, who tears himself loose, and the dagger.</summary>
    public class NeckHoldTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private sealed class Taken
        {
            public World World;
            public Fighter Me, Him;
            public ControlOrders Orders = new ControlOrders();
            public ControlPlay K = Play.Fresh();
            public double Held = double.NaN, Faint = double.NaN, Loose = double.NaN, Out = double.NaN, Fastest;
            /// <summary>Steps in which he was held and could have cried out.</summary>
            public int Open;

            public void Run(double seconds, Action<Taken> each = null) => Engine.Sim.Advance(World, seconds, (world, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, world, dt, new OrderedSet<double> { 0 });
                bool holds = NeckHold.Holder(Him) == Me;
                if (holds && double.IsNaN(Held)) Held = world.Time;
                if (holds && NeckHold.Felt(Him) && NeckHold.CanCry(Him)) Open++;
                if (!holds && !double.IsNaN(Held) && double.IsNaN(Loose)) Loose = world.Time;
                if (Him.Choked && double.IsNaN(Faint)) Faint = world.Time;
                if (Him.State == "out" && double.IsNaN(Out)) Out = world.Time;
                if (holds && Him.State == "down") Fastest = Math.Max(Fastest, -Him.V[P.Neck * 3 + 1]);
                each?.Invoke(this);
                ControlFns.DirectFighter(K, world, Me, Orders, dt);
            });

            public void Press(string action) => (Orders.Actions ??= new List<string>()).Add(action);
        }

        /// <summary>`me` a step behind (or before) `him`, who stands at his ease and knows of nobody.</summary>
        private static Taken Behind(string me, string him, bool before = false)
        {
            // (Hands empty, whoever he is: "starved" has a fork in his.)
            BodyInputs mine = BodyInputsClone.Of(T.Body.Presets[me]);
            if (me == "starved") mine = BodyInputs.JsWith(mine, ("style", "unskilled"));
            World world = Engine.Sim.CreateWorld(T, new List<WorldEntry>
            {
                new WorldEntry { Inputs = mine, Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[him]), Corner = "blue" },
            }, Content.Given(new WorldOptions { Seed = 1 }));
            var t = new Taken { World = world, Me = world.Fighters[0], Him = world.Fighters[1] };
            t.Him.Driven = true;
            t.Him.GoTo = new double[] { 50, 0, 0 };
            Fighters.PlaceOnFloor(t.Him, 0, 0, 0, 0);
            Fighters.PlaceOnFloor(t.Me, before ? 1 : -1, 0, 0, before ? Math.PI : 0);
            return t;
        }

        private static Taken Held(string me, string him)
        {
            Taken t = Behind(me, him);
            t.Run(0.2);
            Assert.That(ControlFns.ContextAction(t.K, t.World, t.Me), Is.EqualTo("clinch"), me + " behind " + him + " is offered it");
            t.Press("clinch");
            t.Run(1.5);
            TestContext.Out.WriteLine(me + " on " + him + ": " + (t.Me.Clinch?.Neck == null ? "no hold" : "set " + t.Me.Clinch.Neck.Set.ToString("0.00") + ", hands " + t.Me.Clinch.Neck.Hands + ", pulls " + NeckHold.Pull(t.World, t.Me, t.Him).ToString("0") + " against " + NeckHold.Struggle(t.World, t.Him).ToString("0")));
            Assert.That(t.Held, Is.Not.NaN, me + " has " + him);
            return t;
        }

        [Test]
        public void HeldByABareNeckHeCannotCryAndFaintsInAboutTenSecondsAndIsLetDownNotDropped()
        {
            Taken t = Held("heavy", "light");
            t.Run(28);
            TestContext.Out.WriteLine("faint after " + (t.Faint - t.Held).ToString("0.0") + " s, out after " + (t.Out - t.Held).ToString("0.0") + " s, went down at " + t.Fastest.ToString("0.00") + " m/s");
            Assert.That(t.Open, Is.Zero, "no step of it in which he could cry");
            Assert.That(t.Faint - t.Held, Is.InRange(6.0, 14.0));
            Assert.That(t.Out - t.Faint, Is.InRange(5.0, 20.0), "held on, he does not come to himself");
            Assert.That(t.Fastest, Is.LessThan(1.5), "let down");
        }

        [Test]
        public void LetGoInHisFaintHeWakesAndHasHisVoice()
        {
            Taken t = Held("heavy", "light");
            t.Run(20, s => { if (s.Him.Choked && s.Me.Clinch != null) s.Press("disengage"); });
            Assert.That(t.Faint, Is.Not.NaN);
            Assert.That(t.Him.State, Is.Not.EqualTo("out"));
            Assert.That(NeckHold.CanCry(t.Him) && t.Him.BrainBlood == 1, Is.True);
        }

        [Test]
        public void AGorgetKeepsTheArmOffHisThroat()
        {
            Assert.That(NeckHold.Hard(T, Behind("heavy", "light").Him), Is.Zero);
            Taken t = Behind("heavy", "maximilian");
            TestContext.Out.WriteLine("maximilian's neck " + NeckHold.Hard(T, t.Him) + ", knight's " + NeckHold.Hard(T, Behind("heavy", "knight").Him) + ", samurai's " + NeckHold.Hard(T, Behind("heavy", "samurai").Him));
            Assert.That(NeckHold.Hard(T, t.Him), Is.GreaterThan(0.9));
        }

        [Test]
        public void AWeakManDoesNotHoldAStrongOneWhoThenHasHisVoice()
        {
            Taken t = Held("starved", "heavy");
            t.Run(12);
            Assert.That(t.Loose, Is.Not.NaN, "he tears himself loose");
            Assert.That(t.Faint, Is.NaN);
            Assert.That(NeckHold.CanCry(t.Him), Is.True);
        }

        [Test]
        public void FromBeforeHimThereIsNoSuchHold()
        {
            Taken t = Behind("unskilled", "light", before: true);
            t.Run(0.2);
            Assert.That(NeckHold.Offered(t.World, t.Me), Is.Null);
        }

        [Test]
        public void ADaggerInTheThroatLetsNoCryOutOfHim()
        {
            Taken t = Held("knife", "light");
            t.Run(25, s => { if (s.Me.Clinch?.Neck != null && !s.Him.ThroatOpen) s.Orders.Requests.Add(new ControlRequest { Zone = "head", Strength = "quick", At = s.World.Time }); });
            TestContext.Out.WriteLine("out after " + (t.Out - t.Held).ToString("0.0") + " s");
            Assert.That(t.Him.ThroatOpen, Is.True);
            Assert.That(t.Open, Is.Zero);
            Assert.That(t.Out, Is.Not.NaN);
            Assert.That(NeckHold.CanCry(t.Him), Is.False);
        }

        [Test]
        public void ASaveKeepsTheHoldAndAnOlderOneIsStillRead()
        {
            Taken t = Held("heavy", "light");
            t.Run(3);
            string his = t.Him.Bearing(t.World), mine = t.Me.Bearing(t.World);
            Assert.That(his.Split(' ').Length, Is.EqualTo(30));
            double blood = t.Him.BrainBlood, set = t.Me.Clinch.Neck.Set;
            t = Behind("heavy", "light");
            t.Me.Clinch = new Clinch { Target = t.Him.Id, T = 3, Duration = 0.4 };
            t.Him.Bear(t.World, his);
            t.Me.Bear(t.World, mine);
            Assert.That(NeckHold.Holder(t.Him), Is.SameAs(t.Me));
            Assert.That(t.Him.BrainBlood, Is.EqualTo(blood));
            Assert.That(t.Me.Clinch.Neck.Set, Is.EqualTo(set));
            t.Me.Bear(t.World, string.Join(" ", mine.Split(' ').Take(20)));
            t.Me.Bear(t.World, string.Join(" ", mine.Split(' ').Take(18)));
        }
    }
}
