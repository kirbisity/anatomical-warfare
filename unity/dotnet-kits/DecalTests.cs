using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Hacs.Game.Frames;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Viewer;
using NUnit.Framework;

namespace Hacs.Kits.Tests
{
    /// <summary>
    /// What is laid on cloth as faces of its own (ArmourLoft.DecalOn: a wrapped robe's collar, a coat's lapels, buttons and seams, a board on the back) on every outfit that has any, on bodies thin,
    /// stout, short, tall, old and a woman's: each finds its cloth, as it is lofted and once it is fitted. In the lofted clothes, as a man without a modelled kit is drawn.
    /// </summary>
    public class DecalTests
    {
        private static readonly (string Name, string Inputs)[] Builds =
        {
            ("middling", "\"sex\":\"male\",\"heightCm\":172,\"frame\":\"medium\",\"age\":30,\"exercise\":0.6,\"calories\":2600"),
            ("woman", "\"sex\":\"female\",\"heightCm\":160,\"frame\":\"small\",\"age\":22,\"exercise\":0.33,\"calories\":1120"),
            ("thin", "\"sex\":\"male\",\"heightCm\":173,\"frame\":\"small\",\"age\":49,\"exercise\":0.34,\"calories\":1500"),
            ("stout", "\"sex\":\"male\",\"heightCm\":170,\"frame\":\"large\",\"age\":45,\"exercise\":0.3,\"calories\":4200"),
            ("short", "\"sex\":\"male\",\"heightCm\":150,\"frame\":\"medium\",\"age\":30,\"exercise\":0.6,\"calories\":2100"),
            ("tall", "\"sex\":\"male\",\"heightCm\":198,\"frame\":\"large\",\"age\":30,\"exercise\":0.9,\"calories\":3900"),
            ("old", "\"sex\":\"male\",\"heightCm\":165,\"frame\":\"small\",\"age\":75,\"exercise\":0.2,\"calories\":1700"),
            ("stout woman", "\"sex\":\"female\",\"heightCm\":158,\"frame\":\"large\",\"age\":40,\"exercise\":0.3,\"calories\":3000"),
        };

        private static Tables _tables;
        private static MemoTables _memo;

        private static BodyRecord Man(string json, out DressInputs dress)
        {
            if (_tables == null) Assert.That(DressTables.Get(out _tables, out _memo), DressTables.Error);
            BodyModel model = Bodies.BuildBody(_tables, _tables.Moves, _memo, BodyInputs.Read(Data.Parse("{\"version\":1,\"value\":" + json + "}", "man")["value"], new TableLinks()));
            var world = new World(_tables) { Memo = _memo };
            var man = new Fighter { Body = model };
            HrplBodyRecord r = HrplBody.Record(world, man);
            BodyRecord Of(bool crowd)
            {
                var body = new BodyRecord { Flags = r.Flags, BreastplateFrom = r.Breastplate[0], BreastplateTo = r.Breastplate[1], HeightM = r.HeightM, NeckIndex = r.NeckIndex, Base = new BaseRecord() };
                r.Lengths.CopyTo(body.Lengths, 0);
                r.Segments.SelectMany(s => s).ToArray().CopyTo(body.Segments, 0);
                var shape = HrplBody.BaseRecord(world, man, crowd);
                body.Base.SetScalars(shape.Scalars());
                shape.Rings.CopyTo(body.Base.Rings, 0);
                return body;
            }
            var written = new HrplWriter();
            HrplDress.Write(written, world, man);
            int at = 0;
            dress = DressInputs.Read(written.Done(), ref at);
            return Of(false);
        }

        [Test]
        public void EveryOutfitsDecalsFindTheirClothOnEveryBody()
        {
            Assert.That(DressTables.Get(out Tables t, out _), DressTables.Error);
            BaseRig[] rigs = BaseRig.Load(UnityEngine.Resources.Load<UnityEngine.TextAsset>("hacs-basebody").bytes);
            _ = ArmourPipeline.Spec;
            var wrong = new ConcurrentBag<string>();
            var laid = new ConcurrentDictionary<string, int>();
            ArmourLoft.Say = wrong.Add;
            // (a man and a woman in every design, lofted only, then every body in those that have decals, fitted; the dresses are read on one thread, as in the game, and the lofts made on a few)
            void Fit(IEnumerable<(string Outfit, string Body, string Inputs)> men, bool fit)
            {
                var read = men.Select(m => (m.Outfit, m.Body, Body: Man("{\"name\":\"a man\",\"style\":\"unskilled\"," + m.Inputs + ",\"outfit\":{\"kind\":\"" + m.Outfit.Split('/')[0] + "\",\"design\":" + m.Outfit.Split('/')[1] + "}}", out DressInputs dress),
                    Dress: ArmourPipeline.DressOf(dress))).ToList();
                Parallel.ForEach(read, new ParallelOptions { MaxDegreeOfParallelism = 4 }, m =>
                {
                    try
                    {
                        BaseRig rig = rigs[m.Item3.Has(BodyRecord.Female) ? 1 : 0];
                        if (!fit) { if (Hacs.Viewer.ArmourBuild.Pieces(m.Item3, m.Dress, rig, null).Decals.Count > 0) laid.TryAdd(m.Outfit, 0); return; }
                        FitMesh mesh = ArmourPipeline.Fitted(m.Item3, m.Dress, rig, out _);
                        foreach (DecalLaid decal in mesh.Decals ?? new List<DecalLaid>())
                        {
                            laid.AddOrUpdate(m.Outfit, 1, (_, n) => n + 1);
                            if (decal.FirstOn != 0) wrong.Add(m.Outfit + ", " + m.Item2 + ": a " + decal.Role + " begins off its cloth, on it from row " + decal.FirstOn);
                        }
                    }
                    catch (NotSupportedException) { }   // (an outfit the loft does not draw at all: the viewer's to know)
                    catch (Exception e) { wrong.Add(m.Outfit + ", " + m.Item2 + ": " + e.Message); }
                });
            }
            var designs = new List<string>();
            for (int i = 0; i < t.Outfits.Outfits.Count; i++)
                for (int design = 0; design < (t.Outfits.Outfits.ValueAt(i).Designs?.Length ?? 1); design++) designs.Add(t.Outfits.Outfits.KeyAt(i) + "/" + design);
            Fit(designs.SelectMany(d => Builds.Take(2).Select(b => (d, b.Name, b.Inputs))), false);
            Fit(laid.Keys.ToList().SelectMany(d => Builds.Select(b => (d, b.Name, b.Inputs))), true);
            TestContext.Out.WriteLine(laid.Count + " outfits with decals of " + designs.Count + ", " + laid.Values.Sum() + " laid: " + string.Join(" ", laid.Keys.OrderBy(k => k, StringComparer.Ordinal)));
            Assert.That(laid.Count, Is.GreaterThanOrEqualTo(15));
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong.OrderBy(w => w).Take(60)));
        }

        /// <summary>The last line of defence: a decal with no place on its cloth ends nothing. It is left off and said once.</summary>
        [Test]
        public void ADecalWithNoPlaceIsLeftOffAndSaidOnce()
        {
            var said = new List<string>();
            ArmourLoft.Say = said.Add;
            var rings = new ArmourRings();
            for (int i = 0; i < 3; i++) rings.Add(new ArmourRing { Center = new D3(0, i * 0.1, 0), WidthAxis = new D3(0, 0, 1), DepthAxis = new D3(1, 0, 0), Width = 0.1, Depth = 0.1, T = i * 0.5 });
            var mesh = new ArmourMesh();
            foreach ((double x, double y, double z) in new[] { (0.1, 0.0, -0.1), (0.1, 0.0, 0.1), (0.1, 0.2, 0.0) })
            {
                mesh.Push(new D3(x, y, z));
                mesh.PushWeight(new D3(x, y, z));
            }
            mesh.Indices.AddRange(new[] { 0, 1, 2 });
            var cloth = new NotedPiece { Rings = rings, From = 0, To = 3, CornerFrom = 0, CornerTo = 3, Origin = new D3(0, 0, 0), Up = new D3(0, 1, 0), Left = new D3(0, 0, 1), Ahead = new D3(1, 0, 0) };
            for (int i = 0; i < 2; i++) ArmourLoft.DecalOn(mesh, cloth, ArmourLoft.StripLayout(new[] { 5.0, 0 }, new[] { 4.0, 0 }, 0.01), 0.001, "trim", (ring, front) => null);
            Assert.That(mesh.Count, Is.EqualTo(3), "nothing of it in the mesh");
            Assert.That(mesh.Decals, Is.Empty);
            Assert.That(said.Count, Is.LessThanOrEqualTo(1), "once (none where another test had it said already)");
        }
    }
}
