using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>Fable review 1, B #2: the tack drawn at its own size (no swelling from empty sway streams), its irons dark, the eye's glint small.</summary>
    public class TackLooksTests
    {
        private static TackModel Bare()
        {
            TackFile roster = HorseTackRenderer.LoadRoster();
            Assert.NotNull(roster, "Resources/hacs-horsetack-roster.bytes");
            TackModel model = roster.Find(TackFile.SeedlessKeyOf("warhorse", "bare", null, false));
            Assert.NotNull(model, "the bare warhorse's template");
            return model;
        }

        [Test]
        public void ATackMeshCarriesZeroSwayChannels()
        {
            var mesh = new Mesh();
            mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
            HorseTackRenderer.NoSway(mesh, 3);
            foreach (int channel in new[] { 4, 5, 6 })
            {
                var uv = new List<Vector4>();
                mesh.GetUVs(channel, uv);
                Assert.AreEqual(3, uv.Count, "uv" + channel);
                foreach (Vector4 v in uv) Assert.AreEqual(Vector4.zero, v, "uv" + channel + ": no sway, no fall");
            }
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void TheIronsAreDarkAndKeepTheirSize_TheGlintIsSmall()
        {
            TackModel model = Bare();
            int stirrups = 0, bitIron = 0, glints = 0;
            foreach (TackPiece p in model.Pieces)
            {
                TackPiece q = TackLooks.Refine(model, p);
                bool stirrup = p.Part == TackFile.StirrupRing || p.Part == TackFile.StirrupTread;
                if (!stirrup && p.Part != TackFile.Head) { Assert.AreSame(p, q, "a piece left as it is"); continue; }
                for (int v = 0; v < p.Vertices; v++)
                {
                    bool white = p.Colours[v * 3] > 0.9f && p.Colours[v * 3 + 1] > 0.9f && p.Colours[v * 3 + 2] > 0.9f;
                    if (stirrup || (p.Kind == TackFile.Metal && q.Colours[v * 3] == TackLooks.Iron[0]))
                    {
                        Assert.AreEqual(TackLooks.Iron[0], q.Colours[v * 3], "dark iron");
                        if (stirrup) stirrups++; else bitIron++;
                    }
                    if (!white)
                        for (int a = 0; a < 3; a++) Assert.AreEqual(p.Positions[v * 3 + a], q.Positions[v * 3 + a], "drawn at the page's size");
                    else
                    {
                        glints++;
                        Assert.Less(q.Colours[v * 3], 0.7f, "a dimmer glint");
                    }
                }
            }
            Assert.Greater(stirrups, 100, "the irons and treads");
            Assert.Greater(bitIron, 50, "the bit's two rings");
            Assert.Greater(glints, 10, "the two eyes' glints");
        }
    }
}
