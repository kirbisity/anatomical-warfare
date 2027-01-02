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
        public void TheLessonsNameTheKeysAsTheyAreBound()
        {
            var steps = TutorialSteps.All.Select(s => (s.Key, s.Mouse, s.ZhMouse)).Concat(BattleSteps.All.Select(s => (s.Key, s.Mouse, s.ZhMouse))).ToList();
            var first = new KeyBook();
            foreach ((string key, string en, string zh) in steps)
            {
                Assert.That(KeyLessons.Fill(en, first, Lang.En), Is.EqualTo(en), key + ": as they are at first");
                Assert.That(KeyLessons.Fill(zh, first, Lang.Zh), Is.EqualTo(zh), key);
            }
            var own = new KeyBook();
            // (every key the lessons name given another that they do not name)
            string[] ids = { "run", "jump", "lock", "guard", "stepOut", "special", "formation", "order.line", "order.wedge", "order.square", "fire", "order.crescent", "order.original", "sidearm",
                "order.fallback", "order.advance", "order.hold", "forward", "left", "back", "right" };
            string[] keys = { "f3", "f4", "f5", "f6", "f7", "f9", "f10", "f11", "f12", "insert", "home", "end", "pageup", "pagedown", "delete", "f13", "f14", "f15", "f16", "f17", "f18" };
            for (int i = 0; i < ids.Length; i++) Assert.That(own.Bind(ids[i], keys[i]), Is.True, ids[i]);
            var old = new Regex(@"<b>(Hold |tap |按住 |轻点 )?(Shift|Space|空格|Tab|[A-Z0-9;=.])( at[^<]*)?</b>|W A S D|and W\)|加 W|\((Tab|H|Shift) |（(H|Shift) |press E|按 E|按 Tab|按 H");
            foreach ((string key, string en, string zh) in steps)
            {
                Assert.That(KeyLessons.Fill(en, own, Lang.En), Does.Not.Match(old.ToString()), key);
                Assert.That(KeyLessons.Fill(zh, own, Lang.Zh), Does.Not.Match(old.ToString()), key);
            }
            Assert.That(KeyLessons.Fill("<b>Hold T</b>", own, Lang.En), Is.EqualTo("<b>Hold F6</b>"));
        }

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
