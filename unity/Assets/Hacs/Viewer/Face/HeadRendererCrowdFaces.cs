using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Hacs.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// (crowd faces) A crowd man near the camera gets his template's photo head, as a lead's (the face's albedo, relief and fine maps on the full lattice),
    /// in place of the coarse head painted from the face's thumbnail, which at a few metres reads as a smooth ball. The photo head is made once a template,
    /// the first time one of its men comes near: its shape on a worker thread, its mesh and maps on the main thread, one a frame; till then he keeps the
    /// painted head. It is drawn one call a man (the near crowd men are few); farther than <see cref="CrowdFacePixels"/> the painted head as before.
    /// </summary>
    public sealed partial class HeadRenderer
    {
        /// <summary>A crowd man's head this tall on screen or taller (pixels, with <see cref="LodBand"/>) is drawn as his template's photo head: about 6 m at 720 lines. 0: never.</summary>
        public static double CrowdFacePixels = CrowdFacePixelsAsked();

        private static double CrowdFacePixelsAsked()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, "-hacsCrowdFacePixels");
            return at >= 0 && at + 1 < args.Length && double.TryParse(args[at + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double px) ? px : 24;
        }

        private sealed class CrowdFace
        {
            public FighterInfo Of;
            public FaceRecord Theirs;
            public Task<HeadGeometry> Shape;
            public HeadArrays Arrays;
            /// <summary>(w4r) The scratch its shape was built in (its arrays are the shape's), given back once its mesh is made.</summary>
            public HeadLattice.Scratch Scratch;
            /// <summary>(w4p) Its block's map names, worked out once (asked each frame while its maps load).</summary>
            public string[] Maps;
            public HeadMesh Head;
            public bool Failed;
            /// <summary>(mac/looks-w5) The frame one of its men first came near (-1: not yet), and his size on screen this frame while he waits.</summary>
            public int AskedFrame = -1;
            public double Waiting, Peak;
        }

        /// <summary>(mac/looks-w5) Whether the waiting photo heads are started by their men's size on screen, the largest first (<c>-hacsPhotoBySize 0</c>: in the men's order).</summary>
        public static bool PhotoBySize = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsPhotoBySize") is int at && at >= 0 && at + 1 < global::Hacs.Prefs.EditorArgs.Get().Length
            ? global::Hacs.Prefs.EditorArgs.Get()[at + 1] != "0" : true;

        // (mac/looks-w5) the templates whose men are near this frame and have no photo head yet, the largest on screen started first
        private readonly List<CrowdFace> _waitingFaces = new List<CrowdFace>();

        /// <summary>(mac/looks-w5) The near crowd men drawn in their painted head this frame (their photo head not made yet), and the frames the photo heads made so far waited (longest, mean).</summary>
        public int NearPainted { get; private set; }
        public int PhotoWaitLongest { get; private set; }
        public double PhotoWaitMean => _photoWaits > 0 ? _photoWaitSum / (double)_photoWaits : 0;
        private long _photoWaitSum;
        private int _photoWaits;
        /// <summary>(mac/looks-w5) The same for the photo heads whose man came close while he waited (three times <see cref="CrowdFacePixels"/> or more on screen): the faces that matter.</summary>
        public int CloseWaitLongest { get; private set; }
        public int CloseWaits { get; private set; }
        public double CloseWaitMean => CloseWaits > 0 ? _closeWaitSum / (double)CloseWaits : 0;
        private long _closeWaitSum;

        // (w4r, the photo heads' garbage) the scratches photo heads were built in, given back once their meshes are made: the next ones are built in them
        private const int ScratchesKept = 4, PhotoBuildsAtOnce = 2;
        private static int _photoBuilding;
        // (one bag a sex: their lattices' sizes differ, and a scratch's arrays fit the one it was last used for)
        private static readonly System.Collections.Concurrent.ConcurrentBag<HeadLattice.Scratch>[] PhotoScratches =
            { new System.Collections.Concurrent.ConcurrentBag<HeadLattice.Scratch>(), new System.Collections.Concurrent.ConcurrentBag<HeadLattice.Scratch>() };

        private readonly Dictionary<int, CrowdFace> _crowdFaces = new Dictionary<int, CrowdFace>();

        /// <summary>The crowd templates whose photo heads are made (a test, the proof).</summary>
        public int CrowdFacesMade { get; private set; }

        /// <summary>Whether fighter <paramref name="i"/>, a crowd man, was last drawn in his template's photo head.</summary>
        /// <summary>What head man i is drawn with just now, in words for a still's log: none, a closed helm's, a lead's photo head, or a crowd template's
        /// (painted, or its photo head when he is near enough).</summary>
        public string HeadKindOf(int i)
        {
            if (i >= _men.Length || _men[i] == null || !_men[i].Draws) return "no head";
            if (_men[i].Closed) return "closed helm";
            if (!_men[i].Crowd) return "lead's photo head";
            return "crowd template " + _men[i].Template + (CrowdFaceDrawn(i) ? ", photo head (near)" : ", painted head");
        }

        public bool CrowdFaceDrawn(int i) => i < _men.Length && _men[i] != null && _men[i].Crowd && _men[i].Near && _crowdFaces.TryGetValue(_men[i].Template, out CrowdFace f) && f.Head != null;

        private void NoteCrowdFace(int template, FighterInfo of, FaceRecord theirs)
        {
            if (!_crowdFaces.ContainsKey(template)) _crowdFaces.Add(template, new CrowdFace { Of = of, Theirs = theirs });
        }

        /// <summary>His template's photo head if he is near enough for it and it is made; asked for (its shape started) the first time he is.</summary>
        private HeadMesh CrowdFaceOf(Man man)
        {
            if (CrowdFacePixels <= 0) return null;
            double edge = CrowdFacePixels * (1 + (man.Near ? -LodBand : LodBand));
            man.Near = man.Pixels >= edge;
            if (!man.Near || !_crowdFaces.TryGetValue(man.Template, out CrowdFace face) || face.Failed) return null;
            if (face.Head != null) return face.Head;
            NearPainted++;
            if (face.AskedFrame < 0) face.AskedFrame = Time.frameCount;
            face.Peak = Math.Max(face.Peak, man.Pixels);
            // (mac/looks-w5: not started here in the men's order, but after the frame's men by their size on screen, StartPhotoShapes: the nearest man's face
            // first. In the men's order a man at the camera waited behind those farther off who came near in the same moment, PhotoBuildsAtOnce at a time,
            // and was drawn all that while in his painted head, a blank pale mask a few metres off)
            if (face.Shape == null && !PhotoBySize)
            {
                // (-hacsPhotoBySize 0: as before, started in the men's order as they are met)
                if (_photoBuilding < PhotoBuildsAtOnce) StartPhotoShape(face);
            }
            else if (face.Shape == null)
            {
                if (face.Waiting == 0) _waitingFaces.Add(face);
                face.Waiting = Math.Max(face.Waiting, man.Pixels);
            }
            return null;
        }

        /// <summary>
        /// (mac/looks-w5) The photo heads asked this frame started, the largest on screen first, as many as <see cref="PhotoBuildsAtOnce"/> lets, and one
        /// more for a man close by (three times <see cref="CrowdFacePixels"/> or more): his face is the one the eye is on.
        /// </summary>
        private void StartPhotoShapes()
        {
            while (_waitingFaces.Count > 0 && _photoBuilding < PhotoBuildsAtOnce + 1)
            {
                int best = 0;
                for (int k = 1; k < _waitingFaces.Count; k++) if (_waitingFaces[k].Waiting > _waitingFaces[best].Waiting) best = k;
                if (_photoBuilding >= PhotoBuildsAtOnce && _waitingFaces[best].Waiting < 3 * CrowdFacePixels) break;
                StartPhotoShape(_waitingFaces[best]);
                _waitingFaces[best].Waiting = 0;
                _waitingFaces.RemoveAt(best);
            }
            foreach (CrowdFace face in _waitingFaces) face.Waiting = 0;
            _waitingFaces.Clear();
        }

        private void StartPhotoShape(CrowdFace face)
        {
            System.Threading.Interlocked.Increment(ref _photoBuilding);
            FaceData data = _data;
            FighterInfo of = face.Of;
            FaceRecord theirs = face.Theirs;
            // (round 33: the task's own copy of the face, so its closure is made once a template)
            CrowdFace made = face;
            bool female = of.Body.Has(BodyRecord.Female);
            // (mac/looks-w5: its maps' loads started now, alongside the shape, not once the shape is done: the two waits overlap)
            LoadingMaps(face.Maps ??= BlockMaps(theirs, female));
            // (w4o: its mesh arrays made on the worker too, so the frame that makes it only hands them to the mesh)
            face.Shape = Task.Run(() =>
            {
                try
                {
                    using var shaping = MarkPhotoShape.Auto();
                    // (w4r: built in a scratch an earlier photo head gave back, its own arrays too: the shape is dropped once its mesh has it)
                    if (!PhotoScratches[female ? 1 : 0].TryTake(out HeadLattice.Scratch scratch)) scratch = new HeadLattice.Scratch { Outputs = true };
                    HeadGeometry g = HeadGeometries.Build(data, theirs, female, of.Body.Lengths[BodyRecord.HeadRadius], painted: false, drawn: true, scratch: scratch);
                    using (MarkPhotoArrays.Auto()) made.Arrays = ArraysOf(g);
                    made.Scratch = scratch;
                    return g;
                }
                finally { System.Threading.Interlocked.Decrement(ref _photoBuilding); }
            });
        }

        /// <summary>Once a frame: one finished photo head's shape made into its mesh and maps.</summary>
        private void MakeCrowdFaces()
        {
            // (mac/looks-w5: of the shapes done and their maps in, the one whose man came largest on screen; -hacsPhotoBySize 0: the first met)
            int chosen = 0;
            CrowdFace pick = null;
            foreach (KeyValuePair<int, CrowdFace> pair in _crowdFaces)
            {
                CrowdFace face = pair.Value;
                if (face.Head != null || face.Failed || face.Shape == null || !face.Shape.IsCompleted) continue;
                try
                {
                    // (w4o: its maps loaded off this thread first, so the frame that makes it reads none from disk)
                    if (LoadingMaps(face.Maps ??= BlockMaps(face.Theirs, face.Of.Body.Has(BodyRecord.Female)))) continue;
                }
                catch (Exception e) { Fail(pair.Key, face, e); return; }
                if (pick == null || PhotoBySize && face.Peak > pick.Peak) { pick = face; chosen = pair.Key; }
                if (!PhotoBySize) break;
            }
            if (pick != null) MakeCrowdFace(chosen, pick);
        }

        private void Fail(int template, CrowdFace face, Exception e)
        {
            face.Failed = true;
            face.Shape = null;
            Exception inner = e is AggregateException a && a.InnerException != null ? a.InnerException : e;
            Debug.LogWarning("[heads] the photo head of crowd template " + template + " could not be made: " + inner.Message);
        }

        private void MakeCrowdFace(int template, CrowdFace face)
        {
            try
            {
                HeadGeometry g = face.Shape.Result;
                face.Head = Make(g, face.Theirs, face.Of.Body.Has(BodyRecord.Female), "crowd face " + face.Of.Name, face.Arrays);
                face.Arrays = null;
                // (round 33, the heap: a photo head's shape is the mesh's now; nothing reads a crowd face's after: its men's helmets
                // are fitted to the template's painted head, and a crowd face has no expressions)
                face.Head.Geometry = null;
                // (w4r: nothing holds the shape now: its scratch serves the next photo head)
                System.Collections.Concurrent.ConcurrentBag<HeadLattice.Scratch> scratches = PhotoScratches[face.Of.Body.Has(BodyRecord.Female) ? 1 : 0];
                if (face.Scratch != null && scratches.Count < ScratchesKept) scratches.Add(face.Scratch);
                face.Scratch = null;
                _owned.Add(face.Head);
                CrowdFacesMade++;
                if (face.AskedFrame >= 0)
                {
                    int waited = Time.frameCount - face.AskedFrame;
                    PhotoWaitLongest = Math.Max(PhotoWaitLongest, waited);
                    _photoWaitSum += waited;
                    _photoWaits++;
                    if (face.Peak >= 3 * CrowdFacePixels)
                    {
                        CloseWaitLongest = Math.Max(CloseWaitLongest, waited);
                        _closeWaitSum += waited;
                        CloseWaits++;
                    }
                }
            }
            catch (Exception e) { Fail(template, face, e); return; }
            face.Shape = null;
        }

        // (w4s: drawn a call a man as before. Instanced by template they were the same calls, a crowd man being nearly always his own template (48
        // calls for 48 photo heads at custom500), and the photo face's instanced variant, compiled the first time two men of one template came near,
        // cost a 0.3 to 1.8 s frame on the Mac player)
        private void DrawCrowdFace(HeadMesh face, Matrix4x4 matrix)
        {
            if (DrawParts.Heads) Graphics.DrawMesh(face.Mesh, matrix, _full, 0, null, 0, face.Block, ShadowCastingMode.On, true);
            Instances++;
            Calls++;
            PhotoCalls++;
        }

        private void ReleaseCrowdFaces()
        {
            // (the made heads are in _owned, released with the rest; a shape still being made finishes into nothing)
            _crowdFaces.Clear();
            _waitingFaces.Clear();
            CrowdFacesMade = 0;
            PhotoWaitLongest = 0;
            _photoWaitSum = 0;
            _photoWaits = 0;
            CloseWaitLongest = CloseWaits = 0;
            _closeWaitSum = 0;
        }
    }
}
