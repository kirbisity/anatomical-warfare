using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// The soot of a burnt place on whoever is in it (HacsSoot.hlsl): their cloth, armour and helmets dulled and smudged, their hands, necks and faces dirty. A place's own, put on before it is
    /// dressed and taken off when it is left. Men in a modelled kit (KitShelf) keep their kit as it is.
    /// </summary>
    public static class FireSoot
    {
        private static readonly int Id = Shader.PropertyToID("_HacsSoot");

        /// <summary>FIRST VALUES, not yet seen: how sooty cloth and armour, bare skin and hands, and faces are in a town that burnt some days ago (0 to 1).</summary>
        public static Vector3 BurntTown = new Vector3(0.6f, 0.75f, 0.5f);

        /// <summary>(12-26) And in their hair (HacsHairStrands.hlsl HairSoot): grey hairs dulled toward soot, black ones as they are. NOT SEEN YET.</summary>
        public static float Hair = 0.9f;

        public static void On() { Shader.SetGlobalVector(Id, BurntTown); Shader.SetGlobalFloat("_HacsHairSoot", Hair); }
        public static void Off() { Shader.SetGlobalVector(Id, Vector4.zero); Shader.SetGlobalFloat("_HacsHairSoot", 0f); }
    }
}
