namespace Hacs.Menu
{
    /// <summary>One side's figures as the battle screen reads them (the sim's BattleCount, without the sim): plain numbers for the ticker, the chronicle and the tests.</summary>
    public struct SideNumbers : System.IEquatable<SideNumbers>
    {
        public int Start, Fit, Hurt, Dead, Fled, Broke, Taken, Rallied;
        /// <summary>What its men went out of: arrows and shot, cannon, horsemen, men on foot.</summary>
        public int ToShot, ToGuns, ToHorse, ToHand, ToSmothered, ToOther;
        /// <summary>Who led it, and when he was out of the fight (NaN: he is not).</summary>
        public string General;
        public double GeneralFell;
        public int Lost => Start - Fit;
        /// <summary>Lost, and neither dead, fled nor taken: down and alive, or broken and still on the field.</summary>
        public int Wounded => System.Math.Max(0, Lost - Dead - Fled - Taken);
        public bool HasGeneralFallen => !double.IsNaN(GeneralFell) && !string.IsNullOrEmpty(General);

        // (field by field: a struct's own Equals boxes and reflects over every field, and the HUD asks at every tick. NaN is NaN.)
        public bool Equals(SideNumbers o) => Start == o.Start && Fit == o.Fit && Hurt == o.Hurt && Dead == o.Dead && Fled == o.Fled && Broke == o.Broke && Taken == o.Taken && Rallied == o.Rallied
            && ToShot == o.ToShot && ToGuns == o.ToGuns && ToHorse == o.ToHorse && ToHand == o.ToHand && ToSmothered == o.ToSmothered && ToOther == o.ToOther && General == o.General && GeneralFell.Equals(o.GeneralFell);
        public override bool Equals(object o) => o is SideNumbers other && Equals(other);
        public override int GetHashCode() => Start * 31 + Fit;
    }

    /// <summary>The strength bar's parts, left to right, in shares of its whole (battlebar.js barLayout: each side's part of the bar is its men at the start; the front stands where the two sides' fit meet).</summary>
    public struct StrengthBar : System.IEquatable<StrengthBar>
    {
        public float LeftLost, LeftHurt, LeftFit, RightFit, RightHurt, RightLost;
        public float Front => LeftLost + LeftHurt + LeftFit;

        public bool Equals(StrengthBar o) => LeftLost.Equals(o.LeftLost) && LeftHurt.Equals(o.LeftHurt) && LeftFit.Equals(o.LeftFit) && RightFit.Equals(o.RightFit) && RightHurt.Equals(o.RightHurt) && RightLost.Equals(o.RightLost);
        public override bool Equals(object o) => o is StrengthBar other && Equals(other);
        public override int GetHashCode() => LeftFit.GetHashCode() * 31 + RightFit.GetHashCode();

        /// <summary>
        /// The front moves with the fight: each side's width is its share of all men still fit (its share of the start while nobody is), and inside it the lost, the hurt and the
        /// sound. A side with nobody left keeps a sliver, so its colour is still there to be named.
        /// </summary>
        public static StrengthBar Of(SideNumbers left, SideNumbers right)
        {
            float fit = left.Fit + right.Fit, all = left.Start + right.Start;
            float share = fit > 0 ? left.Fit / fit : all > 0 ? left.Start / all : 0.5f;
            share = System.Math.Max(0.02f, System.Math.Min(0.98f, share));
            var bar = new StrengthBar();
            Split(left, share, out bar.LeftLost, out bar.LeftHurt, out bar.LeftFit);
            Split(right, 1 - share, out bar.RightLost, out bar.RightHurt, out bar.RightFit);
            return bar;
        }

        private static void Split(SideNumbers side, float width, out float lost, out float hurt, out float sound)
        {
            if (side.Start <= 0) { lost = 0; hurt = 0; sound = width; return; }
            lost = width * side.Lost / side.Start;
            hurt = width * System.Math.Min(side.Hurt, side.Fit) / side.Start;
            sound = System.Math.Max(0, width - lost - hurt);
        }
    }
}
