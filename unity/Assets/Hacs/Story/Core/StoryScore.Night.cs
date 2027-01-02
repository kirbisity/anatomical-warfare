// The night's half of a story's score: what the world's own sounds are played as (StorySounds: talk, mats, a beam), the player's breath and his heart in his own ears, coals that tick,
// boards that creak under whoever walks on them, wind in gusts and the paper it works at. Everything has a cause and a place; between them it is still.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Story
{
    public sealed partial class StoryScore
    {
        /// <summary>How far coals are heard, a watch's open fire, paper in the wind, a black man's breath in his mask (m).</summary>
        public const double CoalReach = 9, FireReach = 16, PaperReach = 14;

        private readonly Dictionary<int, double> _coals = new Dictionary<int, double>(), _creaks = new Dictionary<int, double>(), _torches = new Dictionary<int, double>();
        private int _sounded;
        private double _breathing, _beat, _paper, _gustIn = 9, _gust = -1, _gustLong = 5;
        private bool _held;
        private uint _wind = 11;

        // (its own dice: the castle's sounds fall as they fell)
        private double Chance()
        {
            _wind ^= _wind << 13; _wind ^= _wind >> 17; _wind ^= _wind << 5;
            return _wind / 4294967296.0;
        }

        /// <summary>How hard it gusts now (0 to 1).</summary>
        public double Gust => _gust < 0 ? 0 : Math.Pow(Math.Sin(Math.PI * Math.Min(1, _gust / _gustLong)), 2);

        /// <summary>How near the nearest man of the watch is to the player, as his heart has it (1 on him, 0 from twelve metres).</summary>
        public static double Fear(double nearest) => Math.Max(0, Math.Min(1, 1 - (nearest - 2) / 10));

        private static string Sex(StoryView now) => now.Who == "daughter" ? "female" : "male";

        private static double Away(double[] ear, double x, double y, double z) => Math.Sqrt((ear[0] - x) * (ear[0] - x) + (ear[1] - y) * (ear[1] - y) + (ear[2] - z) * (ear[2] - z));

        private void Night(StoryView now, double dt, bool anew, List<StoryCue> into)
        {
            _time += dt;
            if (anew) { _spoke.Clear(); _sounded = 0; _coals.Clear(); _creaks.Clear(); _torches.Clear(); _breathing = 1; _beat = 0; _held = false; }
            if (now.Ear == null) return;
            bool broke = World(now, into);
            Body(now, dt, broke, into);
            if (now.Down) return;
            Coals(now, dt, into);
            Boards(now, dt, into);
            Torches(now, dt, into);
            Wind(now, dt, into);
        }

        // The world's own sounds, each once by its number. What the walls take of them is in how near they are said to be already: only their dullness is asked for here.
        private bool World(StoryView now, List<StoryCue> into)
        {
            bool broke = false;
            if (now.Sounds == null) return false;
            int last = _sounded;
            foreach (StorySound sound in now.Sounds)
            {
                if (sound.Id <= _sounded) continue;
                last = Math.Max(last, sound.Id);
                double[] at = { sound.X, sound.Y, sound.Z };
                if (sound.Kind == "breath" || sound.Kind == "gasp") { broke = true; into.Add(Own(sound.Kind == "gasp" ? "gasp-" : "breath-hold-", sound.Kind == "gasp" ? "-in" : "-out", now, sound.Kind == "gasp" ? 60 : 52)); continue; }
                if (!Of(sound.Kind, at, sound.Reach, sound.Id, out StoryCue cue, "ja", now.Cry?.Voice ?? "female")) continue;
                double apart = Math.Max(1, Away(now.Ear, at[0], at[1], at[2]));
                cue.Level = Edge + 20 * Math.Log10(Math.Max(1, sound.Near > 0.97 ? sound.Reach : Math.Min(sound.Reach, apart / (1 - sound.Near))));
                cue.Counted = true;
                into.Add(cue);
                if ((sound.Kind == "talk" || sound.Kind == "shout") && Spoken?.Invoke(cue.Better) != true) Wordless(sound, cue, into);
            }
            _sounded = last;
            return broke;
        }

        /// <summary>Whether there is a recording of men's words by that name, to be played now (the screen's half says); null: there is none.</summary>
        public Func<string, bool> Spoken;

        /// <summary>How long a man must have been silent for his next word to begin with his throat (s).</summary>
        public const double Silence = 4;

        private readonly Dictionary<int, double> _spoke = new Dictionary<int, double>();
        private double _time;
        private int _throats;

        // Men's words are never made (the owner, 12-25). Until they are recorded, what is real of a man who speaks is heard in their place: first his throat, by turns a cough and a heavy breath;
        // then his armour shifting as he goes on, and with some a foot set down. The black ones are breath in a mask and plates. He who sees the player draws his breath sharply, and his gear jerks round.
        private void Wordless(StorySound sound, StoryCue cue, List<StoryCue> into)
        {
            void Real(string set, bool story, string what, double after, double level, double speed) =>
                into.Add(new StoryCue { Set = set, Better = story ? set : null, Cause = "his " + what, At = cue.At, Counted = true, Level = cue.Level + level, After = after, Speed = speed, Dull = double.NaN });
            bool masked = sound.Fighter > 0 && sound.Fighter <= _place.Men.Count && _place.Men[sound.Fighter - 1].Work?.Set == "breath-mask";
            bool first = !_spoke.TryGetValue(sound.Fighter, out double last) || _time - last > Silence;
            _spoke[sound.Fighter] = _time;
            if (sound.Kind == "shout")
            {
                if (masked) Real("breath-mask", true, "breath", 0, 4, 1); else Real("breath-male-in", false, "breath", 0, 4, 1.12);
                Real("lamellarstep", false, "armour", 0.12, 2, 1.1);
                Real("lamellarstep", false, "armour", 0.34, -2, 0.95);
            }
            else if (masked) { if (first) Real("breath-mask", true, "breath", 0, 0, 1); Real("lamellarstep", false, "armour", first ? 0.5 : 0, -3, 0.75); }
            else if (first) { if (_throats++ % 2 == 0) Real("cough", true, "cough", 0, 0, 1); else Real("breath-male-out", false, "breath", 0, -2, 0.9); }
            else
            {
                Real("lamellarstep", false, "armour", 0, -6, 0.85);
                if (sound.Id % 3 == 0 && !_place.CoveredAt(sound.X, sound.Z, sound.Y)) Real("step-snow-creep", true, "foot", 0.25, -4, 1);
            }
        }

        private static StoryCue Own(string set, string part, StoryView now, double level) => new StoryCue
        {
            Set = "breath-" + Sex(now) + part, Better = set + Sex(now), Cause = "himself", At = now.Ear, Inside = true, Far = true, Level = level, Speed = 1, Dull = double.NaN,
        };

        // His breath, by how far it is heard, and none while he holds it; let go in good time it is only a little longer. And his heart, for himself alone.
        private void Body(StoryView now, double dt, bool broke, List<StoryCue> into)
        {
            if (now.Air == null || now.Down) return;
            double work = Math.Max(0, Math.Min(1, (now.BreathReach - 0.8) / 5));
            if (now.Holding) { _held = true; _breathing = 0.9; }
            else
            {
                _breathing -= dt;
                if (_held && !broke) into.Add(Own("breath-hold-", "-out", now, 42));
                if (_held) { _held = false; _breathing = 1.8; }
                else if (_breathing <= 0)
                {
                    into.Add(Own("breath-fear-", "-out", now, 34 + 20 * work));
                    _breathing = 4.4 - 2.7 * work + 0.5 * Chance();
                }
            }
            Heart(Fear(now.Nearest), now.Chill, now.Holding, out double rate, out double level);
            _beat -= dt;
            if (double.IsNegativeInfinity(level)) { _beat = Math.Min(_beat, 0.2); return; }
            if (_beat > 0) return;
            _beat = 60 / rate;
            into.Add(new StoryCue { Tone = "heart", Cause = "himself", At = now.Ear, Inside = true, Far = true, Level = level, Speed = 1, Dull = double.NaN });
        }

        // Coals tick by themselves, a fire of the watch's oftener and louder. (Where the world itself sounds a bed of coals, for the watch's ears too, it is left to that.)
        private void Coals(StoryView now, double dt, List<StoryCue> into)
        {
            for (int i = 0; i < _place.Lights.Count; i++)
            {
                StoryLight light = _place.Lights[i];
                bool coals = light.Show == "ember", fire = light.Show == "watchfire" || light.Show == "brazier";
                if (!coals && !fire) continue;
                double y = (light.Y ?? now.Ear[1] - 1.5) + 0.3, reach = coals ? CoalReach : FireReach;
                if (Away(now.Ear, light.At[0], y, light.At[1]) > reach) { _coals.Remove(i); continue; }
                if (_place.Air.Exists(a => a.Kind == "embers" && Math.Abs(a.At[0] - light.At[0]) + Math.Abs(a.At[1] - light.At[1]) < 1.5)) continue;
                if (!_coals.TryGetValue(i, out double next)) next = (coals ? 6 : 2) * Chance();
                next -= dt;
                if (next <= 0)
                {
                    Of("embers", new[] { light.At[0], y, light.At[1] }, reach, (int)(Chance() * 1000), out StoryCue cue);
                    cue.Level -= 5 * Chance();
                    into.Add(cue);
                    next = coals ? 5 + 11 * Chance() : 1.5 + 3 * Chance();
                }
                _coals[i] = next;
            }
        }

        // A carried torch flutters as it moves, quick in a gust: it is heard before its light is in the cracks.
        private void Torches(StoryView now, double dt, List<StoryCue> into)
        {
            if (now.Lanterns == null) return;
            for (int i = 0; i < now.Lanterns.Length; i++)
            {
                double[] torch = now.Lanterns[i];
                if (torch.Length < 6 || torch[5] < 0.5 || Away(now.Ear, torch[0], torch[1], torch[2]) > FireReach) { _torches.Remove(i); continue; }
                if (!_torches.TryGetValue(i, out double next)) next = 1.5 * Chance();
                next -= dt;
                if (next <= 0)
                {
                    into.Add(new StoryCue { Set = "torch-swing", Better = "torch-swing", Cause = "torch " + i, At = new[] { torch[0], torch[1], torch[2] }, Level = Edge + 20 * Math.Log10(FireReach) - 4 * Chance(), Speed = 1, Dull = double.NaN });
                    next = (1.8 + 3.2 * Chance()) * (1 - 0.4 * Gust);
                }
                _torches[i] = next;
            }
        }

        // A board gives under a man now and then: his own too, and he knows then that they heard it.
        private void Boards(StoryView now, double dt, List<StoryCue> into)
        {
            if (now.Steps != null) foreach (StoryStep step in now.Steps) Board(step, now, dt, into);
            if (now.Own != null) Board(now.Own, now, dt, into);
        }

        private void Board(StoryStep step, StoryView now, double dt, List<StoryCue> into)
        {
            if (step.Ground == null || step.Ground.IndexOf("board", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (!_creaks.TryGetValue(step.Fighter, out double next)) next = 0.6 + Chance();
            next -= dt;
            if (next <= 0)
            {
                bool own = ReferenceEquals(step, now.Own);
                into.Add(new StoryCue
                {
                    Set = "floor-creak", Better = "floor-creak", Cause = "man " + step.Fighter + " on boards", At = new[] { step.X, step.Y, step.Z }, Counted = true,
                    Level = Edge + 20 * Math.Log10(Math.Max(1, own ? step.Reach : Math.Min(step.Reach, Away(now.Ear, step.X, step.Y, step.Z) / Math.Max(0.03, 1 - step.Near)))), Speed = 1, Dull = double.NaN,
                });
                next = 1.4 + 2.6 * Chance();
            }
            _creaks[step.Fighter] = next;
        }

        // The wind comes in gusts, and works at whatever paper is left in a door near him.
        private void Wind(StoryView now, double dt, List<StoryCue> into)
        {
            if (!Winter) return;
            if (_gust >= 0) { _gust += dt; if (_gust > _gustLong) { _gust = -1; _gustIn = 12 + 26 * Chance(); } }
            else if ((_gustIn -= dt) <= 0) { _gust = 0; _gustLong = 5 + 5 * Chance(); _paper = 0.6 + Chance(); }
            if (_gust < 0 || (_paper -= dt) > 0) return;
            _paper = 1.6 + 2.2 * Chance();
            int nearest = -1;
            double least = PaperReach;
            for (int i = 0; i < _place.Ground.Count && i < _place.Stones.Count; i++)
            {
                SectionTerrain solid = _place.Ground[i];
                if (_place.Stones[i] != "paper" || solid.At == null) continue;
                double apart = Away(now.Ear, solid.At[0], ((solid.Bottom ?? 0) + (solid.Top ?? 2)) / 2, solid.At[1]);
                if (apart < least) { least = apart; nearest = i; }
            }
            if (nearest < 0) return;
            SectionTerrain paper = _place.Ground[nearest];
            // (before the door by a hand: it is not behind itself)
            double[] at = { paper.At[0], ((paper.Bottom ?? 0) + (paper.Top ?? 2)) / 2, paper.At[1] };
            double part = Math.Min(0.4, 0.4 / Math.Max(0.4, least));
            for (int k = 0; k < 3; k++) at[k] += (now.Ear[k] - at[k]) * part;
            into.Add(new StoryCue { Tone = "paper", Cause = "wind in paper", At = at, Level = Edge + 20 * Math.Log10(PaperReach) - 6 * (1 - Gust), Speed = 0.9 + 0.2 * Chance(), Dull = double.NaN });
        }

        // A place with its own climate and no sea of its own: a winter's night, dry.
        private bool Winter => _place.Climate != null && _place.Water == null;

        // Its air: the wind alone, low, and lower still while somebody stands near: what is listened for then is him.
        private StoryBeds Still(StoryView now)
        {
            double none = double.NegativeInfinity;
            return new StoryBeds { Wind = (now.Roofed ? 34 : 41) + 9 * Gust - 6 * Fear(now.Nearest), Rain = none, Roof = none, Surf = none, Dull = now.Roofed ? 3200 : 20000 };
        }
    }
}
