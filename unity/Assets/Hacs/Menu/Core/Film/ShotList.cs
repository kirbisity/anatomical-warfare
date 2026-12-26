using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hacs.Menu
{
    /// <summary>A camera's place at a moment of a shot: where it stands (its own numbers, by <see cref="Shot.Turned"/>), what it looks at, its lens.</summary>
    public struct ShotKey
    {
        public double T;
        /// <summary>Across, up, ahead in the shot's frame (m); or, <see cref="Shot.Turned"/>: degrees round from ahead, metres away, metres up.</summary>
        public double A, B, C;
        /// <summary>What it looks at, across, up and ahead in the same frame (m).</summary>
        public double AimX, AimY, AimZ;
        public double Fov;
    }

    /// <summary>One shot of a list: the fight, the moment, and the camera's way through it.</summary>
    public sealed class Shot
    {
        public string Name;
        /// <summary>A battle card's key ("tumu"); null: a duel.</summary>
        public string Level;
        /// <summary>A duel's two men, roster keys as Deadliest Warrior's cards have them, and the place.</summary>
        public string Red, Blue, Place;
        /// <summary>The weather and hour asked for, or null: the place's own.</summary>
        public string Weather, Hour;
        /// <summary>A custom battle's own file beside the list, the side of it that stands still, and the order red's general gives with its key ("advance") at a moment of the fight (s).</summary>
        public string Battle, Still, Order;
        /// <summary>Whose men stand on a ground pictured for its card ("ming japanese": the red's people, then the blue's), or null: as the level has them. (PlayerProof.Cards)</summary>
        public string Sides;
        public double OrderAt;
        public int Seed = 1;
        /// <summary>Seconds into the fight it begins at, how long it lasts (of film), and how much of the fight before it is run through, so that cloth, dust and snow are under way.</summary>
        public double Start, Length = 4, Before = 1.5;
        /// <summary>The frame the camera's numbers are in: world; with (a man's place, the world's axes); man (his place, his front as the shot begins); facing (his front as he turns); pair (between
        /// the two men, ahead from red to blue as the shot begins); both (between them and going round slowly with them, PairFollow; farther back as they part).</summary>
        public string Frame = "world";
        /// <summary>Which man, for the frames man and facing: "first red", "first blue", "near 3 -4", "number 12".</summary>
        public string Man;
        /// <summary>The keys' first three numbers are a turn, a distance and a height, not a place.</summary>
        public bool Turned;
        /// <summary>Even speed from key to key, not eased.</summary>
        public bool Even;
        public double Fov = 40;
        /// <summary>The fight's speed over the shot: (moment, speed) in order.</summary>
        public readonly List<(double T, double Speed)> Speeds = new List<(double, double)>();
        public readonly List<ShotKey> Keys = new List<ShotKey>();

        /// <summary>The fight's speed at a moment (1 where none is given), eased from one to the next, within what the viewer plays at.</summary>
        public double SpeedAt(double t)
        {
            if (Speeds.Count == 0) return 1;
            if (t <= Speeds[0].T) return Clamp(Speeds[0].Speed);
            for (int i = 1; i < Speeds.Count; i++)
            {
                if (t > Speeds[i].T) continue;
                double span = Speeds[i].T - Speeds[i - 1].T, u = span > 0 ? (t - Speeds[i - 1].T) / span : 1;
                return Clamp(Speeds[i - 1].Speed + (Speeds[i].Speed - Speeds[i - 1].Speed) * Smooth(u));
            }
            return Clamp(Speeds[Speeds.Count - 1].Speed);
        }

        private static double Clamp(double speed) => Math.Max(0.25, Math.Min(4, speed));

        public static double Smooth(double u) => u <= 0 ? 0 : u >= 1 ? 1 : u * u * (3 - 2 * u);

        /// <summary>The fight's own time at a moment of the shot: from <see cref="Start"/> on, by the speeds.</summary>
        public double FightAt(double t)
        {
            if (t <= 0 || Speeds.Count < 2) return Start + t * SpeedAt(0);
            const double step = 1.0 / 240;
            double at = Start, u = 0;
            while (u + step < t) { at += SpeedAt(u + step / 2) * step; u += step; }
            return at + SpeedAt((u + t) / 2) * (t - u);
        }

        /// <summary>The shot as the file has it (what the replay camera keeps, and reads again).</summary>
        public string Text()
        {
            var inv = CultureInfo.InvariantCulture;
            string N(double v) => Math.Round(v, 4).ToString("0.####", inv);
            var o = new System.Text.StringBuilder("shot ").Append(Name).Append('\n');
            void Line(string word, string rest) { if (!string.IsNullOrEmpty(rest)) o.Append("  ").Append(word).Append(' ').Append(rest).Append('\n'); }
            Line("level", Level);
            if (Red != null) Line("duel", Red + " " + Blue + " " + Place);
            Line("battle", Battle);
            Line("still", Still);
            Line("sides", Sides);
            if (Order != null) Line("order", Order + " " + N(OrderAt));
            Line("weather", Weather);
            Line("hour", Hour);
            Line("seed", Seed.ToString(inv));
            Line("start", N(Start));
            Line("length", N(Length));
            Line("man", Man);
            Line("frame", Frame);
            if (Speeds.Count > 0) Line("speed", string.Join(", ", Speeds.ConvertAll(s => N(s.T) + " " + N(s.Speed))));
            Line("fov", N(Fov));
            if (Even) o.Append("  even\n");
            foreach (ShotKey k in Keys)
                Line("key", N(k.T) + (Turned ? " turn " : " eye ") + N(k.A) + " " + N(k.B) + " " + N(k.C) + " aim " + N(k.AimX) + " " + N(k.AimY) + " " + N(k.AimZ) + " fov " + N(k.Fov));
            return o.ToString();
        }

        /// <summary>The camera at a moment: through every key, with no corner at one, starting and stopping softly unless <see cref="Even"/>.</summary>
        public ShotKey At(double t)
        {
            int last = Keys.Count - 1;
            if (last < 0) return new ShotKey { A = 0, B = 2, C = -6, AimY = 1, Fov = Fov };
            double first = Keys[0].T, end = Keys[last].T;
            if (last == 0 || t <= first) return Keys[0];
            if (t >= end) return Keys[last];
            // (the whole way eased once: it leaves and comes to rest softly, and keeps its pace through the keys between)
            if (!Even) t = first + (end - first) * Soft((t - first) / (end - first));
            int i = 0;
            while (i < last - 1 && t > Keys[i + 1].T) i++;
            ShotKey a = Keys[Math.Max(0, i - 1)], b = Keys[i], c = Keys[i + 1], d = Keys[Math.Min(last, i + 2)];
            double Way(Func<ShotKey, double> of) => Hermite(a.T, of(a), b.T, of(b), c.T, of(c), d.T, of(d), t);
            return new ShotKey
            {
                T = t, A = Way(k => k.A), B = Way(k => k.B), C = Way(k => k.C),
                AimX = Way(k => k.AimX), AimY = Way(k => k.AimY), AimZ = Way(k => k.AimZ), Fov = Way(k => k.Fov),
            };
        }

        // A soft start and stop over a sixth of the way each, an even pace between.
        private static double Soft(double u)
        {
            const double e = 1.0 / 6, top = 1 / (1 - e);
            if (u < e) return top * u * u / (2 * e);
            if (u > 1 - e) return 1 - top * (1 - u) * (1 - u) / (2 * e);
            return top * (u - e / 2);
        }

        // A cubic from b to c whose slopes are those of the lines past them (Catmull-Rom over uneven times).
        private static double Hermite(double ta, double a, double tb, double b, double tc, double c, double td, double d, double t)
        {
            double span = tc - tb;
            if (span <= 0) return c;
            double inSlope = tc > ta ? (c - a) / (tc - ta) : 0, outSlope = td > tb ? (d - b) / (td - tb) : 0;
            double u = (t - tb) / span, u2 = u * u, u3 = u2 * u;
            return (2 * u3 - 3 * u2 + 1) * b + (u3 - 2 * u2 + u) * span * inSlope + (3 * u2 - 2 * u3) * c + (u3 - u2) * span * outSlope;
        }

        /// <summary>The frames it makes at <paramref name="fps"/>.</summary>
        public int Frames(int fps) => Math.Max(1, (int)Math.Round(Length * fps));

        /// <summary>What makes two shots the same fight up to a moment (they may then be taken in one run of it).</summary>
        public string Fight => Battle + "|" + Still + "|" + Order + OrderAt.ToString(CultureInfo.InvariantCulture) + "|" + Level + "|" + Red + "|" + Blue + "|" + Place + "|" + Weather + "|" + Hour + "|" + Seed.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A list of shots in a small text file, a line a thing: what photo mode's replay camera keeps of the player's own (BattleHud.Replay), and what the film recorder plays by it
    /// (PlayerProof.Film):
    /// <code>
    /// fps 60
    /// size 1920x1080
    /// shot tumu-riders
    ///   level tumu
    ///   seed 1
    ///   start 24
    ///   length 4
    ///   man first blue
    ///   speed 0 1, 1.5 0.3, 3 1
    ///   fov 35
    ///   key 0 turn 60 5 1.2 aim 0 1.4 0
    ///   key 4 turn 120 4 0.8 aim 0 1.4 0 fov 28
    /// </code>
    /// A mistake is said with its line's number.
    /// </summary>
    public sealed class ShotList
    {
        public int Fps = 60, Width = 1920, Height = 1080;
        public readonly List<Shot> Shots = new List<Shot>();

        private static readonly HashSet<string> Frames = new HashSet<string> { "world", "with", "pair", "both", "man", "facing" };
        private static readonly HashSet<string> Men = new HashSet<string> { "first", "near", "number" };

        public static ShotList Parse(string text)
        {
            var list = new ShotList();
            Shot shot = null;
            string[] lines = (text ?? "").Replace("\r", "").Split('\n');
            for (int n = 0; n < lines.Length; n++)
            {
                string line = lines[n];
                int hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash);
                string[] w = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length == 0) continue;
                try
                {
                    if (w[0] == "shot")
                    {
                        shot = new Shot { Name = Word(w, 1) };
                        foreach (Shot other in list.Shots) if (other.Name == shot.Name) throw new FormatException("two shots are named '" + shot.Name + "'");
                        foreach (char c in shot.Name) if (!char.IsLetterOrDigit(c) && c != '-' && c != '_') throw new FormatException("a shot's name is letters, digits, - and _ (it is a folder's)");
                        list.Shots.Add(shot);
                    }
                    else if (w[0] == "fps") { list.Fps = (int)Number(w, 1); if (list.Fps < 1 || list.Fps > 240) throw new FormatException("fps is 1 to 240"); }
                    else if (w[0] == "size")
                    {
                        string[] two = Word(w, 1).Split('x');
                        if (two.Length != 2 || !int.TryParse(two[0], out list.Width) || !int.TryParse(two[1], out list.Height) || list.Width < 16 || list.Height < 16) throw new FormatException("a size is 1920x1080");
                    }
                    else if (shot == null) throw new FormatException("'" + w[0] + "' before the first shot");
                    else Read(shot, w, line);
                }
                catch (FormatException e) { throw new FormatException("line " + (n + 1).ToString(CultureInfo.InvariantCulture) + ": " + e.Message); }
            }
            foreach (Shot each in list.Shots) Check(each);
            return list;
        }

        private static void Read(Shot s, string[] w, string line)
        {
            switch (w[0])
            {
                case "level": s.Level = Word(w, 1); break;
                case "duel": s.Red = Word(w, 1); s.Blue = Word(w, 2); s.Place = Word(w, 3); break;
                case "battle": s.Battle = Word(w, 1); break;
                case "still": s.Still = Side(w, 1); break;
                case "sides": s.Sides = Word(w, 1) + " " + Word(w, 2); break;
                case "order":
                    if (Word(w, 1) != "advance" && w[1] != "hold" && w[1] != "charge" && w[1] != "fallback") throw new FormatException("an order is advance, hold, charge or fallback, not '" + w[1] + "'");
                    s.Order = w[1];
                    s.OrderAt = w.Length > 2 ? Number(w, 2) : 0.5;
                    break;
                case "weather": s.Weather = Word(w, 1); break;
                case "hour": s.Hour = Word(w, 1); break;
                case "seed": s.Seed = (int)Number(w, 1); break;
                case "start": s.Start = Number(w, 1); break;
                case "length": s.Length = Number(w, 1); if (!(s.Length > 0) || s.Length > 600) throw new FormatException("a length is over 0 and at most 600 seconds"); break;
                case "before": s.Before = Math.Max(0, Number(w, 1)); break;
                case "fov": s.Fov = Lens(Number(w, 1)); break;
                case "even": s.Even = true; break;
                case "frame":
                    s.Frame = Word(w, 1);
                    if (!Frames.Contains(s.Frame)) throw new FormatException("a frame is world, with, pair, both, man or facing, not '" + s.Frame + "'");
                    break;
                case "man":
                    if (!Men.Contains(Word(w, 1))) throw new FormatException("a man is first, near or number, not '" + w[1] + "'");
                    if (w[1] == "near") { Number(w, 2); Number(w, 3); }
                    else if (w[1] == "number") Number(w, 2);
                    else Side(w, 2);
                    s.Man = string.Join(" ", w, 1, w.Length - 1);
                    if (s.Frame == "world") s.Frame = "man";
                    break;
                case "speed":
                {
                    s.Speeds.Clear();
                    string rest = line.Trim().Substring(5);
                    if (w.Length == 2) { s.Speeds.Add((0, Number(w, 1))); break; }
                    double last = -1;
                    foreach (string each in rest.Split(','))
                    {
                        string[] two = each.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (two.Length != 2) throw new FormatException("speeds are pairs of a moment and a speed: 0 1, 1.5 0.3");
                        double t = Number(two, 0);
                        if (t <= last) throw new FormatException("a speed's moment comes after the one before");
                        s.Speeds.Add((last = t, Number(two, 1)));
                    }
                    break;
                }
                case "key": Key(s, w); break;
                default: throw new FormatException("no such word in a shot: '" + w[0] + "'");
            }
        }

        // key T (eye X Y Z | turn DEGREES AWAY UP) aim X Y Z [fov F]
        private static void Key(Shot s, string[] w)
        {
            var k = new ShotKey { T = Number(w, 1), Fov = s.Fov };
            string how = Word(w, 2);
            if (how != "eye" && how != "turn") throw new FormatException("a key is 'key T eye X Y Z aim X Y Z' or 'key T turn DEGREES AWAY UP aim X Y Z'");
            bool turned = how == "turn";
            if (s.Keys.Count > 0 && turned != s.Turned) throw new FormatException("a shot's keys are all 'eye' or all 'turn'");
            s.Turned = turned;
            k.A = Number(w, 3); k.B = Number(w, 4); k.C = Number(w, 5);
            if (Word(w, 6) != "aim") throw new FormatException("a key's 'aim X Y Z' is missing");
            k.AimX = Number(w, 7); k.AimY = Number(w, 8); k.AimZ = Number(w, 9);
            if (w.Length > 10)
            {
                if (w[10] != "fov") throw new FormatException("after the aim only 'fov F'");
                k.Fov = Lens(Number(w, 11));
            }
            if (s.Keys.Count > 0 && k.T <= s.Keys[s.Keys.Count - 1].T) throw new FormatException("a key's moment comes after the one before");
            s.Keys.Add(k);
        }

        private static void Check(Shot s)
        {
            if (s.Level == null && s.Red == null && s.Battle == null) throw new FormatException("shot " + s.Name + ": it needs a 'level', a 'duel' or a 'battle'");
            if (s.Order != null && s.Battle == null) throw new FormatException("shot " + s.Name + ": an order is a battle's");
            if ((s.Level != null ? 1 : 0) + (s.Red != null ? 1 : 0) + (s.Battle != null ? 1 : 0) > 1) throw new FormatException("shot " + s.Name + ": a level or a duel, not both");
            if (s.Keys.Count == 0) throw new FormatException("shot " + s.Name + ": it has no key");
            if ((s.Frame == "man" || s.Frame == "facing" || s.Frame == "with") && s.Man == null) throw new FormatException("shot " + s.Name + ": its frame is a man's, and no 'man' is named");
        }

        private static string Word(string[] w, int at) => at < w.Length ? w[at] : throw new FormatException("'" + w[0] + "' wants more after it");

        private static string Side(string[] w, int at)
        {
            string side = Word(w, at);
            return side == "red" || side == "blue" ? side : throw new FormatException("a side is red or blue, not '" + side + "'");
        }

        private static double Lens(double fov) => fov >= 5 && fov <= 100 ? fov : throw new FormatException("a fov is 5 to 100 degrees");

        private static double Number(string[] w, int at)
        {
            string text = Word(w, at);
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && !double.IsNaN(v) && !double.IsInfinity(v) ? v : throw new FormatException("'" + text + "' is no number");
        }
    }
}
