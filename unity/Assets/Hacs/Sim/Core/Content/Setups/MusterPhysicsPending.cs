// Slice B6d: what muster.js drawUp reaches in physics.js and formation.js, held in Core/Physics/Worlds.cs as private functions that lane B3-S
// is making internal (SpacedRoom, PlaceWings). Until it lands, each throws NotPortedException naming the source line and B3-S; Muster.DrawUp
// is ported in full over them. When B3-S lands, each body calls Worlds' own and this file goes (needs/b6d.md).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;

namespace Hacs.Content
{
    internal static class MusterPhysicsPending
    {
        /// <summary>
        /// physics.js:2553 spacedRoom(team, order, arena, front, riding): how much wider (`across`) and deeper (`deep`) than its order a side
        /// stands. muster.js:219 drawUp's 'level' order passes its own `riding` (musterRides). Physics/Worlds.cs SpacedRoom (B3-S).
        /// </summary>
        internal static (double Across, double Deep) SpacedRoom(Tables t, MemoTables memo, List<BodyInputs> team, SideOrder order, Arena arena, double front, Func<BodyInputs, bool> riding) =>
            throw new NotPortedException("muster.js:219 drawUp's level order: physics.js:2553 spacedRoom (Physics/Worlds.cs SpacedRoom, which lane B3-S is making internal)");

        /// <summary>
        /// formation.js:539 placeWings(riders, sign, order, foot, arena, place, horse): `riders` men on the flanks of the foot line (`foot`: its
        /// front and width), each put by `place(index, x, z)`; muster.js:278 drawUp's riders give no `horse` (0 by 0). Physics/Worlds.cs
        /// PlaceWings (B3-S).
        /// </summary>
        internal static void PlaceWings(Tables t, int riders, double sign, WingsOrder wings, double footFront, double footWidth, Arena arena, Action<int, double, double> place) =>
            throw new NotPortedException("muster.js:278 drawUp's riders: formation.js:539 placeWings (Physics/Worlds.cs PlaceWings, which lane B3-S is making internal)");
    }
}
