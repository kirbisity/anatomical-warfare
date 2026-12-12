// src/story/battles/index.js STORY_BATTLES and korea-battles.js KOREA_BATTLES (slice B3-S2): the story's battles by id, in the source's order (suppression, the
// four Korea battles, liaodong, sarhu, hunriver). A chapter's `battle` names one; the runner reads them only from here.
using System.Collections.Generic;

namespace Hacs.Game.Story
{
    public sealed class StoryBattles
    {
        private readonly List<StoryBattle> _all = new List<StoryBattle>();

        public StoryBattles(StoryBattleKit kit)
        {
            _all.Add(new SuppressionBattle(kit));
            _all.Add(new WokouBattle(kit));
            _all.Add(new PyongyangBattle(kit));
            _all.Add(new ByeokjegwanBattle(kit));
            _all.Add(new UlsanBattle(kit));
            _all.Add(new LiaodongBattle(kit));
            _all.Add(new SarhuBattle(kit));
            _all.Add(new HunRiverBattle(kit));
        }

        /// <summary>STORY_BATTLES, in the source's order.</summary>
        public IReadOnlyList<StoryBattle> All => _all;

        /// <summary>`STORY_BATTLES[id]`: null where there is none (a chapter naming it goes on without a battle).</summary>
        public StoryBattle Get(string id)
        {
            for (int i = 0; i < _all.Count; i++) if (_all[i].Id == id) return _all[i];
            return null;
        }
    }
}
