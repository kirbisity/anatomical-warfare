// Slice B7: Content/Places/PyongyangTown.cs against the data it reads (PyongyangTables.g.cs, gen-pyongyang.mjs from the live module): the
// town fight's floor is the place's solids moved by -PY_TOWN_FIGHT.at (pyongyang.js:909-910), and each solid's keys land in their own fields
// (pyongyang.js:842 pyongyangSolids, terrain.js's solid keys). The review's mutations m1 (the move's sign) and m2 (from and to swapped) as tests.
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Places
{
    public class PyongyangTownTests
    {
        private static Config Cfg() => Tables.Load(name => SimFiles.Read("Data", name)).Config;

        /// <summary>pyongyang.js:906-912: `{ ...solid, at: [solid.at[0] - x, solid.at[1] - z] }` with [x, z] = PY_TOWN_FIGHT.at, compiled in order.</summary>
        [Test]
        public void TheTownFloorIsThePlacesSolidsMovedByTheTownFightsAt()
        {
            var town = new PyongyangTown(PyongyangTables.Load());
            DataNode solids = town.Tables.Tables["SOLIDS"];
            double[] by = town.TownFightAt;
            Assert.That(by, Is.EqualTo(new double[] { 60, 0 }), "pyongyang-city.js:41 PY_TOWN_FIGHT.at");
            TerrainData floor = town.TownTerrain(Cfg());
            Assert.That(floor.Solids.Count, Is.EqualTo(solids.Count));
            for (int i = 0; i < solids.Count; i++)
            {
                Assert.That(floor.Solids[i].Cx, Is.EqualTo(solids[i]["at"][0].Number() - by[0]), "solids[" + i + "] x");
                Assert.That(floor.Solids[i].Cz, Is.EqualTo(solids[i]["at"][1].Number() - by[1]), "solids[" + i + "] z");
            }
            Assert.That(town.TownTerrain(Cfg()), Is.SameAs(floor), "made once (pyongyang.js:907 pyTownTerrainMade)");
        }

        /// <summary>pyongyang.js:842: every key a solid holds read into its own field; a ramp's from and to are not one another's.</summary>
        [Test]
        public void EachSolidsKeysAreReadIntoTheirOwnFields()
        {
            var town = new PyongyangTown(PyongyangTables.Load());
            DataNode data = town.Tables.Tables["SOLIDS"];
            List<SolidSpec> solids = town.Solids();
            double? Num(DataNode n, string key) => n.Has(key) ? n[key].Number() : (double?)null;
            int rising = 0;
            for (int i = 0; i < data.Count; i++)
            {
                DataNode n = data[i];
                string at = "solids[" + i + "].";
                Assert.That(solids[i].Kind, Is.EqualTo(n["kind"].Text()), at + "kind");
                Assert.That(solids[i].From, Is.EqualTo(Num(n, "from")), at + "from");
                Assert.That(solids[i].To, Is.EqualTo(Num(n, "to")), at + "to");
                Assert.That(solids[i].Top, Is.EqualTo(Num(n, "top")), at + "top");
                Assert.That(solids[i].Bottom, Is.EqualTo(Num(n, "bottom")), at + "bottom");
                Assert.That(solids[i].Steps, Is.EqualTo(Num(n, "steps")), at + "steps");
                Assert.That(solids[i].Rise, Is.EqualTo(Num(n, "rise")), at + "rise");
                Assert.That(solids[i].Yaw, Is.EqualTo(Num(n, "yaw")), at + "yaw");
                if (n.Has("from") && n.Has("to") && n["from"].Number() != n["to"].Number()) rising++;
            }
            Assert.That(rising, Is.GreaterThan(0), "the place holds ramps that rise from one height to another");
        }
    }
}
