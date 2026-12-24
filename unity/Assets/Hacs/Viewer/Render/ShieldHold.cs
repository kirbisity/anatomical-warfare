using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// What a shield is held by, drawn behind its board where the arm truly is (the page drew nothing there: a hand closed on air). A board with a boss is held
    /// by one grip across the hollow behind it: a bar in the fist, let into the board at its ends. The rest are worn on the arm: the same bar, or strap, in the
    /// fist, and a broad leather loop round the forearm. Only near the camera.
    /// </summary>
    public static class ShieldHold
    {
        /// <summary>The shields worn on the forearm by a loop: the knight's heater, the Spanish rodela, the Turkish, steppe and Arab round shields, the rattan
        /// tengpai, the chimalli. (The scutum, the late Roman oval, the Germanic round shield, the parma, the buckler and the Han board have the grip alone.)</summary>
        private static readonly HashSet<string> Strapped = new HashSet<string> { "heater", "rodela", "kalkan", "steppeShield", "turs", "roundShield", "chimalli" };

        /// <summary>As far from the camera as it is drawn (m).</summary>
        public const float Reach = 12f;
        private const float GripHalf = 0.065f, GripRound = 0.024f, StrapWide = 0.045f, StrapThick = 0.005f, ArmRound = 0.056f;
        private const int LoopSteps = 6;
        private static readonly Color32 Leather = new Color32(74, 48, 30, 255);

        public static bool Has(string kind) => kind != null && kind != "scissores" && kind != "riotShield";
        public static bool OnArm(string kind) => Strapped.Contains(kind);

        /// <summary>The pieces of one man's hold, each a unit cube's matrix, into <paramref name="batch"/>: his hand and elbow, the board's middle and which way it faces.</summary>
        public static void Add(InstanceBatch batch, string kind, Vector3 hand, Vector3 elbow, Vector3 centre, Vector3 facing)
        {
            if (facing.sqrMagnitude < 1e-6f) return;
            Vector3 out0 = facing.normalized;
            float gap = Vector3.Dot(centre - hand, out0);
            if (gap < 0f) { out0 = -out0; gap = -gap; }
            Vector3 fore = hand - elbow;
            float long1 = fore.magnitude;
            if (long1 < 0.05f || gap > 0.25f) return;
            fore /= long1;
            // (the bar lies across the fist: square to the forearm, along the board)
            Vector3 across = Vector3.Cross(out0, fore);
            if (across.sqrMagnitude < 0.04f) across = Vector3.Cross(out0, Vector3.up);
            across.Normalize();
            // (the fist's middle is a palm's length past the wrist's point)
            Vector3 fist = hand + fore * 0.055f;
            float deep = Mathf.Max(0.01f, Vector3.Dot(centre - fist, out0));
            Vector3 a = fist - across * GripHalf, b = fist + across * GripHalf;
            Bar(batch, a, b, out0, GripRound, GripRound);
            Bar(batch, a, a + out0 * deep, across, GripRound * 1.2f, GripRound * 0.8f);
            Bar(batch, b, b + out0 * deep, across, GripRound * 1.2f, GripRound * 0.8f);
            if (!OnArm(kind)) return;
            // the loop: from the board round the back of the forearm and down to the board again
            Vector3 at = elbow + fore * (long1 * 0.42f), side = Vector3.Cross(out0, fore).normalized, back = Vector3.Cross(side, fore).normalized;
            if (Vector3.Dot(back, out0) > 0f) back = -back;
            float board = Vector3.Dot(centre - at, out0);
            if (board < 0f || board > 0.3f) return;
            Vector3 last = at + side * ArmRound + out0 * board;
            for (int k = 0; k <= LoopSteps; k++)
            {
                float t = Mathf.PI * k / LoopSteps;
                Vector3 next = at + (side * Mathf.Cos(t) + back * Mathf.Sin(t)) * ArmRound;
                Bar(batch, last, next, fore, StrapWide, StrapThick);
                last = next;
            }
            Bar(batch, last, at - side * ArmRound + out0 * board, fore, StrapWide, StrapThick);
        }

        /// <summary>A flat bar from one point to another, <paramref name="wide"/> along <paramref name="broad"/>.</summary>
        private static void Bar(InstanceBatch batch, Vector3 from, Vector3 to, Vector3 broad, float wide, float thick)
        {
            Vector3 way = to - from;
            float length = way.magnitude;
            if (length < 1e-4f) return;
            batch.Add(Matrix4x4.TRS((from + to) * 0.5f, Quaternion.LookRotation(way / length, broad), new Vector3(thick, wide, length + 0.4f * thick)), Leather);
        }

        /// <summary>A unit cube with the props' colour and finish (white, its tint the batch's; rough, no metal).</summary>
        public static Mesh Cube()
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            foreach (Vector3 n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up, v = Vector3.Cross(n, u);
                int first = points.Count;
                foreach ((float x, float y) in new[] { (-0.5f, -0.5f), (0.5f, -0.5f), (0.5f, 0.5f), (-0.5f, 0.5f) }) { points.Add(n * 0.5f + u * x + v * y); normals.Add(n); }
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            var colours = new Color32[points.Count];
            var finish = new Vector2[points.Count];
            for (int i = 0; i < colours.Length; i++) { colours[i] = new Color32(255, 255, 255, 255); finish[i] = new Vector2(0.3f, 0f); }
            var mesh = new Mesh { name = "shield hold" };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.colors32 = colours;
            mesh.uv = finish;
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }
}
