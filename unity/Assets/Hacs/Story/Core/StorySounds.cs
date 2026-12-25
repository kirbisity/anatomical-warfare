// What a story sounds of beside its fights: the bell at each rest, the doors and the portcullis, the sleepers' breath, the man in the Hole, water dripping under the rock; and the air:
// how loud wind, rain and surf stand where the player's ear is, by the rule the watch's own ears go by (StoryMinds.Hush, Surf). Pure: from the cards the host sends out it says what to
// play, where and how loud; the screen's half (Player/Story/StoryAudio.cs) plays it.
using System;
using System.Collections.Generic;

namespace Hacs.Story
{
    /// <summary>A sound to play: a recorded set by its name, or a tone of the game's own (StoryTones: "bell", "snore-0" ..., "slab").</summary>
    public struct StorySound
    {
        public string Set, Tone;
        /// <summary>Where, in the simulation's space [x, y, z].</summary>
        public double[] At;
        /// <summary>How loud a metre from it (dB), after how long (s), at what speed (1: as made), dulled above what pitch (Hz; NaN: not).</summary>
        public double Level, After, Speed, Dull;
        /// <summary>Whether it is heard over the whole place (a bell, thunder): nothing in the way is asked for.</summary>
        public bool Far;
        /// <summary>What made it ("bell", "door eastrange-whigs", "man 47", "water"): a sound with no cause is not made.</summary>
        public string Cause;
        /// <summary>What it went through to the ear (StoryEar), its loss and its dullness counted in already.</summary>
        public StoryBetween Through;
    }

    /// <summary>The air at the player's ear: each bed's level (dB; -infinity: none) and the pitch above which it is dulled (Hz).</summary>
    public struct StoryAir
    {
        public double Wind, Rain, Roof, Surf, Dull;
    }

    public sealed class StorySounds
    {
        /// <summary>The seconds between two strokes of the bell; the levels a metre off (dB).</summary>
        public double Between = 1.7, BellLevel = 112, SnoreLevel = 63, GroanLevel = 70, DripLevel = 56, ChainLevel = 94, SlamLevel = 102, CreakLevel = 76, SlabLevel = 80;

        private readonly StoryLevel _level;
        private readonly StoryPlace _place;
        private readonly double[] _bell;
        private readonly StoryEar _ear;
        private readonly List<StorySound> _begun = new List<StorySound>();
        private int _bouts = -1;
        private readonly HashSet<string> _open = new HashSet<string>();
        private readonly Dictionary<int, double> _breath = new Dictionary<int, double>();
        private double _groan = 4, _drip = 1;
        private uint _dice = 7;

        /// <summary>`bell`: where it hangs [x, y, z]; null: the story has none.</summary>
        public StorySounds(StoryLevel level, StoryPlace place, double[] bell)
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
        public void Plan(StoryView now, double dt, List<StorySound> into)
        {
            _begun.Clear();
            Begin(now, dt, _begun);
            for (int i = 0; i < _begun.Count; i++)
            {
                StorySound sound = _begun[i];
                if (!sound.Far && now.Ear != null)
                {
                    sound.Through = _ear.Between(sound.At, now.Ear, now.Open);
                    sound.Level -= sound.Through.Loss;
                    if (!double.IsNaN(sound.Through.Dull)) sound.Dull = double.IsNaN(sound.Dull) ? sound.Through.Dull : Math.Min(sound.Dull, sound.Through.Dull);
                }
                into.Add(sound);
            }
        }

        private void Begin(StoryView now, double dt, List<StorySound> into)
        {
            if (now == null) return;
            bool anew = now.Bouts != _bouts;
            if (anew)
            {
                if (_bouts >= 0 && now.Why == "rest" && _bell != null)
                    for (int i = 0; i < Strokes(now.Bell); i++)
                        into.Add(new StorySound { Tone = "bell", Cause = "bell", At = _bell, Level = BellLevel, After = 0.8 + i * Between, Speed = 1, Dull = now.Roofed ? 1400 : double.NaN, Far = true });
                _bouts = now.Bouts;
                _breath.Clear();
            }
            Doors(now, anew, into);
            if (now.Down || now.Ended != null) return;
            Sleepers(now, dt, into);
            Hole(now, dt, into);
            Water(now, dt, into);
        }

        // A way that opened or shut since the last card: by what stands in it. (A new bout's doors are where they are: nothing is heard of them.)
        private void Doors(StoryView now, bool anew, List<StorySound> into)
        {
            if (now.Open == null) return;
            foreach (StoryDoor door in _place.Doors)
            {
                bool open = Array.IndexOf(now.Open, door.Link) >= 0;
                if (open == _open.Contains(door.Link)) continue;
                if (open) _open.Add(door.Link); else _open.Remove(door.Link);
                if (anew) continue;
                // (a way the tide alone shuts has nothing in it that moves)
                var sound = new StorySound { Cause = "door " + door.Link, At = Before(door, now.Ear), Speed = 1, Dull = double.NaN };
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
        private void Sleepers(StoryView now, double dt, List<StorySound> into)
        {
            if (now.Asleep == null) return;
            foreach (double[] man in now.Asleep)
            {
                int id = (int)man[3];
                if (!_breath.TryGetValue(id, out double next)) next = 0.4 * (id % 9);
                next -= dt;
                if (next <= 0)
                {
                    into.Add(new StorySound { Tone = "snore-" + id % 4, Cause = "man " + id, At = new[] { man[0], man[1], man[2] }, Level = SnoreLevel - 3 * (id % 3), Speed = 0.94 + 0.03 * (id % 5), Dull = double.NaN });
                    next = 4.3 + 0.35 * (id % 4) + 0.5 * Unit();
                }
                _breath[id] = next;
            }
        }

        // The man in the iron: heard where he is; and up the shaft, from the room over it, when he is far below.
        private void Hole(StoryView now, double dt, List<StorySound> into)
        {
            _groan -= dt;
            if (now.Bound == null || now.Ear == null || _groan > 0) return;
            _groan = 11 + 9 * Unit();
            double rise = now.Ear[1] - now.Bound[1];
            StoryLink shaft = _level.Links.Find(l => l.OneWay && l.A == now.Area);
            if (shaft != null && rise > 12) into.Add(new StorySound { Set = "voice-male-moan", Cause = "the man below", Far = true, At = new[] { now.Ear[0], now.Ear[1] - 5, now.Ear[2] }, Level = GroanLevel - 8, Speed = 0.86, Dull = 700 });
            else if (Math.Abs(rise) < 8) into.Add(new StorySound { Set = "voice-male-moan", Cause = "the man below", At = now.Bound, Level = GroanLevel, Speed = 0.88, Dull = 1500 });
        }

        // Under the rock it drips, here and there about him.
        private void Water(StoryView now, double dt, List<StorySound> into)
        {
            _drip -= dt;
            if (_drip > 0 || now.Ear == null || !Under(now.Area)) return;
            _drip = 1.2 + 3.6 * Unit();
            double way = Unit() * 2 * Math.PI, off = 2.5 + 6 * Unit();
            into.Add(new StorySound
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
        public StoryAir Air(StoryView now, double height)
        {
            double surf = Math.Max(0, Math.Min(1, now.Surf)), none = double.NegativeInfinity;
            bool shore = _level.HasArea(now.Area) && _level.Area(now.Area).Tier == "shore";
            if (Under(now.Area) && (now.Roofed || !shore)) return new StoryAir { Wind = 24, Rain = none, Roof = none, Surf = 40 + 22 * surf, Dull = 800 };
            if (now.Roofed) return new StoryAir { Wind = 38, Rain = none, Roof = 58, Surf = 34 + 30 * surf, Dull = 2400 };
            return new StoryAir { Wind = 50 + 8 * Math.Max(0, Math.Min(1, height / 55)), Rain = 63, Roof = none, Surf = 44 + 33 * surf, Dull = 20000 };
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
