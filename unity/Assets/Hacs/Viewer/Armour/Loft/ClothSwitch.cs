using System;
using System.Globalization;

namespace Hacs.Viewer
{
    /// <summary>
    /// Which cloth the men near the camera wear: 0 today's (the lofted garments and their drapes), 1 the simulated cloth on one man, 2 on two. The Settings screen's Cloth keeps it
    /// (<c>-hacsCloth N</c> goes over it for a run), and photo mode turns it. The solver reads <see cref="Mode"/> each frame, hears <see cref="Changed"/>, and says it is here by <see cref="Ready"/>;
    /// without a solver the switch is only a number and everybody wears today's.
    /// </summary>
    public static class ClothSwitch
    {
        private static int _mode = Asked();

        /// <summary>The solver is in this build (it sets this as it starts).</summary>
        public static bool Ready;

        /// <summary>The mode was turned: a solver taken up settles its cloth on the man as he stands, one put down frees what it holds.</summary>
        public static event Action<int> Changed;

        /// <summary>The solver's own line for the demo's label ("2 men, 1.4 ms"), or null.</summary>
        public static Func<string> Says;

        public static int Mode
        {
            get => _mode;
            set
            {
                int to = value < 0 ? 0 : value > 2 ? 2 : value;
                if (to == _mode) return;
                _mode = to;
                Changed?.Invoke(to);
            }
        }

        /// <summary>The simulated cloth is asked for and there is a solver to make it.</summary>
        public static bool On => Ready && _mode > 0;

        /// <summary>The Settings screen's value taken again (a fight begins).</summary>
        public static void Read() => Mode = Asked();

        private static int Kept()
        {
            string word = UnityEngine.PlayerPrefs.GetString(global::Hacs.Prefs.PrefKeys.Cloth, "");
            return word == "one" ? 1 : word == "two" ? 2 : 0;
        }

        private static int Asked()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? Array.Empty<string>();
            int at = Array.IndexOf(args, "-hacsCloth");
            return at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int mode) ? Math.Max(0, Math.Min(2, mode)) : Kept();
        }
    }
}
