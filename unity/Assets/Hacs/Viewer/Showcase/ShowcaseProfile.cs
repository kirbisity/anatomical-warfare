using System;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// What URP adds over the parity look, each a switch (slice S1 round 2). All on by default; the captures and the bench take <c>-off name,name</c> to turn some off and so
    /// measure what each costs. The switches are the director's to apply (<see cref="ShowcaseDirector.ApplyProfile"/>).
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

        public static readonly string[] Names = { "subsurface", "sweat", "clearcoat", "softshadows", "ssao", "bloom", "dof", "motionblur", "dust", "flare", "torches" };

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
                    case "all": p.Subsurface = p.Sweat = p.ClearCoat = p.SoftShadows = p.Ssao = p.Bloom = p.Dof = p.MotionBlur = p.Dust = p.Flare = p.Torches = false; break;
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
                    default: throw new ArgumentException("no showcase switch " + name + " (one of " + string.Join(", ", Names) + ", all)");
                }
            }
            return p;
        }
    }
}
