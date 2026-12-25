// A tall man under a low lintel (Unity's own): on his feet he looks to what hangs over his way, and bends as far as it asks and no further, from his back, his neck and his knees, before his head
// comes to it; and straightens when it is behind him. By his own height and the thing's: under a door a short man walks through upright, a tall one stoops. His head and his helmet's bowl he
// brings under it; what stands up from the helmet he does not reckon with (its scrape is the listener's: Fighter.LowOver).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class IntentFns
    {
        /// <summary>The deepest stoop a man walks in: his trunk over by this much more (rad), his hips down by this share of his height, his head down and forward by this share of his neck.</summary>
        private const double StoopLean = 0.6, StoopDip = 0.09, StoopNeck = 0.4;
        /// <summary>What he leaves between his helmet, or his bare head, and it (m); how far before him he looks (m, and s of his way); how far behind him it must be before he straightens (m).</summary>
        private const double StoopSpare = 0.05, StoopAhead = 0.8, StoopAheadSeconds = 0.5, StoopBehind = 0.45;
        /// <summary>What hangs lower than this over his floor is no door to him (m); how often he looks (s); how long he takes to bend all the way (s).</summary>
        private const double StoopLeast = 1.2, StoopLooks = 0.1, StoopSeconds = 0.6;

        private static void UnderLow(World world, Fighter fighter, Intent intent, double dt)
        {
            TerrainData terrain = world.Arena?.Terrain;
            bool may = terrain != null && terrain.Overhead && fighter.State == FighterStates.Up && fighter.Crawling != true && fighter.Mount == null;
            if (!may)
            {
                fighter.Stoops = 0;
                fighter.LowOver = double.PositiveInfinity;
                return;
            }
            if (world.Time >= fighter.LooksUp)
            {
                fighter.LooksUp = world.Time + StoopLooks;
                fighter.LowOver = LowOver(world.Tables.Config, terrain, fighter);
            }
            double wanted = 0, H = N(fighter.Body.HeightM);
            if (fighter.LowOver < H + 0.4)
            {
                if (double.IsNaN(fighter.HelmetHigh) || (fighter.HelmetOff != null && fighter.CrestHigh > 0))
                {
                    double[] worn = fighter.HelmetOff == null ? world.HelmetHigh?.Invoke(fighter.Body.Inputs) : null;
                    fighter.HelmetHigh = worn == null ? 0 : worn[0] * H;
                    fighter.CrestHigh = worn == null ? 0 : worn[1] * H;
                }
                double under = fighter.LowOver - StoopSpare - fighter.HelmetHigh;
                if (StoopTop(world, fighter, intent, 0) > under)
                {
                    double least = 0, most = 1;
                    for (int i = 0; i < 6; i++)
                    {
                        double half = (least + most) / 2;
                        if (StoopTop(world, fighter, intent, half) > under) least = half; else most = half;
                    }
                    wanted = most;
                }
            }
            double step = dt / StoopSeconds;
            double share = fighter.Stoops = Js.Max(fighter.Stoops - step, Js.Min(fighter.Stoops + step, wanted));
            if (share <= 0) return;
            double neck = fighter.Body.Lengths.NeckToHead;
            intent.Lean = (intent.Lean ?? 0) + StoopLean * share;
            intent.Dip = (intent.Dip ?? 0) + StoopDip * share;
            SetHand(intent, "headOffset", fighter.Vec.Add(intent.HeadOffset ?? fighter.Vec.Of(0, 0, 0), fighter.Vec.Of(neck * StoopNeck * share, -neck * StoopNeck * share, 0)));
        }

        // How high the top of his head stands in the pose asked of him, stooped so far (m over his floor).
        private static double StoopTop(World world, Fighter fighter, Intent intent, double share)
        {
            PoseTable pose = world.Tables.Pose.Pose;
            Lengths L = fighter.Body.Lengths;
            double H = N(fighter.Body.HeightM);
            double hips = L.Ankle + L.Shank + L.Thigh - ((intent.Stance?.Crouch ?? pose.Crouch) + (intent.Dip ?? 0) + StoopDip * share) * H;
            double lean = (intent.Stance?.Lean ?? pose.ForwardLean) + (intent.Lean ?? 0) + StoopLean * share;
            return hips + JsMath.Cos(lean) * L.Trunk + L.NeckToHead * (1 - StoopNeck * share) + (intent.HeadOffset?[1] ?? 0) + fighter.Radius[P.Head];
        }

        // The lowest thing over his way, from a little behind him to where he will be when he has bent (m over his floor; Infinity: nothing).
        private static double LowOver(Config config, TerrainData terrain, Fighter fighter)
        {
            double floor = fighter.Lift ?? 0, best = double.PositiveInfinity;
            double vx = fighter.RootVelocity[0], vz = fighter.RootVelocity[1], speed = JsMath.Hypot(vx, vz);
            double fx = speed > 0.2 ? vx / speed : JsMath.Cos(fighter.Yaw), fz = speed > 0.2 ? vz / speed : -JsMath.Sin(fighter.Yaw);
            double ahead = StoopAhead + StoopAheadSeconds * speed;
            for (double along = -StoopBehind; along <= ahead; along += 0.18)
                best = Js.Min(best, Terrain.UndersideAt(terrain, fighter.Root[0] + fx * along, fighter.Root[1] + fz * along, floor, StoopLeast, config.World.Terrain.StepUp));
            return best - floor;
        }
    }
}
