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
    /// Slice B5t: the source's own tests of the mounted player's charge (control.js chargeOrder, autoCharge, a charge ended, chargeAt; riding.js
    /// saddleBlowAt, closeIn, closeOnHim, chargeAt, blowInPassing), their men, seeds, steps, assertions and bounds as they are: test/ridelock.test.js
    /// :154 and :246, test/ridereach.test.js's charge cases (:107 to :350). All 33 cases of ridelock, ridereach and chargefeel pass in the JS at
    /// 515af919 (node --test, scratchpad b5t/js1.log), so none is Ignored for the source. test/chargefeel.test.js (the charge's feel on the screen)
    /// is the page's. D47: each case's claim at the source's bounds; the C#'s steps are its own.
    /// </summary>
    public class RiderChargeSourceTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private static Arena Field80() => new Arena { HalfX = 80, HalfZ = 80 };
        private static Arena Field30() => new Arena { HalfX = 30, HalfZ = 20 };

        private static BodyInputs Preset(string key) => BodyInputsClone.Of(T.Body.Presets[key]);

        private static BodyInputs Mounted(BodyInputs inputs)
        {
            // (`{ ...inputs, mounted: true }`: the key set, as the source's spread sets it.)
            return BodyInputs.JsWith(inputs, ("mounted", true));
        }

        private static World Made(IEnumerable<(BodyInputs Inputs, string Corner)> sides, uint seed, Arena arena = null)
        {
            var entries = sides.Select(side => new WorldEntry { Inputs = side.Inputs, Corner = side.Corner }).ToList();
            // (armycost.js kitLevel is the content's: each side here is a man or two, whom sidegeneral.js picks whatever their level.)
            return Engine.Sim.CreateWorld(T, entries, Hacs.Content.WorldContent.Load(T).Given(new WorldOptions { Seed = seed, Arena = arena }));
        }

        private static double[] Pelvis(Fighter f) => Fighters.Point(f.X, P.Pelvis);

        private static string F1(double x) => Js.ToFixed(x, 1);

        private static OrderedSet<double> Thinking(params Fighter[] men)
        {
            var set = new OrderedSet<double>();
            foreach (Fighter man in men) set.Add(man.Id); // js-for-of
            return set;
        }

        private static bool Met(World w, Fighter attacker, string kind) => w.Events.Any(e => e.Kind == kind && e.Attacker == attacker.Id);

        private static bool Connected(World w, Fighter attacker) => w.Events.Any(e => (e.Kind == "landed" || e.Kind == "blocked") && e.Attacker == attacker.Id);

        private static ControlRequest Tap(string move, double at, int? target = null) => new ControlRequest { Move = move, Zone = "head", Strength = "quick", At = at, Target = target };

        // ---- test/ridelock.test.js:13 riderFacing -------------------------------------------------------------------------------------------

        /// <summary>A mounted player (`inputs`) at the middle facing +x, and a man on foot `apart` m ahead of him; nobody thinks.</summary>
        private static (World W, Fighter Me, Fighter Man) RiderFacing(BodyInputs inputs, double apart, uint seed = 3)
        {
            World w = Made(new[] { (Mounted(BodyInputsClone.Of(inputs)), "red"), (Preset("knight"), "blue") }, seed, Field80());
            Fighter me = w.Fighters[0], man = w.Fighters[1];
            Hacs.Sim.Physics.Mounted.PlaceMounted(w, me, 0, 0, 0);
            Engine.Sim.PlaceFighter(man, apart, 0);
            Engine.Sim.Advance(w, 0.3);
            return (w, me, man);
        }

        private static double[] ManAt(Fighter man) => new[] { man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] };

        private static double ApartOf(Fighter me, Fighter man) => JsMath.Hypot(ManAt(man)[0] - me.Mount.At[0], ManAt(man)[1] - me.Mount.At[1]);

        [Test]
        public void LockedOnTheStickIdleATapOnHisMan_TheChargeRidesAtHimAsBefore()
        {
            (World w, Fighter me, Fighter man) = RiderFacing(T.Body.Presets["saber"], 20);
            ControlPlay k = Play.Fresh();
            var orders = new ControlOrders { Lock = (int)man.Id };
            orders.Requests.Add(Tap("gladiusCut", w.Time));
            double nearest = double.PositiveInfinity;
            ControlCharge charge = null;
            double end = w.Time + 6;
            while (w.Time < end)
            {
                Engine.Sim.Advance(w, 1.0 / 60, (world, dt) => ControlFns.DirectFighter(k, world, me, orders, dt));
                charge = charge ?? orders.Charge;
                nearest = Js.Min(nearest, ApartOf(me, man));
            }
            Assert.That(charge != null && charge.Reins, Is.True, "a charge with the reins");
            Assert.That(nearest < 3, Is.True, "rode at him: within " + F1(nearest) + " m");
        }

        [Test]
        public void RidingIntoAnEnemyOfHisOwnSteering_ThePlayersBlowIsReadiedForHimAtTheManBeforeHim()
        {
            World w = Made(new[] { (Mounted(Preset("knight")), "red"), (Preset("knight"), "blue") }, 3, Field80());
            Fighter me = w.Fighters[0], man = w.Fighters[1];
            Hacs.Sim.Physics.Mounted.PlaceMounted(w, me, -25, 0, 0);
            Engine.Sim.PlaceFighter(man, 0, 0.8);
            ControlPlay k = Play.Fresh();
            var orders = new ControlOrders();
            ControlAutoCharged readied = null;
            for (double t = 0; t < 6 && readied == null; t += 1.0 / 60)
            {
                Engine.Sim.Advance(w, 1.0 / 60, (world, dt) =>
                {
                    man.Move = 0;
                    man.Cooldown = 1;
                    // The stick full ahead (along +x, the way the horse faces): his own steering, no tap.
                    orders.Stick = new ControlStickInput { Dir = new double[] { 1, 0 }, Amount = 1 };
                    ControlFns.DirectFighter(k, world, me, orders, dt);
                });
                readied = orders.AutoCharged;
            }
            Assert.That(readied != null && readied.Target == man.Id, Is.True, "a blow readied at the man he rode at");
        }

        // ---- test/ridereach.test.js ---------------------------------------------------------------------------------------------------------

        /// <summary>tools/mounted-reach.js riderAndMan: a world of one rider (red) and one man on foot (blue), on a field 30 by 20.</summary>
        private static World RiderAndMan(string riderKey, string manKey, uint seed)
        {
            // (RIDERS.sabre: the saber preset in 'saberShield'; the others are the preset.)
            BodyInputs rider = Preset(riderKey == "sabre" ? "saber" : riderKey);
            if (riderKey == "sabre") rider = BodyInputs.JsWith(rider, ("style", "saberShield"));
            return Made(new[] { (Mounted(rider), "red"), (Preset(manKey), "blue") }, seed, Field30());
        }

        /// <summary>A rider standing his horse, and a man on foot (`manInputs`) standing still `out` m to his right (`ahead` m forward); nobody thinks.</summary>
        private static (World W, Fighter Rider, Fighter Man) BesideHim(BodyInputs riderInputs, double outward, double ahead = 0.3, string manKey = "street")
        {
            World w = Made(new[] { (Mounted(BodyInputsClone.Of(riderInputs)), "red"), (Preset(manKey), "blue") }, 3, Field30());
            Fighter rider = w.Fighters[0], man = w.Fighters[1];
            Horse horse = rider.Mount;
            double[] right = Yaw.Rotate(new double[] { 0, 0, -1 }, horse.Yaw);
            double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, horse.Yaw);
            double[] hips = Pelvis(rider);
            Engine.Sim.PlaceFighter(man, hips[0] + right[0] * outward + forward[0] * ahead, hips[2] + right[2] * outward + forward[2] * ahead);
            Engine.Sim.Advance(w, 0.5);
            return (w, rider, man);
        }

        private sealed class Tapped
        {
            public World W;
            public Fighter Me;
            public Fighter Man;
            public ControlOrders Orders;
            public ControlCharge Charge;
            public double Fastest;
            public bool Hit;
        }

        /// <summary>A tap of the attack (the fight pad's, orders.requests) by a mounted player at his man, the stick left alone, and the charge it orders run through.</summary>
        private static Tapped TapCharge(string riderKey, uint seed, double seconds = 12)
        {
            World w = RiderAndMan(riderKey, "knight", seed);
            Fighter me = w.Fighters[0], man = w.Fighters[1];
            ControlPlay k = Play.Fresh();
            var orders = new ControlOrders();
            orders.Requests.Add(Tap("gladiusCut", 0));
            var result = new Tapped { W = w, Me = me, Man = man, Orders = orders };
            var played = Thinking(me);
            Hacs.Sim.Engine.Think step = (world, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, world, dt, played);
                ControlFns.DirectFighter(k, world, me, orders, dt);
                result.Charge = result.Charge ?? orders.Charge;
                result.Fastest = Js.Max(result.Fastest, Math.Abs(me.Mount?.Speed ?? 0));
            };
            while (w.Time < seconds && orders.Charged == null) Engine.Sim.Advance(w, 1.0 / 60, step);
            // (Ridden straight at him, the player's charge, 2026-11-13: the horse itself may get there first and ride him down.)
            result.Hit = w.Events.Any(e => ((e.Kind == "landed" || e.Kind == "blocked") && e.Attacker == me.Id) || (e.Kind == "trampled" && e.Fighter == man.Id));
            return result;
        }

        [Test]
        public void OnHorsebackATapOfTheAttackAtAManFarOffChargesHim_TheHorseGallopsStraightAtHim_TheBlowMeetsHim_HeRidesThrough_WheelsRoundAndHandsTheReinsBack()
        {
            int hits = 0;
            foreach (uint seed in new uint[] { 1, 2, 3, 4 }) // js-for-of
            {
                Tapped r = TapCharge("sabre", seed);
                Assert.That(r.Charge, Is.Not.Null, "the tap ordered a charge");
                Assert.That(r.Charge.Reins, Is.True, "the stick idle: the charge has the reins");
                Assert.That(r.Fastest > r.Me.Mount.Paces.Canter, Is.True, "the horse went at the gallop (" + F1(r.Fastest) + " m/s)");
                Assert.That(r.Orders.Charge, Is.Null, "over");
                if (r.Man.State == "up")
                {
                    Assert.That(r.Orders.Charged.End, Is.EqualTo("wheeled"), "seed " + seed + ": " + r.Orders.Charged.End);
                    // Facing him, and reined in: the horse's goal is to stand.
                    Horse horse = r.Me.Mount;
                    double[] at = Pelvis(r.Man);
                    double[] to = V3.Normalize(new[] { at[0] - horse.At[0], 0, at[2] - horse.At[1] });
                    Assert.That(V3.Dot(Yaw.Rotate(new double[] { 1, 0, 0 }, horse.Yaw), to) > JsMath.Cos(0.6), Is.True, "seed " + seed + ": facing him");
                    Assert.That(horse.Goal.Speed, Is.EqualTo(0));
                }
                if (r.Hit) hits += 1;
            }
            Assert.That(hits >= 3, Is.True, "the blow met him in " + hits + " of 4 charges");
        }

        [Test]
        public void TheChargeEndsAtOnceWithAnyMovementAskedFor_ANewTapTakesTheManTapped()
        {
            World w = Made(new[] { (Mounted(Preset("saber")), "red"), (Preset("knight"), "blue"), (Preset("yari"), "blue") }, 5, Field30());
            Fighter me = w.Fighters[0], first = w.Fighters[1], second = w.Fighters[2];
            ControlPlay k = Play.Fresh();
            var orders = new ControlOrders();
            var played = Thinking(me);
            void Step(double seconds) => Engine.Sim.Advance(w, seconds, (world, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, world, dt, played);
                ControlFns.DirectFighter(k, world, me, orders, dt);
            });
            orders.Lock = (int)first.Id;
            orders.Requests.Add(Tap("gladiusCut", w.Time));
            Step(0.5);
            Assert.That(orders.Charge?.Target, Is.EqualTo((int)first.Id));
            // Another man tapped (the lock moved to him): the charge is at him now.
            orders.Lock = (int)second.Id;
            orders.Requests.Add(Tap("gladiusCut", w.Time));
            Step(0.3);
            Assert.That(orders.Charge?.Target, Is.EqualTo((int)second.Id));
            // The stick: the reins are his again, and the horse goes the way it points.
            double[] away = Yaw.Rotate(new double[] { -1, 0, 0 }, me.Mount.Yaw);
            orders.Stick = new ControlStickInput { Dir = new[] { away[0], away[2] }, Amount = 1 };
            Step(0.1);
            Assert.That(orders.Charge, Is.Null);
            Assert.That(orders.Charged.End, Is.EqualTo("cancelled"));
            double want = JsMath.Atan2(-away[2], away[0]);
            Assert.That(Math.Abs(JsMath.Atan2(JsMath.Sin(me.Mount.Goal.Heading - want), JsMath.Cos(me.Mount.Goal.Heading - want))) < 0.3, Is.True, "the horse is turned the stick's way");
        }

        [Test]
        public void AKeyPressedOnHorsebackAtAManFarOffChargesHimAsTheTapDoes_AKeyOrTapWithNobodyToChargeOrOnFootStrikesAsBefore()
        {
            World w = RiderAndMan("sabre", "knight", 2);
            Fighter me = w.Fighters[0];
            ControlPlay k = Play.Fresh();
            var orders = new ControlOrders();
            Assert.That(ControlFns.SwingAt(k, w, me, orders, "gladiusCut", "head"), Is.True);
            Assert.That(orders.Charge != null && me.Punch == null, Is.True, "a charge, not a blow into the air");
            World foot = Made(new[] { (Preset("saber"), "red"), (Preset("knight"), "blue") }, 2);
            var footOrders = new ControlOrders();
            Assert.That(ControlFns.SwingAt(k, foot, foot.Fighters[0], footOrders, "gladiusCut", "head"), Is.True);
            Assert.That(foot.Fighters[0].Punch != null && footOrders.Charge == null, Is.True, "on foot: the blow, at once");
        }

        [Test]
        public void SteeringHimself_ATapReadiesTheBlowForThePass_TheReinsStayHisAndTheBladeMeetsTheManAsHeRidesBy()
        {
            int landed = 0;
            int passes = 0;
            foreach (uint seed in new uint[] { 1, 2, 3 }) // js-for-of
            {
                World w = RiderAndMan("sabre", "knight", seed);
                Fighter me = w.Fighters[0], man = w.Fighters[1];
                ControlPlay k = Play.Fresh();
                var orders = new ControlOrders();
                var played = Thinking(me);
                bool tapped = false;
                bool passed = false;
                ControlCharge readied = null;
                while (w.Time < 8 && man.State == "up" && me.Mount != null)
                {
                    Engine.Sim.Advance(w, 1.0 / 60, (world, dt) =>
                    {
                        Hacs.Sim.AI.Think.ThinkAll(Ai, world, dt, played);
                        // Ridden on a line that passes him 1.2 m off, on the weapon side; tapped 8 m out.
                        Horse horse = me.Mount;
                        double[] at = Pelvis(man);
                        double[] to = { at[0] - horse.At[0], at[2] - horse.At[1] };
                        double distance = JsMath.Hypot(to[0], to[1]);
                        // (1.2 m at the reference reach, at his own: body.js REACH_REFERENCE.)
                        double off = 1.2 * me.Body.ReachScale.Value;
                        double[] pass = { at[0] - (to[1] / distance) * off - horse.At[0], at[2] + (to[0] / distance) * off - horse.At[1] };
                        double[] dir = V3.Normalize(new[] { pass[0], 0, pass[1] });
                        orders.Stick = new ControlStickInput { Dir = new[] { dir[0], dir[2] }, Amount = 1 };
                        if (!tapped && distance < 8)
                        {
                            orders.Requests.Add(Tap("gladiusCut", world.Time));
                            tapped = true;
                        }
                        ControlFns.DirectFighter(k, world, me, orders, dt);
                        readied = readied ?? orders.Charge;
                        double[] ahead = Yaw.Rotate(new double[] { 1, 0, 0 }, horse.Yaw);
                        if (tapped && ahead[0] * to[0] + ahead[2] * to[1] < 0) passed = true;
                    });
                    if (passed) break;
                }
                Assert.That(readied != null && readied.Reins == false, Is.True, "readied, the reins his");
                passes += 1;
                if (Connected(w, me)) landed += 1;
            }
            Assert.That(landed >= 2, Is.True, "met him on " + landed + " of " + passes + " passes");
        }

        /// <summary>A rider standing his horse (or a man on foot) with a man of his own beside him, an enemy 10 m off and another `far` m off.</summary>
        private static (World W, Fighter Me, Fighter Mate, Fighter Near, Fighter Distant) RiderAmongMen(double far, bool mounted = true)
        {
            BodyInputs red = BodyInputs.JsWith(Preset("saber"), ("mounted", mounted));
            World w = Made(new[] { (red, "red"), (Preset("saber"), "red"), (Preset("street"), "blue"), (Preset("street"), "blue") }, 4, new Arena { HalfX = 60, HalfZ = 20 });
            Fighter me = w.Fighters[0], mate = w.Fighters[1], near = w.Fighters[2], distant = w.Fighters[3];
            double[] hips = Pelvis(me);
            Engine.Sim.PlaceFighter(mate, hips[0], hips[2] + 1.5);
            Engine.Sim.PlaceFighter(near, hips[0] + 10, hips[2] - 6);
            Engine.Sim.PlaceFighter(distant, hips[0] + far, hips[2] + 4);
            Engine.Sim.Advance(w, 0.3);
            return (w, me, mate, near, distant);
        }

        [Test]
        public void OnHorsebackATapOnAnEnemyFarOff_NotTheNearest_AComradeAtHisStirrup_ChargesHim_TheHorseRidesToHim()
        {
            (World w, Fighter me, _, _, Fighter distant) = RiderAmongMen(34);
            Assert.That(Play.C.Control.ChargeWithin >= 30, Is.True, Play.C.Control.ChargeWithin + " m: a charge's run-up");
            ControlPlay k = Play.Fresh();
            var orders = new ControlOrders();
            orders.Requests.Add(Tap("gladiusCut", w.Time, (int)distant.Id));
            double Apart() => JsMath.Hypot(distant.X[P.Pelvis * 3] - me.Mount.At[0], distant.X[P.Pelvis * 3 + 2] - me.Mount.At[1]);
            double before = Apart();
            int? target = null;
            Engine.Sim.Advance(w, 3, (world, dt) =>
            {
                ControlFns.DirectFighter(k, world, me, orders, dt);
                target = target ?? orders.Charge?.Target;
            });
            Assert.That(target, Is.EqualTo((int)distant.Id), "the charge is at the man tapped");
            Assert.That(Apart() < before - 10, Is.True, "ridden at him: " + F1(before) + " m to " + F1(Apart()) + " m");
            // Out past a charge's run, a tap on him picks nobody (the attack goes as any other).
            var beyond = RiderAmongMen(Play.C.Control.ChargeWithin + 3);
            Assert.That(ControlFns.ChargeTarget(Play.C, beyond.W, beyond.Me, (int)beyond.Distant.Id), Is.Null);
        }

        [Test]
        public void OnHorsebackTheEnemyOwnsTheBlowOutToAChargesRun_BeforeAComradeAtHand_OnFootAsBefore()
        {
            (World w, Fighter me, _, Fighter near, _) = RiderAmongMen(34);
            Assert.That(ControlFns.AttackMark(Play.C, w, me, new ControlOrders(), near), Is.SameAs(near), "the enemy 10 m off, not the man beside him");
            var foot = RiderAmongMen(34, false);
            Assert.That(ControlFns.AttackMark(Play.C, foot.W, foot.Me, new ControlOrders(), foot.Near), Is.SameAs(foot.Mate), "on foot: the man at hand, as before");
            Assert.That(ControlFns.ChargeTarget(Play.C, foot.W, foot.Me, (int)foot.Distant.Id), Is.Null, "and no tap far off");
        }

        [Test]
        public void ATapFromTheSaddleOnAnEnemyFarOffPicksTheOneItLandsOn_NoneOnFoot()
        {
            Assert.Inconclusive("waits on the fight page's lane: src/fightui/target.js fightUiChargePick (the page's tap-to-man pick) is not ported, no lane holds it yet");
        }

        [Test]
        public void FromAHaltedHorseATapAtAManWithinTheLeansReachBesideHimIsABlowAtOnce_NotACharge_TheHorseStays_TheBladeMeetsHim_AndEachTapAgainIsAnother()
        {
            foreach (var (key, move) in new[] { ("saber", "gladiusCut"), ("samurai", "kesagiri") }) // js-for-of
            {
                // On his sword side, a little ahead: a pace out from the horse's barrel, where sitting up the blade falls short; a man in
                // plate, who stays on his feet through the cuts.
                (World w, Fighter rider, Fighter man) = BesideHim(T.Body.Presets[key], 1.4, 0.3, "knight");
                string style = T.Body.Presets[key].Style;
                ControlPlay k = Play.Fresh();
                var orders = new ControlOrders();
                double[] start = { rider.Mount.At[0], rider.Mount.At[1] };
                for (int tap = 0; tap < 3; tap += 1)
                {
                    orders.Requests.Add(Tap(move, w.Time));
                    double thrown = rider.Stats.Thrown;
                    Engine.Sim.Advance(w, 1.0 / 60, (world, dt) => ControlFns.DirectFighter(k, world, rider, orders, dt));
                    // (The first at once; a man the last blow staggered back out of the blade's reach is stepped in to first, not charged:
                    // riding.js closeIn.)
                    if (tap == 0) Assert.That(rider.Stats.Thrown > thrown, Is.True, style + ": tap " + (tap + 1) + " is a blow at once");
                    Assert.That(orders.Charge == null || orders.Charge.Reins == false || orders.Charge.Phase == "close", Is.True, "no charge has the reins");
                    Engine.Sim.Advance(w, 1.2, (world, dt) => ControlFns.DirectFighter(k, world, rider, orders, dt));
                    Assert.That(rider.Stats.Thrown > thrown, Is.True, style + ": tap " + (tap + 1) + " is a blow");
                }
                int met = w.Events.Count(e => (e.Kind == "landed" || e.Kind == "blocked") && e.Attacker == rider.Id && e.Defender == man.Id);
                Assert.That(met >= 2, Is.True, style + ": met him " + met + " of 3");
                Assert.That(rider.Mount, Is.Not.Null, "still in the saddle");
                Assert.That(JsMath.Hypot(rider.Mount.At[0] - start[0], rider.Mount.At[1] - start[1]) < 0.6, Is.True, "the horse stood");
                Assert.That(w.Events.Count(e => e.Kind == "trampled"), Is.EqualTo(0), "nobody ridden down");
            }
        }

        [Test]
        public void ATapAtAManNearButOutOfReachFromAStandingHorseBringsTheHorseRoundAndStepsItIn_NotACharge_ItNeverGallops_GoesAFewMetresAtMost_AndTheBlowMeetsHim_AManFarOffIsChargedAsBefore()
        {
            foreach (double bearing in new[] { 0.6, 1.4, -0.7, 2.3 }) // js-for-of
            {
                // (2.4 m from his hips: past the lean's reach, nearer than a run in which the horse would come up past a mêlée's pace.)
                (World w, Fighter rider, _) = BesideHim(T.Body.Presets["saber"], 2.4 * JsMath.Sin(bearing), 2.4 * JsMath.Cos(bearing), "knight");
                ControlPlay k = Play.Fresh();
                var orders = new ControlOrders();
                orders.Requests.Add(Tap("gladiusCut", w.Time));
                double[] start = { rider.Mount.At[0], rider.Mount.At[1] };
                double fastest = 0;
                string phase = null;
                while (w.Time < 6 && orders.Charged == null)
                {
                    Engine.Sim.Advance(w, 1.0 / 60, (world, dt) => ControlFns.DirectFighter(k, world, rider, orders, dt));
                    phase = phase ?? orders.Charge?.Phase;
                    fastest = Js.Max(fastest, Math.Abs(rider.Mount.Speed));
                }
                Assert.That(phase, Is.EqualTo("close"), "bearing " + bearing + ": come at as in a mêlée");
                Assert.That(fastest < 3, Is.True, "bearing " + bearing + ": at a walk (" + F1(fastest) + " m/s)");
                Assert.That(JsMath.Hypot(rider.Mount.At[0] - start[0], rider.Mount.At[1] - start[1]) < 3, Is.True, "bearing " + bearing + ": a step or two");
                Assert.That(orders.Charged?.End, Is.EqualTo("beside"), "bearing " + bearing + ": " + orders.Charged?.End);
            }
            // (From 24 bearings round: 10 of them when this was written, 11 before armour slowed a man's turning. Four bearings alone, as the source has it, said 3 or 2 by chance.)
            int met = 0;
            for (int i = 0; i < 24; i++)
            {
                double bearing = (i < 12 ? -2.6 : 0.4) + 0.2 * (i % 12);
                (World w, Fighter rider, _) = BesideHim(T.Body.Presets["saber"], 2.4 * JsMath.Sin(bearing), 2.4 * JsMath.Cos(bearing), "knight");
                ControlPlay k = Play.Fresh();
                var orders = new ControlOrders();
                orders.Requests.Add(Tap("gladiusCut", w.Time));
                while (w.Time < 6 && orders.Charged == null) Engine.Sim.Advance(w, 1.0 / 60, (world, dt) => ControlFns.DirectFighter(k, world, rider, orders, dt));
                if (Connected(w, rider)) met += 1;
            }
            Assert.That(met, Is.GreaterThanOrEqualTo(6), "met him from " + met + " of 24 bearings");
            // Far off: the charge.
            (World farW, Fighter farRider, _) = BesideHim(T.Body.Presets["saber"], 2, 12, "knight");
            ControlPlay farK = Play.Fresh();
            var farOrders = new ControlOrders();
            farOrders.Requests.Add(Tap("gladiusCut", farW.Time));
            Engine.Sim.Advance(farW, 1.0 / 60, (world, dt) => ControlFns.DirectFighter(farK, world, farRider, farOrders, dt));
            Assert.That(farOrders.Charge?.Phase, Is.EqualTo("charge"));
        }

        [Test]
        public void TheMeleeRule_NearAndSlowIsAMelee_GallopingPastTheSameManOrFarOffIsACharge()
        {
            (World w, Fighter rider, Fighter man) = BesideHim(T.Body.Presets["saber"], 2.4, 0.3, "knight");
            ControlPlay k = Play.Fresh();
            Assert.That(ControlFns.CloseIn(k, w, rider, man, "gladiusCut"), Is.True);
            rider.Mount.Speed = 9;
            rider.Mount.Velocity = Yaw.Rotate(new double[] { 9, 0, 0 }, rider.Mount.Yaw);
            Assert.That(ControlFns.CloseIn(k, w, rider, man, "gladiusCut"), Is.False, "at the gallop he is inside the horse's turn: ridden past and wheeled");
            var far = BesideHim(T.Body.Presets["saber"], 0, 9, "knight");
            Assert.That(ControlFns.CloseIn(k, far.W, far.Rider, far.Man, "gladiusCut"), Is.False);
        }

        [Test]
        public void AManPressedAgainstTheHorsesFlankIsCutAtWithAShortCutDrawnInTowardHim_TheSabreMeetsHimWhereTheWideCutWentOverHim()
        {
            int landed = 0;
            foreach (double outward in new[] { 0.5, 0.65 }) // js-for-of
                foreach (double ahead in new[] { 0.35, 0.0 }) // js-for-of
                    foreach (uint seed in new uint[] { 1, 2, 3 }) // js-for-of
                    {
                        World w = RiderAndMan("sabre", "yari", seed);
                        Fighter rider = w.Fighters[0], man = w.Fighters[1];
                        Horse horse = rider.Mount;
                        double[] right = Yaw.Rotate(new double[] { 0, 0, -1 }, horse.Yaw);
                        double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, horse.Yaw);
                        Engine.Sim.PlaceFighter(man, horse.At[0] + right[0] * outward + forward[0] * ahead, horse.At[1] + right[2] * outward + forward[2] * ahead);
                        Engine.Sim.Advance(w, 0.3);
                        ControlPlay k = Play.Fresh();
                        var orders = new ControlOrders();
                        orders.Requests.Add(Tap("gladiusCut", w.Time));
                        Engine.Sim.Advance(w, 1.2, (world, dt) => ControlFns.DirectFighter(k, world, rider, orders, dt));
                        if (Met(w, rider, "landed")) landed += 1;
                    }
            // (Drawn in, 2026-11-29: 6 of 12; the wide cut, 1.)
            Assert.That(landed >= 4, Is.True, "landed " + landed + " of 12");
        }
    }
}
