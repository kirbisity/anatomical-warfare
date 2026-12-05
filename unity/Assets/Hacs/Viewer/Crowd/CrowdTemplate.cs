using System;

namespace Hacs.Viewer.Crowd
{
    /// <summary>
    /// A crowd template as render.js bakeCrowdTemplate (:3529) holds it before the cover pass: every array the JS keeps per vertex, as the typed
    /// array it is there (float for a Float32Array, ushort for a Uint16Array, int for a Uint32Array index, byte for a Uint8Array) so that a store
    /// rounds as the JS's does. Plain data, no Unity objects: the crowd's template stage (cover, far body, sharing) is run on it as data.
    /// Where the JS holds `null` in an Array (a vertex's body segment: bare skin has one, cloth and baked pieces none) it is -1 here.
    /// </summary>
    public sealed class CrowdTemplate
    {
        public int Vertices;
        public float[] Position, Normal, SkinWeight, Colors;
        /// <summary>Four bones a vertex (a Uint16Array in the JS).</summary>
        public ushort[] SkinIndex;
        public int[] BodyIndex, SteelIndex, BodyOutlineIndex, SteelOutlineIndex;
        /// <summary>Which body segment a bare-skin vertex is of (render.js BONE_SEGMENT, an index into the caller's names), -1 for none: only whether it is -1 is read.</summary>
        public short[] VertexSegment;
        /// <summary>Each vertex's HEAD_VARIANT (crowdview.js: 0 always, 1 helmed, 2 bare).</summary>
        public byte[] Variant;
        /// <summary>1 for a vertex baked on (head, hands, boots, collar, hips), 0 for the body's own.</summary>
        public byte[] BakedOn;
        /// <summary>Bind-pose bone frames (rig.js boneFrames): origin xyz and end xyz per bone, and whether the bone has an end (`frame.end`).</summary>
        public double[] FrameOrigin, FrameEnd;
        public bool[] FrameHasEnd;
        /// <summary>What the cover pass did (crowdview.js coverLayers' `template.coverStats`), set by it.</summary>
        public CoverStats CoverStats;
        /// <summary>The triangles a man shows once his helmet is knocked off (render.js splitHeads' `template.bare`), set by <see cref="CrowdShape.SplitHeads"/>; null for a template with no helmet.</summary>
        public CrowdIndices Bare;

        /// <summary>The template's four index arrays, in crowdview.js TEMPLATE_INDEX_NAMES's order.</summary>
        public int[] IndexArray(int which) => which == 0 ? BodyIndex : which == 1 ? SteelIndex : which == 2 ? BodyOutlineIndex : SteelOutlineIndex;
        public void SetIndexArray(int which, int[] value)
        {
            if (which == 0) BodyIndex = value; else if (which == 1) SteelIndex = value; else if (which == 2) BodyOutlineIndex = value; else SteelOutlineIndex = value;
        }
    }

    /// <summary>The four index arrays of a template or a far body (the helmetless head's triangles).</summary>
    public sealed class CrowdIndices
    {
        public int[] BodyIndex, SteelIndex, BodyOutlineIndex, SteelOutlineIndex;
    }

    /// <summary>coverLayers' `template.coverStats`: points covered, left out and drawn in.</summary>
    public struct CoverStats
    {
        public int Covered, Hidden, Pulled;
    }

    /// <summary>
    /// A template's far body (crowdview.js simplifyTemplate's result): the near body's vertices merged in cells, on the same skeleton.
    /// `ClusterOf` is the far vertex each near one went into and `Members` how many went into each (another colouring's far colours: clusterColors).
    /// </summary>
    public sealed class CrowdFarBody
    {
        public int Vertices;
        public float[] Position, Normal, SkinWeight, Colors;
        public ushort[] SkinIndex;
        public int[] BodyIndex, SteelIndex, BodyOutlineIndex, SteelOutlineIndex;
        public short[] VertexSegment;
        public byte[] Variant;
        public int[] ClusterOf;
        public int[] Members;
        /// <summary>render.js splitHeads on the far body.</summary>
        public CrowdIndices Bare;
    }

    /// <summary>crowdview.js CROWD_VIEW: the numbers the template stage reads.</summary>
    public sealed class CrowdConfig
    {
        // coverLayers
        public double CoverReach = 0.1, CoverFacing = 0.3, CoverCell = 0.03, CoverPull = 0.04, CoverGap = 0.004, CoverTogether = 0.3, CoverFollowReach = 0.05;
        public int CoverOverMin = 12;
        public bool CoverFollow = true;
        // simplifyTemplate
        public double FarCell = 0.1, FarColorStep = 0.12, FarHeadCell = 0.6;
        public int FarFacings = 6;
        public bool FarSteelApart = true;

        public static readonly CrowdConfig Page = new CrowdConfig();
    }

    /// <summary>crowdview.js HEAD_VARIANT and rig.js BONE.head, as the template stage reads them.</summary>
    public static class CrowdConstants
    {
        public const byte VariantAlways = 0, VariantHelmed = 1, VariantBare = 2;
        public const int BoneHead = 4;
    }
}
