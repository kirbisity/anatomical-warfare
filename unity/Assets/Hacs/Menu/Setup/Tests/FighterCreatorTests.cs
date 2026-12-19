using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The Deadliest Warrior character creator (FighterCreator): a test for each step (who, body, kit, ready), the edit and delete of a fighter made, and
    /// an end-to-end one from the creator's request to the bout the fighter fights.
    /// </summary>
    public class FighterCreatorTests
    {
        private static GameContent Content => SetupFixture.Content;

        private sealed class Desk
        {
            public string Stored;
            public VersusFighters Fighters = VersusFighters.Of(Content);
            public MyFighters Mine;
            public FighterCreator Creator;

            public Desk()
            {
                Mine = Fighters.Saves(() => Stored, text => Stored = text);
                Creator = Fighters.Creator(Mine);
            }
        }

        private static GameBout Bout(GameRequest request)
        {
            GameRequest again = GameRequest.FromJson(request.ToJson());
            return GameEntries.Create(GameEntry.Parse(again.EntryJson()), again.Seed, Content, null, again.PlayAs);
        }

        private static BoutEntry Man(GameBout bout, string corner)
        {
            foreach (BoutEntry entry in bout.Setup.Entries) if (entry.Corner == corner) return entry; // js-for-of
            return null;
        }

        [Test]
        public void StepWho_NameAndTheManHeIsMadeFrom_ArePlainChoices()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            Assert.That(FighterCreator.Steps, Is.EqualTo(new[] { "who", "body", "eating", "training", "style", "arms", "gear", "look", "hair", "ready" }), "the web's ten steps (menu.js)");
            Assert.That(c.Cultures.Count, Is.GreaterThan(1));
            int total = 0;
            foreach (CreatorCulture culture in c.Cultures) { Assert.That(culture.Label, Is.Not.Empty); total += culture.Fighters.Count; }
            Assert.That(total, Is.EqualTo(d.Fighters.Fighters.Count), "every roster man is of one people");

            c.Name = "";
            Assert.That(c.Name, Is.EqualTo("Fighter"), "no name typed: 'Fighter', not required (menu.js: name.value || 'Fighter')");
            Assert.That(c.Ready, Is.True);
            Assert.That(c.Build().Saved.Title, Is.EqualTo("Fighter"));
            c.Name = "  Brynjar  ";
            Assert.That(c.Name, Is.EqualTo("Brynjar"));
            c.Name = new string('x', 80);
            Assert.That(c.Name.Length, Is.EqualTo(FighterCreator.NameMost));
            c.Name = "Brynjar";
            Assert.That(c.Ready, Is.True);

            CreatorCulture other = c.Cultures[c.Cultures.Count - 1];
            Assert.That(c.UseCulture(other.Key), Is.True);
            Assert.That(c.CultureKey, Is.EqualTo(other.Key));
            Assert.That(c.Base, Is.EqualTo(other.Fighters[0]));
            Assert.That(c.Name, Is.EqualTo("Brynjar"), "the name stays when the man is changed");
            Assert.That(c.UseCulture("no such people"), Is.False);
            Assert.That(c.UseBase(-1), Is.False);
            Assert.That(c.UseBase(d.Fighters.Fighters.Count), Is.False);
            Assert.That(c.UseBase(0), Is.True);
        }

        [Test]
        public void StepBody_IsHeldToItsRanges_AndFightsAsSet()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            c.Name = "Tall one";
            c.SetAge(5); Assert.That(c.Age, Is.EqualTo(FighterCreator.AgeLeast));
            c.SetAge(300); Assert.That(c.Age, Is.EqualTo(FighterCreator.AgeMost));
            c.SetHeight(100); Assert.That(c.HeightCm, Is.EqualTo(FighterCreator.HeightLeast));
            c.SetHeight(250); Assert.That(c.HeightCm, Is.EqualTo(FighterCreator.HeightMost));
            c.SetExercise(7); Assert.That(c.Exercise, Is.EqualTo(1));
            c.SetCalories(10); Assert.That(c.Calories, Is.EqualTo(c.Eating.Least), "held to the range his own body has");
            Assert.That(c.SetFrame("huge"), Is.False);
            Assert.That(c.SetFrame("large"), Is.True);

            c.SetAge(40); c.SetHeight(199); c.SetExercise(0.8); c.SetCalories(3200);
            SavedFighter saved = c.Build().Saved;
            Assert.That(saved.Inputs.Get("age").Num, Is.EqualTo(40));
            Assert.That(saved.Inputs.Get("heightCm").Num, Is.EqualTo(199));
            Assert.That(saved.Inputs.Get("exercise").Num, Is.EqualTo(0.8));
            Assert.That(saved.Inputs.Get("calories").Num, Is.EqualTo(3200));
            Assert.That(saved.Inputs.TextOf("frame"), Is.EqualTo("large"));

            c.UseBase(1);
            Assert.That(c.Build().Saved.Inputs.Get("heightCm")?.Num, Is.Not.EqualTo(199), "a new man starts with his own body");
        }

        [Test]
        public void StepKit_IsTheContentsOwnChoices_AndWhatIsChosenIsHis()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            c.Name = "Kit man";
            int at = -1;
            for (int i = 0; i < d.Fighters.Fighters.Count && at < 0; i++)
            {
                Assert.That(c.UseBase(i), Is.True);
                if (c.Kit.Styles.Count > 1) at = i;
            }
            Assert.That(at, Is.GreaterThanOrEqualTo(0), "a man whose kit offers another way to fight");

            KitLook look = c.Kit;
            KitArmour other = null;
            foreach (KitArmour armour in look.Armours) if (!armour.Is(look.Worn.Kind, look.Worn.Key)) { other = armour; break; } // js-for-of
            if (other != null) { Assert.That(c.Wear(other), Is.True); Assert.That(c.Kit.Worn.Is(other.Kind, other.Key), Is.True); }
            Assert.That(c.Wear(new KitArmour("no-kind", "no-key", "x")), Is.False, "an armour not his kit's is refused");

            KitArm style = null;
            foreach (KitArm each in c.Kit.Styles) if (each.Key != c.Kit.Style) { style = each; break; } // js-for-of
            Assert.That(style, Is.Not.Null);
            Assert.That(c.SetStyle(style.Key), Is.True);
            Assert.That(c.Kit.Style, Is.EqualTo(style.Key));
            Assert.That(c.SetStyle("no-such-style"), Is.False);
            if (other != null) Assert.That(c.Kit.Worn.Is(other.Kind, other.Key), Is.True, "the armour stays when the weapon is chosen");

            if (c.Kit.Seconds.Count > 0)
            {
                Assert.That(c.SetSecond("none"), Is.True);
                Assert.That(c.Kit.Second, Is.EqualTo("none"));
                Assert.That(c.SetSecond("no-such-second"), Is.False);
            }

            FighterPick built = c.Build();
            Assert.That(d.Fighters.Kits.Look(built).Style, Is.EqualTo(style.Key));
        }

        [Test]
        public void StepReady_KeepsHim_InMyFighters_UnderHisName_AndATakenNameGetsANumber()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            c.Name = "";
            Assert.That(c.Save(), Is.EqualTo("Fighter"), "a fighter with no name is kept as 'Fighter' (menu.js)");
            Assert.That(d.Mine.Names(), Is.EqualTo(new[] { "Fighter" }));
            Assert.That(c.Delete("Fighter"), Is.True);
            Assert.That(d.Mine.Names(), Is.Empty);
            c.Start();
            c.Name = "Aldric";
            string first = c.Save();
            Assert.That(first, Is.EqualTo("Aldric"));
            Assert.That(d.Mine.Names(), Is.EqualTo(new[] { "Aldric" }));
            Assert.That(d.Mine.Kept("Aldric").Saved.Title, Is.EqualTo("Aldric"));
            Assert.That(c.Mine(), Is.EqualTo(new[] { "Aldric" }));

            c.Start();
            c.Name = "Aldric";
            Assert.That(c.Save(), Is.EqualTo("Aldric 2"));
            Assert.That(d.Mine.Names().Count, Is.EqualTo(2));
        }

        [Test]
        public void AFighterMade_IsEdited_RenamedAndDeleted()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            c.Name = "Edric";
            c.SetHeight(160);
            c.SetAge(33);
            Assert.That(c.Save(), Is.EqualTo("Edric"));

            // a new desk over the same store, as the screen comes back to it
            FighterCreator again = d.Fighters.Creator(d.Mine);
            Assert.That(again.Editing("nobody"), Is.False);
            Assert.That(again.Editing("Edric"), Is.True);
            Assert.That(again.Name, Is.EqualTo("Edric"));
            Assert.That(again.HeightCm, Is.EqualTo(160));
            Assert.That(again.Age, Is.EqualTo(33));
            Assert.That(again.EditingName, Is.EqualTo("Edric"));

            again.Name = "Edrick";
            again.SetHeight(190);
            Assert.That(again.Save(), Is.EqualTo("Edrick"));
            Assert.That(d.Mine.Names(), Is.EqualTo(new[] { "Edrick" }), "the fighter is replaced, not copied");
            Assert.That(d.Mine.Kept("Edrick").Saved.Inputs.Get("heightCm").Num, Is.EqualTo(190));
            Assert.That(d.Mine.Kept("Edrick").Saved.Inputs.Get("age").Num, Is.EqualTo(33), "what was not touched is kept");

            Assert.That(again.Delete("nobody"), Is.False);
            Assert.That(again.Delete("Edrick"), Is.True);
            Assert.That(d.Mine.Names(), Is.Empty);
            Assert.That(again.EditingName, Is.Null);
        }

        [Test]
        public void AFighterMade_GoesFromTheRequestToTheBout_AsEitherCorner()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            c.UseBase(d.Fighters.IndexOf("plate"));
            c.Name = "Giant of the plate";
            c.SetHeight(205);
            c.SetAge(30);
            KitLook look = c.Kit;
            KitArmour other = null;
            foreach (KitArmour armour in look.Armours) if (!armour.Is(look.Worn.Kind, look.Worn.Key)) { other = armour; break; } // js-for-of
            if (other != null) c.Wear(other);
            string name = c.Save();
            Assert.That(name, Is.Not.Null);

            FighterPick made = d.Mine.Kept(name);
            Assert.That(made, Is.Not.Null, "he is in the versus lists (My fighters)");
            foreach (bool asRed in new[] { true, false })
            {
                FighterPick foe = FighterPick.Roster(d.Fighters.IndexOf("tosei"));
                GameRequest request = asRed ? d.Fighters.Request(made, foe, 5) : d.Fighters.Request(foe, made, 5);
                Assert.That(request.Title, Does.Contain("Giant of the plate"));
                GameBout bout = Bout(request);
                var red = 0; var blue = 0;
                foreach (var f in bout.World.Fighters) { if (f.Corner == "red") red++; else blue++; }
                Assert.That(red, Is.EqualTo(1));
                Assert.That(blue, Is.EqualTo(1));
                BoutEntry man = Man(bout, asRed ? "red" : "blue");
                Assert.That(man.Inputs.HeightCm, Is.EqualTo(205), "he fights as made");
                Assert.That(man.Inputs.Age, Is.EqualTo(30));
                if (other != null) Assert.That(man.Inputs.Outfit.Kind, Is.EqualTo(other.Kind));
            }
        }
    }
}
