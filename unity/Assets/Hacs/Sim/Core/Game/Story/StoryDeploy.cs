// src/story/deploy.js (slice B3-S1), line for line: drawing up his men before a battle (the deploy page; the runner's 'deploy' phase). A
// battle's `deploy` is its data (`{ formations: { from, default, options: [{ id, name, note }] }, posts: { ..., options: [{ ..., formations? }] } }`),
// read as the source's plain value (StoryJs); the page's words (STORY_DEPLOY_WORDS, its `ordered` a function: StoryChapters.Call) are the
// tables'. Each reader gives back the source's own object: `{ formations, posts, ordered, defaults: { formation, post } }`, `{ formation, post }`.
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Game.Story
{
    /// <summary>deploy.js: which of a battle's formations and posts are his to choose, and what the battle is built with.</summary>
    public sealed class StoryDeploy
    {
        private readonly StoryRanks _ranks;
        private readonly JsValue _words;

        public StoryDeploy(StoryChaptersTables tables, StoryRanks ranks)
        {
            _ranks = ranks;
            _words = tables.StoryDeployWords;
        }

        /// <summary>deploy.js:22 STORY_DEPLOY_WORDS (`ordered.zh`, `ordered.en`: functions of the formation's name).</summary>
        public JsValue Words => _words;

        /// <summary>deploy.js:31 storyDeployHis: a choice (a battle's deploy.formations or deploy.posts) is his: his grade at least its `from`.</summary>
        public bool His(JsValue part, JsValue life)
        {
            if (!StoryJs.Truthy(StoryJs.Opt(StoryJs.Opt(part, "options"), "length"))) return false;
            int from = _ranks.RankIndex(StoryJs.Coalesce(StoryJs.Get(part, "from"), JsValue.Of("bing")));
            return from >= 0 && _ranks.RankIndex(_ranks.GradeOf(life)) >= from;
        }

        /// <summary>deploy.js:38 storyDeployPostsIn: the posts that hold in a formation (each post's `formations`, or every formation).</summary>
        public static JsValue PostsIn(JsValue posts, JsValue formation)
        {
            List<JsValue> options = Array(StoryJs.Coalesce(StoryJs.Opt(posts, "options"), StoryJs.Arr()), "filter");
            var holding = new List<JsValue>();
            for (int i = 0; i < options.Count; i++)
            {
                JsValue post = options[i];
                JsValue formations = StoryJs.Get(post, "formations");
                if (!StoryJs.Truthy(formations) || StoryJs.Includes(formations, formation)) holding.Add(post);
            }
            return StoryJs.Arr(holding);
        }

        /// <summary>
        /// deploy.js:45 storyDeployOffer: what the battle offers him to choose, or null (nothing his): `{ formations: [options] | null, posts:
        /// [options] | null, ordered: the formation he is given (null where the formation is his), defaults: { formation, post } }`.
        /// </summary>
        public JsValue Offer(JsValue battle, JsValue life)
        {
            JsValue deploy = StoryJs.Opt(battle, "deploy");
            if (!StoryJs.Truthy(deploy)) return JsValue.Null;
            JsValue formations = His(StoryJs.Get(deploy, "formations"), life) ? StoryJs.Get(StoryJs.Get(deploy, "formations"), "options") : JsValue.Null;
            JsValue posts = His(StoryJs.Get(deploy, "posts"), life) ? StoryJs.Get(StoryJs.Get(deploy, "posts"), "options") : JsValue.Null;
            if (!StoryJs.Truthy(formations) && !StoryJs.Truthy(posts)) return JsValue.Null;
            JsValue options = StoryJs.Opt(StoryJs.Get(deploy, "formations"), "options");
            JsValue ordered = JsValue.Null;
            if (!options.IsNullish)
            {
                List<JsValue> list = Array(options, "find");
                for (int i = 0; i < list.Count; i++)
                {
                    if (!StoryJs.Same(StoryJs.Get(list[i], "id"), StoryJs.Get(StoryJs.Get(deploy, "formations"), "default"))) continue;
                    ordered = StoryJs.Coalesce(list[i], JsValue.Null);
                    break;
                }
            }
            return StoryJs.Obj(
                ("formations", formations),
                ("posts", posts),
                ("ordered", StoryJs.Truthy(formations) ? JsValue.Null : ordered),
                ("defaults", StoryJs.Obj(
                    ("formation", StoryJs.Coalesce(StoryJs.Opt(StoryJs.Get(deploy, "formations"), "default"), JsValue.Null)),
                    ("post", StoryJs.Coalesce(StoryJs.Opt(StoryJs.Get(deploy, "posts"), "default"), JsValue.Null)))));
        }

        /// <summary>
        /// deploy.js:60 storyDeployResolve: the formation and post the battle is built with: his choice (`chosen`: `{ formation?, post? }`) where it
        /// is his and holds, else the defaults; `post` null for a man whose post is not his to choose. Undefined `chosen`: null.
        /// </summary>
        public JsValue Resolve(JsValue battle, JsValue life, JsValue chosen = default)
        {
            if (chosen.Kind == JsKind.Undefined) chosen = JsValue.Null;
            JsValue deploy = StoryJs.Opt(battle, "deploy");
            if (!StoryJs.Truthy(deploy)) return StoryJs.Obj(("formation", JsValue.Null), ("post", JsValue.Null));
            JsValue formation = Pick(StoryJs.Get(deploy, "formations"), StoryJs.Opt(chosen, "formation"), life);
            if (!His(StoryJs.Get(deploy, "posts"), life)) return StoryJs.Obj(("formation", formation), ("post", JsValue.Null));
            List<JsValue> holding = StoryJs.ListOf(PostsIn(StoryJs.Get(deploy, "posts"), formation));
            JsValue post;
            if (SomeId(holding, StoryJs.Opt(chosen, "post"))) post = StoryJs.Get(chosen, "post");
            else if (SomeId(holding, StoryJs.Get(StoryJs.Get(deploy, "posts"), "default"))) post = StoryJs.Get(StoryJs.Get(deploy, "posts"), "default");
            else post = StoryJs.Coalesce(StoryJs.Opt(holding.Count > 0 ? holding[0] : JsValue.Undefined, "id"), JsValue.Null);
            return StoryJs.Obj(("formation", formation), ("post", post));
        }

        /// <summary>deploy.js:63 pick: the id where the part is his and has an option of it, else the part's default (or null).</summary>
        private JsValue Pick(JsValue part, JsValue id, JsValue life)
        {
            if (His(part, life) && SomeId(Array(StoryJs.Get(part, "options"), "some"), id)) return id;
            return StoryJs.Coalesce(StoryJs.Opt(part, "default"), JsValue.Null);
        }

        /// <summary>`list.some((option) => option.id === id)`.</summary>
        private static bool SomeId(List<JsValue> list, JsValue id)
        {
            for (int i = 0; i < list.Count; i++) if (StoryJs.Same(StoryJs.Get(list[i], "id"), id)) return true;
            return false;
        }

        /// <summary>An array's items, for an array method the source calls (a TypeError for what is not an array).</summary>
        private static List<JsValue> Array(JsValue value, string method)
        {
            List<JsValue> list = StoryJs.ListOf(value);
            if (list == null) throw new StoryTypeError(StoryJs.ToStr(value) + "." + method + " is not a function");
            return list;
        }
    }
}
