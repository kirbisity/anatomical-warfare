// The Last Night on the screen: its row among the stories (StoryHost.Settings). The town is the viewer's own, burnt (GiwaNight: the story's yards left out of its drawing, no window lit).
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
                Title = "The Last Night", Kicker = "Interlude \u00b7 Pyongyang \u00b7 February 1593", Line = "",
            };
        }
    }
}
