using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>One new event of the world as the sidecar sends it for the page's pace and feel (live/feel.mjs feelRecord, the feel packet): a number absent is −1, a string absent "".</summary>
    [Serializable]
    public sealed class FeelEvent
    {
        public string kind = "", punch = "", target = "";
        public double time, hit, harm, windup, duration;
        public int attacker = -1, defender = -1, fighter = -1, other = -1;
        public bool big, point, plate, byPlayer;
        public float[] normal;
        /// <summary>Slice V2: where it met (JS axes; null for none), and the edge's and the point's energy that went in (J: cut + pierce).</summary>
        public float[] at;
        public double edge;
        /// <summary>The moment drama.js momentFor made of it: its kind ("" for none), the man, the body part (a Hacs.Sim.P index) and whether it plays in a crowd too.</summary>
        public FeelMoment moment = new FeelMoment();
    }

    [Serializable]
    public sealed class FeelMoment
    {
        public string kind = "";
        public int fighter, particle;
        public bool always;
    }

    /// <summary>A blow as the small views read it (live/look.mjs lookBlow): render.js showImpact's sweat, weaponview.js bloodyBlade's blood on the blade. JS axes.</summary>
    [Serializable]
    public sealed class LookBlow
    {
        public string kind = "", target = "";
        public double time, impulse, speed, edge;
        public int attacker = -1, defender = -1;
        public float[] point, normal;
        public bool blade;
    }

    /// <summary>A man to be executed (executemark.js): the share of his moment left and the point on his face (JS axes).</summary>
    [Serializable]
    public sealed class LookExecute { public int id; public double left; public float[] at; }

    /// <summary>The man played as his views read him (live/look.mjs lookPlayer): the overdraft's fade and bar, his afflictions, the men whose stroke at him cannot be deflected, the men to be executed.</summary>
    [Serializable]
    public sealed class LookMe
    {
        public double fade, fill = 1, debt, sick, heave, chill, cap;
        /// <summary>Nobody is played.</summary>
        public bool none;
        public int[] peril;
        public LookExecute[] execute;
    }

    [Serializable]
    public sealed class LookPacket { public LookBlow[] blows = Array.Empty<LookBlow>(); public bool has; public LookMe me = new LookMe(); }

    /// <summary>The loose packet (LivePackets.Loose): each weapon standing in a wound, its kind and its grip, +y and +z in the JS axes.</summary>
    [Serializable]
    public sealed class LoosePacket { public LooseRow[] w = Array.Empty<LooseRow>(); public ArrowRow[] a = Array.Empty<ArrowRow>(); public BowRow[] b = Array.Empty<BowRow>(); public ShieldRow[] s = Array.Empty<ShieldRow>(); }

    /// <summary>An arrow in the air or spent: where it is (o), the way it flew (v), whether it has landed (l), its length (n); the JS axes.</summary>
    [Serializable]
    public sealed class ArrowRow { public float[] o, v; public int l; public float n; }

    /// <summary>A bow being drawn: the fighter (f), the draw 0..1 (d), the string hand (h, JS axes), the bow's handle (hd) and length (ln).</summary>
    [Serializable]
    public sealed class BowRow { public int f; public float d; public float[] h; public float hd, ln; }

    [Serializable]
    public sealed class ShieldRow { public string k; public int f; public float[] o, y, z; }

    [Serializable]
    public sealed class LooseRow { public string k; public int d; public float[] o, y, z; }

    [Serializable]
    public sealed class FeelPacket { public FeelEvent[] events = Array.Empty<FeelEvent>(); }

    /// <summary>
    /// The page's pace, as the page keeps it (slice LS3): <c>fightPace = timeScale(drama) × hitFeel.pace × artDrama.pace</c> (src/main.js:423), exact ports of
    /// drama.js (the moments' slow motion: DRAMA, startMoment, timeScale), hitfeel.js (createHitFeel: hear, pace, frame) and artdrama.js (createArtDrama:
    /// hear, pace), kept on the player's clock in seconds (the clock the page's realSeconds is). The events come as <see cref="FeelEvent"/>s from the sidecar,
    /// each heard once. The hit feel and the art drama are for the man played only (main.js consumeEvents: feltBy); watching, the moments alone set the pace.
    /// Pacing changes only the seconds handed to the sim (the tick's speed), never the step: a seed's fight is the same at any pace.
    /// </summary>
    public sealed class LiveFeel
    {
        // ---- drama.js DRAMA
        public struct Spec
        {
            public double Slowest, Seconds, Hold, Shake, PushIn, Flash;
            public Spec(double slowest, double seconds, double hold, double shake, double pushIn, double flash) { Slowest = slowest; Seconds = seconds; Hold = hold; Shake = shake; PushIn = pushIn; Flash = flash; }
        }

        public static readonly Dictionary<string, Spec> Drama = new Dictionary<string, Spec>
        {
            ["knockout"] = new Spec(0.15, 2.8, 0.55, 0.09, 0.62, 0.3),
            ["knockdown"] = new Spec(0.4, 1.4, 0.4, 0.045, 0.85, 0.15),
            ["broken"] = new Spec(0.5, 0.9, 0.3, 0.03, 1, 0),
            ["severed"] = new Spec(0.12, 3.2, 0.6, 0.08, 0.6, 0.25),
            ["killed"] = new Spec(0.15, 2.8, 0.55, 0.06, 0.62, 0.2),
            ["bledOut"] = new Spec(0.4, 1.6, 0.4, 0, 0.8, 0),
            ["disarmed"] = new Spec(0.6, 0.8, 0.3, 0.02, 1, 0),
            ["staggered"] = new Spec(0.55, 0.9, 0.3, 0.04, 0.85, 0),
            ["panic"] = new Spec(1, 0.6, 0.2, 0, 0.95, 0),
            ["rally"] = new Spec(1, 0.6, 0.2, 0, 0.95, 0),
            ["held"] = new Spec(1, 1.2, 0.2, 0, 0.85, 0),
            ["pinned"] = new Spec(0.5, 1.6, 0.4, 0, 0.75, 0),
            ["rise"] = new Spec(0.75, 2.6, 0.6, 0.035, 0.8, 0),
            ["deflect"] = new Spec(1, 0.5, 0.3, 0.02, 0.93, 0),
            ["bigDeflect"] = new Spec(1, 0.9, 0.4, 0.05, 0.82, 0),
            ["execution"] = new Spec(1, 1.4, 0.6, 0.01, 0.55, 0),
            ["executionThrust"] = new Spec(0.2, 1.2, 0.7, 0, 0.5, 0),
            ["executionBlow"] = new Spec(0.06, 1.1, 0.35, 0.09, 0.5, 0),
        };
        public const double EaseIn = 0.18, FlashSeconds = 0.6;

        /// <summary>A moment playing: its kind, the man and body part it centres on, when it began (the player's clock).</summary>
        public sealed class Moment { public string Kind; public int Fighter, Particle; public double Start; }

        public Moment Active { get; private set; }
        /// <summary>The flash (drama.flash): when it began and how strong; Strength 0 for none.</summary>
        public double FlashStart, FlashStrength;

        /// <summary>drama.js startMoment: a bigger moment already playing is not cut short by a smaller; of two as slow, the one nearer the camera closes in.</summary>
        public void StartMoment(FeelMoment moment, double now)
        {
            if (!Drama.TryGetValue(moment.kind, out Spec spec)) return;
            if (Active != null && Drama.TryGetValue(Active.Kind, out Spec playing) && now < Active.Start + playing.Seconds && (playing.Slowest < spec.Slowest || (playing.Slowest == spec.Slowest && playing.PushIn <= spec.PushIn))) return;
            Active = new Moment { Kind = moment.kind, Fighter = moment.fighter, Particle = moment.particle, Start = now };
            if (spec.Flash > 0) { FlashStart = now; FlashStrength = spec.Flash; }
        }

        private static double Smooth(double t) => t * t * (3 - 2 * t);

        /// <summary>drama.js timeScale: simulated seconds per real second now: slow, held, then easing back to normal.</summary>
        public double TimeScale(double now)
        {
            if (Active == null) return 1;
            Spec spec = Drama[Active.Kind];
            double u = (now - Active.Start) / spec.Seconds;
            if (u >= 1) { Active = null; return 1; }
            double into = Math.Min(1, (now - Active.Start) / EaseIn);
            if (u < spec.Hold) return 1 + (spec.Slowest - 1) * Smooth(into);
            double ease = (u - spec.Hold) / (1 - spec.Hold);
            return spec.Slowest + (1 - spec.Slowest) * Smooth(ease);
        }

        /// <summary>drama.js momentPlaying: a moment is still playing out (the result waits for it).</summary>
        public bool MomentPlaying(double now) => Active != null && now < Active.Start + Drama[Active.Kind].Seconds;

        // ---- drama.js dramaLens, pushEnvelope: the camera's push-in and shake
        public const double PushRise = 0.3, PushFall = 0.5, PushPeak = 0.69, LookShare = 0.65, LensRate = 9, FocusRate = 7, ShakeHz = 23;

        public static double PushEnvelope(double u)
        {
            if (!(u > 0) || u >= 1) return 0;
            return PushPeak * Smooth(Clamp(u / PushRise)) * Smooth(Clamp((1 - u) / PushFall));
        }

        /// <summary>The push-in's state (drama.lens): its amount (0..1 of the moment's push) and spring, the point it closes in on and its velocity.</summary>
        public double LensAmount, LensSpeed, LensDepth, LensAt;
        public bool LensStarted;
        public readonly double[] LensFocus = new double[3], LensVelocity = new double[3];
        public bool HasFocus;

        /// <summary>
        /// drama.js dramaCamera's numbers at <paramref name="now"/>: the lens' amount and focus are sprung (a moment that begins, ends or takes over moves the camera with no step),
        /// <paramref name="where"/> says where a man's body part is ([x, y, z], in the axes the caller wants the focus in). Returns false when there is no push (amount 0). Otherwise
        /// the camera is moved <paramref name="depth"/> � amount of the way to the focus, looks <see cref="LookShare"/> � amount of the way from its own look point to it, and
        /// shakes by <paramref name="shake"/> (metres, x y z of the JS).
        /// </summary>
        public bool Lens(double now, Func<int, int, double[]> where, out double amount, out double depth, out double[] focus, out double[] shake)
        {
            Spec spec = default;
            bool has = Active != null && Drama.TryGetValue(Active.Kind, out spec);
            double u = has ? Math.Min(1, (now - Active.Start) / spec.Seconds) : 1;
            double[] at = has && u < 1 ? where(Active.Fighter, Active.Particle) : null;
            double want = at != null ? PushEnvelope(u) : 0;
            double dt = Math.Max(0, Math.Min(0.1, now - (LensStarted ? LensAt : now)));
            LensStarted = true;
            LensAt = now;
            if (at != null)
            {
                if (!HasFocus || LensAmount < 1e-3) { Array.Copy(at, LensFocus, 3); Array.Clear(LensVelocity, 0, 3); HasFocus = true; }
                else for (int a = 0; a < 3; a++) (LensFocus[a], LensVelocity[a]) = FollowCam.Spring(LensFocus[a], LensVelocity[a], at[a], FocusRate, dt);
            }
            (LensAmount, LensSpeed) = FollowCam.Spring(LensAmount, LensSpeed, want, LensRate, dt);
            if (at == null && LensAmount < 1e-4) { LensAmount = 0; LensSpeed = 0; }
            amount = LensAmount;
            depth = has ? 1 - spec.PushIn : LensDepth;
            if (has) LensDepth = depth;
            focus = LensFocus;
            shake = new double[3];
            if (!(LensAmount > 0) || !HasFocus) return false;
            if (has && u < 1)
            {
                double t = (now - Active.Start) * ShakeHz;
                double s = spec.Shake * Math.Exp(-u * 5);
                shake[0] = Math.Sin(t * 1.3) * s;
                shake[1] = Math.Sin(t * 1.7 + 1) * s * 0.7;
                shake[2] = Math.Cos(t * 1.1 + 2) * s;
            }
            return true;
        }

        // ---- hitfeel.js

        /// <summary>
        /// The player's hit-feel settings (hitfeel.js createHitFeel's `settings`, the Settings screen's Hit feel rows: Hacs.Prefs.HitFeelSettings). Read as they are now,
        /// each effect scaled by its level (its intensity when on, else 0; hitfeel.js `level`); the defaults (every effect on at 1) until the fight hands the kept ones in.
        /// </summary>
        public Hacs.Prefs.HitFeelSettings Settings = new Hacs.Prefs.HitFeelSettings();

        private double Level(string name) => Settings == null ? 1 : Settings.Level(name);

        public enum Beat { Hit, Block, Deflect, BigDeflect, Execution, Flinch }
        public enum Way { Landed, Taken, Blocked, Guarded, Deflected, Turned, Executed, Flinched }

        private static readonly double[] Share = { 1, 0.55, 0.3, 0.45, 1, 0.6, 1, 1 };
        private sealed class Stop
        {
            public double From, Slowest, Light, Heavy, Ease, DilateTo, DilateSeconds;
            public bool Dilate;
        }
        // HITFEEL.hitStop and HITFEEL.beats[].stop
        private static readonly Stop HitStop = new Stop { From = 0.35, Slowest = 0.08, Light = 0.03, Heavy = 0.09, Ease = 0.04, Dilate = true, DilateTo = 0.7, DilateSeconds = 0.18 };
        private static readonly Dictionary<Beat, Stop> BeatStop = new Dictionary<Beat, Stop>
        {
            [Beat.Block] = new Stop { From = 0.3, Slowest = 0.25, Light = 0.02, Heavy = 0.05, Ease = 0.03 },
            [Beat.Deflect] = new Stop { From = 0, Slowest = 0.03, Light = 0.06, Heavy = 0.1, Ease = 0.05, Dilate = true, DilateTo = 0.6, DilateSeconds = 0.25 },
            [Beat.BigDeflect] = new Stop { From = 0, Slowest = 0.02, Light = 0.13, Heavy = 0.13, Ease = 0.08 },
            [Beat.Execution] = new Stop { From = 0, Slowest = 0.02, Light = 0.16, Heavy = 0.16, Ease = 0.1 },
            [Beat.Flinch] = new Stop { From = 2, Slowest = 1, Light = 0, Heavy = 0, Ease = 0 },
        };
        private static double Floor(Beat b) => b == Beat.Deflect ? 0.55 : b == Beat.BigDeflect || b == Beat.Execution ? 1 : b == Beat.Flinch ? 0.25 : 0;
        // the longest any effect of a pulse lasts: forget() drops a pulse older than this (hitfeel.js `longest`)
        private static readonly double Longest = ComputeLongest();
        private static double ComputeLongest()
        {
            double m = Math.Max(Math.Max(0.3, 0.4), Math.Max(Math.Max(0.9, 0.28), 0.5));
            foreach (var screen in new[] { 0.7, 0.7, 1.1 }) m = Math.Max(m, screen);
            foreach (Stop s in BeatStop.Values) m = Math.Max(m, s.Heavy * 2 + s.Ease + (s.Dilate ? s.DilateSeconds : 0));
            return Math.Max(m, HitStop.Heavy * 2 + HitStop.Ease + HitStop.DilateSeconds);
        }

        private sealed class Pulse { public double Start, Strength, Harm, Screen, ScreenSeconds; public Beat Beat; public Way Way; public bool Held; }
        private readonly List<Pulse> _pulses = new List<Pulse>();
        private double _framingStart = double.NaN, _framingBlow = double.NaN;
        private bool Framing => !double.IsNaN(_framingStart);

        private static bool Beats(FeelEvent e, int p, out Beat beat, out Way way)
        {
            beat = Beat.Hit; way = Way.Landed;
            switch (e.kind)
            {
                case "landed":
                    if (e.attacker == p) { way = Way.Landed; return true; }
                    if (e.defender == p) { way = Way.Taken; return true; }
                    return false;
                case "blocked":
                    beat = Beat.Block;
                    if (e.attacker == p) { way = Way.Blocked; return true; }
                    if (e.defender == p) { way = Way.Guarded; return true; }
                    return false;
                case "parry":
                    beat = Beat.Block;
                    if (e.attacker == p) { way = Way.Blocked; return true; }
                    if (e.fighter == p) { way = Way.Guarded; return true; }
                    return false;
                case "deflect":
                    beat = e.big ? Beat.BigDeflect : Beat.Deflect;
                    if (e.fighter == p) { way = Way.Deflected; return true; }
                    if (e.attacker == p) { way = Way.Turned; return true; }
                    return false;
                case "executionBlow":
                    if (e.attacker == p) { beat = Beat.Execution; way = Way.Executed; return true; }
                    return false;
                case "nearMiss":
                    if (e.fighter == p) { beat = Beat.Flinch; way = Way.Flinched; return true; }
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>hitfeel.js hear, for the pace (the camera's and the screen's feel are the viewer's own, ImpactPlan): the blow he lands, takes or has stopped.</summary>
        private void HitHear(FeelEvent e, int p, double now)
        {
            if (e.kind == "execution") { if (e.attacker == p) { _framingStart = now; _framingBlow = double.NaN; } return; }
            if (!Beats(e, p, out Beat beat, out Way way)) return;
            double strength = Math.Max(Floor(beat), e.hit) * Share[(int)way];
            if (strength <= 0) return;
            if (beat == Beat.Execution && Framing) _framingBlow = now;
            bool held = !(beat == Beat.Hit && way == Way.Landed && Framing && double.IsNaN(_framingBlow));
            // (hitfeel.js hear: the colour drained from the edges, a beat's own share or a landed blow's past screen.from; the harm of a blow he takes dims the screen)
            double drained = beat == Beat.BigDeflect ? 0.7 : beat == Beat.Execution ? 1 : beat == Beat.Hit && way == Way.Landed && strength >= 0.9 ? 0.6 * Clamp((strength - 0.9) / (1 - 0.9) + 0.5) : 0;
            double drainedSeconds = beat == Beat.BigDeflect ? 0.7 : beat == Beat.Execution ? 1.1 : 0.5;
            _pulses.Add(new Pulse { Start = now, Strength = strength, Beat = beat, Way = way, Held = held, Harm = way == Way.Taken ? e.harm : 0, Screen = drained, ScreenSeconds = drainedSeconds });
            while (_pulses.Count > 8) _pulses.RemoveAt(0);
            // (hitfeel.js hear: the mist is off the struck place: a blow he lands or takes, not one stopped on a guard)
            double puff = Level("puff");
            if (puff > 0 && beat == Beat.Hit && e.at != null && e.at.Length >= 3)
                Puffs.Enqueue(new Puff { Point = e.at, Normal = NormalOf(e), Size = 0.26 * (0.4 + 0.6 * strength), Opacity = Math.Min(0.6, 0.45 * strength * puff), Seconds = 0.35 });
        }

        private static double Clamp(double v, double lo = 0, double hi = 1) => Math.Max(lo, Math.Min(hi, v));

        private void Forget(double now)
        {
            while (_pulses.Count > 0 && now - _pulses[0].Start > Longest) _pulses.RemoveAt(0);
        }

        /// <summary>hitfeel.js pace: the share of the fight's pace now: 1, or less in a hit-stop and the little slowing after it.</summary>
        public double HitPace(double now)
        {
            double amount = Level("hitStop");
            if (amount <= 0) return 1;
            Forget(now);
            double share = 1;
            foreach (Pulse pulse in _pulses)
            {
                Stop spec = !pulse.Held ? null : pulse.Beat == Beat.Hit ? (pulse.Way == Way.Landed ? HitStop : null) : BeatStop[pulse.Beat];
                if (spec == null || pulse.Strength < spec.From) continue;
                double over = spec.From < 1 ? (pulse.Strength - spec.From) / (1 - spec.From) : 1;
                double hold = (spec.Light + (spec.Heavy - spec.Light) * over) * amount;
                double age = now - pulse.Start;
                if (age < 0) continue;
                if (age < hold) { share = Math.Min(share, spec.Slowest); continue; }
                double after = age - hold;
                double slowed = spec.Dilate ? 1 - (1 - spec.DilateTo) * over * Math.Min(1, amount) * (1 - Clamp(after / spec.DilateSeconds)) : 1;
                // (ease 0: the JS divides by 0 to Infinity or NaN; Clamp(NaN) is NaN, whose Math.min/max stay NaN: a beat with no ease holds no pace)
                double eased = spec.Ease > 0 ? Clamp(after / spec.Ease) : (after > 0 ? 1 : 0);
                share = Math.Min(share, spec.Slowest + (slowed - spec.Slowest) * eased);
            }
            return share;
        }

        /// <summary>hitfeel.js frame: the execution's framing, let go as it ends (the page calls it every frame; it clears the framing, which the hold reads). Degrees of narrowing.</summary>
        public double Frame(double now)
        {
            double amount = Level("frame");
            if (!Framing) return 0;
            double smooth(double x) => Smooth(Clamp(x));
            double into = smooth((now - _framingStart) / 0.5);
            double from = !double.IsNaN(_framingBlow) ? _framingBlow + 0.35 : _framingStart + 4.5;
            double outShare = 1 - smooth((now - from) / 0.9);
            if (now - from >= 0.9) { _framingStart = double.NaN; _framingBlow = double.NaN; return 0; }
            double punched = !double.IsNaN(_framingBlow) && now >= _framingBlow ? 3 * Math.Pow(1 - Clamp((now - _framingBlow) / 0.25), 2) : 0;
            return amount * (5 * into * outShare + punched);
        }

        // ---- hitfeel.js vignette, dim, screen: the screen's own feel of a blow, with a man played (slice V1)

        /// <summary>hitfeel.js vignette: how dark the edges are now (0..1): a blow on a body's.</summary>
        public double Vignette(double now)
        {
            double amount = Level("vignette");
            if (amount <= 0) return 0;
            double most = 0;
            for (int i = 0; i < _pulses.Count; i++)
            {
                Pulse pulse = _pulses[i];
                if (pulse.Strength < 0.4 || (pulse.Beat != Beat.Hit && pulse.Beat != Beat.Execution && pulse.Way != Way.Blocked)) continue;
                double left = 1 - (now - pulse.Start) / 0.4;
                if (left > 0) most = Math.Max(most, 0.5 * amount * ((pulse.Strength - 0.4) / (1 - 0.4)) * left * left);
            }
            return Clamp(most);
        }

        /// <summary>hitfeel.js dim: how dim the whole screen is now (0..1): by the harm of the blows he took.</summary>
        public double Dim(double now)
        {
            double amount = Level("dim");
            if (amount <= 0) return 0;
            double most = 0;
            for (int i = 0; i < _pulses.Count; i++)
            {
                Pulse pulse = _pulses[i];
                if (pulse.Harm < 0.05) continue;
                double left = 1 - (now - pulse.Start) / 0.9;
                if (left > 0) most = Math.Max(most, 0.4 * amount * Clamp((pulse.Harm - 0.05) / (0.8 - 0.05)) * left * left);
            }
            return Clamp(most);
        }

        /// <summary>hitfeel.js screen: how far the colour is drained from the screen's edges now (0..1): the biggest moments only.</summary>
        public double Screen(double now)
        {
            double amount = Level("screen");
            if (amount <= 0) return 0;
            double most = 0;
            for (int i = 0; i < _pulses.Count; i++)
            {
                Pulse pulse = _pulses[i];
                if (!(pulse.Screen > 0)) continue;
                double age = now - pulse.Start;
                if (age < 0 || age > pulse.ScreenSeconds) continue;
                double left = 1 - age / pulse.ScreenSeconds;
                most = Math.Max(most, pulse.Screen * amount * Math.Min(1, age / 0.04) * left * left * (3 - 2 * left));
            }
            return Clamp(most);
        }

        /// <summary>drama.js drawFlash: the white over the screen now (0..1): the moment's flash, gone in FlashSeconds.</summary>
        public double Flash(double now)
        {
            if (FlashStrength <= 0) return 0;
            double left = Math.Max(0, 1 - (now - FlashStart) / FlashSeconds);
            if (left == 0) FlashStrength = 0;
            return FlashStrength * left * left;
        }

        /// <summary>When the man played last deflected (the player's clock); NaN for never.</summary>
        public double DeflectStart = double.NaN;

        /// <summary>The deflect's cue now (0..1; fightui.css dc-fade: 0.55 s, 1 to 0.9 at 35%, then to nothing, each stretch eased out).</summary>
        public double DeflectCue(double now)
        {
            if (double.IsNaN(DeflectStart)) return 0;
            double u = (now - DeflectStart) / 0.55;
            if (u < 0 || u >= 1) return 0;
            double EaseOut(double x) => 1 - (1 - x) * (1 - x);
            return u < 0.35 ? 1 - 0.1 * EaseOut(u / 0.35) : 0.9 * (1 - EaseOut((u - 0.35) / 0.65));
        }

        // ---- drama.js ICONS, addIcon: the word that pops over the body part of a moment, in a duel and in a crowd, watched or played (slice V1)
        public const double IconSeconds = 2.2;
        public const int IconsShown = 3, IconStep = 26;
        /// <summary>drama.js ICONS: the word and its tone ("ko", "down", "bone", "gear") by the moment's kind.</summary>
        public static readonly Dictionary<string, (string label, string tone)> Icons = new Dictionary<string, (string, string)>
        {
            ["knockout"] = ("KO", "ko"), ["knockdown"] = ("DOWN", "down"), ["broken"] = ("BROKEN", "bone"), ["accessory"] = ("KNOCKED OFF", "gear"),
            ["severed"] = ("SEVERED", "ko"), ["killed"] = ("KILLED", "ko"), ["bledOut"] = ("BLED OUT", "ko"), ["disarmed"] = ("DISARMED", "gear"),
            ["staggered"] = ("STAGGERED", "down"), ["panic"] = ("PANIC", "down"), ["rally"] = ("FIGHTS ON", "gear"), ["rage"] = ("RAGE", "gear"),
            ["held"] = ("HOLD", "down"), ["pinned"] = ("HELD DOWN", "ko"),
        };
        public sealed class Icon { public string Kind; public int Fighter, Particle, Rank; public double Start; }
        /// <summary>The icons up (oldest first); <see cref="IconsNow"/> drops the faded and ranks each man's (the newest 0).</summary>
        public readonly List<Icon> IconList = new List<Icon>();
        private readonly Dictionary<int, int> _above = new Dictionary<int, int>();

        /// <summary>drama.js updateIcons' bookkeeping: the faded forgotten, each man's ranked from his newest.</summary>
        public List<Icon> IconsNow(double now)
        {
            for (int i = IconList.Count - 1; i >= 0; i--) if ((now - IconList[i].Start) / IconSeconds >= 1) IconList.RemoveAt(i);
            _above.Clear();
            for (int i = IconList.Count - 1; i >= 0; i--)
            {
                Icon icon = IconList[i];
                _above.TryGetValue(icon.Fighter, out int rank);
                icon.Rank = rank;
                _above[icon.Fighter] = rank + 1;
            }
            return IconList;
        }

        /// <summary>drama.js updateIcons: an icon's opacity at its age (a share of IconSeconds) and its scale.</summary>
        public static double IconOpacity(double age, int rank) => rank >= IconsShown ? 0 : age < 0.1 ? age / 0.1 : 1 - Math.Max(0, (age - 0.6) / 0.4);
        public static double IconScale(double age) => 0.7 + 0.3 * Math.Min(1, age * 8);

        // ---- artdrama.js
        private sealed class Art { public int Fighter; public string Name; public double Time, Start, Windup, Duration; public bool Contact; }
        private Art _art;
        private bool _hasImpact;
        private double _impactStart, _impactStrength;

        // ---- what hear() asks of the views at once (slice V2): hitfeel.js hear's puff, artdrama.js hear's gleam and burst
        /// <summary>The mist off a struck place (hitfeel.js HITFEEL.puff): where and the way out of him (JS axes), its size (m), opacity and life (real s).</summary>
        public struct Puff { public float[] Point, Normal; public double Size, Opacity, Seconds; }
        /// <summary>The art's start (its gleam on the steel: ARTDRAMA.gleam) or its contact (ARTDRAMA.burst: sparks off steel, blood off an edge that bit, dust off a man).</summary>
        public struct ArtFelt { public bool Start; public int Fighter; public string Art; public double GleamSize, GleamSeconds, Strength, BloodSpeed, DustSize; public float[] Point, Normal; public int Sparks, Blood, Dust; }
        public readonly Queue<Puff> Puffs = new Queue<Puff>();
        public readonly Queue<ArtFelt> ArtFelts = new Queue<ArtFelt>();
        private static readonly float[] Up = { 0f, 1f, 0f };
        private static float[] NormalOf(FeelEvent e) => e.normal != null && e.normal.Length >= 3 ? e.normal : Up;

        private void ArtHear(FeelEvent e, int p, double now)
        {
            if (e.kind == "art" && e.attacker == p)
            {
                _art = new Art { Fighter = e.attacker, Name = e.punch, Time = e.time, Start = now, Windup = e.windup, Duration = e.duration };
                _hasImpact = false;
                ArtFelts.Enqueue(new ArtFelt { Start = true, Fighter = e.attacker, Art = e.punch, GleamSize = 0.42, GleamSeconds = 0.38 });
                return;
            }
            if (_art == null || _art.Contact) return;
            if (e.time - _art.Time > _art.Duration + 0.1) return;
            bool ours = ((e.kind == "landed" || e.kind == "blocked") && e.attacker == p && e.punch == _art.Name)
                || (e.kind == "bladeBlock" && e.defender == p && e.punch == _art.Name)
                || (e.kind == "clash" && (e.fighter == p || e.other == p) && e.time >= _art.Time + _art.Windup);
            if (!ours || !e.point) return;
            _art.Contact = true;
            _hasImpact = true;
            _impactStart = now;
            _impactStrength = Math.Max(0.2, e.hit);
            if (e.at != null && e.at.Length >= 3)
            {
                // (artdrama.js hear: steel on steel is a blade or a guard met, a clash, plate that turned it; else blood off an edge that bit and dust)
                bool metal = e.kind != "landed" || e.target == "shield" || e.plate;
                double s = _impactStrength;
                ArtFelts.Enqueue(new ArtFelt
                {
                    Point = e.at, Normal = NormalOf(e), Strength = s, Sparks = metal ? (int)Math.Floor(14 + 34 * s + 0.5) : 0,
                    Blood = !metal && e.edge >= 1 ? (int)Math.Floor(8 + 26 * s + 0.5) : 0, BloodSpeed = 1.8 + 2.2 * s,
                    Dust = !metal ? (int)Math.Floor(2 + 4 * s + 0.5) : 0, DustSize = 0.32 * (0.6 + 0.4 * s),
                });
            }
        }

        /// <summary>artdrama.js pace: slowed through the art's wind-up, held at its contact.</summary>
        // (artdrama.js envelope, push, roll, shake, flash, caption: the camera's and the screen's share of the player's art, slice V1)
        /// <summary>artdrama.js envelope: the push's and the roll's rise, hold and fall (0..1).</summary>
        public double ArtEnvelope(double now)
        {
            if (_art == null) return 0;
            double age = now - _art.Start;
            if (age < 0) return 0;
            if (age < 0.22) return Smooth(age / 0.22);
            if (age < 0.22 + 0.85) return 1;
            double o = (age - 0.22 - 0.85) / 0.6;
            return o >= 1 ? 0 : 1 - Smooth(o);
        }

        /// <summary>artdrama.js push: the share of the camera's line to what it looks at to move along it now.</summary>
        public double ArtPush(double now)
        {
            double share = 0.14 * ArtEnvelope(now);
            if (_hasImpact)
            {
                double age = now - _impactStart;
                if (age >= 0 && age < 0.25) share += 0.05 * _impactStrength * (1 - age / 0.25) * (1 - age / 0.25);
            }
            return share;
        }

        /// <summary>artdrama.js roll: the camera's tilt now (rad).</summary>
        public double ArtRoll(double now) => 2.2 * Math.PI / 180 * ArtEnvelope(now);

        /// <summary>artdrama.js shake: [x, y, z] m in the page's axes.</summary>
        public void ArtShake(double now, double[] o)
        {
            o[0] = 0; o[1] = 0; o[2] = 0;
            if (!_hasImpact) return;
            double age = now - _impactStart;
            if (age < 0 || age > 0.5) return;
            double metres = 0.06 * (0.35 + (1 - 0.35) * _impactStrength) * Math.Exp(-age / 0.09);
            double a = 2 * Math.PI * 17 * age, b = 2 * Math.PI * 23 * age, c = 2 * Math.PI * 31 * age;
            o[0] = metres * (Math.Sin(a) * 0.6 + Math.Sin(c + 1.3) * 0.4);
            o[1] = metres * (Math.Sin(b + 0.7) * 0.7 + Math.Sin(a + 2.1) * 0.3);
            o[2] = metres * (Math.Sin(c) * 0.5 + Math.Sin(b + 2.9) * 0.5);
        }

        /// <summary>artdrama.js flash: the glare over the screen now (0..1).</summary>
        public double ArtFlash(double now)
        {
            if (!_hasImpact) return 0;
            double left = 1 - (now - _impactStart) / 0.18;
            return left > 0 && left <= 1 ? 0.22 * _impactStrength * left * left : 0;
        }

        /// <summary>artdrama.js caption: the art's name (the move's key; the HUD has its title) and opacity now, or null once gone.</summary>
        public string ArtCaption(double now, out double opacity)
        {
            opacity = 0;
            if (_art == null) return null;
            double t = (now - _art.Start) / 1.8;
            if (t < 0 || t >= 1) return null;
            opacity = Math.Min(1, Math.Min(t / 0.12, (1 - t) / 0.35));
            return _art.Name;
        }

        public double ArtPace(double now)
        {
            double share = 1;
            if (_art != null)
            {
                double hold = Math.Min(0.7, _art.Windup / 0.38);
                double age = now - _art.Start;
                double slow = 0;
                if (age >= 0 && age < hold) slow = Smooth(Clamp(age / 0.06));
                else if (age >= hold) slow = 1 - Smooth(Clamp((age - hold) / 0.1));
                if (_art.Contact) slow = 0;
                share = Math.Min(share, 1 - (1 - 0.38) * slow);
            }
            if (_hasImpact)
            {
                double hold = 0.05 + (0.14 - 0.05) * _impactStrength;
                double age = now - _impactStart;
                if (age >= 0)
                {
                    double eased = age < hold ? 0 : Clamp((age - hold) / 0.1);
                    share = Math.Min(share, 1 - (1 - 0.06) * (1 - eased));
                }
            }
            return share;
        }

        // ---- the page's frame

        /// <summary>Hear one event at <paramref name="now"/> (the player's clock): the moment starts (a duel: any; a crowd: only those that always play), and with a man played the hit feel and the art drama hear it.</summary>
        /// <summary>(mac/phone-controls) Each event as it is heard: the touch controls' word of a blow and how it went (fightui/kit.js), and the marker's wake.</summary>
        public event Action<FeelEvent> Heard;

        public void Hear(FeelEvent e, int player, int fighters, double now)
        {
            Heard?.Invoke(e);
            if (!string.IsNullOrEmpty(e.moment.kind) && (fighters <= 2 || e.moment.always)) StartMoment(e.moment, now);
            // (main.js consumeEvents: the icon is added for every moment, whether or not it plays)
            if (!string.IsNullOrEmpty(e.moment.kind) && Icons.ContainsKey(e.moment.kind)) IconList.Add(new Icon { Kind = e.moment.kind, Fighter = e.moment.fighter, Particle = e.moment.particle, Start = now });
            if (player >= 0) { HitHear(e, player, now); ArtHear(e, player, now); }
            // (main.js consumeEvents: the deflect's cue, for the man played who made it)
            if (player >= 0 && e.kind == "deflect" && e.fighter == player) DeflectStart = now;
        }

        /// <summary>main.js fightPace: the frame's share of real time handed to the sim (paceNow × hitFeel.pace × artDrama.pace).</summary>
        public double Pace(double now) => TimeScale(now) * HitPace(now) * ArtPace(now);

        public void Reset()
        {
            Active = null; IconList.Clear(); DeflectStart = double.NaN; FlashStrength = 0; LensAmount = 0; LensSpeed = 0; LensStarted = false; HasFocus = false; _pulses.Clear(); _framingStart = double.NaN; _framingBlow = double.NaN; _art = null; _hasImpact = false;
            Puffs.Clear(); ArtFelts.Clear();
        }
    }
}
