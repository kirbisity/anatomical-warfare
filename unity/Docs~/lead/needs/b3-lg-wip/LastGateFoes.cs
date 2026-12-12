// src/lastgate.js (slice B3-LG), line for line: the men of the Last Gate's four levels. Each level's hero (`hero()`, :172, :196, :223, :247), the
// men he brings when no squad is given (`companion(random, index)`, :173, :197, :225, :248) and the police level's own foe (`enemy`, :249);
// the colours and the team those use (:132 LG_SAMURAI_SIDE, :134 LG_TEAM); the horde: lastGateRebel (:293), LG_REBEL_SIDE (:307), LAST_GATE_FOES
// (:314), lastGateFoe (:347), lastGateAndroid (:354) and lgEnemy (:359). LG_PEOPLE (:137) is the tables' (LastGateMode.People: the very objects
// the levels hold). Every man is the cast's (Content/Scenarios/Cast*.cs: cast.js's makers), each draw from the stream handed in, in the source's
// order. The functions in the source's level objects are code, so they are here, by the level's key; the tables hold the rest of each level.
// One key is not BodyInputs': the Mongol's `endlessAmmo` (:223). gen-body never saw it (BodyInputs.Seams.cs: a census need, needs/c6b3.md), so his
// inputs are made without it and HeroKeepsAmmo says so; LastGateRun gives his gear the trait gearTraits reads from it (LastGatePending.cs).
using System;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    /// <summary>A LAST_GATE_FOES maker: `(random, people) => inputs` (lastgate.js:314); `people` the starved's land (LG_PEOPLE), or null.</summary>
    public delegate BodyInputs LastGateFoeMaker(Rng random, LastGatePeople people);

    public sealed class LastGateFoes
    {
        private readonly Tables _t;
        private readonly LastGateTables _lg;
        private readonly CastMakers _cast;

        /// <summary>lastgate.js:132 LG_SAMURAI_SIDE: the colours of the samurai's men (a lord's red lacing, his banner).</summary>
        private readonly DataNode _samuraiSide = Data.ParseJson("{\"tint\":{\"armor\":\"#24242a\",\"lace\":\"#8a1418\"},\"banner\":\"#8a1418\"}", "lastgate.js:132 LG_SAMURAI_SIDE");

        /// <summary>lastgate.js:307 LG_REBEL_SIDE: the rebels' colours, none of a lord's.</summary>
        private readonly DataNode _rebelSide = Data.ParseJson("{\"tint\":null,\"banner\":null}", "lastgate.js:307 LG_REBEL_SIDE");

        /// <summary>
        /// lastgate.js:314 LAST_GATE_FOES: the horde's men by kind (a level's `ladder` rungs), in the source's order. The object is this instance's
        /// own (as the module's is the process's): the source's test puts a kind of its own in it and takes it out (lastgate.test.js:139).
        /// </summary>
        public readonly OrderedMap<string, LastGateFoeMaker> Foes = new OrderedMap<string, LastGateFoeMaker>();

        public LastGateFoes(Tables t, LastGateTables lg, CastMakers cast)
        {
            _t = t;
            _lg = lg;
            _cast = cast;
            // The starved (cast.js starvedRebel): bare hands; a staff; a spear in his rags; a spear in a quilted jack and kettle hat.
            Foes["unarmed"] = (random, people) => LastGateRebel(random, "unarmed", people);
            Foes["staff"] = (random, people) => LastGateRebel(random, "staff", people);
            Foes["ragSpear"] = (random, people) => LastGateRebel(random, "ragSpear", people);
            Foes["spear"] = (random, people) => LastGateRebel(random, "spear", people);
            // Japanese: the ashigaru with the yari; the rōnin; the sōhei with the naginata; the samurai with the katana.
            Foes["ashigaru"] = (random, people) => _cast.SengokuWarrior(random, _rebelSide, "spear", "ashigaru");
            Foes["ronin"] = (random, people) => _cast.RoninWarrior(random, "ronin");
            Foes["sohei"] = (random, people) => _cast.SoheiMonk(random);
            Foes["samurai"] = (random, people) => _cast.SengokuWarrior(random, _rebelSide, "katana", "samurai");
            // European: the rebel peasant (fed, not starved); the footman with the spear; the man-at-arms with the long sword; the French knight.
            Foes["peasant"] = (random, people) => _cast.Rebel(random);
            Foes["footman"] = (random, people) => _cast.FootSoldier(random, "spear");
            Foes["manAtArms"] = (random, people) => _cast.FootSoldier(random, "longsword");
            Foes["knight"] = (random, people) => _cast.FrenchKnight(random, "longsword");
            Foes["hammerKnight"] = (random, people) => _cast.FrenchKnight(random, "warhammer");
            // Chinese (cast.js mingSoldier): the garrison man; the brigandine man; the elite with the guandao.
            Foes["mingGarrison"] = (random, people) => _cast.MingSoldier(random, "spear", "garrison");
            Foes["mingGarrisonDao"] = (random, people) => _cast.MingSoldier(random, "dao", "garrison");
            Foes["mingBrigandine"] = (random, people) => _cast.MingSoldier(random, "spear", "brigandine");
            Foes["mingShield"] = (random, people) => _cast.MingSoldier(random, "swordShield", "brigandine");
            Foes["mingElite"] = (random, people) => _cast.MingSoldier(random, "guandao", "elite");
        }

        public Tables Tables => _t;
        public LastGateTables Lg => _lg;
        public CastMakers Cast => _cast;

        /// <summary>`mode in LAST_GATE_MODES ? mode : 'samurai'` (lastgate.js:401, :831, :857; lgMode's fallback, :270).</summary>
        public string ModeKey(string mode) => mode != null && _lg.LastGateModes.ContainsKey(mode) ? mode : "samurai";

        private BodyInputs Preset(string key) => BodyInputsClone.Of(_t.Body.Presets[key]);

        private static BodyOutfit Outfit(string kind, double design) => BodyOutfit.JsLiteral(("kind", kind), ("design", design));

        // ---- each level's men (lastgate.js:163-264) ---------------------------------------------------------------------------------------------

        /// <summary>
        /// The level's `hero()` (lastgate.js:172, :196, :223, :247): his preset in his kit, trained to LAST_GATE.heroSkill; a new object each call.
        /// The Mongol's `endlessAmmo: true` is not a key BodyInputs holds (see the head): <see cref="HeroKeepsAmmo"/>.
        /// </summary>
        public BodyInputs Hero(string mode)
        {
            double skill = _lg.LastGate.HeroSkill;
            switch (ModeKey(mode))
            {
                case "knight":
                    // On his destrier in its steel bard (his kit's), the lance couched; were it broken, the mace.
                    return BodyInputs.JsWith(Preset("knight"), ("style", "lance"), ("mounted", true), ("sidearm", "mace"), ("skill", skill));
                case "mongol":
                    // A horse archer of the Yuan's guard in iron lamellar, on his steppe horse; the composite bow, the mace for close work.
                    return BodyInputs.JsWith(Preset("kheshig"), ("name", "Jebe"), ("style", "kheshigBow"), ("outfit", Outfit("mingIronLamellar", 0)), ("mounted", true),
                        ("sidearm", "mace"), ("skill", skill));
                case "police":
                    // A SWAT officer with the AR-15 and its magazines, the baton at his belt.
                    return BodyInputs.JsWith(Preset("handgun"), ("style", "rifle"), ("sidearm", "baton"), ("skill", skill));
                default:
                    // Makara Naotaka in the later armour of the Sengoku (samuraiTosei, its crest), the ōdachi in both hands.
                    return BodyInputs.JsWith(Preset("odachi"), ("outfit", Outfit("samuraiTosei", 0)), ("accessories", new[] { "crest" }), ("skill", skill));
            }
        }

        /// <summary>The level's hero carries `endlessAmmo: true` in the source (lastgate.js:223, the Mongol: his quiver kept full from the gate's stores).</summary>
        public bool HeroKeepsAmmo(string mode) => ModeKey(mode) == "mongol";

        /// <summary>The level's `companion(random, index)` (lastgate.js:173, :197, :225, :248): his man at `index` when no squad is given.</summary>
        public BodyInputs Companion(string mode, Rng random, int index)
        {
            switch (ModeKey(mode))
            {
                case "knight":
                    return index < 2 ? _cast.EnglishManAtArms(random, index == 0 ? "longsword" : "warhammer") : _cast.FootSoldier(random, "spear");
                case "mongol":
                    // Two archers, one with sabre and shield, two with the mace.
                    return _cast.SteppeWarrior(random, index < 2 ? "steppeBow" : index == 2 ? "saberShield" : "maceShield", "medium");
                case "police":
                    return _cast.With(_cast.SwatOfficer(random, Team(index)), ("sidearm", "baton"));
                default:
                    return index < 2 ? _cast.SengokuWarrior(random, _samuraiSide, "katana", "samurai") : _cast.SengokuWarrior(random, _samuraiSide, "spear", "ashigaru");
            }
        }

        /// <summary>lastgate.js:134 `LG_TEAM[index] ?? 'baton'`: a breacher with the shotgun, a man with the pistol, three with the baton.</summary>
        private static string Team(int index) => index == 0 ? "shotgun" : index == 1 ? "handgun" : "baton";

        /// <summary>lastgate.js:359 lgEnemy(mode, random, kind): a level's foe of a kind: the androids its own (`enemy`), the rest the ladder's men of its land.</summary>
        public BodyInputs Enemy(string mode, Rng random, string kind)
        {
            string key = ModeKey(mode);
            if (key == "police") return LastGateAndroid(random);
            return LastGateFoe(random, kind, LastGateFns.LgMode(_lg, key).People);
        }

        // ---- the horde (lastgate.js:293-356) ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// lastgate.js:293 lastGateRebel(random, kind = 'unarmed', people = null): a starving man (cast.js starvedRebel) with bare hands, a staff, a
        /// spear in his rags (his people's spear) or a spear in the levy's quilted jack and kettle hat; named and looking as `people`'s land; his
        /// courage a desperate man's.
        /// </summary>
        public BodyInputs LastGateRebel(Rng random, string kind = "unarmed", LastGatePeople people = null)
        {
            BodyInputs man = _cast.StarvedRebel(random);
            if (people != null)
            {
                // `${pick(people.names[0])} ${pick(people.names[1])}`, then each of the land's looks in its order.
                string first = Pick(people.Names[0], random);
                string second = Pick(people.Names[1], random);
                var looks = new (string Key, object Value)[people.Look.Count];
                for (int i = 0; i < people.Look.Count; i++) looks[i] = (people.Look.KeyAt(i), Pick(people.Look.ValueAt(i), random));
                man = _cast.With(man, ("name", first + " " + second), ("look", BodyLook.JsWith(man.Look, looks)));
            }
            double desperate = _lg.LastGate.Desperate;
            if (kind == "spear")
            {
                double design = random.Next() < 0.5 ? 0 : 1;
                BodyOutfit levy = BodyOutfit.JsLiteral(("kind", "levy"), ("design", design), ("courage", desperate));
                return _cast.Normalise(_cast.With(man, ("style", "spear"), ("outfit", levy), ("accessories", new string[0])));
            }
            string style = kind == "staff" ? "staff" : kind == "ragSpear" ? (people?.Spear ?? "spear") : "unskilled";
            return _cast.Normalise(_cast.With(man, ("style", style), ("outfit", Courage(man.Outfit, desperate))));
        }

        /// <summary>lastgate.js:296 `list[Math.floor(random() * list.length)]`.</summary>
        private static string Pick(string[] list, Rng random) => list[(int)Math.Floor(random.Next() * list.Length)];

        /// <summary>`{ ...man.outfit, courage }` (a man with no outfit: `{ courage }`).</summary>
        private static BodyOutfit Courage(BodyOutfit outfit, double courage) =>
            outfit != null ? BodyOutfit.JsWith(outfit, ("courage", courage)) : BodyOutfit.JsLiteral(("courage", courage));

        /// <summary>
        /// lastgate.js:347 lastGateFoe(random, kind = 'unarmed', people = null): a man of the horde of this kind (an unknown kind: the unarmed),
        /// desperate; never a shooter (a bow, a crossbow or a gun put down for LAST_GATE.melee).
        /// </summary>
        public BodyInputs LastGateFoe(Rng random, string kind = "unarmed", LastGatePeople people = null)
        {
            LastGateFoeMaker make = kind != null && Foes.TryGetValue(kind, out LastGateFoeMaker found) ? found : Foes["unarmed"];
            BodyInputs man = make(random, people);
            string style = Ranged(man.Style) ? _lg.LastGate.Melee : man.Style;
            return _cast.Normalise(_cast.With(man, ("style", style), ("outfit", Courage(man.Outfit, _lg.LastGate.Desperate))));
        }

        /// <summary>lastgate.js:354 lastGateAndroid(random): the humanoid robot (PRESETS.humanoid, not the combat bot), a unit number of its own.</summary>
        public BodyInputs LastGateAndroid(Rng random)
        {
            double unit = 100 + Math.Floor(random.Next() * 900);
            return Bodies.NormaliseInputs(_t, BodyInputs.JsWith(Preset("humanoid"), ("name", "H-1 Unit " + Js.NumberToString(unit))));
        }

        /// <summary>`STYLES[style]?.ranged` (truthy).</summary>
        public bool Ranged(string style) => style != null && _t.Moves.Styles.TryGetValue(style, out StyleSpec spec) && spec.Ranged != null;
    }
}
