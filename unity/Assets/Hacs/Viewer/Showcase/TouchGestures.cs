using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>What a touch on the fight's surface now means (gesture.js createRecognizer's events).</summary>
    public enum TouchGestureKind { Stick, StickEnd, Look, Zoom, LookEnd, Tap, Hold }

    /// <summary>One gesture event: positions in the surface's units (the web's CSS px: the touch panel is drawn at the web's scale).</summary>
    public struct TouchGesture
    {
        public TouchGestureKind Kind;
        public int Id;
        /// <summary>Stick: the pad's centre. Tap, hold: where it began.</summary>
        public Vector2 Origin;
        /// <summary>Stick: the finger now.</summary>
        public Vector2 At;
        /// <summary>Stick: the throw from the centre (y DOWN, as the screen). Look: moved since the last (px).</summary>
        public Vector2 Delta;
        /// <summary>Stick: 0..1 of its full throw. Zoom: the fingers' spread now over before.</summary>
        public float Amount;
        public bool Double;
    }

    /// <summary>
    /// mac/phone-controls: src/gesture.js, line for line, for the touch controls (LiveTouch). Each touch starts undecided; moved past
    /// <see cref="DragFrom"/> it is a drag for good and can never become a tap or a press. What a drag does is decided by where it began: on the
    /// fixed stick (a pad low at the left) it moves him at once, the throw measured from the pad's centre; anywhere else it turns the view (two such
    /// drags at once pinch to zoom). Kept still: a tap if let go quickly (two quick taps near each other, a double tap), a press if held past
    /// <see cref="HoldFrom"/> (it acts the moment it is reached). No Unity input: positions in the surface's units, times in seconds.
    /// </summary>
    public sealed class TouchGestures
    {
        // gesture.js GESTURE
        public const float DragFrom = 14f, HoldFrom = 0.3f, DoubleTapWithin = 0.32f, DoubleTapNear = 90f, StickRadius = 70f, StickCatch = 1.3f;

        private enum State { Pending, Drag, Done }

        private sealed class Touch
        {
            public int Id;
            public Vector2 Origin, At, Last;
            public bool HasLast;
            public float Radius, Start;
            public State State;
            public bool Look;
        }

        /// <summary>The fixed stick: its centre and ring radius now (surface units), or null for none.</summary>
        public System.Func<(Vector2 Centre, float Radius)?> StickPad;

        private readonly Dictionary<int, Touch> _touches = new Dictionary<int, Touch>();
        private readonly List<TouchGesture> _out = new List<TouchGesture>();
        private bool _hadTap;
        private Vector2 _tapAt;
        private float _tapTime;

        public int Count => _touches.Count;

        /// <summary>gesture.js stickZone: whether a touch at <paramref name="at"/> takes the fixed stick (within its ring times <see cref="StickCatch"/>).</summary>
        public static bool OnStick(Vector2 at, Vector2 centre, float radius) => Vector2.Distance(at, centre) <= radius * StickCatch;

        private TouchGesture StickOf(Touch t, Vector2 at)
        {
            Vector2 d = at - t.Origin;
            float amount = Mathf.Min(1f, d.magnitude / (t.Radius > 0 ? t.Radius : StickRadius));
            return new TouchGesture { Kind = TouchGestureKind.Stick, Id = t.Id, Origin = t.Origin, At = at, Delta = d, Amount = amount };
        }

        /// <summary>A touch begins at <paramref name="at"/>; <paramref name="look"/> forces it to the view's (a mouse's right button).</summary>
        public List<TouchGesture> Down(int id, Vector2 at, float time, bool look = false)
        {
            _out.Clear();
            var pad = look ? null : StickPad?.Invoke();
            if (pad.HasValue && OnStick(at, pad.Value.Centre, pad.Value.Radius))
            {
                // (the fixed stick: a drag from the first touch, its throw from the pad's centre)
                var t = new Touch { Id = id, Origin = pad.Value.Centre, Radius = pad.Value.Radius, At = at, Start = time, State = State.Drag, Look = false };
                _touches[id] = t;
                _out.Add(StickOf(t, at));
                return _out;
            }
            _touches[id] = new Touch { Id = id, Origin = at, At = at, Start = time, State = State.Pending, Look = true };
            return _out;
        }

        /// <summary>It moves: past the threshold, a drag for good.</summary>
        public List<TouchGesture> Move(int id, Vector2 at)
        {
            _out.Clear();
            if (!_touches.TryGetValue(id, out Touch t)) return _out;
            Vector2 before = t.At;
            t.At = at;
            if (t.State == State.Pending && Vector2.Distance(at, t.Origin) > DragFrom)
            {
                t.State = State.Drag;
                // (the view turns from the moment it is a drag: the threshold's worth is not lost)
                t.Last = t.Origin; t.HasLast = true;
            }
            if (t.State != State.Drag) return _out;
            if (!t.Look) { _out.Add(StickOf(t, at)); return _out; }
            Vector2 last = t.HasLast ? t.Last : before;
            t.Last = at; t.HasLast = true;
            Touch other = null;
            foreach (Touch o in _touches.Values) if (o != t && o.State == State.Drag && o.Look) { other = o; break; }
            if (other != null)
            {
                // (two fingers on the view: their spread zooms, and the view holds still)
                float was = Vector2.Distance(last, other.At), now = Vector2.Distance(at, other.At);
                if (was > 1f && now > 1f) _out.Add(new TouchGesture { Kind = TouchGestureKind.Zoom, Id = id, Amount = now / was });
                return _out;
            }
            _out.Add(new TouchGesture { Kind = TouchGestureKind.Look, Id = id, Delta = at - last });
            return _out;
        }

        /// <summary>Time passes with it held: still past the threshold, a press, at once.</summary>
        public List<TouchGesture> Tick(float time)
        {
            _out.Clear();
            foreach (Touch t in _touches.Values)
            {
                if (t.State != State.Pending || time - t.Start < HoldFrom) continue;
                t.State = State.Done;
                _out.Add(new TouchGesture { Kind = TouchGestureKind.Hold, Id = t.Id, Origin = t.Origin });
            }
            return _out;
        }

        /// <summary>It lifts.</summary>
        public List<TouchGesture> Up(int id, float time)
        {
            _out.Clear();
            if (!_touches.TryGetValue(id, out Touch t)) return _out;
            _touches.Remove(id);
            if (t.State == State.Drag) { _out.Add(new TouchGesture { Kind = t.Look ? TouchGestureKind.LookEnd : TouchGestureKind.StickEnd, Id = id }); return _out; }
            if (t.State != State.Pending) return _out;
            // (let go before the tick saw it pass the threshold: still a press)
            if (time - t.Start >= HoldFrom) { _out.Add(new TouchGesture { Kind = TouchGestureKind.Hold, Id = id, Origin = t.Origin }); return _out; }
            bool near = _hadTap && Vector2.Distance(t.Origin, _tapAt) <= DoubleTapNear;
            bool twice = near && time - _tapTime <= DoubleTapWithin;
            _hadTap = !twice;
            _tapAt = t.Origin; _tapTime = time;
            _out.Add(new TouchGesture { Kind = TouchGestureKind.Tap, Id = id, Origin = t.Origin, Double = twice });
            return _out;
        }

        /// <summary>The system took it back: it ends as nothing at all.</summary>
        public List<TouchGesture> Cancel(int id)
        {
            _out.Clear();
            if (!_touches.TryGetValue(id, out Touch t)) return _out;
            _touches.Remove(id);
            if (t.State == State.Drag) _out.Add(new TouchGesture { Kind = t.Look ? TouchGestureKind.LookEnd : TouchGestureKind.StickEnd, Id = id });
            return _out;
        }

        public void Reset() { _touches.Clear(); _hadTap = false; }

        public bool Pending(int id) => _touches.TryGetValue(id, out Touch t) && t.State == State.Pending;
    }
}
