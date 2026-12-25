using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// A battle as the player set it up (muster.js: his armies, where he put them, the man he plays) travels from the menu's request
    /// (<see cref="GameRequest.MusterJson"/>) to the host's entry (GameEntry.Muster) to the bout it starts (BoutSetup.Muster): plain data all the way.
    /// </summary>
    public class MusterRequestTests
    {
        private const string Battle = "agincourt";
        private static GameContent Content => SetupFixture.Content;

        /// <summary>
        /// A muster as musterview.js onStart hands it back: three men a side (each side's first unit, each man his own seed), the red side put by hand
        /// at <paramref name="redPlaces"/> (the blue side drawn up by its level: null), the man played the second of blue.
        /// </summary>
        private static string MusterJson(double[][] redPlaces, bool lead = true)
        {
            ScenarioLevel level = Content.Scenarios.BattleOf(Battle);
            var o = new StringBuilder("{\"cast\":{");
            foreach (string corner in new[] { "red", "blue" })
            {
                SetupUnit unit = Content.Muster.UnitsOf(level, corner)[0];
                o.Append(corner == "red" ? "" : ",").Append('"').Append(corner).Append("\":[");
                for (int i = 0; i < 3; i++) o.Append(i == 0 ? "" : ",").Append(BodyInputsJson.Of(unit.MakeWith(Rng.Seeded(10 + i))));
                o.Append(']');
            }
            o.Append("},\"places\":{\"red\":[");
            for (int i = 0; i < redPlaces.Length; i++) o.Append(i == 0 ? "" : ",").Append('[').Append(redPlaces[i][0].ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(redPlaces[i][1].ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(']');
            o.Append("],\"blue\":null}");
            if (lead) o.Append(",\"lead\":{\"corner\":\"blue\",\"index\":1}");
            return o.Append('}').ToString();
        }

        private static double[][] PlacesInRedZone()
        {
            SideZone zone = SideZone.Of(Content, Battle, "red");
            double x = (zone.MinX + zone.MaxX) / 2;
            return new[] { new[] { x, -6.0 }, new[] { x, 0.0 }, new[] { x, 6.0 } };
        }

        // ---- the request's JSON ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void ARequestsMuster_RoundTripsThroughItsJson_AndRidesInTheEntry()
        {
            string muster = "{\"cast\":{\"red\":[{\"name\":\"A\"}],\"blue\":[]},\"places\":{\"red\":[[-3,1.5]],\"blue\":null},\"lead\":{\"corner\":\"red\",\"index\":0}}";
            GameRequest request = GameRequest.Battle(Battle, seed: 7, playAs: 1, musterJson: muster);
            Assert.That(request.MusterJson, Is.EqualTo(muster));

            GameRequest back = GameRequest.FromJson(request.ToJson());
            Assert.That(back.MusterJson, Is.EqualTo(muster), "the save keeps it");
            Assert.That(back.ToJson(), Is.EqualTo(request.ToJson()));
            Assert.That(back.Mode, Is.EqualTo(GameModeKeys.Battle));
            Assert.That(back.Key, Is.EqualTo(Battle));
            Assert.That(back.Seed, Is.EqualTo(7));
            Assert.That(back.PlayAs, Is.EqualTo(1));

            string entry = request.EntryJson();
            Assert.That(entry, Is.EqualTo("{\"mode\":\"battle\",\"key\":\"agincourt\",\"muster\":" + muster + "}"));
            Assert.That(GameEntry.Parse(entry).Json(), Is.EqualTo(entry), "the host's entry writes back what it read");
        }

        [Test]
        public void ARequestWithoutAMuster_CarriesNone()
        {
            GameRequest request = GameRequest.Battle(Battle);
            Assert.That(request.MusterJson, Is.Null);
            Assert.That(request.EntryJson(), Is.EqualTo("{\"mode\":\"battle\",\"key\":\"agincourt\"}"));
            Assert.That(request.ToJson(), Does.Not.Contain("muster"));
            Assert.That(GameRequest.FromJson(request.ToJson()).MusterJson, Is.Null);
            Assert.That(GameEntry.Parse(request.EntryJson()).Muster, Is.Null);
        }

        [Test]
        public void AMusterThatIsNoObject_IsRefusedWhereTheEntryIsMade()
        {
            GameRequest request = GameRequest.Battle(Battle, musterJson: "[1,2]");
            Assert.That(() => request.EntryJson(), Throws.Exception);
        }

        // ---- the entry's muster -------------------------------------------------------------------------------------------------------------------

        [Test]
        public void AMusterIsReadAsTheEnginesSetup_ItsCastItsPlacesItsLead()
        {
            MusterSetup muster = GameMusters.Read(Data.ParseJson(MusterJson(PlacesInRedZone()), "muster"));
            Assert.That(muster.Cast["red"].Count, Is.EqualTo(3));
            Assert.That(muster.Cast["blue"].Count, Is.EqualTo(3));
            Assert.That(muster.Places["red"].Count, Is.EqualTo(3));
            Assert.That(muster.Places["red"][2][1], Is.EqualTo(6));
            Assert.That(muster.Places["blue"], Is.Null, "a side drawn up by its level has no places");
            Assert.That(muster.Lead["corner"].Text(), Is.EqualTo("blue"));
            Assert.That(muster.Lead["index"].Number(), Is.EqualTo(1));
            Assert.That(GameMusters.Read(Data.ParseJson(MusterJson(PlacesInRedZone(), lead: false), "muster")).Lead.Truthy, Is.False, "no lead: none named");
        }

        [Test]
        public void AMusterThatIsNoMuster_IsThrownNamingWhy()
        {
            Assert.That(() => GameMusters.Read(Data.ParseJson("{}", "m")), Throws.ArgumentException.With.Message.Contain("cast"));
            Assert.That(() => GameMusters.Read(Data.ParseJson("{\"cast\":{\"red\":[]}}", "m")), Throws.ArgumentException.With.Message.Contain("blue"));
            Assert.That(() => GameMusters.Read(Data.ParseJson("{\"cast\":{\"red\":[],\"blue\":[]},\"places\":{\"red\":[[1,2]]}}", "m")), Throws.ArgumentException.With.Message.Contain("places"));
            Assert.That(() => GameMusters.Read(Data.ParseJson("{\"cast\":{\"red\":[],\"blue\":[]},\"lead\":{\"corner\":\"red\"}}", "m")), Throws.ArgumentException.With.Message.Contain("lead"));
        }

        [Test]
        public void AMusterOnAnythingButABattleCard_IsRefused()
        {
            var entry = new GameEntry { Mode = GameModes.Custom, Muster = Data.ParseJson(MusterJson(PlacesInRedZone()), "muster") };
            Assert.That(() => GameEntries.Create(entry, 1, Content), Throws.ArgumentException.With.Message.Contain("muster"));
        }

        // ---- end to end: the request starts a battle whose men stand where the muster put them --------------------------------------------------

        [Test]
        public void ARequestWithAMuster_StartsABattleWhoseMenStandWhereTheMusterPutThem()
        {
            double[][] places = PlacesInRedZone();
            GameRequest request = GameRequest.Battle(Battle, seed: 3, playAs: 0, musterJson: MusterJson(places));
            GameEntry entry = GameEntry.Parse(request.EntryJson());
            GameBout bout = GameEntries.Create(entry, request.Seed, Content, null, request.PlayAs);

            var red = new List<Fighter>();
            var blue = new List<Fighter>();
            foreach (Fighter f in bout.World.Fighters)
                (f.Corner == "red" ? red : blue).Add(f);
            Assert.That(red.Count, Is.EqualTo(3), "the muster's three, not the card's own army");
            Assert.That(blue.Count, Is.EqualTo(3));
            Assert.That(bout.Setup.Muster, Is.InstanceOf<MusterSetup>());

            // The red side was put by hand: each man stands at his place (x, z by the place's plan, SimSpace.Plan: right of the sheet's middle, right of the field's), to the room a man's own body makes of it.
            for (int i = 0; i < 3; i++)
            {
                double x = red[i].X[P.Pelvis * 3], z = SimSpace.Plan(red[i].X[P.Pelvis * 3 + 2]);
                Assert.That(x, Is.EqualTo(places[i][0]).Within(1.0), "red man " + i + " stands at his place's depth");
                Assert.That(z, Is.EqualTo(places[i][1]).Within(1.0), "red man " + i + " stands at his place's width");
            }
            Assert.That(SimSpace.Plan(red[0].X[P.Pelvis * 3 + 2]), Is.LessThan(SimSpace.Plan(red[1].X[P.Pelvis * 3 + 2])), "in the order he put them");
            Assert.That(SimSpace.Plan(red[1].X[P.Pelvis * 3 + 2]), Is.LessThan(SimSpace.Plan(red[2].X[P.Pelvis * 3 + 2])));
            foreach (Fighter f in blue) Assert.That(f.X[P.Pelvis * 3], Is.GreaterThan(0), "the side drawn up by its level stands on its own side");
        }

        [Test]
        public void TheMustersPlaces_MoveTheMen_AsTheirPlacesDo()
        {
            double[][] places = PlacesInRedZone();
            double[][] shifted = { new[] { places[0][0], places[0][1] + 3 }, places[1], places[2] };
            double ZOfFirstRed(string muster)
            {
                GameBout bout = GameEntries.Create(GameEntry.Parse(GameRequest.Battle(Battle, musterJson: muster).EntryJson()), 3, Content);
                foreach (Fighter f in bout.World.Fighters) if (f.Corner == "red") return SimSpace.Plan(f.X[P.Pelvis * 3 + 2]);
                throw new InvalidOperationException("no red man");
            }
            double a = ZOfFirstRed(MusterJson(places)), b = ZOfFirstRed(MusterJson(shifted));
            Assert.That(b - a, Is.EqualTo(3).Within(0.5), "the man put three metres further across stands three metres further across");
        }

        [Test]
        public void TheMustersLead_IsTheManPlayed_HisSideTaken()
        {
            GameRequest request = GameRequest.Battle(Battle, seed: 3, playAs: 0, musterJson: MusterJson(PlacesInRedZone()));
            GameBout bout = GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);
            Assert.That(bout.Setup.General.Corner, Is.EqualTo("blue"), "the lead's side, though the request said red");
            Assert.That(bout.Setup.General.Index, Is.EqualTo(1));
            int played = bout.PlayerOf(request.PlayAs);
            var blue = new List<Fighter>();
            foreach (Fighter f in bout.World.Fighters) if (f.Corner == "blue") blue.Add(f);
            Assert.That(played, Is.EqualTo(blue[1].Id), "the second of blue");

            // No lead named: the side asked for, its default general (the card's own way).
            GameRequest none = GameRequest.Battle(Battle, seed: 3, playAs: 0, musterJson: MusterJson(PlacesInRedZone(), lead: false));
            GameBout plain = GameEntries.Create(GameEntry.Parse(none.EntryJson()), none.Seed, Content, null, none.PlayAs);
            Assert.That(plain.Setup.General.Corner, Is.EqualTo("red"));
        }

        [Test]
        public void ACardWithNoMuster_StillMakesItsOwnArmies()
        {
            GameBout bout = GameEntries.Create(GameEntry.Parse(GameRequest.Battle(Battle).EntryJson()), 3, Content, null, 0);
            Assert.That(bout.Setup.Muster, Is.Null);
            Assert.That(bout.World.Fighters.Count, Is.GreaterThan(6), "Agincourt's own armies are larger than the three a side the muster sets");
        }
    }
}
