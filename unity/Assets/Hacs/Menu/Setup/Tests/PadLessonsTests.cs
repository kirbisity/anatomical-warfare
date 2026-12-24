using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Hacs.Game.Tutorial;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>The tutorial said for a pad (Menu's PadLessons) against the tutorial's own steps.</summary>
    [TestFixture]
    public class PadLessonsTests
    {
        [Test]
        public void EveryStepThatNamesAKeyOrTheMouse_IsSaidForAPad_AndNoOtherIs()
        {
            // (a step's words name a key as one bold cap, or the mouse and its click)
            var hands = new Regex(@"<b>([A-Z0-9;=.]|Tab|Shift|Space|T at[^<]*)</b>|<b>(Hold|tap) T</b>|mouse|<b>Click|<b>click|W A S D");
            var said = new HashSet<string>(PadLessons.Steps);
            var steps = TutorialSteps.All.Select(s => (s.Key, s.Mouse)).Concat(BattleSteps.All.Select(s => (s.Key, s.Mouse))).ToList();
            foreach ((string key, string mouse) in steps)
                Assert.That(said.Contains(key), Is.EqualTo(hands.IsMatch(mouse)), key + ": " + mouse);
            Assert.That(said.IsSubsetOf(steps.Select(s => s.Key)), Is.True, "a lesson for a step there is not");
        }
    }
}
