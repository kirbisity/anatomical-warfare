// Slice C7.5c (ranged.js, suppression.js, cover.js, net.js, throwable.js, beltpistol.js, whip.js): what the seven modules share.
// - ShotPending: the functions of other slices they call, each a placeholder that throws NotPortedException naming its source line and
//   its slice (never a made-up value). Integration replaces each call by the owner's port; the provisional result types below go with them.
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
    /// <summary>closestBetween's result (physics.js:8279): `{ onFirst, onSecond, s, t }`. Provisional: C7.4a ports the function and its type.</summary>
    public sealed class SegmentMeet
    {
        public double[] OnFirst;
        public double[] OnSecond;
        public double S;
        public double T;
    }

    /// <summary>What a kit stops at a place (physics.js:969 protectionAt's guard; gaps.js:139 gapUnder's `{ blunt, cut, pierce }`). Provisional (C7.1, C7.4b).</summary>
    public sealed class PartGuard
    {
        public double? Blunt;
        public double? Cut;
        public double? Pierce;
        public bool? Deflects;
    }

    /// <summary>gaps.js:213 hungOff's `{ under, share }`. Provisional (C7.4b).</summary>
    public sealed class HungOffResult
    {
        public PartGuard Under;
        public double Share;
    }

    /// <summary>gaps.js:29 gapsOf's object, as far as these modules read it (`closed`). Provisional (C7.4b).</summary>
    public sealed class GapsView
    {
        public string[] Closed;
    }

    /// <summary>mounted.js:76 gaitAt's gait, as far as these modules read it (`name`). Provisional (C7.5b).</summary>
    public sealed class GaitView
    {
        public string Name;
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
        public static double[] Point(double[] array, int index) => throw Not("physics.js:2801 point (C7.1)");
        public static double[] ToWorld(Fighter fighter, double[] local) => throw Not("physics.js:2815 toWorld (C7.1)");
        public static double[] ToLocal(Fighter fighter, double[] world) => throw Not("physics.js:2820 toLocal (C7.1)");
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
        public static ShieldDisc ShieldDiscOf(Fighter fighter) => throw Not("physics.js:2081 shieldDisc (C7.2)");
        public static bool InFight(Fighter fighter) => throw Not("physics.js:3982 inFight (C7.3b)");
        public static bool Hostile(Fighter first, Fighter second) => throw Not("physics.js:3991 hostile (C7.3b)");
        public static void BreakJoint(World world, Fighter fighter, string joint) => throw Not("physics.js:7362 breakJoint (C7.2)");
        public static double FloorUnder(Arena arena, double z, double x = 0, double y = 0) => throw Not("physics.js:7608 floorUnder (C7.2)");
        public static List<CapsuleCacheList> Capsules(Fighter fighter) => throw Not("physics.js:7897 capsules (C7.3a)");
        /// <summary>capsuleEnds' `[a, b]` (world points of the capsule's ends).</summary>
        public static double[][] CapsuleEnds(Fighter fighter, CapsuleCacheList capsule) => throw Not("physics.js:7954 capsuleEnds (C7.3a)");
        public static SegmentMeet ClosestBetween(double[] p1, double[] q1, double[] p2, double[] q2) => throw Not("physics.js:8279 closestBetween (C7.4a)");
        public static double SurfaceCurve(Fighter defender, string key) => throw Not("physics.js:9192 surfaceCurve (C7.4a)");
        public static double GlanceShare(double curve, double[] dir, double[] normal) => throw Not("physics.js:9200 glanceShare (C7.4a)");
        public static double PoiseOf(Fighter fighter) => throw Not("physics.js:9653 poiseOf (C7.4a)");
        public static void Wound(Fighter defender, string kind, double joules, string key, Fighter attacker) => throw Not("physics.js:10154 wound (C7.4b)");
        public static void Daze(World world, Fighter fighter, double share, SimEvent @event) => throw Not("physics.js:11477 daze (C7.2)");
        public static void Stagger(World world, Fighter fighter, double severity, SimEvent @event, bool anyone) => throw Not("physics.js:11513 stagger (C7.2)");
        // physics.js past :11520 is in no row of ENGINE-DESIGN 6; the wounds' slice (C7.4b) is the nearest.
        public static void ReelBy(World world, Fighter fighter, double share, SimEvent @event) => throw Not("physics.js:11559 reelBy (C7.4b)");
        public static void AddDamage(Fighter fighter, string key, double deltaV, bool blocked) => throw Not("physics.js:11694 addDamage (C7.4b)");
        public static void KnockOut(World world, Fighter defender, SimEvent @event, string reason, string kind) => throw Not("physics.js:11885 knockOut (C7.4b)");
        /// <summary>moves.js:502 `STYLES[key]`: the styles are not on Tables (Moves.Load is, but nothing holds it for a world).</summary>
        public static StyleSpec StyleOf(World world, string key) => throw Not("moves.js:502 STYLES on the world's tables (C7.1)");

        // ---- body.js ----
        /// <summary>body.js:1091 `normaliseInputs({ ...PRESETS.contender, sex: 'male', heightCm: 178, frame: 'medium', exercise: 0.4, outfit: null, accessories: [] })` (ranged.js:235).</summary>
        public static BodyInputs ReferenceInputs(Tables t) => throw Not("body.js:1091 normaliseInputs (C6b.3)");
        public static BodyModel BuildBody(BodyInputs inputs) => throw Not("body.js:1117 buildBody (C6b.3)");
        /// <summary>A body's inputs as outfits.js outfitOf reads them (IOutfitInputs): BodyInputs does not implement the seam yet.</summary>
        public static IOutfitInputs OutfitInputs(BodyInputs inputs) => throw Not("body.js inputs as outfits.js IOutfitInputs (C6b.3)");

        // ---- physics/gaps.js (C7.4b) ----
        public static bool RigidAt(PartGuard covered, GearTraits gear) => throw Not("physics/gaps.js:25 rigidAt (C7.4b)");
        public static GapsView GapsOf(GearTraits gear) => throw Not("physics/gaps.js:29 gapsOf (C7.4b)");
        public static string GapZoneAt(Fighter fighter, string key, double[] point, double[] normal) => throw Not("physics/gaps.js:103 gapZoneAt (C7.4b)");
        public static double GapChance(GearTraits gear, string zone, string mode) => throw Not("physics/gaps.js:123 gapChance (C7.4b)");
        public static PartGuard GapUnder(GearTraits gear, string zone, PartGuard covered) => throw Not("physics/gaps.js:139 gapUnder (C7.4b)");
        public static double GapExposure(Fighter fighter, string key, string zone, double[] point) => throw Not("physics/gaps.js:203 gapExposure (C7.4b)");
        public static HungOffResult HungOff(Fighter fighter, string key) => throw Not("physics/gaps.js:213 hungOff (C7.4b)");

        // ---- physics/mounted.js (C7.5b) ----
        public static GaitView GaitAt(double speed) => throw Not("physics/mounted.js:76 gaitAt (C7.5b)");
        public static bool TurretLaid(Weapon weapon, double[] mark) => throw Not("physics/mounted.js:741 turretLaid (C7.5b)");
        public static void TurretRecoil(World world, Fighter fighter, Weapon weapon, double impulse) => throw Not("physics/mounted.js:754 turretRecoil (C7.5b)");
        /// <summary>harmHorse(world, horse, capsule, { blunt, cut, pierce }, event, attacker).</summary>
        public static void HarmHorse(World world, Horse horse, Capsule capsule, double blunt, double cut, double pierce, SimEvent @event, Fighter attacker) => throw Not("physics/mounted.js:1551 harmHorse (C7.5b)");
        public static void BringDown(World world, Horse horse, string reason) => throw Not("physics/mounted.js:1666 bringDown (C7.5b)");
        public static void StartleHorses(World world, double[] at, double loud, Fighter shooter) => throw Not("physics/mounted.js:2159 startleHorses (C7.5b)");

        // ---- physics/flame.js (C7.5e), physics/fieldworks.js (C7.5d) ----
        public static void FlamePulse(World world, Fighter fighter, Weapon weapon) => throw Not("physics/flame.js:161 flamePulse (C7.5e)");
        public static WorksScreens WorksOf(Arena arena) => throw Not("physics/fieldworks.js:218 worksOf (C7.5d)");
        public static double WalkingDistance(World world, double[] from, double[] to) => throw Not("physics/fieldworks.js:699 walkingDistance (C7.5d)");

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
    /// The keys the field census never saw on the world or a fighter (needs/c7-5c-shot.md): no C# World can hold one (the codec fails on the key),
    /// so a read is the source's undefined, and a write throws until the census types the key (E3).
    /// </summary>
    internal static class CensusGap
    {
        /// <summary>`world.ear` (audio/engine.js sets it for the man played): undefined.</summary>
        public static bool Ear(World world) => false;

        /// <summary>`world.stage` (a level's stage, level mode: ranged.js:891, :1100, :1122): undefined.</summary>
        public static StageView Stage(World world) => null;

        /// <summary>`world.nets` (net.js:22): undefined.</summary>
        public static List<NetInFlight> Nets(World world) => null;

        /// <summary>`world.hangFires` (ranged.js:924, :1117): undefined.</summary>
        public static List<HangFire> HangFires(World world) => null;

        /// <summary>`fighter.supplied` (ranged.js:495): undefined.</summary>
        public static double? Supplied(Fighter fighter) => null;

        /// <summary>`weapon.turret` (mounted.js sets a turret's cradle on the weapon; ranged.js:367, :1155): undefined.</summary>
        public static bool Turret(Weapon weapon) => false;

        /// <summary>`weapon.turretMark` (mounted.js; ranged.js:367): undefined.</summary>
        public static double[] TurretMark(Weapon weapon) => null;

        /// <summary>`horse.spec.machine` (a robot's mount, robotdogs.js; ranged.js:351): the census's horse spec has no such key, undefined.</summary>
        public static bool HorseMachine(Horse horse) => false;

        public static NotPortedException Write(string key, string source) => new NotPortedException("census: " + key + " (" + source + ") has no field until E3 types it");
    }

    /// <summary>`world.stage` as ranged.js reads it (`damp`). Never made: no C# world has a stage (CensusGap.Stage).</summary>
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
