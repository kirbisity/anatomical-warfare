// The story battles' deploy data (battles/06-liaodong.js, 07-sarhu.js, 08-hunriver.js `deploy`), read from the generated JSON
// (unity/Tools~/gen-story-battles.mjs: StoryBattlesTables.g.cs) as the source's plain value, each in its own key order.
using System;
using Hacs.Sim.Engine;

namespace Hacs.Game.Story
{
    public static partial class StoryBattlesTables
    {
        private static readonly Lazy<JsValue> Parsed = new Lazy<JsValue>(() => StoryJs.Get(StoryJs.Parse(Json), "deploy"));

        /// <summary>A battle's `deploy` (`{ formations: { from, default, options }, posts: { from, default, options } }`), a fresh copy each call (a caller may change it).</summary>
        public static JsValue Deploy(string id) => StoryJs.Clone(StoryJs.Get(Parsed.Value, id));
    }
}
