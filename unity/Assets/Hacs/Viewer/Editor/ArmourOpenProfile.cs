using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Hacs.Sim;
using Hacs.Sim.Engine;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// Where the lofted armour's cost at open goes (slice G4-W1d, finding 3): each stage of a man's build, timed, for each man of a replay, the first pass cold and the
    /// next two warm (the JIT's and the tables' first-use costs are the first's):
    ///   Unity.exe -batchmode -nographics -projectPath unity -executeMethod Hacs.Viewer.Editor.ArmourOpenProfile.Run -replay FILE [-profileLog OUT]
    /// The stages are those of <see cref="ArmourPipeline.Build"/> and <see cref="ArmourSkins.Paint"/>, called in the same order on the same arguments (this reads, it changes nothing).
    /// </summary>
    public static class ArmourOpenProfile
    {
        public static void Run()
        {
            string file = Argument("-replay") ?? throw new ArgumentException("-replay <file> is required");
            string outFile = Argument("-profileLog");
            var report = new StringBuilder();
            try
            {
                var source = RecordedJsFrames.FromFile(file);
                BaseRig[] rigs = BaseRig.Shared();
                for (int pass = 0; pass < 3; pass++)
                {
                    for (int i = 0; i < source.FighterCount; i++)
                    {
                        FighterInfo info = source.Fighter(i);
                        if (info.Body?.Base == null || info.Dress == null) continue;
                        BaseRig rig = rigs[info.Body.Has(BodyRecord.Female) ? 1 : 0];
                        string line = "pass " + pass + " man " + i + " (" + info.Name + "): " + Stages(info, rig);
                        Debug.Log("[profile] " + line);
                        report.AppendLine(line);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[profile] " + e);
                global::Hacs.Prefs.EditorArgs.Exit(1);
                return;
            }
            if (outFile != null) File.WriteAllText(outFile, report.ToString());
            global::Hacs.Prefs.EditorArgs.Exit(0);
        }

        private static string Stages(FighterInfo info, BaseRig rig)
        {
            var times = new StringBuilder();
            var clock = Stopwatch.StartNew();
            void Lap(string name) { times.Append(name).Append(' ').Append(clock.Elapsed.TotalMilliseconds.ToString("0")).Append(" ms, "); clock.Restart(); }

            BodyRecord body = info.Body;
            ArmourDress dress = ArmourPipeline.DressOf(info.Dress);
            Lap("dressOf");
            ArmourMesh built = ArmourBuild.Pieces(body, dress, rig);
            Lap("build");
            FitMesh mesh = FitFromBuild.Mesh(built, out FitPart[] partList);
            var parts = new ArmourParts(built, partList, dress, ArmourPipeline.Spec);
            Lap("toFit");
            FitBaseSkin.Add(mesh, body, rig, parts, partList, ArmourPipeline.Spec);
            Lap("baseSkin");
            FitCloth.Run(mesh, partList, parts, ArmourPipeline.Spec, PaintRoles.Truthy(dress.Look.Get("armor")));
            Lap("cloth");
            FitBoards.RidePieces(mesh);
            FitBoards.CapsFollow(mesh, ArmourPipeline.Spec);
            FitBoards.ClearBoards(mesh);
            Lap("boards");
            FitFinishInputs.LoftJoints(body, rig, out D3[] points, out BoneFrame[] frames);
            var inputs = new FitFinishInputs
            {
                Frames = frames, Points = points, Look = dress.Look, Faction = dress.Faction, Outfit = dress.Outfit,
                Tight = dress.Look.Get("fit").AsString() == "tight", RibBand = false, HideCovered = true, HeatBoneNames = FitFinishInputs.HeatNamesOf(rig), SkinRig = rig,
            };
            FitFinal final = FitFinish.Run(mesh, parts, ArmourPipeline.Spec, inputs);
            Lap("finish");
            ArmourPaint paint = ArmourSkins.Paint(body, info.Dress, rig, (info.Skin.r << 16) | (info.Skin.g << 8) | info.Skin.b, (info.CornerColour.r << 16) | (info.CornerColour.g << 8) | info.CornerColour.b);
            double paintAll = clock.Elapsed.TotalMilliseconds;
            // (paint repeats build, fit and finish: what it costs beyond them is its own paint and split)
            times.Append("paint+split (whole, with its own build) ").Append(paintAll.ToString("0")).Append(" ms, ");
            clock.Restart();
            ArmourSkin made = ArmourSkins.Make(paint, Shader.Find(BattleViewer.ArmourShader), "profile");
            Lap("make (mesh, materials)");
            UnityEngine.Object.DestroyImmediate(made.Split.Mesh);
            clock.Restart();
            if (final != null) times.Append("vertices ").Append(final.Vertices).Append(", triangles ").Append(final.Indices.Length / 3);
            return times.ToString();
        }

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
