using System;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The man played in the live duel (slice LS4), frame by frame as main.js plays him: the keys of the frame (<see cref="LiveKeys"/>) and the view
    /// of the camera as it was last placed go out with the tick (main.js boutCommand reads cameraView before the frame's camera moves), then the
    /// follow camera (<see cref="FollowCam"/>, followcam.js) is stepped from what the sidecar said of him (<see cref="LivePlayer"/>, main.js
    /// followCamera's input) and kept above the ground (render.js placeCamera with watchcam.js orbitAboveGround: 0.3 m clear, never steeper than
    /// 1.45 rad). No MonoBehaviour: <see cref="LiveWatch"/> runs it each frame, and the tests run it with no frame at all.
    /// </summary>
    public sealed class LivePad
    {
        /// <summary>watchcam.js WATCH_CAM clearance (m) and steepest (rad).</summary>
        public const double Clearance = 0.3, Steepest = 1.45;

        public LiveKeys Keys { get; } = new LiveKeys();
        /// <summary>
        /// (12-25) A proof's own heading in place of the camera's: [from east, from north, to east, to north] in the place's plan; the move keys then go by that
        /// line (forward is toward the point), whatever the camera shows. Null: the camera's view, as a person plays.
        /// </summary>
        public double[] Steer;
        public FollowCam Follow { get; } = new FollowCam();
        /// <summary>The ground's height at a Unity position (the place's: the director's GroundAt); null: flat at 0.</summary>
        public Func<Vector3, float> Ground;
        /// <summary>The camera's spring arm (cameraarm.js, slice LS3) and what is in its way (JS axes: the scenery's posts and walls, the Colosseum's oval); null world: nothing, as the page before its place is taken.</summary>
        public CameraArm Arm { get; } = new CameraArm();
        public ICameraWorld World;
        /// <summary>The share of the arm's length the scenery left it last frame (main.js armRoom): the follow camera comes in behind him when it is hemmed in.</summary>
        public double Room { get; private set; } = 1;
        /// <summary>How far the arm pulled the camera in last frame (m).</summary>
        public double Pulled { get; private set; }
        /// <summary>The man played (−1: watching).</summary>
        public int Player { get; private set; } = -1;
        public bool Played => Player >= 0;
        /// <summary>The camera has been placed on him at least once (<see cref="Eye"/> and <see cref="Target"/> hold).</summary>
        public bool Placed { get; private set; }
        /// <summary>The follow camera's orbit this frame (JS axes) after the ground's raise.</summary>
        public FollowCam.Orbit Orbit;
        /// <summary>Where the camera stands and what it looks at, in Unity's axes (z negated).</summary>
        public Vector3 Eye, Target;
        /// <summary>The picture's aspect (width over height) and vertical field of view (degrees: FOLLOW_CAM.fov).</summary>
        public double Aspect = 16.0 / 9.0;
        public static float Fov => (float)FollowCam.Fov;

        private double _eyeX, _eyeZ, _atX, _atZ;
        private bool _hasView;

        /// <summary>The farthest the floor the camera looks at is taken to be (m), when it looks level or up.</summary>
        public const float FarFloor = 200f;

        /// <summary>
        /// A watched battle's camera (the free or the battle camera): its view goes out with every tick as a played man's does, so the sim thinks by
        /// the AI's detail tiers about what the camera looks at. `at` is where its line of sight meets the floor (y 0), at most <see cref="FarFloor"/> m on.
        /// </summary>
        public void Watch(Vector3 eye, Vector3 forward)
        {
            float reach = forward.y < -1e-3f ? Mathf.Min(FarFloor, -eye.y / forward.y) : FarFloor;
            Look(eye, eye + forward * Mathf.Max(0.1f, reach));
        }

        /// <summary>
        /// The view of the camera drawn now, whatever it is, until the follow camera has been placed on him (a bout's first tick, a switch to Play
        /// from watching): main.js's cameraView reads the scene camera always, and a played man's command must have one (sim.js reads its stick).
        /// </summary>
        public void Look(Vector3 eye, Vector3 at)
        {
            if (Placed) return;
            _eyeX = eye.x; _eyeZ = SimDrawn.Z(eye.z);
            _atX = at.x; _atZ = SimDrawn.Z(at.z);
            _hasView = true;
        }

        /// <summary>A bout begun with <paramref name="player"/> played (−1: watched): the keys and the camera start again (main.js: a new bout resets the follow camera).</summary>
        public void Begin(int player)
        {
            Player = player;
            Keys.Clear();
            Follow.Reset();
            FollowCam.WithinHim = false;
            Placed = false;
        }

        /// <summary>Watch (−1) or Play (the man's id) switched mid-bout (main.js segmented('#modes')): sent with the next tick.</summary>
        /// <param name="wake">The man played fell and the player wakes as this one (main.js keepHandOff): his side keeps its orders.</param>
        public void Switch(int player, bool wake = false)
        {
            if (player == Player) return;
            Player = player;
            Keys.Forget();
            Keys.Play(player >= 0 ? player : (int?)null, wake);
            Follow.Reset();
            FollowCam.WithinHim = false;
            Placed = false;
        }

        /// <summary>
        /// One frame's tick out: the keys and the last placed camera's view with it (null JSON while watching and nothing is owed). Returns
        /// <see cref="ILiveHost.Tick"/>'s answer; what it could not carry waits for the next. The same JSON goes to either producer (B4: the sidecar's
        /// pad.mjs or the C#'s HostPad makes the keys into the command, the orders and the actions; nothing of the pad is here).
        /// </summary>
        public bool Tick(ILiveHost sim, double dt, double speed, double now)
        {
            if (_hasView)
            {
                double half = Math.Atan(Math.Tan(FollowCam.Fov / 2 * Math.PI / 180) * Aspect);
                double[] steer = Steer;
                if (steer != null) Keys.View(steer[0], steer[1], steer[2], steer[3], half);
                else Keys.View(_eyeX, _eyeZ, _atX, _atZ, half);
            }
            string keys = Keys.Json();
            // (the sound's ear rides the tick: HacsAudio, V1-audio)
            string json = Hacs.Viewer.Audio.HacsAudio.WithEar(keys);
            bool sent = sim.Tick(dt, speed, now, 0, json);
            if (sent && keys != null) Keys.Sent();
            return sent;
        }

        /// <summary>The follow camera stepped on him (<paramref name="dt"/> 0 while paused: it holds), from the sidecar's last word of him.</summary>
        public bool Step(LivePlayer me, double now, double dt)
        {
            if (!Played || me == null || me.Fighter != Player) return false;
            // (the camera works in the place's plan, as the page's did: the drawn world with its z turned over)
            var input = new FollowCam.Input
            {
                Me = new[] { me.MeX, me.MeY, Hacs.Sim.SimSpace.Plan(me.MeZ) },
                Facing = Hacs.Sim.SimSpace.Plan(me.Facing),
                Down = me.Is(LivePlayer.Down),
                Low = me.Is(LivePlayer.Crawling),
                Foe = me.HasFoe ? new[] { me.FoeX, me.FoeY, Hacs.Sim.SimSpace.Plan(me.FoeZ) } : null,
                Running = me.Is(LivePlayer.Running),
                Speed = Math.Sqrt(me.VelocityX * me.VelocityX + me.VelocityZ * me.VelocityZ),
                Velocity = new[] { me.VelocityX, 0, Hacs.Sim.SimSpace.Plan(me.VelocityZ) },
                Room = Room,
                Moving = me.Is(LivePlayer.Moving),
                Intent = me.HasIntent ? new[] { me.IntentX, Hacs.Sim.SimSpace.Plan(me.IntentZ) } : null,
                Aspect = Aspect,
            };
            StepOn(input, now, dt);
            return true;
        }

        /// <summary>
        /// The follow camera stepped on a man from <paramref name="input"/> (what <see cref="Step"/> reads from the sidecar for the man played; a watched battle card's
        /// chase reads it from the frames, ShowcaseDirector.ChaseCamera), kept above the ground and clear of the scenery; <see cref="Eye"/> and <see cref="Target"/> placed.
        /// </summary>
        public void StepOn(FollowCam.Input input, double now, double dt)
        {
            // (a story's man put somewhere new, as a waking after a death does: his camera begins there anew, with the first picture where it has one)
            if (FollowCam.Now.Room != null && _wasMe != null && CameraArm.Hypot(input.Me[0] - _wasMe[0], 0, input.Me[2] - _wasMe[2]) > CutJump) Follow.Reset();
            _wasMe = (double[])input.Me.Clone();
            Orbit = Follow.Update(input, now, dt);
            AboveGround();
            // (camerarig.js update: a cut, a look point that jumped more than CUT m since the frame before (a man put somewhere new, a respawn, a hand-off to the next
            // man of his side), starts the arm where it should be, not where it was: the walls round the last man left no deficit or turn on the next)
            bool cut = Cuts(Orbit.Target);
            if (cut) Arm.Reset();
            double[] eye = FollowCam.OrbitCamera(Orbit.Target, Orbit.Yaw, Orbit.Pitch, Orbit.Distance);
            FollowCam.Stand stand = FollowCam.Now;
            if (stand.Room != null) { InRoom(stand, eye, cut, dt); return; }
            FollowCam.WithinHim = false;
            // then clear of the scenery (camerarig.js update): pulled in along its line, round a corner or up and over, from the man's chest; the player's own turn only shortens
            CameraArm.Result arm = Arm.Solve(new CameraArm.Input { Target = Orbit.Target, Subject = Orbit.Subject, Yaw = Orbit.Yaw, Pitch = Orbit.Pitch, Distance = Orbit.Distance }, World, dt, Follow.WasManual || FollowCam.Now.OnlyNearer);
            eye = arm.Position;
            Pulled = arm.Pulled;
            Room = arm.Distance / Math.Max(1e-6, arm.Distance + arm.Pulled);
            Stood(eye, Orbit.Target);
        }

        private void Stood(double[] eye, double[] at)
        {
            _eyeX = eye[0]; _eyeZ = Hacs.Sim.SimSpace.Plan(eye[2]);
            _atX = at[0]; _atZ = Hacs.Sim.SimSpace.Plan(at[2]);
            Eye = new Vector3((float)eye[0], (float)eye[1], (float)-eye[2]);
            Target = new Vector3((float)at[0], (float)at[1], (float)-at[2]);
            Placed = true;
            _hasView = true;
        }

        // The eye kept in his room (Stand.Room): moved where there is room, and looking the way it was to look; before he first moves, the composed first picture, and then from it into his own.
        private void InRoom(FollowCam.Stand stand, double[] wanted, bool cut, double dt)
        {
            double[] at = Orbit.Target, eye = stand.Room.Stand(Orbit.Subject, wanted, cut, dt) ?? wanted;
            double[] way = Way(wanted, at);
            Pulled = CameraArm.Hypot(eye[0] - wanted[0], eye[1] - wanted[1], eye[2] - wanted[2]);
            Room = 1;
            if (stand.FirstEye != null && stand.FirstAim != null)
            {
                _firstShare = Follow.AtFirst ? 1 : Math.Max(0, _firstShare - dt / Math.Max(0.01, stand.FirstSeconds));
                if (_firstShare > 0)
                {
                    double share = _firstShare * _firstShare * (3 - 2 * _firstShare);
                    double[] first = Way(stand.FirstEye, stand.FirstAim);
                    for (int k = 0; k < 3; k++) { eye[k] += (stand.FirstEye[k] - eye[k]) * share; way[k] += (first[k] - way[k]) * share; }
                    if (share < 1) eye = stand.Room.Held(Orbit.Subject, eye);
                }
            }
            FollowCam.WithinHim = stand.Room.Within(eye);
            Tilt(way, eye, _firstShare > 0 || FollowCam.WithinHim, dt);
            Stood(eye, new[] { eye[0] + way[0] * 2, eye[1] + way[1] * 2, eye[2] + way[2] * 2 });
        }

        private double _firstShare, _tilt;

        // Close over him, where a corner has left it no other place, it looks down as far as he needs to be in the picture's lower part, and no farther: he is to know where he is. (rad; the picture is 50 degrees high.)
        private const double InPicture = 20 * Math.PI / 180, TiltMost = 50 * Math.PI / 180, TiltRate = 4;
        private void Tilt(double[] way, double[] eye, bool none, double dt)
        {
            double[] to = Way(eye, Orbit.Subject);
            double angle = Math.Acos(Math.Max(-1, Math.Min(1, way[0] * to[0] + way[1] * to[1] + way[2] * to[2])));
            double wanted = none || to[1] > way[1] ? 0 : Math.Max(0, Math.Min(TiltMost, angle - InPicture));
            // (a shoulder's breadth to the side is no reason to look down)
            if (wanted < 0.06) wanted = 0;
            _tilt += (wanted - _tilt) * (1 - Math.Exp(-Math.Max(0, dt) * TiltRate));
            if (_tilt < 1e-4) return;
            double flat = Math.Max(1e-6, Math.Sqrt(way[0] * way[0] + way[2] * way[2])), pitch = Math.Atan2(way[1], flat) - _tilt;
            double x = way[0] / flat, z = way[2] / flat;
            way[0] = x * Math.Cos(pitch); way[1] = Math.Sin(pitch); way[2] = z * Math.Cos(pitch);
        }

        private static double[] Way(double[] from, double[] to)
        {
            double x = to[0] - from[0], y = to[1] - from[1], z = to[2] - from[2], length = Math.Max(1e-6, CameraArm.Hypot(x, y, z));
            return new[] { x / length, y / length, z / length };
        }

        /// <summary>camerarig.js CUT (m): a look point further than this from where it was a frame before has been put somewhere (no man moves 2 m in a frame).</summary>
        public const double CutJump = 2;

        private double[] _lastAt, _wasMe;

        // camerarig.js update's `jumped`: the look point moved more than CutJump m since the last step (the first step is no cut: the arm is not ready yet)
        private bool Cuts(double[] at)
        {
            bool jumped = _lastAt != null && CameraArm.Hypot(at[0] - _lastAt[0], at[1] - _lastAt[1], at[2] - _lastAt[2]) > CutJump;
            _lastAt ??= new double[3];
            _lastAt[0] = at[0]; _lastAt[1] = at[1]; _lastAt[2] = at[2];
            return jumped;
        }

        // watchcam.js orbitAboveGround: the pitch raised until the camera is `clearance` over the ground under it (a few passes for a slope)
        private void AboveGround()
        {
            double distance = Orbit.Distance;
            if (!(distance > 0)) return;
            double[] t = Orbit.Target;
            double pitch = Orbit.Pitch;
            bool raised = false;
            for (int pass = 0; pass < 4; pass++)
            {
                double outward = Math.Cos(pitch) * distance;
                double x = t[0] + Math.Cos(Orbit.Yaw) * outward, z = t[2] + Math.Sin(Orbit.Yaw) * outward;
                double camera = t[1] + Math.Sin(pitch) * distance;
                double floor = Math.Max(0, Ground != null ? Ground(new Vector3((float)x, 0, (float)-z)) : 0) + Clearance;
                if (camera >= floor - 1e-6) break;
                double lowest = Math.Asin(Math.Max(-1, Math.Min(1, (floor - t[1]) / distance)));
                pitch = Math.Min(Steepest, Math.Max(pitch, lowest) + 1e-4);
                raised = true;
            }
            if (raised) Orbit.Pitch = Math.Max(Orbit.Pitch, pitch);
        }
    }
}
