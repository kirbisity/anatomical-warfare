using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>
    /// The words of the live game's battle HUD and tutorial card, English and Chinese. The live scene has no menu router (so no <see cref="Strings"/>): the
    /// language is the stored one (<see cref="LangChoice"/>), and these are looked up by it. The menu's own screens keep theirs in the shared ui-strings and
    /// SetupWords; this table is the same shape, kept pure (no Unity) so the dotnet suite checks that every word has both languages.
    /// </summary>
    public static class HudWords
    {
        private static readonly Dictionary<string, (string En, string Zh)> Table = new Dictionary<string, (string, string)>
        {
            // the battle HUD: strength bar, orders, summary
            ["yourSide"] = ("Your side", "我方"),
            ["enemy"] = ("Enemy", "敌方"),
            ["group"] = ("Group", "编组"),
            ["all"] = ("all", "全部"),
            // the parts the player can aim at (FightParts.All in the sim: head, body, legs; the key is "part." and the part's key)
            ["part.head"] = ("Head", "头部"),
            ["part.body"] = ("Body", "躯干"),
            ["part.legs"] = ("Legs", "腿部"),
            // the fight's controls by name (FightAction in the sim; the key is "action." and the action's name), for the touch buttons
            ["action.Jab"] = ("Jab", "刺拳"),
            ["action.Cross"] = ("Cross", "直拳"),
            ["action.Hook"] = ("Hook", "勾拳"),
            ["action.Uppercut"] = ("Uppercut", "上勾拳"),
            ["action.Roundhouse"] = ("Roundhouse", "鞭腿"),
            ["action.LowKick"] = ("Low kick", "低扫腿"),
            ["action.Teep"] = ("Push kick", "正蹬"),
            ["action.Knee"] = ("Knee", "膝撞"),
            ["action.Elbow"] = ("Elbow", "肘击"),
            ["action.UpElbow"] = ("Rising elbow", "上挑肘"),
            ["action.RearHook"] = ("Rear hook", "后手勾拳"),
            ["action.Rush"] = ("Rush", "冲撞"),
            ["action.Roll"] = ("Roll", "翻滚"),
            ["action.LeanBack"] = ("Lean back", "后仰"),
            ["action.Check"] = ("Check", "格挡腿"),
            ["action.Guard"] = ("Guard", "防守"),
            ["action.Run"] = ("Run", "奔跑"),
            ["action.LockOn"] = ("Lock on", "锁定"),
            ["action.StepOut"] = ("Step out", "侧闪"),
            ["action.Jump"] = ("Jump", "跳跃"),
            ["action.Crawl"] = ("Crawl", "匍匐"),
            ["action.ContextAction"] = ("Use", "使用"),
            ["action.WeaponArt"] = ("Weapon art", "兵器技"),
            ["action.SwapSidearm"] = ("Swap weapon", "换兵器"),
            ["action.MountAction"] = ("Mount", "上下马"),
            ["action.WalkMode"] = ("Walk", "步行"),
            ["order.rally"] =("To me", "向我集结"),
            ["order.advance"] = ("Advance", "前进"),
            ["order.fallback"] = ("Fall back", "后撤"),
            ["order.charge"] = ("Charge", "冲锋"),
            ["order.hold"] = ("Hold", "坚守"),
            ["order.free"] = ("Free", "自由行动"),
            ["order.line"] = ("Line", "横队"),
            ["order.wedge"] = ("Wedge", "楔形阵"),
            ["order.square"] = ("Square", "方阵"),
            ["order.crescent"] = ("Crescent", "月牙阵"),
            ["holdFire"] = ("Hold fire", "停火"),
            ["fireAtWill"] = ("Fire at will", "自由开火"),
            ["lastCharge"] = ("Last charge", "最后冲锋"),
            ["draw"] = ("Draw", "平局"),
            ["victory"] = ("Victory", "胜利"),
            ["defeat"] = ("Defeat", "失败"),
            ["neitherWon"] = ("Neither side won", "双方未分胜负"),
            ["red"] = ("Red", "红方"),
            ["blue"] = ("Blue", "蓝方"),
            // (a watched battle's summary: the winning side by its colour, as "Red wins"; no side is the watcher's own)
            ["wins"] = ("wins", "胜"),
            ["holdsField"] = ("holds the field", "占据战场"),
            ["men"] = ("Men", "兵力"),
            ["standing"] = ("Still standing", "仍在战斗"),
            ["killed"] = ("Killed", "阵亡"),
            ["fled"] = ("Fled the field", "逃离战场"),
            ["wounded"] = ("Wounded or taken", "负伤或被俘"),
            ["again"] = ("Again", "再来一局"),
            ["menu"] = ("Menu", "菜单"),
            ["fear"] = ("fear", "恐惧"),
            ["adrenaline"] = ("adrenaline", "肾上腺素"),
            ["sandboxSetup"] = ("Setup", "设置"),
            // the played duel's key legend (LiveHud.FillKeys), the rows the HUD adds to the page's key map
            ["keys.armed"] = ("With a weapon: thrust, cut from above, cut from the right, cut from the left", "持兵器时：刺击、上劈、右斩、左斩"),
            ["keys.clickCap"] = ("Click", "点击"),
            ["keys.click"] = ("Strike where you click on him (a drag or the right button turns the view)", "点击对手身上的部位即向该处出击（拖动或按右键转动视角）"),
            // the live HUD's own words (src/i18n/ui-fight.js fight.*, page.*, bar.*)
            ["pause"] = ("Pause", "暂停"),
            ["resume"] = ("Resume", "继续"),
            ["paused"] = ("PAUSED", "已暂停"),
            ["you"] = ("You", "我方"),
            ["keys"] = ("Keys (F1)", "按键 (F1)"),
            ["watch"] = ("Watch", "观战"),
            ["playRed"] = ("Play red", "操作红方"),
            ["playBlue"] = ("Play blue", "操作蓝方"),
            ["hand"] = ("hand", "手速"),
            ["kd.killed"] = ("KILLED", "阵亡"),
            ["kd.out"] = ("OUT", "出局"),
            ["kd.down"] = ("DOWN", "倒地"),
            ["kd.panic"] = ("PANIC", "溃逃"),
            ["kd.dazed"] = ("DAZED", "眩晕"),
            ["kd.reeling"] = ("REELING", "踉跄"),
            ["kd.count"] = ("KD {n}", "倒地 {n}"),
            // the duel's end and its buttons (ui-fight.js fight.*, ui-menu.js menu.versus.rematch)
            ["rematch"] = ("Rematch", "再战一场"),
            ["restart"] = ("Restart", "重来"),
            ["loadingDuel"] = ("Loading the duel", "载入对决中"),
            ["redTeam"] = ("Red team", "红队"),
            ["blueTeam"] = ("Blue team", "蓝队"),
            ["end.severed"] = ("Cut down", "斩杀"),
            ["end.killed"] = ("Killed", "击杀"),
            ["end.bledOut"] = ("Bled out", "流血而亡"),
            ["end.drowned"] = ("Lost to the sea", "葬身大海"),
            ["end.knockout"] = ("KO", "击倒"),
            ["end.stopped"] = ("Stopped", "无力再战"),
            ["end.pinned"] = ("Held down", "被死死压住"),
            // the touch controls as the web words them (src/i18n/ui-fight.js touch.*, fightui.*: mac/phone-controls)
            ["touch.guard"] = ("Guard", "防御"),
            ["touch.deflect"] = ("Deflect", "弹反"),
            ["touch.lock"] = ("Lock", "锁定"),
            ["touch.locked"] = ("Locked", "已锁定"),
            ["touch.jump"] = ("Jump", "跳跃"),
            ["touch.stepOut"] = ("Step out", "闪身"),
            ["touch.crawl"] = ("Crawl", "爬行"),
            ["touch.stand"] = ("Stand", "起身"),
            ["touch.action"] = ("Action", "动作"),
            ["touch.art"] = ("Art", "绝技"),
            ["touch.winded"] = ("winded", "气喘"),
            ["touch.sidearm"] = ("Sidearm", "副武器"),
            ["touch.horse"] = ("Horse", "马"),
            ["touch.lookTouch"] = ("Drag anywhere · look", "随处拖动 · 看四周"),
            ["touch.moveTouch"] = ("Move", "移动"),
            ["touch.tag.down"] = ("DOWN", "倒地"),
            ["touch.tag.dazed"] = ("DAZED", "眩晕"),
            ["touch.tag.reeling"] = ("REELING", "踉跄"),
            ["touch.tag.bleeding"] = ("BLEEDING", "流血"),
            ["fightui.group.straight"] = ("Straight", "直击"),
            ["fightui.group.side"] = ("Swing", "横扫"),
            ["fightui.group.down"] = ("From above", "劈砸"),
            ["fightui.group.rising"] = ("Rising", "上撩"),
            ["fightui.group.low"] = ("Low", "下盘"),
            ["fightui.group.push"] = ("Push", "推"),
            ["fightui.outcome.hit"] = ("Hit", "命中"),
            ["fightui.outcome.glance"] = ("Glanced", "擦过"),
            ["fightui.outcome.blocked"] = ("Blocked", "被挡"),
            ["fightui.outcome.parried"] = ("Parried", "被格开"),
            ["fightui.outcome.miss"] = ("Missed", "落空"),
            // the rest of the web's fight HUD (src/i18n/ui-fight.js: fight.conclude, page.retry, fight.autoCamera and its kin, bar.general, page.nausea, page.chill)
            ["conclude"] = ("Conclude battle", "结束战斗"),
            ["concludeTitle"] = ("A side is beaten: end the battle now. Left alone, it runs on a while in case they rally", "一方已败：现在结束战斗。不结束的话，战斗还会继续一会儿，看败方能否重整"),
            ["retry"] = ("\u21BB Retry", "\u21BB 重试"),
            ["camera.auto"] = ("Auto camera", "自动镜头"),
            ["camera.zoomed"] = ("Zoomed in", "已拉近"),
            ["camera.following"] = ("Following {name}", "跟随 {name}"),
            ["camera.frameAll"] = ("Frame all", "全景"),
            ["general"] = ("General", "主将"),
            ["nausea"] = ("Nausea", "恶心"),
            ["chill"] = ("Cold", "寒冷"),
            // the fight log's lines (main.js logEvent, a plain reading of the events the viewer gets: {a} and {b} are the men, {x} what the event says)
            ["log.landed"] = ("{a} hits {b}{x}", "{a} 击中 {b}{x}"),
            ["log.blocked"] = ("{a} \u2192 {b} blocked", "{a} \u2192 {b} 被挡住"),
            ["log.parry"] = ("{a}'s blow is parried", "{a} 的攻击被架开"),
            ["log.deflect"] = ("{a}'s blow is deflected", "{a} 的攻击被弹反"),
            ["log.killed"] = ("{a} kills{x}", "{a} 击杀{x}"),
            ["log.staggered"] = ("{a} staggers", "{a} 踉跄"),
            ["log.severed"] = ("{a} loses a limb", "{a} 肢体被斩断"),
            ["log.unhorsed"] = ("{a} is unhorsed", "{a} 落马"),
            ["log.disarmed"] = ("{a} is disarmed", "{a} 被缴械"),
            ["log.broke"] = ("{a}'s gear breaks", "{a} 的装备损毁"),
            // the tutorial card
            ["skip"] = ("Skip", "跳过"),
            ["next"] = ("Next", "下一步"),
            ["step"] = ("Step", "步骤"),
            ["doneTitle"] = ("Training complete", "训练完成"),
            ["backToMenu"] = ("Back to menu", "回到菜单"),
            ["gotIt"] = ("Got it", "知道了"),
            ["tryAgain"] = ("Try again", "再试一次"),
            ["skipAll"] = ("Skip tutorial ›", "跳过教学 ›"),
            ["tutAgain"] = ("Again", "再来一遍"),
            ["nextBattle"] = ("Next: the battle ›", "下一步：战阵 ›"),
            ["yardDone"] = ("You have done the yard. The battle tutorial is next.", "训练场学完了。接下来是战场教学。"),
            ["battleDone"] = ("You have led your first battle. On to the real ones.", "你带兵打完了第一仗。接下来是真正的战场。"),
        };

        /// <summary>The word <paramref name="key"/> in <paramref name="lang"/> (the key itself where there is none).</summary>
        public static string Of(Lang lang, string key) =>
            Table.TryGetValue(key, out var word) ? (lang == Lang.Zh ? word.Zh : word.En) : key;

        /// <summary>The duel's result line (fight.wins: "{how} — {name} wins", "{how}——{name} 胜"); <paramref name="kind"/> is how it ended (an unknown one reads as a KO).</summary>
        public static string Wins(Lang lang, string kind, string name)
        {
            string how = Of(lang, Table.ContainsKey("end." + kind) ? "end." + kind : "end.knockout");
            return lang == Lang.Zh ? how + "——" + name + " 胜" : how + " — " + name + " wins";
        }

        /// <summary>The order kind's button label ("rally" is "To me"); a kind with no word shows its own name with a capital.</summary>
        public static string Order(Lang lang, string kind)
        {
            string key = "order." + kind;
            if (Table.ContainsKey(key)) return Of(lang, key);
            return kind.Length == 0 ? kind : char.ToUpperInvariant(kind[0]) + kind.Substring(1);
        }

        /// <summary>The keys of every word (for the tests).</summary>
        public static IEnumerable<string> Keys => Table.Keys;

        /// <summary>Both languages of a word (for the tests).</summary>
        public static (string En, string Zh) Both(string key) => Table[key];
    }
}
