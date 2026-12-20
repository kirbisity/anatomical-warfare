using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The NotPorted sweep (12-20): a NotPortedException is the port's stop, and any one a player reaches ends his fight (the sidearm key with a bow
    /// in hand did, a416a9b5b). So every roster warrior (Deadliest Warrior's, on foot and given a horse) and every bench of the three rosters (each
    /// unit, armour set and weapon) is started through the host as the menu starts it, played, and sent every input a player can press over a short
    /// fight: each blow of his style at the head and the body, each of its defences, a guard tap, the shove (a press held), the sidearm, the art, a
    /// jump, a dodge and the step out, the context's actions (fire, reload, wrestle, clinch, throw, disengage, pick up, brace, finish), dismount and
    /// mount, crawl and up, walking forward with the lock on. A NotPortedException fails the case by name; the host's own error packets are
    /// listed with it (a source error, not the port's stop, but no player should meet one either).
    /// </summary>
    public class PlayerInputSweepTests
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));
        private static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        /// <summary>The fight's length (s) and a tick's (s): the inputs' cycle (CycleTicks ticks) goes round three times.</summary>
        private const double Seconds = 9, Dt = 0.1;

        private static readonly string[] Actions =
        {
            "swapWeapon", "drawSidearm", "art", "fire", "reload", "wrestle", "clinch", "throw", "disengage", "pickUp", "brace", "unbrace", "finish",
            "dismount", "mount",
        };

        private const int CycleTicks = 30;

        private static IEnumerable<TestCaseData> Warriors()
        {
            var keys = new List<string>();
            foreach (var w in HostData.Value.Game.Roster.Warriors) keys.Add(w.Key);
            for (int i = 0; i < keys.Count; i++)
            {
                string foot = "{\"mode\":\"versus\",\"red\":[\"" + keys[i] + "\"],\"blue\":[\"templar\"],\"place\":\"colosseum\",\"kits\":{\"red\":{\"mounted\":false}}}";
                string horse = "{\"mode\":\"versus\",\"red\":[\"" + keys[i] + "\"],\"blue\":[\"plate\"],\"place\":\"field\",\"kits\":{\"red\":{\"mounted\":true}}}";
                yield return new TestCaseData(foot).SetName("Versus(" + keys[i] + ")");
                yield return new TestCaseData(horse).SetName("Versus(" + keys[i] + ", given a horse)");
            }
        }

        private static IEnumerable<TestCaseData> Benches()
        {
            Hacs.Game.Modes.Rosters rosters = HostData.Value.Game.Rosters;
            foreach (var unit in rosters.Units()) yield return new TestCaseData("{\"mode\":\"bench\",\"key\":\"" + unit.Id + "\"}").SetName("Bench(unit " + unit.Id + ")"); // js-for-of
            foreach (var set in rosters.Armour()) yield return new TestCaseData("{\"mode\":\"bench\",\"key\":\"" + set.Id + "\"}").SetName("Bench(armour " + set.Id + ")"); // js-for-of
            foreach (var weapon in rosters.Weapons()) yield return new TestCaseData("{\"mode\":\"bench\",\"key\":\"" + weapon.Id + "\"}").SetName("Bench(weapon " + weapon.Id + ")"); // js-for-of
        }

        [TestCaseSource(nameof(Warriors)), Timeout(120000)]
        public void EveryWarrior_PlayedWithEveryInput_MeetsNothingNotPorted(string entry) => Sweep(entry);

        [TestCaseSource(nameof(Benches)), Timeout(120000)]
        public void EveryBench_PlayedWithEveryInput_MeetsNothingNotPorted(string entry) => Sweep(entry);

        private static void Sweep(string entry)
        {
            var errors = new List<string>();
            var host = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) errors.Add(string.Join(" | ", Encoding.UTF8.GetString(payload, 0, length).Split('\n'), 0, Math.Min(8, Encoding.UTF8.GetString(payload, 0, length).Split('\n').Length)));
            });
            string notPorted = null;
            double clock = 0;
            int tick = 0;
            try
            {
                byte[] start = Encoding.UTF8.GetBytes("{\"entry\":" + entry + ",\"seed\":3,\"playAs\":0}");
                host.Receive(LivePackets.Start, start, start.Length);
                Assert.That(errors, Is.Empty, "the start of " + entry);
                for (; tick * Dt < Seconds && errors.Count == 0 && host.World != null; tick++)
                {
                    string extra = InputAt(host.World, tick, ref clock);
                    var w = new HrplWriter(128);
                    w.F64(Dt);
                    w.F64(1);
                    w.F64(clock);
                    w.U8(0);
                    w.Bytes(Encoding.UTF8.GetBytes("{" + (extra != null ? extra + "," : "") + "\"view\":{\"eye\":[-5,0],\"at\":[-1,0],\"half\":0.6}}"));
                    byte[] payload = w.Done();
                    host.Receive(LivePackets.Tick, payload, payload.Length);
                }
            }
            catch (NotPortedException error)
            {
                notPorted = error.Message + " (at " + (tick * Dt).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s, input " + (tick % CycleTicks) + ")\n" + error.StackTrace;
            }
            Assert.That(notPorted, Is.Null, entry);
            Assert.That(errors, Is.Empty, entry);
            if (host.World != null) host.Receive(LivePackets.Stop, new byte[0], 0);
        }

        /// <summary>The tick's input (a JSON fragment for the tick's object), by its place in the cycle. The played man is fighter 0.</summary>
        private static string InputAt(World world, int tick, ref double clock)
        {
            clock += Dt;
            string t = clock.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            Fighter me = world.Fighters[0];
            int at = tick % CycleTicks;
            int round = tick / CycleTicks;
            // (Walking at him with the lock on, from the first tick: W held, Tab pressed.)
            if (tick == 0) return "\"keys\":[{\"key\":\"w\",\"down\":true,\"t\":" + t + "},{\"key\":\"tab\",\"down\":true,\"t\":" + t + "},{\"key\":\"tab\",\"down\":false,\"t\":" + t + "}]";
            switch (at)
            {
                case 1:
                case 3:
                {
                    // Each of his style's blows in turn, at the head, then at the body.
                    List<string> moves = StyleMoves(world, me, attacks: true);
                    if (moves.Count == 0) return null;
                    string move = moves[(round * 2 + (at == 1 ? 0 : 1)) % moves.Count];
                    return "\"actions\":[{\"kind\":\"swing\",\"fighter\":0,\"move\":\"" + move + "\",\"zone\":\"" + (at == 1 ? "head" : "body") + "\"}]";
                }
                case 5: return "\"keys\":[{\"key\":\"t\",\"down\":true,\"t\":" + t + "}]";
                case 6: return "\"keys\":[{\"key\":\"t\",\"down\":false,\"t\":" + t + "}]";
                case 7:
                {
                    List<string> defences = StyleMoves(world, me, attacks: false);
                    if (defences.Count == 0) return null;
                    return "\"actions\":[{\"kind\":\"perform\",\"fighter\":0,\"move\":\"" + defences[round % defences.Count] + "\"}]";
                }
                case 8: return "\"orders\":{\"holds\":[[0,1,0]]}";
                case 9: return "\"orders\":{\"jump\":true}";
                case 10: return "\"orders\":{\"evasions\":[1]}";
                case 11: return "\"orders\":{\"stepOut\":true}";
                case 27: return "\"actions\":[{\"kind\":\"crawl\",\"fighter\":0}]";
                case 29: return "\"actions\":[{\"kind\":\"crawl\",\"fighter\":0}]";
                default:
                    if (at >= 12 && at < 12 + Actions.Length) return "\"orders\":{\"actions\":[\"" + Actions[at - 12] + "\"]}";
                    return null;
            }
        }

        /// <summary>The moves his style has (its attacks, or its defences), in its order.</summary>
        private static List<string> StyleMoves(World world, Fighter me, bool attacks)
        {
            var moves = new List<string>();
            StyleSpec style = me.Style != null && world.Tables.Moves.Styles.TryGetValue(me.Style, out StyleSpec s) ? s : null;
            var table = attacks ? style?.Attacks : style?.Defences;
            if (table == null) return moves;
            foreach (KeyValuePair<string, double> entry in table) moves.Add(entry.Key); // js-for-of
            return moves;
        }
    }
}
