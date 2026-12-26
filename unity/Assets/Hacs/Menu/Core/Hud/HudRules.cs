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

    /// <summary>
    /// What wears a man and his horse down, in as few words as say it, and nothing while all is well (null). Shares 0..1: the blood lost of what fells him, the blows to his head of
    /// what knocks him out, the horse's harm (1: down) and its wind spent. His own state comes first, the horse's after it.
    /// </summary>
    public static class WearWords
    {
        public static string Blood(double lost) => lost >= 0.7 ? "wear.blood3" : lost >= 0.4 ? "wear.blood2" : lost >= 0.15 ? "wear.blood1" : null;
        public static string Head(double shaken) => shaken >= 0.75 ? "wear.head3" : shaken >= 0.45 ? "wear.head2" : shaken >= 0.2 ? "wear.head1" : null;

        /// <summary>The horse's harm in a word's key: down, lame, bleeding fast, hurt.</summary>
        public static string Horse(double harm, bool bleeding, bool lame, bool down) =>
            down ? "wear.horseDown" : lame ? "wear.horseLame" : bleeding ? "wear.horseBleeding" : harm >= 0.25 ? "wear.horseHurt" : null;

        public static string Wind(double spent, bool down) => down ? null : spent >= 0.8 ? "wear.horseSpent" : spent >= 0.5 ? "wear.horseTired" : null;

        /// <summary>True where it may be the end of him or of the ride: said in the warning colour's stronger one.</summary>
        public static bool Bad(string key) => key == "wear.blood3" || key == "wear.head3" || key == "wear.horseDown";

        /// <summary>Two states on one line, either of them null; null for neither.</summary>
        public static string Line(Lang lang, string one, string two)
        {
            if (one == null && two == null) return null;
            if (one == null || two == null) return HudWords.Of(lang, one ?? two);
            return HudWords.Of(lang, one) + " \u00b7 " + HudWords.Of(lang, two);
        }
    }

    /// <summary>The mark over a general: small, gone near the eye (the man himself is seen there) and whole from a little way off.</summary>
    public static class GeneralMarkRules
    {
        /// <summary>Metres over his head; its size on the screen (panel px); it fades in between these distances from the eye (m).</summary>
        public const float Lift = 0.5f, Size = 24f, None = 5f, Whole = 10f;
        public static float Strength(float distance) => distance <= None ? 0f : distance >= Whole ? 0.9f : 0.9f * (distance - None) / (Whole - None);
    }

    /// <summary>What brought a side's men down, the greatest part first: "The French: 26 by arrows and shot, 5 hand to hand." Null where nobody's fall is known.</summary>
    public static class FelledWords
    {
        public static string Line(Lang lang, string side, SideNumbers n)
        {
            var parts = new System.Collections.Generic.List<(int Count, string Key)> { (n.ToShot, "felled.shot"), (n.ToGuns, "felled.guns"), (n.ToHorse, "felled.horse"), (n.ToHand, "felled.hand"), (n.ToSmothered, "felled.smothered") };
            parts.RemoveAll(p => p.Count <= 0);
            if (parts.Count == 0) return null;
            parts.Sort((a, b) => b.Count.CompareTo(a.Count));
            if (n.ToOther > 0) parts.Add((n.ToOther, "felled.other"));
            var said = new System.Collections.Generic.List<string>();
            foreach ((int count, string key) in parts) said.Add(HudWords.Of(lang, key).Replace("{n}", count.ToString()));
            return lang == Lang.Zh ? side + "：" + string.Join("，", said) + "。" : side + ": " + string.Join(", ", said) + ".";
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
        /// <summary>The parts in the sim's order.</summary>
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
