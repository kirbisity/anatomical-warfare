using System;
using System.Collections.Generic;
using UnityEngine;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// What a fight throws off and when (slice FX-A), worked out from the record and the page's own rules, and nothing else (PARITY D30: the faithful part). Pure: no scene,
    /// no randomness; <see cref="ImpactFx"/> draws what it says, and how it looks is free.
    ///   Bursts  src/combatfx.js contact: a clash, a deflect or a glance with a point throws sparks if steel met steel (how many, how fast, how bright, which way: the rules'
    ///           numbers), a flash and a light; steel on wood or lacquer throws chips instead (free: the page draws none).
    ///   Pulses  src/hitfeel.js beatOf and hear: a landed blow, a block, a deflect, each with its strength and the way it went in; the camera's jolt and narrowing read them.
    ///   Grounds src/grounddust.js updateGroundDust run over the record's frames: where a part came down or dragged, how hard, how many puffs.
    /// </summary>
    public sealed class ImpactPlan
    {
        public enum BurstKind { Clash, Deflect, Chips }

        /// <summary>One meeting's sparks (or chips): the event it is of, its fight second, where, and the numbers the page's rule gives.</summary>
        public struct Burst
        {
            public int Event, A, B;
            public float Seconds;
            public Vector3 Point;
            public BurstKind Kind;
            public bool Lit;
            public float Strength;
            /// <summary>The way the blade scraped (a unit vector; zero: all round) and the share of the motion that was across.</summary>
            public Vector3 Way;
            public float Across;
            /// <summary>Sparks in all, of them thrown the way (the rest all round), the most speed (m/s), the flash's size (m), the light's peak.</summary>
            public int Count, Thrown;
            public float SpeedMost, FlashSize, LightPeak;
        }

        /// <summary>One felt blow: when, how strongly, which beat, the way it went in (a unit vector, into the struck).</summary>
        public struct Pulse
        {
            public int Event;
            public float Seconds, Strength;
            public ImpactRules.Beat Beat;
            public Vector3 Into;
            /// <summary>Live (slice LS3): when the picture first reached this pulse, in the player's real seconds (the page's hitfeel.js clock: its jolt and narrowing age in real time, whatever the pace); valid when <see cref="Stamped"/>.</summary>
            public double Real;
            public bool Stamped;
        }

        /// <summary>A part that came down (a burst) or dragged (a trail puff) on the ground: where (on the floor), the way it was going (m/s, ground plane x and z), how hard and how heavy, and the puffs.</summary>
        public struct Ground
        {
            public float Seconds;
            public Vector3 At;
            public float DriftX, DriftZ;
            public float Strength, Weight;
            public int Count;
            public bool Trail;
            public int Man, Part;
            /// <summary>Raised by a man who is not running (<see cref="DustRule"/>): thrown out low, and down again in a second or so. A runner's hangs behind him.</summary>
            public bool Settles;
        }

        /// <summary>
        /// A mark pressed in ground that keeps one (snow: PlaceDress.Tracks): a foot set down, a part of a body come down, or a scuff where one dragged. Where (on the
        /// floor), the way the part was going (a unit vector on the ground; zero: round), how long the mark is (m) and whether it is a foot's.
        /// </summary>
        public struct Print
        {
            public float Seconds;
            public Vector3 At;
            public float WayX, WayZ, Size;
            public bool Foot;
            public int Man;
        }

        public sealed class Options
        {
            /// <summary>Whether the ground keeps marks (<see cref="Prints"/>): the place's, PlaceDress.Tracks.</summary>
            public bool Tracks;
            /// <summary>Where on such ground none is kept all the same (a floor, a step, a street trodden hard): asked at each mark; null: it is kept everywhere.</summary>
            public Func<Vector3, bool> Keeps;
            /// <summary>The two men the cut follows: both are "the player" for the feel and the lit sparks (a duel's every meeting is near).</summary>
            public int A = 0, B = 1;
            /// <summary>The ground's looseness: GROUND_DUST.loose of the place times its dryness (<see cref="ImpactRules.LooseOf"/>, <see cref="ImpactRules.DryShare"/>). At or under 0.02 the page raises none.</summary>
            public float Loose = 0.45f;
            /// <summary>The ground's wetness (uEnvWet.x), for the free look's mud.</summary>
            public float Wet;
            public Func<Vector3, float> Ground;
            /// <summary>How many men besides the two the ground's dust reads (the nearest to the two).</summary>
            public int MoreMen = 12;
        }

        public readonly List<Burst> Bursts = new List<Burst>();
        public readonly List<Pulse> Pulses = new List<Pulse>();
        public readonly List<Ground> Grounds = new List<Ground>();
        /// <summary>The marks pressed in the ground, in the order of their time (empty where the ground keeps none). The same men as the dust: the two and the nearest to them.</summary>
        public readonly List<Print> Prints = new List<Print>();
        private Vector2[] _way;
        private bool[] _stepping;
        private Vector3[] _printed;
        public float FrameSeconds, Loose, Wet;

        public static ImpactPlan Build(IFrameSource source, Options options)
        {
            var plan = new ImpactPlan { FrameSeconds = source.FrameSeconds, Loose = options.Loose, Wet = options.Wet };
            plan.Extend(source, options);
            return plan;
        }

        /// <summary>
        /// A live fight's plan (slice LS3): empty, then <see cref="Extend"/>ed with each frame's events as they come, the same rules and the same order as a whole record's
        /// <see cref="Build"/> (a plan extended to the end of a record is equal to the one built from it whole, by test).
        /// </summary>
        public static ImpactPlan Begin(IFrameSource source, Options options) => new ImpactPlan { FrameSeconds = source.FrameSeconds, Loose = options.Loose, Wet = options.Wet };

        private int _eventAt, _groundFrame;
        private bool _groundStarted;
        private List<int> _men;
        private bool[] _moving;
        private DustRule _rule;
        private float[] _peak, _owed;
        private Vector3[] _before;
        private FrameBuffer _buffer;

        /// <summary>The frames of the record whose ground dust the plan holds (round 4: a replay's plan is grown a few frames at a time).</summary>
        public int GroundFrames => _groundFrame;

        /// <summary>
        /// Take in the events and the frames the source has gained since the last call (all of them, the first time); the ground's frames at most up to
        /// <paramref name="frames"/> (round 4: a replay's plan grown over its first frames instead of all at once; grown to the end it equals the whole one).
        /// </summary>
        public void Extend(IFrameSource source, Options options, int frames = int.MaxValue)
        {
            int bursts = Bursts.Count, pulses = Pulses.Count, grounds = Grounds.Count;
            Events(source, options);
            RunGround(source, options, frames);
            // (round 4: the comparisons made once; a method group passed to Sort was a new delegate each call, every frame a replay's plan grows)
            if (Bursts.Count != bursts) Bursts.Sort(BurstSort);
            if (Pulses.Count != pulses) Pulses.Sort(PulseSort);
            if (Grounds.Count != grounds) Grounds.Sort(GroundSort);
        }

        // (a total order: the sort is not stable, and the plan of a whole record must equal the plan grown frame by frame)
        private static int GroundOrder(Ground x, Ground y)
        {
            int c = x.Seconds.CompareTo(y.Seconds);
            if (c != 0) return c;
            c = x.Man.CompareTo(y.Man);
            if (c != 0) return c;
            c = x.Part.CompareTo(y.Part);
            return c != 0 ? c : x.Trail.CompareTo(y.Trail);
        }

        private static readonly Comparison<Burst> BurstSort = BurstOrder;
        private static readonly Comparison<Pulse> PulseSort = PulseOrder2;
        private static readonly Comparison<Ground> GroundSort = GroundOrder;

        private static int BurstOrder(Burst x, Burst y) => x.Seconds != y.Seconds ? x.Seconds.CompareTo(y.Seconds) : x.Event.CompareTo(y.Event);
        private static int PulseOrder2(Pulse x, Pulse y) => x.Seconds != y.Seconds ? x.Seconds.CompareTo(y.Seconds) : x.Event.CompareTo(y.Event);

        // ---- sparks and the hit feel

        private static int Round(float x) => Mathf.FloorToInt(x + 0.5f);

        private void Events(IFrameSource source, Options options)
        {
            IReadOnlyList<FightEvent> events = source.Events;
            for (int k = _eventAt; k < events.Count; k++)
            {
                FightEvent e = events[k];
                float seconds = e.Frame * source.FrameSeconds;
                bool mine = e.A == options.A || e.A == options.B || e.B == options.A || e.B == options.B;
                bool near = source.FighterCount <= 2 || mine;
                Contact(k, e, seconds, near);
                if (mine) Hear(k, e, seconds);
            }
            _eventAt = events.Count;
        }

        /// <summary>src/combatfx.js contact: a clash, a deflect or a glance, with a point.</summary>
        private void Contact(int index, FightEvent e, float seconds, bool near)
        {
            bool recorded = e.Has(FightEvent.Recorded);
            bool clash = e.Kind == "clash", deflect = e.Kind == "deflect", glance = e.Kind == "glance";
            if (!clash && !deflect && !glance) return;
            // (a deflect's clash has no sparks of its own: the deflect's are its)
            if (clash && e.Has(FightEvent.DeflectClash)) return;
            if (e.Point.sqrMagnitude < 1e-8f) return;
            // (a file without the record: a meeting is taken for steel, at the middle of the scale)
            bool steel = !recorded || e.Has(FightEvent.SteelOnSteel);
            float share = (near ? 1f : ImpactRules.CrowdShare) * ImpactRules.TierHigh;
            float strength = glance ? ImpactRules.GlanceStrength : recorded ? ImpactRules.SparkStrength(e.Impulse) : 0.5f;
            Vector3 way = Vector3.zero;
            float across = 0f;
            if (!glance && recorded) across = ImpactRules.SparkWay(e.Slide, e.Normal, e.Has(FightEvent.SlideGiven) && e.Has(FightEvent.NormalGiven), out way);
            var burst = new Burst { Event = index, A = e.A, B = e.B, Seconds = seconds, Point = e.Point, Strength = strength, Way = way, Across = across, Lit = near && !glance };
            if (!steel)
            {
                // free: steel on a board, a haft or lacquer throws splinters and chips, a few by strength, dull, no light
                burst.Kind = BurstKind.Chips;
                burst.Count = Round((6f + 22f * strength) * share);
                burst.SpeedMost = 2f + 3f * strength;
                burst.Lit = false;
                if (burst.Count > 0) Bursts.Add(burst);
                return;
            }
            bool big = deflect && e.Has(FightEvent.BigDeflect);
            float more = big ? ImpactRules.BigDeflect : 1f;
            ImpactRules.SparkSpec spec = deflect ? ImpactRules.Deflect : ImpactRules.Clash;
            burst.Kind = deflect ? BurstKind.Deflect : BurstKind.Clash;
            burst.Count = Round(ImpactRules.Mix(spec.Count, strength) * share * more);
            if (burst.Count < 1) return;
            burst.Thrown = across > 0.2f ? Round(burst.Count * (1f - spec.Loose)) : 0;
            burst.SpeedMost = ImpactRules.Mix(spec.SpeedMost, strength) * Mathf.Sqrt(more);
            burst.FlashSize = ImpactRules.Mix(spec.FlashSize, strength) * Mathf.Sqrt(more);
            burst.LightPeak = ImpactRules.Mix(spec.LightPeak, strength) * more;
            if (burst.LightPeak <= 0.05f) burst.Lit = false;
            Bursts.Add(burst);
        }

        /// <summary>src/hitfeel.js beatOf and hear, for a duel's two men (each is the man played: his landed blow, a blow stopped on his guard, a blow he deflects, in full).</summary>
        private void Hear(int index, FightEvent e, float seconds)
        {
            ImpactRules.Beat beat;
            float share;
            switch (e.Kind)
            {
                case "landed": beat = ImpactRules.Beat.Hit; share = ImpactRules.ShareLanded; break;
                case "blocked": case "parry": beat = ImpactRules.Beat.Block; share = Mathf.Max(ImpactRules.ShareBlocked, ImpactRules.ShareGuarded); break;
                case "deflect": beat = e.Has(FightEvent.BigDeflect) ? ImpactRules.Beat.BigDeflect : ImpactRules.Beat.Deflect; share = ImpactRules.ShareDeflected; break;
                default: return;
            }
            float strength = Mathf.Max(ImpactRules.Floor(beat), ImpactRules.HitStrength(e.Impulse, e.Edge)) * share;
            if (strength <= 0f) return;
            // the blow's way: into the struck man (the event's normal points out of him); no normal of its own: straight down
            Vector3 into = e.Has(FightEvent.NormalGiven) ? -e.Normal : new Vector3(0, -1, 0);
            Pulses.Add(new Pulse { Event = index, Seconds = seconds, Strength = strength, Beat = beat, Into = into });
        }

        // ---- the camera's feel

        /// <summary>
        /// The camera's jolt (m, world axes) and its narrowing (degrees) at fight second <paramref name="now"/>, from the pulses (hitfeel.js offset and fov): <paramref name="speed"/> is the
        /// fight's seconds to a clip second, so a slowed shot's pulse lasts as long in the clip as it did in the page's real seconds.
        /// </summary>
        public void Feel(float now, float speed, out Vector3 jolt, out float narrow)
        {
            jolt = Vector3.zero;
            narrow = 0f;
            float span = Mathf.Max(ImpactRules.KickSeconds, ImpactRules.FovSeconds) * Mathf.Max(0.05f, speed);
            int at = Pulses.BinarySearch(new Pulse { Seconds = now - span, Event = int.MinValue }, PulseOrder);
            if (at < 0) at = ~at;
            for (int i = at; i < Pulses.Count && Pulses[i].Seconds <= now; i++)
            {
                Pulse p = Pulses[i];
                float age = (now - p.Seconds) / Mathf.Max(0.05f, speed);
                if (age < 0) continue;
                if (age <= ImpactRules.KickSeconds)
                {
                    float swing = Mathf.Sin(2f * Mathf.PI * ImpactRules.KickHz * age) * Mathf.Exp(-age / ImpactRules.KickDecay);
                    float metres = ImpactRules.KickMetres * p.Strength * ImpactRules.KickShare(p.Beat) * swing;
                    jolt += p.Into * metres;
                    jolt.y -= Mathf.Abs(metres) * 0.3f;
                }
                if (age <= ImpactRules.FovSeconds)
                {
                    float left = 1f - age / ImpactRules.FovSeconds;
                    narrow = Mathf.Max(narrow, ImpactRules.FovDegrees * p.Strength * ImpactRules.FovShare(p.Beat) * left * left * (3f - 2f * left));
                }
            }
        }

        /// <summary>
        /// The jolt and the narrowing of a live fight (hitfeel.js offset and fov): each pulse the picture has reached (<paramref name="fightSeconds"/>) is stamped with
        /// <paramref name="realNow"/> once, and ages in real seconds as the page's does, so a slowed moment's pulse is as long on screen as the page's. <paramref name="kick"/>
        /// and <paramref name="fov"/>: the player's levels of the two (hitfeel.js `level('kick')`, `level('fov')`; 1 as tuned, 0 for none).
        /// </summary>
        public void FeelLive(float fightSeconds, double realNow, out Vector3 jolt, out float narrow, float kick = 1f, float fov = 1f)
        {
            jolt = Vector3.zero;
            narrow = 0f;
            float span = Mathf.Max(ImpactRules.KickSeconds, ImpactRules.FovSeconds);
            for (int i = Pulses.Count - 1; i >= 0; i--)
            {
                Pulse p = Pulses[i];
                if (!p.Stamped)
                {
                    if (p.Seconds > fightSeconds) continue;
                    p.Stamped = true; p.Real = realNow;
                    Pulses[i] = p;
                }
                double age = realNow - p.Real;
                if (age > span * 4 && p.Seconds < fightSeconds - 20f) break;
                if (age < 0) continue;
                if (age <= ImpactRules.KickSeconds)
                {
                    float swing = Mathf.Sin(2f * Mathf.PI * ImpactRules.KickHz * (float)age) * Mathf.Exp(-(float)age / ImpactRules.KickDecay);
                    float metres = ImpactRules.KickMetres * p.Strength * ImpactRules.KickShare(p.Beat) * kick * swing;
                    jolt += p.Into * metres;
                    jolt.y -= Mathf.Abs(metres) * 0.3f;
                }
                if (age <= ImpactRules.FovSeconds)
                {
                    float left = 1f - (float)age / ImpactRules.FovSeconds;
                    narrow = Mathf.Max(narrow, ImpactRules.FovDegrees * p.Strength * ImpactRules.FovShare(p.Beat) * fov * left * left * (3f - 2f * left));
                }
            }
        }

        private static readonly Comparer<Pulse> PulseOrder = Comparer<Pulse>.Create((x, y) => x.Seconds != y.Seconds ? x.Seconds.CompareTo(y.Seconds) : x.Event.CompareTo(y.Event));

        // ---- the ground's dust: src/grounddust.js updateGroundDust over the record's frames

        /// <summary>(final) Whether the ground's dust reads <paramref name="man"/> (the two and the nearest to them).</summary>
        public bool Reads(int man)
        {
            for (int m = 0; m < _dusty; m++) if (_men[m] == man) return true;
            return false;
        }
        /// <summary>How many of the men read are read for the dust, every part of them: the first. Of the rest their feet's prints alone.</summary>
        private int _dusty;

        private void RunGround(IFrameSource source, Options options, int frames = int.MaxValue)
        {
            int n = Math.Min(source.FrameCount, frames), count = source.FighterCount;
            if (n < 2 || count == 0) return;
            float fs = source.FrameSeconds;
            if (!_groundStarted)
            {
                _groundStarted = true;
                // the men read: the two and the nearest to them (GROUND_DUST.bodies, 14; a far man's dust is a pixel)
                _buffer = source.CreateBuffer();
                source.ReadFrame(0, _buffer);
                _men = new List<int>();
                if (options.A >= 0 && options.A < count) _men.Add(options.A);
                if (options.B >= 0 && options.B < count && options.B != options.A) _men.Add(options.B);
                var others = new List<(float d, int i)>();
                Vector3 c = _men.Count > 0 ? _buffer.Particle(_men[0], P.Pelvis) : Vector3.zero;
                for (int i = 0; i < count; i++) if (!_men.Contains(i)) others.Add(((_buffer.Particle(i, P.Pelvis) - c).sqrMagnitude, i));
                others.Sort((x, y) => x.d.CompareTo(y.d));
                for (int i = 0; i < others.Count && _men.Count < 2 + options.MoreMen && _men.Count < ImpactRules.DustMen; i++) _men.Add(others[i].i);
                _dusty = _men.Count;
                // (a column's every man leaves his trail, not the fourteen nearest the two alone)
                if (options.Tracks)
                    for (int i = 0; i < others.Count && _men.Count < ImpactRules.PrintMen; i++) if (!_men.Contains(others[i].i)) _men.Add(others[i].i);
                int cells = _men.Count * ImpactRules.DustParts.Length;
                _moving = new bool[cells];
                _rule = new DustRule(cells);
                _peak = new float[cells];
                _owed = new float[cells];
                _before = new Vector3[cells];
                _way = new Vector2[cells];
                _stepping = new bool[cells];
                _printed = new Vector3[cells];
                for (int i = 0; i < cells; i++) _printed[i] = new Vector3(float.MaxValue, 0f, 0f);
            }
            Vector2[] way = _way;
            bool[] stepping = _stepping;
            Vector3[] printed = _printed;
            FrameBuffer buffer = _buffer;
            List<int> men = _men;
            bool[] moving = _moving;
            float[] peak = _peak, owed = _owed;
            Vector3[] before = _before;
            int parts = ImpactRules.DustParts.Length;
            Func<Vector3, float> floorOf = options.Ground ?? (_ => 0f);
            for (int f = _groundFrame; f < n; f++)
            {
                source.ReadFrame(f, buffer);
                float seconds = f * fs;
                for (int m = 0; m < men.Count; m++)
                {
                    int man = men[m];
                    if (FrameFlags.State(buffer.Flags[man]) == FrameFlags.Out) continue;
                    float[] radii = source.Fighter(man).Radii;
                    int read = m < _dusty ? parts : 2;
                    // (running, his feet and what he drags raise what they did; on his feet, his steps are his feet's; else every part is a body's on the ground: DustRule)
                    bool runs = false, onFeet = false;
                    if (m < _dusty && f > 0)
                    {
                        Vector3 hips = buffer.Particle(man, P.Pelvis), hipsBefore = before[m * parts + HipsPart];
                        float gone = new Vector2(hips.x - hipsBefore.x, hips.z - hipsBefore.z).magnitude / fs;
                        onFeet = hips.y - floorOf(hips) > DustRule.OnFeet;
                        runs = onFeet && gone > DustRule.Runs;
                    }
                    for (int index = 0; index < read; index++)
                    {
                        int slot = m * parts + index;
                        Vector3 at = buffer.Particle(man, ImpactRules.DustParts[index]);
                        Vector3 v = f > 0 ? (at - before[slot]) / fs : Vector3.zero;
                        before[slot] = at;
                        if (f == 0) continue;
                        float weight = ImpactRules.DustWeights[index];
                        float floor = floorOf(at);
                        float radius = radii != null && ImpactRules.DustRadiusSlot[index] < radii.Length ? radii[ImpactRules.DustRadiusSlot[index]] : 0.05f;
                        float over = at.y - radius - floor;
                        float level = Mathf.Sqrt(v.x * v.x + v.z * v.z);
                        float speed = v.magnitude;
                        bool low = over < ImpactRules.TouchHeight;
                        if (level > 0.5f) way[slot] = new Vector2(v.x, v.z) / level;
                        // (a foot's print, by its own reading: the record's foot is the ankle, some centimetres up, so a planted foot is rarely under the dust's
                        // touch height; it steps while it is lifted or moving and prints where it next stands still, wherever that is a new place)
                        if (options.Tracks && index < 2)
                        {
                            bool down = over < ImpactRules.PrintTouch;
                            if (!down || speed > ImpactRules.RestSpeed * 2f) stepping[slot] = true;
                            else if (stepping[slot] && speed < ImpactRules.RestSpeed)
                            {
                                stepping[slot] = false;
                                if ((new Vector2(at.x - printed[slot].x, at.z - printed[slot].z)).sqrMagnitude > 0.012f)
                                {
                                    printed[slot] = at;
                                    if (options.Keeps == null || options.Keeps(at)) Prints.Add(new Print { Seconds = seconds, At = new Vector3(at.x + way[slot].x * ImpactRules.PrintAhead, floor, at.z + way[slot].y * ImpactRules.PrintAhead), WayX = way[slot].x, WayZ = way[slot].y, Size = ImpactRules.PrintFoot, Foot = true, Man = man });
                                }
                            }
                        }
                        if (m >= _dusty) continue;
                        bool step = onFeet && index < 2;
                        float came = _rule.Landed(slot, over, v.y, low);
                        if (came > 0f && !step) Raise(seconds, at, floor, v, came, weight, man, index);
                        if (!low || speed > ImpactRules.RestSpeed * 2f)
                        {
                            moving[slot] = true;
                            peak[slot] = Mathf.Max(peak[slot], speed);
                        }
                        else if (moving[slot] && speed < ImpactRules.RestSpeed)
                        {
                            float strength = Mathf.Clamp01((peak[slot] - ImpactRules.Soft) / (ImpactRules.Hard - ImpactRules.Soft));
                            if (strength > 0f && step && !runs) Raise(seconds, at, floor, v, strength, weight, man, index);
                            else if (strength > 0f && step)
                                Grounds.Add(new Ground { Seconds = seconds, At = new Vector3(at.x, floor, at.z), DriftX = v.x, DriftZ = v.z, Strength = strength, Weight = weight, Count = 1 + Round(ImpactRules.DustCount * strength * weight), Man = man, Part = index });
                            // (a mark where it came to rest: every step of a foot; of the rest of a body what came down with some force. Not twice in one place.)
                            if (options.Tracks && index >= 2 && strength > 0f && (new Vector2(at.x - printed[slot].x, at.z - printed[slot].z)).sqrMagnitude > 0.012f)
                            {
                                printed[slot] = at;
                                if (options.Keeps == null || options.Keeps(at)) Prints.Add(new Print { Seconds = seconds, At = new Vector3(at.x, floor, at.z), WayX = way[slot].x, WayZ = way[slot].y, Size = ImpactRules.PrintBody * Mathf.Pow(weight, 0.7f), Man = man });
                            }
                            moving[slot] = false;
                            peak[slot] = 0f;
                        }
                        if (over < ImpactRules.Scrape && level > ImpactRules.Slide)
                        {
                            owed[slot] += ImpactRules.TrailPerSecond * (level - ImpactRules.Slide) * weight * fs;
                            while (owed[slot] >= 1f)
                            {
                                owed[slot] -= 1f;
                                if (options.Tracks && (options.Keeps == null || options.Keeps(at))) Prints.Add(new Print { Seconds = seconds, At = new Vector3(at.x, floor, at.z), WayX = way[slot].x, WayZ = way[slot].y, Size = ImpactRules.PrintBody * Mathf.Pow(weight, 0.7f) * 0.8f, Man = man });
                                float scrape = Mathf.Min(1f, (level - ImpactRules.Slide) / 4f) * 0.5f;
                                if (!runs) scrape *= _rule.Give(at.x, at.z, scrape * weight, seconds);
                                if (scrape > 0f)
                                    Grounds.Add(new Ground { Seconds = seconds, At = new Vector3(at.x, floor, at.z), DriftX = v.x * 0.3f, DriftZ = v.z * 0.3f, Strength = scrape, Weight = weight, Count = 1, Trail = true, Man = man, Part = index, Settles = !runs });
                            }
                        }
                        else if (over >= ImpactRules.Scrape) owed[slot] = 0f;
                    }
                }
            }
            _groundFrame = n;
        }

        // (the hips among ImpactRules.DustParts)
        private const int HipsPart = 4;

        /// <summary>A part come down on ground that still has dust to give (<see cref="DustRule.Give"/>): its puffs, by what the patch gives of them.</summary>
        private void Raise(float seconds, Vector3 at, float floor, Vector3 v, float strength, float weight, int man, int part)
        {
            strength *= _rule.Give(at.x, at.z, strength * weight, seconds);
            if (strength <= 0f) return;
            Grounds.Add(new Ground { Seconds = seconds, At = new Vector3(at.x, floor, at.z), DriftX = v.x, DriftZ = v.z, Strength = strength, Weight = weight, Count = 1 + Round(ImpactRules.DustCount * strength * weight), Man = man, Part = part, Settles = true });
        }

        /// <summary>Index of the first entry at or after <paramref name="seconds"/> in a list ordered by time.</summary>
        public static int First<T>(List<T> list, Func<T, float> seconds, float time)
        {
            int lo = 0, hi = list.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (seconds(list[mid]) < time) lo = mid + 1; else hi = mid;
            }
            return lo;
        }
    }
}
