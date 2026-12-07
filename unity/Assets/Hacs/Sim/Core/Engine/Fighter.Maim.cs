// The engine's Fighter as maiming.js reads and writes him (Body/Maiming.cs's seam IMaimFighter; C7.1, built by A8b-1 after REVIEW-5 4.2):
// explicit members over the census fields, so openArtery's `(fighter.vessels ??= []).push(vessel)` (maiming.js:123) and feelShock's
// `fighter.maimShock = ...; fighter.maimShockAt = time` (:155-156) are writes to the man. `vessels` is the census's own list of
// FighterVessel (the seam names that type: one shape, one class). Each setter logs its key as the statement does.
using System.Collections.Generic;
using Hacs.Sim.Body;

namespace Hacs.Sim.Engine
{
    public sealed partial class Fighter : IMaimFighter
    {
        IMaimBody IMaimFighter.Body => Body;
        string IMaimFighter.State => State;
        double? IMaimFighter.Bleed => Bleed;
        double? IMaimFighter.Adrenaline => Adrenaline;

        List<FighterVessel> IMaimFighter.Vessels
        {
            get => Vessels;
            set { Vessels = value; MaimLogged("vessels", value == null); }
        }

        double? IMaimFighter.MaimShock
        {
            get => MaimShock;
            set { MaimShock = value; MaimLogged("maimShock", !value.HasValue); }
        }

        double? IMaimFighter.MaimShockAt
        {
            get => MaimShockAt;
            set { MaimShockAt = value; MaimLogged("maimShockAt", !value.HasValue); }
        }

        private void MaimLogged(string key, bool undefinedValue)
        {
            if (undefinedValue) this.JsSetUndefined(key);
            else this.JsSet(key);
        }
    }
}
