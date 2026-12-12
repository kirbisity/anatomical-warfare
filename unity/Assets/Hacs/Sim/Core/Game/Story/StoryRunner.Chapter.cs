// src/story/runner.js:1-257 (slice B3-S3): the chapter machine. Story mode's chapter played pure (no DOM), as the page and the tests drive it:
//   before -> deploy -> battle -> judged -> after -> scenes -> (finale) -> done, and a death anywhere ends it on the ending page (life.js storyDie).
// The run is the source's plain object held as a class (a run is never saved: storySave keeps the life), its life, chapter, cards and scenes the
// story's plain values (StoryJs). A card's or scene's `when` is a function of the data: StoryChapters.Call runs it (a function of the tests' own, one
// the data does not hold, through FunctionHook). The battle half (runner.js:258-560: setup, world, commandMen, watch, over, outcome, runBattle) is
// slice B3-S2's: StoryRunner.BattlePending.cs holds its place, and the machine reaches it only through that file's members.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Game.Story
{
    /// <summary>A chapter's battle as the machine holds it: its id and its plain data (`deploy`, `seconds`, ...: storyDeployOffer reads it). B3-S2's battles implement it.</summary>
    public interface IStoryBattle
    {
        string Id { get; }

        /// <summary>The battle's plain object as the chapter machine and the deploy page read it (`{ id, seconds, deploy, ... }`).</summary>
        JsValue Data { get; }
    }

    /// <summary>A run's phases (runner.js:3-18).</summary>
    public static class StoryPhases
    {
        public const string Before = "before", Deploy = "deploy", Battle = "battle", Judged = "judged", After = "after", Scenes = "scenes", Finale = "finale", Dead = "dead", Done = "done";
    }

    /// <summary>The chapter being played (runner.js:118 createChapterRun's object).</summary>
    public sealed class StoryRun
    {
        public JsValue Life;
        public JsValue Chapter;
        public IStoryBattle Battle;
        public JsValue Deploy = JsValue.Null;
        public string Phase = StoryPhases.Before;
        public int Index;
        public JsValue Outcome = JsValue.Null;
        /// <summary>The battle's setup kept on the run (storyBattleSetup).</summary>
        public StorySetup Setup;
        public JsValue Death = JsValue.Null;
        public List<JsValue> Queue = new List<JsValue>();
        public JsValue Scene = JsValue.Null;
        public int SceneIndex;
        public List<JsValue> Pending = new List<JsValue>();
        public JsValue Flashbacks;
        public JsValue Dying = JsValue.Null;
        public double Seed;
    }

    /// <summary>What the chapter asks for now (runner.js:138 storyCurrent's `{ kind, ... }`).</summary>
    public sealed class StoryNow
    {
        /// <summary>'card' | 'deploy' | 'battle' | 'scene' | 'finale' | 'dead' | 'done'.</summary>
        public string Kind;
        public JsValue Card = JsValue.Undefined;
        public JsValue Offer = JsValue.Undefined;
        public JsValue Scene = JsValue.Undefined;
        public IStoryBattle Battle;
        public JsValue Page = JsValue.Undefined;
        public JsValue Dying = JsValue.Undefined;
        public JsValue Flashbacks = JsValue.Undefined;

        public StoryNow(string kind) { Kind = kind; }
    }

    public sealed partial class StoryRunner
    {
        private readonly StoryLife _life;
        private readonly StoryRanks _ranks;
        private readonly StoryDeploy _deploy;
        private readonly StoryChapters _chapters;
        private readonly StoryScenesTables _scenes;

        public StoryRunner(StoryLife life, StoryRanks ranks, StoryDeploy deploy, StoryChapters chapters, StoryScenesTables scenes)
        {
            _life = life;
            _ranks = ranks;
            _deploy = deploy;
            _chapters = chapters;
            _scenes = scenes;
        }

        public StoryLife Life => _life;
        public StoryRanks Ranks => _ranks;
        public StoryDeploy DeployPage => _deploy;
        public StoryChapters Chapters => _chapters;
        public StoryScenesTables Scenes => _scenes;

        /// <summary>
        /// A function a test holds that the chapters' data does not (the test's own card `when`): given the function and its arguments, its value, or
        /// null where it is not its own. The data's functions go to StoryChapters.Call.
        /// </summary>
        public Func<StoryFn, JsValue[], JsValue?> FunctionHook;

        /// <summary>runner.js:32 STORY_RUN.</summary>
        public RunSpec Spec => _scenes.Run;

        /// <summary>runner.js:55 STORY_JUDGEMENT.</summary>
        public JsValue Judgement => _scenes.StoryJudgement;

        /// <summary>A function of the data (or of the test) called with the source's arguments.</summary>
        internal JsValue Call(JsValue function, params JsValue[] args)
        {
            if (FunctionHook != null && function.Kind == JsKind.Object && function.Object is StoryFn fn)
            {
                JsValue? own = FunctionHook(fn, args);
                if (own.HasValue) return own.Value;
            }
            return _chapters.Call(function, args);
        }

        // ---- runner.js:101 storyNextChapter ------------------------------------------------------------------------------------------------

        /// <summary>A chapter after `n` that there is (the registry may have gaps), or null.</summary>
        public static JsValue NextChapter(JsValue chapters, double n)
        {
            List<JsValue> after = new List<JsValue>();
            List<JsValue> all = StoryJs.ListOf(chapters);
            for (int i = 0; i < all.Count; i++) if (StoryJs.More(StoryJs.Get(all[i], "n"), JsValue.Of(n))) after.Add(all[i]);
            // (`.sort((a, b) => a.n - b.n)`: stable, ascending.)
            var order = new List<(JsValue Item, int Index)>();
            for (int i = 0; i < after.Count; i++) order.Add((after[i], i));
            order.Sort((a, b) =>
            {
                double d = StoryJs.ToNumber(StoryJs.Minus(StoryJs.Get(a.Item, "n"), StoryJs.Get(b.Item, "n")));
                return d < 0 ? -1 : d > 0 ? 1 : a.Index.CompareTo(b.Index);
            });
            return order.Count > 0 ? order[0].Item : JsValue.Null;
        }

        // ---- runner.js:106 storyWhen -------------------------------------------------------------------------------------------------------

        /// <summary>Whether a card or scene is for this moment (its `when`, given the life and the outcome; no `when` is always). A `when` that throws is not.</summary>
        internal bool When(JsValue item, JsValue life, JsValue outcome)
        {
            JsValue when = StoryJs.Opt(item, "when");
            if (!StoryJs.IsFunction(when)) return true;
            try
            {
                return StoryJs.Truthy(Call(when, life, outcome));
            }
            catch (StoryTypeError)
            {
                return false;
            }
        }

        // ---- runner.js:116 createChapterRun ------------------------------------------------------------------------------------------------

        /// <summary>Begin a chapter for this life: it is entered (its year, his age, who joins him, the checkpoint), its before-cards first.</summary>
        public StoryRun CreateChapterRun(JsValue life, JsValue chapter, IReadOnlyDictionary<string, IStoryBattle> battles = null, JsValue comrades = default, JsValue flashbacks = default)
        {
            _life.EnterChapter(life, chapter, comrades.Kind == JsKind.Undefined ? StoryJs.Arr() : comrades);
            IStoryBattle battle = null;
            JsValue key = StoryJs.Get(chapter, "battle");
            if (battles != null && key.Kind == JsKind.String) battles.TryGetValue(key.Text, out battle);
            var run = new StoryRun
            {
                Life = life,
                Chapter = chapter,
                Battle = battle,
                Flashbacks = flashbacks.Kind == JsKind.Undefined ? StoryJs.Arr() : flashbacks,
            };
            // The scenes before any card.
            QueueScenes(run, scene => StoryJs.Same(StoryJs.Get(scene, "at"), "before") && !StoryJs.Truthy(StoryJs.Get(scene, "after")));
            return run;
        }

        /// <summary>Queue the chapter's scenes that `pick` chooses (and whose `when` holds now) to play next, before anything else.</summary>
        private void QueueScenes(StoryRun run, Func<JsValue, bool> pick)
        {
            foreach (JsValue scene in ItemsOf(StoryJs.Opt(run.Chapter, "scenes"))) if (pick(scene) && When(scene, run.Life, run.Outcome)) run.Pending.Add(scene);
        }

        /// <summary>`list ?? []` as a list.</summary>
        private static List<JsValue> ItemsOf(JsValue list) => list.IsNullish ? new List<JsValue>() : StoryJs.ListOf(list);

        /// <summary>The cards of a phase still to come, as their `when` allows now.</summary>
        private static List<JsValue> CardsOf(StoryRun run, string phase)
        {
            if (phase == StoryPhases.Before) return ItemsOf(StoryJs.Opt(run.Chapter, "before"));
            if (phase == StoryPhases.Judged) return run.Queue;
            if (phase == StoryPhases.After) return ItemsOf(StoryJs.Opt(run.Chapter, "after"));
            return new List<JsValue>();
        }

        // ---- runner.js:141 storyCurrent ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// What the chapter asks for now: a card, a deploy, a battle, a scene, a finale, a death page or done. Moves past cards whose `when` says no, and
        /// phases with nothing in them.
        /// </summary>
        public StoryNow Current(StoryRun run)
        {
            for (;;)
            {
                // A scene a card or a fatal choice brought on plays before whatever comes next (the page of a death too).
                if (run.Pending.Count > 0) return new StoryNow("scene") { Scene = run.Pending[0] };
                if (run.Phase == StoryPhases.Finale) return new StoryNow("finale") { Dying = run.Dying, Flashbacks = run.Flashbacks.IsNullish ? StoryJs.Arr() : run.Flashbacks };
                if (run.Phase == StoryPhases.Dead) return new StoryNow("dead") { Page = run.Death };
                if (run.Phase == StoryPhases.Done) return new StoryNow("done");
                if (run.Phase == StoryPhases.Before || run.Phase == StoryPhases.Judged || run.Phase == StoryPhases.After)
                {
                    List<JsValue> cards = CardsOf(run, run.Phase);
                    while (run.Index < cards.Count && !When(cards[run.Index], run.Life, run.Outcome)) run.Index += 1;
                    if (run.Index < cards.Count) return new StoryNow("card") { Card = cards[run.Index] };
                    run.Phase = run.Phase == StoryPhases.Before ? StoryPhases.Deploy : run.Phase == StoryPhases.Judged ? StoryPhases.After : StoryPhases.Scenes;
                    run.Index = 0;
                    if (run.Phase == StoryPhases.Deploy && run.Battle == null) run.Phase = StoryPhases.Judged;
                    continue;
                }
                // Drawing up his men, where the battle offers it to a man of his rank (deploy.js); else on to the battle.
                if (run.Phase == StoryPhases.Deploy)
                {
                    JsValue offer = StoryJs.Truthy(run.Deploy) ? JsValue.Null : _deploy.Offer(run.Battle.Data, run.Life);
                    if (StoryJs.Truthy(offer)) return new StoryNow("deploy") { Offer = offer };
                    run.Phase = StoryPhases.Battle;
                    continue;
                }
                if (run.Phase == StoryPhases.Battle) return new StoryNow("battle") { Battle = run.Battle };
                if (run.Phase == StoryPhases.Scenes)
                {
                    var scenes = new List<JsValue>();
                    foreach (JsValue scene in ItemsOf(StoryJs.Opt(run.Chapter, "scenes"))) if (StoryJs.Same(StoryJs.Coalesce(StoryJs.Get(scene, "at"), JsValue.Of("after")), "after")) scenes.Add(scene);
                    while (run.SceneIndex < scenes.Count && !When(scenes[run.SceneIndex], run.Life, run.Outcome)) run.SceneIndex += 1;
                    if (run.SceneIndex < scenes.Count) return new StoryNow("scene") { Scene = scenes[run.SceneIndex] };
                    _life.PassChapter(run.Life, StoryJs.Get(run.Chapter, "n"));
                    // The last chapter does not end with him walking away from it: the night takes him where he stands (its after-cards
                    // say so), and the finale is his.
                    if (StoryJs.Truthy(StoryJs.Get(run.Chapter, "finale")))
                    {
                        run.Dying = StoryJs.Obj(("kind", JsValue.Of("lived")));
                        run.Phase = StoryPhases.Finale;
                        continue;
                    }
                    run.Phase = StoryPhases.Done;
                    continue;
                }
                return new StoryNow("done");
            }
        }

        // ---- runner.js:185 storyScenesBefore -----------------------------------------------------------------------------------------------

        /// <summary>The before-scenes of a chapter (played over its still scene before its cards), as their `when` allows.</summary>
        public List<JsValue> ScenesBefore(StoryRun run)
        {
            var scenes = new List<JsValue>();
            foreach (JsValue scene in ItemsOf(StoryJs.Opt(run.Chapter, "scenes"))) if (StoryJs.Same(StoryJs.Get(scene, "at"), "before") && When(scene, run.Life, run.Outcome)) scenes.Add(scene);
            return scenes;
        }

        // ---- runner.js:193 storyAnswer -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// Answer the card now: `choice` its index (a narration card takes none). Its effects go into the life; a fatal choice ends the life there (its
        /// death page). Returns what is current after it.
        /// </summary>
        public StoryNow Answer(StoryRun run, int choice = 0)
        {
            StoryNow current = Current(run);
            if (current.Kind != "card") return current;
            JsValue card = current.Card;
            // (A narration card may carry effects of its own: the merit a report keeps back from him.)
            if (StoryJs.Truthy(StoryJs.Get(card, "effects"))) _life.ApplyEffects(run.Life, StoryJs.Get(card, "effects"));
            JsValue fatal = JsValue.Null;
            if (StoryJs.Truthy(StoryJs.Opt(StoryJs.Opt(card, "choices"), "length"))) fatal = _life.Choose(run.Life, card, choice).Fatal;
            run.Index += 1;
            if (StoryJs.Truthy(fatal))
            {
                JsValue ending = StoryJs.Opt(run.Chapter, "ending");
                End(run, StoryJs.Obj(
                    ("kind", JsValue.Of("fatal")),
                    ("how", StoryJs.Get(fatal, "how")),
                    ("text", StoryJs.Coalesce(StoryJs.Get(fatal, "text"), StoryJs.Opt(ending, "text"))),
                    ("where", StoryJs.Get(run.Chapter, "title"))));
                // The death itself, staged (the drill ground, the pole), before its page.
                if (StoryJs.Truthy(StoryJs.Get(fatal, "scene")))
                {
                    JsValue id = StoryJs.Get(fatal, "scene");
                    QueueScenes(run, scene => StoryJs.Same(StoryJs.Get(scene, "id"), id));
                }
            }
            else if (run.Phase == StoryPhases.Before)
            {
                JsValue id = StoryJs.Get(card, "id");
                QueueScenes(run, scene => StoryJs.Same(StoryJs.Get(scene, "at"), "before") && StoryJs.Same(StoryJs.Get(scene, "after"), id));
            }
            return Current(run);
        }

        // ---- runner.js:209 storyDeploy -----------------------------------------------------------------------------------------------------

        /// <summary>His men drawn up (`chosen`: { formation?, post? }; deploy.js gives the defaults for the rest): on to the battle.</summary>
        public StoryNow DeployMen(StoryRun run, JsValue chosen = default)
        {
            if (Current(run).Kind != "deploy") return Current(run);
            run.Deploy = _deploy.Resolve(run.Battle.Data, run.Life, chosen.Kind == JsKind.Undefined ? JsValue.Null : chosen);
            return Current(run);
        }

        // ---- runner.js:216 storySceneDone --------------------------------------------------------------------------------------------------

        /// <summary>The scene now is played: on to the next.</summary>
        public StoryNow SceneDone(StoryRun run)
        {
            if (run.Pending.Count > 0) run.Pending.RemoveAt(0);
            else if (Current(run).Kind == "scene") run.SceneIndex += 1;
            return Current(run);
        }

        // ---- runner.js:226 storyFinaleDone -------------------------------------------------------------------------------------------------

        /// <summary>
        /// The finale is played (he has died, the life seen again): his page. Fallen in the battle, a death at this chapter as any other (the retry is
        /// the player's); through the battle and taken by the night, the life lived to its end.
        /// </summary>
        public StoryNow FinaleDone(StoryRun run)
        {
            if (run.Phase != StoryPhases.Finale) return Current(run);
            JsValue dying = StoryJs.Coalesce(run.Dying, StoryJs.Obj(("kind", JsValue.Of("lived"))));
            run.Dying = JsValue.Null;
            if (StoryJs.Same(StoryJs.Get(dying, "kind"), "lived"))
            {
                JsValue ending = StoryJs.Opt(run.Chapter, "ending");
                run.Death = _life.LivedThrough(run.Life, StoryJs.Obj(
                    ("where", StoryJs.Get(run.Chapter, "title")),
                    ("text", StoryJs.Coalesce(StoryJs.Coalesce(StoryJs.Opt(ending, "lived"), StoryJs.Opt(ending, "text")), JsValue.Null))));
                StoryJs.Set(run.Death, "finale", JsValue.True);
                run.Phase = StoryPhases.Dead;
            }
            else
            {
                End(run, dying);
                StoryJs.Set(run.Death, "finale", JsValue.True);
            }
            return Current(run);
        }

        // ---- runner.js:242 storyEnd (private), :249 storyLifeLived -------------------------------------------------------------------------

        /// <summary>End the life in this chapter: its ending page (life.js storyDie).</summary>
        internal JsValue End(StoryRun run, JsValue death)
        {
            run.Death = _life.Die(run.Life, death);
            run.Phase = StoryPhases.Dead;
            return run.Death;
        }

        /// <summary>The life lived through every chapter there is: its last page.</summary>
        public JsValue LifeLived(StoryRun run)
        {
            if (run.Phase == StoryPhases.Dead && StoryJs.Truthy(run.Death)) return run.Death;
            run.Death = _life.LivedThrough(run.Life, StoryJs.Obj(
                ("where", StoryJs.Get(run.Chapter, "title")),
                ("text", StoryJs.Coalesce(StoryJs.Opt(StoryJs.Opt(run.Chapter, "ending"), "lived"), JsValue.Null))));
            return run.Death;
        }
    }
}
