using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// A placed voice (engine.js placeVoice's chain): where it is (JS axes), its bus, its level at the ear for ranking, how it is heard from the
    /// listener (distance, azimuth, elevation; the air's low-pass, the sends to the reverb and the open-air tail), and when its last source
    /// stops (its voice is free again then: sfxEnded).
    /// </summary>
    public sealed class AudioChain
    {
        public int Id;
        public double X, Y, Z;
        public string Bus, Type;
        public bool MapWide, Blocked;
        public double AtEar, Distance, Azimuth, Elevation, Occlusion = 1, Cutoff, Send, Tail;
        /// <summary>engine.js chain.ends: when its sound is done (the occlusion is looked at again only for a voice with time left).</summary>
        public double Ends;
        /// <summary>The latest stop of its sources, and their count: a voice with none never frees (as the page's).</summary>
        public double End = double.NegativeInfinity;
        public int Sources;
    }

    public enum AudioCueKind { Take, Synth }

    /// <summary>
    /// One sound started (a take played by sampled.js playSample, or a synth part beside it): the decisions the golden holds (which take, when,
    /// from where in it, at what rate, how loud, when its fade starts, when it stops) and its chain (where, and how it is heard).
    /// </summary>
    public sealed class AudioCue
    {
        public AudioCueKind Kind;
        public AudioChain Chain;
        public string Take;
        public double When, Offset, Rate, Peak, Seconds, Fade, FadeAt, Stop, Lowpass = double.NaN, FadeIn;
        // a synth part: its family and gain, the latest stop of its sources and the end it gave
        public string Family;
        public double Gain, Ends;
        public int Sources;
        public SoundParams Params;

        /// <summary>The sound as a tape run at <paramref name="speed"/> gives it (a fight watched again slowly): longer and deeper.</summary>
        public void RunAt(double speed)
        {
            Rate *= speed;
            Seconds /= speed;
            Fade /= speed;
            FadeIn /= speed;
            FadeAt = When + (FadeAt - When) / speed;
            Stop = When + (Stop - When) / speed;
        }
    }

    /// <summary>
    /// The sound engine's decisions (src/audio/engine.js tick), without the WebAudio: each 30 Hz tick the logged events of the circle are rationed
    /// into cries, gathered into candidates, ranked against the voices playing (24; a quieter one stolen by a louder by 3 dB), each played from
    /// its recorded take (sampled.js: the plan, the pick, the timing and the gain), with the breathers near the circle, the ambience's beds and
    /// birds, and the charge's pick. What it decides is <see cref="Cues"/> (this tick's sounds) and <see cref="BedGain"/> (the loops' gains);
    /// how they are rendered is the player's (HacsAudio). Its dice are the page's Math.random calls, by site.
    /// </summary>
    public sealed class HacsAudioDirector
    {
        public const double TickSeconds = 1.0 / 30, ProbeSeconds = 1.0 / Acoustics.Rate, AmbienceSeconds = 1.0 / 4, OcclusionSeconds = 1.0 / 5;
        private const double CryDuckOver = 3, CryDuckDb = 5;

        public readonly AudioListenerState Listener = new AudioListenerState();
        public readonly List<AudioChain> Active = new List<AudioChain>();
        public readonly List<AudioCue> Cues = new List<AudioCue>();
        public readonly List<SoundCandidate> Candidates = new List<SoundCandidate>();
        public readonly AudioRoom Room = Acoustics.OpenRoom();
        public readonly AmbienceTargets Ambience = new AmbienceTargets();
        /// <summary>Each bed's recorded loop's gain (AmbiencePlan.Beds' order), as the page eases it (τ 0.4 s): its level's gain × its match.</summary>
        public readonly double[] BedGain = new double[9];
        /// <summary>Each bed's match (the synth bed's RMS ÷ the loop's): set by the player from the clips (AmbiencePlan.SynthBedRms), or the golden's.</summary>
        public readonly double[] BedMatch = { 1, 1, 1, 1, 1, 1, 1, 1, 1 };
        /// <summary>Which beds have their recorded loop (the page plays the synth bed for one that has not loaded: not ported, so silent).</summary>
        public readonly bool[] BedRecorded = { true, true, true, true, true, true, true, true, true };

        public string Place = "sengoku";
        public double Rain;
        public bool Night;
        public int PlayerId = -1;
        public int Budget = Ear.Budget;
        /// <summary>Speakers mode (the page's stereo panning, its behind-dulling): the "page mix" on speakers; HRTF otherwise.</summary>
        public bool Speakers;
        /// <summary>The probe's rays (Unity's colliders), or null for the open air (the page's place with no terrain: OPEN_ROOM).</summary>
        public Acoustics.Cast Probe;
        /// <summary>Whether a solid stands between the ear and a point (engine.js blocked: the terrain's walls), or null for none.</summary>
        public Func<double, double, double, bool> Blocked;
        /// <summary>A victory or a defeat (main.js music.outcome, the man played's), or null; <see cref="Sting"/> is set the tick it is first heard.</summary>
        public string Outcome;
        public string Sting;
        public double Loud, LoudNow, Excitement;
        public int ChainCount;

        /// <summary>How far each man's step carries, where the game says (the story), or null: every step by its own energy, as anywhere else.</summary>
        public StepRule Steps;

        /// <summary>The air at the ear, where the game says (the story), or null: the place's own.</summary>
        public AirRule Air;

        /// <summary>Whether the player's own breath is sounded here (false: the game does it by itself).</summary>
        public bool PlayerBreathes = true;

        /// <summary>The sounds the game asks for by itself, taken at the next tick; how many were played and how many found no room or no take.</summary>
        public readonly List<OwnSound> Own = new List<OwnSound>();
        public int OwnPlayed, OwnLost;

        /// <summary>The steps of <see cref="Steps"/> by whose and on what ("guard bones"; those that do not carry to the ear together, "guard out of hearing"): how many came, how many were heard and how many sounded, and the sum of the levels of those (dB).</summary>
        public sealed class StepCount { public int Came, Heard, Sounded; public double Levels; }
        public readonly SortedDictionary<string, StepCount> StepCounts = new SortedDictionary<string, StepCount>(StringComparer.Ordinal);

        private readonly IAudioDice _dice;
        private readonly SampleBank _bank;
        private readonly CryDirector _cries;
        private readonly List<SoundEvent> _voiced = new List<SoundEvent>();
        private readonly List<SoundCandidate> _scratch = new List<SoundCandidate>();
        private readonly List<SoundCandidate> _ranked = new List<SoundCandidate>();
        private readonly List<AudioChain> _playing = new List<AudioChain>();
        private readonly List<SoundCandidate> _byLoudness = new List<SoundCandidate>();
        private readonly Dictionary<int, Breather> _breaths = new Dictionary<int, Breather>();
        private readonly List<(AudioFighter Fighter, double D)> _near = new List<(AudioFighter, double)>();
        private readonly List<AudioFighter> _wanted = new List<AudioFighter>();
        private readonly List<int> _gone = new List<int>();
        private readonly double[] _hits = new double[Acoustics.RayCount];
        private readonly AudioRoom _roomTarget = new AudioRoom();
        private bool _hasRoomTarget;
        private double _clock, _occlusionClock, _probeClock, _ambienceClock, _birdClock;
        private string _stingPlayed;

        private sealed class Breather { public double Next; public bool Inhale = true; }

        public HacsAudioDirector(IAudioDice dice, ITakeSource takes)
        {
            _dice = dice;
            _bank = new SampleBank(takes, dice);
            _cries = new CryDirector(dice);
        }

        /// <summary>A new world: what was before is not played (engine.js frame: the cursor, the breaths, the cries).</summary>
        public void Reset()
        {
            _breaths.Clear();
            _cries.Reset();
            Outcome = null;
            _stingPlayed = null;
        }

        /// <summary>engine.js frame's clock: `dt` of a render frame added; the step (s) when a tick is due (30 Hz), else 0.</summary>
        public double Clock(double dt)
        {
            _clock += dt;
            if (_clock < TickSeconds) return 0;
            double step = _clock;
            _clock = 0;
            return step;
        }

        /// <summary>
        /// engine.js tick at `now` (the audio clock, s), `dt` its step: this tick's logged events and the men as they are now. The voices ended by now
        /// are freed first (their sources' onended). Fills <see cref="Cues"/>, <see cref="Candidates"/> and <see cref="BedGain"/>.
        /// </summary>
        public void Tick(double now, double dt, List<SoundEvent> events, List<AudioFighter> fighters)
        {
            Cues.Clear();
            Sting = null;
            for (int i = Active.Count - 1; i >= 0; i--) if (Active[i].Sources > 0 && Active[i].End <= now) Active.RemoveAt(i);

            _cries.Tick(events, fighters, Listener.CircleX, Listener.CircleY, Listener.CircleZ, now, _voiced);
            SoundFamilies.Candidates(_voiced, Listener, _scratch, Candidates, Steps);
            if (Steps != null) UnheardOut();
            if (Candidates.Count > 0)
            {
                LoudNow = Loud;
                foreach (SoundCandidate c in Candidates) if (c.Family.Bus != "voices") LoudNow = Math.Max(LoudNow, c.AtEar);
                Allocate();
                foreach (SoundCandidate c in _ranked)
                {
                    PlayCandidate(c, now);
                    if (!c.Ruled || !c.Played) continue;
                    StepCount count = CountOf(c);
                    count.Sounded++;
                    count.Levels += c.AtEar;
                }
                foreach (SoundCandidate c in Candidates)
                {
                    if (c.AtEar > Loud) Loud = c.AtEar;
                    SoundEvent e = c.Event;
                    if ((e.Type == "hit" && e.Energy > 150) || (e.Type == "wound" && e.Severity > 0.5) || e.Type == "fall" || (e.Type == "voice" && e.Kind == "death")) Excitement = Math.Min(1, Excitement + 0.35);
                }
            }
            VoicesAfterPlay = Active.Count;
            Loud = Math.Max(0, Loud - 25 * dt);
            Excitement = Math.Max(0, Excitement - 0.25 * dt);

            // The long voices looked at again as the ear moves (how they are heard; nothing is decided by it).
            _occlusionClock -= dt;
            if (_occlusionClock <= 0)
            {
                _occlusionClock = OcclusionSeconds;
                foreach (AudioChain chain in Active)
                {
                    if (chain.Ends - now < 0.4) continue;
                    Ear.Direction(Listener, chain.X, chain.Y, chain.Z, out double distance, out double azimuth, out _);
                    if (chain.MapWide && chain.Distance > distance) distance = chain.Distance;
                    chain.Azimuth = azimuth;
                    chain.Blocked = Blocked != null && Blocked(chain.X, chain.Y, chain.Z);
                    chain.Occlusion = chain.Blocked ? JsMath.Pow(10, -Ear.BlockedLoss / 20) : 1;
                    chain.Cutoff = CutoffFor(chain);
                }
            }

            Breathe(fighters, now);
            Owned(now);

            // The room: probed round the circle's centre a few times a second, eased.
            _probeClock -= dt;
            if (_probeClock <= 0)
            {
                _probeClock = ProbeSeconds;
                if (Probe != null)
                {
                    Acoustics.Probe(Probe, Listener.CircleX, Listener.CircleY, Listener.CircleZ, _hits);
                    Acoustics.RoomFromProbe(_hits, _roomTarget);
                }
                else _roomTarget.CopyFrom(OpenAir);
                _hasRoomTarget = true;
            }
            if (_hasRoomTarget) Acoustics.Smooth(Room, _roomTarget, dt);

            // The ambience, a few times a second (the beds duck under a loud fight).
            _ambienceClock -= dt;
            if (_ambienceClock <= 0)
            {
                _ambienceClock = AmbienceSeconds;
                AmbiencePlan.Targets(Place, Rain, Night, Room, Excitement, Math.Max(0, (Loud - 78) / 20), Ambience);
                Air?.Invoke(Ambience, 6 * Math.Max(0, Math.Min(1, (Loud - 78) / 20)));
                AmbienceUpdate(now, AmbienceSeconds);
                // engine.js charges: the charge's take picked each time (a duel never charges: charge.js CHARGE.sideFrom).
                _bank.Pick("charge", out _, out _);
            }

            // The music (music.js musicMoment): a fight of the sandbox has no piece; its end a sting, for the man played's victory or defeat.
            if (Outcome != null && _stingPlayed != Outcome)
            {
                _stingPlayed = Outcome;
                Sting = Outcome;
            }
        }

        private StepCount CountOf(SoundCandidate c)
        {
            string key = (c.Event.Who == PlayerId ? "own " : "guard ") + (c.Params == null ? "out of hearing" : c.Ground ?? "plain");
            if (!StepCounts.TryGetValue(key, out StepCount count)) StepCounts[key] = count = new StepCount();
            return count;
        }

        // The steps that came this tick counted, and those that do not carry to the ear taken out.
        private void UnheardOut()
        {
            foreach (SoundCandidate c in _scratch)
            {
                if (!c.Ruled) continue;
                StepCount count = CountOf(c);
                count.Came++;
                if (c.Params != null) count.Heard++;
            }
            for (int i = Candidates.Count - 1; i >= 0; i--) if (Candidates[i].Ruled && Candidates[i].Params == null) Candidates.RemoveAt(i);
        }

        /// <summary>The voices playing once this tick's sounds were placed (the trace's `voices`).</summary>
        public int VoicesAfterPlay;

        private static readonly AudioRoom OpenAir = Acoustics.OpenRoom();

        // ---- voices

        private static readonly Comparison<SoundCandidate> Louder = (a, b) => b.AtEar.CompareTo(a.AtEar);
        private static readonly Comparison<AudioChain> Quieter = (a, b) => a.AtEar.CompareTo(b.AtEar);
        private static readonly Comparison<(AudioFighter Fighter, double D)> Nearer = (a, b) => a.D.CompareTo(b.D);

        /// <summary>ear.js allocateVoices: loudest first; past the budget a candidate takes the quietest playing voice if louder by the margin.</summary>
        private void Allocate()
        {
            List<SoundCandidate> ranked = _byLoudness;
            ranked.Clear();
            ranked.AddRange(Candidates);
            SoundMath.StableSort(ranked, Louder);
            _playing.Clear();
            _playing.AddRange(Active);
            SoundMath.StableSort(_playing, Quieter);
            _ranked.Clear();
            int free = Math.Max(0, Budget - Active.Count);
            foreach (SoundCandidate c in ranked)
            {
                if (free > 0)
                {
                    _ranked.Add(c);
                    free -= 1;
                    continue;
                }
                if (_playing.Count > 0 && c.AtEar > _playing[0].AtEar + Ear.StealMargin)
                {
                    _playing.RemoveAt(0);
                    _ranked.Add(c);
                }
            }
        }

        private double CutoffFor(AudioChain chain)
        {
            double cutoff = Ear.AirCutoff(chain.Distance);
            if (chain.Blocked) cutoff = Math.Min(cutoff, Ear.BlockedCutoff);
            if (Speakers) cutoff = Math.Min(cutoff, Ear.BehindCutoff(chain.Azimuth));
            return cutoff;
        }

        /// <summary>engine.js placeVoice: a voice for a sound at (x, y, z), or null when the budget is spent and it is no louder (or may not steal).</summary>
        private AudioChain PlaceVoice(double now, double x, double y, double z, string bus, bool mapWide, double atEar, bool mayTake, bool directed, double distance, double azimuth, double elevation)
        {
            if (Active.Count >= Budget)
            {
                if (!mayTake) return null;
                AudioChain quietest = null;
                foreach (AudioChain chain in Active) if (quietest == null || chain.AtEar < quietest.AtEar) quietest = chain;
                if (quietest == null || atEar <= quietest.AtEar + Ear.StealMargin) return null;
                Active.Remove(quietest);
            }
            if (!directed) Ear.Direction(Listener, x, y, z, out distance, out azimuth, out elevation);
            var placed = new AudioChain { Id = ChainCount++, X = x, Y = y, Z = z, Bus = bus, MapWide = mapWide, AtEar = atEar, Distance = distance, Azimuth = azimuth, Elevation = elevation, Ends = now + 0.5 };
            placed.Blocked = Blocked != null && Blocked(x, y, z);
            placed.Occlusion = placed.Blocked ? JsMath.Pow(10, -Ear.BlockedLoss / 20) : 1;
            placed.Cutoff = CutoffFor(placed);
            placed.Send = bus == "music" ? 0 : Acoustics.ReverbSend(Room, distance);
            placed.Tail = bus == "music" ? 0 : Acoustics.OpenAirSend(Room, distance);
            Active.Add(placed);
            return placed;
        }

        /// <summary>engine.js playCandidate: placed, then played after the time the sound takes to arrive (a cry after its delay, ducked under a louder blow).</summary>
        private void PlayCandidate(SoundCandidate c, double now)
        {
            SoundEvent e = c.Event;
            double x = SoundMath.Or(e.X, Listener.X), y = SoundMath.Or(e.Y, Listener.Y), z = SoundMath.Or(e.Z, Listener.Z);
            AudioChain chain = PlaceVoice(now, x, y, z, c.Family.Bus, c.MapWide, c.AtEar, true, true, c.Distance, c.Azimuth, c.Elevation);
            if (chain == null) return;
            c.Played = true;
            chain.Type = e.Type;
            CryInfo cry = e.Cry;
            double when = now + 0.01 + c.Distance / 343 + (cry != null ? cry.Delay : 0);
            double gain = SoundMath.GainOfLevel(c.AtEar) * (cry != null && LoudNow > c.AtEar + CryDuckOver ? JsMath.Pow(10, -CryDuckDb / 20) : 1);
            chain.Ends = PlayWithSamples(chain, c.Family, e, c.Params, when, gain);
        }

        /// <summary>sampled.js playWithSamples: the plan's take and its layers, and the synth part beside it; the family's synth where no take fits.</summary>
        private double PlayWithSamples(AudioChain chain, SoundFamily family, SoundEvent e, SoundParams p, double when, double gain)
        {
            SamplePlan plan = SamplePlans.Plan(e.Type, p, e, _dice);
            string name = null;
            TakeInfo take = default;
            bool has = plan != null && _bank.Pick(plan.Set, out name, out take);
            if (!has) return family.SampledOnly || (plan != null && plan.SampledOnly) ? when : Synth(chain, family.Type, p, when, gain);
            double end = PlayLayers(chain, plan, PlaySample(chain, name, take, plan, when, gain), when, gain);
            if (plan.Synth != null) end = Math.Max(end, Synth(chain, family.Type, plan.Synth, when, gain * plan.SynthGain));
            return end;
        }

        private double PlayLayers(AudioChain chain, SamplePlan plan, double end, double when, double gain)
        {
            if (plan.Extra == null) return end;
            double distance = chain.Distance;
            foreach (SamplePlan layer in plan.Extra)
            {
                if (!double.IsNaN(layer.Within) && distance > layer.Within) continue;
                if (_bank.Pick(layer.Set, out string name, out TakeInfo more)) end = Math.Max(end, PlaySample(chain, name, more, layer, when + layer.Delay, gain));
            }
            return end;
        }

        /// <summary>sampled.js playSample: where in the take it starts, its rate, how long, when, its fade and its peak; the cue, and the end it gives.</summary>
        private double PlaySample(AudioChain chain, string name, TakeInfo take, SamplePlan plan, double at, double gain)
        {
            double duration = take.Duration;
            double start = Math.Min(duration - 0.02, take.Offset + plan.Skip);
            bool fit = !double.IsNaN(plan.Fit) && plan.Fit != 0;
            double rate = fit ? plan.Rate * SoundMath.Clamp((duration - start) / plan.Fit, plan.FitLow, plan.FitHigh) : plan.Rate;
            double whole = (duration - start) / rate;
            double seconds = Math.Max(0.03, Math.Min(whole, double.IsNaN(plan.Seconds) ? whole : plan.Seconds) * (double.IsNaN(plan.Share) ? 1 : plan.Share));
            if (plan.FromEnd) start = Math.Max(start, duration - seconds * rate);
            double when = at + (fit && plan.FromEnd ? Math.Max(0, plan.Fit - seconds) : 0);
            double fade = Math.Min(plan.Fade, seconds * 0.6);
            double peak = Math.Max(0.0002, gain * plan.Trim);
            double stop = when + seconds + 0.005;
            Cues.Add(new AudioCue
            {
                Kind = AudioCueKind.Take, Chain = chain, Take = name, When = when, Offset = start, Rate = rate, Peak = peak, Seconds = seconds, Fade = fade,
                FadeAt = when + seconds - fade, Stop = stop, Lowpass = plan.Lowpass, FadeIn = plan.FadeIn > 0 ? Math.Min(plan.FadeIn, seconds * 0.4) : 0,
            });
            AddSource(chain, stop);
            return when + seconds + 0.01;
        }

        private static void AddSource(AudioChain chain, double stop)
        {
            chain.End = Math.Max(chain.End, stop);
            chain.Sources += 1;
        }

        /// <summary>
        /// A synth part (the family's play: sfx/*.js): its cue and the stops of its sources. A step's (the heel's thud and the ground's parts) are the
        /// page's to the sample; another family's (a sound with no take: not met in the flagship duel) are taken as half a second.
        /// </summary>
        private double Synth(AudioChain chain, string family, SoundParams p, double when, double gain)
        {
            var cue = new AudioCue { Kind = AudioCueKind.Synth, Chain = chain, Family = family, When = when, Gain = gain, Params = p };
            if (family == "step")
            {
                double seconds = p.Seconds;
                double stop = when + 0.002 + 0 + seconds + 0.02;
                int sources = 1;
                SoundFamilies.SurfaceParts(p.Surface, out double tap, out double knock, out bool grain, out bool squelch, out bool splash);
                if (tap > 0) { stop = Math.Max(stop, when + 0.004 + (0.001 + 0 + 0.018 + 0.02)); sources++; }
                if (knock > 0) { stop = Math.Max(stop, when + 0.0008 + 0 + 0.12 + 0.02); sources += 2; }
                if (tap > 0) { stop = Math.Max(stop, when + 0.03 + (0.01 + 0 + 0.05 + 0.02)); sources++; }
                if (grain)
                {
                    double length = Math.Max(1, Math.Floor(48000 * (seconds + 0.04)));
                    stop = Math.Max(stop, when + length / 48000 / 1 + 0.01);
                    sources++;
                }
                if (squelch || splash || p.Splash > 0) stop = Math.Max(stop, when + seconds + 0.2 + 0.01);
                cue.Stop = stop;
                cue.Sources = sources;
                cue.Ends = when + seconds + 0.25;
            }
            else
            {
                cue.Stop = when + 0.5;
                cue.Sources = 1;
                cue.Ends = when + 0.5;
            }
            Cues.Add(cue);
            chain.End = Math.Max(chain.End, cue.Stop);
            chain.Sources += cue.Sources;
            return cue.Ends;
        }

        // ---- what the game asks for by itself

        private void Owned(double now)
        {
            for (int i = 0; i < Own.Count; i++)
            {
                OwnSound own = Own[i];
                string name = own.Take;
                TakeInfo take = default;
                bool found = own.Take != null ? _bank.Take(own.Take, out take) : _bank.Pick(own.Set, out name, out take);
                double d = Ear.CircleDistance(Listener, own.X, own.Y, own.Z), atEar = Ear.LevelAtEar(own.Level, d, own.MapWide);
                AudioChain chain = found ? PlaceVoice(now, own.X, own.Y, own.Z, "effects", own.MapWide, atEar, true, false, 0, 0, 0) : null;
                if (chain == null) { OwnLost++; continue; }
                var plan = new SamplePlan { Trim = 1, Rate = own.Rate > 0 ? own.Rate : 1, Seconds = double.NaN, Fade = 0.05, Skip = 0, Lowpass = own.Lowpass };
                double when = now + 0.01 + Math.Max(0, own.After) + Math.Min(1.5, d / 343);
                chain.Ends = PlaySample(chain, name, take, plan, when, SoundMath.GainOfLevel(atEar));
                OwnPlayed++;
            }
            Own.Clear();
        }

        // ---- breathing (engine.js breathe)

        private void Breathe(List<AudioFighter> fighters, double now)
        {
            _wanted.Clear();
            AudioFighter player = null;
            foreach (AudioFighter f in fighters) if (f.Id == PlayerId) player = f;
            if (player != null && player.State != "out" && PlayerBreathes) _wanted.Add(player);
            _near.Clear();
            foreach (AudioFighter f in fighters)
            {
                if (f == player || f.Dormant || f.State == "out") continue;
                double d = Ear.CircleDistance(Listener, f.Head[0], f.Head[1], f.Head[2]);
                if (d < 7) _near.Add((f, d));
            }
            SoundMath.StableSort(_near, Nearer);
            for (int i = 0; i < _near.Count && i < 2; i++) _wanted.Add(_near[i].Fighter);
            foreach (AudioFighter f in _wanted)
            {
                if (!_breaths.TryGetValue(f.Id, out Breather breather))
                {
                    breather = new Breather { Next = now + _dice.Next(AudioDiceSite.Breathe) };
                    _breaths[f.Id] = breather;
                }
                if (now < breather.Next) continue;
                double exertion = f.Exertion;
                // sfx/voice.js breathParams
                double work = SoundMath.Clamp(exertion, 0, 1.5);
                double rate = 0.25 + 0.55 * Math.Min(1, work) + 0.2 * Math.Max(0, work - 1);
                double cycle = 1 / rate;
                double inSeconds = cycle * 0.38, outSeconds = cycle * 0.5;
                bool inhale = breather.Inhale;
                breather.Next = now + (inhale ? inSeconds : outSeconds) + 0.05;
                breather.Inhale = !inhale;
                if (!(exertion >= 0.67) || f.Machine) continue;
                double level = BreathLevel(work);
                double d = Math.Max(0.3, JsMath.Hypot(f.Head[0] - Listener.X, f.Head[1] - Listener.Y, f.Head[2] - Listener.Z));
                double atEar = level + 20 * JsMath.Log10(Math.Max(Ear.Floor, Listener.Makeup / d));
                AudioChain chain = PlaceVoice(now, f.Head[0], f.Head[1], f.Head[2], "voices", false, atEar, f == player, false, 0, 0, 0);
                if (chain == null) continue;
                SamplePlan plan = SamplePlans.BreathPlan(inSeconds, outSeconds, inhale, exertion, Cries.CrySex(f.Voice?.Sex), Cries.CryRate(f.Voice ?? new AudioVoice { Id = f.Id }));
                double gain = SoundMath.GainOfLevel(atEar);
                if (plan != null && _bank.Pick(plan.Set, out string name, out TakeInfo take)) chain.Ends = PlayLayers(chain, plan, PlaySample(chain, name, take, plan, now + 0.01, gain), now + 0.01, gain);
                else
                {
                    double seconds = inhale ? inSeconds : outSeconds;
                    var cue = new AudioCue { Kind = AudioCueKind.Synth, Chain = chain, Family = "breath", When = now + 0.01, Gain = gain, Stop = now + 0.01 + seconds + 0.05, Ends = now + 0.01 + seconds + 0.05, Sources = 1 };
                    Cues.Add(cue);
                    AddSource(chain, cue.Stop);
                    chain.Ends = cue.Ends;
                }
            }
            _gone.Clear();
            foreach (int id in _breaths.Keys)
            {
                bool kept = false;
                foreach (AudioFighter f in _wanted) if (f.Id == id) kept = true;
                if (!kept) _gone.Add(id);
            }
            foreach (int id in _gone) _breaths.Remove(id);
        }

        /// <summary>sfx/voice.js breathLevel: quiet until he works, heard from two thirds spent, gasping past it (dB at 1 m).</summary>
        private static double BreathLevel(double work)
        {
            if (work <= 0.67) return 24 + (30 - 24) * (work / 0.67);
            if (work <= 1)
            {
                double share = (work - 0.67) / (1 - 0.67);
                return 38 + (58 - 38) * JsMath.Pow(share, 1.4);
            }
            return 58 + (70 - 58) * Math.Min(1, (work - 1) / 0.5);
        }

        // ---- the ambience (ambience.js update)

        private void AmbienceUpdate(double when, double dt)
        {
            for (int bed = 0; bed < AmbiencePlan.Beds.Length; bed++)
            {
                double level = Ambience.Level(bed);
                double gain = !double.IsInfinity(level) && !double.IsNaN(level) ? SoundMath.GainOfLevel(level) : 0;
                BedGain[bed] = BedRecorded[bed] ? gain * BedMatch[bed] : 0;
            }
            _birdClock -= dt;
            if (_birdClock <= 0 && Ambience.Birds > 0)
            {
                _birdClock = (-JsMath.Log(1 - _dice.Next(AudioDiceSite.Ambience)) * 60) / Ambience.Birds;
                double angle = _dice.Next(AudioDiceSite.Ambience) * 2 * Math.PI;
                double distance = 15 + _dice.Next(AudioDiceSite.Ambience) * 30;
                double x = Listener.CircleX + JsMath.Cos(angle) * distance;
                double y = Listener.CircleY + 6 + _dice.Next(AudioDiceSite.Ambience) * 10;
                double z = Listener.CircleZ + JsMath.Sin(angle) * distance;
                AudioChain chain = PlaceVoice(when, x, y, z, "ambience", true, 40, false, false, 0, 0, 0);
                double gain = SoundMath.GainOfLevel(78 + 20 * JsMath.Log10(1 / distance));
                bool call = _bank.Pick("bird", out string name, out TakeInfo take);
                if (chain != null && call)
                {
                    var plan = new SamplePlan { Trim = 1, Rate = 0.9 + _dice.Next(AudioDiceSite.Ambience) * 0.2, Seconds = double.NaN, Fade = 0.1, Skip = 0 };
                    PlaySample(chain, name, take, plan, when, gain);
                }
                else if (chain != null)
                {
                    var cue = new AudioCue { Kind = AudioCueKind.Synth, Chain = chain, Family = "bird", When = when, Gain = gain, Stop = when + 1, Ends = when + 1, Sources = 1 };
                    Cues.Add(cue);
                    AddSource(chain, cue.Stop);
                }
            }
        }
    }
}
