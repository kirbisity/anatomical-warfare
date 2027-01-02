// What the linked files name of Unity and of the viewer's Unity half, as little as compiles. Unity's reads are answered from the repository's own files.
using System;
using System.IO;
using Hacs.Sim.Foundation;

namespace UnityEngine
{
    public class TextAsset { public byte[] bytes; }

    public static class Application
    {
        private static string _data;
        /// <summary>unity/Assets of the repository this test was built in.</summary>
        public static string dataPath
        {
            get
            {
                if (_data != null) return _data;
                string at = AppContext.BaseDirectory;
                while (at != null && !Directory.Exists(Path.Combine(at, "unity", "Assets", "Hacs", "Sim", "Data"))) at = Path.GetDirectoryName(at);
                return _data = Path.Combine(at ?? throw new DirectoryNotFoundException("the repository over " + AppContext.BaseDirectory), "unity", "Assets");
            }
        }
    }

    public static class Resources
    {
        public static T Load<T>(string path) where T : class
        {
            string file = Path.Combine(Application.dataPath, "Hacs", "Viewer", "Resources", path + ".bytes");
            return File.Exists(file) ? new TextAsset { bytes = File.ReadAllBytes(file) } as T : null;
        }
    }

    public static class PlayerPrefs { public static string GetString(string key, string none) => none; }
}

namespace Hacs.Viewer
{
    /// <summary>The head's record (Viewer/Face/FaceRecord.cs reads Unity's colours): only what the neck's join reads.</summary>
    public sealed class FaceRecord { public readonly double[] Morph = new double[6]; }

    /// <summary>Viewer/Face/PhotoHead.cs's one number the jaw line reads (no head is drawn here).</summary>
    public static class PhotoHead { public const double MorphGain = 1; }

    /// <summary>No kit is worn here: every man in the lofted clothes the game gives who has none (Render/KitShelf.cs).</summary>
    public sealed class KitSet { public double HeadRadius = 1; }

    public static class KitShelf
    {
        public static ArmourDress Under(ArmourDress dress, DressInputs record) => dress;
        public static FitFinal Cut(FitFinal f, KitSet kit, BoneFrame[] frames, double[] girth, string[] off = null, double head = 1, bool crowd = false) => f;
    }
}

namespace Hacs.Viewer
{
    /// <summary>A fight's event (Viewer/Frames/IFrameSource.cs, of Unity's vectors): only what the dress reads of one.</summary>
    public struct FightEvent { public string Kind, Text; public int Frame, A; }
}
