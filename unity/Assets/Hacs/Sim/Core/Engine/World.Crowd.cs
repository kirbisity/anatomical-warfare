// Slice C7.1: the engine's World and Fighter as crowdgrid.js reads them (C4b's seams, D10): ICrowdWorld is `world.fighters` (the world's own
// list, read live: men added during a look are seen), the grids of `engine.crowdgrid` (EngineCrowdGridState over world.Engine.CrowdGrid, one
// adapter per state object: a world whose Engine is replaced, as a loaded probe's is, gets one over the new state) and CROWD_GRID
// (Tables.CrowdGrid); ICrowdFighter is `fighter.x`.
using System.Collections.Generic;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class World : ICrowdWorld
    {
        private EngineCrowdGridState _crowdGridState;
        private CrowdGridState _crowdGridStateOf;

        IReadOnlyList<ICrowdFighter> ICrowdWorld.Fighters => Fighters;

        ICrowdGridState ICrowdWorld.CrowdGridState
        {
            get
            {
                CrowdGridState state = Engine.CrowdGrid;
                if (_crowdGridState == null || !ReferenceEquals(_crowdGridStateOf, state))
                {
                    _crowdGridState = new EngineCrowdGridState(state);
                    _crowdGridStateOf = state;
                }
                return _crowdGridState;
            }
        }

        CrowdGridTable ICrowdWorld.CrowdGridTable => Tables.CrowdGrid;
    }

    public sealed partial class Fighter : ICrowdFighter
    {
        double[] ICrowdFighter.X => X;
    }
}
