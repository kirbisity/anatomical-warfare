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
            string[] args = Environment.GetCommandLineArgs();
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
        }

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
            // (w4r: at most PhotoBuildsAtOnce shaped at a time, so a turn onto the crowd does not start tens at once, each in a scratch of its own;
            // the rest are asked again next frame. The test is outside the block, so a man left waiting makes no closure.)
            if (face.Shape == null && _photoBuilding < PhotoBuildsAtOnce)
            {
                System.Threading.Interlocked.Increment(ref _photoBuilding);
                FaceData data = _data;
                FighterInfo of = face.Of;
                FaceRecord theirs = face.Theirs;
                // (round 33: the task's own copy of the face, so its closure is made here, once a template, not at every call for every crowd man a frame,
                // as one over the method's own face was)
                CrowdFace made = face;
                bool female = of.Body.Has(BodyRecord.Female);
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
            return null;
        }

        /// <summary>Once a frame: one finished photo head's shape made into its mesh and maps.</summary>
        private void MakeCrowdFaces()
        {
            foreach (KeyValuePair<int, CrowdFace> pair in _crowdFaces)
            {
                CrowdFace face = pair.Value;
                if (face.Head != null || face.Failed || face.Shape == null || !face.Shape.IsCompleted) continue;
                try
                {
                    // (w4o: its maps loaded off this thread first, so the frame that makes it reads none from disk)
                    if (LoadingMaps(face.Maps ??= BlockMaps(face.Theirs, face.Of.Body.Has(BodyRecord.Female)))) continue;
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
                }
                catch (Exception e)
                {
                    face.Failed = true;
                    Exception inner = e is AggregateException a && a.InnerException != null ? a.InnerException : e;
                    Debug.LogWarning("[heads] the photo head of crowd template " + pair.Key + " could not be made: " + inner.Message);
                }
                face.Shape = null;
                return;
            }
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
            CrowdFacesMade = 0;
        }
    }
}
