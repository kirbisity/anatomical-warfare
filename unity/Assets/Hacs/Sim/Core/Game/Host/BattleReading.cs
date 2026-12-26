// The battle HUD's read of a world (slice S5, D61): each side's strength bar (battlebar.js battleCounts: men at the start, those still fit,
// the dead among the lost), the side orders the player may give and the one now standing (command.js standingOrder, chosenGroup,
// canCommand, holdingFire, canFinalCharge) and, at the end, the summary's figures (battletally.js, in short: men, killed, fled, the rest of the
// lost as wounded or taken). Made by the host's own thread after each tick and published whole to LiveHostData.Battle (an immutable reading swapped
// in; the data is the process's one, CSharpSim.Data), so the player's frame thread reads the latest without touching the world while the worker steps it.
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Host
{
    /// <summary>One side's count (battlebar.js battleCounts' side): Start men, Fit of them still in the fight and not broken, Lost the rest, Dead and Fled among the lost.</summary>
    public sealed class BattleCount
    {
        public int Start, Fit, Dead, Fled;
        /// <summary>Fit men badly hurt (battlebar.js's hurt share), counted from the men's health the status sends.</summary>
        public int Hurt;
        /// <summary>Men who broke at some point (a 'panic' event), men taken (yielded and spared, still on the field) and men who came back to the fight: battletally.js.</summary>
        public int Broke, Taken, Rallied;
        /// <summary>What its dead went out of (together: Dead): an arrow or a ball, a cannon's shot, a horseman or his horse, a man on foot. ToOther: none of these (a fall, a blast, water).</summary>
        public int ToShot, ToGuns, ToHorse, ToHand, ToSmothered, ToOther;
        /// <summary>The time the side's general was out of the fight (NaN: he is not, or the side has none), and the time it was first half broken or lost (NaN: never).</summary>
        public double GeneralFell = double.NaN;
        public string General;
        public int Lost => Start - Fit;
    }

    /// <summary>An arm of the player's side he may order apart (command.js COMMAND_GROUPS), or 'all': its men at the start and still fit, their mean fear (0..1), how many are broken, the order over it, the orders it may take, and where it stands ([x, z]).</summary>
    public sealed class ArmReading
    {
        public string Key;
        public int Start, Fit, Broken, OnFoot;
        public double Fear;
        public string Standing = "free";
        public string[] Orders = System.Array.Empty<string>();
        public double X, Z;
    }

    /// <summary>
    /// The body of the man played, part by part: health 0..1 (physics.js partHealth, the worse of a limb's two segments; a leg also by its bruises), and whether a bone of it is
    /// broken or it is cut off. In order: head, trunk, left arm, right arm, left leg, right leg.
    /// </summary>
    public sealed class BodyReading
    {
        public readonly double[] Health = { 1, 1, 1, 1, 1, 1 };
        public readonly bool[] Broken = new bool[6], Severed = new bool[6];
        public double Blood, Concussion;
        public bool Bleeding;
    }

    /// <summary>
    /// What put the loser of a duel down, read from the fight's own events (none where they do not tell): the blow (a cut, a thrust, or a blow that did not go in), the part of the
    /// body it met (the capsule's key: "head", "trunk", "lThigh"), and, where he bled out, how long before that it was dealt and how many of his wounds bled.
    /// </summary>
    public sealed class WoundReading
    {
        public string How, Part;
        public bool BledOut;
        public double Seconds;
        public int Bleeding;
    }

    /// <summary>A rider's horse for the screen (mounted.js horseHealth, touch.js paintHorse): its harm 0 (sound) to 1 (down) and its wind spent, 0 (fresh) to 1; <see cref="There"/> false: he is on foot.</summary>
    public struct HorseReading
    {
        public bool There, Bleeding, Lame, Down;
        public double Harm, Spent;
    }

    /// <summary>What the battle HUD shows now: both sides' counts ("mine" is the player's corner), the orders, and the verdict once there is one.</summary>
    public sealed class BattleReading
    {
        /// <summary>A battle (more than one man a side): the HUD shows only then.</summary>
        public bool Battle;
        /// <summary>The player's corner ("red" or "blue": red while he only watches).</summary>
        public string Corner;
        public BattleCount Mine, Theirs;
        public double Time;
        /// <summary>The man played commands his side now (canCommand): the order buttons answer only then.</summary>
        public bool CanCommand;
        /// <summary>The order standing over the arm he addresses ("free" if none), and the arm ("all", "foot", "shot", "horse").</summary>
        public string Standing = "free", Group = "all";
        public bool CanFire, HoldingFire, CanFinalCharge;
        /// <summary>The field has stood still its minute (BattleEnd.StoodStill): "conclude" would be taken now. False again once somebody comes on, strikes or shoots.</summary>
        public bool StoodStill;
        /// <summary>The corner that has ground to hold in this battle (world.HeldGround), or null.</summary>
        public string HeldGround;
        /// <summary>The verdict's winning corner ("red", "blue", "draw") and how; null while the battle goes on.</summary>
        public string Winner, How;
        public bool Over => Winner != null;
        /// <summary>The sides' names as the content gives them, in English (a side of several armies: each); empty where it has none.</summary>
        public string[] MineNames = System.Array.Empty<string>(), TheirNames = System.Array.Empty<string>();
        /// <summary>The arms he may order (the first 'all'); empty while he commands nobody.</summary>
        public ArmReading[] Arms = System.Array.Empty<ArmReading>();
        /// <summary>Why a man of a side that takes orders may give none: a key of the ui strings (fight.byDoctrine, fight.generalFallen, fight.onlyGeneral); null: he may, or his side takes none.</summary>
        public string Barred;
        /// <summary>The last order of his that was not done: why (a key of the ui strings, "order.refused." and the reason) and its number, rising (0: none yet).</summary>
        public string Refused;
        public int RefusedNumber;
        /// <summary>
        /// The last order the other side's general gave, for the war's log (the player sees and hears it given, as his own are): a key of the ui strings, "their." and the arm
        /// ("all", "foot", "shot", "horse") and the order ("their.foot.advance"), and its serial, rising (0: none yet).
        /// </summary>
        public string TheirOrder;
        public double TheirOrderNumber;
        /// <summary>The serial of the order over the arm he addresses (0: none), and whether it is the last charge.</summary>
        public double OrderSerial;
        public bool FinalMade;
        /// <summary>Men put out for good by the player's own hand (battletally.js noteFinisher), over every man he has played.</summary>
        public int ByHand;
        /// <summary>The man with the most such (two or more), his corner and how many; null: none.</summary>
        public string Best, BestCorner;
        public int BestCount;
        /// <summary>The man played (-1: watched), where he stands, his body, and once he is out (or has fled) the man he may wake as (battlegeneral.js handOffTarget; -1: nobody).</summary>
        public int Player = -1;
        public double X, Z;
        public BodyReading Body;
        public bool PlayerOut;
        public int WakeAs = -1;
        /// <summary>Each man's horse by his id; null while nobody rides.</summary>
        public HorseReading[] Horses;
        /// <summary>The men no ring may tell of (siderings.js ringStrength): hidden in an ambush, not yet in the fight, or fled; null: none.</summary>
        public bool[] Unseen;
        /// <summary>The faction most of a side's men are of, for its emblem (emblems.js sideFactionOf); null: none known.</summary>
        public string RedFaction, BlueFaction;
        /// <summary>The horse of the man <paramref name="id"/>.</summary>
        public HorseReading HorseOf(int id) => Horses != null && id >= 0 && id < Horses.Length ? Horses[id] : default;
        public bool BattleMode;
        /// <summary>A duel decided: the wound that decided it (null: not over, no duel, or nothing in the events says).</summary>
        public WoundReading Wound;
    }

    /// <summary>A bout's reader: keeps the dead (battletally.js isDeath over the events, each read once) between readings.</summary>
    public sealed class BattleTally
    {
        // (each by the men's ids: killed, broke at some point, put out for good, played; how many each put out; the arm each went out in)
        private readonly List<bool> _killed = new List<bool>(), _broke = new List<bool>(), _finished = new List<bool>(), _played = new List<bool>();
        private int[] _by = System.Array.Empty<int>();
        // (what each man's last wound that did harm came of, and what he went out of)
        // (the man the log last said was smothered: his death is the next it writes of him)
        private int _smothered = -1;
        private double[] _outAt = System.Array.Empty<double>();
        // (_cutOf: the last that opened him, which is what a man who bleeds out went out of)
        private WentDownBy[] _hitOf = System.Array.Empty<WentDownBy>(), _cutOf = System.Array.Empty<WentDownBy>(), _felled = System.Array.Empty<WentDownBy>();
        private string[] _arm = System.Array.Empty<string>();
        private readonly double[] _fell = { double.NaN, double.NaN };
        private readonly int[] _rallied = new int[2], _general = { -1, -1 };
        private int _seen;
        private WoundReading _wound;
        /// <summary>The sides' names (red, blue), set by the host as the bout is made (main.js sideName).</summary>
        public string[] Red = System.Array.Empty<string>(), Blue = System.Array.Empty<string>();

        private string _redFaction, _blueFaction;

        /// <summary>
        /// The faction an army of the battles' table fights for: the one whose periods draw on it (factions.json), else those named here; null for an army in neither, a side with no
        /// emblem of its own (the Tlaxcalans, the Bretons).
        /// </summary>
        public static string FactionOfArmy(FactionBook book, string army)
        {
            // (the commons of 1381 are not the king's: his lions are not theirs)
            if (army == null || army == "commons") return null;
            string listed = book.PolityOfArmy(army, null);
            if (listed != null) return listed;
            switch (army)
            {
                case "ayyubids1187": return "ayyubids";
                case "crusaders1187": case "malta1565": return "orders";
                case "mongols": case "oirats": return "mongols";
                case "ming1449": return "ming";
                case "france1525": return "france";
                case "imperial1525": return "empire";
                case "bemborough1351": return "england";
                case "mexica": return "mexica";
                case "oda": case "takeda": case "kira": case "ako": case "satsuma": case "imperial1877": return "japanese";
                default: return null;
            }
        }

        /// <summary>
        /// A side's faction: the level's own (a custom battle's first), else its army's, else (no level at all) the one most of its men are of. The men of a battle's army are
        /// not asked: a man in harness is on England's card, and the French at Agincourt read as English by it.
        /// </summary>
        public void Factions(World world, LevelPlain level, FactionBook book)
        {
            _redFaction = FactionOf(world, level, book, "red");
            _blueFaction = FactionOf(world, level, book, "blue");
        }

        private static string FactionOf(World world, LevelPlain level, FactionBook book, string corner)
        {
            if (level != null && !level["factions"].IsNullish)
            {
                LevelPlain own = level["factions"][corner];
                if (own.Kind == LevelPlain.Kinds.Array) foreach (LevelPlain each in own.Items) if (each.Kind == LevelPlain.Kinds.String) return each.Text(); // js-for-of (a read)
                if (own.Kind == LevelPlain.Kinds.String) return own.Text();
            }
            if (level != null && !level["armies"].IsNullish && level["armies"][corner].Kind == LevelPlain.Kinds.Array)
            {
                foreach (LevelPlain army in level["armies"][corner].Items) // js-for-of (a read)
                    if (army.Kind == LevelPlain.Kinds.String && FactionOfArmy(book, army.Text()) is string known) return known;
                return null;
            }
            var count = new OrderedMap<string, int>();
            string best = null;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter f = world.Fighters[i];
                string polity = f.Corner == corner ? book.PolityOfMan(world.Memo, f.Body.Inputs) : null;
                if (polity == null) continue;
                count.TryGetValue(polity, out int n);
                count[polity] = n + 1;
                if (best == null || n + 1 > count[best]) best = polity;
            }
            return best;
        }

        private enum WentDownBy : byte { None, Shot, Gun, Horse, Hand, Smothered, Other }

        /// <summary>A blow, a shot or a horse's hooves that did a man harm: kept as the last of his wounds, whoever dealt it (a riderless horse deals its own).</summary>
        private void Struck(World world, SimEvent e)
        {
            double? man = e.Kind == "trampled" ? e.Fighter : e.Defender;
            if (man == null || man.Value < 0 || man.Value >= world.Fighters.Count) return;
            if (e.Kind != "trampled" && (e.Attacker == null || e.Attacker.Value < 0 || e.Attacker.Value >= world.Fighters.Count || man == e.Attacker)) return;
            WentDownBy how;
            if (e.Kind == "arrow" || e.Kind == "shot") how = e.Gun.IsNullish ? WentDownBy.Shot : WentDownBy.Gun;
            else if (e.Kind == "trampled") how = WentDownBy.Horse;
            else if (e.Kind == "landed") how = world.Fighters[(int)e.Attacker.Value].Mount != null ? WentDownBy.Horse : WentDownBy.Hand;
            else return;
            int id = (int)man.Value;
            // (the blow that put him out says so, and is logged after his death: Wounding.KnockOut writes that first)
            if (e.Knockout == true && Marked(_finished, id) && e.Time == _outAt[id]) _felled[id] = how;
            bool opened = (e.Cut ?? 0) > 0 || (e.Pierce ?? 0) > 0 || e.Bleeds == true;
            if (opened) _cutOf[id] = how;
            if (opened || (e.Harm ?? 0) > 0 || e.Harmed == true || e.Kind == "trampled" && e.Harmed == null) _hitOf[id] = how;
        }

        private static void Mark(List<bool> marks, int id)
        {
            while (marks.Count <= id) marks.Add(false);
            marks[id] = true;
        }

        private static bool Marked(List<bool> marks, int id) => id < marks.Count && marks[id];

        /// <summary>main.js sideName: a level's own names for its sides (a custom battle's: joined by <see cref="CustomBattles"/>' separator), else its armies' labels without a muster's year ("The French, 1346").</summary>
        public void NameSides(LevelPlain level, Scenarios scenarios)
        {
            if (level == null) return;
            Red = NamesOf(level, scenarios, "red");
            Blue = NamesOf(level, scenarios, "blue");
        }

        private static string[] NamesOf(LevelPlain level, Scenarios scenarios, string corner)
        {
            var names = new List<string>();
            LevelPlain own = level["sideNames"].IsNullish ? LevelPlain.Undefined : level["sideNames"][corner];
            if (own.Kind == LevelPlain.Kinds.String) names.AddRange(own.Text().Split(new[] { " \u00b7 " }, System.StringSplitOptions.RemoveEmptyEntries));
            else if (!level["armies"].IsNullish && level["armies"][corner].Kind == LevelPlain.Kinds.Array)
                foreach (LevelPlain key in level["armies"][corner].Items) // js-for-of (a read)
                {
                    if (key.Kind != LevelPlain.Kinds.String || !scenarios.Armies.Has(key.Text()) || !scenarios.Armies[key.Text()].Has("label")) continue;
                    names.Add(System.Text.RegularExpressions.Regex.Replace(scenarios.Armies[key.Text()]["label"].Text(), @", \d{3,4}$", ""));
                }
            return names.ToArray();
        }

        private static bool IsDeath(SimEvent e) =>
            e.Kind == "killed" || e.Kind == "bledOut" || e.Kind == "died" || e.Kind == "drowned" || (e.Kind == "severed" && e.Joint == "neck");

        /// <summary>A fit man under this share of his health is hurt (battletally.js WOUNDED_AT: a quarter gone).</summary>
        public const double HurtUnder = 0.75;

        /// <summary>The reading now. <paramref name="health"/>: each man's health 0..1 by his id, as the status sends it (null: no man is counted hurt).</summary>
        public BattleReading Read(AiData ai, World world, int? player, double[] health = null)
        {
            if (_by.Length < world.Fighters.Count) { System.Array.Resize(ref _by, world.Fighters.Count); System.Array.Resize(ref _arm, world.Fighters.Count); System.Array.Resize(ref _hitOf, world.Fighters.Count); System.Array.Resize(ref _cutOf, world.Fighters.Count); System.Array.Resize(ref _outAt, world.Fighters.Count); System.Array.Resize(ref _felled, world.Fighters.Count); }
            List<SimEvent> events = world.Events;
            for (; _seen < events.Count; _seen++)
            {
                SimEvent e = events[_seen];
                Struck(world, e);
                if (e.Fighter == null) continue;
                int id = (int)e.Fighter.Value;
                if (id < 0 || id >= world.Fighters.Count) continue;
                if (e.Kind == "smothered") _smothered = id;
                if (e.Kind == "panic") Mark(_broke, id);
                else if (e.Kind == "rally" && e.Effects != null && e.Effects.Count > 0 && e.Effects[0] == "comes back to the fight") _rallied[world.Fighters[id].Corner == "red" ? 0 : 1]++;
                bool death = IsDeath(e);
                if ((death || e.Kind == "knockout") && !Marked(_finished, id))
                {
                    // (battletally.js noteFinisher: each man counted once, to the first who put him out; himself, to nobody)
                    int by = e.Attacker != null && e.Attacker.Value >= 0 && e.Attacker.Value < world.Fighters.Count && e.Attacker.Value != id ? (int)e.Attacker.Value : -1;
                    Mark(_finished, id);
                    if (by >= 0) _by[by]++;
                    _outAt[id] = e.Time;
                    bool bled = e.Kind == "bledOut" || e.Kind == "died";
                    WentDownBy of = bled && _cutOf[id] != WentDownBy.None ? _cutOf[id] : _hitOf[id];
                    // (men out of the player's sight fight hand to hand by their strength, Physics/TableDuel.cs: who won is known, and no blow of it is logged)
                    if (bled && by >= 0 && world.Fighters[id].TableStruck == true) of = world.Fighters[by].Mount != null ? WentDownBy.Horse : WentDownBy.Hand;
                    // (no blow: under the heap, or face down in the mud, FieldWorks.cs)
                    if (_smothered == id) of = WentDownBy.Smothered;
                    _felled[id] = of != WentDownBy.None ? of : WentDownBy.Other;
                }
                if (death) Mark(_killed, id);
            }
            Fighter me = player != null && player.Value >= 0 && player.Value < world.Fighters.Count ? world.Fighters[player.Value] : null;
            string corner = me != null ? me.Corner : "red";
            string other = corner == "red" ? "blue" : "red";
            var reading = new BattleReading { Corner = corner, Mine = new BattleCount(), Theirs = new BattleCount(), Time = world.Time };
            int red = 0, blue = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter f = world.Fighters[i];
                if (f.Corner == "red") red++; else blue++;
                if (f.Mount != null)
                {
                    HorseHealth horse = Mounted.HorseHealthOf(world.Tables, f.Mount);
                    (reading.Horses ??= new HorseReading[world.Fighters.Count])[i] = new HorseReading { There = true, Harm = horse.Harm, Bleeding = horse.Bleeding, Lame = horse.Lame, Down = horse.Down, Spent = f.Mount.Tire };
                }
                if (f.Hidden == true || f.Dormant == true || f.Fled == true) (reading.Unseen ??= new bool[world.Fighters.Count])[i] = true;
                BattleCount side = f.Corner == corner ? reading.Mine : f.Corner == other ? reading.Theirs : null;
                if (side == null) continue;
                side.Start++;
                if (f.Id < _broke.Count && _broke[f.Id]) side.Broke++;
                if (f.Yielded != null && f.Spared == true && f.Fled != true) side.Taken++;
                if (Hacs.Sim.Physics.IntentFns.InFight(f) && f.Panicked != true)
                {
                    side.Fit++;
                    if (health != null && health[f.Id] < HurtUnder) side.Hurt++;
                }
                else if (f.Id < _killed.Count && _killed[f.Id])
                {
                    side.Dead++;
                    if (_felled[f.Id] == WentDownBy.Shot) side.ToShot++;
                    else if (_felled[f.Id] == WentDownBy.Gun) side.ToGuns++;
                    else if (_felled[f.Id] == WentDownBy.Horse) side.ToHorse++;
                    else if (_felled[f.Id] == WentDownBy.Hand) side.ToHand++;
                    else if (_felled[f.Id] == WentDownBy.Smothered) side.ToSmothered++;
                    else side.ToOther++;
                }
                else if (f.Fled == true) side.Fled++;
            }
            reading.Battle = red > 1 && blue > 1;
            reading.RedFaction = _redFaction;
            reading.BlueFaction = _blueFaction;
            reading.BattleMode = world.BattleMode == true;
            reading.Mine.Rallied = _rallied[corner == "red" ? 0 : 1];
            reading.Theirs.Rallied = _rallied[corner == "red" ? 1 : 0];
            reading.MineNames = corner == "red" ? Red : Blue;
            reading.TheirNames = corner == "red" ? Blue : Red;
            Generals(world, reading, corner);
            TheirOrder(world, reading, corner == "red" ? "blue" : "red");
            Kills(world, reading, me);
            if (me != null)
            {
                reading.Player = me.Id;
                reading.X = me.X[P.Pelvis * 3];
                reading.Z = me.X[P.Pelvis * 3 + 2];
                reading.Body = BodyOf(world, me);
                reading.PlayerOut = me.State == "out" || me.Fled == true;
                if (reading.PlayerOut && reading.BattleMode) reading.WakeAs = (Steady(world, me) ?? BattleGeneralFns.HandOffTarget(world, me))?.Id ?? -1;
                if (CommandFns.OrdersBarred(ai, world, me))
                    reading.Barred = !string.IsNullOrEmpty(DoctrineFns.SideDoctrine(ai, world, corner)) ? "fight.byDoctrine"
                        : AiFns.CommanderOf(world, corner) == null ? "fight.generalFallen" : "fight.onlyGeneral";
                if (world.Refused != null && world.Refused.By == me.Id) { reading.Refused = "order.refused." + world.Refused.Why; reading.RefusedNumber = world.Refused.Number; }
                reading.HoldingFire = CommandFns.HoldingFire(world, corner);
                reading.FinalMade = FinalChargeFns.FinalChargeMade(world, corner);
                reading.CanCommand = CommandFns.CanCommand(ai, world, me);
                if (reading.CanCommand)
                {
                    reading.Group = CommandFns.ChosenGroup(ai, world, me);
                    reading.Standing = CommandFns.StandingOrder(world, corner, reading.Group);
                    reading.CanFire = CommandFns.HasShot(world, me);
                    reading.CanFinalCharge = CommandFns.CanFinalCharge(ai, world, me);
                    Arms(ai, world, me, reading);
                }
            }
            reading.StoodStill = BattleEnd.StoodStill(world);
            reading.HeldGround = world.HeldGround;
            if (world.Verdict != null)
            {
                reading.Winner = world.Verdict.Winner ?? "draw";
                reading.How = world.Verdict.How ?? "";
                if (red == 1 && blue == 1 && world.Verdict.Winner != null) reading.Wound = _wound ??= Deciding(world, world.Fighters[world.Fighters[0].Corner == world.Verdict.Winner ? 1 : 0]);
            }
            return reading;
        }

        /// <summary>The newest order standing over the other side or one of its arms (the greatest serial), into the reading.</summary>
        private void TheirOrder(World world, BattleReading reading, string foe)
        {
            Command newest = world.Commands != null && world.Commands.TryGetValue(foe, out Command all) ? all : null;
            string arm = "all";
            if (world.GroupCommands != null && world.GroupCommands.TryGetValue(foe, out GroupCommand arms) && arms != null)
            {
                if (arms.Foot != null && (newest == null || arms.Foot.Serial > newest.Serial)) { newest = arms.Foot; arm = "foot"; }
                if (arms.Shot != null && (newest == null || arms.Shot.Serial > newest.Serial)) { newest = arms.Shot; arm = "shot"; }
                if (arms.Horse != null && (newest == null || arms.Horse.Serial > newest.Serial)) { newest = arms.Horse; arm = "horse"; }
            }
            if (newest == null) return;
            // (The key is made once an order, not once a reading: while the newest is the same order.)
            if (!ReferenceEquals(_theirNewest, newest)) { _theirKey = "their." + arm + "." + newest.Kind; _theirNewest = newest; }
            reading.TheirOrder = _theirKey;
            reading.TheirOrderNumber = newest.Serial;
        }

        private string _theirKey;
        private Command _theirNewest;

        // the generals: who led each side as the battle began, and when he was out of the fight
        private void Generals(World world, BattleReading reading, string corner)
        {
            for (int c = 0; c < 2; c++)
            {
                string side = c == 0 ? "red" : "blue";
                if (_general[c] < 0)
                {
                    double? led = world.BattleMode == true ? AiFns.CommanderOf(world, side) : null;
                    if (led != null && led.Value >= 0 && led.Value < world.Fighters.Count) _general[c] = (int)led.Value;
                }
                if (_general[c] < 0) continue;
                Fighter general = world.Fighters[_general[c]];
                if (double.IsNaN(_fell[c]) && (general.State == "out" || general.Fled == true)) _fell[c] = world.Time;
                BattleCount count = side == corner ? reading.Mine : reading.Theirs;
                count.General = general.Body.Inputs.Name;
                count.GeneralFell = _fell[c];
            }
        }

        /// <summary>
        /// The nearest man handOffTarget could choose who has not broken: the page takes the nearest of all, and so may wake the player in a man running for his life; with none
        /// but broken men left, that is who he wakes as here too. Up on his feet or in the saddle, never down, fled, crawling, or the man leading the side.
        /// </summary>
        private static Fighter Steady(World world, Fighter fallen)
        {
            double? general = AiFns.CommanderOf(world, fallen.Corner);
            double? leader = world.Generals != null && world.Generals.TryGetValue(fallen.Corner, out General led) ? led?.Id : null;
            Fighter best = null;
            double least = double.PositiveInfinity;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter f = world.Fighters[i];
                if (ReferenceEquals(f, fallen) || f.Corner != fallen.Corner || f.Id == general || f.Id == leader || f.State != "up" || f.Panicked == true || f.Fled == true || f.Crawling == true) continue;
                double dx = f.X[P.Pelvis * 3] - fallen.X[P.Pelvis * 3], dz = f.X[P.Pelvis * 3 + 2] - fallen.X[P.Pelvis * 3 + 2];
                if (dx * dx + dz * dz >= least) continue;
                least = dx * dx + dz * dz;
                best = f;
            }
            return best;
        }

        /// <summary>
        /// The wound that decided a duel: the blow of the very moment he was put out, or, bled out, the deepest of the wounds that bled. Null where he was put out by no blow (held
        /// down, stopped, drowned) or no wound of his is on record as bleeding.
        /// </summary>
        public static WoundReading Deciding(World world, Fighter loser)
        {
            List<SimEvent> events = world.Events;
            SimEvent end = null;
            for (int i = events.Count - 1; i >= 0 && end == null; i--)
                if (events[i].Fighter == loser.Id && (events[i].Kind == "killed" || events[i].Kind == "bledOut" || events[i].Kind == "knockout" || events[i].Kind == "severed")) end = events[i];
            if (end == null) return null;
            bool bled = end.Kind == "bledOut";
            SimEvent wound = null;
            int bleeding = 0;
            for (int i = 0; i < events.Count; i++)
            {
                SimEvent e = events[i];
                if (e.Defender != loser.Id || e.Target.Kind != JsKind.String || e.Time > end.Time) continue;
                if (!bled) { if (end.Time - e.Time < 1e-6) wound = e; continue; }
                if (e.Bleeds != true) continue;
                bleeding++;
                if (wound == null || Depth(e) > Depth(wound)) wound = e;
            }
            if (wound == null) return null;
            double cut = wound.Cut ?? 0, pierce = wound.Pierce ?? 0;
            return new WoundReading { How = pierce > 0.5 && pierce >= cut ? "thrust" : cut > 0.5 ? "cut" : "blow", Part = wound.Target.Text, BledOut = bled, Seconds = end.Time - wound.Time, Bleeding = bleeding };
        }

        private static double Depth(SimEvent e) => (e.Cut ?? 0) + (e.Pierce ?? 0);

        private void Kills(World world, BattleReading reading, Fighter me)
        {
            if (me != null) Mark(_played, me.Id);
            for (int id = 0; id < world.Fighters.Count; id++)
            {
                int count = _by[id];
                if (count > 0 && Marked(_played, id)) reading.ByHand += count;
                if (count < 2 || count <= reading.BestCount) continue;
                Fighter best = world.Fighters[id];
                reading.BestCount = count;
                reading.Best = best.Body.Inputs.Name;
                reading.BestCorner = best.Corner;
            }
        }

        // the arms he may order apart: a man's arm is kept from when he is first read (groupOf's own `??=`, asked only of the men the order bar's groupsFor asks)
        private void Arms(AiData ai, World world, Fighter me, BattleReading reading)
        {
            List<string> groups = CommandFns.GroupsFor(ai, world, me);
            var arms = new ArmReading[groups.Count];
            for (int i = 0; i < arms.Length; i++)
            {
                List<Hacs.Sim.AI.CommandOrdersTableItem> orders = CommandFns.OrdersFor(ai, world, me.Corner, groups[i]);
                var kinds = new string[orders.Count];
                for (int k = 0; k < kinds.Length; k++) kinds[k] = orders[k].Kind;
                arms[i] = new ArmReading { Key = groups[i], Standing = CommandFns.StandingOrder(world, me.Corner, groups[i]), Orders = kinds };
            }
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter f = world.Fighters[i];
                if (f.Corner != me.Corner || ReferenceEquals(f, me)) continue;
                bool fit = IntentFns.InFight(f) && f.Panicked != true, there = f.State != "out";
                string arm = _arm[f.Id];
                if (arm == null)
                {
                    if (!there) continue;
                    _arm[f.Id] = arm = CommandFns.GroupOf(f);
                }
                for (int a = 0; a < arms.Length; a++)
                {
                    if (arms[a].Key != "all" && arms[a].Key != arm) continue;
                    arms[a].Start++;
                    if (there && f.Panicked == true && f.Fled != true) arms[a].Broken++;
                    if (!fit) continue;
                    arms[a].Fit++;
                    if (f.Mount == null) arms[a].OnFoot++;
                    arms[a].Fear += f.Fear ?? 0;
                    arms[a].X += f.X[P.Pelvis * 3];
                    arms[a].Z += f.X[P.Pelvis * 3 + 2];
                }
            }
            for (int a = 0; a < arms.Length; a++)
                if (arms[a].Fit > 0) { arms[a].Fear /= arms[a].Fit; arms[a].X /= arms[a].Fit; arms[a].Z /= arms[a].Fit; }
            reading.Arms = arms;
            Command over = CommandFns.OrderOver(world, me.Corner, reading.Group);
            reading.OrderSerial = over != null ? over.Serial : 0;
        }

        // (each part's segments: the upper, and a limb's lower)
        private static string Upper(int part) => part switch { 0 => "head", 1 => "trunk", 2 => "lUpperArm", 3 => "rUpperArm", 4 => "lThigh", _ => "rThigh" };
        private static string Lower(int part) => part switch { 2 => "lForearm", 3 => "rForearm", 4 => "lShank", 5 => "rShank", _ => null };

        /// <summary>The body of <paramref name="man"/>, part by part.</summary>
        public static BodyReading BodyOf(World world, Fighter man)
        {
            Tables t = world.Tables;
            var body = new BodyReading { Blood = Js.Min(1, (man.BloodLost ?? 0) / Wounding.CollapseAt(t)), Concussion = Js.Min(1, man.Concussion / Wounding.ConcussionCapacity(t, man)), Bleeding = Hacs.Sim.Body.Maiming.BleedingFast(t, man) };
            for (int i = 0; i < 6; i++)
            {
                double health = Wounding.PartHealth(t, man, Upper(i));
                if (Lower(i) != null) health = Js.Min(health, Wounding.PartHealth(t, man, Lower(i)));
                if (i >= 4) health = Js.Min(health, 1 - Js.Min(1, (i == 4 ? man.LegDamage.L : man.LegDamage.R) / Wounding.LegCapacity(t)));
                body.Health[i] = health;
                body.Severed[i] = man.SeveredCapsules != null && (man.SeveredCapsules.Contains(Upper(i)) || Lower(i) != null && man.SeveredCapsules.Contains(Lower(i)));
                if (man.Broken == null) continue;
                for (int slot = 0; slot < man.Broken.Slots; slot++)
                    if (man.Broken.TryAt(slot, out string joint) && joint != "neck" && t.JointSegments.TryGetValue(joint, out string[] segments)
                        && (System.Array.IndexOf(segments, Upper(i)) >= 0 || Lower(i) != null && System.Array.IndexOf(segments, Lower(i)) >= 0)) body.Broken[i] = true;
            }
            return body;
        }
    }
}
