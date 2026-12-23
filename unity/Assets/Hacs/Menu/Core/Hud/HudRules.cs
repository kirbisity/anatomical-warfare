using System;

namespace Hacs.Menu
{
    /// <summary>Which of the marks over the men are shown (the web shows every one; in a battle they pile up over the fight), and how strongly.</summary>
    public static class MarkRules
    {
        /// <summary>In a battle a man no one is watching is marked only this near the eye (m), fading over the last part of it, and at most so many at once.</summary>
        public const float Near = 14f, FadeFrom = 8f;
        public const int Most = 3;

        /// <summary>
        /// A mark's strength, 0 (not shown) to 1. A duel shows every one; a battle those of the man played, the man he is on and a general, and of the rest the near ones worth a word:
        /// never one for a man merely knocked, disarmed or reeling. <paramref name="others"/>: how many of the rest are shown already.
        /// </summary>
        public static float Strength(string kind, bool battle, bool mine, bool target, bool general, float distance, int others)
        {
            if (!battle || mine || target) return 1f;
            if (general) return kind == "killed" || kind == "knockout" || kind == "bledOut" || kind == "severed" || kind == "panic" || kind == "knockdown" ? 1f : 0f;
            if (others >= Most || distance >= Near) return 0f;
            if (kind != "killed" && kind != "bledOut" && kind != "severed" && kind != "panic") return 0f;
            return 0.85f * Math.Min(1f, (Near - distance) / (Near - FadeFrom));
        }
    }

    /// <summary>An arm's mood from its fear (0..1: a man breaks near 0.86) and its broken: the unit card's word.</summary>
    public static class Mood
    {
        public static string Key(double fear, int broken, int men)
        {
            if (men <= 0) return "mood.gone";
            double gone = (double)broken / men;
            if (gone >= 0.25 || fear >= 0.6) return "mood.breaking";
            if (gone >= 0.08 || fear >= 0.35) return "mood.wavering";
            return "mood.steady";
        }
    }

    /// <summary>What the body figure says in one line: the worst part and what it costs him.</summary>
    public static class BodyWords
    {
        /// <summary>The parts in the sim's order (BodyReading.Names).</summary>
        public static readonly string[] Parts = { "head", "trunk", "lArm", "rArm", "lLeg", "rLeg" };

        /// <summary>Under this health a part is worth a word; under <see cref="Bad"/> it is bad.</summary>
        public const double Worth = 0.8, Bad = 0.45;

        /// <summary>The words' key for the worst part ("body.lArm.bad"), or null while nothing is worth saying.</summary>
        public static string Key(double[] health, bool[] broken, bool[] severed)
        {
            int worst = -1;
            double least = Worth;
            for (int i = 0; i < Parts.Length; i++)
            {
                if (severed[i]) return "severed";
                if (broken[i] && (worst < 0 || !broken[worst])) { worst = i; least = -1; }
                else if (health[i] < least) { worst = i; least = health[i]; }
            }
            if (worst < 0) return null;
            return broken[worst] ? "broken" : least < Bad ? "bad" : "hurt";
        }

        /// <summary>The worst part's index by the same reading, or -1.</summary>
        public static int Worst(double[] health, bool[] broken, bool[] severed)
        {
            int worst = -1;
            double least = Worth;
            for (int i = 0; i < Parts.Length; i++)
            {
                if (severed[i]) return i;
                if (broken[i] && (worst < 0 || !broken[worst])) { worst = i; least = -1; }
                else if (health[i] < least) { worst = i; least = health[i]; }
            }
            return worst;
        }

        /// <summary>The line: "Right arm broken: slower blows". Null while he is sound.</summary>
        public static string Line(Lang lang, double[] health, bool[] broken, bool[] severed)
        {
            int worst = Worst(health, broken, severed);
            if (worst < 0) return null;
            string how = Key(health, broken, severed);
            string line = HudWords.Of(lang, "body.is").Replace("{part}", HudWords.Of(lang, "body." + Parts[worst])).Replace("{how}", HudWords.Of(lang, "body." + how));
            string cost = worst == 2 || worst == 3 ? "body.cost.arm" : worst >= 4 ? "body.cost.leg" : null;
            return how == "hurt" || cost == null ? line : line + HudWords.Of(lang, "body.and") + HudWords.Of(lang, cost);
        }

        /// <summary>A part's colour from its health: sound, bruised, hurt, bad, gone (0..4).</summary>
        public static int Step(double health, bool broken, bool severed) => severed ? 4 : broken || health < Bad ? 3 : health < 0.65 ? 2 : health < 0.88 ? 1 : 0;
    }
}
