// SRC-MOVE-2: event.strikerShare (physics.js:9384 kickRebound, night-r2 515af919), a key of world.events[] that no census has seen yet (the
// census, gen-shape.mjs, is SRC-MOVE-4's one pass): held here by hand until then, as a partial of the generated class (unity/ENGINE-DESIGN.md
// 5.1: hand-written members in a file of their own). The writer logs its key (JsKeyLogs.JsSet, after strikerDeltaV's), a no-op on an event
// made with no key log. Until the census gives 'landed' and 'blocked' an order holding the key, an unlogged event that holds it is written in
// the declaration order (SnapshotCodec KindOrderRow finds no order of its kind; the codec puts a field [JsKeys] does not list after the
// listed ones): its record differs from the source's in key order alone (worldHash holds the event count, not its keys). SRC-MOVE-4 deletes
// this file once SimEvent.Fields.g.cs declares the field, and says the generated field is the same (double?, optional).
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    public sealed partial class SimEvent
    {
        /// <summary>kickRebound's `event.strikerShare = share`: of the kicking part's stop, the share his own flesh took beyond a conditioned leg's.</summary>
        [Js(Optional = true)] public double? StrikerShare;
    }
}
