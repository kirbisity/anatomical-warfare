// physics/wear.js whole (slice C7.4b): weapons and shields worn by what they meet. Pure sums on the weapon's and shield's own `wear`
// (the census's Engine.Wear, one kind for both, E1): they say what broke and why; physics.js breaks it (breakWeapon, breakShield). The
// scatter of each piece is a hash of who carries it and when (Fnv.PieceDraw), so nothing is drawn from the world's stream.
// The static type is WearFns: Wear is the census's kind (world.debris[].wear) and a Physics type of that name would shadow it.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;


namespace Hacs.Sim.Physics
{
    /// <summary>A point driven home (wear.js driveShaft, driveBlade, drivePoint): what it carried (J), whether it broke, which part and how.</summary>
    public sealed class PointDrive
    {
        public double Carried;
        public bool Snapped;
        /// <summary>'shaft' or 'blade'; null (undefined) when it held.</summary>
        public string Part;
        /// <summary>'snapped' for a shaft, the blade metal's `fails`; null (undefined) when it held.</summary>
        public string Reason;

        public PointDrive(double carried, bool snapped, string part = null, string reason = null)
        {
            Carried = carried;
            Snapped = snapped;
            Part = part;
            Reason = reason;
        }
    }

    public static class WearFns
    {
        private static double N(double? x) => x ?? double.NaN;

        /// <summary>`MATERIALS[name]`: undefined (null) for a null or unknown name.</summary>
        internal static MaterialSpec Material(Tables t, string name) => name == null ? null : t.Weapons.Materials[name];

        /// <summary>wear.js:24 pieceScatter(key, modulus): one piece's strength over its material's median, from a Weibull spread.</summary>
        internal static double PieceScatter(string key, double modulus) => JsMath.Pow(-JsMath.Log(1 - Fnv.PieceDraw(key)) / Ln2, 1 / modulus);

        /// <summary>Math.LN2.</summary>
        private const double Ln2 = 0.6931471805599453;

        /// <summary>wear.js:38 bladeColumn(spec, build, metal, scatter): the force a blade driven on its point bows at (N), and the work its bow takes (J).</summary>
        internal static double[] BladeColumn(Tables t, WeaponSpec spec, Build build, MaterialBlade metal, double scatter)
        {
            var rule = t.Config.World.Wear.Point;
            // The section at the middle of the blade (m, across its flat and through it): its own (`build.section`), else the
            // reference sword's scaled by its radius.
            double width, thick;
            if (!build.Section.IsNullish)
            {
                // (The spec's own array: the table's double[], or a loaded copy's List<JsValue> where the snapshot did not list it.)
                if (build.Section.Object is double[] own)
                {
                    width = own[0];
                    thick = own[1];
                }
                else
                {
                    var copy = (System.Collections.Generic.List<JsValue>)build.Section.Object;
                    width = copy[0].Number;
                    thick = copy[1].Number;
                }
            }
            else
            {
                width = rule.Section[0] * (N(spec.Radius) / t.Config.World.Wear.Blade.Radius);
                thick = rule.Section[1] * (N(spec.Radius) / t.Config.World.Wear.Blade.Radius);
            }
            double length = N(spec.Length);
            double second = (width * JsMath.Pow(thick, 3)) / 12;
            double buckle = (JsMath.Pow(System.Math.PI, 2) * metal.Modulus * second) / JsMath.Pow(length, 2);
            double sigma = metal.Yields * scatter;
            double sway = (sigma * JsMath.Pow(length, 2)) / (JsMath.Pow(System.Math.PI, 2) * metal.Modulus * (thick / 2));
            return new[] { buckle, buckle * ((JsMath.Pow(System.Math.PI, 2) * JsMath.Pow(sway, 2)) / (4 * length)) };
        }

        /// <summary>wear.js:57 shaftFlex(shaft): how far a shaft's wood bends before it breaks, against the reference ash's.</summary>
        public static double ShaftFlex(Tables t, MaterialShaft shaft)
        {
            MaterialShaft ash = t.Weapons.Materials["hardwood"].Shaft;
            return shaft != null && shaft.Rupture.HasValue && shaft.Rupture.Value != 0 && !double.IsNaN(shaft.Rupture.Value) && shaft.Modulus != 0 && !double.IsNaN(shaft.Modulus)
                ? shaft.Rupture.Value / shaft.Modulus / (N(ash.Rupture) / ash.Modulus)
                : 1;
        }

        /// <summary>wear.js:63 wearOf(weapon, fighter, time): the wear of a weapon in `fighter`'s hands, begun the first time it takes anything.</summary>
        public static Wear WearOf(World world, Weapon weapon, Fighter fighter, double? time)
        {
            if (weapon.Wear != null) return weapon.Wear;
            Tables t = world.Tables;
            var rule = t.Config.World.Wear;
            WeaponSpec spec = weapon.Spec;
            Build build = Weapons.BuildOf(world.Memo.Weapons, spec, rule.ShaftFrom);
            string key = Js.NumberToString(fighter?.Id ?? 0) + ":" + weapon.Kind + ":" + Js.NumberToString(Js.Round((time ?? 0) * 1000));
            MaterialBlade blade = build.Blade != "" && build.Blade != null ? Material(t, build.Blade)?.Blade : null;
            MaterialShaft shaft = build.Shaft != "" && build.Shaft != null ? Material(t, build.Shaft)?.Shaft : null;
            // A blade's section cubed over its length; a shaft's radius cubed (and its cross-section, for what an edge must hack away).
            double bladeSize = blade != null ? JsMath.Pow(N(spec.Radius) / rule.Blade.Radius, 3) / (N(spec.Length) / rule.Blade.Length) : 0;
            double shaftSize = shaft != null ? N(build.ShaftRadius) / rule.Shaft : 0;
            double bladeScatter = blade != null ? PieceScatter(key + ":blade", blade.Scatter) : 1;
            double shaftScatter = shaft != null ? PieceScatter(key + ":shaft", shaft.Scatter) : 1;
            // Along it, a column: a stockier one than the war spear's buckles only at Euler's r^4/L^2, more than its section's r^3 (WORLD.wear.column).
            double? free = shaft != null ? Weapons.FreeShaft(spec, build) : null;
            double column = free.HasValue && free.Value != 0 && !double.IsNaN(free.Value) ? Js.Max(1, shaftSize * JsMath.Pow(rule.Column / free.Value, 2)) : 1;
            double shaftBend = shaft != null ? t.Config.World.Mount.Brace.Shaft * shaft.Strength * JsMath.Pow(shaftSize, 3) * shaftScatter : double.PositiveInfinity;
            double[] bowed = blade != null ? BladeColumn(t, spec, build, blade, bladeScatter) : null;
            weapon.Wear = new Wear
            {
                Build = build,
                // The edge's width, x fresh.
                Edge = 1,
                // Joules taken across the blade so far, and what it carries in one blow and in all.
                Blade = 0,
                BladeStrength = blade != null ? blade.Strength * bladeSize * bladeScatter : double.PositiveInfinity,
                BladeCapacity = blade != null ? blade.Capacity * bladeSize * bladeScatter : double.PositiveInfinity,
                BladeBuckle = bowed != null ? bowed[0] : double.PositiveInfinity,
                BladeBow = bowed != null ? bowed[1] : double.PositiveInfinity,
                ShaftStrength = shaftBend * column,
                ShaftBend = shaftBend,
                ShaftAcross = shaftBend * ShaftFlex(t, shaft),
                Chop = 0,
                ChopCapacity = shaft != null ? shaft.Chop * JsMath.Pow(shaftSize, 2) * shaftScatter : double.PositiveInfinity,
            };
            return weapon.Wear;
        }

        /// <summary>wear.js:107 keenness(weapon): how well an edge cuts, of a fresh one's.</summary>
        public static double Keenness(Tables t, Weapon weapon)
        {
            double width = weapon?.Wear?.Edge ?? 1;
            if (width <= 1) return 1;
            double press = t.Config.World.Wear.Press;
            return 1 / (1 - press + press * width);
        }

        /// <summary>wear.js:118 bluntEdge(weapon, mix): of the cut in `mix`, what a dull edge cannot part lands as the flat. In place; returns `mix`.</summary>
        public static HarmMixResult BluntEdge(Tables t, Weapon weapon, HarmMixResult mix)
        {
            double keen = Keenness(t, weapon);
            if (keen >= 1 || mix.Cut <= 0) return mix;
            double lost = mix.Cut * (1 - keen);
            mix.Cut -= lost;
            mix.Blunt = Weapons.StoppedBlunt(t, mix.Blunt, lost * t.Config.World.Skill.FlatBlunt);
            return mix;
        }

        /// <summary>wear.js:128 armourHardness(protection): how hard a face armour of this proof (its `cut`; null: none) is to an edge.</summary>
        public static double ArmourHardness(Tables t, double? cut) => Js.Max(t.Config.World.Wear.Bone, JsMath.Pow(cut ?? 0, 2));

        /// <summary>wear.js:133 partHardness(weapon, part, fighter, time): how hard the part of a weapon met at `part` (haft, blade, blunt) is to an edge.</summary>
        public static double PartHardness(World world, Weapon weapon, string part, Fighter fighter, double? time)
        {
            Build build = WearOf(world, weapon, fighter, time).Build;
            string material = part == "haft" ? build.Shaft : build.Edge ?? build.Blade;
            MaterialSpec stuff = Material(world.Tables, material);
            return stuff != null ? stuff.Hardness : 1;
        }

        /// <summary>wear.js:140 dullEdge(weapon, fighter, time, joules, hardness): an edge takes `joules` edge on against a face this hard.</summary>
        public static void DullEdge(World world, Weapon weapon, Fighter fighter, double? time, double joules, double hardness)
        {
            Wear wear = WearOf(world, weapon, fighter, time);
            MaterialSpec metal = Material(world.Tables, wear.Build.Edge);
            if (metal == null || !metal.Dulls.HasValue || metal.Dulls.Value == 0 || double.IsNaN(metal.Dulls.Value) || joules <= 0) return;
            wear.Edge = Js.Min(world.Tables.Config.World.Wear.Flat, wear.Edge.Value + metal.Dulls.Value * joules * hardness);
        }

        /// <summary>wear.js:151 strainBlade(weapon, fighter, time, joules): why the blade broke ('bent', 'snapped', 'cracked'), or null.</summary>
        public static string StrainBlade(World world, Weapon weapon, Fighter fighter, double? time, double joules)
        {
            Wear wear = WearOf(world, weapon, fighter, time);
            if (string.IsNullOrEmpty(wear.Build.Blade) || joules <= 0) return null;
            string fails = Material(world.Tables, wear.Build.Blade).Blade.Fails;
            if (joules >= wear.BladeStrength.Value) return fails;
            wear.Blade = wear.Blade.Value + joules;
            return wear.Blade.Value >= wear.BladeCapacity.Value ? "cracked" : null;
        }

        /// <summary>wear.js:165 driveShaft(weapon, fighter, time, joules, stop): a point driven home along the shaft, stopped over `stop` m.</summary>
        public static PointDrive DriveShaft(World world, Weapon weapon, Fighter fighter, double? time, double joules, double stop)
        {
            Wear wear = WearOf(world, weapon, fighter, time);
            if (string.IsNullOrEmpty(wear.Build.Shaft)) return new PointDrive(joules, false);
            double bears = wear.ShaftStrength.Value * (stop / world.Tables.Config.World.Wear.Stop.Flesh);
            return joules > bears ? new PointDrive(bears, true) : new PointDrive(joules, false);
        }

        /// <summary>wear.js:177 driveBlade(weapon, fighter, time, joules, stop): a point driven home along a blade, stopped over `stop` m.</summary>
        public static PointDrive DriveBlade(World world, Weapon weapon, Fighter fighter, double? time, double joules, double stop)
        {
            Wear wear = WearOf(world, weapon, fighter, time);
            if (string.IsNullOrEmpty(wear.Build.Blade) || !string.IsNullOrEmpty(wear.Build.Shaft)) return new PointDrive(joules, false);
            double bears = wear.BladeBuckle.Value * stop + wear.BladeBow.Value;
            return joules > bears ? new PointDrive(bears, true, null, Material(world.Tables, wear.Build.Blade).Blade.Fails) : new PointDrive(joules, false);
        }

        /// <summary>
        /// wear.js:191 drivePoint(weapon, fighter, time, joules, stop, bone = null): a point driven home and stopped over `stop` m, on a shaft or
        /// a blade; `boneStop`/`boneHolds` the bone met past what covers him (physics.js pointOnBone `{ stop, holds }`; null: none).
        /// </summary>
        public static PointDrive DrivePoint(World world, Weapon weapon, Fighter fighter, double? time, double joules, double stop, double? boneStop = null, double? boneHolds = null)
        {
            Wear wear = WearOf(world, weapon, fighter, time);
            var rule = world.Tables.Config.World.Wear;
            bool hasShaft = !string.IsNullOrEmpty(wear.Build.Shaft);
            double drives = hasShaft ? wear.ShaftStrength.Value / rule.Stop.Flesh : wear.BladeBuckle.Value;
            bool onBone = boneHolds.HasValue && boneHolds.Value > drives;
            // A blade's slender point going on into flesh is held back only by the flesh's own resistance, under the force it bows at.
            if (!hasShaft && !onBone && stop >= rule.Stop.Flesh) stop = Js.Max(stop, N(weapon.Spec.Length));
            if (onBone) stop = Js.Min(stop, N(boneStop));
            if (hasShaft)
            {
                PointDrive shaftDrive = DriveShaft(world, weapon, fighter, time, joules, stop);
                return shaftDrive.Snapped ? new PointDrive(shaftDrive.Carried, true, "shaft", "snapped") : shaftDrive;
            }
            PointDrive drive = DriveBlade(world, weapon, fighter, time, joules, stop);
            return drive.Snapped ? new PointDrive(drive.Carried, true, "blade", drive.Reason) : drive;
        }

        /// <summary>wear.js:209 stopIn(protection): how far a point's drive is stopped in on what it met (`deflects`, `pierce` of the protection; null: none).</summary>
        public static double StopIn(Tables t, bool? deflects, double? pierce)
        {
            var stop = t.Config.World.Wear.Stop;
            return deflects == true || (pierce ?? 0) >= stop.Proof ? stop.Plate : stop.Flesh;
        }

        /// <summary>wear.js:218 strikeShaft(weapon, fighter, time, joules, edge = 0): a blow across a shaft; why it broke ('snapped', 'hacked through'), or null.</summary>
        public static string StrikeShaft(World world, Weapon weapon, Fighter fighter, double? time, double joules, double edge = 0)
        {
            Wear wear = WearOf(world, weapon, fighter, time);
            if (string.IsNullOrEmpty(wear.Build.Shaft) || joules <= 0) return null;
            if (joules >= (wear.ShaftAcross ?? wear.ShaftBend.Value) * world.Tables.Config.World.Wear.Across) return "snapped";
            wear.Chop = wear.Chop.Value + edge;
            return wear.Chop.Value >= wear.ChopCapacity.Value ? "hacked through" : null;
        }

        /// <summary>wear.js:227 shieldWearOf(shield, fighter, time): a shield's wear, its board's hacking so far and what splits it.</summary>
        public static Wear ShieldWearOf(Tables t, Shield shield, Fighter fighter, double? time)
        {
            if (shield.Wear != null) return shield.Wear;
            MaterialSpec material = Material(t, shield.Spec.Material);
            MaterialBoard board = material?.Board;
            string key = Js.NumberToString(fighter?.Id ?? 0) + ":" + shield.Kind + ":" + Js.NumberToString(Js.Round((time ?? 0) * 1000)) + ":board";
            shield.Wear = new Wear { Hacked = 0, Blows = 0, Capacity = board != null ? board.PerKg * shield.Spec.Mass * PieceScatter(key, board.Scatter) : double.PositiveInfinity };
            return shield.Wear;
        }

        /// <summary>wear.js:240 hackShield(shield, fighter, time, joules, mix): a blow of `joules` on a shield; true when the board splits apart.</summary>
        public static bool HackShield(Tables t, Shield shield, Fighter fighter, double? time, double joules, HarmMixResult mix)
        {
            Wear wear = ShieldWearOf(t, shield, fighter, time);
            if (wear.Capacity.Value == double.PositiveInfinity || joules <= 0) return false;
            var split = t.Config.World.Wear.Split;
            double total = mix.Cut + mix.Blunt + mix.Pierce;
            double share = total > 0 ? (mix.Cut * split.Cut + mix.Blunt * split.Blunt + mix.Pierce * split.Pierce) / total : split.Blunt;
            wear.Hacked = wear.Hacked.Value + joules * share;
            wear.Blows = wear.Blows.Value + 1;
            return wear.Hacked.Value >= wear.Capacity.Value;
        }

        /// <summary>wear.js:252 shieldHardness(shield): how hard a shield's face is to an edge.</summary>
        public static double ShieldHardness(Tables t, Shield shield)
        {
            MaterialSpec stuff = shield == null ? null : Material(t, shield.Spec.Material);
            return stuff != null ? stuff.Hardness : 1;
        }
    }
}
