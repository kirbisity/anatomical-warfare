using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The creator's ten steps (FighterCreator, as src/menu.js wizard has them): each step's fields go through the web's fighter-code format and come back, the
    /// calorie range and its scale are the web's numbers (run with node on the web's own functions), Copy reproduces the man it was made from, and a code the web's
    /// wizard made is read.
    /// </summary>
    public class FighterCreatorStepsTests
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
                Creator.Start(7);
                Creator.Name = "Tested";
            }

            /// <summary>The fighter as his code gives him back (his code written, read as a pasted code is).</summary>
            public SetupValue ThroughCode()
            {
                SavedFighter back = Fighters.FromCode(Creator.Code());
                Assert.That(back, Is.Not.Null, "his code reads back");
                return back.Inputs;
            }

            public bool UseMan(string key) => Creator.UseBase(Fighters.IndexOf(key));
        }

        private static GameBout Bout(GameRequest request)
        {
            GameRequest again = GameRequest.FromJson(request.ToJson());
            return GameEntries.Create(GameEntry.Parse(again.EntryJson()), again.Seed, Content, null, again.PlayAs);
        }

        // ---- who ----

        [Test]
        public void Who_NameSexAndAUnitOfTheRoster_GoThroughTheCode()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            c.Name = "";
            Assert.That(d.ThroughCode().TextOf("name"), Is.EqualTo("Fighter"), "a name left out is 'Fighter'");
            c.Name = "Brigid";
            Assert.That(c.SetSex("female"), Is.True);
            Assert.That(c.SetSex("other"), Is.False);
            SetupValue back = d.ThroughCode();
            Assert.That(back.TextOf("name"), Is.EqualTo("Brigid"));
            Assert.That(back.TextOf("sex"), Is.EqualTo("female"));
            Assert.That(back.Get("look").TextOf("facialHair"), Is.EqualTo("none"), "a woman is clean-shaven");
            Assert.That(c.HairStyles[0], Is.Not.EqualTo("caesar"), "her own styles first");

            // a unit of the unit roster: his build copied into her, the name kept
            UnitCard unit = null;
            foreach (UnitCard each in c.Rosters.Units.Entries) if (c.UnitFits(each.Style)) { unit = each; break; } // js-for-of
            Assert.That(unit, Is.Not.Null);
            Assert.That(c.UseUnit(unit.Id), Is.True);
            Assert.That(c.Name, Is.EqualTo("Brigid"));
            Assert.That(c.Style, Is.EqualTo(unit.Style));
            Assert.That(c.UseUnit("no such unit"), Is.False);
            Assert.That(d.ThroughCode().TextOf("style"), Is.EqualTo(unit.Style));
        }

        // ---- body, eating, training: the web's numbers ----

        [TestCase("maximus", 1651.3227258425736, 10539.391704217174, 89.97825646317857, 0.12119185109238506, 124.1704155695688, 4.2549999999999315)]
        [TestCase("plate", 1651.3227258425736, 10539.391704217174, 85.35232995997958, 0.10197718245009241, 122.07756156688872, 4.1599999999999335)]
        [TestCase("tosei", 1470.9507713219953, 9613.074884326808, 70.91534521222539, 0.10236500218862198, 112.77245877299934, 4.059999999999936)]
        public void Body_TheCalorieRangeAndTheStatsAreTheWebs(string key, double least, double most, double weight, double fat, double bench, double sprint)
        {
            var d = new Desk();
            Assert.That(d.UseMan(key), Is.True);
            double[] range = d.Creator.CalorieRange();
            Assert.That(range[0], Is.EqualTo(least).Within(1e-6));
            Assert.That(range[1], Is.EqualTo(most).Within(1e-6));
            CreatorStats stats = d.Creator.Stats();
            Assert.That(stats.Weight, Is.EqualTo(weight).Within(1e-6));
            Assert.That(stats.BodyFat, Is.EqualTo(fat).Within(1e-9));
            Assert.That(stats.Bench, Is.EqualTo(bench).Within(1e-6));
            Assert.That(stats.Sprint, Is.EqualTo(sprint).Within(1e-9));
        }

        [TestCase("maximus", new double[] { 1650, 1660, 2620, 4170, 6630, 10490, 10540 }, new[] { 0, 90, 162, 191 })]
        [TestCase("tosei", new double[] { 1470, 1480, 2350, 3760, 6010, 9570, 9620 }, new[] { 4, 113, 185, 213 })]
        public void Eating_TheScaleIsGeometricOverTheBodysRange_AsTheWebsIs(string key, double[] values, int[] positions)
        {
            var d = new Desk();
            d.UseMan(key);
            EatingScale scale = d.Creator.Eating;
            Assert.That(EatingScale.Positions, Is.EqualTo(400));
            int[] at = { 0, 1, 100, 200, 300, 399, 400 };
            for (int i = 0; i < at.Length; i++) Assert.That(scale.ToValue(at[i]), Is.EqualTo(values[i]), "kcal at step " + at[i]);
            double[] kcal = { 1500, 2500, 3500, 4000 };
            for (int i = 0; i < kcal.Length; i++) Assert.That(scale.ToPosition(kcal[i]), Is.EqualTo(positions[i]), "step of " + kcal[i] + " kcal");
        }

        [Test]
        public void Training_IsInHours_AsTheWebsAre()
        {
            var d = new Desk();
            double[] web = { 0, 4.123462221165294, 10.153154954452944, 17.199651649545032, 25 };
            double[] level = { 0, 0.25, 0.5, 0.75, 1 };
            for (int i = 0; i < level.Length; i++) Assert.That(d.Creator.Hours(level[i]), Is.EqualTo(web[i]).Within(1e-9));
        }

        [Test]
        public void BodyEatingAndTraining_GoThroughTheCode()
        {
            var d = new Desk();
            d.UseMan("maximus");
            d.Creator.Name = "Body";
            d.Creator.SetHeight(171);
            d.Creator.SetAge(44);
            Assert.That(d.Creator.SetFrame("small"), Is.True);
            double kcal = d.Creator.Eating.ToValue(200);
            d.Creator.SetCalories(kcal);
            d.Creator.SetExercise(0.35);
            SetupValue back = d.ThroughCode();
            Assert.That(back.Get("heightCm").Num, Is.EqualTo(171));
            Assert.That(back.Get("age").Num, Is.EqualTo(44));
            Assert.That(back.TextOf("frame"), Is.EqualTo("small"));
            Assert.That(back.Get("calories").Num, Is.EqualTo(kcal));
            Assert.That(back.Get("exercise").Num, Is.EqualTo(0.35));
            Assert.That(d.Creator.Stats().Weight, Is.GreaterThan(0));
            Assert.That(d.Creator.CostSilver(), Is.GreaterThan(0));
        }

        [Test]
        public void Training_CurveIsTwentyOneBodies_FromNoTrainingToAll()
        {
            var d = new Desk();
            d.UseMan("tosei");
            IReadOnlyList<CurvePoint> curve = d.Creator.TrainingCurve();
            Assert.That(curve.Count, Is.EqualTo(21));
            Assert.That(curve[0].Exercise, Is.EqualTo(0));
            Assert.That(curve[20].Exercise, Is.EqualTo(1));
            double peak = 0;
            foreach (CurvePoint p in curve) peak = System.Math.Max(peak, p.Bench); // js-for-of
            Assert.That(peak, Is.GreaterThan(curve[0].Bench), "training builds strength to a peak");
            Assert.That(ReferenceEquals(d.Creator.TrainingCurve(), curve), Is.True, "kept until his body changes");
        }

        // ---- style ----

        [Test]
        public void Style_EveryNonPassiveStyleByFaction_AndChoosingDressesHimUnlessHeChoseWhatToWear()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            List<CreatorGroup> groups = c.StyleGroups();
            Assert.That(groups.Count, Is.GreaterThan(3));
            var seen = new List<string>();
            foreach (CreatorGroup g in groups) foreach (CreatorChoice s in g.Choices) { Assert.That(seen, Does.Not.Contain(s.Key), "a style stands in one faction"); seen.Add(s.Key); } // js-for-of
            Assert.That(seen, Does.Not.Contain("passive"));
            foreach (var style in Content.T.Moves.Styles) // js-for-of
                Assert.That(seen.Contains(style.Key), Is.EqualTo(style.Value.Passive != true), style.Key);

            string first = groups[0].Choices[0].Key;
            string last = groups[groups.Count - 1].Choices[0].Key;
            Assert.That(c.ChooseStyle(first), Is.True);
            string kindA = c.Gear.Kind;
            Assert.That(c.Style, Is.EqualTo(first));
            Assert.That(c.ChooseStyle("no-such-style"), Is.False);
            Assert.That(c.ChooseStyle(last), Is.True);
            Assert.That(d.ThroughCode().TextOf("style"), Is.EqualTo(last));
            string kindB = c.Gear.Kind;

            // dressed for the style chosen, until he has chosen what to wear
            c.WearSet("boxing", "boxing");
            string chosen = c.Gear.Kind;
            c.ChooseStyle(first);
            Assert.That(c.Gear.Kind, Is.EqualTo(chosen), "what he chose to wear stays");
            Assert.That(kindA, Is.Not.Null);
            Assert.That(kindB, Is.Not.Null);
        }

        // ---- arms ----

        [Test]
        public void Arms_FirstSecondAndTheSaddlesThird_GoThroughTheCode()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            bool second = false, third = false, weapon = false;
            for (int i = 0; i < d.Fighters.Fighters.Count && !(second && third && weapon); i++)
            {
                c.UseBase(i);
                CreatorArms arms = c.Arms;
                if (!second && arms.Seconds.Count > 2)
                {
                    string other = null;
                    foreach (CreatorChoice s in arms.Seconds) if (s.Key != arms.Second && s.Key != "none") { other = s.Key; break; } // js-for-of
                    Assert.That(c.SetSecond(other), Is.True);
                    Assert.That(c.Arms.Second, Is.EqualTo(other));
                    Assert.That(d.ThroughCode().Get("arms").TextOf("second"), Is.EqualTo(other));
                    Assert.That(c.SetSecond("none"), Is.True);
                    Assert.That(d.ThroughCode().Get("arms").TextOf("second"), Is.EqualTo("none"));
                    Assert.That(c.SetSecond("no-such-kind"), Is.False);
                    second = true;
                }
                if (!third && arms.CanRide && arms.Thirds.Count > 2)
                {
                    string other = null;
                    foreach (CreatorChoice s in arms.Thirds) if (s.Key != arms.Third && s.Key != "none") { other = s.Key; break; } // js-for-of
                    Assert.That(c.SetThird(other), Is.True);
                    Assert.That(c.Arms.Third, Is.EqualTo(other));
                    Assert.That(d.ThroughCode().Get("arms").TextOf("third"), Is.EqualTo(other));
                    Assert.That(c.SetThird("no-such-kind"), Is.False);
                    third = true;
                }
                if (!weapon && arms.FirstWeapons.Count > 1)
                {
                    string other = null;
                    foreach (string w in arms.FirstWeapons) if (w != arms.FirstWeapon) { other = w; break; } // js-for-of
                    Assert.That(c.SetFirstWeapon(other), Is.True);
                    Assert.That(c.Arms.FirstWeapon, Is.EqualTo(other), "he fights with the weapon chosen");
                    Assert.That(c.SetFirstWeapon("no-such-weapon"), Is.False);
                    weapon = true;
                }
            }
            Assert.That(second, Is.True, "a man whose kit offers a second weapon");
            Assert.That(third, Is.True, "a rider whose kit offers a saddle weapon");
            Assert.That(weapon, Is.True, "a man who may fight with another weapon");
        }

        // ---- gear ----

        [Test]
        public void Gear_AnySetOfTheArmourRoster_ItsSlotsFinishesClothAndHeadgear_GoThroughTheCode()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            d.UseMan("maximus");
            ArmourCard another = null;
            foreach (ArmourCard card in c.Rosters.Armour.Entries) if (card.Kind != c.Gear.Kind && card.Tier != "none") { another = card; break; } // js-for-of
            Assert.That(another, Is.Not.Null);
            Assert.That(c.WearSet(another.Kind, another.Key), Is.True);
            Assert.That(c.Gear.Kind, Is.EqualTo(another.Kind));
            Assert.That(c.WearSet("no-kind", "no-key"), Is.False);
            Assert.That(d.ThroughCode().Get("outfit").TextOf("kind"), Is.EqualTo(another.Kind));

            // the helm slot and the arm slot: another kit's, by tier
            CreatorGear gear = c.Gear;
            Assert.That(gear.Helms.Count, Is.GreaterThan(0));
            CreatorChoice helm = gear.Helms[0].Choices[0];
            c.SetHelm(helm.Key);
            Assert.That(c.Gear.Helm, Is.EqualTo(helm.Key));
            c.SetHelm("none");
            Assert.That(c.Gear.Helm, Is.EqualTo("none"));
            Assert.That(d.ThroughCode().Get("outfit").Get("bareHead").Flag, Is.True);
            c.SetHelm("own");
            Assert.That(c.Gear.Helm, Is.EqualTo("own"));

            // a set picked keeps the helm slot he chose
            c.SetHelm(helm.Key);
            c.WearSet("boxing", "boxing");
            Assert.That(c.Gear.Helm, Is.EqualTo(helm.Key), "(menu.js pickSet keeps the helm slot)");
        }

        [Test]
        public void Gear_FinishSteelDecorClothAndHeadgear_ArePickedWhereTheKitOffersThem()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            bool finish = false, steel = false, cloth = false, head = false, arm = false;
            foreach (ArmourCard card in c.Rosters.Armour.Entries) // js-for-of
            {
                if (finish && steel && cloth && head && arm) break;
                c.WearSet(card.Kind, card.Key);
                CreatorGear gear = c.Gear;
                if (!finish && gear.Finishes.Count > 1)
                {
                    string other = gear.Finishes[1].Key == gear.Finish ? gear.Finishes[0].Key : gear.Finishes[1].Key;
                    c.SetFinish(other);
                    Assert.That(c.Gear.Finish, Is.EqualTo(other));
                    Assert.That(d.ThroughCode().Get("outfit").Get("design").Num.ToString(System.Globalization.CultureInfo.InvariantCulture), Is.EqualTo(other));
                    finish = true;
                }
                if (!steel && gear.Steels.Count > 1)
                {
                    c.SetMetal("steel", gear.Steels[1].Key);
                    Assert.That(c.Gear.Steel, Is.EqualTo(gear.Steels[1].Key));
                    Assert.That(d.ThroughCode().Get("outfit").TextOf("steel"), Is.EqualTo(gear.Steels[1].Key));
                    c.SetMetal("steel", gear.Steels[0].Key);
                    Assert.That(d.ThroughCode().Get("outfit").Get("steel"), Is.Null, "the finish's own is no choice");
                    steel = true;
                }
                if (!cloth && gear.Cloth)
                {
                    CreatorChoice colour = c.ClothColours()[2];
                    c.SetCloth("top", colour.Key);
                    Assert.That(c.Gear.Top, Is.EqualTo(colour.Key));
                    SetupValue back = d.ThroughCode();
                    Assert.That(back.Get("outfit").Get("colors").TextOf("top"), Is.EqualTo(colour.Key));
                    Assert.That(back.Get("outfit").Get("handColors").Flag, Is.True, "picked by hand, as the web marks it");
                    c.SetCloth("top", FighterCreator.OwnCloth);
                    Assert.That(c.Gear.Top, Is.Null);
                    cloth = true;
                }
                if (!head && gear.Headgears.Count > 1)
                {
                    string other = gear.Headgears[0].Key == gear.Headgear ? gear.Headgears[1].Key : gear.Headgears[0].Key;
                    c.SetHeadgear(other);
                    Assert.That(c.Gear.Headgear, Is.EqualTo(other));
                    Assert.That(d.ThroughCode().Get("accessories").Items.Count, Is.EqualTo(other == "none" ? 0 : 1));
                    head = true;
                }
                if (!arm && gear.ArmSlotOpen && gear.ArmGuards.Count > 0)
                {
                    string key = gear.ArmGuards[0].Choices[0].Key;
                    c.SetArmGuard(key);
                    Assert.That(c.Gear.Arms, Is.EqualTo(key));
                    c.SetArmGuard("none");
                    Assert.That(c.Gear.Arms, Is.EqualTo("none"));
                    arm = true;
                }
            }
            Assert.That(finish, Is.True, "a set with finishes");
            Assert.That(steel, Is.True, "a set with steel to choose");
            Assert.That(cloth, Is.True, "a kit with cloth");
            Assert.That(head, Is.True, "a kit with headgear");
            Assert.That(arm, Is.True, "a kit with an arm slot");
        }

        // ---- look and hair ----

        [Test]
        public void Look_OriginSkinEyesAndAFaceShaped_GoThroughTheCode_AndTheFighterFights()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            d.UseMan("tosei");
            c.Name = "Looked";
            List<CreatorGroup> origins = c.Origins();
            Assert.That(origins.Count, Is.GreaterThan(3));
            c.SetOrigin("irish");
            CreatorLook look = c.Look;
            Assert.That(look.Origin, Is.EqualTo("irish"));
            Assert.That(look.HasOrigin, Is.True);
            c.SetOrigin("no such people");
            Assert.That(c.Look.Origin, Is.EqualTo("irish"));
            Assert.That(look.ShadeLeast, Is.LessThan(look.ShadeMost), "a span of shades round the people's own tone");
            c.SetShade(look.ShadeMost + 3);
            Assert.That(c.Look.Shade, Is.EqualTo(look.ShadeMost), "held to the origin's span");
            c.SetShade(look.ShadeLeast);
            c.SetEyes("green");
            c.SetEyes("violet");
            SetupValue back = d.ThroughCode();
            Assert.That(back.Get("look").TextOf("faceRegion"), Is.EqualTo("irish"));
            Assert.That(back.Get("look").Get("skinShade").Num, Is.EqualTo(look.ShadeLeast));
            Assert.That(back.Get("look").TextOf("eyeColor"), Is.EqualTo("green"));

            // his face shaped: the customiser's face, kept with him
            Assert.That(c.Face, Is.Null);
            CustomFace face = c.ShapeFace();
            Assert.That(c.FaceIds(), Does.Contain(face.FaceId));
            face.Set("width", 0.4);
            face.Set("wrinkles", 0.8);
            c.SetFace(face);
            Assert.That(c.Look.FaceShaped, Is.True);
            string kept = c.Save();
            SavedFighter saved = d.Mine.Kept(kept).Saved;
            CustomFace again = CustomFace.FromJson(SavedFighters.FaceOf(saved.Inputs).Stringify());
            Assert.That(again.FaceId, Is.EqualTo(face.FaceId));
            Assert.That(again.Width, Is.EqualTo(0.4).Within(1e-9));
            Assert.That(again.Wrinkles, Is.EqualTo(0.8).Within(1e-9));
            Assert.That(FighterCreator.FaceJsonOf(saved), Does.Contain("\"width\":0.4"));

            // and he fights: the face is not in what the bout reads, and what he wears over it is not lost
            GameBout bout = Bout(d.Fighters.Request(d.Mine.Kept(kept), FighterPick.Roster(d.Fighters.IndexOf("plate")), 3));
            Assert.That(bout.World.Fighters.Count, Is.EqualTo(2));
            c.DropFace();
            Assert.That(c.Face, Is.Null);
        }

        [Test]
        public void Hair_StyleColourAndFacialHair_GoThroughTheCode()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            d.UseMan("plate");
            c.SetSex("male");
            Assert.That(c.HairStyles.Count, Is.GreaterThan(20));
            Assert.That(c.HairStyles[0], Is.Not.Null);
            c.SetHairStyle("ponytail");
            c.SetHairColour("#8a3a1c");
            c.SetFacialHair("beard");
            SetupValue back = d.ThroughCode();
            Assert.That(back.Get("look").TextOf("hairStyle"), Is.EqualTo("ponytail"));
            Assert.That(back.Get("look").TextOf("hairColor"), Is.EqualTo("#8a3a1c"));
            Assert.That(back.Get("look").TextOf("facialHair"), Is.EqualTo("beard"));
            Assert.That(back.Get("look").Get("hairDealt").Flag, Is.False, "his own, not dealt by his people's custom");
            c.SetHairStyle("no-such-style");
            c.SetFacialHair("handlebar");
            Assert.That(c.Look.HairStyle, Is.EqualTo("ponytail"));
            Assert.That(c.Look.FacialHair, Is.EqualTo("beard"));
            c.SetSex("female");
            c.SetFacialHair("beard");
            Assert.That(c.Look.FacialHair, Is.EqualTo("none"), "a woman has none");
        }

        // ---- ready, Copy, the web's codes ----

        [Test]
        public void Ready_TheSummaryReadsWeightFatOriginAndHeadgear_AndTheCostAndTheCodeAreHisOwn()
        {
            var d = new Desk();
            FighterCreator c = d.Creator;
            d.UseMan("maximus");
            CreatorStats stats = c.Stats();
            Assert.That(stats.Weight, Is.GreaterThan(40));
            Assert.That(stats.BodyFat, Is.InRange(0.02, 0.6));
            Assert.That(c.Look.Origin, Is.Not.Null.And.Not.Empty);
            Assert.That(c.Gear.Headgear, Is.Not.Null);
            Assert.That(c.CostSilver(), Is.GreaterThan(0));
            string code = c.Code();
            Assert.That(code, Does.StartWith("HS1."));
            Assert.That(d.Fighters.FromCode(code).Title, Is.EqualTo("Tested"));
        }

        [Test]
        public void StartedFromACardOfThePickers_HeStandsAsThatFighter_UnderHisOwnName()
        {
            var d = new Desk();
            VersusPicker picker = VersusPicker.Of(d.Fighters);
            foreach (PickerRegion region in picker.Regions)
                foreach (PickerFaction faction in region.Factions)
                {
                    var corner = new PickerCorner(picker, faction.Key);
                    d.Creator.UseFighter(corner.Choice);
                    Assert.That(d.Creator.Name, Is.EqualTo("Tested"), faction.Key);
                    Assert.That(d.Creator.Style, Is.EqualTo(d.Fighters.Kits.Baked(corner.Choice).Inputs.TextOf("style")), faction.Key);
                }
        }

        [Test]
        public void Copy_ReproducesTheFighterItWasMadeFrom_ARosterManAKeptOneAndOneWithAKitChosen()
        {
            var d = new Desk();
            var picks = new List<FighterPick> { FighterPick.Roster(d.Fighters.IndexOf("tosei")), FighterPick.Roster(d.Fighters.IndexOf("maximus")) };
            // a man with a kit chosen for him (riding where he can, another armour where there is one)
            FighterPick kitted = FighterPick.Roster(d.Fighters.IndexOf("plate"));
            KitLook look = d.Fighters.Kits.Look(kitted);
            foreach (KitArmour armour in look.Armours) if (!armour.Is(look.Worn.Kind, look.Worn.Key)) { kitted = d.Fighters.Kits.WearArmour(kitted, armour); break; } // js-for-of
            picks.Add(kitted);
            // a fighter made and kept
            d.UseMan("plate");
            d.Creator.Name = "Kept one";
            d.Creator.SetHeight(199);
            picks.Add(d.Mine.Kept(d.Creator.Save()));

            foreach (FighterPick source in picks)
            {
                SavedFighter shown = d.Fighters.Kits.Baked(source);
                FighterCreator copy = FighterCreator.FromFighter(d.Fighters, d.Mine, Content, source);
                Assert.That(copy.EditingName, Is.Null, "a copy is a new fighter");
                SavedFighter made = copy.Build().Saved;
                SetupValue expected = shown.Inputs.Clone();
                if (!string.IsNullOrEmpty(shown.Title)) expected.Set("name", shown.Title);
                Assert.That(made.Inputs.Stringify(), Is.EqualTo(expected.Stringify()), "the man as he stands in the corner");
                Assert.That(made.Title, Is.EqualTo(string.IsNullOrEmpty(shown.Title) ? FighterMaker.NameOf(shown.Inputs) : shown.Title));
                Assert.That(made.Mounted, Is.EqualTo(shown.Mounted));
            }
        }

        [Test]
        public void StartingNew_DealsAManWearingTheKeptFace_AndTheSameSeedDealsTheSameMan()
        {
            var d = new Desk();
            d.Creator.Start(11);
            string a = d.Creator.Code();
            d.Creator.Start(12);
            Assert.That(d.Creator.Code(), Is.Not.EqualTo(a), "another seed, another man");
            d.Creator.Start(11);
            Assert.That(d.Creator.Code(), Is.EqualTo(a), "the same seed, the same man");
            Assert.That(d.Creator.Name, Is.Not.Empty);
            Assert.That(d.Creator.EditingName, Is.Null);

            var kept = new CustomFace { FaceId = "british-m1", Width = 0.25 };
            d.Creator.WearFace(kept);
            Assert.That(d.Creator.Face.Width, Is.EqualTo(0.25).Within(1e-9));
            Assert.That(d.Creator.Face.FaceId, Is.EqualTo("british-m1"));
            Assert.That(Bout(d.Fighters.Request(d.Creator.Build(), FighterPick.Roster(0), 2)).World.Fighters.Count, Is.EqualTo(2), "a dealt man fights");
        }

        // The code the web's own wizard made (node: savedsetups.js fighterCode over Maximus with a name, sex, body, look, cloth colours picked by hand and a face of
        // the web's customiser): kept readable, its fields the creator's.
        private const string WebCode = "HS1.PYiOwiHQxFgiM0DERyN5tMJuOYigxlgcAMxpM5oOhlOUUER0NJ0NkTHQiK5lMQgK5pPRhORkiIiNpvOpujUvHRmMJsOZlPp9gx1gZbLcHi8ZjcRgBuMJtkclk8plctl8Gnh4hJmMsNkUwNBlox0IZtgYxG8Fg5yplONktM8Tgxht0DGlnMp4jZjNM8gYwFwzGsGMc6N5yNJliA6GQ4GIwqp0PNckkNPBpNp1iFVNZpNhsskGNhvN5rjpzzRuKhvN1rsBUh1dMJpORTx-RERw1J5OmwzsGNGwORDN-gjkkEY4MIzMIxMcwnN5nRI38JN2pt4iMp5MvB4cJM5yMplN3NMJjMpSMpnNOphJqMJwh2H62lNJuKe-MkjGIuwAi32xEQZU6HRA05TsZUGc52mXHRDGkGMdRsHCAw6QB7R3XxfkGdRew6C1fQyT9AUbHN6niDoM0-b1GxvQMdByHWBwiTMdEWhNAGmTdMRhZRlmYCJ-IkGeJmNCIY3CYRiEAgwcEJCMMRmDIYQ0DRMBiG8dIMWNxXJlwYQiiFvhuGR25Ii2L09XAY3lHMc2EYZiBbF1cByG2SQiTyRpidN1ZfH0XZyTFQhbY2hAsY0MZ_H0";

        [Test]
        public void ACodeTheWebsWizardMade_IsReadByTheCreator_AndKeptReadableWhenItIsKeptAgain()
        {
            var d = new Desk();
            FighterPick web = d.Mine.FromCode(WebCode);
            Assert.That(web, Is.Not.Null, "the web's code is a fighter here");
            FighterCreator c = FighterCreator.FromFighter(d.Fighters, d.Mine, Content, web);
            Assert.That(c.Name, Is.EqualTo("Web Wizard"));
            Assert.That(c.Sex, Is.EqualTo("female"));
            Assert.That(c.Age, Is.EqualTo(41));
            Assert.That(c.HeightCm, Is.EqualTo(171));
            Assert.That(c.Calories, Is.EqualTo(2810));
            Assert.That(c.Exercise, Is.EqualTo(0.35));
            CreatorLook look = c.Look;
            Assert.That(look.Origin, Is.EqualTo("japanese"));
            Assert.That(look.HairStyle, Is.EqualTo("ponytail"));
            Assert.That(look.HairColour, Is.EqualTo("#8a3a1c"));
            Assert.That(look.Eyes, Is.EqualTo("green"));
            Assert.That(look.Shade, Is.EqualTo(1.5));
            Assert.That(look.FaceShaped, Is.False, "the web's own face record is not the Unity customiser's: kept, not read");
            Assert.That(c.Gear.Top, Is.EqualTo("#1f2a44"));

            // changed here, the cloth he picked by hand is still his
            c.SetHeight(180);
            Assert.That(c.Gear.Bottom, Is.EqualTo("#3a3a3a"));
            string name = c.Save();
            SavedFighter kept = d.Mine.Kept(name).Saved;
            Assert.That(kept.Inputs.Get("outfit").Get("handColors").Flag, Is.True);
            Assert.That(kept.Inputs.Get("look").TextOf("faceRegion"), Is.EqualTo("japanese"));
            Assert.That(d.Fighters.FromCode(d.Fighters.Code(kept)), Is.Not.Null, "and his code reads again");
            Assert.That(Bout(d.Fighters.Request(d.Mine.Kept(name), FighterPick.Roster(0), 4)).World.Fighters.Count, Is.EqualTo(2), "a web man fights");
        }
    }
}
