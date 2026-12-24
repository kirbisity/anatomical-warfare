// The engine's own types as crowdgrid.js's seams (C4b). A hand-written partial of the generated Engine.CrowdGrid is refused by gen-shape (two types of one name),
// so these are adapters over the generated types, working in place: EngineCrowdGridCells wraps one Engine.CrowdGrid (`engine.crowdgrid.crowdGrids.think` /
// `.step`: its Loose is a List<JsValue>, its Found a List<double>, neither copied), EngineCrowdGridState wraps Engine.CrowdGridState. The engine's World
// implements ICrowdWorld (Fighters, CrowdGridState = a cached EngineCrowdGridState over world.Engine.CrowdGrid, CrowdGridTable) and its Fighter ICrowdFighter (X).
using System.Collections.Generic;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    /// <summary>One Engine.CrowdGrid as ICrowdGridCells: every member reads and writes the generated object's own fields.</summary>
    public sealed class EngineCrowdGridCells : ICrowdGridCells
    {
        public readonly CrowdGrid Grid;

        // `grid.world` as it was assigned: the grid is filled for any ICrowdWorld (an Engine.World, or another implementer in a test); the generated field holds
        // it where it is an Engine.World. The JS compares by identity only.
        private object _givenWorld;

        public EngineCrowdGridCells(CrowdGrid grid) { Grid = grid; }

        /// <summary>newCrowdGrid() (crowdgrid.js:20) as the generated type: an empty grid.</summary>
        public static CrowdGrid Fresh() => new CrowdGrid
        {
            World = null, Count = 0, Cell = 1, MinX = 0, MinZ = 0, Nx = 0, Nz = 0,
            X = new double[0], Z = new double[0], Start = new int[1], Order = new int[0], Loose = new List<JsValue>(), Found = new List<double>(), Seen = new byte[0],
        };

        public object World
        {
            get => _givenWorld ?? Grid.World;
            set
            {
                _givenWorld = value;
                Grid.World = value as World;
            }
        }

        public double Count { get => Grid.Count; set => Grid.Count = value; }
        public double Cell { get => Grid.Cell; set => Grid.Cell = value; }
        public double MinX { get => Grid.MinX; set => Grid.MinX = value; }
        public double MinZ { get => Grid.MinZ; set => Grid.MinZ = value; }
        public double Nx { get => Grid.Nx; set => Grid.Nx = value; }
        public double Nz { get => Grid.Nz; set => Grid.Nz = value; }
        public double[] X { get => Grid.X; set => Grid.X = value; }
        public double[] Z { get => Grid.Z; set => Grid.Z = value; }
        public int[] Start { get => Grid.Start; set => Grid.Start = value; }
        public int[] Order { get => Grid.Order; set => Grid.Order = value; }
        public byte[] Seen { get => Grid.Seen; set => Grid.Seen = value; }

        public int LooseCount => Grid.Loose.Count;
        public int LooseAt(int i) => (int)Grid.Loose[i].Number;
        public void LooseClear() => Grid.Loose.Clear();
        public void LooseAdd(int index) => Grid.Loose.Add(JsValue.Of(index));
        public int FoundCount => Grid.Found.Count;
        public int FoundAt(int i) => (int)Grid.Found[i];
        public void FoundClear() => Grid.Found.Clear();
        public void FoundAdd(int index) => Grid.Found.Add(index);
        private double[] _sortFrom, _sortTo;
        public void FoundSort() => Js.StableSortAscending(Grid.Found, ref _sortFrom, ref _sortTo);
        public int[] VisitMarks { get; set; }
        public int VisitStamp { get; set; }
        public CrowdPending Pending { get; } = new CrowdPending();
    }

    /// <summary>`engine.crowdgrid` (crowdgrid.js:25-26) as ICrowdGridState. Makes the two grids (newCrowdGrid) if the state has none yet; one object per world.</summary>
    public sealed class EngineCrowdGridState : ICrowdGridState
    {
        private readonly CrowdGridState _state;
        private EngineCrowdGridCells _think;
        private EngineCrowdGridCells _step;

        public EngineCrowdGridState(CrowdGridState state)
        {
            _state = state;
            if (_state.CrowdGrids == null) _state.CrowdGrids = new CrowdGrids();
            if (_state.CrowdGrids.Think == null) _state.CrowdGrids.Think = EngineCrowdGridCells.Fresh();
            if (_state.CrowdGrids.Step == null) _state.CrowdGrids.Step = EngineCrowdGridCells.Fresh();
            _think = new EngineCrowdGridCells(_state.CrowdGrids.Think);
            _step = new EngineCrowdGridCells(_state.CrowdGrids.Step);
        }

        public ICrowdGridCells Think => _think;
        public ICrowdGridCells Step => _step;

        public ICrowdGridCells Live
        {
            get
            {
                CrowdGrid live = _state.LiveCrowdGrid;
                if (live == null) return null;
                if (ReferenceEquals(live, _think.Grid)) return _think;
                if (ReferenceEquals(live, _step.Grid)) return _step;
                return new EngineCrowdGridCells(live);
            }
            set => _state.LiveCrowdGrid = value == null ? null : ((EngineCrowdGridCells)value).Grid;
        }
    }
}
