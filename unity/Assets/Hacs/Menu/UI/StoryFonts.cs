using UnityEngine;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The faces the stories are told in, for what is drawn with IMGUI (the cards, the lines on black, the area's name), whose own skin has a plain sans and no Chinese: the menu title's serif,
    /// Cormorant Garamond, and Noto Serif SC beside it (Tools~/story-fonts.py makes both). Held by Resources/StoryFonts.asset, so that a build has them. An absent one falls back to the skin's
    /// or, in Chinese, to the menus' sans.
    /// </summary>
    public sealed class StoryFonts : ScriptableObject
    {
        [SerializeField] private Font latin = null, chinese = null;

        private static StoryFonts _held;

        /// <summary>The serif of the language, or null: the skin's own.</summary>
        public static Font Serif(bool zh)
        {
            if (_held == null) _held = Resources.Load<StoryFonts>("StoryFonts");
            Font font = _held == null ? null : zh ? _held.chinese : _held.latin;
            return font != null ? font : zh ? CjkFonts.Imgui : null;
        }

        /// <summary>How much larger the serif is set than a sans to read as large: Cormorant's small letters are low, the Chinese face fills its square.</summary>
        public static float Larger(bool zh) => zh ? 1.1f : 1.32f;
    }
}
