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

        /// <summary>
        /// The battles a newcomer is offered (their keys in scenarios.json), each on its blue side: Qi Jiguang's, which his army carries even with a general who stands still
        /// (6 of 6 seeds, under a minute); then Cerignola with Gonzalo's Spaniards behind their ditch, who win about three of five in some four minutes (21 of 35 fights, 12-25).
        /// </summary>
        public const string FirstBattle = "qiJiguang", HarderBattle = "cerignola";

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
            if (_store.HasKey(PrefKeys.BattleBranch) || hints.IndexOf("wheel", StringComparison.Ordinal) >= 0) _store.SetInt(PrefKeys.FoughtBattle, Enough);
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

        // (from this many on he is no newcomer to battles, whichever they were)
        private const int Enough = 3;

        /// <summary>How many battles he has fought to their end, counted no further than it matters.</summary>
        public int Battles => _store.GetInt(PrefKeys.FoughtBattle);

        /// <summary>He has fought a battle to its end.</summary>
        public bool Fought => Battles > 0;

        /// <summary>A battle fought to its end (<paramref name="key"/>: a battle card's; null: one of his own making).</summary>
        public void Fight(string key) => _store.SetInt(PrefKeys.FoughtBattle, key == HarderBattle ? Enough : Math.Min(Enough, Battles + 1));

        /// <summary>The battle offered him now: a good first one, after it a harder one until he has fought that or two others; null: none.</summary>
        public string Offered => Battles == 0 ? FirstBattle : Battles < Enough ? HarderBattle : null;

        /// <summary>The lesson the tutorial's card opens on: the first of the three not done; with all done the battle's, the one worth another turn.</summary>
        public string Next => !Done(Basics) ? Basics : !Done(BattleLesson) && !Fought ? BattleLesson : !Done(Arms) ? Arms : BattleLesson;
    }
}
