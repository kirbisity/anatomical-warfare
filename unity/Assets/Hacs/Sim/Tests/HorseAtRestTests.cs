using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>Horsemen of a small custom battle: they set off when there is no line to wait for or when they are told to; and a horse at rest stands on its legs.</summary>
    public class HorseAtRestTests
    {
        private const string Rider = "{\"name\": \"Bayara Guard\", \"sex\": \"male\", \"heightCm\": 176, \"frame\": \"large\", \"age\": 40, \"exercise\": 0.95, \"calories\": 5205, \"style\": \"bayaraLance\", \"skill\": 0.53, \"look\": {\"skinTone\": \"lightTan\", \"hairStyle\": \"queue\", \"hairColor\": \"#120d0a\", \"facialHair\": \"mustache\", \"eyeColor\": \"brown\"}, \"outfit\": {\"kind\": \"bayara\", \"design\": 1}, \"accessories\": [], \"mounted\": true, \"rosterKey\": \"bayara\"}";

        private sealed class Fight
        {
            public LiveHost Host;
            public ControlPlay Play;
            public World World => Host.World;

            public void Run(double seconds)
            {
                for (int i = 0; i < seconds * 60; i++) SimStep.StepSim(Play, World, Host.Host.Command, Host.Host.Orders.Orders, null, Host.Host.Hooks);
            }

            public List<Fighter> Riders => World.Fighters.FindAll(f => f.Corner == "red" && f.Mount != null);
        }

        /// <summary>A custom battle at Pyongyang, watched: so many red riders and red men on foot against three on foot, some 36 m off.</summary>
        private static Fight Start(int riders, int foot)
        {
            var red = new List<string>();
            for (int i = 0; i < riders; i++) red.Add("{\"unit\":\"bayara.horse\",\"at\":[-60," + (i * 7 - 9) + "],\"inputs\":" + Rider + (i == 0 ? ",\"leads\":true}" : "}"));
            for (int i = 0; i < foot; i++) red.Add("{\"unit\":\"ming.elite.guandao\",\"at\":[-54," + (4 * i - 5) + "]}");
            string file = "{\"version\":1,\"map\":\"pyongyang\",\"weather\":\"snow\",\"factions\":{\"red\":\"ming\",\"blue\":\"ming\"},\"allies\":{\"red\":[],\"blue\":[]},\"sides\":{\"red\":{\"men\":["
                + string.Join(",", red) + "],\"formation\":\"hand\"},\"blue\":{\"men\":[{\"unit\":\"ming.elite.guandao\",\"at\":[-24,0],\"leads\":true},{\"unit\":\"ming.elite.guandao\",\"at\":[-24,-9]},"
                + "{\"unit\":\"ming.elite.guandao\",\"at\":[-24,9]}],\"formation\":\"hand\"}},\"lead\":null,\"rolls\":0,\"tier\":0.5,\"budgetScale\":1}";
            var errors = new List<string>();
            var fight = new Fight { Play = BigBattleBench.HostData.Value.Play.Fresh() };
            fight.Host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) => { if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length)); });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"custom\",\"battle\":" + file + "},\"seed\":1,\"playAs\":-1}");
            lock (BigBattleBench.HostData) fight.Host.Receive(LivePackets.Start, start, start.Length);
            Assert.That(errors, Is.Empty, "the start");
            Assert.That(fight.Riders, Has.Count.EqualTo(riders), "the riders are on their horses");
            return fight;
        }

        private static Command Order(Fight fight, string kind)
        {
            double? general = fight.World.Commanders != null && fight.World.Commanders.TryGetValue("red", out double? id) ? id : null;
            Fighter by = general != null ? fight.World.Fighters[(int)general.Value] : fight.Riders[0];
            return CommandFns.GiveOrder(fight.Play.Ai, fight.World, by, kind, new double[] { 1, 0 });
        }

        private static string Paces(Fight fight) => string.Join(", ", fight.Riders.Select(f => f.Mount.Speed.ToString("F1") + (f.Wing?.Held == true ? " held" : "")));

        [Test]
        public void ASideAllOfHorseWaitsForNoLineOfFoot()
        {
            Fight fight = Start(3, 0);
            fight.Run(3);
            Assert.That(fight.Riders.All(f => f.Mount.Speed > 1), Is.True, Paces(fight));
        }

        [Test]
        public void RidersToldToChargeWithAllTheSideAreMovingWithinThreeSeconds()
        {
            Fight fight = Start(3, 3);
            fight.Run(1);
            Assert.That(fight.Riders.All(f => f.Wing?.Held == true && Math.Abs(f.Mount.Speed) < 0.5), Is.True, "before it they wait on the flank for the foot: " + Paces(fight));
            Assert.That(fight.World.Fighters.All(f => f.State == "up"), Is.True, "each man has his own ground to stand on");
            Assert.That(Order(fight, "charge"), Is.Not.Null, "the order is given");
            fight.Run(3);
            Assert.That(fight.Riders.All(f => f.Mount.Speed > 1), Is.True, Paces(fight));
        }

        [Test]
        public void RidersToldToHoldWithAllTheSideStand_TillTheyAreLetGo()
        {
            Fight fight = Start(4, 0);
            Assert.That(Order(fight, "hold"), Is.Not.Null);
            fight.Run(4);
            TestContext.Out.WriteLine("sunk in the snow, standing: " + string.Join(", ", fight.Riders.Select(f => (f.Mount.Sunk ?? 0).ToString("F3") + " (hoof " + f.Mount.Legs["lFore"].Hoof[1].ToString("F3") + ")")) + " m");
            Assert.That(fight.Riders.All(f => Math.Abs(f.Mount.Speed) < 0.5), Is.True, Paces(fight));
            Assert.That(Order(fight, "charge"), Is.Not.Null);
            fight.Run(3);
            Assert.That(fight.Riders.All(f => f.Mount.Speed > 1), Is.True, Paces(fight));
        }

        private static double Bend(HorseLeg leg, Horse horse, bool fore)
        {
            // (The knee off the line from the hoof straight up: how far the lower leg leans, the upper being carried by the shoulder and the hip.)
            double[] lower = V3.Normalize(V3.Sub(leg.Knee, leg.Hoof));
            return Math.Acos(Math.Max(-1, Math.Min(1, lower[1]))) * 180 / Math.PI;
        }

        [Test]
        public void AHorseAtRestStandsOnStraightLegsUnderIt()
        {
            foreach (string preset in new[] { "knight", "steppeBow", "mingBow" }) // js-for-of
            {
                World w = HorseBench.Mounted(null, 0, 0, "bare", preset);
                HorseBench.Ride(w, 1, 0);
                Horse horse = w.Horses[0];
                double[] f = { Math.Cos(horse.Yaw), 0, -Math.Sin(horse.Yaw) };
                foreach (var each in horse.Legs) // js-for-of
                {
                    HorseLeg leg = each.Value;
                    Assert.That(Bend(leg, horse, each.Key.EndsWith("Fore")), Is.LessThan(12), preset + " " + each.Key + ": the lower leg upright");
                    Assert.That(Math.Abs(V3.Dot(V3.Sub(leg.Hoof, leg.Root), f)), Is.LessThan(0.1 * horse.Withers), preset + " " + each.Key + ": the hoof under its joint");
                    Assert.That(leg.Hoof[1], Is.InRange(0, 0.05 * horse.Withers), preset + " " + each.Key + ": on the ground");
                }
            }
        }

        [Test]
        public void AHorseComesToItsStandWithNoLegJumping()
        {
            World w = HorseBench.Mounted(null, -100, 0, "bare");
            Horse horse = w.Horses[0];
            var was = new Dictionary<string, (double[] Knee, double[] Hoof)>();
            double knees = 0, hooves = 0;
            void Look(World x)
            {
                double[] at = { horse.At[0], 0, horse.At[1] };
                foreach (var each in horse.Legs) // js-for-of
                {
                    double[] knee = V3.Sub(each.Value.Knee, at), hoof = V3.Sub(each.Value.Hoof, at);
                    if (was.TryGetValue(each.Key, out var before))
                    {
                        knees = Math.Max(knees, V3.Length(V3.Sub(knee, before.Knee)));
                        hooves = Math.Max(hooves, V3.Length(V3.Sub(hoof, before.Hoof)));
                    }
                    was[each.Key] = (knee, hoof);
                }
            }
            HorseBench.Ride(w, 2, 1.6);
            HorseBench.Ride(w, 3, 1.6, Look);
            double walkingKnees = knees, walkingHooves = hooves;
            knees = hooves = 0;
            HorseBench.Ride(w, 3, 0, Look);
            Assert.That(horse.Speed, Is.EqualTo(0).Within(0.05));
            // The farthest each goes in a sixtieth of a second, against the body. A horse reined in from a walk stops in under half a second, so its feet are brought under it quicker than it walked: by
            // no more than twice. (Before the stand had a pose, the hooves went from mid-stride to it in one step, three times the walk's.)
            string told = $"walking: hooves {walkingHooves:F3}, knees {walkingKnees:F3} m; halting: hooves {hooves:F3}, knees {knees:F3} m";
            TestContext.Out.WriteLine(told);
            Assert.That(hooves, Is.LessThan(2 * walkingHooves), told);
            Assert.That(knees, Is.LessThan(2 * walkingKnees), told);
        }

        [Test]
        public void AHoofOnTheGroundStaysWhereItIs_HoweverSlowTheWalk()
        {
            foreach (double pace in new[] { 0.45, 0.65, 0.85, 1.2 }) // js-for-of
            {
                World w = HorseBench.Mounted(null, -100, 0, "bare");
                Horse horse = w.Horses[0];
                HorseBench.Ride(w, 3, pace);
                // (Each foot from where it is set down to where it is taken up, as the eye follows it: the pace trembles by a millimetre a step, and the feet are placed by it.)
                var down = new Dictionary<string, (double Hoof, double Body)>();
                var last = new Dictionary<string, (double Hoof, double Body)>();
                double slid = 0, went = 0;
                int steps = 0;
                HorseBench.Ride(w, 8, pace, x =>
                {
                    foreach (var each in horse.Legs) // js-for-of
                    {
                        if (each.Value.Hoof[1] <= 0.0301 * horse.Withers)
                        {
                            last[each.Key] = (each.Value.Hoof[0], horse.At[0]);
                            if (!down.ContainsKey(each.Key)) down[each.Key] = last[each.Key];
                        }
                        else if (down.TryGetValue(each.Key, out var from))
                        {
                            slid += Math.Abs(last[each.Key].Hoof - from.Hoof);
                            went += last[each.Key].Body - from.Body;
                            steps++;
                            down.Remove(each.Key);
                        }
                    }
                });
                string told = $"at {pace} m/s ({horse.Speed:F2}): {steps} steps, a foot slides {100 * slid / Math.Max(1, steps):F1} cm of the {100 * went / Math.Max(1, steps):F1} cm the horse goes over it";
                TestContext.Out.WriteLine(told);
                Assert.That(horse.Speed, Is.EqualTo(pace).Within(0.1), "it goes at that pace");
                Assert.That(steps, Is.GreaterThan(20), told);
                Assert.That(slid, Is.LessThan(0.1 * went), told);
            }
        }
    }
}
