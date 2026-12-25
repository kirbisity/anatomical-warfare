// Slice B3-S: the world changing after world 0, for the modes (src/physics.js:2183-2268): a man's headgear worn again (refreshProps :2189),
// a man put in other clothes where he stands (reclothe :2200, level mode's loot and helm), a man made new in place (reviveFighter :2235,
// the Last Gate's wakes and level mode's respawns) and a man added to a world already made (joinWorld :2257, Battle Mode's guards).
// wornProps :2184, onOpenGround :2146 and createWorld's riding test are Worlds.cs's (made internal for these).
//
// reviveFighter keeps the man as the same object (the world, the horses and the modes hold him by reference) and makes him over from a
// fighter made new: `for (const key of Object.keys(fighter)) if (!(key in fresh)) delete fighter[key]; Object.assign(fighter, fresh,
// { arena, spawn, dormant, walking, player })`. A C# object cannot take another's fields by assignment, so every public field of the fresh
// man is copied onto him (reflection over Fighter's public instance fields: the census' fields and their setter-logged storage, which is
// all a Fighter holds; the codec binds the same fields), and his key log takes the two statements as they run: each of his keys the fresh
// man lacks deleted, each of the fresh man's set in its order (holding undefined where his does), then the five kept keys set, so a key
// new to him goes last (PLAN-B3 risk 4: Object.keys' order, which a save shows).
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Revive
    {
        /// <summary>refreshProps(world, fighter) (physics.js:2189): his headgear props replaced by those his inputs now ask for, worn again.</summary>
        public static void RefreshProps(World world, Fighter fighter)
        {
            // (`world.props ?? []` filtered: a new array, the others' props kept in their order.)
            List<Prop> had = world.Props;
            var props = new List<Prop>(had != null ? had.Count + 2 : 2);
            if (had != null)
            {
                for (int i = 0; i < had.Count; i++) if (had[i].Owner != fighter.Id) props.Add(had[i]);
            }
            world.Props = props;
            world.JsSet("props");
            Worlds.WornProps(world.Tables, world.Memo, fighter, props);
        }

        /// <summary>
        /// reclothe(world, fighter, inputs) (physics.js:2200), level mode: a fighter in other clothes (a dead man's outfit, a helm taken off)
        /// where he stands. His body is built again from <paramref name="inputs"/> (masses, radii, gear: armour, helm, footing) and the weight of
        /// what he holds put back on it; everything that has happened to him (wounds, blood, bones, stamina, his weapon and where it points, his
        /// place and pose) is left as it is. The caller redraws him.
        /// </summary>
        public static void Reclothe(World world, Fighter fighter, BodyInputs inputs)
        {
            Tables t = world.Tables;
            MemoTables memo = world.Memo;
            BodyModel body = Bodies.BuildBody(t, t.Moves, memo, inputs);
            fighter.Body = body;
            fighter.JsSet("body");
            double[] masses = body.Masses;
            var invMass = new double[masses.Length];
            for (int i = 0; i < masses.Length; i++) invMass[i] = 1 / masses[i];
            fighter.InvMass = invMass;
            fighter.JsSet("invMass");
            fighter.Radius = Fighters.ParticleRadii(t, memo, body);
            fighter.JsSet("radius");
            Weapon[] held = { fighter.Weapon, fighter.OffWeapon };
            for (int w = 0; w < held.Length; w++)
            {
                Weapon weapon = held[w];
                if (weapon == null || !weapon.Held || weapon.Spec.Mounted == true) continue;
                bool second = ReferenceEquals(weapon, fighter.OffWeapon);
                double mass = weapon.Spec.Mass ?? double.NaN;
                if (second) Arms.AddParticleMass(fighter, P.LHand, mass);
                else
                {
                    HandSharesResult shares = Weapons.HandShares(weapon.Spec);
                    Arms.AddParticleMass(fighter, Fighters.ParticleIndex(t, weapon.Main + "Hand"), mass * shares.Main);
                    if (shares.Off != 0 && !double.IsNaN(shares.Off)) Arms.AddParticleMass(fighter, Fighters.ParticleIndex(t, weapon.Off + "Hand"), mass * shares.Off);
                }
                weapon.Handling = HandlingFns.HandlingOf(t.Handling, body, HandlingSpec.Of(weapon.Spec));
                weapon.JsSet("handling");
            }
            if (fighter.Shield != null)
            {
                Arms.AddParticleMass(fighter, P.LHand, fighter.Shield.Spec.Mass * 0.6);
                Arms.AddParticleMass(fighter, P.LElbow, fighter.Shield.Spec.Mass * 0.4);
            }
            fighter.CapsuleCache = null;
            fighter.JsSetUndefined("capsuleCache");
            fighter.DamageVersion += 1;
            // (Other armour: none of its wear, physics/armourwear.js.)
            fighter.ArmourWear = null;
            fighter.JsSet("armourWear");
            // (Other clothes keep heat in, and cost breath to move in, as they do: worked out again.)
            fighter.Heat.Kit = null;
            RefreshProps(world, fighter);
        }

        /// <summary>reviveFighter's `shield` option (physics.js:2235): undefined (what his style gives), null (none) or a shield kind.</summary>
        public readonly struct ShieldChoice
        {
            /// <summary>The source's `shield !== undefined`.</summary>
            public readonly bool Given;

            /// <summary>The kind; null for `null`.</summary>
            public readonly string Kind;

            private ShieldChoice(bool given, string kind)
            {
                Given = given;
                Kind = kind;
            }

            /// <summary>`shield` not given: what his style gives him.</summary>
            public static ShieldChoice AsStyled => new ShieldChoice(false, null);

            /// <summary>`shield: null`: none.</summary>
            public static ShieldChoice None => new ShieldChoice(true, null);

            /// <summary>`shield: kind`.</summary>
            public static ShieldChoice Of(string kind) => new ShieldChoice(true, kind);
        }

        /// <summary>
        /// reviveFighter(world, fighter, inputs, { at, yaw = fighter.yaw, shield }) (physics.js:2235), level mode and the Last Gate: a fighter
        /// made new where he is, as the same object (his id, corner, section and arena kept): a body built from <paramref name="inputs"/> with
        /// nothing wrong with it, standing at <paramref name="at"/> = [x, y, z] facing <paramref name="yaw"/> (null: his own).
        /// <paramref name="shield"/>: what his style gives, none, or a shield kind. What he had dropped lies no more; his headgear is on his
        /// head. The caller redraws him. Draws from the world's stream (createFighter's draws).
        /// </summary>
        public static void ReviveFighter(World world, Fighter fighter, BodyInputs inputs, double[] at, double? yaw, ShieldChoice shield)
        {
            Tables t = world.Tables;
            double facing = yaw ?? fighter.Yaw;
            int id = fighter.Id;
            JsKeyLog had = ((IJsKeyLogged)fighter).KeyLog;
            // (`const { id, corner, arena, spawn, dormant, walking, player } = fighter`: each, and whether it is undefined there.)
            Arena arena = fighter.Arena;
            Spawn spawn = fighter.Spawn;
            bool? dormant = fighter.Dormant;
            bool? walking = fighter.Walking;
            bool? player = fighter.Player;
            var undefinedKept = new bool[5];
            undefinedKept[0] = arena == null && Undefined(had, "arena");
            undefinedKept[1] = spawn == null && Undefined(had, "spawn");
            undefinedKept[2] = dormant == null && Undefined(had, "dormant");
            undefinedKept[3] = walking == null && Undefined(had, "walking");
            undefinedKept[4] = player == null && Undefined(had, "player");
            Fighter fresh = Fighters.CreateFighter(t, world.Memo, inputs, id, fighter.Corner, at[0], facing, world.Rng);
            world.WearHeadPiece(fresh);
            if (shield.Given && fresh.Shield != null && fresh.Shield.Kind != shield.Kind)
            {
                Arms.AddParticleMass(fresh, P.LHand, -fresh.Shield.Spec.Mass * 0.6);
                Arms.AddParticleMass(fresh, P.LElbow, -fresh.Shield.Spec.Mass * 0.4);
                fresh.Shield = null;
                fresh.JsSet("shield");
            }
            if (!string.IsNullOrEmpty(shield.Kind) && fresh.Shield == null)
            {
                ShieldSpec spec = t.Weapons.Shields[shield.Kind];
                fresh.Shield = new Shield { Kind = shield.Kind, Spec = spec, Strain = null, Wear = null };
                fresh.JsSet("shield");
                Arms.AddParticleMass(fresh, P.LHand, spec.Mass * 0.6);
                Arms.AddParticleMass(fresh, P.LElbow, spec.Mass * 0.4);
            }
            // `for (const key of Object.keys(fighter)) if (!(key in fresh)) delete fighter[key]` (the fields take the fresh man's below).
            JsKeyLog made = ((IJsKeyLogged)fresh).KeyLog;
            if (had != null && made != null)
            {
                JsKeyLog own = had.Copy();
                for (int i = 0; i < own.Count; i++) if (!made.Has(own.KeyAt(i))) fighter.JsDelete(own.KeyAt(i));
            }
            // `Object.assign(fighter, fresh, ...)`: the fresh man's fields onto him, each of his keys set in its order.
            CopyFields(fresh, fighter);
            if (made != null)
                for (int i = 0; i < made.Count; i++)
                {
                    if (made.UndefinedAt(i)) fighter.JsSetUndefined(made.KeyAt(i));
                    else fighter.JsSet(made.KeyAt(i));
                }
            // `{ arena, spawn, dormant, walking, player }`: his own again, in that order (one neither man had goes last, holding undefined).
            fighter.Arena = arena;
            Kept(fighter, "arena", undefinedKept[0]);
            fighter.Spawn = spawn;
            Kept(fighter, "spawn", undefinedKept[1]);
            fighter.Dormant = dormant;
            Kept(fighter, "dormant", undefinedKept[2]);
            fighter.Walking = walking;
            Kept(fighter, "walking", undefinedKept[3]);
            fighter.Player = player;
            Kept(fighter, "player", undefinedKept[4]);
            Fighters.PlaceOnFloor(fighter, at[0], at[2], at[1], facing);
            for (int i = 0; i < world.Debris.Count; i++)
            {
                Debris piece = world.Debris[i];
                if (piece.Owner == id && piece.Taken != true) piece.Taken = true;
            }
            RefreshProps(world, fighter);
        }

        /// <summary>Whether a key holds undefined in a log (absent, or logged so): a nullish field's JS value.</summary>
        private static bool Undefined(JsKeyLog log, string key)
        {
            if (log == null) return true;
            for (int i = 0; i < log.Count; i++) if (log.KeyAt(i) == key) return log.UndefinedAt(i);
            return true;
        }

        /// <summary>A kept key set on him as `Object.assign`'s third object sets it: holding undefined where he held it so (or had none).</summary>
        private static void Kept(Fighter fighter, string key, bool undefinedValue)
        {
            if (undefinedValue) fighter.JsSetUndefined(key);
            else fighter.JsSet(key);
        }

        /// <summary>`Object.assign(fighter, fresh)`'s values: every public instance field of the fresh man onto him (his key log and its masks are his own, kept by the log calls).</summary>
        private static void CopyFields(Fighter from, Fighter to)
        {
            FieldInfo[] fields = typeof(Fighter).GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++) fields[i].SetValue(to, fields[i].GetValue(from));
        }

        /// <summary>
        /// joinWorld(world, inputs, { corner, at, yaw }) (physics.js:2257): a man added to a world already made (Battle Mode's guards,
        /// battlegeneral.js armGenerals), built from <paramref name="inputs"/> as createWorld builds its men (the saddle weapon for a rider, his
        /// horse under him, his headgear on his head), the next id on <paramref name="corner"/>, standing at <paramref name="at"/> = [x, z]
        /// facing <paramref name="yaw"/>: on the relief where the field has some, on open ground where it has buildings, hidden with his side if
        /// it lies in ambush. Returns him. Draws from the world's stream (createFighter's, the horse's coat).
        /// </summary>
        public static Fighter JoinWorld(World world, BodyInputs inputs, string corner, double[] at, double yaw)
        {
            Tables t = world.Tables;
            MemoTables memo = world.Memo;
            Arena arena = world.Arena;
            bool riding = Worlds.Riding(t, memo, inputs);
            BodyInputs made = riding ? (BodyInputs)Loadout.RidingInputs(t, t.Moves, inputs) : inputs;
            Fighter fighter = Fighters.CreateFighter(t, memo, made, world.Fighters.Count, corner, at[0], yaw, world.Rng);
            world.WearHeadPiece(fighter);
            Fighters.PlaceFighter(fighter, Js.Max(-(arena.HalfX - 0.4), Js.Min(arena.HalfX - 0.4, at[0])), Js.Max(-(arena.HalfZ - 0.4), Js.Min(arena.HalfZ - 0.4, at[1])));
            fighter.Arena = arena;
            fighter.JsSet("arena");
            world.Fighters.Add(fighter);
            // (onOpenGround over him alone: `[fighter]`, so the men already there are not asked.)
            if (arena.Terrain != null) Worlds.OnOpenGround(t, memo, new List<Fighter> { fighter }, arena);
            GridWorks works = FieldWorks.WorksOf(memo, arena);
            double ground = works != null && works.Relief ? FieldWorks.ReliefAt(works, fighter.Root[0], fighter.Root[1]) : 0;
            if (ground != 0 && !riding) Fighters.PlaceOnFloor(fighter, fighter.Root[0], fighter.Root[1], ground, fighter.Yaw);
            if (riding) world.Horses.Add(Mounted.CreateHorse(world, fighter, world.Horses.Count, world.Rng));
            if (world.Ambush != null && world.Ambush.Corner == corner && !world.Ambush.Sprung) fighter.Hidden = true;
            RefreshProps(world, fighter);
            Flame.KindleTorches(world);
            return fighter;
        }
    }
}
