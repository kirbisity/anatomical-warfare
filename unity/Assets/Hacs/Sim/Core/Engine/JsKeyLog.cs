// Slice E4b (1): a JS object's own keys, in Object.keys order, each with whether it holds `undefined`, kept on the C# object for the classes
// whose key order and presence depend on the fight's history (World, Arena, Fighter, Horse, Intent, Weapon, Soft, GridWorksSoft).
//
// Why: a C# field cannot say whether the JS object has its key, or in which order the keys came. A JS object takes a new key last
// (physics.js:3356 builds the intent from a literal, then adds sway, bank, roll, reachOut by branch), and `o.k = undefined` adds a key that
// holds undefined. The codec wrote a new object's keys in the census' order ([JsKeys], [JsKeyOrders]) and a loaded one's in the row's order
// then every key set since in the census' order, so a phase that adds keys in another order, or adds one holding undefined, diffs from
// the JS (SnapshotDiff compares the order exactly). The tables' records keep theirs the same way (TableRecord.SetKey).
//
// Who writes it: the codec, when it loads an object of such a class (the row's keys and undefined flags); the porting code, at the JS
// statement that adds, sets to undefined or deletes a key (JsKeyLogs.JsSet, JsSetUndefined, JsDelete), and where the JS makes such an
// object from a literal (JsKeyLogs.JsKeysFrom, the literal's keys in its order). An object with no log (made by code not yet ported with
// one) is written as before: the census' order. The codec writes a logged object's keys in the log's order, then any key the code gave
// a value without logging it, in the census' order (as a loaded object's were before E4b), so a round trip is byte-equal to before.
using System;
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>A JS object's own keys in Object.keys order, each with whether it holds undefined (E4b).</summary>
    public sealed class JsKeyLog
    {
        private readonly List<string> _keys;
        private readonly List<bool> _undefined;

        private JsKeyLog(int capacity)
        {
            _keys = new List<string>(capacity);
            _undefined = new List<bool>(capacity);
        }

        /// <summary>The keys of a literal <c>{ k1: v1, k2: v2 ... }</c>, none holding undefined (log one that does with Set(key, true)).</summary>
        public static JsKeyLog Of(params string[] keys)
        {
            var log = new JsKeyLog(keys.Length + 8);
            for (int i = 0; i < keys.Length; i++) log.Set(keys[i]);
            return log;
        }

        /// <summary>The codec's: a loaded row's keys, and per key whether it held undefined (null where none did).</summary>
        internal static JsKeyLog FromRow(IList<string> keys, IList<bool> undefinedFlags)
        {
            var log = new JsKeyLog(keys.Count + 8);
            for (int i = 0; i < keys.Count; i++)
            {
                log._keys.Add(keys[i]);
                log._undefined.Add(undefinedFlags != null && i < undefinedFlags.Count && undefinedFlags[i]);
            }
            return log;
        }

        /// <summary>JS <c>{ ...o }</c>'s keys: o's own, in their order, each holding undefined where o's does (a new log, never shared).</summary>
        public JsKeyLog Copy() => FromRow(_keys, _undefined);

        /// <summary>How many keys the object has.</summary>
        public int Count => _keys.Count;

        /// <summary>The key at <paramref name="at"/> in Object.keys order.</summary>
        public string KeyAt(int at) => _keys[at];

        /// <summary>Whether the key at <paramref name="at"/> holds undefined.</summary>
        public bool UndefinedAt(int at) => _undefined[at];

        /// <summary>`key in o`.</summary>
        public bool Has(string key) => _keys.IndexOf(key) >= 0;

        /// <summary>
        /// JS <c>o.key = value</c>: the key joins Object.keys, last if it is new (an existing key keeps its place), and holds undefined
        /// exactly when <paramref name="undefinedValue"/> (<c>o.key = undefined</c>). True where the key is new.
        /// </summary>
        public bool Set(string key, bool undefinedValue = false)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            int at = _keys.IndexOf(key);
            if (at < 0)
            {
                _keys.Add(key);
                _undefined.Add(undefinedValue);
                return true;
            }
            _undefined[at] = undefinedValue;
            return false;
        }

        /// <summary>
        /// A5a-null-2b, a setter-logged property's (gen-shape): JS <c>o.key = value</c> with a value that is not nullish, on a key its owner's
        /// presence mask holds absent: the key joins Object.keys, last (unless the log holds it, changed where the mask did not see).
        /// </summary>
        internal void Added(string key)
        {
            if (_keys.IndexOf(key) >= 0) return;
            _keys.Add(key);
            _undefined.Add(false);
        }

        /// <summary>JS <c>delete o.key</c> (the caller sets the field to its absent value: null, or NaN for a plain double). True where the key was there.</summary>
        public bool Delete(string key)
        {
            int at = _keys.IndexOf(key);
            if (at < 0) return false;
            _keys.RemoveAt(at);
            _undefined.RemoveAt(at);
            return true;
        }

        /// <summary>The codec's: the key at <paramref name="at"/>, logged as undefined, now holds a value C# gave it without logging it.</summary>
        internal void Assigned(int at) => _undefined[at] = false;
    }

    /// <summary>A class whose objects carry their JS key log (E4b): the codec reads and writes it, the porting code appends to it.</summary>
    public interface IJsKeyLogged
    {
        JsKeyLog KeyLog { get; set; }
    }

    /// <summary>
    /// A5a-null-2b (DECISION-SETTER-LOG): a key-logged class whose optional fields gen-shape generates as setter-logged properties. Its presence
    /// mask (which optional keys the log holds) is rebuilt when a log is attached (KeyMaskFrom, from its KeyLog setter) and follows each
    /// key the log gains or loses here (JsSet, JsSetUndefined, JsDelete), so a setter logs a value to an absent key and nothing else.
    /// </summary>
    public interface IJsKeyMasked
    {
        /// <summary>The log now holds <paramref name="key"/> (<paramref name="present"/>) or not: its bit, where it is an optional key.</summary>
        void KeyPresent(string key, bool present);
    }

    /// <summary>The porting code's side of the key log: each call is one JS statement on the object (a no-op where it has no log).</summary>
    public static class JsKeyLogs
    {
        /// <summary>JS <c>o.key = value</c> (the caller sets the field).</summary>
        public static void JsSet(this IJsKeyLogged o, string key)
        {
            JsKeyLog log = o.KeyLog;
            if (log != null && log.Set(key) && o is IJsKeyMasked masked) masked.KeyPresent(key, true);
        }

        /// <summary>JS <c>o.key = undefined</c> (the caller sets the field to null).</summary>
        public static void JsSetUndefined(this IJsKeyLogged o, string key)
        {
            JsKeyLog log = o.KeyLog;
            if (log != null && log.Set(key, true) && o is IJsKeyMasked masked) masked.KeyPresent(key, true);
        }

        /// <summary>JS <c>delete o.key</c> (the caller sets the field to its absent value).</summary>
        public static void JsDelete(this IJsKeyLogged o, string key)
        {
            JsKeyLog log = o.KeyLog;
            if (log != null && log.Delete(key) && o is IJsKeyMasked masked) masked.KeyPresent(key, false);
        }

        /// <summary>JS <c>o = { k1: v1, k2: v2 ... }</c>: the object's log starts as the literal's keys, in its order.</summary>
        public static void JsKeysFrom(this IJsKeyLogged o, params string[] keys) => o.KeyLog = JsKeyLog.Of(keys);
    }

    // The classes whose key order and presence the fight's history decides (PARITY E4b). Their fields are generated (gen-shape.mjs); the log
    // is a private field, which the codec does not bind (it binds public instance fields only), so no snapshot holds it as a key.
    public sealed partial class World : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }
    public sealed partial class Arena : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }
    public sealed partial class Fighter : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }
    public sealed partial class Horse : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }
    public sealed partial class Intent : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }
    public sealed partial class Weapon : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }
    public sealed partial class Soft : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }
    public sealed partial class GridWorksSoft : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }
    // B10b: a stroke (fighter.punch and its `with`, one class since the census' MERGE of punch.with into punch): the first holds every key a stroke
    // gains as it goes "named here (unset) so that every stroke has one shape" (physics.js:3024, each undefined), the second only its literal's
    // (physics.js:3045), so a C# null cannot say whether the key is there; the creating code logs each literal's keys (Physics/Intent.Punches.cs).
    public sealed partial class Punch : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }

    // A4f (engine-review RULING-6 R6.3): one class for every stance, each holding some of its keys (Engine/Stance.cs).
    public sealed partial class Stance : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }

    // A5a-null: a doctrine pod's state (fighter.pod: doctrine.js:437 `{ phase, since, target: null }`, then betaFallsBack's
    // `state.contactSince = ... : null` and `state.backUntil = ...`, doctrine.js:874, :879-880), whose keys come and hold null by the fight's
    // history: a C# null on a key the row lacks wrote no key where the source has `contactSince: null`.
    public sealed partial class Pod : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }

    // FIX-M16 (B5's finding 1): a rider's state (fighter.ride: riding.js:638/:651/:906 `{ phase: 'charge' }`, then drawPass' plan and
    // holdUntil, keepPatience's made, since, passes, and the keys a pass adds: flank, pick, stand, rollAt, away, awayUntil, awayHeading,
    // shotAt, nearest), whose keys come in the order the fight's history adds them and hold null where the source writes null
    // (riding.js:285, :304 `ride.flank = null`, :546, :694 `ride.pick = null`): a C# null on a key the row lacks wrote no key.
    public sealed partial class Ride : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }

    // B1b-2: a finisher's place (fighter.finisher.place: finisher.js:598 `place: plan ? { along: plan.along } : {}`, :612 `{ along: round.along }`,
    // :464 startExecution `place: {}`), whose one key is there holding null (a plan with no along) or not there at all (no plan, an execution):
    // since the census saw both (B1b-2's execute:lodged), a C# null on the key wrote no key where the source has `along: null`.
    public sealed partial class Place : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }
    // B1b-2 round 2: a clinch (fighter.clinch: intent.js's `{ target, t, duration, hands }`), whose `art` weaponarts.js:298 adds and
    // grappling.js:42 sets null (the key kept, null), and whose `biteAt` grappling.js:133 adds (`??=`) in a hold: keys that come with the
    // fight's history (keylog-scan's row Physics/Grappling.cs `clinch.art = null`: a C# null wrote no key where the source has `art: null`).
    public sealed partial class Clinch : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }
    // B5s (the review of B5r, N1): a side's arms' orders (world.groupCommands[corner]: command.js:327 `??= {}`, :349 `arms[group] = command`,
    // `delete arms[group]`, :640 giveFinalCharge's `{}`), whose keys come in the order the arms were given orders since each was last taken
    // back: keepOrders walks them so (:995 `Object.values(arms)`), and two arms' advances that become charges in one step take their serials
    // in that order (becomeCharge, :913).
    public sealed partial class GroupCommand : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }

    // A5a: MOVES' entries and the objects in them (MoveSpec, MovePlace, MoveMass, MoveFits, MoveCouched: Hacs.Sim's, so declared IJsKeyLogged
    // where gen-moves.mjs generates them, MovesTypes.g.cs OWN_KEYS, not here): each holds some of its class's keys (MOVES.lunge 19 of 66), and a
    // world holds them by reference (punch.spec), so a record writes them with their own keys; the reader logs the data's.

    // An event whose literal holds a key as undefined (A2: releaseWeapon's `off: second || undefined`, physics.js:694). A C# null cannot
    // say whether the JS event has the key, so an event made with no log is written in the census' shortest order holding its non-nullish
    // keys (SnapshotCodec KindOrderRow), which for that `disarmed` is shedStandard's, without `off`. The porting code logs such a literal's
    // keys (JsKeysFrom, then JsSetUndefined); every other event is made with no log and written as before.
    public sealed partial class SimEvent : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }

    // A debris whose literal holds a key as undefined (A2: releaseWeapon's `colour: weapon.colour, wear: weapon.wear`, physics.js:685, for a
    // weapon with no colour and no wear). A debris made with no log is written in the census' fewest-keyed order holding its non-nullish keys
    // (SnapshotCodec KindOrderRow), which for that weapon is `id,kind,weapon,owner,x,loaded,charges,make,v,...`, without colour and wear. The
    // porting code logs such a literal's keys (JsKeysFrom, then JsSetUndefined); a loaded debris is logged from its row, which the codec writes
    // back as it came; every other debris is made with no log and written as before.
    public sealed partial class Debris : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }

    // A sound event (AUD-b: audio/log.js:42 `{ type, t, ...data, x, y, z }`, `at` deleted): its keys are its writer's data literal's, in that
    // literal's order, a key held undefined where the literal holds one (a fist's hit has `mass: undefined`). A Sound made with no log is written
    // in the census' fewest-keyed order holding its non-nullish keys, which writes `reach: null` on a weapon's swing (trackSwing: no census fight
    // heard one) and puts a burn's `striker` after x, y, z; Physics/SoundLog.Writers.cs logs each literal's keys (SoundLog.Data), and a loaded
    // sound is logged from its row.
    public sealed partial class Sound : IJsKeyLogged { private JsKeyLog _keyLog; JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set { _keyLog = value; KeyMaskFrom(value); } } partial void KeyMaskFrom(JsKeyLog log); }
}
