using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>How the one sky (PlaceLookApplier.SkyFor) draws a family: Unity's Skybox/Procedural from the look's numbers, the mist's own (Shaders/MistSky, from the
    /// look's globals), or a Poly Haven HDRI on Skybox/Panoramic.</summary>
    public enum PlaceSkyKind { Procedural = 0, Mist = 1, Hdri = 2 }

    /// <summary>A family's sky, numbers only: its kind; for an HDRI its Poly Haven id, exposure, tint and turn (degrees). The procedural and mist kinds take the look's own.</summary>
    [Serializable]
    public struct PlaceSky
    {
        public PlaceSkyKind Kind;
        public string Hdri;
        public float Exposure, Turn;
        public Color Tint;
    }

    /// <summary>What the sun's cookie is at a family's root: none, the wood's canopy (ShowcaseGobo, from the look's numbers) or the Colosseum's awning (ColosseumGobo).
    /// The cookie is the shadow of the stand's solids, so it is put on only where they stand.</summary>
    public enum PlaceGoboKind { None = 0, Canopy = 1, Awning = 2 }

    /// <summary>What a family puts up for a weather's fall (`FallKind`: snow, rain, ash, dust): a prefab (a VFX Graph or a particle system), placed round the camera.</summary>
    [Serializable]
    public struct PlaceFallEffect
    {
        public string Kind;
        public GameObject Prefab;
    }

    /// <summary>A family's scanned ground for a role of the land's near map (grass, dry, soil, rock: LandPlace's colours), as a Unity TerrainLayer.</summary>
    [Serializable]
    public struct PlaceGroundLayer
    {
        public string Role;
        public TerrainLayer Layer;
    }

    /// <summary>A family's plant for a kind of PlantTables (the source's species), its LOD bias and the share of the shadow distance it casts within.</summary>
    [Serializable]
    public struct PlacePlant
    {
        public string Kind;
        public GameObject Prefab;
        public float LodBias, ShadowShare;
    }

    /// <summary>
    /// A family of places (PLAN-PLACES sections 3 and 5): tuned once, on its root (the flagship it was made from), and lent to every place of it, which moves from it only
    /// by what its own data says (PlaceLookResolver's deltas). From the family come the look (the sun's colour response, the ambient, the march's air, the gobo, the
    /// fog colour: a <see cref="ShowcaseLook"/>), its post (a Volume profile), the sky, the kept look file the live loop tunes it by, the scanned ground, the plants,
    /// the fall's effects and what the iPhone tier caps. L0 makes three (Dust, Mist, Field) from today's flagship values (PlaceLookBuilder); their
    /// slices fill the ground, plants and effects.
    /// </summary>
    [CreateAssetMenu(menuName = "Hacs/Place family", fileName = "PlaceFamily")]
    public sealed class PlaceFamily : ScriptableObject
    {
        /// <summary>The family's id (PlaceFamilies: Dust, Mist, Field, ...), its root place and the ShowcaseLooks index of the root's look.</summary>
        public string Id, Root;
        public int RootLook;
        /// <summary>The look as the root has it before the kept look file's values (ShowcaseLooks.Untuned of the root's look).</summary>
        public ShowcaseLook Look;
        /// <summary>The post's numbers (ShowcaseLooks.PostOf of the root's look), put on the one stack (ShowcaseLooks.Fill) the director draws every family's look with.</summary>
        public ShowcasePost Post;
        public PlaceSky Sky;
        public PlaceGoboKind Gobo;
        /// <summary>The kept look file (Showcase/Looks/) the live loop tuned the root by and every place of the family reads.</summary>
        public string KeptLook;
        /// <summary>How strongly the men's fog follows a place's own haze against the root's (its density times the visibility ratio to this power; 1: as the data says).</summary>
        public float HazeFollow = 1f;
        /// <summary>The light on level ground at the root, as the director meters it (PlaceLookResolver.LevelLight; ShowcaseDirector.LevelLight): measured by the flagships'
        /// stills (PlaceStills.Flagships, the root's wide shot through the family) and kept here; a place of the family is exposed by its own light over this
        /// (PlaceLookResolver.KeyEv). 0: not measured yet, no move.</summary>
        public float RootLight;
        /// <summary>The iPhone tier's caps (PLAN-PLACES section 5).</summary>
        public PlaceCaps PhoneCaps = PlaceCaps.For(PlaceTier.Phone);
        public PlaceFallEffect[] Effects = Array.Empty<PlaceFallEffect>();
        public PlaceGroundLayer[] Ground = Array.Empty<PlaceGroundLayer>();
        public PlacePlant[] Plants = Array.Empty<PlacePlant>();

        /// <summary>The kept look file of a built family (by its id): the Colosseum's for the dust, the wood's for the mist and for the field (every place but the Colosseum read it before L0).</summary>
        public static string KeptLookOf(string id) => id == PlaceFamilies.Dust ? "colosseum-look.json" : id == PlaceFamilies.Night ? "night-look.json" : "mist-look.json";

        /// <summary>The sky a built family's root draws: the wood's HDRI (ShowcaseForest: misty_pines) for the mist, the Colosseum's for the dust, Skybox/Procedural for the field;
        /// the HDRIs' turn, exposure and tint as the stands' code has them (the kept file's are put over them at run time).</summary>
        public static PlaceSky SkyOf(string id)
        {
            if (id == PlaceFamilies.Mist)
            {
                var forest = new ForestLook();
                return new PlaceSky { Kind = PlaceSkyKind.Hdri, Hdri = ShowcaseForest.SkyMap, Turn = forest.SkyTurn, Exposure = forest.SkyExposure, Tint = forest.SkyTint };
            }
            if (id == PlaceFamilies.Dust)
            {
                var colosseum = new Colosseum.ColosseumLook();
                return new PlaceSky { Kind = PlaceSkyKind.Hdri, Hdri = colosseum.SkyMap, Turn = colosseum.SkyTurn, Exposure = colosseum.SkyExposure, Tint = colosseum.SkyTint };
            }
            return new PlaceSky { Kind = PlaceSkyKind.Procedural, Hdri = "", Exposure = 1f, Tint = Color.white };
        }

        /// <summary>The sky kind a built family's root draws (<see cref="SkyOf"/>).</summary>
        public static PlaceSkyKind SkyKindOf(string id) => SkyOf(id).Kind;

        /// <summary>The cookie a built family's root has: the wood's canopy, the Colosseum's awning, none on the field.</summary>
        public static PlaceGoboKind GoboOf(string id) => id == PlaceFamilies.Mist ? PlaceGoboKind.Canopy : id == PlaceFamilies.Dust ? PlaceGoboKind.Awning : PlaceGoboKind.None;

        /// <summary>
        /// A built family as code has it (no asset yet: before PlaceLookBuilder has run, or in a test): the root look's own numbers, its post's, its kept file, its sky
        /// and cookie; no scanned ground, plants or effects.
        /// </summary>
        public static PlaceFamily FromRoot(string id)
        {
            int look = PlaceFamilies.RootLookOf(id);
            if (look < 0) throw new ArgumentException("not a built family: " + id);
            var family = CreateInstance<PlaceFamily>();
            family.hideFlags = HideFlags.DontSave;
            family.name = id;
            family.Id = id;
            family.Root = PlaceFamilies.RootOf(id);
            family.RootLook = look;
            family.Look = ShowcaseLooks.Untuned(look);
            family.Post = ShowcaseLooks.PostOf(look);
            family.KeptLook = KeptLookOf(id);
            family.Sky = SkyOf(id);
            family.Gobo = GoboOf(id);
            return family;
        }
    }
}
