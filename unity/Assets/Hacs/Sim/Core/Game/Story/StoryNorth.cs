// src/story/battles/north.js (slice B3-S2), line for line: what the story's three Liaodong battles (06-liaodong, 07-sarhu, 08-hunriver) share. Each
// battle lists its men as it really stood, every man with his place on the field (`at`: world x, z in m; red, the Ming, at -x as createWorld puts
// it) and his part there (`role`), then the hero is stood in the place of a man of his rank and the comrades still living beside him (Place).
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>One man of a north battle's side: `{ inputs, name, at, role, unit, named?, leads?, hero?, comrade? }`.</summary>
    public sealed class NorthMan
    {
        public BodyInputs Inputs;
        /// <summary>`name`: `{ zh, en }`.</summary>
        public JsValue Name;
        public double[] At;
        public string Role;
        /// <summary>`unit`: a squad's number or a unit's name (the source's, a number or a string).</summary>
        public JsValue Unit;
        public bool Named;
        /// <summary>`leads`: the units he commands (an officer's place over several); undefined: his own unit.</summary>
        public List<JsValue> Leads;
        public bool Hero;
        public string Comrade;

        /// <summary>`{ ...man }`.</summary>
        public NorthMan Copy() => (NorthMan)MemberwiseClone();
    }

    /// <summary>northPlace's `{ player, comrades, squad, slot }`.</summary>
    public sealed class NorthPlaced
    {
        public int Player;
        public OrderedMap<string, int> Comrades = new OrderedMap<string, int>(true);
        public List<int> Squad;
        public StorySlot Slot;
    }

    /// <summary>northSides' `{ fighters, names, layouts }`.</summary>
    public sealed class NorthSides
    {
        public List<StoryFighter> Fighters;
        public List<JsValue> Names;
        public double[][] RedLayout;
        public double[][] BlueLayout;
    }

    public sealed class StoryNorth
    {
        private readonly Tables _t;
        private readonly MemoTables _memo = new MemoTables();

        public StoryNorth(Tables t)
        {
            _t = t;
        }

        /// <summary>north.js:15 NORTH.youngest: his age, never under a recruit's.</summary>
        public const double Youngest = 16;

        /// <summary>north.js:22 NORTH.sameUnit: a man stands with his own squad, unless another squad's place is a whole man's width closer (m).</summary>
        public const double SameUnit = 0.8;

        /// <summary>north.js:10 NORTH.kit: the kit by rank (the garrison man's padded coat, a squad leader's brigandine, an officer's elite coat).</summary>
        private static string KitOf(JsValue rank, string otherwise) => StoryJs.Same(rank, "soldier") ? "mingGarrison" : StoryJs.Same(rank, "squadLeader") ? "mingBrigandine" : StoryJs.Same(rank, "officer") ? "mingElite" : otherwise;

        private static double Age(JsValue born, double year) => Js.Max(Youngest, Js.Round(year - StoryJs.ToNumber(born)));

        private static BodyInputs CloneOf(JsValue inputs) => BodyInputsClone.Of(StoryJs.InputsOf(inputs));

        /// <summary>north.js:29 northHeroInputs(life, year): the hero as he goes into this battle: his body, his age in its year, greying, in his rank's kit.</summary>
        public BodyInputs HeroInputs(JsValue life, double year)
        {
            JsValue hero = StoryJs.Get(life, "hero");
            BodyInputs inputs = Bodies.NormaliseInputs(_t, CloneOf(StoryJs.Get(hero, "inputs")));
            if (StoryJs.Truthy(StoryJs.Get(hero, "born")))
            {
                inputs.Age = Age(StoryJs.Get(hero, "born"), year);
                inputs.SetKey("age");
            }
            JsValue name = StoryJs.Opt(StoryJs.Get(hero, "name"), "en");
            if (!name.IsNullish)
            {
                inputs.Name = name.Text;
                inputs.SetKey("name");
            }
            Dress(inputs, hero, StoryJs.Coalesce(StoryJs.Get(life, "kit"), JsValue.Of(KitOf(StoryJs.Get(life, "rank"), "mingGarrison"))).Text);
            return Bodies.NormaliseInputs(_t, inputs);
        }

        /// <summary>north.js:40 northComradeInputs(comrade, year): a comrade as he goes into it: his age then, greying, in his rank's kit.</summary>
        public BodyInputs ComradeInputs(JsValue comrade, double year)
        {
            BodyInputs inputs = Bodies.NormaliseInputs(_t, CloneOf(StoryJs.Get(comrade, "inputs")));
            if (StoryJs.Truthy(StoryJs.Get(comrade, "born")))
            {
                inputs.Age = Age(StoryJs.Get(comrade, "born"), year);
                inputs.SetKey("age");
            }
            JsValue name = StoryJs.Opt(StoryJs.Get(comrade, "name"), "en");
            if (!name.IsNullish)
            {
                inputs.Name = name.Text;
                inputs.SetKey("name");
            }
            Dress(inputs, comrade, KitOf(StoryJs.Get(comrade, "rank"), inputs.Outfit?.Kind ?? "mingGarrison"));
            return Bodies.NormaliseInputs(_t, inputs);
        }

        /// <summary>The tail both inputs functions share: his hair greyed from his natural colour (`natural && inputs.look`), then `outfit = { ...outfit, kind }`.</summary>
        private void Dress(BodyInputs inputs, JsValue man, string kind)
        {
            JsValue natural = StoryJs.Get(man, "natural");
            if (StoryJs.Truthy(natural) && inputs.Look != null)
            {
                if (natural.Kind != JsKind.String) throw new NotSupportedException("StoryNorth: a natural hair colour that is not a string");
                inputs.Look = BodyLook.JsWith(inputs.Look, ("hairColor", Aging.GreyedHair(_t, natural.Text, inputs.Age ?? double.NaN)));
            }
            inputs.Outfit = inputs.Outfit == null ? BodyOutfit.JsLiteral(("kind", kind)) : BodyOutfit.JsWith(inputs.Outfit, ("kind", kind));
            inputs.SetKey("outfit");
        }

        /// <summary>north.js:51 northRole(life): the part of the field his rank stands him in.</summary>
        public static string Role(JsValue life)
        {
            JsValue rank = StoryJs.Get(life, "rank");
            if (StoryJs.Same(rank, "squadLeader")) return "lead";
            if (StoryJs.Same(rank, "officer")) return "officer";
            JsValue place = StoryJs.Get(life, "place");
            return StoryJs.Same(place, "front") || StoryJs.Same(place, "second") || StoryJs.Same(place, "rear") ? place.Text : "front";
        }

        private static double Distance(NorthMan a, double[] at) => JsMath.Hypot(a.At[0] - at[0], a.At[1] - at[1]);

        /// <summary>
        /// north.js:64 northDressed(inputs, place): a man put in a place, in the better of his own kit and what that place was issued; and a place on
        /// horse is a horse with it (the place's breed and harness where his own coat is no rider's).
        /// </summary>
        private BodyInputs Dressed(BodyInputs inputs, NorthMan place)
        {
            BodyOutfit outfit = inputs.Outfit != null
                ? BodyOutfit.JsWith(inputs.Outfit, ("kind", StoryKorea.KitFor(inputs.Outfit.Kind, place.Inputs?.Outfit?.Kind)))
                : BodyOutfit.JsLiteral(("kind", StoryKorea.KitFor(null, place.Inputs?.Outfit?.Kind)));
            if (place.Inputs?.Mounted != true) return Bodies.NormaliseInputs(_t, BodyInputs.JsWith(inputs, ("outfit", outfit)));
            BodyOutfit given = place.Inputs.Outfit;
            bool horse = !string.IsNullOrEmpty(given?.Horse);
            bool rides = HorsesFns.KitRides(_t, _memo, BodyInputs.JsWith(inputs, ("outfit", outfit)));
            var changes = new List<(string, object)>();
            if (!rides)
            {
                changes.Add(("kind", given.Kind));
                changes.Add(("design", given.Design.HasValue ? (object)given.Design.Value : JsValue.Undefined));
            }
            if (horse) changes.Add(("horse", given.Horse));
            BodyOutfit mounted = changes.Count == 0 ? BodyOutfit.JsWith(outfit) : BodyOutfit.JsWith(outfit, changes.ToArray());
            return Bodies.NormaliseInputs(_t, BodyInputs.JsWith(inputs, ("mounted", true), ("outfit", mounted)));
        }

        /// <summary>
        /// north.js:84 northPlace(life, men, near, year, { role, unit }): the hero and his comrades into the Ming's men (`men`, changed in place). His
        /// place: the nearest to `near` of the places of his part (the `role` his post gives), or of any part of one `unit`; a historical man (`named`) is
        /// never displaced. His living comrades, the closest bond first, each in the free place nearest him (his own unit's first).
        /// </summary>
        public NorthPlaced Place(JsValue life, List<NorthMan> men, double[] near, double year, string posted = null, JsValue unit = default)
        {
            bool hasUnit = StoryJs.Truthy(unit);
            string role = posted ?? Role(life);
            bool Free(int index) => !men[index].Named;
            List<int> OfRole(string wanted)
            {
                var found = new List<int>();
                for (int i = 0; i < men.Count; i++) if (Free(i) && men[i].Role == wanted && (!hasUnit || StoryJs.Same(men[i].Unit, unit))) found.Add(i);
                return found;
            }
            var ofUnit = new List<int>();
            if (hasUnit && posted == null) for (int i = 0; i < men.Count; i++) if (Free(i) && StoryJs.Same(men[i].Unit, unit)) ofUnit.Add(i);
            // A battle with no officer's place free (its officers history's own men) stands an officer at the head of a unit.
            List<int> pool = ofUnit.Count > 0 ? ofUnit : null;
            if (pool == null)
            {
                List<int> byRole = OfRole(role);
                if (byRole.Count > 0) pool = byRole;
                else if (role == "officer")
                {
                    List<int> lead = OfRole("lead");
                    if (lead.Count > 0) pool = lead;
                }
            }
            if (pool == null)
            {
                pool = new List<int>();
                for (int i = 0; i < men.Count; i++) if (Free(i)) pool.Add(i);
            }
            int player = pool[0];
            for (int i = 0; i < pool.Count; i++) if (Distance(men[pool[i]], near) < Distance(men[player], near)) player = pool[i];
            NorthMan heroSlot = men[player];
            NorthMan hero = heroSlot.Copy();
            hero.Inputs = Dressed(HeroInputs(life, year), heroSlot);
            hero.Name = StoryName.Clone(StoryJs.Get(StoryJs.Get(life, "hero"), "name"));
            hero.Hero = true;
            men[player] = hero;
            var placed = new NorthPlaced();
            var taken = new HashSet<int> { player };
            var living = new List<JsValue>();
            List<JsValue> all = StoryJs.ListOf(StoryJs.Coalesce(StoryJs.Get(life, "comrades"), StoryJs.Arr())) ?? new List<JsValue>();
            for (int i = 0; i < all.Count; i++) if (StoryJs.Truthy(StoryJs.Get(all[i], "alive"))) living.Add(all[i]);
            Js.StableSort(living, (a, b) => StoryJs.ToNumber(StoryJs.Coalesce(StoryJs.Get(b, "bond"), JsValue.Of(0))) - StoryJs.ToNumber(StoryJs.Coalesce(StoryJs.Get(a, "bond"), JsValue.Of(0))));
            // Nearest first; a man of his own unit before one of another unit up to SameUnit m nearer.
            double Nearness(int index) => Distance(men[index], heroSlot.At) + (StoryJs.Same(men[index].Unit, heroSlot.Unit) ? 0 : SameUnit);
            foreach (JsValue comrade in living)
            {
                var options = new List<int>();
                for (int i = 0; i < men.Count; i++) if (Free(i) && !taken.Contains(i)) options.Add(i);
                if (options.Count == 0) break;
                int index = options[0];
                for (int i = 0; i < options.Count; i++) if (Nearness(options[i]) < Nearness(index)) index = options[i];
                taken.Add(index);
                NorthMan seated = men[index].Copy();
                seated.Inputs = Dressed(ComradeInputs(comrade, year), men[index]);
                seated.Name = StoryName.Clone(StoryJs.Get(comrade, "name"));
                seated.Comrade = StoryJs.ToStr(StoryJs.Get(comrade, "id"));
                men[index] = seated;
                placed.Comrades[seated.Comrade] = index;
            }
            // The men he would command: his own unit's, or those his place leads (`leads`: an officer's place over several units).
            List<JsValue> commands = heroSlot.Leads ?? new List<JsValue> { heroSlot.Unit };
            var squad = new List<int>();
            for (int i = 0; i < men.Count; i++)
            {
                if (i == player || men[i].Named) continue;
                for (int k = 0; k < commands.Count; k++) if (StoryJs.Same(commands[k], men[i].Unit)) { squad.Add(i); break; }
            }
            placed.Player = player;
            placed.Squad = squad;
            placed.Slot = new StorySlot(heroSlot.At[0], heroSlot.At[1]);
            return placed;
        }

        /// <summary>north.js:114 northLayout(corner, men): a side's places as a formation `layout` ([back, across] a man, in cast order, the front at 0).</summary>
        public static double[][] Layout(string corner, List<NorthMan> men)
        {
            double sign = corner == "red" ? -1 : 1;
            var layout = new double[men.Count][];
            for (int i = 0; i < layout.Length; i++) layout[i] = new[] { sign * men[i].At[0], sign * men[i].At[1] };
            return layout;
        }

        /// <summary>north.js:120 northSides(red, blue): the setup's fighters, formation layouts and names from the two sides' men.</summary>
        public static NorthSides Sides(List<NorthMan> red, List<NorthMan> blue)
        {
            var fighters = new List<StoryFighter>();
            var names = new List<JsValue>();
            for (int i = 0; i < red.Count; i++) { fighters.Add(new StoryFighter(red[i].Inputs, "red")); names.Add(red[i].Name); }
            for (int i = 0; i < blue.Count; i++) { fighters.Add(new StoryFighter(blue[i].Inputs, "blue")); names.Add(blue[i].Name); }
            return new NorthSides { Fighters = fighters, Names = names, RedLayout = Layout("red", red), BlueLayout = Layout("blue", blue) };
        }

        /// <summary>north.js:127 northBlock(count, { at, perRow, spacing, rowSpacing, back }): `count` places in a block, `perRow` abreast along z from `at`.</summary>
        public static List<double[]> Block(int count, double[] at, double perRow, double spacing, double rowSpacing, double back = 1)
        {
            var places = new List<double[]>(count);
            for (int index = 0; index < count; index++)
            {
                double row = Math.Floor(index / perRow);
                double inRow = Js.Min(perRow, count - row * perRow);
                places.Add(new[] { at[0] + back * row * rowSpacing, at[1] + ((index % perRow) - (inRow - 1) / 2) * spacing });
            }
            return places;
        }

        // north.js:136 NORTH_HANZI: the cast's names in characters: the Ming surnames and given names, and the Jurchen names as the Chinese record transcribes them.
        private static readonly Dictionary<string, string> Hanzi = new Dictionary<string, string>
        {
            ["Wang"] = "王", ["Li"] = "李", ["Zhang"] = "张", ["Liu"] = "刘", ["Chen"] = "陈", ["Yang"] = "杨", ["Zhao"] = "赵", ["Huang"] = "黄", ["Zhou"] = "周", ["Wu"] = "吴", ["Qi"] = "戚", ["Luo"] = "罗",
            ["Zhu"] = "朱", ["Ma"] = "马", ["Sun"] = "孙", ["Qian"] = "钱", ["Xu"] = "徐", ["Tang"] = "唐", ["Gao"] = "高", ["Shen"] = "沈", ["Yu"] = "余",
            ["Da"] = "大", ["Er"] = "二", ["San"] = "三", ["Si"] = "四", ["Hu"] = "虎", ["Bao"] = "宝", ["Shun"] = "顺", ["Gui"] = "贵", ["Fu"] = "福", ["Ming"] = "明",
            ["Biao"] = "彪", ["Yong"] = "勇", ["Zhen"] = "振", ["Fei"] = "飞", ["Cheng"] = "成", ["Guo"] = "国", ["Kai"] = "凯", ["Lei"] = "雷", ["Meng"] = "猛", ["Tai"] = "泰", ["Wei"] = "威",
            ["Akdun"] = "阿克敦", ["Baturu"] = "巴图鲁", ["Mergen"] = "墨尔根", ["Hūsun"] = "扈逊", ["Erdemu"] = "额尔德穆", ["Fulu"] = "富禄", ["Sure"] = "舒尔", ["Kicebe"] = "奇车伯",
            ["Ilan"] = "伊兰", ["Duin"] = "杜音", ["Tulai"] = "图赖", ["Gaha"] = "噶哈",
        };

        // north.js:147 NORTH_GIVEN: given names written otherwise than the surname of the same sound (Wu: 吴 the surname, 五 "fifth"; Liu: 刘, 六).
        private static readonly Dictionary<string, string> Given = new Dictionary<string, string> { ["Wu"] = "五", ["Liu"] = "六" };

        /// <summary>north.js:150 northName(inputs, zh): a name both ways (`{ zh, en }`) for a man as cast: his English one, and the characters for it (or `zh`, given).</summary>
        public static JsValue Name(BodyInputs inputs, string zh = null)
        {
            string[] parts = (inputs.Name ?? "undefined").Split(' ');
            bool known = true;
            for (int i = 0; i < parts.Length; i++) if (!Hanzi.ContainsKey(parts[i])) { known = false; break; }
            string hanzi = inputs.Name;
            if (known)
            {
                hanzi = "";
                for (int i = 0; i < parts.Length; i++) hanzi += i > 0 && Given.TryGetValue(parts[i], out string given) ? given : Hanzi[parts[i]];
            }
            return StoryName.Of(zh ?? hanzi, inputs.Name);
        }

        /// <summary>north.js:158 northStyles(mix): `[style, count]` pairs as a list of styles, in order.</summary>
        public static List<string> Styles(params (string Style, int Count)[] mix)
        {
            var styles = new List<string>();
            for (int i = 0; i < mix.Length; i++) for (int k = 0; k < mix[i].Count; k++) styles.Add(mix[i].Style);
            return styles;
        }
    }
}
