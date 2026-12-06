// Stand-ins for the compile check only (Hacs.Viewer.Audio.Check.csproj): the members of the viewer's and the assets' types that
// Assets/Hacs/Viewer/Audio/Play uses, with the real ones' signatures (Assets/Hacs/Viewer/BattleViewer.cs, Playback/OrbitRig.cs,
// GameAssets/Runtime/GameAssets.cs). Unity compiles Play against the real types; nothing here is in the game.

using UnityEngine;

namespace Hacs.Viewer
{
    public sealed class BattleViewer : MonoBehaviour
    {
        private Camera viewCamera = null;
        private OrbitRig _rig = null;
        public Camera ViewCamera => viewCamera;
        public OrbitRig Rig => _rig;
    }

    public sealed class OrbitRig
    {
        public Vector3 Target = new Vector3(0, 1.1f, 0);
    }
}

namespace Hacs.Assets
{
    public static class GameAssets
    {
        public static bool Has(string key) => false;
        public static AudioClip Audio(string key) => null;
        public static TextAsset Text(string key) => null;
    }
}
