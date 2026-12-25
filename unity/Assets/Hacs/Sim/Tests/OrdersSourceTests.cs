using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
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
    /// Slice B5r: the source's tests of a side's orders at 515af919, ported with their cases (the same men, seeds, places, orders and
    /// asserts): test/rally.test.js (the rallying gesture an order brings: the squad's six; the rider's is a custom battle's, B6b's)
    /// and test/finalcharge.test.js's button (the last charge given once, then no order heard).
    /// </summary>
    public class OrdersSourceTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        // ---- rally.test.js ----------------------------------------------------------------------------------------------------------------

        private static double HeightOf(Fighter fighter, int index) => fighter.X[index * 3 + 1];
        /// <summary>How far (m) a hand is over the top of his head (negative: below it).</summary>
        private static double OverHead(Fighter fighter, string side) => HeightOf(fighter, side == "l" ? P.LHand : P.RHand) - (HeightOf(fighter, P.Head) + fighter.Radius[P.Head]);
        private static string WeaponHand(Fighter fighter) => fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon.Main : "r";
        private static CfgWorldRally RallySpec(World world) => world.Tables.Config.World.Rally;

        /// <summary>
        /// Four men of `preset` against four heavyweights, the first red man the one who gives the orders, the sides well apart; in Battle Mode
        /// unless `battleMode` is false. (No standards; each side's first man its commander, as armGenerals would make him.)
        /// </summary>
        private static (World World, Fighter General) Squad(string preset, double seed = 3, bool battleMode = true)
        {
            var entries = new List<WorldEntry>();
            for (int i = 0; i < 4; i++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[preset]), Corner = "red" });
            for (int i = 0; i < 4; i++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["heavy"]), Corner = "blue" });
            World world = Engine.Sim.CreateWorld(T, entries, WorldContent.Load(T).Given(new WorldOptions
            {
                Seed = Js.ToUint32(seed),
                Arena = new Arena { HalfX = 40, HalfZ = 40 },
                Rules = new Rules { NoStandards = true },
            }));
            world.BattleMode = battleMode;
            if (battleMode) world.Commanders = new OrderedMap<string, double?>(jsObjectKeys: true) { ["red"] = world.Fighters[0].Id, ["blue"] = world.Fighters[4].Id };
            for (int index = 0; index < world.Fighters.Count; index++)
            {
                Fighter fighter = world.Fighters[index];
                Engine.Sim.PlaceFighter(fighter, fighter.Corner == "red" ? -14 : 14, (index % 4) * 2 - 3);
            }
            Engine.Sim.Advance(world, 0.5);
            return (world, world.Fighters[0]);
        }

        private static Command Give(World world, Fighter by, string kind) => CommandFns.GiveOrder(Ai, world, by, kind);

        [Test]
        public void AnOrderGivenTheWeaponHandUpOverHisHeadWithin04SBackDownBelowItBy16S()
        {
            (World world, Fighter general) = Squad("maceShield");
            Assert.That(general.Shield != null && general.Weapon.Spec.Hands == "one", "a mace in one hand, a shield on the other arm");
            string side = WeaponHand(general);
            Assert.That(OverHead(general, side) < 0, "at his guard the hand is below his head");
            Assert.That(Give(world, general, "hold"), Is.Not.Null);
            Assert.That(general.Rally != null && general.Rally.Until == world.Time + RallySpec(world).Seconds, "the gesture set on him for its time");
            Engine.Sim.Advance(world, 0.4);
            double rising = OverHead(general, side);
            Assert.That(rising > 0, "up over his head by 0.4 s (" + rising + " m)");
            Assert.That(OverHead(general, "l") < 0, "the shield hand below his head");
            Engine.Sim.Advance(world, 1.2);
            double after = OverHead(general, side);
            Assert.That(after < 0, "back below his head by 1.6 s (" + after + " m)");
            Assert.That(general.Rally, Is.Null, "the gesture over");
        }

        [Test]
        public void OutsideBattleModeTheOrderIsGivenButNoGesture()
        {
            (World world, Fighter general) = Squad("maceShield", 3, false);
            World twin = Squad("maceShield", 3, false).World;
            Assert.That(Give(world, general, "hold"), Is.Not.Null, "the order is given");
            Assert.That(general.Rally, Is.Null, "no gesture set on him");
            for (double t = 0; t < 1; t += 0.1)
            {
                Engine.Sim.Advance(world, 0.1);
                Engine.Sim.Advance(twin, 0.1);
            }
            foreach (int index in new[] { P.RHand, P.LHand })
                Assert.That(HeightOf(general, index), Is.EqualTo(HeightOf(twin.Fighters[0], index)), "his hands as a man given no order");
        }

        [Test]
        public void ATwoHandedWeaponGoesUpInBothHandsHoldFireAndFreeRaiseItToo()
        {
            (World world, Fighter general) = Squad("swordSaint");
            // (standing at ease he may have it in one hand)
            Assert.That(general.Weapon.Spec.Hands, Is.EqualTo("two"));
            CommandFns.GiveFireOrder(Ai, world, general, true);
            Engine.Sim.Advance(world, 0.4);
            foreach (string side in new[] { "l", "r" }) Assert.That(OverHead(general, side) > 0, side + " hand over his head (" + OverHead(general, side) + " m)");
            Engine.Sim.Advance(world, 1.2);
            foreach (string side in new[] { "l", "r" }) Assert.That(OverHead(general, side) < 0, side + " hand down again");
            // Free takes the order back, and is an order given all the same.
            Give(world, general, "free");
            Assert.That(general.Rally, Is.Not.Null);
        }

        [Test]
        public void NoGestureForAnOrderRefusedNorWhileHeIsMidBlow()
        {
            (World world, Fighter general) = Squad("maceShield");
            // A side with no places of its own drawn up cannot be told to form.
            Assert.That(Give(world, general, "form"), Is.Null);
            Assert.That(general.Rally, Is.Null);
            // The same blow thrown in two worlds alike, one with an order given as it begins: his body goes the same way through it.
            World twin = Squad("maceShield").World;
            // (At the empty air before him: nobody near enough to be struck.)
            foreach (World current in new[] { world, twin })
                Assert.That(IntentFns.ThrowPunch(current, current.Fighters[0], "maceSide", "body", at: new[] { general.Root[0] + 1, 1.2, general.Root[1] }), Is.True);
            Assert.That(general.Punch, Is.Not.Null, "striking");
            Give(world, general, "hold");
            Assert.That(general.Rally, Is.Not.Null, "the order is given");
            Fighter other = twin.Fighters[0];
            for (double t = 0; general.Punch != null && t < 2; t += 0.05)
            {
                Engine.Sim.Advance(world, 0.05);
                Engine.Sim.Advance(twin, 0.05);
                if (general.Punch != null)
                    foreach (int index in new[] { P.RHand, P.LHand, P.Head })
                        Assert.That(HeightOf(general, index), Is.EqualTo(HeightOf(other, index)), "no gesture through the blow");
            }
        }

        [Test]
        public void OrdersHalfASecondApartTheHandStaysUpBetweenThemAndComesDownASecondAfterTheLast()
        {
            (World world, Fighter general) = Squad("maceShield");
            string side = WeaponHand(general);
            Give(world, general, "hold");
            Engine.Sim.Advance(world, 0.5);
            Assert.That(OverHead(general, side) > 0, "up by the time the second is given");
            Give(world, general, "charge");
            Assert.That(general.Rally.Until, Is.EqualTo(world.Time + RallySpec(world).Seconds), "lengthened, not begun again");
            double lowest = double.PositiveInfinity;
            while (world.Time < general.Rally.Until - RallySpec(world).Fall)
            {
                Engine.Sim.Advance(world, 0.05);
                lowest = Math.Min(lowest, OverHead(general, side));
            }
            Assert.That(lowest > 0, "never below his head between the orders (" + lowest + " m)");
            Engine.Sim.Advance(world, RallySpec(world).Fall + 0.9);
            Assert.That(OverHead(general, side) < 0, "down again");
        }

        [Test]
        public void AnOrderGivenWhileTheHandIsComingDownEasesItUpAgainFromWhereItHasGotTo()
        {
            (World world, Fighter general) = Squad("maceShield");
            Give(world, general, "hold");
            Engine.Sim.Advance(world, 0.9);
            RallyState falling = general.Rally;
            Assert.That(falling != null && falling.Until - world.Time < RallySpec(world).Fall, "in its fall");
            double lifted = (falling.Until - world.Time) / RallySpec(world).Fall;
            Give(world, general, "charge");
            // (Its share now is where it was a moment ago, not zero: the rise is entered part-way.)
            double share = (world.Time - general.Rally.Since) / RallySpec(world).Rise;
            Assert.That(Math.Abs(share - lifted) < 1e-9 && share > 0, "restarted at " + share + " of the rise");
            Assert.That(general.Rally.Until, Is.EqualTo(world.Time + RallySpec(world).Seconds));
        }

        // ---- finalcharge.test.js: the button ----------------------------------------------------------------------------------------------

        /// <summary>
        /// finalcharge.test.js kit(kind): a plain man of that outfit with a spear (normaliseInputs). Its `weightKg: 64` is a key nothing in the
        /// sim reads (src/ reads weightKg only in cast.js, peoples.js, scenarios.js and main.js, as a maker's argument) and the C#
        /// BodyInputs has no field for it, so it is left out here.
        /// </summary>
        private static BodyInputs Kit(string kind) => Bodies.NormaliseInputs(T, BodyInputs.Read(Data.ParseJson(
            "{\"name\":\"x\",\"sex\":\"male\",\"heightCm\":168,\"age\":28,\"style\":\"spear\",\"outfit\":{\"kind\":\"" + kind + "\",\"design\":0}}", "kit"), new TableLinks()));

        /// <summary>finalcharge.test.js battle(): `red` men of one kit against `blue` of another, in two lines `gap` m apart.</summary>
        private static World Battle(string red = "ashigaru", string blue = "mingGarrison", int men = 6, double gap = 6)
        {
            var entries = new List<WorldEntry>();
            for (int i = 0; i < men; i++) entries.Add(new WorldEntry { Inputs = Kit(red), Corner = "red" });
            for (int i = 0; i < men; i++) entries.Add(new WorldEntry { Inputs = Kit(blue), Corner = "blue" });
            World world = Engine.Sim.CreateWorld(T, entries, WorldContent.Load(T).Given(new WorldOptions { Seed = 3, Arena = new Arena { HalfX = 30, HalfZ = 20 } }));
            foreach (string corner in new[] { "red", "blue" })
            {
                int index = 0;
                foreach (Fighter fighter in world.Fighters)
                    if (fighter.Corner == corner) Engine.Sim.PlaceFighter(fighter, corner == "red" ? -gap / 2 : gap / 2, index++ * 1.2 - 3);
            }
            return world;
        }

        [Test]
        public void TheButtonTheCommanderOrdersTheLastChargeOnceNoOrderAfterItIsHeard()
        {
            World world = Battle(red: "mingGarrison", men: 6);
            Fighter general = world.Fighters.Find(fighter => fighter.Corner == "red");
            general.Player = true;
            general.JsSet("player");
            Assert.That(CommandFns.CanFinalCharge(Ai, world, general), Is.True, "any side may");
            ControlPlay k = Play.Fresh();
            var orders = new ControlOrders();
            var made = (FinalCharge)SimStep.ApplyAction(k, world, new SimAction { Kind = "finalCharge", Fighter = (int)general.Id }, orders);
            Assert.That(made.By, Is.EqualTo(JsValue.Of(general.Id)));
            Assert.That(made.Auto, Is.False);
            Assert.That(CommandFns.CanFinalCharge(Ai, world, general), Is.False);
            Assert.That(SimStep.ApplyAction(k, world, new SimAction { Kind = "finalCharge", Fighter = (int)general.Id }, orders), Is.Null, "once a battle");
            Assert.That(Give(world, general, "hold"), Is.Null, "past hearing another order");
            Assert.That(world.Commands["red"].Kind, Is.EqualTo("charge"));
            // Not the enemy's to give for him, nor an ordinary man's in Battle Mode.
            Assert.That(CommandFns.GiveFinalCharge(Ai, world, "blue", general), Is.Null);
        }
    }
}
