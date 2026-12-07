using System;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// The soft flesh's dent under a blow (slice V3d; the page's src/soft.js SoftShell and render.js showImpact). The page makes every vertex of a man's skin a damped
    /// spring about its rest place: a blow that lands sets the vertices round the struck point moving inward (soft.js dentLocal: a velocity of depth x omega x the
    /// falloff exp(-d^2 / spread^2) of the distance in the bind pose), and the spring rings it out and back (update). The springs are linear and each vertex is its own,
    /// so a dent's motion at a vertex is its falloff times one curve of time, the spring's answer to that first velocity:
    /// <c>x(t) = -(depth x omega / omega_d) exp(-zeta omega t) sin(omega_d t)</c>, omega_d = omega sqrt(1 - zeta^2), and several blows add. That curve is
    /// <see cref="Offset"/>; the shader moves each vertex along its rest normal by the sum over the man's last blows (HacsUrp.hlsl, <c>_HacsDents</c>: a blow's point
    /// in the mesh's rest space and its offset now). The page steps the same spring at the frame's rate (semi-implicit Euler); this is what it steps toward.
    /// <para>The flesh's firmness is the page's (body.js fleshFirmness, the trunk's muscle against its fat): firm muscle rings fast and shallow, fat slow and deep.
    /// The record carries no struck part, so the bone the point is carried back to the bind pose through is the one whose length it lies nearest (the page: the bone
    /// of the event's target; of the trunk's three the nearest). A blow stopped on a shield has its point on the shield, a spread or more from the skin: its falloff
    /// leaves nothing, as the page leaves a shield's blows out. The head's shell (face.js) is not this slice's.</para>
    /// </summary>
    public sealed class FleshDent
    {
        // soft.js SOFT
        public const double OmegaFirm = 34, OmegaSoft = 15, Damping = 0.22, DentPerImpulse = 0.0016, MaxDent = 0.05, Spread = 0.09;
        /// <summary>The blows a man's skin shows at once (the shader's array), and how long one is followed (s: by then the softest flesh's ring is under a tenth of a millimetre).</summary>
        public const int Most = 4;
        public const double Lasts = 2.5;

        /// <summary>body.js :1203 fleshFirmness of the trunk: clamp(muscle / (muscle + fat x 1.6 + 1e-6), 0.2, 1).</summary>
        public static double Firmness(BodyRecord body)
        {
            double muscle = body.Muscle(BodyRecord.TrunkSegment), fat = body.Fat(BodyRecord.TrunkSegment);
            return Math.Min(1, Math.Max(0.2, muscle / (muscle + fat * 1.6 + 1e-6)));
        }

        /// <summary>soft.js SoftShell: omega = omegaSoft + (omegaFirm - omegaSoft) x firmness.</summary>
        public static double Omega(double firmness) => OmegaSoft + (OmegaFirm - OmegaSoft) * firmness;

        /// <summary>soft.js dentLocal: depth = min(maxDent, impulse x dentPerImpulse x (1.6 - firmness)) (m).</summary>
        public static double Depth(double impulse, double firmness) => Math.Min(MaxDent, impulse * DentPerImpulse * (1.6 - firmness));

        /// <summary>The offset along the normal (m; inward is negative) at a dent's very point, <paramref name="t"/> seconds after a blow of <paramref name="impulse"/> N s.</summary>
        public static double Offset(double impulse, double firmness, double t)
        {
            if (t < 0 || t > Lasts) return 0;
            double omega = Omega(firmness), ringing = omega * Math.Sqrt(1 - Damping * Damping);
            return -(Depth(impulse, firmness) * omega / ringing) * Math.Exp(-Damping * omega * t) * Math.Sin(ringing * t);
        }

        // ---- the men's blows, followed through a fight

        private struct Blow { public Vector3 Rest; public float Impulse, Seconds; }
        private Blow[][] _blows = new Blow[0][];
        private int[] _next = new int[0];
        private double[] _firmness = new double[0];
        private Vector4[][] _rows = new Vector4[0][];
        private int _event;
        private float _seen = -1f;
        private IFrameSource _source;
        /// <summary>Blows taken into the skin so far (the proof's count).</summary>
        public int Taken { get; private set; }
        /// <summary>The deepest offset drawn this frame (m, positive inward).</summary>
        public float DeepestNow { get; private set; }
        /// <summary>The deepest offset drawn in any frame so far (m, positive inward: the proof's).</summary>
        public float DeepestEver { get; private set; }

        private static readonly int[] Bones =
        {
            Rig.Pelvis, Rig.Spine, Rig.Chest, Rig.LUpperArm, Rig.LForearm, Rig.RUpperArm, Rig.RForearm, Rig.LThigh, Rig.LShin, Rig.RThigh, Rig.RShin,
        };

        /// <summary>
        /// Take the events up to <paramref name="seconds"/> of the fight (a blow landed or stopped: main.js :2410) and hand each lofted man's rows to the renderer.
        /// The men are posed as the frame drawn: a blow is carried to the bind pose by the pose it is first seen in.
        /// </summary>
        public void Update(IFrameSource source, BodyRenderer bodies, float seconds)
        {
            if (source == null || bodies == null) return;
            int men = source.FighterCount;
            if (source != _source || seconds < _seen || _blows.Length != men)
            {
                _source = source;
                _blows = new Blow[men][]; _next = new int[men]; _firmness = new double[men]; _rows = new Vector4[men][];
                for (int i = 0; i < men; i++)
                {
                    _blows[i] = new Blow[Most];
                    for (int k = 0; k < Most; k++) _blows[i][k].Seconds = -1000f;
                    _rows[i] = new Vector4[Most];
                    BodyRecord body = source.Fighter(i).Body;
                    _firmness[i] = body != null ? Firmness(body) : 1;
                }
                // (a fight joined part way, or wound back: the blows of the last moments are not shown again from a pose they were not struck in)
                _event = 0;
                var all = source.Events;
                while (_event < all.Count && all[_event].Frame * source.FrameSeconds <= seconds) _event++;
            }
            _seen = seconds;
            var events = source.Events;
            for (; _event < events.Count && events[_event].Frame * source.FrameSeconds <= seconds; _event++)
            {
                FightEvent e = events[_event];
                if (e.Kind != "landed" && e.Kind != "blocked") continue;
                int man = e.B;
                if (man < 0 || man >= men || e.Point.sqrMagnitude < 1e-8f || e.Impulse <= 0f) continue;
                BoneFrame[] frames = bodies.FramesOf(man);
                LoftMesh loft = bodies.LoftOf(man);
                if (frames == null || loft == null || loft.BindFrames == null) continue;
                _blows[man][_next[man]] = new Blow { Rest = ToRest(frames, loft.BindFrames, e.Point), Impulse = e.Impulse, Seconds = e.Frame * source.FrameSeconds };
                _next[man] = (_next[man] + 1) % Most;
                Taken++;
            }
            float deepest = 0f;
            for (int i = 0; i < men; i++)
            {
                if (!bodies.Lofted(i)) continue;
                for (int k = 0; k < Most; k++)
                {
                    Blow b = _blows[i][k];
                    float offset = (float)Offset(b.Impulse, _firmness[i], seconds - b.Seconds);
                    _rows[i][k] = new Vector4(b.Rest.x, b.Rest.y, b.Rest.z, offset);
                    deepest = Mathf.Max(deepest, -offset);
                }
                bodies.SetDents(i, _rows[i]);
            }
            DeepestNow = deepest;
            if (deepest > DeepestEver) DeepestEver = deepest;
        }

        /// <summary>
        /// render.js showImpact: the world's point carried back to the bind pose through a bone (<c>fromFrame(bindFrames[bone], toFrame(frames[bone], point))</c>), here the
        /// bone whose length the point lies nearest. The point is Unity's (z mirrored), the frames the JS world's; the answer is the mesh's rest space (z mirrored again).
        /// </summary>
        public static Vector3 ToRest(BoneFrame[] frames, BoneFrame[] bind, Vector3 point)
        {
            var p = new D3(point.x, point.y, -point.z);
            int best = Rig.Chest;
            double least = double.MaxValue;
            foreach (int bone in Bones)
            {
                D3 along = D3.Sub(frames[bone].End, frames[bone].Origin), to = D3.Sub(p, frames[bone].Origin);
                double length2 = D3.Dot(along, along);
                double t = length2 > 1e-12 ? Math.Min(1, Math.Max(0, D3.Dot(to, along) / length2)) : 0;
                D3 off = D3.Sub(to, D3.Scale(along, t));
                double d = D3.Dot(off, off);
                if (d < least) { least = d; best = bone; }
            }
            D3 local = D3.Sub(p, frames[best].Origin);
            double x = D3.Dot(local, frames[best].X), y = D3.Dot(local, frames[best].Y), z = D3.Dot(local, frames[best].Z);
            BoneFrame b = bind[best];
            return new Vector3(
                (float)(b.Origin.X + b.X.X * x + b.Y.X * y + b.Z.X * z),
                (float)(b.Origin.Y + b.X.Y * x + b.Y.Y * y + b.Z.Y * z),
                -(float)(b.Origin.Z + b.X.Z * x + b.Y.Z * y + b.Z.Z * z));
        }
    }
}
