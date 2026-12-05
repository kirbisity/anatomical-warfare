// The leaf body modules' tables on Tables (slice C4a; ENGINE-DESIGN 3.3: a slice adds its members and its load step in a file of its own).
// Tables.cs's Load calls LoadLeafBody; its constructor and With carry the field.
using System;
using Hacs.Sim.Body;

namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        private readonly LeafBodyTables _leafBody;

        /// <summary>aging.js, physiology.js, maiming.js, armourkinds.js and coverage.js tables.</summary>
        public LeafBodyTables LeafBody => _leafBody;

        /// <summary>The load step of the leaf body tables (maiming.json, armourkinds.json; the rest are generated).</summary>
        private static LeafBodyTables LoadLeafBody(Func<string, string> readData) => LeafBodyTables.Load(readData);
    }
}
