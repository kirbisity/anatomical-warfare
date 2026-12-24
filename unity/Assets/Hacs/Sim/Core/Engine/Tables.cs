// The immutable tables of a run (ENGINE-DESIGN 1.2): one instance shared by every world of it, reached as `world.Tables`.
// Partial: each slice that ports a module with tables adds its members in its own file and its load step to Load, in the module chain's order (design 3.3).
using System;
using System.Text.RegularExpressions;
using Hacs.Sim.Body;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>physics/config.js: WORLD, SPACING and the per-fight switches.</summary>
        public readonly Config Config;

        // tools/oracle.js:112 `/^([\w/.-]+\.js):([\w.$]+)\*([-\d.e]+)$/`, with \w and \d as JS reads them (ASCII) and the end as JS's $ (\z: no newline allowed after it).
        private const string SpecPattern = @"^([A-Za-z0-9_/.\-]+\.js):([A-Za-z0-9_.$]+)\*([\-0-9.e]+)\z";

        private Tables(Config config, LeafBodyTables leafBody, BallisticsSpec ballistics, BallGunSpec ballGun,
            WeaponsTables weapons, LoadoutTables loadout, OutfitsTables outfits, ArmourBuildTables armourBuild, BodyTables body, PoseTables pose,
            OutfitSetsTables outfitSets, PeoplesTables peoples, RobotDogsTables robotDogs, HorsesTables horses,
            Moves moves, FlameTable flame, ArtilleryTable artillery, TableStrengths tableStrengths, AI.FormationTables formation, AI.FinisherTables finisher, object[] packModules = null)
        {
            Config = config;
            _leafBody = leafBody;
            Ballistics = ballistics;
            BallGun = ballGun;
            Weapons = weapons;
            Loadout = loadout;
            Outfits = outfits;
            ArmourBuild = armourBuild;
            Body = body;
            Pose = pose;
            OutfitSets = outfitSets;
            Peoples = peoples;
            RobotDogs = robotDogs;
            Horses = horses;
            Moves = moves;
            Flame = flame;
            Artillery = artillery;
            TableStrengths = tableStrengths;
            Formation = formation;
            Finisher = finisher;
            _packModules = packModules ?? new object[0];
        }

        /// <summary>
        /// Builds the tables from the data files: <paramref name="readData"/> returns the text of a file of Sim/Data by its name; the game's items
        /// (the item tables' own data: weapons, loadout, outfits, outfit sets, peoples, horses, robot dogs) come from the game's content pack,
        /// DataFolder.Content() (K-PACK, CONTENT-PACK.md section 3).
        /// </summary>
        public static Tables Load(Func<string, string> readData) => Load(readData, DataFolder.Content());

        /// <summary>
        /// Builds the tables from the data files, the item tables' own data from <paramref name="items"/> (a content pack: each table class reads its
        /// File there, tables/weapons.json and the rest). The engine names the files of its own spec types, never a content type or an item.
        /// </summary>
        public static Tables Load(Func<string, string> readData, DataFolder items)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            // In the modules' chain order (ENGINE-DESIGN 3.2): the leaves (outfitsets, peoples too), then weapons -> loadout -> outfits -> body -> pose.
            Config config = Config.Read(Data.Parse(readData("physics-config.json"), "physics-config.json"));
            LeafBodyTables leafBody = LoadLeafBody(readData);
            var ballistics = new BallisticsSpec();
            var ballGun = new BallGunSpec();
            OutfitSetsTables outfitSets = OutfitSetsTables.Load(readData, items); // outfitsets.js and peoples.js import nothing; outfits.js and body.js import them
            PeoplesTables peoples = PeoplesTables.Load(readData, items);
            RobotDogsTables robotDogs = RobotDogsTables.Load(readData, items); // robotdogs.js imports nothing; horses.js imports it and outfits.js
            WeaponsTables weapons = WeaponsTables.Load(readData, items);
            LoadoutTables loadout = LoadoutTables.Load(readData, items);
            OutfitsTables outfits = OutfitsTables.Load(readData, items);
            ArmourBuildTables armourBuild = ArmourBuildTables.Load(items); // what each armour kind weighs, place by place
            BodyTables body = BodyTables.Load(readData);
            PoseTables pose = PoseTables.Load(readData);
            HorsesTables horses = HorsesTables.Load(readData, items);
            // moves.js (imports weapons.js); then flame.js, artillery.js (ballistics' gravity), and tableduel.js: its switch on the config, its strengths from ratings.js.
            Moves moves = Moves.Load(Data.Parse(readData("moves.json"), "moves.json")["tables"]);
            var flame = new FlameTable();
            var artillery = new ArtilleryTable(ballistics.Gravity);
            config.WithTableDuel(TableDuelTable.Read(Data.Parse(readData("tableduel.json"), "tableduel.json")["tables"]["TABLE_DUEL"]));
            TableStrengths tableStrengths = TableStrengths.Load(readData);
            // formation.js's DRILL and WINGS (createWorld forms the drilled up: C7.1).
            AI.FormationTables formation = AI.FormationTables.Load(readData);
            // finisher.js's FINISHER (A5a-null: a punch holds FINISHER.profile itself, so the snapshot's table module finisher.js is these).
            AI.FinisherTables finisher = AI.FinisherTables.Load(readData);
            return new Tables(config, leafBody, ballistics, ballGun, weapons, loadout, outfits, armourBuild, body, pose, outfitSets, peoples, robotDogs, horses, moves, flame, artillery, tableStrengths, formation, finisher);
        }

        /// <summary>A Tables with <paramref name="config"/> (a Clone with a fight's switches) in place of this one's and every other table shared.</summary>
        public Tables With(Config config) => new Tables(config, _leafBody, Ballistics, BallGun, Weapons, Loadout, Outfits, ArmourBuild, Body, Pose, OutfitSets, Peoples, RobotDogs, Horses, Moves, Flame, Artillery, TableStrengths, Formation, Finisher, _packModules);

        /// <summary>
        /// The oracle's `--perturb 'module.js:PATH*k'` (tools/oracle.js:107): a new Tables with one number of one table scaled; this one is untouched.
        /// Only physics/config.js so far; another module's spec throws until its slice adds it.
        /// When ballistics perturbation is ported: Projectile.ShapeCache/TableCache must then be keyed to the BallisticsSpec (or owned per Tables), else a Projectile shared across Tables returns a stale shape or range table. Not implemented now.
        /// </summary>
        public Tables Perturbed(string spec)
        {
            Match match = Regex.Match(spec, SpecPattern); // cold path (once per run): no cached Regex, which would be mutable static state
            if (!match.Success) throw new ArgumentException("--perturb " + spec + ": expected module.js:TABLE.key.key*factor");
            string module = match.Groups[1].Value;
            if (module != "physics/config.js") throw new ArgumentException("--perturb " + spec + ": " + module + " is not ported yet");
            double factor = Js.ToNumber(match.Groups[3].Value); // as the oracle: Number(factor), which may be NaN ("-", "1-2", "e"), and the product then NaN
            Config scaled = Config.Clone();
            scaled.Scale(match.Groups[2].Value, factor);
            return With(scaled);
        }
    }
}
