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
        /// <summary>(v13) The side the bruise is drawn on: the last blow's (<see cref="FaceExprFrame.HeadSide"/>, kept once known), 0 until one is: his seeded side.</summary>
        public int BruiseSide;
        /// <summary>(v13) Whether he is out: 0, 1 knocked out (lids shut), 2 dead (lids half open, the jaw slack).</summary>
        public int Out;

        /// <summary>(v13) A knocked-out man's lids shut and his mouth a little open; a dead man's lids half open and his jaw slack.</summary>
        public const double KnockedOutLid = 1, KnockedOutMouth = 0.15, DeadLid = 0.5, DeadMouth = 0.55;

        /// <summary>
        /// (v13) The shader's _BruiseSide for a head side: 0 none (the seeded side), 1 the atlas's u above the middle, -1 below it, 2 the front (centred). The
        /// sides are his own, in the sim's frame (hub 2026-12-13: the side his l-segments are on; facing +x his left is +z, Yaw.Rotate). On the real lattice
        /// head that is the atlas's u above 0.5 (V13DrawTests.TheStruckHalfLiesBesideHisLeftArm puts the head on his bone and finds it toward his left shoulder).
        /// The z flip mirrors only the world, so nothing more is turned.
        /// </summary>
        public static float ShaderBruiseSide(int headSide)
        {
            switch (headSide)
            {
                case 1: return HisLeftU;
                case 2: return -HisLeftU;
                case 3: return 2f;
                default: return 0f;
            }
        }

        /// <summary>The sign of (u - 0.5) on his left side of the head's atlas.</summary>
        public const float HisLeftU = 1f;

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
            uint v = (uint)new Random(unchecked((int)(DateTime.UtcNow.Ticks ^ Environment.TickCount ^ Guid.NewGuid().GetHashCode()))).Next(1, int.MaxValue);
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
            Era(target);
            if (Out != 0) _blinking = 0;
            double lid = Out != 0 ? OutLid : _blinking > 0 ? 1 : target.Lid;
            Lid = Ease(Math.Max(FaceTables.LidWidest, Math.Min(1, lid)), Lid, _blinking > 0 ? 45 : 14, dt);
            Mouth = Ease(Out != 0 ? OutMouth : target.Mouth, Mouth, Out != 0 ? 4 : 12, dt);
            Brow = Ease(Out != 0 ? 0 : target.Brow, Brow, 10, dt);
            Flush = Ease(target.Flush, Flush, 2, dt);
            if (_blinks && Out == 0)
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
            Rest();
            Bruise = target.Damage * FaceTables.BruiseShare;
        }

        /// <summary>The eased values taken to the targets at once (a seek: the face is where it settles, not where it was).</summary>
        public void Snap(FaceExprFrame target)
        {
            _blinking = 0;
            Era(target);
            Lid = Math.Max(FaceTables.LidWidest, Math.Min(1, Out != 0 ? OutLid : target.Lid));
            Mouth = Out != 0 ? OutMouth : target.Mouth;
            Brow = Out != 0 ? 0 : target.Brow;
            Flush = target.Flush;
            JawOpen = FaceTables.RigOnSkinMouth * Mouth;
            BrowDown = FaceTables.RigOnSkinBrow * Math.Max(0, Brow);
            BrowUp = FaceTables.RigOnSkinBrow * Math.Max(0, -Brow);
            Rest();
            Bruise = target.Damage * FaceTables.BruiseShare;
        }

        /// <summary>
        /// (faces near 2) Life at rest, from what the frame already carries. The flush is his spent stamina (and his head's damage): a winded man's brows
        /// draw down in strain (from about half his wind gone), and a spent one's face goes slack (from about a fifth left): the brows let go, the upper
        /// lids hang and the jaw does not close between breaths, so his panting mouth (the frame's own) opens from a slack one. A man who is out has the
        /// rig's lid and jaw alone, and a blink or a wince still shuts the lid further.
        /// </summary>
        public const double StrainFrom = 0.3, StrainFull = 0.55, SlackFrom = 0.52, SlackFull = 0.68, StrainBrow = 0.3, SlackLid = 0.22, SlackJaw = 0.1;

        /// <summary>How strained (0..1) and how slack (0..1) a face is at this flush.</summary>
        public static void RestOf(double flush, out double strain, out double slack)
        {
            slack = Math.Max(0, Math.Min(1, (flush - SlackFrom) / (SlackFull - SlackFrom)));
            strain = Math.Max(0, Math.Min(1, (flush - StrainFrom) / (StrainFull - StrainFrom))) * (1 - 0.7 * slack);
        }

        private void Rest()
        {
            if (Out != 0) return;
            RestOf(Flush, out double strain, out double slack);
            BrowDown = Math.Min(1, BrowDown + StrainBrow * strain);
            JawOpen = Math.Max(JawOpen, SlackJaw * slack);
            Lid = Math.Max(Lid, SlackLid * slack);
        }

        private double OutLid => Out == 2 ? DeadLid : KnockedOutLid;
        private double OutMouth => Out == 2 ? DeadMouth : KnockedOutMouth;

        /// <summary>The frame's v13 bytes: he is out as it says; the bruise's side is the last blow's, kept while a frame says none.</summary>
        private void Era(FaceExprFrame target)
        {
            Out = target.Out;
            if (target.HeadSide != 0) BruiseSide = target.HeadSide;
        }

        /// <summary>
        /// The weights face.js setExpression gives the head while he is live (<see cref="HeadExpressions.Set"/>'s): the ten channels with the rig's three added
        /// (<c>mixed[name] = min(1, (mixed[name] ?? 0) + rigged[name])</c>), into <paramref name="into"/> (14 slots).
        /// </summary>
        public void Mix(FaceExprFrame frame, double[] into)
        {
            // (v13: a man out, knocked out or dead, has no expression left: the face hangs on the rig's lid and jaw alone)
            for (int i = 0; i < 10; i++) into[i] = frame.Out != 0 ? 0 : frame.Weights[i];
            into[HeadExpressions.SlotJawOpen] = Math.Min(1, JawOpen);
            into[HeadExpressions.SlotBrowDown] = Math.Min(1, BrowDown);
            into[HeadExpressions.SlotBrowUp] = Math.Min(1, BrowUp);
            into[HeadExpressions.SlotFearMouth] = 0;
        }
    }
}
