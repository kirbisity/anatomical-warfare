using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>The photo face a man was cast with (photoface.js photoFaceFor), as the recorder wrote it (HRPL v7 FACE block, unity/Tools~/facerecord.mjs): never recomputed here.</summary>
    public sealed class FaceCast
    {
        /// <summary>The face's index in the manifest (<see cref="FaceData.FaceIds"/>), and its id.</summary>
        public int Face;
        public string FaceId;
        /// <summary>His skin (the cast's, which the body, hands and neck are drawn in too), the hair the cast gives, and the colour his painted scalp takes (his look's hairColor, else the hair).</summary>
        public Color32 Skin, Hair, Paint;
        /// <summary>The cast's jitter: width, eyeRow, mouthRow.</summary>
        public readonly double[] Jitter = new double[3];
        /// <summary>The cast's detail: seed, stubble, freckles, moles, redness, wrinkles.</summary>
        public readonly double[] Detail = new double[6];
        public double Age;
        public string HairStyle, FacialHair, HairLength, HairScalp;
        /// <summary>The hair style's stubble (hairmass.js HAIR_SHAPES), -1 where it has none.</summary>
        public double HairStubble;
    }

    /// <summary>What a man's head needs of him that the C# cannot derive (HRPL v7's FACE block): his headgear's flags, the morph's inputs, and his cast.</summary>
    public sealed class FaceRecord
    {
        public const int HelmClosed = 1, HelmHidesHair = 2, HelmShowsBeard = 4, HelmOpenFace = 8;
        public string HelmKind;
        public int HelmFlags;
        /// <summary>facemorph.js faceMorphWeights' inputs: bmi, smi, bodyFat, exercise, frame (-1, 0, 1), age.</summary>
        public readonly double[] Morph = new double[6];
        /// <summary>Null: no photo face (the man is drawn with G1's head).</summary>
        public FaceCast Cast;

        public bool Closed => (HelmFlags & HelmClosed) != 0;
        public bool HidesHair => (HelmFlags & HelmHidesHair) != 0;
        public bool ShowsBeard => (HelmFlags & HelmShowsBeard) != 0;
    }
}
