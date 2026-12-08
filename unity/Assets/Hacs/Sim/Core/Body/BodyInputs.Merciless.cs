// SRC-MOVE-3: `inputs.merciless` (night-r2 515af919: levelmode/presets.js demonOdachi and torchSamurai; ai.js:3967 merciless reads it), a key of
// a man's inputs that gen-body.mjs does not declare yet (its samples are SRC-MOVE-4's census pass, BodyTables.g.cs): held here by hand until
// then, as a partial of the generated class (unity/ENGINE-DESIGN.md 5.1: hand-written members in a file of their own), as SRC-MOVE-2 held
// event.strikerShare (Engine/SimEvent.KickRebound.cs). The snapshot codec binds it by its [Js] key, so a recording of 515af919 whose man
// holds the key loads, and saves it back in the key's place (TableRecord's key list). What the generated members do not know until then:
// the table reader (BodyInputs(DataNode): no table or cast in Sim/Data holds the key), JsSpread/JsWith/BodyInputsClone (a spread or a clone
// of inputs that hold it keeps the key but not the value), IsKey/SetKey (nothing in C# writes it) and Get("merciless") (null). None of these
// runs on a man loaded from a recording. SRC-MOVE-4 deletes this file once gen-body declares `merciless: true` in its BodyInputs samples, and
// says the generated field is the same (bool?, optional).
using Hacs.Sim.Engine;

namespace Hacs.Sim.Body
{
    public sealed partial class BodyInputs
    {
        /// <summary>`inputs.merciless`: he takes no one alive (ai.js merciless).</summary>
        [Js("merciless", Optional = true)] public bool? Merciless;
    }
}
