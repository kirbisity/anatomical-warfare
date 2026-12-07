// src/physics/net.js (slice C7.5c): the retiarius's net, carried in the off hand, thrown open over a man, binding his arms and weapon
// until he works or cuts himself free. `world.nets`, fighter.net and fighter.netted are the census's (E4a typed them: NetInFlight, Net,
// Netted). CATCHES is ShotTables.NetCatches.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using static Hacs.Sim.Physics.ShotJs;

namespace Hacs.Sim.Physics
{
    public static class NetFns
    {
        /// <summary>Throw the net at `target`: lobbed from the hand to arrive at his chest, opening as it flies.</summary>
        public static bool CastNet(World world, Fighter fighter, Fighter target)
        {
            if (!(fighter.Net != null && fighter.Net.Held) || fighter.State != "up" || fighter.Punch != null) return false;
            Tables t = world.Tables;
            double[] hand = ShotPending.Point(fighter.X, P.LHand);
            double[] aim = V3.Lerp(ShotPending.Point(target.X, P.Neck), ShotPending.Point(target.X, P.Pelvis), 0.35);
            double[] to = V3.Sub(aim, hand);
            double time = Js.Max(0.15, JsMath.Hypot(to[0], to[2]) / t.Weapons.Net.Speed);
            fighter.Net.Held = false;
            if (world.Nets == null) { world.Nets = new List<NetInFlight>(); world.JsSet("nets"); }
            world.Nets.Add(new NetInFlight
            {
                Id = world.Nets.Count, Owner = fighter.Id, Corner = fighter.Corner, X = hand,
                V = new[] { to[0] / time, to[1] / time + 0.5 * t.Config.World.Gravity * time, to[2] / time }, Age = 0, State = "flying", Target = null,
            });
            // Both hands for the trident now.
            StyleSpec style = null;
            if (fighter.Style != null) t.Moves.Styles.TryGetValue(fighter.Style, out style);
            if (fighter.Weapon != null && fighter.Weapon.Held && style?.Net == true) fighter.Style = "tridentTwo";
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "netCast", Fighter = fighter.Id, Effects = new List<string> { "casts the net" } });
            return true;
        }

        /// <summary>Nets in flight: over a man of the other side, they bind him; short, they fall. Bound men work free (physics.js:5228, the step's `nets` phase).</summary>
        public static void FlyNets(World world, double dt)
        {
            List<NetInFlight> nets = world.Nets;
            for (int index = 0; index < nets.Count; index += 1)
            {
                NetInFlight net = nets[index];
                if (net.State == "flying") FlyNet(world, net, dt);
                else if (net.State == "wrapped") HoldNet(world, net, dt);
                else net.Age += dt;
            }
        }

        private static void FlyNet(World world, NetInFlight net, double dt)
        {
            NetTable spec = world.Tables.Weapons.Net;
            net.Age += dt;
            net.V[1] -= world.Tables.Config.World.Gravity * dt;
            net.X = V3.Add(net.X, V3.Scale(net.V, dt));
            double open = spec.Radius * Js.Min(1, 0.25 + net.Age / spec.Open);
            for (int index = 0; index < world.Fighters.Count; index += 1)
            {
                Fighter other = world.Fighters[index];
                if (other.Corner == net.Corner || other.State != "up" || other.Netted != null) continue;
                List<CapsuleCacheList> parts = Capsules.Of(world.Tables, other);
                for (int c = 0; c < parts.Count; c += 1)
                {
                    CapsuleCacheList capsule = parts[c];
                    if (!ShotTables.NetCatches(capsule.Key)) continue;
                    Closest meet = Contacts.ClosestBetween(net.X, net.X, ShotPending.Point(other.X, (int)capsule.A), ShotPending.Point(other.X, (int)capsule.B));
                    if (V3.Length(V3.Sub(meet.OnFirst, meet.OnSecond)) > open * 0.7 + capsule.Radius) continue;
                    net.State = "wrapped";
                    net.Target = other.Id;
                    other.Netted = new Netted { Net = net.Id, T = 0 };
                    // Whatever blow he had begun is caught up in it.
                    other.Punch = null;
                    other.JsSet("punch");
                    other.Defence = null;
                    other.JsSet("defence");
                    world.Events.Add(new SimEvent { Time = world.Time, Kind = "netted", Fighter = other.Id, Attacker = net.Owner, Effects = new List<string> { "caught in the net" } });
                    return;
                }
            }
            if (net.X[1] <= 0.03 || net.Age > spec.FlightMax) Land(net);
        }

        /// <summary>On a man: it goes where he goes; he works at it, faster with an edge to cut it.</summary>
        private static void HoldNet(World world, NetInFlight net, double dt)
        {
            NetTable spec = world.Tables.Weapons.Net;
            Fighter man = FighterAt(world, U(net.Target));
            net.X = V3.Lerp(ShotPending.Point(man.X, P.Neck), ShotPending.Point(man.X, P.Pelvis), 0.4);
            man.Netted.T += dt;
            WeaponSpec weapon = man.Weapon != null && man.Weapon.Held ? man.Weapon.Spec : null;
            // Object.values(weapon.harm).some((mix) => (mix.cut ?? 0) + (mix.pierce ?? 0) > 0.5): its swing and its thrust.
            bool edged = weapon != null && (
                (weapon.Harm.Swing != null && (weapon.Harm.Swing.Cut ?? 0) + (weapon.Harm.Swing.Pierce ?? 0) > 0.5)
                || (weapon.Harm.Thrust != null && (weapon.Harm.Thrust.Cut ?? 0) + (weapon.Harm.Thrust.Pierce ?? 0) > 0.5));
            double rate = spec.FreeRate * (edged ? spec.BladeFree : 1);
            if (man.State == "out" || world.Rng.Next() < rate * dt)
            {
                man.Netted = null;
                man.JsSet("netted");
                net.X = new[] { net.X[0], 0.02, net.X[2] };
                Land(net);
                if (man.State != "out") world.Events.Add(new SimEvent { Time = world.Time, Kind = "freed", Fighter = man.Id, Effects = new List<string> { edged ? "cuts himself free" : "throws off the net" } });
            }
        }

        private static void Land(NetInFlight net)
        {
            net.State = "ground";
            net.V = new double[] { 0, 0, 0 };
            net.X = new[] { net.X[0], 0.02, net.X[2] };
            net.Age = 0;
        }
    }
}
