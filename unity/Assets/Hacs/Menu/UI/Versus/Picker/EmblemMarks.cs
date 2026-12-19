using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The mark on a region or faction tab (menu.js: `regionEmblem(key) ?? uiIcon(glyph)`, `factionEmblem(key) ?? uiIcon(glyph)`): the faction's cell of the emblem sheet
    /// where emblems.json has one, else its glyph from the icon set drawn in the tab's colour. Keys and glyphs come from the content, none is named here. The router hands in
    /// the sheet once the data is loaded.
    /// </summary>
    public static class EmblemMarks
    {
        /// <summary>The side of a tab's mark in pixels (boxer.css `.dw-tab .emblem { --emblem-size: 24px }`).</summary>
        public const float TabSize = 24f;

        private static Emblems _emblems;
        private static Texture2D _sheet;

        public static void Set(Emblems emblems, Texture2D sheet)
        {
            _emblems = emblems;
            _sheet = sheet;
        }

        /// <summary>The key a region's emblem goes by in emblems.json (src/emblems.js regionEmblem).</summary>
        public static string RegionKey(string region) => "region:" + region;

        /// <summary>The mark for an emblem key, or the glyph's icon where the key has no cell; null for neither.</summary>
        public static VisualElement Make(string emblemKey, string glyph, float size)
        {
            if (_emblems != null && _sheet != null && _emblems.TryUv(emblemKey, out float u, out float v, out float w, out float h))
            {
                var image = new Image { image = _sheet, uv = new Rect(u, v, w, h), scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore, name = "tab-emblem" };
                image.style.width = image.style.height = size;
                image.style.flexShrink = 0;
                image.style.marginRight = 5;
                return image;
            }
            if (string.IsNullOrEmpty(glyph)) return null;
            var icon = new IconElement { icon = glyph, name = "tab-glyph" };
            icon.style.width = icon.style.height = size * 0.7f;
            icon.style.flexShrink = 0;
            icon.style.marginRight = 5;
            return icon;
        }
    }
}
