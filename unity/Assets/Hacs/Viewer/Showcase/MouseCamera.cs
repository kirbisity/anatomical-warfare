using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// Round 21: the mouse's camera, as the page's (src/main.js 3266-3345; watchcam.js createTapper, pickMan, zoomLimits). One pointer dragged turns the
    /// orbit (yaw -dx * 0.008, pitch +dy * 0.006 in the page's pixels, y down, the pitch held to -0.05..1.3); the wheel zooms by exp(deltaY * 0.002), a
    /// trackpad's pinch (the wheel with ctrl held) by exp(deltaY * 0.015). Watching, a tap on a man follows him and a double tap frames everyone again;
    /// the director (<see cref="ShowcaseDirector"/>) applies what this reads: in play to the follow camera, watching to its own orbit, which pauses the
    /// battle's shots until the mouse has been idle <see cref="IdleSeconds"/> (or a double tap gives the camera back).
    /// Only the gestures here: what a press, a move, a release and the wheel make of themselves, frame by frame, with no input read, so the tests feed it.
    /// </summary>
    public sealed class MouseCamera
    {
        public const float YawPerPixel = TouchLook.WatchYawPerPixel, PitchPerPixel = TouchLook.WatchPitchPerPixel, PitchLeast = -0.05f, PitchMost = 1.3f;
        public const float WheelRate = 0.002f, PinchRate = 0.015f;
        /// <summary>The played man's follow camera nearest and farthest (m: main.js zoomView's play clamp).</summary>
        public const float PlayNearest = 1.6f, PlayFarthest = 12f;
        /// <summary>The watching camera's nearest, and its farthest on a small field (m: WATCH_CAM minDistance, maxDistance; a field's spread allows more).</summary>
        public const float WatchNearest = 1.1f, WatchFarthest = 12f;
        /// <summary>
        /// Click versus drag is P-INPUT's rule, and <see cref="LiveMouse"/> decides it (the page's touch.js and gesture.js); this reads its numbers. A left
        /// press let go before <see cref="TapSeconds"/> and moved <see cref="DragPixels"/> screen px or less is a tap, decided on release: in play LiveMouse
        /// strikes with it and the camera does nothing; watching it is this camera's tap on a man. A left move past DragPixels is a drag for good and turns the
        /// view, and is never a click. The right and middle buttons are the view's only: they turn from the first move.
        /// </summary>
        public const float DragPixels = LiveMouse.DragFrom, TapSeconds = LiveMouse.HoldFrom;
        /// <summary>watchcam.js WATCH_CAM: a second tap within doubleMs and doubleNear px of the first is a double tap.</summary>
        public const float DoubleSeconds = 0.38f, DoubleNear = 34f;
        /// <summary>Watching, the mouse's camera is given back to the battle's shots after this long (s) with no drag, wheel or tap.</summary>
        public const float IdleSeconds = 6f;

        /// <summary>The pointer this frame: the left button held, the right or middle held (the view's), where (screen pixels, y up), the wheel's turn
        /// (the page's deltaY: down, out, positive), ctrl.</summary>
        public struct Pointer
        {
            public bool Down, View, Ctrl;
            public Vector2 Position;
            public float Wheel;
            /// <summary>Two fingers on the glass: how far apart (px); 0 with one or none.</summary>
            public float Apart;
        }

        /// <summary>What the frame's pointer made: the orbit's turn (rad), the zoom (the distance times this), a tap (1) or a double tap (2) and where.</summary>
        public struct Gesture
        {
            public float Yaw, Pitch, Zoom;
            public int Tap;
            public Vector2 TapAt;
            public bool Dragging;
            public bool Any => Yaw != 0f || Pitch != 0f || Zoom != 1f || Tap != 0;
        }

        /// <summary>Screen pixels to a page pixel (the page's numbers are CSS pixels): the director sets it to <see cref="LiveMouse.DisplayScale"/>.</summary>
        public float PagePixel = 1f;

        private bool _down, _dragging, _hadTap, _viewDown;
        private Vector2 _viewLast;
        private Vector2 _pressAt, _last, _tapAt;
        private float _pressTime, _tapTime, _apart;

        /// <summary>Whether a press moved from <paramref name="from"/> to <paramref name="to"/> (screen px) is a drag on this display: LiveMouse's
        /// <see cref="LiveMouse.DragFromPx"/>, the web's 14 CSS px times the display's scale.</summary>
        public static bool IsDrag(Vector2 from, Vector2 to) => (to - from).magnitude > LiveMouse.DragFromPx;

        /// <summary>The same rule on a display of <paramref name="scale"/> (Screen.dpi / 96), for the tests.</summary>
        public static bool IsDrag(Vector2 from, Vector2 to, float scale) => (to - from).magnitude > DragPixels * scale;

        /// <summary>Whether the press held now has become a drag (a click let go now would not be one).</summary>
        public bool Dragging => _dragging || _viewDown;

        /// <summary>The press and the tap forgotten (the camera taken away: a hold while he dies, a cut).</summary>
        public void Cancel() { _down = false; _dragging = false; _hadTap = false; _viewDown = false; _apart = 0f; }

        public Gesture Step(Pointer p, float now)
        {
            var g = new Gesture { Zoom = 1f };
            // (two fingers zoom and do not turn, and are never a tap; the one left on the glass takes the drag up from where it is)
            if (p.Down && (p.Apart > 0f || _apart > 0f))
            {
                if (p.Apart > 0f && _apart > 0f) g.Zoom = TouchLook.Pinch(_apart, p.Apart);
                _apart = p.Apart;
                _down = _dragging = g.Dragging = true; _hadTap = false;
                _last = p.Position;
                return g;
            }
            _apart = 0f;
            if (p.Down && !_down)
            {
                _down = true; _dragging = false;
                _pressAt = _last = p.Position; _pressTime = now;
            }
            else if (p.Down && _down)
            {
                // (a press is no drag until it has moved DragPixels: then the whole of its move turns the camera, none of it lost to the threshold)
                // (another button held with it: the view's, never a tap, as LiveMouse has it)
                if (!_dragging && (IsDrag(_pressAt, p.Position) || p.View)) _dragging = true;
                if (_dragging)
                {
                    Vector2 d = (p.Position - _last) / Mathf.Max(1e-3f, PagePixel);
                    // (the page's y runs down the screen, Unity's up: a drag down raises the pitch, the camera looking down more)
                    (g.Yaw, g.Pitch) = TouchLook.Watch(d.x, -d.y);
                    _last = p.Position;
                }
            }
            else if (!p.Down && _down)
            {
                _down = false;
                if (!_dragging && now - _pressTime < TapSeconds)
                {
                    g.TapAt = p.Position;
                    if (_hadTap && now - _tapTime < DoubleSeconds && (p.Position - _tapAt).magnitude < DoubleNear * PagePixel) { g.Tap = 2; _hadTap = false; }
                    else { g.Tap = 1; _hadTap = true; _tapAt = p.Position; _tapTime = now; }
                }
                _dragging = false;
            }
            // (the right and middle buttons: the view's from the first move, never a tap)
            if (p.View && !p.Down)
            {
                if (_viewDown)
                {
                    Vector2 d = (p.Position - _viewLast) / Mathf.Max(1e-3f, PagePixel);
                    g.Yaw += -d.x * YawPerPixel;
                    g.Pitch += -d.y * PitchPerPixel;
                }
                _viewLast = p.Position;
            }
            _viewDown = p.View && !p.Down;
            g.Dragging = _dragging || _viewDown;
            if (p.Wheel != 0f) g.Zoom = Mathf.Exp(p.Wheel * (p.Ctrl ? PinchRate : WheelRate));
            return g;
        }

        /// <summary>
        /// The man under a tap (screen pixels), or -1: each man's head, pelvis and feet on the screen as a stick figure, the nearest stick within 18 px and a
        /// share of his height, the nearer man where two are close (watchcam.js pickMan).
        /// </summary>
        public int ManAt(Camera camera, FrameBuffer frame, Vector2 at)
        {
            int best = -1;
            float bestScore = 0f, bestDepth = 0f;
            float slack = 18f * PagePixel;
            for (int i = 0; i < frame.FighterCount; i++)
            {
                if (FrameFlags.State(frame.Flags[i]) == FrameFlags.Out) continue;
                Vector3 head = camera.WorldToScreenPoint(frame.Particle(i, Hacs.Sim.P.Head));
                Vector3 pelvis = camera.WorldToScreenPoint(frame.Particle(i, Hacs.Sim.P.Pelvis));
                Vector3 lFoot = camera.WorldToScreenPoint(frame.Particle(i, Hacs.Sim.P.LFoot));
                Vector3 rFoot = camera.WorldToScreenPoint(frame.Particle(i, Hacs.Sim.P.RFoot));
                if (head.z <= 0f || pelvis.z <= 0f || lFoot.z <= 0f || rFoot.z <= 0f) continue;
                float apart = Mathf.Min(ToStick(at, head, pelvis), Mathf.Min(ToStick(at, pelvis, lFoot), ToStick(at, pelvis, rFoot)));
                float height = Mathf.Max(Mathf.Abs(pelvis.y - head.y), Mathf.Max(Mathf.Abs(lFoot.y - head.y), Mathf.Abs(rFoot.y - head.y)));
                float reach = slack + height * 0.22f;
                if (apart > reach) continue;
                float score = apart / reach;
                if (best < 0 || score < bestScore - 0.15f || (Mathf.Abs(score - bestScore) <= 0.15f && pelvis.z < bestDepth)) { best = i; bestScore = score; bestDepth = pelvis.z; }
            }
            return best;
        }

        private static float ToStick(Vector2 p, Vector3 a, Vector3 b)
        {
            Vector2 ab = new Vector2(b.x - a.x, b.y - a.y), ap = new Vector2(p.x - a.x, p.y - a.y);
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(ap, ab) / ab.sqrMagnitude) : 0f;
            return (ap - ab * t).magnitude;
        }
    }
}
