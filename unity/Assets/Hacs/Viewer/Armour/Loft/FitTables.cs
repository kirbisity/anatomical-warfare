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

        private FitTables() { }

        /// <summary>
        /// The table from LOFT itself (the build's, LoftData), flattened as loftfit.mjs `flatten` does: a number, a flag (1 or 0) or a string by its
        /// path; an array of numbers or of strings (nested arrays flattened) by its path; any other array item by item (`path.index`); objects by key.
        /// </summary>
        public static FitTables FromLoft(DressValue loft)
        {
            var t = new FitTables();
            t.Flatten(loft, "");
            return t;
        }

        private static void Leaves(DressValue value, List<DressValue> into)
        {
            if (value.IsArray) foreach (DressValue item in value.Items) Leaves(item, into);
            else into.Add(value);
        }

        private void Flatten(DressValue value, string path)
        {
            switch (value.Kind)
            {
                case DressKind.Number: _numbers[path] = new[] { value.Number }; return;
                case DressKind.True: _numbers[path] = new[] { 1.0 }; return;
                case DressKind.False: _numbers[path] = new[] { 0.0 }; return;
                case DressKind.String: _strings[path] = new[] { value.Text }; return;
                case DressKind.Array:
                {
                    var flat = new List<DressValue>();
                    Leaves(value, flat);
                    if (flat.TrueForAll(x => x.Kind == DressKind.Number)) _numbers[path] = flat.ConvertAll(x => x.Number).ToArray();
                    else if (flat.TrueForAll(x => x.Kind == DressKind.String)) _strings[path] = flat.ConvertAll(x => x.Text).ToArray();
                    else for (int i = 0; i < value.Items.Length; i++) Flatten(value.Items[i], path + "." + i);
                    return;
                }
                case DressKind.Object:
                    for (int i = 0; i < value.Keys.Length; i++) Flatten(value.Items[i], path.Length > 0 ? path + "." + value.Keys[i] : value.Keys[i]);
                    return;
            }
        }

        /// <summary>The paths of numbers, and of strings (for a test against the golden's).</summary>
        public IEnumerable<string> NumberPaths => _numbers.Keys;
        public IEnumerable<string> StringPaths => _strings.Keys;

        public bool Has(string path) => _numbers.ContainsKey(path);
        public double F(string path) => _numbers.TryGetValue(path, out double[] v) ? v[0] : throw new KeyNotFoundException("LOFT." + path);
        public double F(string path, double fallback) => _numbers.TryGetValue(path, out double[] v) ? v[0] : fallback;
        public double[] A(string path) => _numbers.TryGetValue(path, out double[] v) ? v : throw new KeyNotFoundException("LOFT." + path);
        /// <summary>The strings of an array of LOFT; an empty array (flattened as numbers: it has no strings to say so) is empty; null where LOFT has no such array.</summary>
        public string[] S(string path) => _strings.TryGetValue(path, out string[] v) ? v : _numbers.TryGetValue(path, out double[] n) && n.Length == 0 ? new string[0] : null;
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
        public readonly int LayAround, LaySpread, LayReach;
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
        // LOFT.armpit, boned.holds, sleeveBag (the finish)
        public readonly double ArmpitSharpen, BonedHolds, SleeveBag;
        public readonly double[] ArmpitFrom, ArmpitTo;
        // LOFT.ease.roles (EASED_ROLES), LOFT.heat.bones (the bones a worn point of a part may take, '*' the side)
        public readonly HashSet<string> EasedRoles;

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
            ArmpitSharpen = t.F("armpit.sharpen"); ArmpitFrom = t.A("armpit.from"); ArmpitTo = t.A("armpit.to");
            BonedHolds = t.F("boned.holds"); SleeveBag = t.F("sleeveBag");
            EasedRoles = new HashSet<string>(t.S("ease.roles") ?? throw new KeyNotFoundException("LOFT.ease.roles"));
        }

        /// <summary>LOFT.heat.bones[part with its side as '*'] with the side put back (clothHeat's ownOnly), or null where the part has none.</summary>
        public string[] HeatBonesOf(string part)
        {
            string key = part.Length > 0 && (part[0] == 'l' || part[0] == 'r') ? "*" + part.Substring(1) : part;
            string[] list = T.S("heat.bones." + key);
            if (list == null) return null;
            var named = new string[list.Length];
            // (bone.replace('*', part[0]): the first '*' only)
            for (int i = 0; i < list.Length; i++)
            {
                int star = list[i].IndexOf('*');
                named[i] = star < 0 ? list[i] : list[i].Substring(0, star) + part[0] + list[i].Substring(star + 1);
            }
            return named;
        }

        /// <summary>LOFT.fit.kinds[kind] (squeeze, waist); soft where the kind has no entry.</summary>
        public void KindCut(string kind, out double squeeze, out double waist)
        {
            string key = kind != null && T.Has("fit.kinds." + kind + ".squeeze") ? kind : "soft";
            squeeze = T.F("fit.kinds." + key + ".squeeze");
            waist = T.F("fit.kinds." + key + ".waist");
        }

        // garmentCut's regions (CUT_REGIONS); its callers' `?? 'trunk'` for a part it does not name
        public static string RegionOf(string part) => CutRegion(part) ?? "trunk";

        /// <summary>CUT_REGIONS[part], null where it names none.</summary>
        public static string CutRegion(string part)
        {
            switch (part)
            {
                case "neck": case "trunk": return "trunk";
                case "lUpper": case "rUpper": return "upper";
                case "lFore": case "rFore": return "fore";
                case "lThigh": case "rThigh": return "thigh";
                case "lShin": case "rShin": case "lFoot": case "rFoot": return "shin";
                default: return null;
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

        /// <summary>cutHem (:682): how loose cloth cut `cut` over `part` hangs `down` towards its hem (none over a part CUT_REGIONS does not name: no `?? 'trunk'` here).</summary>
        public double CutHem(string cut, string part, double down)
        {
            string region = CutRegion(part);
            string key = cut == null || region == null ? null : "ease.hem." + cut + "." + region;
            double most = key != null && T.Has(key) ? T.F(key) : 0;
            double share = Math.Min(1, Math.Max(0, down));
            return most * share * share * (3 - 2 * share);
        }
    }
}
