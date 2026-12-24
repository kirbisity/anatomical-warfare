using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The gamepad's rules: where the choice goes, how a held way steps, the book of its buttons, their pictures and names, the shakes, a line written with it.</summary>
    [TestFixture]
    public class PadTests
    {
        private static PadBox Box(float x, float y, float w = 100, float h = 40) => new PadBox(x, y, w, h);

        // ---- where the choice goes ----

        [Test]
        public void TheChoice_GoesStraightAhead_BeforeAside()
        {
            // two rows of three
            var all = new List<PadBox> { Box(0, 0), Box(120, 0), Box(240, 0), Box(0, 60), Box(120, 60), Box(240, 60) };
            Assert.That(PadField.Next(all, all[0], PadWay.Right, 0), Is.EqualTo(1));
            Assert.That(PadField.Next(all, all[1], PadWay.Down, 1), Is.EqualTo(4));
            Assert.That(PadField.Next(all, all[5], PadWay.Up, 5), Is.EqualTo(2));
            Assert.That(PadField.Next(all, all[4], PadWay.Left, 4), Is.EqualTo(3));
            Assert.That(PadField.Next(all, all[2], PadWay.Right, 2), Is.EqualTo(-1), "nothing that way: it stays");
            Assert.That(PadField.Next(all, all[0], PadWay.Up, 0), Is.EqualTo(-1));
        }

        [Test]
        public void TheHomeScreensPlates_LeadToTheLinksUnderThem_AndBack()
        {
            // the wide plate, the one beside it, and a centred row of small links below
            var all = new List<PadBox> { Box(100, 100, 500, 160), Box(620, 100, 500, 160), Box(200, 420, 120, 30), Box(340, 420, 120, 30), Box(700, 420, 120, 30) };
            int link = PadField.Next(all, all[0], PadWay.Down, 0);
            Assert.That(link, Is.EqualTo(2).Or.EqualTo(3));
            Assert.That(PadField.Next(all, all[1], PadWay.Down, 1), Is.EqualTo(4));
            Assert.That(PadField.Next(all, all[4], PadWay.Up, 4), Is.EqualTo(1));
        }

        [Test]
        public void ASmallButtonOnACardsCorner_IsReached_AndLeft()
        {
            // a battle card, its info button in its lower right corner, the next card beside it
            var all = new List<PadBox> { Box(0, 0, 300, 200), Box(265, 165, 28, 28), Box(320, 0, 300, 200) };
            Assert.That(PadField.Next(all, all[0], PadWay.Down, 0), Is.EqualTo(1));
            Assert.That(PadField.Next(all, all[1], PadWay.Up, 1), Is.EqualTo(0));
            Assert.That(PadField.Next(all, all[1], PadWay.Right, 1), Is.EqualTo(2));
        }

        [Test]
        public void ButtonsInOneRow_OfUnequalHeights_AreNotUnderEachOther()
        {
            var all = new List<PadBox> { Box(0, 0, 100, 40), Box(110, 6, 100, 46), Box(0, 80, 100, 40) };
            Assert.That(PadField.Next(all, all[0], PadWay.Down, 0), Is.EqualTo(2));
        }

        [Test]
        public void EveryThingOnAScreen_CanBeReached()
        {
            // rows of unlike widths, as the setup panel's are
            var all = new List<PadBox>();
            float y = 0;
            foreach (int n in new[] { 1, 2, 5, 3, 1, 4, 7 })
            {
                for (int i = 0; i < n; i++) all.Add(Box(i * (420f / n), y, 420f / n - 8, 30));
                y += 38;
            }
            var seen = new HashSet<int> { 0 };
            var next = new Queue<int>(seen);
            while (next.Count > 0)
            {
                int at = next.Dequeue();
                foreach (PadWay way in new[] { PadWay.Up, PadWay.Down, PadWay.Left, PadWay.Right })
                {
                    int to = PadField.Next(all, all[at], way, at);
                    if (to >= 0 && seen.Add(to)) next.Enqueue(to);
                }
            }
            Assert.That(seen.Count, Is.EqualTo(all.Count));
        }

        [Test]
        public void WithItsThingGone_TheChoiceGoesToTheNearest_AndAScreenRemembers()
        {
            var all = new List<PadBox> { Box(0, 0), Box(120, 0), Box(0, 200) };
            Assert.That(PadField.Nearest(all, 130, 60), Is.EqualTo(1));
            Assert.That(PadField.Nearest(new List<PadBox>(), 0, 0), Is.EqualTo(-1));
            var memory = new PadMemory();
            memory.Keep("levels", "war-steppe");
            Assert.That(memory.Of("levels"), Is.EqualTo("war-steppe"));
            Assert.That(memory.Of("home"), Is.Null);
            memory.Forget("levels");
            Assert.That(memory.Of("levels"), Is.Null);
        }

        // ---- steps ----

        [Test]
        public void AHeldWay_StepsOnce_Waits_ThenRuns()
        {
            var steps = new PadSteps();
            PadInput down = default(PadInput).With(PadKey.Down);
            int made = 0;
            for (double t = 0; t < 0.3; t += 1 / 60.0) if (steps.Step(down, t)) made++;
            Assert.That(made, Is.EqualTo(1), "a tap is one step");
            Assert.That(steps.Way, Is.EqualTo(PadWay.Down));
            int second = 0, third = 0;
            for (double t = 0.3; t < 1.3; t += 1 / 60.0) if (steps.Step(down, t)) second++;
            for (double t = 1.3; t < 2.3; t += 1 / 60.0) if (steps.Step(down, t)) third++;
            Assert.That(second, Is.GreaterThan(5));
            Assert.That(third, Is.GreaterThan(second), "quicker the longer it is held");
            Assert.That(steps.Stride, Is.GreaterThan(1), "and a value moves by more");
            Assert.That(steps.Step(default, 2.4), Is.False);
            Assert.That(steps.Step(down, 2.5), Is.True);
            Assert.That(steps.Stride, Is.EqualTo(1), "let go, it begins again");
            steps.Swallow();
            for (double t = 2.5; t < 5; t += 1 / 60.0) Assert.That(steps.Step(down, t), Is.False, "held into a new panel it moves nothing there");
        }

        [Test]
        public void TheStick_ChoosesItsGreaterWay_AndDoesNotChatter()
        {
            Assert.That(PadSteps.WayOf(new PadInput { LeftX = 0.5f }, PadWay.None), Is.EqualTo(PadWay.None));
            Assert.That(PadSteps.WayOf(new PadInput { LeftX = 0.5f }, PadWay.Right), Is.EqualTo(PadWay.Right), "still held");
            Assert.That(PadSteps.WayOf(new PadInput { LeftX = 0.9f, LeftY = -0.3f }, PadWay.None), Is.EqualTo(PadWay.Right));
            Assert.That(PadSteps.WayOf(new PadInput { LeftY = -0.8f, LeftX = 0.85f }, PadWay.Down), Is.EqualTo(PadWay.Down), "a stick held down leans a little");
            Assert.That(PadSteps.WayOf(new PadInput { LeftY = 0.9f }, PadWay.None), Is.EqualTo(PadWay.Up));
        }

        [Test]
        public void TheDeadMiddle_GivesNothing_AndTheRimAll()
        {
            Assert.That(PadStick.Shape(0.1f, 0.1f, 0.15f).Throw, Is.EqualTo(0));
            Assert.That(PadStick.Shape(0.16f, 0, 0.15f).Throw, Is.LessThan(0.05f), "it starts from nothing");
            Assert.That(PadStick.Shape(0, 1, 0.15f).Y, Is.EqualTo(1).Within(1e-5));
            Assert.That(PadStick.Shape(0.8f, 0.8f, 0.25f).Throw, Is.EqualTo(1), "a square stick's corner is no more than the rim");
        }

        [Test]
        public void TheReader_TellsAPressFromAHold()
        {
            var pad = new PadReader();
            PadInput a = default(PadInput).With(PadKey.A);
            pad.Step(a, 1);
            Assert.That(pad.Pressed(PadKey.A) && pad.Held(PadKey.A) && pad.Touched, Is.True);
            Assert.That(pad.First(), Is.EqualTo(PadKey.A));
            pad.Step(a, 1.5);
            Assert.That(pad.Pressed(PadKey.A), Is.False);
            Assert.That(pad.Touched, Is.False, "a button merely held is no new touch");
            Assert.That(pad.HeldFor(PadKey.A, 1.5), Is.EqualTo(0.5).Within(1e-9));
            pad.Step(default, 1.6);
            Assert.That(pad.Released(PadKey.A), Is.True);
        }

        // ---- the book ----

        [Test]
        public void EveryButtonHasOneAction_AndTwoChangePlaces()
        {
            var book = new PadBook();
            var seen = new HashSet<PadKey>();
            foreach (PadAction a in PadBook.All)
            {
                Assert.That(seen.Add(book.KeyOf(a.Id)), Is.True, a.Id);
                Assert.That(HudWords.Of(Lang.En, a.Word), Is.Not.EqualTo(a.Word), a.Id + " has a word");
            }
            Assert.That(seen.Contains(PadKey.Menu), Is.False, "the pause keeps its own");
            Assert.That(book.Bind("guard", PadKey.RB), Is.True);
            Assert.That(book.KeyOf("guard"), Is.EqualTo(PadKey.RB));
            Assert.That(book.KeyOf("stepOut"), Is.EqualTo(PadKey.LB));
            Assert.That(book.Bind("guard", PadKey.Menu), Is.False);
            PadBook again = PadBook.Load(book.Save());
            Assert.That(again.KeyOf("guard"), Is.EqualTo(PadKey.RB));
            Assert.That(again.KeyOf("stepOut"), Is.EqualTo(PadKey.LB));
            Assert.That(PadBook.Load("guard=RB").Changed, Is.False, "one button to two actions: as at first");
            Assert.That(PadBook.Load("nonsense|x=y|guard=99").Changed, Is.False);
            again.Reset();
            Assert.That(again.Save(), Is.EqualTo(""));
        }

        [Test]
        public void ThePadsSettings_AreKept_AndHeldToSense()
        {
            var s = new PadSettings { Dead = 25, Look = 130, Invert = true };
            PadSettings back = PadSettings.Load(s.Save());
            Assert.That(back.Dead == 25 && back.Look == 130 && back.Invert, Is.True);
            PadSettings odd = PadSettings.Load("dead=900|look=x|foo");
            Assert.That(odd.Dead == 15 && odd.Look == 100 && !odd.Invert, Is.True);
        }

        // ---- pictures and names ----

        [Test]
        public void EveryButton_HasItsPictureAndName_OnEachPad_InBothLanguages()
        {
            foreach (PadFamily family in new[] { PadFamily.Xbox, PadFamily.PlayStation })
                foreach (PadKey key in Enum.GetValues(typeof(PadKey)))
                {
                    if (key == PadKey.None) continue;
                    PadPicture p = PadGlyphs.Of(key, family);
                    Assert.That(p.Shape == PadShape.Cross ? p.Way != PadWay.None : p.Mark.Length > 0, Is.True, family + " " + key);
                    foreach (Lang lang in new[] { Lang.En, Lang.Zh }) Assert.That(PadGlyphs.Name(key, family, lang), Is.Not.Empty, family + " " + key);
                }
            Assert.That(PadGlyphs.Name(PadKey.LT, PadFamily.PlayStation, Lang.En), Is.EqualTo("L2"));
            Assert.That(PadGlyphs.FamilyOf("DualSenseGamepadHID"), Is.EqualTo(PadFamily.PlayStation));
            Assert.That(PadGlyphs.FamilyOf("XInputControllerWindows"), Is.EqualTo(PadFamily.Xbox));
            Assert.That(PadGlyphs.FamilyOf(null), Is.EqualTo(PadFamily.Xbox));
        }

        [Test]
        public void ASentence_NamesThePlayersOwnButtons()
        {
            var book = new PadBook();
            Assert.That(PadGlyphs.Fill("Hold {guard}. {=B}: never mind", book, PadFamily.Xbox, Lang.En), Is.EqualTo("Hold LB. B: never mind"));
            book.Bind("guard", PadKey.RT);
            Assert.That(PadGlyphs.Fill("Hold {guard}", book, PadFamily.PlayStation, Lang.En), Is.EqualTo("Hold R2"));
            Assert.That(PadGlyphs.Fill("{name} stays", book, PadFamily.Xbox, Lang.En), Is.EqualTo("{name} stays"));
        }

        [Test]
        public void TheTutorialsSteps_ForAPad_NameOnlyButtonsThereAre_AndTheSameInBothLanguages()
        {
            var mark = new Regex(@"\{(\w+)\}");
            int n = 0;
            foreach (string step in PadLessons.Steps)
            {
                var ids = new List<HashSet<string>>();
                foreach (Lang lang in new[] { Lang.En, Lang.Zh })
                {
                    string said = PadLessons.Of(step, lang);
                    var set = new HashSet<string>();
                    foreach (Match m in mark.Matches(said))
                    {
                        Assert.That(PadBook.Action(m.Groups[1].Value), Is.Not.Null, step + ": " + m.Value);
                        set.Add(m.Groups[1].Value);
                    }
                    Assert.That(PadGlyphs.Fill(said, new PadBook(), PadFamily.Xbox, lang), Does.Not.Contain("{"));
                    Assert.That(Regex.Matches(said, "<b>").Count, Is.EqualTo(Regex.Matches(said, "</b>").Count), step);
                    ids.Add(set);
                }
                Assert.That(ids[0], Is.EquivalentTo(ids[1]), step);
                n++;
            }
            Assert.That(n, Is.GreaterThan(20));
            Assert.That(PadLessons.Of("charge", Lang.En), Is.Null, "its words name no button");
        }

        // ---- shakes ----

        [Test]
        public void ABlowTaken_ShakesMoreThanOneGiven_AndItDiesAway()
        {
            PadPulse gave = PadRumble.Of("landed", true, 0.6f), took = PadRumble.Of("landed", false, 0.6f), blocked = PadRumble.Of("blocked", false, 0.6f);
            Assert.That(took.Low, Is.GreaterThan(gave.Low * 2));
            Assert.That(blocked.Low, Is.LessThan(took.Low));
            Assert.That(PadRumble.Of("footfall", true, 1).None, Is.True);
            var pad = new PadRumble();
            pad.Add(took, 10);
            pad.Add(gave, 10);
            Assert.That(pad.Levels(10.01).Low, Is.EqualTo(took.Low).Within(1e-4), "the strongest, not the sum");
            Assert.That(pad.Levels(10.01, 0.5f).Low, Is.EqualTo(took.Low / 2).Within(1e-4));
            Assert.That(pad.Levels(11), Is.EqualTo((0f, 0f)));
        }

        // ---- a line written ----

        [Test]
        public void AName_IsWritten_WithItsCapitals()
        {
            var line = new PadText("", 12);
            foreach (char c in "edric") line.Type(c);
            line.Type(' ');
            Assert.That(line.Type(' '), Is.False, "no two spaces");
            foreach (char c in "tall") line.Type(c);
            Assert.That(line.Text, Is.EqualTo("Edric Tall"));
            line.Shift();
            line.Type('x');
            line.Type('y');
            Assert.That(line.Text, Is.EqualTo("Edric TallXy"));
            Assert.That(line.Type('z'), Is.False, "no longer than it may be");
            line.Delete();
            Assert.That(line.Text, Is.EqualTo("Edric TallX"));
            line.Put(null);
            Assert.That(line.Text, Is.EqualTo(""));
            line.Delete();
            Assert.That(line.Type(' '), Is.False);
        }

        [Test]
        public void ANameByTheDice_IsAlwaysOne_AndFitsAFighter()
        {
            for (double a = 0; a <= 1.0001; a += 0.01)
                for (double b = 0; b <= 1.0001; b += 0.2)
                {
                    string name = PadNames.Draw(a, b);
                    Assert.That(name.Length, Is.InRange(2, 32));
                }
        }

        [Test]
        public void TheFloorsCursor_StartsSlow_AndSnaps()
        {
            Assert.That(PadCursor.Snapped(3.26), Is.EqualTo(3.5));
            Assert.That(PadCursor.Snapped(-3.2), Is.EqualTo(-3.0));
            float first = PadCursor.Move(1, 0, 600, 1 / 60f), later = PadCursor.Move(1, 2, 600, 1 / 60f);
            Assert.That(later, Is.GreaterThan(first * 2));
            Assert.That(PadCursor.Move(-0.5f, 2, 600, 1 / 60f), Is.EqualTo(-later / 4).Within(1e-4), "a small push is fine work");
        }
    }
}
