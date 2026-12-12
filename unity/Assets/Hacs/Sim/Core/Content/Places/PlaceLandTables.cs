// T0: the place -> .hland table's reader (PlaceLandTables.g.cs holds the rows, gen-land.mjs writes them). The engine takes the land as
// WorldOptions.PlaceLand (a Func<string, LandField>); the bytes come through a reader the host gives (a File.ReadAllBytes in the tests, a
// TextAsset in Unity), since the sim references no engine. A place with no row has no land (null): it falls through to EnvLie.Of, unchanged.
using System;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    /// <summary>
    /// One row of the table: where a place's land lives and the floor it was made for. HalfX and HalfZ are the INTENDED arena: the seam does not
    /// enforce them (it uses the arena's own half sizes and only requires the field to cover them), so they are data until a place opts in (T4).
    /// </summary>
    public sealed class PlaceLandRow
    {
        public string File;
        public double HalfX;
        public double HalfZ;
        /// <summary>T1's flag: the slope dynamics on this land (off until T1 lands).</summary>
        public bool Slopes;
    }

    public sealed partial class PlaceLandTables
    {
        private readonly Func<string, byte[]> _bytes;
        // One read a place, in the order of Places().
        private readonly LandField[] _read = new LandField[Places().Length];

        /// <param name="bytes">File name (as a row's `File`) to its bytes.</param>
        public PlaceLandTables(Func<string, byte[]> bytes) { _bytes = bytes; }

        public bool Has(string place) => RowOf(place) != null;

        /// <summary>The place's land (one object a place), or null where the table has no row.</summary>
        public LandField Of(string place)
        {
            PlaceLandRow row = RowOf(place);
            if (row == null) return null;
            int at = Array.IndexOf(Places(), place);
            if (_read[at] == null) _read[at] = LandField.Read(_bytes(row.File));
            return _read[at];
        }
    }
}
