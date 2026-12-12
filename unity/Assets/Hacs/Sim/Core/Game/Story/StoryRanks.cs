// src/story/ranks.js (slice B3-S1), line for line: the ladder Chen Er climbs (STORY_RANKS, lowest first), the merit a battle puts on his books
// and when it promotes him. The ladder's data is the source's (StoryChaptersTables, gen-story.mjs); the readers here take a life and an
// outcome as the source does, plain values (StoryJs), so an old save, a life a test writes and the runner's outcome read as they do there.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>A rank of STORY_RANKS (ranks.js:40): `{ id, kit, scope, men, from, merit, name, leads, take? }`.</summary>
    public sealed class StoryRank
    {
        public readonly string Id;
        /// <summary>The coat he is issued (outfits.js kind).</summary>
        public readonly string Kit;
        /// <summary>'soldier' | 'squadLeader' | 'officer': his command in battle.</summary>
        public readonly string Scope;
        /// <summary>How many men he orders (Infinity: his whole side).</summary>
        public readonly double Men;
        /// <summary>The first chapter he can reach it in.</summary>
        public readonly double From;
        /// <summary>The merit on his books since his last promotion that earns it.</summary>
        public readonly double Merit;
        /// <summary>`{ zh, en }`.</summary>
        public readonly JsValue Name;
        public readonly JsValue Leads;
        /// <summary>The choice on its promotion card (`{ zh, en }`; undefined for the soldier).</summary>
        public readonly JsValue Take;
        /// <summary>The table's object.</summary>
        public readonly JsValue Value;

        public StoryRank(JsValue value)
        {
            Value = value;
            Id = StoryJs.Get(value, "id").Text;
            Kit = StoryJs.Get(value, "kit").Text;
            Scope = StoryJs.Get(value, "scope").Text;
            Men = StoryJs.Get(value, "men").Number;
            From = StoryJs.Get(value, "from").Number;
            Merit = StoryJs.Get(value, "merit").Number;
            Name = StoryJs.Get(value, "name");
            Leads = StoryJs.Get(value, "leads");
            Take = StoryJs.Get(value, "take");
        }
    }

    /// <summary>storyPromotionDue's `{ rank, how }`: the rank above his, and 'vacancy' or 'merit'.</summary>
    public sealed class StoryDue
    {
        public readonly string Rank;
        public readonly string How;

        public StoryDue(string rank, string how)
        {
            Rank = rank;
            How = how;
        }
    }

    /// <summary>ranks.js: STORY_RANKS, STORY_SCOPES, STORY_MERIT and their readers.</summary>
    public sealed class StoryRanks
    {
        private readonly List<StoryRank> _ranks = new List<StoryRank>();
        private readonly List<string> _scopes = new List<string>();
        private readonly JsValue _merit;

        public StoryRanks(StoryChaptersTables tables)
        {
            List<JsValue> ranks = StoryJs.ListOf(tables.StoryRanks);
            for (int i = 0; i < ranks.Count; i++) _ranks.Add(new StoryRank(ranks[i]));
            List<JsValue> scopes = StoryJs.ListOf(tables.StoryScopes);
            for (int i = 0; i < scopes.Count; i++) _scopes.Add(scopes[i].Text);
            _merit = tables.StoryMerit;
        }

        /// <summary>ranks.js:40 STORY_RANKS, lowest first.</summary>
        public IReadOnlyList<StoryRank> Ranks => _ranks;

        /// <summary>ranks.js:78 STORY_SCOPES.</summary>
        public IReadOnlyList<string> Scopes => _scopes;

        /// <summary>ranks.js:82 STORY_MERIT[key].</summary>
        public double MeritOf(string key) => StoryJs.Get(_merit, key).Number;

        // ---- ranks.js:85-97 -------------------------------------------------------------------------------------------------------------

        /// <summary>ranks.js:85 storyRankOf(id): a rank by id (`rank.id === id`), or null.</summary>
        public StoryRank RankOf(JsValue id)
        {
            for (int i = 0; i < _ranks.Count; i++) if (StoryJs.Same(id, _ranks[i].Id)) return _ranks[i];
            return null;
        }

        public StoryRank RankOf(string id) => RankOf(JsValue.Of(id));

        /// <summary>ranks.js:88 storyRankIndex(id): where a rank stands in the ladder (0 the soldier), or -1.</summary>
        public int RankIndex(JsValue id)
        {
            for (int i = 0; i < _ranks.Count; i++) if (StoryJs.Same(id, _ranks[i].Id)) return i;
            return -1;
        }

        public int RankIndex(string id) => RankIndex(JsValue.Of(id));

        /// <summary>ranks.js:91 storyRankOfScope(scope): the lowest rank of a command scope, or null.</summary>
        public StoryRank RankOfScope(JsValue scope)
        {
            for (int i = 0; i < _ranks.Count; i++) if (StoryJs.Same(scope, _ranks[i].Scope)) return _ranks[i];
            return null;
        }

        /// <summary>ranks.js:94 storyKitOf(life): the coat his rank is issued.</summary>
        public string KitOf(JsValue life) => RankOf(GradeOf(life))?.Kit ?? _ranks[0].Kit;

        /// <summary>ranks.js:97 storyRankAbove(id): `STORY_RANKS[storyRankIndex(id) + 1] ?? null` (an unknown id's -1 + 1: the soldier).</summary>
        public StoryRank RankAbove(JsValue id)
        {
            int index = RankIndex(id) + 1;
            return index < _ranks.Count ? _ranks[index] : null;
        }

        public StoryRank RankAbove(string id) => RankAbove(JsValue.Of(id));

        // ---- ranks.js:100 storyGradeOf ----------------------------------------------------------------------------------------------------

        /// <summary>His rank in the life (an old save, or a life whose scope was set alone: the lowest rank of that scope; else 'bing').</summary>
        public string GradeOf(JsValue life)
        {
            StoryRank grade = RankOf(StoryJs.Opt(life, "grade"));
            JsValue rank = StoryJs.Opt(life, "rank");
            if (grade != null && (!StoryJs.Truthy(rank) || StoryJs.Same(rank, grade.Scope))) return grade.Id;
            return RankOfScope(rank)?.Id ?? "bing";
        }

        // ---- ranks.js:110 storyBattleMerit ---------------------------------------------------------------------------------------------------

        /// <summary>The merit a battle's outcome is worth: nothing for a man who fell or fled; never below 0.</summary>
        public double BattleMerit(JsValue outcome)
        {
            if (!StoryJs.Truthy(outcome) || !StoryJs.Same(StoryJs.Get(outcome, "hero"), "alive")) return 0;
            JsValue killed = StoryJs.Coalesce(StoryJs.Coalesce(StoryJs.Opt(StoryJs.Opt(StoryJs.Get(outcome, "detail"), "hero"), "kills"), StoryJs.Get(outcome, "kills")), JsValue.Of(0));
            double kills = Js.Min(MeritOf("killsMax"), StoryJs.ToNumber(killed));
            List<JsValue> comrades = StoryJs.Values(StoryJs.Coalesce(StoryJs.Get(outcome, "comrades"), StoryJs.Obj()));
            double merit = MeritOf("lived");
            merit += StoryJs.Truthy(StoryJs.Get(outcome, "leftPlace")) ? MeritOf("leftPlace") : MeritOf("held");
            if (StoryJs.Truthy(StoryJs.Get(outcome, "won"))) merit += MeritOf("won") + kills * MeritOf("kill");
            if (comrades.Count > 0 && AllAlive(comrades)) merit += MeritOf("kept");
            return Js.Max(0, merit);
        }

        private static bool AllAlive(List<JsValue> states)
        {
            for (int i = 0; i < states.Count; i++) if (!StoryJs.Same(states[i], "alive")) return false;
            return true;
        }

        // ---- ranks.js:127 storyPromotionDue ------------------------------------------------------------------------------------------------

        /// <summary>
        /// Whether he is promoted after this chapter's battle, and how, or null: never twice in a chapter, never before the rank's `from`, never
        /// for a man who left his place, fled or fell. A vacancy (`vacancy`, or the battle's `superiorFell`) wants only that he stood his ground;
        /// merit wants the rank's `merit` on his books.
        /// </summary>
        public StoryDue PromotionDue(JsValue life, JsValue outcome, bool vacancy = false)
        {
            if (!StoryJs.Truthy(life) || !StoryJs.Truthy(outcome) || !StoryJs.Same(StoryJs.Get(outcome, "hero"), "alive") || StoryJs.Truthy(StoryJs.Get(outcome, "leftPlace"))) return null;
            JsValue n = StoryJs.Coalesce(StoryJs.Get(life, "chapter"), JsValue.Of(0));
            List<JsValue> promotions = StoryJs.ListOf(StoryJs.Coalesce(StoryJs.Get(life, "promotions"), StoryJs.Arr()));
            if (promotions == null) throw new StoryTypeError("(life.promotions ?? []).some is not a function");
            for (int i = 0; i < promotions.Count; i++) if (StoryJs.Same(StoryJs.Get(promotions[i], "chapter"), n)) return null;
            StoryRank next = RankAbove(GradeOf(life));
            if (next == null || StoryJs.Less(n, JsValue.Of(next.From))) return null;
            if (vacancy || StoryJs.Truthy(StoryJs.Get(outcome, "superiorFell"))) return new StoryDue(next.Id, "vacancy");
            if (StoryJs.AtLeast(StoryJs.Coalesce(StoryJs.Get(life, "merit"), JsValue.Of(0)), JsValue.Of(next.Merit))) return new StoryDue(next.Id, "merit");
            return null;
        }
    }
}
