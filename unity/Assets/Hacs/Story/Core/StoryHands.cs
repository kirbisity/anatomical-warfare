// What the player's hand finds on a man, not on a spot of the floor: the keys at a sergeant's belt, the lock on a bridle; his own steel put up and drawn; and what the hand's
// deed does to a man in the world (he is freed: he wears his own face and clothes, and comes along). Which man and which thing is the level's data.
using System;
using System.Collections.Generic;
using Hacs.Game;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Story
{
    public sealed partial class StoryStage
    {
        /// <summary>How near he must stand to a man lying, and to one on his feet whose belt he means to empty (m).</summary>
        public double ReachDown = 1.8, ReachBelt = 1.25, ReachWith = 15;

        private double Between(Fighter a, Fighter b, out double rise)
        {
            rise = Math.Abs(a.X[P.Pelvis * 3 + 1] - b.X[P.Pelvis * 3 + 1]);
            double dx = a.X[P.Pelvis * 3] - b.X[P.Pelvis * 3], dz = a.X[P.Pelvis * 3 + 2] - b.X[P.Pelvis * 3 + 2];
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// The one thing the hand can do to a man here, wherever he is: take what he carries, from him dead or down, or alive from behind while he has noticed nothing; or a deed done
        /// to him, while he is calm or lies on the ground. Null for nothing.
        /// </summary>
        public StoryMove OnAMan(StoryFacts facts)
        {
            Fighter me = World.Fighters[0];
            for (int i = 0; i < Level.Actions.Count; i++)
            {
                StoryAction action = Level.Actions[i];
                if (action.Of == null || action.By != StoryAction.Hand || facts.Flags.Contains(action.Sets) || facts.Dead.Contains(action.Of) || !action.Needs.Met(facts, StoryClock.Tide(Level, facts))) continue;
                Fighter man = Man(action.Of);
                if (man == null || man.State == "out" || Between(me, man, out double rise) > ReachDown || rise > 1.4) continue;
                if (Minds.Of(action.Of)?.State == "alert" && man.State != "down") continue;
                return new StoryMove { Kind = StoryMoveKind.Act, Id = action.Id };
            }
            for (int i = 0; i < Level.Looks.Count; i++)
            {
                StoryLook look = Level.Looks[i];
                if (look.Of == null || facts.Marks.Contains("seen." + look.Id) || !look.Needs.Met(facts, StoryClock.Tide(Level, facts))) continue;
                Fighter man = Man(look.Of);
                if (man != null && Between(me, man, out double rise) <= ReachDown && rise <= 1.4) return new StoryMove { Kind = StoryMoveKind.Look, Id = look.Id };
            }
            for (int i = 0; i < Level.Items.Count; i++)
            {
                StoryItem item = Level.Items[i];
                if (item.Carrier == null || facts.Held.Contains(item.Id)) continue;
                Fighter man = Man(item.Carrier);
                if (man == null) continue;
                double apart = Between(me, man, out double rise);
                bool lies = man.State == "out" || man.State == "down";
                if (rise > (lies ? 1.4 : 0.6) || apart > (lies ? ReachDown : ReachBelt)) continue;
                if (!lies && !BehindHim(me, man, Minds.Of(item.Carrier))) continue;
                return new StoryMove { Kind = StoryMoveKind.Take, Id = item.Id };
            }
            return null;
        }

        // At his back, and he has noticed nothing.
        private static bool BehindHim(Fighter me, Fighter man, StoryMind mind)
        {
            if (mind == null || mind.State == "alert" || mind.State == "search") return false;
            double dx = me.X[P.Pelvis * 3] - man.X[P.Pelvis * 3], dz = me.X[P.Pelvis * 3 + 2] - man.X[P.Pelvis * 3 + 2], apart = Math.Sqrt(dx * dx + dz * dz);
            return apart > 1e-6 && (Math.Cos(man.Yaw) * dx - Math.Sin(man.Yaw) * dz) / apart < -0.2;
        }

        /// <summary>A deed was done to a man (OnAMan): he is freed if it frees him. True where somebody's clothes changed: the screen must make him anew.</summary>
        public bool Done(string action, StoryFacts facts)
        {
            StoryAction deed = Level.Actions.Find(a => a.Id == action);
            if (deed?.Of == null || !deed.Follows) return false;
            return Free(deed.Of);
        }

        // Freed: in his own clothes with the player's own face, nobody's enemy, and he comes along.
        private bool Free(string id)
        {
            int index = Place.Men.FindIndex(m => m.Id == id);
            if (index < 0) return false;
            StoryMan man = Place.Men[index];
            Fighter fighter = World.Fighters[index + 1];
            fighter.Corner = "grey";
            fighter.JsSet("corner");
            StoryMind mind = Minds.Minds[index];
            mind.State = "free";
            mind.Follows = true;
            if (man.Freed == null) return false;
            BodyInputs body = StoryCast.Dressed(fighter.Body.Inputs, man.Freed, man.FreedDesign, null, man.FreedName);
            if (Player.Look != null) body = BodyInputs.JsWith(body, ("look", Player.Look));
            Revive.Reclothe(World, fighter, body);
            Revive.RefreshProps(World, fighter);
            return true;
        }

        // What the player has taken to wear is on him, over what he came in. True where that changed him.
        private bool Dress(StoryFacts facts)
        {
            StoryItem worn = Level.Items.Find(i => i.Wears != null && facts.Held.Contains(i.Id));
            Fighter me = World.Fighters[0];
            if (worn == null) return false;
            BodyInputs body = StoryCast.Dressed(Player, worn.Wears, worn.WearsDesign, null, null);
            Revive.Reclothe(World, me, body);
            Revive.RefreshProps(World, me);
            return true;
        }

        /// <summary>A thing was taken: worn at once if it is worn. True where the screen must make him anew.</summary>
        public bool Took(string item, StoryFacts facts) => Level.Items.Find(i => i.Id == item)?.Wears != null && Dress(facts);

        // The men freed before this world was made: beside the player, as they came with him.
        private void Freed(StoryFacts facts)
        {
            for (int i = 0; i < Level.Actions.Count; i++)
            {
                StoryAction deed = Level.Actions[i];
                if (!deed.Follows || !facts.Flags.Contains(deed.Sets) || facts.Dead.Contains(deed.Of) || Man(deed.Of) == null) continue;
                Free(deed.Of);
                Beside(Man(deed.Of));
            }
        }

        // On the floor a step from the player, the first way round him that is clear.
        private void Beside(Fighter man)
        {
            Fighter me = World.Fighters[0];
            double x = me.X[P.Pelvis * 3], z = me.X[P.Pelvis * 3 + 2], floor = me.X[P.Pelvis * 3 + 1] - 0.9;
            for (int k = 0; k < 16; k++)
            {
                double way = me.Yaw + Math.PI + (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * Math.PI / 8;
                var at = new[] { x + Math.Cos(way) * 1.3, z - Math.Sin(way) * 1.3 };
                double under = Terrain.FloorAt(World.Arena.Terrain, at[0], at[1], floor + 0.5);
                if (double.IsInfinity(under) || double.IsNaN(under) || Math.Abs(under - floor) > 0.45) continue;
                CfgWorldTerrain spec = Tables.Config.World.Terrain;
                var push = new[] { at[0], at[1] };
                if (Terrain.PushOut(Tables.Config, World.Arena.Terrain, push, spec.BodyRadius, under + spec.StepUp, under + spec.BodyHeight, 0)) continue;
                Fighters.PlaceOnFloor(man, at[0], at[1], under, me.Yaw);
                return;
            }
            Fighters.PlaceOnFloor(man, x, z, floor, me.Yaw);
        }

        /// <summary>The man who has been freed and is not with the player now (too far to leave with him); null where nobody is missing.</summary>
        public string LeftBehind(StoryFacts facts)
        {
            for (int i = 0; i < Level.Actions.Count; i++)
            {
                StoryAction deed = Level.Actions[i];
                if (!deed.Follows || !facts.Flags.Contains(deed.Sets) || facts.Dead.Contains(deed.Of)) continue;
                Fighter man = Man(deed.Of);
                if (man == null) continue;
                double apart = Between(World.Fighters[0], man, out double rise);
                if (apart > ReachWith || rise > 6) return deed.Of;
            }
            return null;
        }

        /// <summary>Where the man is whom a deed would free, while he lives and is not freed [x, y, z]; null for none.</summary>
        public double[] Bound(StoryFacts facts)
        {
            StoryAction deed = Level.Actions.Find(a => a.Follows);
            if (deed == null || facts.Flags.Contains(deed.Sets) || facts.Dead.Contains(deed.Of)) return null;
            Fighter man = Man(deed.Of);
            return man == null || man.State == "out" ? null : Fighters.Point(man.X, P.Head);
        }

        /// <summary>How near a man must stand to a gate to be let in, and how far from it he must be for it to shut behind him (m).</summary>
        private const double Knocks = 5, Clears = 4;

        // (The world is made anew at a bell, so its own time is the time since.) The gates the watch opens itself: to one who passes for theirs and stands before it, unhunted, for a while after a bell; and shut again behind him, or when that while is over.
        private void LetIn(StoryFacts facts)
        {
            Fighter me = World.Fighters[0];
            for (int i = 0; i < Place.Doors.Count; i++)
            {
                StoryDoor door = Place.Doors[i];
                StoryLink link = Level.Links.Find(l => l.Key == door.Link);
                if (link.LetInAt == null) continue;
                string mark = "unlocked." + link.Key;
                double x = me.X[P.Pelvis * 3] - door.At[0], z = me.X[P.Pelvis * 3 + 2] - door.At[1], apart = Math.Sqrt(x * x + z * z);
                bool open = facts.Marks.Contains(mark), relief = World.Time <= link.LetInFor && facts.Bells > 0;
                if (open && apart > Clears && (facts.Area != link.LetInAt || !relief)) facts.Marks.Remove(mark);
                else if (!open && relief && facts.Area == link.LetInAt && apart <= Knocks && me.State == "up" && StoryMinds.CoatWorks(Minds.Signs(World, facts)) && !Minds.AnyAlert()
                    && link.Needs.Met(facts, StoryClock.Tide(Level, facts)))
                {
                    facts.Marks.Add(mark);
                    // (those who open it have let him in: they are the ones who know that coat)
                    string within = link.Other(link.LetInAt);
                    for (int k = 0; k < Place.Men.Count; k++) if (Place.Men[k].Area == within && Place.Men[k].Kind == "guard") Minds.Minds[k].Expected = true;
                }
            }
        }

        private string _shutAt;

        // At a door that does not open for him he is told why, once each time he comes to it.
        private void TellShut(StoryRun run)
        {
            Fighter me = World.Fighters[0];
            double x = me.X[P.Pelvis * 3], z = me.X[P.Pelvis * 3 + 2], y = me.X[P.Pelvis * 3 + 1] - 0.9;
            for (int i = 0; i < Place.Doors.Count; i++)
            {
                StoryDoor door = Place.Doors[i];
                double apart = Math.Sqrt((x - door.At[0]) * (x - door.At[0]) + (z - door.At[1]) * (z - door.At[1]));
                bool here = apart < (_shutAt == door.Link ? 3.5 : 1.9) && y > door.Bottom - 1.2 && y < door.Top;
                if (_shutAt == door.Link) { if (!here) _shutAt = null; continue; }
                if (!here || _shutAt != null) continue;
                StoryLink link = Level.Links.Find(l => l.Key == door.Link);
                // (a hidden door says nothing of itself)
                if (link.Hidden || link.Other(run.Facts.Area) == null || StoryRules.StandsOpen(Level, link, run.Facts) || (StoryRules.CanPass(Level, link, run.Facts.Area, run.Facts, out string why) && link.LetInAt != run.Facts.Area)) continue;
                _shutAt = door.Link;
                run.Told.Add(new StoryTold { Type = "say", Word = link.LetInAt == run.Facts.Area ? "say.let_in" : why == "key" ? "say.locked_key" : "say.locked", Id = door.Link });
            }
        }
    }
}
