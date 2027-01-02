// What the linked files name of Unity and of the viewer's Unity half, as little as compiles: nothing here is called by the tests.
namespace UnityEngine
{
    public class TextAsset { public byte[] bytes; }
    public static class Resources { public static T Load<T>(string path) where T : class => null; }
}

namespace Hacs.Viewer
{
    /// <summary>The head's record (Viewer/Face/FaceRecord.cs reads Unity's colours): only what the neck's join reads.</summary>
    public sealed class FaceRecord { public readonly double[] Morph = new double[6]; }
}

namespace Hacs.Viewer
{
    /// <summary>Viewer/Face/PhotoHead.cs's one number the jaw line reads (no head is drawn here).</summary>
    public static class PhotoHead { public const double MorphGain = 1; }
}
