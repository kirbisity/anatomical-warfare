using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// Where a night fight's torches stand: on a ring about the men, clear of them and of their way, and there they stay, stuck in the ground. One the men have left behind is
    /// planted again ahead of them once nobody sees it go. (They were set on the ring every frame, and went along beside a marching column.)
    /// </summary>
    public sealed class TorchPosts
    {
        /// <summary>How far outside the ring (m) a torch is left behind, how far it is moved though it is seen, and the middle's leap in a frame that is a seek and not a walk.</summary>
        public const float Behind = 7f, FarBehind = 30f, Leap = 6f;
        private const int Places = 24;

        public readonly List<Vector3> At = new List<Vector3>();
        private Vector3 _middle;

        /// <summary>
        /// The posts for <paramref name="count"/> torches about <paramref name="middle"/>, <paramref name="men"/> the men on their feet (flat). <paramref name="eye"/> and <paramref name="look"/>:
        /// the camera's, what it may see being a wide cone before it.
        /// </summary>
        public void Update(Vector3 middle, float radius, int count, List<Vector3> men, Vector3 eye, Vector3 look)
        {
            bool anew = At.Count != count || Far(middle, _middle) > Leap;
            _middle = middle;
            if (anew)
            {
                At.Clear();
                Vector3 along = Along(middle, men);
                for (int i = 0; i < count; i++)
                {
                    float angle = (i + 0.5f) * Mathf.PI * 2f / Mathf.Max(1, count) + 0.6f;
                    At.Add(Best(middle, radius, men, along, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)), -1, eye, look, false));
                }
                return;
            }
            for (int i = 0; i < At.Count; i++)
            {
                float past = Far(At[i], middle) - radius;
                if (past > FarBehind || past > Behind && !Seen(At[i], eye, look)) At[i] = Best(middle, radius, men, Along(middle, men), Unit(middle - At[i]), i, eye, look, true);
            }
        }

        /// <summary>Whether the camera may see a post at <paramref name="at"/>: within 60 degrees of where it looks, or right beside it.</summary>
        public static bool Seen(Vector3 at, Vector3 eye, Vector3 look)
        {
            Vector3 to = at - eye;
            to.y = 0f;
            look.y = 0f;
            return to.sqrMagnitude < 4f || Vector3.Dot(to.normalized, look.normalized) > 0.5f;
        }

        // The best of the places round the ring for torch `self` (-1: a new one): toward `want`, clear of the men and of the lines they stand and march along, apart from the other torches.
        private Vector3 Best(Vector3 middle, float radius, List<Vector3> men, Vector3 along, Vector3 want, int self, Vector3 eye, Vector3 look, bool unseen)
        {
            Vector3 best = middle;
            float most = float.NegativeInfinity;
            for (int k = 0; k < Places; k++)
            {
                float angle = k * Mathf.PI * 2f / Places;
                Vector3 way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)), at = middle + way * radius;
                float near = 3f, beside = 1.5f, apart = 8f;
                for (int i = 0; i < men.Count; i++)
                {
                    Vector3 d = at - men[i];
                    near = Mathf.Min(near, Mathf.Sqrt(d.x * d.x + d.z * d.z));
                    beside = Mathf.Min(beside, Mathf.Abs(d.x * along.z - d.z * along.x));
                }
                for (int i = 0; i < At.Count; i++) if (i != self) apart = Mathf.Min(apart, Far(at, At[i]));
                float score = 2f * near + 2f * beside + 0.5f * apart + 2f * Vector3.Dot(way, want) - (unseen && Seen(at, eye, look) ? 4f : 0f);
                if (score > most) { most = score; best = at; }
            }
            return best;
        }

        // The way the men are drawn out: from their middle to the man farthest from it.
        private static Vector3 Along(Vector3 middle, List<Vector3> men)
        {
            Vector3 along = Vector3.right;
            float most = 0f;
            for (int i = 0; i < men.Count; i++) { float d = Far(men[i], middle); if (d > most) { most = d; along = Unit(men[i] - middle); } }
            return along;
        }

        private static float Far(Vector3 a, Vector3 b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));
        private static Vector3 Unit(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.right; }
    }
}
