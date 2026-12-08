// The engine contract's views of the orders a side is under (ENGINE-ARCHITECTURE.md 9.2), in a file of their own beside BoutViews.cs (the engine
// director's review 4, section 3: the contract is the files of views a presentation reads, found from IBoutView's; Tests/ContractArchitectureTests.cs).
// Slice B2-3: what a man's face reads of the orders (faceexpr.js orderGiven: an order he gave starts his shout; command.js orderOver: whether his
// arm is ordered to charge, faceexpr.js chargeShare), the census's world.commands and world.groupCommands. Interfaces naming no engine type, as
// BoutViews.cs; RACE's implementation is Engine/Views.cs.
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>The orders the sides are under (command.js: world.commands, a side's whole; world.groupCommands, an arm's of it), got from IBoutView.Orders.</summary>
    public interface IOrdersView
    {
        /// <summary>The order a side is under as a whole (world.commands[side]), or null.</summary>
        IOrderView OfSide(string side);
        /// <summary>The order an arm of a side is under ('foot', 'shot', 'horse': world.groupCommands[side][arm]), or null.</summary>
        IOrderView OfArm(string side, string arm);
        /// <summary>The orders a side's arms are under, in the order the source walks them (world.groupCommands[side]'s keys), each one given; empty for none.</summary>
        IReadOnlyList<IOrderView> OfArms(string side);
    }

    /// <summary>An order (command.js giveOrder's record): what it is, who gave it, its serial (one a world, rising) and when it was given (s).</summary>
    public interface IOrderView
    {
        /// <summary>The order's key ('charge', 'hold', ...: command.kind).</summary>
        string Kind { get; }
        /// <summary>The id of the man who gave it, or null (command.by).</summary>
        int? By { get; }
        /// <summary>Its serial (command.serial).</summary>
        double Serial { get; }
        /// <summary>When it was given, s (command.since).</summary>
        double Since { get; }
    }
}
