using System.IO;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The Chinese font of the menus (D9, D48: Chinese at launch): Noto Sans SC (SIL OFL 1.1), Regular and Bold, fetched into StreamingAssets/Fonts by
    /// unity/Tools~/setup-cjk-font.mjs (not in git). <see cref="Install"/> makes dynamic font assets of them and adds the Regular as a fallback of the panel's text
    /// settings, so a character the Latin faces lack (every Chinese one) is drawn from it; <see cref="Bold"/> is what the title and the names take in Chinese
    /// (the page's 700). Absent files: nothing is installed, <see cref="Present"/> is false, and one warning says what to run; the menus then show Latin text
    /// as before and Chinese as the boxes of the missing glyph, never an exception.
    /// </summary>
    public static class CjkFonts
    {
        /// <summary>The full faces (8 MB each), fetched by setup-cjk-font.mjs; the game loads the subsets below where they are made.</summary>
        public const string FullRegularFile = "NotoSansSC-Regular.otf", FullBoldFile = "NotoSansSC-Bold.otf";

        /// <summary>The faces cut down to the characters the game writes and the common ones (Tools~/subset-cjk-font.py; about 0.9 MB each).</summary>
        public const string SubsetRegularFile = "NotoSansSC-Regular-Subset.otf", SubsetBoldFile = "NotoSansSC-Bold-Subset.otf";

        /// <summary>The files loaded: the subsets where they exist, else the full faces.</summary>
        public static string RegularFile => Pick(SubsetRegularFile, FullRegularFile);

        public static string BoldFile => Pick(SubsetBoldFile, FullBoldFile);

        private static string Pick(string subset, string full) => File.Exists(Path.Combine(Directory, subset)) ? subset : full;

        private static FontAsset _regular, _bold;
        private static bool _warned;
        private static Font _imgui;
        private static bool _imguiTried;

        /// <summary>
        /// The Regular face as a legacy dynamic font, for what is drawn with IMGUI (the live scene's loading card: GUIStyle.font), whose default skin has no Chinese;
        /// null when the fonts are not installed (the default font is kept). Made once, the first time it is asked for.
        /// </summary>
        public static Font Imgui
        {
            get
            {
                if (_imguiTried) return _imgui;
                _imguiTried = true;
                if (!Present) return null;
                try { _imgui = new Font(Path.Combine(Directory, RegularFile)); }
                catch (System.Exception problem)
                {
                    Debug.LogWarning("[menu] the Chinese font could not be loaded for IMGUI: " + problem.Message);
                    _imgui = null;
                }
                return _imgui;
            }
        }

        /// <summary>Where the files are looked for.</summary>
        public static string Directory => Path.Combine(Application.streamingAssetsPath, "Fonts");

        /// <summary>Both files are there.</summary>
        public static bool Present => File.Exists(Path.Combine(Directory, RegularFile)) && File.Exists(Path.Combine(Directory, BoldFile));

        /// <summary>The bold face as a font definition for a label's `-unity-font-definition`, or null when the fonts are not installed.</summary>
        public static FontDefinition? Bold => _bold == null ? (FontDefinition?)null : FontDefinition.FromSDFFont(_bold);

        /// <summary>Loads the fonts and adds the Regular as the panel's fallback (once). Returns whether Chinese has a font.</summary>
        public static bool Install(PanelSettings settings)
        {
            if (_regular != null) return true;
            if (!Present)
            {
                if (!_warned) Debug.LogWarning("[menu] no Chinese font in " + Directory + ": run `node unity/Tools~/setup-cjk-font.mjs` (Chinese text will show as empty boxes until then)");
                _warned = true;
                return false;
            }
            try
            {
                _regular = Make(RegularFile);
                _bold = Make(BoldFile);
                if (settings != null && settings.textSettings != null) settings.textSettings.fallbackFontAssets.Add(_regular);
                return true;
            }
            catch (System.Exception problem)
            {
                Debug.LogWarning("[menu] the Chinese font could not be loaded: " + problem.Message);
                _regular = _bold = null;
                return false;
            }
        }

        // A dynamic font asset of a file: its atlas grows as the characters are met (a CJK face has too many to bake).
        private static FontAsset Make(string file)
        {
            var font = new Font(Path.Combine(Directory, file));
            return FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        }
    }
}
