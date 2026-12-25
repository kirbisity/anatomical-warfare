using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// What weeks of hunger and a burning town have left on a person, as drawn: his body's own starvation is the simulation's (and hollows his face already, <see cref="FaceMorph"/>); this is the
    /// years it puts on him, the dirt, and the fear he carries when nothing has happened yet. By his outfit, as the kits are (<see cref="KitShelf"/>). Drawing only.
    /// </summary>
    public sealed class Hardship
    {
        /// <summary>The years he looks past his own (his hair's grey, his lines, what sags).</summary>
        public double Years;
        /// <summary>Soot and dirt on the face (0 to 1), how far eyes, cheeks and temples have sunk, how dry the lips are.</summary>
        public float Soot, Hollow, Dry;
        /// <summary>The least of the lines the photo's own detail has (FaceCast.Detail's wrinkles).</summary>
        public double Lines;
        /// <summary>The least of his fear, his pain and his jaw's drop, whatever the moment (HeadExpressions' weights, 0 to 1).</summary>
        public double Fear, Pain, Jaw;

        /// <summary>The father of The Last Night, 49; his daughter, 22.</summary>
        private static readonly Dictionary<string, Hardship> Of_ = new Dictionary<string, Hardship>
        {
            { "joseonCivilian/0", new Hardship { Years = 9, Soot = 1f, Hollow = 1f, Dry = 1f, Lines = 1, Fear = 0.42, Pain = 0.14, Jaw = 0.05 } },
            { "joseonCivilian/1", new Hardship { Years = 0, Soot = 0.95f, Hollow = 0.9f, Dry = 0.9f, Lines = 0.25, Fear = 0.52, Pain = 0, Jaw = 0.05 } },
        };

        public static Hardship Of(DressInputs dress) => dress != null && Of_.TryGetValue(dress.Kind + "/" + (int)dress.Design, out Hardship his) ? his : null;

        /// <summary>His skin under a film of ash and soot: darker, and most of its blood out of it.</summary>
        public Color32 Grimed(Color32 skin)
        {
            float grey = (skin.r * 0.3f + skin.g * 0.59f + skin.b * 0.11f), k = 0.22f + 0.12f * Soot, light = 1f - 0.32f * Soot;
            byte At(byte c, float warm) => (byte)Mathf.Clamp((c + (grey * warm - c) * k) * light, 0f, 255f);
            return new Color32(At(skin.r, 1.04f), At(skin.g, 1f), At(skin.b, 0.93f), skin.a);
        }

        /// <summary>Put on a man's record as it is read, once: his cast's skin (which body, neck and hands are drawn in too), age and lines.</summary>
        public static void Wear(FaceRecord face, DressInputs dress)
        {
            Hardship hard = Of(dress);
            if (hard == null || face?.Cast == null) return;
            face.Hard = hard;
            face.Morph[5] += hard.Years;
            face.Cast.Age += hard.Years;
            face.Cast.Skin = hard.Grimed(face.Cast.Skin);
            face.Cast.Detail[5] = Math.Max(face.Cast.Detail[5], hard.Lines);
        }
    }
}
