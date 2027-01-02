// physics.js:7445-7758 (slice C7.2): the floor. Each part stands on it, slides on it (friction), is held inside the arena's box
// (collideGround: the flat floor, a drop edge, fieldworks; collideTerrain: terrain, ceilings, the sea), and hits it (groundImpact,
// landOnFeet); off the edge of a drop or under the sea a man is out (overTheEdge, lostToSea). With them, the two helpers that close
// the section: harmShare and blindside / sightAngle. (collideTerrain and lostToSea, :7445-7526, open the ground's work: moved here
// from Solver's range by those two functions.) The class is GroundContact, not Ground: a Physics.Ground would shadow the census's
// Engine.Ground (world.arena.works.ground[], the fieldworks' relief) in every Physics file.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class GroundContact
    {
        // `fighter.legDamage[side]`: "l" or "r".
        private static double LegDamage(Fighter fighter, string side) => side == "l" ? fighter.LegDamage.L : side == "r" ? fighter.LegDamage.R : throw new System.ArgumentException("no leg " + side);

        private static void SetLegDamage(Fighter fighter, string side, double value)
        {
            if (side == "l") fighter.LegDamage.L = value;
            else if (side == "r") fighter.LegDamage.R = value;
            else throw new System.ArgumentException("no leg " + side);
        }

        /// <summary>
        /// physics.js:7451 collideTerrain(world, fighter, h, arena): each part stands on the floor under it (the highest within a step of
        /// its lowest point), is pushed out of walls and the faces of ledges with its speed into them gone, and is held under a ceiling;
        /// the arena's box holds it unless the arena is `open`.
        /// </summary>
        private static void CollideTerrain(World world, Fighter fighter, double h, Arena arena)
        {
            Tables t = world.Tables;
            CfgWorld W = t.Config.World;
            TerrainData terrain = arena.Terrain;
            CfgWorldTerrain spec = W.Terrain;
            double friction = JsMath.Exp(-W.GroundFriction * h);
            double[] at = { 0, 0 };
            // In a jump's flight a part comes up onto a ledge only if it is nearly over it (WORLD.jump.clear), not a stride under it.
            bool flying = SolverPending.InJumpFlight(fighter);
            double pelvisGround = 0, neckGround = 0;
            bool pelvisDown = false, neckDown = false;
            for (int index = 0; index < P.Count; index += 1)
            {
                int @base = index * 3;
                double radius = fighter.Radius[index];
                // (Only a foot: a knee or a hand is not put up on a ledge, it is stopped by its face.)
                double stepUp = flying ? (t.ParticleInfo[index].Foot ? W.Jump.Clear : 0.02) : spec.StepUp;
                // (A man going flat under something puts a hand or a knee up on a ledge, never his head or shoulders: these are stopped by its face. Unity's own, 12-25: they were set on
                // top of any floor within a step of them, which tore a man creeping up to a low floor off the ground and killed him.)
                if (fighter.Crawling == true && fighter.CrawlClear < spec.BodyHeight && !flying && (index == P.Head || index == P.Neck || index == P.LShoulder || index == P.RShoulder)) stepUp = 0.02;
                // (Under a low thing: a part that comes up against its underside is held there. Taken for one in its side, it was thrown out from under it to the nearest edge.)
                if (fighter.Crawling == true && fighter.CrawlClear < spec.BodyHeight && !flying)
                {
                    double under = Terrain.UndersideAt(terrain, fighter.X[@base], fighter.X[@base + 2], fighter.X[@base + 1], 0, 0) - radius;
                    if (fighter.X[@base + 1] > under)
                    {
                        fighter.X[@base + 1] = under;
                        fighter.Prev[@base + 1] = Js.Min(fighter.Prev[@base + 1], under);
                    }
                }
                at[0] = fighter.X[@base];
                at[1] = fighter.X[@base + 2];
                if (Terrain.PushOut(t.Config, terrain, at, radius, fighter.X[@base + 1] - radius, fighter.X[@base + 1] + radius, stepUp))
                {
                    double nx = terrain.Normal[0];
                    double nz = terrain.Normal[1];
                    // Its motion this substep, without the part going into the wall.
                    double vx = fighter.X[@base] - fighter.Prev[@base];
                    double vz = fighter.X[@base + 2] - fighter.Prev[@base + 2];
                    double into = vx * nx + vz * nz;
                    if (into < 0)
                    {
                        vx -= into * nx;
                        vz -= into * nz;
                    }
                    fighter.X[@base] = at[0];
                    fighter.X[@base + 2] = at[1];
                    fighter.Prev[@base] = at[0] - vx;
                    fighter.Prev[@base + 2] = at[1] - vz;
                }
                double floor = radius + Terrain.FloorAt(terrain, fighter.X[@base], fighter.X[@base + 2], fighter.X[@base + 1] - radius + stepUp);
                if (index == P.Pelvis) { pelvisGround = floor - radius; pelvisDown = fighter.X[@base + 1] < floor; }
                else if (index == P.Neck) { neckGround = floor - radius; neckDown = fighter.X[@base + 1] < floor; }
                if (fighter.X[@base + 1] < floor)
                {
                    // Arriving this substep (it was clear of the floor): how fast it hit, the part's speed as it fell.
                    if (fighter.Prev[@base + 1] >= floor - 1e-4) GroundImpact(world, fighter, index, Js.Min((fighter.Prev[@base + 1] - fighter.X[@base + 1]) / h, W.Gravity * h - fighter.V[@base + 1]));
                    // Run into a higher tread it is lifted a little each substep, not at once; fallen on the floor, it stops there.
                    double lift = floor - fighter.X[@base + 1];
                    bool landed = fighter.Prev[@base + 1] >= floor - 1e-4;
                    double reached = landed ? floor : fighter.X[@base + 1] + Js.Min(lift, spec.Rise * h);
                    fighter.X[@base + 1] = reached;
                    fighter.Prev[@base + 1] = Js.Max(fighter.Prev[@base + 1], reached);
                    Slide(world, fighter, @base, h, friction);
                }
                if (terrain.Ceilings)
                {
                    double ceiling = Terrain.CeilingAt(terrain, fighter.X[@base], fighter.X[@base + 2], fighter.X[@base + 1] - radius) - radius;
                    if (fighter.X[@base + 1] > ceiling)
                    {
                        fighter.X[@base + 1] = ceiling;
                        fighter.Prev[@base + 1] = Js.Min(fighter.Prev[@base + 1], ceiling);
                    }
                }
                if (!SolverPending.IsOpen(arena))
                {
                    for (int axis = 0; axis <= 2; axis += 2)
                    {
                        double limit = axis == 0 ? arena.HalfX : arena.HalfZ;
                        if (fighter.X[@base + axis] > limit)
                        {
                            fighter.X[@base + axis] = limit;
                            fighter.Prev[@base + axis] = Js.Min(fighter.Prev[@base + axis], limit);
                        }
                        if (fighter.X[@base + axis] < -limit)
                        {
                            fighter.X[@base + axis] = -limit;
                            fighter.Prev[@base + axis] = Js.Max(fighter.Prev[@base + axis], -limit);
                        }
                    }
                }
            }
            // (Lifted a little each substep: who lies or creeps, rolled against a step. Who stands has his feet under him, and is set where his flesh is clear at once, as ever: lifted slowly, a
            // man stood close by a wall hung in the floor's edge and was carried off across the yard. But nobody is set up at once into what hangs over him.)
            bool lies = fighter.State != FighterStates.Up || fighter.Crawling == true;
            RestTrunk(world, fighter, h, friction, pelvisGround, neckGround, pelvisDown, neckDown, spec.Rise * h, lies);
        }

        /// <summary>
        /// The trunk on the floor by its own shape (Body/BodyVolume.cs: the sections the limbs are kept out of, what he wears with them), not only by
        /// the balls at its two ends: a chest is deeper than its neck's ball, so a man lying is held up by his ribs and his hips' flesh, whichever way
        /// up he lies. Where a section reaches under the floor (the floor under the pelvis and the neck, even between them) its two ends are lifted
        /// by the least that clears it; no bounce, the floor's friction, and a part first met with the floor this way lands as one met by its ball.
        /// </summary>
        private static void RestTrunk(World world, Fighter fighter, double h, double friction, double pelvisGround, double neckGround, bool pelvisDown, bool neckDown, double rise = double.PositiveInfinity, bool lies = false)
        {
            const int p3 = P.Pelvis * 3, n3 = P.Neck * 3;
            double[] x = fighter.X;
            if (x[p3 + 1] - pelvisGround > BodyVolume.Reach && x[n3 + 1] - neckGround > BodyVolume.Reach) return;
            if (fighter.Part != null) return;
            BodyVolume volume = BodyVolume.Of(fighter.Body);
            if (volume == null || !SpineFrame.From(x, out SpineFrame f)) return;
            double pelvisLift = 0, neckLift = 0;
            for (int station = 0; station < BodyVolume.Stations; station += 1)
            {
                double u = BodyVolume.StationAt(station);
                volume.Section(u, false, out double wide, out double deep);
                // How far under its spine the section reaches: an ellipse's reach straight down.
                f.Outward(u, 1, 0, out _, out double leftDown, out _);
                f.Outward(u, 0, 1, out _, out double foreDown, out _);
                double under = JsMath.Sqrt(wide * wide * leftDown * leftDown + deep * deep * foreDown * foreDown);
                double need = (1 - u) * pelvisGround + u * neckGround + under - ((1 - u) * (x[p3 + 1] + pelvisLift) + u * (x[n3 + 1] + neckLift));
                if (need <= 0) continue;
                double share = need / ((1 - u) * (1 - u) + u * u);
                pelvisLift += share * (1 - u);
                neckLift += share * u;
            }
            if (pelvisLift > 0) LiftOntoFloor(world, fighter, P.Pelvis, pelvisLift, h, friction, pelvisDown, rise, lies);
            if (neckLift > 0) LiftOntoFloor(world, fighter, P.Neck, neckLift, h, friction, neckDown, rise, lies);
        }

        /// <summary>How hard a body lying on the floor grips it, as a share of its weight: cloth and flesh on earth or boards.</summary>
        private const double LyingGrip = 0.6;

        // A part on the floor slides against its friction: the drag every part has (WORLD.groundFriction) and, under a limp body, the dry grip of what
        // lies on the ground: it loses the speed its weight's grip takes in the substep, and under that it stops dead. Without it nothing ever held a
        // lying man still: his joints' limits and the floor pushed him in turn and he crept over the ground for as long as he was simulated. (A standing
        // man's feet are held by his stance, Stance and Gait; their grip is there.)
        private static void Slide(World world, Fighter fighter, int @base, double h, double friction)
        {
            double vx = (fighter.X[@base] - fighter.Prev[@base]) * friction, vz = (fighter.X[@base + 2] - fighter.Prev[@base + 2]) * friction;
            if (Solver.IsLimp(fighter))
            {
                double speed = JsMath.Sqrt(vx * vx + vz * vz), grip = LyingGrip * world.Tables.Config.World.Gravity * h * h;
                double keep = speed > grip ? (speed - grip) / speed : 0;
                vx *= keep; vz *= keep;
            }
            fighter.X[@base] = fighter.Prev[@base] + vx;
            fighter.X[@base + 2] = fighter.Prev[@base + 2] + vz;
        }

        // restTrunk: an end of the trunk lifted to where its flesh lies on the floor, as a part's ball is put on it (`met`: its ball already was, this substep).
        private static void LiftOntoFloor(World world, Fighter fighter, int index, double lift, double h, double friction, bool met, double rise, bool lies)
        {
            int @base = index * 3;
            double to = fighter.X[@base + 1] + lift;
            // (On terrain: rolled against a step it is lifted onto it a little each substep, as its ball is. At once, a man lying by a stone of 0.3 m was thrown 1.2 m up off it, head over heels.)
            bool landed = fighter.Prev[@base + 1] >= to - 1e-4;
            if (lift > rise && !landed)
            {
                TerrainData terrain = lies ? null : world.Arena?.Terrain;
                // (Something hangs over the floor he stands on: its top is no floor of his, and pushing against a beam he was set up on it, head first.)
                if (lies || terrain != null && terrain.Overhead && !double.IsInfinity(Terrain.UndersideAt(terrain, fighter.X[@base], fighter.X[@base + 2], fighter.Lift ?? 0, 0.3, 0.3))) to = fighter.X[@base + 1] + rise;
            }
            if (!met)
            {
                if (landed) GroundImpact(world, fighter, index, Js.Min((fighter.Prev[@base + 1] - fighter.X[@base + 1]) / h, world.Tables.Config.World.Gravity * h - fighter.V[@base + 1]));
                Slide(world, fighter, @base, h, friction);
            }
            fighter.X[@base + 1] = to;
            fighter.Prev[@base + 1] = Js.Max(fighter.Prev[@base + 1], to);
        }

        /// <summary>physics.js:7521 lostToSea(world, fighter): below the terrain's sea level a fighter is lost: out, with no count.</summary>
        public static void LostToSea(World world, Fighter fighter)
        {
            double sea = world.Arena.Terrain.Sea;
            if (fighter.State == FighterStates.Out || fighter.X[P.Pelvis * 3 + 1] >= sea) return;
            var drowned = new SimEvent { Time = world.Time, Kind = "drowned", Attacker = fighter.LastHitBy ?? fighter.LastWoundedBy ?? fighter.Id, Point = SolverPending.Point(fighter.X, P.Pelvis), Effects = new List<string>() };
            SolverPending.KnockOut(world, fighter, drowned, "lost to the sea", "drowned");
        }

        /// <summary>
        /// physics.js:7528 collideGround(world, fighter, h, arena): terrain's (collideTerrain), or the flat floor's: each part on the floor
        /// under it (a drop edge's lower floor past it, fieldworks' relief and mud), not bouncing, sliding by WORLD.groundFriction, held at
        /// the arena's edges as at a wall; the works' stakes and walls keep his parts out of them.
        /// </summary>
        public static void CollideGround(World world, Fighter fighter, double h, Arena arena)
        {
            if (arena.Terrain != null)
            {
                CollideTerrain(world, fighter, h, arena);
                return;
            }
            Tables t = world.Tables;
            CfgWorld W = t.Config.World;
            double friction = JsMath.Exp(-W.GroundFriction * h);
            Drop drop = arena.Drop;
            // Fieldworks (physics/fieldworks.js): the ground's relief, and each part as far into the mud as it bears on it.
            GridWorks works = FieldWorks.WorksOf(world.Memo, arena);
            double pelvisGround = 0, neckGround = 0;
            bool pelvisDown = false, neckDown = false;
            for (int index = 0; index < P.Count; index += 1)
            {
                int @base = index * 3;
                // The platform's face: a part gone over the edge and below its top is held off the slab, not lifted back onto it.
                if (drop != null && fighter.X[@base + 1] < 0 && drop.Side * fighter.X[@base + 2] < drop.At && drop.Side * fighter.Prev[@base + 2] >= drop.At)
                {
                    fighter.X[@base + 2] = drop.Side * drop.At;
                    fighter.Prev[@base + 2] = drop.Side * Js.Max(drop.Side * fighter.Prev[@base + 2], drop.At);
                }
                double floor = fighter.Radius[index] + (works != null ? FieldWorks.FloorFor(t.Config, works, fighter, index, fighter.X[@base], fighter.X[@base + 2]) : FloorUnder(t.Config, arena, fighter.X[@base + 2], 0, 0, world.Memo));
                // (Moved out of a slope along its normal this substep: sliding on it, it has not landed, whatever the hair it is left under.)
                bool slid = false;
                // In a face of the works, not come down onto it from above, the part is put back out of its side, as a wall stops it.
                if (works != null && fighter.X[@base + 1] < floor && fighter.Prev[@base + 1] < floor - 1e-4)
                {
                    FaceExit face = FieldWorks.FaceOutside(works, fighter.X[@base], fighter.X[@base + 2], fighter.X[@base + 1] - fighter.Radius[index], out double gx, out double gz);
                    if (face != null)
                    {
                        PushOutOfFace(fighter, @base, face);
                        floor = fighter.Radius[index] + FieldWorks.FloorFor(t.Config, works, fighter, index, fighter.X[@base], fighter.X[@base + 2]);
                    }
                    // In a slope under a face's steepness, gone into it sideways: out along the slope's normal, its speed into the slope gone,
                    // and none made. (On flat ground this is the lift below and nothing else: FieldWorks.OutOfSlope.)
                    // (The grade is the face test's own reading, not read again; level, nothing more is done.)
                    else if (gx != 0 || gz != 0)
                    {
                        FieldWorks.OutOfSlope(gx, gz, floor - fighter.X[@base + 1], out double dx, out double dy, out double dz);
                        if (dx != 0 || dz != 0)
                        {
                            slid = true;
                            double length = JsMath.Hypot(JsMath.Hypot(dx, dy), dz);
                            double nx = dx / length, ny = dy / length, nz = dz / length;
                            double vx = fighter.X[@base] - fighter.Prev[@base], vy = fighter.X[@base + 1] - fighter.Prev[@base + 1], vz = fighter.X[@base + 2] - fighter.Prev[@base + 2];
                            double into = vx * nx + vy * ny + vz * nz;
                            if (into < 0) { vx -= into * nx; vy -= into * ny; vz -= into * nz; }
                            fighter.X[@base] += dx; fighter.X[@base + 1] += dy; fighter.X[@base + 2] += dz;
                            fighter.Prev[@base] = fighter.X[@base] - vx; fighter.Prev[@base + 1] = fighter.X[@base + 1] - vy; fighter.Prev[@base + 2] = fighter.X[@base + 2] - vz;
                            floor = fighter.Radius[index] + FieldWorks.FloorFor(t.Config, works, fighter, index, fighter.X[@base], fighter.X[@base + 2]);
                        }
                    }
                }
                if (index == P.Pelvis) { pelvisGround = floor - fighter.Radius[index]; pelvisDown = fighter.X[@base + 1] < floor; }
                else if (index == P.Neck) { neckGround = floor - fighter.Radius[index]; neckDown = fighter.X[@base + 1] < floor; }
                if (fighter.X[@base + 1] < floor)
                {
                    // Arriving this substep (it was clear of the floor): how fast it hit, the part's speed as it fell, not only how far it
                    // moved (a joint's correction can drag a light hand down centimetres at once). As on terrain.
                    if (!slid && fighter.Prev[@base + 1] >= floor - 1e-4) GroundImpact(world, fighter, index, Js.Min((fighter.Prev[@base + 1] - fighter.X[@base + 1]) / h, W.Gravity * h - fighter.V[@base + 1]));
                    fighter.X[@base + 1] = floor;
                    // Flesh on canvas does not bounce: the push out of the floor must not turn into upward speed.
                    fighter.Prev[@base + 1] = Js.Max(fighter.Prev[@base + 1], floor);
                    Slide(world, fighter, @base, h, friction);
                }
                // The arena's edge stops a part, as a wall does; past a drop edge the wall is the far one, across the lower floor.
                for (int axis = 0; axis <= 2; axis += 2)
                {
                    double limit = axis == 0 ? arena.HalfX : arena.HalfZ;
                    double far = axis == 2 && drop != null && !drop.Turned ? drop.To : limit;
                    if (axis == 2 && drop != null && drop.Turned) limit = drop.To;
                    if (fighter.X[@base + axis] > far)
                    {
                        fighter.X[@base + axis] = far;
                        fighter.Prev[@base + axis] = Js.Min(fighter.Prev[@base + axis], far);
                    }
                    if (fighter.X[@base + axis] < -limit)
                    {
                        fighter.X[@base + axis] = -limit;
                        fighter.Prev[@base + axis] = Js.Max(fighter.Prev[@base + axis], -limit);
                    }
                }
            }
            RestTrunk(world, fighter, h, friction, pelvisGround, neckGround, pelvisDown, neckDown);
            // The stakes and walls keep his parts out of them.
            if (works != null) FieldWorks.CollideWorks(world, fighter);
        }

        /// <summary>physics.js:7590 pushOutOfFace(fighter, base, out): a part put at `out.at`, its motion up into the face gone.</summary>
        private static void PushOutOfFace(Fighter fighter, int @base, FaceExit face)
        {
            double vx = fighter.X[@base] - fighter.Prev[@base];
            double vz = fighter.X[@base + 2] - fighter.Prev[@base + 2];
            double into = vx * face.Up[0] + vz * face.Up[1];
            if (into > 0)
            {
                vx -= face.Up[0] * into;
                vz -= face.Up[1] * into;
            }
            fighter.X[@base] = face.At[0];
            fighter.X[@base + 2] = face.At[1];
            fighter.Prev[@base] = face.At[0] - vx;
            fighter.Prev[@base + 2] = face.At[1] - vz;
        }

        /// <summary>
        /// physics.js:7608 floorUnder(arena, z, x = 0, y = 0): the floor's height: on terrain the highest within a stride of y (the sea
        /// where there is none); on fieldworks the relief, sunk into its mud; else 0, or past a drop edge (`arena.drop`, +z) the lower floor.
        /// It reads WORLD and, on fieldworks, worksOf's compiled works, which are the world's memo (`memo`, threaded to every caller since
        /// A8b-1; the source's x and y defaults of 0 are passed).
        /// </summary>
        public static double FloorUnder(Config config, Arena arena, double z, double x, double y, MemoTables memo)
        {
            if (arena?.Terrain != null)
            {
                double floor = Terrain.FloorAt(arena.Terrain, x, z, y + config.World.Terrain.StepUp);
                return floor == double.NegativeInfinity ? arena.Terrain.Sea : floor;
            }
            if (arena?.Works != null) return FieldWorks.LooseFloor(FieldWorks.WorksOf(memo, arena), x, z);
            Drop drop = arena?.Drop;
            return drop != null && drop.Side * z > drop.At ? drop.Floor : 0;
        }

        /// <summary>
        /// physics.js:7626 overTheEdge(world, fighter): over a drop edge, a man whose hips have gone past it loses his feet; once they are
        /// down below the platform he is off it, and out of the bout.
        /// </summary>
        public static void OverTheEdge(World world, Fighter fighter)
        {
            CfgWorld W = world.Tables.Config.World;
            Drop drop = world.Arena.Drop;
            if (drop == null || fighter.State == FighterStates.Out) return;
            double[] pelvis = SolverPending.Point(fighter.X, P.Pelvis);
            if (drop.Side * pelvis[2] <= drop.At) return;
            if (pelvis[1] < W.Drop.OutBelow)
            {
                var off = new SimEvent { Time = world.Time, Kind = "knockout", Attacker = fighter.LastHitBy ?? fighter.LastWoundedBy ?? fighter.Id, Point = pelvis, Effects = new List<string>() };
                SolverPending.KnockOut(world, fighter, off, drop.Reason ?? "fell off the edge");
                return;
            }
            if ((fighter.State == FighterStates.Up || fighter.State == FighterStates.Rising) && drop.Side * pelvis[2] > drop.At + W.Drop.Footing) Balance.Fall(world, fighter, "steps back into nothing");
        }

        // physics.js:7640 IMPACT_PART: the body part a particle meeting the floor bruises; the feet (and the head, a blow) are not in it.
        private static string ImpactPart(string name)
        {
            switch (name)
            {
                case "neck":
                case "lShoulder":
                case "rShoulder":
                case "pelvis":
                case "lHip":
                case "rHip": return "trunk";
                case "lElbow": return "lUpperArm";
                case "rElbow": return "rUpperArm";
                case "lHand": return "lForearm";
                case "rHand": return "rForearm";
                case "lKnee": return "lThigh";
                case "rKnee": return "rThigh";
                default: return null;
            }
        }

        // physics.js:7646 IMPACT_JOINT: the joint a hard landing on a particle breaks (an arm thrown out to break a fall).
        private static string ImpactJoint(string name)
        {
            switch (name)
            {
                case "lHand":
                case "lElbow": return "lElbow";
                case "rHand":
                case "rElbow": return "rElbow";
                default: return null;
            }
        }

        // `Math.max(0.4, fighter.body.bone?.impact ?? fighter.body.boneDensity ?? 1)`.
        private static double BoneOf(Fighter fighter) => Js.Max(0.4, fighter.Body.Bone != null ? fighter.Body.Bone.Impact : Js.Coalesce(fighter.Body.BoneDensity, 1));

        /// <summary>
        /// physics.js:7654 groundImpact(world, fighter, index, speed): a part hits the floor at `speed` (m/s, down): the head takes it as a
        /// blow (applyHeadDamage); the rest as bruising, worse for fragile bone, less in armour; a hard landing on a hand or elbow breaks
        /// it. On terrain a foot lands (landOnFeet). A man already out feels nothing more.
        ///
        /// A landing is the speed the mass behind the part carried into the ground. A hand, an elbow or a knee is a kilogram or two of its own;
        /// what bruises and breaks the limb is the body coming down on it. So a limb's part lands at the speed of the two together (LandingSpeed):
        /// its own mass at its own speed, the rest of him at the speed his trunk is coming down at where the limb joins it. A motor's push is
        /// not a landing: a man who presses, kneels, crawls or rises on ground he already lies on moves a hand onto it fast and nothing behind it,
        /// and is not hurt by it (counted at the hand's own speed, each press of each substep was a small landing, till the bruises broke him).
        /// </summary>
        private static void GroundImpact(World world, Fighter fighter, int index, double speed)
        {
            speed = LandingSpeed(fighter, index, speed);
            Tables t = world.Tables;
            CfgWorld W = t.Config.World;
            CfgWorldImpact spec = W.Impact;
            // Heard: a body come down on the floor (his hips meeting it), hurt or not.
            if (index == P.Pelvis && SolverPending.HasEar(world)) SolverPending.SoundDown(world, fighter, "fall", index, speed);
            if (fighter.State == FighterStates.Out || speed <= spec.MinSpeed) return;
            string name = t.Body.Particles[index];
            GearTraits gear = fighter.Body.Gear;
            double bone = BoneOf(fighter);
            // On terrain, a man landing on his feet is hurt through his legs and spine (landOnFeet); anything else hits as hard as it fell.
            CfgWorldTerrainFall landing = world.Arena.Terrain != null ? W.Terrain.Fall : null;
            if (landing != null && t.ParticleInfo[index].Foot)
            {
                LandOnFeet(world, fighter, index, speed);
                return;
            }
            double through = landing != null ? speed - landing.BodyFrom : speed - spec.MinSpeed;
            if (through <= 0) return;
            double scale = landing != null ? landing.Body : 1;
            if (name == "head")
            {
                double deltaV = through * spec.Head * scale * (1 - Js.Coalesce(SolverPending.ProtectionOf(world.Tables, gear, "head", "blunt"), 0));
                if (deltaV < 0.5) return;
                // Credit for what the floor does goes to whoever put him there.
                var impact = new SimEvent
                {
                    Time = world.Time, Kind = "impact", Attacker = fighter.LastHitBy ?? fighter.LastWoundedBy ?? fighter.Id, Fighter = fighter.Id, Defender = fighter.Id,
                    Target = JsValue.Of("head"), Speed = speed, HeadDeltaV = deltaV, HarmDeltaV = deltaV, Effects = new List<string> { "head hit the ground" }, Point = SolverPending.Point(fighter.X, index),
                };
                world.Events.Add(impact);
                Knocks.ApplyHeadDamage(world, fighter, impact);
                return;
            }
            string part = ImpactPart(name);
            if (part == null) return;
            double bruise = (through * spec.Body * scale * (1 - Js.Coalesce(SolverPending.ProtectionOf(world.Tables, gear, part, "blunt"), 0))) / bone;
            SolverPending.AddDamage(world.Tables, fighter, part, bruise, false);
            string joint = ImpactJoint(name);
            if (joint != null && !fighter.Broken.Contains(joint) && speed > LandingBreakSpeed(t, fighter))
            {
                Solver.BreakJoint(world, fighter, joint);
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "impact", Fighter = fighter.Id, Target = JsValue.Of(part), Speed = speed, Effects = new List<string> { name.Substring(1).ToLowerInvariant() + " broken in the fall" }, Point = SolverPending.Point(fighter.X, index) });
            }
        }

        // `fighter.body.massKg` in arithmetic: undefined is NaN.
        private static double N(double? x) => x ?? double.NaN;

        /// <summary>
        /// groundImpact: the speed (m/s, down) a part lands at, of `own` its own into the floor: a limb's part (a hand or an elbow from its
        /// shoulder, a knee from its hip) with the body behind it, by their energy together: the root of (m own^2 + (M - m) trunk^2) / M,
        /// `trunk` the speed the limb's root is coming down at. The trunk's own parts, the head and the feet land as they come.
        /// </summary>
        public static double LandingSpeed(Fighter fighter, int index, double own)
        {
            int root = index == P.LHand || index == P.LElbow ? P.LShoulder : index == P.RHand || index == P.RElbow ? P.RShoulder : index == P.LKnee ? P.LHip : index == P.RKnee ? P.RHip : -1;
            if (root < 0 || !(own > 0)) return own;
            double whole = N(fighter.Body.MassKg), inverse = fighter.InvMass[index];
            if (!(whole > 0) || !(inverse > 0)) return own;
            double part = Js.Min(whole, 1 / inverse);
            double trunk = Js.Max(0, -fighter.V[root * 3 + 1]);
            return Js.Min(own, JsMath.Sqrt((part * own * own + (whole - part) * trunk * trunk) / whole));
        }

        /// <summary>
        /// physics.js:7705 landingLoad(fighter) (night-r2): how much harder than the reference man's (WORLD.impact.referenceKg) a landing at the
        /// same speed loads the limb it comes down on: as the root of the mass behind it, with all he wears.
        /// </summary>
        private static double LandingLoad(Tables t, Fighter fighter) => JsMath.Sqrt(N(fighter.Body.MassKg) / t.Config.World.Impact.ReferenceKg);

        /// <summary>
        /// physics.js:7710 landingBreakSpeed(fighter) (night-r2, exported): the landing speed (m/s) past which a hand or an elbow coming down on
        /// the floor breaks the elbow: as his bone, less as the load behind it grows.
        /// </summary>
        public static double LandingBreakSpeed(Tables t, Fighter fighter)
        {
            double bone = BoneOf(fighter);
            return (t.Config.World.Impact.FractureSpeed * bone) / LandingLoad(t, fighter);
        }

        /// <summary>
        /// physics.js:7720 landOnFeet(world, fighter, index, speed): a fall landed on the feet (terrain only): past `safe` m/s it hurts the
        /// legs, may break an ankle, jars the spine and throws him down (WORLD.terrain.fall). A jump's landing is the jump's.
        /// </summary>
        private static void LandOnFeet(World world, Fighter fighter, int index, double speed)
        {
            Tables t = world.Tables;
            CfgWorld W = t.Config.World;
            CfgWorldTerrainFall spec = W.Terrain.Fall;
            // A jump's landing is his legs' (landJump: jump.js jumpLanding), not a fall's as well.
            double? jumpLandedAt = SolverPending.JumpLandedAt(fighter);
            if (fighter.Jump != null || (jumpLandedAt != null && world.Time - jumpLandedAt.Value < W.Jump.Land.Grace)) return;
            // The man played lands as fast as his body comes down, not as a foot swung down onto the floor goes.
            if (fighter.Player == true) speed = Js.Min(speed, Js.Max(0, -fighter.V[P.Pelvis * 3 + 1]) + spec.FootOver);
            double through = speed - spec.Safe;
            if (through <= 0) return;
            // A foot come down fast onto the next tread is a step and not a fall: it lands hard only after a spell in the air.
            if (Feet.AirSpell(world, fighter) < spec.AirMin) return;
            string side = t.ParticleInfo[index].Side;
            double bone = BoneOf(fighter);
            GearTraits gear = fighter.Body.Gear;
            // The first foot down starts the landing; the second, a moment later, is the same fall.
            bool first = world.Time - (SolverPending.LandedAt(fighter) ?? double.NegativeInfinity) > spec.Together;
            if (first) fighter.LandedAt = world.Time;
            // (Heard: a drop come down hard on his feet.)
            if (first && SolverPending.HasEar(world)) SolverPending.SoundDown(world, fighter, "land", index, speed);
            SetLegDamage(fighter, side, LegDamage(fighter, side) + (spec.Legs * through * (1 - Js.Coalesce(SolverPending.ProtectionOf(world.Tables, gear, side + "Shank", "blunt"), 0))) / bone);
            var effects = new List<string> { "lands hard" };
            string joint = side + "Knee";
            // (The ankle by the load behind the landing, as an arm's: landingLoad. `ankleFrom` and `ankleTo` are the reference man's speeds.)
            double loaded = speed * LandingLoad(t, fighter);
            if (first && loaded > spec.AnkleFrom && !fighter.Broken.Contains(joint) && world.Rng.Next() < Js.Min(1, (loaded - spec.AnkleFrom) / (spec.AnkleTo - spec.AnkleFrom)) / bone)
            {
                Solver.BreakJoint(world, fighter, joint);
                effects.Add("ankle broken in the fall");
            }
            if (first && speed > spec.CompressFrom)
            {
                double jar = ((speed - spec.CompressFrom) * spec.Compress * (1 - Js.Coalesce(SolverPending.ProtectionOf(world.Tables, gear, "trunk", "blunt"), 0))) / bone;
                SolverPending.AddDamage(world.Tables, fighter, "trunk", jar, false);
                effects.Add("spine jarred");
            }
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "impact", Fighter = fighter.Id, Target = JsValue.Of("legs"), Speed = speed, Effects = effects, Point = SolverPending.Point(fighter.X, index) });
            if (first && speed > spec.Stumble && fighter.State == FighterStates.Up)
            {
                fighter.Knock = new double[] { 0, 0, 0 };
                Balance.Fall(world, fighter, "lands hard");
            }
        }

        /// <summary>
        /// physics.js:7740 harmShare(attacker, defender, spec, struckKey = 'trunk'): the share of a strike's harm that reaches the
        /// defender: what his gear lets through of its kind, times what the attacker's own gear lets through, times the move's `harm`.
        /// (`spec.damageType ?? 'blunt'`: no spec in the source has a damageType, and MoveSpec has no such key: blunt. `t`: the tables TA7's
        /// Arms.ProtectionAt reads.)
        /// </summary>
        public static double HarmShare(Tables t, Fighter attacker, Fighter defender, MoveSpec spec, string struckKey = "trunk")
        {
            const string kind = "blunt";
            bool hand = spec.Limb.EndsWith("Hand", System.StringComparison.Ordinal);
            OutfitDamageDealt dealt = attacker.Body.Gear.DamageDealt;
            // An open palm pushes more than it hurts (`harm`).
            return (1 - Js.Coalesce(SolverPending.ProtectionOf(t, defender.Body.Gear, struckKey, kind), 0)) * (hand ? dealt.Hand : Js.Coalesce(dealt.Foot, 1)) * Js.Coalesce(spec.Harm, 1);
        }

        /// <summary>physics.js:7748 blindside(defender, attacker): whether the attacker is outside the defender's field of view.</summary>
        public static bool Blindside(Tables t, Fighter defender, Fighter attacker)
        {
            double[] facing = Yaw.Rotate(new double[] { 1, 0, 0 }, defender.Yaw);
            double[] from = V3.Sub(SolverPending.Point(attacker.X, P.Pelvis), SolverPending.Point(defender.X, P.Pelvis));
            double length = Js.Or(JsMath.Hypot(from[0], from[2]), 1e-6);
            return (facing[0] * from[0] + facing[2] * from[2]) / length < JsMath.Cos(SightAngle(t, defender));
        }

        /// <summary>
        /// physics.js:7756 sightAngle(fighter): how far off his facing a man sees (rad): a jousting helm's slit (WORLD.headLock.sight), a
        /// hood's visor (gear.sight), else WORLD.blindsideAngle.
        /// </summary>
        public static double SightAngle(Tables t, Fighter fighter)
        {
            GearTraits gear = fighter.Body.Gear;
            return gear.HeadLocked ? t.Config.World.HeadLock.Sight : gear.Sight ?? t.Config.World.BlindsideAngle;
        }
    }
}
