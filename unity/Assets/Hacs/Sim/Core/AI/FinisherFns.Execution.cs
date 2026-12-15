// src/finisher.js:328-468, the execution of a man broken open by the played man's big deflect (slice C8f, A10): executable, executionOffered,
// executionThrough, executionBlow, startExecution, line for line (readyToExecute :356, swingAcross :368 and scaleHarm :375 are C8a's, FinisherFns.cs).
// The played man's (control.js, B1): no fight of the corpus has a played man, so these are proven by what a fight reaches of them (ai-finisher.mjs).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>finisher.js:410 executionBlow's result `{ move, entry, mode, through, draw }` (`entry` an entry of REGIONS: the face or the throat).</summary>
    public sealed class ExecutionBlowOf
    {
        public string Move;
        public Entry Entry;
        public string Mode;
        public double Through;
        /// <summary>The blade drawn for it (a weapon's kind), null where he strikes with what he holds.</summary>
        public string Draw;
    }

    /// <summary>finisher.js:340 executionOffered's options `{ locked = null }` (null: absent).</summary>
    public sealed class ExecutionOfferedOptions
    {
        public double? Locked;
    }

    /// <summary>finisher.js:446 startExecution's options `{ asked = false }` (null: absent).</summary>
    public sealed class StartExecutionOptions
    {
        public bool? Asked;
    }

    public static partial class FinisherFns
    {
        // ---- finisher.js:332 executable, :340 executionOffered ---------------------------------------------------------------------------------

        /// <summary>
        /// Whether a man stands broken open by a big deflect (physics.js throwDownOpen: `brokenOpen`, `executableUntil`): on his feet, no guard,
        /// his face to the man before him, his to be executed by the man played.
        /// </summary>
        public static bool Executable(World world, Fighter man) =>
            man.State == "up" && man.BrokenOpen > 0 && (man.ExecutableUntil ?? double.NegativeInfinity) > world.Time && man.Mount == null;

        /// <summary>
        /// The man broken open by his big deflect that the man played may execute now, or null: on his feet in his window, an enemy (or the man he
        /// is locked on), within FINISHER.execute `reach`. Nothing of the man asking is weighed here (startExecution).
        /// </summary>
        public static Fighter ExecutionOffered(AiData d, World world, Fighter fighter, ExecutionOfferedOptions options = null)
        {
            double? locked = options?.Locked;
            if (fighter?.Player != true || fighter.State != "up") return null;
            double reach = d.Finisher.Finisher.Execute.Reach;
            Fighter best = null;
            double bestApart = double.PositiveInfinity;
            List<Fighter> near = NearOrAll(world, fighter, reach);
            for (int i = 0; i < near.Count; i++)
            {
                Fighter man = near[i];
                if (man == fighter || !Executable(world, man) || !(IntentFns.Hostile(man, fighter) || IsLocked(man, locked)) || !Within(fighter, man, reach)) continue;
                double apart = JsMath.Hypot(man.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]) - (IsLocked(man, locked) ? 0.5 : 0);
                if (apart < bestApart)
                {
                    best = man;
                    bestApart = apart;
                }
            }
            return best;
        }

        /// <summary>`man.id === locked` (a null `locked` is no man's id).</summary>
        private static bool IsLocked(Fighter man, double? locked) => locked.HasValue && man.Id == locked.Value;

        /// <summary>
        /// `crowdNear(world, [[hips x, hips z, radius]]) ?? world.fighters`: the men the crowd grid holds round his hips inside a step or a think, else
        /// every man.
        /// </summary>
        private static List<Fighter> NearOrAll(World world, Fighter fighter, double radius)
        {
            AiScratch scratch = world.Engine.Ai.Scratch;
            List<ICrowdFighter> near = scratch.NearCrowd;
            if (!CrowdGridFns.CrowdNearPointInto(world, fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2], radius, near)) return world.Fighters;
            List<Fighter> men = scratch.NearMen;
            men.Clear();
            for (int i = 0; i < near.Count; i++) men.Add((Fighter)near[i]);
            return men;
        }

        // ---- finisher.js:362 EXECUTION_POINTS, :363 EXECUTION_EDGES, :365 EXECUTION_ALIKE, :385 executionThrough ------------------------------

        /// <summary>EXECUTION_POINTS: REGIONS' face and throat (a point's places, the face first).</summary>
        private static Entry[] ExecutionPoints() => new[] { RegionEntry(1), RegionEntry(0) };

        /// <summary>EXECUTION_EDGES: REGIONS' throat (a swing's place).</summary>
        private static Entry[] ExecutionEdges() => new[] { RegionEntry(0) };

        private const double ExecutionAlike = 0.1;

        /// <summary>A weapon's harm in one mode as `{ pierce, cut, blunt }` (each null where the table has no such key).</summary>
        private static HarmMix MixOf(WeaponHarm harm, string mode)
        {
            if (harm == null) return null;
            if (mode == "thrust") return harm.Thrust == null ? null : new HarmMix { Blunt = harm.Thrust.Blunt, Pierce = harm.Thrust.Pierce, Cut = harm.Thrust.Cut };
            return harm.Swing == null ? null : new HarmMix { Blunt = harm.Swing.Blunt, Cut = harm.Swing.Cut, Pierce = harm.Swing.Pierce };
        }

        private static double? KindOf(HarmMix harm, string kind) => kind == "pierce" ? harm?.Pierce : kind == "cut" ? harm?.Cut : harm?.Blunt;

        private static double? KindOf(WoundGuard guard, string kind) => kind == "pierce" ? guard?.Pierce : kind == "cut" ? guard?.Cut : guard?.Blunt;

        /// <summary>
        /// Of what his kit stops at the place (`entry`), the share of a blow of `mode` ('thrust' or 'swing') with weapon harm `harm` that comes
        /// through: each kind by what stops it, the gap there taken `FINISHER.profile.gap` of the time where it is one his blow can go into (a point
        /// any; an edge only one an edge goes into, physics/gaps.js `edge`); blunt harm goes through no gap.
        /// </summary>
        public static double ExecutionThrough(AiData d, Tables t, GearTraits gear, Entry entry, string mode, HarmMix harm)
        {
            WoundGuard covered = WoundGuard.Of(Arms.ProtectionAt(t, gear, entry.Key));
            GapsView gaps = Gaps.GapsOf(t, gear);
            string zone = entry.Zone == "sights" ? FaceZone(gear) : entry.Zone;
            // (`gaps.zones?.[zone]?.edge`: BLADES.gaps.zones', which no kit's own gaps replace: Gaps.GapsOf throws on a key it does not carry.)
            bool into = Gaps.RigidAt(t, covered, gear) && !string.IsNullOrEmpty(zone) && !(gaps.Closed != null && System.Array.IndexOf(gaps.Closed, zone) >= 0)
                && (mode == "thrust" || t.Weapons.Blades.Gaps.Zones[zone]?.Edge == true);
            WoundGuard under = into ? Gaps.GapUnder(t, gear, zone, covered) : null;
            double share = d.Finisher.Finisher.Profile.Gap;
            double through = 0;
            string[] kinds = { "pierce", "cut", "blunt" };
            for (int k = 0; k < kinds.Length; k++)
            {
                string kind = kinds[k];
                double stop = under != null && kind != "blunt" ? (KindOf(covered, kind) ?? 0) * (1 - share) + (KindOf(under, kind) ?? 0) * share : KindOf(covered, kind) ?? 0;
                through += (KindOf(harm, kind) ?? 0) * (1 - stop);
            }
            return through;
        }

        // ---- finisher.js:410 executionBlow ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The blow an execution is made with, from what he holds (no script per weapon): a weapon with a point worth the name puts it in, at the face
        /// or the throat, whichever his armour stops least there; one with none is swung level at the throat; with no blow to make, his sidearm or a
        /// knife from his belt is drawn for it (finisherBlade).
        /// </summary>
        public static ExecutionBlowOf ExecutionBlow(AiData d, Tables t, Fighter fighter, Fighter target)
        {
            WeaponSpec held = fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Spec.Ranged != true ? fighter.Weapon.Spec : null;
            GearTraits gear = target.Body.Gear;
            var names = new List<string>();
            if (fighter.Style != null && t.Moves.Styles.TryGetValue(fighter.Style, out StyleSpec style) && style?.Attacks != null)
                foreach (KeyValuePair<string, double> attack in style.Attacks) names.Add(attack.Key); // js-for-of (Object.keys: a copy)
            var listed = new List<string>();
            if (held != null && FinisherBlade(d, t, fighter) == "held") listed.Add("executeStanding");
            listed.AddRange(names);
            var moves = new List<string>();
            for (int i = 0; i < listed.Count; i++)
            {
                string move = listed[i];
                MoveSpec spec = MoveOf(t, move);
                if (spec?.Kind == "strike" && spec.Zones != null && System.Array.IndexOf(spec.Zones, "head") >= 0 && (held != null ? spec.Path == "blade" : spec.Path != "blade" && spec.Path != "aim")) moves.Add(move);
            }
            bool anyThrust = false;
            for (int i = 0; i < moves.Count; i++) if (MoveOf(t, moves[i]).Mode == "thrust") { anyThrust = true; break; }
            bool pointed = held != null && (held.Harm?.Thrust?.Pierce ?? 0) >= d.Finisher.Finisher.Execute.PointFrom && anyThrust;
            ExecutionBlowOf best = null;
            for (int m = 0; m < moves.Count; m++)
            {
                string move = moves[m];
                MoveSpec spec = MoveOf(t, move);
                string mode = spec.Mode == "thrust" ? "thrust" : "swing";
                if (pointed != (mode == "thrust")) continue;
                // (The fists: a blunt blow, the heavier the more of the body is behind it.)
                HarmMix harm = held != null ? MixOf(held.Harm, mode) : new HarmMix { Blunt = 1 + (spec.Mass?.Body ?? 0) * 10 };
                // (A point: the face first, then the throat, alike within EXECUTION_ALIKE; a swing goes at the throat, by how level it runs.)
                Entry[] entries = mode == "thrust" ? ExecutionPoints() : ExecutionEdges();
                for (int e = 0; e < entries.Length; e++)
                {
                    Entry entry = entries[e];
                    double through = ExecutionThrough(d, t, gear, entry, mode, mode == "swing" ? ScaleHarm(harm, SwingAcross(spec)) : harm);
                    if (best == null || through > best.Through * (1 + ExecutionAlike)) best = new ExecutionBlowOf { Move = move, Entry = entry, Mode = mode, Through = through, Draw = null };
                }
            }
            if (best != null) return best;
            // (Nothing to strike with in his hands: the finisher's blade, his sidearm or the knife at his belt, its thrust from the shoulder.)
            string draw = FinisherBlade(d, t, fighter);
            string kind = draw == "held" ? fighter.Weapon.Kind : draw;
            WeaponSpec drawn = kind != null && t.Weapons.Weapons.TryGetValue(kind, out WeaponSpec found) ? found : null;
            HarmMix thrust = MixOf(drawn?.Harm, "thrust");
            Entry[] points = ExecutionPoints();
            Entry most = points[0];
            for (int i = 1; i < points.Length; i++)
                if (ExecutionThrough(d, t, gear, points[i], "thrust", thrust) > ExecutionThrough(d, t, gear, most, "thrust", thrust) * (1 + ExecutionAlike)) most = points[i];
            return new ExecutionBlowOf { Move = "executeStanding", Entry = most, Mode = "thrust", Through = ExecutionThrough(d, t, gear, most, "thrust", thrust), Draw = draw == "held" ? null : draw };
        }

        /// <summary>MOVES[name], or null (undefined) where MOVES has none.</summary>
        private static MoveSpec MoveOf(Tables t, string name) => name != null && t.Moves.All.TryGetValue(name, out MoveSpec spec) ? spec : null;

        // ---- finisher.js:446 startExecution ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Begin an execution of a man broken open (executable): asked for in his window, it is carried out. Whatever of his own he is doing that his
        /// body can let go he lets go; he steps in from where he is; the blow is his weapon's (executionBlow). False only while his body cannot begin
        /// it (readyToExecute), or the man is no longer open.
        /// </summary>
        public static bool StartExecution(AiData d, World world, Fighter fighter, Fighter target, StartExecutionOptions options = null)
        {
            bool asked = options?.Asked ?? false;
            // (Asked for in his window and kept, `asked`: still his to begin a moment after it, FINISHER.execute `askedFor`.)
            bool open = target != null && (Executable(world, target)
                || (asked && target.State == "up" && target.Mount == null && world.Time <= (target.ExecutableUntil ?? double.NegativeInfinity) + d.Finisher.Finisher.Execute.AskedFor));
            if (fighter?.Player != true || !open || target == fighter || !ReadyToExecute(fighter)) return false;
            Tables t = world.Tables;
            ExecutionBlowOf blow = ExecutionBlow(d, t, fighter, target);
            Keep keep = null;
            if (blow.Draw != null)
            {
                keep = Hands.DrawForFinisher(world, fighter, blow.Draw);
                if (keep == null) return false;
            }
            fighter.Punch = null;
            fighter.JsSet("punch");
            fighter.Rush = null;
            fighter.JsSet("rush");
            fighter.Defence = null;
            fighter.JsSet("defence");
            fighter.Clinch = null;
            fighter.JsSet("clinch");
            fighter.Pickup = null;
            fighter.JsSet("pickup");
            fighter.LowStrike = JsValue.Null;
            fighter.JsSet("lowStrike");
            fighter.OrderPickup = null;
            fighter.JsSet("orderPickup");
            fighter.GuardHeld = false;
            fighter.JsSet("guardHeld");
            var entry = new Entry { Region = blow.Entry.Region, Key = blow.Entry.Key, Move = blow.Move, Zone = blow.Entry.Zone, Gap = blow.Entry.Gap };
            fighter.Finisher = new Finisher
            {
                Asked = true, Execution = true, Standing = true, Target = target.Id, Entry = entry, Mode = blow.Mode, Keep = keep, Phase = "approach", T = 0,
                Started = world.Time, Kneeling = 0, ThrustAt = null, Tries = 0, Shoulder = null, Plan = null, Place = NoPlace(),
            };
            // (A Finisher made here is saved with every key its type declares in that order, `spare` and `lastAim` null among them, where the
            // source's literal has neither until updateFinisher adds `lastAim`: Finisher has no key log. The census never saw an execution's state.)
            fighter.JsSet("finisher");
            string label = fighter.Weapon != null ? fighter.Weapon.Spec.Label.ToLowerInvariant() : "fists";
            LogFinisher(world, fighter, "finisher", target, new List<string> { "goes in with the " + label + " to finish him" });
            var execution = new SimEvent { Time = world.Time, Kind = "execution", Fighter = target.Id, Attacker = fighter.Id, Mode = blow.Mode, Region = blow.Entry.Region, Effects = new List<string> { "to be executed" } };
            execution.JsKeysFrom("time", "kind", "fighter", "attacker", "mode", "region", "effects");
            world.Events.Add(execution);
            return true;
        }
    }
}
