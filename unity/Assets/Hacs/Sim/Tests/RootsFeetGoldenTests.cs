using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.3a's pure helpers against the JS (Golden/roots-feet.json, unity/Tools~/golden/roots-feet.mjs), bit for bit, on the duel's two men as
    /// the step probe has them at step 300's start (Probes~/duel/step300/000-before-begin.json: the golden script checks its world is that one).
    /// Calls in the golden's order: gaitKind keeps `gaitRun` on the man.
    /// </summary>
    public class RootsFeetGoldenTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly DataNode Golden = SimFiles.Golden("roots-feet");
        private static Config Cfg => T.Config;

        private static World Duel() =>
            new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(File.ReadAllText(Path.Combine(SimFiles.Root, "Tests", "Probes~", "duel", "step300", "000-before-begin.json"))));

        private static void Same(DataNode expected, double actual, string path) =>
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Bits(expected)), path + ": expected " + expected.Text() + ", got " + actual.ToString("R"));

        /// <summary>Relative 1e-12, for a value through a transcendental (Math.exp, Math.pow: the runtime's, not V8's).</summary>
        private static void Close(DataNode expected, double actual, string path)
        {
            double want = SimFiles.Double(expected);
            Assert.That(Math.Abs(actual - want) <= 1e-12 * Math.Abs(want), Is.True, path + ": expected " + expected.Text() + ", got " + actual.ToString("R"));
        }

        /// <summary>A test whose path reaches another slice's placeholder: ignored, naming it, until the lead joins that code.</summary>
        private static void UnlessPlaceholder(Action body)
        {
            try
            {
                body();
            }
            catch (NotPortedException e)
            {
                Assert.Ignore("blocked by a placeholder: " + e.Message);
            }
        }

        private static void Same(DataNode expected, double[] actual, string path)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Count), path + " length");
            for (int i = 0; i < actual.Length; i++) Same(expected[i], actual[i], path + "[" + i + "]");
        }

        private static double[] Vec(DataNode node)
        {
            var v = new double[node.Count];
            for (int i = 0; i < v.Length; i++) v[i] = SimFiles.Double(node[i]);
            return v;
        }

        [Test]
        public void GaitBodySwitchPushOffAndTrackAreTheJs()
        {
            World world = Duel();
            DataNode gaits = Golden["gait"];
            for (int m = 0; m < world.Fighters.Count; m++)
            {
                Fighter fighter = world.Fighters[m];
                DataNode g = gaits[m];
                string at = "gait[" + m + "]";
                GaitBody body = GaitFns.GaitBodyOf(Cfg, fighter.Body);
                Same(g["body"]["power"], body.Power, at + ".power");
                Same(g["body"]["quickness"], body.Quickness, at + ".quickness");
                Same(g["body"]["legLength"], body.LegLength, at + ".legLength");
                Same(g["body"]["top"], body.Top, at + ".top");
                Same(g["body"]["accel"], body.Accel, at + ".accel");
                Same(g["body"]["brake"], body.Brake, at + ".brake");
                Same(g["body"]["runShare"], body.RunShare, at + ".runShare");
                Same(g["footworkQuickness"], GaitFns.FootworkQuickness(Cfg, fighter), at + ".footworkQuickness");
                Same(g["hipHeight"], GaitFns.HipHeightOf(Cfg, fighter), at + ".hipHeight");
                Same(g["walkRunSpeed"], GaitFns.WalkRunSpeed(Cfg, fighter), at + ".walkRunSpeed");
                for (int i = 0; i < g["gaitKind"].Count; i++)
                {
                    DataNode kind = g["gaitKind"][i];
                    Assert.That(GaitFns.GaitKind(Cfg, fighter, SimFiles.Double(kind["pace"])), Is.EqualTo(kind["run"].Bool()), at + ".gaitKind[" + i + "]");
                }
                Same(g["pushOff"], GaitFns.PushOff(Cfg, fighter), at + ".pushOff");
                for (int i = 0; i < g["halfTrack"].Count; i++)
                    Same(g["halfTrack"][i]["half"], GaitFns.HalfTrack(Cfg, fighter, SimFiles.Double(g["halfTrack"][i]["share"])), at + ".halfTrack[" + i + "]");
                Same(g["cornerPaceStraight"], GaitFns.CornerPace(world, fighter, 0), at + ".cornerPace(0)");
            }
        }

        [Test]
        public void FreshHeatClimatesSweatStrainAndLoadAreTheJs()
        {
            DataNode heat = Golden["heat"];
            Heat fresh = HeatFns.FreshHeat(Cfg);
            Same(heat["fresh"]["core"], fresh.Core, "fresh.core");
            Same(heat["fresh"]["last"], fresh.Last, "fresh.last");
            Same(heat["fresh"]["debt"], fresh.Debt, "fresh.debt");
            Assert.That(heat["fresh"]["kit"].IsNull && fresh.Kit == null, Is.True, "fresh.kit");
            Same(heat["fresh"]["toSweat"], fresh.ToSweat, "fresh.toSweat");
            for (int i = 0; i < heat["climates"].Count; i++)
            {
                DataNode entry = heat["climates"][i];
                Climate climate = HeatFns.ClimateOf(Cfg, entry["place"].Text());
                Assert.That(ReferenceEquals(climate, Cfg.World.Heat.Climates.Temperate), Is.EqualTo(entry["temperate"].Bool()), entry["place"].Text());
                // (Math.exp: the runtime's, not V8's fdlibm; an ulp apart, so relative 1e-12, as the golden README allows a transcendental.)
                Close(entry["evaporation"], HeatFns.EvaporationShare(Cfg, climate), "evaporationShare(" + entry["place"].Text() + ")");
            }
            for (int i = 0; i < heat["sweat"].Count; i++)
                Same(heat["sweat"][i]["watts"], HeatFns.SweatWatts(Cfg, SimFiles.Double(heat["sweat"][i]["core"])), "sweatWatts[" + i + "]");
            World world = Duel();
            for (int m = 0; m < world.Fighters.Count; m++)
            {
                Same(heat["men"][m]["strain"], HeatFns.HeatStrain(Cfg, world.Fighters[m]), "heatStrain[" + m + "]");
                Same(heat["men"][m]["loadWatts"], HeatFns.LoadWatts(Cfg, world.Fighters[m]), "loadWatts[" + m + "]");
            }
        }

        /// <summary>
        /// kitHeat without a pack, with 10 kg and with flame.js withTanks's (`outfit.packKg`, which the kit's armour leaves out). Its last term,
        /// afflictions.js tissueInsulation, is C7.5a's: ignored until joined. Area, conductance and tissue go through Math.pow: relative 1e-12.
        /// </summary>
        [Test]
        public void TheKitsHeatUnderAPackIsTheJs() => UnlessPlaceholder(KitHeatCases);

        private static void KitHeatCases()
        {
            World world = Duel();
            DataNode cases = Golden["kitHeat"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                Fighter fighter = world.Fighters[(int)c["man"].Number()];
                fighter.Body.Inputs.Outfit.PackKg = c["packKg"].IsNull ? (double?)null : SimFiles.Double(c["packKg"]);
                fighter.Heat.Kit = null;
                Kit kit = HeatFns.KitHeat(Cfg, fighter);
                string at = "kitHeat[" + i + "]";
                DataNode e = c["kit"];
                Assert.That(kit.Key, Is.EqualTo(e["key"].Text()), at + ".key");
                Same(e["cover"], kit.Cover, at + ".cover");
                Close(e["area"], kit.Area, at + ".area");
                Close(e["conductance"], kit.Conductance, at + ".conductance");
                Same(e["breath"], kit.Breath, at + ".breath");
                Same(e["armourKg"], kit.ArmourKg, at + ".armourKg");
                Same(e["carriedKg"], kit.CarriedKg, at + ".carriedKg");
                Close(e["tissue"], kit.Tissue, at + ".tissue");
            }
        }

        [Test]
        public void FootingOnABodyIsTheJs()
        {
            DataNode cases = Golden["footingOn"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                var under = new Underfoot
                {
                    Fighter = new Fighter { Body = new BodyModel { MassKg = SimFiles.Double(c["under"]["mass"]) } },
                    Height = SimFiles.Double(c["under"]["height"]),
                    Radius = SimFiles.Double(c["under"]["radius"]),
                    Normal = Vec(c["under"]["normal"]),
                    Velocity = Vec(c["under"]["velocity"]),
                };
                FootingFound found = Footing.FootingOn(Cfg, under, Vec(c["leg"]), Vec(c["velocity"]), SimFiles.Double(c["legLength"]), SimFiles.Double(c["mass"]), c["flattened"].Bool());
                string at = "footingOn[" + i + "]";
                Same(c["found"]["knock"], found.Knock, at + ".knock");
                Assert.That(found.Slipped, Is.EqualTo(c["found"]["slipped"].Bool()), at + ".slipped");
                Same(c["found"]["height"], found.Height, at + ".height");
                Same(c["found"]["size"], found.Size, at + ".size");
            }
        }

        /// <summary>partUnder reads lyingLow, whose lyingOnFloor (physics.js:8801) is C7.4a's: ignored until joined.</summary>
        [Test]
        public void ThePartUnderASoleIsTheJs() => UnlessPlaceholder(PartUnderCases);

        private static void PartUnderCases()
        {
            World world = Duel();
            DataNode cases = Golden["partUnder"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                int man = (int)c["man"].Number();
                Fighter other = world.Fighters[1 - man];
                Underfoot found = Footing.PartUnder(T, world.Memo, world.Fighters, null, SimFiles.Double(c["x"]), SimFiles.Double(c["z"]), SimFiles.Double(c["sole"]), f => f == other, SimFiles.Double(c["legLength"]));
                string at = "partUnder[" + i + "]";
                if (c["found"].IsNull)
                {
                    Assert.That(found, Is.Null, at);
                    continue;
                }
                Assert.That(found, Is.Not.Null, at);
                DataNode e = c["found"];
                Assert.That(world.Fighters.IndexOf(found.Fighter), Is.EqualTo((int)e["fighter"].Number()), at + ".fighter");
                Assert.That(found.Key, Is.EqualTo(e["key"].Text()), at + ".key");
                Same(e["height"], found.Height, at + ".height");
                Same(e["normal"], found.Normal, at + ".normal");
                Same(e["point"], found.Point, at + ".point");
                Same(e["radius"], found.Radius, at + ".radius");
                Same(e["bottom"], found.Bottom, at + ".bottom");
                Same(e["velocity"], found.Velocity, at + ".velocity");
            }
        }

        [Test]
        public void CapsulesAndTheirEndsAreTheJs()
        {
            World world = Duel();
            for (int m = 0; m < world.Fighters.Count; m++)
            {
                List<CapsuleCacheList> list = Capsules.Of(T, world.Fighters[m]);
                DataNode expected = Golden["capsules"][m];
                Assert.That(list.Count, Is.EqualTo(expected.Count), "capsules[" + m + "]");
                for (int i = 0; i < list.Count; i++)
                {
                    DataNode e = expected[i];
                    string at = "capsules[" + m + "][" + i + "]";
                    Assert.That(list[i].Key, Is.EqualTo(e["key"].Text()), at + ".key");
                    Assert.That(list[i].A, Is.EqualTo(e["a"].Number()), at + ".a");
                    Assert.That(list[i].B, Is.EqualTo(e["b"].Number()), at + ".b");
                    Same(e["radius"], list[i].Radius, at + ".radius");
                    if (e["bLength"].IsNull) Assert.That(list[i].BLength, Is.Null, at + ".bLength");
                    else Same(e["bLength"], list[i].BLength.Value, at + ".bLength");
                    Assert.That(list[i].Leg, Is.EqualTo(e["leg"].IsNull ? (bool?)null : e["leg"].Bool()), at + ".leg");
                    double[][] ends = Capsules.CapsuleEnds(world.Fighters[m], list[i]);
                    Same(e["ends"][0], ends[0], at + ".ends[0]");
                    Same(e["ends"][1], ends[1], at + ".ends[1]");
                }
            }
        }

        [Test]
        public void TheHelmetsSlipUnderABlowIsTheJs()
        {
            World world = Duel();
            DataNode cases = Golden["helmetSlip"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                Fighter fighter = world.Fighters[(int)c["man"].Number()];
                HelmetSlipFound slip = Props.HelmetSlip(Cfg, fighter, new SimEvent { Point = Vec(c["point"]), HeadDeltaV = SimFiles.Double(c["headDeltaV"]) });
                string at = "helmetSlip[" + i + "]";
                if (c["slip"].IsNull)
                {
                    Assert.That(slip, Is.Null, at);
                    continue;
                }
                Assert.That(slip, Is.Not.Null, at);
                Same(c["slip"]["energy"], slip.Energy, at + ".energy");
                Same(c["slip"]["joules"], slip.Joules, at + ".joules");
                Assert.That(slip.Hold, Is.EqualTo(c["slip"]["hold"].Text()), at + ".hold");
                Same(c["slip"]["h"], slip.H, at + ".h");
                Same(c["slip"]["caught"], slip.Caught, at + ".caught");
            }
        }

        [Test]
        public void OutsideTheBaseIsTheJs()
        {
            DataNode cases = Golden["outsideBase"];
            for (int i = 0; i < cases.Count; i++)
                Same(cases[i]["outside"], Balance.OutsideBase(Vec(cases[i]["at"]), Vec(cases[i]["first"]), Vec(cases[i]["second"])), "outsideBase[" + i + "]");
        }
    }
}
