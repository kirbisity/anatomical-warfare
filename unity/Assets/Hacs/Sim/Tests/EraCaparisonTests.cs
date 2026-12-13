using System;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// K-ERA 3 (mac-units-looks.md): the caparison by era. The viewer follows HorseInfo.Caparison when the sim gives 0 or 1; the HORSE record's
    /// caparison byte is the era data's say for the rider's kit (tables/horses.json RIDER_ERA) in HRPL v13, 255 (unset) where it has none.
    /// </summary>
    public class EraCaparisonTests
    {
        private static LiveHostData Data => EraWorlds.HostData.Value;

        private static int Caparison(string kit)
        {
            string faction = (string)JsWalk.Plain(JsRecord.At(JsRecord.Record(Data.T.Outfits.Outfits, kit), "faction"));
            return Data.Era.Caparison(kit, faction);
        }

        [Test]
        public void TheAncientAndTheModernRideBare_TheRestKeepTheViewersSay()
        {
            foreach (string kit in new[] { "romanAuxiliary", "legionary", "hanCavalry", "hanSoldier", "guanYu", "gothNoble", "cataphract", "cuirassier", "lineInfantry", "fireEntry", "swat", "police", "riot", "specialForces", "infantry", "proximity", "boxing", "mma", "casual", "thug", "business", "hiking" })
                Assert.That(Caparison(kit), Is.EqualTo(0), kit + ": a bare warhorse");
            foreach (string kit in new[] { "knight", "joan", "tournament", "templar", "conquistadorPlate", "samurai", "kheshig", "saladin" })
                Assert.That(Caparison(kit), Is.EqualTo(RiderEra.Unset), kit + " keeps the viewer's say");
        }

        [Test]
        public void AKitsOwnEntryIsBeforeItsFactions()
        {
            RiderEra era = RiderEra.Of("{\"tables\":{\"RIDER_ERA\":{\"factions\":{\"f\":{\"caparison\":0}},\"kits\":{\"k\":{\"caparison\":1}}}}}");
            Assert.That(new[] { era.Caparison("k", "f"), era.Caparison("j", "f"), era.Caparison("j", "g"), era.Caparison(null, null) }, Is.EqualTo(new[] { 1, 0, 255, 255 }));
        }

        private static bool Holds(byte[] bytes, byte[] part)
        {
            for (int at = 0; at + part.Length <= bytes.Length; at++)
            {
                int k = 0;
                while (k < part.Length && bytes[at + k] == part[k]) k++;
                if (k == part.Length) return true;
            }
            return false;
        }

        [Test]
        public void TheHorseRecordCarriesItInVersion13Only()
        {
            World world = EraWorlds.Riders();
            int guan = EraWorlds.IndexOf(world, "guanYu");
            IMountView horse = ((IBoutView)world).Mounts[((IFighterView)world.Fighters[guan]).RidingId.Value];
            var bare = new HrplWriter(256);
            HrplHeader.WriteHorse(bare, horse, 0);
            var unset = new HrplWriter(256);
            HrplHeader.WriteHorse(unset, horse);
            byte[] bareBytes = bare.Done(), unsetBytes = unset.Done();
            Assert.That(bareBytes.Length, Is.EqualTo(unsetBytes.Length));
            int differ = 0;
            for (int i = 0; i < bareBytes.Length; i++) if (bareBytes[i] != unsetBytes[i]) differ++;
            Assert.That(differ, Is.EqualTo(1), "only the caparison byte");
            foreach (int version in new[] { 12, 13 })
            {
                var encoder = new LiveEncoder(Data.T, EraWorlds.Riders(), new HrplSpec { Title = "era", Key = "era", Stride = 1 }, Data.Faces, version, Data.Era);
                var out_ = new HrplWriter(1 << 16);
                encoder.WriteHeader(out_, 0);
                byte[] header = out_.Done();
                Assert.That(Holds(header, bareBytes), Is.EqualTo(version == 13), "v" + version + ": Guan Yu's horse is bare");
                Assert.That(Holds(header, unsetBytes), Is.EqualTo(version == 12), "v" + version + ": or unset");
            }
        }
    }
}
