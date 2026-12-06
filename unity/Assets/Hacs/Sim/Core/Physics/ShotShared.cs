// Slice C7.5c (ranged.js, suppression.js, cover.js, net.js, throwable.js, beltpistol.js, whip.js): what the seven modules share.
// - ShotPending: the functions of other slices they call that are not ported yet (C7.1, C7.3b, C7.4b, C6b.3, C7.5d, audio), each a
//   placeholder that throws NotPortedException naming its source line and its slice (never a made-up value). Integration replaces each
//   call by the owner's port; the provisional result types below go with them. (C7.2's, C7.3a's, C7.4a's, C7.5b's and C7.5e's are called.)
// - ShotJs: the JS semantics the modules lean on (undefined in arithmetic, `world.fighters[i]`, a side's particle, truthiness, the untyped
//   records the census left as JsValue).
// - CensusGap: the keys the field census never saw (`world.nets`, `world.hangFires`, `world.stage`, `world.ear`, `fighter.supplied`,
//   `weapon.turret`): a C# World or Fighter that could be loaded never holds one, so a read is the source's undefined and a write throws.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>What a kit stops at a place (physics.js:969 protectionAt's guard; gaps.js:139 gapUnder's `{ blunt, cut, pierce }`). Provisional (C7.1, C7.4b).</summary>
    public sealed class PartGuard
    {
        public double? Blunt;
        public double? Cut;
        public double? Pierce;
        public bool? Deflects;
    }

    /// <summary>fieldworks.js:218 worksOf's compiled works, as far as cover.js reads them (`screens`). Provisional (C7.5d).</summary>
    public sealed class WorksScreens
    {
        public List<ScreenWall> Screens;
    }

    /// <summary>A screen of the works (fieldworks.js:278, :293): `{ a: [x, z], b: [x, z], screenHeight, cover: { material, thick } }`. Provisional (C7.5d).</summary>
    public sealed class ScreenWall
    {
        public double[] A;
        public double[] B;
        public double ScreenHeight;
        public ScreenCover Cover;
    }

    /// <summary>A screen's `cover`: what it is made of and how thick.</summary>
    public sealed class ScreenCover
    {
        public string Material;
        public double Thick;
    }

    /// <summary>The functions of other slices the shot modules call: placeholders until integration (CORE-SEAMS C7.5: an unported path fails loudly).</summary>
    internal static class ShotPending
    {
        private static NotPortedException Not(string source) => new NotPortedException(source);

        // ---- physics.js ----
        public static double[] Point(double[] array, int index) => Fighters.Point(array, index);
        public static double[] ToWorld(Fighter fighter, double[] local) => Fighters.ToWorld(fighter, local);
        public static double[] ToLocal(Fighter fighter, double[] world) => Fighters.ToLocal(fighter, world);
        public static Fighter OpponentFor(World world, Fighter fighter) => throw Not("physics.js:2828 opponentFor (C7.1)");
        public static double[] AimPoint(Fighter target, string zone) => throw Not("physics.js:2856 aimPoint (C7.1)");
        public static Weapon BladeFor(Fighter fighter, MoveSpec spec) => throw Not("physics.js:452 bladeFor (C7.1)");
        public static void DropWeapon(World world, Fighter fighter, string reason, double[] push) => throw Not("physics.js:519 dropWeapon (C7.1)");
        public static void Rearm(World world, Fighter fighter, Weapon weapon) => throw Not("physics.js:698 rearm (C7.1)");
        /// <summary>physics.js:111 `BLOCKING.has(key)`: the arm parts a man guards with.</summary>
        public static bool Blocking(string key) => throw Not("physics.js:111 BLOCKING (C7.1)");
        public static PartGuard ProtectionAt(GearTraits gear, string capsuleKey, double? along = null) => throw Not("physics.js:969 protectionAt (C7.1)");
        public static double AlongPart(Fighter fighter, string key, double[] at) => throw Not("physics.js:1124 alongPart (C7.1)");
        public static void StrainGrip(World world, Fighter fighter, double impulse) => throw Not("physics.js:1213 strainGrip (C7.1)");
        public static bool InFight(Fighter fighter) => throw Not("physics.js:3982 inFight (C7.3b)");
        public static bool Hostile(Fighter first, Fighter second) => throw Not("physics.js:3991 hostile (C7.3b)");
        public static void Wound(Tables t, Fighter defender, string kind, double joules, string key, Fighter attacker) => Wounding.Wound(t, defender, kind, joules, key, attacker);
        // physics.js past :11520 is in no row of ENGINE-DESIGN 6; the wounds' slice (C7.4b) is the nearest.
        public static void ReelBy(World world, Fighter fighter, double share, SimEvent @event) => Wounding.ReelBy(world, fighter, share, @event);
        public static void AddDamage(Tables t, Fighter fighter, string key, double deltaV, bool blocked) => Wounding.AddDamage(t, fighter, key, deltaV, blocked);
        public static void KnockOut(World world, Fighter defender, SimEvent @event, string reason, string kind) => Wounding.KnockOut(world, defender, @event, reason, kind);

        // ---- body.js ----
        /// <summary>body.js:1091 `normaliseInputs({ ...PRESETS.contender, sex: 'male', heightCm: 178, frame: 'medium', exercise: 0.4, outfit: null, accessories: [] })` (ranged.js:235).</summary>
        public static BodyInputs ReferenceInputs(Tables t) => throw Not("body.js:1091 normaliseInputs (C6b.3)");
        public static BodyModel BuildBody(BodyInputs inputs) => throw Not("body.js:1117 buildBody (C6b.3)");
        /// <summary>A body's inputs as outfits.js outfitOf reads them (IOutfitInputs): BodyInputs does not implement the seam yet.</summary>
        public static IOutfitInputs OutfitInputs(BodyInputs inputs) => throw Not("body.js inputs as outfits.js IOutfitInputs (C6b.3)");

        // ---- physics/gaps.js (C7.4b) ----
        public static bool RigidAt(PartGuard covered, GearTraits gear) => throw Not("physics/gaps.js:25 rigidAt (C7.4b)");
        public static GapsView GapsOf(Tables t, GearTraits gear) => Gaps.GapsOf(t, gear);
        public static string GapZoneAt(Tables t, Fighter fighter, string key, double[] point, double[] normal) => Gaps.GapZoneAt(t, fighter, key, point, normal);
        public static double GapChance(Tables t, GearTraits gear, string zone, string mode) => Gaps.GapChance(t, gear, zone, mode);
        /// <summary>gaps.js:139 gapUnder: C7.4b's Gaps.GapUnder, its guard (WoundGuard) to and from this module's PartGuard.</summary>
        public static PartGuard GapUnder(Tables t, GearTraits gear, string zone, PartGuard covered)
        {
            WoundGuard under = Gaps.GapUnder(t, gear, zone, new WoundGuard { Blunt = covered.Blunt, Cut = covered.Cut, Pierce = covered.Pierce, Deflects = covered.Deflects });
            return new PartGuard { Blunt = under.Blunt, Cut = under.Cut, Pierce = under.Pierce };
        }
        public static double GapExposure(Tables t, Fighter fighter, string key, string zone, double[] point) => Gaps.GapExposure(t, fighter, key, zone, point);
        public static HungOffResult HungOff(Tables t, Fighter fighter, string key) => Gaps.HungOff(t, fighter, key);

        /// <summary>hungOff's `under` (an outfit's figures), as the guard the shot meets there.</summary>
        public static PartGuard GuardOf(OutfitGuard guard) => new PartGuard { Blunt = guard.Blunt, Cut = guard.Cut, Pierce = guard.Pierce, Deflects = guard.Deflects };

        // ---- physics/fieldworks.js (C7.5d) ----
        public static WorksScreens WorksOf(Arena arena) => throw Not("physics/fieldworks.js:218 worksOf (C7.5d)");
        public static double WalkingDistance(World world, double[] from, double[] to) => FieldWorks.WalkingDistance(world, from, to);

        // ---- audio/log.js, audio/surface.js: called only under `world.ear` (ShotJs.Ear), which no C# world has (ENGINE-DESIGN 2.4) ----
        /// <summary>soundEvent(world, type, data): `data` as key, value pairs.</summary>
        public static void SoundEvent(World world, string type, params object[] data) => throw Not("audio/log.js:30 soundEvent (audio)");
        public static string CoveringAt(Fighter fighter, string part) => throw Not("audio/log.js:105 coveringAt (audio)");
        public static string ShieldCovering(Shield shield) => throw Not("audio/log.js:129 shieldCovering (audio)");
        /// <summary>soundHit(world, struck, by, part, at, options): `options` as key, value pairs.</summary>
        public static void SoundHit(World world, Fighter struck, Fighter by, string part, double[] at, params object[] options) => throw Not("audio/log.js:192 soundHit (audio)");
        public static void SoundWound(World world, Fighter fighter, string kind, double severity, double[] at) => throw Not("audio/log.js:204 soundWound (audio)");
        public static void SoundVoice(World world, Fighter fighter, string kind, double strength, params object[] more) => throw Not("audio/log.js:214 soundVoice (audio)");
        public static string SurfaceAt(World world, double x, double y, double z) => throw Not("audio/surface.js:130 surfaceAt (audio)");
    }

    /// <summary>
    /// The keys the field census lacked on the world or a fighter (needs/c7-5c-shot.md). E4a typed all but `world.hangFires` (no World field: a
    /// read is the source's undefined, a write throws) and `world.stage.damp` (Stage has no `damp`: undefined).
    /// </summary>
    internal static class CensusGap
    {
        /// <summary>`world.ear` (audio/engine.js sets it for the man played).</summary>
        public static bool Ear(World world) => world.Ear != null;

        /// <summary>`world.stage` (a level's stage, level mode: ranged.js:891, :1100, :1122), with its `damp` (no Stage field: undefined).</summary>
        public static StageView Stage(World world) => world.Stage == null ? null : new StageView();

        /// <summary>`world.nets` (net.js:22).</summary>
        public static List<NetInFlight> Nets(World world) => world.Nets;

        /// <summary>`world.hangFires` (ranged.js:924, :1117): no World field, undefined.</summary>
        public static List<HangFire> HangFires(World world) => null;

        /// <summary>`fighter.supplied` (ranged.js:495).</summary>
        public static double? Supplied(Fighter fighter) => fighter.Supplied;

        /// <summary>`weapon.turret` (mounted.js sets a turret's cradle on the weapon; ranged.js:367, :1155), truthy.</summary>
        public static bool Turret(Weapon weapon) => weapon.Turret != null;

        /// <summary>`weapon.turretMark` (mounted.js; ranged.js:367).</summary>
        public static double[] TurretMark(Weapon weapon) => weapon.TurretMark;

        /// <summary>`horse.spec?.machine` (a robot's mount, robotdogs.js; ranged.js:351): a horse's breed has no such key.</summary>
        public static bool HorseMachine(Horse horse) => (horse.Spec as RobotDog)?.Machine == true;

        public static NotPortedException Write(string key, string source) => new NotPortedException("census: " + key + " (" + source + ") has no field until E3 types it");
    }

    /// <summary>`world.stage` as ranged.js reads it (`damp`: the census' Stage has none, so undefined).</summary>
    public sealed class StageView
    {
        public CfgWorldDamp Damp;
    }

    /// <summary>A shot that hung fire (ranged.js:1117): `{ fighter, weapon, aimedAt, aimedId, at }`. A census gap: `world.hangFires` is never held.</summary>
    public sealed class HangFire
    {
        public double Fighter;
        public Weapon Weapon;
        public double[] AimedAt;
        public double? AimedId;
        public double At;
    }

    /// <summary>The JS semantics the shot modules share.</summary>
    internal static class ShotJs
    {
        /// <summary>A number the source may hold undefined, in arithmetic: NaN where it does.</summary>
        public static double U(double? x) => x ?? double.NaN;

        /// <summary>`world.fighters[index]`: null (undefined) for an index that is not one of the list's.</summary>
        public static Fighter FighterAt(World world, double index)
        {
            if (!(index >= 0) || index >= world.Fighters.Count || index != System.Math.Floor(index)) return null;
            return world.Fighters[(int)index];
        }

        /// <summary>`P[`${side}Hand`]`.</summary>
        public static int Hand(string side) => side == "l" ? P.LHand : side == "r" ? P.RHand : throw Side(side, "Hand");

        /// <summary>`P[`${side}Shoulder`]`.</summary>
        public static int Shoulder(string side) => side == "l" ? P.LShoulder : side == "r" ? P.RShoulder : throw Side(side, "Shoulder");

        /// <summary>`P[`${side}Elbow`]`.</summary>
        public static int Elbow(string side) => side == "l" ? P.LElbow : side == "r" ? P.RElbow : throw Side(side, "Elbow");

        private static System.InvalidOperationException Side(string side, string part) =>
            new System.InvalidOperationException("P[" + (side ?? "undefined") + part + "] is not a particle (the source would read undefined there)");

        /// <summary>JS truthiness of a JsValue.</summary>
        public static bool Truthy(JsValue value)
        {
            switch (value.Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null: return false;
                case JsKind.Bool: return value.Bool;
                case JsKind.Number: return value.Number != 0 && !double.IsNaN(value.Number);
                case JsKind.String: return !string.IsNullOrEmpty(value.Text);
                default: return true;
            }
        }

        /// <summary>A record the census left untyped (a JsValue holding an object), as the codec holds one: null if it holds none.</summary>
        public static OrderedMap<string, JsValue> Record(JsValue value) => value.Kind == JsKind.Object ? value.Object as OrderedMap<string, JsValue> : null;

        /// <summary>`record?.[key]`: undefined where the record or the key is not there.</summary>
        public static JsValue Get(JsValue value, string key)
        {
            OrderedMap<string, JsValue> record = Record(value);
            return record != null && record.TryGetValue(key, out JsValue held) ? held : JsValue.Undefined;
        }

        /// <summary>`record.key` in arithmetic: its number, NaN for anything else (undefined).</summary>
        public static double Num(JsValue value, string key)
        {
            JsValue held = Get(value, key);
            return held.Kind == JsKind.Number ? held.Number : double.NaN;
        }

        /// <summary>`record.key` as a number or undefined (null): for `?? fallback`.</summary>
        public static double? NumOrNull(JsValue value, string key)
        {
            JsValue held = Get(value, key);
            if (held.Kind == JsKind.Number) return held.Number;
            return held.IsNullish ? (double?)null : double.NaN;
        }

        /// <summary>`record.key = value` (a key it lacks goes last, as a JS object's).</summary>
        public static void Set(JsValue record, string key, JsValue value) => Record(record)[key] = value;

        /// <summary>A fresh JS object literal, its keys in the order given.</summary>
        public static JsValue NewRecord(params (string Key, JsValue Value)[] entries)
        {
            var record = new OrderedMap<string, JsValue>(true);
            for (int i = 0; i < entries.Length; i++) record[entries[i].Key] = entries[i].Value;
            return JsValue.OfObject(record);
        }

        /// <summary>`table[region]` of a { head, torso, limb } table (bulletRegion's three).</summary>
        public static double ByRegion(string region, double head, double torso, double limb) =>
            region == "head" ? head : region == "torso" ? torso : region == "limb" ? limb : double.NaN;

        /// <summary>`table[region]` of a scaled region table.</summary>
        public static double ByRegion(string region, RegionTable table) => ByRegion(region, table.Head, table.Torso, table.Limb);
    }
}
