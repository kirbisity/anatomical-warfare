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
            // Abreast and a little behind the rider on his sword side, the horse standing: no moment for a pass remains.
            Engine.Sim.PlaceFighter(man, hips[0] + right[0] * 1.4 - forward[0] * 0.5, hips[2] + right[2] * 1.4 - forward[2] * 0.5);
            Engine.Sim.Advance(w, 0.5);
            var charge = new ControlCharge { Target = (int)man.Id, Move = "gladiusCut", Zone = "head", Reins = false, Phase = "charge", Struck = false, StruckAt = null, At = w.Time, End = null };
            Assert.That(charge.Late, Is.Null, "the key is absent until chargeAt writes it");
            bool going = true;
            for (int step = 0; step < 180 && going; step++) Engine.Sim.Advance(w, 1.0 / 60, (world, dt) => going = ControlFns.ChargeAt(Play, world, rider, charge));
            Assert.That(going, Is.False, "over");
            Assert.That(charge.Struck, Is.True, "made all the same");
            Assert.That(charge.Late, Is.EqualTo((bool?)true));
            Assert.That(charge.End, Is.EqualTo("late"));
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
            Assert.That(new HostOrders(orders).Json().Contains("\"late\""), Is.False, "absent where chargeAt never wrote it");
        }
    }
}
