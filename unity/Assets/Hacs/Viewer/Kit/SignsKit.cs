using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A man's field signs on his trunk (wardrobe.js buildSigns, SIGN_PIECE, badgeTexture): the side's badge (its field, a cross, a saltire, a disc or a
    /// plumb bob in its colour, a border where it has one; a <c>tabard</c> badge is the larger piece of a surcoat) before and behind him, and a diagonal
    /// sash. Rigid flat pieces on the chest bone at the neck, a little proud of his armour, as the o-yoroi's are (<see cref="OyoroiKit"/>).
    /// </summary>
    public static class SignsKit
    {
        /// <summary>
        /// A badge as the shaders lay it on the wearer's own surface (HacsBadge.hlsl): its mark (1 a cross, 2 a saltire, 3 a disc, 4 a plumb bob; 0 none), the mark's colour and its
        /// field's (0xRRGGBB), and what brings a man of <paramref name="heightM"/> to the height its place is given at.
        /// </summary>
        public static Vector4 Sewn(DressInputs dress, double heightM = 1.7424)
        {
            DressValue badge = dress?.Badge;
            if (badge == null || !badge.IsObject) return Vector4.zero;
            string mark = badge.Get("mark").AsString();
            return new Vector4(mark == "saltire" ? 2 : mark == "disc" ? 3 : mark == "plumb" ? 4 : 1, MachineLook.Hex(badge.Get("color"), 0xb3161b), MachineLook.Hex(badge.Get("field"), 0xe8e2d0), (float)(1.7424 / heightM));
        }

        /// <summary>Whether his badge is a board before and behind him: over an o-yoroi's box alone, whose plates are not his body's surface.</summary>
        public static bool OnBoard(DressValue armour) => OyoroiKit.Is(armour);

        public static bool Has(DressValue badge, DressValue sash) => (badge != null && badge.IsObject) || (sash != null && !string.IsNullOrEmpty(sash.AsString()));

        public static List<RobotShell.Piece> Build(BodyRecord body, DressValue badge, DressValue sash)
        {
            float s = (float)(body.HeightM / 1.8);
            float depth = (float)body.SkinRadius(BodyRecord.TrunkSegment) * 0.62f * 1.32f + 0.035f * s;
            var piece = new RobotShell.Piece { Bone = Rig.Chest, At = P.Neck, Name = "signs" };
            MachineParts g = piece.Parts;
            float thin = 0.004f * s;
            for (int facing = 1; facing >= -1; facing -= 2)
            {
                float x = facing * depth * (facing > 0 ? 1.12f : 1f);
                if (badge != null && badge.IsObject)
                {
                    bool tabard = badge.Get("tabard").AsBool();
                    float w = (tabard ? 0.3f : 0.17f) * s, h = (tabard ? 0.46f : 0.21f) * s, y = (tabard ? -0.3f : -0.2f) * s;
                    var field = new MachineParts.Finish(MachineLook.Hex(badge.Get("field"), 0xe8e2d0), 0.15f, 0f);
                    var ink = new MachineParts.Finish(MachineLook.Hex(badge.Get("color"), 0xb3161b), 0.15f, 0f);
                    g.Box(field, new Vector3(thin, h, w), new Vector3(x, y, 0), null, 0);
                    float xm = x + facing * thin * 0.6f;
                    int borderHex = MachineLook.Hex(badge.Get("border"), -1);
                    if (borderHex >= 0)
                    {
                        var edge = new MachineParts.Finish(borderHex, 0.15f, 0f);
                        float b = w * 6 / 64f;
                        g.Box(edge, new Vector3(thin, b, w), new Vector3(xm, y + h / 2 - b / 2, 0), null, 0);
                        g.Box(edge, new Vector3(thin, b, w), new Vector3(xm, y - h / 2 + b / 2, 0), null, 0);
                        g.Box(edge, new Vector3(thin, h, b), new Vector3(xm, y, w / 2 - b / 2), null, 0);
                        g.Box(edge, new Vector3(thin, h, b), new Vector3(xm, y, -w / 2 + b / 2), null, 0);
                    }
                    float stroke = w * 13 / 64f;
                    xm = x + facing * thin * 1.2f;
                    string mark = badge.Get("mark").AsString();
                    if (mark == "disc") g.Drum(ink, w * 17 / 64f, thin, new Vector3(xm, y, 0), 'x');
                    else if (mark == "plumb")
                    {
                        g.Box(ink, new Vector3(thin, h * 30 / 80f, stroke * 0.3f), new Vector3(xm, y + h * 0.28f, 0), null, 0);
                        g.Box(ink, new Vector3(thin, h * 0.2f, w * 16 / 64f), new Vector3(xm, y - h * 0.1f, 0), Quaternion.Euler(45, 0, 0), 0);
                    }
                    else if (mark == "saltire")
                    {
                        float len = Mathf.Sqrt(h * h + w * w) * 0.9f, tilt = Mathf.Atan2(w, h) * Mathf.Rad2Deg;
                        g.Box(ink, new Vector3(thin, len, stroke), new Vector3(xm, y, 0), Quaternion.Euler(tilt, 0, 0), 0);
                        g.Box(ink, new Vector3(thin, len, stroke), new Vector3(xm, y, 0), Quaternion.Euler(-tilt, 0, 0), 0);
                    }
                    else
                    {
                        // (canvas 64 x 80: the upright 6..74 down the middle, the bar 6..58 across at 34)
                        g.Box(ink, new Vector3(thin, h * 68 / 80f, stroke), new Vector3(xm, y, 0), null, 0);
                        g.Box(ink, new Vector3(thin, stroke * 80 / 64f, w * 52 / 64f), new Vector3(xm, y + h / 2 - h * 34 / 80f, 0), null, 0);
                    }
                }
                if (sash != null && !string.IsNullOrEmpty(sash.AsString()))
                {
                    var silk = new MachineParts.Finish(MachineLook.Hex(sash, 0xd4a640), 0.3f, 0f);
                    // (from one shoulder to the opposite hip: the same diagonal before and behind)
                    g.Box(silk, new Vector3(thin, 0.62f * s, 0.055f * s), new Vector3(facing * depth * 1.01f, -0.27f * s, 0), Quaternion.Euler(facing * 0.62f * Mathf.Rad2Deg, 0, 0), 0);
                }
            }
            return new List<RobotShell.Piece> { piece };
        }
    }
}
