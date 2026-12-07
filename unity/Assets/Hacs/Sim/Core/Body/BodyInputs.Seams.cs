// What the other modules read of a man's inputs (normaliseInputs' object), implemented on BodyInputs (slice C6b.3): outfits.js's IOutfitInputs,
// loadout.js's ILoadoutInputs, horses.js's IHorseInputs. Each member reads the field of its JS key, its presence told by the record's keys: a key
// the inputs lack reads as undefined (null, JsValue.Undefined, false), as the source's `inputs.x` does. A write sets the field and the key (a new
// key goes last, as a JS assignment puts it). Explicit implementations: the fields of the same names are the JS keys themselves.
//
// Keys these seams name that BodyInputs does not hold (no table or cast seen by gen-body has them; census needs, scratchpad needs/c6b3.md):
// `faction`, `rideWith`, `throwable`, `endlessAmmo`, `gloves`. Read as undefined here until they are generated. (`pistol` is generated, A6b.)
// horses.js's IMountedFile is a setup file's (its `mounted`, `mountedSides`, `teams`), not a body's inputs: not implemented here.
using Hacs.Sim.Engine;

namespace Hacs.Sim.Body
{
    public sealed partial class BodyInputs : IHorseInputs, ILoadoutInputs
    {
        // ---- outfits.js (IOutfitInputs) ----------------------------------------------------------------------------------------------------

        BodyOutfit IOutfitInputs.Outfit
        {
            get => Outfit;
            set
            {
                Outfit = value;
                SetKey("outfit");
            }
        }

        string IOutfitInputs.Faction => null;
        string IOutfitInputs.Sex => Sex;

        /// <summary>`inputs.heightCm`: null where undefined (an absent key; HeightCm holds NaN there).</summary>
        double? IOutfitInputs.HeightCm => !double.IsNaN(HeightCm) || !IsUndefined("heightCm") ? HeightCm : (double?)null;

        string IOutfitInputs.Sidearm => Sidearm;
        JsValue IOutfitInputs.Throwable => JsValue.Undefined;
        /// <summary>`inputs.pistol` as it is: a weapon key, null (none), or undefined (absent, or a key holding undefined: the kit's).</summary>
        JsValue IOutfitInputs.Pistol => Pistol;
        bool IOutfitInputs.EndlessAmmo => false;
        JsValue IOutfitInputs.Gloves => JsValue.Undefined;

        /// <summary>`{ ...inputs, outfit: { ...inputs.outfit, kind } }` (outfits.js:4438): new inputs, the outfit's kind set (`outfit` keeps its place).</summary>
        ILoadoutInputs IOutfitInputs.WithOutfitKind(string kind) =>
            JsWith(this, ("outfit", Outfit != null ? BodyOutfit.JsWith(Outfit, ("kind", kind)) : BodyOutfit.JsLiteral(("kind", kind))));

        // ---- loadout.js (ILoadoutInputs) ---------------------------------------------------------------------------------------------------

        string ILoadoutInputs.Style => Style;
        string ILoadoutInputs.OutfitKind => Outfit?.Kind;
        string ILoadoutInputs.RideWith => null;
        bool ILoadoutInputs.Mounted => Mounted == true;
        string ILoadoutInputs.ArmsSecond => Arms?.Second;
        string ILoadoutInputs.ArmsThird => Arms?.Third;
        string ILoadoutInputs.Sidearm => Sidearm;

        /// <summary>ridingInputs' `{ ...inputs, style, footStyle }` (loadout.js:211): new inputs, these two keys set (a new one last).</summary>
        ILoadoutInputs ILoadoutInputs.Riding(string style, string footStyle) => JsWith(this, ("style", style), ("footStyle", footStyle));

        // ---- horses.js (IHorseInputs) ------------------------------------------------------------------------------------------------------

        /// <summary>`inputs.mounted` as it is: a bool, null, or undefined (absent). mountAll and mountedTeams write a bool (horses.js:258, :282).</summary>
        JsValue IHorseInputs.Mounted
        {
            get => Mounted.HasValue ? JsValue.Of(Mounted.Value) : IsUndefined("mounted") ? JsValue.Undefined : JsValue.Null;
            set
            {
                switch (value.Kind)
                {
                    case JsKind.Bool:
                        Mounted = value.Bool;
                        SetKey("mounted");
                        return;
                    case JsKind.Null:
                        Mounted = null;
                        SetKey("mounted");
                        return;
                    case JsKind.Undefined:
                        Mounted = null;
                        SetKey("mounted", true);
                        return;
                    default:
                        throw new System.ArgumentException("inputs.mounted holds a boolean (BodyInputs.Mounted), not a " + value.Kind);
                }
            }
        }

        /// <summary>`{ ...inputs }`: new inputs with the same keys in the same order (mountedTeams' copies).</summary>
        IHorseInputs IHorseInputs.Spread() => JsWith(this);
    }
}
