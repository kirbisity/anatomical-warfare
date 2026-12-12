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
    /// Slice B1b (D35: player control held to behaviour parity): test/weaponarts.test.js, its cases, assertions and tolerances as they are: the six
    /// played cases. The twelve family cases (each art against its weapon's plain blows) measure through tools/weapon-strikes.js strikeAt, a tool
    /// not ported: they wait on it.
    /// </summary>
    public class WeaponArtsPlayedTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        // (The content's measures createWorld reads, the ported armycost.js kitLevel among them: B-CEN, as B3-T's tests take them.)
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);
        private static ArtsTable Arts => Play.Arts;

        private sealed class Bout
        {
            public World World;
            public Fighter Me;
            public Fighter Him;
            public ControlOrders Orders;
            public ControlPlay K;
            public Action<double> Step;
        }

        /// <summary>A contender's inputs (`{ ...PRESETS.contender, style }`: the spread, its style replaced).</summary>
        private static BodyInputs Contender(string style)
        {
            BodyInputs inputs = BodyInputsClone.Of(T.Body.Presets["contender"]);
            inputs.Style = style;
            inputs.SetKey("style");
            return inputs;
        }

        /// <summary>The player (red, `style`) and a man before him `distance` m off, settled; the orders drive red, nobody thinks for blue.</summary>
        private static Bout BoutOf(string style, double distance = 1.5)
        {
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = Contender(style), Corner = "red" }, new WorldEntry { Inputs = Contender("boxing"), Corner = "blue" } };
            // (armycost.js kitLevel is the content's and not ported: each side here is one man, so sidegeneral.js picks him whatever his level.)
            World world = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
            Fighter me = world.Fighters[0];
            Fighter him = world.Fighters[1];
            Engine.Sim.PlaceFighter(me, -distance / 2, 0);
            Engine.Sim.PlaceFighter(him, distance / 2, 0);
            var orders = new ControlOrders();
            ControlPlay k = Play.Fresh();
            var bout = new Bout { World = world, Me = me, Him = him, Orders = orders, K = k };
            bout.Step = seconds => Engine.Sim.Advance(world, seconds, (current, dt) => ControlFns.DirectFighter(k, current, me, orders, dt));
            bout.Step(0.5);
            return bout;
        }

        [Test]
        public void NoneBelowTheAdrenalineItWantsOfferedAndMadeAboveIt()
        {
            Bout b = BoutOf("katana");
            World world = b.World;
            Fighter me = b.Me;
            Assert.That(WeaponArtsFns.ArtOf(T, me), Is.EqualTo("artIai"));
            me.Adrenaline = Arts.Ready - 0.1;
            Assert.That(WeaponArtsFns.ArtReady(Arts, T, me), Is.EqualTo(false));
            Assert.That(WeaponArtsFns.ArtPrimed(Arts, T, me), Is.EqualTo(false), "its button not shown");
            Assert.That(WeaponArtsFns.StartArt(Arts, Ai, world, me), Is.EqualTo(false));
            Assert.That(me.Punch, Is.Null);

            me.Adrenaline = Arts.Ready + 0.15;
            Assert.That(WeaponArtsFns.ArtReady(Arts, T, me), Is.EqualTo(true));
            Assert.That(ControlFns.ContextAction(b.K, world, me), Is.Not.EqualTo("art"), "never on the special button: the art has its own");
            double stamina = me.Stamina;
            double adrenaline = me.Adrenaline ?? double.NaN;
            // Pressed (its own button, or P): carried out with the orders.
            b.Orders.Actions = new List<string> { "art" };
            b.Step(1.0 / 60);
            Assert.That(me.Punch?.TypeValue, Is.EqualTo("artIai"));
            Assert.That(world.Events.Any(e => e.Kind == "art" && e.Attacker == me.Id), Is.True);
            // No stamina (the surge pays for it), and the surge spent.
            Assert.That(me.Stamina >= stamina - 1e-6, Is.True, "stamina " + stamina + " → " + me.Stamina);
            Assert.That(me.Adrenaline < adrenaline - Arts.Spend + 0.01, Is.True, "adrenaline " + adrenaline + " → " + me.Adrenaline);
            Assert.That(WeaponArtsFns.ArtReady(Arts, T, me), Is.EqualTo(false), "not again at once");
            Assert.That(me.ArtCharged, Is.EqualTo(false), "the charge spent");
            Assert.That(WeaponArtsFns.ArtPrimed(Arts, T, me), Is.EqualTo(false), "its button gone once made");
        }

        [Test]
        public void OnceChargedTheArtStaysUntilItIsUsedHoweverHisBloodFallsAndWhoeverIsNear()
        {
            Bout b = BoutOf("katana", 1.5);
            World world = b.World;
            Fighter me = b.Me;
            me.Adrenaline = Arts.Ready + 0.05;
            b.Step(1.0 / 60);
            Assert.That(me.ArtCharged, Is.EqualTo(true), "charged at his blood's height");
            // His man gone and his blood cooled far below the mark: still charged, still offered.
            b.Him.State = "out";
            for (int second = 0; second < 20; second += 1) WeaponArtsFns.FeelAdrenaline(Arts, Ai, world, me, 1);
            Assert.That(me.Adrenaline < Arts.Ready - 0.1, Is.True, "cooled: " + me.Adrenaline);
            Assert.That(WeaponArtsFns.ArtPrimed(Arts, T, me), Is.EqualTo(true), "its button still shown");
            Assert.That(WeaponArtsFns.ArtReady(Arts, T, me), Is.EqualTo(true), "and it can be made");
            // Made with nobody near: into the air, the charge spent.
            b.Orders.Actions = new List<string> { "art" };
            b.Step(1.0 / 60);
            Assert.That(me.Punch?.TypeValue, Is.EqualTo("artIai"), "made into the air");
            SimEvent made = world.Events.LastOrDefault(e => e.Kind == "art");
            Assert.That(made?.Attacker, Is.EqualTo((double?)me.Id));
            Assert.That(made.Defender, Is.Null, "at nobody");
            Assert.That(me.ArtCharged, Is.EqualTo(false));
            Assert.That(WeaponArtsFns.ArtPrimed(Arts, T, me), Is.EqualTo(false));
        }

        [Test]
        public void AManOutOfReachDoesNotStopItItIsMadeTowardHim()
        {
            Bout b = BoutOf("naginata", 6);
            Fighter me = b.Me;
            me.Adrenaline = 0.9;
            b.Step(1.0 / 60);
            Assert.That(WeaponArtsFns.ArtPrimed(Arts, T, me), Is.EqualTo(true));
            b.Orders.Actions = new List<string> { "art" };
            b.Step(1.0 / 60);
            Assert.That(me.Punch?.TypeValue, Is.EqualTo("artWheel"));
            Assert.That(me.ArtCharged, Is.EqualTo(false));
        }

        [Test]
        public void WindedItIsMadeAllTheSamePressedWhileBusyItIsMadeWhenHeIsFree()
        {
            Bout near = BoutOf("naginata", 2);
            near.Me.Adrenaline = 0.9;
            near.Step(1.0 / 60);
            near.Me.Stamina = 0.01;
            Assert.That(WeaponArtsFns.ArtReady(Arts, T, near.Me), Is.EqualTo(true), "no stamina asked");
            near.Orders.Actions = new List<string> { "art" };
            near.Step(1.0 / 60);
            Assert.That(near.Me.Punch?.TypeValue, Is.EqualTo("artWheel"));

            // A plain cut in flight near its end, then the art pressed: kept asked a moment (ARTS.askedFor) and made once he is free.
            // (Out of reach: a cut that lands may stop in him and hold the blade, physics/lodge.js, and then he is busy with that.)
            Bout busy = BoutOf("katana", 3);
            busy.Me.Adrenaline = 0.9;
            busy.Step(1.0 / 60);
            string plain = null;
            foreach (KeyValuePair<string, double> entry in T.Moves.Styles["katana"].Attacks) // js-find
                if (T.Moves.All[entry.Key].Path == "blade" && T.Moves.All[entry.Key].Mode == "swing")
                {
                    plain = entry.Key;
                    break;
                }
            Assert.That(IntentFns.ThrowPunch(busy.World, busy.Me, plain, T.Moves.All[plain].Zones[0]), Is.True, "a plain cut thrown");
            while (busy.Me.Punch != null && busy.Me.Punch.T < (T.Moves.All[plain].Duration ?? double.NaN) - Arts.AskedFor * 0.5) busy.Step(1.0 / 60);
            Assert.That(WeaponArtsFns.ArtBlocked(Arts, T, busy.Me), Is.EqualTo("busy"));
            busy.Orders.Actions = new List<string> { "art" };
            bool madeIt = false;
            for (int frame = 0; frame < 40 && !madeIt; frame += 1)
            {
                busy.Step(1.0 / 60);
                madeIt = busy.Me.Punch?.TypeValue == "artIai";
            }
            Assert.That(madeIt, Is.True, "made the moment the cut was done");
        }

        [Test]
        public void NoGunAndNoBowHasAnArt()
        {
            TableMap<WeaponSpec> weapons = T.Weapons.Weapons;
            for (int i = 0; i < weapons.Count; i++)
            {
                WeaponSpec spec = weapons.ValueAt(i);
                if (spec.Shot != null || spec.Bow == true || spec.Ranged == true) Assert.That(spec.Art, Is.Null, weapons.KeyAt(i));
            }
            foreach (string style in new[] { "handgun", "matchlock", "rifle", "shotgun", "crossbow", "yumi", "bow" }) // js-for-of
            {
                Fighter me = BoutOf(style, 4).Me;
                me.Adrenaline = 1;
                Assert.That(WeaponArtsFns.ArtOf(T, me), Is.Null, style);
                Assert.That(WeaponArtsFns.ArtReady(Arts, T, me), Is.EqualTo(false), style);
            }
            // Every art a weapon names is a move marked as one.
            for (int i = 0; i < weapons.Count; i++)
            {
                string art = weapons.ValueAt(i).Art;
                if (!string.IsNullOrEmpty(art)) Assert.That(T.Moves.All.TryGetValue(art, out MoveSpec move) ? move.Art : null, Is.EqualTo(true), art);
            }
        }

        [Test]
        public void ThePlayersAdrenalineUpWithBlowsLandedAndTakenAndWithDangerNearFadingAfter()
        {
            Bout b = BoutOf("katana", 1.5);
            World world = b.World;
            Fighter me = b.Me;
            Fighter him = b.Him;
            me.Adrenaline = 0;
            WeaponArtsFns.FeelAdrenaline(Arts, Ai, world, me, 1);
            double keyed = me.Adrenaline ?? double.NaN;
            Assert.That(keyed > 0, Is.True, "a man before him keys him up");
            Assert.That(keyed < Arts.Ready, Is.True, "danger alone never makes an art");
            for (int blow = 0; blow < 3; blow += 1)
            {
                Push(world, new SimEvent { Time = world.Time, Kind = "landed", Attacker = me.Id, Defender = him.Id, Energy = 150, Effects = new List<string>() }, "time", "kind", "attacker", "defender", "energy", "effects");
                Push(world, new SimEvent { Time = world.Time, Kind = "landed", Attacker = him.Id, Defender = me.Id, Energy = 60, Effects = new List<string>() }, "time", "kind", "attacker", "defender", "energy", "effects");
            }
            WeaponArtsFns.FeelAdrenaline(Arts, Ai, world, me, 1.0 / 60);
            Assert.That(me.Adrenaline > keyed + 0.2, Is.True, "three exchanges: " + keyed + " → " + me.Adrenaline);
            Push(world, new SimEvent { Time = world.Time, Kind = "killed", Fighter = him.Id, Attacker = me.Id, Effects = new List<string>() }, "time", "kind", "fighter", "attacker", "effects");
            WeaponArtsFns.FeelAdrenaline(Arts, Ai, world, me, 1.0 / 60);
            Assert.That(me.Adrenaline >= Arts.Ready, Is.True, "and a kill: " + me.Adrenaline);
            // With nobody near it fades.
            him.State = "out";
            double high = me.Adrenaline ?? double.NaN;
            for (int second = 0; second < 30; second += 1) WeaponArtsFns.FeelAdrenaline(Arts, Ai, world, me, 1);
            Assert.That(me.Adrenaline < high * 0.7, Is.True, "faded: " + high + " → " + me.Adrenaline);
        }

        private static void Push(World world, SimEvent e, params string[] keys)
        {
            e.JsKeysFrom(keys);
            world.Events.Add(e);
        }
    }
}
