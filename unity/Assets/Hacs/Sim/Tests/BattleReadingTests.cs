using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>Slice S5: the battle HUD's read (Game/Host/BattleReading.cs) of a battle the host steps: counts, orders, and the board it is published to.</summary>
    public class BattleReadingTests
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));
        private static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        private static LiveHost Start(string entry, int playAs, out string error, int seed = 5)
        {
            string failed = null;
            var host = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) failed = Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0];
            });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":" + entry + ",\"seed\":" + seed + ",\"playAs\":" + playAs + "}");
            host.Receive(LivePackets.Start, start, start.Length);
            error = failed;
            return host;
        }

        private static void Tick(LiveHost host, int ticks)
        {
            var o = new HrplWriter(128);
            double dt = HostSpec.MostSteps * SimStep.Step;
            byte[] view = Encoding.UTF8.GetBytes("{\"view\":{\"eye\":[-5,0],\"at\":[-1,0],\"half\":0.6}}");
            for (int i = 0; i < ticks; i++)
            {
                o.Reset();
                o.F64(dt); o.F64(1); o.F64(i * dt); o.U8(0); o.Bytes(view);
                byte[] payload = o.Done();
                host.Receive(LivePackets.Tick, payload, payload.Length);
            }
        }

        [Test, Timeout(600000)]
        public void ABattleIsReadAtItsStartAndPublishedAfterEachTick()
        {
            HostData.Value.Battle = null;
            LiveHost host = Start("{\"mode\":\"battle\",\"key\":\"port\"}", 0, out string error);
            Assert.That(error, Is.Null);
            BattleReading first = HostData.Value.Battle;
            Assert.That(first, Is.Not.Null, "the start publishes a reading");
            Assert.That(first.Battle, Is.True);
            World world = host.World;
            int red = world.Fighters.FindAll(f => f.Corner == "red").Count, blue = world.Fighters.FindAll(f => f.Corner == "blue").Count;
            Assert.That(first.Corner, Is.EqualTo("red"));
            Assert.That(first.Mine.Start, Is.EqualTo(red));
            Assert.That(first.Theirs.Start, Is.EqualTo(blue));
            Assert.That(first.Mine.Fit, Is.LessThanOrEqualTo(red));
            Assert.That(first.Over, Is.False);
            Tick(host, 10);
            BattleReading later = HostData.Value.Battle;
            Assert.That(later, Is.Not.SameAs(first), "each tick publishes a fresh reading");
            Assert.That(later.Time, Is.GreaterThan(first.Time));
            Assert.That(later.Mine.Fit + later.Mine.Dead + later.Mine.Fled, Is.LessThanOrEqualTo(later.Mine.Start));
            Assert.That(later.Mine.Lost, Is.EqualTo(later.Mine.Start - later.Mine.Fit));
        }

        [Test, Timeout(600000)]
        public void EachSideHasItsFaction_AndARidersHorseIsRead()
        {
            HostData.Value.Battle = null;
            LiveHost host = Start("{\"mode\":\"battle\",\"key\":\"agincourt\"}", 0, out string error);
            Assert.That(error, Is.Null);
            BattleReading r = HostData.Value.Battle;
            Assert.That(new[] { r.RedFaction, r.BlueFaction }, Is.EquivalentTo(new[] { "england", "france" }));
            Fighter rider = host.World.Fighters.Find(f => f.Mount != null), walker = host.World.Fighters.Find(f => f.Mount == null);
            Assume.That(rider, Is.Not.Null, "the French horse");
            Assert.That(r.HorseOf(rider.Id).There, Is.True);
            Assert.That(r.HorseOf(rider.Id).Harm, Is.EqualTo(0).Within(1e-9), "sound as the battle opens");
            Assert.That(r.HorseOf(walker.Id).There, Is.False);
            Assert.That(r.HorseOf(-1).There, Is.False);
        }

        [TestCase("france1415", "france")]
        [TestCase("france1525", "france")]
        [TestCase("imperial1525", "empire")]
        [TestCase("lords", "england")]
        [TestCase("raiders", "japanese")]
        [TestCase("crusaders1187", "orders")]
        [TestCase("tlaxcala", null)]
        [TestCase("commons", null)]
        public void AnArmysFaction_IsItsOwn_NotItsMensCards(string army, string faction)
        {
            string found = BattleTally.FactionOfArmy(HostData.Value.Game.Factions, army);
            Assert.That(found, Is.EqualTo(faction));
            if (faction != null) Assert.That(HostData.Value.Game.Factions.PolityKey(faction), Is.EqualTo(faction), "a faction there is");
        }

        /// <summary>The battle a newcomer is offered (Prefs' NewcomerPath): his side carries it though he stands and gives no order. By hand: it fights six battles out.</summary>
        [Test, Explicit, Timeout(3600000)]
        public void TheFirstBattle_IsWonThoughItsGeneralDoesNothing()
        {
            int won = 0, over = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                LiveHost host = Start("{\"mode\":\"battle\",\"key\":\"qiJiguang\"}", 1, out string error, seed);
                Assert.That(error, Is.Null);
                for (int i = 0; i < 90 && !HostData.Value.Battle.Over; i++) Tick(host, 60);
                BattleReading r = HostData.Value.Battle;
                TestContext.WriteLine("seed " + seed + ": " + (r.Winner ?? "undecided") + " (" + r.How + ") at " + r.Time.ToString("F0") + " s, Qi's " + r.Mine.Fit + " of " + r.Mine.Start + ", the raiders' " + r.Theirs.Fit + " of " + r.Theirs.Start + "; the general " + (r.PlayerOut ? "out" : "stands"));
                if (r.Over) over++;
                if (r.Winner == "blue") won++;
            }
            Assert.That(won, Is.GreaterThanOrEqualTo(5), over + " decided");
        }

        /// <summary>After four times the speed on a machine that keeps up with less, a pause holds the fight at once and slow motion is slow at once (SimHost's backlog).</summary>
        [Test, Timeout(600000)]
        public void AfterFourTimesTheSpeed_APauseHolds_AndSlowIsSlow_AtOnce()
        {
            foreach (double after in new[] { 0, 0.25 })
            {
                LiveHost host = Start("{\"mode\":\"versus\",\"red\":[\"plate\"],\"blue\":[\"tosei\"]}", -1, out string error);
                Assert.That(error, Is.Null);
                double clock = 0;
                void Go(double dt, double speed)
                {
                    var o = new HrplWriter(128);
                    o.F64(dt); o.F64(speed); o.F64(clock += dt); o.U8(0); o.Bytes(Encoding.UTF8.GetBytes("{}"));
                    byte[] payload = o.Done();
                    host.Receive(LivePackets.Tick, payload, payload.Length);
                }
                for (int i = 0; i < 60; i++) Go(0.05, 4);
                double was = host.World.Time;
                Assert.That(was, Is.GreaterThan(3), "it ran faster than the clock");
                for (int i = 0; i < 40; i++) Go(0.025, after);
                Assert.That(host.World.Time - was, Is.LessThanOrEqualTo(after + 1.5 * SimStep.Step), "a second at " + after + " times the speed");
            }
        }

        /// <summary>The short slow motion as a blow lands, on a machine that lags: what the fight owed before it is still stepped, so the hit does not skip.</summary>
        [Test, Timeout(600000)]
        public void TheSlowMotionOfABlow_DropsNothingOwed()
        {
            LiveHost host = Start("{\"mode\":\"versus\",\"red\":[\"plate\"],\"blue\":[\"tosei\"]}", -1, out string error);
            Assert.That(error, Is.Null);
            double clock = 0;
            void Go(double dt, double speed)
            {
                var o = new HrplWriter(128);
                o.F64(dt); o.F64(speed); o.F64(clock += dt); o.U8(0); o.Bytes(Encoding.UTF8.GetBytes("{}"));
                byte[] payload = o.Done();
                host.Receive(LivePackets.Tick, payload, payload.Length);
            }
            for (int i = 0; i < 20; i++) Go(1.0 / 60, 1);
            // (one long frame owes twelve steps and takes six)
            double was = host.World.Time;
            Go(0.2, 1);
            for (int i = 0; i < 6; i++) Go(1.0 / 60, 0.3);
            Assert.That(host.World.Time - was, Is.EqualTo(0.2 + 6 * 0.3 / 60).Within(1.5 * SimStep.Step));
        }

        private static string Custom150()
        {
            string[] red = { "commons.rebel.pitchfork", "lords.foot.spear", "england.archer.longbow", "commons.rebel.spear", "commons.rebel.bow", "england.archer.shortSword" }, blue = { "west.ashigaru.yari", "east.ashigaru.yari", "west.ashigaru.matchlock", "west.ashigaru.archerYumi", "west.ashigaru.naginata", "east.ashigaru.matchlock" };
            string Side(string[] units, string general, int dir)
            {
                var men = new StringBuilder();
                for (int i = 0; i < 75; i++)
                    men.Append(i > 0 ? "," : "").Append("{\"unit\":\"").Append(i == 0 ? general : units[i % units.Length]).Append("\",\"at\":[")
                        .Append((dir * (4 + i / 37 * 1.8)).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                        .Append(((i % 37 - 18) * 1.5).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)).Append(i == 0 ? "],\"leads\":true}" : "]}");
                return "{\"men\":[" + men + "],\"formation\":\"hand\",\"generated\":true}";
            }
            return "{\"mode\":\"custom\",\"battle\":{\"version\":1,\"map\":\"field\",\"weather\":null,\"factions\":{\"red\":\"england\",\"blue\":\"japanese\"},\"allies\":{\"red\":[],\"blue\":[]},\"sides\":{\"red\":"
                + Side(red, "plate@england", -1) + ",\"blue\":" + Side(blue, "nanban", 1) + "},\"lead\":{\"corner\":\"red\",\"index\":0},\"rolls\":0,\"tier\":0.5,\"budgetScale\":1}}";
        }

        /// <summary>What the men went out of is counted for both sides from what the fight logged, and next to nobody is left without a cause; the few that are, are written out.</summary>
        [TestCase("qiJiguang"), TestCase("agincourt"), TestCase("hattin"), TestCase("cerignola"), TestCase("sekigahara"), TestCase("custom150"), Timeout(600000)]
        public void WhatBroughtTheMenDown_IsCounted(string key)
        {
            // (custom150: England against Japan, seventy-five a side as the walks fight it; the men far from the eye fight by their strength, and no blow of theirs is logged)
            LiveHost host = Start(key == "custom150" ? Custom150() : "{\"mode\":\"battle\",\"key\":\"" + key + "\"}", -1, out string error, key == "custom150" ? 1 : 5);
            Assert.That(error, Is.Null);
            for (int i = 0; i < 40 && !HostData.Value.Battle.Over; i++) Tick(host, 20);
            BattleReading r = HostData.Value.Battle;
            var out_ = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var seen = new HashSet<double>();
            foreach (SimEvent e in host.World.Events)
            {
                if (e.Kind != "killed" && e.Kind != "bledOut" && e.Kind != "died" && e.Kind != "drowned" && e.Kind != "knockout" && !(e.Kind == "severed" && e.Joint == "neck")) continue;
                if (e.Fighter == null || !seen.Add(e.Fighter.Value)) continue;
                string why = e.Kind + ": " + (e.Effects != null && e.Effects.Count > 0 ? e.Effects[0] : "");
                out_.TryGetValue(why, out int n);
                out_[why] = n + 1;
            }
            foreach (KeyValuePair<string, int> each in out_) TestContext.WriteLine(each.Value + " " + each.Key);
            TestContext.WriteLine("put down by their strength alone: " + host.World.Fighters.FindAll(f => f.TableStruck == true).Count);
            int all = 0, other = 0;
            foreach (BattleCount side in new[] { r.Mine, r.Theirs })
            {
                TestContext.WriteLine("lost " + side.Lost + ", dead " + side.Dead + ": shot " + side.ToShot + ", guns " + side.ToGuns + ", horse " + side.ToHorse + ", hand " + side.ToHand + ", smothered " + side.ToSmothered + ", other " + side.ToOther);
                all += side.ToShot + side.ToGuns + side.ToHorse + side.ToHand + side.ToSmothered + side.ToOther;
                other += side.ToOther;
            }
            Assert.That(all, Is.EqualTo(r.Mine.Dead + r.Theirs.Dead), "each of the dead once");
            Assert.That(all, Is.GreaterThan(0));
            Assert.That(other * 10, Is.LessThanOrEqualTo(all), "a cause for nine in ten");
        }

        [Test, Timeout(600000)]
        public void ADuelIsNotABattle()
        {
            HostData.Value.Battle = null;
            Start("{\"mode\":\"versus\",\"red\":[\"plate\"],\"blue\":[\"tosei\"]}", 0, out string error);
            Assert.That(error, Is.Null);
            Assert.That(HostData.Value.Battle.Battle, Is.False);
        }

        [Test, Timeout(600000)]
        public void TheGeneralCommandsAndWatchingNobodyDoes()
        {
            LiveHost host = Start("{\"mode\":\"battle\",\"key\":\"port\"}", 0, out string error);
            Assert.That(error, Is.Null);
            Tick(host, 2);
            Assert.That(HostData.Value.Battle.CanCommand, Is.True, "the man played in Battle Mode is its general");
            Assert.That(HostData.Value.Battle.Standing, Is.Not.Null);
            LiveHost watched = Start("{\"mode\":\"battle\",\"key\":\"port\"}", -1, out error);
            Tick(watched, 2);
            Assert.That(HostData.Value.Battle.CanCommand, Is.False, "watching, nobody gives orders");
        }

        private static void Send(LiveHost host, string key, double t)
        {
            var o = new HrplWriter(256);
            foreach (string down in new[] { "true", "false" })
            {
                byte[] json = Encoding.UTF8.GetBytes("{\"view\":{\"eye\":[-5,0],\"at\":[-1,0],\"half\":0.6},\"keys\":[{\"key\":\"" + key + "\",\"down\":" + down + ",\"t\":" + t.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}]}");
                o.Reset();
                o.F64(HostSpec.MostSteps * SimStep.Step); o.F64(1); o.F64(t); o.U8(0); o.Bytes(json);
                byte[] payload = o.Done();
                host.Receive(LivePackets.Tick, payload, payload.Length);
            }
        }

        [Test, Timeout(600000)]
        public void TheScreensReading_HasTheSidesNames_HisArms_AndHisBody()
        {
            LiveHost host = Start("{\"mode\":\"battle\",\"key\":\"port\"}", 0, out string error);
            Assert.That(error, Is.Null);
            Tick(host, 2);
            BattleReading r = HostData.Value.Battle;
            Assert.That(r.MineNames, Is.Not.Empty, "the side's name");
            Assert.That(r.TheirNames, Is.Not.Empty);
            Assert.That(string.Join("", r.MineNames), Does.Not.Match(@", \d{3,4}$"));
            Assert.That(r.Arms, Is.Not.Empty);
            Assert.That(r.Arms[0].Key, Is.EqualTo("all"));
            Assert.That(r.Arms[0].Fit, Is.EqualTo(r.Mine.Fit - 1), "all his men but himself");
            Assert.That(r.Arms[0].Orders, Does.Contain("hold").And.Contain("line"));
            Assert.That(r.Body.Health, Is.All.EqualTo(1.0).Within(1e-9));
            Assert.That(r.PlayerOut, Is.False);
            Assert.That(r.WakeAs, Is.EqualTo(-1), "he stands: nobody is to wake as");
            Assert.That(r.Mine.General, Is.Not.Null);
        }

        [Test, Timeout(600000)]
        public void AShapeOrderedOnTheGround_StandsThere_AndItsOwnKeyStillAboutHim()
        {
            LiveHost host = Start("{\"mode\":\"battle\",\"key\":\"port\"}", 0, out string error);
            Assert.That(error, Is.Null);
            Tick(host, 2);
            BattleReading r = HostData.Value.Battle;
            double Middle(int axis)
            {
                double sum = 0;
                int n = 0;
                foreach (var place in host.World.Commands["red"].Places) { sum += place.Value[axis]; n++; }
                return sum / n;
            }
            Send(host, KeyOfLine(), 1);
            Assert.That(HostData.Value.Battle.Standing, Is.EqualTo("line"));
            double ownX = Middle(0), ownZ = Middle(1);
            Assert.That(Math.Abs(ownX - r.X) + Math.Abs(ownZ - r.Z), Is.LessThan(8), "about the man who orders it");
            double toX = r.X * 0.5, toZ = r.Z + (r.Z > 0 ? -6 : 6);
            Send(host, HostPad.OrderKey("line", 1, 0, toX, toZ), 2);
            Assert.That(HostData.Value.Battle.OrderSerial, Is.EqualTo(2));
            Assert.That(Middle(0) - ownX, Is.EqualTo(toX - r.X).Within(2.5));
            Assert.That(Middle(1) - ownZ, Is.EqualTo(toZ - r.Z).Within(2.5));
            Send(host, "order-charge@1,0,0,0", 3);
            Assert.That(HostData.Value.Battle.Standing, Is.EqualTo("line"), "only a shape has a place");
        }

        [Test, Timeout(600000)]
        public void WakingAsAnother_KeepsHisSidesFireHeld_AndWatchingTakesItBack()
        {
            LiveHost host = Start("{\"mode\":\"battle\",\"key\":\"port\"}", 0, out string error);
            Assert.That(error, Is.Null);
            Tick(host, 2);
            Assume.That(HostData.Value.Battle.CanFire, Is.True, "the port's red side has shot");
            Send(host, HostSpec.FireOrderKey, 1);
            Assert.That(HostData.Value.Battle.HoldingFire, Is.True);
            int general = HostData.Value.Battle.Player;
            Fighter next = host.World.Fighters.Find(f => f.Corner == "red" && f.Id != general);
            Play(host, next.Id, true, 2);
            Assert.That(HostData.Value.Battle.Player, Is.EqualTo(next.Id));
            Assert.That(HostData.Value.Battle.CanCommand, Is.False, "an ordinary soldier");
            Assert.That(HostData.Value.Battle.Barred, Is.EqualTo("fight.onlyGeneral"));
            Assert.That(HostData.Value.Battle.HoldingFire, Is.True, "the shot still holds its fire");
            Play(host, null, false, 3);
            Assert.That(HostData.Value.Battle.HoldingFire, Is.False, "leaving play takes every order back, as on the page");
        }

        [Test, Timeout(600000)]
        public void WithTheGeneralFallen_TheManWokenAsTakesCommand_AndLiftsTheFire()
        {
            LiveHost host = Start("{\"mode\":\"battle\",\"key\":\"port\"}", 0, out string error);
            Assert.That(error, Is.Null);
            Tick(host, 2);
            Assume.That(HostData.Value.Battle.CanFire, Is.True, "the port's red side has shot");
            Send(host, HostSpec.FireOrderKey, 1);
            Fighter general = host.World.Fighters[HostData.Value.Battle.Player];
            general.State = "out";
            Tick(host, 2);
            BattleReading fallen = HostData.Value.Battle;
            Assert.That(fallen.PlayerOut, Is.True);
            Assert.That(fallen.CanCommand, Is.False);
            Assert.That(fallen.WakeAs, Is.GreaterThanOrEqualTo(0));
            Assert.That(fallen.WakeAs, Is.Not.EqualTo(general.Id));
            Play(host, fallen.WakeAs, true, 4);
            Tick(host, 1);
            BattleReading woken = HostData.Value.Battle;
            Assert.That(woken.Player, Is.EqualTo(fallen.WakeAs));
            Assert.That(woken.HoldingFire, Is.True, "the shot does not start of itself");
            Assert.That(woken.CanCommand, Is.True, "the command nobody holds is his");
            Assert.That(woken.Barred, Is.Null);
            Send(host, HostSpec.FireOrderKey, 5);
            Assert.That(HostData.Value.Battle.HoldingFire, Is.False, "he lifts it");
            Send(host, KeyOfLine(), 6);
            Assert.That(HostData.Value.Battle.Standing, Is.EqualTo("line"));
        }

        private static void Play(LiveHost host, int? player, bool wake, double t)
        {
            var o = new HrplWriter(256);
            byte[] json = Encoding.UTF8.GetBytes("{\"play\":{\"player\":" + (player.HasValue ? player.Value.ToString() : "null") + (wake ? ",\"wake\":true" : "") + "},\"view\":{\"eye\":[-5,0],\"at\":[-1,0],\"half\":0.6}}");
            o.F64(HostSpec.MostSteps * SimStep.Step); o.F64(1); o.F64(t); o.U8(0); o.Bytes(json);
            byte[] payload = o.Done();
            host.Receive(LivePackets.Tick, payload, payload.Length);
        }

        [Test, Timeout(600000)]
        public void ADuelsEnd_NamesTheWoundThatDecidedIt()
        {
            int told = 0;
            foreach (string pair in new[] { "\"red\":[\"plate\"],\"blue\":[\"tosei\"]", "\"red\":[\"murmillo\"],\"blue\":[\"retiarius\"]", "\"red\":[\"doppelsoeldner\"],\"blue\":[\"odachi\"]", "\"red\":[\"ronin\"],\"blue\":[\"wuxia\"]" })
            {
                LiveHost host = Start("{\"mode\":\"versus\"," + pair + "}", -1, out string error);
                Assert.That(error, Is.Null);
                for (int i = 0; i < 120 && !HostData.Value.Battle.Over; i++) Tick(host, 40);
                BattleReading r = HostData.Value.Battle;
                Assume.That(r.Over, Is.True, "the duel ends in the time given");
                if (r.Winner == "draw" || r.Wound == null) continue;
                told++;
                Assert.That(r.Wound.How, Is.EqualTo("cut").Or.EqualTo("thrust").Or.EqualTo("blow"));
                Assert.That(r.Wound.Part, Is.Not.Empty);
                Assert.That(r.Wound.Seconds, Is.GreaterThanOrEqualTo(0));
                Assert.That(r.Wound.BledOut, Is.EqualTo(r.Wound.Bleeding > 0));
                TestContext.Out.WriteLine(r.Wound.How + " " + r.Wound.Part + ", bled out " + r.Wound.BledOut + " after " + r.Wound.Seconds.ToString("F1") + " s, " + r.Wound.Bleeding + " bleeding; verdict " + r.How);
            }
            Assert.That(told, Is.GreaterThan(0), "no duel's end was told by a wound");
        }

        private static string KeyOfLine()
        {
            for (int i = 0; i < HostSpec.CommandOrderCount; i++) if (HostSpec.CommandOrderKind(i) == "line") return HostSpec.CommandOrderKey(i);
            return null;
        }
    }
}
