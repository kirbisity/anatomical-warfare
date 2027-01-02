using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// The page's third-person camera that follows the man played (slice LS4): src/followcam.js line for line, in the JS's own axes and
    /// doubles (positions [x, y, z], angles radians; Unity's z is −z). Over his right shoulder (or his left, or straight behind, as the
    /// player sets the viewpoint), on both men locked on; a smoothed anchor, critically damped springs stepped by the frame's dt, the way he
    /// faces followed lazily, the player's own drag kept a while and eased back. Tests/Golden/followcam.json (unity/Tools~/golden/followcam.mjs)
    /// holds what the JS makes of fixed runs of frames; FollowCamTests checks this against it.
    /// </summary>
    public sealed class FollowCam
    {
        // ---- FOLLOW_CAM (followcam.js 14-107)
        public const double Distance = 4.2, Pitch = 0.26, AboveHips = 0.45, Shoulder = 0.55;
        public const double AnchorSeconds = 0.18, DownSeconds = 0.45;
        public const double LeadShare = 0.75, VelocitySeconds = 0.2, LeadMost = 1.5;
        public const double SubjectSeconds = 0.15, SubjectMost = 0.25;
        public const double TargetRate = 7, DistanceRate = 3, PitchRate = 3.5;
        public const double TurnRate = 2.4, WalkTurnRate = 0.6, LockTurnRate = 3, TurnMost = 1.8;
        public const double FacingSeconds = 0.7, DeadBand = 0.4;
        public const double RunRate = 1.2, RunPerSpeed = 0.35, RunTowardFrom = 2.1, RunTowardTo = 2.75, RunPause = 1.5;
        public const double LockAt = 0.45, LockAngle = 0.55, LockBack = 0.6, LockReach = 3;
        public const double HoldSeconds = 3, LockHoldSeconds = 1.2;
        public const double ZoomMin = 0.5, ZoomMax = 2.2, PitchMin = -0.05, PitchMax = 1.2;
        public const double MinHalfWidth = 1.1, ShoulderShare = 0.3;
        public const double RoomFrom = 0.95, RoomTo = 0.6, RoomSeconds = 0.5;
        public const double LockMargin = 0.5;
        public const double FarFrom = 3, FarTo = 12, FarDistance = 4.4, FarPitch = 0.16, FarThird = 0.33, FarTilt = 0.1, FarMargin = 0.8, FarAngleMost = 0.55;
        public const double AheadTurn = 0.3, AheadIntent = 0.1, AheadIntentFrom = 1.4, AheadIntentTo = 2.2, AheadMost = 0.3, AheadHeadingSeconds = 0.25,
            AheadStill = 0.5, AheadBrisk = 2.2, AheadSeconds = 0.8, AheadRate = 0.4, AheadAccel = 1, AheadPause = 1, AheadReduced = 0.4;
        /// <summary>
        /// How the camera stands to the man it follows: how far behind, how far down it looks (rad), how high over his hips it looks and how high when he lies or creeps, how far beside his shoulder,
        /// its vertical field of view (degrees), and whether it only comes nearer when a wall is behind it (else it goes round and up as well, CameraArm).
        /// </summary>
        public sealed class Stand
        {
            public double Distance = FollowCam.Distance, Pitch = FollowCam.Pitch, AboveHips = FollowCam.AboveHips, LowAboveHips = FollowCam.AboveHips, Shoulder = FollowCam.Shoulder, Fov = 40;
            public bool OnlyNearer;
            /// <summary>A point ([x, z], the camera's own axes) he looks toward from where he is stood until he first moves, if he lies or is within <see cref="FirstWithin"/> m of it; null: the way he faces.</summary>
            public double[] First;
            public double FirstWithin = 6;
            /// <summary>The first picture's own eye and what it looks at ([x, y, z], the camera's axes), until he first moves; then it goes over into his own camera in <see cref="FirstSeconds"/>. Null: his own from the start.</summary>
            public double[] FirstEye, FirstAim;
            public double FirstSeconds = 1.6;
            /// <summary>Who keeps the eye in the room he is in (a story's, by its own solids), in place of the arm that feels its way round what is drawn; null: the arm.</summary>
            public IRoomEye Room;
        }

        /// <summary>Keeps the eye where nothing solid lies between it and him. Points are [x, y, z] in the camera's axes.</summary>
        public interface IRoomEye
        {
            /// <summary>The eye for a man at <paramref name="him"/>, wanted at <paramref name="wanted"/>; <paramref name="cut"/>: he was put somewhere new. Null: nothing known, the wanted.</summary>
            double[] Stand(double[] him, double[] wanted, bool cut, double dt);
            /// <summary>The last free point on the way from him to <paramref name="eye"/>.</summary>
            double[] Held(double[] him, double[] eye);
            /// <summary>The eye is inside his own body or clothes (no place round him was free): he himself is not drawn, only his shadow.</summary>
            bool Within(double[] eye);
        }

        /// <summary>The eye of a story's following camera is inside the man played (<see cref="IRoomEye.Within"/>): the renderer leaves him out but for his shadow. Never in a battle.</summary>
        public static bool WithinHim;

        /// <summary>A battle's: the page's own.</summary>
        public static readonly Stand Battle = new Stand();
        /// <summary>The one in force: a battle's, or a story's own while it is open (Player/Story/StorySetting.On, Off).</summary>
        public static Stand Now = Battle;

        /// <summary>The camera's vertical field of view (degrees).</summary>
        public static double Fov => Now.Fov;

        /// <summary>The player's viewpoints (CAMERA_VIEWS, FOLLOW_CAM.views): side 1 over his right shoulder, −1 its mirror, 0 behind him raised.</summary>
        public static readonly string[] Views = { "left", "behind", "right" };
        public struct ViewSpec { public double Side, Raise; public ViewSpec(double side, double raise) { Side = side; Raise = raise; } }
        public static readonly ViewSpec[] ViewSpecs = { new ViewSpec(1, 0), new ViewSpec(0, 0.12), new ViewSpec(-1, 0) };

        /// <summary>A frame's input (followcam.js update; main.js followCamera 1898-1913). Null arrays and NaN are none.</summary>
        public sealed class Input
        {
            public double[] Me = new double[3];
            public double Facing;
            public bool Down;
            /// <summary>He is on his hands and knees.</summary>
            public bool Low;
            /// <summary>The pelvis of the man locked on, or null.</summary>
            public double[] Foe;
            public bool Running;
            public double Speed;
            /// <summary>His walk's velocity [x, y, z] m/s, or null (read from the pelvis).</summary>
            public double[] Velocity;
            public double Room = 1;
            public bool Moving;
            /// <summary>The way the stick or the keys ask him to go [x, z], or null.</summary>
            public double[] Intent;
            public double Aspect = 16.0 / 9.0;
        }

        /// <summary>An orbit: the look point, yaw, pitch, distance; and the arm's subject (his chest).</summary>
        public struct Orbit
        {
            public double[] Target;
            public double Yaw, Pitch, Distance;
            public double[] Subject;
        }

        // ---- the helpers (followcam.js 112-255)

        public static double Wrap(double angle) => Math.Atan2(Math.Sin(angle), Math.Cos(angle));

        /// <summary>One step of a critically damped spring towards <paramref name="goal"/>: (value, velocity). Exact for any dt.</summary>
        public static (double value, double velocity) Spring(double value, double velocity, double goal, double rate, double dt)
        {
            double decay = Math.Exp(-rate * dt);
            double off = value - goal;
            double push = (velocity + rate * off) * dt;
            return (goal + (off + push) * decay, (velocity - rate * push) * decay);
        }

        private static double SoftCap(double value, double most)
        {
            double knee = most * 0.6;
            double size = Math.Abs(value);
            return size <= knee ? value : Math.Sign(value) * (knee + (most - knee) * Math.Tanh((size - knee) / (most - knee)));
        }

        private static double LowPass(double value, double goal, double seconds, double dt) => value + (goal - value) * (1 - Math.Exp(-dt / Math.Max(1e-4, seconds)));

        /// <summary>The way behind a man facing <paramref name="yaw"/> (he faces (cos yaw, −sin yaw) on the floor): the orbit's yaw.</summary>
        public static double BehindYaw(double yaw) => Math.Atan2(Math.Sin(yaw), -Math.Cos(yaw));

        public static double RunFollowRate(double speed) => RunRate + RunPerSpeed * Math.Max(0, speed);

        public static double RunFollowGoal(double yaw, double facing)
        {
            double off = Wrap(BehindYaw(facing) - yaw);
            double share = Math.Max(0, Math.Min(1, (RunTowardTo - Math.Abs(off)) / (RunTowardTo - RunTowardFrom)));
            return yaw + off * share * share * (3 - 2 * share);
        }

        private static double Smoothstep(double from, double to, double value)
        {
            double u = Math.Max(0, Math.Min(1, (value - from) / (to - from)));
            return u * u * (3 - 2 * u);
        }

        /// <summary>How far the view leads where he is going (aheadLead); <paramref name="intent"/> NaN for none.</summary>
        public static double AheadLead(double heading, double turnRate, double intent, double speed)
        {
            double asked = double.IsNaN(intent) ? 0 : Wrap(intent - heading);
            double toward = asked * (1 - Smoothstep(AheadIntentFrom, AheadIntentTo, Math.Abs(asked)));
            return Smoothstep(AheadStill, AheadBrisk, speed) * SoftCap(AheadTurn * turnRate + AheadIntent * toward, AheadMost);
        }

        private static double[] OrbitDirection(double yaw, double pitch) => new[] { Math.Cos(pitch) * Math.Cos(yaw), Math.Sin(pitch), Math.Cos(pitch) * Math.Sin(yaw) };

        /// <summary>Where an orbit puts the camera (orbitCamera).</summary>
        public static double[] OrbitCamera(double[] target, double yaw, double pitch, double distance)
        {
            double[] o = OrbitDirection(yaw, pitch);
            return new[] { target[0] + o[0] * distance, target[1] + o[1] * distance, target[2] + o[2] * distance };
        }

        /// <summary>Where <paramref name="point"/> falls in an orbit's picture (framePoint): x, y from −1 to 1, and m ahead of the camera.</summary>
        public static (double x, double y, double ahead) FramePoint(double[] target, double yaw, double pitch, double distance, double[] point, double aspect)
        {
            double[] eye = OrbitCamera(target, yaw, pitch, distance);
            double[] o = OrbitDirection(yaw, pitch);
            double[] forward = { -o[0], -o[1], -o[2] };
            double[] right = { -forward[2], 0, forward[0] };
            double rightLength = Math.Sqrt(right[0] * right[0] + right[2] * right[2]);
            if (rightLength == 0 || double.IsNaN(rightLength)) rightLength = 1;
            right[0] /= rightLength;
            right[2] /= rightLength;
            double[] up = { right[1] * forward[2] - right[2] * forward[1], right[2] * forward[0] - right[0] * forward[2], right[0] * forward[1] - right[1] * forward[0] };
            double[] off = { point[0] - eye[0], point[1] - eye[1], point[2] - eye[2] };
            double ahead = Dot(off, forward);
            double tanV = Math.Tan(Fov / 2 * Math.PI / 180);
            return (Dot(off, right) / (ahead * tanV * aspect), Dot(off, up) / (ahead * tanV), ahead);
        }

        private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

        private static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);
        private static double Hypot(double a, double b, double c) => Math.Sqrt(a * a + b * b + c * c);

        /// <summary>The orbit that frames the player and the man he is locked on (lockFraming); <c>far</c> the share of the far framing.</summary>
        public static (double[] target, double yaw, double pitch, double distance, double far) LockFraming(double[] me, double[] foe, double aspect, double zoom, ViewSpec view)
        {
            double tanV = Math.Tan(Fov / 2 * Math.PI / 180);
            double across = aspect * tanV;
            double gap = Hypot(foe[0] - me[0], foe[2] - me[2]);
            double wayX = gap > 1e-6 ? (foe[0] - me[0]) / gap : 1, wayZ = gap > 1e-6 ? (foe[2] - me[2]) / gap : 0;
            double line = Math.Atan2(-wayZ, -wayX);
            double height = me[1] + AboveHips;
            double apart = Math.Min(gap, LockReach);
            double[] nearTarget = { me[0] + wayX * apart * LockAt, height, me[2] + wayZ * apart * LockAt };
            double nearYaw = line + LockAngle * view.Side;
            double nearPitch = Pitch + view.Raise;
            double nearDistance = Math.Max(Distance + apart * LockBack, (LockMargin + apart * 0.5) / across) * zoom;
            double share = Smoothstep(FarFrom, FarTo, gap);
            if (share <= 0) return (nearTarget, nearYaw, nearPitch, nearDistance, 0);
            double[] chest = { me[0], height, me[2] };
            double[] mark = { foe[0], foe[1] + AboveHips, foe[2] };
            double back = Math.Max(FarDistance, MinHalfWidth / across) * zoom;
            double flat = back * Math.Cos(FarPitch);
            double spread = 2 * Math.Atan(FarThird * across);
            double angle = spread;
            for (int pass = 0; pass < 6; pass++) angle = Math.Min(FarAngleMost, spread + Math.Atan2(flat * Math.Sin(angle), gap + flat * Math.Cos(angle)));
            double[] eye = OrbitCamera(chest, line + angle * view.Side, FarPitch + view.Raise, back);
            double toMe = Math.Atan2(chest[2] - eye[2], chest[0] - eye[0]);
            double toFoe = Math.Atan2(mark[2] - eye[2], mark[0] - eye[0]);
            double look = toMe + Wrap(toFoe - toMe) / 2;
            double meRise = Math.Atan2(chest[1] - eye[1], Hypot(chest[0] - eye[0], chest[2] - eye[2]));
            double foeRise = Math.Atan2(mark[1] - eye[1], Hypot(mark[0] - eye[0], mark[2] - eye[2]));
            double room = Math.Atan(FarMargin * tanV);
            double tilt = meRise + (foeRise - meRise) * FarTilt;
            tilt = Math.Min(meRise + room, Math.Max(foeRise - room, tilt));
            tilt = Math.Max(meRise - room, Math.Min(foeRise + room, tilt));
            double reach = Hypot(chest[0] - eye[0], chest[1] - eye[1], chest[2] - eye[2]);
            double[] ahead = { Math.Cos(tilt) * Math.Cos(look), Math.Sin(tilt), Math.Cos(tilt) * Math.Sin(look) };
            double[] farTarget = { eye[0] + ahead[0] * reach, eye[1] + ahead[1] * reach, eye[2] + ahead[2] * reach };
            double farYaw = look + Math.PI, farPitch = -tilt, farDistance = reach;
            double Mix(double a, double b) => a + (b - a) * share;
            return (new[] { Mix(nearTarget[0], farTarget[0]), Mix(nearTarget[1], farTarget[1]), Mix(nearTarget[2], farTarget[2]) },
                nearYaw + Wrap(farYaw - nearYaw) * share, Mix(nearPitch, farPitch), Mix(nearDistance, farDistance), share);
        }

        // ---- the camera (createFollowCam, followcam.js 260-471)

        private readonly bool _reduced;
        private bool _ready;
        private int _view;
        private double _manualUntil, _lastLook, _zoom;
        private double[] _anchor, _last, _velocity, _foe, _target, _targetV;
        private double _high = double.NaN;
        private double _lead, _ahead, _aheadV, _heading, _turning, _subjectY, _room;
        private bool _hasHeading;
        private double _facing, _goalYaw, _yaw, _yawV, _pitch, _pitchV, _distance, _distanceV;
        private bool _hasDistance;
        private double _manualYaw, _manualPitch;
        private bool _following, _wasManual;

        /// <param name="reduced">The visitor asks for less motion (less of the look ahead).</param>
        public FollowCam(bool reduced = false)
        {
            _reduced = reduced;
            Reset();
        }

        /// <summary>The viewpoint's index in <see cref="Views"/>.</summary>
        public int View => _view;
        /// <summary>The player's drag of the view is being kept (cameraRig's <c>free</c>).</summary>
        public bool WasManual => _wasManual;
        public bool Ready => _ready;

        public void Reset()
        {
            _ready = false;
            _manualUntil = double.NegativeInfinity;
            _lastLook = double.NegativeInfinity;
            _zoom = 1;
        }

        private ViewSpec Spec => ViewSpecs[_view];

        private void Place(Input input)
        {
            _anchor = (double[])input.Me.Clone();
            _last = (double[])_anchor.Clone();
            _velocity = new double[3];
            _lead = 0;
            _ahead = 0;
            _aheadV = 0;
            _hasHeading = false;
            _heading = 0;
            _turning = 0;
            _subjectY = _anchor[1];
            _room = 1;
            _foe = input.Foe != null ? (double[])input.Foe.Clone() : null;
            bool framed = input.Foe != null;
            var f = framed ? LockFraming(_anchor, input.Foe, input.Aspect, _zoom, Spec) : default;
            _facing = framed ? f.yaw : BehindYaw(input.Facing);
            _goalYaw = _facing;
            _yaw = _goalYaw;
            _yawV = 0;
            _high = input.Low || input.Down ? Now.LowAboveHips : Now.AboveHips;
            _pitch = framed ? f.pitch : Now.Pitch + Spec.Raise;
            _pitchV = 0;
            _hasDistance = false;
            _distanceV = 0;
            _target = null;
            _targetV = new double[3];
            _first = Now.First != null && Hypot(Now.First[0] - input.Me[0], Now.First[1] - input.Me[2]) < Now.FirstWithin;
            _stood = (double[])input.Me.Clone();
            _ready = true;
        }

        private bool _first;
        private double[] _stood;
        /// <summary>How far he must have gone from where he was stood for his first move (m): his body settles by less as he lies there.</summary>
        private const double FirstStep = 0.35;

        /// <summary>He has not moved yet since he was stood here, and the first picture is composed for him (Stand.First).</summary>
        public bool AtFirst => _first;

        /// <summary>One frame (followcam.js update): <paramref name="now"/> real seconds, <paramref name="dt"/> s.</summary>
        public Orbit Update(Input input, double now, double dt)
        {
            if (!_ready)
            {
                // (the first picture: toward what it is composed on, before he has moved at all)
                double[] first = Now.First;
                if (first != null && Hypot(first[0] - input.Me[0], first[1] - input.Me[2]) < Now.FirstWithin) input.Facing = Math.Atan2(-(first[1] - input.Me[2]), first[0] - input.Me[0]);
                Place(input);
            }
            // (by the way he has gone: a man whose pace is set to a walk counts as moving while he lies still, and the first picture was over before it was seen)
            if (_first && (Now.First == null || Hypot(input.Me[0] - _stood[0], input.Me[2] - _stood[2]) > FirstStep)) _first = false;
            if (_first) input.Facing = Math.Atan2(-(Now.First[1] - input.Me[2]), Now.First[0] - input.Me[0]);
            dt = Math.Max(0, Math.Min(0.1, dt));
            double[] me = input.Me;
            if (dt > 0)
            {
                for (int axis = 0; axis <= 2; axis += 2)
                {
                    double raw = input.Velocity != null ? input.Velocity[axis] : (me[axis] - _last[axis]) / dt;
                    _velocity[axis] = LowPass(_velocity[axis], Math.Max(-12, Math.Min(12, raw)), VelocitySeconds, dt);
                }
                _last = (double[])me.Clone();
            }
            _lead = LowPass(_lead, input.Down ? 0 : LeadShare, VelocitySeconds, dt);
            double speed = Hypot(_velocity[0], _velocity[2]);
            double smooth = input.Down ? DownSeconds : AnchorSeconds;
            double[] ahead = LeadOf(smooth, speed);
            for (int axis = 0; axis < 3; axis++) _anchor[axis] = LowPass(_anchor[axis], me[axis] + ahead[axis], smooth, dt);
            _subjectY = LowPass(_subjectY, me[1], SubjectSeconds, dt);
            _subjectY = Math.Max(me[1] - SubjectMost, Math.Min(me[1] + SubjectMost, _subjectY));
            _room = LowPass(_room, Math.Max(0, Math.Min(1, (input.Room - RoomTo) / (RoomFrom - RoomTo))), RoomSeconds, dt);
            bool locked = input.Foe != null;
            if (locked)
            {
                if (_foe == null) _foe = (double[])input.Foe.Clone();
                for (int axis = 0; axis < 3; axis++) _foe[axis] = LowPass(_foe[axis], input.Foe[axis], AnchorSeconds, dt);
            }
            else _foe = null;
            ViewSpec view = Spec;
            var framed = locked ? LockFraming(_anchor, _foe, input.Aspect, _zoom, view) : default;
            bool running = input.Running && !locked && !input.Down;
            bool manual = now < (running ? Math.Min(_manualUntil, _lastLook + RunPause) : _manualUntil);
            double goalYaw;
            double followRate = 0;
            _following = running && !manual;
            if (_following)
            {
                goalYaw = RunFollowGoal(_yaw, input.Facing);
                followRate = RunFollowRate(input.Speed);
                _facing = BehindYaw(input.Facing);
                _goalYaw = goalYaw;
            }
            else if (locked)
            {
                goalYaw = framed.yaw;
                _facing = goalYaw;
            }
            else
            {
                if (!input.Down) _facing += Wrap(BehindYaw(input.Facing) - _facing) * (1 - Math.Exp(-dt / FacingSeconds));
                double off = Wrap(_facing - _goalYaw);
                double band = DeadBand * _room;
                if (Math.Abs(off) > band) _goalYaw = Wrap(_goalYaw + off - Math.Sign(off) * band);
                goalYaw = _goalYaw;
            }
            if (manual) goalYaw = _manualYaw;
            else if (!locked && !running && _wasManual)
            {
                _goalYaw = _facing;
                goalYaw = _goalYaw;
            }
            _wasManual = manual;
            // (`followRate || ...`: a rate of 0 is none)
            double rate = followRate != 0 && !double.IsNaN(followRate) ? followRate : locked ? LockTurnRate : input.Moving ? WalkTurnRate : TurnRate;
            double nearGoal = _yaw + Wrap(goalYaw - _yaw);
            if (!manual)
            {
                var (yaw, yawV) = Spring(_yaw, _yawV, nearGoal, rate, dt);
                if (dt > 0) _yaw += SoftCap((yaw - _yaw) / dt, TurnMost) * dt;
                _yawV = SoftCap(yawV, TurnMost);
            }
            if (speed > AheadStill * 0.5 && dt > 0)
            {
                double heading = Math.Atan2(-_velocity[2], _velocity[0]);
                double turning = !_hasHeading ? 0 : Wrap(heading - _heading) / dt;
                _turning = LowPass(_turning, Math.Max(-6, Math.Min(6, turning)), AheadHeadingSeconds, dt);
                _heading = heading;
                _hasHeading = true;
            }
            else
            {
                _turning = LowPass(_turning, 0, AheadHeadingSeconds, dt);
                if (speed <= AheadStill * 0.5) _hasHeading = false;
            }
            bool looksAhead = !locked && !input.Down && !manual && (input.Moving || running) && now >= _lastLook + AheadPause && _hasHeading;
            double intent = input.Intent != null ? Math.Atan2(-input.Intent[1], input.Intent[0]) : double.NaN;
            double lead = looksAhead ? -AheadLead(_heading, _turning, intent, speed) * (_reduced ? AheadReduced : 1) : 0;
            if (dt > 0)
            {
                double wantedSwing = Math.Max(-AheadRate, Math.Min(AheadRate, (lead - _ahead) / AheadSeconds));
                _aheadV += Math.Max(-AheadAccel * dt, Math.Min(AheadAccel * dt, wantedSwing - _aheadV));
                _ahead += _aheadV * dt;
            }
            double shown = _yaw + _ahead;
            double goalPitch = manual ? _manualPitch : locked ? framed.pitch : Now.Pitch + view.Raise;
            if (!manual) (_pitch, _pitchV) = Spring(_pitch, _pitchV, goalPitch, PitchRate, dt);
            double rightX = Math.Sin(shown), rightZ = -Math.Cos(shown);
            double across = input.Aspect * Math.Tan(Fov / 2 * Math.PI / 180);
            double wanted = locked ? framed.distance : Math.Max(Now.Distance, MinHalfWidth / across) * _zoom;
            if (!_hasDistance) { _distance = wanted; _hasDistance = true; }
            _high = LowPass(_high, input.Low || input.Down ? Now.LowAboveHips : Now.AboveHips, DownSeconds, dt);
            double shoulder = Math.Min(Now.Shoulder, _distance * across * ShoulderShare) * _room * view.Side;
            double height = _anchor[1] + _high;
            double[] goalTarget = locked ? (double[])framed.target.Clone() : new[] { _anchor[0] + rightX * shoulder, height, _anchor[2] + rightZ * shoulder };
            double[] led = LeadOf(2 / TargetRate, speed);
            for (int axis = 0; axis < 3; axis++) goalTarget[axis] += led[axis];
            if (_target == null) _target = (double[])goalTarget.Clone();
            for (int axis = 0; axis < 3; axis++) (_target[axis], _targetV[axis]) = Spring(_target[axis], _targetV[axis], goalTarget[axis], TargetRate, dt);
            (_distance, _distanceV) = Spring(_distance, _distanceV, wanted, DistanceRate, dt);
            return new Orbit
            {
                Target = (double[])_target.Clone(),
                Yaw = shown,
                Pitch = _pitch,
                Distance = _distance,
                Subject = new[] { me[0], _subjectY + _high, me[2] },
            };
        }

        private double[] LeadOf(double seconds, double speed)
        {
            double scale = _lead * Math.Min(seconds, LeadMost / Math.Max(speed, 1e-6));
            return new[] { _velocity[0] * scale, 0, _velocity[2] * scale };
        }

        /// <summary>The player turns the view (rad of yaw and pitch): kept until holdSeconds after the last of it.</summary>
        public void Look(double dyaw, double dpitch, double now, bool locked = false)
        {
            if (!_ready) return;
            // (who looks about has done with the first picture)
            if (dyaw != 0 || dpitch != 0) _first = false;
            _yaw += _ahead;
            _ahead = 0;
            _aheadV = 0;
            if (now >= _manualUntil || _following)
            {
                _manualYaw = _yaw;
                _manualPitch = _pitch;
            }
            _manualYaw += dyaw;
            _manualPitch = Math.Max(PitchMin, Math.Min(PitchMax, _manualPitch + dpitch));
            _yaw = _manualYaw;
            _pitch = _manualPitch;
            _yawV = 0;
            _pitchV = 0;
            _manualUntil = now + (locked ? LockHoldSeconds : HoldSeconds);
            _lastLook = now;
        }

        /// <summary>The player zooms: the distance times 1/ratio, within its limits. Kept.</summary>
        /// <summary>The player's zoom as it stands (1 as given, more farther back): the battle screen steps back while a formation is drawn up, and puts it as it was.</summary>
        public double Zoomed { get => _zoom; set => _zoom = Math.Max(ZoomMin, Math.Min(ZoomMax, value)); }

        public void Zoom(double ratio) => _zoom = Math.Max(ZoomMin, Math.Min(ZoomMax, _zoom / Math.Max(0.2, ratio)));

        /// <summary>The player's viewpoint by index in <see cref="Views"/> (an unknown one is the default). The view eases to it.</summary>
        public int SetView(int index)
        {
            _view = index >= 0 && index < Views.Length ? index : 0;
            return _view;
        }
    }
}
