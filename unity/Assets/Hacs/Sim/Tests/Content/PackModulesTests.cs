// Slice B6a (its first commit): HACS's pack holds ARMY_THEMES' and SCENARIOS' table objects a world holds by reference (Content/Scenarios/
// PackModules.cs), so the codec resolves a record's rows listed there to the Tables' own objects of the world's classes: a theme's crest and
// badge, a level's Arena with its Works, its Rules, a man's outfit and accessories. Each is checked against the JS's own rows wherever a
// committed record lists one (the codec binds only an object equal to its row); here, that each path resolves to an object of its place's class.
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class PackModulesTests
    {
        private static readonly Tables Packed = HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        [Test]
        public void ArmyThemesAndScenariosResolveToTheEnginesClasses()
        {
            var codec = new SnapshotCodec(Packed);
            Assert.That(codec.TableObjectAt("armythemes.js:ARMY_THEMES.english.every.badge"), Is.InstanceOf<BodyOutfitBadge>());
            Assert.That(codec.TableObjectAt("armythemes.js:ARMY_THEMES.east.every.crest"), Is.InstanceOf<BodyOutfitCrest>());
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.pride.arena"), Is.InstanceOf<Arena>());
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.pride.rules"), Is.InstanceOf<Rules>());
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.pride.fighters[0].outfit"), Is.InstanceOf<BodyOutfit>());
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.pride.fighters[0].outfit.colors"), Is.InstanceOf<BodyOutfitColors>());
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.pride.fighters[0].accessories"), Is.InstanceOf<string[]>());
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.malta.arena.works"), Is.InstanceOf<Works>());
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.agincourt.arena.works.stakes[0]"), Is.InstanceOf<Stake>());
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.cerignola.arena.works.ditches[0].profile[0]"), Is.InstanceOf<double[]>());
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.byeokjegwan.arena.works.soft[0]"), Is.InstanceOf<Soft>());
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.sanyuanli.rules"), Is.InstanceOf<Rules>());
            // subway's floor is props/arenasize.js SUBWAY_ARENA (gen-scenarios.mjs `foreign`): a record lists it there, never here.
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.subway.arena"), Is.InstanceOf<DataNode>());
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.subway.fighters[0].outfit"), Is.InstanceOf<BodyOutfit>());
            // pyongyang's floor is a getter (places/pyongyang.js pyongyangTownTerrain), which the data does not call: B7's place gives it
            // (HacsPack registers through PlacesPack.PlacedModules), so the arena is an Arena holding the place's floor.
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.pyongyang.arena"), Is.InstanceOf<Arena>());
            Assert.That(codec.TableObjectAt("scenarios.js:SCENARIOS.pyongyang.arena.terrain"), Is.InstanceOf<Hacs.Sim.Physics.TerrainData>());
        }
    }
}
