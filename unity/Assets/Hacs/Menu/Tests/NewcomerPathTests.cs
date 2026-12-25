using Hacs.Prefs;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>What a new player is offered next, and that one from before the lessons were split loses nothing.</summary>
    public class NewcomerPathTests
    {
        private sealed class MemoryPrefs : IPrefsStore
        {
            private readonly System.Collections.Generic.Dictionary<string, object> _kept = new System.Collections.Generic.Dictionary<string, object>();
            public bool HasKey(string key) => _kept.ContainsKey(key);
            public string GetString(string key) => _kept.TryGetValue(key, out object v) ? v as string ?? "" : "";
            public void SetString(string key, string value) => _kept[key] = value;
            public int GetInt(string key) => _kept.TryGetValue(key, out object v) && v is int n ? n : 0;
            public void SetInt(string key, int value) => _kept[key] = value;
        }

        private static NewcomerPath Path(MemoryPrefs store) { var path = new NewcomerPath(store); path.Migrate(); return path; }

        [Test]
        public void AStranger_GoesFromTheBasicsToTheBattle_ThenAFirstBattle_ThenTheSecondLesson()
        {
            NewcomerPath path = Path(new MemoryPrefs());
            Assert.That(path.Next, Is.EqualTo(NewcomerPath.Basics));
            path.Finish(NewcomerPath.Basics);
            Assert.That(path.Next, Is.EqualTo(NewcomerPath.BattleLesson));
            path.Finish(NewcomerPath.BattleLesson);
            Assert.That(path.Fought, Is.False);
            Assert.That(path.Offered, Is.EqualTo(NewcomerPath.FirstBattle));
            path.Fight(NewcomerPath.FirstBattle);
            Assert.That(path.Offered, Is.EqualTo(NewcomerPath.HarderBattle));
            path.Fight(NewcomerPath.HarderBattle);
            Assert.That(path.Offered, Is.Null, "both fought: he finds his own way");
            Assert.That(path.Next, Is.EqualTo(NewcomerPath.Arms));
            path.Finish(NewcomerPath.Arms);
            path.Finish(NewcomerPath.Arms);
            Assert.That(path.Next, Is.EqualTo(NewcomerPath.BattleLesson));
            Assert.That(path.Done(NewcomerPath.BattleLesson) && path.Done(NewcomerPath.Basics), Is.True);
        }

        [Test]
        public void WhoeverHadDoneTheOldYard_HasBothHalves_AndWhoeverHadFought_IsNoNewcomer()
        {
            var store = new MemoryPrefs();
            store.SetInt(PrefKeys.TutorialDone, 1);
            store.SetString(PrefKeys.BattleBranch, "ming");
            NewcomerPath path = Path(store);
            Assert.That(path.Done(NewcomerPath.Basics) && path.Done(NewcomerPath.Arms), Is.True);
            Assert.That(path.Fought, Is.True);
            // (and what is kept now is not read again as old)
            store.SetInt(PrefKeys.FoughtBattle, 0);
            path.Migrate();
            Assert.That(path.Fought, Is.False);
            for (int i = 0; i < 3; i++) path.Fight(null);
            Assert.That(path.Offered, Is.Null, "three battles of his own choosing: the offer goes");
        }

        [Test]
        public void WhoeverLeftTheOldYardHalfway_BeginsAtTheBasics_AsBefore()
        {
            var store = new MemoryPrefs();
            NewcomerPath path = Path(store);
            path.Finish(NewcomerPath.Basics);
            Assert.That(Path(store).Done(NewcomerPath.Arms), Is.False, "the basics alone are not the second lesson");
        }
    }
}
