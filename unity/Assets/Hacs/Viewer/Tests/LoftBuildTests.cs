using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The lofted armour's build (<see cref="ArmourBuild.Pieces"/>, src/loftbody.js buildLoftBodySteps for the body style 'base') against
    /// the JS's mesh before the base skin is added (Tests/Golden/loftarmour.json `stages.pre`, unity/Tools~/golden/loftarmour.mjs) for
    /// the two men of the duel pilot: the knight in Gothic plate and the samurai in tosei-do. Counts, triangles, roles, bone lists, stiff
    /// bodies and their kinds exactly; positions, weight positions, ring places and uvs within <see cref="Bar"/>, the gaps printed. (The
    /// golden's sin and cos are correctly rounded (threelite.mjs installPageMath) and its atan2 is V8's fdlibm; with those the build
    /// gives every bit. System.Math's differ from them in the last bit of a few arguments, so a few points differ in their last bit.)
    /// </summary>
    public class LoftBuildTests
    {
        private const double Bar = 1e-12;

        private static LoftArmourGolden _golden;
        private static BaseRig[] _rigs;

        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static LoftArmourGolden Load()
        {
            if (_golden != null) return _golden;
            _rigs = BaseRig.Load(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-basebody.bytes")));
            return _golden = JsonUtility.FromJson<LoftArmourGolden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "loftarmour.json")));
        }

        private static IEnumerable<string> Keys()
        {
            foreach (LoftArmourBody body in Load().bodies) yield return body.key;
        }

        [TestCaseSource(nameof(Keys))]
        public void PiecesMatchTheJsBeforeTheBaseSkin(string key)
        {
            LoftArmourGolden golden = Load();
            LoftArmourBody g = System.Array.Find(golden.bodies, b => b.key == key);
            ArmourMesh mesh = ArmourBuild.Pieces(LoftBuildGolden.RecordOf(g), LoftBuildGolden.DressOf(g), _rigs[g.sex == "female" ? 1 : 0]);
            var failures = new List<string>();
            var report = new StringBuilder();
            double worst = LoftBuildGolden.Compare(g.stages.pre, golden.roles, mesh, failures, report);
            Debug.Log($"{key} ({g.source}): {mesh.Count} vertices, {mesh.Indices.Count / 3} triangles, {mesh.Bodies} stiff bodies; worst gap {worst:E3}\n{report}");
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
            Assert.That(worst, Is.LessThanOrEqualTo(Bar), report.ToString());
        }
    }
}
