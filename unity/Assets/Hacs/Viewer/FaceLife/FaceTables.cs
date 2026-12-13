using System;

namespace Hacs.Viewer
{
    /// <summary>What a bone change does (facecustom/solver.js faceMove, faceTurn, faceGrow).</summary>
    public enum FaceChangeKind : byte { Move = 0, Turn = 1, Grow = 2 }

    /// <summary>One bone change of an expression (solver.js FACE_EXPRESSIONS): a move or growth by (A, B, C) unit radii, or a turn by Angle about an axis.</summary>
    public sealed class FaceChange
    {
        public int Bone;
        public FaceChangeKind Kind;
        public double A, B, C;
        /// <summary>A turn's axis: 0 x, 2 z.</summary>
        public int Axis;
        public double Angle;
        /// <summary>The landmark a turn or a growth is about (null: the bone's own).</summary>
        public string About;
        /// <summary>0 both sides, 1 the left only, 2 the right only.</summary>
        public int Side;
    }

    /// <summary>A facial bone (solver.js FACE_BONES): the landmark it sits on, how far its patch of skin reaches (unit radii), and whether there is one each side.</summary>
    public sealed class FaceBone
    {
        public string Name, At;
        public double[] Reach;
        public bool Paired;
    }

    /// <summary>
    /// The tables of facecustom/solver.js the battle's expressions are made of, restated (a hand copy; Tests/Golden/faceexpr.json holds the JS's and a test
    /// compares every field), and faceexpr.js's channel names and stock rig.
    /// </summary>
    public static class FaceTables
    {
        /// <summary>faceexpr.js EXPRESSION_CHANNELS.</summary>
        public static readonly string[] Channels = { "fury", "fear", "shout", "pain", "calm", "frown", "press", "smirk", "jawLeft", "jawRight" };

        // ---- FACE_EXPRESSION_BLEND, FACE_MOUTH, FACE_FLOW, PHOTO_ATLAS
        public const double BlendLeast = 5e-4, BlendStill = 0.004, BlendGain = 1.6, BlendFearMouth = 0.8;
        public const double MouthSpan = 1, MouthLens = 1;
        public const double FlowFront0 = -0.25, FlowFront1 = 0.3, FlowCut = 9;
        public const double AtlasEyeU = 0.0668, AtlasEyeRow = 0.44, AtlasMouthRow = 0.70;

        /// <summary>face.js FACE: the part the rig's update reads.</summary>
        public const double WinceSeconds = 0.45, BruiseShare = 0.6, LidWidest = -0.25, BlinkSeconds = 0.12;
        /// <summary>face.js FACE.blinkEvery.</summary>
        public const double BlinkEveryFrom = 2.2, BlinkEveryTo = 4.8;
        /// <summary>face.js RIG_ON_SKIN: the rig's mouth and brow as this much of jawOpen, browDown and browUp.</summary>
        public const double RigOnSkinMouth = 0.6, RigOnSkinBrow = 0.8;

        // ---- solver.js FACE_LANDMARK_PLACES, in its order: [share round from the face's middle, row down from the crown]
        public static readonly string[] PlaceNames =
        {
            "nasion", "noseTip", "subnasale", "alar", "eye", "browMid", "browIn", "browOut", "cheekbone", "cheek",
            "mouth", "mouthCorner", "lipUpper", "lipLower", "fold", "chin", "menton", "jawCorner", "jowl",
        };

        public static readonly double[] PlaceDu =
        {
            0, 0, 0, 0.033, AtlasEyeU, AtlasEyeU, 0.03, 0.11, 0.14, 0.105,
            0, 0.05, 0, 0, 0, 0, 0, 0.22, 0.11,
        };

        public static readonly double[] PlaceRow =
        {
            0.42, 0.583, 0.616, 0.596, AtlasEyeRow, 0.385, 0.39, 0.39, 0.5, 0.64,
            AtlasMouthRow, AtlasMouthRow, 0.675, 0.725, 0.77, 0.82, 0.87, 0.82, 0.8,
        };

        // ---- solver.js FACE_BONES, in its order
        public static readonly FaceBone[] Bones =
        {
            Bone("brow", "browMid", 0.3, 0.1, 0.26, true),
            Bone("browIn", "browIn", 0.3, 0.09, 0.12, true),
            Bone("browOut", "browOut", 0.3, 0.09, 0.15, true),
            Bone("eye", "eye", 0.22, 0.085, 0.15, true),
            Bone("nasion", "nasion", 0.25, 0.1, 0.1, false),
            Bone("bridge", "bridge", 0.22, 0.15, 0.09, false),
            Bone("nose", "noseMid", 0.3, 0.2, 0.17, false),
            Bone("tip", "noseTip", 0.14, 0.11, 0.12, false),
            Bone("alar", "alar", 0.12, 0.085, 0.085, true),
            Bone("cheekbone", "cheekbone", 0.35, 0.2, 0.26, true),
            Bone("cheek", "cheek", 0.3, 0.2, 0.2, true),
            Bone("mouth", "mouth", 0.22, 0.12, 0.3, false),
            Bone("corner", "mouthCorner", 0.15, 0.08, 0.1, true),
            Bone("lipUpper", "lipUpper", 0.14, 0.05, 0.24, false),
            Bone("lipLower", "lipLower", 0.14, 0.055, 0.22, false),
            Bone("lips", "mouth", 0.16, 0.09, 0.26, false),
            Bone("jawSide", "jawCorner", 0.4, 0.3, 0.28, true),
            Bone("jaw", "jawMid", 0.5, 0.3, 0.6, false),
            Bone("jowl", "jowl", 0.25, 0.14, 0.16, true),
            Bone("chin", "chin", 0.2, 0.13, 0.2, false),
            Bone("chinTip", "menton", 0.32, 0.17, 0.32, false),
            Bone("fold", "fold", 0.15, 0.05, 0.18, false),
        };

        private static FaceBone Bone(string name, string at, double x, double y, double z, bool paired) => new FaceBone { Name = name, At = at, Reach = new[] { x, y, z }, Paired = paired };

        public static int BoneIndex(string name)
        {
            for (int i = 0; i < Bones.Length; i++) if (Bones[i].Name == name) return i;
            throw new ArgumentException("no face bone " + name);
        }

        private static readonly int Brow = BoneIndex("brow"), BrowIn = BoneIndex("browIn"), BrowOut = BoneIndex("browOut"), Eye = BoneIndex("eye"), Alar = BoneIndex("alar"), Cheek = BoneIndex("cheek"),
            LipUpper = BoneIndex("lipUpper"), LipLower = BoneIndex("lipLower"), Corner = BoneIndex("corner"), Jaw = BoneIndex("jaw");

        /// <summary>The index of the jaw bone (the shape's swing is its turn about the hinge).</summary>
        public static int JawBone => Jaw;

        private static FaceChange Move(int bone, double x, double y, double z) => new FaceChange { Bone = bone, Kind = FaceChangeKind.Move, A = x, B = y, C = z };
        private static FaceChange Turn(int bone, int axis, double angle, string about) => new FaceChange { Bone = bone, Kind = FaceChangeKind.Turn, Axis = axis, Angle = angle, About = about };
        private static FaceChange Grow(int bone, double x, double y, double z) => new FaceChange { Bone = bone, Kind = FaceChangeKind.Grow, A = x, B = y, C = z };
        private static FaceChange Left(FaceChange change) { change.Side = 1; return change; }

        /// <summary>solver.js FACE_EXPRESSIONS' keys, in its order.</summary>
        public static readonly string[] Shapes =
        {
            "fury", "fear", "fearOpen", "press", "jawLeft", "jawRight", "shout", "calm", "pain", "smirk", "jawOpen", "browUp", "browDown", "squint", "smile", "frown",
        };

        public const int Fury = 0, Fear = 1, FearOpen = 2, Press = 3, JawLeft = 4, JawRight = 5, Shout = 6, Calm = 7, Pain = 8, Smirk = 9, JawOpen = 10, BrowUp = 11, BrowDown = 12, Squint = 13, Smile = 14, Frown = 15;

        public static int ShapeIndex(string name)
        {
            for (int i = 0; i < Shapes.Length; i++) if (Shapes[i] == name) return i;
            return -1;
        }

        /// <summary>solver.js FACE_EXPRESSIONS, each at its full weight: the bone changes of each shape (<see cref="Shapes"/> order).</summary>
        public static readonly FaceChange[][] ShapeChanges =
        {
            // fury
            new[] { Move(BrowIn, 0, -0.06, -0.025), Move(Brow, 0, -0.02, 0), Move(BrowOut, 0, 0.012, 0), Grow(Eye, 0, -0.12, 0), Move(Alar, 0, 0.022, 0.028), Move(Cheek, 0, 0.02, 0),
                Move(LipUpper, 0.008, 0.065, 0), Move(LipLower, 0, -0.055, 0), Move(Corner, -0.005, -0.012, 0.02), Turn(Jaw, 2, -0.05, "hinge") },
            // fear
            new[] { Move(BrowIn, 0, 0.07, -0.02), Move(Brow, 0, 0.04, 0), Move(BrowOut, 0, 0.01, 0), Grow(Eye, 0, 0.4, 0.05), Move(Corner, -0.02, -0.012, 0.03), Move(LipLower, 0, -0.01, 0) },
            // fearOpen
            new[] { Turn(Jaw, 2, -0.1, "hinge") },
            // press
            new[] { Move(LipUpper, -0.008, -0.012, 0), Move(LipLower, -0.008, 0.012, 0), Move(Corner, -0.004, 0, 0.012) },
            // jawLeft
            new[] { Move(Jaw, 0, 0, 0.03) },
            // jawRight
            new[] { Move(Jaw, 0, 0, -0.03) },
            // shout
            new[] { Turn(Jaw, 2, -0.2, "hinge"), Move(LipUpper, 0, 0.025, 0), Move(Corner, -0.01, 0, 0.02), Move(BrowIn, 0, -0.045, -0.02), Move(Brow, 0, -0.03, 0), Move(Alar, 0, 0.008, 0.018), Move(Cheek, 0, 0.02, 0) },
            // calm
            new[] { Move(Brow, 0, 0.008, 0), Grow(Eye, 0, -0.08, 0), Move(Corner, 0, 0.006, 0) },
            // pain
            new[] { Move(BrowIn, 0, -0.05, -0.025), Move(Brow, 0, -0.015, 0), Grow(Eye, 0, -0.7, 0), Move(Cheek, 0.005, 0.05, 0), Move(Alar, 0, 0.015, 0.015), Move(Corner, -0.015, 0.02, 0.045),
                Move(LipUpper, 0, 0.075, 0), Move(LipLower, 0, -0.08, 0) },
            // smirk (the left side's only)
            new[] { Left(Move(Corner, -0.005, 0.04, 0.02)), Left(Move(Cheek, 0.005, 0.02, 0)), Left(Grow(Eye, 0, -0.1, 0)) },
            // jawOpen
            new[] { Turn(Jaw, 2, -0.2, "hinge") },
            // browUp
            new[] { Move(Brow, 0, 0.045, 0) },
            // browDown
            new[] { Move(Brow, 0, -0.035, 0), Move(BrowIn, 0, -0.02, -0.015) },
            // squint
            new[] { Grow(Eye, 0, -0.4, 0), Move(Cheek, 0, 0.015, 0) },
            // smile
            new[] { Move(Corner, -0.01, 0.035, 0.03), Move(Cheek, 0.01, 0.025, 0) },
            // frown
            new[] { Move(Corner, 0, -0.04, 0) },
        };

        // ---- (lane 2) parts of the page's shapes, drawn at their own strength (HeadFace.LipGain, FearBrowGain): a shape's changes on some bones only.
        /// <summary>
        /// (lane 2, owner 2026-12-13) What turns the page's shout (a tall open oval: a gasp) into a war cry, added over it (declared before PartChanges, which reads it as the class is set up): the corners pulled out and down, the
        /// upper lip raised off the upper teeth and the lower lip drawn down off the lower, the jaw a little less dropped (wider, not taller), the brows down
        /// and drawn in, the nostrils flared, the cheeks up and the eyes narrowed.
        /// </summary>
        public static readonly FaceChange[] ShoutCry =
        {
            // (lane hair 2, the lead's review: the corners pulled out less and not down, the jaw as before (the owner's "wider, not taller"; the centre opens
            // more than the corners by the lower lip drawn down), the upper lip raised less, so it reads human; the cheeks higher and the eyes narrower)
            Turn(Jaw, 2, 0.01, "hinge"), Move(LipUpper, 0.004, 0.026, 0), Move(LipLower, 0.004, -0.05, 0), Move(Corner, -0.012, 0.004, 0.04),
            Move(BrowIn, 0, -0.03, -0.015), Move(Brow, 0, -0.02, 0), Move(Alar, 0, 0.012, 0.03), Move(Cheek, 0.004, 0.032, 0.006), Grow(Eye, 0, -0.3, 0),
        };

        /// <summary>
        /// The parts, in <see cref="HeadExpressions"/>' part slots' order: fury's lip raise and lower-lip push, pain's, fear's inner-brow raise; then
        /// (owner 2026-12-13) <see cref="ShoutCry"/>, which is not the page's at all.
        /// </summary>
        public static readonly FaceChange[][] PartChanges =
        {
            Of(Fury, LipUpper, LipLower), Of(Pain, LipUpper, LipLower), Of(Fear, BrowIn), ShoutCry,
        };


        private static FaceChange[] Of(int shape, params int[] bones) => Array.FindAll(ShapeChanges[shape], change => Array.IndexOf(bones, change.Bone) >= 0);

        // ---- solver.js FACE_COUPLING (the slider cross-talk: not used by the battle's expressions, kept so the table and its matrix are pinned)
        public struct Coupling
        {
            public string From, To;
            public double Weight;
            public bool Mutual;
        }

        public static readonly Coupling[] CouplingTable =
        {
            C("browHeight", "bridgeDepth", 0.1, false), C("browInner", "bridgeDepth", 0.06, false), C("browHeight", "eyePosition", 0.08, true), C("eyeSpacing", "bridgeDepth", -0.06, false),
            C("eyeSpacing", "nostrilWidth", 0.05, false), C("cheekHeight", "eyePosition", 0.06, false), C("cheekDepth", "eyeSize", -0.05, false), C("noseProtrusion", "bridgeDepth", 0.12, false),
            C("noseHeight", "mouthPosition", -0.08, false), C("nostrilWidth", "mouthWidth", 0.06, true), C("mouthProtrusion", "lipFullness", 0.1, true), C("mouthWidth", "cheekDepth", -0.05, false),
            C("jawWidth", "cheekWidth", 0.12, true), C("jawWidth", "chinWidth", 0.15, true), C("jawProtrusion", "chinProtrusion", 0.15, true), C("jawProtrusion", "mouthProtrusion", 0.1, false),
            C("chinLength", "jawContour", 0.08, false),
        };

        /// <summary>FACE_COUPLING_MOST: the most any one coupling may weigh.</summary>
        public const double CouplingMost = 0.2;

        private static Coupling C(string from, string to, double weight, bool mutual) => new Coupling { From = from, To = to, Weight = weight, Mutual = mutual };

        /// <summary>The slider ids of solver.js FACE_SCULPT (insertion order) the coupling matrix runs over (age, gender and emphasis left out), as couplingMatrix() names them.</summary>
        public static double[] CouplingMatrix(string[] ids)
        {
            int n = ids.Length;
            var matrix = new double[n * n];
            for (int i = 0; i < n; i++) matrix[i * n + i] = 1;
            for (int k = 0; k < CouplingTable.Length; k++)
            {
                Coupling c = CouplingTable[k];
                int to = Array.IndexOf(ids, c.To), from = Array.IndexOf(ids, c.From);
                matrix[to * n + from] += c.Weight;
                if (c.Mutual) matrix[from * n + to] += c.Weight;
            }
            return matrix;
        }

        // ---- faceexpr.js STOCK_RIG: the drawn head's offsets (a photo head on the head model takes the weights as they are), in its order
        /// <summary>The stock rig's offsets (faceexpr.js stockOffsets).</summary>
        public struct StockOffsets
        {
            public double Lid, Mouth, Brow, Flush, Width, Shift, Tilt;
        }

        private struct RigTerm
        {
            public int Channel;
            public int Key;
            public double Value;
        }

        // key ids: 0 brow 1 lid 2 mouth 3 width 4 flush 5 parted 6 tilt 7 shift
        private const int KBrow = 0, KLid = 1, KMouth = 2, KWidth = 3, KFlush = 4, KParted = 5, KTilt = 6, KShift = 7;

        private static readonly RigTerm[] StockRig =
        {
            T(0, KBrow, 1.5), T(0, KLid, -0.4), T(0, KMouth, 0.7), T(0, KWidth, 0.2), T(0, KFlush, 0.35),
            T(1, KBrow, -1.6), T(1, KLid, -0.45), T(1, KParted, 0.6), T(1, KWidth, -0.2),
            T(2, KBrow, 1.2), T(2, KLid, 0.05), T(2, KMouth, 0.9), T(2, KWidth, 0.1), T(2, KFlush, 0.2),
            T(3, KBrow, 1.1), T(3, KLid, 0.45), T(3, KMouth, 0.3), T(3, KWidth, 0.18),
            T(4, KLid, 0.06),
            T(5, KBrow, 1.2),
            T(6, KWidth, -0.35),
            T(7, KTilt, 0.14), T(7, KShift, 0.02), T(7, KWidth, 0.05),
            T(8, KShift, -0.035),
            T(9, KShift, 0.035),
        };

        private static RigTerm T(int channel, int key, double value) => new RigTerm { Channel = channel, Key = key, Value = value };

        /// <summary>faceexpr.js stockOffsets for the ten channel weights (<see cref="Channels"/> order) and whether his fear parts his mouth.</summary>
        public static StockOffsets Stock(double[] weights, bool fearParts)
        {
            var o = new StockOffsets();
            if (weights == null) return o;
            for (int i = 0; i < StockRig.Length; i++)
            {
                RigTerm term = StockRig[i];
                double weight = weights[term.Channel];
                if (weight == 0) continue;
                if (term.Key == KParted)
                {
                    if (fearParts) o.Mouth += term.Value * weight;
                    continue;
                }
                if (term.Channel == 1 && term.Key == KWidth && fearParts) continue;
                double add = term.Value * weight;
                switch (term.Key)
                {
                    case KLid: o.Lid += add; break;
                    case KMouth: o.Mouth += add; break;
                    case KBrow: o.Brow += add; break;
                    case KFlush: o.Flush += add; break;
                    case KWidth: o.Width += add; break;
                    case KShift: o.Shift += add; break;
                    case KTilt: o.Tilt += add; break;
                }
            }
            return o;
        }

    }
}
