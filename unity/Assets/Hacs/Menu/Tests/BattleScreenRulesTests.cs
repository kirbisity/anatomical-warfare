using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The battle screen's rules (Menu/Core/Hud): names that fit, the strength bar, the news, the end's reason, the marks over the men, the body's line.</summary>
    public class BattleScreenRulesTests
    {
        private static SideNumbers Side(int start, int fit, int dead = 0, int fled = 0, int broke = 0, int taken = 0, string general = null, double fell = double.NaN) =>
            new SideNumbers { Start = start, Fit = fit, Dead = dead, Fled = fled, Broke = broke, Taken = taken, General = general, GeneralFell = fell };

        [Test]
        public void ALongName_GivesUpItsTitle_NeverItsEnd()
        {
            Assert.That(HudNames.Short("Zhu Qizhen, the Zhengtong Emperor"), Is.EqualTo("Zhu Qizhen"));
            Assert.That(HudNames.Short("Wang Zhen"), Is.EqualTo("Wang Zhen"));
            Assert.That(HudNames.Short(null), Is.EqualTo(""));
            Assert.That(HudNames.Fit("Short", 300, 19, 12), Is.EqualTo(19f));
            Assert.That(HudNames.Fit(new string('x', 60), 300, 19, 0), Is.EqualTo(10f).Within(0.01f));
            Assert.That(HudNames.Side(new[] { "The English", "The Prince" }, Lang.En, "Red"), Is.EqualTo("The English & The Prince"));
            Assert.That(HudNames.Side(new string[0], Lang.Zh, "红队"), Is.EqualTo("红队"));
        }

        [Test]
        public void TheStrengthBar_AddsUpToOne_AndItsFrontFollowsTheFit()
        {
            StrengthBar even = StrengthBar.Of(Side(50, 50), Side(50, 50));
            Assert.That(even.Front, Is.EqualTo(0.5f).Within(1e-4f));
            StrengthBar bar = StrengthBar.Of(Side(50, 40), Side(25, 10));
            Assert.That(bar.LeftLost + bar.LeftHurt + bar.LeftFit + bar.RightFit + bar.RightHurt + bar.RightLost, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(bar.Front, Is.EqualTo(0.8f).Within(1e-4f));
            Assert.That(StrengthBar.Of(Side(50, 0), Side(25, 10)).Front, Is.GreaterThan(0f), "a side with nobody left keeps a sliver");
        }

        [Test]
        public void TheNews_GathersSmallLosses_SaysMany_AndAGeneralAtOnce()
        {
            var desk = new NewsDesk();
            desk.Read(0, Lang.En, "The Ming", Side(50, 50, general: "Zhu"), "The Oirats", Side(25, 25));
            Assert.That(desk.Log, Is.Empty);
            Assert.That(desk.Read(3, Lang.En, "The Ming", Side(50, 49, broke: 1, general: "Zhu"), "The Oirats", Side(25, 25)), Is.False, "one man waits");
            Assert.That(desk.Read(4, Lang.En, "The Ming", Side(50, 44, broke: 6, general: "Zhu"), "The Oirats", Side(25, 25)), Is.True);
            Assert.That(desk.Latest.Text, Is.EqualTo("The Ming: six men break and run"));
            Assert.That(desk.Read(4.5, Lang.En, "The Ming", Side(50, 43, broke: 6, general: "Zhu", fell: 4.5), "The Oirats", Side(25, 25)), Is.True, "a general's fall does not wait");
            Assert.That(desk.Latest.Text, Does.Contain("Zhu is down"));
            Assert.That(desk.Latest.Weight, Is.EqualTo(3));
            Assert.That(desk.Read(5, Lang.En, "The Ming", Side(50, 43, broke: 6, general: "Zhu", fell: 4.5), "The Oirats", Side(25, 25)), Is.False, "nothing is said twice");
            Assert.That(desk.Read(9, Lang.En, "The Ming", Side(50, 43, broke: 6, general: "Zhu", fell: 4.5), "The Oirats", Side(25, 24, dead: 1)), Is.False);
            Assert.That(desk.Read(17, Lang.En, "The Ming", Side(50, 43, broke: 6, general: "Zhu", fell: 4.5), "The Oirats", Side(25, 24, dead: 1)), Is.True);
            Assert.That(desk.Latest.Text, Is.EqualTo("The Oirats: one man killed"));
        }

        [Test]
        public void TheDayDecided_NoNewsOfTheFightComesAnyMore()
        {
            var desk = new NewsDesk();
            desk.Read(0, Lang.En, "The Ming", Side(50, 50, general: "Zhu"), "The Oirats", Side(25, 25));
            Assert.That(desk.Read(20, Lang.En, "The Ming", Side(50, 40, broke: 6, general: "Zhu", fell: 20), "The Oirats", Side(25, 25), true), Is.True, "the fall that decided it is said");
            int said = desk.Log.Count;
            SideNumbers back = Side(50, 45, broke: 6, general: "Zhu", fell: 20);
            back.Rallied = 5;
            Assert.That(desk.Read(40, Lang.En, "The Ming", back, "The Oirats", Side(25, 25), true), Is.False);
            desk.Add(41, "a call", 2);
            Assert.That(desk.Log.Count, Is.EqualTo(said), "men came back after the end");
            desk.Clear();
            desk.Add(1, "the next battle", 2);
            Assert.That(desk.Log.Count, Is.EqualTo(1));
        }

        [Test]
        public void TheReason_IsReadFromTheCourse_AndSaysLessWhereItCannotTell()
        {
            var course = new BattleChronicle();
            course.Read(0, Side(40, 40, general: "Mustafa"), Side(50, 50));
            course.Read(100, Side(40, 30, dead: 8, broke: 2, general: "Mustafa", fell: 98), Side(50, 45, dead: 5));
            course.Read(140, Side(40, 12, dead: 10, fled: 12, broke: 22, general: "Mustafa", fell: 98), Side(50, 44, dead: 6));
            string why = course.Why(Lang.En, "The Ottomans", "The Knights", 1, "collapsed");
            Assert.That(why, Is.EqualTo("The Ottomans broke at 2:20, 42 seconds after Mustafa went down. Ten were killed and twelve left the field."));
            Assert.That(course.Why(Lang.Zh, "奥斯曼军", "骑士团", 1, "collapsed"), Does.StartWith("Mustafa倒下 42 秒后，奥斯曼军于 2:20 溃败。"));
            Assert.That(course.Why(Lang.En, "a", "b", -1, "time"), Is.EqualTo(HudWords.Of(Lang.En, "why.time")));
            var plain = new BattleChronicle();
            plain.Read(0, Side(10, 10), Side(10, 10));
            plain.Read(50, Side(10, 2), Side(10, 9));
            Assert.That(plain.Why(Lang.En, "The Reds", "The Blues", 1, "collapsed"), Is.EqualTo("The Reds were spent: eight of ten men lost."), "neither broken nor a mere remnant");
            Assert.That(plain.Why(Lang.En, "The Reds", "The Blues", 1, "held"), Does.StartWith(HudWords.Of(Lang.En, "why.held")));
        }

        [Test]
        public void ABattlesMarks_AreFew_AndTheDuelsAll()
        {
            Assert.That(MarkRules.Strength("knockdown", false, false, false, false, 100, 0), Is.EqualTo(1f));
            Assert.That(MarkRules.Strength("knockdown", true, false, false, false, 5, 0), Is.EqualTo(0f));
            Assert.That(MarkRules.Strength("knockdown", true, true, false, false, 5, 9), Is.EqualTo(1f), "his own always");
            Assert.That(MarkRules.Strength("killed", true, false, false, false, 5, 0), Is.GreaterThan(0.5f));
            Assert.That(MarkRules.Strength("killed", true, false, false, false, 5, MarkRules.Most), Is.EqualTo(0f));
            Assert.That(MarkRules.Strength("killed", true, false, false, false, 13, 0), Is.LessThan(0.3f), "fading with the distance");
            Assert.That(MarkRules.Strength("killed", true, false, false, true, 60, 9), Is.EqualTo(1f), "a general's fall is marked from anywhere");
        }

        [Test]
        public void TheBodysLine_NamesTheWorstPart_AndWhatItCosts()
        {
            var sound = new double[] { 1, 1, 1, 1, 1, 1 };
            var none = new bool[6];
            Assert.That(BodyWords.Line(Lang.En, sound, none, none), Is.Null);
            Assert.That(BodyWords.Line(Lang.En, new double[] { 1, 0.7, 1, 1, 1, 1 }, none, none), Is.EqualTo("Body hurt"));
            Assert.That(BodyWords.Line(Lang.En, new double[] { 1, 0.7, 1, 0.2, 1, 1 }, none, none), Is.EqualTo("Right arm badly hurt: weaker blows"));
            var broken = new bool[6];
            broken[4] = true;
            Assert.That(BodyWords.Line(Lang.Zh, new double[] { 0.1, 1, 1, 1, 0, 1 }, broken, none), Is.EqualTo("左腿骨折：行动迟缓"));
            Assert.That(BodyWords.Step(1, false, false), Is.EqualTo(0));
            Assert.That(BodyWords.Step(0, true, false), Is.EqualTo(3));
        }

        [Test]
        public void ADuelsEnd_NamesTheWound_OrSaysNothing()
        {
            Assert.That(DuelWhy.Line(Lang.En, "cut", "lThigh", true, 14.2, 1), Is.EqualTo("Bled out 14 seconds after a cut to the left thigh."));
            Assert.That(DuelWhy.Line(Lang.En, "thrust", "head", false, 0, 0), Is.EqualTo("A thrust to the head ended it."));
            Assert.That(DuelWhy.Line(Lang.En, "cut", "rForearm", true, 9, 3), Is.EqualTo("Bled out from three wounds, the deepest a cut to the right forearm."));
            Assert.That(DuelWhy.Line(Lang.En, "cut", "neck", true, 1.1, 1), Is.EqualTo("Bled out one second after a cut to the neck."));
            Assert.That(DuelWhy.Line(Lang.Zh, "cut", "lThigh", true, 14.2, 1), Is.EqualTo("左大腿割伤，14 秒后失血倒下。"));
            Assert.That(DuelWhy.Line(Lang.En, "cut", "tail", true, 3, 1), Is.EqualTo(""), "a part with no word");
        }

        [Test]
        public void WhatWearsHimDown_IsSaidOnlyOnceItTells_HisOwnFirst()
        {
            Assert.That(WearWords.Blood(0.1), Is.Null);
            Assert.That(WearWords.Head(0.15), Is.Null);
            Assert.That(WearWords.Horse(0.2, false, false, false), Is.Null);
            Assert.That(WearWords.Wind(0.3, false), Is.Null);
            Assert.That(WearWords.Line(Lang.En, null, null), Is.Null, "nothing while all is well");
            Assert.That(WearWords.Line(Lang.En, WearWords.Blood(0.5), WearWords.Head(0.5)), Is.EqualTo("Much blood lost \u00b7 Head ringing"));
            Assert.That(WearWords.Horse(1, true, true, true), Is.EqualTo("wear.horseDown"));
            Assert.That(WearWords.Horse(0.6, true, true, false), Is.EqualTo("wear.horseLame"));
            Assert.That(WearWords.Wind(0.9, true), Is.Null, "a horse down has no wind to tell of");
            foreach (string key in new[] { "wear.blood1", "wear.blood2", "wear.blood3", "wear.head1", "wear.head2", "wear.head3", "wear.horseDown", "wear.horseLame", "wear.horseBleeding", "wear.horseHurt", "wear.horseTired", "wear.horseSpent" })
                Assert.That(HudWords.Of(Lang.Zh, key), Is.Not.EqualTo(key).And.Not.EqualTo(HudWords.Of(Lang.En, key)));
        }

        [Test]
        public void TheMarkOverAGeneral_IsGoneNearTheEye()
        {
            Assert.That(GeneralMarkRules.Strength(3f), Is.EqualTo(0f));
            Assert.That(GeneralMarkRules.Strength(7f), Is.InRange(0.1f, 0.8f));
            Assert.That(GeneralMarkRules.Strength(40f), Is.EqualTo(0.9f));
        }

        /// <summary>Agincourt on the clock: fifteen of thirty-five English stood, and the card had them cut down. The words follow the ending the simulation names, whatever the figures.</summary>
        [Test]
        public void AnEndingThatIsNoRout_SaysSo_AndNobodyIsCutDown()
        {
            var course = new BattleChronicle();
            course.Read(0, Side(31, 31), Side(35, 35));
            course.Read(100, Side(31, 10, dead: 10, fled: 3, broke: 20), Side(35, 20, dead: 10, fled: 4, broke: 20));
            course.Read(480, Side(31, 7, dead: 16, fled: 3, broke: 20), Side(35, 15, dead: 14, fled: 4, broke: 20));
            foreach (Lang lang in new[] { Lang.En, Lang.Zh })
                foreach (string how in new[] { "time", "standstill" })
                {
                    // (nobody holds it, or the figures do not bear the winner out: only what happened)
                    Assert.That(course.Why(lang, "a", "b", -1, how), Is.EqualTo(HudWords.Of(lang, "why." + how)));
                    Assert.That(course.Why(lang, "a", "b", 0, how), Is.EqualTo(HudWords.Of(lang, "why." + how)));
                }
            Assert.That(course.Why(Lang.En, "The French", "The English", 1, "standstill"), Is.EqualTo("Neither side came on again. The English had more men still fighting, 15 to 7."));
            // (ground to hold: a standstill is its holder's whatever the count, the clock's end where neither has a quarter more)
            Assert.That(course.Why(Lang.En, "The French", "The English", 0, "standstill", true), Is.EqualTo("Neither side came on again. The French kept the ground they had to hold."));
            Assert.That(course.Why(Lang.En, "The French", "The English", 1, "time", true), Does.EndWith("The English had more men still fighting, 15 to 7."));
            Assert.That(course.Why(Lang.En, "The French", "The English", 0, "an ending not known here"), Does.StartWith("The English lost 20 of 35 men."), "only the count");
            // cut down: beaten, next to nobody left standing, most of the lost dead, and the line not broken
            var cut = new BattleChronicle();
            cut.Read(0, Side(35, 35), Side(35, 35));
            cut.Read(200, Side(35, 2, dead: 18, fled: 11, broke: 11), Side(35, 17));
            Assert.That(cut.Why(Lang.En, "The French", "b", 1, "collapsed"), Does.StartWith("The French were cut down before their line broke."));
        }

        [Test]
        public void WhatBroughtThemDown_IsSaidTheGreatestPartFirst()
        {
            var side = new SideNumbers { Start = 40, Fit = 4, ToShot = 26, ToHand = 5, ToHorse = 5 };
            Assert.That(FelledWords.Line(Lang.En, "The French", side), Does.StartWith("The French: 26 by arrows and shot, ").And.EndsWith(".").And.Not.Contain("cannon"));
            Assert.That(FelledWords.Line(Lang.Zh, "法军", side), Does.StartWith("法军：中箭或中弹 26 人，"));
            Assert.That(FelledWords.Line(Lang.En, "The French", new SideNumbers { Start = 40, Fit = 40 }), Is.Null);
        }

        [Test]
        public void AnArmsMood_ComesOfItsFearAndItsBroken()
        {
            Assert.That(Mood.Key(0.1, 0, 20), Is.EqualTo("mood.steady"));
            Assert.That(Mood.Key(0.4, 0, 20), Is.EqualTo("mood.wavering"));
            Assert.That(Mood.Key(0.1, 6, 20), Is.EqualTo("mood.breaking"));
            Assert.That(Mood.Key(0, 0, 0), Is.EqualTo("mood.gone"));
        }
    }
}

namespace Hacs.Menu.Tests
{
    /// <summary>The player's keys, the fall and waking as another, and the hints.</summary>
    public class BattleScreenHandsTests
    {
        [Test]
        public void EveryActionHasItsOwnKey_AndAWordInBoth()
        {
            var keys = new System.Collections.Generic.HashSet<string>();
            foreach (KeyAction a in KeyBook.All)
            {
                Assert.That(keys.Add(a.First), Is.True, a.Id + " shares " + a.First);
                Assert.That(HudWords.Of(Lang.En, a.Word), Is.Not.EqualTo(a.Word), a.Id);
                Assert.That(HudWords.Of(Lang.Zh, a.Word), Is.Not.EqualTo(HudWords.Of(Lang.En, a.Word)), a.Id);
            }
        }

        [Test]
        public void AKeyGivenAway_ChangesPlaces_AndTheFightHearsThePagesOwn()
        {
            var book = new KeyBook();
            Assert.That(book.Route("t"), Is.EqualTo("t"));
            Assert.That(book.Bind("guard", "q"), Is.True);
            Assert.That(book.Route("q"), Is.EqualTo("t"), "the new key goes to the fight as the page's guard");
            Assert.That(book.Route("t"), Is.EqualTo("q"), "and the roll took the old one");
            Assert.That(book.Route("arrowup"), Is.EqualTo("arrowup"));
            Assert.That(book.Route("1"), Is.Null, "an arm is the screen's own");
            Assert.That(book.Bind("guard", "escape"), Is.False);
            KeyBook again = KeyBook.Load(book.Save());
            Assert.That(again.KeyOf("guard"), Is.EqualTo("q"));
            Assert.That(again.KeyOf("roll"), Is.EqualTo("t"));
            again.Reset();
            Assert.That(again.Save(), Is.EqualTo(""));
            Assert.That(KeyBook.Load("guard=w").KeyOf("guard"), Is.EqualTo("t"), "a saved pair that would share a key is not taken");
            Assert.That(KeyBook.Load("nonsense|=|x=").Changed, Is.False);
        }

        [Test]
        public void HeFalls_ThePictureCloses_AndHeWakesAsTheNext()
        {
            var fall = new HandOff();
            Assert.That(fall.Step(10, 3, false, -1), Is.False);
            Assert.That(fall.Dark(10), Is.EqualTo(0));
            Assert.That(fall.Step(11, 3, true, 8), Is.False);
            Assert.That(fall.Falling, Is.True);
            Assert.That(fall.Dark(13.5), Is.InRange(0.3, 0.7));
            Assert.That(fall.Step(16, 3, true, 9), Is.True);
            Assert.That(fall.To, Is.EqualTo(9), "whoever is nearest when he wakes");
            Assert.That(fall.Step(16.1, 3, true, 9), Is.False, "the old man's death is not a new one");
            Assert.That(fall.Falling, Is.False);
            Assert.That(fall.Dark(17), Is.EqualTo(0));
            Assert.That(fall.Step(20, 9, true, -1), Is.False);
            Assert.That(fall.Falling, Is.True, "each later death the same");
            Assert.That(fall.Step(26, 9, true, -1), Is.True);
            Assert.That(fall.To, Is.EqualTo(-1), "nobody left");
            Assert.That(fall.Step(27, 9, true, -1), Is.False);
            Assert.That(fall.Falling, Is.False);
        }

        [Test]
        public void AManThePlayerTookHimself_FallsAsAnyOther()
        {
            var fall = new HandOff();
            Assert.That(fall.Step(1, 3, true, 8), Is.False);
            Assert.That(fall.Step(6.5, 3, true, 8), Is.True);
            Assert.That(fall.Step(8, 8, false, 9), Is.False);
            // (he takes his general by hand, and the general falls)
            Assert.That(fall.Step(10, 0, false, 8), Is.False);
            Assert.That(fall.Step(11, 0, true, 8), Is.False);
            Assert.That(fall.Falling, Is.True);
            Assert.That(fall.Step(16.5, 0, true, 8), Is.True);
            Assert.That(fall.To, Is.EqualTo(8));
        }

        [Test]
        public void AHint_IsGoneOnceLearnt_AndAChanceNever()
        {
            var book = new HintBook();
            Assert.That(book.Pick(new[] { "special" }, new[] { "strike", "guard", "lock" }), Is.EqualTo(new[] { "special", "strike", "guard" }));
            for (int i = 0; i < HintBook.Learnt; i++) Assert.That(book.Did("strike"), Is.True);
            Assert.That(book.Did("strike"), Is.False);
            book = HintBook.Load(book.Save());
            Assert.That(book.Pick(new[] { "special" }, new[] { "strike", "guard", "lock" }), Is.EqualTo(new[] { "special", "guard", "lock" }));
        }

        [Test]
        public void TheMovesHaveTheWebsNames()
        {
            Assert.That(MoveNames.Of("hammerOverhead"), Is.EqualTo("Hammer"));
            Assert.That(MoveNames.Of("artMordhau"), Is.EqualTo("Mordhau"));
            Assert.That(NameParts.Chinese("Sire Charles de Montmorency"), Is.EqualTo("查理·德·蒙莫朗西爵士").Or.Contains("蒙莫朗西"));
            Assert.That(NameParts.Chinese("Wang Da"), Is.EqualTo("王大"));
            Assert.That(NameParts.Chinese("The French"), Is.EqualTo("法军"));
            Assert.That(NameParts.Chinese("Somebody Unheardof"), Is.Null);
            Assert.That(MoveNames.Of("nonsense"), Is.Null);
            Assert.That(MoveNames.Of("hammerOverhead", Lang.En), Is.EqualTo("Hammer overhead"), "which of the hammer's blows");
            Assert.That(MoveNames.Of("clubR", Lang.En), Is.EqualTo("Club"));
        }
    }
}
