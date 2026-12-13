using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// What a Deadliest Warrior fighter brings (VersusKits): riding offered where the fighter can ride, the armour choices of his people, and the adjusted
    /// fighter kept in My fighters; each carried on the request to a bout that has the man as chosen.
    /// </summary>
    public class VersusKitsTests
    {
        private static GameContent Content => SetupFixture.Content;

        private static VersusFighters Fighters => VersusFighters.Of(Content);

        private static VersusKits Kits => VersusKits.Of(Fighters, Content);

        private static GameBout Bout(GameRequest request)
        {
            GameRequest again = GameRequest.FromJson(request.ToJson()); // (through its JSON, as the router hands it on)
            return GameEntries.Create(GameEntry.Parse(again.EntryJson()), again.Seed, Content, null, again.PlayAs);
        }

        private static BoutEntry Man(GameBout bout, string corner)
        {
            foreach (BoutEntry entry in bout.Setup.Entries) if (entry.Corner == corner) return entry; // js-for-of
            return null;
        }

        private static int First(System.Func<FighterPick, FighterKitView, bool> where)
        {
            VersusFighters fighters = Fighters;
            VersusKits kits = Kits;
            for (int i = 0; i < fighters.Fighters.Count; i++)
                if (where(FighterPick.Roster(i), kits.View(FighterPick.Roster(i)))) return i;
            return -1;
        }

        [Test]
        public void RidingIsOffered_ExactlyWhereTheContentSaysTheFighterCanRide()
        {
            VersusFighters fighters = Fighters;
            VersusKits kits = Kits;
            int riders = 0, walkers = 0;
            for (int i = 0; i < fighters.Fighters.Count; i++)
            {
                FighterPick pick = FighterPick.Roster(i);
                FighterKitView view = kits.View(pick);
                Assert.That(view.CanRide, Is.EqualTo(Content.CanRide(fighters.Fighters[i].Key)), fighters.Fighters[i].Key);
                Assert.That(kits.CanRide(pick), Is.EqualTo(view.CanRide), fighters.Fighters[i].Key);
                if (view.CanRide)
                {
                    riders++;
                    Assert.That(view.Breed, Is.Not.Empty, fighters.Fighters[i].Key + " has a horse");
                    Assert.That(view.Barding, Is.Not.Null, fighters.Fighters[i].Key);
                }
                else
                {
                    walkers++;
                    Assert.That(kits.Ride(pick, true).Kit, Is.Null, fighters.Fighters[i].Key + " is not put on a horse");
                    Assert.That(view.Mounted, Is.False, fighters.Fighters[i].Key);
                }
            }
            Assert.That(riders, Is.GreaterThan(0));
            TestContext.Out.WriteLine(riders + " of the fighters ride, " + walkers + " fight on foot only");
        }

        [Test]
        public void ARiderPutOnAHorse_FightsMounted_OnTheField_AndOnFootAgainWhenTakenOff()
        {
            int at = First((pick, view) => view.CanRide && !view.Bolted);
            Assert.That(at, Is.GreaterThanOrEqualTo(0));
            VersusFighters fighters = Fighters;
            VersusKits kits = Kits;
            int other = (at + 1) % fighters.Fighters.Count;

            FighterPick riding = kits.Ride(FighterPick.Roster(at), true);
            Assert.That(kits.View(riding).Mounted, Is.True);
            GameRequest request = fighters.Request(riding, FighterPick.Roster(other), 4);
            Assert.That(request.KitsJson, Does.Contain("\"red\"").And.Contain("\"mounted\":true"));
            Assert.That(request.Place, Is.EqualTo("field"), "horsemen fight on the open field");
            GameBout bout = Bout(request);
            Assert.That(Man(bout, "red").Inputs.Mounted, Is.True);
            Assert.That(bout.Place, Is.EqualTo("field"));

            FighterPick walking = kits.Ride(riding, false);
            Assert.That(kits.View(walking).Mounted, Is.False);
            request = fighters.Request(walking, FighterPick.Roster(other), 4);
            Assert.That(Bout(request).Setup.Entries[0].Inputs.Mounted ?? false, Is.False);
            // (the pick given is not changed by the choice)
            Assert.That(kits.View(riding).Mounted, Is.True);
            Assert.That(FighterPick.Roster(at).Kit, Is.Null);
        }

        [Test]
        public void ABlueRider_IsMountedToo_AndTheOtherSideKeepsItsOwnMount()
        {
            int at = First((pick, view) => view.CanRide && !view.Bolted);
            VersusFighters fighters = Fighters;
            VersusKits kits = Kits;
            GameRequest request = fighters.Request(FighterPick.Roster(fighters.IndexOf("plate")), kits.Ride(FighterPick.Roster(at), true), 2);
            Assert.That(request.KitsJson, Does.Contain("\"blue\"").And.Not.Contain("\"red\""));
            GameBout bout = Bout(request);
            Assert.That(Man(bout, "blue").Inputs.Mounted, Is.True);
            Assert.That(Man(bout, "red").Inputs.Mounted ?? false, Is.False);
            Assert.That(bout.Place, Is.EqualTo("field"));
        }

        [Test]
        public void ASavedFighterWhoRides_IsMountedWithNoChoiceAtAll()
        {
            int at = First((pick, view) => view.CanRide && !view.Bolted);
            VersusFighters fighters = Fighters;
            FighterPick ridden = Kits.Ride(FighterPick.Roster(at), true);
            FighterPick kept = Kits.Adjust(ridden, null, null); // (his mount carried into the man kept)
            Assert.That(kept.Saved.Mounted, Is.True);
            GameRequest request = fighters.Request(kept, FighterPick.Roster(0), 6);
            Assert.That(request.KitsJson, Is.Null);
            Assert.That(request.Place, Is.EqualTo("field"));
            Assert.That(Man(Bout(request), "red").Inputs.Mounted, Is.True);
        }

        [Test]
        public void TheArmourChoices_AreTheContentsOwn_AndTheOneChosenIsWornInTheBout()
        {
            VersusFighters fighters = Fighters;
            VersusKits kits = Kits;
            int tried = 0;
            for (int i = 0; i < fighters.Fighters.Count && tried < 6; i++)
            {
                FighterPick pick = FighterPick.Roster(i);
                FighterKitView view = kits.View(pick);
                Assert.That(view.Worn, Is.Not.Null, fighters.Fighters[i].Key);
                Assert.That(view.Armours.Count, Is.GreaterThan(0), fighters.Fighters[i].Key);
                ArmourOption other = null;
                foreach (ArmourOption option in view.Armours) if (!option.Is(view.Worn.Kind, view.Worn.Key)) { other = option; break; } // js-for-of
                if (other == null) continue;
                tried++;
                FighterPick dressed = kits.Wear(pick, other);
                Assert.That(kits.View(dressed).Worn.Is(other.Kind, other.Key), Is.True, fighters.Fighters[i].Key);
                GameRequest request = fighters.Request(pick.WithKit(null), dressed, 3);
                Assert.That(request.KitsJson, Does.Contain(other.Key));
                GameBout bout = Bout(request);
                var man = Man(bout, "blue").Inputs;
                Assert.That(man.Outfit.Kind, Is.EqualTo(other.Kind), fighters.Fighters[i].Key);
                Assert.That(Content.Editor.KitArmourOf(man).Key, Is.EqualTo(other.Key), fighters.Fighters[i].Key);
                // the other side is as the roster has him
                Assert.That(Man(bout, "red").Inputs.Outfit.Kind, Is.EqualTo(Content.Warrior(fighters.Fighters[i].Key).Outfit.Kind));
                // the own armour again is no choice at all
                FighterPick back = kits.Wear(dressed, view.Worn);
                Assert.That(back.Kit, Is.Null, fighters.Fighters[i].Key);
            }
            Assert.That(tried, Is.GreaterThan(0), "some fighter has another armour to wear");
        }

        [Test]
        public void AnArmourNotInTheFightersChoices_IsRefused()
        {
            VersusKits kits = Kits;
            FighterPick pick = FighterPick.Roster(0);
            Assert.That(kits.Wear(pick, new ArmourOption("no-such-kind", "nothing", "x")).Kit, Is.Null);
        }

        [Test]
        public void AnAdjustedFighter_IsKept_ReadBack_AndFightsOnEitherSide()
        {
            VersusFighters fighters = Fighters;
            VersusKits kits = Kits;
            string stored = null;
            MyFighters mine = fighters.Saves(() => stored, text => stored = text);
            int at = First((pick, view) => view.Styles.Count > 1);
            Assert.That(at, Is.GreaterThanOrEqualTo(0), "a fighter whose kit offers another way to fight");
            FighterPick pick = FighterPick.Roster(at);
            FighterKitView view = kits.View(pick);
            ArmourOption armour = null;
            foreach (ArmourOption option in view.Armours) if (!option.Is(view.Worn.Kind, view.Worn.Key)) { armour = option; break; } // js-for-of
            // (the armour first: the ways to fight are his kit's, so the style is chosen from the kit he is then in)
            FighterPick dressed = armour == null ? pick : kits.Wear(pick, armour);
            FighterKitView now = kits.View(dressed);
            KitWeapon other = null;
            foreach (KitWeapon style in now.Styles) if (style.Key != now.Style) { other = style; break; } // js-for-of
            Assert.That(other, Is.Not.Null, "he can fight another way in this kit");

            FighterPick made = kits.Adjust(dressed, other.Key, null);
            Assert.That(made.IsSaved, Is.True);
            FighterKitView after = kits.View(made);
            Assert.That(after.Style, Is.EqualTo(other.Key));
            if (armour != null) Assert.That(after.Worn.Is(armour.Kind, armour.Key), Is.True);
            Assert.That(kits.View(pick).Style, Is.EqualTo(view.Style), "the roster fighter is not changed");

            string name = mine.Save(made);
            Assert.That(name, Is.Not.Null);
            FighterPick kept = mine.Kept(name);
            Assert.That(kept, Is.Not.Null);
            Assert.That(kits.View(kept).Style, Is.EqualTo(other.Key));

            foreach (bool asRed in new[] { true, false })
            {
                GameRequest request = asRed ? fighters.Request(kept, FighterPick.Roster(0), 8) : fighters.Request(FighterPick.Roster(0), kept, 8);
                var man = Man(Bout(request), asRed ? "red" : "blue").Inputs;
                Assert.That(man.Style, Is.EqualTo(other.Key), asRed ? "red" : "blue");
                if (armour != null) Assert.That(man.Outfit.Kind, Is.EqualTo(armour.Kind));
            }
        }

        [Test]
        public void AnAdjustedSecondWeapon_IsTheOneTheBoutGivesHim_AndAWeaponNotHisKitsIsLeftOut()
        {
            VersusFighters fighters = Fighters;
            VersusKits kits = Kits;
            int at = First((pick, view) => view.Seconds.Count > 2);
            Assert.That(at, Is.GreaterThanOrEqualTo(0), "a fighter whose kit offers a choice of second weapon");
            FighterPick pick = FighterPick.Roster(at);
            FighterKitView view = kits.View(pick);
            KitWeapon other = null;
            foreach (KitWeapon weapon in view.Seconds) if (weapon.Key != view.Second && weapon.Key != "none") { other = weapon; break; } // js-for-of
            FighterPick made = kits.Adjust(pick, null, other.Key);
            Assert.That(kits.View(made).Second, Is.EqualTo(other.Key));
            Assert.That(SecondOf(Man(Bout(fighters.Request(made, FighterPick.Roster(0), 1)), "red")), Is.EqualTo(other.Key));
            FighterPick none = kits.Adjust(pick, null, "none");
            Assert.That(kits.View(none).Second, Is.EqualTo("none"));
            Assert.That(kits.View(kits.Adjust(pick, null, "no-such-weapon")).Second, Is.EqualTo(view.Second), "a weapon his kit does not carry is left out");
        }

        [Test]
        public void ASavedFighterKeepsWhatWasChosenForHim_RidingAndArmour()
        {
            VersusFighters fighters = Fighters;
            VersusKits kits = Kits;
            string stored = null;
            MyFighters mine = fighters.Saves(() => stored, text => stored = text);
            int at = First((pick, view) => view.CanRide && !view.Bolted && view.Armours.Count > 1);
            Assert.That(at, Is.GreaterThanOrEqualTo(0));
            FighterPick pick = FighterPick.Roster(at);
            FighterKitView view = kits.View(pick);
            ArmourOption armour = null;
            foreach (ArmourOption option in view.Armours) if (!option.Is(view.Worn.Kind, view.Worn.Key)) { armour = option; break; } // js-for-of
            FighterPick chosen = kits.Wear(kits.Ride(pick, true), armour);
            string name = mine.Save(chosen);
            FighterPick kept = mine.Kept(name);
            FighterKitView back = kits.View(kept);
            Assert.That(back.Mounted, Is.True);
            Assert.That(back.Worn.Is(armour.Kind, armour.Key), Is.True);
            Assert.That(kept.Saved.Mounted, Is.True);
            Assert.That(mine.FromCode(mine.Code(chosen)).Saved.Inputs.Stringify(), Is.EqualTo(kept.Saved.Inputs.Stringify()), "the code carries the same man");
        }

        private static string SecondOf(BoutEntry man) => Hacs.Sim.Loadout.ResolveArms(Content.T, Content.T.Moves, man.Inputs).Second;

        [Test]
        public void AFightersKits_SurviveTheRequestsJson_AndAnEntryWithKitsOutsideVersusIsRefused()
        {
            VersusFighters fighters = Fighters;
            int at = First((pick, view) => view.CanRide && !view.Bolted);
            GameRequest request = fighters.Request(Kits.Ride(FighterPick.Roster(at), true), FighterPick.Roster(0), 7);
            Assert.That(GameRequest.FromJson(request.ToJson()).KitsJson, Is.EqualTo(request.KitsJson));
            Assert.That(GameEntry.Parse(request.EntryJson()).Json(), Does.Contain("\"kits\""));
            GameEntry entry = GameEntry.Parse("{\"mode\":\"battle\",\"key\":\"agincourt\",\"kits\":{\"red\":{\"mounted\":true}}}");
            Assert.Throws<System.ArgumentException>(() => GameEntries.Create(entry, 1, Content));
        }
    }
}
