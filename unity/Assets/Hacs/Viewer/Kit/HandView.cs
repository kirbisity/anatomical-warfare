using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// src/handview.js: what a hand is doing (<see cref="HandHold"/>: handHold) and the posture shown for it as it changes (<see cref="HandState"/>:
    /// updateHands). One rule for every hand: a hand something passes through is closed on it at its thickness and turned about the forearm so the thing
    /// lies across the palm the way it points; an empty hand that strikes is a fist; an empty hand that does not hangs half open; a hand with no life
    /// or no working arm is limp. What the simulation knows of the hand (the weapon held, its line, the clinch) is <see cref="Facts"/>: the renderer
    /// makes them from the recorded frame (HandsFeetRenderer.FactsOf).
    /// </summary>
    public static class HandView
    {
        // handview.js HAND_VIEW
        public const double Handle = 0.015, HandleMost = 0.034, Cord = 0.004, ShieldGrip = 0.014, Held = 0.034, OnLine = 0.06, Reversed = -0.45;
        public static readonly double[] Slants = { 0, 0.4, 0.8 };
        public const int BlendFrames = 3;
        /// <summary>handview.js HAND_LEAN: the sine of the wrist's bend back in a grip.</summary>
        public const double HandLean = 0.4;

        /// <summary>What passes through a hand: handview.js heldIn's `{ dir, radius, cord }` (Dir is a line in the JS's axes; HasDir false: held any way round).</summary>
        public struct HeldIn
        {
            public bool Any, HasDir, Cord;
            public D3 Dir;
            public double Radius;
        }

        /// <summary>What handHold reads of the fighter, for one hand.</summary>
        public struct Facts
        {
            /// <summary>`state === 'out'`, fainted, or the arm broken at the elbow or the shoulder.</summary>
            public bool Limp;
            public HeldIn Held;
            /// <summary>`fighter.clinch?.hands?.includes(side)`.</summary>
            public bool Clinching;
            /// <summary>`fighter.punch?.spec?.limb === side + 'Hand'`.</summary>
            public bool Striking;
            /// <summary>A weapon held in either hand.</summary>
            public bool Armed;
            /// <summary>`state` is 'up' or 'rising'.</summary>
            public bool Fighting;
            public bool HandsDown;
        }

        /// <summary>A weapon of the fighter's as heldIn reads it: `held`, the hand that holds it (`main`) and the other it is drawn with (`off`, '\0' for none), its line, and its figures.</summary>
        public struct Weapon
        {
            public bool Held, TwoHanded, Bow, Mounted;
            public char Main, Off;
            public D3 Dir;
            /// <summary>handleRadius: the handle's half thickness (m) where the hand is on it, at the place a hand holds it.</summary>
            public double Radius;
            /// <summary>(Unity) The same where the other hand lies on it (0: as at the main hand).</summary>
            public double OtherRadius;
            /// <summary>`weapon.draw ?? 0` of a bow.</summary>
            public double Draw;
        }

        /// <summary>handview.js heldIn: what passes through the fighter's hand (<paramref name="side"/>), if anything. Hands at <paramref name="left"/> and <paramref name="right"/>.</summary>
        public static HeldIn HeldInOf(char side, in D3 left, in D3 right, in Weapon main, in Weapon off, bool shield, bool mount)
        {
            D3 hand = side == 'l' ? left : right;
            for (int slot = 0; slot < 2; slot++)
            {
                Weapon w = slot == 0 ? main : off;
                if (!w.Held || w.Mounted) continue;
                D3 mainAt = w.Main == 'l' ? left : right;
                if (w.Main == side) return new HeldIn { Any = true, HasDir = true, Dir = w.Dir, Radius = w.Radius };
                // A bow's string in the hand that draws it.
                if (w.Bow)
                {
                    if (w.Off == side && w.Draw > 0.05) return new HeldIn { Any = true, HasDir = true, Dir = w.Dir, Radius = Cord, Cord = true };
                    continue;
                }
                if (!w.TwoHanded) continue;
                // Another hand on its line, where the simulation has set it.
                double along = (hand.X - mainAt.X) * w.Dir.X + (hand.Y - mainAt.Y) * w.Dir.Y + (hand.Z - mainAt.Z) * w.Dir.Z;
                double offLine = Hypot(hand.X - mainAt.X - w.Dir.X * along, hand.Y - mainAt.Y - w.Dir.Y * along, hand.Z - mainAt.Z - w.Dir.Z * along);
                // (Unity: a stock is held under its line, by as much as it is thicker than a haft)
                if (offLine < OnLine + Math.Max(0, w.OtherRadius - Handle) * 2 && Math.Abs(along) > 0.04) return new HeldIn { Any = true, HasDir = true, Dir = w.Dir, Radius = w.OtherRadius > 0 ? w.OtherRadius : w.Radius };
            }
            // A shield's grip (carried on the left arm), and the reins in the bridle hand
            if (shield && side == 'l') return new HeldIn { Any = true, Radius = ShieldGrip };
            if (mount && side == 'l') return new HeldIn { Any = true, Cord = true, Radius = Cord };
            return default;
        }

        private static double Hypot(double a, double b, double c) => Hacs.Sim.Foundation.JsMath.Hypot(a, b, c);

        /// <summary>handHold's answer: the posture (Hold, Radius, Slant: NaN where the JS has undefined) and Turn (NaN: null, as it was).</summary>
        public struct Now
        {
            public string Hold;
            public double Radius, Slant, Turn;
        }

        /// <summary>handview.js handHold. <paramref name="frame"/>: the forearm's frame as drawn (null: a crowd's template's, none).</summary>
        public static Now HandHold(in Facts f, char side, in BoneFrame frame, bool hasFrame)
        {
            if (f.Limp) return new Now { Hold = "limp", Radius = double.NaN, Slant = double.NaN, Turn = 0 };
            if (f.Held.Any)
            {
                HeldIn held = f.Held;
                if (!held.HasDir || !hasFrame || held.Cord)
                    return new Now { Hold = "grip", Radius = held.Radius, Slant = 0, Turn = held.HasDir ? double.NaN : 0 };
                // The thing's line in the forearm's frame: its lean along the forearm is the handle's slant across the palm, its way round the forearm the hand's turn.
                double x = D3.Dot(held.Dir, frame.X), y = D3.Dot(held.Dir, frame.Y), z = D3.Dot(held.Dir, frame.Z);
                if (y < Reversed) { x = -x; y = -y; z = -z; }
                double lean = Math.Asin(Math.Min(1, Math.Max(-1, y / Math.Sqrt(1 - HandLean * HandLean))));
                double slant = Slants[0];
                for (int i = 0; i < Slants.Length; i++) if (Math.Abs(lean - Slants[i]) < Math.Abs(lean - slant)) slant = Slants[i];
                double mirror = side == 'l' ? 1 : -1;
                double across = Hypot(x, z);
                double turn = across > 0.2 ? Math.Atan2(-Math.Sin(slant) * HandLean * mirror, Math.Cos(slant)) - Math.Atan2(z, x) : double.NaN;
                return new Now { Hold = slant > 0.2 ? "slant" : "grip", Radius = held.Radius, Slant = slant, Turn = turn };
            }
            if (f.Clinching) return new Now { Hold = "grip", Radius = Held, Slant = 0, Turn = 0 };
            if (f.Striking || (f.Fighting && !f.Armed && !f.HandsDown)) return new Now { Hold = "fist", Radius = double.NaN, Slant = double.NaN, Turn = 0 };
            return new Now { Hold = "rest", Radius = double.NaN, Slant = double.NaN, Turn = 0 };
        }

        private static double Hypot(double a, double b) => Hacs.Sim.Foundation.JsMath.Hypot(a, b);

        /// <summary>handform.js's handHoldKey (wardrobe.js :315): what is held to the nearest 2 mm of its half thickness, its lean to a tenth of a radian.</summary>
        public static string HoldKey(in HandForm.Hold hold) =>
            hold.Name + "|" + ((long)HandForm.Round((double.IsNaN(hold.Radius) ? 0 : hold.Radius) * 500)).ToString() + "|" + ((long)HandForm.Round((double.IsNaN(hold.Slant) ? 0 : hold.Slant) * 10)).ToString();

        /// <summary>One hand's shown posture, changing over <see cref="BlendFrames"/> frames (handview.js updateHands' `hand.state`).</summary>
        public sealed class HandState
        {
            public bool HasSpec, HasFrom;
            public HandForm.Hold Spec, From;
            public int Step = BlendFrames;
            public double Turn;
            /// <summary>Counts each change of posture (so a caller can tell a new one without comparing the holds).</summary>
            public int Version;
            private string _hold;
            private long _radius;
            private double _slant;

            /// <summary>The posture now (handview.js updateHands :150-170): <see cref="Spec"/>, <see cref="From"/> (when still blending) and the share of the way.</summary>
            public void Update(in Now now)
            {
                long radius = (long)HandForm.Round((double.IsNaN(now.Radius) ? 0 : now.Radius) * 500);
                double slant = double.IsNaN(now.Slant) ? 0 : now.Slant;
                // (the JS's key hold|radius|slant, as numbers: no string made a frame)
                if (!HasSpec || _hold != now.Hold || _radius != radius || _slant != slant)
                {
                    HasFrom = HasSpec;
                    From = Spec;
                    Spec = new HandForm.Hold(now.Hold, now.Radius, now.Slant);
                    HasSpec = true;
                    _hold = now.Hold;
                    _radius = radius;
                    _slant = slant;
                    Version++;
                    Step = HasFrom ? 0 : BlendFrames;
                }
                if (Step < BlendFrames) Step++;
                if (!double.IsNaN(now.Turn)) Turn = now.Turn;
            }

            public bool Blending => Step < BlendFrames;
            public double Share => (double)Step / BlendFrames;
        }
    }
}
