// What a story sounds of beside its fights: the bell at each rest, the doors and the portcullis, the sleepers' breath, the man in the Hole, water dripping under the rock; and the air:
// how loud wind, rain and surf stand where the player's ear is, by the rule the watch's own ears go by (StoryMinds.Hush, Surf). Pure: from the cards the host sends out it says what to
// play, where and how loud; the screen's half (Player/Story/StoryAudio.cs) plays it.
using System;
using System.Collections.Generic;

namespace Hacs.Story
{
    /// <summary>A sound to play: a recorded set by its name, or a tone of the game's own (StoryTones: "bell", "slab", "embers" ...).</summary>
    public struct StoryCue
    {
        public string Set, Tone;
        /// <summary>A recorded set that is better than either where the game has it (SampleBank): the screen takes it first; null: none is looked for.</summary>
        public string Better;
        /// <summary>Where, in the simulation's space [x, y, z].</summary>
        public double[] At;
        /// <summary>How loud a metre from it (dB), after how long (s), at what speed (1: as made), dulled above what pitch (Hz; NaN: not).</summary>
        public double Level, After, Speed, Dull;
        /// <summary>Whether it is heard over the whole place (a bell, thunder): nothing in the way is asked for.</summary>
        public bool Far;
        /// <summary>It is in his own ears (his breath, his heart): as loud as said, wherever the picture is taken from. And: what the walls take of it is counted in its level already.</summary>
        public bool Inside, Counted;
        /// <summary>What made it ("bell", "door eastrange-whigs", "man 47", "water"): a sound with no cause is not made.</summary>
        public string Cause;
        /// <summary>What it went through to the ear (StoryEar), its loss and its dullness counted in already.</summary>
        public StoryBetween Through;
    }

    /// <summary>The air at the player's ear: each bed's level (dB; -infinity: none) and the pitch above which it is dulled (Hz).</summary>
    public struct StoryBeds
    {
        public double Wind, Rain, Roof, Surf, Dull;
    }

    public sealed partial class StoryScore
    {
        /// <summary>The seconds between two strokes of the bell; the levels a metre off (dB).</summary>
        public double Between = 1.7, BellLevel = 112, SnoreLevel = 63, GroanLevel = 70, DripLevel = 56, ChainLevel = 94, SlamLevel = 102, CreakLevel = 76, SlabLevel = 80;

        /// <summary>How strong a storm stands over the place now, 0 (rain and wind as ever) to 1 (its height): the screen's half sets it from the weather it draws.</summary>
        public double Storm;

        private readonly StoryLevel _level;
        private readonly StoryPlace _place;
        private readonly double[] _bell;
        private readonly StoryEar _ear;
        private readonly List<StoryCue> _begun = new List<StoryCue>();
        private int _bouts = -1;
        private readonly HashSet<string> _open = new HashSet<string>();
        private readonly Dictionary<int, double> _breath = new Dictionary<int, double>();
        private readonly Dictionary<int, double> _work = new Dictionary<int, double>();
        private double _groan = 4, _drip = 1;
        private uint _dice = 7;

        /// <summary>`bell`: where it hangs [x, y, z]; null: the story has none.</summary>
        public StoryScore(StoryLevel level, StoryPlace place, double[] bell)
        {
            _level = level;
            _place = place;
            _bell = bell;
            _ear = new StoryEar(place);
        }

        private double Unit()
        {
            _dice ^= _dice << 13; _dice ^= _dice >> 17; _dice ^= _dice << 5;
            return _dice / 4294967296.0;
        }

        /// <summary>The strokes at a bell of the day (0 to bells - 1): one more than its number, so the sea is out after an even count.</summary>
        public static int Strokes(int bell) => bell + 1;

        /// <summary>What begins to sound now, by the card and the time (s) since the last one: each as it reaches the ear, through whatever stands between.</summary>
        public void Plan(StoryView now, double dt, List<StoryCue> into)
        {
            _begun.Clear();
            Begin(now, dt, _begun);
            for (int i = 0; i < _begun.Count; i++)
            {
                StoryCue sound = _begun[i];
                if (!sound.Far && now.Ear != null)
                {
                    sound.Through = _ear.Between(sound.At, now.Ear, now.Open);
                    if (!sound.Counted) sound.Level -= sound.Through.Loss;
                    if (!double.IsNaN(sound.Through.Dull)) sound.Dull = double.IsNaN(sound.Dull) ? sound.Through.Dull : Math.Min(sound.Dull, sound.Through.Dull);
                }
                into.Add(sound);
            }
        }

        private void Begin(StoryView now, double dt, List<StoryCue> into)
        {
            if (now == null) return;
            bool anew = now.Bouts != _bouts;
            if (anew)
            {
                if (_bouts >= 0 && now.Why == "rest" && _bell != null)
                    for (int i = 0; i < Strokes(now.Bell); i++)
                        into.Add(new StoryCue { Tone = "bell", Better = "churchbell", Cause = "bell", At = _bell, Level = BellLevel, After = 0.8 + i * Between, Speed = 1, Dull = now.Roofed ? 1400 : double.NaN, Far = true });
                _bouts = now.Bouts;
                _breath.Clear();
                _work.Clear();
            }
            Doors(now, anew, into);
            if (now.Ended != null) return;
            Night(now, dt, anew, into);
            if (now.Down) return;
            Sleepers(now, dt, into);
            Work(now, dt, into);
            Hole(now, dt, into);
            Water(now, dt, into);
        }

        // A way that opened or shut since the last card: by what stands in it. (A new bout's doors are where they are: nothing is heard of them.)
        private void Doors(StoryView now, bool anew, List<StoryCue> into)
        {
            if (now.Open == null) return;
            foreach (StoryDoor door in _place.Doors)
            {
                bool open = Array.IndexOf(now.Open, door.Link) >= 0;
                if (open == _open.Contains(door.Link)) continue;
                if (open) _open.Add(door.Link); else _open.Remove(door.Link);
                if (anew) continue;
                // (a way the tide alone shuts has nothing in it that moves)
                var sound = new StoryCue { Cause = "door " + door.Link, At = Before(door, now.Ear), Speed = 1, Dull = double.NaN };
                if (door.Top - door.Bottom > 3)
                {
                    // (the portcullis: its chain up and the bars home, or let fall)
                    if (open) { sound.Set = "portcullis-chain"; sound.Level = ChainLevel; into.Add(sound); }
                    sound.Set = "portcullis-slam";
                    sound.Level = open ? SlamLevel - 14 : SlamLevel;
                    sound.After = open ? 3.2 : 0;
                    into.Add(sound);
                }
                else if (door.Stone == "flags" || door.Stone == "brick")
                {
                    sound.Tone = "slab";
                    sound.Level = SlabLevel;
                    into.Add(sound);
                }
                else
                {
                    sound.Set = open ? "door-creak" : "door-slam";
                    sound.Level = CreakLevel;
                    sound.Speed = door.Stone == "iron" ? 0.8 : 1;
                    into.Add(sound);
                    if (door.Stone == "iron") { sound.Set = "shackle"; sound.Level = CreakLevel - 6; into.Add(sound); }
                }
            }
        }

        // Where a door sounds: at its face toward the ear, clear of its own leaf.
        private static double[] Before(StoryDoor door, double[] ear)
        {
            double x = door.At[0], z = door.At[1], y = Math.Min(door.Bottom + 1.2, door.Top - 0.3);
            if (ear == null) return new[] { x, y, z };
            double c = Math.Cos(door.Yaw), s = Math.Sin(door.Yaw), u = (ear[0] - x) * c - (ear[2] - z) * s, v = (ear[0] - x) * s + (ear[2] - z) * c;
            bool thinAlongU = door.Size[0] <= door.Size[1];
            double out_ = (thinAlongU ? Math.Sign(u) * door.Size[0] : Math.Sign(v) * door.Size[1]) * 0.5 * 1.1;
            double du = thinAlongU ? out_ : 0, dv = thinAlongU ? 0 : out_;
            return new[] { x + du * c + dv * s, y, z - du * s + dv * c };
        }

        // Each sleeper near enough to be heard, by his own slow breath.
        private void Sleepers(StoryView now, double dt, List<StoryCue> into)
        {
            if (now.Asleep == null) return;
            foreach (double[] man in now.Asleep)
            {
                int id = (int)man[3];
                if (!_breath.TryGetValue(id, out double next)) next = 0.4 * (id % 9);
                next -= dt;
                if (next <= 0)
                {
                    into.Add(new StoryCue { Set = "snore", Better = "snore", Cause = "man " + id, At = new[] { man[0], man[1], man[2] }, Level = SnoreLevel - 3 * (id % 3), Speed = 0.94 + 0.03 * (id % 5), Dull = double.NaN });
                    next = 4.3 + 0.35 * (id % 4) + 0.5 * Unit();
                }
                _breath[id] = next;
            }
        }

        // A man at his work: so many strokes, then a while of none.
        private void Work(StoryView now, double dt, List<StoryCue> into)
        {
            if (now.Working == null) return;
            foreach (double[] man in now.Working)
            {
                int id = (int)man[3];
                StoryWork work = _place.Men[id - 1].Work;
                if (!_work.TryGetValue(id, out double next)) next = work.Least * 0.5;
                next -= dt;
                if (next <= 0)
                {
                    for (int i = 0; i < work.Strokes; i++)
                        into.Add(new StoryCue { Set = work.Set, Better = work.Set, Cause = "man " + id, At = new[] { man[0], man[1], man[2] }, Level = work.Level - 3 * Unit(), After = i * work.Beat * (0.96 + 0.08 * Unit()), Speed = 1, Dull = double.NaN });
                    next = work.Strokes * work.Beat + work.Least + (work.Most - work.Least) * Unit();
                }
                _work[id] = next;
            }
        }

        // The man in the iron: heard where he is; and up the shaft, from the room over it, when he is far below.
        private void Hole(StoryView now, double dt, List<StoryCue> into)
        {
            _groan -= dt;
            if (now.Bound == null || now.Ear == null || _groan > 0) return;
            _groan = 11 + 9 * Unit();
            double rise = now.Ear[1] - now.Bound[1];
            StoryLink shaft = _level.Links.Find(l => l.OneWay && l.A == now.Area);
            if (shaft != null && rise > 12) into.Add(new StoryCue { Set = "voice-male-moan", Cause = "the man below", Far = true, At = new[] { now.Ear[0], now.Ear[1] - 5, now.Ear[2] }, Level = GroanLevel - 8, Speed = 0.86, Dull = 700 });
            else if (Math.Abs(rise) < 8) into.Add(new StoryCue { Set = "voice-male-moan", Cause = "the man below", At = now.Bound, Level = GroanLevel, Speed = 0.88, Dull = 1500 });
        }

        // Under the rock it drips, here and there about him.
        private void Water(StoryView now, double dt, List<StoryCue> into)
        {
            _drip -= dt;
            if (_drip > 0 || now.Ear == null || !Under(now.Area)) return;
            _drip = 1.2 + 3.6 * Unit();
            double way = Unit() * 2 * Math.PI, off = 2.5 + 6 * Unit();
            into.Add(new StoryCue
            {
                Set = "drip", Cause = "water", Far = true, At = new[] { now.Ear[0] + Math.Cos(way) * off, now.Ear[1] - 1.4, now.Ear[2] + Math.Sin(way) * off },
                Level = DripLevel + 6 * Unit(), Speed = 0.85 + 0.35 * Unit(), Dull = double.NaN,
            });
        }

        // Whether an area lies inside the rock.
        private bool Under(string area) => _level.HasArea(area) && (_level.Area(area).Tier == "under" || _level.Area(area).Tier == "deep" || area == "cave" || area == "seagate");

        /// <summary>
        /// The air where the player stands, `height` metres over the sea. In the open the wind rises with the rock and the rain falls on him; under a roof the rain is on the slates and the
        /// wind is outside; inside the rock there is neither, and the sea comes through the stone, dull.
        /// </summary>
        public StoryBeds Air(StoryView now, double height)
        {
            StoryBeds air = Calm(now, height);
            // (a storm: the wind swells most, the rain and the sea with it; inside the rock only the sea tells of it)
            double storm = Math.Max(0, Math.Min(1, Storm));
            air.Wind += (air.Wind > 30 ? 9 : 2) * storm;
            air.Rain += 7 * storm;
            air.Roof += 7 * storm;
            air.Surf += 4 * storm;
            return air;
        }

        private StoryBeds Calm(StoryView now, double height)
        {
            if (Winter) return Still(now);
            double surf = Math.Max(0, Math.Min(1, now.Surf)), none = double.NegativeInfinity;
            bool shore = _level.HasArea(now.Area) && _level.Area(now.Area).Tier == "shore";
            if (Under(now.Area) && (now.Roofed || !shore)) return new StoryBeds { Wind = 24, Rain = none, Roof = none, Surf = 40 + 22 * surf, Dull = 800 };
            if (now.Roofed) return new StoryBeds { Wind = 38, Rain = none, Roof = 58, Surf = 34 + 30 * surf, Dull = 2400 };
            return new StoryBeds { Wind = 50 + 8 * Math.Max(0, Math.Min(1, height / 55)), Rain = 63, Roof = none, Surf = 44 + 33 * surf, Dull = 20000 };
        }

        /// <summary>
        /// A thunder that is heard now: from a strike so many metres off, that way round (rad), of so much power (0 to 1). It comes from over him, that way; under a roof dull, inside the rock
        /// duller still and only the nearest at all.
        /// </summary>
        public bool Thunder(StoryView now, double metres, double bearing, double power, out StoryCue cue)
        {
            const double stands = 40;
            bool under = Under(now.Area) && now.Roofed;
            double atEar = 100 - 16 * Math.Log10(Math.Max(300, metres) / 300) + 6 * (power - 1) - (under ? 22 : now.Roofed ? 9 : 0);
            double[] ear = now.Ear ?? new double[3];
            cue = new StoryCue
            {
                Set = metres > 2500 ? "thunder-far" : "thunder", Cause = "lightning", Far = true, Speed = 1, Level = atEar + 20 * Math.Log10(stands),
                At = new[] { ear[0] + Math.Cos(bearing) * stands * 0.8, ear[1] + stands * 0.6, ear[2] + Math.Sin(bearing) * stands * 0.8 }, Dull = under ? 260 : now.Roofed ? 1100 : double.NaN,
            };
            return !under || metres < 2500;
        }

        /// <summary>
        /// What a sound of the world's own kinds is played as (the Last Night's sheet: "talk", "mats", "kneel", "spear", "breath", "gasp", "beam", "shutter", "snowfall", "embers", "dog", and "shout"):
        /// by its kind, how far it carries (m) and its number. At the edge of its reach it is just heard. False: a kind there is nothing for.
        /// </summary>
        public static bool Of(string kind, double[] at, double reach, int number, out StoryCue cue, string tongue = "ja", string voice = "female")
        {
            cue = new StoryCue { At = at, Speed = 0.94 + 0.03 * (number % 5), Dull = double.NaN, Cause = kind, Level = Edge + 20 * Math.Log10(Math.Max(1, reach)) };
            switch (kind)
            {
                // (men's words: a recording by that name when there is one, SampleBank.FindVoices; nothing in its place)
                case "talk": case "shout": cue.Better = kind + "-" + tongue; cue.Speed = 1; return true;
                case "scream": cue.Set = "voice-" + voice + "-flee"; cue.Speed = 1; return true;
                case "horns": cue.Tone = "scrape-" + number % 4; cue.Better = "horn-scrape"; cue.Speed = 0.96 + 0.02 * (number % 5); return true;
                case "mats": cue.Tone = "mats"; cue.Better = "mat"; return true;
                case "kneel": cue.Set = "bodyfall"; cue.Speed *= 1.25; cue.Dull = 1200; return true;
                case "spear": cue.Set = "stab"; cue.Better = "straw-stab"; return true;
                case "breath": cue.Set = "breath-male-out"; cue.Better = "breath-fear-male"; return true;
                case "gasp": cue.Set = "breath-male-in"; cue.Better = "gasp-male"; cue.Speed *= 1.1; return true;
                case "beam": cue.Set = "break"; cue.Better = "beam"; cue.Speed *= 0.62; return true;
                case "shutter": cue.Set = "door-slam"; cue.Better = "shutter"; cue.Speed *= 1.35; return true;
                case "snowfall": cue.Tone = "snowfall"; cue.Better = "snowfall"; return true;
                case "embers": cue.Tone = "embers"; cue.Better = "embers"; return true;
                // (a board under one who stands on it and shifts his weight)
                case "creak": cue.Set = "floor-creak"; cue.Better = "floor-creak"; cue.Speed = 1; return true;
                case "dog": cue.Tone = "dog"; cue.Better = "dog"; cue.Dull = 900; return true;
                default: return false;
            }
        }

        /// <summary>The level (dB) of a sound at the very edge of its reach: just over the wind.</summary>
        public const double Edge = 38;

        /// <summary>
        /// The heart in the player's own ears: how many beats a minute, and how loud (dB; -infinity: not heard). It comes up as somebody comes near (`near`: 1 on him, 0 far), with cold and with
        /// breath held, and is never heard of a man at rest and alone.
        /// </summary>
        public static void Heart(double near, double chill, bool holding, out double rate, out double level)
        {
            double fear = Math.Max(0, Math.Min(1, near)), all = Math.Min(1, fear + 0.25 * Math.Max(0, Math.Min(1, chill)) + (holding ? 0.25 : 0));
            rate = 66 + 62 * all;
            level = all < 0.12 ? double.NegativeInfinity : 34 + 22 * all;
        }

        /// <summary>The footsteps there are for a ground by its name; null: what the simulation has under his foot.</summary>
        public static string Foot(string ground)
        {
            if (ground == null) return null;
            bool Named(string word) => ground.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
            if (ground == "water") return "water";
            if (Named("bone") || Named("slate")) return "tile";
            if (Named("board")) return "wood";
            if (Named("straw") || Named("earth")) return "earth";
            if (Named("turf") || Named("grass") || Named("lawn")) return "grass";
            if (Named("sand")) return "sand";
            if (Named("weed")) return "mud";
            return Named("stone") || Named("gravel") || Named("shingle") || Named("cobble") || Named("flag") ? "stone" : null;
        }
    }
}
