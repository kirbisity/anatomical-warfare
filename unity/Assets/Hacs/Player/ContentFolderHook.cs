// C-CUT (PARITY D57; unity/Docs~/lead/CONTENT-PACK.md section 3): tells the simulation where the content pack is in a player. The sim is
// plain C# and finds the pack by the environment variable HACS_CONTENT (Hacs.Sim.Foundation.DataFolder.Variable), else above the working
// directory (the editor's project, dotnet-sim); a player's pack is StreamingAssets/Content, which only Unity can name. Set before any scene
// loads, so before the first battle reads its content; a value already set (a test's, a modder's) is kept.
using System;
using System.IO;
using UnityEngine;

namespace Hacs.Player
{
    public static class ContentFolderHook
    {
        public const string Variable = "HACS_CONTENT";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Name()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable))) return;
            Environment.SetEnvironmentVariable(Variable, Path.Combine(Application.streamingAssetsPath, "Content"));
        }
    }
}
