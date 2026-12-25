using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>What the simulation has is drawn as it is (SimSpace, SimDrawn): a man's right hand on his right, a mesh's faces outward, a thing placed by a turn and not by a mirror.</summary>
    public class RightHandDrawnTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        [Test]
        public void HisLeftIsOnHisLeftAndHeLooksAhead()
        {
            // (a man of the simulation facing +x has his left at +z)
            Vector3 left = SimDrawn.At(0, 1, 0.2), right = SimDrawn.At(0, 1, -0.2), ahead = SimDrawn.Ahead(left, right);
            Assert.That(ahead.normalized.x, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(Vector3.Dot(right - left, Vector3.Cross(Vector3.up, ahead)), Is.GreaterThan(0f), "his right hand is on Unity's right of the way he looks");
            Assert.That(Vector3.Dot(SimDrawn.Left(ahead), left), Is.GreaterThan(0f));
            Assert.That(SimDrawn.Sim(left).Z, Is.EqualTo(0.2).Within(1e-6));
        }

        [Test]
        public void AThingIsPlacedByATurnNotAMirror()
        {
            var arms = new float[] { 1, 2, 3, 0, 1, 0, 0, 0, 1 };
            Assert.That(WeaponPlacement.Weapon(arms, 0, out Matrix4x4 weapon), Is.True);
            Assert.That(weapon.determinant, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(WeaponPlacement.Shield(new float[] { 1, 0, 0 }, 0, Vector3.zero, out Matrix4x4 shield), Is.True);
            Assert.That(shield.determinant, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(SimDrawn.Turn(new D3(1, 0, 0), new D3(0, 1, 0), new D3(0, 0, 1)).GetColumn(2).z, Is.EqualTo(1f));
        }

        [Test]
        public void FacesLookOutward()
        {
            WeaponMeshFile weapons = WeaponMeshFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Weapons", "weaponmeshes.bytes")));
            foreach (WeaponMeshFile.Entry e in weapons.Entries) if (e.Vertices > 0) Outward(WeaponMeshes.Make(e), "weapon " + e.Key);
            HelmetMeshFile helmets = HelmetMeshFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmets.bytes")));
            for (int i = 0; i < helmets.Pieces.Length; i += 7) if (helmets.Pieces[i].Vertices > 0) Outward(HelmetMeshes.Make(helmets.Pieces[i]), "helmet " + helmets.Pieces[i].Key);
        }

        // (Unity's front: the cross product of a triangle's sides goes out of it, as its corners' normals do; by area, the most of the mesh)
        private static void Outward(Mesh mesh, string name)
        {
            Vector3[] points = mesh.vertices, normals = mesh.normals;
            int[] triangles = mesh.triangles;
            float with = 0f, against = 0f;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 n = Vector3.Cross(points[triangles[t + 1]] - points[triangles[t]], points[triangles[t + 2]] - points[triangles[t]]);
                if (Vector3.Dot(n, normals[triangles[t]] + normals[triangles[t + 1]] + normals[triangles[t + 2]]) >= 0f) with += n.magnitude; else against += n.magnitude;
            }
            Object.DestroyImmediate(mesh);
            Assert.That(with, Is.GreaterThanOrEqualTo(against), name);
        }
    }
}
