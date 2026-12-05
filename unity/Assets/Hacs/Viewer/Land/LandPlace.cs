using System;

namespace Hacs.Viewer.Land
{
    /// <summary>One of a place's terrain layers (PLACE_ENV[place].terrain.layers): a roll or a ridge of noise, from `From` m out to `Full` m, `Height` m high, `Length` m across.</summary>
    public sealed class LandLayer
    {
        public double From, Full, Height, Length;
        public bool Ridge;
    }

    /// <summary>A path across the land (ground.paths): points as x, z pairs, its width and how hard it is trodden.</summary>
    public sealed class LandPath
    {
        public double[] Points;
        public double Width, By;
    }

    /// <summary>A trodden yard (ground.worn).</summary>
    public sealed class LandYard
    {
        public double X, Z, Rx, Rz, Turn, By;
    }

    /// <summary>
    /// What the land's code reads of PLACE_ENV[place] (generated into LandData.g.cs by unity/Tools~/gen-land-data.mjs): the terrain, the ground's colours and wear,
    /// the grass's height and how it is kept, the woods. A figure the place does not give is NaN (JS undefined).
    /// </summary>
    public sealed class LandPlace
    {
        public string Name;
        public double Seed;
        /// <summary>scenery.js PLACE_SCENERY[place].keepOut: the half size of the ground nothing may stand on (NaN where the place has no scenery entry).</summary>
        public double KeepX, KeepZ;
        /// <summary>The place's own sun (PLACE_ENV sun: azimuth rad, elevation degrees): its clear day. L1's air state is the sun of a weather; this is the land's neutral default.</summary>
        public double SunAzimuth, SunElevation;
        public LandLayer[] Layers;
        public bool HasFall;
        public double FallFrom, FallTo, FallDrop;
        public int Grass, Dry, Soil, Rock;
        public double Wear, Loose, Ripple;
        public LandPath[] Paths;
        public LandYard[] Worn;
        public double BladeLow, BladeHigh, Grazed, Kept, FloorHeight, DryShare;
        public double WoodsCover;
        public int WoodsColour;
        /// <summary>The nearest a stand of trees starts (min of PLACE_ENV trees' `from`), Infinity with no trees: the woods' map begins there.</summary>
        public double WoodsFrom;
    }

    /// <summary>The places that draw their own land, by name.</summary>
    public static partial class LandPlaces
    {
        private static LandPlace[] _all;

        public static LandPlace[] All => _all ?? (_all = Build());

        /// <summary>The place named, or null (the ring and the other places that draw themselves have none).</summary>
        public static LandPlace Find(string name)
        {
            LandPlace[] all = All;
            for (int i = 0; i < all.Length; i++) if (all[i].Name == name) return all[i];
            return null;
        }
    }
}
