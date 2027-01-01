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
        // (round 11: keyed by value, not by a string made a piece a man a frame: 500 men made 90 KB of keys a frame)
        private readonly Dictionary<(string Man, int K, bool Open), InstanceBatch> _laid = new Dictionary<(string, int, bool), InstanceBatch>();
        private readonly Dictionary<(string Man, int K, bool Open), Mesh> _laidMeshes = new Dictionary<(string, int, bool), Mesh>();
        // (a tied hat's chin cords laid on a man's head, or on a crowd template's: their own small mesh, one a laid name and piece)
        private readonly Dictionary<(string Man, int K), InstanceBatch> _cords = new Dictionary<(string, int), InstanceBatch>();
        private readonly Dictionary<(string Man, int K), Mesh> _cordMeshes = new Dictionary<(string, int), Mesh>();
        private readonly Dictionary<(int Piece, string Paint), InstanceBatch> _painted = new Dictionary<(int, string), InstanceBatch>();
        // (a fitted piece's matrix, the head's times its fit, made into this each time)
        private readonly double[] _fitted = new double[16];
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
        public void Add(string man, in Matrix4x4 head, in Matrix4x4 hips, ulong hidden, ManFit fit, double[] headJs, bool headOnly = false, bool openTop = false)
            => AddPieces(PiecesOf(man), man, head, hips, hidden, fit, headJs, headOnly, openTop: openTop);

        /// <summary>
        /// Add a man by the pieces he wears (<paramref name="pieces"/>: indices into the file; the fit's slots follow their order), as <see cref="Add(string, in Matrix4x4, in Matrix4x4, ulong, ManFit, double[], bool)"/>.
        /// <paramref name="laidId"/> names his laid meshes (one man's: a look is worn by many). <paramref name="looks"/>, <paramref name="colours"/>: a look's pieces painted in his
        /// role colours (GV-UNITS N1: <see cref="HelmetLooks.Paint"/>), the meshes kept by <paramref name="paintKey"/> so men of the same colours share them.
        /// <paramref name="cords"/>: a tied hat's chin cords drawn where the fit laid them (<see cref="ManFit.CordLaid"/>); false, a man too far off for a cord of 3 mm to be seen.
        /// </summary>
        public void AddPieces(int[] pieces, string laidId, in Matrix4x4 head, in Matrix4x4 hips, ulong hidden, ManFit fit, double[] headJs, bool headOnly = false,
            HelmetLooks looks = null, int[] colours = null, string paintKey = null, bool openTop = false, bool cords = true)
        {
            for (int k = 0; k < pieces.Length; k++)
            {
                int piece = pieces[k];
                HelmetPiece p = _meshes.File.Pieces[piece];
                bool onHead = p.Anchor == HelmetMeshFile.AnchorHead;
                if (headOnly && !onHead) continue;
                if (((hidden >> _meshes.GroupOf(piece)) & 1UL) != 0) continue;
                Matrix4x4 at = onHead ? head : hips;
                if (onHead && fit?.Adjust != null && k < fit.Adjust.Length && fit.Adjust[k] != null) at = HelmetMeshes.ToUnity(HelmetFit.Multiply(headJs, fit.Adjust[k], _fitted));
                bool painted = looks != null && colours != null && looks.Painted(piece);
                InstanceBatch batch = fit?.Laid != null && k < fit.Laid.Length && fit.Laid[k] != null
                    ? Laid(laidId, k, piece, fit, painted ? looks.Paint(piece, colours) : null, openTop)
                    : painted ? Painted(piece, looks, colours, paintKey) : Batch(piece);
                batch.Add(at, White);
                // (its chin cords: laid in the head's frame, so on the head's own matrix)
                if (cords && onHead && fit?.CordLaid != null && k < fit.CordLaid.Length && fit.CordLaid[k] != null) Cords(laidId, k, piece, fit).Add(head, White);
            }
        }

        /// <summary>The meshes <see cref="AddPieces"/> would make for the man at his first draw (his head's pieces), made now; none drawn.</summary>
        public void Ready(int[] pieces, string laidId, ManFit fit, HelmetLooks looks, int[] colours, string paintKey, bool openTop)
        {
            for (int k = 0; k < pieces.Length; k++)
            {
                int piece = pieces[k];
                if (_meshes.File.Pieces[piece].Anchor != HelmetMeshFile.AnchorHead) continue;
                bool painted = looks != null && colours != null && looks.Painted(piece);
                if (fit?.Laid != null && k < fit.Laid.Length && fit.Laid[k] != null) Laid(laidId, k, piece, fit, painted ? looks.Paint(piece, colours) : null, openTop);
                else if (painted) Painted(piece, looks, colours, paintKey);
                else Batch(piece);
                if (fit?.CordLaid != null && k < fit.CordLaid.Length && fit.CordLaid[k] != null) Cords(laidId, k, piece, fit);
            }
        }

        private InstanceBatch Cords(string man, int k, int piece, ManFit fit)
        {
            var key = (man, k);
            if (_cords.TryGetValue(key, out InstanceBatch batch)) return batch;
            HelmetPiece cord = ChinCord.CordOf(_meshes.File.Pieces[piece]);
            Mesh mesh = HelmetMeshes.Make(cord, fit.CordLaid[k], fit.CordNormals[k]);
            // (casting no shadow: a 6 mm cord's is not seen, and a shadow pass a lead and a template is not worth it)
            batch = new InstanceBatch(mesh, _meshes.MaterialOf(piece), false);
            _cords[key] = batch;
            _cordMeshes[key] = mesh;
            _used.Add(batch);
            return batch;
        }

        private InstanceBatch Painted(int piece, HelmetLooks looks, int[] colours, string paintKey)
        {
            var key = (piece, paintKey);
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
            foreach (KeyValuePair<(string Man, int K, bool Open), InstanceBatch> pair in _laid) { _used.Remove(pair.Value); if (_laidMeshes.TryGetValue(pair.Key, out Mesh mesh)) UnityEngine.Object.DestroyImmediate(mesh); }
            _laid.Clear();
            _laidMeshes.Clear();
            foreach (KeyValuePair<(string Man, int K), InstanceBatch> pair in _cords) { _used.Remove(pair.Value); if (_cordMeshes.TryGetValue(pair.Key, out Mesh mesh)) UnityEngine.Object.DestroyImmediate(mesh); }
            _cords.Clear();
            _cordMeshes.Clear();
        }

        private InstanceBatch Laid(string man, int k, int piece, ManFit fit, HelmetPiece painted = null, bool openTop = false)
        {
            var key = (man, k, openTop);
            if (_laid.TryGetValue(key, out InstanceBatch batch)) return batch;
            HelmetPiece made = painted ?? _meshes.File.Pieces[piece];
            Mesh mesh = HelmetMeshes.Make(made, fit.Laid[k], fit.LaidNormals[k]);
            // (the Ming head wrap covers the topknot with its own cloth ball: not opened)
            if (openTop && made.Sheet != HeadWrap.Sheet) OpenCrown(mesh);
            batch = new InstanceBatch(mesh, painted != null ? _meshes.MaterialFor(painted) : _meshes.MaterialOf(piece), _shadows);
            _laid[key] = batch;
            _laidMeshes[key] = mesh;
            _used.Add(batch);
            return batch;
        }

        /// <summary>The crown's opening of a cloth wound below a topknot (lane hair 3; the Ming garrison's wrap, HairCards.BackHairHats), as a polar angle from the top.</summary>
        public const float CrownOpening = 0.42f;

        /// <summary>
        /// (lane hair 3) Open a laid cloth's crown: every point within <see cref="CrownOpening"/> of the top (about the head's centre) is drawn out to the
        /// opening's rim at its own azimuth, so the triangles there close to nothing and the topknot comes up through the hole. No index changes.
        /// </summary>
        public static void OpenCrown(Mesh mesh)
        {
            Vector3[] points = mesh.vertices;
            float cos = Mathf.Cos(CrownOpening), sin = Mathf.Sin(CrownOpening);
            // (the rim at the cloth's own radius just below the opening: a tall bulb over the knot, drawn out at its own radius, stood up as a wide cone)
            float rim = 0, below = Mathf.Cos(CrownOpening + 0.15f);
            for (int i = 0; i < points.Length; i++)
            {
                float m = points[i].magnitude;
                if (m > 1e-6f && points[i].y / m < cos && points[i].y / m >= below) rim = Mathf.Max(rim, m);
            }
            bool moved = false;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                float m = p.magnitude;
                if (m < 1e-6f || p.y / m < cos) continue;
                if (rim > 0) m = rim;
                Vector2 way = new Vector2(p.x, p.z);
                way = way.sqrMagnitude > 1e-12f ? way.normalized : Vector2.right;
                points[i] = new Vector3(way.x * sin * m, cos * m, way.y * sin * m);
                moved = true;
            }
            if (!moved) return;
            mesh.vertices = points;
            mesh.RecalculateBounds();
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
