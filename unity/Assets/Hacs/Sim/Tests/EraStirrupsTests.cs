using System;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// K-ERA 2 (mac-units-looks.md): stirrups by era, drawn only. The era of a kit is data (tables/horses.json RIDER_ERA), carried to the viewer in
    /// HRPL v13 (the page's v12 untouched and still the host's default), with the face colour of K-ERA 1.
    /// </summary>
    public class EraStirrupsTests
    {
        private static LiveHostData Data => EraWorlds.HostData.Value;

        private static int Stirrups(string kit)
        {
            string faction = (string)JsWalk.Plain(JsRecord.At(JsRecord.Record(Data.T.Outfits.Outfits, kit), "faction"));
            return Data.Era.Stirrups(kit, faction);
        }

        [Test]
        public void TheRidersBeforeTheStirrupRideWithoutThem()
        {
            // (the brief's: Roman, Han, Xiongnu, Hun, Parthian, and any other rider before about the 4th century AD: the Goths, the gladiators, Guan Yu)
            foreach (string kit in new[] { "legionary", "centurion", "lateRoman", "republicanLegionary", "romanAuxiliary", "hanSoldier", "hanCavalry", "xiongnu", "hun", "hunNoble", "parthianArcher", "cataphract", "goth", "gothNoble", "guanYu", "hoplomachus", "murmillo", "secutor", "retiarius", "thraex", "maximus", "commodus", "lorarius", "scissor" })
                Assert.That(Stirrups(kit), Is.EqualTo(0), kit + ": no stirrups");
            foreach (string kit in new[] { "knight", "joan", "tournament", "templar", "samurai", "oyoroi", "steppeLight", "steppeMedium", "kheshig", "cumanHeavy", "ottomanHeavy", "gaziAlp", "saladin", "mingElite", "mingIronLamellar", "bayara", "ironPagoda", "conquistadorPlate", "cuirassier", "swat", "fireEntry" })
                Assert.That(Stirrups(kit), Is.EqualTo(1), kit + " rides in stirrups");
        }

        [Test]
        public void AKitsOwnEntryIsBeforeItsFactions()
        {
            RiderEra era = RiderEra.Of("{\"tables\":{\"RIDER_ERA\":{\"factions\":{\"f\":{\"stirrups\":false}},\"kits\":{\"k\":{\"stirrups\":true}}}}}");
            Assert.That(new[] { era.Stirrups("k", "f"), era.Stirrups("j", "f"), era.Stirrups("j", "g"), era.Stirrups(null, null) }, Is.EqualTo(new[] { 1, 0, 1, 1 }));
        }

        [Test]
        public void TheEncoderSaysItForTheRidersKit()
        {
            World world = EraWorlds.Riders();
            Assert.That(HrplEra.Stirrups(Data.T, Data.Era, world.Fighters[EraWorlds.IndexOf(world, "guanYu")]), Is.EqualTo(0));
            Assert.That(HrplEra.Stirrups(Data.T, Data.Era, world.Fighters[EraWorlds.IndexOf(world, "hanCavalry")]), Is.EqualTo(0));
            Assert.That(HrplEra.Stirrups(Data.T, Data.Era, world.Fighters[EraWorlds.IndexOf(world, "knight")]), Is.EqualTo(1));
        }

        private static byte[] Header(World world, int version)
        {
            var encoder = new LiveEncoder(Data.T, world, new HrplSpec { Title = "era", Key = "era", Stride = 1 }, Data.Faces, version, Data.Era);
            var out_ = new HrplWriter(1 << 16);
            encoder.WriteHeader(out_, 0);
            return out_.Done();
        }

        [Test]
        public void Version13IsVersion12WithAFaceColourAndAStirrupsByteForEachRider()
        {
            World world = EraWorlds.Riders();
            int riders = 0;
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Mount != null) riders++;
            Assert.That(riders, Is.EqualTo(3), "all three ride");
            byte[] v12 = Header(world, 12);
            byte[] v13 = Header(EraWorlds.Riders(), 13);
            Assert.That(v12[4] | (v12[5] << 8), Is.EqualTo(12), "the page's version word");
            Assert.That(v13[4] | (v13[5] << 8), Is.EqualTo(13), "K-ERA's");
            Assert.That(v13.Length - v12.Length, Is.EqualTo(riders * 5), "u32 face colour and u8 stirrups for each rider");
            // (a version the wire does not speak: the next after the newest, v15 HrplSculpt, which was this probe's 15 before it)
            Assert.Throws<ArgumentOutOfRangeException>(() => Header(EraWorlds.Riders(), HrplSculpt.Version + 1));
        }
    }
}
