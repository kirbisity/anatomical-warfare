using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>The atlas's landmarks for a fighter (photohead.js photoLandmarks).</summary>
    public struct HeadMarks
    {
        public double EyeRow, MouthRow, ChinRow, NoseRow, EyeU;
    }

    /// <summary>The numbers and functions of src/photohead.js the head lattice calls (headSmooth, photoLandmarks, faceStructure), and photoface.js PHOTO_ATLAS.</summary>
    public static class PhotoHead
    {
        // photoface.js PHOTO_ATLAS
        public const double EyeU = 0.0668, EarU = 0.258, EyeRowAt = 0.44, MouthRowAt = 0.70, ChinRowAt = 0.88, MouthShare = 0.56, ChinT = 0.95, HairlineRow = 0.22, HairlineAt = 0.36;
        public const double EyeHalfU = 0.027, EyeHalfV = 0.013;
        // PHOTO_HEAD: the face's structure
        private const double NoseRoot = 0.05, NoseTip = 0.2, NoseWidth = 0.013, NoseTipWidth = 0.022, NoseTipHeight = 0.018, NoseWing = 0.06, NoseWingAt = 0.024;
        private const double BrowHeight = 0.018, BrowWidth = 0.06, BrowDepth = 0.03, BrowAbove = 0.055;
        private const double SocketDepth = 0.05, SocketWidth = 0.032, SocketHeight = 0.022, SocketEyeball = 0.025;
        private const double CheekHeight = 0.045, CheekAt = 0.115, CheekBelow = 0.07, CheekWidth = 0.045, CheekDepth = 0.035;
        private const double LipUpper = 0.032, LipLower = 0.036, LipWidth = 0.034;
        private const double ChinHeight = 0.05, ChinWidth = 0.04, ChinDepth = 0.03;
        /// <summary>PHOTO_HEAD.morphGain.</summary>
        public const double MorphGain = 1.0;

        /// <summary>headlattice.js HEAD_LATTICE.occlusion (PHOTO_HEAD.occlusion with socket 0): socket, underNose, wing, mouth.</summary>
        public static readonly double[] LatticeOcclusion = { 0, 0.14, 0.1, 0.08 };

        public static double Smooth(double a, double b, double x)
        {
            double t = Math.Min(1, Math.Max(0, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        private static double Bump(double dx, double dy, double sx, double sy)
        {
            double a = dx / sx, b = dy / sy;
            return JsMath.Exp(-0.5 * (JsMath.Pow(a, 2) + JsMath.Pow(b, 2)));
        }

        /// <summary>photoLandmarks(atlas, jitter): jitter eyeRow and mouthRow (0 for none).</summary>
        public static HeadMarks Landmarks(double jitterEyeRow = 0, double jitterMouthRow = 0)
        {
            double eyeRow = EyeRowAt + jitterEyeRow;
            double mouthRow = MouthRowAt + jitterMouthRow;
            return new HeadMarks { EyeRow = eyeRow, MouthRow = mouthRow, ChinRow = ChinRowAt, NoseRow = eyeRow + 0.55 * (mouthRow - eyeRow), EyeU = EyeU };
        }

        /// <summary>faceStructure: the face's structure at an atlas place (height out of the head, unit radius) and its shadow. <paramref name="occlusion"/>: socket, underNose, wing, mouth.</summary>
        public static void Structure(double du, double row, in HeadMarks marks, double[] occlusion, out double height, out double shade)
        {
            double eyeRow = marks.EyeRow, mouthRow = marks.MouthRow, chinRow = marks.ChinRow, noseRow = marks.NoseRow, eyeU = marks.EyeU;
            double h = 0;
            double root = eyeRow - 0.015;
            double along = Math.Min(1, Math.Max(0, (row - root) / (noseRow - root)));
            double fade = row > noseRow ? JsMath.Exp(-JsMath.Pow((row - noseRow) / 0.012, 2)) : row < root ? JsMath.Exp(-JsMath.Pow((root - row) / 0.02, 2)) : 1;
            h += (NoseRoot + (NoseTip * 0.75 - NoseRoot) * JsMath.Pow(along, 1.3)) * fade * JsMath.Exp(-0.5 * JsMath.Pow(du / (NoseWidth * (1 + 0.8 * along)), 2));
            h += NoseTip * 0.35 * Bump(du, row - noseRow, NoseTipWidth, NoseTipHeight);
            for (int s = 0; s < 2; s++)
            {
                double side = s == 0 ? -1 : 1;
                h += NoseWing * Bump(du - side * NoseWingAt, row - noseRow - 0.008, 0.012, 0.012);
                double eye = du - side * eyeU;
                h += BrowHeight * Bump(eye, row - (eyeRow - BrowAbove), BrowWidth, BrowDepth);
                h -= SocketDepth * Bump(eye, row - eyeRow - 0.003, SocketWidth, SocketHeight);
                h += SocketEyeball * Bump(eye, row - eyeRow, 0.022, 0.012);
                h += CheekHeight * Bump(du - side * CheekAt, row - eyeRow - CheekBelow, CheekWidth, CheekDepth);
            }
            h += 0.02 * Bump(du, row - (eyeRow - 0.045), 0.03, 0.015);
            h += LipUpper * Bump(du, row - mouthRow + 0.014, LipWidth, 0.01);
            h += LipLower * Bump(du, row - mouthRow - 0.016, LipWidth * 0.95, 0.012);
            h -= 0.006 * Bump(du, row - mouthRow, 0.03, 0.004);
            h -= 0.008 * Bump(du, row - mouthRow - 0.045, 0.035, 0.008);
            h += ChinHeight * Bump(du, row - chinRow + 0.03, ChinWidth, ChinDepth);
            double sh = 0;
            for (int s = 0; s < 2; s++)
            {
                double side = s == 0 ? -1 : 1;
                sh += occlusion[0] * Bump(du - side * eyeU, row - eyeRow + 0.004, 0.03, 0.02);
                sh += occlusion[2] * Bump(du - side * 0.036, row - noseRow - 0.01, 0.008, 0.012);
                sh += occlusion[3] * Bump(du - side * 0.036, row - mouthRow, 0.008, 0.008);
            }
            sh += occlusion[1] * Bump(du, row - noseRow - 0.028, 0.026, 0.01);
            height = h;
            shade = Math.Min(0.45, sh);
        }
    }
}
