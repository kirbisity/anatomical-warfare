using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The pre-drawn portraits (GameAssets/portraits: the `small` and `card` sheets and their index, src/portraits.js): a man's picture is the cell of a sheet
    /// shown through an element's background, positioned and sized so that only that cell is seen. The web draws a man the sheets lack live; this menu has no live
    /// drawing, so such a man's frame is left empty.
    /// </summary>
    public sealed class PortraitSheets
    {
        private readonly PortraitIndex _index;
        private readonly Texture2D _small, _card, _sets, _weapons;

        /// <summary>
        /// Up to this width (px) an armour set is shown from the small sheet (64x80: a compact roster list, at its own size); wider (a roster's card at 84, the set's
        /// pop-up at 150) from the sets sheet, which has mipmaps to shrink by.
        /// </summary>
        public const float SmallUpTo = 64f;

        public PortraitSheets(PortraitIndex index, Texture2D small, Texture2D card, Texture2D sets = null, Texture2D weapons = null)
        {
            _index = index;
            _small = small;
            _card = card;
            _sets = sets;
            _weapons = weapons;
        }

        /// <summary>
        /// Shows <paramref name="key"/>'s picture in <paramref name="frame"/>, <paramref name="width"/> wide (its height the cell's proportion). Returns false, the
        /// frame left empty, for a man in neither sheet.
        /// </summary>
        public bool Show(VisualElement frame, string key, float width)
        {
            if (_index == null || !_index.TryCell(key, out PortraitCell cell, width > SmallUpTo)) return false;
            Texture2D sheet = cell.Weapons ? _weapons : cell.Sets ? _sets : cell.Large ? _card : _small;
            if (sheet == null) return false;
            float scale = width / cell.Width, height = cell.Height * scale;
            frame.style.width = width;
            frame.style.height = height;
            frame.style.backgroundImage = new StyleBackground(sheet);
            frame.style.backgroundSize = new BackgroundSize(new Length(cell.Columns * width, LengthUnit.Pixel), new Length(cell.Rows * height, LengthUnit.Pixel));
            frame.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, new Length(-cell.Column * width, LengthUnit.Pixel));
            frame.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, new Length(-cell.Row * height, LengthUnit.Pixel));
            frame.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            return true;
        }
    }
}
