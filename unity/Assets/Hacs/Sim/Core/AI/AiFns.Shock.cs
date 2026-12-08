// src/ai.js's shock and recoil, the think's preamble after springAmbush (slice C8b6, A10): keepShock (ai.js:3565) and what it calls,
// shakeComrades (:3605) and recoilFrom (:3638), with the readers beside them in the source, rageTarget (:3675) and shockFear (:3687), and
// knowsNoFear (:3950) with relentless (:3942). Line for line in the source's order; the draws are the world's generator (world.Rng, world.random
// in the source), drawn where and as often as the source draws. `inputs.relentless` is BodyInputs.Relentless (A6b), read as the source
// reads it (AiFns.InputsRelentlessOf; wired by MRG-B1). Beside relentless, night-r2's merciless (ai.js:3967, SRC-MOVE-3), `inputs.merciless`
// read the same way (AiFns.InputsMercilessOf).
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        // ---- ai.js:3942 relentless, :3950 knowsNoFear ------------------------------------------------------------------------------------

        /// <summary>`inputs.relentless` (BodyInputs.Relentless, A6b), read as ai.js:3942 reads it: `Boolean(fighter.body.inputs?.relentless)`.</summary>
        internal static bool InputsRelentlessOf(BodyInputs inputs) => inputs.Relentless == true;

        /// <summary>ai.js:3942 relentless: a relentless man (`inputs.relentless`: a boss), AI.relentless.</summary>
        public static bool Relentless(AiData d, Tables t, Fighter fighter) => fighter.Body.Inputs != null && InputsRelentlessOf(fighter.Body.Inputs);

        // ---- ai.js:3967 merciless (night-r2 515af919, SRC-MOVE-3) ------------------------------------------------------------------------

        /// <summary>
        /// `inputs.merciless` (BodyInputs.Merciless), read as ai.js:3967 reads it: `Boolean(fighter.body.inputs?.merciless)`. The key is held by
        /// hand ahead of the census (Core/Body/BodyInputs.Merciless.cs) until SRC-MOVE-4's gen-body declares it.
        /// </summary>
        internal static bool InputsMercilessOf(BodyInputs inputs) => inputs.Merciless == true;

        /// <summary>
        /// ai.js:3967 merciless: a merciless man (`inputs.merciless`: the Last Night's patrols, levelmode/presets.js demonOdachi and torchSamurai):
        /// he takes no one alive. Never the finisher nor holdDown over a man down: he cuts him where he lies (cutDown), unless the stage spares a
        /// man on the floor (`noPins`, sparedOnFloor). Behaviour only.
        /// </summary>
        public static bool Merciless(AiData d, Tables t, Fighter fighter) => fighter.Body.Inputs != null && InputsMercilessOf(fighter.Body.Inputs);

        /// <summary>
        /// ai.js:3950 knowsNoFear: past fear: a machine; a relentless man; a man of a side on its own ground (world.homeGround[corner]); a man in
        /// a rage while it lasts.
        /// </summary>
        public static bool KnowsNoFear(AiData d, World world, Fighter fighter) =>
            fighter.Body.Gear.Machine || Relentless(d, world.Tables, fighter) || (world.HomeGround != null && world.HomeGround.TryGetValue(fighter.Corner, out bool home) && home)
            || (fighter.Rage != null && world.Time < fighter.Rage.Until);

        // ---- ai.js:3511 keepBraces -----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3511 keepBraces: the men who set their points for horse (AI.brace; physics/setpoint.js), every AI.brace `every` s: for each horse
        /// of the other side coming on at a pace, the front of the men before it whose weapons set (the nearest along its line and those within
        /// `depth` behind them) set theirs and face it; a man no horse has come at for `hold` s stands up out of it. The man played sets his own.
        /// </summary>
        public static void KeepBraces(AiData d, World world, OrderedSet<double> playerIds)
        {
            AiBrace spec = d.Ai.Ai.Brace;
            if (world.Horses == null || world.Horses.Count == 0) return;
            if (world.Time - (world.BraceLooked ?? double.NegativeInfinity) < spec.Every && world.Time >= (world.BraceLooked ?? double.NegativeInfinity)) return;
            world.BraceLooked = world.Time;
            world.JsSet("braceLooked");
            var charged = new OrderedSet<Fighter>();
            for (int h = 0; h < world.Horses.Count; h++)
            {
                Horse horse = world.Horses[h];
                if (horse.State != "up" || horse.Rider == null || horse.Speed < spec.Speed) continue;
                Fighter rider = JsObj.At(world.Fighters, horse.Rider.Value);
                if (rider == null || rider.Mount != horse) continue;
                double[] ahead = { JsMath.Cos(horse.Yaw), -JsMath.Sin(horse.Yaw) };
                double reach = Js.Min(spec.Within, horse.Speed * spec.Seconds);
                double[] centre = { horse.At[0] + ahead[0] * reach / 2, horse.At[1] + ahead[1] * reach / 2 };
                List<double> near = MenAround(d, world, world.Engine.Ai.NearGrid, centre[0], centre[1], reach / 2 + spec.Width, false);
                var before = new List<KeyValuePair<Fighter, double>>();
                int count = near != null ? near.Count : world.Fighters.Count;   // (`near ?? world.fighters.keys()`)
                for (int k = 0; k < count; k++)
                {
                    Fighter man = JsObj.At(world.Fighters, near != null ? near[k] : k);
                    if (man == null || man.Mount != null || man.State != "up" || man.Panicked == true || man.Fled == true || playerIds.Contains(man.Id) || !FoeOf(d, world.Tables, man, rider) || !SetPoint.CanSetForHorse(man)) continue;
                    double dx = man.Root[0] - horse.At[0];
                    double dz = man.Root[1] - horse.At[1];
                    double along = dx * ahead[0] + dz * ahead[1];
                    if (along <= 0 || along > reach || Math.Abs(dx * -ahead[1] + dz * ahead[0]) > spec.Width) continue;
                    before.Add(new KeyValuePair<Fighter, double>(man, along));
                }
                if (before.Count == 0) continue;
                double nearest = double.PositiveInfinity;   // (`Math.min(...alongs)`)
                for (int k = 0; k < before.Count; k++) nearest = Js.Min(nearest, before[k].Value);
                for (int k = 0; k < before.Count; k++)
                {
                    Fighter man = before[k].Key;
                    if (before[k].Value > nearest + spec.Depth) continue;
                    man.BraceThreat = world.Time + spec.Hold;
                    man.JsSet("braceThreat");
                    if (horse.Speed >= spec.Charge) charged.Add(man);
                    man.FaceAt = new FaceAt { At = new[] { horse.At[0], 0, horse.At[1] }, Until = world.Time + spec.Every * 1.5 };
                    // (His point laid on its breast: physics/setpoint.js braceLines.)
                    man.BraceAim = new[] { horse.At[0] + ahead[0] * horse.Withers * 0.6, 0, horse.At[1] + ahead[1] * horse.Withers * 0.6 };
                    man.JsSet("braceAim");
                }
            }
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.BraceThreat == null || playerIds.Contains(man.Id)) continue;
                // (`charged.has(man) || undefined`.)
                if (charged.Contains(man))
                {
                    man.BraceCharged = true;
                    man.JsSet("braceCharged");
                }
                else
                {
                    man.BraceCharged = null;
                    man.JsSetUndefined("braceCharged");
                }
                if (world.Time < man.BraceThreat)
                {
                    if (!SetPoint.BraceWanted(man)) SetPoint.AskBrace(man, true);
                }
                else
                {
                    SetPoint.AskBrace(man, false);
                    man.BraceThreat = null;
                    man.JsSetUndefined("braceThreat");
                    man.BraceAim = null;
                    man.JsSetUndefined("braceAim");
                }
            }
        }

        // ---- ai.js:3565 keepShock -----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3565 keepShock: the events since the last look (world.shockCursor): a man of a side cut down (severed, killed) makes his
        /// comrades recoil (recoilFrom); a man hit by a missile shakes his comrades (shakeComrades, VOLLEY_SHOCK on); each gun fired ('shot',
        /// once a firing) startles the other side's men near its muzzle (AI.shock), and the startle dies away.
        /// </summary>
        public static void KeepShock(AiData d, World world, double dt)
        {
            AiShock spec = d.Ai.Ai.Shock;
            List<SimEvent> events = world.Events;
            if ((world.ShockCursor ?? 0) > events.Count)
            {
                world.ShockCursor = events.Count;
                world.JsSet("shockCursor");
            }
            var blasts = new List<Blast>();
            // (`${event.attacker}:${event.time}`: the JS string, an attacker undefined as "undefined": every shot event has one.)
            var fired = new OrderedSet<string>();
            var fallen = new List<Fallen>();
            var hit = new OrderedSet<double>();
            for (double index = world.ShockCursor ?? 0; index < events.Count; index += 1)
            {
                SimEvent e = events[(int)index];
                // A man of a side cut down: a limb or the head off, or killed outright (AI.recoil).
                double share = e.Kind == "severed" ? d.Ai.Ai.Recoil.Severed : e.Kind == "killed" ? d.Ai.Ai.Recoil.Killed : 0;
                Fighter victim = JsObj.At(world.Fighters, e.Fighter ?? double.NaN);
                if (share > 0 && victim != null) fallen.Add(new Fallen { Victim = victim, Share = share, Killer = JsObj.At(world.Fighters, e.Attacker ?? double.NaN) });
                // A man hit by a missile (an arrow, a ball, a gun's shot), each man once a look: his comrades round him shaken (VOLLEY_SHOCK).
                if ((e.Kind == "shot" || e.Kind == "arrow") && e.Defender != null && JsObj.At(world.Fighters, e.Defender.Value) != null) hit.Add(e.Defender.Value);
                if (e.Kind != "shot" || !JsValueRead.Truthy(e.From) || fired.Contains(FiredKey(e))) continue;
                fired.Add(FiredKey(e));
                // (event.from: a shot's muzzle point, double[] by its [JsAny]; an evade's is the striker's id: SimEvent.From is a JsValue.)
                double[] from = (double[])e.From.Object;
                blasts.Add(new Blast { X = from[0], Z = from[2], Shooter = JsObj.At(world.Fighters, e.Attacker ?? double.NaN) });
            }
            world.ShockCursor = events.Count;
            world.JsSet("shockCursor");
            for (int i = 0; i < fallen.Count; i++) RecoilFrom(d, world, fallen[i].Victim, fallen[i].Share, fallen[i].Killer);
            if (world.Tables.Shot.VolleyShock.On) foreach (double id in hit) ShakeComrades(world, world.Fighters[(int)id]);   // js-for-of
            double fade = JsMath.Pow(0.5, dt / spec.HalfLife);
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (Truthy(fighter.Startle ?? 0)) fighter.Startle *= fade;
                if (blasts.Count == 0 || fighter.State == "out") continue;
                double[] at = { HipX(fighter), HipZ(fighter) };
                for (int b = 0; b < blasts.Count; b++)
                {
                    Blast blast = blasts[b];
                    // His own side's guns are no shock to him: he knew they would fire, and they fire at the others.
                    if (blast.Shooter != null && !IntentFns.Hostile(blast.Shooter, fighter)) continue;
                    double heard = Js.Max(0, Js.Min(1, 1 - (JsMath.Hypot(blast.X - at[0], blast.Z - at[1]) - spec.BlastNear) / (spec.BlastFar - spec.BlastNear)));
                    if (heard > 0)
                    {
                        fighter.Startle = (fighter.Startle ?? 0) + spec.Blast * heard * Strangeness(d, world.Tables, world.Memo, fighter, "gun");
                        fighter.JsSet("startle");
                    }
                }
            }
        }

        /// <summary>keepShock's `${event.attacker}:${event.time}` (Number::toString; an attacker absent as "undefined").</summary>
        private static string FiredKey(SimEvent e) => (e.Attacker == null ? "undefined" : Js.NumberToString(e.Attacker.Value)) + ":" + Js.NumberToString(e.Time);

        /// <summary>keepShock's `[x, z, shooter]` of a gun fired.</summary>
        private struct Blast
        {
            public double X;
            public double Z;
            public Fighter Shooter;
        }

        /// <summary>keepShock's `[victim, share, killer]` of a man cut down.</summary>
        private struct Fallen
        {
            public Fighter Victim;
            public double Share;
            public Fighter Killer;
        }

        // ---- ai.js:3605 shakeComrades -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3605 shakeComrades: a man hit by a missile: each comrade on his feet near him shaken (VOLLEY_SHOCK `hit`, in full within `near`
        /// m, fading to nothing at `within`); the men round him from the crowd grid (crowdgrid.js crowdEach), else every man.
        /// </summary>
        public static void ShakeComrades(World world, Fighter victim)
        {
            VolleyShockTable spec = world.Tables.Shot.VolleyShock;
            double x = HipX(victim);
            double z = HipZ(victim);
            void Shake(Fighter other)
            {
                if (other == victim || other.Corner != victim.Corner || other.State != "up" || other.Fled == true || other.Dormant == true) return;
                double apart = JsMath.Hypot(HipX(other) - x, HipZ(other) - z);
                if (apart >= spec.Within) return;
                Suppression.AddVolleyShock(world, other, spec.Hit * (apart <= spec.Near ? 1 : 1 - (apart - spec.Near) / (spec.Within - spec.Near)));
            }
            if (!CrowdGridFns.CrowdEach(world, x, z, spec.Within, other => Shake((Fighter)other))) for (int i = 0; i < world.Fighters.Count; i++) Shake(world.Fighters[i]);
        }

        // ---- ai.js:3638 recoilFrom ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3638 recoilFrom: the men of his side near a man cut down (`share`: how terrible a sight, AI.recoil) flinch from it, the less the
        /// steadier; rarely an elite or frenzied man with his blood up goes for the killer instead (AI.rage: one draw for each who may).
        /// </summary>
        public static void RecoilFrom(AiData d, World world, Fighter victim, double share, Fighter killer = null)
        {
            AiRecoil spec = d.Ai.Ai.Recoil;
            double[] at = { HipX(victim), HipZ(victim) };
            Fighter avenged = killer != null && IntentFns.Hostile(killer, victim) && killer.State == "up" && IntentFns.InFight(killer) ? killer : null;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter == victim || fighter.Corner != victim.Corner || fighter.Player == true || !IntentFns.InFight(fighter) || KnowsNoFear(d, world, fighter)) continue;
                double apart = JsMath.Hypot(HipX(fighter) - at[0], HipZ(fighter) - at[1]);
                if (apart > spec.Within) continue;
                double seen = apart <= spec.Near ? 1 : 1 - (apart - spec.Near) / (spec.Within - spec.Near);
                if (avenged != null && fighter.State == "up" && fighter.Panicked != true && fighter.Crawling != true && MayRage(d, fighter) && world.Rng.Next() < d.Ai.Ai.Rage.Chance * seen)
                {
                    Enrage(d, world, fighter, avenged);
                    continue;
                }
                double steady = (1 - fighter.Body.Gear.Courage) * (1 - DisciplineOf(world, fighter)) * (1 - (fighter.Body.Skill ?? 0.5));
                double seconds = spec.Seconds * share * seen * steady;
                if (seconds < spec.Least) continue;
                fighter.RecoilUntil = Js.Max(fighter.RecoilUntil ?? 0, world.Time + seconds);
            }
        }

        // ---- ai.js:3675 rageTarget, :3687 shockFear -----------------------------------------------------------------------------------------

        /// <summary>ai.js:3675 rageTarget: the man he is in a rage at (AI.rage), while it lasts and that man is on his feet and in the fight; else null.</summary>
        public static Fighter RageTarget(AiData d, World world, Fighter fighter)
        {
            Rage rage = fighter.Rage;
            if (rage == null || world.Time >= rage.Until) return null;
            Fighter target = JsObj.At(world.Fighters, rage.Target);
            return target != null && target.State == "up" && IntentFns.InFight(target) && fighter.Panicked != true ? target : null;
        }

        /// <summary>
        /// ai.js:3687 shockFear: the startle of guns gone off near him (keepShock, at most AI.shock blastMost, more for a people who never heard
        /// one) and fire's fright, and on foot a horse of theirs coming at him at speed, the nearest such (crowdgrid.js crowdEach: the most of them).
        /// </summary>
        public static double ShockFear(AiData d, World world, Fighter fighter)
        {
            AiShock spec = d.Ai.Ai.Shock;
            // Fire (physics/flame.js `flameFright`): on him, on a man near him, the stream going past.
            double guns = Js.Min(spec.BlastMost * Strangeness(d, world.Tables, world.Memo, fighter, "gun"), fighter.Startle ?? 0) + (fighter.FlameFright ?? 0);
            if (fighter.Mount != null) return guns;
            double[] at = { HipX(fighter), HipZ(fighter) };
            double horse = 0;
            void Charging(Fighter other)
            {
                Horse mount = other.Mount;
                if (mount == null || !IntentFns.Hostile(other, fighter) || other.Hidden == true || other.Dormant == true || !IntentFns.InFight(other) || mount.Speed < spec.HorseSpeed) return;
                double[] off = { at[0] - mount.At[0], at[1] - mount.At[1] };
                double apart = JsMath.Hypot(off[0], off[1]);
                if (apart >= spec.HorseFar) return;
                // Its heading on the floor (yaw 0 runs along +x), against the line to him.
                double[] heading = { JsMath.Cos(mount.Yaw), -JsMath.Sin(mount.Yaw) };
                if ((off[0] * heading[0] + off[1] * heading[1]) / Js.Max(apart, 1e-6) < spec.HorseCone) return;
                horse = Js.Max(horse, Js.Min(1, 1 - (apart - spec.HorseNear) / (spec.HorseFar - spec.HorseNear)));
            }
            if (!CrowdGridFns.CrowdEach(world, at[0], at[1], spec.HorseFar + d.Ai.Ai.SeatSlack, other => Charging((Fighter)other))) for (int i = 0; i < world.Fighters.Count; i++) Charging(world.Fighters[i]);
            return guns + spec.Horse * horse * (horse > 0 ? Strangeness(d, world.Tables, world.Memo, fighter, "horse") : 1);
        }
    }
}
