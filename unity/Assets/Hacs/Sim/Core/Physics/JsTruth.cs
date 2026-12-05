// JS truthiness (`if (x)`, `x && y`, `Boolean(x)`) over the types the field census gives a field: a number that may be undefined is
// `double?`, a flag `bool?`, a field of mixed kinds `JsValue`, an object a reference. Slice C7.5a; small enough to move to Engine later.
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    internal static class JsTruth
    {
        /// <summary>A number: false for undefined, 0, -0 and NaN.</summary>
        internal static bool Of(double? x) => x.HasValue && x.Value != 0 && !double.IsNaN(x.Value);

        /// <summary>A flag that may be undefined.</summary>
        internal static bool Of(bool? x) => x == true;

        /// <summary>Any value: false for undefined, null, false, 0, NaN and ''; true for any object or function.</summary>
        internal static bool Of(JsValue x)
        {
            switch (x.Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null: return false;
                case JsKind.Bool:
                case JsKind.Number: return x.Number != 0 && !double.IsNaN(x.Number);
                case JsKind.String: return !string.IsNullOrEmpty(x.Text);
                default: return true;
            }
        }
    }
}
