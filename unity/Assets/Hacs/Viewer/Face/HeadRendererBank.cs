using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// (w4s, the renderer cut) The crowd's painted heads in one call a lattice, not one a template. A crowd man is nearly always his own template, so
    /// instancing by template drew one head a call (465 calls for 465 heads at custom500's busiest frame). Every painted head of a sex is the same
    /// coarse lattice and ears, the same triangles: only its points, normals, tangents and paint differ. So each template's vertices go once into a
    /// bank (a GPU buffer a lattice, at the template's slot), and every painted head of that lattice is drawn from one mesh of its triangles, instanced,
    /// each instance reading its own template's vertices at its slot (Hacs/Showcase/Face's _HEAD_BANK: SV_VertexID into _HeadBank). The vertices are
    /// the template mesh's own, so a head draws as before. Off where the face shader has no _HEAD_BANK (the parity look), with no graphics device, or
    /// with <c>-hacsHeadBank 0</c>; a template that does not fit a bank (a lattice of another shape, a full bank) is drawn by itself as before.
    /// </summary>
    public sealed partial class HeadRenderer
    {
        /// <summary>Whether the crowd's painted heads are drawn from banks (<c>-hacsHeadBank 0</c>: one call a template, as before).</summary>
        public static bool HeadBankOn = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsHeadBank") is int at && at >= 0 && at + 1 < global::Hacs.Prefs.EditorArgs.Get().Length
            ? global::Hacs.Prefs.EditorArgs.Get()[at + 1] != "0" : true;

        /// <summary>
        /// (w4x, the phone) A banked vertex, packed in 16 bytes (56 as floats): its point 16 bits an axis over its template's bounds, its normal
        /// octahedral 16 bits a component, its paint sRGB 10 bits a channel. No tangent: a painted head's surface normal is the vertex normal itself
        /// (HacsFaceSurf's painted path leaves the tangent-space normal at 0,0,1), so _HEAD_BANK derives one at right angles to the normal.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        internal struct BankVertex
        {
            public uint PointXY, PointZ, Normal, Colour;
        }

        private const int BankStride = 4 * sizeof(uint), BoundsStride = 4 * sizeof(float);

        /// <summary>The largest error the packing made (object space, metres; the normal's in degrees; the paint's in 8-bit sRGB steps) over the banked heads.</summary>
        public double BankPointError { get; private set; }
        public double BankNormalError { get; private set; }
        public double BankPaintError { get; private set; }

        private static uint Unit16(float v) => (uint)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(v) * 65535f), 0, 65535);

        /// <summary>A unit normal on the octahedron, each of its two components 16 bits (x low, y high).</summary>
        internal static uint Octahedral(Vector3 n)
        {
            float sum = Mathf.Abs(n.x) + Mathf.Abs(n.y) + Mathf.Abs(n.z);
            if (sum < 1e-12f) return Unit16(0.5f) | (Unit16(0.5f) << 16);
            float x = n.x / sum, y = n.y / sum;
            if (n.z < 0)
            {
                float ox = (1 - Mathf.Abs(y)) * (x >= 0 ? 1 : -1), oy = (1 - Mathf.Abs(x)) * (y >= 0 ? 1 : -1);
                x = ox; y = oy;
            }
            return Unit16(x * 0.5f + 0.5f) | (Unit16(y * 0.5f + 0.5f) << 16);
        }

        /// <summary>The shader's decoding of <see cref="Octahedral"/> (the error's measure).</summary>
        internal static Vector3 FromOctahedral(uint q)
        {
            float x = (q & 0xffff) / 65535f * 2 - 1, y = (q >> 16) / 65535f * 2 - 1;
            var n = new Vector3(x, y, 1 - Mathf.Abs(x) - Mathf.Abs(y));
            float t = Mathf.Clamp01(-n.z);
            n.x += n.x >= 0 ? -t : t;
            n.y += n.y >= 0 ? -t : t;
            return n.normalized;
        }

        /// <summary>One lattice's bank: its triangles' mesh, its templates' vertices one after another, and this frame's instances.</summary>
        internal sealed class Bank
        {
            public Mesh Mesh;
            public int Vertices, Capacity, Used;
            public int[] Triangles;
            public GraphicsBuffer Buffer, Bounds;
            /// <summary>Templates deposited since the last upload (their slots from <see cref="StagedFrom"/> on) and their vertices.</summary>
            public int Staged, StagedFrom;
            public BankVertex[] Staging = Array.Empty<BankVertex>();
            /// <summary>Each staged template's bounds: its least corner and its size (two rows a template).</summary>
            public Vector4[] BoundsStaging = Array.Empty<Vector4>();
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
            public readonly List<float> Slots = new List<float>();
        }

        private readonly List<Bank> _banks = new List<Bank>();
        private Material _bankMaterial;
        private MaterialPropertyBlock _bankBlock;
        private readonly float[] _slots = new float[InstanceBatch.MaxPerCall];
        // (the crowd's templates of each sex at the build: a bank's size)
        private readonly int[] _bankWants = new int[2];
        private static readonly int HeadBankId = Shader.PropertyToID("_HeadBank"), HeadSlotId = Shader.PropertyToID("_HeadSlot"),
            HeadBoundsId = Shader.PropertyToID("_HeadBounds"), HeadVerticesId = Shader.PropertyToID("_HeadVertices");

        /// <summary>The banks' templates and their calls in the last frame (the proof).</summary>
        public int BankedTemplates { get; private set; }
        public int BankCalls { get; private set; }
        /// <summary>The crowd's painted heads drawn in the last frame from their own template's mesh (no bank), their calls, and the photo heads' calls.</summary>
        public int PaintedCalls { get; private set; }
        public int PhotoCalls { get; private set; }

        /// <summary>(w4s) The last frame's head calls by kind, and the banks (the proof, RenderProbe).</summary>
        public string CallsSaid()
        {
            long bytes = 0;
            var sizes = new System.Text.StringBuilder();
            foreach (Bank bank in _banks)
            {
                bytes += (long)bank.Capacity * (bank.Vertices * BankStride + 2 * BoundsStride);
                sizes.Append(sizes.Length > 0 ? ", " : "").Append(bank.Used).Append('/').Append(bank.Capacity).Append(" of ").Append(bank.Vertices).Append(" vertices");
            }
            return "head calls " + Calls + " for " + Instances + " heads: banked " + BankCalls + ", painted alone " + PaintedCalls + ", photo " + PhotoCalls + ", leads "
                + (Calls - BankCalls - PaintedCalls - PhotoCalls) + "; hair " + HairCalls + " calls; banks " + _banks.Count + (_banks.Count > 0 ? " (" + sizes + ", "
                + (bytes / 1048576.0).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " MB; packing's largest error: point "
                + (BankPointError * 1000).ToString("F4", System.Globalization.CultureInfo.InvariantCulture) + " mm, normal " + BankNormalError.ToString("F4", System.Globalization.CultureInfo.InvariantCulture)
                + " deg, paint " + BankPaintError.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " of an 8-bit step)" : "");
        }

        /// <summary>Whether this renderer draws painted heads from banks: the painted material's shader has _HEAD_BANK, and there is a graphics device.</summary>
        private bool Banks()
        {
            if (_bankMaterial != null) return true;
            if (!HeadBankOn || _painted == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsInstancing) return false;
            Shader shader = _painted.shader;
            if (shader == null || !shader.keywordSpace.FindKeyword("_HEAD_BANK").isValid) return false;
            _bankMaterial = new Material(_painted) { name = _painted.name + " (head bank)", enableInstancing = true };
            _bankMaterial.EnableKeyword(new LocalKeyword(shader, "_HEAD_BANK"));
            _bankBlock = new MaterialPropertyBlock();
            return true;
        }

        /// <summary>A painted template's head put in its lattice's bank, from the arrays its mesh was made of (before they are given back); false when it fits none.</summary>
        private bool Deposit(HeadMesh head, HeadArrays a, bool female)
        {
            if (!head.Painted || head.HasFar || !Banks()) return false;
            int n = a.Points.Length;
            Bank bank = null;
            foreach (Bank b in _banks)
                if (b.Vertices == n && SameTriangles(b.Triangles, a.Near)) { bank = b; break; }
            if (bank == null)
            {
                // (a sex's lattice is one bank; a lattice of another shape is not expected: a few at most, the rest drawn alone)
                if (_banks.Count >= 4) return false;
                // (the crowd's templates of both sexes: their lattices may be the same)
                int wants = Math.Max(1, _bankWants[0] + _bankWants[1] - BankedTemplates);
                var mesh = UnityEngine.Object.Instantiate(head.Mesh);
                mesh.name = "head bank " + n;
                // (the batch is culled by its matrices times this: a little over one head's, for the others' shapes)
                Bounds bounds = head.Mesh.bounds;
                bounds.Expand(bounds.size * 0.25f);
                mesh.bounds = bounds;
                bank = new Bank
                {
                    Mesh = mesh, Vertices = n, Capacity = wants, Triangles = (int[])a.Near.Clone(),
                    Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, wants * n, BankStride) { name = "head bank " + n },
                    Bounds = new GraphicsBuffer(GraphicsBuffer.Target.Structured, wants * 2, BoundsStride) { name = "head bank bounds " + n },
                };
                _banks.Add(bank);
            }
            if (bank.Used >= bank.Capacity) return false;
            // (w4s: staged, and the frame's new slots, one after another, sent in one SetData before the banks are drawn: a SetData a template, 500 on
            // the frame the warm render made the crowd's heads, had Metal copy the whole buffer each time, seconds)
            int at = bank.Staged * n;
            if (bank.Staging.Length < at + n) Array.Resize(ref bank.Staging, Math.Max(at + n, Math.Min(bank.Capacity * n, Math.Max(2 * (at + n), 16 * n))));
            if (bank.BoundsStaging.Length < 2 * (bank.Staged + 1)) Array.Resize(ref bank.BoundsStaging, Math.Max(2 * (bank.Staged + 1), 2 * bank.BoundsStaging.Length));
            Vector3 low = a.Points[0], high = a.Points[0];
            for (int v = 1; v < n; v++) { low = Vector3.Min(low, a.Points[v]); high = Vector3.Max(high, a.Points[v]); }
            Vector3 size = Vector3.Max(high - low, new Vector3(1e-6f, 1e-6f, 1e-6f));
            bank.BoundsStaging[2 * bank.Staged] = low;
            bank.BoundsStaging[2 * bank.Staged + 1] = size;
            double pointError = BankPointError, normalError = BankNormalError, paintError = BankPaintError;
            for (int v = 0; v < n; v++)
            {
                Vector3 p = a.Points[v];
                uint qx = Unit16((p.x - low.x) / size.x), qy = Unit16((p.y - low.y) / size.y), qz = Unit16((p.z - low.z) / size.z);
                uint normal = Octahedral(a.Normals[v]);
                Color c = a.Colours[v];
                float r = Mathf.Clamp01(Mathf.LinearToGammaSpace(c.r)), g = Mathf.Clamp01(Mathf.LinearToGammaSpace(c.g)), b = Mathf.Clamp01(Mathf.LinearToGammaSpace(c.b));
                uint cr = (uint)Mathf.RoundToInt(r * 1023f), cg = (uint)Mathf.RoundToInt(g * 1023f), cb = (uint)Mathf.RoundToInt(b * 1023f);
                bank.Staging[at + v] = new BankVertex { PointXY = qx | (qy << 16), PointZ = qz, Normal = normal, Colour = cr | (cg << 10) | (cb << 20) };
                // (the error, as the shader decodes them)
                var back = new Vector3(low.x + size.x * (qx / 65535f), low.y + size.y * (qy / 65535f), low.z + size.z * (qz / 65535f));
                pointError = Math.Max(pointError, (back - p).magnitude);
                normalError = Math.Max(normalError, Vector3.Angle(FromOctahedral(normal), a.Normals[v]));
                paintError = Math.Max(paintError, Math.Max(Math.Abs(cr / 1023f - r), Math.Max(Math.Abs(cg / 1023f - g), Math.Abs(cb / 1023f - b))) * 255);
            }
            BankPointError = pointError; BankNormalError = normalError; BankPaintError = paintError;
            if (bank.Staged == 0) bank.StagedFrom = bank.Used;
            bank.Staged++;
            int slot = bank.Used++;
            head.Bank = bank;
            head.Slot = slot * n;
            BankedTemplates++;
            return true;
        }

        private static bool SameTriangles(int[] a, int[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>A painted head this frame: into its bank's instances, or its template's own list.</summary>
        private void QueuePainted(HeadMesh head, Matrix4x4 matrix)
        {
            if (head.Bank != null && HeadBankOn)
            {
                head.Bank.Matrices.Add(matrix);
                head.Bank.Slots.Add(head.Slot);
                return;
            }
            if (!_crowd.TryGetValue(head, out List<Matrix4x4> list)) _crowd[head] = list = new List<Matrix4x4>();
            list.Add(matrix);
        }

        private void DrawBanks()
        {
            foreach (Bank bank in _banks)
            {
                if (bank.Staged > 0)
                {
                    bank.Buffer.SetData(bank.Staging, 0, bank.StagedFrom * bank.Vertices, bank.Staged * bank.Vertices);
                    bank.Bounds.SetData(bank.BoundsStaging, 0, bank.StagedFrom * 2, bank.Staged * 2);
                    bank.Staged = 0;
                    // (a large staging, the load's, let go; the few a frame after keep a small one)
                    if (bank.Staging.Length > 32 * bank.Vertices) { bank.Staging = Array.Empty<BankVertex>(); bank.BoundsStaging = Array.Empty<Vector4>(); }
                }
                List<Matrix4x4> list = bank.Matrices;
                for (int from = 0; from < list.Count; from += InstanceBatch.MaxPerCall)
                {
                    int count = Math.Min(InstanceBatch.MaxPerCall, list.Count - from);
                    list.CopyTo(from, _matrices, 0, count);
                    bank.Slots.CopyTo(from, _slots, 0, count);
                    _bankBlock.SetBuffer(HeadBankId, bank.Buffer);
                    _bankBlock.SetBuffer(HeadBoundsId, bank.Bounds);
                    _bankBlock.SetFloat(HeadVerticesId, bank.Vertices);
                    _bankBlock.SetFloatArray(HeadSlotId, _slots);
                    if (DrawTap.Sink != null) for (int k = 0; k < count; k++) DrawTap.Sink.Rigid(bank.Mesh, 0, _matrices[k], "head:bank");
                    if (DrawParts.Heads) Graphics.DrawMeshInstanced(bank.Mesh, 0, _bankMaterial, _matrices, count, _bankBlock, ShadowCastingMode.On, true);
                    Instances += count;
                    Calls++;
                    BankCalls++;
                }
                list.Clear();
                bank.Slots.Clear();
            }
        }

        private void ReleaseBanks()
        {
            foreach (Bank bank in _banks)
            {
                bank.Buffer?.Release();
                bank.Bounds?.Release();
                Destroy(bank.Mesh);
            }
            _banks.Clear();
            BankedTemplates = 0;
            BankPointError = BankNormalError = BankPaintError = 0;
            _bankWants[0] = _bankWants[1] = 0;
        }
    }
}
