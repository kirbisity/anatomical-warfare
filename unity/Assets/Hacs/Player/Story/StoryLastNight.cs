// The Last Night on the screen: its row among the stories (StoryHost.Settings). The town is the viewer's own, burnt (GiwaNight: the story's yards left out of its drawing, no window lit).
using Hacs.Menu;
using Hacs.Sim.Foundation;
using Hacs.Viewer.Showcase.Fx;
using Hacs.Viewer.Showcase.Places;
using UnityEngine;

namespace Hacs.Player
{
    public static class StoryLastNight
    {
        public const string Id = "lastnight";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Row()
        {
            StoryHost.Settings[Id] = new StorySetting
            {
                Place = "pyongyangtown", Hour = "night", Weather = "snow", Solids = false, Cards = true,
                On = () => { GiwaNight.On(DataFolder.Content().Parse("stories/" + Id + "/place-ground.json")); FireSoot.On(); }, Off = () => { GiwaNight.Off(); FireSoot.Off(); },
                Name = new Localized("The Last Night", "\u6700\u540e\u4e00\u591c"), When = new Localized("February 1593 \u00b7 Pyongyang, Korea", "\u4e07\u5386\u4e8c\u5341\u4e00\u5e74\u6b63\u6708 \u00b7 \u671d\u9c9c\u5e73\u58e4"),
                About = new Localized("The Ming army is a day's march off, and the garrison wants no one left alive behind it. At midnight there is a patrol at the door.",
                    "\u660e\u519b\u79bb\u57ce\u53ea\u5269\u4e00\u5929\u7684\u8def\uff0c\u5b88\u57ce\u7684\u4eba\u4e0d\u60f3\u8eab\u540e\u7559\u4e0b\u6d3b\u4eba\u3002\u534a\u591c\uff0c\u5de1\u903b\u7684\u4eba\u7ad9\u5728\u95e8\u5916\u3002"),
                Picture = "lastnight", Dark = true,
                Title = "The Last Night", Kicker = "Interlude \u00b7 Pyongyang \u00b7 February 1593", Line = "",
            };
        }
    }
}
