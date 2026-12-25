// Slice B2 (FP, the frame producer): hrpl.mjs createEncoder's frame records, made from a fight through the engine contract (IBoutView,
// IFighterView: Core/Engine/BoutViews.cs), never from Fighter or World. HRPL v12 is documented at the top of unity/Tools~/replay.mjs.
//
// What the encoder keeps between frames is HrplFrameState: the weapon and shield tables' keys (in the order first seen), each fighter's
// channels as last written (the deltas' base), the horse each fighter was given when the fight was made, and each fighter's arms as last drawn
// (HrplArmsState: the bones' frames and a polearm's edge, which updateArms keeps on its view). A frame is, for each fighter: the head (u8 flags,
// u8 main, u8 off, the shield's i8 normal[3], i8 up[3], u8 half width, u8 half height) and the channels (particles 45, held 12, shield 3, horse,
// arms 22), then the EXPR block. Each section is its own function, so the harness (Sim/Tests/Frames) proves each alone.
//
// Ported: the head, the particles, the held weapons, the shield, the horse (hrpl.mjs:374-411, horserecord.mjs horsePose), the arms (HrplArms.cs:
// hrpl.mjs armsChannels, weaponview.js updateArms, rig.js boneFrames); EXPR is HrplFace.cs.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Frames
{
    /// <summary>hrpl.mjs createEncoder's closure state between frames.</summary>
    public sealed class HrplFrameState
    {
        /// <summary>The weapon table's keys, `${kind}:${colour ?? ''}`, in the order first seen (hrpl.mjs weaponIndex).</summary>
        public readonly List<string> WeaponKeys = new List<string>();
        /// <summary>The shield table's keys, `${kind}:${paint ?? ''}` (hrpl.mjs shieldIndex).</summary>
        public readonly List<string> ShieldKeys = new List<string>();
        /// <summary>The tables' entries beside their keys, each made where the encoder first meets it (hrpl.mjs weaponIndex, shieldIndex); null for a
        /// key given from the encoder's own state (the harness's, before a frame), never made here.</summary>
        public readonly List<HrplWeaponEntry> WeaponEntries = new List<HrplWeaponEntry>();
        public readonly List<HrplShieldEntry> ShieldEntries = new List<HrplShieldEntry>();
        /// <summary>Each fighter's channels as last written (the Int32Array `previous`): the base of the next frame's deltas.</summary>
        public int[][] Previous;
        /// <summary>The mount each fighter was given when the fight was made (an index in the bout's mounts; -1 none): who rides is fixed at the start.</summary>
        public int[] MountOf;
        /// <summary>Each fighter's arms as last drawn (hrpl.mjs armViews, the views updateArms keeps its state on: HrplArms.cs), made when first drawn.</summary>
        public HrplArmsState[] Arms;

        /// <summary>A fighter's arms state (a fresh one, stale, the first time he is drawn).</summary>
        public HrplArmsState ArmsOf(int index, int fighters)
        {
            Arms = Arms ?? new HrplArmsState[fighters];
            return Arms[index] = Arms[index] ?? new HrplArmsState();
        }

        /// <summary>A weapon key the encoder had already (its entry made elsewhere).</summary>
        public void KnownWeapon(string key)
        {
            WeaponKeys.Add(key);
            WeaponEntries.Add(null);
        }

        /// <summary>A shield key the encoder had already.</summary>
        public void KnownShield(string key)
        {
            ShieldKeys.Add(key);
            ShieldEntries.Add(null);
        }
    }

    /// <summary>The frame's sections of one fighter, in the format's order.</summary>
    public enum HrplSection
    {
        Particles,
        Held,
        Shield,
        Horse,
        Arms,
    }

    /// <summary>A fighter's head of a frame: flags, the weapon kinds' table indices, the shield's facing and size.</summary>
    public struct HrplHead
    {
        public int Flags;
        public int Main;
        public int Off;
        /// <summary>The shield's eight bytes (i8 normal[3], i8 up[3], u8 half width, u8 half height), or null: eight zeros.</summary>
        public ShieldFace Shield;
        public double HalfWidth;
        public double HalfHeight;
    }

    public static class HrplFrames
    {
        public const double Quantum = 0.001;
        public const int ArmsChannels = 22;

        /// <summary>hrpl.mjs STATES: up and rising 0, down 1, out 2; anything else 2.</summary>
        public static int StateCode(string state) => state == "up" || state == "rising" ? 0 : state == "down" ? 1 : 2;

        /// <summary>hrpl.mjs quantise: Math.round(v / QUANTUM).</summary>
        public static double Quantise(double v) => Js.Round(v / Quantum);

        /// <summary>hrpl.mjs unit8: a unit vector's part times 127, rounded, within -127..127.</summary>
        public static double Unit8(double v) => Js.Max(-127, Js.Min(127, Js.Round(v * 127)));

        /// <summary>The channel counts of a fighter's sections (the horse's 0 if he was given none).</summary>
        public static int[] Layout(IBoutView bout, HrplFrameState state, int index)
        {
            IMountView horse = MountOf(bout, state, index);
            return new[] { 45, 12, 3, horse == null ? 0 : horse.BodyParts * 6 + horse.LegCount * 9 + 16, ArmsChannels };
        }

        private static IMountView MountOf(IBoutView bout, HrplFrameState state, int index)
        {
            int at = state.MountOf == null ? -1 : state.MountOf[index];
            return at < 0 ? null : bout.Mounts[at];
        }

        /// <summary>The mounts as hrpl.mjs takes them when the fight is made: for each man, the first mount whose rider he is (-1 none).</summary>
        public static int[] MountsAtStart(IBoutView bout)
        {
            var of = new int[bout.Men.Count];
            for (int i = 0; i < of.Length; i++)
            {
                of[i] = -1;
                for (int h = 0; h < bout.Mounts.Count; h++)
                {
                    if (bout.Mounts[h].RiderId == bout.Men[i].Id) { of[i] = h; break; }
                }
            }
            return of;
        }

        /// <summary>`held(weapon)`: weapon?.held &amp;&amp; weapon.dir.</summary>
        private static bool Held(IHeldView weapon) => weapon != null && weapon.InHand && weapon.Along != null;

        /// <summary>`keys.IndexOf(first + ":" + second)` without making the key text: the key's characters are compared in place.</summary>
        private static int IndexOfPair(List<string> keys, string first, string second)
        {
            first = first ?? "";
            int length = first.Length + 1 + second.Length;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                if (key.Length == length && key[first.Length] == ':' && string.CompareOrdinal(key, 0, first, 0, first.Length) == 0
                    && string.CompareOrdinal(key, first.Length + 1, second, 0, second.Length) == 0) return i;
            }
            return -1;
        }

        /// <summary>hrpl.mjs weaponIndex's key and index: a kind (and colour) first seen is added to the table.</summary>
        public static int WeaponIndex(HrplFrameState state, IHeldView weapon)
        {
            int at = IndexOfPair(state.WeaponKeys, weapon.Kind, weapon.Colour ?? "");
            if (at >= 0) return at;
            state.WeaponKeys.Add(weapon.Kind + ":" + (weapon.Colour ?? ""));
            // { kind, radius: spec.radius ?? 0.012, length: spec.length ?? 1, colour: weapon.colour ? argb(weapon.colour) : 0 }
            state.WeaponEntries.Add(new HrplWeaponEntry
            {
                Kind = weapon.Kind, Radius = weapon.Radius ?? 0.012, Length = weapon.Length ?? 1, Colour = string.IsNullOrEmpty(weapon.Colour) ? 0 : HrplHeaderRecords.Argb(weapon.Colour),
            });
            return state.WeaponKeys.Count - 1;
        }

        /// <summary>
        /// hrpl.mjs shieldIndex, as armsChannels calls it: for a man with a shield (whose drawing updateArms has made: drawMounted makes one for every
        /// shield worn), the table's entry for its kind and the paint it takes from his kit's cloth (weaponview.js drawMounted: an oval or a Germanic
        /// shield), added if first seen; its index + 1. 0 for a man with no shield.
        /// </summary>
        public static int ShieldIndex(IBoutView bout, HrplFrameState state, int index)
        {
            IFighterView man = bout.Men[index];
            IShieldView shield = man.ShieldWorn;
            if (shield == null) return 0;
            bool painted = shield.Look == "oval" || shield.Look == "germanic";
            string paint = painted ? JsRecord.Text(JsRecord.Record(bout.WornBy(man).Look, "armor"), "cloth") : null;
            int at = IndexOfPair(state.ShieldKeys, shield.Kind, paint ?? "");
            if (at < 0)
            {
                at = state.ShieldKeys.Count;
                state.ShieldKeys.Add(shield.Kind + ":" + (paint ?? ""));
                state.ShieldEntries.Add(new HrplShieldEntry { Kind = shield.Kind, Paint = paint != null ? HrplHeaderRecords.Argb(paint) : 0 });
            }
            return at + 1;
        }

        private static int HandOf(string main) => main == "l" ? P.LHand : main == "r" ? P.RHand : throw new ArgumentException("hrpl: a weapon's hand " + main);

        /// <summary>hrpl.mjs:379-401: the flags, the kinds (the weapon table grows as the source's does), the shield's facing (null: none).</summary>
        public static HrplHead Head(IBoutView bout, HrplFrameState state, int index)
        {
            IFighterView man = bout.Men[index];
            var head = new HrplHead { Flags = StateCode(man.Condition), Main = 255, Off = 255 };
            if (Held(man.MainHeld)) { head.Flags |= 4; head.Main = WeaponIndex(state, man.MainHeld); }
            if (Held(man.OffHeld)) { head.Flags |= 8; head.Off = WeaponIndex(state, man.OffHeld); }
            IShieldView shield = man.ShieldWorn;
            if (shield != null)
            {
                head.Flags |= 16;
                ShieldFace disc = bout.ShieldFaceOf(man);
                bool shaped = !string.IsNullOrEmpty(shield.Shape);
                head.Shield = disc;
                head.HalfWidth = shaped ? (shield.Width ?? double.NaN) / 2 : disc.Radius;
                head.HalfHeight = shaped ? (shield.Height ?? double.NaN) / 2 : disc.Radius;
                if (shaped) head.Flags |= 32;
            }
            IMountView horse = MountOf(bout, state, index);
            if (horse != null)
            {
                if (man.RidingId == horse.MountId) head.Flags |= 64;
                if (horse.Condition != "up") head.Flags |= 128;
            }
            return head;
        }

        /// <summary>The head's bytes (hrpl.mjs:433-441).</summary>
        public static void WriteHead(HrplWriter out_, HrplHead head)
        {
            out_.U8(head.Flags);
            out_.U8(head.Main);
            out_.U8(head.Off);
            if (head.Shield != null)
            {
                for (int axis = 0; axis < 3; axis++) out_.I8(Unit8(head.Shield.Normal[axis]));
                for (int axis = 0; axis < 3; axis++) out_.I8(Unit8(head.Shield.Up[axis]));
                out_.U8(Js.Min(255, Js.Round(head.HalfWidth * 100)));
                out_.U8(Js.Min(255, Js.Round(head.HalfHeight * 100)));
            }
            else for (int i = 0; i < 8; i++) out_.U8(0);
        }

        /// <summary>A section's channels now (integers, or NaN where the source's would be).</summary>
        public static double[] Channels(IBoutView bout, HrplFrameState state, int index, HrplSection section)
        {
            IFighterView man = bout.Men[index];
            IReadOnlyList<double> x = man.Joints;
            switch (section)
            {
                case HrplSection.Particles:
                {
                    var channel = new double[45];
                    for (int i = 0; i < 45; i++) channel[i] = Quantise(x[i]);
                    return channel;
                }
                case HrplSection.Held:
                {
                    var channel = new List<double>(12);
                    HeldChannels(channel, x, man.MainHeld);
                    HeldChannels(channel, x, man.OffHeld);
                    return channel.ToArray();
                }
                case HrplSection.Shield:
                {
                    var channel = new double[3];
                    ShieldFace disc = man.ShieldWorn != null ? bout.ShieldFaceOf(man) : null;
                    for (int axis = 0; axis < 3; axis++) channel[axis] = Quantise(disc != null ? disc.Centre[axis] : x[P.LHand * 3 + axis]);
                    return channel;
                }
                case HrplSection.Horse:
                    return HorseChannels(MountOf(bout, state, index));
                case HrplSection.Arms:
                    return HrplArms.Channels(bout, state, index, HrplArms.Update(bout, man, state.ArmsOf(index, bout.Men.Count)));
                default:
                    throw new ArgumentOutOfRangeException(nameof(section));
            }
        }

        /// <summary>
        /// <see cref="Channels"/> written into <paramref name="dest"/> from <paramref name="at"/> (the same numbers, made the same way, no array a section);
        /// returns how many were written.
        /// </summary>
        public static int ChannelsInto(IBoutView bout, HrplFrameState state, int index, HrplSection section, double[] dest, int at)
        {
            IFighterView man = bout.Men[index];
            IReadOnlyList<double> x = man.Joints;
            switch (section)
            {
                case HrplSection.Particles:
                    for (int i = 0; i < 45; i++) dest[at + i] = Quantise(x[i]);
                    return 45;
                case HrplSection.Held:
                    HeldInto(dest, at, x, man.MainHeld);
                    HeldInto(dest, at + 6, x, man.OffHeld);
                    return 12;
                case HrplSection.Shield:
                {
                    ShieldFace disc = man.ShieldWorn != null ? bout.ShieldFaceOf(man) : null;
                    for (int axis = 0; axis < 3; axis++) dest[at + axis] = Quantise(disc != null ? disc.Centre[axis] : x[P.LHand * 3 + axis]);
                    return 3;
                }
                case HrplSection.Horse:
                {
                    return HorseChannelsInto(MountOf(bout, state, index), dest, at);
                }
                case HrplSection.Arms:
                    return HrplArms.ChannelsInto(bout, state, index, HrplArms.Update(bout, man, state.ArmsOf(index, bout.Men.Count)), dest, at);
                default:
                    throw new ArgumentOutOfRangeException(nameof(section));
            }
        }

        /// <summary><see cref="HeldChannels"/> into six places of <paramref name="dest"/>.</summary>
        private static void HeldInto(double[] dest, int at, IReadOnlyList<double> x, IHeldView weapon)
        {
            if (!Held(weapon))
            {
                for (int i = 0; i < 6; i++) dest[at + i] = Quantise(x[P.RHand * 3 + (i % 3)]);
                return;
            }
            int hand = HandOf(weapon.Hand);
            IReadOnlyList<double> dir = weapon.Along;
            double length = weapon.Length ?? double.NaN;
            double handle = weapon.Handle ?? 0.12;
            double sx = x[hand * 3] + dir[0] * length, sy = x[hand * 3 + 1] + dir[1] * length, sz = x[hand * 3 + 2] + dir[2] * length;
            bool physics = weapon.Tip != null && JsMath.Hypot(weapon.Tip[0] - sx, weapon.Tip[1] - sy, weapon.Tip[2] - sz) < length;
            for (int axis = 0; axis < 3; axis++) dest[at + axis] = Quantise(x[hand * 3 + axis] - dir[axis] * handle);
            dest[at + 3] = Quantise(physics ? weapon.Tip[0] : sx);
            dest[at + 4] = Quantise(physics ? weapon.Tip[1] : sy);
            dest[at + 5] = Quantise(physics ? weapon.Tip[2] : sz);
        }

        /// <summary>hrpl.mjs:382-394: a held weapon's tail and tip, or the right hand twice while it is not held.</summary>
        private static void HeldChannels(List<double> channel, IReadOnlyList<double> x, IHeldView weapon)
        {
            if (!Held(weapon))
            {
                for (int i = 0; i < 6; i++) channel.Add(Quantise(x[P.RHand * 3 + (i % 3)]));
                return;
            }
            int hand = HandOf(weapon.Hand);
            IReadOnlyList<double> dir = weapon.Along;
            double length = weapon.Length ?? double.NaN;
            double handle = weapon.Handle ?? 0.12;
            var straight = new double[3];
            for (int axis = 0; axis < 3; axis++) straight[axis] = x[hand * 3 + axis] + dir[axis] * length;
            // the physics' tip (a flexing staff bends), unless it is stale (a weapon not yet stepped holds the origin)
            IReadOnlyList<double> tip = weapon.Tip != null && JsMath.Hypot(weapon.Tip[0] - straight[0], weapon.Tip[1] - straight[1], weapon.Tip[2] - straight[2]) < length ? weapon.Tip : straight;
            for (int axis = 0; axis < 3; axis++) channel.Add(Quantise(x[hand * 3 + axis] - dir[axis] * handle));
            for (int axis = 0; axis < 3; axis++) channel.Add(Quantise(tip[axis]));
        }

        /// <summary>hrpl.mjs:404-411: the horse's body capsules (a, b), its legs (root, knee, hoof), and horserecord.mjs horsePose's 16.</summary>
        public static double[] HorseChannels(IMountView horse)
        {
            if (horse == null) return System.Array.Empty<double>();
            var channel = new List<double>(horse.BodyParts * 6 + horse.LegCount * 9 + 16);
            for (int c = 0; c < horse.BodyParts; c++)
            {
                foreach (bool b in new[] { false, true }) // js-for-of
                {
                    IReadOnlyList<double> end = horse.CapsuleEnd(c, b);
                    for (int axis = 0; axis < 3; axis++) channel.Add(Quantise(end[axis]));
                }
            }
            for (int leg = 0; leg < horse.LegCount; leg++)
            {
                for (int joint = 0; joint < 3; joint++)
                {
                    IReadOnlyList<double> at = horse.LegJoint(leg, joint);
                    for (int axis = 0; axis < 3; axis++) channel.Add(Quantise(at[axis]));
                }
            }
            channel.AddRange(HorsePose(horse));
            return channel.ToArray();
        }

        /// <summary>HorseChannels written into <paramref name="dest"/> from <paramref name="at"/>; how many.</summary>
        private static int HorseChannelsInto(IMountView horse, double[] dest, int at)
        {
            if (horse == null) return 0;
            int to = at;
            for (int c = 0; c < horse.BodyParts; c++)
                for (int b = 0; b < 2; b++)
                {
                    IReadOnlyList<double> end = horse.CapsuleEnd(c, b == 1);
                    for (int axis = 0; axis < 3; axis++) dest[to++] = Quantise(end[axis]);
                }
            for (int leg = 0; leg < horse.LegCount; leg++)
                for (int joint = 0; joint < 3; joint++)
                {
                    IReadOnlyList<double> of = horse.LegJoint(leg, joint);
                    for (int axis = 0; axis < 3; axis++) dest[to++] = Quantise(of[axis]);
                }
            double[] pose = HorsePose(horse);
            for (int i = 0; i < pose.Length; i++) dest[to++] = pose[i];
            return to - at;
        }

        /// <summary>horserecord.mjs horsePose: the 16 pose channels (POSE_QUANTUM 0.001), -0 written as 0.</summary>
        public static double[] HorsePose(IMountView horse)
        {
            MountPose at = horse.Pose;
            double yaw = at.Yaw;
            double[] pose =
            {
                Q(at.AtX), Q(at.AtZ), Q(JsMath.Cos(yaw)), Q(JsMath.Sin(yaw)), Q(at.Speed), Q(at.Stride), Q(at.Roll), Q(at.Fall), Q(at.Bank ?? 0),
                Q(at.Bob), Q(at.Pitch), Q(at.Rock), Q(at.Sunk ?? 0), LameLegIndex(horse) + 1, horse.Dead ? 1 : 0, horse.Condition == "up" ? 1 : 0,
            };
            for (int i = 0; i < pose.Length; i++) if (pose[i] == 0) pose[i] = 0;
            return pose;
        }

        private static double Q(double value) => Js.Round(value / 0.001);

        /// <summary>horserecord.mjs lameLegIndex: the leg of the most harm when lame (lFore rFore lHind rHind), -1 none.</summary>
        private static int LameLegIndex(IMountView horse)
        {
            if (!horse.Lame) return -1;
            // (horserecord.mjs LEG_KEYS)
            string[] LegKeys = { "lFore", "rFore", "lHind", "rHind" };
            int worst = -1;
            double most = -1;
            for (int index = 0; index < LegKeys.Length; index++)
            {
                double harm = horse.WoundOn(LegKeys[index]) ?? 0;
                if (harm > most)
                {
                    most = harm;
                    worst = index;
                }
            }
            return worst;
        }

        /// <summary>
        /// A section's channels written as the frame writes them (hrpl.mjs:442-447): absolute i32, or i16 deltas from the channels last written
        /// (`previous`, from `offset`), which then hold these (as an Int32Array stores them). A delta that does not fit is the source's error.
        /// </summary>
        public static void WriteChannels(HrplWriter out_, double[] channel, int[] previous, int offset, bool absolute)
        {
            for (int i = 0; i < channel.Length; i++)
            {
                if (absolute) out_.I32(channel[i]);
                else out_.I16(channel[i] - previous[offset + i]);
                previous[offset + i] = Js.ToInt32(channel[i]);
            }
        }
    }
}
