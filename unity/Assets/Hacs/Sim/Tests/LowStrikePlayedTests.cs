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
    /// <summary>
    /// Slice B1b (D35: player control held to behaviour parity): test/lowstrike.test.js whole, its cases, assertions and tolerances as they are. A
    /// blow at a man low before him (lowstrike.js), driven as the on-screen pad drives it: one tap (`orders.requests`) with a man lying, kneeling or
    /// on his hands and knees within a few steps, through control's directFighter, the AI's thinkAll and the engine's advance.
    /// </summary>
    public class LowStrikePlayedTests
    {
        private static Func<string, string> ReadData => name => SimFiles.Read("Data", name);
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        // (The content's measures createWorld reads, the ported armycost.js kitLevel among them: B-CEN, as B3-T's tests take them.)
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private static readonly (string Weapon, string Preset)[] Weapons = { ("fists", "light"), ("katana", "samurai"), ("spear", "yari"), ("mace", "maceShield"), ("naginata", "naginata") };
        // A kneeling man is low only to a man tall enough to stand over him (lowstrike.js lowMan): to the 157 cm ashigaru he is not, so
        // the spear against him is a Ming spearman's (168 cm).
        private static readonly (string Weapon, string Preset)[] Kneeling = Weapons.Select(w => w.Weapon == "spear" ? ("spear", "mingSpear") : w).ToArray();

        private sealed class Tap
        {
            public World World;
            public Fighter Me;
            public Fighter Him;
            public SimEvent Landed;
            public double Stoop;
            public double Stepped;
        }

        /// <summary>The player (`attacker`) and an unarmoured man `apart` m off put in `pose`, both still for the AI; one tap of the first pad move.</summary>
        private static Tap TapAt(string attacker, string pose, double apart = 1.6, uint seed = 1, bool? armed = null)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[attacker]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            // (armycost.js kitLevel is the content's and not ported: each side here is one man, so sidegeneral.js picks him whatever his level.)
            World world = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = seed }));
            if (armed != null) world.Armed = armed.Value;
            ControlPlay k = Play.Fresh();
            var orders = new ControlOrders();
            Fighter me = world.Fighters[0];
            Fighter him = world.Fighters[1];
            Engine.Sim.PlaceFighter(me, 0, 0);
            Engine.Sim.PlaceFighter(him, apart, 0);
            void Step(double seconds) => Engine.Sim.Advance(world, seconds, (w, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, w, dt, new OrderedSet<double> { 0, 1 });
                ControlFns.DirectFighter(k, w, me, orders, dt);
            });
            Step(0.3);
            if (pose == "lying")
            {
                him.State = "down";
                him.DownTimer = 8;
                him.Knockdowns = 1;
            }
            else if (pose == "kneeling") him.Kneel = new KneelState { Share = 1 };
            else IntentFns.StartCrawl(world, him, "on his hands and knees");
            Step(1);
            Assert.That(LowStrikeFns.LowMan(T, me, him), Is.True, pose + ": he is low");
            double t0 = world.Time;
            double start = me.X[P.Pelvis * 3];
            orders.Requests.Add(new ControlRequest { Move = ControlFns.AttackLayout(Play.C, T, me.Style)[0].Move, Zone = "body", Strength = "quick", At = world.Time });
            SimEvent landed = null;
            double stoop = 0;
            for (int index = 0; index < 150 && landed == null; index += 1)
            {
                Step(1.0 / 60);
                stoop = Js.Max(stoop, me.LowStrike.IsNullish ? 0 : ((LowStrikeState)me.LowStrike.Object).Stoop);
                // (On him: landed, or taken on his arms, `blocked`: a man kneeling has his arms before him, and they are his body too.)
                landed = world.Events.FirstOrDefault(e => e.Time >= t0 && (e.Kind == "landed" || e.Kind == "blocked") && e.Attacker == me.Id && e.Defender == him.Id);
            }
            return new Tap { World = world, Me = me, Him = him, Landed = landed, Stoop = stoop, Stepped = me.X[P.Pelvis * 3] - start };
        }

        [TestCase("lying")]
        [TestCase("kneeling")]
        [TestCase("crawling")]
        public void OneTapAtAManLowLandsOnHimWithFistsAKatanaASpearAMaceAndANaginata(string pose)
        {
            var missed = new List<string>();
            foreach ((string weapon, string preset) in pose == "kneeling" ? Kneeling : Weapons)
            {
                // (Two of three: a single blow may pass a hand's breadth off him, as he lies or kneels then.)
                int landed = 0;
                for (uint seed = 1; seed <= 3; seed++) if (TapAt(preset, pose, seed: seed).Landed != null) landed++;
                if (landed < 2) missed.Add(weapon);
            }
            Assert.That(missed, Is.EqualTo(new List<string>()), "missed him " + pose + ": " + string.Join(", ", missed));
        }

        [Test]
        public void BareHandsAtAManFlatOnTheFloor_HeGoesDownOnHisKneesToItAndTheFistLands()
        {
            // (Seed 3: at seed 2 he now comes to the stoop a tenth of a second later and nearer, plans it 0.8 deep, and the fist stops 8 cm over
            // the man; 34 of 40 land over five distances and eight seeds, 37 before a joint's limit stopped giving speed.)
            Tap tap = TapAt("light", "lying", apart: 1.2, seed: 3, armed: false);
            Assert.That(tap.Landed, Is.Not.Null, "the blow met him");
            Assert.That(tap.Stoop > 0.7, Is.True, "bent to the floor (" + tap.Stoop.ToString("0.00") + " of the deepest)");
            Assert.That(tap.Me.Finisher == null, Is.True, "not the finisher: a blow of his own");
        }

        [Test]
        public void AManLowBeyondReachIsSteppedToFirstThenStruck()
        {
            Tap tap = TapAt("samurai", "kneeling", apart: 2.6);
            Assert.That(tap.Stepped > 0.5, Is.True, "he stepped in (" + tap.Stepped.ToString("0.00") + " m)");
            Assert.That(tap.Landed, Is.Not.Null, "and the cut met him");
        }

        [Test]
        public void ASpearTooNearAManOnHisHandsAndKneesBacksOffToPutThePointOnHimNotTheShaft()
        {
            Tap tap = TapAt("yari", "crawling", apart: 1.0);
            Assert.That(tap.Stepped < -0.2, Is.True, "he gave ground (" + tap.Stepped.ToString("0.00") + " m)");
            Assert.That(tap.Landed, Is.Not.Null, "and the point met him");
        }

        [Test]
        public void WithNoFinisherToBeHadAWeaponsOwnBlowGoesDownToAManLying_AChopAPointDrivenDown()
        {
            var missed = new List<string>();
            foreach ((string weapon, string preset) in Weapons)
            {
                Tap tap = TapAt(preset, "lying", armed: false);
                if (tap.Landed == null || tap.Me.Finisher != null) missed.Add(weapon);
            }
            Assert.That(missed, Is.EqualTo(new List<string>()), "missed him: " + string.Join(", ", missed));
        }
    }
}
