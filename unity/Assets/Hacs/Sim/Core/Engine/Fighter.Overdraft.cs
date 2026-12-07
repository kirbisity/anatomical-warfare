// The engine's Fighter as physics/overdraft.js reads and writes him (Physics/Overdraft.cs's seam IOverdraftFighter; C7.1, built by A8b-1
// after REVIEW-5 4.2): explicit members over the census fields, so drawStamina and takeWind take the man himself (the two StaminaOf
// adapters, an allocation a call, are gone). As those adapters read him: `player` and `overdraw` by their truth; `faintDue` and `blackout`
// are untyped in the census (JsValue): faintDue by its truth and written `true` (overdraft.js:42, the only write), blackout a number or
// undefined; `windDebt` is a plain double there, so the source's undefined cannot be held and is NaN.
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class Fighter : IOverdraftFighter
    {
        bool IOverdraftFighter.Player => Player == true;
        bool IOverdraftFighter.Overdraw => Overdraw == true;
        double IOverdraftFighter.Stamina { get => Stamina; set => Stamina = value; }
        double? IOverdraftFighter.FaintGrace => FaintGrace;

        bool IOverdraftFighter.FaintDue
        {
            get => JsTruth.Of(FaintDue);
            set { FaintDue = JsValue.Of(value); this.JsSet("faintDue"); }
        }

        double? IOverdraftFighter.WindDebt { get => WindDebt; set => WindDebt = value ?? double.NaN; }
        double? IOverdraftFighter.Blackout => Blackout.Kind == JsKind.Number ? Blackout.Number : (double?)null;
    }
}
