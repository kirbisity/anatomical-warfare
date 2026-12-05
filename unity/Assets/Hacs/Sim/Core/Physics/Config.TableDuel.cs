// tableduel.js's TABLE_DUEL on the fight's Config (slice C7.5e; ENGINE-DESIGN 1.2): `TABLE_DUEL.enabled` is a per-fight switch the oracle and the
// tests assign (tools/oracle.js:132, :179), so the whole table is the Config's, cloned with it. Tables.Load reads it from tableduel.json.

namespace Hacs.Sim.Physics
{
    public sealed partial class Config
    {
        /// <summary>TABLE_DUEL (tableduel.js:61). Set once by Tables.Load (WithTableDuel); a fight's own switches go on a Clone's.</summary>
        public TableDuelTable TableDuel { get; private set; }

        /// <summary>Tables.Load's step: this config with TABLE_DUEL. Once only.</summary>
        public Config WithTableDuel(TableDuelTable table)
        {
            if (TableDuel != null) throw new System.InvalidOperationException("TABLE_DUEL is set once, by Tables.Load");
            TableDuel = table;
            return this;
        }

        /// <summary>Clone's step for the other modules' switches: copies of `from`'s, nothing shared.</summary>
        private Config CloneSwitches(Config from)
        {
            TableDuel = from.TableDuel?.Clone();
            return this;
        }
    }
}
