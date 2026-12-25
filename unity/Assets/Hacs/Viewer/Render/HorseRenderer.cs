using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// Draws the horses of a fight as the JS page does (slice G7; horseview.js with HORSE_LOOK.base): the user's horse model as one skinned mesh over fifteen
    /// bones, painted in its coat, posed each frame from the horse's recorded state (<see cref="HorsePose"/>), skinned on the GPU (<c>Hacs/SkinnedHorse</c>).
    /// The horses of one look (the same withers, coat and seed: one mesh) are one instanced call. A horse is posed as its rider is (the rider's pose in
    /// <see cref="BodyRenderer.Posed"/>: a crowd man's horse as seldom as he), and left out where he is (a crowd man off screen).
    /// A source without horse poses (HRPL v1 and v2) and a robot dog keep G1's capsules (<see cref="FigureRenderer"/>). Nothing is allocated per frame.
    /// Left out (see PARITY): the cloth trapper, the bard's sway, the belly's soft swing, the outline, a far horse's batch, and the tack of a horse whose model is not in hacs-horsetack.bytes (slice G7b draws the rest: <see cref="HorseTackRenderer"/>).
    /// </summary>
    public sealed class HorseRenderer : IDisposable
    {
        private const int RowsPerHorse = HorseTackRenderer.BonesPerHorse * 3;
        private static readonly int BonesId = Shader.PropertyToID("_Bones");
        private static readonly int BoneBaseId = Shader.PropertyToID("_BoneBase");

        /// <summary>One look: a model, its Unity mesh, and the horses that wear it.</summary>
        private sealed class Look
        {
            public HorseModel Model;
            public Mesh Mesh;
            public int[] Riders;
        }

        private sealed class Horse
        {
            public int Rider;
            public HorsePose Pose;
        }

        private readonly Material _material;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Matrix4x4[] _identity = new Matrix4x4[InstanceBatch.MaxPerCall];
        private readonly float[] _bases = new float[InstanceBatch.MaxPerCall];
        private readonly float[] _matrices = new float[HorseModel.BoneCount * 16];
        private readonly double[] _legs = new double[12 * 3];
        private Horse[] _horses = Array.Empty<Horse>();
        private Look[] _looks = Array.Empty<Look>();
        private bool[] _drawn = Array.Empty<bool>(), _active = Array.Empty<bool>();
        private ComputeBuffer _bones;
        private float[] _rows;
        private Texture2D _coat;

        /// <summary>Horses drawn in the last <see cref="Draw"/>, the calls they took, the looks (meshes) built for the fight and their vertices.</summary>
        public int Instances { get; private set; }
        public int Calls { get; private set; }
        public int LookCount => _looks.Length;
        public int Vertices { get; private set; }

        private HorseTackRenderer _tack;

        /// <summary>The tack, bard, mane, tail, stirrups and reins (slice G7b), or null where no baked tack was given.</summary>
        public HorseTackRenderer Tack => _tack;

        public HorseRenderer(Material material, HorseTackRenderer tack = null)
        {
            long lap = LoadLap.Now;
            _material = material;
            _tack = tack;
            for (int i = 0; i < _identity.Length; i++) _identity[i] = Matrix4x4.identity;
            LoadLap.Add("prepare: horses renderer", lap);
        }

        /// <summary>Whether fighter <paramref name="i"/>'s horse is drawn here (else G1's capsules: a source without horse poses, a robot dog).</summary>
        public bool Draws(int i) => i < _drawn.Length && _drawn[i];

        /// <summary>Whether this source's fighter <paramref name="info"/> has a horse this renders.</summary>
        public static bool CanDraw(FighterInfo info) => info.Horse != null && info.Horse.HasPose && !info.Horse.Robot;

        /// <summary>The coat's 24 bits of its text (#rrggbb), else of the recorded colour.</summary>
        public static int CoatRgb(HorseInfo horse)
        {
            string text = horse.CoatText;
            if (!string.IsNullOrEmpty(text) && text.Length == 7 && text[0] == '#')
            {
                try { return Convert.ToInt32(text.Substring(1), 16); }
                catch (FormatException) { }
            }
            return (horse.Coat.r << 16) | (horse.Coat.g << 8) | horse.Coat.b;
        }

        /// <summary>The model a horse is drawn with (horseview.js horseModelFor with HORSE_LOOK.base).</summary>
        public static HorseModel ModelOf(HorseInfo horse) =>
            HorseModel.Build(horse.Withers, CoatRgb(horse), HorseCoats.Seed(horse.Id, horse.Breed, horse.CoatText ?? ""));

        public void Build(IFrameSource source)
        {
            using (LoadLap.Time("horses")) BuildHorses(source);
        }

        private void BuildHorses(IFrameSource source)
        {
            Release();
            int n = source.FighterCount;
            _drawn = new bool[n];
            var looks = new List<Look>();
            var riders = new List<List<int>>();
            var byKey = new Dictionary<string, int>();
            for (int i = 0; i < n; i++)
            {
                FighterInfo info = source.Fighter(i);
                if (!CanDraw(info)) continue;
                HorseInfo horse = info.Horse;
                int seed = HorseCoats.Seed(horse.Id, horse.Breed, horse.CoatText ?? "");
                string key = horse.Withers.ToString("R") + "|" + CoatRgb(horse) + "|" + seed;
                if (!byKey.TryGetValue(key, out int look))
                {
                    HorseModel model = HorseModel.Build(horse.Withers, CoatRgb(horse), seed);
                    look = looks.Count;
                    byKey.Add(key, look);
                    looks.Add(new Look { Model = model, Mesh = HorseMeshes.Of(model, "horse " + horse.Breed) });
                    riders.Add(new List<int>());
                    Vertices += model.Vertices;
                }
                riders[look].Add(i);
                _drawn[i] = true;
            }
            _looks = looks.ToArray();
            _horses = new Horse[n];
            _active = new bool[n];
            for (int l = 0; l < _looks.Length; l++)
            {
                _looks[l].Riders = riders[l].ToArray();
                foreach (int i in _looks[l].Riders) _horses[i] = new Horse { Rider = i, Pose = new HorsePose(_looks[l].Model) };
            }
            if (_looks.Length == 0) return;
            _rows = new float[n * RowsPerHorse * 4];
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { _tack?.Build(source, _drawn, _rows, null); return; }
            _coat = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "horse coat", wrapMode = TextureWrapMode.Repeat };
            _coat.LoadImage(Convert.FromBase64String(HorseBaseData.Image));
            _material.mainTexture = _coat;
            _material.SetFloat("_Gain", LookColor.Multiple((float)HorseBaseData.CoatGain));
            _bones = new ComputeBuffer(n * RowsPerHorse, 16);
            _bones.SetData(_rows);
            _block.Clear();
            _block.SetBuffer(BonesId, _bones);
            _tack?.Build(source, _drawn, _rows, _bones);
        }

        /// <summary>
        /// Fighter <paramref name="i"/>'s horse in <paramref name="frame"/> as the view reads it (horseview.js updateHorseView's inputs): its state in the JS
        /// world's axes, and its legs (root, knee, hoof, nine numbers a leg) into <paramref name="legs"/>. <paramref name="time"/>: the fight's clock (s).
        /// </summary>
        public static void StateOf(HorseInfo horse, FrameBuffer frame, int i, double time, out HorseState s, double[] legs)
        {
            float[] h = frame.Horse;
            int at = frame.HorseOffset[i];
            int legsAt = at + horse.Capsules * 6;
            for (int k = 0; k < 12; k++)
            {
                legs[k * 3] = h[legsAt + k * 3];
                legs[k * 3 + 1] = h[legsAt + k * 3 + 1];
                // (the buffer holds z mirrored)
                legs[k * 3 + 2] = Hacs.Sim.SimSpace.Z(h[legsAt + k * 3 + 2]);
            }
            int p = at + horse.PoseAt;
            s = new HorseState
            {
                AtX = h[p], AtZ = h[p + 1], Yaw = Math.Atan2(h[p + 3], h[p + 2]), Speed = h[p + 4], Stride = h[p + 5], Roll = h[p + 6], Fall = h[p + 7], Bank = h[p + 8],
                Bob = h[p + 9], Pitch = h[p + 10], Rock = h[p + 11], Sunk = h[p + 12], Lame = (int)Math.Round(h[p + 13]) - 1, Dead = h[p + 14] > 0.5,
                Up = !FrameFlags.HorseNotUp(frame.Flags[i]), Id = horse.Id, Time = time, Gallop = horse.Gallop, Withers = horse.Withers,
            };
        }

        /// <summary>Fighter <paramref name="i"/>'s horse's bone rows (15 bones × 3 rows × 4, Unity axes), as last posed: for tests.</summary>
        public void BoneRows(int i, float[] into) => Array.Copy(_rows, i * RowsPerHorse * 4, into, 0, HorseModel.BoneCount * 12);

        /// <summary>Fighter <paramref name="i"/>'s horse's extra bones' rows (the tack's: <see cref="HorseTackRenderer.ExtraBones"/> × 12), as last posed: for tests.</summary>
        public void ExtraRows(int i, float[] into) => Array.Copy(_rows, (i * RowsPerHorse + HorseModel.BoneCount * 3) * 4, into, 0, HorseTackRenderer.ExtraBones * 12);

        /// <summary>Fighter <paramref name="i"/>'s horse's pose, as last posed.</summary>
        public HorsePose PoseOf(int i) => _horses[i].Pose;

        /// <summary>Pose the horses (of the men posed in <paramref name="frame"/>, the <see cref="BodyRenderer.Posed"/> buffer) and draw them.</summary>
        public void Draw(IFrameSource source, FrameBuffer frame, BodyRenderer bodies, int frameNumber)
        {
            Instances = 0;
            Calls = 0;
            if (_looks.Length == 0) return;
            // the fight's clock, as the golden has it (the source's frames are at whole steps: 60 a second)
            double time = frameNumber / Math.Round(1.0 / source.FrameSeconds);
            // every horse's rows are written before any call (a call reads the buffer as it is when the frame is rendered)
            for (int l = 0; l < _looks.Length; l++)
            {
                int[] riders = _looks[l].Riders;
                for (int k = 0; k < riders.Length; k++)
                {
                    int i = riders[k];
                    _active[i] = !(bodies != null && bodies.Culled(i));
                    if (_active[i]) Pose(source.Fighter(i).Horse, frame, i, time, frameNumber);
                }
            }
            if (_bones != null) _bones.SetData(_rows);
            _tack?.Draw(source, _active);
            for (int l = 0; l < _looks.Length; l++)
            {
                int[] riders = _looks[l].Riders;
                int count = 0;
                for (int k = 0; k < riders.Length; k++)
                {
                    int i = riders[k];
                    if (!_active[i]) continue;
                    if (count == InstanceBatch.MaxPerCall) { Flush(_looks[l], count); count = 0; }
                    _bases[count++] = i * HorseTackRenderer.BonesPerHorse;
                }
                Flush(_looks[l], count);
            }
        }

        private void Pose(HorseInfo info, FrameBuffer frame, int i, double time, int frameNumber)
        {
            StateOf(info, frame, i, time, out HorseState state, _legs);
            HorsePose pose = _horses[i].Pose;
            pose.Pose(state, _legs, 0);
            pose.Matrices(_matrices, 0);
            _tack?.Pose(i, pose, state, frame, frameNumber);
            float[] rows = _rows;
            int to = i * RowsPerHorse * 4;
            for (int bone = 0; bone < HorseModel.BoneCount; bone++)
            {
                int m = bone * 16;
                for (int r = 0; r < 3; r++)
                {
                    // row r of S M S: element (r, c) times s_r s_c, s = (1, 1, SimSpace.Side, 1)
                    float sr = r == 2 ? Hacs.Sim.SimSpace.Side : 1f;
                    rows[to++] = _matrices[m + r] * sr;
                    rows[to++] = _matrices[m + 4 + r] * sr;
                    rows[to++] = Hacs.Sim.SimSpace.Z(_matrices[m + 8 + r]) * sr;
                    rows[to++] = _matrices[m + 12 + r] * sr;
                }
            }
        }

        private void Flush(Look look, int count)
        {
            if (count == 0) return;
            if (_bones != null)
            {
                _block.SetFloatArray(BoneBaseId, _bases);
                if (DrawTap.Sink != null) for (int k = 0; k < count; k++) DrawTap.Sink.Skinned(look.Mesh, 0, _rows, (int)_bases[k], "horse");
                if (DrawParts.Horses) Graphics.DrawMeshInstanced(look.Mesh, 0, _material, _identity, count, _block, ShadowCastingMode.On, true);
            }
            Instances += count;
            Calls++;
        }

        private void Release()
        {
            foreach (Look look in _looks) Destroy(look.Mesh);
            _looks = Array.Empty<Look>();
            _horses = Array.Empty<Horse>();
            _drawn = Array.Empty<bool>();
            Vertices = 0;
            _bones?.Release();
            _bones = null;
            Destroy(_coat);
            _coat = null;
        }

        private static void Destroy(UnityEngine.Object thing)
        {
            if (thing == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(thing);
            else UnityEngine.Object.DestroyImmediate(thing);
        }

        public void Dispose() { _tack?.Dispose(); Release(); }
    }

    /// <summary>A horse model as a Unity mesh for <c>Hacs/SkinnedHorse</c>: the JS points in Unity's axes (z mirrored, each triangle wound the other way), its bones in uv2 and their weights in uv3.</summary>
    public static class HorseMeshes
    {
        public static Mesh Of(HorseModel model, string name)
        {
            int vertices = model.Vertices;
            var points = new Vector3[vertices];
            var normals = new Vector3[vertices];
            var colours = new Color[vertices];
            var uvs = new Vector2[vertices];
            var bones = new List<Vector4>(vertices);
            var weights = new List<Vector4>(vertices);
            for (int v = 0; v < vertices; v++)
            {
                points[v] = new Vector3(model.Positions[v * 3], model.Positions[v * 3 + 1], Hacs.Sim.SimSpace.Z(model.Positions[v * 3 + 2]));
                normals[v] = new Vector3(model.Normals[v * 3], model.Normals[v * 3 + 1], Hacs.Sim.SimSpace.Z(model.Normals[v * 3 + 2]));
                colours[v] = LookColor.ToLinear(new Color(model.Colours[v * 3], model.Colours[v * 3 + 1], model.Colours[v * 3 + 2], 1f));
                uvs[v] = new Vector2(model.Uvs[v * 2], model.Uvs[v * 2 + 1]);
                bones.Add(new Vector4(model.SkinIndex[v * 4], model.SkinIndex[v * 4 + 1], model.SkinIndex[v * 4 + 2], model.SkinIndex[v * 4 + 3]));
                weights.Add(new Vector4(model.SkinWeight[v * 4], model.SkinWeight[v * 4 + 1], model.SkinWeight[v * 4 + 2], model.SkinWeight[v * 4 + 3]));
            }
            int[] indices = model.Triangles;
            var triangles = new int[indices.Length];
            for (int t = 0; t < indices.Length; t += 3)
            {
                triangles[t] = indices[t];
                triangles[t + 1] = indices[t + SimDrawn.B];
                triangles[t + 2] = indices[t + SimDrawn.C];
            }
            var mesh = new Mesh { name = name, indexFormat = vertices > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.colors = colours;
            mesh.uv = uvs;
            mesh.SetUVs(2, bones);
            mesh.SetUVs(3, weights);
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return mesh;
        }
    }
}
