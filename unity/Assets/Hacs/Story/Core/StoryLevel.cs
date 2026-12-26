// The story module (Hacs.Story): a level's scripting, apart from the simulation. It reads Hacs.Sim through its seams (IStage, StageHooks,
// SnapshotCodec) and is never read by it (StoryArchitectureTests holds this). This file: a level as data. A level is a graph of areas and
// links with what gates them (the tide, an item, a fact), the things to take, the things to do, the endings and the settings the owner may
// change (which world, what a death does, what a rest moves): every one a value of the level's file, none a rule in this code.
// The files: Assets/StreamingAssets/Content/stories/<id>/level.json and words.json (version 1, as the pack's other files).
using Hacs.Sim.Foundation;
using System;
using System.Collections.Generic;
using Hacs.Sim;

namespace Hacs.Story
{
    /// <summary>What a door, a deed or an ending asks of the facts: a tide, items held, facts set, facts not set, or any one of several such.</summary>
    public sealed class StoryNeeds
    {
        public string Tide;
        public readonly List<string> Items = new List<string>();
        public readonly List<string> Flags = new List<string>();
        public readonly List<string> NotFlags = new List<string>();
        public List<StoryNeeds> AnyOf;

        /// <summary>Nothing asked.</summary>
        public bool None => Tide == null && Items.Count == 0 && Flags.Count == 0 && NotFlags.Count == 0 && AnyOf == null;

        /// <summary>Reads `{ tide, item, items, flag, flags, not_flags, any_of }`; a missing or null node asks nothing.</summary>
        public static StoryNeeds Of(DataNode node)
        {
            var needs = new StoryNeeds();
            if (node == null || node.IsNull) return needs;
            foreach (KeyValuePair<string, DataNode> member in node.Members)
            {
                switch (member.Key)
                {
                    case "tide": needs.Tide = member.Value.Text(); break;
                    case "item": needs.Items.Add(member.Value.Text()); break;
                    case "flag": needs.Flags.Add(member.Value.Text()); break;
                    case "items": StoryLevel.Texts(member.Value, needs.Items); break;
                    case "flags": StoryLevel.Texts(member.Value, needs.Flags); break;
                    case "not_flags": StoryLevel.Texts(member.Value, needs.NotFlags); break;
                    case "any_of":
                        needs.AnyOf = new List<StoryNeeds>();
                        for (int i = 0; i < member.Value.Count; i++) needs.AnyOf.Add(Of(member.Value[i]));
                        break;
                    default: throw new FormatException(member.Value.Path + ": a need of no known kind");
                }
            }
            return needs;
        }

        /// <summary>Whether the facts meet this, at the tide given.</summary>
        public bool Met(StoryFacts facts, string tide, bool withItems = true)
        {
            if (Tide != null && Tide != tide) return false;
            for (int i = 0; i < Items.Count; i++) if (!withItems || !facts.Held.Contains(Items[i])) return false;
            for (int i = 0; i < Flags.Count; i++) if (!facts.Flags.Contains(Flags[i])) return false;
            for (int i = 0; i < NotFlags.Count; i++) if (facts.Flags.Contains(NotFlags[i])) return false;
            if (AnyOf == null) return true;
            for (int i = 0; i < AnyOf.Count; i++) if (AnyOf[i].Met(facts, tide, withItems)) return true;
            return false;
        }

        /// <summary>Whether an item is asked anywhere in this (a key: a door of this kind is unlocked by hand).</summary>
        public bool AsksItem()
        {
            if (Items.Count > 0) return true;
            if (AnyOf != null) for (int i = 0; i < AnyOf.Count; i++) if (AnyOf[i].AsksItem()) return true;
            return false;
        }

        internal void Names(List<string> items, List<string> flags, List<string> tides)
        {
            if (Tide != null) tides.Add(Tide);
            items.AddRange(Items);
            flags.AddRange(Flags);
            flags.AddRange(NotFlags);
            if (AnyOf != null) for (int i = 0; i < AnyOf.Count; i++) AnyOf[i].Names(items, flags, tides);
        }
    }

    /// <summary>An area: a room, a court, a stretch of shore. `Lit` is its light (0 black, 1 day), which sight goes by.</summary>
    public sealed class StoryArea
    {
        public string Id;
        public int Index;
        public string Tier;
        public double Height;
        public double Lit;
        public int Men;
        public bool Fire;
        public bool Secret;
    }

    /// <summary>A way between two areas. `OpensFrom`: it opens from that side only, and stays open (`Flag` is set). `OneWay`: from A to B only.</summary>
    public sealed class StoryLink
    {
        public string A;
        public string B;
        public string Kind;
        public readonly List<string> Ways = new List<string>();
        public StoryNeeds Needs;
        /// <summary>The side a shut way opens from (an area of the link), or <see cref="EitherSide"/>; null: it is not shut by a flag.</summary>
        public const string EitherSide = "any";
        public string OpensFrom;
        public string Flag;
        public bool OneWay;
        public bool Hidden;
        public bool Secret;
        /// <summary>What gives a hidden door away (a look's id), and the side it lies on: from there the hand finds the door only once that was looked at. Null: nothing need be found.</summary>
        public string Sign, SignAt;
        /// <summary>
        /// A gate that is the watch's to open (`let_in`): from this side a hand does nothing; whoever stands before it as one of their own (his needs met, passed off by the coat) is let in from
        /// within, for so many seconds after a bell, and it shuts behind him. Null: any hand opens it.
        /// </summary>
        public string LetInAt;
        public double LetInFor;

        /// <summary>"a-b": the link's name in the words (`sign.a-b`, `door.a-b`) and in the marks (`unlocked.a-b`).</summary>
        public string Key => A + "-" + B;

        /// <summary>The other end; null if `area` is neither.</summary>
        public string Other(string area) => area == A ? B : area == B ? A : null;

        /// <summary>Whether anything stands in the way at some time: a need, or a side it opens from.</summary>
        public bool Gated => OpensFrom != null || !Needs.None;
    }

    /// <summary>A thing to take, in one of the areas it may lie in. `Gates`: some door or ending asks for it.</summary>
    public sealed class StoryItem
    {
        public string Id;
        public readonly List<string> At = new List<string>();
        public bool Gates;
        /// <summary>What the player wears once he has it (an outfit and its design); null: it is carried and not worn.</summary>
        public string Wears;
        public int WearsDesign;
        /// <summary>The man of the place who carries it: in a world it is taken from him, wherever he is (StoryStage.OnAMan). Null: it lies at its spots.</summary>
        public string Carrier;
    }

    /// <summary>A deed done in one place, which sets one fact.</summary>
    public sealed class StoryAction
    {
        public string Id;
        public string At;
        public StoryNeeds Needs;
        public string Sets;
        /// <summary>The man of the place it is done to (the hand finds him wherever he stands); null: it is done at its spot.</summary>
        public string Of;
        /// <summary>What does it: the player's hand, or that man's death by any hand (in a world it is never offered then; it comes true when he dies).</summary>
        public string By = Hand;
        public const string Hand = "hand", Death = "death";
        /// <summary>Beside the story: no door and no ending asks for it. It is offered in a world alone; the graph's proof knows nothing of it. And the locked way it opens (a link's key), or null.</summary>
        public bool Aside;
        public string Unlocks;
        /// <summary>The fact it undoes (a freed man killed is not free).</summary>
        public string Clears;
        /// <summary>Done, that man comes along with the player.</summary>
        public bool Follows;
        /// <summary>The line told when it is done; null: none.</summary>
        public string Say;
    }

    /// <summary>Something to look at or to read: its text is the word "look." + id, its name in the list of what was found "look." + id + ".name".</summary>
    public sealed class StoryLook
    {
        public string Id;
        /// <summary>"look" or "read".</summary>
        public string Kind;
        /// <summary>The man of the place it is on; null: it has a spot.</summary>
        public string Of;
        public StoryNeeds Needs;
    }

    /// <summary>A line of an ending's card: told where all it asks is true of the run (its facts, its marks, whether one who only serves was killed, the falls).</summary>
    public sealed class StoryCard
    {
        public string Word;
        public StoryNeeds Needs;
        public readonly List<string> Marks = new List<string>();
        public readonly List<string> NotMarks = new List<string>();
        public bool? Served;
        /// <summary>Whether a man of the garrison fell by the player's own hand; null: not asked.</summary>
        public bool? Killed;
        public bool Fell;

        public bool Told(StoryFacts facts, string tide)
        {
            if (!Needs.Met(facts, tide) || (Fell && facts.Deaths == 0)) return false;
            for (int i = 0; i < Marks.Count; i++) if (!facts.Marks.Contains(Marks[i])) return false;
            for (int i = 0; i < NotMarks.Count; i++) if (facts.Marks.Contains(NotMarks[i])) return false;
            if (Killed != null)
            {
                bool killed = false;
                foreach (string mark in facts.Marks) killed |= mark.StartsWith("killed.", StringComparison.Ordinal);
                if (killed != Killed.Value) return false;
            }
            if (Served == null) return true;
            bool harmed = false;
            foreach (string mark in facts.Marks) harmed |= mark.StartsWith("serves.", StringComparison.Ordinal);
            return harmed == Served.Value;
        }
    }

    /// <summary>An ending: read from the facts where the story is left (`At`), unless a fuller one's facts hold.</summary>
    public sealed class StoryEnding
    {
        public string Id;
        public readonly List<string> At = new List<string>();
        public StoryNeeds Needs;
        public StoryNeeds Unless;
        /// <summary>What its card says, in order; each line only where it is true.</summary>
        public readonly List<StoryCard> Card = new List<StoryCard>();
    }

    /// <summary>Something told or set on the way into an area, once or each time.</summary>
    public sealed class StoryTrigger
    {
        public string Id;
        public string Enter;
        public StoryNeeds Needs;
        public bool Once;
        public readonly List<string> Sets = new List<string>();
        public string Say;
    }

    /// <summary>The owner's answers and the level's tuning, each a value of the file.</summary>
    public sealed class StorySettings
    {
        /// <summary>"invented" (the game's own world on the real rock) or "history".</summary>
        public string World = "invented";
        /// <summary>The endings that are not failures.</summary>
        public readonly List<string> EndingsRight = new List<string>();
        /// <summary>Whether every man killed stays killed. False: the watch is relieved at a rest and after a death, and only `StayDead` and those who only serve stay dead.</summary>
        public bool DeadStayDead = true;
        /// <summary>The named men who stay dead whatever the watch does.</summary>
        public readonly List<string> StayDead = new List<string>();
        /// <summary>The facts a rest undoes (the gate is shut again behind the relief).</summary>
        public readonly List<string> RestResets = new List<string>();
        /// <summary>Whether the story is left by the player's own act at a leaving place (true), or ends as he comes where it can (false).</summary>
        public bool LeaveAsks;
        /// <summary>Whether a rest tells the tide it has turned to (the words "tide.&lt;name&gt;").</summary>
        public bool TideSays;
        /// <summary>A rest tells the bell's strokes ("bell.7"); a thing taken tells what it is for ("item.x.why").</summary>
        public bool BellSays, ItemsSay;
        /// <summary>Whether doors with a key lock again at a rest. A door opened from its own side stays open.</summary>
        public bool RestRelocks;
        /// <summary>"last_fire" or "start".</summary>
        public string DeathReturnsTo = "last_fire";
        /// <summary>What a rest at a fire moves on: "bell", "tide".</summary>
        public readonly List<string> RestMoves = new List<string>();
        public string Start;
        /// <summary>The line said as the story begins (a key of the words); null for none.</summary>
        public string StartSay;
        /// <summary>What is said after it as the night begins, one line after the other ("start_then").</summary>
        public readonly List<string> StartThen = new List<string>();
        /// <summary>The player's body: a preset of the cast (Content LevelPresets).</summary>
        public string Player = "forger";
        /// <summary>The people it can be played as, where there is a choice (the first where nobody has chosen); none: `Player`.</summary>
        public readonly List<StoryPerson> Players = new List<StoryPerson>();
        /// <summary>The player's own clothes over that body's (an outfit's kind and design); null: the preset's.</summary>
        public string PlayerOutfit, PlayerName;
        /// <summary>His own age and looks over the preset's (skinColor, hairColor, facialHair, eyeColor...); null: the preset's.</summary>
        public double? PlayerAge;
        public readonly List<KeyValuePair<string, string>> PlayerLook = new List<KeyValuePair<string, string>>();
        public int PlayerDesign;
        /// <summary>The place the viewer dresses round the story's own ground (its key); null for the story's id.</summary>
        public string Place;
        public string StartTide;
        /// <summary>It rains this night (the world's rule Rules.Rain: wet powder by the simulation's own chances, the place's weather on the screen).</summary>
        public bool Rain;
        public int Bells = 8;
        public int StartBell;
        public int RestBells = 1;
        public int TideEvery = 1;
        public int MenMost = 12;
        /// <summary>The one context action: the first of these kinds there is to do ("act", "take", "open", "rest", "wait").</summary>
        public readonly List<string> Context = new List<string>();
    }

    /// <summary>A level, read from its file and checked.</summary>
    public sealed class StoryLevel
    {
        public string Id;
        /// <summary>The story's title as a recording names it (the screen's is its words').</summary>
        public string Title;
        public readonly StorySettings Settings = new StorySettings();
        public readonly List<string> Tides = new List<string>();
        public readonly List<StoryArea> Areas = new List<StoryArea>();
        public readonly List<StoryLink> Links = new List<StoryLink>();
        public readonly List<StoryItem> Items = new List<StoryItem>();
        public readonly List<string> Flags = new List<string>();
        public readonly List<StoryAction> Actions = new List<StoryAction>();
        public readonly List<StoryEnding> Ends = new List<StoryEnding>();
        public readonly List<StoryLook> Looks = new List<StoryLook>();
        public readonly List<StoryTrigger> Triggers = new List<StoryTrigger>();
        public readonly OrderedMap<string, List<string>> Ways = new OrderedMap<string, List<string>>();
        public readonly OrderedMap<string, List<string>> Loops = new OrderedMap<string, List<string>>();
        /// <summary>The level's own tuning of the minds and their rules (StoryMinds reads it); null where the file has none.</summary>
        public DataNode Minds;

        private readonly Dictionary<string, StoryArea> _areas = new Dictionary<string, StoryArea>();
        private readonly Dictionary<string, List<StoryLink>> _from = new Dictionary<string, List<StoryLink>>();
        private readonly Dictionary<string, int> _bit = new Dictionary<string, int>();

        /// <summary>The area of that id; throws for none.</summary>
        public StoryArea Area(string id) => _areas.TryGetValue(id, out StoryArea area) ? area : throw new KeyNotFoundException("story " + Id + " has no area " + id);

        public bool HasArea(string id) => id != null && _areas.ContainsKey(id);

        /// <summary>The links with an end at that area (both ways listed; a one-way link only at its A).</summary>
        public IReadOnlyList<StoryLink> LinksAt(string area) => _from.TryGetValue(area, out List<StoryLink> links) ? links : (IReadOnlyList<StoryLink>)Array.Empty<StoryLink>();

        /// <summary>The link between two areas; null for none.</summary>
        public StoryLink Link(string a, string b)
        {
            IReadOnlyList<StoryLink> links = LinksAt(a);
            for (int i = 0; i < links.Count; i++) if (links[i].Other(a) == b) return links[i];
            return null;
        }

        /// <summary>The story of that id in the content pack: stories/&lt;id&gt;/level.json.</summary>
        public static StoryLevel Load(DataFolder content, string id)
        {
            // (the level's points are turned as they are read, as the place's are: the story's plan first)
            StoryPlace.Plan(content, id);
            return Of(content.Parse("stories/" + id + "/level.json"));
        }

        /// <summary>A level from its file's root node. Throws FormatException naming every fault (Check).</summary>
        public static StoryLevel Of(DataNode root)
        {
            if (root["kind"].Text() != "story-level") throw new FormatException(root.Path + ": kind is " + root["kind"].Text() + ", expected story-level");
            var level = new StoryLevel { Id = root["id"].Text(), Title = root.Has("title") ? root["title"].Text() : null };
            DataNode s = root["settings"];
            StorySettings set = level.Settings;
            if (s.Has("world")) set.World = s["world"].Text();
            if (s.Has("endings_right")) Texts(s["endings_right"], set.EndingsRight);
            if (s.Has("dead_stay_dead")) set.DeadStayDead = s["dead_stay_dead"].Bool();
            if (s.Has("stay_dead")) Texts(s["stay_dead"], set.StayDead);
            if (s.Has("rest_resets")) Texts(s["rest_resets"], set.RestResets);
            if (s.Has("leave_asks")) set.LeaveAsks = s["leave_asks"].Bool();
            if (s.Has("tide_says")) set.TideSays = s["tide_says"].Bool();
            if (s.Has("bell_says")) set.BellSays = s["bell_says"].Bool();
            if (s.Has("items_say")) set.ItemsSay = s["items_say"].Bool();
            if (s.Has("rest_relocks")) set.RestRelocks = s["rest_relocks"].Bool();
            if (s.Has("death_returns_to")) set.DeathReturnsTo = s["death_returns_to"].Text();
            if (s.Has("rest_moves")) Texts(s["rest_moves"], set.RestMoves); else { set.RestMoves.Add("bell"); set.RestMoves.Add("tide"); }
            set.Start = s["start"].Text();
            set.StartTide = s["start_tide"].Text();
            if (s.Has("start_say")) set.StartSay = s["start_say"].Text();
            if (s.Has("start_then")) for (int i = 0; i < s["start_then"].Count; i++) set.StartThen.Add(s["start_then"][i].Text());
            if (s.Has("player")) set.Player = s["player"].Text();
            if (s.Has("players")) for (int i = 0; i < s["players"].Count; i++) set.Players.Add(StoryPerson.Of(s["players"][i]));
            if (set.Players.Count > 0) set.Player = set.Players[0].Preset;
            if (s.Has("player_name")) set.PlayerName = s["player_name"].Text();
            if (s.Has("player_age")) set.PlayerAge = s["player_age"].Number();
            if (s.Has("player_look")) foreach (KeyValuePair<string, DataNode> look in s["player_look"].Members) set.PlayerLook.Add(new KeyValuePair<string, string>(look.Key, look.Value.Text()));
            if (s.Has("player_outfit")) { set.PlayerOutfit = s["player_outfit"][0].Text(); set.PlayerDesign = (int)s["player_outfit"][1].Number(); }
            if (s.Has("rain")) set.Rain = s["rain"].Bool();
            if (s.Has("place")) set.Place = s["place"].Text();
            if (s.Has("bells")) set.Bells = s["bells"].Int();
            if (s.Has("start_bell")) set.StartBell = s["start_bell"].Int();
            if (s.Has("rest_bells")) set.RestBells = s["rest_bells"].Int();
            if (s.Has("tide_every")) set.TideEvery = s["tide_every"].Int();
            if (s.Has("men_most")) set.MenMost = s["men_most"].Int();
            if (s.Has("context")) Texts(s["context"], set.Context); else set.Context.AddRange(new[] { "act", "take", "open", "rest", "wait" });
            Texts(root["tides"], level.Tides);
            for (int i = 0; i < root["areas"].Count; i++)
            {
                DataNode a = root["areas"][i];
                var area = new StoryArea { Id = a["id"].Text(), Index = i, Tier = a.Has("tier") ? a["tier"].Text() : null, Height = !a.Has("h") ? 0 : a["h"].IsArray ? a["h"][0].Number() : a["h"].Number(), Lit = a.Has("lit") ? a["lit"].Number() : 0.5, Men = a.Has("men") ? a["men"].Int() : 0, Fire = a.Has("fire") && a["fire"].Bool(), Secret = a.Has("secret") && a["secret"].Bool() };
                level.Areas.Add(area);
            }
            for (int i = 0; i < root["links"].Count; i++)
            {
                DataNode l = root["links"][i];
                var link = new StoryLink { A = l["a"].Text(), B = l["b"].Text(), Kind = l.Has("kind") ? l["kind"].Text() : "path", Needs = StoryNeeds.Of(l.Has("needs") ? l["needs"] : null), OpensFrom = l.Has("opens_from") ? l["opens_from"].Text() : null, Flag = l.Has("flag") ? l["flag"].Text() : null, OneWay = l.Has("oneway") && l["oneway"].Bool(), Hidden = l.Has("hidden") && l["hidden"].Bool(), Secret = l.Has("secret") && l["secret"].Bool() };
                if (l.Has("sign")) { link.Sign = l["sign"]["look"].Text(); link.SignAt = l["sign"]["at"].Text(); }
                if (l.Has("let_in")) { link.LetInAt = l["let_in"]["at"].Text(); link.LetInFor = l["let_in"]["for"].Number(); }
                if (l.Has("ways")) Texts(l["ways"], link.Ways); else link.Ways.Add("core");
                level.Links.Add(link);
            }
            if (root.Has("items"))
                for (int i = 0; i < root["items"].Count; i++)
                {
                    DataNode it = root["items"][i];
                    var item = new StoryItem { Id = it["id"].Text(), Gates = !it.Has("gates") || it["gates"].Bool(), Carrier = it.Has("carrier") ? it["carrier"].Text() : null };
                    if (it.Has("wears")) { item.Wears = it["wears"][0].Text(); item.WearsDesign = (int)it["wears"][1].Number(); }
                    Texts(it["at"], item.At);
                    level.Items.Add(item);
                }
            if (root.Has("flags")) Texts(root["flags"], level.Flags);
            if (root.Has("actions"))
                for (int i = 0; i < root["actions"].Count; i++)
                {
                    DataNode ac = root["actions"][i];
                    level.Actions.Add(new StoryAction { Id = ac["id"].Text(), At = ac["at"].Text(), Needs = StoryNeeds.Of(ac.Has("needs") ? ac["needs"] : null), Sets = ac["sets"].Text(), Of = ac.Has("of") ? ac["of"].Text() : null, By = ac.Has("by") ? ac["by"].Text() : StoryAction.Hand,
                        Clears = ac.Has("clears") ? ac["clears"].Text() : null, Follows = ac.Has("follows") && ac["follows"].Bool(), Say = ac.Has("say") ? ac["say"].Text() : null, Aside = ac.Has("aside") && ac["aside"].Bool(), Unlocks = ac.Has("unlocks") ? ac["unlocks"].Text() : null });
                }
            if (root.Has("ends"))
                for (int i = 0; i < root["ends"].Count; i++)
                {
                    DataNode e = root["ends"][i];
                    var end = new StoryEnding { Id = e["id"].Text(), Needs = StoryNeeds.Of(e.Has("needs") ? e["needs"] : null), Unless = e.Has("unless") ? StoryNeeds.Of(e["unless"]) : null };
                    Texts(e["at"], end.At);
                    if (e.Has("card"))
                        for (int k = 0; k < e["card"].Count; k++)
                        {
                            DataNode c = e["card"][k];
                            var line = new StoryCard { Word = c["say"].Text(), Needs = StoryNeeds.Of(c.Has("needs") ? c["needs"] : null), Served = c.Has("served") ? c["served"].Bool() : (bool?)null, Killed = c.Has("killed") ? c["killed"].Bool() : (bool?)null, Fell = c.Has("fell") && c["fell"].Bool() };
                            if (c.Has("marks")) Texts(c["marks"], line.Marks);
                            if (c.Has("not_marks")) Texts(c["not_marks"], line.NotMarks);
                            end.Card.Add(line);
                        }
                    level.Ends.Add(end);
                }
            if (root.Has("looks"))
                for (int i = 0; i < root["looks"].Count; i++)
                {
                    DataNode l = root["looks"][i];
                    level.Looks.Add(new StoryLook { Id = l["id"].Text(), Kind = l["kind"].Text(), Of = l.Has("of") ? l["of"].Text() : null, Needs = StoryNeeds.Of(l.Has("needs") ? l["needs"] : null) });
                }
            if (root.Has("triggers"))
                for (int i = 0; i < root["triggers"].Count; i++)
                {
                    DataNode t = root["triggers"][i];
                    var trigger = new StoryTrigger { Id = t["id"].Text(), Enter = t["enter"].Text(), Needs = StoryNeeds.Of(t.Has("needs") ? t["needs"] : null), Once = !t.Has("once") || t["once"].Bool(), Say = t.Has("say") ? t["say"].Text() : null };
                    if (t.Has("sets")) Texts(t["sets"], trigger.Sets);
                    level.Triggers.Add(trigger);
                }
            if (root.Has("ways"))
                foreach (KeyValuePair<string, DataNode> way in root["ways"].Members)
                {
                    var route = new List<string>();
                    Texts(way.Value["route"], route);
                    level.Ways[way.Key] = route;
                }
            if (root.Has("loops"))
                for (int i = 0; i < root["loops"].Count; i++)
                {
                    var through = new List<string>();
                    Texts(root["loops"][i]["through"], through);
                    level.Loops[root["loops"][i]["id"].Text()] = through;
                }
            if (root.Has("minds")) level.Minds = root["minds"];
            level.Index();
            List<string> faults = level.Check();
            if (faults.Count > 0) throw new FormatException("story " + level.Id + ": " + string.Join("; ", faults));
            return level;
        }

        internal static void Texts(DataNode list, List<string> into)
        {
            for (int i = 0; i < list.Count; i++) into.Add(list[i].Text());
        }

        private void Index()
        {
            for (int i = 0; i < Areas.Count; i++) _areas[Areas[i].Id] = Areas[i];
            for (int i = 0; i < Links.Count; i++)
            {
                StoryLink link = Links[i];
                Add(link.A, link);
                if (!link.OneWay) Add(link.B, link);
            }
            for (int i = 0; i < Items.Count; i++) if (Items[i].Gates) _bit[Items[i].Id] = _bit.Count;
            for (int i = 0; i < Flags.Count; i++) _bit[Flags[i]] = _bit.Count;
        }

        private void Add(string area, StoryLink link)
        {
            if (!_from.TryGetValue(area, out List<StoryLink> links)) _from[area] = links = new List<StoryLink>();
            links.Add(link);
        }

        /// <summary>The faults of the data, each a sentence; empty when it is sound.</summary>
        public List<string> Check()
        {
            var faults = new List<string>();
            var items = new List<string>();
            var flags = new List<string>();
            var tides = new List<string>();
            var itemIds = new HashSet<string>();
            if (Areas.Count != _areas.Count) faults.Add("two areas share an id");
            if (!HasArea(Settings.Start)) faults.Add("the start " + Settings.Start + " is no area");
            if (!Tides.Contains(Settings.StartTide)) faults.Add("the start tide " + Settings.StartTide + " is no tide");
            if (Settings.Bells < 1 || Settings.TideEvery < 1 || Settings.RestBells < 0) faults.Add("bells, tide_every and rest_bells must be counts");
            if (Settings.DeathReturnsTo != "last_fire" && Settings.DeathReturnsTo != "start") faults.Add("death_returns_to is " + Settings.DeathReturnsTo);
            if (_bit.Count > 62) faults.Add("more than 62 gating items and facts");
            for (int i = 0; i < Items.Count; i++)
            {
                if (!itemIds.Add(Items[i].Id)) faults.Add("two items are " + Items[i].Id);
                for (int k = 0; k < Items[i].At.Count; k++) if (!HasArea(Items[i].At[k])) faults.Add("item " + Items[i].Id + " lies in " + Items[i].At[k] + ", no area");
            }
            for (int i = 0; i < Links.Count; i++)
            {
                StoryLink link = Links[i];
                if (!HasArea(link.A) || !HasArea(link.B)) faults.Add("link " + link.Key + " joins no two areas");
                if (link.OpensFrom != null && ((link.OpensFrom != StoryLink.EitherSide && link.Other(link.OpensFrom) == null) || link.Flag == null)) faults.Add("link " + link.Key + " opens from " + link.OpensFrom + " and needs a flag");
                if (link.Flag != null) flags.Add(link.Flag);
                link.Needs.Names(items, flags, tides);
            }
            for (int i = 0; i < Actions.Count; i++)
            {
                if (!HasArea(Actions[i].At)) faults.Add("action " + Actions[i].Id + " is at " + Actions[i].At + ", no area");
                if (!Actions[i].Aside) flags.Add(Actions[i].Sets);
                if (Actions[i].Unlocks != null && !Links.Exists(l => l.Key == Actions[i].Unlocks)) faults.Add("action " + Actions[i].Id + " unlocks " + Actions[i].Unlocks + ", no way");
                Actions[i].Needs.Names(items, flags, tides);
            }
            for (int i = 0; i < Ends.Count; i++)
            {
                for (int k = 0; k < Ends[i].At.Count; k++) if (!HasArea(Ends[i].At[k])) faults.Add("ending " + Ends[i].Id + " is at " + Ends[i].At[k] + ", no area");
                Ends[i].Needs.Names(items, flags, tides);
                Ends[i].Unless?.Names(items, flags, tides);
            }
            for (int i = 0; i < Triggers.Count; i++)
            {
                if (!HasArea(Triggers[i].Enter)) faults.Add("trigger " + Triggers[i].Id + " is at " + Triggers[i].Enter + ", no area");
                flags.AddRange(Triggers[i].Sets);
                Triggers[i].Needs.Names(items, flags, tides);
            }
            for (int i = 0; i < items.Count; i++)
            {
                if (!itemIds.Contains(items[i])) faults.Add("the item " + items[i] + " is asked for and is not there");
                else if (!_bit.ContainsKey(items[i])) faults.Add("the item " + items[i] + " gates something and is marked gates: false");
            }
            for (int i = 0; i < flags.Count; i++) if (!Flags.Contains(flags[i])) faults.Add("the fact " + flags[i] + " is used and not listed in flags");
            flags.Clear();
            flags.AddRange(Settings.RestResets);
            for (int i = 0; i < flags.Count; i++) if (!Flags.Contains(flags[i])) faults.Add("rest_resets names " + flags[i] + ", no fact");
            for (int i = 0; i < Links.Count; i++) if (Links[i].Flag != null && Settings.RestResets.Contains(Links[i].Flag)) faults.Add("the shortcut " + Links[i].Key + " would be shut again by a rest");
            for (int i = 0; i < tides.Count; i++) if (!Tides.Contains(tides[i])) faults.Add("the tide " + tides[i] + " is asked for and is no tide");
            for (int i = 0; i < Settings.EndingsRight.Count; i++) if (Ends.FindIndex(e => e.Id == Settings.EndingsRight[i]) < 0) faults.Add("endings_right names " + Settings.EndingsRight[i] + ", no ending");
            return faults;
        }

        /// <summary>
        /// The facts that decide what can be done next, as one number: the area, the tide, the gating items held and the listed facts set.
        /// Two states of one key have the same doors open; what else differs (the bell's count, what was told, who is dead) gates nothing.
        /// </summary>
        public long KeyOf(StoryFacts facts)
        {
            long mask = 0;
            foreach (string held in facts.Held) if (_bit.TryGetValue(held, out int bit)) mask |= 1L << bit;
            foreach (string flag in facts.Flags) if (_bit.TryGetValue(flag, out int bit)) mask |= 1L << bit;
            return ((long)Area(facts.Area).Index * Tides.Count + StoryClock.TideIndex(this, facts)) << _bit.Count | mask;
        }
    }
}
