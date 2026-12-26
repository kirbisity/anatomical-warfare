// The Last Night on the screen: its row among the stories (StoryHost.Settings). The town is the viewer's own, burnt (GiwaNight: the story's yards left out of its drawing, no window lit).
using Hacs.Menu;
using Hacs.Sim.Foundation;
using Hacs.Story;
using Hacs.Viewer;
using Hacs.Viewer.Showcase.Fx;
using Hacs.Viewer.Showcase.Places;
using UnityEngine;

namespace Hacs.Player
{
    public static class StoryLastNight
    {
        /// <summary>
        /// The story's fires against its night's exposure (lead, 12-25: the burnt night is lifted a stop and a quarter as a whole, GiwaNight.Burnt, and
        /// every fire is held back by as much, so a torch is the same shock on a picture one can read): the coals' and the torches' light and the sky's
        /// light in a room, this story's values while it plays, the shared ones (Dunnottar's) put back after. Statics, so the live tuner reaches them
        /// (Player.StoryLastNight.Ember=..., then the night begun anew). NOT SEEN: set without the editor.
        /// </summary>
        public static float Ember = 9f, Torch = 1.2f, Sky = 30f;
        private static float[] _shared;

        private static void Fires(bool on)
        {
            if (on)
            {
                if (_shared == null) _shared = new[] { StoryGround.EmberLight, StoryGround.TorchLight, StoryGround.SkyLight };
                StoryGround.EmberLight = Ember; StoryGround.TorchLight = Torch; StoryGround.SkyLight = Sky;
            }
            else if (_shared != null) { StoryGround.EmberLight = _shared[0]; StoryGround.TorchLight = _shared[1]; StoryGround.SkyLight = _shared[2]; _shared = null; }
        }

        public const string Id = "lastnight";

        /// <summary>
        /// The eye of one who hides: at his own height beside his shoulder and close behind, looking level along the way, so that he sees who comes; with him on the floor when he creeps or lies. In a
        /// room it comes nearer and does not climb over him (12-25; the battle's stands 4.2 m off and looks 15 degrees down, and half the picture was his back). A static object: the live tuner's knobs reach it.
        /// </summary>
        public static readonly FollowCam.Stand Eye = new FollowCam.Stand { Distance = StoryEye.Distance, Pitch = StoryEye.Pitch, AboveHips = StoryEye.AboveHips, LowAboveHips = StoryEye.LowAboveHips, Shoulder = StoryEye.Shoulder, Fov = 50, OnlyNearer = true, Room = new InHisRoom(),
            // (his own back lies in the picture from anywhere behind him, and his head at the wall: the first is taken from the room's back corner, seen by lane A in the editor, to the door)
            FirstEye = new[] { 22.3 - 60, 1.5, 29.85 }, FirstAim = new[] { 21.45 - 60, 1.2, 26.7 },
            // (the first picture: from his pillow to the door and the sky in it, plan 21.85, 26.7; he turns from it as he first moves. First = null: along his own facing)
            First = new[] { 21.85 - 60, 26.7 } };

        // (her foot is 24 cm, his the tracks' own 26, both with the cloth: estimates)
        private static bool Daughter() => (CSharpSim.Data.Stage as StoryGame)?.Run?.Facts?.Flags.Contains("is_daughter") == true;

        // The eye kept in the room he is in, by the story's own solids (Hacs.Story StoryEye); the camera's z is the simulation's turned over.
        private sealed class InHisRoom : FollowCam.IRoomEye
        {
            private StoryPlace _place;
            private StoryEye _eye;

            private StoryEye Eye()
            {
                StoryPlace place = (CSharpSim.Data.Stage as StoryGame)?.Run?.Stage?.Place;
                if (place != _place) { _place = place; _eye = place == null ? null : new StoryEye(place); }
                return _eye;
            }

            private static double[] Turned(double[] p) => p == null ? null : new[] { p[0], p[1], Hacs.Sim.SimSpace.Plan(p[2]) };

            public double[] Stand(double[] him, double[] wanted, bool cut, double dt)
            {
                StoryEye eye = Eye();
                if (eye == null) return null;
                if (cut) eye.Reset();
                Hacs.Sim.Engine.Fighter me = CSharpSim.Data.Stage is StoryGame story && story.Run?.Stage?.World?.Fighters.Count > 0 ? story.Run.Stage.World.Fighters[0] : null;
                eye.Body(me?.X, me?.Radius);
                return Turned(eye.Stand(Turned(him), Turned(wanted), dt));
            }

            public bool Within(double[] eye) => Eye() != null && _eye.Within(Turned(eye));

            public double[] Held(double[] him, double[] eye) => Eye() == null ? eye : Turned(_eye.Held(Turned(him), Turned(eye)));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Row()
        {
            StoryHost.Settings[Id] = new StorySetting
            {
                Place = "pyongyangtown", Hour = "night", Weather = "snow", Solids = false, Cards = true,
                On = () => { GiwaNight.On(DataFolder.Content().Parse("stories/" + Id + "/place-ground.json")); FireSoot.On(); Fires(true); FollowCam.Now = Eye; GroundTracks.Unshod = man => man == 0; GroundTracks.UnshodMetres = man => Daughter() ? 0.24f : 0f; }, Off = () => { GroundTracks.Unshod = null; GroundTracks.UnshodMetres = null; FollowCam.Now = FollowCam.Battle; GiwaNight.Off(); FireSoot.Off(); Fires(false); },
                Name = new Localized("The Last Night", "\u6700\u540e\u4e00\u591c"), When = new Localized("February 1593 \u00b7 Pyongyang, Korea", "\u4e07\u5386\u4e8c\u5341\u4e00\u5e74\u6b63\u6708 \u00b7 \u671d\u9c9c\u5e73\u58e4"),
                About = new Localized("The Ming army is a day's march off, and the garrison wants no one left alive behind it. At midnight there is a patrol at the door.",
                    "\u660e\u519b\u79bb\u57ce\u53ea\u5269\u4e00\u5929\u7684\u8def\uff0c\u5b88\u57ce\u7684\u4eba\u4e0d\u60f3\u8eab\u540e\u7559\u4e0b\u6d3b\u4eba\u3002\u534a\u591c\uff0c\u5de1\u903b\u7684\u4eba\u7ad9\u5728\u95e8\u5916\u3002"),
                Picture = "lastnight", Dark = true,
                Title = "The Last Night", Kicker = "Interlude \u00b7 Pyongyang \u00b7 February 1593", Line = "",
            };
        }
    }
}
