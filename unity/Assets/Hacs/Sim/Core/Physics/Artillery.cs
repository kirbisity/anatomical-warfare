// src/physics/artillery.js (slice C7.5e): guns that stand on the field, served by a crew of men of the battle, and what their shot does.
// ARTILLERY is ArtilleryTable (tables.Artillery: the source's numbers and expressions, checked by bits in Tools~/golden/fire-guns.mjs).
// GUN_PROJECTILES (:381), the module's memo, is world.Memo.Artillery.GunProjectiles.
// The guns' state (world.artillery) is classes of this file, each key in the source literal's order ([JsKeys]). The field census saw
// world.artillery only null (no corpus fight has a gun: scratchpad needs/c7-5e-fire-guns.md), so World holds it as a JsValue: ArtilleryOf
// reads an ArtilleryState made here and throws on anything else (an untyped one a probe loaded) until E4 types it. The events a gun raises
// (cannon, cannonHit, a ball's shot) have keys the census' SimEvent lacks: making one throws. Calls into other slices' code are the
// placeholders at the end, which throw.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>ARTILLERY (artillery.js:41).</summary>
    public sealed class ArtilleryTable
    {
        /// <summary>The Ming jin (斤) in kg (:39 MING_JIN).</summary>
        public const double MingJin = 0.59;

        /// <summary>BALLISTICS.gravity.</summary>
        public readonly double Gravity;
        public readonly ArtilleryTissue Tissue = new ArtilleryTissue();
        public readonly double Iron = 7870;
        public readonly ArtilleryReferenceBall ReferenceBall = new ArtilleryReferenceBall();
        public readonly double Graze = 0.17;
        public readonly double Keep = 0.7;
        public readonly double Bounce = 0.35;
        public readonly double Spent = 40;
        public readonly double Far = 10;
        public readonly double At = 1.2;
        public readonly double PostBack = 0.9;
        public readonly double PostSide = 0.8;
        public readonly double DefendWithin = 2.6;
        public readonly double Pick = 1;
        public readonly double Laid = 0.012;
        public readonly double Lane = 0.6;
        /// <summary>`pieces`, by kind (folangji, dajiangjun).</summary>
        public readonly OrderedMap<string, GunPieceSpec> Pieces = new OrderedMap<string, GunPieceSpec>();

        public ArtilleryTable(double gravity)
        {
            Gravity = gravity;
            Pieces["folangji"] = new GunPieceSpec(
                kg: 150 * MingJin, chambers: 5, ballKg: (150.0 / 125) * MingJin, canister: new GunCanisterSpec(50, 0.014, 0.045),
                velocity: 300, swapSeconds: 8, chargeSeconds: 30, traverse: 0.8, spread: 0.01, muzzleUp: 1, length: 1.6, crew: 2, rounds: 24,
                canisterWithin: 45, range: 300);
            Pieces["dajiangjun"] = new GunPieceSpec(
                kg: 1050 * MingJin, chambers: 3, ballKg: (1050.0 / 125) * MingJin, canister: new GunCanisterSpec(365, ((1050.0 / 125) * MingJin) / 365, 0.05),
                velocity: 330, swapSeconds: 20, chargeSeconds: 60, traverse: 0.08, spread: 0.008, muzzleUp: 0.9, length: 2, crew: 4, rounds: 12,
                canisterWithin: 60, range: 600);
        }
    }

    /// <summary>ARTILLERY.tissue.</summary>
    public sealed class ArtilleryTissue
    {
        public readonly double Density = 1060;
        public readonly double Drag = 0.47;
    }

    /// <summary>ARTILLERY.referenceBall.</summary>
    public sealed class ArtilleryReferenceBall
    {
        public readonly double Kg = 0.025;
        public readonly double Density = 11340;
    }

    /// <summary>A gun of ARTILLERY.pieces, in its keys' order.</summary>
    public sealed class GunPieceSpec
    {
        public readonly double Kg;
        public readonly double Chambers;
        public readonly double BallKg;
        public readonly GunCanisterSpec Canister;
        public readonly double Velocity;
        public readonly double SwapSeconds;
        public readonly double ChargeSeconds;
        public readonly double Traverse;
        public readonly double Spread;
        public readonly double MuzzleUp;
        public readonly double Length;
        public readonly double Crew;
        public readonly double Rounds;
        public readonly double CanisterWithin;
        public readonly double Range;

        public GunPieceSpec(double kg, double chambers, double ballKg, GunCanisterSpec canister, double velocity, double swapSeconds, double chargeSeconds,
            double traverse, double spread, double muzzleUp, double length, double crew, double rounds, double canisterWithin, double range)
        {
            Kg = kg;
            Chambers = chambers;
            BallKg = ballKg;
            Canister = canister;
            Velocity = velocity;
            SwapSeconds = swapSeconds;
            ChargeSeconds = chargeSeconds;
            Traverse = traverse;
            Spread = spread;
            MuzzleUp = muzzleUp;
            Length = length;
            Crew = crew;
            Rounds = rounds;
            CanisterWithin = canisterWithin;
            Range = range;
        }
    }

    /// <summary>A gun's canister: `{ pellets, pelletKg, cone }`.</summary>
    public sealed class GunCanisterSpec
    {
        public readonly double Pellets;
        public readonly double PelletKg;
        public readonly double Cone;

        public GunCanisterSpec(double pellets, double pelletKg, double cone)
        {
            Pellets = pellets;
            PelletKg = pelletKg;
            Cone = cone;
        }
    }

    /// <summary>A gun as a level orders it (createWorld's `artillery` option: `{ kind, at: [x, z], facing: [dx, dz], arc, crew: [ids], load, corner, rounds }`).</summary>
    public sealed class GunOrder
    {
        public string Kind;
        public double[] At;
        /// <summary>Null: undefined.</summary>
        public double[] Facing;
        public double? Arc;
        /// <summary>Null: undefined.</summary>
        public double[] Crew;
        public string Load;
        public string Corner;
        public double? Rounds;
    }

    // ---- the guns' state (the census saw world.artillery only null: see the file's head) -----------------------------------------------------

    /// <summary>`world.artillery` (artillery.js:172 `{ pieces, balls }`).</summary>
    [Engine.JsKeys("pieces,balls")]
    public sealed partial class ArtilleryState
    {
        public List<GunPiece> Pieces;
        public List<GunBall> Balls;
    }

    /// <summary>A gun on the field (artillery.js:165-170); `ground` added by gunServe (:294).</summary>
    [Engine.JsKeys("index,kind,spec,at,facing,arc,bearing,elevation,crew,load,corner,ready,spent,seated,swapping,charging,rounds,mark,markId,pickIn,recoil,shots,hits,kills,firedAt,served,ground")]
    public sealed partial class GunPiece
    {
        public double Index;
        public string Kind;
        /// <summary>ARTILLERY.pieces[kind] itself (the table's object).</summary>
        public GunPieceSpec Spec;
        public double[] At;
        public double Facing;
        public double Arc;
        public double Bearing;
        public double Elevation;
        /// <summary>Fighter ids.</summary>
        public List<double> Crew;
        public string Load;
        public string Corner;
        public double Ready;
        public double Spent;
        public bool Seated;
        public double Swapping;
        public double Charging;
        public double Rounds;
        /// <summary>A point [x, y, z], or null.</summary>
        public double[] Mark;
        /// <summary>A fighter id, or null.</summary>
        public double? MarkId;
        public double PickIn;
        public double Recoil;
        public double Shots;
        public double Hits;
        public double Kills;
        public double FiredAt;
        public double Served;
        [Js(Optional = true)] public double? Ground;
    }

    /// <summary>A ball in the air (artillery.js:362).</summary>
    [Engine.JsKeys("x,v,kg,radius,area,projectile,piece,gunner,kind,passed,done,age")]
    public sealed partial class GunBall
    {
        public double[] X;
        public double[] V;
        public double Kg;
        public double Radius;
        public double Area;
        /// <summary>GUN_PROJECTILES' object for its gun and load: shared by every ball of them.</summary>
        public Projectile Projectile;
        /// <summary>Its gun's index.</summary>
        public double Piece;
        /// <summary>The gunner's id.</summary>
        public double Gunner;
        public string Kind;
        /// <summary>What it has gone through: fighter ids (numbers) and `h<horse id>` (strings).</summary>
        public OrderedSet<JsValue> Passed;
        public bool Done;
        public double Age;
    }

    /// <summary>GUN_PROJECTILES (artillery.js:381): each gun's projectile by `kind:load`. Per world (design 1.5).</summary>
    public sealed class ArtilleryMemo
    {
        public readonly OrderedMap<string, Projectile> GunProjectiles = new OrderedMap<string, Projectile>();
    }

    /// <summary>A ball's radius (m) and frontal area (m²): ballShape's `{ radius, area }`.</summary>
    public readonly struct BallSize
    {
        public readonly double Radius;
        public readonly double Area;

        public BallSize(double radius, double area)
        {
            Radius = radius;
            Area = area;
        }
    }

    /// <summary>tissueLoss's `{ left, kept }`: the energy (J) left in the tissue, and the share the ball keeps.</summary>
    public readonly struct TissueLoss
    {
        public readonly double Left;
        public readonly double Kept;

        public TissueLoss(double left, double kept)
        {
            Left = left;
            Kept = kept;
        }
    }

    public static class Artillery
    {
        // ---- :134 ballShape, :140 tissueLoss, :147 ballReferenceLoss -------------------------------------------------------------------------

        /// <summary>A ball's radius (m) and frontal area (m²) from its mass (iron, or the reference's lead) (:134; private in the source, public for its golden).</summary>
        public static BallSize BallShape(Tables t, double kg, double? density = null)
        {
            double radius = JsMath.Cbrt((3 * kg) / (4 * Math.PI * (density ?? t.Artillery.Iron)));
            return new BallSize(radius, Math.PI * radius * radius);
        }

        /// <summary>The energy (J) a ball of `kg` and `area` with `joules` leaves in `path` m of tissue (and the share it keeps) (:140).</summary>
        public static TissueLoss TissueLossOf(Tables t, double kg, double area, double joules, double path)
        {
            ArtilleryTissue spec = t.Artillery.Tissue;
            double kept = JsMath.Exp((-spec.Density * spec.Drag * area * path) / kg);
            return new TissueLoss(joules * (1 - kept), kept);
        }

        /// <summary>What the reference matchlock ball (the wound table's) leaves along the same path: what the table's figures are for (:147; public for its golden).</summary>
        public static double BallReferenceLoss(Tables t, double path)
        {
            ArtilleryReferenceBall spec = t.Artillery.ReferenceBall;
            double area = BallShape(t, spec.Kg, spec.Density).Area;
            return TissueLossOf(t, spec.Kg, area, t.Weapons.Matchlock.Energy ?? double.NaN, path).Left;
        }

        // ---- :157 createArtillery ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The world's guns from a level's `artillery`, or null for none (:157). Each crew man is marked to his gun (`gunCrew`). createWorld
        /// (physics.js:2515, C7.1's) puts the result on world.artillery (as JsValue.OfObject).
        /// </summary>
        public static ArtilleryState CreateArtillery(World world, IReadOnlyList<GunOrder> pieces)
        {
            if (pieces == null || pieces.Count == 0) return null;
            var made = new List<GunPiece>(pieces.Count);
            for (int index = 0; index < pieces.Count; index += 1)
            {
                GunOrder piece = pieces[index];
                GunPieceSpec spec = PieceSpecOf(world.Tables, piece.Kind);
                double facing = JsMath.Atan2(ElementOr(piece.Facing, 1, 0), ElementOr(piece.Facing, 0, 1));
                var crew = new List<double>();
                if (piece.Crew != null) for (int i = 0; i < piece.Crew.Length; i += 1) if (JsObj.At(world.Fighters, piece.Crew[i]) != null) crew.Add(piece.Crew[i]);
                for (int i = 0; i < crew.Count; i += 1) SetGunCrew(JsObj.At(world.Fighters, crew[i]), index);
                Fighter first = crew.Count > 0 ? JsObj.At(world.Fighters, crew[0]) : null;
                made.Add(new GunPiece
                {
                    Index = index, Kind = piece.Kind, Spec = spec, At = (double[])piece.At.Clone(), Facing = facing, Arc = piece.Arc ?? Math.PI, Bearing = facing, Elevation = 0,
                    Crew = crew, Load = piece.Load ?? "auto", Corner = piece.Corner ?? first?.Corner ?? "red",
                    // Chambers charged and waiting, spent ones to charge again, one in the breech (charged) or not.
                    Ready = spec.Chambers - 1, Spent = 0, Seated = true, Swapping = 0, Charging = 0, Rounds = (piece.Rounds ?? spec.Rounds) - spec.Chambers,
                    Mark = null, MarkId = null, PickIn = 0, Recoil = 0, Shots = 0, Hits = 0, Kills = 0, FiredAt = double.NegativeInfinity, Served = 0,
                });
            }
            return new ArtilleryState { Pieces = made, Balls = new List<GunBall>() };
        }

        /// <summary>`ARTILLERY.pieces[kind]`: null (undefined) for a kind it has not.</summary>
        private static GunPieceSpec PieceSpecOf(Tables t, string kind) => kind != null && t.Artillery.Pieces.TryGetValue(kind, out GunPieceSpec spec) ? spec : null;

        /// <summary>`array?.[index] ?? fallback`.</summary>
        private static double ElementOr(double[] array, int index, double fallback) => array != null && index < array.Length ? array[index] : fallback;

        // ---- :176 crewFit, :179 postOf, :189 gunCrewAt, :194 atGun, :205 serveGun ------------------------------------------------------------

        /// <summary>Whether a crew man is fit to serve: on his feet, not broken, not off the field (:176; public for its golden).</summary>
        public static bool CrewFit(Fighter fighter) => fighter != null && fighter.State == FighterStates.Up && fighter.Panicked != true && fighter.Fled != true && fighter.Crawling != true;

        /// <summary>His post at his gun, [x, z]: behind its breech, each man in turn to one side or the other and further back (:179).</summary>
        public static double[] PostOf(Tables t, GunPiece piece, Fighter fighter)
        {
            ArtilleryTable spec = t.Artillery;
            double slot = Js.Max(0, IndexOf(piece.Crew, fighter.Id));
            double back = spec.PostBack * (1 + Math.Floor(slot / 2) * 0.6);
            double side = (slot % 2 != 0 ? 1 : -1) * spec.PostSide;
            double dir0 = JsMath.Cos(piece.Bearing);
            double dir1 = JsMath.Sin(piece.Bearing);
            return new[] { piece.At[0] - dir0 * back - dir1 * side, piece.At[1] - dir1 * back + dir0 * side };
        }

        /// <summary>The crew men standing at their gun now (:189; public for its golden).</summary>
        public static List<Fighter> GunCrewAt(World world, GunPiece piece)
        {
            var men = new List<Fighter>();
            for (int i = 0; i < piece.Crew.Count; i += 1)
            {
                Fighter fighter = JsObj.At(world.Fighters, piece.Crew[i]);
                if (CrewFit(fighter) && JsMath.Hypot(fighter.Root[0] - PostOf(world.Tables, piece, fighter)[0], fighter.Root[1] - PostOf(world.Tables, piece, fighter)[1]) < world.Tables.Artillery.At) men.Add(fighter);
            }
            return men;
        }

        /// <summary>Whether a crew man stays with his gun: it has charges left, and no enemy is on him (:194).</summary>
        public static bool AtGun(World world, Fighter fighter)
        {
            GunPiece piece = PieceOf(world, fighter);
            if (piece == null || piece.Rounds + piece.Ready + (piece.Seated ? 1 : 0) <= 0) return false;
            for (int i = 0; i < world.Fighters.Count; i += 1)
            {
                Fighter other = world.Fighters[i];
                if (other.Corner != fighter.Corner && other.Corner != "grey" && other.State == FighterStates.Up && other.Fled != true
                    && JsMath.Hypot(other.Root[0] - fighter.Root[0], other.Root[1] - fighter.Root[1]) < world.Tables.Artillery.DefendWithin) return false;
            }
            return true;
        }

        /// <summary>`world.artillery?.pieces[fighter.gunCrew]`.</summary>
        private static GunPiece PieceOf(World world, Fighter fighter)
        {
            ArtilleryState artillery = ArtilleryOf(world);
            if (artillery == null) return null;
            double? crew = GunCrewOf(fighter);
            return crew == null ? null : JsObj.At(artillery.Pieces, crew.Value);
        }

        /// <summary>
        /// A crew man's own think (ai.js, before his fighting) (:205): with no enemy on him, he goes to his post at the gun and stands there
        /// serving it. Returns whether he did (his think is done), or false (he fights as any man: an enemy come within `defendWithin` m, or
        /// his gun gone).
        /// </summary>
        public static bool ServeGun(World world, Fighter fighter)
        {
            if (!AtGun(world, fighter)) return false;
            GunPiece piece = PieceOf(world, fighter);
            double[] post = PostOf(world.Tables, piece, fighter);
            double apart = JsMath.Hypot(post[0] - fighter.Root[0], post[1] - fighter.Root[1]);
            fighter.Punch = null;
            if (apart > world.Tables.Artillery.At * 0.6)
            {
                fighter.GoTo = new[] { post[0], 0, post[1] };
                fighter.Move = 1;
                fighter.Running = apart > 4;
            }
            else
            {
                fighter.GoTo = null;
                fighter.Move = 0;
                fighter.FaceAt = new FaceAt { At = new[] { piece.At[0] + JsMath.Cos(piece.Bearing) * 5, 1, piece.At[1] + JsMath.Sin(piece.Bearing) * 5 }, Until = world.Time + 0.5 };
            }
            return true;
        }

        // ---- :224 gunMarkIn, :234 gunMuzzle, :242 gunInArc, :249 gunPickMark ------------------------------------------------------------------

        /// <summary>The point to lay on in a man: his chest, or if the works hide it, his head; null if neither can be hit from the muzzle (:224).</summary>
        private static double[] GunMarkIn(World world, double[] muzzle, Fighter fighter, ScreenMissile missile)
        {
            for (int k = 0; k < 2; k += 1)
            {
                int part = k == 0 ? P.Neck : P.Head;
                double up = k == 0 ? -0.25 : 0;
                double[] mark = Point(fighter.X, part);
                mark[1] += up;
                ScreenHit screen = ScreenOnPath(world, muzzle, mark, missile);
                if (!(screen != null && screen.Stops)) return mark;
            }
            return null;
        }

        /// <summary>The gun's muzzle, laid on `bearing` (rad in the floor, from +x toward +z) and `elevation` (:234; null: the piece's own; public for its golden).</summary>
        public static double[] GunMuzzle(GunPiece piece, double? bearing = null, double? elevation = null)
        {
            double b = bearing ?? piece.Bearing;
            double e = elevation ?? piece.Elevation;
            double ground = piece.Ground ?? 0;
            GunPieceSpec spec = piece.Spec;
            double flat = JsMath.Cos(e) * spec.Length * 0.5;
            return new[] { piece.At[0] + JsMath.Cos(b) * flat, ground + spec.MuzzleUp + JsMath.Sin(e) * spec.Length * 0.5, piece.At[1] + JsMath.Sin(b) * flat };
        }

        /// <summary>Within the gun's arc (rad either side of where it faces) (:242; public for its golden).</summary>
        public static bool GunInArc(GunPiece piece, double bearing) =>
            Math.Abs(JsMath.Atan2(JsMath.Sin(bearing - piece.Facing), JsMath.Cos(bearing - piece.Facing))) <= piece.Arc;

        /// <summary>gunPickMark's best: `{ score, enemy, mark, apart }`.</summary>
        private sealed class PickedMark
        {
            public double Score;
            public Fighter Enemy;
            public double[] Mark;
            public double Apart;
        }

        /// <summary>
        /// The gun's mark (:249): of the enemy on their feet within its range and arc whose chest or head its ball can reach (the works not in
        /// the way) and with none of its own men within `lane` m of the line short of him, the one with the most of his men along the line
        /// beyond him (a ball goes on through a file; canister spreads into a knot), the nearer first.
        /// </summary>
        private static PickedMark GunPickMark(World world, GunPiece piece)
        {
            GunPieceSpec spec = piece.Spec;
            double[] muzzle = GunMuzzle(piece);
            BallSize ball = BallShape(world.Tables, spec.BallKg);
            var missile = new ScreenMissile { Area = ball.Area, Joules = 0.5 * spec.BallKg * JsMath.Pow(spec.Velocity, 2) };
            PickedMark best = null;
            for (int e = 0; e < world.Fighters.Count; e += 1)
            {
                Fighter enemy = world.Fighters[e];
                if (enemy.Corner == piece.Corner || enemy.Corner == "grey" || enemy.State != FighterStates.Up || enemy.Fled == true || enemy.Dormant == true || enemy.Hidden == true) continue;
                double dx = enemy.Root[0] - piece.At[0];
                double dz = enemy.Root[1] - piece.At[1];
                double apart = JsMath.Hypot(dx, dz);
                if (apart > spec.Range || apart < 1.5 || !GunInArc(piece, JsMath.Atan2(dz, dx))) continue;
                double[] mark = GunMarkIn(world, muzzle, enemy, missile);
                if (mark == null) continue;
                double way0 = dx / apart;
                double way1 = dz / apart;
                bool fouled = false;
                double file = 0;
                for (int o = 0; o < world.Fighters.Count; o += 1)
                {
                    Fighter other = world.Fighters[o];
                    if (other == enemy || other.State == FighterStates.Out || other.Fled == true) continue;
                    double ox = other.Root[0] - piece.At[0];
                    double oz = other.Root[1] - piece.At[1];
                    double along = ox * way0 + oz * way1;
                    double off = Math.Abs(ox * way1 - oz * way0);
                    if (other.Corner == piece.Corner)
                    {
                        if (along > 0.5 && along < apart + 1 && off < world.Tables.Artillery.Lane && IndexOf(piece.Crew, other.Id) < 0) fouled = true;
                    }
                    else if (other.State == FighterStates.Up && along > apart && off < 0.6 + (along - apart) * spec.Canister.Cone) file += 1;
                }
                if (fouled) continue;
                double score = file - apart / 1000;
                if (best == null || score > best.Score) best = new PickedMark { Score = score, Enemy = enemy, Mark = mark, Apart = apart };
            }
            return best;
        }

        // ---- :284 stepArtillery, :291 gunServe -----------------------------------------------------------------------------------------------

        /// <summary>physics.js:5230 `if (world.artillery) stepArtillery(world, dt)`: the Artillery phase, its guard included.</summary>
        public static void Phase(World world, double dt)
        {
            if (Truthy(world.Artillery)) StepArtillery(world, dt);
        }

        /// <summary>Each step: every gun served (laid, fired, its chambers swapped and charged), and every ball in the air flown (:284).</summary>
        public static void StepArtillery(World world, double dt)
        {
            ArtilleryState artillery = ArtilleryOf(world);
            if (artillery == null) return;
            for (int i = 0; i < artillery.Pieces.Count; i += 1) GunServe(world, artillery.Pieces[i], dt);
            if (artillery.Balls.Count > 0) GunFlyBalls(world, dt);
        }

        private static void GunServe(World world, GunPiece piece, double dt)
        {
            GunPieceSpec spec = piece.Spec;
            object works = WorksOf(world.Arena);
            piece.Ground = works != null ? ReliefAt(works, piece.At[0], piece.At[1]) : 0;
            piece.Recoil = Js.Max(0, piece.Recoil - dt * 0.5);
            List<Fighter> men = GunCrewAt(world, piece);
            piece.Served = men.Count;
            if (men.Count == 0) return;
            // The chambers: a spent one in the breech is swapped for a charged one; a man to spare charges the spent ones.
            if (!piece.Seated && piece.Ready > 0)
            {
                piece.Swapping += dt;
                if (piece.Swapping >= spec.SwapSeconds)
                {
                    piece.Swapping = 0;
                    piece.Seated = true;
                    piece.Ready -= 1;
                }
            }
            double loaders = men.Count - (!piece.Seated && piece.Ready > 0 ? 1 : 0);
            if (piece.Spent > 0 && piece.Rounds > 0 && loaders > 0)
            {
                piece.Charging += dt;
                if (piece.Charging >= spec.ChargeSeconds)
                {
                    piece.Charging = 0;
                    piece.Spent -= 1;
                    piece.Rounds -= 1;
                    piece.Ready += 1;
                }
            }
            // Laying: on the mark, turned at its rate.
            piece.PickIn -= dt;
            if (piece.PickIn <= 0)
            {
                piece.PickIn = world.Tables.Artillery.Pick;
                PickedMark picked = GunPickMark(world, piece);
                piece.Mark = picked?.Mark;
                piece.MarkId = picked?.Enemy.Id;
            }
            else if (piece.MarkId != null)
            {
                Fighter enemy = JsObj.At(world.Fighters, piece.MarkId.Value);
                if (enemy.State != FighterStates.Up) piece.Mark = null;
            }
            if (piece.Mark == null) return;
            double[] muzzle = GunMuzzle(piece);
            double dx = piece.Mark[0] - piece.At[0];
            double dz = piece.Mark[2] - piece.At[1];
            double wanted = JsMath.Atan2(dz, dx);
            double turn = JsMath.Atan2(JsMath.Sin(wanted - piece.Bearing), JsMath.Cos(wanted - piece.Bearing));
            double rate = spec.Traverse * Js.Min(1, men.Count / Js.Max(1, spec.Crew - 1));
            piece.Bearing += Js.Sign(turn) * Js.Min(Math.Abs(turn), rate * dt);
            // Elevation: on the mark, with its ball's drop over the flight (the quoin is quick; ballistics.js holdover, the drag's included).
            double flat = JsMath.Hypot(piece.Mark[0] - muzzle[0], piece.Mark[2] - muzzle[2]);
            piece.Elevation = JsMath.Atan2(piece.Mark[1] - muzzle[1], flat) + Ballistics.Holdover(world.Tables.Ballistics, GunProjectile(world.Tables, world.Memo, piece, "ball"), flat);
            // (Laid, but not fired in the fight's first seconds: command.js keepOrders `openingHoldUntil`.)
            if (!piece.Seated || Math.Abs(turn) > world.Tables.Artillery.Laid || world.Time < (world.OpeningHoldUntil ?? 0)) return;
            FirePiece(world, piece, men[0]);
        }

        // ---- :346 firePiece, :376 gunProjectile ----------------------------------------------------------------------------------------------

        /// <summary>The gun goes off: its ball or its canister into the air, its chamber spent, its kick (:346). `load` null: the piece's own choice.</summary>
        public static void FirePiece(World world, GunPiece piece, Fighter gunner, string load = null)
        {
            GunPieceSpec spec = piece.Spec;
            Rng random = world.Rng;
            double apart = piece.Mark != null ? JsMath.Hypot(piece.Mark[0] - piece.At[0], piece.Mark[2] - piece.At[1]) : double.PositiveInfinity;
            string kind = load ?? (piece.Load == "auto" ? (apart <= spec.CanisterWithin ? "canister" : "ball") : piece.Load);
            double[] muzzle = GunMuzzle(piece);
            double bearing = piece.Bearing + Gauss(random) * spec.Spread;
            double elevation = piece.Elevation + Gauss(random) * spec.Spread;
            double balls = kind == "canister" ? spec.Canister.Pellets : 1;
            double kg = kind == "canister" ? spec.Canister.PelletKg : spec.BallKg;
            BallSize shape = BallShape(world.Tables, kg);
            Projectile projectile = GunProjectile(world.Tables, world.Memo, piece, kind);
            ArtilleryState artillery = ArtilleryOf(world);
            for (int k = 0; k < balls; k += 1)
            {
                double[] dir = kind == "canister" ? Aim(bearing + Gauss(random) * spec.Canister.Cone, elevation + Gauss(random) * spec.Canister.Cone) : Aim(bearing, elevation);
                artillery.Balls.Add(new GunBall
                {
                    X = (double[])muzzle.Clone(), V = V3.Scale(dir, spec.Velocity), Kg = kg, Radius = shape.Radius, Area = shape.Area, Projectile = projectile,
                    Piece = piece.Index, Gunner = gunner.Id, Kind = kind, Passed = new OrderedSet<JsValue>(), Done = false, Age = 0,
                });
            }
            piece.Seated = false;
            piece.Spent += 1;
            piece.Shots += 1;
            piece.FiredAt = world.Time;
            piece.Recoil = 1;
            world.Events.Add(CannonEvent(world.Time, piece.Index, piece.Kind, kind, gunner.Id, piece.MarkId, muzzle, Aim(piece.Bearing, piece.Elevation), kind == "canister" ? "fires canister" : "fires a ball"));
            if (EarOf(world)) SoundEvent(world, "shot", muzzle, "matchlock", piece.Kind, gunner.Id);
            // (The horses near it start at it, further off than at a hand gun's: physics/mounted.js startleHorses.)
            StartleHorses(world, muzzle, world.Tables.Config.World.Mount.Gunfire.Cannon, gunner);
        }

        /// <summary>firePiece's `gauss`: a normal draw (Box-Muller), two of the world's draws in this order.</summary>
        private static double Gauss(Rng random) => JsMath.Sqrt(-2 * JsMath.Log(1 - random.Next() * 0.999999)) * JsMath.Cos(2 * Math.PI * random.Next());

        /// <summary>firePiece's `aim`: the unit direction of a bearing and an elevation.</summary>
        private static double[] Aim(double bearing, double elevation) =>
            new[] { JsMath.Cos(elevation) * JsMath.Cos(bearing), JsMath.Sin(elevation), JsMath.Cos(elevation) * JsMath.Sin(bearing) };

        /// <summary>
        /// What a piece's ball or canister ball flies as (physics/ballistics.js): an iron sphere of its weight, at its velocity (:376; public for
        /// its golden). Made once per world for each `kind:load` (GUN_PROJECTILES): every ball of it holds the one object.
        /// </summary>
        public static Projectile GunProjectile(Tables t, MemoTables memo, GunPiece piece, string kind)
        {
            GunPieceSpec spec = piece.Spec;
            double kg = kind == "canister" ? spec.Canister.PelletKg : spec.BallKg;
            OrderedMap<string, Projectile> projectiles = memo.Artillery.GunProjectiles;
            string key = piece.Kind + ":" + kind;
            if (!projectiles.TryGetValue(key, out Projectile projectile) || projectile == null)
                projectiles[key] = projectile = new Projectile { Kg = kg, Area = BallShape(t, kg).Area, Velocity = spec.Velocity, Curve = "sphere" };
            return projectile;
        }

        // ---- :384 gunFlyBalls ----------------------------------------------------------------------------------------------------------------

        /// <summary>A thing a ball meets on its way this step: its share of the way and what it is.</summary>
        private sealed class Meeting
        {
            public double S;
            public string What;
        }

        /// <summary>Every ball in the air: drag and gravity, then what it meets on this step's way, nearest first, until it is spent (:384).</summary>
        private static void GunFlyBalls(World world, double dt)
        {
            ArtilleryTable spec = world.Tables.Artillery;
            ArtilleryState artillery = ArtilleryOf(world);
            object works = WorksOf(world.Arena);
            for (int i = 0; i < artillery.Balls.Count; i += 1)
            {
                GunBall ball = artillery.Balls[i];
                if (ball.Done) continue;
                ball.Age += dt;
                // The air's drag (dv = −(ρ Cd A / 2m) v² dt, Cd the sphere's at its Mach number) and gravity: physics/ballistics.js.
                Ballistics.FlightStep(world.Tables.Ballistics, ball.Projectile, ball.V, dt);
                double[] from = ball.X;
                double[] to = V3.Add(ball.X, V3.Scale(ball.V, dt));
                // What it meets on the way, one thing at a time (a man, then the man behind him, all in this step's flight).
                for (int guard = 0; guard < 12 && !ball.Done; guard += 1)
                {
                    double joules = 0.5 * ball.Kg * V3.Dot(ball.V, ball.V);
                    BodyHit body = BallBodyOnPath(world, ball, from, to);
                    HorseHit horse = HorseOnPath(world, null, from, to);
                    ScreenHit screen = ScreenOnPath(world, from, to, new ScreenMissile { Area = ball.Area, Joules = joules });
                    double? ground = BallGroundOnPath(works, from, to);
                    var firsts = new List<Meeting>(4);
                    if (body != null) firsts.Add(new Meeting { S = body.S, What = "body" });
                    if (horse != null && !ball.Passed.Contains(JsValue.Of("h" + Js.NumberToString(horse.Horse.Id)))) firsts.Add(new Meeting { S = horse.S, What = "horse" });
                    if (screen != null) firsts.Add(new Meeting { S = screen.S, What = "screen" });
                    if (ground != null) firsts.Add(new Meeting { S = ground.Value, What = "ground" });
                    Js.StableSort(firsts, (a, b) => a.S - b.S);
                    if (firsts.Count == 0) break;
                    Meeting first = firsts[0];
                    double[] at = V3.Lerp(from, to, first.S);
                    if (first.What == "body") BallInBody(world, ball, body, at);
                    else if (first.What == "horse") BallInHorse(world, ball, horse);
                    else if (first.What == "screen")
                    {
                        world.Screened += 1;
                        if (screen.Stops)
                        {
                            ball.Done = true;
                            world.Events.Add(CannonHitEvent(world.Time, ball.Piece, "works", at, "into the wall"));
                        }
                        else ball.V = V3.Scale(ball.V, JsMath.Sqrt(screen.Left / joules));
                    }
                    else BallGraze(world.Tables, ball, at, works);
                    // On from where it met it, the rest of this step's way at the speed it has now.
                    double rest = (1 - first.S) * dt;
                    from = V3.Add(at, V3.Scale(ball.V, 1e-4));
                    to = V3.Add(from, V3.Scale(ball.V, rest));
                    if (V3.Length(ball.V) < spec.Spent) ball.Done = true;
                }
                ball.X = to;
                if (Math.Abs(ball.X[0]) > world.Arena.HalfX + spec.Far || Math.Abs(ball.X[2]) > world.Arena.HalfZ + spec.Far || ball.X[1] < -1 || ball.Age > 6) ball.Done = true;
            }
            if (artillery.Balls.Count > 256)
            {
                bool every = true;
                for (int index = 0; index < artillery.Balls.Count && every; index += 1) every = index > 64 || artillery.Balls[index].Done;
                if (every)
                {
                    var flying = new List<GunBall>();
                    for (int index = 0; index < artillery.Balls.Count; index += 1) if (!artillery.Balls[index].Done) flying.Add(artillery.Balls[index]);
                    artillery.Balls = flying;
                }
            }
        }

        /// <summary>Where on the way (share) the ball comes down to the ground (the relief there), or null (:427; works null: the flat floor; public for its golden).</summary>
        public static double? BallGroundOnPath(object works, double[] from, double[] to)
        {
            if (Below(works, from, to, 1) > 0) return null;
            if (Below(works, from, to, 0) <= 0) return 0;
            double low = 0;
            double high = 1;
            for (int k = 0; k < 10; k += 1)
            {
                double middle = (low + high) / 2;
                if (Below(works, from, to, middle) > 0) low = middle;
                else high = middle;
            }
            return high;
        }

        /// <summary>ballGroundOnPath's `below(s)`: the height over the relief at a share of the way (the point worked out twice, as the source does).</summary>
        private static double Below(object works, double[] from, double[] to, double s) => V3.Lerp(from, to, s)[1] - FloorOf(works, V3.Lerp(from, to, s));

        /// <summary>ballGroundOnPath's `floor(p)`.</summary>
        private static double FloorOf(object works, double[] p) => works != null ? ReliefAt(works, p[0], p[2]) : 0;

        /// <summary>The ball at the ground: a graze (shallow: it bounds on, slower) or buried (steep) (:443; works null: the flat floor; public for its golden).</summary>
        public static void BallGraze(Tables t, GunBall ball, double[] at, object works)
        {
            ArtilleryTable spec = t.Artillery;
            double flat = JsMath.Hypot(ball.V[0], ball.V[2]);
            double slant = JsMath.Atan2(-ball.V[1], flat);
            if (slant > spec.Graze || flat < spec.Spent)
            {
                ball.Done = true;
                return;
            }
            ball.V = new[] { ball.V[0] * spec.Keep, Math.Abs(ball.V[1]) * spec.Bounce + 0.01, ball.V[2] * spec.Keep };
            ball.X = at;
            ball.X[1] = (works != null ? ReliefAt(works, at[0], at[2]) : 0) + 0.01;
        }

        // ---- :460 ballBodyOnPath, :495 ballInBody, :526 ballInHorse --------------------------------------------------------------------------

        /// <summary>ballBodyOnPath's `{ s, fighter, path, part, offAxis, alongPart }`.</summary>
        private sealed class BodyHit
        {
            public double S;
            public Fighter Fighter;
            public double Path;
            public CapsuleCacheList Part;
            public double OffAxis;
            public double AlongPart;
        }

        /// <summary>
        /// The first man on the ball's way not yet gone through, with every part of him it passes through on this line (:460): { s (share of
        /// the way to the first), fighter, path (m of him it goes through), part (the capsule it goes through most of), offAxis, alongPart }.
        /// </summary>
        private static BodyHit BallBodyOnPath(World world, GunBall ball, double[] from, double[] to)
        {
            double length = V3.Length(V3.Sub(to, from));
            if (length < 1e-9) return null;
            double[] along = V3.Scale(V3.Sub(to, from), 1 / length);
            BodyHit best = null;
            for (int o = 0; o < world.Fighters.Count; o += 1)
            {
                Fighter other = world.Fighters[o];
                if (ball.Passed.Contains(JsValue.Of(other.Id)) || other.Dormant == true || other.Fled == true) continue;
                double[] hips = Point(other.X, P.Pelvis);
                double t = Js.Max(0, Js.Min(length, V3.Dot(V3.Sub(hips, from), along)));
                if (V3.Length(V3.Sub(hips, V3.Add(from, V3.Scale(along, t)))) > 1.6) continue;
                double first = double.PositiveInfinity;
                double path = 0;
                CapsuleCacheList part = null;
                double most = 0;
                double offAxis = 1;
                double alongPart = 0;
                List<CapsuleCacheList> parts = Capsules(other);
                for (int c = 0; c < parts.Count; c += 1)
                {
                    CapsuleCacheList capsule = parts[c];
                    Closest meet = ClosestBetween(from, to, Point(other.X, (int)capsule.A), Point(other.X, (int)capsule.B));
                    double miss = V3.Length(V3.Sub(meet.OnFirst, meet.OnSecond));
                    double reach = capsule.Radius + ball.Radius;
                    if (miss > reach) continue;
                    // The chord of the part the ball's middle crosses (a ball grazing it cuts the less of it).
                    double chord = 2 * JsMath.Sqrt(reach * reach - miss * miss) * (capsule.Radius / reach);
                    double s = Js.Max(0, meet.S - JsMath.Sqrt(reach * reach - miss * miss) / length);
                    first = Js.Min(first, s);
                    path += chord;
                    if (chord > most)
                    {
                        most = chord;
                        part = capsule;
                        offAxis = miss / reach;
                        alongPart = meet.T;
                    }
                }
                if (part == null) continue;
                if (best == null || first < best.S) best = new BodyHit { S = first, Fighter = other, Path = path, Part = part, OffAxis = offAxis, AlongPart = alongPart };
            }
            return best;
        }

        /// <summary>The ball through a man (:495): what it leaves in him by his path through it and what his armour takes; the wound; on through.</summary>
        private static void BallInBody(World world, GunBall ball, BodyHit body, double[] at)
        {
            Tables t = world.Tables;
            Fighter victim = body.Fighter;
            ball.Passed.Add(JsValue.Of(victim.Id));
            double joules = 0.5 * ball.Kg * V3.Dot(ball.V, ball.V);
            string key = body.Part.Key;
            string region = Weapons.BulletRegion(key);
            // His armour over that part takes what it is proof against (its rated round's energy, as bulletProof reads it) first.
            // (Over a limb, never proved, a pistol round's worth: bulletRatingAt.)
            double gunEnergy = t.Weapons.Gun.Energy;
            double rating = Js.Max(Weapons.BulletRatingAt(t, JsObj.At(t.Outfits.Outfits, OutfitKindOf(world, victim)), region) ?? gunEnergy, gunEnergy);
            object proof = victim.Body.Gear.Protection.Bullet?.Get(region);
            double armour = Js.Min(joules, (proof is double rated ? rated : 0) * rating);
            TissueLoss loss = TissueLossOf(t, ball.Kg, ball.Area, joules - armour, body.Path);
            double left = Js.Max(0, joules - armour - loss.Left);
            double speedBefore = JsMath.Sqrt((2 * joules) / ball.Kg);
            double speedAfter = JsMath.Sqrt((2 * left) / ball.Kg);
            ball.V = V3.Scale(ball.V, speedAfter / Js.Max(1e-9, speedBefore));
            GunPiece piece = JsObj.At(ArtilleryOf(world).Pieces, ball.Piece);
            Fighter gunner = JsObj.At(world.Fighters, ball.Gunner);
            if (victim.State == FighterStates.Out) return;
            // The wound: the matchlock ball's, as many times over as this one left more energy in him along the same path.
            double share = loss.Left / Js.Max(1, BallReferenceLoss(t, body.Path));
            WeaponShot matchlock = t.Weapons.Matchlock;
            var shot = new GunShot
            {
                Energy = joules, Lethal = Scaled(matchlock.Lethal, share), Bleed = Scaled(matchlock.Bleed, share), LimbBreak = 1, Impulse = ball.Kg * (speedBefore - speedAfter),
                KilledBy = ball.Kind == "canister" ? "cut down by canister" : "struck by a cannon ball",
            };
            SimEvent ev = GunShotEvent(world.Time, gunner.Id, victim.Id, piece.Kind, ball.Kind, (double[])ball.X.Clone(), at, key, V3.Scale(V3.Normalize(ball.V), -1), joules, loss.Left, armour, body.Path, left / Js.Max(1e-9, joules));
            world.Events.Add(ev);
            bool wasUp = victim.State != FighterStates.Out;
            BulletHit(world, gunner, victim, body.Part, key, at, body.OffAxis, body.AlongPart, V3.Normalize(AnyNonZero(ball.V) ? ball.V : new double[] { 1, 0, 0 }), ev, shot);
            piece.Hits += 1;
            if (wasUp && victim.State == FighterStates.Out) piece.Kills += 1;
        }

        /// <summary>`ball.v.some((value) => value !== 0)`.</summary>
        private static bool AnyNonZero(double[] v)
        {
            for (int i = 0; i < v.Length; i += 1) if (v[i] != 0) return true;
            return false;
        }

        /// <summary>ballInBody's `scaled(table)`: each of a table's figures times `share`, in its keys' order.</summary>
        private static OrderedMap<string, double> Scaled(TableRecord table, double share)
        {
            var scaled = new OrderedMap<string, double>(jsObjectKeys: true);
            for (int i = 0; i < table.Keys.Count; i += 1) scaled[table.Keys[i]] = Figure(table, table.Keys[i]) * share;
            return scaled;
        }

        /// <summary>`table[key]` of a table of figures: NaN (undefined in arithmetic) where it has none.</summary>
        private static double Figure(TableRecord table, string key) => table?.Get(key) is double value ? value : double.NaN;

        /// <summary>
        /// The ball through a horse (half a metre of its body: its chest or barrel): what it leaves in it, its harm; on through (:526). `hit` is
        /// horseOnPath's (ranged.js, C7.5c).
        /// </summary>
        private static void BallInHorse(World world, GunBall ball, HorseHit hit)
        {
            Tables t = world.Tables;
            ball.Passed.Add(JsValue.Of("h" + Js.NumberToString(hit.Horse.Id)));
            double joules = 0.5 * ball.Kg * V3.Dot(ball.V, ball.V);
            TissueLoss loss = TissueLossOf(t, ball.Kg, ball.Area, joules, 0.5);
            ball.V = V3.Scale(ball.V, JsMath.Sqrt(Js.Max(0, joules - loss.Left) / Js.Max(1e-9, joules)));
            // (missileInHorse's ball leaves its `horseShare` of what it is given: it is given what this one left, over that share.)
            // Its wound as ballInBody's: the matchlock ball's, as many times over as it left more energy than that ball along the
            // same path. Through a leg it breaks the bone with that ball's `limbBreak` chance so many times over (a round shot, always).
            double share = loss.Left / Js.Max(1, BallReferenceLoss(t, 0.5));
            Horse horse = hit.Horse;
            bool wasUp = horse.State == "up";
            WeaponShot matchlock = t.Weapons.Matchlock;
            MissileInHorse(world, JsObj.At(world.Fighters, ball.Gunner), hit, V3.Normalize(ball.V), loss.Left / t.Weapons.Arrow.HorseShare, false, Js.Min(1, (matchlock.LimbBreak ?? double.NaN) * share));
            // And the man's lethal share there (MATCHLOCK.lethal), as much less as the horse's part outweighs the man's (bulletHit's
            // `scale`): one wound past what drops a man (1) drops the horse at once, its barrel or chest torn open, its head smashed.
            // (Not summed over wounds: a matchlock ball leaves ~0.3 of it in the barrel, and a horse runs on with several.)
            string part = hit.Capsule.Part;
            string region = part == "legs" ? "limb" : part == "head" ? "head" : "torso";
            string manPart = part == "legs" ? "lShank" : part == "head" ? "head" : "trunk";
            double lethal = Figure(matchlock.Lethal, region) * share * (BulletReferenceMass(manPart) / (horse.Mass * hit.Capsule.Mass));
            if (wasUp && lethal >= 1 && !HorseMachine(horse)) BringDown(world, horse, ball.Kind == "canister" ? "cut down by canister" : "struck by a cannon ball");
        }

        // ---- the source's small reads ----------------------------------------------------------------------------------------------------------

        /// <summary>`list.indexOf(id)` over a list of ids.</summary>
        private static double IndexOf(List<double> ids, double id)
        {
            for (int i = 0; i < ids.Count; i += 1) if (ids[i] == id) return i;
            return -1;
        }

        /// <summary>JS truthiness of a JsValue.</summary>
        private static bool Truthy(JsValue v)
        {
            switch (v.Kind)
            {
                case JsKind.Bool: return v.Number != 0;
                case JsKind.Number: return v.Number != 0 && !double.IsNaN(v.Number);
                case JsKind.String: return v.Text.Length > 0;
                case JsKind.Object:
                case JsKind.Function: return true;
                default: return false;
            }
        }

        // ---- the census' gaps: typed accessors over the engine types (scratchpad needs/c7-5e-fire-guns.md; E4 declares the fields) ----------

        private static NotPortedException CensusNeed(string what) => new NotPortedException("census: " + what + " (E4; needs/c7-5e-fire-guns.md)");

        /// <summary>`world.artillery` (JsValue: the census saw it null only): an ArtilleryState made here (CreateArtillery), or null.</summary>
        public static ArtilleryState ArtilleryOf(World world)
        {
            JsValue value = world.Artillery;
            if (value.IsNullish) return null;
            if (value.Object is ArtilleryState artillery) return artillery;
            throw CensusNeed("world.artillery held untyped, ArtilleryState (artillery.js:172)");
        }

        /// <summary>`fighter.gunCrew` (JsValue: the census saw it undefined only): his gun's index, or absent.</summary>
        public static double? GunCrewOf(Fighter fighter)
        {
            JsValue value = fighter.GunCrew;
            if (value.IsNullish) return null;
            if (value.Kind == JsKind.Number) return value.Number;
            throw CensusNeed("fighter.gunCrew held a " + value.Kind + " (artillery.js:163: a number)");
        }

        private static void SetGunCrew(Fighter fighter, double index) => fighter.GunCrew = JsValue.Of(index);

        /// <summary>`world.ear` (audio/log.js's): no World field, so never set.</summary>
        private static bool EarOf(World world) => false;

        /// <summary>`horse.spec?.machine` (:544): the census' Spec has no `machine` (a robot dog's: E4 item 3).</summary>
        private static bool HorseMachine(Horse horse) => false;

        /// <summary>The `cannon` event (:369): `gun`, `load` and `dir` are no SimEvent field, and its `piece` is a number where the census typed a string.</summary>
        private static SimEvent CannonEvent(double time, double piece, string gun, string load, double attacker, double? aimedAt, double[] point, double[] dir, string effect) =>
            throw CensusNeed("SimEvent `cannon` (artillery.js:369): keys gun, load, dir; piece a number; aimedAt; its key order");

        /// <summary>The `cannonHit` event (:411): its `piece` is a number where the census typed a string; its key order.</summary>
        private static SimEvent CannonHitEvent(double time, double piece, string target, double[] point, string effect) =>
            throw CensusNeed("SimEvent `cannonHit` (artillery.js:411): piece a number; its key order");

        /// <summary>A gun's `shot` event (:517): `gun` is true here (a string in `cannon`), and `deposited`, `armourTook`, `path` are no SimEvent field.</summary>
        private static SimEvent GunShotEvent(double time, double attacker, double defender, string weapon, string load, double[] from, double[] to, string target,
            double[] normal, double energy, double deposited, double armourTook, double path, double kept) =>
            throw CensusNeed("SimEvent `shot` by a gun (artillery.js:517): keys gun (true), load, deposited, armourTook, path; its key order");

        // ---- placeholders: other slices' code (the lead swaps in the real calls at integration) ----------------------------------------------

        /// <summary>The shot ballInBody hands bulletHit (:516 `{ energy, lethal, bleed, limbBreak, impulse, killedBy }`).</summary>
        private sealed class GunShot
        {
            public double Energy;
            public OrderedMap<string, double> Lethal;
            public OrderedMap<string, double> Bleed;
            public double LimbBreak;
            public double Impulse;
            public string KilledBy;
        }

        /// <summary>screenOnPath's missile (cover.js:67 `{ area, joules }`).</summary>
        private sealed class ScreenMissile
        {
            public double Area;
            public double Joules;
        }

        /// <summary>screenOnPath's result (cover.js:67), as far as this file reads it: `{ s, stops, left }`.</summary>
        private sealed class ScreenHit
        {
            public readonly double S;
            public readonly bool Stops;
            public readonly double Left;

            public ScreenHit(double s, bool stops, double left)
            {
                S = s;
                Stops = stops;
                Left = left;
            }
        }

        /// <summary>horseOnPath's result (ranged.js:305), as far as this file reads it: `{ s, horse, capsule }`.</summary>
        private sealed class HorseHit
        {
            public readonly double S;
            public readonly Horse Horse;
            public readonly Capsule Capsule;

            public HorseHit(double s, Horse horse, Capsule capsule)
            {
                S = s;
                Horse = horse;
                Capsule = capsule;
            }
        }

        /// <summary>closestBetween's result (physics.js:8279 `{ s, t, onFirst, onSecond }`).</summary>
        private sealed class Closest
        {
            public readonly double S;
            public readonly double T;
            public readonly double[] OnFirst;
            public readonly double[] OnSecond;

            public Closest(double s, double t, double[] onFirst, double[] onSecond)
            {
                S = s;
                T = t;
                OnFirst = onFirst;
                OnSecond = onSecond;
            }
        }

        private static double[] Point(double[] x, int index) => throw new NotPortedException("physics.js:2801 point (C7.1)");

        private static List<CapsuleCacheList> Capsules(Fighter fighter) => throw new NotPortedException("physics.js:7897 capsules (C7.3a)");

        private static Closest ClosestBetween(double[] p1, double[] q1, double[] p2, double[] q2) => throw new NotPortedException("physics.js:8279 closestBetween (C7.4a)");

        /// <summary>`outfitOf(fighter.body.inputs).kind`: Outfits.OutfitOf takes an IOutfitInputs, which BodyInputs is not yet (the D10 seam, C7.1).</summary>
        private static string OutfitKindOf(World world, Fighter fighter) => throw new NotPortedException("outfits.js:3829 outfitOf(body.inputs): BodyInputs as IOutfitInputs, the D10 seam (C7.1)");

        private static object WorksOf(Arena arena) => throw new NotPortedException("physics/fieldworks.js:218 worksOf (C7.5d)");

        private static double ReliefAt(object works, double x, double z) => throw new NotPortedException("physics/fieldworks.js:395 reliefAt (C7.5d)");

        private static ScreenHit ScreenOnPath(World world, double[] from, double[] to, ScreenMissile missile) => throw new NotPortedException("physics/cover.js:67 screenOnPath (C7.5c)");

        private static HorseHit HorseOnPath(World world, Fighter shooter, double[] from, double[] to) => throw new NotPortedException("physics/ranged.js:305 horseOnPath (C7.5c)");

        private static void BulletHit(World world, Fighter shooter, Fighter fighter, CapsuleCacheList capsule, string target, double[] point, double offAxis, double along, double[] dir, SimEvent ev, GunShot shot) =>
            throw new NotPortedException("physics/ranged.js:1296 bulletHit (C7.5c)");

        private static void MissileInHorse(World world, Fighter shooter, HorseHit hit, double[] dir, double joules, bool arrow, double limbBreak) =>
            throw new NotPortedException("physics/ranged.js:334 missileInHorse (C7.5c)");

        /// <summary>`bulletReference()[manPart].mass` (ranged.js:233).</summary>
        private static double BulletReferenceMass(string manPart) => throw new NotPortedException("physics/ranged.js:233 bulletReference (C7.5c)");

        private static void BringDown(World world, Horse horse, string reason) => throw new NotPortedException("physics/mounted.js:1666 bringDown (C7.5b)");

        private static void StartleHorses(World world, double[] at, double loud, Fighter shooter) => throw new NotPortedException("physics/mounted.js:2159 startleHorses (C7.5b)");

        /// <summary>audio/log.js:30 soundEvent(world, 'shot', { at, kind, weapon, who }): under `world.ear` only.</summary>
        private static void SoundEvent(World world, string type, double[] at, string kind, string weapon, double who) => throw new NotPortedException("audio/log.js:30 soundEvent (audio: no slice)");
    }
}
