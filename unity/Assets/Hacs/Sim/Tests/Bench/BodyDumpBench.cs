using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// Every man's particles over whole battles and duels, written flat for a look at the body from outside (a limb in his own trunk, a joint past its range): a measurement,
    /// never a check. Run by name: <c>dotnet test unity/dotnet-sim -c Release --filter Name~BodiesAreDumped</c>, with HACS_DUMP_OUT (a folder), HACS_SCENES (names, commas; a duel is
    /// red:blue), HACS_SEEDS (2), HACS_SECONDS (120), HACS_EVERY (steps between samples, 20).
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class BodyDumpBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        internal static World Started(string scene, int seed, out ControlPlay play, out SimHost sim)
        {
            var errors = new List<string>();
            var host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) => { if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length)); });
            int colon = scene.IndexOf(':');
            string entry = colon > 0
                ? "{\"mode\":\"versus\",\"red\":[\"" + scene.Substring(0, colon) + "\"],\"blue\":[\"" + scene.Substring(colon + 1) + "\"]}"
                : scene.StartsWith("custom", StringComparison.Ordinal)
                    ? "{\"mode\":\"custom\",\"battle\":" + BigBattleBench.CustomFile(int.Parse(scene.Substring(6), CultureInfo.InvariantCulture) / 2) + "}"
                    : "{\"mode\":\"battle\",\"key\":\"" + scene + "\"}";
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":" + entry + ",\"seed\":" + seed + ",\"playAs\":-1}");
            lock (BigBattleBench.HostData) host.Receive(LivePackets.Start, start, start.Length);
            Assert.That(errors, Is.Empty, "the start of " + scene);
            sim = host.Host;
            play = BigBattleBench.HostData.Value.Play.Fresh();
            return host.World;
        }

        private static int StateOf(string state) => state == FighterStates.Up ? 0 : state == FighterStates.Down ? 1 : state == FighterStates.Out ? 2 : 3;

        private static void Dump(string folder, string scene, int sceneIndex, int seed, double most, int every, List<string> names)
        {
            World world = Started(scene, seed, out ControlPlay play, out SimHost sim);
            using var file = new BinaryWriter(File.Create(Path.Combine(folder, scene.Replace(':', '-') + "." + seed + ".bin")));
            int steps = 0;
            double? decided = null;
            while (world.Time < most && (decided == null || world.Time < decided + 4))
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (world.Verdict != null && decided == null) decided = world.Time;
                if (steps++ % every != 0) continue;
                foreach (Fighter man in world.Fighters)
                {
                    if (man.Body?.Segments == null || man.Body.Gear == null || man.Body.Gear.Machine || man.Dormant == true) continue;
                    if (!man.Body.Segments.ContainsKey("lUpperArm")) continue;
                    int flags = StateOf(man.State);
                    if (man.Mount != null) flags |= 8;
                    if (man.Crawling == true) flags |= 16;
                    if (man.Detail == FighterDetails.Proxy) flags |= 32;
                    if (man.Detail == FighterDetails.Coarse) flags |= 64;
                    if (man.Detail == FighterDetails.Unseen) flags |= 128;
                    if (man.Weapon != null && man.Weapon.Held) flags |= 256;
                    if (man.Weapon != null && man.Weapon.Held && man.Weapon.TwoHanded) flags |= 512;
                    if (man.OffWeapon != null && man.OffWeapon.Held) flags |= 1024;
                    if (man.Body.Gear.Cover?.Armor != null) flags |= 2048;
                    if (man.Intent?.WeaponArms != null && man.Intent.WeaponArms.Contains("l")) flags |= 4096;
                    if (man.Intent?.WeaponArms != null && man.Intent.WeaponArms.Contains("r")) flags |= 8192;
                    if (man.Punch != null) flags |= 16384;
                    if (man.Halves != null) flags |= 32768;
                    if (man.Clinch != null) flags |= 65536;
                    if (Solver.Asleep(world.Tables, man)) flags |= 131072;
                    string name = (man.Body.Inputs?.Style ?? "?") + "/" + (man.Weapon?.Kind ?? "none") + "/" + (man.Body.Gear.Cover?.Armor ?? "none");
                    int nameAt;
                    lock (names) { nameAt = names.IndexOf(name); if (nameAt < 0) { nameAt = names.Count; names.Add(name); } }
                    file.Write(sceneIndex); file.Write(seed); file.Write((float)world.Time); file.Write(man.Id); file.Write(flags); file.Write(nameAt);
                    var s = man.Body.Segments;
                    Lengths L = man.Body.Lengths;
                    double floor = GroundContact.FloorUnder(world.Tables.Config, world.Arena, man.X[P.Pelvis * 3 + 2], man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 1], world.Memo);
                    foreach (double v in new[] { s["trunk"].SkinRadius, s["trunk"].MuscleRadius, s["lUpperArm"].SkinRadius, s["lForearm"].SkinRadius, s["lThigh"].SkinRadius, s["lShank"].SkinRadius,
                        L.HipSpan, L.ShoulderSpan, L.Trunk, L.HeadRadius, floor, man.StillFor ?? 0, L.UpperArm, L.ForearmToFist, L.Thigh, L.Shank,
                        man.Radius[P.Head], man.Radius[P.LHand], man.Radius[P.LFoot], man.Radius[P.LElbow], man.Radius[P.LKnee], man.Yaw })
                        file.Write((float)v);
                    for (int i = 0; i < P.Count * 3; i++) file.Write((float)man.X[i]);
                }
            }
        }

        [Test, Timeout(7200000)]
        public void BodiesAreDumped()
        {
            string folder = Environment.GetEnvironmentVariable("HACS_DUMP_OUT") ?? Path.GetTempPath();
            Directory.CreateDirectory(folder);
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "agincourt").Split(',');
            int seeds = Env("HACS_SEEDS", 2), every = Env("HACS_EVERY", 20);
            double most = Env("HACS_SECONDS", 120);
            _ = BigBattleBench.HostData.Value;
            var names = new List<string>();
            var jobs = new List<(string scene, int at, int seed)>();
            for (int at = 0; at < scenes.Length; at++) for (int seed = 1; seed <= seeds; seed++) jobs.Add((scenes[at], at, seed));
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, job => Dump(folder, job.scene, job.at, job.seed, most, every, names));
            File.WriteAllLines(Path.Combine(folder, "names.txt"), names);
            File.WriteAllLines(Path.Combine(folder, "scenes.txt"), scenes);
        }
    }
}
