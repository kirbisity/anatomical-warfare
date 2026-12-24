using System;

namespace Hacs.Menu
{
    /// <summary>A gamepad's buttons, by where they are (the letters an Xbox pad has on them; <see cref="PadGlyphs"/> says what another's are called).</summary>
    public enum PadKey { None, A, B, X, Y, LB, RB, LT, RT, View, Menu, L3, R3, Up, Down, Left, Right }

    /// <summary>The four ways a choice moves.</summary>
    public enum PadWay { None, Up, Down, Left, Right }

    /// <summary>What a pad has pressed at one moment, and its two sticks (-1 to 1, up positive). Plain: the device is read elsewhere.</summary>
    public struct PadInput
    {
        public int Buttons;
        public float LeftX, LeftY, RightX, RightY;

        public bool Has(PadKey key) => key != PadKey.None && (Buttons & (1 << (int)key)) != 0;

        public PadInput With(PadKey key, bool down = true)
        {
            PadInput next = this;
            if (key == PadKey.None) return next;
            if (down) next.Buttons |= 1 << (int)key; else next.Buttons &= ~(1 << (int)key);
            return next;
        }
    }

    /// <summary>A pad read frame by frame: what is held, what was pressed and let go this frame, and how long a button has been down.</summary>
    public sealed class PadReader
    {
        private PadInput _now, _was;
        private readonly double[] _since = new double[(int)PadKey.Right + 1];

        public PadInput Now => _now;

        public void Step(PadInput input, double time)
        {
            _was = _now;
            _now = input;
            for (int k = 1; k < _since.Length; k++) if (Pressed((PadKey)k)) _since[k] = time;
        }

        /// <summary>The pad gone or not heard: everything let go.</summary>
        public void Clear() { _was = _now = default; }

        public bool Held(PadKey key) => _now.Has(key);
        public bool Pressed(PadKey key) => _now.Has(key) && !_was.Has(key);
        public bool Released(PadKey key) => !_now.Has(key) && _was.Has(key);
        public double HeldFor(PadKey key, double time) => Held(key) ? time - _since[(int)key] : 0;

        /// <summary>Any button pressed this frame, or a stick well pushed: a hand is on the pad.</summary>
        public bool Touched
        {
            get
            {
                if ((_now.Buttons & ~_was.Buttons) != 0) return true;
                return Math.Abs(_now.LeftX) > 0.45f || Math.Abs(_now.LeftY) > 0.45f || Math.Abs(_now.RightX) > 0.45f || Math.Abs(_now.RightY) > 0.45f;
            }
        }

        /// <summary>The first button pressed this frame (None: none), for the controls' list.</summary>
        public PadKey First()
        {
            for (int k = 1; k < _since.Length; k++) if (Pressed((PadKey)k)) return (PadKey)k;
            return PadKey.None;
        }
    }

    /// <summary>
    /// The steps a held way makes: one at once, the next after a moment, then quicker and quicker. Over a value (a slider, a count) the steps grow too, so a long hold crosses it
    /// and a tap still moves it by one.
    /// </summary>
    public sealed class PadSteps
    {
        public const double Wait = 0.36, Slow = 0.13, Quick = 0.045, Speeds = 1.4;
        /// <summary>The stick counts as pushed past this, and as let go under the other (no chatter at the edge).</summary>
        public const float Push = 0.55f, LetGo = 0.38f;

        private PadWay _way;
        private double _began, _next;
        private int _made;

        public PadWay Way => _way;

        /// <summary>The way asked now by the cross, else by the stick (its greater axis).</summary>
        public static PadWay WayOf(PadInput pad, PadWay before)
        {
            if (pad.Has(PadKey.Up)) return PadWay.Up;
            if (pad.Has(PadKey.Down)) return PadWay.Down;
            if (pad.Has(PadKey.Left)) return PadWay.Left;
            if (pad.Has(PadKey.Right)) return PadWay.Right;
            float x = pad.LeftX, y = pad.LeftY, need = before == PadWay.None ? Push : LetGo;
            if (Math.Max(Math.Abs(x), Math.Abs(y)) < need) return PadWay.None;
            // (once going one way, it takes a clear lean to turn: a stick pushed down is never quite straight)
            float lean = before == PadWay.Up || before == PadWay.Down ? 1.35f : before == PadWay.Left || before == PadWay.Right ? 0.75f : 1f;
            if (Math.Abs(x) > Math.Abs(y) * lean) return x > 0 ? PadWay.Right : PadWay.Left;
            return y > 0 ? PadWay.Up : PadWay.Down;
        }

        /// <summary>Whether to take a step this frame in <see cref="Way"/> (false most frames).</summary>
        public bool Step(PadInput pad, double now)
        {
            PadWay way = WayOf(pad, _way);
            if (way != _way)
            {
                _way = way;
                _made = 0;
                if (way == PadWay.None) return false;
                _began = now;
                _next = now + Wait;
                _made = 1;
                return true;
            }
            if (way == PadWay.None || now < _next) return false;
            double held = Math.Min(1, Math.Max(0, (now - _began - Wait) / Speeds));
            _next = now + Slow + (Quick - Slow) * held;
            _made++;
            return true;
        }

        /// <summary>How far one step moves a value now, in its own least steps: 1, then 2, 5 and 10 as it is held.</summary>
        public int Stride => _made < 6 ? 1 : _made < 14 ? 2 : _made < 26 ? 5 : 10;

        /// <summary>What is held now makes no more steps till it is let go (a panel opened under it).</summary>
        public void Swallow() => _next = double.PositiveInfinity;
    }

    /// <summary>A stick's throw with its dead middle taken out, so it starts from nothing at the zone's edge and reaches 1 at the rim.</summary>
    public static class PadStick
    {
        public static (float X, float Y, float Throw) Shape(float x, float y, float dead)
        {
            float far = (float)Math.Sqrt(x * x + y * y);
            if (far <= dead || far <= 0) return (0, 0, 0);
            float share = Math.Min(1f, (far - dead) / Math.Max(0.01f, 0.96f - dead));
            return (x / far * share, y / far * share, share);
        }

        /// <summary>The look's curve: fine near the middle, quick at the rim.</summary>
        public static float Curve(float x) => x * Math.Abs(x) * 0.6f + x * 0.4f;
    }
}
