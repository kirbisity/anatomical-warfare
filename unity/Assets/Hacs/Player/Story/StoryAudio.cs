// The story's own sounds played (what and when: Hacs.Story StoryScore): each put into the game's one sound (HacsAudio.Own) as a take placed in the world, so that the ear, the rooms,
// the sliders and the mute treat it as they treat a blow; the tones the game has no recording of are made once (StoryTones); and the place's air at the player's ear
// (HacsAudio.Air) in place of the coast's one level.
using System.Collections.Generic;
using Hacs.Sim.Foundation;
using Hacs.Story;
using Hacs.Viewer.Audio;
using UnityEngine;

namespace Hacs.Player
{
    public sealed class StoryAudio : MonoBehaviour
    {
        public string Story;

        private StoryScore _sounds;
        private HacsAudio _made;
        private readonly List<StoryCue> _now = new List<StoryCue>();
        /// <summary>What was asked for so far, by its name (the proof's count).</summary>
        public static readonly SortedDictionary<string, int> Asked = new SortedDictionary<string, int>(System.StringComparer.Ordinal);

        private void Start()
        {
            DataFolder content = DataFolder.Content();
            StoryPlace place = StoryPlace.Load(content, Story);
            _sounds = new StoryScore(StoryLevel.Load(content, Story), place, place.Hung);
            Asked.Clear();
            HacsAudio.Air = Air;
        }

        private bool Air(AmbienceTargets into, double down)
        {
            StoryView view = StoryHost.Wire.Current;
            if (view == null || view.Story != Story || _sounds == null) return false;
            StoryBeds air = _sounds.Air(view, view.Ear != null ? view.Ear[1] : 0);
            into.Wind = air.Wind - down;
            into.Rain = air.Rain - down;
            into.Roof = air.Roof - down;
            into.Surf = air.Surf - down;
            into.Crowd = into.Market = into.Hum = into.Flow = double.NegativeInfinity;
            into.Birds = 0;
            into.Cutoff = air.Dull;
            return true;
        }

        private void Update()
        {
            HacsAudio sound = HacsAudio.Current;
            StoryView view = StoryHost.Wire.Current;
            if (sound == null || sound.Clips == null || _sounds == null || view == null || view.Story != Story) return;
            if (!ReferenceEquals(_made, sound))
            {
                _made = sound;
                SampleBank.FindVoices(sound.Takes);
                _sounds.Spoken = set => sound.HasSet(set);
                if (HacsAudio.Recordings) sound.Clips.OpenStory();
                sound.Make("story-bell", StoryTones.Bell(), StoryTones.Rate);
                sound.Make("story-slab", StoryTones.Slab(), StoryTones.Rate);
                sound.Make("story-heart", StoryTones.Heart(), StoryTones.Rate);
                sound.Make("story-embers", StoryTones.Embers(), StoryTones.Rate);
                sound.Make("story-mats", StoryTones.Mats(), StoryTones.Rate);
                sound.Make("story-snowfall", StoryTones.Snowfall(), StoryTones.Rate);
                for (int i = 0; i < 4; i++) sound.Make("story-scrape-" + i, StoryTones.Scrape(i), StoryTones.Rate);
                sound.Make("story-paper", StoryTones.Paper(), StoryTones.Rate);
                sound.Make("story-dog", StoryTones.Dog(), StoryTones.Rate);
            }
            // (his breath is the story's where it has one: held, it is not heard; and snow is the recorded snow, once that is loaded)
            HacsAudio.StoryBreath = view.Air != null;
            SamplePlans.SnowSteps = sound.HasSet("step-snow-walk") && sound.HasSet("step-snow-run") && sound.HasSet("step-snow-creep") && sound.HasSet("step-snow-heavy");
            _now.Clear();
            _sounds.Plan(view, Time.deltaTime, _now);
            foreach (StoryCue s in _now)
            {
                // (a recording made for it first; then what there is; a tone of the game's own where nothing is. A recording is played at its own speed.)
                bool better = s.Better != null && sound.HasSet(s.Better);
                // (nothing in its place: a sound the game has as a recording alone, while those are off or still loading)
                if (!better && s.Tone == null && (s.Set == null || HacsAudio.Recorded(s.Set) || !SampleBank.Sets.ContainsKey(s.Set))) continue;
                string name = better ? s.Better : s.Tone ?? s.Set;
                Asked.TryGetValue(name, out int before);
                Asked[name] = before + 1;
                sound.Own(new OwnSound { Set = better ? s.Better : s.Set, Take = !better && s.Tone != null ? "story-" + s.Tone : null, X = s.Inside ? sound.Director.Listener.X : s.At[0], Y = s.Inside ? sound.Director.Listener.Y : s.At[1], Z = s.Inside ? sound.Director.Listener.Z : s.At[2], Level = s.Level, After = s.After, Rate = better ? 1 : s.Speed, Lowpass = s.Dull, MapWide = s.Far });
            }
        }

        private void OnDestroy()
        {
            HacsAudio.Air = null;
            HacsAudio.StoryBreath = SamplePlans.SnowSteps = false;
            if (HacsAudio.Current != null && HacsAudio.Current.Clips != null) HacsAudio.Current.Clips.CloseStory();
        }
    }
}
