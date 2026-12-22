using System;
using System.Globalization;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// What URP adds over the parity look, each a switch (slice S1 round 2), and the lighting's values (slice F2). All switches on by default; the captures and the
    /// bench take <c>-off name,name</c> to turn some off and so measure what each costs, and <c>-set name=value,name=value</c> to try a value. The director applies
    /// them (<see cref="ShowcaseDirector.ApplyProfile"/>).
    /// </summary>
    [Serializable]
    public sealed class ShowcaseProfile
    {
        /// <summary>Skin: the sun let through past the terminator, tinted red (a wrap), over the faces' own scatter.</summary>
        public bool Subsurface = true;
        /// <summary>Skin: a sharp specular lobe of the sun, as sweat or oil.</summary>
        public bool Sweat = true;
        /// <summary>Plate, helmets, lacquer and the weapons' steel: a clear coat (a fresnel sky mirror and a tight sun lobe) over the paint.</summary>
        public bool ClearCoat = true;
        /// <summary>The sun's soft shadows (the URP asset's high quality filter, over its 4 cascades); off: hard shadows.</summary>
        public bool SoftShadows = true;
        /// <summary>Screen space ambient occlusion (the renderer feature).</summary>
        public bool Ssao = true;
        /// <summary>Bloom on the bright steel.</summary>
        public bool Bloom = true;
        /// <summary>Depth of field on the close shots.</summary>
        public bool Dof = true;
        /// <summary>Camera motion blur (URP has no per object motion blur: it blurs as the camera moves, as it does tracking a ride).</summary>
        public bool MotionBlur = true;
        /// <summary>Dust kicked up under hooves and feet (Unity's own ParticleSystem).</summary>
        public bool Dust = true;
        /// <summary>The sun's lens flare (SRP Lens Flare, in URP already).</summary>
        public bool Flare = true;
        /// <summary>The night look's torches: point lights with shadows.</summary>
        public bool Torches = true;
        /// <summary>F2: volumetric light: the air ray-marched through the sun's shadow cascades (<see cref="ShowcaseVolumetric"/>), shafts in three dimensions.</summary>
        public bool Volumetric = true;
        /// <summary>V1: the volumetric march at half the picture's size, laid over it by depth (<see cref="ShowcaseVolumetric.Half"/>): a quarter of its cost.</summary>
        public bool VolumetricHalf = true;
        /// <summary>F2: leaves falling and blowing, lit and backlit, and motes in the sun (<see cref="ShowcaseLeaves"/>), from the place's drift.</summary>
        public bool Leaves = true;
        /// <summary>F3: the wood's own light on the men (the skill's probes): the reflection probe stands at the fight and is taken again as the fight moves (via scripting,
        /// on a timer), so the steel mirrors the trunks, crowns and ground round it and not a bare sky; and its picture, as nine spherical harmonics, is the ambient
        /// light (a light probe made at run time: the place is built at run time, so none can be baked): bright from the sun's side and the sky, green and dark from the wood.</summary>
        public bool Probes = true;
        /// <summary>F3: the plate, mail and helmets as the page's official look polishes them (the armour's own official roughness, uHacsLook): the page the
        /// showcase is held against is that look. Off: the classic look's duller steel, as F2 drew it.</summary>
        public bool Polished = true;
        /// <summary>F3: Sekigahara's camps (slice P1, Camps/SengokuCamps: the curtains, banners and palisade the page stands round the sengoku's floor), stood when that place opens.</summary>
        public bool Camps = true;
        /// <summary>F4: Sekigahara's wood stood real (ShowcaseForest: scanned trees, understorey, grass and floor in place of the place's stylised plants and land).</summary>
        public bool Forest = true;

        public static readonly string[] Names = { "subsurface", "sweat", "clearcoat", "softshadows", "ssao", "bloom", "dof", "motionblur", "dust", "flare", "torches", "volumetric", "leaves", "probes", "polished", "camps", "forest" };

        // ---- the lighting (F2: set from the A/B against the page, where the showcase crushed its blacks and darkened its men; each can be tried with -set)

        /// <summary>Exposure added to the look's own (EV).</summary>
        public float Exposure = 0f;
        /// <summary>The sky's light on everything (the look's trilight ambient) times this.</summary>
        public float AmbientFill = 0.6f;
        /// <summary>The sun's shadows' strength times this (1: the look's own; less: the sky fills them more).</summary>
        public float ShadowDensity = 0.9f;
        /// <summary>SSAO's intensity (the renderer feature's).</summary>
        public float Ao = 0.6f;
        /// <summary>SSAO's radius (m; 0: the renderer asset's own).</summary>
        public float AoRadius = 0f;
        /// <summary>The look's sun times this.</summary>
        public float SunGain = 1f;
        /// <summary>The open air's dome is the sky under a brought weather (ShowcaseDirector.DomeSky); off: the family's skybox there, as before.</summary>
        public bool DomeSky = true;
        /// <summary>The probe's fill kept to the page's sun-to-sky balance in the open air (ShowcaseDirector.Balanced); off: the probe times AmbientFill as before.</summary>
        public bool Balance = true;
        /// <summary>(12-21) Where the fill is balanced (ShowcaseDirector.SunOverSky): the sun's colour the page's own at the place under its weather (its luma the look's), and the
        /// dome's sky in the director's light (<see cref="DomeGain"/> times the director's sun on the level over the page's); off: the look's sun and the dome in the page's units.</summary>
        public bool PageSun = true;
        /// <summary>The balanced dome's light times this, over the director's sun over the page's (as the fill is): the page's tone curve holds its sky under the shoulder
        /// (post.js: the meter closes for a sky over the land's light), where the director's, keyed to the land, burnt Canton's cumulus deck to a cream haze at 1;
        /// 0.5 draws it the page's grey (sky luminance 0.45 against the page's 0.45 at Canton's fixed shot).</summary>
        public float DomeGain = 0.5f;
        /// <summary>(12-21) Where the fill is balanced: the page's own light probe at the place, its shape and colour (ShowcaseDirector.PageFill); off: the director's take scaled.</summary>
        public bool PageFill = true;
        /// <summary>Added to the grade's saturation where the fill is balanced to the page's sky (ShowcaseDirector.ApplyGrade): the page's chroma under the kept look's steeper curve.</summary>
        public float BalancedSaturation = -16f;
        /// <summary>Added to the look's saturation and contrast (the grade's).</summary>
        public float Saturation = -8f, Contrast = 6f;
        /// <summary>The tone curve: URP's Neutral (true; the page has none, and ACES in the project's gamma space crushed the shade) or ACES.</summary>
        public bool NeutralTone = true;
        /// <summary>The volumetric light's strength (x the look's air).</summary>
        public float VolumetricStrength = 1f;
        /// <summary>F3: frames between two takes of the fight's probe (it is also taken again when the fight has moved 2 m), and the strength of its mirror on the steel.</summary>
        public float ProbeEvery = 45f, Reflection = 1f;
        /// <summary>F3: the depth of field's aperture times this (more: the wood behind the men sharper).</summary>
        public float DofStop = 1f;
        /// <summary>F3: the camera's metering (the skill's eye adaptation; URP has no auto exposure): EV added looking away from the sun and taken off looking into it.</summary>
        public float Adapt = 0.45f;
        /// <summary>F5: the most EV the metering adds looking away from the sun (the long wide across the lit mist washed out without a limit).</summary>
        public float AdaptUp = 9f;
        /// <summary>F5: the falling leaves' count times this (ShowcaseLeaves.Gain).</summary>
        public float LeafGain = 1f;
        /// <summary>F4: the strength of the fill light by the camera on the faces' shots.</summary>
        public float Fill = 1.6f;
        /// <summary>F4: the camps' cloth and wood colours times this (their dyes were set by eye in gamma space: in linear the indigo reads black in the shade).</summary>
        public float CampGain = 1f;
        /// <summary>F5: the camps' bamboo times this colour (weathered: grey-brown, not fresh yellow), its alpha the share of its sheen kept; and the share of the cloth's own
        /// dye that shows from its shaded side (the light behind it coming through the weave).</summary>
        public UnityEngine.Color Bamboo = UnityEngine.Color.white;
        public float ClothThrough = 0f;
        /// <summary>The camp curtains' own share of the cloth's colour and glow (slice V1: under 1 keeps the cream cloth in the sun from clipping to white).</summary>
        public float CurtainGain = 1f;
        /// <summary>F5: the armour's finish (Shaders/HacsUrpForward HacsFinish), after the user's references. Steel: the polish's streaks, scratches, edges rubbed bright, the
        /// least smoothness of polished plate. Gilt: gilt brass's colour, alpha how strongly it catches the sun (0: no finish at all). Lacquer: its clear coat, smoothness,
        /// how much its colour deepens, and the silk lacing's sheen.</summary>
        /// <summary>F5: the frame's budget: the pipeline's MSAA samples (0: as the asset has it), how far the sun's shadows reach (m; 0: the asset's) and in how many cascades.</summary>
        public int Msaa = 0, Cascades = 0;
        public float ShadowReach = 0f;
        // (live9: the plate's smoothness 0.9 to 0.75: worn, slightly dull plate, not a bright mirror that read as plastic up close)
        public UnityEngine.Vector4 Steel = new UnityEngine.Vector4(0.05f, 0.25f, 1f, 0.75f);
        public UnityEngine.Color Gilt = new UnityEngine.Color(1f, 0.74f, 0.3f, 1f);
        public UnityEngine.Vector4 Lacquer = new UnityEngine.Vector4(1f, 0.88f, 0.5f, 0.6f);

        /// <summary>The profile with the named switches off ("all" turns them all off, "none" or null none).</summary>
        public static ShowcaseProfile Off(string list)
        {
            var p = new ShowcaseProfile();
            if (string.IsNullOrEmpty(list)) return p;
            foreach (string raw in list.Split(','))
            {
                string name = raw.Trim().ToLowerInvariant();
                switch (name)
                {
                    case "all": p.Subsurface = p.Sweat = p.ClearCoat = p.SoftShadows = p.Ssao = p.Bloom = p.Dof = p.MotionBlur = p.Dust = p.Flare = p.Torches = p.Volumetric = p.Leaves = p.Probes = p.Polished = p.Camps = p.Forest = false; break;
                    case "none": break;
                    case "subsurface": p.Subsurface = false; break;
                    case "sweat": p.Sweat = false; break;
                    case "clearcoat": p.ClearCoat = false; break;
                    case "softshadows": p.SoftShadows = false; break;
                    case "ssao": p.Ssao = false; break;
                    case "bloom": p.Bloom = false; break;
                    case "dof": p.Dof = false; break;
                    case "motionblur": p.MotionBlur = false; break;
                    case "dust": p.Dust = false; break;
                    case "flare": p.Flare = false; break;
                    case "torches": p.Torches = false; break;
                    case "volumetric": p.Volumetric = false; break;
                    case "leaves": p.Leaves = false; break;
                    case "probes": p.Probes = false; break;
                    case "polished": p.Polished = false; break;
                    case "camps": p.Camps = false; break;
                    case "forest": p.Forest = false; break;
                    default: throw new ArgumentException("no showcase switch " + name + " (one of " + string.Join(", ", Names) + ", all)");
                }
            }
            return p;
        }

        /// <summary>This profile with values set from "name=value,name=value" (the lighting's numbers, and "neutraltone=0|1"); null or empty: as it is.</summary>
        public ShowcaseProfile With(string list)
        {
            if (string.IsNullOrEmpty(list)) return this;
            foreach (string raw in list.Split(','))
            {
                string[] kv = raw.Split('=');
                if (kv.Length != 2) throw new ArgumentException("-set wants name=value, not " + raw);
                float v = float.Parse(kv[1], CultureInfo.InvariantCulture);
                switch (kv[0].Trim().ToLowerInvariant())
                {
                    case "exposure": Exposure = v; break;
                    case "ambientfill": AmbientFill = v; break;
                    case "shadowdensity": ShadowDensity = v; break;
                    case "ao": Ao = v; break;
                    case "aoradius": AoRadius = v; break;
                    case "sungain": SunGain = v; break;
                    case "domesky": DomeSky = v > 0.5f; break;
                    case "balance": Balance = v > 0.5f; break;
                    case "pagesun": PageSun = v > 0.5f; break;
                    case "domegain": DomeGain = v; break;
                    case "pagefill": PageFill = v > 0.5f; break;
                    case "balancedsaturation": BalancedSaturation = v; break;
                    case "saturation": Saturation = v; break;
                    case "contrast": Contrast = v; break;
                    case "neutraltone": NeutralTone = v > 0.5f; break;
                    case "volumetricstrength": VolumetricStrength = v; break;
                    case "probeevery": ProbeEvery = v; break;
                    case "reflection": Reflection = v; break;
                    case "dofstop": DofStop = v; break;
                    case "adapt": Adapt = v; break;
                    default: throw new ArgumentException("no showcase value " + kv[0] + " (exposure, ambientfill, shadowdensity, ao, aoradius, saturation, contrast, neutraltone, volumetricstrength, probeevery, reflection, dofstop, adapt)");
                }
            }
            return this;
        }

        /// <summary>A built player's profile with the command line's <c>-hacsSet name=value,...</c> over it (a look's numbers tried on one build); none: as it is.</summary>
        public static void SetFromCommandLine(ShowcaseProfile profile)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            for (int i = 0; profile != null && args != null && i + 1 < args.Length; i++)
                if (args[i] == "-hacsSet") profile.With(args[i + 1]);
        }
    }
}
