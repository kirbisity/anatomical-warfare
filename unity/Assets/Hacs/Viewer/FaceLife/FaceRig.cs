using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// The face rig of face.js buildHead's <c>update</c> (:697), from the recorded targets (<see cref="FaceExprFrame"/>): the lid, the open mouth, the brow and the
    /// flush eased as the page eases them, the rig's mouth and brow on the skin (face.js <c>rigged</c>, RIG_ON_SKIN), the bruise's share, and the blink and the gaze's
    /// wander. The page draws its blinks and gaze from <c>Math.random</c> (face.js :685, :703, :731), which no record can hold: here they come from a generator
    /// seeded with the man's id, with the page's own timings (blink every 2.2 to 4.8 s, shut 0.12 s; gaze changed every 0.6 to 2 s, within 0.1 of a head's width).
    /// <para>Not as the page has it: the page's dazed man's gaze wanders three times as far (`stun` is not recorded), and its hair kick on a blow to the head.</para>
    /// </summary>
    public sealed class FaceRig
    {
        /// <summary>The eased lid (below 0: wider than at rest), mouth open, brow (1 down and knit, -1 raised) and flush (face.js `face`).</summary>
        public double Lid, Mouth, Brow, Flush;
        /// <summary>The photo face's shader lid: <c>Math.max(0, face.lid)</c> (:780).</summary>
        public double ShaderLid => Math.Max(0, Lid);
        /// <summary>The rig's mouth and brow as shapes on the skin (face.js :774-:776): added to the expression's weights while he is live.</summary>
        public double JawOpen, BrowDown, BrowUp;
        /// <summary>How far the skin's colour is taken to the bruise's (0x9c3b48): damage times FACE.bruiseShare (:782).</summary>
        public double Bruise;
        /// <summary>The photo's eyes' gaze, the iris slid within its opening (face.js `face.gaze`, before PHOTO_MOUTH.gaze's scale).</summary>
        public double GazeX, GazeY;
        public bool Blinking => _blinking > 0;

        private readonly bool _blinks;
        private uint _state;
        private double _blinkIn, _blinking, _gazeIn = 1;

        /// <summary>A rig for the man <paramref name="seed"/> (his id). <paramref name="blinks"/> false: no blink and no gaze wander (a test's, to follow the page's easing alone).</summary>
        public FaceRig(int seed, bool blinks = true, uint viewSeed = 0)
        {
            _blinks = blinks;
            _state = unchecked((uint)(FaceExpression.Hash(seed, 7777) * 4294967296.0) | 1u);
            // (a view's own draw is mixed in as a whole word: 0, the fixed seam, leaves the man's own state as it always was)
            if (viewSeed != 0) { _state ^= viewSeed * 2654435761u; _state = _state == 0 ? 1u : _state; for (int i = 0; i < 4; i++) Next(); }
            _blinkIn = 1 + Next() * 3;
        }

        /// <summary>
        /// The seam for a view's seed (D27): the page's blinks and gaze differ each view, since they come from Math.random. A live view draws one value here, once
        /// (from the system clock through a System.Random); a recorder, a golden or a test passes <c>viewSeed: 0</c> (or sets <see cref="HeadRenderer.ViewSeed"/>) and
        /// has the man's own fixed sequence, the same every run.
        /// </summary>
        public static uint DrawViewSeed()
        {
            uint v = (uint)new Random(unchecked((int)(DateTime.UtcNow.Ticks ^ Environment.TickCount64 ^ Guid.NewGuid().GetHashCode()))).Next(1, int.MaxValue);
            return v;
        }

        /// <summary>The seeded draw standing for Math.random: xorshift32 to [0, 1).</summary>
        private double Next()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x / 4294967296.0;
        }

        private static double Ease(double target, double current, double speed, double dt) => current + (target - current) * Math.Min(1, dt * speed);

        /// <summary>face.js update's rig, one step of <paramref name="dt"/> seconds toward the targets (no allocation).</summary>
        public void Update(double dt, FaceExprFrame target)
        {
            if (_blinks)
            {
                _blinkIn -= dt;
                if (_blinkIn <= 0)
                {
                    _blinking = FaceTables.BlinkSeconds;
                    _blinkIn = FaceTables.BlinkEveryFrom + Next() * (FaceTables.BlinkEveryTo - FaceTables.BlinkEveryFrom);
                }
                _blinking = Math.Max(0, _blinking - dt);
            }
            double lid = _blinking > 0 ? 1 : target.Lid;
            Lid = Ease(Math.Max(FaceTables.LidWidest, Math.Min(1, lid)), Lid, _blinking > 0 ? 45 : 14, dt);
            Mouth = Ease(target.Mouth, Mouth, 12, dt);
            Brow = Ease(target.Brow, Brow, 10, dt);
            Flush = Ease(target.Flush, Flush, 2, dt);
            if (_blinks)
            {
                _gazeIn -= dt;
                if (_gazeIn <= 0)
                {
                    const double wander = 0.1;
                    GazeX = (Next() - 0.5) * wander;
                    GazeY = (Next() - 0.5) * wander * 0.6;
                    _gazeIn = 0.6 + Next() * 1.4;
                }
            }
            JawOpen = FaceTables.RigOnSkinMouth * Mouth;
            BrowDown = FaceTables.RigOnSkinBrow * Math.Max(0, Brow);
            BrowUp = FaceTables.RigOnSkinBrow * Math.Max(0, -Brow);
            Bruise = target.Damage * FaceTables.BruiseShare;
        }

        /// <summary>The eased values taken to the targets at once (a seek: the face is where it settles, not where it was).</summary>
        public void Snap(FaceExprFrame target)
        {
            _blinking = 0;
            Lid = Math.Max(FaceTables.LidWidest, Math.Min(1, target.Lid));
            Mouth = target.Mouth;
            Brow = target.Brow;
            Flush = target.Flush;
            JawOpen = FaceTables.RigOnSkinMouth * Mouth;
            BrowDown = FaceTables.RigOnSkinBrow * Math.Max(0, Brow);
            BrowUp = FaceTables.RigOnSkinBrow * Math.Max(0, -Brow);
            Bruise = target.Damage * FaceTables.BruiseShare;
        }

        /// <summary>
        /// The weights face.js setExpression gives the head while he is live (<see cref="HeadExpressions.Set"/>'s): the ten channels with the rig's three added
        /// (<c>mixed[name] = min(1, (mixed[name] ?? 0) + rigged[name])</c>), into <paramref name="into"/> (14 slots).
        /// </summary>
        public void Mix(FaceExprFrame frame, double[] into)
        {
            for (int i = 0; i < 10; i++) into[i] = frame.Weights[i];
            into[HeadExpressions.SlotJawOpen] = Math.Min(1, JawOpen);
            into[HeadExpressions.SlotBrowDown] = Math.Min(1, BrowDown);
            into[HeadExpressions.SlotBrowUp] = Math.Min(1, BrowUp);
            into[HeadExpressions.SlotFearMouth] = 0;
        }
    }
}
