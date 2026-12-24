using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>One thing on a screen that can be chosen: where it lies.</summary>
    public readonly struct PadBox
    {
        public PadBox(float x, float y, float width, float height) { X = x; Y = y; Width = width; Height = height; }
        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }
        public float Right => X + Width;
        public float Bottom => Y + Height;
        public float MidX => X + Width / 2;
        public float MidY => Y + Height / 2;
    }

    /// <summary>
    /// Which of the things on a screen the choice goes to when it is moved a way: the nearest whose middle lies that way, one straight ahead (its side overlapping this one's) before
    /// one off to the side. So a screen needs no order of its own, and one drawn anew needs none either.
    /// </summary>
    public static class PadField
    {
        /// <summary>How much worse a step to the side is than a step ahead.</summary>
        public const float Aside = 2.6f;

        /// <summary>The index in <paramref name="all"/>, or -1: nothing that way.</summary>
        public static int Next(IReadOnlyList<PadBox> all, PadBox from, PadWay way, int self = -1)
        {
            int best = -1;
            float least = float.MaxValue;
            bool across = way == PadWay.Left || way == PadWay.Right;
            float sign = way == PadWay.Right || way == PadWay.Down ? 1 : -1;
            for (int i = 0; i < all.Count; i++)
            {
                if (i == self) continue;
                PadBox to = all[i];
                float ahead = sign * (across ? to.MidX - from.MidX : to.MidY - from.MidY);
                if (ahead <= 1f) continue;
                float edge = way == PadWay.Right ? to.X - from.Right : way == PadWay.Left ? from.X - to.Right : way == PadWay.Down ? to.Y - from.Bottom : from.Y - to.Bottom;
                float side = across ? Apart(from.Y, from.Bottom, to.Y, to.Bottom) : Apart(from.X, from.Right, to.X, to.Right);
                // (two that lie beside each other are not one under the other, though their middles differ by a little; one inside the other is, a small button on a wide card)
                float deep = across ? Math.Min(from.Width, to.Width) : Math.Min(from.Height, to.Height);
                if (side > 0 && -edge > deep * 0.4f) continue;
                float middles = across ? Math.Abs(to.MidY - from.MidY) : Math.Abs(to.MidX - from.MidX);
                float cost = Math.Max(0, edge) + Aside * side + 0.12f * middles + 0.02f * ahead;
                if (cost < least) { least = cost; best = i; }
            }
            return best;
        }

        /// <summary>The one nearest a place: where the choice goes when what it was on is gone.</summary>
        public static int Nearest(IReadOnlyList<PadBox> all, float x, float y)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                float dx = Apart(all[i].X, all[i].Right, x, x), dy = Apart(all[i].Y, all[i].Bottom, y, y);
                float far = dx * dx + dy * dy + 0.0001f * (Math.Abs(all[i].MidX - x) + Math.Abs(all[i].MidY - y));
                if (far < least) { least = far; best = i; }
            }
            return best;
        }

        // The gap between two spans (0 where they overlap).
        private static float Apart(float a0, float a1, float b0, float b1) => Math.Max(0, Math.Max(b0 - a1, a0 - b1));
    }

    /// <summary>Where the choice stood on each screen, by the thing's name: a screen come back to, or drawn anew, finds it there.</summary>
    public sealed class PadMemory
    {
        private readonly Dictionary<string, string> _at = new Dictionary<string, string>();

        public void Keep(string screen, string thing) { if (screen != null && thing != null) _at[screen] = thing; }
        public string Of(string screen) => screen != null && _at.TryGetValue(screen, out string thing) ? thing : null;
        public void Forget(string screen) { if (screen != null) _at.Remove(screen); }
    }

    /// <summary>
    /// The cursor on a battle's floor: moved by the stick, faster the farther it is pushed and the longer, and put down on the nearest half metre, so a rank placed by hand is straight.
    /// </summary>
    public static class PadCursor
    {
        public const double Snap = 0.5;
        /// <summary>Its speed at full throw, as a share of the map's shorter side a second, at first and after a moment (s).</summary>
        public const float First = 0.32f, Later = 0.95f, Ramp = 0.8f;

        public static double Snapped(double metres) => Math.Round(metres / Snap, MidpointRounding.AwayFromZero) * Snap;

        /// <summary>How far it goes in a frame along one axis (px): <paramref name="stick"/> -1 to 1, <paramref name="held"/> how long it has been pushed (s).</summary>
        public static float Move(float stick, float held, float side, float dt)
        {
            float fast = First + (Later - First) * Math.Min(1f, Math.Max(0f, held / Ramp));
            return stick * Math.Abs(stick) * fast * side * dt;
        }
    }
}
