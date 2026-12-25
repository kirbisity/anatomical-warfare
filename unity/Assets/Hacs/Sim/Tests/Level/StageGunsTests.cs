// Armed men in a stage (hang-fire lane): the guns' powder on a stage (Ranged.DampShot, a shot that hangs fire: world.hangFires), and a garrison of
// matchlocks, flintlocks, pistols, bows and crossbows that fights for a minute with nothing left unported in its way, dry and in rain.
using System;
using System.Collections.Generic;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.LevelHarness;

namespace Hacs.Sim.Tests
{
    public class StageGunsTests
    {
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private static World Yard(List<LevelSpawnDef> men, uint seed, bool rain, CfgWorldDamp powder = null)
        {
            Def stage = QuietYard();
            stage.Sections[0].Spawns = men;
            World world = StageWorld(stage, Preset("knight"), seed, false);
            StageHooks.BindHooks(world, new OpenHooks { Powder = powder });
            if (rain) world.Rules.Rain = true;
            // (Heard, as it is played: every step, shot and fall asks what the ground is.)
            world.Ear = new Ear { X = 0, Y = 1.6, Z = 6, Radius = 80 };
            return world;
        }

        private static LevelSpawnDef Man(string id, string preset, string style, string role, double x, double z) => new LevelSpawnDef
        {
            Id = id, Preset = preset, Role = role, Post = new[] { x, 0, z }, Facing = role == "enemy" ? Math.PI : 0,
            Inputs = style == null ? null : new LevelSpawnDefInputs { Style = style },
        };

        /// <summary>Twelve of the garrison, their matches lit, and eight knights coming at them across the yard.</summary>
        private static List<LevelSpawnDef> Garrison()
        {
            var men = new List<LevelSpawnDef>();
            (string Preset, string Style)[] arms =
            {
                ("matchlock", null), ("matchlock", null), ("greenStandard", null), ("mingMatchlock", null), ("lineInfantry", null), ("lineInfantry", null),
                ("saber", null), ("saber", null), ("longbow", null), ("mingBow", null), ("crossbow", null), ("crossbow", null),
            };
            for (int i = 0; i < arms.Length; i++) men.Add(Man("shooter" + i, arms[i].Preset, arms[i].Style, "enemy", 13 + 2.5 * (i / 6), 0.5 + 1.9 * (i % 6)));
            for (int i = 0; i < 8; i++) men.Add(Man("comer" + i, "knight", null, "ally", -9 - 2 * (i / 4), 1 + 2.6 * (i % 4)));
            return men;
        }

        /// <summary>The seventh and eighth carry a wheellock pistol at the belt, drawn at a man in plate.</summary>
        private static void Pistols(World world)
        {
            for (int i = 7; i <= 8; i++) world.Fighters[i].BeltPistol = new BeltPistol { Kind = "wheellockPistol", Left = 1 };
            Assert.That(BeltPistolFns.HeavyArmour(world, world.Fighters[13]), Is.True, "the knights are worth a pistol");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AnAlarmedGarrisonShootsForAMinuteAndNothingItDoesIsMissing(bool rain)
        {
            int[] shot = new int[12];
            int hung = 0, missed = 0;
            for (uint seed = 1; seed <= 2; seed++)
            {
                World world = Yard(Garrison(), seed, rain);
                Pistols(world);
                int read = 0;
                for (int step = 0; step < 60 * 60; step++)
                {
                    Hacs.Game.StageFns.UpdateStage(world);
                    var was = new bool[12];
                    for (int i = 0; i < 12; i++) was[i] = world.Fighters[i + 1].Punch?.Fired == true;
                    Hacs.Sim.AI.Think.ThinkAll(Ai, world, 1.0 / 60);
                    Engine.Sim.Step(world, 1.0 / 60);
                    for (int i = 0; i < 12; i++) if (i != 6 && i != 7 && !was[i] && world.Fighters[i + 1].Punch?.Fired == true) shot[i]++;
                    for (; read < world.Events.Count; read++)
                    {
                        if (world.Events[read].Kind == "hangfire") hung++;
                        if (world.Events[read].Kind == "misfire") missed++;
                    }
                }
                for (int i = 6; i < 8; i++) shot[i] += (int)(world.Fighters[i + 1].BeltPistol.Fired ?? 0);
            }
            TestContext.WriteLine((rain ? "rain" : "dry") + ": pulls and looses by man " + string.Join(",", shot) + "; misfires " + missed + ", hung " + hung);
            for (int kind = 0; kind < 5; kind++)
            {
                (int From, int To) men = new[] { (0, 4), (4, 6), (6, 8), (8, 10), (10, 12) }[kind];
                int of = 0;
                for (int i = men.From; i < men.To; i++) of += shot[i];
                Assert.That(of, Is.GreaterThan(0), new[] { "matchlocks", "flintlocks", "pistols", "bows", "crossbows" }[kind] + " shoot");
            }
            if (rain) Assert.That(missed, Is.GreaterThan(0), "wet pans");
            else Assert.That(hung, Is.Zero, "dry powder does not hang");
        }

        // ---- a shot that hangs ------------------------------------------------------------------------------------------------------------------

        private static CfgWorldDamp AlwaysHangs()
        {
            CfgWorldDamp powder = T.Config.World.Damp.Clone();
            powder.Misfire = 0;
            powder.HangFire = 1;
            return powder;
        }

        private static World Pulled(out Fighter man)
        {
            World world = Yard(new List<LevelSpawnDef> { Man("gunner", "matchlock", null, "enemy", 10, 6) }, 3, false, AlwaysHangs());
            man = world.Fighters[1];
            for (int i = 0; i < 30; i++) Engine.Sim.Step(world, 1.0 / 60);
            Assert.That(man.Weapon.Loaded, Is.True);
            Ranged.Fire(world, man);
            return world;
        }

        private static int Shots(World world)
        {
            int shots = 0;
            if (world.Sounds != null) for (int i = 0; i < world.Sounds.Count; i++) if (world.Sounds[i]?.TypeValue == "shot") shots++;
            return shots;
        }

        /// <summary>Steps until the gun goes, or `most` s: when it went, NaN for never.</summary>
        private static double Goes(World world, double most)
        {
            double from = world.Time;
            while (world.Time < from + most)
            {
                int before = Shots(world);
                Engine.Sim.Step(world, 1.0 / 60);
                if (Shots(world) > before) return world.Time;
            }
            return double.NaN;
        }

        [Test]
        public void AHungShotSmouldersAndThenGoes()
        {
            World world = Pulled(out Fighter man);
            Assert.That(world.HangFires.Count, Is.EqualTo(1));
            Assert.That(man.Weapon.Loaded, Is.False, "its charge is spent when the trigger is pulled");
            Assert.That(Shots(world), Is.Zero);
            double due = world.HangFires[0].At - world.Time;
            CfgWorldDamp spec = T.Config.World.Damp;
            Assert.That(due, Is.InRange(spec.HangMin, spec.HangMax));
            double at = world.Time + due;
            Assert.That(Goes(world, 3), Is.EqualTo(at).Within(0.04));
            Assert.That(world.HangFires, Is.Empty);
        }

        [Test]
        public void AGunNoLongerHeldSpendsItselfOnTheFloor()
        {
            World world = Pulled(out Fighter man);
            man.Weapon.Held = false;
            Assert.That(Goes(world, 3), Is.NaN);
            Assert.That(world.HangFires, Is.Empty);
        }

        [Test]
        public void ASaveKeepsTheHungShotAndItsGun()
        {
            World world = Pulled(out Fighter man);
            var codec = new SnapshotCodec(T);
            World loaded = new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(codec.SaveProbe(world, Lifetime.Carried).ToJson()));
            StageHooks.BindHooks(loaded, new OpenHooks { Powder = AlwaysHangs() });
            Assert.That(loaded.HangFires.Count, Is.EqualTo(1));
            Assert.That(loaded.HangFires[0].Weapon, Is.SameAs(loaded.Fighters[1].Weapon), "the gun in his hands, not a copy");
            Assert.That(Goes(loaded, 3), Is.EqualTo(Goes(world, 3)));
        }

        /// <summary>Two matchlock men in the same rain, one under a roof: his match burns and his pan is dry, as on a dry day; the other's mostly fails.</summary>
        [Test]
        public void UnderARoofTheMatchStaysLit()
        {
            var men = new List<LevelSpawnDef> { Man("open", "matchlock", null, "enemy", 8, 4), Man("roofed", "matchlock", null, "enemy", 14, 4) };
            World world = Yard(men, 6, true);
            StageHooks.BindHooks(world, new OpenHooks { RoofFrom = 11 });
            const int pulls = 4000;
            var failed = new int[2];
            var hung = new int[2];
            for (int k = 0; k < 2; k++)
            {
                Fighter man = world.Fighters[k + 1];
                for (int i = 0; i < pulls; i++)
                {
                    string made = Ranged.DampShot(world, man, man.Weapon, man.Weapon.Spec.Shot);
                    if (made == "hang") hung[k]++;
                    else if (made != null) failed[k]++;
                }
            }
            TestContext.WriteLine("open, roofed of " + pulls + " pulls: failed " + string.Join(", ", failed) + "; hung " + string.Join(", ", hung));
            WeaponShot shot = world.Fighters[1].Weapon.Spec.Shot;
            Assert.That(failed[0] / (double)pulls, Is.EqualTo(shot.RainMisfire.Value).Within(0.03));
            Assert.That(failed[1] / (double)pulls, Is.EqualTo(shot.Misfire).Within(0.03));
            Assert.That(hung[1], Is.Zero, "dry powder does not hang");
        }

        /// <summary>A stage says whom each man may fight (IStage.MayTarget), and the fight AI asks: a man allowed nobody takes no mark.</summary>
        [Test]
        public void AManFightsOnlyWhomHisStageAllows()
        {
            var men = new List<LevelSpawnDef> { Man("free", "matchlock", null, "enemy", 10, 4), Man("held", "matchlock", null, "enemy", 10, 8) };
            World world = Yard(men, 4, false);
            StageHooks.BindHooks(world, new OpenHooks { Holds = world.Fighters[2] });
            Assert.That(AiFns.FoeOf(Ai, world, world.Fighters[1], world.Fighters[0]), Is.True);
            Assert.That(AiFns.FoeOf(Ai, world, world.Fighters[2], world.Fighters[0]), Is.False);
            Assert.That(AiFns.ChooseFocus(Ai, world, world.Fighters[1]), Is.SameAs(world.Fighters[0]));
            Assert.That(AiFns.ChooseFocus(Ai, world, world.Fighters[2]), Is.Null);
        }

        /// <summary>How a stage's guns fail, by the gun and the weather: a matchlock's match is put out by rain, a flint suffers less, and none hangs dry.</summary>
        [Test]
        public void RainPutsOutAMatchOftenerThanItWetsAFlint()
        {
            (double Failed, double Hung) Of(string preset, bool rain)
            {
                World world = Yard(new List<LevelSpawnDef> { Man("gunner", preset, null, "enemy", 10, 6) }, 5, rain);
                Fighter man = world.Fighters[1];
                int failed = 0, hung = 0;
                const int pulls = 4000;
                for (int i = 0; i < pulls; i++)
                {
                    string made = Ranged.DampShot(world, man, man.Weapon, man.Weapon.Spec.Shot);
                    if (made == "hang") hung++;
                    else if (made != null) failed++;
                }
                return (failed / (double)pulls, hung / (double)pulls);
            }
            var match = Of("matchlock", false);
            var flint = Of("lineInfantry", false);
            var wetMatch = Of("matchlock", true);
            var wetFlint = Of("lineInfantry", true);
            TestContext.WriteLine("failed, hung: match " + match + ", flint " + flint + "; in rain: match " + wetMatch + ", flint " + wetFlint);
            Assert.That(match.Failed, Is.LessThan(0.15));
            Assert.That(match.Hung + flint.Hung, Is.Zero, "dry");
            Assert.That(wetMatch.Failed, Is.GreaterThan(wetFlint.Failed + 0.2));
            Assert.That(wetFlint.Failed, Is.GreaterThan(flint.Failed + 0.1));
            Assert.That(wetFlint.Hung, Is.GreaterThan(0));
        }
    }
}
