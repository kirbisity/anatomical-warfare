// Slice B2 part 2: the EXPR block (exprrecord.mjs exprFrame and writeExpr): a man's battle expression (faceexpr.js createExpression,
// stepExpression: what his face shows of what is happening to him, eased, and the face's own life on top) and the face rig's targets
// (face.js update's lid, mouth, brow, flush and the head's damage, offsets zero), made from the bout through the contract (IBoutView.MoodOf).
// Purely what is drawn: nothing here touches the fight, and its draws are the face's own hash (expressionHash), never the simulation's.
// The page's constants these read are held here, typed (faceexpr.js FACE_EXPRESSION's parts, exprrecord.mjs FACE, ai.js AI.panic.perKnockdown:
// hurtShare's); the harness carries the JS's own beside every fight and Sim/Tests/Frames compares them.
// The orders (world.commands and world.groupCommands: command.js orderOver and faceexpr.js orderGiven, an order over his side or his arm, an
// order he gave; fighter.commandArm) are read through the contract (IBoutView.Orders, IFighterView.CommandArm: FaceCensusGap). Read as the
// source's absent value: the voices the page's sound engine notes (faceexpr.js noteVoice: none in a recording, which has no sound engine).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Frames
{
    /// <summary>faceexpr.js createExpression's micro-expression under way: its channel, its age, how long it holds, its peak.</summary>
    public sealed class HrplMicro
    {
        public string Kind;
        public double Age;
        public double Seconds;
        public double Peak;
    }

    /// <summary>faceexpr.js createExpression's state (a man's face between frames): its draws, its clock, the weights, the drift's waves, the micro-expression, the voice.</summary>
    public sealed class HrplFaceState
    {
        public double Seed;
        public double Draws;
        public double Clock;
        /// <summary>The weights in EXPRESSION_CHANNELS' order (HrplFace.Channels()).</summary>
        public readonly double[] Weights = new double[10];
        /// <summary>Each idle channel's two waves (IDLE_CHANNELS' order): [period, phase] each.</summary>
        public readonly double[][][] Waves = new double[5][][];
        public HrplMicro Micro;
        public double MicroIn;
        public double VoiceAt = double.NegativeInfinity;
        public double VoiceUntil = double.NegativeInfinity;
        public double VoiceStrength;
        public string VoiceKind;
        /// <summary>The serial of the last order he gave whose shout was begun (null: none).</summary>
        public double? OrderSerial;
        public bool FearParts;

        /// <summary>createExpression's `draw`: expressionHash(seed, state.draws++).</summary>
        public double Draw() => HrplFace.ExpressionHash(Seed, Draws++);
    }

    /// <summary>exprrecord.mjs rigTargets: { lid, mouth, brow, flush, damage }.</summary>
    public struct HrplRigTargets
    {
        public double Lid;
        public double Mouth;
        public double Brow;
        public double Flush;
        public double Damage;
    }

    /// <summary>
    /// The orders the face reads, which the census lacked until CENSUS-3c (world.commands, world.groupCommands, fighter.commandArm) and the producer
    /// stood in for with the source's absent values; read now through the contract (IBoutView.Orders, IFighterView.CommandArm: B2-3, the tripwire's
    /// end). The names stay the stand-ins' (Sim/Tests/Frames/FrameCensusTests reads them on a world without orders, as it reads EventCensusGap.Big).
    /// </summary>
    public static class FaceCensusGap
    {
        /// <summary>command.js orderOver(world, corner, arm)?.kind: the arm's order (none for 'all'), else the side's; null for none (or no bout).</summary>
        public static string OrderOverKind(IBoutView bout, string corner, string arm)
        {
            if (bout == null) return null;
            IOrderView order = (arm == "all" ? null : bout.Orders.OfArm(corner, arm)) ?? bout.Orders.OfSide(corner);
            return order?.Kind;
        }

        /// <summary>
        /// faceexpr.js orderGiven(world, fighter): the order he gave, his side's whole or an arm's of a higher serial, the arms walked as the source
        /// walks them (IOrdersView.OfArms); false for none (or no bout).
        /// </summary>
        public static bool OrderGiven(IBoutView bout, IFighterView man, out double serial, out double since)
        {
            serial = 0;
            since = 0;
            if (bout == null) return false;
            IOrderView found = null;
            IOrderView own = bout.Orders.OfSide(man.Side);
            if (own != null && own.By == man.Id) found = own;
            IReadOnlyList<IOrderView> arms = bout.Orders.OfArms(man.Side);
            for (int i = 0; i < arms.Count; i++)
            {
                if (arms[i].By == man.Id && (found == null || arms[i].Serial > found.Serial)) found = arms[i];
            }
            if (found == null) return false;
            serial = found.Serial;
            since = found.Since;
            return true;
        }

        /// <summary>fighter.commandArm (command.js groupOf sets it): null for undefined (or no man).</summary>
        public static string CommandArm(IFighterView man) => man?.CommandArm;
    }

    public static class HrplFace
    {
        /// <summary>exprrecord.mjs EXPR_BYTES.</summary>
        public const int Bytes = 15;

        /// <summary>faceexpr.js EXPRESSION_CHANNELS.</summary>
        public static string[] Channels() => new[] { "fury", "fear", "shout", "pain", "calm", "frown", "press", "smirk", "jawLeft", "jawRight" };

        /// <summary>faceexpr.js IDLE_CHANNELS (the last five of the channels).</summary>
        public static string[] IdleChannels() => new[] { "frown", "press", "smirk", "jawLeft", "jawRight" };

        private const int Fury = 0, Fear = 1, Shout = 2, Pain = 3, Calm = 4, FirstIdle = 5;

        // ---- FACE_EXPRESSION (faceexpr.js), the parts read ----
        public const double RunFrom = 2.2, RunFull = 4.5, RunWithin = 30, RunUnordered = 0.7;
        public const double FuryBase = 0.35, FuryAdrenaline = 0.65, FuryAlone = 0.3, FuryRage = 0.7;
        public const double FearFrom = 0.15, FearFull = 0.8, FearPanicked = 0.8, FearShock = 1;
        public const double PainSeconds = 0.9, PainWounds = 0.6, PainShock = 0.8, PainMask = 0.6;
        public const double VoiceOrderSeconds = 0.9, VoiceCallSeconds = 1, VoiceStale = 0.5;
        public const double MostFury = 0.6, MostFear = 0.55, MostShout = 0.8, MostPain = 0.55;
        public const double DriftAmplitude = 0.07;
        public const double MicroBusy = 0.7;
        public const double FearParts = 0.5;

        public static double[] DriftPeriods() => new[] { 4.0, 13 };
        public static double[] MicroEvery() => new[] { 3.0, 9 };
        public static double[] MicroSeconds() => new[] { 0.45, 1.1 };
        public static double[] MicroPeak() => new[] { 0.25, 0.45 };
        public static string[] MicroKinds() => new[] { "frown", "press", "jawLeft", "jawRight", "smirk" };

        /// <summary>FACE_EXPRESSION.voice.strength[kind], or null for a kind it has not.</summary>
        public static double? VoiceStrengthOf(string kind)
        {
            switch (kind)
            {
                case "order": return 1;
                case "call": return 1;
                case "scream": return 0.9;
                case "hurt": return 0.7;
                case "fear": return 0.8;
                case "dying": return 0.7;
                case "moan": return 0.4;
                case "gag": return 0.5;
                default: return null;
            }
        }

        /// <summary>FACE_EXPRESSION.ease[channel] (rise, fall), `idle`'s for the idle channels.</summary>
        public static double[] Ease(int channel)
        {
            switch (channel)
            {
                case Fury: return new[] { 0.35, 0.8 };
                case Fear: return new[] { 0.5, 1.2 };
                case Shout: return new[] { 0.05, 0.2 };
                case Pain: return new[] { 0.06, 0.5 };
                case Calm: return new[] { 0.8, 0.3 };
                default: return new[] { 0.15, 0.3 };
            }
        }

        // ---- exprrecord.mjs FACE, ai.js AI.panic.perKnockdown ----
        public const double WinceSeconds = 0.45, LidWidest = -0.25;
        public const double PerKnockdown = 0.22;

        // ---- faceexpr.js ----

        private static double Clamp(double value) => value < 0 ? 0 : value > 1 ? 1 : value;

        private static double Ramp(double value, double from, double full) => Clamp((value - from) / (full - from));

        private static double Lerp(double[] range, double share) => range[0] + (range[1] - range[0]) * share;

        /// <summary>faceexpr.js expressionHash: a hash of a seed and a counter to [0, 1) (Math.imul, `>>>`).</summary>
        public static double ExpressionHash(double seed, double counter)
        {
            int h = unchecked((Js.ToInt32(seed) ^ (int)0x9e3779b9u) * (int)0x85ebca6bu) ^ unchecked(Js.ToInt32(counter) * (int)0xc2b2ae35u);
            h ^= (int)((uint)h >> 16);
            h = unchecked(h * 0x7feb352d);
            h ^= (int)((uint)h >> 15);
            h = unchecked(h * (int)0x846ca68bu);
            h ^= (int)((uint)h >> 16);
            return (uint)h / 4294967296.0;
        }

        /// <summary>faceexpr.js createExpression(seed).</summary>
        public static HrplFaceState Create(double seed)
        {
            var state = new HrplFaceState { Seed = seed };
            for (int idle = 0; idle < 5; idle++)
            {
                state.Waves[idle] = new double[2][];
                for (int wave = 0; wave < 2; wave++)
                {
                    double period = Lerp(DriftPeriods(), state.Draw());
                    double phase = state.Draw() * Math.PI * 2;
                    state.Waves[idle][wave] = new[] { period, phase };
                }
            }
            state.MicroIn = Lerp(MicroEvery(), state.Draw());
            state.FearParts = state.Draw() < FearParts;
            return state;
        }

        /// <summary>faceexpr.js startVoice.</summary>
        private static void StartVoice(HrplFaceState state, string kind, double at, double seconds)
        {
            state.VoiceAt = at;
            state.VoiceUntil = at + seconds;
            state.VoiceKind = kind;
            state.VoiceStrength = VoiceStrengthOf(kind) ?? 1;
        }

        /// <summary>faceexpr.js hearVoice: an order he gave (none in the census) or a voice the sound engine noted (none in a recording).</summary>
        private static void HearVoice(HrplFaceState state, IBoutView bout, IFighterView man)
        {
            double time = bout.Time;
            if (FaceCensusGap.OrderGiven(bout, man, out double serial, out double since) && serial != state.OrderSerial)
            {
                state.OrderSerial = serial;
                if (time - since < VoiceStale) StartVoice(state, "order", since, VoiceOrderSeconds);
            }
        }

        /// <summary>faceexpr.js chargeShare: how much he is charging (0..1).</summary>
        public static double ChargeShare(IBoutView bout, IFighterView man)
        {
            IMoodView mood = bout.MoodOf(man);
            if (man.Condition != "up" || mood.Panicked || mood.Crawling) return 0;
            if (mood.Rushing || (mood.ChargeUntil.HasValue && bout.Time < mood.ChargeUntil.Value)) return 1;
            if (!((mood.NearestFoe ?? double.PositiveInfinity) < RunWithin) || man.Velocities == null) return 0;
            double vx = man.Velocities[P.Pelvis * 3];
            double vz = man.Velocities[P.Pelvis * 3 + 2];
            double running = Ramp(JsMath.Hypot(vx, vz), RunFrom, RunFull);
            string arm = man.RidingId != null ? "horse" : FaceCensusGap.CommandArm(man) ?? "foot";
            double charging = JsRecord.Number(man.Rig.Inputs, "charging") ?? 1;
            bool ordered = FaceCensusGap.OrderOverKind(bout, man.Side, arm) == "charge" || charging > 1;
            return ordered ? running : running * RunUnordered;
        }

        /// <summary>faceexpr.js situationTargets: fury, fear, shout, pain (each capped by FACE_EXPRESSION.most), before easing.</summary>
        public static double[] SituationTargets(HrplFaceState state, IBoutView bout, IFighterView man)
        {
            double time = bout.Time;
            IMoodView mood = bout.MoodOf(man);
            double adrenaline = Clamp(mood.Adrenaline ?? 0);
            if (man.Condition == "out") return new double[] { 0, 0, 0, 0 };
            double shock = mood.MaimFear(time) ?? 0;
            double fear = Ramp(mood.Fear ?? 0, FearFrom, FearFull);
            if (mood.Panicked) fear = Js.Max(fear, FearPanicked);
            fear = Clamp(Js.Max(fear, FearShock * shock));
            double charge = ChargeShare(bout, man);
            double raging = mood.RageUntil.HasValue && time < mood.RageUntil.Value ? 1 : 0;
            double fury = Clamp(Js.Max(Js.Max(charge * (FuryBase + FuryAdrenaline * adrenaline), FuryAlone * adrenaline), FuryRage * raging) * (1 - fear));
            double lastHit = double.NegativeInfinity;
            IReadOnlyList<double> hitAt = man.HitAt;
            if (hitAt != null) for (int index = 0; index < hitAt.Count; index++) if (hitAt[index] > lastHit) lastHit = hitAt[index];
            double since = time - lastHit;
            double blow = since >= 0 && since < PainSeconds ? 1 - since / PainSeconds : 0;
            double hurt = Js.Min(1, Js.Max(mood.BodyHarm ?? 0, PerKnockdown * mood.Knockdowns));
            double pain = Clamp(Js.Max(Js.Max(blow, PainWounds * hurt), PainShock * shock) * (1 - PainMask * adrenaline));
            HearVoice(state, bout, man);
            double fleeing = mood.ScreamAt.HasValue && time >= mood.ScreamAt.Value && time < mood.ScreamUntil.Value ? VoiceStrengthOf("scream").Value : 0;
            double shout = Js.Max(time >= state.VoiceAt && time < state.VoiceUntil ? state.VoiceStrength : 0, fleeing);
            return new[] { fury * MostFury, fear * MostFear, shout * MostShout, pain * MostPain };
        }

        /// <summary>faceexpr.js driftOf: the slow drift of an idle channel at the state's clock.</summary>
        private static double DriftOf(HrplFaceState state, int idle)
        {
            double sum = 0;
            double[][] waves = state.Waves[idle];
            for (int w = 0; w < waves.Length; w++) sum += JsMath.Sin(state.Clock / waves[w][0] * Math.PI * 2 + waves[w][1]);
            return DriftAmplitude * (0.5 + 0.25 * sum);
        }

        /// <summary>faceexpr.js microNow: the micro-expression's channel and weight now, or null (`kind` null); the next drawn when due.</summary>
        private static string MicroNow(HrplFaceState state, double dt, out double weight)
        {
            weight = 0;
            if (state.Micro == null)
            {
                state.MicroIn -= dt;
                if (state.MicroIn > 0) return null;
                string[] kinds = MicroKinds();
                string kind = kinds[(int)Js.Min(kinds.Length - 1, Math.Floor(state.Draw() * kinds.Length))];
                double seconds = Lerp(MicroSeconds(), state.Draw());
                double peak = Lerp(MicroPeak(), state.Draw());
                state.Micro = new HrplMicro { Kind = kind, Age = 0, Seconds = seconds, Peak = peak };
                state.MicroIn = Lerp(MicroEvery(), state.Draw());
            }
            HrplMicro micro = state.Micro;
            micro.Age += dt;
            if (micro.Age >= micro.Seconds)
            {
                state.Micro = null;
                return null;
            }
            weight = micro.Peak * JsMath.Pow(JsMath.Sin(Math.PI * micro.Age / micro.Seconds), 2);
            return micro.Kind;
        }

        /// <summary>faceexpr.js easeToward.</summary>
        private static double EaseToward(double current, double target, double dt, double[] ease) =>
            current + (target - current) * (1 - JsMath.Exp(-dt / (target > current ? ease[0] : ease[1])));

        /// <summary>faceexpr.js stepExpression: one step of a man's face (none for dt not above 0).</summary>
        public static void Step(HrplFaceState state, IBoutView bout, IFighterView man, double dt)
        {
            if (!(dt > 0)) return;
            state.Clock += dt;
            double[] situation = SituationTargets(state, bout, man);
            var targets = new double[10];
            for (int i = 0; i < 4; i++) targets[i] = situation[i];
            double busy = Js.Max(Js.Max(Js.Max(targets[Fury] / MostFury, targets[Fear] / MostFear), targets[Shout] / MostShout), targets[Pain] / MostPain);
            targets[Calm] = man.Condition == "out" ? 0 : 1 - busy;
            bool alive = man.Condition != "out";
            double microWeight = 0;
            string micro = alive ? MicroNow(state, dt, out microWeight) : null;
            double room = 1 - MicroBusy * busy;
            string[] idle = IdleChannels();
            for (int i = 0; i < idle.Length; i++) targets[FirstIdle + i] = alive ? DriftOf(state, i) + (micro == idle[i] ? microWeight * room : 0) : 0;
            for (int channel = 0; channel < 10; channel++) state.Weights[channel] = Clamp(EaseToward(state.Weights[channel], targets[channel], dt, Ease(channel)));
        }

        // ---- exprrecord.mjs ----

        /// <summary>
        /// exprrecord.mjs rigTargets (face.js update :705-:725, offsets zero; the blink and the gaze left out). `t`: the game's tables, for the breath's
        /// quickening in an overdraft (WORLD.overdraft.breath.quicken: the multiplier is the game's, the depth the engine's).
        /// </summary>
        public static HrplRigTargets RigTargets(Tables t, IBoutView bout, IFighterView man)
        {
            double time = bout.Time;
            IMoodView mood = bout.MoodOf(man);
            double sinceHit = time - man.HitAt[P.Head];
            double wince = sinceHit >= 0 && sinceHit < WinceSeconds ? 1 - sinceHit / WinceSeconds : 0;
            bool out_ = man.Condition == "down" || man.Condition == "out";
            double stunned = mood.Stun > 0 ? 1 : 0;
            double punching = man.Move != null ? 1 : 0;
            double quicken = t.Config.World.Overdraft.Breath.Quicken * (mood.OverdraftDepth ?? 0);
            double panting = Js.Max(0, 0.45 - man.Stamina) * 2 * (0.6 + 0.4 * JsMath.Sin(time * Math.PI * 1.7 * (1 + quicken)));
            double lid = 0.1 * punching + 0.75 * wince + 0.45 * stunned + 0;
            if (out_) lid = 1;
            double mouth = out_ ? 0.6 : Js.Max(0, Js.Min(1, Js.Min(1, 0.9 * wince + panting + 0.3 * stunned) * (punching != 0 ? 0.2 : 1) + 0));
            double brow = Js.Max(-1, Js.Min(1, Js.Min(1, 0.8 * wince + 0.5 * punching) - 0.6 * stunned + 0));
            bool neck = false;
            foreach (string bone in man.BrokenBones) if (bone == "neck") neck = true; // js-for-of
            double damage = Js.Min(1, Js.Max(Js.Max((mood.ConcussionShare ?? 0) + mood.Knockdowns * 0.25, mood.HeadDamage ?? 0), neck ? 1 : 0));
            double flush = Js.Min(1, (1 - man.Stamina) * 0.7 + damage * 0.5 + 0);
            return new HrplRigTargets { Lid = Js.Max(LidWidest, Js.Min(1, lid)), Mouth = mouth, Brow = brow, Flush = flush, Damage = damage };
        }

        private static double Unit8(double v) => Js.Round(Js.Min(1, Js.Max(0, v)) * 255);

        private static double Signed8(double v) => Js.Round(Js.Min(1, Js.Max(-1, v)) * 127);

        /// <summary>exprrecord.mjs exprFrame then writeExpr: the state stepped by dt (none at frame 0), its ten weights and the rig's five targets.</summary>
        public static void WriteFrame(HrplWriter out_, Tables t, IBoutView bout, HrplFaceState state, int fighter, double dt)
        {
            IFighterView man = bout.Men[fighter];
            if (dt > 0) Step(state, bout, man, dt);
            HrplRigTargets rig = RigTargets(t, bout, man);
            for (int channel = 0; channel < 10; channel++) out_.U8(Unit8(state.Weights[channel]));
            out_.U8(Unit8(rig.Lid));
            out_.U8(Unit8(rig.Mouth));
            out_.I8(Signed8(rig.Brow));
            out_.U8(Unit8(rig.Flush));
            out_.U8(Unit8(rig.Damage));
        }
    }
}
