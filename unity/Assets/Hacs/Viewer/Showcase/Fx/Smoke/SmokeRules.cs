using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>What fired: nothing that smokes (a bow, a sling), a hand gun (matchlock, arquebus, musket, pistol), or a piece of artillery.</summary>
    public enum GunKind { None = 0, Hand = 1, Cannon = 2 }

    /// <summary>One shot to smoke: when (fight seconds), from where, which way the barrel points, and what fired.</summary>
    public struct SmokeShot
    {
        public float Seconds;
        public Vector3 Muzzle, Way;
        public GunKind Kind;
        public int Shooter;
    }

    /// <summary>
    /// The gun smoke's rules (lane 5): which events are shots that smoke, and how big a cloud each throws. Black powder burns to about half its weight in solid
    /// soot and salts, so a hand gun throws a dense white-grey cloud a metre or two out of the muzzle that swells to two or three metres and hangs for many seconds,
    /// and a volley hides the line that fired it; a cannon's is many times that. Pure: EditMode tests hold it.
    /// </summary>
    public static class SmokeRules
    {
        /// <summary>The event kinds that are a shot (the sim's "shot"; the others in case the hub's packet names them so).</summary>
        public static readonly string[] ShotKinds = { "shot", "fired", "gunshot", "volley" };
        private static readonly string[] Hand = { "matchlock", "arquebus", "harquebus", "musket", "pistol", "rifle", "carbine", "handgonne", "hand cannon", "handcannon", "blunderbuss", "wheellock", "flintlock", "gun", "tanegashima", "niaochong" };
        private static readonly string[] Cannon = { "cannon", "culverin", "falconet", "bombard", "saker", "artillery", "hongyipao", "frankish", "mortar", "swivel" };
        private static readonly string[] Quiet = { "bow", "crossbow", "sling", "javelin", "arrow", "bolt", "dart", "frag", "flashbang" };

        /// <summary>What a weapon or event text names: a cannon, a hand gun, or nothing that smokes (bows, slings; an unknown name: nothing).</summary>
        public static GunKind KindOf(string text)
        {
            if (string.IsNullOrEmpty(text)) return GunKind.None;
            // (round 24: lowered only where it has an upper-case letter, and "q:" matched in place, not joined: called a frame for each shooter)
            string t = text;
            for (int i = 0; i < text.Length; i++) if (char.ToLowerInvariant(text[i]) != text[i]) { t = text.ToLowerInvariant(); break; }
            foreach (string q in Quiet)
                if (t == q || t.Length > q.Length && t[q.Length] == ':' && t.StartsWith(q, StringComparison.Ordinal)) return GunKind.None;
            foreach (string c in Cannon) if (t.Contains(c)) return GunKind.Cannon;
            foreach (string h in Hand) if (t.Contains(h)) return GunKind.Hand;
            return GunKind.None;
        }

        /// <summary>Black powder smoke's albedo: off-white, a little warm (battlefx.js BATTLE_FX.smokeAlbedo).</summary>
        public static readonly Color Albedo = new Color(0.86f, 0.85f, 0.82f, 1f);
        /// <summary>The share of the ambient a puff takes (battlefx.js: ambient times 0.8 + 0.2 n.y, n.y about 0 over a ball) and the sun's mean wrap over its face.</summary>
        public const float AmbientShare = 0.8f, SunWrap = 0.45f;
        /// <summary>
        /// The share of the ambient's colour (against grey of its own light) a puff keeps: a cloud scatters the light many times over, and the page's sky fill under a
        /// mist is the mist's grey, where the probe here sees the family's clear sky (Sarhu's fill from above 2.9 times as blue as red). The walled towns' pale walls keep
        /// as much (ShowcaseDirector.WalledAmbientColour).
        /// </summary>
        public const float AmbientColour = 0.45f;

        /// <summary>
        /// The colour a puff is drawn in, in the scene's own light units (an unlit particle through the same exposure and grade as every lit surface): as the page lights
        /// it (battlefx.js BATTLE_FX_SMOKE_FRAGMENT, battleFxLighting), its albedo times the ambient (<paramref name="ambient"/>: the sky's fill all round the puff, its colour
        /// kept by <see cref="AmbientColour"/>) at <see cref="AmbientShare"/>, and the sun's light (colour times intensity, through any cookie) at its mean wrap. 12-20: the
        /// puffs had a display colour made from the look's sky colour (blue) and a share of the sun, and under Sarhu's mist (a dim sun) they drew dark blue where the
        /// page's are white.
        /// </summary>
        public static Color Light(Color ambient, Color sun, float sunIntensity)
        {
            float y = 0.2126f * ambient.r + 0.7152f * ambient.g + 0.0722f * ambient.b;
            Color fill = Color.Lerp(new Color(y, y, y), ambient, AmbientColour) * AmbientShare;
            Color lit = fill + sun * (Mathf.Max(0f, sunIntensity) * SunWrap);
            return new Color(Albedo.r * Mathf.Max(0f, lit.r), Albedo.g * Mathf.Max(0f, lit.g), Albedo.b * Mathf.Max(0f, lit.b), 1f);
        }

        /// <summary>Whether an event is a shot (by its kind).</summary>
        public static bool IsShot(string kind) => kind != null && Array.IndexOf(ShotKinds, kind) >= 0;

        /// <summary>
        /// What fired a shot event: its own text if that names a gun, else the shooter's main weapon (<paramref name="weaponOf"/>; null: unknown); a shot that names nothing
        /// is taken as a hand gun only when the shooter's weapon is one.
        /// </summary>
        public static GunKind KindOf(FightEvent e, Func<int, string> weaponOf)
        {
            GunKind own = KindOf(e.Text);
            if (own != GunKind.None) return own;
            return weaponOf != null ? KindOf(weaponOf(e.A)) : GunKind.None;
        }

        /// <summary>Puffs thrown by one shot (before the quality's particle share), their speed out of the muzzle (m/s), their size at the start and at the end (m), and their life (s).</summary>
        public static (int puffs, float speed, float start, float end, float life) Cloud(GunKind kind, float linger)
        {
            switch (kind)
            {
                case GunKind.Cannon: return (36, 14f, 0.9f, 7f, linger * 1.6f);
                case GunKind.Hand: return (24, 9f, 0.25f, 2.4f, linger);
                default: return (0, 0f, 0f, 0f, 0f);
            }
        }

        /// <summary>The smoke's drift (m/s, Unity axes) from the place's wind (the open air's EnvWind: x, z in the JS's axes, z mirrored here; its speed a share of a breeze).</summary>
        public static Vector3 Drift(double windX, double windZ, double speed)
        {
            var way = new Vector3((float)windX, 0f, -(float)windZ);
            if (way.sqrMagnitude < 1e-6f) way = new Vector3(1f, 0f, 0f);
            way.Normalize();
            float s = Mathf.Clamp((float)speed, 0f, 3f) * 0.9f + 0.15f;
            return way * s + Vector3.up * 0.12f;
        }

        /// <summary>
        /// The new shots among <paramref name="events"/> past index <paramref name="from"/> up to the fight's <paramref name="seconds"/>; returns the index to scan from next.
        /// </summary>
        /// <summary>A weapon that fires without powder (a bow, a sling, a javelin): its shot raises no smoke whatever the shooter holds.</summary>
        public static bool IsQuiet(string weapon)
        {
            if (string.IsNullOrEmpty(weapon)) return false;
            string t = weapon.Trim().ToLowerInvariant();
            foreach (string q in Quiet) if (t == q || t.StartsWith(q + ":", StringComparison.Ordinal)) return true;
            return false;
        }

        public static int Scan(IReadOnlyList<FightEvent> events, int from, float seconds, float frameSeconds, Func<int, string> weaponOf, List<(FightEvent e, GunKind kind)> into)
        {
            int i = Math.Max(0, from);
            for (; i < events.Count; i++)
            {
                FightEvent e = events[i];
                if (e.Frame * frameSeconds > seconds + 1e-4f) break;
                if (!IsShot(e.Kind)) continue;
                GunKind k = KindOf(e, weaponOf);
                if (k != GunKind.None) into.Add((e, k));
            }
            return i;
        }
    }
}
