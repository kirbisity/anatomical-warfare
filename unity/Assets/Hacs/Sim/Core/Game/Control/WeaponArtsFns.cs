// src/weaponarts.js's functions (slice B1b), line for line: a fighter's weapon art, when it is charged, which the moment asks for, and the art
// made (startArt), and the player's adrenaline (feelAdrenaline). ARTS is WeaponArtsTables (gen-control.mjs, through weaponarts-tables.mjs);
// its situational choices' code (`when`, `zone`) is ChoiceHolds and ChoiceZone here, by family and art, in the source's order.
// Census gaps met here (findings/b1b.md): fighter.clinch.art has no field of Clinch (an art's hold, startArt :300, read by artBlocked :240 and
// by grappling.js), so a clinch art throws where it would be written; the 'mortal' sound is SoundLog's.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Control
{
    /// <summary>weaponarts.js:151 artSituation's object: the situation as he sees it.</summary>
    public sealed class ArtSituation
    {
        public double Distance;
        public double Reach;
        public double Bearing;
        public string ArmourHead;
        public string ArmourTrunk;
        public string ArmourLegs;
        public bool Square;
        public bool GuardHigh;
        public bool Charging;
        public bool Crowding;
        public bool Lower;
        public bool Inside;
        public bool Armed;
        public bool HandNear;
        public bool Shield;
        public bool Braced;
        public bool Clinch;
        public bool Beak;
        public bool Thrower;
        public bool MyShield;
        public bool HalfPays;
    }

    /// <summary>weaponarts.js:198 chooseArt's `{ art, zone }`.</summary>
    public sealed class ArtChosen
    {
        public string Art;
        public string Zone;
    }

    public static class WeaponArtsFns
    {
        private static MoveSpec MoveOf(Tables t, string name) => name != null && t.Moves.All.TryGetValue(name, out MoveSpec spec) ? spec : null;

        private static Fighter FighterAt(World world, double? id) =>
            id.HasValue && id.Value >= 0 && id.Value < world.Fighters.Count && id.Value == Math.Floor(id.Value) ? world.Fighters[(int)id.Value] : null;

        // ---- weaponarts.js:138 armourClass --------------------------------------------------------------------------------------------------

        /// <summary>The armour class at a part of him ('plate', 'mail' or 'none'), as ARTS.sense reads it.</summary>
        private static string ArmourClass(ArtsTable arts, Tables t, Fighter man, string key)
        {
            GuardOver covered = Arms.ProtectionAt(t, man.Body.Gear, key);
            if (covered.Deflects == true || Gaps.RigidAt(t, ControlFns.GuardRead(covered), man.Body.Gear)) return "plate";
            return (covered.Cut ?? 0) >= arts.Sense.Mail ? "mail" : "none";
        }

        // ---- weaponarts.js:151 artSituation -------------------------------------------------------------------------------------------------

        /// <summary>What he sees of the moment with `man` (null: nobody, null back).</summary>
        public static ArtSituation ArtSituation(ArtsTable arts, AiData d, World world, Fighter fighter, Fighter man)
        {
            if (man == null) return null;
            Tables t = world.Tables;
            ArtsSense sense = arts.Sense;
            double[] hips = Fighters.Point(fighter.X, P.Pelvis);
            double[] his = Fighters.Point(man.X, P.Pelvis);
            double[] off = { his[0] - hips[0], 0, his[2] - hips[2] };
            double distance = JsMath.Hypot(off[0], off[2]);
            double[] toHim = distance > 1e-6 ? new[] { off[0] / distance, 0, off[2] / distance } : Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            double[] left = Yaw.Rotate(new double[] { 0, 0, 1 }, fighter.Yaw);
            double[] hisForward = Yaw.Rotate(new double[] { 1, 0, 0 }, man.Yaw);
            double reach = Wounding.ReachOf(fighter);
            double closing = -(man.RootVelocity[0] * toHim[0] + man.RootVelocity[1] * toHim[2]);
            double chest = man.X[P.Pelvis * 3 + 1] + (man.X[P.Neck * 3 + 1] - man.X[P.Pelvis * 3 + 1]) * sense.GuardHigh;
            Weapon weapon = fighter.Weapon?.Held ?? false ? fighter.Weapon : null;
            bool armed = (man.Weapon?.Held ?? false) && man.Weapon.Spec.Ranged != true && man.Weapon.Spec.Shot == null && man.Weapon.Spec.Bow != true;
            double[] hand = armed ? Fighters.Point(man.X, man.Weapon.Main == "l" ? P.LHand : P.RHand) : null;
            double[] shoulder = Fighters.Point(fighter.X, (weapon?.Main ?? "r") == "l" ? P.LShoulder : P.RShoulder);
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            double neckGap = JsMath.Hypot(man.X[P.Neck * 3] - fighter.X[P.Neck * 3], man.X[P.Neck * 3 + 2] - fighter.X[P.Neck * 3 + 2]);
            string braced = man.Defence?.Name;
            return new ArtSituation
            {
                Distance = distance,
                Reach = reach,
                Bearing = JsMath.Atan2(toHim[0] * left[0] + toHim[2] * left[2], toHim[0] * forward[0] + toHim[2] * forward[2]),
                ArmourHead = ArmourClass(arts, t, man, "head"),
                ArmourTrunk = ArmourClass(arts, t, man, "trunk"),
                ArmourLegs = ArmourClass(arts, t, man, "lShank"),
                Square = -(hisForward[0] * toHim[0] + hisForward[2] * toHim[2]) > JsMath.Cos(sense.Square),
                GuardHigh = man.GuardHigh > 0 || (man.X[P.LHand * 3 + 1] > chest && man.X[P.RHand * 3 + 1] > chest),
                Charging = man.Rush != null || closing >= sense.Charging,
                Crowding = distance < reach * sense.Crowding || (distance < reach * sense.CrowdingWithin && closing >= sense.CrowdingSpeed),
                Lower = man.Crawling == true || man.X[P.Head * 3 + 1] < fighter.X[P.Head * 3 + 1] - sense.Lower,
                Inside = weapon != null && distance < (weapon.Spec.StrikeFrom ?? double.NaN) + sense.InsideSlack,
                Armed = armed,
                HandNear = hand != null && JsMath.Hypot(hand[0] - shoulder[0], hand[2] - shoulder[2]) <= reach + sense.HandSlack,
                Shield = man.Shield != null,
                Braced = braced == "shieldBlock" || braced == "weaponBlock" || braced == "parry" || braced == "guard",
                Clinch = (fighter.Clinch != null && fighter.Clinch.Target == man.Id) || neckGap <= (fighter.Body.Reach ?? double.NaN) * t.Config.World.Clinch.Range,
                Beak = weapon?.Spec.Beak != null,
                Thrower = style?.Throws != null || style?.ShoulderThrow != null,
                MyShield = fighter.Shield != null,
                HalfPays = AiFns.HalfSwordPays(d, world, fighter, man),
            };
        }

        // ---- weaponarts.js:84-130 ARTS.choices' code (`when`, `zone`), by his family's art and the choice's ---------------------------------

        /// <summary>ARTS.choices[own][i].when(s): whether the choice `art` of the family `own` holds.</summary>
        public static bool ChoiceHolds(string own, string art, ArtSituation s)
        {
            switch (own + " " + art)
            {
                case "artPommel artHalfSword": return s.HalfPays && s.Distance < 1.15;
                case "artPommel artMordhau": return s.ArmourHead == "plate";
                case "artIai artTsuki": return (s.ArmourTrunk != "none" && s.Distance > s.Reach + 0.35) || s.Distance > s.Reach + 0.7;
                case "artIai artKesagiri": return s.Distance < s.Reach && s.Square;
                case "artDrawCut artBackhand": return s.Bearing > 0.45;
                case "artDrawCut artWristCut": return s.Armed && s.HandNear;
                case "artSpear artButt": return s.Inside;
                case "artSpear artLegSweep": return s.Charging;
                case "artWheel artCleave": return s.Lower || s.Distance < s.Reach * 0.75;
                case "artCrush artBeak": return s.Beak && (s.ArmourHead == "plate" || s.ArmourTrunk == "plate");
                case "artCrush artHook": return s.Shield || s.Braced;
                case "artCrushClub artHook": return s.Shield || s.Braced;
                case "artCrushOne artHook": return s.Shield || s.Braced;
                case "artFleche artGrapple": return s.Clinch;
                case "artOverhand artHipThrow": return s.Thrower && s.Clinch;
                case "artOverhand artLiverHook": return s.GuardHigh;
                case "artRoundhouse artTeep": return s.Crowding;
                case "artRoundhouse artSpinKick": return s.Distance > s.Reach * 1.35 && s.Distance < s.Reach * 1.85;
                default: throw new InvalidOperationException("weaponarts.js ARTS.choices." + own + ": no ported `when` for " + art);
            }
        }

        /// <summary>ARTS.choices[own][i].zone(s), for a choice with a zone of its own (`zoned`).</summary>
        public static string ChoiceZone(string own, string art, ArtSituation s)
        {
            switch (own + " " + art)
            {
                case "artCrush artHook":
                case "artCrushClub artHook":
                case "artCrushOne artHook":
                    return s.Shield ? "shield" : "shins";
                case "artFleche artGrapple": return s.ArmourHead == "none" && s.ArmourTrunk != "none" ? "head" : "throat";
                default: throw new InvalidOperationException("weaponarts.js ARTS.choices." + own + ": no ported `zone` for " + art);
            }
        }

        /// <summary>The (family, art, zoned) choices ChoiceHolds and ChoiceZone port, in the source's order: the list the table's must equal.</summary>
        public static readonly string[] PortedChoices =
        {
            "artPommel artHalfSword", "artPommel artMordhau", "artIai artTsuki", "artIai artKesagiri", "artDrawCut artBackhand", "artDrawCut artWristCut",
            "artSpear artButt", "artSpear artLegSweep", "artWheel artCleave", "artCrush artBeak", "artCrush artHook zoned", "artCrushClub artHook zoned",
            "artCrushOne artHook zoned", "artFleche artGrapple zoned", "artOverhand artHipThrow", "artOverhand artLiverHook", "artRoundhouse artTeep",
            "artRoundhouse artSpinKick",
        };

        // ---- weaponarts.js:198 chooseArt ----------------------------------------------------------------------------------------------------

        /// <summary>The art the moment asks for, at `man` (artTarget's when not given: pass <paramref name="useTarget"/>); null with no art of his own.</summary>
        public static ArtChosen ChooseArt(ArtsTable arts, AiData d, World world, Fighter fighter, Fighter man, bool useTarget = false)
        {
            if (useTarget) man = ArtTarget(arts, world, fighter);
            string own = ArtOf(world.Tables, fighter);
            if (own == null) return null;
            ArtSituation s = ArtSituation(arts, d, world, fighter, man);
            if (s == null) return new ArtChosen { Art = own, Zone = null };
            // (The shield's first: a man with a shield on his arm meets an armed man square before it with its boss.)
            ArtsShield shield = arts.Shield;
            if (s.MyShield && s.Armed && (fighter.Weapon?.Held ?? false) && s.Distance < shield.Within && Math.Abs(s.Bearing) < shield.Ahead && s.Square)
            {
                WeaponHarm harm = fighter.Weapon.Spec.Harm;
                return new ArtChosen { Art = (harm.Thrust?.Pierce ?? 0) > (harm.Swing?.Cut ?? 0) ? "artShieldBashThrust" : "artShieldBash", Zone = null };
            }
            if (arts.Choices.TryGetValue(own, out ArtChoice[] choices))
                foreach (ArtChoice choice in choices) // js-for-of
                    if (ChoiceHolds(own, choice.Art, s)) return new ArtChosen { Art = choice.Art, Zone = choice.Zoned ? ChoiceZone(own, choice.Art, s) : null };
            return new ArtChosen { Art = own, Zone = null };
        }

        // ---- weaponarts.js:214 artOf --------------------------------------------------------------------------------------------------------

        /// <summary>His family's own art (a move with `art`): his weapon's, or empty-handed his style's (or its fallback's); null for none.</summary>
        public static string ArtOf(Tables t, Fighter fighter)
        {
            if (fighter == null || fighter.Mount != null) return null;
            Weapon weapon = fighter.Weapon?.Held ?? false ? fighter.Weapon : null;
            if (weapon != null && (weapon.Spec.Ranged == true || weapon.Spec.Shot != null || weapon.Spec.Bow == true)) return null;
            // Empty-handed: his style's, or (a weapon style disarmed) the style he falls back on.
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            string name = weapon != null ? weapon.Spec.Art : style?.Art ?? (style?.Fallback != null ? Arms.StyleOf(t, style.Fallback)?.Art : null);
            return name != null && name.Length > 0 && MoveOf(t, name)?.Art == true ? name : null;
        }

        // ---- weaponarts.js:225 artPrimed ----------------------------------------------------------------------------------------------------

        /// <summary>Whether his art is charged (or a grenade is carried).</summary>
        public static bool ArtPrimed(ArtsTable arts, Tables t, Fighter fighter)
        {
            // (A grenade still carried: the button is its, ready whatever his blood.)
            if (ThrowableFns.ThrowableOf(t, fighter) != null) return true;
            return ArtOf(t, fighter) != null && (fighter.ArtCharged == true || (fighter.Adrenaline ?? 0) >= arts.Ready);
        }

        // ---- weaponarts.js:235 artBlocked ---------------------------------------------------------------------------------------------------

        /// <summary>What keeps the art from him now: 'none' (no art, or not charged), 'busy', a grenade's throwBlocked; null when it can be made.</summary>
        public static string ArtBlocked(ArtsTable arts, Tables t, Fighter fighter)
        {
            // (A grenade: costs no more breath than a throw; held back only while he is busy, `busy`.)
            if (ThrowableFns.ThrowableOf(t, fighter) != null) return ThrowableFns.ThrowBlocked(t, fighter);
            string name = ArtOf(t, fighter);
            if (name == null || !ArtPrimed(arts, t, fighter)) return "none";
            // (Locked with him, a thrower's art is his throw from the hold: not kept from him.)
            // (`!fighter.clinch.art`: Clinch has no `art` field (census), so a hold is never an art's here: findings/b1b.md.)
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            bool throwing = fighter.Clinch != null && (style?.Throws != null || style?.ShoulderThrow != null);
            // (His blade held in a body, physics/lodge.js: busy until it is out.)
            if (fighter.State != "up" || fighter.Punch != null || fighter.Crawling == true || fighter.Netted != null || fighter.Pain != null || (fighter.Clinch != null && !throwing) || fighter.Rush != null) return "busy";
            return null;
        }

        // ---- weaponarts.js:248 artReady -----------------------------------------------------------------------------------------------------

        public static bool ArtReady(ArtsTable arts, Tables t, Fighter fighter) => ArtBlocked(arts, t, fighter) == null;

        // ---- weaponarts.js:253 artTarget ----------------------------------------------------------------------------------------------------

        /// <summary>The man the art is aimed at: his man, up and an enemy, within his reach and ARTS.offerBeyond; else null (it goes into the air).</summary>
        public static Fighter ArtTarget(ArtsTable arts, World world, Fighter fighter)
        {
            Fighter man = Arms.OpponentFor(world, fighter);
            if (man == null || man.State != "up" || !IntentFns.Hostile(man, fighter)) return null;
            double distance = JsMath.Hypot(man.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
            return distance <= Wounding.ReachOf(fighter) + arts.OfferBeyond ? man : null;
        }

        // ---- weaponarts.js:261 artIntoAir ---------------------------------------------------------------------------------------------------

        private static double[] ArtIntoAir(World world, Fighter fighter)
        {
            double[] hips = Fighters.Point(fighter.X, P.Pelvis);
            Fighter man = Arms.OpponentFor(world, fighter);
            double[] way = { JsMath.Cos(fighter.Yaw), -JsMath.Sin(fighter.Yaw) };
            if (man != null)
            {
                double[] off = { man.X[P.Pelvis * 3] - hips[0], man.X[P.Pelvis * 3 + 2] - hips[2] };
                double length = JsMath.Hypot(off[0], off[1]);
                if (length > 1e-3) way = new[] { off[0] / length, off[1] / length };
            }
            double reach = Wounding.ReachOf(fighter) * 0.9;
            return new[] { hips[0] + way[0] * reach, fighter.X[P.Neck * 3 + 1] - 0.1, hips[2] + way[1] * reach };
        }

        // ---- weaponarts.js:275 artLabel -----------------------------------------------------------------------------------------------------

        /// <summary>The art's button label: a grenade's, the art the moment asks for (with a world), or his family's.</summary>
        public static string ArtLabel(ArtsTable arts, AiData d, Tables t, Fighter fighter, World world = null)
        {
            ThrowableSpec grenade = ThrowableFns.ThrowableOf(t, fighter);
            if (grenade != null) return grenade.Label;
            string name = world != null ? ChooseArt(arts, d, world, fighter, null, useTarget: true)?.Art : ArtOf(t, fighter);
            return name != null && arts.Labels.TryGetValue(name, out string label) ? label : "Art";
        }

        // ---- weaponarts.js:287 startArt -----------------------------------------------------------------------------------------------------

        /// <summary>The art made now, if it is ready: a grenade thrown, else the art the moment asks for (a strike, or a hold for a throw or a stab).</summary>
        public static bool StartArt(ArtsTable arts, AiData d, World world, Fighter fighter)
        {
            Tables t = world.Tables;
            if (!ArtReady(arts, t, fighter)) return false;
            // A grenade first: thrown (physics/throwable.js), the art left charged for after.
            if (ThrowableFns.ThrowableOf(t, fighter) != null) return ThrowableFns.StartThrow(world, fighter);
            Fighter man = ArtTarget(arts, world, fighter);
            // The art the moment asks for (chooseArt): a strike, or a hold taken for a throw or a stab (`kind: 'clinch'`, grappling.js).
            ArtChosen chosen = ChooseArt(arts, d, world, fighter, man);
            string name = chosen.Art;
            string zone = chosen.Zone;
            MoveSpec spec = MoveOf(t, name);
            if (spec.Kind == "clinch")
            {
                bool holding = man != null && fighter.Clinch != null && fighter.Clinch.Target == man.Id;
                if (man == null || (!holding && !IntentFns.Perform(world, fighter, name))) return false;
                // `fighter.clinch.art = { throw, then, zone }`: Clinch has no `art` field (no census fight made an art's hold), and grappling.js reads it.
                throw new NotPortedException("weaponarts.js:300 fighter.clinch.art = { throw, then, zone }: Clinch has no `art` field (census; grappling.js reads it): CORE-FIX");
            }
            if (!IntentFns.ThrowPunch(world, fighter, name, zone ?? spec.Zones[0], at: man != null ? null : ArtIntoAir(world, fighter))) return false;
            if (spec.TrueEdge == true) fighter.Punch.EdgeTilt = 0;
            fighter.ArtCharged = false;
            fighter.Adrenaline = Js.Max(0, (fighter.Adrenaline ?? 0) - arts.Spend);
            var made = new SimEvent { Time = world.Time, Kind = "art", Attacker = fighter.Id, Defender = man?.Id, Punch = name, Effects = new List<string> { arts.Labels.TryGetValue(name, out string label) ? label : name } };
            made.JsKeysFrom("time", "kind", "attacker", "defender", "punch", "effects");
            world.Events.Add(made);
            // The man played's: the mortal blow heard over his weapon (audio/families.js mortal).
            if (fighter.Player == true && world.Ear != null) SoundLog.SoundEvent(world, "mortal", Fighters.Point(fighter.X, P.Head), SoundLog.Data(new Sound { Who = fighter.Id }, "at", "who"));
            return true;
        }

        // ---- weaponarts.js:315 feelAdrenaline -----------------------------------------------------------------------------------------------

        /// <summary>The player's adrenaline this step: the fight's surges since the last, danger near, the fade; the charge banked at ARTS.ready.</summary>
        public static void FeelAdrenaline(ArtsTable arts, AiData d, World world, Fighter fighter, double dt)
        {
            Tables t = world.Tables;
            List<SimEvent> events = world.Events;
            if ((fighter.ArtEventCursor ?? 0) > events.Count) fighter.ArtEventCursor = events.Count;
            ArtsSurge spec = arts.Surge;
            double gain = AiFns.AdrenalineGain(fighter);
            double level = (fighter.Adrenaline ?? 0) * JsMath.Pow(0.5, dt / d.Ai.Ai.Adrenaline.HalfLife);
            for (int index = (int)(fighter.ArtEventCursor ?? 0); index < events.Count; index += 1)
            {
                SimEvent e = events[index];
                // (ai.js's own: a man put down, a very hard blow survived, a stagger.)
                fighter.Adrenaline = level;
                AiFns.Surge(d, t, fighter, e);
                level = fighter.Adrenaline ?? double.NaN;
                Fighter other = FighterAt(world, e.Attacker == fighter.Id ? e.Defender : e.Attacker);
                if (e.Kind == "landed" && other != null && IntentFns.Hostile(other, fighter))
                {
                    double joules = e.Energy ?? 0;
                    if (e.Attacker == fighter.Id) level += Js.Min(spec.LandedMost, spec.Landed + spec.LandedJoules * joules) * gain;
                    else if (e.Defender == fighter.Id) level += Js.Min(spec.HurtMost, spec.Hurt + spec.HurtJoules * joules) * gain;
                }
                if (e.Kind == "killed" && e.Attacker == fighter.Id && e.Fighter != fighter.Id) level += spec.Kill * gain;
                if (e.Kind == "deflect" && e.Fighter == fighter.Id && arts.DeflectCharges && ArtOf(t, fighter) != null)
                {
                    level = Js.Max(level, arts.Ready);
                    fighter.ArtCharged = true;
                }
            }
            fighter.ArtEventCursor = events.Count;
            // Danger near: enemies on their feet close by hold him keyed up.
            ArtsDanger danger = arts.Danger;
            double[] hips = Fighters.Point(fighter.X, P.Pelvis);
            double near = 0;
            foreach (Fighter other in world.Fighters) // js-for-of
            {
                if (other == fighter || other.State != "up" || !IntentFns.InFight(other) || !IntentFns.Hostile(other, fighter)) continue;
                if (JsMath.Hypot(other.X[P.Pelvis * 3] - hips[0], other.X[P.Pelvis * 3 + 2] - hips[2]) < danger.Within) near += 1;
            }
            double floor = Js.Min(danger.Most, danger.PerFoe * near) * gain;
            if (level < floor) level = Js.Min(floor, level + danger.Rate * dt);
            fighter.Adrenaline = Js.Min(1, level);
            // The charge banked the moment his blood is up with a weapon that has an art (kept till he makes it).
            if (fighter.Adrenaline >= arts.Ready && ArtOf(t, fighter) != null) fighter.ArtCharged = true;
        }
    }
}
