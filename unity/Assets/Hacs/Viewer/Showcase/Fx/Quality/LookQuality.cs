using System;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>The look's quality step (lane 5): what the renderer, the post stack, the shadows and the effects spend. Low is the iPhone's.</summary>
    public enum LookQuality { Low = 0, Medium = 1, High = 2 }

    /// <summary>
    /// What one quality step spends (lane 5, first pass). Pure data: <see cref="ShowcaseQuality"/> puts it on the URP asset, the post Volume and the effects.
    /// The numbers are a starting point tuned on the Mac at the battle camera (the orbit rig, 5 to 20 m from a duel, further over a battle); the owner judges them.
    /// </summary>
    [Serializable]
    public struct QualitySpec
    {
        public LookQuality Quality;
        // ---- the renderer
        /// <summary>MSAA samples (1: none), and the share of the screen drawn (dynamic resolution moves it down to <see cref="RenderScaleLeast"/>).</summary>
        public int Msaa;
        public float RenderScale, RenderScaleLeast;
        // ---- the sun's shadows
        public int Cascades, ShadowResolution;
        /// <summary>The least reach of the sun's shadows (m); the battle camera pushes it out to see a wide battle (<see cref="QualityRules.ShadowReach"/>), up to <see cref="ShadowReachMost"/>.</summary>
        public float ShadowReach, ShadowReachMost;
        /// <summary>The soft shadow filter (0 hard, 1 low, 2 medium, 3 high: URP's SoftShadowQuality less one).</summary>
        public int SoftShadows;
        // ---- the post stack
        public bool Ssao;
        /// <summary>The look's bloom times this; its high quality filter; its picture at a quarter (true) or half the screen.</summary>
        public float BloomGain;
        public bool BloomHighQuality, BloomQuarter;
        /// <summary>The look's vignette at most this (the brief: off or light), and its film grain times this.</summary>
        public float VignetteMost, GrainGain;
        /// <summary>Whether the camera's motion blur may run (the setting can still turn it off).</summary>
        public bool MotionBlur;
        /// <summary>The volumetric light's march (0: off).</summary>
        public bool Volumetric;
        // ---- the effects
        /// <summary>Particles of the effects times this (sparks, dust, smoke, rain and snow).</summary>
        public float Particles;
        /// <summary>Smoke clouds kept in the air at once, and how long one lingers (s).</summary>
        public int SmokeMost;
        public float SmokeLinger;
        /// <summary>Rain drops or snow flakes in the air round the camera at full fall.</summary>
        public int WeatherMost;
    }

    /// <summary>The quality steps, the player's choice of one (the prefs or a local default) and the battle camera's shadow reach. Pure: EditMode tests hold it.</summary>
    public static class QualityRules
    {
        /// <summary>
        /// The prefs keys (the hub's: Hacs.Prefs.PrefKeys, written by the Settings screen, Menu's DisplaySettings): the quality "auto" | "high" | "low" (the lane
        /// also takes "medium" and 0..2), dynamic resolution "on" | "off" (default on), motion blur "off" | "subtle" | "cinematic" (default subtle).
        /// </summary>
        public const string QualityKey = Hacs.Prefs.PrefKeys.Quality, MotionBlurKey = Hacs.Prefs.PrefKeys.MotionBlur, DynamicResolutionKey = Hacs.Prefs.PrefKeys.DynamicResolution;

        public static QualitySpec For(LookQuality q)
        {
            switch (q)
            {
                case LookQuality.Low: // the iPhone: the phone URP asset's own numbers, a short shadow reach in two cascades, SSAO at half size over the opaque picture (the phone renderer's), bloom at a quarter, no grain
                    return new QualitySpec
                    {
                        Quality = q, Msaa = 1, RenderScale = 0.8f, RenderScaleLeast = 0.6f,
                        Cascades = 2, ShadowResolution = 2048, ShadowReach = 30f, ShadowReachMost = 45f, SoftShadows = 1,
                        Ssao = true, BloomGain = 0.6f, BloomHighQuality = false, BloomQuarter = true, VignetteMost = 0.12f, GrainGain = 0f,
                        MotionBlur = false, Volumetric = false,
                        Particles = 0.4f, SmokeMost = 10, SmokeLinger = 7f, WeatherMost = 900,
                    };
                case LookQuality.Medium: // a laptop or a recent iPhone Pro: three cascades, SSAO, bloom at half
                    return new QualitySpec
                    {
                        Quality = q, Msaa = 2, RenderScale = 1f, RenderScaleLeast = 0.75f,
                        Cascades = 3, ShadowResolution = 2048, ShadowReach = 50f, ShadowReachMost = 80f, SoftShadows = 2,
                        Ssao = true, BloomGain = 0.7f, BloomHighQuality = false, BloomQuarter = false, VignetteMost = 0.16f, GrainGain = 0.5f,
                        MotionBlur = true, Volumetric = true,
                        Particles = 0.7f, SmokeMost = 24, SmokeLinger = 11f, WeatherMost = 2500,
                    };
                default: // the PC: four cascades of the 4096 map, SSAO, high quality bloom kept subtle
                    return new QualitySpec
                    {
                        Quality = LookQuality.High, Msaa = 4, RenderScale = 1f, RenderScaleLeast = 0.8f,
                        Cascades = 4, ShadowResolution = 4096, ShadowReach = 70f, ShadowReachMost = 320f, SoftShadows = 3,   // (live1: most 320 (was 120): from the wide views the trees round the field stood unshadowed)
                        Ssao = true, BloomGain = 0.75f, BloomHighQuality = true, BloomQuarter = false, VignetteMost = 0.2f, GrainGain = 0.6f,
                        MotionBlur = true, Volumetric = true,
                        Particles = 1f, SmokeMost = 48, SmokeLinger = 15f, WeatherMost = 6000,
                    };
            }
        }

        /// <summary>
        /// The cascade splits for the battle camera, as shares of the reach: the first cascade always holds the duel (about the first 4 m, the men's faces and
        /// hands crisp), the next the near ranks, the last the rest. Two cascades: one split; three: two; four: three.
        /// </summary>
        public static float[] Splits(int cascades, float reach)
        {
            reach = Math.Max(reach, 1f);
            float first = Clamp(4f / reach, 0.03f, 0.3f);
            switch (cascades)
            {
                case 2: return new[] { Clamp(10f / reach, 0.12f, 0.45f) };
                case 3: return new[] { Clamp(6f / reach, 0.06f, 0.3f), Clamp(20f / reach, 0.25f, 0.6f) };
                case 4: return new[] { first, Clamp(12f / reach, first + 0.04f, 0.4f), Clamp(32f / reach, 0.3f, 0.7f) };
                default: return new float[0];
            }
        }

        /// <summary>
        /// How far the sun's shadows reach for a camera <paramref name="cameraToFight"/> m from the fight's middle, the fight <paramref name="fightRadius"/> m across:
        /// at least the step's own, far enough to cover the far side of the fight seen from the camera (camera distance plus the fight's radius plus a margin),
        /// at most the step's most.
        /// </summary>
        public static float ShadowReach(QualitySpec q, float cameraToFight, float fightRadius)
        {
            float want = Math.Max(0f, cameraToFight) + Math.Max(0f, fightRadius) + 6f;
            return Clamp(want, q.ShadowReach, q.ShadowReachMost);
        }

        /// <summary>The player's choice: the prefs' quality (an int 0..2 or "low", "medium", "high"; else the tier's default: the iPhone's Low, a PC's High), and the two switches.</summary>
        public static QualityChoice Choose(Func<string, string> prefs, bool phone)
        {
            // (the Settings screen's defaults: quality auto (the tier's), dynamic resolution on, motion blur subtle)
            // (lane 6: the iPhone's "auto" is Phone Low, Low with the post cut to the grade: the Colosseum duel's 9 ms in place of 14.5 on the Mac's bench
            // leaves room for the phone's slower GPU)
            var c = new QualityChoice { Quality = phone ? LookQuality.Low : LookQuality.High, GradingOnly = phone, MotionBlur = true, DynamicResolution = true, FromPrefs = false };
            string q = prefs?.Invoke(QualityKey);
            if (Parse(q, out LookQuality parsed)) { c.Quality = parsed; c.FromPrefs = true; c.GradingOnly = IsPhoneLow(q); }
            string blur = prefs?.Invoke(MotionBlurKey);
            if (!string.IsNullOrEmpty(blur)) c.MotionBlur = !IsOff(blur);
            string dynamic = prefs?.Invoke(DynamicResolutionKey);
            if (!string.IsNullOrEmpty(dynamic)) c.DynamicResolution = !IsOff(dynamic);
            return c;
        }

        private static bool IsOff(string v)
        {
            string t = v.Trim().ToLowerInvariant();
            return t == "off" || t == "0" || t == "false" || t == "no";
        }

        public static bool Parse(string text, out LookQuality quality)
        {
            quality = LookQuality.High;
            if (string.IsNullOrEmpty(text)) return false;
            string t = text.Trim().ToLowerInvariant();
            switch (t)
            {
                case "0": case "low": case "phone": case "phonelow": case "phone-low": quality = LookQuality.Low; return true;
                case "1": case "medium": case "mid": quality = LookQuality.Medium; return true;
                case "2": case "high": case "pc": quality = LookQuality.High; return true;
                default: return false;
            }
        }

        /// <summary>The text asks for Phone Low (Low, post cut to the colour grade: <see cref="QualityChoice.GradingOnly"/>).</summary>
        public static bool IsPhoneLow(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string t = text.Trim().ToLowerInvariant();
            return t == "phonelow" || t == "phone-low";
        }

        private static float Clamp(float v, float least, float most) => v < least ? least : v > most ? most : v;
    }

    /// <summary>What the player chose (or the local default): the step, and whether motion blur and dynamic resolution are on.</summary>
    public struct QualityChoice
    {
        public LookQuality Quality;
        public bool MotionBlur, DynamicResolution;
        /// <summary>The quality came from the prefs (false: the lane's local default for the tier).</summary>
        public bool FromPrefs;
        /// <summary>
        /// "Phone Low" (lane 6): Low with the post cut to the colour grade (tonemapping and colour adjustments: no bloom, depth of field, motion blur,
        /// vignette, grain, lens effects) and no STP pass (a plain linear scale-up). Asked as "phonelow" (prefs or -lookQuality).
        /// </summary>
        public bool GradingOnly;
        /// <summary>A PC's "auto": the step is AutoQuality's, and the fights may take it down.</summary>
        public bool Auto;
    }

    /// <summary>
    /// Dynamic resolution (lane 5): the share of the screen drawn follows the frame's time, down when a frame runs over the budget and back up when there is room,
    /// a small step at a time and only after the time has stayed there a while, so it does not hunt. Pure: the frame times in, the scale out.
    /// </summary>
    public sealed class DynamicScale
    {
        public float Least, Most, Budget;
        /// <summary>Frames the time must stay over (or well under) the budget before the scale moves, and the step it moves by.</summary>
        public int Hold = 20;
        public float Step = 0.05f;
        public float Scale { get; private set; }
        private int _over, _under;
        private float _smooth;

        public DynamicScale(float least, float most, float budgetMs)
        {
            Least = least; Most = most; Budget = budgetMs; Scale = most; _smooth = budgetMs;
        }

        /// <summary>Take one frame's time (ms); returns the scale to draw the next at.</summary>
        public float Frame(float ms)
        {
            _smooth += (ms - _smooth) * 0.15f;
            if (_smooth > Budget * 1.05f) { _over++; _under = 0; }
            else if (_smooth < Budget * 0.8f) { _under++; _over = 0; }
            else { _over = 0; _under = 0; }
            if (_over >= Hold) { Scale = Math.Max(Least, Scale - Step); _over = 0; }
            if (_under >= Hold * 3) { Scale = Math.Min(Most, Scale + Step); _under = 0; }
            return Scale;
        }
    }
}
