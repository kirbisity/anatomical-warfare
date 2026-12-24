using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>The colour of each role a lofted body is painted with, in the page's order (wardrobe.js roleColors' object keys).</summary>
    public sealed class RolePalette
    {
        public readonly List<string> Names = new List<string>();
        public readonly List<R128Color> Colors = new List<R128Color>();

        public void Add(string name, R128Color color) { Names.Add(name); Colors.Add(color); }

        /// <summary>The role's colour, or null where the palette has none (the page paints such a vertex in the skin's colour: `byRegion[region] ?? skin`).</summary>
        public R128Color Get(string name)
        {
            int at = Names.IndexOf(name);
            return at < 0 ? null : Colors[at];
        }
    }

    /// <summary>
    /// The page's role colours (src/wardrobe.js roleColors :155-217) and the body's paint (src/render.js paintBody :2462-2490, a lofted body's
    /// branch): each vertex the colour of its role, the garment worn (<see cref="ClothWear"/>), the masks the split reads.
    /// </summary>
    public static class PaintRoles
    {
        /// <summary>JS truthiness of a dress value (null, false, 0, NaN and '' are falsy).</summary>
        public static bool Truthy(DressValue v)
        {
            switch (v.Kind)
            {
                case DressKind.Null:
                case DressKind.False: return false;
                case DressKind.Number: return v.Number != 0 && !double.IsNaN(v.Number);
                case DressKind.String: return v.Text.Length > 0;
                default: return true;
            }
        }

        private static R128Color Darker(R128Color color, double share) => color.Clone().MultiplyScalar(share);

        /// <summary>`new THREE.Color(value ? color(value) : fallback)`: <paramref name="corner"/> the side's colour for the value 'corner' (wardrobe.js dressFor's `color`).</summary>
        private static R128Color Base(DressValue value, double fallback, double corner)
        {
            if (!Truthy(value)) return new R128Color(fallback);
            if (value.IsString) return value.Text == "corner" ? new R128Color(corner) : new R128Color().SetStyle(value.Text);
            if (value.IsNumber) return new R128Color(value.Number);
            throw new ArgumentException("a colour is a number or text, not " + value.Kind);
        }

        private static DressValue Nullish(DressValue a, DressValue b) => a.IsNull ? b : a;

        /// <summary>
        /// wardrobe.js roleColors. <paramref name="dress"/>: an object with the dress's `top`, `bottom`, `armor` and `feet` (as dressFor makes them, null
        /// for none) and `look` (its `belt` and `rope`); <paramref name="corner"/> the side's colour (a hex number); <paramref name="skin"/> the skin's.
        /// </summary>
        public static RolePalette RoleColors(DressValue dress, double corner, R128Color skin)
        {
            DressValue top = dress.Get("top"), bottom = dress.Get("bottom"), armor = dress.Get("armor"), feet = dress.Get("feet"), look = dress.Get("look");
            R128Color topColor = Base(top.Get("color"), 0x888888, corner);
            R128Color kitColor = Base(bottom.Get("color"), 0x888888, corner);
            R128Color armorColor = Base(armor.Get("color"), 0x222222, corner);
            var p = new RolePalette();
            p.Add("skin", skin);
            p.Add("kit", kitColor);
            p.Add("band", new R128Color(0xf4f4f4));
            p.Add("trim2", Truthy(bottom.Get("trim")) || Truthy(bottom.Get("stripe")) ? Base(Nullish(bottom.Get("trim"), bottom.Get("stripe")), 0, corner) : Darker(kitColor, 0.7));
            p.Add("top", topColor);
            p.Add("trim", Truthy(top.Get("trim")) ? Base(top.Get("trim"), 0, corner) : Darker(topColor, 0.75));
            p.Add("stripe", Base(top.Get("stripe"), 0xf2f2f2, corner));
            p.Add("shirt", Base(Nullish(top.Get("shirt"), top.Get("under")), 0xe4e4e6, corner));
            p.Add("tie", Base(top.Get("tie"), 0x8a1f2a, corner));
            p.Add("pattern", Truthy(top.Get("pattern")) || Truthy(top.Get("check")) ? Base(Nullish(top.Get("pattern"), top.Get("check")), 0, corner) : Darker(topColor, 0.55));
            p.Add("lapel", topColor);
            p.Add("collar", Base(top.Get("collar"), topColor.GetHex(), corner));
            DressValue vest = top.Get("vest");
            p.Add("vest", Base(vest.IsString ? vest : DressValue.Null, topColor.GetHex(), corner));
            p.Add("button", Truthy(top.Get("button")) ? Base(top.Get("button"), 0, corner) : Darker(topColor, 0.45));
            p.Add("square", Base(Nullish(top.Get("square"), top.Get("shirt")), 0xf2f2f4, corner));
            p.Add("seam", Darker(topColor, 0.62));
            p.Add("zip", Base(top.Get("zipColor"), 0x1a1b1f, corner));
            p.Add("block", Base(top.Get("block"), topColor.GetHex(), corner));
            p.Add("belt", Base(look.Get("belt"), bottom.Get("kind").AsString() == "slacks" ? 0x151515 : 0x2a1d14, corner));
            p.Add("rope", Base(look.Get("rope"), 0x8a7650, corner));
            p.Add("under", Base(bottom.Get("under"), 0x1c1c22, corner));
            p.Add("mawashi", kitColor);
            p.Add("armor", armorColor);
            p.Add("pad", armorColor.Clone().Lerp(new R128Color(0x555a63), 0.35));
            p.Add("steel", armorColor);
            p.Add("steel2", Darker(armorColor, 0.62));
            p.Add("boot", Base(feet.Get("color"), 0x17171c, corner));
            p.Add("sock", Base(Nullish(feet.Get("socks"), feet.Get("ankles")), 0xdddddd, corner));
            p.Add("top2", topColor);
            p.Add("lace", Base(armor.Get("lace"), 0x1d2a4f, corner));
            p.Add("gold", Base(armor.Get("gold"), 0xd6a743, corner));
            R128Color mail = Base(armor.Get("mail"), 0x8d9097, corner);
            p.Add("mail", mail);
            p.Add("mail2", Darker(Base(armor.Get("mail"), 0x8d9097, corner), 0.6));
            p.Add("leather", Base(armor.Get("leather"), 0x5a3a22, corner));
            p.Add("fur", Base(armor.Get("fur"), 0x6a4a2a, corner));
            p.Add("cloth", Base(armor.Get("cloth"), 0x8a1f22, corner));
            p.Add("cloth2", Base(armor.Get("cloth2"), 0xe8e2d2, corner));
            p.Add("charge", Base(armor.Get("charge").Get("color"), 0xa2201e, corner));
            // (the Unity look's own roles, after the page's: a brigandine's rivet heads (`armor.stud`, else the kit's steel); the cloth sleeve a Ming
            // arm guard's lames are riveted to (`armor.sleeve`, else the top's), its cords (`armor.cords`, else the lace) and the madder leather straps (#8e2927, inside the elite madder range)
            // under each lame (`armor.strap`); a coat's lining where its slits open (`armor.lining`, else the binding))
            p.Add("stud", Truthy(armor.Get("stud")) ? Base(armor.Get("stud"), 0, corner) : armorColor.Clone());
            p.Add("sleeve", Truthy(armor.Get("sleeve")) ? Base(armor.Get("sleeve"), 0, corner) : topColor.Clone());
            p.Add("cords", Truthy(armor.Get("cords")) ? Base(armor.Get("cords"), 0, corner) : p.Get("lace").Clone());
            p.Add("strap", Base(armor.Get("strap"), 0x8e2927, corner));
            p.Add("lining", Truthy(armor.Get("lining")) ? Base(armor.Get("lining"), 0, corner) : p.Get("cloth2").Clone());
            return p;
        }

        /// <summary>
        /// render.js paintBody's colours for a lofted body (:2474-2485, before the garment is worn): each vertex's role colour (the skin's where the
        /// palette has none), as a Float32Array's rounding. A tattooed skin and a style's per-vertex skin tint (:2476-2482) are not ported.
        /// </summary>
        public static float[] Colors(string[] regions, RolePalette palette, R128Color skin)
        {
            var colors = new float[regions.Length * 3];
            for (int vertex = 0; vertex < regions.Length; vertex++)
            {
                R128Color color = palette.Get(regions[vertex]) ?? skin;
                colors[vertex * 3] = (float)color.R;
                colors[vertex * 3 + 1] = (float)color.G;
                colors[vertex * 3 + 2] = (float)color.B;
            }
            return colors;
        }

        /// <summary>render.js :2486: which vertices are bare skin.</summary>
        public static bool[] SkinMask(string[] regions)
        {
            var mask = new bool[regions.Length];
            for (int i = 0; i < regions.Length; i++) mask[i] = regions[i] == "skin";
            return mask;
        }

        /// <summary>
        /// render.js :2489: which vertices are drawn as metal (steel and steel2 unless the armour is leather or horn, `armor.matte`; gold, mail and mail2
        /// always).
        /// </summary>
        public static bool[] SteelMask(string[] regions, bool matte)
        {
            var mask = new bool[regions.Length];
            for (int i = 0; i < regions.Length; i++)
            {
                string r = regions[i];
                mask[i] = (!matte && (r == "steel" || r == "steel2")) || r == "gold" || r == "mail" || r == "mail2";
            }
            return mask;
        }
    }
}
