using System.Collections.Generic;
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
        private int[] _weaponMesh = System.Array.Empty<int>(), _shieldMesh = System.Array.Empty<int>();
        private Color32[] _weaponTint = System.Array.Empty<Color32>(), _shieldTint = System.Array.Empty<Color32>();

        public const string GlassShader = "Hacs/PropsGlass", CoilShader = "Hacs/PropsCoil";

        public WeaponRenderer(WeaponMeshes meshes, Material material, bool castShadows = true)
        {
            long lap = LoadLap.Now;
            _meshes = meshes;
            _material = material;
            _shadows = castShadows;
            _batches = new InstanceBatch[meshes.Count];
            _glassBatches = new InstanceBatch[meshes.Count];
            // (the clear parts, a riot shield's board; where the shader is not there they are drawn in the props' own material)
            Shader glass = ShaderLookup.Find(GlassShader);
            _glass = glass != null ? new Material(glass) { enableInstancing = true } : null;
            _coilBatches = new InstanceBatch[meshes.Count];
            // (the rattan shield's face, its coils drawn procedurally; where the shader is not there, in the props' own material)
            Shader coil = ShaderLookup.Find(CoilShader);
            _coil = coil != null ? new Material(coil) { enableInstancing = true } : null;
            LoadLap.Add("prepare: weapons renderer", lap);
        }

        /// <summary>Instances drawn in the last frame, and the draw calls they took.</summary>
        public int Instances { get; private set; }
        public int Calls { get; private set; }

        /// <summary>Whether a weapon of the source's table has a mesh (else FigureRenderer draws its rod).</summary>
        public bool HasWeaponMesh(int kind) => kind >= 0 && kind < _weaponMesh.Length && _weaponMesh[kind] >= 0;

        /// <summary>Tie the source's weapon and shield tables to the meshes (once for a source; a new source is tied again).</summary>
        public void Bind(IFrameSource source)
        {
            if (ReferenceEquals(_source, source)) return;
            _source = source;
            var weapons = source.Weapons;
            _weaponMesh = new int[weapons.Count];
            _weaponTint = new Color32[weapons.Count];
            for (int i = 0; i < weapons.Count; i++)
            {
                int at = _meshes.IndexOf(weapons[i].Kind, false);
                // (a kind the page draws nothing for, the turret rifle: its rod stays)
                _weaponMesh[i] = at >= 0 && _meshes.File.Entries[at].Vertices > 0 ? at : -1;
                _weaponTint[i] = weapons[i].Colour.a > 0 ? weapons[i].Colour : new Color32(255, 255, 255, 255);
            }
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
        }

        public void Begin()
        {
            Instances = 0;
            Calls = 0;
            for (int i = 0; i < _used.Count; i++) _used[i].ResetStats();
        }

        /// <summary>Add fighter <paramref name="i"/>'s weapons and shield of the frame (all that have a mesh); false for none of them drawn.</summary>
        public void Add(FrameBuffer f, int i)
        {
            byte flags = f.Flags[i];
            if (FrameFlags.HasMain(flags)) AddWeapon(f.MainKind[i], f.MainArms, i);
            if (FrameFlags.HasOff(flags)) AddWeapon(f.OffKind[i], f.OffArms, i);
            if (FrameFlags.HasShield(flags) && f.ShieldKind[i] > 0 && f.ShieldKind[i] <= _shieldMesh.Length)
            {
                int shield = f.ShieldKind[i] - 1;
                int mesh = _shieldMesh[shield];
                var centre = new Vector3(f.ShieldCentre[i * 3], f.ShieldCentre[i * 3 + 1], f.ShieldCentre[i * 3 + 2]);
                if (mesh >= 0 && WeaponPlacement.Shield(f.ShieldFacing, i * 3, centre, out Matrix4x4 matrix))
                {
                    Batch(mesh).Add(matrix, _shieldTint[shield]);
                    if (_meshes.Glass(mesh) != null) GlassBatch(mesh).Add(matrix, _shieldTint[shield]);
                    if (_meshes.Coil(mesh) != null) CoilBatch(mesh).Add(matrix, _shieldTint[shield]);
                }
            }
        }

        /// <summary>Add the weapons standing in wounds (the source's latest): drawn as a held one is, in its kind's batch.</summary>
        public void AddLoose(IFrameSource source)
        {
            var loose = source.Loose;
            var weapons = source.Weapons;
            for (int n = 0; n < loose.Count; n++)
                for (int k = 0; k < weapons.Count; k++)
                    if (weapons[k].Kind == loose[n].Kind) { AddWeapon(k, loose[n].Arms, 0); break; }
        }

        private void AddWeapon(int kind, float[] arms, int i)
        {
            if (!HasWeaponMesh(kind)) return;
            if (WeaponPlacement.Weapon(arms, i * 9, out Matrix4x4 matrix)) Batch(_weaponMesh[kind]).Add(matrix, _weaponTint[kind]);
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
