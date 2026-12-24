using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>
    /// The moves' names as the web shows them (src/control.js moveName over every move: MOVE_NAMES, a tap's own name, a mirrored blow's), in English; the names' table has the
    /// Chinese. A move not here reads as its key in words, as there. Made by unity's scratch script from the web's source; only names that differ from the key's words are listed.
    /// </summary>
    public static class MoveNames
    {
        private static readonly Dictionary<string, string> Table = new Dictionary<string, string>
        {
            ["rHook"] = "Rear hook", ["spinKick"] = "Spinning kick", ["upElbow"] = "Rising elbow", ["palm"] = "Palm strike", ["taichiPush"] = "Push",
            ["tsuppariL"] = "Tsuppari", ["tsuppariR"] = "Tsuppari", ["clubR"] = "Club", ["clubL"] = "Club", ["swipeR"] = "Swipe", ["swipeL"] = "Swipe",
            ["gripLeg"] = "Grab", ["rush"] = "Charge", ["legSwing"] = "Leg strike", ["shomen"] = "Shōmen", ["gyakuKesa"] = "Gyaku-kesa", ["kataShomen"] = "Shōmen",
            ["kataKesa"] = "Kesagiri", ["kataGyaku"] = "Gyaku-kesa", ["kataYoko"] = "Yokogiri", ["kataTsuki"] = "Tsuki", ["wakiKesa"] = "Kesagiri",
            ["wakiTsuki"] = "Tsuki", ["wakiLow"] = "Low cut", ["wakiBeat"] = "Uchi-otoshi", ["kesaTsuki"] = "Kesa-tsuki", ["jodanGedan"] = "Jōdan-gedan",
            ["hammerOverhead"] = "Hammer", ["hammerSide"] = "Hammer", ["hammerThrust"] = "Hammer", ["batOverhead"] = "Bat", ["batSide"] = "Bat",
            ["naginataSweep"] = "Sweep", ["naginataCut"] = "Cut", ["naginataRising"] = "Rising cut", ["naginataThrust"] = "Thrust", ["spearHigh"] = "High thrust",
            ["spearLow"] = "Low thrust", ["lanceHigh"] = "Lance at the face", ["upStab"] = "Rising stab", ["execute"] = "Finisher", ["gladiusThrust"] = "Thrust",
            ["gladiusCut"] = "Cut", ["swordLunge"] = "Lunge", ["sicaHook"] = "Hooked cut", ["sicaThrust"] = "Thrust", ["staffButt"] = "Butt strike",
            ["staffRise"] = "Rising blow", ["staffBeat"] = "Beat", ["staffSmash"] = "Long smash", ["staffWheel"] = "Flat wheel", ["staffSweep"] = "Low sweep",
            ["maceOverhead"] = "Mace", ["maceSide"] = "Mace", ["maceOverheadLeft"] = "Mace", ["maceSideLeft"] = "Mace", ["botCut"] = "Blade cut",
            ["botThrust"] = "Blade thrust", ["botSweep"] = "Blade sweep", ["shoot"] = "Shot", ["fireLong"] = "Shot", ["fireRifle"] = "Shot", ["firePump"] = "Shot",
            ["fireVolley"] = "Volley", ["loose"] = "Arrow loosed", ["artIai"] = "Iai", ["artPommel"] = "Knaufschlag", ["artDrawCut"] = "Drawing cut",
            ["artWheel"] = "Wheel cut", ["artCrush"] = "Crushing blow", ["artCrushClub"] = "Crushing blow", ["artCrushOne"] = "Crushing blow", ["artSpear"] = "Lunge",
            ["artMordhau"] = "Mordhau", ["artHalfSword"] = "Half-sword", ["artKesagiri"] = "Kesagiri", ["artTsuki"] = "Tsuki", ["artWristCut"] = "Wrist cut",
            ["artBackhand"] = "Backhand whirl", ["artLegSweep"] = "Leg sweep", ["artButt"] = "Butt strike", ["artCleave"] = "Cleaving chop", ["artBeak"] = "Beak",
            ["artHook"] = "Hook and pull", ["artGrappleStab"] = "Grapple and stab", ["artLiverHook"] = "Liver hook", ["artSpinKick"] = "Spinning kick",
            ["artTeep"] = "Teep", ["artShieldBash"] = "Shield bash", ["artShieldBashThrust"] = "Shield bash", ["artShieldCut"] = "Cut", ["artShieldThrust"] = "Thrust",
            ["roundhouseMirror"] = "Switch roundhouse", ["lowKickMirror"] = "Switch low kick", ["elbowMirror"] = "Switch elbow", ["overhandMirror"] = "Reverse overhand",
            ["forehandMirror"] = "Backhand", ["legSwingMirror"] = "Reverse leg strike", ["oberhauMirror"] = "Reverse oberhau", ["zwerchhauMirror"] = "Reverse zwerchhau",
            ["unterhauMirror"] = "Reverse unterhau", ["yokogiriMirror"] = "Reverse yokogiri", ["kiriageMirror"] = "Reverse kiriage",
            ["kataYokoMirror"] = "Reverse yokogiri", ["hammerOverheadMirror"] = "Reverse hammer", ["hammerSideMirror"] = "Reverse hammer",
            ["naginataSweepMirror"] = "Reverse sweep", ["naginataCutMirror"] = "Reverse cut", ["naginataRisingMirror"] = "Reverse rising cut",
            ["spearSweepMirror"] = "Reverse spear sweep", ["spearThrustPlus"] = "Spear thrust", ["spearThrustMinus"] = "Spear thrust",
            ["lanceThrustPlus"] = "Lance thrust", ["lanceThrustMinus"] = "Lance thrust", ["lanceHighPlus"] = "Lance at the face",
            ["lanceHighMinus"] = "Lance at the face", ["spearJabPlus"] = "Spear jab", ["spearJabMinus"] = "Spear jab", ["spearHighPlus"] = "High thrust",
            ["spearHighMinus"] = "High thrust", ["gladiusCutMirror"] = "Reverse cut", ["spinKickMirror"] = "Switch spinning kick",
            ["staffChopMirror"] = "Reverse staff chop", ["staffRiseMirror"] = "Reverse rising blow", ["staffSweepMirror"] = "Reverse low sweep", ["tapJabTwo"] = "Jab",
            ["maceOverheadMirror"] = "Reverse mace", ["maceSideMirror"] = "Reverse mace", ["tapJab"] = "Jab", ["flickCutMirror"] = "Reverse flick cut",
            ["kesagiriMirror"] = "Reverse kesagiri", ["batSideMirror"] = "Reverse bat", ["batOverheadMirror"] = "Reverse bat",
            ["staffButtMirror"] = "Reverse butt strike", ["sicaHookMirror"] = "Reverse hooked cut", ["maceOverheadLeftMirror"] = "Reverse mace",
            ["maceSideLeftMirror"] = "Reverse mace", ["tapJabLeft"] = "Jab", ["botCutMirror"] = "Reverse blade cut", ["botSweepMirror"] = "Reverse blade sweep",
            ["zweiMittelhauMirror"] = "Reverse zwei mittelhau", ["zweiUnterhauMirror"] = "Reverse zwei unterhau",
        };

        /// <summary>The move's English name, or null where its key's own words are its name.</summary>
        public static string Of(string move) => move != null && Table.TryGetValue(move, out string name) ? name : null;

        /// <summary>
        /// The move's name in <paramref name="lang"/>'s table form: as <see cref="Of"/>, but in English a name that is only the weapon's ("Hammer", which the page tells from its other
        /// blows by a small gloss after it) keeps the key's own words where they say which blow it is: "Hammer overhead", "Bat side". Null where the key's words are the name.
        /// </summary>
        public static string Of(string move, Lang lang)
        {
            string name = Of(move);
            if (name == null || lang == Lang.Zh) return name;
            string key = Spaced(move, false);
            return key.Length > name.Length + 3 && key.StartsWith(name + " ", System.StringComparison.Ordinal) ? key : name;
        }

        /// <summary>A key in words: "hammerOverhead" is "Hammer overhead", or "Hammer Overhead" with <paramref name="capitals"/>.</summary>
        public static string Spaced(string key, bool capitals)
        {
            var words = new System.Text.StringBuilder();
            for (int i = 0; i < key.Length; i++)
            {
                if (i > 0 && char.IsUpper(key[i])) words.Append(' ');
                words.Append(i == 0 ? char.ToUpperInvariant(key[i]) : capitals ? key[i] : char.ToLowerInvariant(key[i]));
            }
            return words.ToString();
        }

        /// <summary>The move as a screen says it: the web's name for it, the touch table's word (HudWords action.*), else its key in words; in Chinese each by the names' table.</summary>
        public static string Say(string move, Lang lang, Strings strings)
        {
            if (string.IsNullOrEmpty(move)) return "";
            string named = Of(move, lang);
            if (named != null) return strings != null && lang == Lang.Zh ? strings.Name(named) : named;
            string key = move == "lowKick" ? "action.LowKick" : move == "upElbow" ? "action.UpElbow" : move == "rHook" ? "action.RearHook" : "action." + char.ToUpperInvariant(move[0]) + move.Substring(1);
            string word = HudWords.Of(lang, key);
            if (word != key) return word;
            string words = Spaced(move, false);
            return strings != null && lang == Lang.Zh ? strings.Name(words) : words;
        }
    }
}
