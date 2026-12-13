using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// Draws the helmets, plumes, crests and scabbards as the JS page does (slice G4-W2): the page's own meshes (<see cref="HelmetMeshes"/>), one instanced batch a piece,
    /// each carried by the matrix of what it hangs from (<see cref="HelmetPlacement"/>: the head group's, the hips' group's). A man is drawn by his key ("duel/0": the pieces
    /// helmetbake.mjs baked for him); a man the file has no pieces for is left to <see cref="FigureRenderer"/>'s helm ellipsoid.
    /// </summary>
    public sealed class HelmetRenderer
    {
        private readonly HelmetMeshes _meshes;
        private readonly bool _shadows;
        private readonly InstanceBatch[] _batches;
        private readonly List<InstanceBatch> _used = new List<InstanceBatch>();
        private readonly Dictionary<string, int[]> _pieces = new Dictionary<string, int[]>();
        private readonly Dictionary<string, InstanceBatch> _laid = new Dictionary<string, InstanceBatch>();
        private readonly Dictionary<string, Mesh> _laidMeshes = new Dictionary<string, Mesh>();
        private readonly Dictionary<string, InstanceBatch> _painted = new Dictionary<string, InstanceBatch>();
        private static readonly int[] None = new int[0];
        private static readonly Color32 White = new Color32(255, 255, 255, 255);

        public HelmetRenderer(HelmetMeshes meshes, bool castShadows = true)
        {
            _meshes = meshes;
            _shadows = castShadows;
            _batches = new InstanceBatch[meshes.Count];
            var lists = new Dictionary<string, List<int>>();
            for (int i = 0; i < meshes.Count; i++)
            {
                string man = meshes.File.Pieces[i].Man;
                if (!lists.TryGetValue(man, out List<int> list)) lists[man] = list = new List<int>();
                list.Add(i);
            }
            foreach (KeyValuePair<string, List<int>> entry in lists) _pieces[entry.Key] = entry.Value.ToArray();
        }

        /// <summary>Instances drawn in the last frame, and the draw calls they took.</summary>
        public int Instances { get; private set; }
        public int Calls { get; private set; }

        public HelmetMeshes Meshes => _meshes;

        /// <summary>Whether the file has pieces baked for this man.</summary>
        public bool Has(string man) => _pieces.ContainsKey(man);

        /// <summary>The indices of the man's pieces in the file (empty for a man it has none for).</summary>
        public int[] PiecesOf(string man) => _pieces.TryGetValue(man, out int[] pieces) ? pieces : None;

        public void Begin()
        {
            Instances = 0;
            Calls = 0;
            for (int i = 0; i < _used.Count; i++) _used[i].ResetStats();
        }

        /// <summary>
        /// Add a man: his head group's matrix and his hips' (<see cref="HelmetMeshes.ToUnity"/> of <see cref="HelmetPlacement"/>'s), and a mask of the groups not to draw
        /// (bit <see cref="HelmetMeshes.GroupOf"/>: a plume knocked off, a hilt while its weapon is in his hand).
        /// </summary>
        public void Add(string man, in Matrix4x4 head, in Matrix4x4 hips, ulong hidden = 0)
        {
            int[] pieces = PiecesOf(man);
            for (int k = 0; k < pieces.Length; k++)
            {
                int piece = pieces[k];
                if (((hidden >> _meshes.GroupOf(piece)) & 1UL) != 0) continue;
                Batch(piece).Add(_meshes.File.Pieces[piece].Anchor == HelmetMeshFile.AnchorHead ? head : hips, White);
            }
        }

        /// <summary>
        /// Add a man fitted to his head (HelmetFit, slice G4-W2b): each of his head pieces rides <paramref name="headJs"/> (the head group's matrix in the JS's axes) times its own fit matrix
        /// (the lift, the widening, the mask drawn out), and a piece the fit laid over the head (a soft cloth) is drawn from its laid mesh. <paramref name="headOnly"/>: a crowd man on his
        /// template's pieces has no hips here.
        /// </summary>
        public void Add(string man, in Matrix4x4 head, in Matrix4x4 hips, ulong hidden, ManFit fit, double[] headJs, bool headOnly = false)
            => AddPieces(PiecesOf(man), man, head, hips, hidden, fit, headJs, headOnly);

        /// <summary>
        /// Add a man by the pieces he wears (<paramref name="pieces"/>: indices into the file; the fit's slots follow their order), as <see cref="Add(string, in Matrix4x4, in Matrix4x4, ulong, ManFit, double[], bool)"/>.
        /// <paramref name="laidId"/> names his laid meshes (one man's: a look is worn by many). <paramref name="looks"/>, <paramref name="colours"/>: a look's pieces painted in his
        /// role colours (GV-UNITS N1: <see cref="HelmetLooks.Paint"/>), the meshes kept by <paramref name="paintKey"/> so men of the same colours share them.
        /// </summary>
        public void AddPieces(int[] pieces, string laidId, in Matrix4x4 head, in Matrix4x4 hips, ulong hidden, ManFit fit, double[] headJs, bool headOnly = false,
            HelmetLooks looks = null, int[] colours = null, string paintKey = null)
        {
            for (int k = 0; k < pieces.Length; k++)
            {
                int piece = pieces[k];
                HelmetPiece p = _meshes.File.Pieces[piece];
                bool onHead = p.Anchor == HelmetMeshFile.AnchorHead;
                if (headOnly && !onHead) continue;
                if (((hidden >> _meshes.GroupOf(piece)) & 1UL) != 0) continue;
                Matrix4x4 at = onHead ? head : hips;
                if (onHead && fit?.Adjust != null && k < fit.Adjust.Length && fit.Adjust[k] != null) at = HelmetMeshes.ToUnity(HelmetFit.Multiply(headJs, fit.Adjust[k]));
                bool painted = looks != null && colours != null && looks.Painted(piece);
                InstanceBatch batch = fit?.Laid != null && k < fit.Laid.Length && fit.Laid[k] != null
                    ? Laid(laidId, k, piece, fit, painted ? looks.Paint(piece, colours) : null)
                    : painted ? Painted(piece, looks, colours, paintKey) : Batch(piece);
                batch.Add(at, White);
            }
        }

        private InstanceBatch Painted(int piece, HelmetLooks looks, int[] colours, string paintKey)
        {
            string key = piece + "#" + paintKey;
            if (_painted.TryGetValue(key, out InstanceBatch batch)) return batch;
            HelmetPiece p = looks.Paint(piece, colours);
            batch = new InstanceBatch(HelmetMeshes.Make(p), _meshes.MaterialFor(p), _shadows);
            _painted[key] = batch;
            _used.Add(batch);
            return batch;
        }

        /// <summary>Forget the meshes made for laid pieces (the men or the head changed).</summary>
        public void ForgetLaid()
        {
            foreach (KeyValuePair<string, InstanceBatch> pair in _laid) { _used.Remove(pair.Value); if (_laidMeshes.TryGetValue(pair.Key, out Mesh mesh)) UnityEngine.Object.DestroyImmediate(mesh); }
            _laid.Clear();
            _laidMeshes.Clear();
        }

        private InstanceBatch Laid(string man, int k, int piece, ManFit fit, HelmetPiece painted = null)
        {
            string key = man + "#" + k;
            if (_laid.TryGetValue(key, out InstanceBatch batch)) return batch;
            Mesh mesh = HelmetMeshes.Make(painted ?? _meshes.File.Pieces[piece], fit.Laid[k], fit.LaidNormals[k]);
            batch = new InstanceBatch(mesh, painted != null ? _meshes.MaterialFor(painted) : _meshes.MaterialOf(piece), _shadows);
            _laid[key] = batch;
            _laidMeshes[key] = mesh;
            _used.Add(batch);
            return batch;
        }

        public void End()
        {
            for (int i = 0; i < _used.Count; i++)
            {
                InstanceBatch batch = _used[i];
                batch.Flush();
                Instances += batch.Drawn;
                Calls += batch.Calls;
            }
        }

        private InstanceBatch Batch(int piece)
        {
            InstanceBatch batch = _batches[piece];
            if (batch == null)
            {
                batch = _batches[piece] = new InstanceBatch(_meshes.Get(piece), _meshes.MaterialOf(piece), _shadows);
                _used.Add(batch);
            }
            return batch;
        }
    }
}
