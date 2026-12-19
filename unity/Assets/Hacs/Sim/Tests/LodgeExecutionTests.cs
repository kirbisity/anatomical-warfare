// The user's call (2026-12-01): after a big deflection an execution's point stays in the gap it went through (lodge.js executionLodges, lodgeBlade
// `force`), riding the part it is in; the viewer draws it from the loose packet (LooseWeapons).
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class LodgeExecutionTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly WorldContent Content = WorldContent.Load(T);

        private static World Duel(string style)
        {
            BodyInputs inputs = BodyInputsClone.Of(T.Body.Presets["heavy"]);
            inputs.Style = style;
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = inputs, Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            return Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
        }

        private static Punch Executing(Fighter man, string mode)
        {
            var punch = new Punch { Finisher = new PunchFinisher { Zone = "sights" } };
            man.Finisher = new Finisher { Execution = true, Mode = mode, Punch = punch };
            return punch;
        }

        [Test]
        public void AnExecutionsPointThroughTheHeadOrBodyIsLeftInIt()
        {
            World world = Duel("longsword");
            Fighter man = world.Fighters[0];
            Punch punch = Executing(man, "thrust");
            Assert.That(Lodge.ExecutionLodges(man, punch, man.Weapon, "head", 120, 0), Is.True, "through the visor's slit");
            Assert.That(Lodge.ExecutionLodges(man, punch, man.Weapon, "trunk", 120, 0), Is.True, "through the armpit's gap");
            Assert.That(Lodge.ExecutionLodges(man, punch, man.Weapon, "lThigh", 120, 0), Is.False, "a limb is not the gap");
            Assert.That(Lodge.ExecutionLodges(man, punch, man.Weapon, "head", 0.2, 0), Is.False, "a point that did not go in");
            Assert.That(Lodge.ExecutionLodges(man, punch, man.Weapon, "head", 120, 300), Is.False, "an edge's cut");
            Punch across = Executing(man, "swing");
            Assert.That(Lodge.ExecutionLodges(man, across, man.Weapon, "head", 120, 0), Is.False, "an execution drawn across, not thrust");
        }

        [Test]
        public void ADroppedWeaponLyingOnTheGroundIsSentMarkedDropped()
        {
            World world = Duel("longsword");
            string kind = world.Fighters[0].Weapon.Kind;
            world.Debris.Add(new Debris { Id = world.Debris.Count, Kind = "weapon", Weapon = kind, X = new double[] { 2, 0.05, 1 }, Q = new double[] { 0, 0, 0, 1 } });
            LooseWeapons.Json(T, world, out int stuckOnly);
            Assert.That(stuckOnly, Is.EqualTo(0));
            string text = LooseWeapons.Json(T, world, true, out int all);
            Assert.That(all, Is.EqualTo(1));
            Assert.That(text, Does.Contain("\"d\":1"));
            world.Debris[0].Taken = true;
            LooseWeapons.Json(T, world, true, out int taken);
            Assert.That(taken, Is.EqualTo(0));
        }

        [Test]
        public void TheDroppedWeaponsSentAreCappedToTheNewestAndTheWorldKeepsAll()
        {
            World world = Duel("longsword");
            string kind = world.Fighters[0].Weapon.Kind;
            int extra = 10;
            for (int i = 0; i < LooseWeapons.MostDropped + extra; i++)
                world.Debris.Add(new Debris { Id = world.Debris.Count, Kind = "weapon", Weapon = kind, X = new double[] { i, 0.05, 1 }, Q = new double[] { 0, 0, 0, 1 } });
            string text = LooseWeapons.Json(T, world, true, out int sent);
            Assert.That(sent, Is.EqualTo(LooseWeapons.MostDropped));
            Assert.That(world.Debris.Count, Is.EqualTo(LooseWeapons.MostDropped + extra), "the world's record stays whole");
            Assert.That(text, Does.Not.Contain("\"o\":[" + (extra - 1) + ","), "the oldest are cut");
            Assert.That(text, Does.Contain("\"o\":[" + (LooseWeapons.MostDropped + extra - 1) + ","), "the newest stays");
        }

        [Test]
        public void ALodgedWeaponIsSentWhereItStandsInTheWound()
        {
            World world = Duel("longsword");
            Fighter man = world.Fighters[0];
            string kind = man.Weapon.Kind;
            WeaponSpec spec = JsObj.At(T.Weapons.Weapons, kind);
            Assert.That(LooseWeapons.Json(T, world, out int none), Is.EqualTo("{\"w\":[]}"));
            Assert.That(none, Is.EqualTo(0));
            // (a blade standing upright, its middle at (1, 1.5, 0): the grip half of what is out of the hand below the middle)
            world.Debris.Add(new Debris { Id = world.Debris.Count, Kind = "weapon", Weapon = kind, X = new double[] { 1, 1.5, 0 }, Q = new double[] { 0, 0, 0, 1 }, Stuck = new Stuck() });
            string text = LooseWeapons.Json(T, world, out int one);
            double grip = 1.5 - (spec.Length.Value - spec.Handle.Value) / 2;
            Assert.That(one, Is.EqualTo(1));
            Assert.That(text, Does.Contain("\"k\":\"" + kind + "\""));
            Assert.That(text, Does.Contain("\"o\":[1,"
                + System.Math.Round(grip, 4).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)));
            // (one lying loose, or taken up, is not in a wound)
            world.Debris.Add(new Debris { Id = world.Debris.Count, Kind = "weapon", Weapon = kind, X = new double[] { 0, 0, 0 }, Q = new double[] { 0, 0, 0, 1 } });
            LooseWeapons.Json(T, world, out int still);
            Assert.That(still, Is.EqualTo(1));
            world.Debris[0].Taken = true;
            LooseWeapons.Json(T, world, out int taken);
            Assert.That(taken, Is.EqualTo(0));
        }
    }
}
