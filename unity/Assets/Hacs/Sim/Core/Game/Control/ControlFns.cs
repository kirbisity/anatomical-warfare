// src/control.js's functions that call nothing unported (slice B1a), in the source's order, line for line. The player's side of the seam
// (Hacs.Game.Control): it reads the engine (the moves, the gait, the terrain, the armour's gaps, the AI's ring), the engine never reads it. Its tables are
// ControlTables (gen-control.mjs), `c` here: the module's CONTROL, MOVE_KEYS, ATTACK_PAD and MOVE_NAMES.
// Waiting (B1b, scratchpad b1a/census.md): foeNear, facesFoe, dropsAhead, runStep, keepsRoom, steer, rideStick, chooseAttack, attackMark, chargeTarget,
// lockCandidate, finishOnAttack, askExecution, carryOutExecution, lowOnAttack, swingAt, chargeOrder, autoCharge, attack, padReach, runStrikeWaits,
// padAttack, closingBy, continueCombo, pressHeld, goPin, evasionFor, defend, horseAction, holder, looseNearby, kitStandNear, contextAction, playerCrawl,
// toggleCrawl, crawlReady, steepUnder, doAction, goClinch, goPickUp, directFighter.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Control
{
    /// <summary>control.js:200 stickPace's `{ pace, running, run }`.</summary>
    public sealed class StickPace
    {
        public double Pace;
        public bool Running;
        public double Run;
    }

    /// <summary>A place on the attack pad (control.js:557 `{ move, x, y }`).</summary>
    public sealed class PadPlace
    {
        public string Move;
        public double X;
        public double Y;
    }

    /// <summary>control.js:563 attackAt's `{ move, zone }`.</summary>
    public sealed class PadAttack
    {
        public string Move;
        public string Zone;
    }

    /// <summary>control.js:625 moveName's `{ name, gloss }`.</summary>
    public sealed class MoveNaming
    {
        public string Name;
        public string Gloss;
    }

    /// <summary>control.js:655 attackWhere's `{ height, side, arrow }`.</summary>
    public sealed class AttackWhereWords
    {
        public string Height;
        public string Side;
        public string Arrow;
    }

    /// <summary>control.js:792 tapAround's `{ side, over, off }`.</summary>
    public sealed class TapSpot
    {
        public double Side;
        public bool Over;
        public bool Off;
    }

    /// <summary>A scored attack of chooseAttack (control.js:712, :755 `{ name, score, reaches, spec }`), as comboAfter reads it.</summary>
    public sealed class ScoredAttack
    {
        public string Name;
        public double Score;
        public bool Reaches;
        public MoveSpec Spec;
    }

    public static partial class ControlFns
    {
        private static MoveSpec MoveOf(Tables t, string name) => name != null && t.Moves.All.TryGetValue(name, out MoveSpec spec) ? spec : null;

        private static double[] Pelvis(Fighter fighter) => Fighters.Point(fighter.X, P.Pelvis);

        // ---- control.js:166 newOrders -------------------------------------------------------------------------------------------------------

        /// <summary>A fresh set of orders: no one locked, nothing held, nothing asked.</summary>
        public static ControlOrders NewOrders() => new ControlOrders();

        // ---- control.js:176 keyStick --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The movement keys held (w a s d and the arrows) as a stick: a way on the floor taken from the camera's own axes (`ahead`, `right`), at the walk's
        /// full throw, or a run with `running` (at `throttle` of the run's throw); null when none are held or they cancel out.
        /// </summary>
        public static ControlStickInput KeyStick(ControlTables c, IEnumerable<string> held, double[] ahead, double[] right, bool running = false, double throttle = 1)
        {
            double along = 0;
            double across = 0;
            foreach (string key in held) // js-for-of
            {
                double forward = 0, side = 0;
                if (key != null && c.MoveKeys.TryGetValue(key, out double[] pair))
                {
                    forward = pair[0];
                    side = pair[1];
                }
                along += forward;
                across += side;
            }
            double[] way = { ahead[0] * along + right[0] * across, ahead[1] * along + right[1] * across };
            double length = JsMath.Hypot(way[0], way[1]);
            if (length < 1e-6) return null;
            ControlStick stick = c.Control.Stick;
            double run = stick.RunFrom + (1 - stick.RunFrom) * Js.Max(0, Js.Min(1, throttle));
            return new ControlStickInput { Dir = new[] { way[0] / length, way[1] / length }, Amount = running ? run : stick.FullFrom };
        }

        // ---- control.js:200 stickPace -------------------------------------------------------------------------------------------------------

        /// <summary>The stick's throw (0..1) as footwork: a pace (0..1, the walk's), whether to run, and how far into the run's range.</summary>
        public static StickPace StickPace(ControlTables c, double amount)
        {
            ControlStick spec = c.Control.Stick;
            if (amount < spec.DeadZone) return new StickPace { Pace = 0, Running = false, Run = 0 };
            double share = Js.Min(1, (amount - spec.DeadZone) / (spec.FullFrom - spec.DeadZone));
            bool running = amount >= spec.RunFrom;
            return new StickPace { Pace = spec.WalkFrom + (1 - spec.WalkFrom) * share, Running = running, Run = running ? Js.Min(1, (amount - spec.RunFrom) / (1 - spec.RunFrom)) : 0 };
        }

        // ---- control.js:212 runShare --------------------------------------------------------------------------------------------------------

        /// <summary>His run at a stick's run share (0..1) as a share of his sprint: from a jog at the run's threshold to his sprint at full throw.</summary>
        public static double RunShare(World world, Fighter fighter, double share)
        {
            double top = GaitFns.RunSpeed(world, fighter, true);
            if (top <= 0) return 0;
            double jog = Js.Min(top, GaitFns.JogSpeed(world, fighter));
            return (jog + (top - jog) * Js.Max(0, Js.Min(1, share))) / top;
        }

        // ---- control.js:222 keyThrottle -----------------------------------------------------------------------------------------------------

        /// <summary>The Shift key's run throttle (0..1) after holding it `held` s: the pedal pressed further the longer it is held.</summary>
        public static double KeyThrottle(ControlTables c, double held)
        {
            ControlKeys spec = c.Control.KeyRamp;
            return Js.Min(1, spec.RunStart + (1 - spec.RunStart) * Js.Max(0, held) / spec.RampSeconds);
        }

        // ---- control.js:231 walkPace --------------------------------------------------------------------------------------------------------

        /// <summary>The pace (m/s) of his free walk at the stick's throw: the slowest walk at the dead zone, his easy walk at `fullFrom`, his fastest at `runFrom`.</summary>
        public static double WalkPace(ControlTables c, World world, Fighter fighter, double amount)
        {
            ControlStick spec = c.Control.Stick;
            double slowest = world.Tables.Config.World.Gait.Walk.Slowest;
            double easy = Js.Max(slowest, GaitFns.PreferredWalk(world, fighter));
            double fastest = Js.Max(easy, GaitFns.JogSpeed(world, fighter));
            if (amount <= spec.FullFrom) return slowest + (easy - slowest) * Js.Max(0, (amount - spec.DeadZone) / (spec.FullFrom - spec.DeadZone));
            return easy + (fastest - easy) * Js.Min(1, (amount - spec.FullFrom) / (spec.RunFrom - spec.FullFrom));
        }

        // ---- control.js:241 holdDistance ----------------------------------------------------------------------------------------------------

        /// <summary>Where he wants to stand from his man: the edge of his reach, or with a gun room to raise it.</summary>
        public static double HoldDistance(ControlTables c, Tables t, Fighter fighter, Fighter opponent)
        {
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            StyleRanged gun = style?.Ranged != null && (fighter.Weapon?.Held ?? false) && fighter.Weapon.Spent != true ? style.Ranged : null;
            if (gun != null) return Js.Max(gun.Flee ?? 3, (gun.Close ?? double.NaN) + c.Control.Hold.GunRoom);
            return Wounding.ReachOf(fighter) + opponent.Body.Lengths.HeadRadius - c.Control.Hold.Inside;
        }

        // ---- control.js:282 cannotRun -------------------------------------------------------------------------------------------------------

        /// <summary>What stops a run: not on his feet, hurt, reeling, on a horse, held, or at some work with his hands.</summary>
        public static bool CannotRun(Fighter fighter) =>
            fighter.State != "up" || fighter.Pain != null || fighter.Crawling == true || fighter.Netted != null || fighter.Mount != null || fighter.Clinch != null
            || fighter.Pin != null || fighter.Pickup != null || fighter.Stagger > 0 || fighter.Dazed > 0;

        // ---- control.js:288 breakRun --------------------------------------------------------------------------------------------------------

        /// <summary>A guard or action made outside the orders (a key): the run held on the stick stops until the stick is eased off.</summary>
        public static void BreakRun(ControlOrders orders) => orders.RunBroken = true;

        // ---- control.js:307 windedLatch -----------------------------------------------------------------------------------------------------

        /// <summary>Whether he is winded for a run: below `windedBelow` he is, and stays so (`winded`, the latch) until back to `recoveredTo`.</summary>
        public static bool WindedLatch(ControlTables c, Fighter fighter, bool winded)
        {
            if (fighter.Stamina < c.Control.Run.WindedBelow) return true;
            if (fighter.Stamina >= c.Control.Run.RecoveredTo) return false;
            return winded;
        }

        // ---- control.js:314 payRun ----------------------------------------------------------------------------------------------------------

        /// <summary>What a step of his run mode costs him (CONTROL.run.staminaPerSecond, over his aerobic): in proportion to his speed over his sprint.</summary>
        public static void PayRun(ControlTables c, Fighter fighter, double dt) =>
            fighter.Stamina = Js.Max(0, fighter.Stamina - c.Control.Run.StaminaPerSecond * Js.Max(0, Js.Min(1, fighter.Move)) * dt / (fighter.Body.Aerobic ?? double.NaN));

        // ---- control.js:418 ridesRing -------------------------------------------------------------------------------------------------------

        /// <summary>Whether a rider rides the ring round his man: a bow or gun in his hands, his man up.</summary>
        public static bool RidesRing(Fighter fighter, Fighter opponent) =>
            fighter.Mount != null && (fighter.Weapon?.Held ?? false) && fighter.Weapon.Spec?.Ranged == true && opponent?.State == "up";

        // ---- control.js:428 circleStick -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The heading of the player's ring round his man, from the stick's way `dir` ([x, z] on the floor), the horse at `me` ([x, z]) heading `yaw`, the man
        /// at `man` ([x, z]). Keeps the ring in `orders.circle`. `spec`: CONTROL.ride.circle when null (the source's default). Pure but for `orders.circle`.
        /// </summary>
        public static double CircleStick(ControlTables c, AiData d, ControlOrders orders, int target, double[] me, double[] man, double[] dir, double yaw, double dt, ControlRideCircle spec = null)
        {
            spec ??= c.Control.Ride.Circle;
            double[] to = { man[0] - me[0], man[1] - me[1] };
            double apart = JsMath.Hypot(to[0], to[1]);
            if (apart == 0 || double.IsNaN(apart)) apart = 1e-6;
            double[] unit = { to[0] / apart, to[1] / apart };
            // The way round with him on the left (turn +1): a quarter turn clockwise of the way to him.
            double[] round = { -unit[1], unit[0] };
            double across = dir[0] * round[0] + dir[1] * round[1];
            double along = dir[0] * unit[0] + dir[1] * unit[1];
            if (orders.Circle == null || orders.Circle.Target != target)
            {
                double going = JsMath.Cos(yaw) * round[0] - JsMath.Sin(yaw) * round[1];
                orders.Circle = new ControlCircle { Target = target, Radius = Js.Max(spec.From, Js.Min(spec.To, apart)), Turn = going < 0 ? -1 : 1 };
            }
            ControlCircle circle = orders.Circle;
            if (Math.Abs(across) >= spec.SideFrom) circle.Turn = Js.Sign(across);
            if (Math.Abs(along) >= spec.AlongFrom) circle.Radius = Js.Max(spec.Least, Js.Min(spec.Most, circle.Radius - along * spec.Rate * dt));
            return RidingFns.RingHeading(d, JsMath.Atan2(-unit[1], unit[0]), apart, circle.Radius, circle.Turn, spec.Inward, spec.Approach);
        }

        // ---- control.js:520 clampPad, :523 padPlace -----------------------------------------------------------------------------------------

        private static double ClampPad(double value) => Js.Max(-0.95, Js.Min(0.95, value));

        /// <summary>Where on the pad a move sits: [x, y], or null for one the pad does not throw (the clinch: the special button).</summary>
        private static double[] PadPlaceOf(ControlTables c, MoveSpec spec)
        {
            AttackPadTable pad = c.AttackPad;
            if (spec.Kind == "rush") return (double[])pad.Rush.Clone();
            if (spec.Kind == "shoot") return (double[])pad.Shoot.Clone();
            if (spec.Kind != "strike") return null;
            double side = spec.Limb != null && spec.Limb.Length > 0 && spec.Limb[0] == 'l' ? 1 : -1;
            if (spec.Path == "blade")
            {
                // (A thrust angled in from a side, moves.js tapAngled: on that side of the middle.)
                if (spec.Mode == "thrust" || spec.From == null) return new[] { pad.Thrust[0] + (spec.Angled ?? 0) * pad.Angled, pad.Thrust[1] };
                // (+z, his left: which side of the screen that is, the pad says, HostPad.ViewSign.)
                return new[] { ClampPad(spec.From.Hand[2] * pad.SwingSide), ClampPad((spec.From.Hand[1] - pad.SwingMiddle) * pad.SwingHeight) };
            }
            if (spec.Path == "roundhouse")
            {
                double[] kick = spec.Zones.Length == 1 && spec.Zones[0] == "legs" ? pad.LowKick : pad.Kick;
                return new[] { kick[0] * side, kick[1] };
            }
            double[] place = spec.Path != null && pad.Paths.TryGetValue(spec.Path, out double[] found) ? found : new[] { 0.5, 0 };
            return new[] { place[0] * side, place[1] };
        }

        // ---- control.js:543 attackLayout ----------------------------------------------------------------------------------------------------

        /// <summary>The pad of a style: each of its attacks and its place, spread so that none hides another.</summary>
        public static List<PadPlace> AttackLayout(ControlTables c, Tables t, string styleKey)
        {
            var pad = new List<PadPlace>();
            if (Arms.StyleOf(t, styleKey) == null) return pad;
            double apart = c.AttackPad.Apart;
            // (With the blows from the other side made for the player: moves.js tapAttacks.)
            foreach (string name in t.Moves.TapAttacks(styleKey)) // js-for-of
            {
                MoveSpec spec = MoveOf(t, name);
                double[] place = spec != null ? PadPlaceOf(c, spec) : null;
                if (place == null) continue;
                // Too near one already placed: moved aside, then down, until it has room.
                for (int tries = 0; tries < 12 && Crowded(pad, place, apart); tries += 1)
                {
                    place[0] = ClampPad(place[0] + (place[0] >= 0 ? 1 : -1) * apart * (tries % 2 == 0 ? 1 : -2));
                    if (tries % 4 == 3) place[1] = ClampPad(place[1] - apart);
                }
                pad.Add(new PadPlace { Move = name, X = place[0], Y = place[1] });
            }
            return pad;
        }

        private static bool Crowded(List<PadPlace> pad, double[] place, double apart)
        {
            for (int i = 0; i < pad.Count; i++)
                if (JsMath.Hypot(pad[i].X - place[0], pad[i].Y - place[1]) < apart) return true;
            return false;
        }

        // ---- control.js:563 attackAt --------------------------------------------------------------------------------------------------------

        /// <summary>The attack a tap at (x, y) on the pad throws, and at which zone of him; null if the style has none.</summary>
        public static PadAttack AttackAt(ControlTables c, Tables t, string styleKey, double x, double y)
        {
            List<PadPlace> pad = AttackLayout(c, t, styleKey);
            PadPlace best = null;
            double bestDistance = double.PositiveInfinity;
            foreach (PadPlace place in pad) // js-for-of
            {
                double distance = JsMath.Hypot(place.X - x, place.Y - y);
                if (distance < bestDistance)
                {
                    best = place;
                    bestDistance = distance;
                }
            }
            if (best == null) return null;
            string[] zones = MoveOf(t, best.Move).Zones ?? new string[0];
            string zone = y > c.AttackPad.HeadFrom && Array.IndexOf(zones, "head") >= 0 ? "head"
                : y < c.AttackPad.LegsBelow && Array.IndexOf(zones, "legs") >= 0 ? "legs"
                : Array.IndexOf(zones, "body") >= 0 ? "body" : zones.Length > 0 ? zones[0] : null;
            return new PadAttack { Move = best.Move, Zone = zone };
        }

        // ---- control.js:625 moveName --------------------------------------------------------------------------------------------------------

        /// <summary>A move's name, and a gloss if it has one. Unnamed: its key in words ("hammerOverhead" → "Hammer overhead"). Throws on '' (as the source does).</summary>
        public static MoveNaming MoveName(ControlTables c, Tables t, string key)
        {
            if (key != null && c.MoveNames.TryGetValue(key, out string[] named)) return new MoveNaming { Name = named[0], Gloss = named.Length > 1 && named[1] != null ? named[1] : "" };
            // A blow made for the player from the other side (moves.js): its own's name, and which way it comes.
            MoveSpec spec = MoveOf(t, key);
            if (spec?.TapName != null) return new MoveNaming { Name = spec.TapName[0], Gloss = spec.TapName.Length > 1 && spec.TapName[1] != null ? spec.TapName[1] : "" };
            if (spec?.MirrorOf != null) return new MoveNaming { Name = MirrorName(spec, MoveName(c, t, spec.MirrorOf).Name), Gloss = MirrorGloss(t, spec) };
            string text = key ?? "null";
            // (String(key).replace(/([A-Z])/g, ' $1'): a space before each capital.)
            var words = new List<char>(text.Length + 4);
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] >= 'A' && text[i] <= 'Z') words.Add(' ');
                words.Add(text[i]);
            }
            string lower = new string(words.ToArray()).ToLowerInvariant();
            if (lower.Length == 0) throw new InvalidOperationException("control.js:633 moveName(''): words[0] is undefined (a TypeError in the source)");
            return new MoveNaming { Name = lower.Substring(0, 1).ToUpperInvariant() + lower.Substring(1), Gloss = "" };
        }

        // ---- control.js:640 mirrorName, :647 mirrorGloss ------------------------------------------------------------------------------------

        /// <summary>The name of a blow made from the other side: an angled thrust keeps its own; a swing is the reverse of its own; an empty hand's the switch.</summary>
        private static string MirrorName(MoveSpec spec, string own)
        {
            if (Truthy(spec.Angled)) return own;
            if (spec.Path != "blade") return "Switch " + own.ToLowerInvariant();
            return own == "Forehand" ? "Backhand" : "Reverse " + own.ToLowerInvariant();
        }

        /// <summary>How a blow made from the other side is called: an angled thrust, a backhand (the hand comes across), or from the other side.</summary>
        private static string MirrorGloss(Tables t, MoveSpec spec)
        {
            if (Truthy(spec.Angled)) return "angled in";
            if (spec.Path != "blade") return "other side";
            double own = spec.Limb != null && spec.Limb.Length > 0 && spec.Limb[0] == 'l' ? 1 : -1;
            return t.Moves.BlowSide(spec) == -own ? "backhand" : "other side";
        }

        private static bool Truthy(double? x) => x.HasValue && x.Value != 0 && !double.IsNaN(x.Value);

        // ---- control.js:655 attackWhere -----------------------------------------------------------------------------------------------------

        /// <summary>Where an attack goes, in words: its height (by zone) and its side on the pad (x −1 to 1).</summary>
        public static AttackWhereWords AttackWhere(string zone, double x = 0)
        {
            string height = zone == "head" ? "high" : zone == "legs" ? "low" : "body";
            string side = x < -0.33 ? "left" : x > 0.33 ? "right" : "centre";
            string arrow;
            if (height == "high") arrow = side == "left" ? "↖" : side == "centre" ? "↑" : "↗";
            else if (height == "body") arrow = side == "left" ? "←" : side == "centre" ? "•" : "→";
            else arrow = side == "left" ? "↙" : side == "centre" ? "↓" : "↘";
            return new AttackWhereWords { Height = height, Side = side, Arrow = arrow };
        }

        // ---- control.js:668 strikeOutcome ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// How a strike thrown by `attacker` at `since` (world time) went, from the world's events after it: 'hit', 'glance', 'blocked', 'parried', or null while
        /// there is no word yet; `over` with no word: 'miss'.
        /// </summary>
        public static string StrikeOutcome(IList<SimEvent> events, double attacker, double since, bool over = false)
        {
            string outcome = null;
            for (int index = events.Count - 1; index >= 0; index -= 1)
            {
                SimEvent e = events[index];
                if (e.Time < since) break;
                string found = null;
                if (e.Kind == "landed" && e.Attacker == attacker) found = Glanced(e.Effects) ? "glance" : "hit";
                else if (e.Kind == "blocked" && e.Attacker == attacker) found = "blocked";
                else if (e.Kind == "bladeBlock" && e.Defender == attacker) found = "parried";
                // The first word after the strike began is the one that counts.
                if (found != null) outcome = found;
            }
            return outcome ?? (over ? "miss" : null);
        }

        private static bool Glanced(List<string> effects)
        {
            if (effects == null) return false;
            foreach (string effect in effects) // js-for-of
                if (effect.IndexOf("glanced", StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        // ---- control.js:688 limbLost --------------------------------------------------------------------------------------------------------

        /// <summary>Whether a move's limb is broken or hanging limp.</summary>
        internal static bool LimbLost(Tables t, Fighter fighter, MoveSpec spec) => fighter.Limp?.Contains(Fighters.ParticleIndex(t, spec.Limb)) ?? false;

        // ---- control.js:770 comboAfter ------------------------------------------------------------------------------------------------------

        /// <summary>The rest of a combination from this opener: the style's own, or two more of the quick ones that reach. Null if none.</summary>
        internal static string[] ComboAfter(StyleSpec style, string opener, List<ScoredAttack> scored)
        {
            var own = new List<string>();
            if (style.Combos != null)
                foreach (KeyValuePair<string, double> entry in style.Combos) // js-for-of
                    if (entry.Key.Split(' ')[0] == opener) own.Add(entry.Key);
            if (own.Count > 0)
            {
                Js.StableSort(own, (a, b) => ComboWeight(style, b) - ComboWeight(style, a));
                string[] words = own[0].Split(' ');
                var rest = new string[words.Length - 1];
                Array.Copy(words, 1, rest, 0, rest.Length);
                return rest;
            }
            var quick = new List<ScoredAttack>();
            foreach (ScoredAttack entry in scored) // js-for-of
                if (entry.Spec.Kind == "strike") quick.Add(entry);
            Js.StableSort(quick, (a, b) => OrNumber((b.Reaches ? 1 : 0) - (a.Reaches ? 1 : 0), (a.Spec.Duration ?? double.NaN) - (b.Spec.Duration ?? double.NaN)));
            if (quick.Count == 0) return null;
            return new[] { quick[0].Name, quick[(int)Js.Min(1, quick.Count - 1)].Name };
        }

        private static double ComboWeight(StyleSpec style, string sequence) => style.Combos.TryGetValue(sequence, out double weight) ? weight : 0;

        private static double OrNumber(double x, double y) => x != 0 && !double.IsNaN(x) ? x : y;

        // ---- control.js:779 lineFor ---------------------------------------------------------------------------------------------------------

        /// <summary>The line of an attack aimed at a place: a lunge at a man beyond reach, else high, body or low by its height on him.</summary>
        public static string LineFor(ControlTables c, Fighter fighter, double[] at, Fighter man)
        {
            double[] hips = Pelvis(fighter);
            if (man != null && JsMath.Hypot(at[0] - hips[0], at[2] - hips[2]) > Wounding.ReachOf(fighter) + c.Control.LungeBeyond) return "lunge";
            double shoulder = (fighter.X[P.LShoulder * 3 + 1] + fighter.X[P.RShoulder * 3 + 1]) / 2;
            if (at[1] >= shoulder * c.Control.HighFrom) return "high";
            if (at[1] < hips[1] * c.Control.LowBelow) return "low";
            return "mid";
        }

        // ---- control.js:792 tapAround -------------------------------------------------------------------------------------------------------

        /// <summary>Where a tap (a place `aim`) lies about the man `man` struck at, in the striker's frame: `side` −1, 0 or +1, `over` above his head; `off` either.</summary>
        public static TapSpot TapAround(ControlTables c, Fighter fighter, double[] aim, Fighter man)
        {
            double[] across = Yaw.Rotate(new double[] { 0, 0, 1 }, fighter.Yaw);
            double[] middle = Pelvis(man);
            double offset = (aim[0] - middle[0]) * across[0] + (aim[2] - middle[2]) * across[2];
            double side = Math.Abs(offset) >= c.Control.TapWide ? Js.Sign(offset) : 0;
            bool over = aim[1] > man.X[P.Head * 3 + 1] + man.Body.Lengths.HeadRadius + c.Control.TapOver;
            return new TapSpot { Side = side, Over = over, Off = side != 0 || over };
        }

        // ---- control.js:802 pointAt ---------------------------------------------------------------------------------------------------------

        /// <summary>Where a point tapped at `aim` on `man` goes: there, or into the gap of his rigid armour it was tapped beside (CONTROL.gapSnap).</summary>
        public static double[] PointAt(ControlTables c, Tables t, MemoTables memo, Fighter man, double[] aim)
        {
            GearTraits gear = man.Body.Gear;
            double[] best = aim;
            double nearest = c.Control.GapSnap;
            BladesGapsAimFor aimFor = t.Weapons.Blades.Gaps.AimFor;
            foreach (string zone in aimFor.Keys) // js-for-of
            {
                string gap = aimFor.Get(zone) as string;
                GuardOver guard = Arms.ProtectionAt(t, gear, zone == "head" ? "head" : "trunk");
                if (!Gaps.RigidAt(t, GuardRead(guard), gear)) continue;
                double[] mark = Arms.AimPoint(t, memo, man, gap);
                double distance = V3.Length(V3.Sub(mark, aim));
                if (distance < nearest)
                {
                    nearest = distance;
                    best = mark;
                }
            }
            return best;
        }

        /// <summary>protectionAt's guard as the gaps read it (its numbers and its stuff), as the AI's reading (AiFns.Blade.Defence.cs GuardRead).</summary>
        internal static WoundGuard GuardRead(GuardOver guard) =>
            new WoundGuard { Blunt = guard.Blunt, Cut = guard.Cut, Pierce = guard.Pierce, Deflects = guard.Deflects, Worn = guard.Worn, Bites = guard.Bites, Stuff = guard.Stuff };

        // ---- control.js:819 airAhead --------------------------------------------------------------------------------------------------------

        /// <summary>A place in the air before the fighter, at a zone's height, `share` of his reach out: where a blow goes with nobody there.</summary>
        public static double[] AirAhead(Fighter fighter, string zone, double share = 1)
        {
            double[] hips = Pelvis(fighter);
            double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            double reach = (Wounding.ReachOf(fighter) + fighter.Body.Lengths.HeadRadius) * share;
            double height = zone == "head" ? fighter.X[P.Head * 3 + 1] : zone == "legs" ? hips[1] * 0.6 : fighter.X[P.Neck * 3 + 1] - 0.3;
            return new[] { hips[0] + forward[0] * reach, height, hips[2] + forward[2] * reach };
        }

        // ---- control.js:854 reachBetween ----------------------------------------------------------------------------------------------------

        /// <summary>The distance on the floor between two men's hips.</summary>
        internal static double ReachBetween(Fighter fighter, Fighter other) =>
            JsMath.Hypot(other.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], other.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);

        // ---- control.js:1302 clinchMove -----------------------------------------------------------------------------------------------------

        /// <summary>The style's clinch move (a two-hand tie or a collar tie), if it has one.</summary>
        internal static string ClinchMove(Tables t, StyleSpec style)
        {
            if (style?.Attacks == null) return null;
            foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of
                if (MoveOf(t, entry.Key)?.Kind == "clinch") return entry.Key;
            return null;
        }
    }
}
