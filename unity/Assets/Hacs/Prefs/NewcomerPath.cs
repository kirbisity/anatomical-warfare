using System;

namespace Hacs.Prefs
{
    /// <summary>
    /// How far a player has come from his first start: the tutorial's basics (kept as the web's "tutorialDone"), the battle lesson, the second lesson (bow, wrestling, armour,
    /// deflect), and whether he has fought a battle. From it come what is offered him next and the line on the battle that is a good first one. Pure: the store is handed in.
    /// </summary>
    public sealed class NewcomerPath
    {
        public const string Basics = "basics", BattleLesson = "battle", Arms = "arms";

        /// <summary>The battle a newcomer is offered (its key in scenarios.json) and the side he takes there (0 red, 1 blue): Qi Jiguang's own.</summary>
        public const string FirstBattle = "qiJiguang";
        public const int FirstBattleSide = 1;

        private readonly IPrefsStore _store;

        public NewcomerPath(IPrefsStore store) => _store = store ?? throw new ArgumentNullException(nameof(store));

        /// <summary>
        /// Once, on a store kept before the lessons were split: whoever had finished the old yard had done all of it, so both the basics and the second lesson are his; whoever has
        /// opened a war or given orders before is no newcomer to battles.
        /// </summary>
        public void Migrate()
        {
            if (_store.HasKey(PrefKeys.Lessons)) return;
            _store.SetString(PrefKeys.Lessons, _store.GetInt(PrefKeys.TutorialDone) == 1 ? Arms : "");
            string hints = _store.GetString(PrefKeys.HintsLearnt) ?? "";
            if (_store.HasKey(PrefKeys.BattleBranch) || hints.IndexOf("wheel", StringComparison.Ordinal) >= 0) Fought = true;
        }

        public bool Done(string lesson) =>
            lesson == Basics ? _store.GetInt(PrefKeys.TutorialDone) == 1 : Array.IndexOf((_store.GetString(PrefKeys.Lessons) ?? "").Split('|'), lesson) >= 0;

        public void Finish(string lesson)
        {
            if (Done(lesson)) return;
            if (lesson == Basics) { _store.SetInt(PrefKeys.TutorialDone, 1); return; }
            string kept = _store.GetString(PrefKeys.Lessons) ?? "";
            _store.SetString(PrefKeys.Lessons, kept.Length > 0 ? kept + "|" + lesson : lesson);
        }

        /// <summary>He has fought a battle to its end.</summary>
        public bool Fought { get => _store.GetInt(PrefKeys.FoughtBattle) == 1; set => _store.SetInt(PrefKeys.FoughtBattle, value ? 1 : 0); }

        /// <summary>The lesson the tutorial's card opens on: the first of the three not done; with all done the battle's, the one worth another turn.</summary>
        public string Next => !Done(Basics) ? Basics : !Done(BattleLesson) && !Fought ? BattleLesson : !Done(Arms) ? Arms : BattleLesson;
    }
}
