using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The Unity meshes of <see cref="WeaponMeshFile"/>'s kinds, made once. The JS world is right handed and Unity's is not: each mesh is mirrored
    /// as the simulation's axes are drawn (SimDrawn), as the lofted bodies are (RENDER-PORT.md, Axes).
    /// A vertex carries the albedo in its colour (alpha 255: the side's colour tints it, see Hacs/Props), and in uv0 its smoothness (x) and metalness (y).
    /// </summary>
    public sealed class WeaponMeshes
    {
        private readonly WeaponMeshFile _file;
        private readonly Mesh[] _meshes;
        private readonly Mesh[] _glass, _coil;
        private readonly bool[] _glassMade, _coilMade;

        public WeaponMeshes(WeaponMeshFile file)
        {
            long lap = LoadLap.Now;
            _file = file;
            // (after the file's own, a place for each army's flag: its kind's staff and cloth with its own painting)
            int all = file.Entries.Length + ArmyFlagCloths.Flags.Flags.Count;
            _meshes = new Mesh[all];
            _glass = new Mesh[all];
            _glassMade = new bool[all];
            _coil = new Mesh[all];
            _coilMade = new bool[all];
            LoadLap.Add("prepare: weapon meshes", lap);
        }

        /// <summary>The rattan face of the kind at <paramref name="index"/> drawn apart in Hacs/PropsCoil (the Ming rattan shield: <see cref="ShieldFaces"/>), or null.</summary>
        public Mesh Coil(int index)
        {
            if (_coilMade[index]) return _coil[index];
            _coilMade[index] = true;
            if (index >= _file.Entries.Length) return null;
            WeaponMeshFile.Entry e = _file.Entries[index];
            WeaponMeshFile.Entry face = e.Kind == 1 && e.Key == ShieldFaces.Tengpai && e.Vertices > 0 ? ShieldFaces.RattanFaceOf(e) : null;
            return _coil[index] = face == null ? null : Make(face);
        }

        /// <summary>The clear part of the kind at <paramref name="index"/> drawn apart (the riot shield's board: <see cref="RiotShield"/>), or null.</summary>
        public Mesh Glass(int index)
        {
            if (_glassMade[index]) return _glass[index];
            _glassMade[index] = true;
            if (index >= _file.Entries.Length) return null;
            WeaponMeshFile.Entry e = _file.Entries[index];
            WeaponMeshFile.Entry glass = e.Kind == 1 && e.Key == RiotShield.Key && e.Vertices > 0 ? RiotShield.Glass(e) : null;
            return _glass[index] = glass == null ? null : Make(glass);
        }

        public WeaponMeshFile File => _file;
        public int Count => _meshes.Length;

        /// <summary>The index of a kind's mesh (a weapon's or a shield's), or -1.</summary>
        public int IndexOf(string key, bool shield) => _file.IndexOf(key, shield ? 1 : 0);

        /// <summary>The mesh at <paramref name="index"/>, made on first use (the heater cut and painted as the page paints it: <see cref="HeaterShield"/>).</summary>
        public Mesh Get(int index) => _meshes[index] ??= Make(Drawn(_file.Entries[index]));

        /// <summary>The place of the mesh of an army's flag on the kind at <paramref name="kind"/>, made on first use.</summary>
        public int FlagAt(int kind, Hacs.Content.ArmyFlag flag)
        {
            int at = _file.Entries.Length;
            while (ArmyFlagCloths.Flags.Flags[at - _file.Entries.Length] != flag) at++;
            _meshes[at] ??= Make(StandardCloths.Paint(Butted(_file.Entries[kind]), flag.Name));
            return at;
        }

        /// <summary>The entry as the viewer draws it: the baked one, but the heater's and the oval's (whose painting the bake could not carry) made by <see cref="HeaterShield"/> and <see cref="OvalShield"/>,
        /// and a standard's cloth painted as the page paints it (<see cref="StandardCloths"/>).</summary>
        public static WeaponMeshFile.Entry Drawn(WeaponMeshFile.Entry e)
        {
            if (e.Kind == 0) return StandardCloths.Paint(Butted(e));
            if (e.Kind != 1 || e.Vertices == 0) return e;
            if (e.Key == HeaterShield.Key) return HeaterShield.Make(e);
            // (the late Roman oval: its baked face is the uncut painted rectangle, the square plane behind the oval)
            if (e.Key == OvalShield.Key && OvalShield.FaceVertices(e) > 0) return OvalShield.Make(e);
            // (the riot shield: its clear board drawn apart, see-through: Glass)
            if (e.Key == RiotShield.Key) return RiotShield.Opaque(e);
            // (the scutum: the legion's wings and thunderbolt on its field; the rattan shield: its face drawn apart, Coil)
            if (e.Key == ShieldFaces.Scutum) return ShieldFaces.ScutumWithMotif(e);
            if (e.Key == ShieldFaces.Tengpai && ShieldFaces.RattanFaceOf(e) != null) return ShieldFaces.RattanRest(e);
            return e;
        }

        /// <summary>The standard at <paramref name="kind"/> as it is drawn, before its cloth is painted (<see cref="FlagCloths"/> draws the cloth).</summary>
        public WeaponMeshFile.Entry Standard(int kind) => Butted(_file.Entries[kind]);

        /// <summary>A polearm's butt as long as the weapon table has its haft (<see cref="WeaponHold.Cut"/>): a two-handed weapon's of a man's height and more, no gun's or bow's.</summary>
        private static WeaponMeshFile.Entry Butted(WeaponMeshFile.Entry e)
        {
            if (e.Vertices == 0 || !DressTables.Get(out Hacs.Sim.Engine.Tables tables, out _)) return e;
            Hacs.Sim.WeaponSpec w = null;
            try { w = tables.Weapons.Weapons[e.Key]; } catch (System.Exception) { }
            return w == null || w.Ranged == true || !(w.Handle >= 0.4) || !(w.Length >= 1.4) ? e : WeaponHold.Cut(e, w.Handle.Value);
        }

        /// <summary>
        /// The wood a weapon is drawn in where the page's colour for it is a near-black brown (sRGB 42, 28, 20: linear albedo 0.01-0.02), which drew every bow's
        /// stave, the kontos' shaft, the club and the nu's stock black under any light. Self bows are yew, elm or ash, a golden brown; the composite bows'
        /// horn-and-sinew backs are covered in bark or lacquered leather, a darker red-brown; the kontos' shaft is the spears' ash (0x7a5530). Keyed by the kind
        /// and the page's colour: the lacquered black of the yumi and the yari stays, and so does every grip and binding the page drew dark.
        /// </summary>
        private static readonly System.Collections.Generic.Dictionary<(string, int), Color32> Woods = new System.Collections.Generic.Dictionary<(string, int), Color32>
        {
            [("bow", 0x2a1c14)] = new Color32(150, 104, 62, 0),
            [("longbow", 0x2a1c14)] = new Color32(150, 104, 62, 0),
            [("compositeBow", 0x2a1c14)] = new Color32(118, 70, 44, 0),
            [("chineseBow", 0x2a1c14)] = new Color32(118, 70, 44, 0),
            [("manchuBow", 0x2a1c14)] = new Color32(118, 70, 44, 0),
            [("kontos", 0x3a2416)] = new Color32(122, 85, 48, 0),
            [("clava", 0x3a2416)] = new Color32(110, 78, 48, 0),
            [("nu", 0x1c1612)] = new Color32(78, 52, 34, 0),
        };

        internal static Color32 Wood(WeaponMeshFile.Entry e, Color32 c) =>
            e.Kind == 0 && c.a == 0 && Woods.TryGetValue((e.Key, (c.r << 16) | (c.g << 8) | c.b), out Color32 wood) ? wood : c;

        /// <summary>The mesh of a file entry as Unity has it: as SimDrawn lays it.</summary>
        public static Mesh Make(WeaponMeshFile.Entry e)
        {
            int n = e.Vertices;
            var vertices = new Vector3[n];
            var normals = new Vector3[n];
            var colours = new Color32[n];
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                vertices[i] = new Vector3(e.Positions[i * 3], e.Positions[i * 3 + 1], SimDrawn.Z(e.Positions[i * 3 + 2]));
                normals[i] = new Vector3(e.Normals[i * 3], e.Normals[i * 3 + 1], SimDrawn.Z(e.Normals[i * 3 + 2]));
                colours[i] = Wood(e, new Color32(e.Rgba[i * 4], e.Rgba[i * 4 + 1], e.Rgba[i * 4 + 2], e.Rgba[i * 4 + 3]));
                uv[i] = new Vector2(e.Smooth[i] / 255f, e.Metal[i] / 255f);
            }
            var triangles = new int[e.Indices.Length];
            for (int t = 0; t < triangles.Length; t += 3)
            {
                triangles[t] = e.Indices[t];
                triangles[t + 1] = e.Indices[t + SimDrawn.B];
                triangles[t + 2] = e.Indices[t + SimDrawn.C];
            }
            var mesh = new Mesh { name = (e.Kind == 0 ? "weapon " : "shield ") + e.Key };
            if (n > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.colors = LookColor.ToLinear(colours);
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>
    /// Where a weapon or a shield stands in the world, from what the replay holds of weaponview.js updateArms (HRPL v3): the JS matrix it builds with
    /// makeBasis and setPosition, carried into Unity's axes. The meshes are as SimDrawn lays it (<see cref="WeaponMeshes"/>), so a vertex v' = S v is drawn
    /// at S M v = (S M S) v': the matrix here is S M S, whose columns are the JS basis' columns mirrored, the third turned over once more.
    /// </summary>
    public static class WeaponPlacement
    {
        // (The buffer holds JS vectors with z as drawn; J turns one back, or a JS vector into Unity's: the same flip.)
        private static Vector3 J(float x, float y, float z) => new Vector3(x, y, SimDrawn.Z(z));

        /// <summary>
        /// The matrix of the weapon whose nine arms floats start at <paramref name="at"/> (origin, +y, +z): false if it has no direction. The replay's
        /// vectors are quantised (1 mm), so +y is made unit and +z square to it again before +x = y cross z (JS: makeBasis(flat, along, edge)).
        /// </summary>
        public static bool Weapon(float[] arms, int at, out Matrix4x4 matrix)
        {
            matrix = Matrix4x4.identity;
            Vector3 origin = J(arms[at], arms[at + 1], arms[at + 2]);
            Vector3 y = J(arms[at + 3], arms[at + 4], arms[at + 5]);
            Vector3 z = J(arms[at + 6], arms[at + 7], arms[at + 8]);
            if (y.sqrMagnitude < 1e-6f) return false;
            y.Normalize();
            z -= y * Vector3.Dot(z, y);
            if (z.sqrMagnitude < 1e-6f) return false;
            z.Normalize();
            Vector3 x = Vector3.Cross(y, z);
            // S M S: column j is s_j times the mirror of the JS column (s = 1, 1, -1)
            matrix.SetColumn(0, Mirror(x, 0));
            matrix.SetColumn(1, Mirror(y, 0));
            matrix.SetColumn(2, Mirror(z * Hacs.Sim.SimSpace.Side, 0));
            matrix.SetColumn(3, Mirror(origin, 1));
            return true;
        }

        /// <summary>
        /// The shield's matrix (weaponview.js drawMounted): across = up x facing, upright = facing x across, makeBasis(across, upright, facing) at the centre.
        /// <paramref name="facing"/> is three floats at <paramref name="at"/> of the buffer's (z as drawn), <paramref name="centre"/> the shield's centre in Unity's axes.
        /// </summary>
        public static bool Shield(float[] facing, int at, Vector3 centre, out Matrix4x4 matrix)
        {
            matrix = Matrix4x4.identity;
            Vector3 f = J(facing[at], facing[at + 1], facing[at + 2]);
            if (f.sqrMagnitude < 1e-6f) return false;
            f.Normalize();
            Vector3 across = Vector3.Cross(Vector3.up, f);
            if (across.sqrMagnitude < 1e-8f) return false;
            across.Normalize();
            Vector3 upright = Vector3.Cross(f, across).normalized;
            matrix.SetColumn(0, Mirror(across, 0));
            matrix.SetColumn(1, Mirror(upright, 0));
            matrix.SetColumn(2, Mirror(f * Hacs.Sim.SimSpace.Side, 0));
            matrix.SetColumn(3, new Vector4(centre.x, centre.y, centre.z, 1));
            return true;
        }

        /// <summary>A shield lying: its middle, its height's way and its face's (Unity's axes), as it fell.</summary>
        public static Matrix4x4 Lying(float[] arms)
        {
            Vector3 up = J(arms[3], arms[4], arms[5]).normalized, f = J(arms[6], arms[7], arms[8]).normalized;
            var matrix = Matrix4x4.identity;
            matrix.SetColumn(0, Mirror(Vector3.Cross(up, f), 0));
            matrix.SetColumn(1, Mirror(up, 0));
            matrix.SetColumn(2, Mirror(f * Hacs.Sim.SimSpace.Side, 0));
            matrix.SetColumn(3, new Vector4(arms[0], arms[1], arms[2], 1));
            return matrix;
        }

        private static Vector4 Mirror(Vector3 jsVector, float w) => new Vector4(jsVector.x, jsVector.y, SimDrawn.Z(jsVector.z), w);
    }
}
