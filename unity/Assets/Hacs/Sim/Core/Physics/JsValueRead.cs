// JS truthiness and number reads for the census's mixed fields (JsValue) and optional numbers, as slice C7.3a's code tests them
// (`if (fighter.jump)`, `fighter.faintGrace ?? 0`, `fighter.blackout > 0`).
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    public static class JsValueRead
    {
        /// <summary>JS truthiness of any value: not undefined, null, false, 0, NaN or ''.</summary>
        public static bool Truthy(JsValue value)
        {
            switch (value.Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null:
                    return false;
                case JsKind.Bool:
                case JsKind.Number:
                    return Truthy(value.Number);
                case JsKind.String:
                    return value.Text.Length > 0;
                default:
                    return true;
            }
        }

        /// <summary>JS truthiness of a number: not 0 and not NaN.</summary>
        public static bool Truthy(double value) => value != 0 && !double.IsNaN(value);

        /// <summary>JS truthiness of an optional number (null: undefined).</summary>
        public static bool Truthy(double? value) => value.HasValue && Truthy(value.Value);

        /// <summary>A field read as a number: null for undefined or null; anything else not a number is not this slice's to read.</summary>
        public static double? Number(JsValue value)
        {
            if (value.Kind == JsKind.Number) return value.Number;
            if (value.IsNullish) return null;
            throw new NotPortedException("a mixed field read as a number holds " + (value.Kind == JsKind.Bool ? "a boolean" : value.Kind == JsKind.String ? "a string" : "an object"));
        }
    }
}
