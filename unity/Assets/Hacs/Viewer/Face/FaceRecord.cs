using System.Threading.Tasks;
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
        /// <summary>(v13, K-ERA) His own face colour as an opaque ARGB (Guan Yu's red-brown 0xffb06c48), 0 for none: the head's skin is tinted to it (<see cref="FaceTint"/>).</summary>
        public uint FaceColor;
        /// <summary>(HRPL v15) A made face's sculpt (the face customiser's JSON: sliders, makeup), or null: the head is shaped and painted by it (<see cref="MadeFaces"/>).</summary>
        public string Sculpt;
        /// <summary>The tone the head's skin is drawn in: <see cref="Skin"/>, or his face colour where he has one.</summary>
        public Color32 Tone => FaceTint.Tone(Skin, FaceColor);
    }

    /// <summary>
    /// (v13, K-ERA) A face colour on the photo head: the cast's skin tone (which the shader multiplies the photo's albedo by, over the atlas's neutral) taken to the
    /// face colour, so the photo's own shading, pores and features stay and only the tone changes. 0: none, the cast's skin as it was.
    /// </summary>
    public static class FaceTint
    {
        public static Color32 Tone(Color32 skin, uint faceColor)
        {
            if (faceColor == 0) return skin;
            return new Color32((byte)(faceColor >> 16), (byte)(faceColor >> 8), (byte)faceColor, 255);
        }

        /// <summary>The adapter from the hub's reader: his <see cref="FighterInfo.FaceColor"/> onto his cast (no cast: nothing).</summary>
        public static void Apply(FighterInfo info, FaceRecord face)
        {
            if (face?.Cast != null && info != null) face.Cast.FaceColor = info.FaceColor;
        }
    }

    /// <summary>What a man's head needs of him that the C# cannot derive (HRPL v7's FACE block): his headgear's flags, the morph's inputs, and his cast.</summary>
    public sealed class FaceRecord
    {
        public const int HelmClosed = 1, HelmHidesHair = 2, HelmShowsBeard = 4, HelmOpenFace = 8;
        public string HelmKind;
        public int HelmFlags;
        /// <summary>What the kit he is drawn in puts on his head (<see cref="KitRecipes.OnHead"/>): a linen cap or a hood the record knows nothing of. His hair asks both (HairCards.HelmOf).</summary>
        public HeadCover KitCover;
        /// <summary>The cap or hood itself (null: none): the head is drawn in under it.</summary>
        public HeadCap KitCap { get => CapMade?.Result; set => CapMade = value == null ? null : Task.FromResult(value); }
        /// <summary>What his kit has round his neck, for the head's skirt under it, and the head's matrix it is measured with (KitShelf.Tell; null: nothing).</summary>
        public NeckCap KitNeck { get => NeckMade?.Result; set => NeckMade = value == null ? null : Task.FromResult(value); }
        /// <summary>Both as they are made, on the workers (KitShelf.Tell): asked for where a head is shaped, which for a crowd is a worker too.</summary>
        public Task<HeadCap> CapMade;
        public Task<NeckCap> NeckMade;
        public double[] KitHead;
        /// <summary>facemorph.js faceMorphWeights' inputs: bmi, smi, bodyFat, exercise, frame (-1, 0, 1), age.</summary>
        public readonly double[] Morph = new double[6];
        /// <summary>Null: no photo face (the man is drawn with G1's head).</summary>
        public FaceCast Cast;
        /// <summary>What hunger and fire have left on him, or null (<see cref="Hardship.Wear"/>).</summary>
        public Hardship Hard;

        public bool Closed => (HelmFlags & HelmClosed) != 0;
        public bool HidesHair => (HelmFlags & HelmHidesHair) != 0;
        public bool ShowsBeard => (HelmFlags & HelmShowsBeard) != 0;
    }
}
