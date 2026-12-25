using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// What the viewer draws from: a fight as a sequence of frames. The viewer knows nothing of where they come from.
    /// <list type="bullet">
    /// <item><see cref="RecordedJsFrames"/>: a replay file recorded from the JS game (unity/Tools~/replay.mjs, format HRPL v2; v1 read too).</item>
    /// <item>SimFrames (later; not written): reads a C# <c>Hacs.Sim</c> <c>World</c> as the C# sim steps it. THE SEAM: see below.</item>
    /// </list>
    /// All positions are Unity world coordinates (metres, y up). The JS world is right handed (x forward, y up, z to a man's left) and
    /// So is Unity's: a source gives them as they are drawn (SimSpace: what comes from the simulation, z as it is); <see cref="FrameBuffer"/> holds them so.
    /// Per-frame data go into a caller-owned <see cref="FrameBuffer"/> (made by <see cref="CreateBuffer"/>): nothing is allocated per frame.
    /// </summary>
    /// <remarks>
    /// The seam for a C# sim (SimFrames : IFrameSource). The viewer needs, per fighter and per frame, exactly what a replay frame holds:
    /// 1. the 15 body particles' positions (<c>Fighter.X</c> as <c>P</c> indices: <c>Hacs.Sim.P</c>), state up/down/out (<c>Fighter.State</c>);
    /// 2. each held weapon's hand end and tip: the main hand's particle (<c>P.LHand/P.RHand</c> by <c>Weapon.Main</c>), <c>Weapon.Dir</c>, <c>Weapon.Tip</c>,
    ///    <c>Spec.Handle/Length/Radius</c>, its kind and colour;
    /// 3. the shield's disc (<c>Gear/ShieldDisc</c>: centre, normal, up, its spec's radius or width and height);
    /// 4. for a rider, his horse's capsules and legs (<c>Horse.Capsules</c>, <c>Horse.Legs</c>, <c>Horse.Shape</c>, coat, withers) and whether he is seated;
    /// 5. once, each fighter's look: his body's skin radii (<c>Body.Segments</c>, <c>Body.Lengths</c>), skin tone, the outfit's cloth, armour and helm colours (the
    ///    outfit's look table), corner; and the arena (<c>World.Arena</c>, <c>Place</c>); for the lofted body, his <see cref="BodyRecord"/> (the body's lengths,
    ///    segments, height and neck, and what his outfit changes in the skin: unity/Tools~/bodyrecord.mjs) and his crowd template (bodyrecord.mjs crowdTemplates);
    /// 6. the events the sim logs (<c>World.Events</c>: landed, blocked, killed, ...), each with the frame (the step count) it happened in.
    /// A live source is <see cref="Live"/>: its <see cref="FrameCount"/> grows as the sim steps, <see cref="ReadFrame"/> serves the newest frame
    /// (and a ring of the last few for interpolation), and the viewer's scrub bar is hidden. The viewer's sampling at 60 Hz of a sim that steps at 60 Hz
    /// is the same as playing a recorded fight: it reads frame k and k+1 and blends.
    /// </remarks>
    public interface IFrameSource
    {
        string Title { get; }

        /// <summary>A short name (the replay's file name); the picker's label.</summary>
        string Key { get; }

        /// <summary>Frames now available. A recording's is fixed; a live source's grows.</summary>
        int FrameCount { get; }

        /// <summary>True for a source still being made (a running sim): <see cref="FrameCount"/> grows, no scrubbing back past what it keeps.</summary>
        bool Live { get; }

        int FighterCount { get; }

        /// <summary>Seconds of the fight one frame lasts.</summary>
        float FrameSeconds { get; }

        ArenaInfo Arena { get; }

        /// <summary>
        /// The man's record, as it stands now (HRPL v14: the latest REBUILT packet's, if his kit was changed mid-fight; the header's else). A drawing that
        /// keeps a model per man rebuilds it when <see cref="RebuiltSerial"/> changes.
        /// </summary>
        FighterInfo Fighter(int index);

        /// <summary>How many times fighter <paramref name="index"/> has been rebuilt in this fight (HRPL v14's REBUILT packets): 0 until he is, and for any source that never says so.</summary>
        int RebuiltSerial(int index) => 0;

        /// <summary>The first frame drawn with the man's latest record (the frame of his last REBUILT packet); 0 while <see cref="RebuiltSerial"/> is 0.</summary>
        int RebuiltFrame(int index) => 0;

        /// <summary>Append the shots fired in <paramref name="frame"/> (HRPL v14 of the C# host; none from a v12 or v13 source): shooter, weapon kind, muzzle. A miss is one too.</summary>
        void ShotsAt(int frame, List<FightShot> into) => FightShots.At(Events, frame, false, into);

        /// <summary>Append where shots came down in <paramref name="frame"/> (HRPL v14): the shooter, what was struck (or "missed"), the man struck or -1, the point.</summary>
        void LandingsAt(int frame, List<FightShot> into) => FightShots.At(Events, frame, true, into);

        /// <summary>
        /// The soft ground (mud, ploughed mud, a ford) and the fire points (braziers, torches) of this fight's place, static for it (slice U-PLACEFX), in Unity
        /// world axes. A live C# fight has them from its sim; a replay file does not say (HRPL carries no such record), so it is
        /// <see cref="Hacs.Sim.Engine.PlaceFxView.None"/>.
        /// </summary>
        Hacs.Sim.Engine.PlaceFxView PlaceFx => Hacs.Sim.Engine.PlaceFxView.None;

        /// <summary>The floor the men stand on (<see cref="Hacs.Sim.Engine.PlaceFxView.Floor"/>, the sim's axes); null: a source that does not say (a replay file).</summary>
        System.Func<double, double, double, double> Floor => null;

        /// <summary>The weapon table: a frame's <see cref="FrameBuffer.MainKind"/> indexes it.</summary>
        IReadOnlyList<WeaponInfo> Weapons { get; }

        /// <summary>The events so far, in frame order.</summary>
        IReadOnlyList<FightEvent> Events { get; }

        /// <summary>
        /// Whether a frame has the weapons' and shields' drawn places (<see cref="FrameBuffer.MainArms"/> and the rest: slice G6, HRPL v3). Without
        /// them (a v1 or v2 replay) <see cref="FigureRenderer"/> draws G1's rods and slabs from the tail and tip.
        /// </summary>
        bool HasArms => false;

        /// <summary>Weapons left in wounds (lodge.js: a blade held in a man, riding the part it is in), as the latest tick of a live C# fight placed them; none from a file.</summary>
        IReadOnlyList<LooseWeapon> Loose => System.Array.Empty<LooseWeapon>();

        /// <summary>Arrows in the air or spent on the ground, as the latest tick of a live C# fight has them (Unity world axes); none from a file.</summary>
        IReadOnlyList<LiveArrow> Arrows => System.Array.Empty<LiveArrow>();

        /// <summary>Bows being drawn, as the latest tick of a live C# fight has them; none from a file.</summary>
        IReadOnlyList<LiveBow> Bows => System.Array.Empty<LiveBow>();

        /// <summary>Whether <paramref name="fighter"/> has a face's expression record (slice G5c, HRPL v8's EXPR block: a man drawn in full).</summary>
        bool HasExprFor(int fighter) => false;

        /// <summary>His face at <paramref name="frame"/> into <paramref name="into"/>: false, and nothing written, for a man with none.</summary>
        bool ReadExpr(int frame, int fighter, FaceExprFrame into) => false;

        /// <summary>HRPL v13 (K-ERA): his head side and out kind at <paramref name="frame"/>; default (0, 0) for a man with no EXPR record, a v12 source, or a source with none.</summary>
        EraExpr ReadEraExpr(int frame, int fighter) => default;

        /// <summary>The shields held in the fight (a frame's <see cref="FrameBuffer.ShieldKind"/> is an index here + 1).</summary>
        IReadOnlyList<ShieldInfo> Shields => System.Array.Empty<ShieldInfo>();

        /// <summary>
        /// A live source's frame to draw now, fractional (slice LS2: <see cref="LiveJsFrames.DrawAt"/>, newest − 1 + since, the page's one frame of latency);
        /// −1 for a source that leaves the playhead to the viewer (a recording, or a live one with nothing yet).
        /// </summary>
        double DrawAt => -1;

        /// <summary>A buffer sized for this source's fighters (and their horses).</summary>
        FrameBuffer CreateBuffer();

        /// <summary>Fill <paramref name="into"/> with the world at <paramref name="frame"/> (clamped to the frames there are). Allocation free.</summary>
        void ReadFrame(int frame, FrameBuffer into);
    }

    /// <summary>The ground and what stands on it (the JS renderer's ring, or a plain with its far hills).</summary>
    public sealed class ArenaInfo
    {
        public float HalfX, HalfZ;
        public bool Ring;
        public float GroundY;
        public Color32 Ground, Sky;
        public ArenaFeature[] Features;
        /// <summary>The place the page draws the fight in ("ring", "field", "sarhu": drawn from the page's own tables, <see cref="PlaceSpec"/>); "" for any other, drawn from the features (HRPL v3; older files have none).</summary>
        /// <para>(12-22) By the name it goes by now (PlaceAlias: the old water town is the canal town): whatever the viewer keys to a place reads it here.</para>
        public string Place { get => _place; set => _place = Hacs.Prefs.PlaceAlias.Of(value); }
        private string _place = "";
    }

    public enum FeatureKind : byte
    {
        /// <summary>A flattened dome: centre P0, height P1.y, radius.</summary>
        Dome = 0,
        /// <summary>A cylinder from P0 to P1 of the radius.</summary>
        Bar = 1,
        /// <summary>A box at centre P0, half sizes P1.</summary>
        Box = 2,
    }

    public struct ArenaFeature
    {
        public FeatureKind Kind;
        public Vector3 P0, P1;
        public float Radius;
        public Color32 Colour;
    }

    /// <summary>What a fighter is (does not change in a fight): his look and his horse.</summary>
    public sealed class FighterInfo
    {
        public string Name, Style;
        /// <summary>0 red, 1 blue.</summary>
        public int Corner;
        public Color32 CornerColour;
        /// <summary>Alpha 0: none (the outfit has no such piece).</summary>
        public Color32 Skin, Cloth, Legs, Armour, Helm;
        /// <summary>Head, trunk, upper arm, forearm, thigh, shank, hand, foot, neck: radii in metres.</summary>
        public float[] Radii;
        public HorseInfo Horse;
        /// <summary>What his lofted skin is built from (null: a source without bodies, HRPL v1; he is drawn as G1's figure).</summary>
        public BodyRecord Body;
        /// <summary>What the JS dress code reads of him (HRPL v7's OUTFIT block; null in a file before v7).</summary>
        public DressInputs Dress;
        /// <summary>In a crowd, the fighter whose body he is drawn with (his own index where he is not a crowd man).</summary>
        public int Template;
        /// <summary>In a crowd, the fighter whose crowd BASE block his colouring is cut from: the first with his crowdKey (HRPL v11; his own index before v11, or where he is no crowd man).</summary>
        public int Colouring;
        /// <summary>HRPL v13 (K-ERA): his own face colour as an opaque ARGB, for the viewer to tint the cast skin with; 0: none (and in v12 and before).</summary>
        public uint FaceColor;
    }

    public sealed class HorseInfo
    {
        public Color32 Coat;
        public float Withers;
        public int Capsules, Legs;
        public float[] CapsuleRadii;
        /// <summary>Floats of a frame's horse data: 6 per capsule, 9 per leg, then (<see cref="HasPose"/>) the <see cref="PoseFloats"/> of its pose.</summary>
        public int FloatCount => Capsules * 6 + Legs * 9 + (HasPose ? PoseFloats : 0);

        // ---- slice G7 (HRPL v3, unity/Tools~/horserecord.mjs): what the horse view poses and draws a horse from
        /// <summary>The 16 pose channels of a frame's horse, after its legs: at x, at z, cos yaw, sin yaw, speed, stride, roll, fall, bank, bob, pitch, rock, sunk (metres, radians, cycles), then lame leg + 1, dead, up (as they are).</summary>
        public const int PoseFloats = 16;
        public bool HasPose;
        public int Id;
        public string Breed, Barding, CoatText;
        /// <summary>0 no, 1 yes, 255: unset (horseview.js horseCaparison decides).</summary>
        public int Caparison = 255;
        public bool Robot;
        /// <summary>HRPL v13 (K-ERA): whether the stirrup irons are drawn (false for a rider of an age before the stirrup). True in v12 and before.</summary>
        public bool Stirrups = true;
        public float Gallop = 10f;

        // ---- slice G7b (HRPL v9, unity/Tools~/horsetackrecord.mjs): what the tack and the bard are made from
        /// <summary>horse.corner ('red', 'blue' or ''): the saddle cloth's colour.</summary>
        public string Corner = "";
        /// <summary>horse.finish is an object (mountOf): its style ('fluted', 'etched', 'plain' or ''), and its steel, lace, cloth and gold as colour text (null: none).</summary>
        public bool Finished;
        public string FinishStyle = "";
        public string[] Finish;
        /// <summary>Where the pose floats start in the fighter's horse floats of a frame.</summary>
        public int PoseAt => Capsules * 6 + Legs * 9;
    }

    /// <summary>A weapon standing in a wound: its kind (a key of the JS WEAPONS) and where it is drawn, nine floats as <see cref="FrameBuffer.MainArms"/> holds a held one's (grip, +y, +z; z as drawn).</summary>
    public sealed class LooseWeapon
    {
        public string Kind;
        /// <summary>A flag's cloth (`#rrggbb`), or null.</summary>
        public string Colour;
        /// <summary>Lying on the ground (knocked out, let go, a dead man's) rather than standing in a wound.</summary>
        public bool Dropped;
        /// <summary>1 and the number of the man whose it was, for a lost shield (its middle, its height's way and its face's in <see cref="Arms"/>); 0: a weapon.</summary>
        public int Shield;
        public readonly float[] Arms = new float[9];
    }

    /// <summary>An arrow in the world, in Unity's axes: its point's place, the way it flew, whether it has landed, its length.</summary>
    public sealed class LiveArrow
    {
        public Vector3 At, Flight;
        public bool Landed;
        public float Length;
    }

    /// <summary>A bow being drawn by a fighter: the draw 0..1, the string hand's place (Unity's axes), the bow's handle and length.</summary>
    public sealed class LiveBow
    {
        public int Fighter;
        public float Draw, Handle, Length;
        public Vector3 Hand;
    }

    public sealed class WeaponInfo
    {
        public string Kind;
        public float Radius, Length;
        /// <summary>Alpha 0: the steel's own.</summary>
        public Color32 Colour;
    }

    /// <summary>A shield held in the fight: its kind (a key of the JS SHIELDS) and the paint it takes from its wearer's cloth (alpha 0: its own).</summary>
    public sealed class ShieldInfo
    {
        public string Kind;
        public Color32 Paint;
    }

    public struct FightEvent
    {
        public int Frame;
        public string Kind;
        public int A, B;
        public string Text;
        public Vector3 Point;
        // ---- HRPL v12's IMPACT record (slice FX-A; zeros, and Impact 0, in a file without it): what the page's sparks and hit feel read of the event
        /// <summary>Bits: <see cref="NormalGiven"/>, <see cref="SlideGiven"/>, <see cref="SteelOnSteel"/>, <see cref="DeflectClash"/>, <see cref="BigDeflect"/>, <see cref="Recorded"/> (the file had the record).</summary>
        public byte Impact;
        /// <summary>The meeting's impulse (N s), the edge's energy (J: hitfeel.js hitStrength's), the harm done (a share of the part's health).</summary>
        public float Impulse, Edge, Harm;
        /// <summary>The contact's normal and the blades' slide (Unity axes), where given.</summary>
        public Vector3 Normal, Slide;
        public const int NormalGiven = 1, SlideGiven = 2, SteelOnSteel = 4, DeflectClash = 8, BigDeflect = 16, Recorded = 128;
        public bool Has(int bit) => (Impact & bit) != 0;
    }

    /// <summary>The bits of <see cref="FrameBuffer.Flags"/>.</summary>
    public static class FrameFlags
    {
        public const int Up = 0, Down = 1, Out = 2;
        public static int State(byte flags) => flags & 3;
        public static bool HasMain(byte flags) => (flags & 4) != 0;
        public static bool HasOff(byte flags) => (flags & 8) != 0;
        public static bool HasShield(byte flags) => (flags & 16) != 0;
        public static bool ShieldIsRect(byte flags) => (flags & 32) != 0;
        public static bool Mounted(byte flags) => (flags & 64) != 0;
        public static bool HorseNotUp(byte flags) => (flags & 128) != 0;
    }

    /// <summary>
    /// One frame's poses of every fighter, in arrays the caller owns. Fighter i's particles are
    /// <c>Particles[i * 45 + p * 3 ..+2]</c> for particle p of <c>Hacs.Sim.P</c>; weapons and shields as their names say.
    /// </summary>
    public sealed class FrameBuffer
    {
        public const int ParticleFloats = 45;

        public readonly int FighterCount;
        public readonly byte[] Flags, MainKind, OffKind;
        public readonly float[] Particles;
        /// <summary>Tail xyz, tip xyz of the main hand's weapon (at the right hand while none is held).</summary>
        public readonly float[] Main, Off;
        public readonly float[] ShieldCentre, ShieldNormal, ShieldUp;
        /// <summary>
        /// Where weaponview.js updateArms draws the main hand's and the off hand's weapon (slice G6; a source with <see cref="IFrameSource.HasArms"/>):
        /// nine floats a fighter, the weapon's grip (its origin), its +y (along it) and its +z (the edge's way), each x y z in Unity's axes (the JS
        /// vectors with z as drawn). Where no weapon is held the origin is the right hand and the vectors are zero.
        /// </summary>
        public readonly float[] MainArms, OffArms;
        /// <summary>The way the shield faces (the JS +z with z as drawn), and its index in <see cref="IFrameSource.Shields"/> + 1 (0: none).</summary>
        public readonly float[] ShieldFacing;
        public readonly byte[] ShieldKind;
        /// <summary>Half width, half height of the shield (m).</summary>
        public readonly float[] ShieldHalf;
        /// <summary>Fighter i's horse floats start at <c>HorseOffset[i]</c> (and run <c>HorseOffset[i+1] - HorseOffset[i]</c>).</summary>
        public readonly int[] HorseOffset;
        public readonly float[] Horse;

        /// <summary>The frame the arrays hold (the earlier of a blend's two). A source keeps its own working state per buffer, not here.</summary>
        public int Frame = -1;

        public FrameBuffer(int fighterCount, int[] horseFloats)
        {
            FighterCount = fighterCount;
            Flags = new byte[fighterCount];
            MainKind = new byte[fighterCount];
            OffKind = new byte[fighterCount];
            Particles = new float[fighterCount * ParticleFloats];
            Main = new float[fighterCount * 6];
            Off = new float[fighterCount * 6];
            ShieldCentre = new float[fighterCount * 3];
            ShieldNormal = new float[fighterCount * 3];
            ShieldUp = new float[fighterCount * 3];
            ShieldHalf = new float[fighterCount * 2];
            MainArms = new float[fighterCount * 9];
            OffArms = new float[fighterCount * 9];
            ShieldFacing = new float[fighterCount * 3];
            ShieldKind = new byte[fighterCount];
            HorseOffset = new int[fighterCount + 1];
            for (int i = 0; i < fighterCount; i++) HorseOffset[i + 1] = HorseOffset[i] + horseFloats[i];
            Horse = new float[HorseOffset[fighterCount]];
        }

        public Vector3 Particle(int fighter, int p) =>
            new Vector3(Particles[fighter * ParticleFloats + p * 3], Particles[fighter * ParticleFloats + p * 3 + 1], Particles[fighter * ParticleFloats + p * 3 + 2]);

        /// <summary>This buffer as the blend of <paramref name="a"/> and <paramref name="b"/> (t in 0..1): positions blended, the rest of the earlier frame (the later past halfway).</summary>
        public void Blend(FrameBuffer a, FrameBuffer b, float t)
        {
            FrameBuffer m = t < 0.5f ? a : b;
            System.Array.Copy(m.Flags, Flags, FighterCount);
            System.Array.Copy(m.MainKind, MainKind, FighterCount);
            System.Array.Copy(m.OffKind, OffKind, FighterCount);
            System.Array.Copy(a.ShieldNormal, ShieldNormal, ShieldNormal.Length);
            System.Array.Copy(a.ShieldUp, ShieldUp, ShieldUp.Length);
            System.Array.Copy(m.ShieldHalf, ShieldHalf, ShieldHalf.Length);
            System.Array.Copy(m.ShieldKind, ShieldKind, ShieldKind.Length);
            Lerp(a.MainArms, b.MainArms, MainArms, t);
            Lerp(a.OffArms, b.OffArms, OffArms, t);
            Lerp(a.ShieldFacing, b.ShieldFacing, ShieldFacing, t);
            Lerp(a.Particles, b.Particles, Particles, t);
            Lerp(a.Main, b.Main, Main, t);
            Lerp(a.Off, b.Off, Off, t);
            Lerp(a.ShieldCentre, b.ShieldCentre, ShieldCentre, t);
            Lerp(a.Horse, b.Horse, Horse, t);
            Frame = a.Frame;
        }

        /// <summary>Fighter <paramref name="i"/>'s pose of <paramref name="from"/> (a buffer of the same source) copied into this one: a man held as he was last posed.</summary>
        public void CopyFighter(FrameBuffer from, int i)
        {
            Flags[i] = from.Flags[i];
            MainKind[i] = from.MainKind[i];
            OffKind[i] = from.OffKind[i];
            System.Array.Copy(from.Particles, i * ParticleFloats, Particles, i * ParticleFloats, ParticleFloats);
            System.Array.Copy(from.Main, i * 6, Main, i * 6, 6);
            System.Array.Copy(from.Off, i * 6, Off, i * 6, 6);
            System.Array.Copy(from.ShieldCentre, i * 3, ShieldCentre, i * 3, 3);
            System.Array.Copy(from.ShieldNormal, i * 3, ShieldNormal, i * 3, 3);
            System.Array.Copy(from.ShieldUp, i * 3, ShieldUp, i * 3, 3);
            System.Array.Copy(from.ShieldHalf, i * 2, ShieldHalf, i * 2, 2);
            System.Array.Copy(from.MainArms, i * 9, MainArms, i * 9, 9);
            System.Array.Copy(from.OffArms, i * 9, OffArms, i * 9, 9);
            System.Array.Copy(from.ShieldFacing, i * 3, ShieldFacing, i * 3, 3);
            ShieldKind[i] = from.ShieldKind[i];
            System.Array.Copy(from.Horse, from.HorseOffset[i], Horse, HorseOffset[i], HorseOffset[i + 1] - HorseOffset[i]);
            Frame = from.Frame;
        }

        private static void Lerp(float[] a, float[] b, float[] into, float t)
        {
            for (int i = 0; i < into.Length; i++) into[i] = a[i] + (b[i] - a[i]) * t;
        }
    }
}
