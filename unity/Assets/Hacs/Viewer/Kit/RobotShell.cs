using System;
using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A humanoid machine's body (robotview.js buildRobotBody, after Unitree's H1 and G1; reference-images machines/robots
    /// humanoid-robot-full-body-01): in place of a skin, rigid shells over each bone (chest, pelvis, upper arms, forearms, thighs, shins) with seams
    /// between them, and the dark actuators bare at every joint (shoulders, elbows, hips, knees, ankles and the waist). Each piece rides its bone as
    /// a hand or a boot does: built in its bone's frame (x forward, y along the bone) and placed at a particle, so nothing bends. The shells are the
    /// armour's colour, the panels its mail, the accent bands its cloth; <c>metal</c> shells are brushed aluminium, satin; <c>bare</c> (the G1) slims
    /// the links and leaves the actuators proud; <c>bulk</c> thickens the plates (the combat bot). Unlike the page's flat cylinders the shells are
    /// smooth and many-sided, and the chest a rounded block, so they read as moulded covers at a distance.
    /// </summary>
    public static class RobotShell
    {
        /// <summary>robotview.js ROBOT_VIEW: the actuators and the waist, their bright metal caps and linkages, the small lights on the battery panel.</summary>
        public const int Joint = 0x1d1e22, Hardware = 0x55585f, Status = 0x49e06a;

        /// <summary>A piece: its parts, the bone whose frame carries it and the particle it is placed at.</summary>
        public sealed class Piece
        {
            public int Bone, At;
            public string Name;
            public MachineParts Parts = new MachineParts();
        }

        public static List<Piece> Build(BodyRecord body, MachineLook look)
        {
            float s = (float)(body.HeightM / 1.8);
            float k = (float)look.Bulk;
            float slim = look.Bare ? 0.66f : 1f;
            double[] L = body.Lengths;
            float trunk = (float)L[BodyRecord.Trunk], shoulderSpan = (float)L[BodyRecord.ShoulderSpan], hipSpan = (float)L[BodyRecord.HipSpan];
            float upperArm = (float)L[BodyRecord.UpperArm], forearmToFist = (float)L[BodyRecord.ForearmToFist], thighLength = (float)L[BodyRecord.Thigh], shank = (float)L[BodyRecord.Shank];
            float R(int segment) => (float)body.SkinRadius(segment);

            // (metal: brushed aluminium, satin, held under the steel's albedo clamp so it stays the reference's bright silver; else painted)
            var shell = look.Metal ? new MachineParts.Finish(look.Shell, 0.62f, 0.3f) : new MachineParts.Finish(look.Shell, 0.5f, 0f);
            var panel = new MachineParts.Finish(look.Panel, 0.6f, 0.05f);
            var accent = look.Accent >= 0 ? new MachineParts.Finish(look.Accent, 0.55f, 0f) : panel;
            var joint = new MachineParts.Finish(Joint, 0.55f, 0.1f);
            var hardware = new MachineParts.Finish(Hardware, 0.65f, 0.7f);
            var status = new MachineParts.Finish(Status, 0.9f, 0f);
            bool hasAccent = look.Accent >= 0;

            var pieces = new List<Piece>();
            Piece PieceOn(int bone, int at, string name)
            {
                var p = new Piece { Bone = bone, At = at, Name = name };
                pieces.Add(p);
                return p;
            }

            // ---- the chest: a rounded block from the collarbones down, tapering to the waist; the panel on its front; a dark battery panel on each
            // flank with its small green lights; the accent band across it; the combat bot's pack on its back
            MachineParts chest = PieceOn(Rig.Chest, P.Neck, "chest").Parts;
            float depth = R(BodyRecord.TrunkSegment) * 0.78f * 2 * (0.95f + 0.1f * (k - 1));
            float width = shoulderSpan * 0.8f * (1 + 0.15f * (k - 1));
            float chestTop = -0.03f * s, chestBottom = -0.6f * trunk;
            float chestMid = (chestTop + chestBottom) / 2, chestHeight = chestTop - chestBottom;
            // (a 16-sided tube squashed to the chest's depth and width: round-cornered, its front flat enough to carry the panel)
            chest.Tube(shell, 1, 0.82f, chestBottom, chestTop, 16, depth / 2, width / 2);
            chest.Box(panel, new Vector3(0.012f * s, chestHeight * 0.42f, width * 0.5f), new Vector3(depth / 2 * 0.9f, chestMid + 0.12f * chestHeight, 0), null, 0.3f);
            for (int side = -1; side <= 1; side += 2)
            {
                chest.Box(joint, new Vector3(depth * 0.55f, chestHeight * 0.45f, 0.014f * s), new Vector3(-0.01f * s, chestMid - 0.08f * chestHeight, side * width * 0.44f), null, 0.3f);
                for (int light = 0; light < 3; light++)
                    chest.Box(status, new Vector3(0.012f * s, 0.008f * s, 0.006f * s), new Vector3(-0.01f * s + (light - 1) * 0.018f * s, chestMid + 0.1f * chestHeight, side * (width * 0.44f + 0.008f * s)), null, 0);
            }
            if (hasAccent) chest.Box(accent, new Vector3(depth * 1.02f, 0.025f * s, width * 0.9f), new Vector3(0, chestMid + 0.32f * chestHeight, 0), null, 0.2f);
            if (look.BackBox) chest.Box(joint, new Vector3(0.12f * s, chestHeight * 0.7f, width * 0.55f), new Vector3(-depth / 2 - 0.05f * s, chestMid + 0.05f * chestHeight, 0), null, 0.25f);
            // the collar: a dark ring round the neck's root
            chest.Ring(joint, 0.045f * s * k, 0.012f * s, 0);

            // ---- the neck: a black post up to the head
            PieceOn(Rig.Neck, P.Neck, "neck").Parts.Tube(joint, 0.032f * s * k, 0.028f * s * k, 0, 0.1f * s, 14);

            // ---- the waist: the actuator bare between chest and pelvis, its rings and hardware; the pelvis a rounded shell over the hips
            MachineParts pelvis = PieceOn(Rig.Pelvis, P.Pelvis, "pelvis").Parts;
            float waistLow = 0.06f * trunk, waistHigh = 0.42f * trunk, waistR = depth * 0.34f;
            pelvis.Tube(joint, waistR, waistR * 0.92f, waistLow, waistHigh, 16, 1, 1.3f);
            foreach (float y in new[] { 0.18f, 0.3f }) pelvis.Ring(hardware, waistR * 1.05f, 0.008f * s, y * trunk, 24, 6, Matrix4x4.Scale(new Vector3(1, 1, 1.3f)));
            pelvis.Box(hardware, new Vector3(0.02f * s, 0.07f * s, waistR * 1.1f), new Vector3(waistR * 0.95f, 0.24f * trunk, 0), null, 0.3f);
            float hipHalf = (hipSpan / 2 + R(BodyRecord.LThighSegment) * 0.9f) * (1 + 0.1f * (k - 1));
            pelvis.Ball(shell, 1, new Vector3(0, 0.01f * s, 0), new Vector3(depth * 0.42f, 0.075f * s * k, hipHalf));
            if (hasAccent) pelvis.Box(accent, new Vector3(0.012f * s, 0.03f * s, 0.07f * s), new Vector3(depth * 0.42f, 0.02f * s, 0), null, 0.3f);

            // a limb: its shell from just past one joint to just short of the next, a seam ring round it, a panel down its front where asked
            void Limb(MachineParts g, float fullRadius, float length, float start, float end, float taper, bool front, bool band)
            {
                float radius = fullRadius * slim;
                float y1 = length - end;
                g.Tube(shell, radius, radius * taper, start, y1, 18);
                g.Ring(joint, radius * (1 - (1 - taper) * 0.42f) + 0.002f * s, 0.004f * s, start + (y1 - start) * 0.42f);
                if (front) g.Box(panel, new Vector3(0.01f * s, (y1 - start) * 0.5f, radius * 1.1f), new Vector3(radius * 0.96f, start + (y1 - start) * 0.45f, 0), null, 0.3f);
                if (band && hasAccent) g.Tube(accent, radius * 1.04f, radius * 1.04f * (1 - (1 - taper) * 0.3f), start + 0.02f * s, start + 0.06f * s, 18);
            }

            for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                bool left = sideIndex == 0;
                // outward from the body in a limb's frame (its z: across, mirrored by side)
                float out_ = left ? -1 : 1;
                int upperSeg = left ? BodyRecord.LUpperArmSegment : BodyRecord.RUpperArmSegment, foreSeg = left ? BodyRecord.LForearmSegment : BodyRecord.RForearmSegment;
                int thighSeg = left ? BodyRecord.LThighSegment : BodyRecord.RThighSegment, shankSeg = left ? BodyRecord.LShankSegment : BodyRecord.RShankSegment;
                string n = left ? "l" : "r";

                // the shoulder actuator: a big rounded cap, its dark motor face outward
                MachineParts upper = PieceOn(left ? Rig.LUpperArm : Rig.RUpperArm, left ? P.LShoulder : P.RShoulder, n + "UpperArm").Parts;
                float armR = R(upperSeg) * (1 + 0.1f * (k - 1));
                upper.Ball(shell, 0.06f * s * k, new Vector3(0, 0.005f * s, 0), new Vector3(1, 0.95f, 1.05f));
                upper.Drum(joint, 0.042f * s * k, 0.02f * s, new Vector3(0, 0.005f * s, out_ * 0.055f * s * k));
                upper.Drum(hardware, 0.018f * s * k, 0.024f * s, new Vector3(0, 0.005f * s, out_ * 0.058f * s * k));
                Limb(upper, armR, upperArm, 0.06f * s * k, 0.035f * s, 0.85f, false, true);

                // the elbow: a dark hinge across the arm, its bright cap outside
                MachineParts fore = PieceOn(left ? Rig.LForearm : Rig.RForearm, left ? P.LElbow : P.RElbow, n + "Forearm").Parts;
                float foreR = R(foreSeg) * (1 + 0.1f * (k - 1));
                fore.Drum(joint, 0.034f * s * k, armR * 2.1f, Vector3.zero);
                fore.Drum(hardware, 0.02f * s * k, armR * 2.2f, Vector3.zero);
                float wrist = forearmToFist - 0.085f * s;
                Limb(fore, foreR, wrist, 0.035f * s, 0, 0.78f, false, true);
                fore.Ring(joint, foreR * 0.82f * slim, 0.009f * s, wrist + 0.008f * s);

                // the hip: a dark motor drum outside the pelvis, a bright cap on it
                MachineParts thigh = PieceOn(left ? Rig.LThigh : Rig.RThigh, left ? P.LHip : P.RHip, n + "Thigh").Parts;
                float thighR = R(thighSeg) * (1 + 0.1f * (k - 1));
                thigh.Drum(joint, 0.05f * s * k, 0.05f * s, new Vector3(0, 0.02f * s, out_ * (thighR + 0.01f * s)));
                thigh.Drum(hardware, 0.024f * s * k, 0.054f * s, new Vector3(0, 0.02f * s, out_ * (thighR + 0.012f * s)));
                Limb(thigh, thighR, thighLength, 0.06f * s, 0.045f * s, 0.75f, true, true);

                // the knee: a dark hinge, its motor on the outside; an accent plate over the cap; two slim linkages down to the ankle
                MachineParts shin = PieceOn(left ? Rig.LShin : Rig.RShin, left ? P.LKnee : P.RKnee, n + "Shin").Parts;
                float shinR = R(shankSeg) * (1 + 0.1f * (k - 1));
                shin.Drum(joint, 0.04f * s * k, thighR * 1.7f, Vector3.zero);
                shin.Drum(joint, 0.048f * s * k, 0.03f * s, new Vector3(-0.01f * s, -0.02f * s, out_ * (thighR * 0.9f + 0.01f * s)));
                shin.Drum(hardware, 0.02f * s * k, 0.034f * s, new Vector3(-0.01f * s, -0.02f * s, out_ * (thighR * 0.9f + 0.012f * s)));
                if (hasAccent) shin.Box(accent, new Vector3(0.02f * s, 0.07f * s, thighR * 1.3f), new Vector3(thighR * 0.85f, 0.01f * s, 0), null, 0.3f);
                Limb(shin, shinR, shank, 0.045f * s, 0.1f * s, 0.7f, false, false);
                for (int offset = -1; offset <= 1; offset += 2)
                    shin.Tube(joint, 0.007f * s, 0.007f * s, shank - 0.11f * s, shank - 0.005f * s, 8, 1, 1, Matrix4x4.Translate(new Vector3(offset * shinR * 0.5f, 0, 0)));
                shin.Ball(hardware, 0.02f * s * k, new Vector3(0, shank - 0.005f * s, 0));
            }
            return pieces;
        }
    }
}
