// A horse hurt (Unity's own: the web's horse was checked to a canter for two seconds, and one wound in seven to the chest was in the heart by a draw).
// Where a point goes: along its own line as deep as its energy takes it, past the horse's organs as they lie in it. What it feels: each hurt adds to its fright, its rider and its schooling hold
// so much of it, past that it bolts, away from where the hurt came. No draw anywhere.
//
// Sources. Wounds: arrows of 45 to 67 m/s went 17 to 60 cm into the soft parts of pigs, by speed and head (Karger 1998). A horse bears a loss of 15% of its blood, is in shock past 30, past
// 40 seldom comes back (AAEP proceedings; Vet. Emerg. Crit. Care 2022). A lung holed by itself is not the end of a large animal: the other serves (bowhunters' accounts; equine cases). Fright:
// at Agincourt horses hurt by arrows, maddened by the pain, ran back through the French van (Monstrelet; the monk of Saint-Denis). No one has measured how much pain a schooled horse bears.
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Mounted
    {
        /// <summary>What a hurt does to a horse's temper. All ESTIMATES (no published figure): the sensitivity of the battles to them is in the commit's report.</summary>
        internal static class Temper
        {
            /// <summary>Joules in the flesh that hurt as one: about a war arrow's; the hurt grows as their root. A blunt blow's, on bone and muscle.</summary>
            public const double Flesh = 80, Blow = 400;

            /// <summary>The most one wound counts, and what one in the bone or the gut adds.</summary>
            public const double Most = 1.5, Deep = 0.5;

            /// <summary>An arrow stopped or turned by its barding: a knock.</summary>
            public const double Knock = 0.15;

            /// <summary>What a horse of war bears by itself, and what a rider of the best skill holds besides; a horse with nobody on it.</summary>
            public const double Bears = 1, Rider = 1.5, Loose = 0.5;

            /// <summary>Fright's fading (s), and the share of what it bears it has come down to when it is in hand again.</summary>
            public const double Fades = 15, InHand = 0.5;

            /// <summary>How near its middle a man may come to a bolting horse's way before it swerves (m): half its breadth, his shoulder, and a hand.</summary>
            public const double Man = 0.8;

            /// <summary>The sidestep of a horse stung (m/s): some third of a second of its hardest sideways push.</summary>
            public const double Shies = 1.2;

            /// <summary>From seeing a thing to pulling up for it (s): the rider's or its own choice, some half a second, and the horse's answer to it.</summary>
            public const double Reacts = 0.8;

            /// <summary>What a chanfron's eye-guards, and terror, leave of how far ahead it makes out what is before it. (By themselves they hardly matter: a half of 210 m is still far off.)</summary>
            public const double Chanfron = 0.7, Terror = 0.5;
        }

        /// <summary>How a point goes into a horse: what each millimetre of its breadth and the shaft behind it take to drive on (N), and the longest it goes (m).</summary>
        internal static class Flesh
        {
            /// <summary>Set so a 30 J arrow goes 25 cm with a narrow head and 60 J goes 40 to 60 cm (inside Karger's 17 to 60).</summary>
            public const double Shaft = 40, PerMetre = 4000, Longest = 0.7;

            /// <summary>J a point must have left at a leg's bone to lame it (an ESTIMATE: it lodges in the bone or cuts the sinew over it).</summary>
            public const double Lames = 25;

            /// <summary>Seconds one lung holed by a 22 mm head takes to bleed it down, by itself (an ESTIMATE), and what a lung is of its breath.</summary>
            public const double LungSeconds = 180, LungShare = 0.35;
        }

        /// <summary>An organ: a rounded rod from A to B, `R` thick, in the horse's own frame (shares of its height at the withers), as HORSE_SHAPE.</summary>
        private readonly struct Organ
        {
            public readonly double Ax, Ay, Az, Bx, By, Bz, R;
            public Organ(double ax, double ay, double az, double bx, double by, double bz, double r) { Ax = ax; Ay = ay; Az = az; Bx = bx; By = by; Bz = bz; R = r; }
        }

        // (The heart, ~4 kg and some 25 cm long, low in the chest between the third and sixth ribs, over the breastbone and behind the elbow; the great vessels over and before it, and along the
        // back's underside; the carotids and jugulars low in the neck, in the groove before its bones; the lungs either side from the first rib to the sixteenth; the gut behind the midriff.
        // Places by the anatomies, Konig and Liebich, read onto HORSE_SHAPE by eye.)
        private static readonly Organ Heart = new Organ(0.22, 0.65, 0.01, 0.26, 0.72, 0, 0.065);
        private static readonly Organ Aorta = new Organ(0.32, 0.76, 0, -0.35, 0.86, 0, 0.018);
        private static readonly Organ NeckVessels = new Organ(0.36, 0.78, 0, 0.6, 1.02, 0, 0.03);
        private static readonly Organ LeftLung = new Organ(0.28, 0.76, 0.09, -0.12, 0.84, 0.09, 0.085);
        private static readonly Organ RightLung = new Organ(0.28, 0.76, -0.09, -0.12, 0.84, -0.09, 0.085);
        private static readonly Organ Gut = new Organ(-0.08, 0.70, 0, -0.38, 0.74, 0, 0.14);

        private static bool Through(Horse horse, in Organ organ, double[] from, double[] to)
        {
            double w = horse.Withers;
            double[] a = HorsePoint(horse, new[] { organ.Ax * w, organ.Ay * w, organ.Az * w }), b = HorsePoint(horse, new[] { organ.Bx * w, organ.By * w, organ.Bz * w });
            Closest meet = Contacts.ClosestBetween(from, to, a, b);
            return V3.Length(V3.Sub(meet.OnFirst, meet.OnSecond)) < organ.R * w;
        }

        /// <summary>
        /// A point's way through a horse from where it went in (`evt.Point`) along `into`, with `joules` behind it and `width` m across: what it opens on the way. True where it hurt it deep, in
        /// the gut or a bone.
        /// </summary>
        private static bool Wound(World world, Horse horse, Capsule capsule, double joules, double width, double[] into, SimEvent evt)
        {
            if (evt.Point == null || into == null || !(joules > 1)) return false;
            Tables t = world.Tables;
            double drag = Flesh.Shaft + Flesh.PerMetre * width;
            double deep = Js.Min(Flesh.Longest, joules / drag);
            double[] from = evt.Point, to = V3.Add(from, V3.Scale(into, deep));
            if (capsule.Part == "legs")
            {
                if (horse.Lame == true || joules < Flesh.Lames || !horse.Legs.TryGetValue(capsule.Key, out HorseLeg leg)) return false;
                double bone = 0.02 * horse.Withers;
                bool hit = false;
                for (int k = 0; k < 2 && !hit; k++)
                {
                    Closest meet = Contacts.ClosestBetween(from, to, k == 0 ? leg.Root : leg.Knee, k == 0 ? leg.Knee : leg.Hoof);
                    hit = V3.Length(V3.Sub(meet.OnFirst, meet.OnSecond)) < bone + width / 2 && joules - drag * V3.Length(V3.Sub(meet.OnFirst, from)) > Flesh.Lames;
                }
                if (!hit) return false;
                horse.Lame = true;
                evt.Effects.Add("lamed in a leg");
                return true;
            }
            if (capsule.Part == "head") return false;
            double left = CollapseShare(t) - horse.BloodLost, heart = t.Config.World.Mount.Horse.HeartSeconds;
            if (Through(horse, Heart, from, to))
            {
                horse.Bleed += Weapons.BleedToLose(t, left, heart);
                evt.Effects.Add("through the heart");
            }
            else if (Through(horse, Aorta, from, to) || Through(horse, NeckVessels, from, to))
            {
                horse.Bleed += Weapons.BleedToLose(t, left, heart);
                evt.Effects.Add("a great vessel opened");
            }
            int lungs = (Through(horse, LeftLung, from, to) ? 1 : 0) + (Through(horse, RightLung, from, to) ? 1 : 0);
            if (lungs > 0)
            {
                horse.Lungs = Js.Min(2, Js.Max(horse.Lungs ?? 0, lungs));
                horse.Bleed += lungs * Weapons.BleedToLose(t, left, Flesh.LungSeconds * 0.022 / Js.Max(0.005, width));
                evt.Effects.Add(lungs > 1 ? "through both lungs" : "through a lung");
            }
            bool gut = Through(horse, Gut, from, to);
            if (gut) evt.Effects.Add("into the gut");
            return gut;
        }

        /// <summary>What a horse bears before it bolts: its own schooling, and its rider's hand on it.</summary>
        public static double Bearing(World world, Horse horse)
        {
            Fighter rider = horse.Rider == null ? null : FighterAt(world, horse.Rider.Value);
            return rider?.Mount == horse && rider.State == "up" ? Temper.Bears + Temper.Rider * (rider.Body.Skill ?? 0.5) : Temper.Loose;
        }

        /// <summary>Whether it has bolted, or nobody is on it and it is running.</summary>
        public static bool Bolting(World world, Horse horse) => horse.Fright > 0 && world.Time <= (horse.BoltUntil ?? -1);

        /// <summary>A hurt felt (`pain`, 1 a war arrow's), come along (dx, dz): it shies from it, and past what it bears it bolts the way the hurt went, till its fright is down again.</summary>
        internal static void Hurt(World world, Horse horse, double pain, double dx, double dz)
        {
            if (!(pain > 0) || horse.State != "up" || SpecMachine(horse)) return;
            horse.Fright = (horse.Fright ?? 0) + pain;
            double size = JsMath.Hypot(dx, dz);
            if (size > 1e-6) horse.FledFrom = JsMath.Atan2(-dz / size, dx / size);
            double bears = Bearing(world, horse);
            bool was = Bolting(world, horse);
            if (horse.Fright > bears)
            {
                horse.BoltUntil = world.Time + Temper.Fades * JsMath.Log(horse.Fright.Value / (Temper.InHand * bears));
                if (!was) world.Events.Add(new SimEvent { Time = world.Time, Kind = "horseBolts", Horse = horse.Id, Rider = horse.Rider, Effects = new System.Collections.Generic.List<string> { "maddened by its wounds" } });
            }
            if (AirPhase(horse) != null) return;
            // The start aside, away from it, as the seat feels it: across its own line; a hurt from straight ahead or behind, to the side it leans.
            double[] left = LeftOf(horse.Yaw);
            double side = size > 1e-6 ? (dx * left[0] + dz * left[2]) / size : 0;
            double way = Math.Abs(side) > 0.1 ? Js.Sign(side) : (horse.Bank ?? 0) > 0 ? 1 : -1;
            Jolt(world, horse, V3.Scale(left, way * Temper.Shies * Js.Min(1, pain)), own: true);
        }

        /// <summary>
        /// How far ahead it makes out what stands before it (m): FIELDWORKS.horse.look, less through a chanfron's eye-guards or in terror; and not past a horse close before it on its own way.
        /// </summary>
        public static double HorseSees(World world, Horse horse)
        {
            double look = FieldWorksSpec.Horses.Look, pace = Math.Abs(horse.Speed);
            BardingKit bard = JsObj.At(world.Tables.Horses.Barding, horse.Barding);
            if (bard != null && bard.Parts.TryGetValue("head", out BardingPart head) && head.Cut > 0 && !SpecMachine(horse)) look *= Temper.Chanfron;
            if (Bolting(world, horse)) look *= Temper.Terror;
            double cos = JsMath.Cos(horse.Yaw), sin = -JsMath.Sin(horse.Yaw);
            for (int i = 0; i < world.Horses.Count; i++)
            {
                Horse other = world.Horses[i];
                if (ReferenceEquals(other, horse) || other.State != "up") continue;
                double dx = other.At[0] - horse.At[0], dz = other.At[1] - horse.At[1];
                double ahead = dx * cos + dz * sin;
                if (ahead <= 0 || ahead > look + horse.Withers || Math.Abs(dx * sin - dz * cos) > 0.3 * (horse.Withers + other.Withers)) continue;
                look = Js.Min(look, Js.Max(0, ahead - FieldWorksSpec.Horses.Front * horse.Withers));
            }
            // (What comes into its sight is acted on a moment later, and it has gone on meanwhile.)
            return Js.Max(0, look - pace * Temper.Reacts);
        }
    }
}
