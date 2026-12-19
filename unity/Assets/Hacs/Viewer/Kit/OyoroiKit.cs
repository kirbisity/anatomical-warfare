using System;
using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The o-yoroi drawn (oyoroi.js buildOyoroiBox / buildOyoroiHanging): the great armour of the Heian-Kamakura mounted archer, whose box, skirt panels
    /// and shoulder boards are rigid pieces of their own, standing off the man's body (the loft draws only what is worn on his limbs). On the chest
    /// bone at the neck: the do (a rounded box of laced rows, open on the right where the waidate closes it), the gilt breast and back plates, the
    /// stencilled leather front, the watagami straps, the two small chest plates, the agemaki bow, the ebira (quiver) and the two sode (great shoulder
    /// boards), hung at an angle out from the arm. On the pelvis bone: the four kusazuri (skirt panels), each flaring out from the do's hem. A laced
    /// surface is drawn as the web's kebiki odoshi reads: close-set rows, each a lacquered band of plate heads over a longer band of the lace's silk,
    /// the lace a little proud. The web hangs the sode and kusazuri as swinging pieces; here they are held at their rest angle.
    /// </summary>
    public static class OyoroiKit
    {
        // oyoroi.js OYOROI
        private const float BoxDepth = 0.8f, BoxWidth = 1.12f, BoxMargin = 0.05f, BoxTop = 0.06f, BoxBottom = 0.84f, BoxSquare = 2.5f, BoxChest = 0.08f, BoxWaist = 0.1f;
        private const float RowsPerMetre = 34;
        private const float SodeWidth = 0.3f, SodeHeight = 0.36f, SodeRadius = 0.42f, SodeOut = 0.05f, SodeTilt = 0.28f;
        private const float SkirtHeight = 0.36f, SkirtSpan = 1.45f, SkirtFlare = 1.3f;
        private const int QuiverArrows = 14;

        /// <summary>Whether an outfit's armour is the o-yoroi.</summary>
        public static bool Is(DressValue armor) => armor != null && armor.IsObject && armor.Get("kind").AsString() == "oyoroi";

        /// <summary>The pieces of an o-yoroi for <paramref name="body"/>, in the armour's own colours (<c>color</c> lacquer, <c>lace</c>, <c>gold</c>, <c>leather</c>, <c>stencil</c>).</summary>
        public static List<RobotShell.Piece> Build(BodyRecord body, DressValue armor)
        {
            float s = (float)(body.HeightM / 1.8);
            float trunk = (float)body.Lengths[BodyRecord.Trunk];
            float skin = (float)body.SkinRadius(BodyRecord.TrunkSegment);
            float depth = skin * BoxDepth + BoxMargin * s, width = skin * BoxWidth + BoxMargin * s;
            float top = -BoxTop * trunk, bottom = -BoxBottom * trunk, height = top - bottom;
            float thick = 0.012f * s;

            var plate = new MachineParts.Finish(MachineLook.Hex(armor.Get("color"), 0x16141a), 0.55f, 0.15f);
            var lace = new MachineParts.Finish(MachineLook.Hex(armor.Get("lace"), 0xc0281e), 0.3f, 0f);
            var gold = new MachineParts.Finish(MachineLook.Hex(armor.Get("gold"), 0xd6a743), 0.6f, 0.6f);
            var leather = new MachineParts.Finish(MachineLook.Hex(armor.Get("leather"), 0x5a4430), 0.2f, 0f);
            var stencil = new MachineParts.Finish(MachineLook.Hex(armor.Get("stencil"), 0xd8c08a), 0.2f, 0f);
            var silk = new MachineParts.Finish(0xc0281e, 0.3f, 0f);
            var black = new MachineParts.Finish(0x141214, 0.6f, 0.1f);
            var shaft = new MachineParts.Finish(0xc9a86a, 0.3f, 0f);
            var fletch = new MachineParts.Finish(0xe8e4da, 0.1f, 0f);

            var pieces = new List<RobotShell.Piece>();
            MachineParts PieceOn(int bone, int at, string name)
            {
                var p = new RobotShell.Piece { Bone = bone, At = at, Name = name };
                pieces.Add(p);
                return p.Parts;
            }

            // ---- the chest: collar frame, x forward, y up the spine, z to the left
            MachineParts chest = PieceOn(Rig.Chest, P.Neck, "oyoroiChest");
            int rows = Mathf.Max(3, Mathf.RoundToInt(height * RowsPerMetre));
            // the do: a superellipse in section, a swell at the breast and a draw at the waist, open on the right (-z) by a gap
            float power = 2f / BoxSquare;
            float Signed(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), power);
            const float gap = 0.32f;
            Vector3 DoAt(float u, float v, float lift)
            {
                float pinch = 1 + BoxChest * Mathf.Exp(-Sq((v - 0.22f) / 0.2f)) - BoxWaist * Mathf.Exp(-Sq((v - 0.7f) / 0.18f));
                float t = -Mathf.PI / 2 + gap / 2 + u * (Mathf.PI * 2 - gap);
                var p = new Vector3(Signed(Mathf.Cos(t)) * depth * pinch, top + (bottom - top) * v, Signed(Mathf.Sin(t)) * width * pinch);
                var radial = new Vector3(p.x / depth, 0, p.z / width);
                return p + radial.normalized * lift;
            }
            Laced(chest, plate, lace, DoAt, 40, rows, 0.004f * s, flip: true, both: false, Matrix4x4.identity);
            // the waidate: a separate laced plate closing the right side, a little proud of the do
            Curved(chest, plate, lace, width * 1.06f, width * 1.02f, height * 0.92f, Mathf.PI, 0.9f, s, Matrix4x4.Translate(new Vector3(0, top - height * 0.04f, -width * 1.1f)));

            // the breast plate (munaita) and the stencilled leather front below it, the back plate (oshitsuke-no-ita), the shoulder straps (watagami)
            Plate(chest, plate, gold, new Vector3(depth + thick, top - height * 0.06f, 0), 0, width * 1.25f, height * 0.14f, thick * 2);
            float frontX = depth * 1.005f + thick * 0.4f, frontTop = top - height * 0.48f + height * 0.34f;
            float frontW = width * 1.4f, frontH = height * 0.68f;
            chest.Box(leather, new Vector3(thick * 0.3f, frontH, frontW), new Vector3(frontX, top - height * 0.48f, 0), null, 0);
            for (int row = 0; row < 8; row++)
                for (int column = 0; column < 4; column++)
                {
                    float u = (8 + column * 16 + (row % 2) * 8) / 64f, v = (8 + row * 11) / 96f;
                    chest.Box(stencil, new Vector3(thick * 0.2f, 0.012f * s, 0.012f * s), new Vector3(frontX + thick * 0.2f, frontTop - v * frontH, (u - 0.5f) * frontW), Quaternion.Euler(45, 0, 0), 0);
                }
            // (the stencil's border)
            float border = 0.006f * s;
            chest.Box(stencil, new Vector3(thick * 0.2f, border, frontW), new Vector3(frontX + thick * 0.2f, frontTop - border / 2, 0), null, 0);
            chest.Box(stencil, new Vector3(thick * 0.2f, border, frontW), new Vector3(frontX + thick * 0.2f, frontTop - frontH + border / 2, 0), null, 0);
            for (int side = -1; side <= 1; side += 2)
                chest.Box(stencil, new Vector3(thick * 0.2f, frontH, border), new Vector3(frontX + thick * 0.2f, top - height * 0.48f, side * (frontW / 2 - border / 2)), null, 0);
            Plate(chest, plate, gold, new Vector3(-depth - thick, top - height * 0.05f, 0), Mathf.PI, width * 1.3f, height * 0.14f, thick * 2);
            for (int side = -1; side <= 1; side += 2)
                chest.Box(leather, new Vector3(depth * 2.05f, thick * 1.5f, width * 0.34f), new Vector3(0, top + thick, side * width * 0.6f), null, 0.2f);
            // the small plates hung from the straps: sendan-no-ita laced on the right, kyubi-no-ita solid on the left
            Curved(chest, plate, lace, depth * 2.2f, depth * 2.2f, height * 0.36f, Mathf.PI / 2, 0.22f, s, Matrix4x4.Translate(new Vector3(depth + thick * 3, top - thick, -width * 0.55f)));
            Plate(chest, plate, gold, new Vector3(depth + thick * 3, top - height * 0.2f, width * 0.56f), 0, width * 0.3f, height * 0.38f, thick * 1.5f);

            // the agemaki: a great scarlet bow at the back, its loops and two tails
            var knot = new Vector3(-depth - thick * 4, top - height * 0.32f, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                Matrix4x4 loop = Matrix4x4.Translate(knot + new Vector3(0, 0.02f * s, side * 0.05f * s)) * Matrix4x4.Scale(new Vector3(1, 0.7f, 1.3f)) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, 90));
                chest.Ring(silk, 0.045f * s, 0.012f * s, 0, 14, 6, loop);
                chest.Box(silk, new Vector3(0.01f * s, 0.16f * s, 0.03f * s), knot + new Vector3(0, -0.08f * s, side * 0.03f * s), Quaternion.Euler(side * 0.25f * Mathf.Rad2Deg, 0, 0), 0.2f);
            }

            // the ebira: a frame of black lacquer at the back, a fan of arrows rising from it to the right
            Matrix4x4 quiver = Matrix4x4.TRS(new Vector3(-depth - 0.06f * s, top - 0.34f * s, -0.05f * s), Quaternion.Euler(-0.28f * Mathf.Rad2Deg, 0, 0), Vector3.one);
            Quaternion quiverTurn = Quaternion.Euler(-0.28f * Mathf.Rad2Deg, 0, 0);
            chest.Box(black, new Vector3(0.05f * s, 0.16f * s, 0.12f * s), quiver.MultiplyPoint3x4(Vector3.zero), quiverTurn, 0.15f);
            for (int arrow = 0; arrow < QuiverArrows; arrow++)
            {
                float spread = (arrow / (float)(QuiverArrows - 1) - 0.5f) * 0.5f;
                Matrix4x4 holder = quiver * Matrix4x4.TRS(new Vector3((arrow % 2) * 0.012f * s, 0.05f * s, spread * 0.18f * s), Quaternion.Euler(spread * Mathf.Rad2Deg, 0, 0), Vector3.one);
                chest.Tube(shaft, 0.0035f * s, 0.0035f * s, -0.09f * s, 0.53f * s, 5, 1, 1, holder, true);
                Matrix4x4 feather = holder * Matrix4x4.Translate(new Vector3(0, 0.46f * s, 0));
                chest.Box(arrow % 3 != 0 ? fletch : black, new Vector3(0.002f * s, 0.12f * s, 0.022f * s), feather.MultiplyPoint3x4(Vector3.zero), (holder.rotation), 0);
            }

            // the sode: a large guard curved round the arm, a lacquered plate (kanmuri-no-ita) along its top, hung at an angle out from the arm
            for (int side = -1; side <= 1; side += 2)
            {
                float radius = SodeRadius * s, span = SodeWidth * s / radius;
                float facing = side > 0 ? 0 : Mathf.PI;
                Vector3 pivot = new Vector3(0, -0.02f * s, side * (width + SodeOut * s));
                Matrix4x4 hang = Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.FromToRotation(Vector3.down, new Vector3(0, -1, side * Mathf.Tan(SodeTilt)).normalized));
                Curved(chest, plate, lace, radius, radius * 1.06f, SodeHeight * s, facing, span, s, hang);
                // (the crown plate, facing out along its side)
                Vector3 crown = hang.MultiplyPoint3x4(new Vector3(0, -0.0175f * s, 0));
                Plate(chest, plate, gold, crown, side > 0 ? -Mathf.PI / 2 : Mathf.PI / 2, SodeWidth * s * 1.04f, 0.035f * s, 0.02f * s);
            }

            // ---- the hips: four kusazuri, each a quarter of a flaring skirt less a gap, hung from the do's hem
            MachineParts pelvis = PieceOn(Rig.Pelvis, P.Pelvis, "oyoroiSkirt");
            float from = (1 - BoxBottom) * trunk;
            var panels = new[]
            {
                (facing: Mathf.PI / 2, radius: depth, rest: new Vector3(0.15f, -1, 0)),
                (facing: -Mathf.PI / 2, radius: depth, rest: new Vector3(-0.15f, -1, 0)),
                (facing: 0f, radius: width, rest: new Vector3(0, -1, 0.15f)),
                (facing: Mathf.PI, radius: width * 1.04f, rest: new Vector3(0, -1, -0.15f)),
            };
            foreach (var panel in panels)
            {
                float radius = panel.radius * 1.04f;
                Vector3 pivot = new Vector3(Mathf.Sin(panel.facing) * radius, from, Mathf.Cos(panel.facing) * radius);
                Matrix4x4 hang = Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.FromToRotation(Vector3.down, panel.rest.normalized));
                Curved(pelvis, plate, lace, radius, radius * SkirtFlare, SkirtHeight * s, panel.facing, SkirtSpan, s, hang);
            }
            return pieces;
        }

        private static float Sq(float v) => v * v;

        /// <summary>A gilt-edged plate of lacquer <paramref name="width"/> x <paramref name="height"/>, facing +x turned by <paramref name="yaw"/> (rad, about y), centred at <paramref name="at"/>.</summary>
        private static void Plate(MachineParts g, in MachineParts.Finish lacquer, in MachineParts.Finish rim, Vector3 at, float yaw, float width, float height, float thick)
        {
            Quaternion q = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0);
            g.Box(rim, new Vector3(thick * 1.2f, height * 1.04f, width * 1.03f), at + q * new Vector3(-thick * 0.15f, 0, 0), q, 0.1f);
            g.Box(lacquer, new Vector3(thick, height, width), at + q * new Vector3(thick * 0.05f, 0, 0), q, 0.1f);
        }

        /// <summary>
        /// A curved, flaring piece of laced rows (oyoroi.js curvedPanel): part of a cone round a vertical axis, radius <paramref name="top"/> at its top,
        /// <paramref name="bottom"/> at its hem, <paramref name="height"/> tall, facing out along <paramref name="facing"/> (rad: 0 is +z, pi/2 is +x),
        /// spanning <paramref name="span"/> rad, the middle of its top edge at the origin of <paramref name="place"/>.
        /// </summary>
        private static void Curved(MachineParts g, in MachineParts.Finish plate, in MachineParts.Finish lace, float top, float bottom, float height, float facing, float span, float s, Matrix4x4 place)
        {
            int across = Mathf.Max(6, Mathf.CeilToInt(span * 8));
            int rows = Mathf.Max(3, Mathf.RoundToInt(height * RowsPerMetre));
            float sinF = Mathf.Sin(facing), cosF = Mathf.Cos(facing);
            Vector3 At(float u, float v, float lift)
            {
                float theta = facing - span / 2 + u * span;
                float r = top + (bottom - top) * v + lift;
                return new Vector3(Mathf.Sin(theta) * r - sinF * top, -v * height, Mathf.Cos(theta) * r - cosF * top);
            }
            Laced(g, plate, lace, At, across, rows, 0.004f * s, flip: false, both: true, place);
        }

        /// <summary>
        /// A surface <paramref name="at"/> (u across, v down, both 0..1; the third the distance proud of the surface) as laced rows: each row a lacquered band
        /// of plate heads (the top 30%) over the lace's silk, which stands <paramref name="proud"/> off the plate.
        /// </summary>
        private static void Laced(MachineParts g, in MachineParts.Finish plate, in MachineParts.Finish lace, Func<float, float, float, Vector3> at, int across, int rows, float proud, bool flip, bool both, Matrix4x4 place)
        {
            var a = new Vector3[across + 1];
            var b = new Vector3[across + 1];
            var c = new Vector3[across + 1];
            var d = new Vector3[across + 1];
            for (int row = 0; row < rows; row++)
            {
                float v0 = row / (float)rows, v1 = (row + 1) / (float)rows, vm = v0 + (v1 - v0) * 0.3f;
                for (int i = 0; i <= across; i++)
                {
                    float u = i / (float)across;
                    a[i] = place.MultiplyPoint3x4(at(u, v0, 0));
                    b[i] = place.MultiplyPoint3x4(at(u, vm, 0));
                    c[i] = place.MultiplyPoint3x4(at(u, vm, proud));
                    d[i] = place.MultiplyPoint3x4(at(u, v1, proud));
                }
                g.Band(plate, a, b, flip, both);
                g.Band(lace, c, d, flip, both);
            }
        }
    }
}
