using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>
    /// A battle's course as it was read: each side's men still fit, a sample a second, and the moments that turned it. The end screen draws it and says why the battle ended so,
    /// from these figures only: where they do not say, it says less.
    /// </summary>
    public sealed class BattleChronicle
    {
        public struct Sample { public double Time; public int Left, Right; }

        /// <summary>A turning point: when, whose (0 left, 1 right) and what ("general", "broke", "half").</summary>
        public struct Moment { public double Time; public int Side; public string Kind; }

        /// <summary>Seconds between samples; past <see cref="Most"/> of them every other one is let go.</summary>
        public const double Every = 1;
        public const int Most = 600;
        /// <summary>A general's fall is named beside a break that followed it within this long (s).</summary>
        public const double Follows = 90;

        /// <summary>Under this share of its men still fighting a side is a remnant (battleend.js BATTLE_END.remnant); above it, beaten all the same, it was spent.</summary>
        public const double Remnant = 0.15;

        private readonly List<Sample> _samples = new List<Sample>();
        private readonly List<Moment> _moments = new List<Moment>();
        private readonly bool[] _broke = new bool[2], _half = new bool[2], _general = new bool[2];
        private double _step = Every;

        public IReadOnlyList<Sample> Samples => _samples;
        public IReadOnlyList<Moment> Moments => _moments;
        public SideNumbers Left { get; private set; }
        public SideNumbers Right { get; private set; }

        public void Clear()
        {
            _samples.Clear();
            _moments.Clear();
            _step = Every;
            for (int i = 0; i < 2; i++) _broke[i] = _half[i] = _general[i] = false;
        }

        public void Read(double time, SideNumbers left, SideNumbers right)
        {
            if (_samples.Count > 0 && time < _samples[_samples.Count - 1].Time) Clear();
            Left = left;
            Right = right;
            Turn(time, 0, left);
            Turn(time, 1, right);
            if (_samples.Count > 0 && time - _samples[_samples.Count - 1].Time < _step) return;
            _samples.Add(new Sample { Time = time, Left = left.Fit, Right = right.Fit });
            if (_samples.Count <= Most) return;
            for (int i = _samples.Count - 2; i > 0; i -= 2) _samples.RemoveAt(i);
            _step *= 2;
        }

        private void Turn(double time, int side, SideNumbers now)
        {
            if (!_general[side] && now.HasGeneralFallen) { _general[side] = true; _moments.Add(new Moment { Time = now.GeneralFell, Side = side, Kind = "general" }); }
            // (battletally.js howBeaten: half or more of it broke)
            if (!_broke[side] && now.Start > 1 && now.Broke * 2 >= now.Start) { _broke[side] = true; _moments.Add(new Moment { Time = time, Side = side, Kind = "broke" }); }
            if (!_half[side] && now.Start > 1 && now.Fit * 2 <= now.Start) { _half[side] = true; _moments.Add(new Moment { Time = time, Side = side, Kind = "half" }); }
        }

        /// <summary>When the moment of a kind came to a side, or NaN.</summary>
        public double At(int side, string kind)
        {
            foreach (Moment m in _moments) if (m.Side == side && m.Kind == kind) return m.Time;
            return double.NaN;
        }

        /// <summary>
        /// Why it ended so, in a sentence or two. <paramref name="winner"/>: 0 left, 1 right, -1 nobody; <paramref name="how"/>: the verdict's word ("time", "collapsed", ...); <paramref name="ground"/>: the winner had ground to hold.
        /// </summary>
        public string Why(Lang lang, string left, string right, int winner, string how, bool ground = false)
        {
            // (An ending by the clock, a standstill or a breach held is no rout, whatever came before it: said as the simulation names it, BattleEnd.cs, and nobody is said to be beaten down.)
            if (how == "time" || how == "standstill") return HudWords.Of(lang, "why." + how) + More(lang, left, right, winner, ground, how == "standstill");
            if (winner < 0) return HudWords.Of(lang, "why.draw");
            int loser = 1 - winner;
            SideNumbers beaten = loser == 0 ? Left : Right;
            string name = loser == 0 ? left : right;
            double broke = At(loser, "broke"), fell = At(loser, "general");
            string said;
            if (how == "held") said = HudWords.Of(lang, "why.held");
            else if (!double.IsNaN(broke) && (how == "collapsed" || how == "last"))
            {
                double after = broke - fell;
                if (!double.IsNaN(fell) && after >= 0 && after <= Follows)
                    said = Say(lang, "why.brokeAfter", name).Replace("{general}", beaten.General).Replace("{after}", HudNames.Count((int)System.Math.Round(after), lang));
                else said = Say(lang, "why.broke", name);
                said = said.Replace("{time}", HudNames.Clock(broke));
            }
            // (an ending this card does not know: only the count)
            else if (how != "collapsed" && how != "last") said = Say(lang, "why.plain", name).Replace("{lost}", HudNames.Count(beaten.Lost, lang)).Replace("{men}", HudNames.Count(beaten.Start, lang));
            else if (beaten.Fit == 0 && beaten.Dead == beaten.Start) said = Say(lang, "why.cutLast", name);
            // (beaten with a good part of it still on its feet and its line unbroken: its strength was gone, battleend.js `spent`; "cut down" beside seventeen men standing said nothing)
            else if (how == "collapsed" && beaten.Fit >= Remnant * beaten.Start)
                said = Say(lang, beaten.Hurt > 0 ? "why.spentHurt" : "why.spent", name).Replace("{lost}", HudNames.Count(beaten.Lost, lang)).Replace("{men}", HudNames.Count(beaten.Start, lang))
                    .Replace("{hurt}", HudNames.Count(beaten.Hurt, lang));
            else if (beaten.Dead * 2 >= beaten.Lost && beaten.Dead > 0) said = Say(lang, "why.cut", name);
            else said = Say(lang, "why.plain", name).Replace("{lost}", HudNames.Count(beaten.Lost, lang)).Replace("{men}", HudNames.Count(beaten.Start, lang));
            string rest = beaten.Fled > 0 && beaten.Dead > 0 ? "why.rest" : beaten.Dead > 0 ? "why.restDead" : beaten.Fled > 0 ? "why.restFled" : null;
            if (rest == null) return said;
            string tail = HudWords.Of(lang, rest).Replace("{dead}", HudNames.Count(beaten.Dead, lang)).Replace("{fled}", HudNames.Count(beaten.Fled, lang)).Replace("{men}", HudNames.Count(beaten.Start, lang));
            return said + (lang == Lang.Zh ? "" : " ") + HudNames.Capital(tail);
        }

        // (who holds the field then is the side with more men still in the fight: said with the two figures, and only where they bear it out)
        private string More(Lang lang, string left, string right, int winner, bool ground, bool stood)
        {
            if (winner < 0) return "";
            int own = winner == 0 ? Left.Fit : Right.Fit, against = winner == 0 ? Right.Fit : Left.Fit;
            string gap = lang == Lang.Zh ? "" : " ", side = winner == 0 ? left : right;
            // (BattleEnd.cs: a side with ground to hold has a standstill whatever the count, and the clock's end where neither has a quarter more)
            if (ground && (stood || own * 4 < against * 5)) return gap + Say(lang, "why.ground", side);
            return own <= against ? "" : gap + Say(lang, "why.more", side).Replace("{a}", own.ToString()).Replace("{b}", against.ToString());
        }

        private static string Say(Lang lang, string key, string side) => HudNames.Capital(HudWords.Of(lang, key).Replace("{side}", side));
    }
}
