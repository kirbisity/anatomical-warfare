using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Menu.UI
{
    /// <summary>The picker's own words that the web's strings (ui-strings.json) do not have, English and Chinese, by key; an unknown key comes back as itself.</summary>
    public static class PickerWords
    {
        private static readonly Dictionary<string, (string En, string Zh)> Table = new Dictionary<string, (string, string)>
        {
            ["noArmour"] = ("He wears no armour.", "他没有穿甲。"),
            ["autoPlace"] = ("Auto", "自动"),
            ["flagship"]= ("Flagship", "代表人物"),
            ["portraitNote"] = ("Drawn from his name; the web draws him live.", "按姓名生成的头像。"),
        };

        public static string Of(Strings strings, string key)
        {
            if (!Table.TryGetValue(key, out (string En, string Zh) words)) return key;
            return strings.Lang == Lang.En ? words.En : words.Zh;
        }
    }

    /// <summary>The picker's look: the screen's own colours and the flat button, shared by its parts.</summary>
    internal static class PickerStyle
    {
        public static readonly Color Gold = new Color(0.93f, 0.86f, 0.7f);
        public static readonly Color Dim = new Color(0.75f, 0.72f, 0.66f);
        public static readonly Color On = new Color(0.93f, 0.86f, 0.7f, 0.25f);
        public static readonly Color Off = new Color(0, 0, 0, 0.25f);

        /// <summary>A colour as the content writes it ("#A61E22"); the fallback where it does not read.</summary>
        public static Color Parse(string hex, Color fallback) => hex != null && ColorUtility.TryParseHtmlString(hex, out Color colour) ? colour : fallback;

        public static void Border(UnityEngine.UIElements.IStyle style, float width, Color colour)
        {
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = width;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = colour;
        }

        public static UnityEngine.UIElements.Button Flat(string name, int size = 13)
        {
            var button = new UnityEngine.UIElements.Button { name = name };
            button.RemoveFromClassList(UnityEngine.UIElements.Button.ussClassName);
            button.style.backgroundColor = new Color(0, 0, 0, 0.35f);
            button.style.color = Gold;
            button.style.fontSize = size;
            button.style.paddingTop = button.style.paddingBottom = 4;
            button.style.paddingLeft = button.style.paddingRight = 10;
            button.style.marginLeft = button.style.marginTop = button.style.marginBottom = 0;
            button.style.marginRight = 6;
            Border(button.style, 1, new Color(0.93f, 0.86f, 0.7f, 0.5f));
            return button;
        }
    }
}
