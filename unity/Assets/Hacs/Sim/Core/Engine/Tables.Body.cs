// The leaf body modules' tables on Tables (slice C4a; ENGINE-DESIGN 3.3: a slice adds its members and its load step in a file of its own).
// Tables.cs is not edited by this slice, so its Load and With do not call the load step: until the lead wires `_leafBody` into them (one line each:
// `Load` ends `.WithLeafBody(LeafBodyTables.Load(readData))`, and `With` copies the field), a Tables comes from <see cref="LoadWithLeafBody"/>.
using System;
using Hacs.Sim.Body;

namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        // Set once, on a copy no one else has seen yet (WithLeafBody); never written after.
        private LeafBodyTables _leafBody;

        /// <summary>aging.js, physiology.js, maiming.js, armourkinds.js and coverage.js tables.</summary>
        public LeafBodyTables LeafBody => _leafBody ?? throw new InvalidOperationException("These Tables were not loaded with the leaf body tables (Tables.Body.cs): use LoadWithLeafBody, or wire the load step into Load.");

        /// <summary>A Tables with <paramref name="leafBody"/> in place of this one's, every other table shared; this one is untouched.</summary>
        public Tables WithLeafBody(LeafBodyTables leafBody)
        {
            var copy = (Tables)MemberwiseClone();
            copy._leafBody = leafBody;
            return copy;
        }

        /// <summary>Tables.Load plus the leaf body tables.</summary>
        public static Tables LoadWithLeafBody(Func<string, string> readData) => Load(readData).WithLeafBody(LeafBodyTables.Load(readData));
    }
}
