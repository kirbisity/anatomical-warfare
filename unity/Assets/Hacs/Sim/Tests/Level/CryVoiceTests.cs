// Slice B3-S: the voice readers the simulation times a scream in flight by (Physics/CryVoice.cs: audio/sfx/voice.js crySex, cryPersonal,
// cryRate; audio/cries.js voiceOfFighter, flightScreamSeconds) against the JS (Tests/Golden/cry-voice.json, written by
// unity/Tools~/golden/cry-voice.mjs), EXACT by float64 bits: cryPersonal over ids, cryRate over a grid of voices and jitters (sfxClamp's
// bounds, the young and the old), and each man's voice and scream of worlds the source makes from presets (men, women, the young, the old, a
// machine). test/fleescream.test.js:55's bound on the scream (within 15% of the take) is a level-mode run's; its seconds are these.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class CryVoiceTests
    {
        private static readonly Tables T = HorsesFixture.T;
        private static readonly DataNode Golden = SimFiles.Golden("cry-voice");

        private static void Bits(double actual, DataNode want, string where) =>
            Assert.That(System.BitConverter.DoubleToInt64Bits(actual), Is.EqualTo(SimFiles.Bits(want)), where + ": " + actual + " against " + want.Text());

        [Test]
        public void CrySex()
        {
            DataNode sexes = Golden["sexes"];
            for (int i = 0; i < sexes.Count; i++)
                Assert.That(CryVoice.CrySex(sexes[i]["sex"].IsNull ? null : sexes[i]["sex"].Text()), Is.EqualTo(sexes[i]["voice"].Text()));
        }

        [Test]
        public void CryPersonal()
        {
            DataNode personal = Golden["personal"];
            for (int i = 0; i < personal.Count; i++)
                Bits(CryVoice.CryPersonal((int)personal[i]["id"].Number()), personal[i]["share"], "id " + personal[i]["id"].Number());
        }

        [Test]
        public void CryRate()
        {
            DataNode rates = Golden["rates"];
            Assert.That(rates.Count, Is.GreaterThan(0));
            for (int i = 0; i < rates.Count; i++)
            {
                DataNode r = rates[i];
                var voice = new CryVoiceOf(r["sex"].Text(), SimFiles.Double(r["height"]), SimFiles.Double(r["mass"]), SimFiles.Double(r["age"]), 0.5, (int)r["id"].Number(), false);
                Bits(CryVoice.CryRate(voice, SimFiles.Double(r["jitter"])), r["rate"], "rate " + i);
            }
        }

        [Test]
        public void EachMansVoiceAndScream()
        {
            DataNode fighters = Golden["fighters"];
            Assert.That(fighters.Count, Is.GreaterThan(0));
            World world = null;
            string made = null;
            for (int i = 0; i < fighters.Count; i++)
            {
                DataNode f = fighters[i];
                DataNode presets = f["presets"];
                string key = f["seed"].Number() + ":" + presets[0].Text() + "," + presets[1].Text();
                if (key != made)
                {
                    var entries = new List<WorldEntry>();
                    for (int k = 0; k < presets.Count; k++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[presets[k].Text()]), Corner = k % 2 == 1 ? "blue" : "red" });
                    // (A duel: one man a side, so armycost.js kitLevel's pick of a general is his whatever his level.)
                    world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = (uint)f["seed"].Number(), KitLevel = _ => 0 });
                    made = key;
                }
                Fighter man = world.Fighters[(int)f["index"].Number()];
                string where = f["preset"].Text() + " (world " + key + ")";
                CryVoiceOf voice = CryVoice.VoiceOfFighter(man);
                Assert.That(voice.Sex, Is.EqualTo(f["sex"].Text()), where + " sex");
                Bits(voice.Height, f["height"], where + " height");
                Bits(voice.Mass, f["mass"], where + " mass");
                Bits(voice.Age, f["age"], where + " age");
                Bits(voice.Strength, f["strength"], where + " strength");
                Assert.That(voice.Id, Is.EqualTo((int)f["id"].Number()), where + " id");
                Assert.That(voice.Machine, Is.EqualTo(f["machine"].Bool()), where + " machine");
                Bits(CryVoice.FlightScreamSeconds(man), f["seconds"], where + " seconds");
            }
        }
    }
}
