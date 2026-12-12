// src/story/chapters/ (slice B3-S1): the story's eight chapters, its comrades, family, flashbacks and interludes. The text and the cards are
// data (StoryChaptersTables.g.cs, gen-story.mjs, from the live modules: the card builders of kit.js, chapPromotionCards, chapFallenCard and the
// rest, ran there and their cards are in it); the code is here: kit.js's readers (chapComrade ... chapHeroUp), flashbacks.js:14 fbFellInBattle,
// and every function the data holds (a card's, scene's, script line's or flashback's `when`, a scene's `adjust`, deploy.js's `ordered`),
// each the port of its source text (FUNCTIONS: the text keys it; StoryChaptersTests asks that every text has one). A closure's own values
// (chapFallenCard's comradeId, chapPromotionCards' rank, how and vacancy) are in the card's id the builder wrote: `${chapterId}-fell-${id}`,
// `${chapterId}-promoted-${rank.id}-${how}`; the chapters that pass `vacancy: true` are named here as the source's call sites do.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>The story's tables, each the source's value (StoryJs): read once per instance from the generated JSON.</summary>
    public sealed partial class StoryChaptersTables
    {
        /// <summary>life.js:26 STORY.</summary>
        public readonly JsValue Story;
        /// <summary>ranks.js:40 STORY_RANKS.</summary>
        public readonly JsValue StoryRanks;
        /// <summary>ranks.js:78 STORY_SCOPES.</summary>
        public readonly JsValue StoryScopes;
        /// <summary>ranks.js:82 STORY_MERIT.</summary>
        public readonly JsValue StoryMerit;
        /// <summary>deploy.js:22 STORY_DEPLOY_WORDS.</summary>
        public readonly JsValue StoryDeployWords;
        /// <summary>remount.js:83 STORY_REMOUNT.</summary>
        public readonly JsValue StoryRemount;
        /// <summary>chapters/kit.js:132 CHAP_LAW.</summary>
        public readonly JsValue ChapLaw;
        /// <summary>chapters/index.js:23 CHAPTERS.</summary>
        public readonly JsValue Chapters;
        /// <summary>chapters/comrades.js:7 COMRADES.</summary>
        public readonly JsValue Comrades;
        /// <summary>chapters/flashbacks.js:16 FLASHBACKS.</summary>
        public readonly JsValue Flashbacks;
        /// <summary>chapters/family.js:12 STORY_FAMILY.</summary>
        public readonly JsValue StoryFamily;
        /// <summary>chapters/family.js:5 STORY_HERO.</summary>
        public readonly JsValue StoryHero;
        /// <summary>chapters/index.js:30 INTERLUDES.</summary>
        public readonly JsValue Interludes;

        private readonly OrderedMap<string, StoryFn> _functions = new OrderedMap<string, StoryFn>();

        private StoryChaptersTables()
        {
            DataNode tables = Data.Parse(Json, "StoryChaptersTables")["tables"];
            DataNode functions = tables["FUNCTIONS"];
            foreach (KeyValuePair<string, DataNode> entry in functions.Members) _functions[entry.Key] = new StoryFn(entry.Key, entry.Value.Text()); // js-for-of (a parsed node)
            Func<string, StoryFn> function = key => _functions.TryGetValue(key, out StoryFn fn) ? fn : throw new FormatException("StoryChaptersTables: no function " + key);
            Story = StoryJs.FromData(tables["STORY"], function);
            StoryRanks = StoryJs.FromData(tables["STORY_RANKS"], function);
            StoryScopes = StoryJs.FromData(tables["STORY_SCOPES"], function);
            StoryMerit = StoryJs.FromData(tables["STORY_MERIT"], function);
            StoryDeployWords = StoryJs.FromData(tables["STORY_DEPLOY_WORDS"], function);
            StoryRemount = StoryJs.FromData(tables["STORY_REMOUNT"], function);
            ChapLaw = StoryJs.FromData(tables["CHAP_LAW"], function);
            Chapters = StoryJs.FromData(tables["CHAPTERS"], function);
            Comrades = StoryJs.FromData(tables["COMRADES"], function);
            Flashbacks = StoryJs.FromData(tables["FLASHBACKS"], function);
            StoryFamily = StoryJs.FromData(tables["STORY_FAMILY"], function);
            StoryHero = StoryJs.FromData(tables["STORY_HERO"], function);
            Interludes = StoryJs.FromData(tables["INTERLUDES"], function);
        }

        /// <summary>A fresh copy of the tables (a caller may change its own; the source's modules are one per page).</summary>
        public static StoryChaptersTables Load() => new StoryChaptersTables();

        /// <summary>Every function of the data, by key, in the order the generator met them (FUNCTIONS).</summary>
        public IReadOnlyList<StoryFn> Functions
        {
            get
            {
                var keys = new List<string>();
                _functions.KeysInto(keys);
                var all = new List<StoryFn>(keys.Count);
                for (int i = 0; i < keys.Count; i++) all.Add(_functions[keys[i]]);
                return all;
            }
        }
    }

    /// <summary>chapters/kit.js's readers, flashbacks.js fbFellInBattle, and the data's functions.</summary>
    public sealed class StoryChapters
    {
        private readonly StoryChaptersTables _tables;
        private readonly StoryRanks _ranks;

        public StoryChapters(StoryChaptersTables tables, StoryRanks ranks)
        {
            _tables = tables;
            _ranks = ranks;
        }

        public StoryChaptersTables Tables => _tables;

        // ---- kit.js:17-117: what the life holds and what the battle gave back ------------------------------------------------------------

        /// <summary>kit.js:17 chapComrade: a named man in the life, or null if he is not in it (yet: his chapter has not come).</summary>
        public JsValue Comrade(JsValue life, JsValue id)
        {
            List<JsValue> men = StoryJs.ListOf(StoryJs.Coalesce(StoryJs.Opt(life, "comrades"), StoryJs.Arr()));
            if (men == null) throw new StoryTypeError("(life?.comrades ?? []).find is not a function");
            JsValue man = StoryJs.Coalesce(FindById(men, id), JsValue.Null);
            JsValue joins = StoryJs.Coalesce(StoryJs.Coalesce(StoryJs.Opt(man, "joins"), StoryJs.Opt(FindById(StoryJs.ListOf(_tables.Comrades), id), "joins")), JsValue.Of(1));
            return StoryJs.Truthy(man) && StoryJs.AtLeast(StoryJs.Coalesce(StoryJs.Opt(life, "chapter"), JsValue.Of(1)), joins) ? man : JsValue.Null;
        }

        public JsValue Comrade(JsValue life, string id) => Comrade(life, JsValue.Of(id));

        /// <summary>kit.js:24 chapAlive: alive in the life (not fallen in the battle just read, if an outcome is given).</summary>
        public bool Alive(JsValue life, string id, JsValue outcome = default)
        {
            JsValue man = Comrade(life, id);
            if (!StoryJs.Truthy(man) || StoryJs.Same(StoryJs.Get(man, "alive"), JsValue.False)) return false;
            return !Fell(life, outcome, id);
        }

        /// <summary>kit.js:31 chapFell: fell in the battle this outcome came from (or the life marks him dead in this chapter, not executed).</summary>
        public bool Fell(JsValue life, JsValue outcome, string id)
        {
            JsValue state = StoryJs.Opt(StoryJs.Opt(outcome, "comrades"), id);
            if (StoryJs.Same(state, "out") || StoryJs.Same(state, "dead")) return true;
            JsValue man = Comrade(life, id);
            if (!StoryJs.Truthy(man) || !StoryJs.Same(StoryJs.Get(man, "alive"), JsValue.False)) return false;
            JsValue diedAt = StoryJs.Get(man, "diedAt");
            return StoryJs.Truthy(diedAt) && StoryJs.Same(StoryJs.Get(diedAt, "chapter"), StoryJs.Opt(life, "chapter")) && !StoryJs.Same(StoryJs.Get(diedAt, "how"), "executed");
        }

        /// <summary>kit.js:39 chapDead: dead, whenever and however, as the life records it.</summary>
        public bool Dead(JsValue life, string id)
        {
            JsValue man = Comrade(life, id);
            return StoryJs.Truthy(man) && StoryJs.Same(StoryJs.Get(man, "alive"), JsValue.False);
        }

        /// <summary>kit.js:45 chapWasThere: he was in the battle at all (fell in it, or came out of it).</summary>
        public bool WasThere(JsValue life, JsValue outcome, string id)
        {
            JsValue man = Comrade(life, id);
            if (!StoryJs.Truthy(man)) return false;
            if (!StoryJs.Same(StoryJs.Get(man, "alive"), JsValue.False)) return true;
            return Fell(life, outcome, id);
        }

        /// <summary>kit.js:52 chapFlag.</summary>
        public static bool Flag(JsValue life, string key) => StoryJs.Truthy(StoryJs.Opt(StoryJs.Opt(life, "flags"), key));

        /// <summary>kit.js:56 chapFamily.</summary>
        public static bool Family(JsValue life, string key) => StoryJs.Truthy(StoryJs.Opt(StoryJs.Opt(life, "family"), key));

        /// <summary>kit.js:60 chapRank: his command ('soldier' unless the life says).</summary>
        public static JsValue Rank(JsValue life) => StoryJs.Coalesce(StoryJs.Opt(life, "rank"), JsValue.Of("soldier"));

        /// <summary>kit.js:65 chapGrade: his place on the ladder.</summary>
        public string Grade(JsValue life) => _ranks.GradeOf(life);

        /// <summary>kit.js:70 chapBelow: below a rank on the ladder.</summary>
        public bool Below(JsValue life, string id) => _ranks.RankIndex(_ranks.GradeOf(life)) < _ranks.RankIndex(id);

        /// <summary>kit.js:111 chapLeftPlace: he left his place and was not cut down.</summary>
        public static bool LeftPlace(JsValue outcome) => StoryJs.Truthy(StoryJs.Opt(outcome, "leftPlace")) && !StoryJs.Same(StoryJs.Opt(outcome, "hero"), "out");

        /// <summary>kit.js:115 chapHeroUp: no outcome, or the hero not out.</summary>
        public static bool HeroUp(JsValue outcome) => !StoryJs.Truthy(outcome) || !StoryJs.Same(StoryJs.Get(outcome, "hero"), "out");

        /// <summary>flashbacks.js:14 fbFellInBattle: dead, and not by execution.</summary>
        public bool FellInBattle(JsValue life, string id) => Dead(life, id) && !StoryJs.Same(StoryJs.Opt(StoryJs.Opt(Comrade(life, id), "diedAt"), "how"), "executed");

        /// <summary>`list.find((each) => each.id === id)`: undefined for none (a TypeError for an item undefined or null).</summary>
        private static JsValue FindById(List<JsValue> list, JsValue id)
        {
            if (list == null) return JsValue.Undefined;
            for (int i = 0; i < list.Count; i++) if (StoryJs.Same(StoryJs.Get(list[i], "id"), id)) return list[i];
            return JsValue.Undefined;
        }

        // ---- the data's functions -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Calls a function of the data with the source's arguments (a missing one undefined), as the source calls it: its return value, or the
        /// source's TypeError (StoryTypeError) where its body throws. A value that is not a function is a TypeError, as calling it is.
        /// </summary>
        public JsValue Call(JsValue function, params JsValue[] args)
        {
            if (!(function.Kind == JsKind.Object && function.Object is StoryFn fn)) throw new StoryTypeError(StoryJs.ToStr(function) + " is not a function");
            JsValue a0 = args.Length > 0 ? args[0] : JsValue.Undefined, a1 = args.Length > 1 ? args[1] : JsValue.Undefined;
            switch (PortOf(fn.Source))
            {
                case 0: return JsValue.Of("上官定的阵形：" + StoryJs.ToStr(a0));
                case 1: return JsValue.Of("Ordered by your officer: " + StoryJs.ToStr(a0));
                case 2: return JsValue.Of(Alive(a0, "wang"));
                case 3: return JsValue.Of(HeroUp(a1));
                case 4: return JsValue.Of(Fell(a0, a1, After(fn, "-fell-")));
                case 5: return JsValue.Of(Flag(a0, "buriedBrother") && !Flag(a0, "buriedOnFlats"));
                case 6: return JsValue.Of(LeftPlace(a1));
                case 7: return JsValue.Of(Promoted(fn, a0, a1));
                case 8: return JsValue.Of(WasThere(a0, a1, "ye") && !Alive(a0, "ye", a1) && Flag(a0, "keptLetter"));
                case 9: return JsValue.Of(!Alive(a0, "wang"));
                case 10: return JsValue.Of(Flag(a0, "petition"));
                case 11:
                {
                    string comradeId = After(fn, "-lived-");
                    return JsValue.Of(WasThere(a0, a1, comradeId) && !Fell(a0, a1, comradeId));
                }
                case 12: return JsValue.Of(Alive(a0, "ye"));
                case 13:
                {
                    StoryDue due = _ranks.PromotionDue(a0, a1);
                    return JsValue.Of(due != null && due.How == "merit");
                }
                case 14: return JsValue.Of(Alive(a0, "jin"));
                case 15: return JsValue.Of(Dead(a0, "jin") && !Flag(a0, "jinExecuted"));
                case 16: return JsValue.Of(Alive(a0, "ye", a1) && Flag(a0, "keptLetter") && HeroUp(a1));
                case 17: return JsValue.Of(Flag(a0, "jinExecuted"));
                case 18: return Flag(a0, "watchedJin") ? StoryJs.Obj() : FaceHero();
                case 19: return Flag(a0, "stayedIn") ? FaceHero() : StoryJs.Obj();
                case 20: return JsValue.Of(Below(a0, "shaoguan"));
                case 21: return JsValue.Of(Alive(a0, "ma"));
                case 22: return JsValue.Of(!Alive(a0, "ma"));
                case 23: return JsValue.Of(Flag(a0, "married") && Flag(a0, "helpedOldMan"));
                case 24: return JsValue.Of(Flag(a0, "married"));
                case 25: return JsValue.Of(Flag(a0, "keptLetter") && !Flag(a0, "letterRead"));
                case 26: return JsValue.Of(HeroUp(a1) && Family(a0, "son"));
                case 27: return JsValue.Of(HeroUp(a1) && Family(a0, "daughter"));
                case 28: return JsValue.Of(Flag(a0, "waitedForAhe"));
                case 29: return JsValue.Of(!Flag(a0, "waitedForAhe"));
                case 30: return JsValue.Of(Flag(a0, "silentForDead"));
                case 31: return JsValue.Of(!Below(a0, "shaoguan") && Below(a0, "bazong"));
                case 32: return JsValue.Of(!Below(a0, "bazong"));
                case 33: return JsValue.Of(HeroUp(a1) && !LeftPlace(a1));
                case 34: return JsValue.Of(Family(a0, "wife"));
                case 35: return JsValue.Of(!Family(a0, "wife"));
                case 36: return JsValue.True;
                case 37: return JsValue.Of(Flag(a0, "finished"));
                case 38: return JsValue.Of(Flag(a0, "spared"));
                case 39: return JsValue.Of(StoryJs.AtLeast(StoryJs.Coalesce(StoryJs.Opt(StoryJs.Opt(Comrade(a0, "jin"), "diedAt"), "chapter"), JsValue.Of(9)), JsValue.Of(3)));
                case 40: return JsValue.Of(FellInBattle(a0, "jin"));
                case 41: return JsValue.Of(Dead(a0, "wang"));
                case 42: return JsValue.Of(FellInBattle(a0, "lou"));
                case 43: return JsValue.Of(FellInBattle(a0, "ye"));
                case 44: return JsValue.Of(Dead(a0, "he"));
                case 45: return JsValue.Of(Dead(a0, "zhu"));
                case 46: return JsValue.Of(Comrade(a0, "shen").Kind != JsKind.Null);
                case 47: return JsValue.Of(Flag(a0, "drove") && !Flag(a0, "helpedOldMan"));
                case 48: return JsValue.Of(Flag(a0, "helpedOldMan"));
                case 49: return JsValue.Of(Flag(a0, "killedForHeads"));
                case 50: return JsValue.Of(Flag(a0, "letDiggersGo"));
                case 51: return JsValue.Of(Family(a0, "daughter") && Flag(a0, "waitedForAhe"));
                case 52: return JsValue.Of(Family(a0, "daughter") && !Flag(a0, "waitedForAhe"));
                case 53: return JsValue.Of(Flag(a0, "aheWarmedHands"));
                case 54: return JsValue.Of(Flag(a0, "toldSonTrade"));
                case 55: return JsValue.Of(Flag(a0, "toldSonNone"));
                case 56: return JsValue.Of(Family(a0, "son"));
                case 57: return JsValue.Of(Flag(a0, "married") && Comrade(a0, "ma").Kind != JsKind.Null);
                case 58: return JsValue.Of(Flag(a0, "single"));
                case 59: return JsValue.Of(Flag(a0, "letterRead"));
                case 60: return JsValue.Of(!Flag(a0, "letterRead"));
                default: throw new NotSupportedException("StoryChapters: no port of the function " + fn.Key + ": " + fn.Source);
            }
        }

        /// <summary>`{ hero: { face: [24, 2.5] } }` (05-ulsan.js's drill ground: the hero turned to face the pole).</summary>
        private static JsValue FaceHero() => StoryJs.Obj(("hero", StoryJs.Obj(("face", StoryJs.Arr(JsValue.Of(24), JsValue.Of(2.5))))));

        /// <summary>The closure's value after a marker in the card's id (`${chapterId}-fell-${comradeId}`: the comrade).</summary>
        private static string After(StoryFn fn, string marker)
        {
            string id = CardId(fn);
            int at = id.LastIndexOf(marker, StringComparison.Ordinal);
            if (at < 0) throw new FormatException("StoryChapters: " + fn.Key + " is not a card of " + marker);
            return id.Substring(at + marker.Length);
        }

        /// <summary>The card's id of a function's key (`<id>.when`).</summary>
        private static string CardId(StoryFn fn)
        {
            const string when = ".when";
            if (!fn.Key.EndsWith(when, StringComparison.Ordinal)) throw new FormatException("StoryChapters: " + fn.Key + " is not a card's when");
            return fn.Key.Substring(0, fn.Key.Length - when.Length);
        }

        /// <summary>
        /// kit.js:88, chapPromotionCards' `when`: `storyPromotionDue(life, outcome, { vacancy })` is this card's rank and how. The card's id is
        /// `${chapterId}-promoted-${rank.id}-${how}`; `vacancy` the chapter's option (VacancyOf).
        /// </summary>
        private bool Promoted(StoryFn fn, JsValue life, JsValue outcome)
        {
            string id = CardId(fn);
            const string marker = "-promoted-";
            int at = id.IndexOf(marker, StringComparison.Ordinal);
            int last = id.LastIndexOf('-');
            if (at < 0 || last <= at + marker.Length) throw new FormatException("StoryChapters: " + fn.Key + " is not a promotion card");
            string chapterId = id.Substring(0, at);
            string rank = id.Substring(at + marker.Length, last - at - marker.Length);
            string how = id.Substring(last + 1);
            StoryDue due = _ranks.PromotionDue(life, outcome, VacancyOf(chapterId));
            return due != null && due.Rank == rank && due.How == how;
        }

        /// <summary>
        /// The `vacancy` each chapter passes chapPromotionCards (the record's losses among its leaders): 03-pyongyang.js:130, 05-ulsan.js:178
        /// and 07-sarhu.js:180 pass true; 01-suppression.js:182, 02-wokou.js:133 and 06-liaodong.js:234 leave it false.
        /// </summary>
        public static bool VacancyOf(string chapterId) => chapterId == "pyongyang" || chapterId == "ulsan" || chapterId == "sarhu";

        /// <summary>The port of a function's source text (Call's case), or -1 for a text with none.</summary>
        public static int PortOf(string source)
        {
            switch (source)
            {
                case "(name) => `上官定的阵形：${name}`": return 0;
                case "(name) => `Ordered by your officer: ${name}`": return 1;
                case "(life) => chapAlive(life, 'wang')": return 2;
                case "(life, outcome) => chapHeroUp(outcome)": return 3;
                case "(life, outcome) => chapFell(life, outcome, comradeId)": return 4;
                case "(life) => chapFlag(life, 'buriedBrother') && !chapFlag(life, 'buriedOnFlats')": return 5;
                case "(life, outcome) => chapLeftPlace(outcome)": return 6;
                case "(life, outcome) => {\n          const due = storyPromotionDue(life, outcome, { vacancy });\n          return due?.rank === rank.id && due.how === how;\n        }": return 7;
                case "(life, outcome) => chapWasThere(life, outcome, 'ye') && !chapAlive(life, 'ye', outcome) && chapFlag(life, 'keptLetter')": return 8;
                case "(life) => !chapAlive(life, 'wang')": return 9;
                case "(life) => Boolean(life?.flags?.petition)": return 10;
                case "(life, outcome) => chapWasThere(life, outcome, comradeId) && !chapFell(life, outcome, comradeId)": return 11;
                case "(life) => chapAlive(life, 'ye')": return 12;
                case "(life, outcome) => storyPromotionDue(life, outcome)?.how === 'merit'": return 13;
                case "(life) => chapAlive(life, 'jin')": return 14;
                case "(life) => chapDead(life, 'jin') && !chapFlag(life, 'jinExecuted')": return 15;
                case "(life, outcome) => chapAlive(life, 'ye', outcome) && chapFlag(life, 'keptLetter') && chapHeroUp(outcome)": return 16;
                case "(life) => chapFlag(life, 'jinExecuted')": return 17;
                case "(life) => (chapFlag(life, 'watchedJin') ? {} : { hero: { face: [24, 2.5] } })": return 18;
                case "(life) => (chapFlag(life, 'stayedIn') ? { hero: { face: [24, 2.5] } } : {})": return 19;
                case "(life) => chapBelow(life, 'shaoguan')": return 20;
                case "(life) => chapAlive(life, 'ma')": return 21;
                case "(life) => !chapAlive(life, 'ma')": return 22;
                case "(life) => chapFlag(life, 'married') && chapFlag(life, 'helpedOldMan')": return 23;
                case "(life) => chapFlag(life, 'married')": return 24;
                case "(life) => chapFlag(life, 'keptLetter') && !chapFlag(life, 'letterRead')": return 25;
                case "(life, outcome) => chapHeroUp(outcome) && chapFamily(life, 'son')": return 26;
                case "(life, outcome) => chapHeroUp(outcome) && chapFamily(life, 'daughter')": return 27;
                case "(life) => chapFlag(life, 'waitedForAhe')": return 28;
                case "(life) => !chapFlag(life, 'waitedForAhe')": return 29;
                case "(life) => Boolean(life?.flags?.silentForDead)": return 30;
                case "(life) => !chapBelow(life, 'shaoguan') && chapBelow(life, 'bazong')": return 31;
                case "(life) => !chapBelow(life, 'bazong')": return 32;
                case "(life, outcome) => chapHeroUp(outcome) && !chapLeftPlace(outcome)": return 33;
                case "(life) => chapFamily(life, 'wife')": return 34;
                case "(life) => !chapFamily(life, 'wife')": return 35;
                case "() => true": return 36;
                case "(life) => chapFlag(life, 'finished')": return 37;
                case "(life) => chapFlag(life, 'spared')": return 38;
                case "(life) => (chapComrade(life, 'jin')?.diedAt?.chapter ?? 9) >= 3": return 39;
                case "(life) => fbFellInBattle(life, 'jin')": return 40;
                case "(life) => chapDead(life, 'wang')": return 41;
                case "(life) => fbFellInBattle(life, 'lou')": return 42;
                case "(life) => fbFellInBattle(life, 'ye')": return 43;
                case "(life) => chapDead(life, 'he')": return 44;
                case "(life) => chapDead(life, 'zhu')": return 45;
                case "(life) => chapComrade(life, 'shen') !== null": return 46;
                case "(life) => chapFlag(life, 'drove') && !chapFlag(life, 'helpedOldMan')": return 47;
                case "(life) => chapFlag(life, 'helpedOldMan')": return 48;
                case "(life) => chapFlag(life, 'killedForHeads')": return 49;
                case "(life) => chapFlag(life, 'letDiggersGo')": return 50;
                case "(life) => chapFamily(life, 'daughter') && chapFlag(life, 'waitedForAhe')": return 51;
                case "(life) => chapFamily(life, 'daughter') && !chapFlag(life, 'waitedForAhe')": return 52;
                case "(life) => chapFlag(life, 'aheWarmedHands')": return 53;
                case "(life) => chapFlag(life, 'toldSonTrade')": return 54;
                case "(life) => chapFlag(life, 'toldSonNone')": return 55;
                case "(life) => chapFamily(life, 'son')": return 56;
                case "(life) => chapFlag(life, 'married') && chapComrade(life, 'ma') !== null": return 57;
                case "(life) => chapFlag(life, 'single')": return 58;
                case "(life) => chapFlag(life, 'letterRead')": return 59;
                case "(life) => !chapFlag(life, 'letterRead')": return 60;
                default: return -1;
            }
        }
    }
}
