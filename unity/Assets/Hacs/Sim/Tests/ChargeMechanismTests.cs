using System;
using System.Collections.Generic;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B5t, tests of its own (D54: the web is a reference; behaviour is proved by the mechanism): the pieces of the mounted player's charge
    /// the source's cases only see through outcomes. riding.js:1062 `charge.late`, written when a blow readied for the pass is asked for too late
    /// for its moment and is made at once all the same; the key's place in the recorded orders (HostRecording.Charge: after `end`, absent till set).
    /// </summary>
    public class ChargeMechanismTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        [Test]
        public void ABlowAskedForTooLateForItsMomentIsMadeAtOnceAllTheSame_TheChargeEndsLateAndSaysSo()
        {
            int late = 0;
            foreach (double ahead in new[] { 0.1, 0.3, 0.5, 0.7 }) // js-for-of
            {
                var entries = new List<WorldEntry>
                {
                    new WorldEntry { Inputs = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["saber"]), ("mounted", true)), Corner = "red" },
                    new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["knight"]), Corner = "blue" },
                };
                World w = Engine.Sim.CreateWorld(T, entries, Hacs.Content.WorldContent.Load(T).Given(new WorldOptions { Seed = 3, Arena = new Arena { HalfX = 30, HalfZ = 20 } }));
                Fighter rider = w.Fighters[0], man = w.Fighters[1];
                Horse horse = rider.Mount;
                double[] right = Yaw.Rotate(new double[] { 0, 0, -1 }, horse.Yaw);
                double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, horse.Yaw);
                double[] hips = Fighters.Point(rider.X, P.Pelvis);
                // Abreast of the rider on his sword side, a little ahead, the horse at a trot: the man will be abreast before a blow begun now lands.
                Engine.Sim.PlaceFighter(man, hips[0] + right[0] * 1.4 + forward[0] * ahead, hips[2] + right[2] * 1.4 + forward[2] * ahead);
                Engine.Sim.Advance(w, 0.5);
                horse.Speed = 6;
                horse.Velocity = Yaw.Rotate(new double[] { 6, 0, 0 }, horse.Yaw);
                var charge = new ControlCharge { Target = (int)man.Id, Move = "gladiusCut", Zone = "head", Reins = false, Phase = "charge", Struck = false, StruckAt = null, At = w.Time, End = null };
                Assert.That(charge.Late, Is.Null, "the key is absent until chargeAt writes it");
                bool going = true;
                for (int step = 0; step < 600 && going; step++) Engine.Sim.Advance(w, 1.0 / 60, (world, dt) =>
                {
                    // (directFighter's own line before chargeAt: his man for the blow is the charge's target.)
                    rider.Focus = charge.Target;
                    going = ControlFns.ChargeAt(Play, world, rider, charge);
                });
                Assert.That(going, Is.False, "ahead " + ahead + ": over");
                // The end says how it went: 'late' exactly when the blow was made at once all the same.
                Assert.That(charge.End == "late", Is.EqualTo(charge.Late == true), "ahead " + ahead + ": " + charge.End + ", late " + charge.Late);
                if (charge.End == "late") Assert.That(charge.Struck, Is.True);
                if (charge.Late == true) late += 1;
            }
            Assert.That(late, Is.GreaterThan(0), "a blow asked for with the man all but abreast is made at once, and the charge says so");
        }

        [Test]
        public void TheRecordedChargeKeepsItsKeysInOrder_LateAfterEndOnlyOnceWritten()
        {
            var orders = new ControlOrders { Charge = new ControlCharge { Target = 1, Move = "gladiusCut", Zone = "head", Reins = false, Phase = "charge", Struck = true, StruckAt = 2.5, At = 2, End = "late", Late = true } };
            string json = new HostOrders(orders).Json();
            int end = json.IndexOf("\"end\":\"late\"", StringComparison.Ordinal);
            int late = json.IndexOf("\"late\":true", StringComparison.Ordinal);
            Assert.That(end >= 0 && late > end, Is.True, json);
            orders.Charge.Late = null;
            Assert.That(new HostOrders(orders).Json().Contains("\"late\":"), Is.False, "absent where chargeAt never wrote it");
        }

        /// <summary>A rider standing his horse, and a man on foot `ahead` m before him (negative: behind) on his line; the charge's wheel phase asked of it once.</summary>
        private static (bool Going, ControlCharge Charge, Fighter Rider) Wheel(double ahead)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["saber"]), ("mounted", true)), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["knight"]), Corner = "blue" },
            };
            World w = Engine.Sim.CreateWorld(T, entries, Hacs.Content.WorldContent.Load(T).Given(new WorldOptions { Seed = 3, Arena = new Arena { HalfX = 30, HalfZ = 20 } }));
            Fighter rider = w.Fighters[0], man = w.Fighters[1];
            double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, rider.Mount.Yaw);
            double[] hips = Fighters.Point(rider.X, P.Pelvis);
            Engine.Sim.PlaceFighter(man, hips[0] + forward[0] * ahead, hips[2] + forward[2] * ahead);
            Engine.Sim.Advance(w, 0.5);
            var charge = new ControlCharge { Target = (int)man.Id, Move = "gladiusCut", Zone = "head", Reins = true, Phase = "wheel", Struck = true, StruckAt = 0, At = w.Time, End = null };
            bool going = true;
            Engine.Sim.Advance(w, 1.0 / 60, (world, dt) => going = ControlFns.ChargeAt(Play, world, rider, charge));
            return (going, charge, rider);
        }

        [Test]
        public void TheWheelIsOverOnlyOnceHisManIsAheadAgain_ReinedInFacingHim()
        {
            var behind = Wheel(-8);
            Assert.That(behind.Going, Is.True, "his man behind him: still wheeling");
            Assert.That(behind.Charge.End, Is.Null);
            Assert.That(behind.Charge.Phase, Is.EqualTo("wheel"));
            var ahead = Wheel(8);
            Assert.That(ahead.Going, Is.False, "his man dead ahead: wheeled");
            Assert.That(ahead.Charge.End, Is.EqualTo("wheeled"));
            Assert.That(ahead.Rider.Mount.Goal.Speed, Is.EqualTo(0), "reined in to stand");
        }
    }
}
