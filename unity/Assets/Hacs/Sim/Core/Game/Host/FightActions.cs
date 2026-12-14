// The player's fight controls as named actions (slice U-ACTIONS): a small stable vocabulary that keyboard and touch both map onto, so a touch
// layout never names a keyboard key. The wire is unchanged: the pad (HostPad) still reads the page's key names, and an action goes out under its
// key (FightKeys.KeyOf); a key the keyboard presses goes out as itself (an alias such as "arrowup" stays "arrowup", so a recorded input does not
// change). The table is HostPad's, row for row (KeyOrder, OtherKey, MoveKeys, and main.js keydown 3166-3239's order of answer).
using System;
using System.Collections.Generic;

namespace Hacs.Game.Host
{
    /// <summary>What the player can ask of the man in a fight. The names are stable: they are the vocabulary the touch layer uses.</summary>
    public enum FightAction
    {
        None = 0,
        // strikes (an attack key: the move's name in the page's MOVES)
        Jab, Cross, Hook, Uppercut, Roundhouse, LowKick, Teep, Knee, Elbow, UpElbow, RearHook, Rush,
        // defences on the attack keys
        Roll, LeanBack, Check,
        /// <summary>Toggle the aim between head and body (the legs are aimed by the kick that goes there).</summary>
        AimToggle,
        // moving (the stick, in the camera's frame) and the held and tapped controls
        MoveForward, MoveLeft, MoveBack, MoveRight, Run, Guard, LockOn, StepOut, Jump, Crawl, ContextAction, WeaponArt, SwapSidearm, MountAction, WalkMode,
        // the commander's keys: the pad accepts them, a duel does nothing with them (HostPad CanCommand)
        FireOrder, FinalCharge, FormationMenu, OrderSide, GroupPrevious, GroupNext,
    }

    /// <summary>The table between the page's key names and <see cref="FightAction"/>.</summary>
    public static class FightKeys
    {
        private struct Row
        {
            public string Key;
            public FightAction Action;
            public bool Held;
        }

        private static readonly Row[] Rows = Build();
        private static readonly Dictionary<string, FightAction> ByKey = MakeByKey();
        private static readonly Dictionary<FightAction, string> ByAction = MakeByAction();

        private static Row R(string key, FightAction action, bool held = false) => new Row { Key = key, Action = action, Held = held };

        // The attack keys by name (HostPad KeyMove), then the others (OtherKey, MoveKeys). Where the pad answers a key first with something else (the
        // order keys, below) the later table wins.
        private static Row[] Build()
        {
            return new[]
            {
                R("j", FightAction.Jab), R("k", FightAction.Cross), R("h", FightAction.Hook), R("u", FightAction.Uppercut), R("l", FightAction.Roundhouse),
                R("o", FightAction.LowKick), R("i", FightAction.Teep), R("n", FightAction.Knee), R("m", FightAction.Elbow), R(",", FightAction.UpElbow),
                R("y", FightAction.RearHook), R("r", FightAction.Rush), R("q", FightAction.Roll), R("z", FightAction.LeanBack), R("x", FightAction.Check), R("b", FightAction.AimToggle),
                R("w", FightAction.MoveForward, true), R("arrowup", FightAction.MoveForward, true),
                R("a", FightAction.MoveLeft, true), R("arrowleft", FightAction.MoveLeft, true),
                R("s", FightAction.MoveBack, true), R("arrowdown", FightAction.MoveBack, true),
                R("d", FightAction.MoveRight, true), R("arrowright", FightAction.MoveRight, true),
                R("shift", FightAction.Run, true), R("t", FightAction.Guard, true), R("tab", FightAction.LockOn), R("e", FightAction.StepOut), R(" ", FightAction.Jump),
                R("c", FightAction.Crawl), R("f", FightAction.ContextAction), R("p", FightAction.WeaponArt), R(".", FightAction.SwapSidearm),
                R("/", FightAction.MountAction), R("v", FightAction.WalkMode), R("g", FightAction.FormationMenu), R("[", FightAction.GroupPrevious),
                R("]", FightAction.GroupNext), R(HostSpec.FinalChargeKey, FightAction.FinalCharge),
            };
        }

        private static Dictionary<string, FightAction> MakeByKey()
        {
            var map = new Dictionary<string, FightAction>(StringComparer.Ordinal);
            for (int i = 0; i < Rows.Length; i++) map[Rows[i].Key] = Rows[i].Action;
            // (main.js keydown answers the fire order's key and the side's order keys before the attack keys: in a fight h, z, x and b are those)
            map[HostSpec.FireOrderKey] = FightAction.FireOrder;
            for (int i = 0; i < HostSpec.CommandOrderCount; i++) map[HostSpec.CommandOrderKey(i)] = FightAction.OrderSide;
            return map;
        }

        private static Dictionary<FightAction, string> MakeByAction()
        {
            var map = new Dictionary<FightAction, string>();
            for (int i = 0; i < Rows.Length; i++) if (!map.ContainsKey(Rows[i].Action)) map[Rows[i].Action] = Rows[i].Key;
            map[FightAction.FireOrder] = HostSpec.FireOrderKey;
            map[FightAction.OrderSide] = HostSpec.CommandOrderKey(0);
            return map;
        }

        /// <summary>Every action the vocabulary has (None excluded), in order.</summary>
        public static IReadOnlyList<FightAction> All { get; } = AllActions();

        private static FightAction[] AllActions()
        {
            var all = new List<FightAction>();
            foreach (FightAction a in Enum.GetValues(typeof(FightAction))) if (a != FightAction.None) all.Add(a);
            return all.ToArray();
        }

        /// <summary>Every key name the pad answers (table order, then the order keys).</summary>
        public static IReadOnlyList<string> Keys { get; } = AllKeys();

        private static string[] AllKeys()
        {
            var keys = new List<string>();
            for (int i = 0; i < Rows.Length; i++) keys.Add(Rows[i].Key);
            if (!keys.Contains(HostSpec.FireOrderKey)) keys.Add(HostSpec.FireOrderKey);
            for (int i = 0; i < HostSpec.CommandOrderCount; i++) if (!keys.Contains(HostSpec.CommandOrderKey(i))) keys.Add(HostSpec.CommandOrderKey(i));
            return keys.ToArray();
        }

        /// <summary>What the pad does with <paramref name="key"/> (the page's key name), or None if it answers none. An alias (an arrow key) gives the stick's action.</summary>
        public static FightAction ActionOf(string key) => key != null && ByKey.TryGetValue(key, out FightAction action) ? action : FightAction.None;

        /// <summary>The key an action goes out under (its first row: w a s d, not the arrows; the fire order's h; the first order's 7). Null for None.</summary>
        public static string KeyOf(FightAction action) => ByAction.TryGetValue(action, out string key) ? key : null;

        /// <summary>The action is held while its control is down (the stick, run, guard) rather than tapped.</summary>
        public static bool IsHeld(FightAction action)
        {
            for (int i = 0; i < Rows.Length; i++) if (Rows[i].Action == action) return Rows[i].Held;
            return false;
        }

        /// <summary>A strike (an attack key's move).</summary>
        public static bool IsAttack(FightAction action) => action >= FightAction.Jab && action <= FightAction.Rush;

        /// <summary>One of the four stick directions.</summary>
        public static bool IsMove(FightAction action) => action >= FightAction.MoveForward && action <= FightAction.MoveRight;

        /// <summary>
        /// The action's key is answered first by another one in the pad (main.js keydown: z, x and b are the line, wedge and square orders, h the fire
        /// order), so a fight does nothing with it. Hook, LeanBack, Check and AimToggle are named for their attack keys, but those keys are shadowed on
        /// the page and so in the pad: a layout offering them gets no effect until the pad gives them another key.
        /// </summary>
        public static bool IsShadowed(FightAction action)
        {
            string key = KeyOf(action);
            return key != null && ActionOf(key) != action;
        }
    }

    /// <summary>The parts of the opponent the player can aim a strike at: stable keys, the zone names of the swing action (SimAction.Zone).</summary>
    public static class FightParts
    {
        public const string Head = "head", Body = "body", Legs = "legs";

        /// <summary>The aimable parts, top to bottom. The word to show for one: <see cref="WordKey"/> in HudWords (Menu).</summary>
        public static readonly string[] All = { Head, Body, Legs };

        /// <summary>The words' key (HudWords) of a part.</summary>
        public static string WordKey(string part) => "part." + part;

        public static bool Has(string part) => Array.IndexOf(All, part) >= 0;
    }
}
