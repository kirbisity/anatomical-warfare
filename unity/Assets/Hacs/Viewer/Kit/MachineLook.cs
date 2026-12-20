using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>What a man is drawn as beyond a man's skin.</summary>
    public enum MachineKind
    {
        /// <summary>A man (his skin and his armour).</summary>
        None = 0,
        /// <summary>A humanoid machine (an outfit's <c>armor.robot</c>): rigid shells over his bones, no skin (render.js :2708, robotview.js).</summary>
        Robot = 1,
        /// <summary>What a robot dog carries on its back (a <c>robot</c> horse): never drawn as a man; the dog is (robotdogview.js).</summary>
        Dog = 2,
        /// <summary>A man in a powered exoframe (a design's <c>exo</c>): his own body, and the frame hung on his bones beside it (exoview.js).</summary>
        Exo = 3,
    }

    /// <summary>
    /// How a man's outfit says he is drawn when he is not (only) a man: a machine, a robot dog's load, a man in an exoframe, and a beast's coat colour
    /// (a look's own <c>skinColor</c>: a gorilla's black skin, a macaque's brown, render.js skinHex). Read once a man from his dress record through the
    /// Sim's outfit tables (<see cref="ArmourPipeline.LookOf"/>), kept by his outfit, so a crowd of one kit reads its tables once.
    /// </summary>
    public sealed class MachineLook
    {
        public MachineKind Kind;
        /// <summary>outfitOf(inputs).look.armor (Null: none) and its <c>robot</c> (true, or an object), and the design's <c>exo</c>.</summary>
        public DressValue Armor = DressValue.Null, Robot = DressValue.Null, Exo = DressValue.Null;
        /// <summary>A robot dog's breed (horse.breed: go2, spot, vision60).</summary>
        public string Breed = "";
        /// <summary>robotview.js: the shells (<c>armor.color</c>), the panels (<c>mail</c>), the accent bands (<c>cloth</c>, -1: none), its face's light.</summary>
        public int Shell = 0xc8ccd2, Panel = 0x2a2b2f, Accent = -1, Led = 0x46b4ff;
        /// <summary>robot.metal (brushed aluminium shells, else painted), robot.bare (the G1's slim links), robot.bulk (plate thickness), armor.backBox.</summary>
        public bool Metal, Bare, BackBox;
        public double Bulk = 1;

        private static readonly Dictionary<string, MachineLook> Kept = new Dictionary<string, MachineLook>();
        private static readonly object KeptLock = new object();

        /// <summary>A man's machine look (<see cref="MachineKind.None"/> for a man, or a source without dress records).</summary>
        public static MachineLook Of(FighterInfo info)
        {
            if (info == null) return new MachineLook();
            if (info.Horse != null && info.Horse.Robot) return new MachineLook { Kind = MachineKind.Dog, Breed = info.Horse.Breed ?? "" };
            if (info.Dress == null || !info.Dress.Inputs.IsObject) return new MachineLook();
            string key = info.Dress.Kind + "|" + info.Dress.Design.ToString("R", CultureInfo.InvariantCulture) + "|" + DressJson.Write(info.Dress.Outfit);
            lock (KeptLock)
            {
                if (Kept.TryGetValue(key, out MachineLook kept)) return kept;
                MachineLook made = FromLook(ArmourPipeline.LookOf(info.Dress));
                Kept[key] = made;
                return made;
            }
        }

        /// <summary>The look of an outfit's <c>look</c> (outfits.js outfitOf(inputs).look).</summary>
        public static MachineLook FromLook(DressValue look)
        {
            var m = new MachineLook();
            if (look == null || !look.IsObject) return m;
            m.Armor = look.Get("armor");
            m.Robot = m.Armor.IsObject ? m.Armor.Get("robot") : DressValue.Null;
            m.Exo = look.Get("exo");
            bool robot = m.Robot.Kind == DressKind.True || m.Robot.IsObject;
            if (robot)
            {
                m.Kind = MachineKind.Robot;
                m.Shell = Hex(m.Armor.Get("color"), m.Shell);
                m.Panel = Hex(m.Armor.Get("mail"), m.Shell);
                m.Accent = Hex(m.Armor.Get("cloth"), -1);
                m.BackBox = m.Armor.Get("backBox").AsBool();
                if (m.Robot.IsObject)
                {
                    m.Metal = m.Robot.Get("metal").AsBool();
                    m.Bare = m.Robot.Get("bare").AsBool();
                    m.Bulk = m.Robot.Get("bulk").AsNumber(1);
                    m.Led = Hex(m.Robot.Get("led"), m.Led);
                }
            }
            else if (m.Exo.IsObject) m.Kind = MachineKind.Exo;
            return m;
        }

        /// <summary>
        /// The colour a man's skin is drawn in: his look's own <c>skinColor</c> where it has one (render.js skinHex: the primates' coats, a robot's
        /// joints), else the record's (his tone's, or his photo cast's). The record's FIGHTER skin is the tone's alone (HrplHeaderRecords LookSkinHex).
        /// </summary>
        public static Color32 SkinOf(FighterInfo info)
        {
            Color32 own = MadeTone(info, info?.Skin ?? new Color32(200, 160, 130, 255));
            DressValue look = info?.Dress?.Raw("look");
            if (look == null || !look.IsObject) return own;
            int hex = Hex(look.Get("skinColor"), -1);
            return hex < 0 ? own : new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, own.a == 0 ? (byte)255 : own.a);
        }

        /// <summary>
        /// A man with a made face (<see cref="FaceCast.Sculpt"/>): <paramref name="skin"/> taken lighter or darker by its tone slider as his head's is
        /// (<see cref="MadePaint.ToneScale"/>, worked on his cast's tone as <see cref="HeadRenderer"/> works it), so the body, hands and neck meet a toned face with
        /// no step in colour. No made face (or no reader): <paramref name="skin"/> as it is.
        /// </summary>
        public static Color32 MadeTone(FighterInfo info, Color32 skin)
        {
            FaceCast cast = info?.Body?.Face?.Cast;
            IMadeFace made = MadeFaces.Of(cast);
            if (made == null) return skin;
            Color32 tone = cast.Tone;
            float scale = made.Paint(new Color(tone.r / 255f, tone.g / 255f, tone.b / 255f, 1f), 0f).ToneScale;
            if (scale == 1f) return skin;
            byte Scaled(byte c) => (byte)Mathf.Clamp(Mathf.RoundToInt(c * scale), 0, 255);
            return new Color32(Scaled(skin.r), Scaled(skin.g), Scaled(skin.b), skin.a);
        }

        /// <summary>A colour value ('#rrggbb', '#rgb' or a number) as 0xrrggbb, else <paramref name="or"/>.</summary>
        public static int Hex(DressValue v, int or)
        {
            if (v == null) return or;
            if (v.IsNumber) return (int)v.Number & 0xffffff;
            string s = v.AsString();
            if (string.IsNullOrEmpty(s) || s[0] != '#') return or;
            s = s.Substring(1);
            if (s.Length == 3) s = new string(new[] { s[0], s[0], s[1], s[1], s[2], s[2] });
            return s.Length == 6 && int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int hex) ? hex : or;
        }
    }
}
