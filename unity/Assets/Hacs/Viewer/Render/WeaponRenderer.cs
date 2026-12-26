using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// Draws the weapons and the shields as the JS page does (slice G6): the page's own meshes (<see cref="WeaponMeshes"/>), one instanced batch a kind,
    /// each posed where weaponview.js updateArms put it (<see cref="WeaponPlacement"/>, from the replay's HRPL v3 arms channels). A kind the mesh file
    /// has not (or a source without the arms) is left to <see cref="FigureRenderer"/>'s rods and slabs.
    /// </summary>
    public sealed class WeaponRenderer
    {
        private readonly WeaponMeshes _meshes;
        private readonly Material _material;
        private readonly bool _shadows;
        private readonly InstanceBatch[] _batches, _glassBatches, _coilBatches;
        private readonly Material _glass, _coil;
        private readonly List<InstanceBatch> _used = new List<InstanceBatch>();
        private IFrameSource _source;
        private Mesh _arrowMesh, _cordMesh;
        private InstanceBatch _arrowBatch, _cordBatch;
        private int[] _weaponMesh = System.Array.Empty<int>(), _shieldMesh = System.Array.Empty<int>();
        private Color32[] _weaponTint = System.Array.Empty<Color32>(), _shieldTint = System.Array.Empty<Color32>();
        // (the standards whose cloth is cloth: FlagCloths; the frame the men's weapons were last added from)
        private readonly FlagCloths _flags;
        private FlagCloths.Kind[] _flagKind = System.Array.Empty<FlagCloths.Kind>();
        private FrameBuffer _frame;

        public const string GlassShader = "Hacs/PropsGlass", CoilShader = "Hacs/PropsCoil";

        public WeaponRenderer(WeaponMeshes meshes, Material material, bool castShadows = true)
        {
            long lap = LoadLap.Now;
            _meshes = meshes;
            _material = material;
            _shadows = castShadows;
            _flags = material != null ? new FlagCloths(material, castShadows) : null;
            _batches = new InstanceBatch[meshes.Count];
            _glassBatches = new InstanceBatch[meshes.Count];
            // (the clear parts, a riot shield's board; where the shader is not there they are drawn in the props' own material)
            Shader glass = ShaderLookup.Find(GlassShader);
            _glass = glass != null ? new Material(glass) { enableInstancing = true } : null;
            _coilBatches = new InstanceBatch[meshes.Count];
            // (the rattan shield's face, its coils drawn procedurally; where the shader is not there, in the props' own material)
            Shader coil = ShaderLookup.Find(CoilShader);
            _coil = coil != null ? new Material(coil) { enableInstancing = true } : null;
            if (_coil == null && material != null && material.HasProperty("_Coils"))
            {
                _coil = new Material(material) { enableInstancing = true };
                _coil.SetFloat("_Coils", 34f);
                _coil.SetFloat("_Cull", 0f);
            }
            LoadLap.Add("prepare: weapons renderer", lap);
        }

        /// <summary>Instances drawn in the last frame, and the draw calls they took.</summary>
        public int Instances { get; private set; }
        public int Calls { get; private set; }

        /// <summary>Whether a weapon of the source's table has a mesh (else FigureRenderer draws its rod).</summary>
        public bool HasWeaponMesh(int kind) => kind >= 0 && kind < _weaponMesh.Length && _weaponMesh[kind] >= 0;

        /// <summary>Tie the source's weapon and shield tables to the meshes (once for a source; a new source is tied again, and a live one whose tables have grown).</summary>
        public void Bind(IFrameSource source)
        {
            // (a live fight's tables grow: Hattin's lost shields named a kind past the first table, and the frame broke off there)
            bool same = ReferenceEquals(_source, source);
            if (same && source.Weapons.Count == _bound && source.Shields.Count == _shieldMesh.Length) return;
            _source = source;
            if (!same) _bore = System.Array.Empty<int>();
            var weapons = source.Weapons;
            // (the source's own count: the loose ones' places past it, LooseEntry, are no growth of its tables)
            _bound = weapons.Count;
            _weaponMesh = new int[weapons.Count];
            _weaponTint = new Color32[weapons.Count];
            _flagKind = new FlagCloths.Kind[weapons.Count];
            _looseAt.Clear();
            for (int i = 0; i < weapons.Count; i++) Entry(i, weapons[i].Kind, weapons[i].Colour);
            var shields = source.Shields;
            _shieldMesh = new int[shields.Count];
            _shieldTint = new Color32[shields.Count];
            for (int i = 0; i < shields.Count; i++)
            {
                int at = _meshes.IndexOf(shields[i].Kind, true);
                _shieldMesh[i] = at;
                Color32 paint = shields[i].Paint;
                if (paint.a == 0 && at >= 0)
                {
                    uint d = _meshes.File.Entries[at].DefaultTint;
                    paint = d == 0 ? new Color32(255, 255, 255, 255) : new Color32((byte)(d >> 16), (byte)(d >> 8), (byte)d, 255);
                }
                _shieldTint[i] = paint.a == 0 ? new Color32(255, 255, 255, 255) : paint;
            }
            (_sheaths ??= new Sheaths(_material, _shadows)).Bind(source);
        }

        // (a weapon of this kind and colour at place i of the tables: its mesh, its tint, and a standard's cloth; its picture read now, while the battle loads)
        private void Entry(int i, string kind, Color32 cloth)
        {
            int at = _meshes.IndexOf(kind, false);
            // (a kind the page draws nothing for, the turret rifle: its rod stays)
            _weaponMesh[i] = at >= 0 && _meshes.File.Entries[at].Vertices > 0 ? at : -1;
            // (an army's own flag, known by its cloth's colour: ArmyFlags)
            bool standard = System.Array.IndexOf(StandardCloths.Kinds, kind) >= 0;
            Hacs.Content.ArmyFlag flag = cloth.a > 0 && standard ? ArmyFlagCloths.Of(cloth) : null;
            if (flag != null && _weaponMesh[i] >= 0) _weaponMesh[i] = _meshes.FlagAt(at, flag);
            _flagKind[i] = _flags != null && _weaponMesh[i] >= 0 && standard ? _flags.KindOf(_weaponMesh[i], _meshes.Standard(at), flag?.Name, flag?.Stuff) : null;
            if (_flagKind[i] != null) _flags.Warm(_flagKind[i]);
            _weaponTint[i] = cloth.a > 0 ? cloth : new Color32(255, 255, 255, 255);
        }

        // (a loose weapon of a colour no held weapon has, as the worn standard a fallen leader shed: a place of its own past the source's, made the first time it
        // is seen, so it lies in its own side's cloth and never in the first of its kind's)
        private readonly Dictionary<string, int> _looseAt = new Dictionary<string, int>();
        private int _bound = -1;
        private int LooseEntry(string kind, string colour)
        {
            string key = kind + "|" + colour;
            if (_looseAt.TryGetValue(key, out int at)) return at;
            if (!ColorUtility.TryParseHtmlString(colour, out Color parsed)) { _looseAt[key] = -1; return -1; }
            at = _weaponMesh.Length;
            System.Array.Resize(ref _weaponMesh, at + 1);
            System.Array.Resize(ref _weaponTint, at + 1);
            System.Array.Resize(ref _flagKind, at + 1);
            Color32 cloth = parsed;
            cloth.a = 255;
            Entry(at, kind, cloth);
            _looseAt[key] = at;
            return at;
        }

        public void Begin()
        {
            Instances = 0;
            Calls = 0;
            for (int i = 0; i < _used.Count; i++) _used[i].ResetStats();
            _flags?.Begin();
        }

        /// <summary>Add fighter <paramref name="i"/>'s weapons and shield of the frame (all that have a mesh); false for none of them drawn.</summary>
        public void Add(FrameBuffer f, int i)
        {
            _sheaths?.Add(_source, f, i, Eye, _used);
            _frame = f;
            byte flags = f.Flags[i];
            if (FrameFlags.HasMain(flags)) { AddWeapon(f.MainKind[i], f.MainArms, i); AddDrawnBow(f, i); }
            if (FrameFlags.HasOff(flags)) AddWeapon(f.OffKind[i], f.OffArms, i);
            if (FrameFlags.HasShield(flags) && f.ShieldKind[i] > 0 && f.ShieldKind[i] <= _shieldMesh.Length)
            {
                int shield = f.ShieldKind[i] - 1;
                if (i >= _bore.Length) System.Array.Resize(ref _bore, System.Math.Max(i + 1, f.FighterCount));
                _bore[i] = shield + 1;
                int mesh = _shieldMesh[shield];
                var centre = new Vector3(f.ShieldCentre[i * 3], f.ShieldCentre[i * 3 + 1], f.ShieldCentre[i * 3 + 2]);
                if (mesh >= 0 && WeaponPlacement.Shield(f.ShieldFacing, i * 3, centre, out Matrix4x4 matrix))
                {
                    Batch(mesh).Add(matrix, _shieldTint[shield]);
                    if (_meshes.Glass(mesh) != null) GlassBatch(mesh).Add(matrix, _shieldTint[shield]);
                    if (_meshes.Coil(mesh) != null) CoilBatch(mesh).Add(matrix, _shieldTint[shield]);
                    if ((centre - Eye).sqrMagnitude < ShieldHold.Reach * ShieldHold.Reach) AddHold(f, i, _source.Shields[shield].Kind, centre);
                }
            }
        }

        /// <summary>Where the camera stands (BattleViewer.DrawFrame): what is drawn close to it only.</summary>
        public static Vector3 Eye;
        private InstanceBatch _hold, _basket;
        private Sheaths _sheaths;

        /// <summary>The grip and the arm's loop behind a man's shield, on the arm whose hand is at it.</summary>
        private void AddHold(FrameBuffer f, int i, string kind, Vector3 centre)
        {
            if (!ShieldHold.Has(kind)) return;
            if (_hold == null) { _hold = new InstanceBatch(ShieldHold.Cube(), _material, false); _used.Add(_hold); }
            bool left = (f.Particle(i, P.LHand) - centre).sqrMagnitude <= (f.Particle(i, P.RHand) - centre).sqrMagnitude;
            ShieldHold.Add(_hold, kind, f.Particle(i, left ? P.LHand : P.RHand), f.Particle(i, left ? P.LElbow : P.RElbow), centre, new Vector3(f.ShieldFacing[i * 3], f.ShieldFacing[i * 3 + 1], f.ShieldFacing[i * 3 + 2]));
        }

        // (the shield each man was last seen with, 1 and its place in the source's table: a lost one keeps its paint)
        private int[] _bore = System.Array.Empty<int>();

        /// <summary>A lost shield where it lies, in its bearer's paint; one never seen in his hands, the first of its kind.</summary>
        private void AddLying(LooseWeapon lost)
        {
            var shields = _source.Shields;
            int who = lost.Shield - 1, at = who >= 0 && who < _bore.Length ? _bore[who] - 1 : -1;
            if (at < 0 || at >= shields.Count || shields[at].Kind != lost.Kind)
            {
                at = -1;
                for (int k = 0; k < shields.Count && at < 0; k++) if (shields[k].Kind == lost.Kind) at = k;
            }
            if (at < 0 || _shieldMesh[at] < 0) return;
            Matrix4x4 matrix = WeaponPlacement.Lying(lost.Arms);
            // (the sim's is a flat plate: one with its boss or its bow down stands on it, not in the ground to its rim)
            Bounds shape = _meshes.Get(_shieldMesh[at]).bounds;
            matrix.m13 += Mathf.Max(0f, -Mathf.Min(shape.min.z * matrix.m12, shape.max.z * matrix.m12) - 0.02f);
            Batch(_shieldMesh[at]).Add(matrix, _shieldTint[at]);
            if (_meshes.Glass(_shieldMesh[at]) != null) GlassBatch(_shieldMesh[at]).Add(matrix, _shieldTint[at]);
            if (_meshes.Coil(_shieldMesh[at]) != null) CoilBatch(_shieldMesh[at]).Add(matrix, _shieldTint[at]);
        }

        /// <summary>The battle is over: every flag's cloth and mesh freed.</summary>
        public void Free() => _flags?.Free();

        /// <summary>Add the weapons standing in wounds (the source's latest): drawn as a held one is, in its kind's batch.</summary>
        public void AddLoose(IFrameSource source)
        {
            var loose = source.Loose;
            var weapons = source.Weapons;
            for (int n = 0; n < loose.Count; n++)
            {
                if (loose[n].Shield > 0) { AddLying(loose[n]); continue; }
                // (a loose one of a colour no held weapon has, as a worn standard shed by a fallen leader, is drawn, and in its own colour: LooseEntry)
                int first = -1, hit = -1;
                for (int k = 0; k < weapons.Count && hit < 0; k++)
                {
                    if (weapons[k].Kind != loose[n].Kind) continue;
                    if (first < 0) first = k;
                    if (loose[n].Colour == null || weapons[k].Colour.a == 0 || ("#" + ColorUtility.ToHtmlStringRGB(weapons[k].Colour)).Equals(loose[n].Colour, System.StringComparison.OrdinalIgnoreCase)) hit = k;
                }
                // (no held weapon of its colour: its own side's cloth all the same; a colour that cannot be read: the first of its kind)
                if (hit < 0 && first >= 0) { hit = LooseEntry(loose[n].Kind, loose[n].Colour); if (hit < 0) hit = first; }
                if (hit >= 0) AddWeapon(hit, loose[n].Arms, 0, false);
            }
            AddArrows(source);
        }

        // (the page's bow: the stave is bowed 0.16 m towards the mark, the string tip to tip behind it, weaponview.js buildWeaponMesh; its tips at that depth)
        private const float Bend = 0.16f * 0.9f;

        private InstanceBatch ArrowBatch() => _arrowBatch ??= NewShotBatch(_arrowMesh ??= ShotMeshes.Arrow(ShotMeshes.ArrowLength));
        private InstanceBatch CordBatch() => _cordBatch ??= NewShotBatch(_cordMesh ??= ShotMeshes.Rod());

        private InstanceBatch NewShotBatch(Mesh mesh)
        {
            var batch = new InstanceBatch(mesh, _material, _shadows);
            _used.Add(batch);
            return batch;
        }

        /// <summary>One arrow, its nock at <paramref name="nock"/>, pointing along <paramref name="along"/>, <paramref name="length"/> m long (a little stouter than the page's, to be seen).</summary>
        private void PutArrow(Vector3 nock, Vector3 along, float length)
        {
            if (along.sqrMagnitude < 1e-9f) along = Vector3.down;
            along.Normalize();
            var matrix = Matrix4x4.TRS(nock, Quaternion.FromToRotation(Vector3.up, along), new Vector3(1.6f, length / ShotMeshes.ArrowLength, 1.6f));
            ArrowBatch().Add(matrix, new Color32(255, 255, 255, 255));
        }

        /// <summary>A length of the bowstring from <paramref name="from"/> to <paramref name="to"/>.</summary>
        private void PutCord(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float length = way.magnitude;
            if (length < 1e-4f) return;
            CordBatch().Add(Matrix4x4.TRS(from, Quaternion.FromToRotation(Vector3.up, way / length), new Vector3(1f, length, 1f)), new Color32(255, 255, 255, 255));
        }

        /// <summary>The arrows in the air and those spent in the ground, as weaponview.js updateArrows draws them: the nock trails the point by the arrow's length; spent in the ground, the head is a quarter in.</summary>
        private void AddArrows(IFrameSource source)
        {
            var arrows = source.Arrows;
            // (lane smooth-near: a live arrow in flight is drawn where it was at the frame drawn, back along its flight from where the last answer had it)
            float age = source is LiveJsFrames live ? live.ShotsAge(0.25f) : 0f;
            for (int n = 0; n < arrows.Count; n++)
            {
                LiveArrow arrow = arrows[n];
                Vector3 along = arrow.Flight.sqrMagnitude > 1e-9f ? arrow.Flight.normalized : Vector3.down;
                float length = arrow.Length > 0.05f ? arrow.Length : ShotMeshes.ArrowLength;
                Vector3 at = arrow.Landed ? arrow.At : arrow.At + arrow.Flight * age;
                PutArrow(at - along * (length * (arrow.Landed ? 0.75f : 1f)), along, length);
            }
        }

        /// <summary>
        /// The bow of fighter <paramref name="i"/> drawn (weaponview.js drawString): the string from each tip to the drawing hand (it lerps from its place at rest to the hand as the
        /// draw goes, 1.1 times it), and the arrow on it, from the nock past the grip towards the mark. The bow's own baked string at rest stays where it was.
        /// </summary>
        private void AddDrawnBow(FrameBuffer f, int i)
        {
            if (_source == null) return;
            var bows = _source.Bows;
            for (int n = 0; n < bows.Count; n++)
            {
                LiveBow bow = bows[n];
                if (bow.Fighter != i || bow.Draw <= 0.05f) continue;
                if (!WeaponPlacement.Weapon(f.MainArms, i * 9, out Matrix4x4 m)) return;
                // (the bow's own axes: its tips at z = -Bend, the mark's way +z)
                Vector3 tip0 = m.MultiplyPoint3x4(new Vector3(0f, -bow.Handle, SimDrawn.Z(-Bend)));
                Vector3 tip1 = m.MultiplyPoint3x4(new Vector3(0f, bow.Length, SimDrawn.Z(-Bend)));
                Vector3 rest = m.MultiplyPoint3x4(new Vector3(0f, 0f, SimDrawn.Z(-Bend)));
                Vector3 nock = Vector3.Lerp(rest, bow.Hand, Mathf.Min(1f, bow.Draw * 1.1f));
                PutCord(tip0, nock);
                PutCord(nock, tip1);
                Vector3 grip = m.MultiplyPoint3x4(Vector3.zero);
                PutArrow(nock, grip - nock + m.MultiplyVector(new Vector3(0f, 0f, SimDrawn.Z(0.05f))), ShotMeshes.ArrowLength);
                return;
            }
        }

        private void AddWeapon(int kind, float[] arms, int i, bool held = true)
        {
            if (!HasWeaponMesh(kind)) return;
            if (!WeaponPlacement.Weapon(arms, i * 9, out Matrix4x4 matrix)) return;
            // (a standard's cloth is cloth: its staff drawn bare here, the cloth by FlagCloths; one that lies has no bearer)
            FlagCloths.Kind soft = FlagCloths.On && _flags != null && kind < _flagKind.Length ? _flagKind[kind] : null;
            if (soft != null && held) FlagCloths.Lean(ref matrix);
            if (soft != null && _flags.Put(soft, kind, matrix, _weaponTint[kind], held ? _frame : null, held ? i : -1, _source.Arena != null ? _source.Arena.GroundY : 0f))
            {
                if (soft.Batch == null) { soft.Batch = new InstanceBatch(_flags.Staff(soft), _material, _shadows); _used.Add(soft.Batch); }
                soft.Batch.Add(matrix, _weaponTint[kind]);
                return;
            }
            Batch(_weaponMesh[kind]).Add(matrix, _weaponTint[kind]);
            // (a Scots soldier's sword has its basket: BasketHilt)
            if (!held || _source.Weapons[kind].Kind != BasketHilt.Sword || i >= _source.FighterCount || !BasketHilt.Wears(_source.Fighter(i).Dress)) return;
            if (_basket == null) { _basket = new InstanceBatch(BasketHilt.Make(), _material, _shadows); _used.Add(_basket); }
            _basket.Add(matrix, new Color32(255, 255, 255, 255));
        }

        /// <summary>Whether this renderer draws a weapon of the bound source (its mesh exists): FigureRenderer leaves its rod out then.</summary>
        public bool Draws(int kind) => HasWeaponMesh(kind);
        public bool DrawsShield(byte shieldKind) => shieldKind > 0 && shieldKind <= _shieldMesh.Length && _shieldMesh[shieldKind - 1] >= 0;

        public void End()
        {
            for (int i = 0; i < _used.Count; i++)
            {
                InstanceBatch batch = _used[i];
                batch.Flush();
                Instances += batch.Drawn;
                Calls += batch.Calls;
            }
            _flags?.End(_frame, Eye);
        }

        private InstanceBatch GlassBatch(int mesh)
        {
            InstanceBatch batch = _glassBatches[mesh];
            if (batch == null)
            {
                batch = _glassBatches[mesh] = new InstanceBatch(_meshes.Glass(mesh), _glass ?? _material, false);
                _used.Add(batch);
            }
            return batch;
        }

        private InstanceBatch CoilBatch(int mesh)
        {
            InstanceBatch batch = _coilBatches[mesh];
            if (batch == null)
            {
                batch = _coilBatches[mesh] = new InstanceBatch(_meshes.Coil(mesh), _coil ?? _material, _shadows);
                _used.Add(batch);
            }
            return batch;
        }

        private InstanceBatch Batch(int mesh)
        {
            InstanceBatch batch = _batches[mesh];
            if (batch == null)
            {
                batch = _batches[mesh] = new InstanceBatch(_meshes.Get(mesh), _material, _shadows);
                _used.Add(batch);
            }
            return batch;
        }
    }
}
