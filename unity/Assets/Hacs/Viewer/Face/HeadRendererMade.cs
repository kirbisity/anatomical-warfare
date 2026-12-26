using System;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A made face's paint on the face shader (skin.js updateSkin, photoface.js setPhotoMakeup): the surface sliders (the relief's strength and blend, the
    /// roughness, the luster), the age lines the age slider gives, and the makeup's colours and numbers. A head with no made face sets none of these: the
    /// shader's defaults (no makeup, every factor 1) draw it as before.
    /// </summary>
    public sealed partial class HeadRenderer
    {
        private static readonly int MkOnId = Shader.PropertyToID("_MkOn"), MkBaseId = Shader.PropertyToID("_MkBase"), MkFaceId = Shader.PropertyToID("_MkFace"),
            MkBlushId = Shader.PropertyToID("_MkBlush"), MkBlushLiftId = Shader.PropertyToID("_MkBlushLift"), MkShadowId = Shader.PropertyToID("_MkShadow"),
            MkShineId = Shader.PropertyToID("_MkShine"), MkLinerId = Shader.PropertyToID("_MkLiner"), MkLipId = Shader.PropertyToID("_MkLip"),
            NormalStrengthId = Shader.PropertyToID("_NormalStrength"), NormalBlendId = Shader.PropertyToID("_NormalBlend"), LusterId = Shader.PropertyToID("_Luster"),
            RoughScaleId = Shader.PropertyToID("_RoughScale"), WrinklesId = Shader.PropertyToID("_Wrinkles");

        /// <summary>The open eyes lit as they were before 12-24, for a before and after: <c>-hacsEyesAsBefore</c>.</summary>
        private static readonly bool EyesAsBefore = System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsEyesAsBefore") >= 0;
        /// <summary>The eye mirroring the place's whole probe, as before 12-26, for a before and after: <c>-hacsEyeMirrorAsBefore</c>.</summary>
        private static readonly bool EyeMirrorAsBefore = System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsEyeMirrorAsBefore") >= 0;

        /// <summary>The shader's colour of each of <see cref="MadePaint.ColourNames"/>, in that order.</summary>
        private static readonly int[] MkColourIds =
        {
            Shader.PropertyToID("_MkBlushC"), Shader.PropertyToID("_MkShadowC"), Shader.PropertyToID("_MkCreaseC"), Shader.PropertyToID("_MkLipC"),
            Shader.PropertyToID("_MkLinerC"), Shader.PropertyToID("_MkContourC"), Shader.PropertyToID("_MkHighC"), Shader.PropertyToID("_MkPaleC"),
        };

        /// <summary>
        /// A made face's paint onto a head's block. The colours are the atlas's terms (sRGB over the neutral), as the shader's texel is linear: each channel made
        /// linear, so a pigment times the skin's _Color (linear too) comes to the pigment's own colour.
        /// </summary>
        internal static void SetPaint(MaterialPropertyBlock block, MadePaint paint, FaceCast cast)
        {
            block.SetFloat(NormalStrengthId, paint.Strength);
            block.SetFloat(NormalBlendId, paint.Blend);
            block.SetFloat(LusterId, paint.Luster);
            block.SetFloat(RoughScaleId, paint.Roughness);
            // (skin.js: the age slider's lines, never fewer than his own years give him)
            block.SetFloat(WrinklesId, Mathf.Max((float)cast.Detail[5], paint.AgeLines));
            block.SetFloat(MkOnId, paint.Makeup ? 1f : 0f);
            if (!paint.Makeup) return;
            for (int k = 0; k < MkColourIds.Length; k++)
            {
                Vector3 c = paint.Colours[k];
                block.SetVector(MkColourIds[k], new Vector4(Linear(c.x), Linear(c.y), Linear(c.z), 0f));
            }
            block.SetVector(MkBaseId, paint.Base);
            block.SetVector(MkFaceId, paint.Face);
            block.SetVector(MkBlushId, paint.Blush);
            block.SetFloat(MkBlushLiftId, paint.BlushLift);
            block.SetVector(MkShadowId, paint.Shadow);
            block.SetVector(MkShineId, paint.Shine);
            block.SetVector(MkLinerId, paint.Liner);
            block.SetVector(MkLipId, paint.Lip);
        }

        private static float Linear(float srgb) => srgb <= 0f ? 0f : LookColor.ToLinear(srgb);

        /// <summary>
        /// A studio head's paint made again from <paramref name="record"/> (a made face whose surface or makeup changed and whose shape did not: the customiser's
        /// preview), its mesh, face and hair kept. Cheap: no head is built.
        /// </summary>
        public void RepaintStudio(StudioHead head, FaceRecord record, bool female)
        {
            if (head?.Head == null || record?.Cast == null || _data == null) return;
            HeadMesh mesh = head.Head;
            MaterialPropertyBlock block = Block(record, female, mesh.Geometry.Scalp);
            mesh.Block = block;
            mesh.BaseSkin = block.GetColor(ColourId);
            double[] band = head.Face.Band;
            block.SetVector(MouthBandId, new Vector4((float)band[0], (float)band[1], (float)band[2], (float)band[3]));
            // (the mouth's uniforms are written only when the face moves: the new block takes the last ones)
            FaceMouth mouth = head.Face.Mouth;
            block.SetVector(MouthId, new Vector4((float)(mouth.Parted * 1000), (float)(mouth.Rest * 1000), 0, 0));
            block.SetVector(MouthBareId, new Vector4((float)(mouth.Upper * 1000), (float)(mouth.Lower * 1000), (float)(mouth.Jaw * 1000), (float)mouth.Cry));
            ApplyFace(mesh, head.Face, true);
            head.Skin = record.Cast.Skin;
        }
    }
}
