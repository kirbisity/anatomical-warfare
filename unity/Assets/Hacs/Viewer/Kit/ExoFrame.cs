using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A powered exoskeleton round a man (exoview.js buildExoFrame, after Sarcos's Guardian XO): his body is drawn as any man's; the frame hangs on his
    /// bones beside it, as <see cref="RobotShell"/>'s pieces do: a tall power pack on his back standing above his head, a yoke over his shoulders, a belt
    /// round his hips, and down each limb a strut on its outer side and one behind, held by cuffs, with a motor drum at every joint. A design's
    /// <c>exo</c>: <c>frame</c> (struts and pack), <c>joint</c> (drums), <c>accent</c> (hoses, stripes), <c>plate</c> (bolt-on panels), <c>led</c>,
    /// and <c>cover: 'armoured'</c> (panels over chest, belly, shoulders and limbs).
    /// </summary>
    public static class ExoFrame
    {
        public static List<RobotShell.Piece> Build(BodyRecord body, DressValue exo)
        {
            float s = (float)(body.HeightM / 1.8);
            double[] L = body.Lengths;
            float trunk = (float)L[BodyRecord.Trunk], shoulderSpan = (float)L[BodyRecord.ShoulderSpan], hipSpan = (float)L[BodyRecord.HipSpan];
            float upperArm = (float)L[BodyRecord.UpperArm], forearmToFist = (float)L[BodyRecord.ForearmToFist], thighLength = (float)L[BodyRecord.Thigh], shank = (float)L[BodyRecord.Shank];
            float R(int segment) => (float)body.SkinRadius(segment);
            bool armoured = exo.Get("cover").AsString() == "armoured";
            int frameHex = MachineLook.Hex(exo.Get("frame"), 0x5d6168);
            var frame = new MachineParts.Finish(frameHex, 0.55f, 0.55f);
            var joint = new MachineParts.Finish(MachineLook.Hex(exo.Get("joint"), 0x1c1d21), 0.55f, 0.1f);
            var accent = new MachineParts.Finish(MachineLook.Hex(exo.Get("accent"), 0xd98a1e), 0.5f, 0f);
            // (composite panels: matte, as a plate carrier's)
            var plate = new MachineParts.Finish(MachineLook.Hex(exo.Get("plate"), MachineLook.Hex(exo.Get("frame"), 0x4c5236)), 0.3f, 0f);
            var glow = new MachineParts.Finish(MachineLook.Hex(exo.Get("led"), 0x49e06a), 0.9f, 0f);

            var pieces = new List<RobotShell.Piece>();
            MachineParts PieceOn(int bone, int at, string name)
            {
                var p = new RobotShell.Piece { Bone = bone, At = at, Name = name };
                pieces.Add(p);
                return p.Parts;
            }
            // a rod along y
            void Rod(MachineParts g, MachineParts.Finish f, float r, float y0, float y1, float x = 0, float z = 0) => g.Tube(f, r, r, y0, y1, 8, 1, 1, Matrix4x4.Translate(new Vector3(x, 0, z)));

            // ---- the back: the power pack from the small of his back to above his head, its vents and light; the yoke; a hose down each side
            MachineParts chest = PieceOn(Rig.Chest, P.Neck, "exoChest");
            float depth = R(BodyRecord.TrunkSegment) * 2 * 0.8f, width = shoulderSpan;
            float packTop = 0.42f * s, packBottom = -0.62f * trunk, packDepth = 0.16f * s;
            float packX = -(depth / 2 + packDepth / 2 + 0.03f * s);
            chest.Box(frame, new Vector3(packDepth, packTop - packBottom, width * 0.62f), new Vector3(packX, (packTop + packBottom) / 2, 0), null, 0.2f);
            for (int vent = 0; vent < 4; vent++)
                chest.Box(joint, new Vector3(0.01f * s, 0.018f * s, width * 0.44f), new Vector3(packX - packDepth / 2 - 0.004f * s, packTop - 0.08f * s - vent * 0.04f * s, 0), null, 0);
            chest.Box(glow, new Vector3(0.01f * s, 0.02f * s, 0.05f * s), new Vector3(packX - packDepth / 2 - 0.006f * s, packTop - 0.26f * s, 0), null, 0);
            chest.Box(accent, new Vector3(packDepth * 1.02f, 0.03f * s, width * 0.64f), new Vector3(packX, packTop - 0.03f * s, 0), null, 0.2f);
            chest.Box(frame, new Vector3(depth * 0.9f, 0.04f * s, width * 1.08f), new Vector3(-depth * 0.18f, 0, 0), null, 0.3f);
            for (int side = -1; side <= 1; side += 2)
            {
                Rod(chest, accent, 0.008f * s, packBottom + 0.05f * s, packTop - 0.1f * s, packX + packDepth * 0.2f, side * width * 0.34f);
                chest.Box(frame, new Vector3(0.03f * s, 0.6f * trunk, 0.03f * s), new Vector3(-depth / 2 - 0.02f * s, -0.32f * trunk, side * width * 0.2f), null, 0.2f);
            }
            if (armoured)
            {
                chest.Box(plate, new Vector3(0.03f * s, 0.22f * trunk * 1.6f, width * 0.7f), new Vector3(depth / 2 + 0.035f * s, -0.24f * trunk, 0), null, 0.35f);
                chest.Box(plate, new Vector3(0.025f * s, 0.18f * trunk, width * 0.5f), new Vector3(depth / 2 + 0.03f * s, -0.55f * trunk, 0), null, 0.35f);
            }

            // ---- the hips: the belt round them
            MachineParts pelvis = PieceOn(Rig.Pelvis, P.Pelvis, "exoPelvis");
            float hipR = hipSpan / 2 + R(BodyRecord.LThighSegment);
            pelvis.Ring(frame, 1, 0.02f * s / hipR, 0, 24, 6, Matrix4x4.TRS(new Vector3(0, 0.06f * s, 0), Quaternion.identity, new Vector3(depth * 0.62f, 0.35f, hipR * 1.12f)));
            if (armoured) pelvis.Box(plate, new Vector3(0.025f * s, 0.11f * s, hipSpan * 1.1f), new Vector3(depth * 0.58f, 0.01f * s, 0), null, 0.35f);

            void Struts(MachineParts g, float out_, float r, float y0, float y1)
            {
                g.Box(frame, new Vector3(0.03f * s, y1 - y0, 0.022f * s), new Vector3(0, (y0 + y1) / 2, out_ * (r + 0.02f * s)), null, 0.25f);
                g.Box(frame, new Vector3(0.02f * s, (y1 - y0) * 0.9f, 0.02f * s), new Vector3(-(r + 0.016f * s), (y0 + y1) / 2, 0), null, 0.25f);
                Rod(g, accent, 0.006f * s, y0 + 0.02f * s, y1 - 0.02f * s, 0.018f * s, out_ * (r + 0.034f * s));
                foreach (float y in new[] { y0 + 0.25f * (y1 - y0), y0 + 0.8f * (y1 - y0) }) g.Ring(frame, r + 0.012f * s, 0.01f * s, y, 18, 6);
            }
            void Panel(MachineParts g, float out_, float r, float y0, float y1, int face) =>
                g.Box(plate, new Vector3(0.022f * s, (y1 - y0) * 0.8f, r * 1.9f), new Vector3(face * (r + 0.02f * s), (y0 + y1) / 2, out_ * 0.004f * s), null, 0.35f);

            for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                bool left = sideIndex == 0;
                float out_ = left ? -1 : 1;
                string n = left ? "l" : "r";
                float armR = R(left ? BodyRecord.LUpperArmSegment : BodyRecord.RUpperArmSegment);
                MachineParts upper = PieceOn(left ? Rig.LUpperArm : Rig.RUpperArm, left ? P.LShoulder : P.RShoulder, n + "ExoUpperArm");
                upper.Drum(joint, 0.07f * s, 0.05f * s, new Vector3(0, 0, out_ * (armR + 0.05f * s)));
                upper.Drum(frame, 0.035f * s, 0.056f * s, new Vector3(0, 0, out_ * (armR + 0.052f * s)));
                Struts(upper, out_, armR, 0.06f * s, upperArm - 0.02f * s);
                if (armoured) upper.Ball(plate, 0.09f * s, new Vector3(0, 0.03f * s, out_ * 0.02f * s), new Vector3(1.1f, 0.8f, 1.2f), dome: true, turn: Quaternion.Euler(0, 0, 180));

                float foreR = R(left ? BodyRecord.LForearmSegment : BodyRecord.RForearmSegment);
                MachineParts fore = PieceOn(left ? Rig.LForearm : Rig.RForearm, left ? P.LElbow : P.RElbow, n + "ExoForearm");
                fore.Drum(joint, 0.048f * s, 0.045f * s, new Vector3(0, 0, out_ * (armR + 0.035f * s)));
                fore.Drum(frame, 0.022f * s, 0.05f * s, new Vector3(0, 0, out_ * (armR + 0.037f * s)));
                Struts(fore, out_, foreR, 0.03f * s, forearmToFist - 0.1f * s);
                if (armoured) Panel(fore, out_, foreR, 0.04f * s, forearmToFist - 0.08f * s, -1);

                float thighR = R(left ? BodyRecord.LThighSegment : BodyRecord.RThighSegment);
                MachineParts thigh = PieceOn(left ? Rig.LThigh : Rig.RThigh, left ? P.LHip : P.RHip, n + "ExoThigh");
                thigh.Drum(joint, 0.075f * s, 0.05f * s, new Vector3(0, 0.02f * s, out_ * (thighR + 0.045f * s)));
                thigh.Drum(frame, 0.035f * s, 0.056f * s, new Vector3(0, 0.02f * s, out_ * (thighR + 0.047f * s)));
                Struts(thigh, out_, thighR, 0.07f * s, thighLength - 0.03f * s);
                if (armoured) Panel(thigh, out_, thighR, 0.08f * s, thighLength - 0.04f * s, 1);

                float shinR = R(left ? BodyRecord.LShankSegment : BodyRecord.RShankSegment);
                MachineParts shin = PieceOn(left ? Rig.LShin : Rig.RShin, left ? P.LKnee : P.RKnee, n + "ExoShin");
                shin.Drum(joint, 0.06f * s, 0.05f * s, new Vector3(0, 0, out_ * (thighR + 0.03f * s)));
                shin.Drum(frame, 0.028f * s, 0.056f * s, new Vector3(0, 0, out_ * (thighR + 0.032f * s)));
                Struts(shin, out_, shinR, 0.05f * s, shank - 0.02f * s);
                shin.Drum(joint, 0.04f * s, 0.04f * s, new Vector3(0, shank - 0.01f * s, out_ * (shinR + 0.03f * s)));
                if (armoured)
                {
                    Panel(shin, out_, shinR, 0.04f * s, shank - 0.06f * s, 1);
                    // a knee cop over the knee drum's front (a half ball facing forward)
                    shin.Ball(plate, 0.06f * s, new Vector3(thighR * 0.7f, 0, 0), new Vector3(1, 0.7f, 1.1f), dome: true, turn: Quaternion.Euler(0, 0, -90));
                }
            }
            return pieces;
        }
    }
}
