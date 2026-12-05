using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The fit of helmets, hats, hoods and war masks to the head they are worn on (slice G4-W2b: Head/HelmetFit.cs, Head/HeadTuck.cs) against the page's own headfit.js and
    /// render.js fitMasksToFace (Tests/Golden/helmetfit.json, golden/helmetfit.mjs): the heads are G5a's (HeadGeometries), built from the pilots' recorded casts in the order
    /// the golden builds the page's (the jaw lines are cached by their key: HeadJaw.Forget), the pieces are the data file's. What fitHeadgear returned, the mask's scale and the
    /// fitted pieces' positions (every 7th vertex of each piece) must come out as the page's.
    /// </summary>
    public class HelmetFitTests
    {
        [Serializable] private class Golden { public int stride; public ManRow[] men; }
        [Serializable] private class ManRow { public string key, fight, headKind, breadth, maskScale; public int fighter; public FitRow[] fits; public PieceRow[] pieces; }
        [Serializable] private class FitRow { public string group, widen, numbers; public int done; }
        [Serializable] private class PieceRow { public string key, positions; public int vertices; }

        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static Golden _golden;
        private static HelmetMeshFile _file;
        private static readonly Dictionary<string, ManFit> Fits = new Dictionary<string, ManFit>();
        private static readonly Dictionary<string, FitHead> Heads = new Dictionary<string, FitHead>();

        private static Golden Gold => _golden ??= JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "helmetfit.json")));
        private static HelmetMeshFile File_ => _file ??= HelmetMeshFile.FromBytes(System.IO.File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmets.bytes")));

        private static double F64(string text) => BitConverter.Int64BitsToDouble((long)ulong.Parse(text.Substring(text.IndexOf(' ') + 1), NumberStyles.HexNumber));
        private static float[] F32s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static double[] F64s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }

        /// <summary>The fit of every man the golden has, made once: the heads built in the golden's order (each pilot's men in turn: those drawn in full with a cast and no closed helm).</summary>
        private static void Make()
        {
            if (Fits.Count > 0) return;
            FaceData data = FaceData.Load(System.IO.File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-faces.bytes")));
            HeadJaw.Forget();
            foreach (string fight in new[] { "duel", "staff", "2v2", "mounted", "sarhu60" })
            {
                RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", fight + ".bytes"));
                int redLead = CrowdLod.LeadOf(replay, 0), blueLead = CrowdLod.LeadOf(replay, 1);
                for (int i = 0; i < replay.FighterCount; i++)
                {
                    bool full = !CrowdLod.Crowded(replay.FighterCount) || i == redLead || i == blueLead;
                    BodyRecord body = replay.Fighter(i).Body;
                    FaceRecord face = body?.Face;
                    if (!full || face?.Cast == null || face.Closed) continue;
                    double radius = body.Lengths[BodyRecord.HeadRadius];
                    HeadGeometry g = HeadGeometries.Build(data, face, body.Has(BodyRecord.Female), radius, false);
                    var head = new FitHead(g.Positions, g.Normals, g.Uvs, g.SkullVertices, true, radius);
                    string key = fight + "/" + i;
                    Heads[key] = head;
                    int[] pieces = PiecesOf(key);
                    if (pieces.Length == 0) continue;
                    Fits[key] = HelmetFit.Of(File_, pieces, head);
                }
            }
        }

        private static int[] PiecesOf(string key)
        {
            var list = new List<int>();
            for (int i = 0; i < File_.Pieces.Length; i++) if (File_.Pieces[i].Man == key) list.Add(i);
            return list.ToArray();
        }

        [Test]
        public void TheFitOfEveryHelmetIsThePagesOwn_SeatSizeLiePositions()
        {
            Make();
            Golden g = Gold;
            Assert.Greater(g.men.Length, 6, "the pilots' men with a helmet to fit");
            double worst = 0;
            int compared = 0;
            foreach (ManRow want in g.men)
            {
                Assert.IsTrue(Fits.TryGetValue(want.key, out ManFit fit), want.key + ": fitted");
                Assert.AreEqual(want.fits.Length, fit.Groups.Count, want.key + " groups");
                for (int k = 0; k < want.fits.Length; k++)
                {
                    FitRow row = want.fits[k];
                    string at = want.key + " " + row.group;
                    Assert.AreEqual(row.group, fit.Groups[k], at);
                    Assert.AreEqual(F64(row.widen), fit.Widens[k], 1e-12, at + " widened to the broad head");
                    FitResult done = fit.Results[k];
                    Assert.AreEqual(row.done == 1, done != null, at + " measured");
                    if (done == null) continue;
                    double[] n = F64s(row.numbers);
                    // (the measures first: a seat that differs begins in what was measured)
                    Assert.AreEqual(n[5], done.Eye, 1e-9, at + " eye");
                    Assert.AreEqual(n[6], done.Brow, 1e-9, at + " brow");
                    if (double.IsNaN(n[7])) Assert.IsNull(done.Band, at + " band"); else Assert.AreEqual(n[7], done.Band.Value, 1e-9, at + " band");
                    if (double.IsNaN(n[8])) Assert.IsNull(done.Brim, at + " brim"); else Assert.AreEqual(n[8], done.Brim.Value, 1e-9, at + " brim");
                    Assert.AreEqual(n[9] == 1, done.Covers, at + " covers");
                    Assert.AreEqual(n[0], done.Lift, 1e-9, at + " lift");
                    Assert.AreEqual(n[1], done.WidenX, 1e-9, at + " widen x");
                    Assert.AreEqual(n[2], done.WidenZ, 1e-9, at + " widen z");
                    Assert.AreEqual((int)n[3], done.Laid, at + " points laid");
                    Assert.AreEqual((int)n[4], done.Seen, at + " points seen");
                }
                Assert.AreEqual(F64(want.maskScale), fit.MaskScale, 1e-9, want.key + " the war mask's scale");
                int[] pieces = PiecesOf(want.key);
                foreach (PieceRow piece in want.pieces)
                {
                    int slot = Array.FindIndex(pieces, p => File_.Pieces[p].Key == piece.key);
                    Assert.GreaterOrEqual(slot, 0, piece.key);
                    HelmetPiece p = File_.Pieces[pieces[slot]];
                    Assert.AreEqual(piece.vertices, p.Vertices, piece.key + " vertices");
                    float[] sampled = F32s(piece.positions);
                    double[] m = fit.Adjust[slot];
                    float[] source = fit.Laid[slot] ?? p.Positions;
                    for (int s = 0; s * 3 < sampled.Length; s++)
                    {
                        int v = s * g.stride;
                        double x = source[v * 3], y = source[v * 3 + 1], z = source[v * 3 + 2];
                        if (m != null)
                        {
                            double ox = m[0] * x + m[4] * y + m[8] * z + m[12], oy = m[1] * x + m[5] * y + m[9] * z + m[13], oz = m[2] * x + m[6] * y + m[10] * z + m[14];
                            x = ox; y = oy; z = oz;
                        }
                        double d = Math.Max(Math.Abs(x - sampled[s * 3]), Math.Max(Math.Abs(y - sampled[s * 3 + 1]), Math.Abs(z - sampled[s * 3 + 2])));
                        worst = Math.Max(worst, d);
                        Assert.Less(d, 2e-5, piece.key + " vertex " + v);
                        compared++;
                    }
                }
            }
            Debug.Log("[helmetfit] " + compared + " fitted vertices compared with the page's; the largest difference: " + worst);
        }

        [Test]
        public void ARigidHelmetIsMadeLargerOrRaisedAndAClosedOneIsLeftAlone()
        {
            Make();
            ManFit kabuto = Fits["duel/1"];
            Assert.Greater(kabuto.Results[0].Lift, 0.0, "the kabuto is raised to its seat over the brows");
            Assert.Greater(kabuto.MaskScale, 1.0, "the menpo is drawn out clear of the face");
            Assert.IsFalse(Fits.ContainsKey("duel/0"), "a closed helm (the sallet's bascinet) is not fitted: the page skips it");
            Assert.Greater(Fits["2v2/3"].Results[0].Laid, 0, "the cloth wrap is laid over the head");
        }
    }
}
