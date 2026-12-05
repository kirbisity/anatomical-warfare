using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// The numbers of loftbody.js LOFT the fit and the finish read, by their path (`fit.across`, `layers.margin`): a number, or the numbers of an
    /// array (nested arrays flattened), or the strings of an array. Written by unity/Tools~/golden/loftfit.mjs from the source's own LOFT for now
    /// (the whole table is slice W1a's converter's; this is what the fit reads, by the same names).
    /// </summary>
    public sealed class FitTables
    {
        private readonly Dictionary<string, double[]> _numbers = new Dictionary<string, double[]>();
        private readonly Dictionary<string, string[]> _strings = new Dictionary<string, string[]>();

        public FitTables(string[] numberPaths, int[] numberCounts, double[] numbers, string[] stringPaths, int[] stringCounts, string[] strings)
        {
            int at = 0;
            for (int i = 0; i < numberPaths.Length; i++)
            {
                var values = new double[numberCounts[i]];
                Array.Copy(numbers, at, values, 0, values.Length);
                at += values.Length;
                _numbers[numberPaths[i]] = values;
            }
            at = 0;
            for (int i = 0; i < stringPaths.Length; i++)
            {
                var values = new string[stringCounts[i]];
                Array.Copy(strings, at, values, 0, values.Length);
                at += values.Length;
                _strings[stringPaths[i]] = values;
            }
        }

        public bool Has(string path) => _numbers.ContainsKey(path);
        public double F(string path) => _numbers.TryGetValue(path, out double[] v) ? v[0] : throw new KeyNotFoundException("LOFT." + path);
        public double F(string path, double fallback) => _numbers.TryGetValue(path, out double[] v) ? v[0] : fallback;
        public double[] A(string path) => _numbers.TryGetValue(path, out double[] v) ? v : throw new KeyNotFoundException("LOFT." + path);
        public string[] S(string path) => _strings.TryGetValue(path, out string[] v) ? v : null;
    }

    /// <summary>The numbers of LOFT the fit and the finish use, read once from <see cref="FitTables"/> (names as the source's).</summary>
    public sealed class FitSpec
    {
        public readonly FitTables T;
        // LOFT.fit
        public readonly double Across, Sampling, Deeper, Farthest, Parallel, OnLine, Clear, CapRamp, OwnBlend, ArmReach, ArmFrom, HerReach, LeanRing,
            Tightest, AlongBand, HardSpan, Overhang, Ribs, BonedSqueeze, Tuck;
        public readonly int AlongPasses;
        public readonly double[] WaistIn, BonedReach;
        // LOFT.corset
        public readonly double CorsetAt;
        // LOFT.closedJoint
        public readonly double ClosedTopTrunk, ClosedTopLimb, ClosedRoot, ClosedFar;
        // LOFT.collar
        public readonly double CollarFrom, CollarNeckShare, CollarStandoff, CollarFollow, CollarAlong;
        public readonly int CollarSectors, CollarSpread, CollarBridge;
        // LOFT.layers
        public readonly double LayAlong, LayMargin, LayEndReach, LayTrunkFoot, LayThighRoot, LayMostPull, LayHemPull, LayHideGap, LayHemStand, LaySkinMargin;
        public readonly int LayAround, LaySpread, LayReach, LayRankGap;
        public readonly double LayRankGapD;
        // other
        public readonly int Sides;
        public readonly double CapDome, CoverMargin;
        public readonly int BaseNormalPasses, RelaxPasses;
        public readonly double RelaxAmount, HeatReach;
        // LOFT.sway, hungSwing, armourRows
        public readonly double SwayFrom, SwayFull, SwayCell, SwayLying, SwayHung, SwayHungPower, SwayPinned, HungSwingHung, HungSwingPlain, FallPower;
        // LOFT.stiff
        public readonly double StiffSharpen, StiffCoat, StiffHung;

        public FitSpec(FitTables t)
        {
            T = t;
            Across = t.F("fit.across"); Sampling = t.F("fit.sampling"); Deeper = t.F("fit.deeper"); Farthest = t.F("fit.farthest");
            Parallel = t.F("fit.parallel"); OnLine = t.F("fit.onLine"); Clear = t.F("fit.clear"); CapRamp = t.F("fit.capRamp"); OwnBlend = t.F("fit.ownBlend");
            ArmReach = t.F("fit.armReach"); ArmFrom = t.F("fit.armFrom"); HerReach = t.F("fit.herReach"); LeanRing = t.F("fit.leanRing");
            Tightest = t.F("fit.tightest"); AlongBand = t.F("fit.alongBand"); HardSpan = t.F("fit.hardSpan"); Overhang = t.F("fit.overhang");
            Ribs = t.F("fit.ribs"); BonedSqueeze = t.F("fit.boned.squeeze"); Tuck = t.F("fit.tuck");
            AlongPasses = (int)t.F("fit.alongPasses");
            WaistIn = t.A("fit.waistIn"); BonedReach = t.A("fit.boned.reach");
            CorsetAt = t.F("corset.at");
            ClosedTopTrunk = t.F("closedJoint.top.trunk"); ClosedTopLimb = t.F("closedJoint.top.limb"); ClosedRoot = t.F("closedJoint.root"); ClosedFar = t.F("closedJoint.far");
            CollarFrom = t.F("collar.from"); CollarNeckShare = t.F("collar.neckShare"); CollarStandoff = t.F("collar.standoff"); CollarFollow = t.F("collar.follow");
            CollarAlong = t.F("collar.along"); CollarSectors = (int)t.F("collar.sectors"); CollarSpread = (int)t.F("collar.spread"); CollarBridge = (int)t.F("collar.bridge");
            LayAlong = t.F("layers.along"); LayMargin = t.F("layers.margin"); LayEndReach = t.F("layers.endReach"); LayTrunkFoot = t.F("layers.trunkFoot");
            LayThighRoot = t.F("layers.thighRoot"); LayMostPull = t.F("layers.mostPull"); LayHemPull = t.F("layers.hemPull"); LayHideGap = t.F("layers.hideGap");
            LayHemStand = t.F("layers.hemStand"); LaySkinMargin = t.F("layers.skinMargin");
            LayAround = (int)t.F("layers.around"); LaySpread = (int)t.F("layers.spread"); LayReach = (int)t.F("layers.reach"); LayRankGapD = t.F("layers.rankGap");
            Sides = (int)t.F("sides");
            CapDome = t.F("capDome"); CoverMargin = t.F("cover.margin");
            BaseNormalPasses = (int)t.F("baseNormals.passes"); RelaxPasses = (int)t.F("relaxPasses"); RelaxAmount = t.F("relaxAmount"); HeatReach = t.F("heat.reach");
            SwayFrom = t.F("sway.from"); SwayFull = t.F("sway.full"); SwayCell = t.F("sway.cell"); SwayLying = t.F("sway.lying"); SwayHung = t.F("sway.hung");
            SwayHungPower = t.F("sway.hungPower"); SwayPinned = t.F("sway.pinned");
            HungSwingHung = t.F("hungSwing.hung"); HungSwingPlain = t.F("hungSwing.hungPlain"); FallPower = t.F("armourRows.fallPower");
            StiffSharpen = t.F("stiff.sharpen"); StiffCoat = t.F("stiff.coat"); StiffHung = t.F("stiff.hung");
        }

        /// <summary>LOFT.fit.kinds[kind] (squeeze, waist); soft where the kind has no entry.</summary>
        public void KindCut(string kind, out double squeeze, out double waist)
        {
            string key = kind != null && T.Has("fit.kinds." + kind + ".squeeze") ? kind : "soft";
            squeeze = T.F("fit.kinds." + key + ".squeeze");
            waist = T.F("fit.kinds." + key + ".waist");
        }

        // garmentCut's regions (CUT_REGIONS)
        public static string RegionOf(string part)
        {
            switch (part)
            {
                case "neck": case "trunk": return "trunk";
                case "lUpper": case "rUpper": return "upper";
                case "lFore": case "rFore": return "fore";
                case "lThigh": case "rThigh": return "thigh";
                case "lShin": case "rShin": case "lFoot": case "rFoot": return "shin";
                default: return "trunk";
            }
        }

        /// <summary>easeShare (loftbody.js :676): of a garment's inflate, the share kept where it is cut `cut` over `part`.</summary>
        public double EaseShare(string cut, string part) => cut != null && T.Has("ease.share." + cut + "." + RegionOf(part)) ? T.F("ease.share." + cut + "." + RegionOf(part)) : 1;

        /// <summary>cutStirs (:679): whether cloth cut `cut` over `part` stirs in the soft swing; true where not a garment's.</summary>
        public bool CutStirs(string cut, string part)
        {
            if (cut == null) return true;
            string[] regions = T.S("ease.stirs." + cut);
            return regions != null && Array.IndexOf(regions, RegionOf(part)) >= 0;
        }

        /// <summary>cutHem (:682): how loose cloth cut `cut` over `part` hangs `down` towards its hem.</summary>
        public double CutHem(string cut, string part, double down)
        {
            string key = cut == null ? null : "ease.hem." + cut + "." + (part == null ? "trunk" : RegionOf(part));
            double most = key != null && T.Has(key) ? T.F(key) : 0;
            double share = Math.Min(1, Math.Max(0, down));
            return most * share * share * (3 - 2 * share);
        }
    }
}
