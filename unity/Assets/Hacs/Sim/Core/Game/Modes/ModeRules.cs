// The modes' rules handed to the game's host (lane INT-1): the adapters by which the Test bench (testbench.js, Modes/TestBench.cs) and the
// tutorial's two parts (main.js enterTutorialSteps, the yard: Tutorial/YardStage.cs; enterBattleTutorialSteps, the battle:
// Tutorial/BattleTutorial.cs) make their bouts through Host.IGameModeRules. <see cref="ModeRules.Register"/> puts them on a host's
// GameModeRules (LiveHostData does, so every host has them). Plain instances, no static state: what a rules object keeps is made from the
// content it is handed, again when it is handed another.
// What the seam does not carry (needs/int-1.md): the page's per-step hooks, so the yard's placing and partner (placeYard, yardStep), the
// battle tutorial's staging, and the weapon bench's standing still (opponentMode 'passive', the step's standStill) are not applied; each
// mode ends on the verdict (Ended: null).
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Game.Tutorial;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Modes
{
    /// <summary>The modes' own rules, registered on a host's <see cref="GameModeRules"/>.</summary>
    public static class ModeRules
    {
        /// <summary>The bench's and the tutorial's rules put on <paramref name="modes"/>; returns it.</summary>
        public static GameModeRules Register(GameModeRules modes)
        {
            if (modes == null) throw new ArgumentNullException(nameof(modes));
            return modes.With(GameModes.Bench, new BenchRules()).With(GameModes.Tutorial, new TutorialRules());
        }
    }

    /// <summary>
    /// main.js testBench over testbench.js: the entry's `key` is a roster entry's id: a unit's (unitBench: a foe of his class and band drawn from
    /// the seed's stream; a one-on-one warrior's key is benched the same way), else an armour set's (`kind/key`: armourBench, the gauntlet at its posts, holding), else a weapon's (`key` or
    /// `shield/key`: weaponBench). The bench's own place, men and posts; game 'versus'.
    /// </summary>
    public sealed class BenchRules : IGameModeRules
    {
        private GameContent _content;
        private Rosters _rosters;
        private Benches _benches;
        private string _lastUnit;
        private double _lastSeed;
        private BenchSetup _lastSetup;

        public GameMatch Match(GameEntry entry, GameContent content, double seed)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            string id = entry.Key ?? (entry.Red.Count > 0 ? entry.Red[0] : null) ?? throw new ArgumentException("a bench entry names its roster entry (`key`)");
            BenchSetup bench = BenchOf(id, content, seed);
            var match = new GameMatch { Place = bench.Place, Posts = bench.Posts };
            match.Red.Add(bench.Player);
            match.Blue.AddRange(bench.Opponents);
            return match;
        }

        public string Ended(World world) => null;

        /// <summary>The bench of the roster entry <paramref name="id"/> (a unit's, an armour set's, a weapon's: the first roster that has it).</summary>
        public BenchSetup BenchOf(string id, GameContent content, double seed)
        {
            Made(content);
            IReadOnlyList<UnitEntry> units = _rosters.Units();
            UnitEntry unit = null;
            for (int i = 0; i < units.Count && unit == null; i++) if (units[i].Id == id) unit = units[i];
            // (A one-on-one warrior's key, as the menu's bench request gives one: benched as a unit against the unit roster.)
            if (unit == null && content.Roster.Warrior(id) is RosterCard warrior) unit = _rosters.WarriorUnit(warrior);
            if (unit != null)
            {
                // (main.js's `again`: each press of a bench a new foe, never the last one again. The last foe is kept per host for the unit it was drawn
                // for; the same seed asked twice is the same fight, so it is answered from the memory.)
                if (_lastUnit == unit.Id && _lastSeed == seed && _lastSetup != null) return _lastSetup;
                string previous = _lastUnit == unit.Id ? _lastSetup?.Foe : null;
                Rng rng = Rng.Seeded(seed);
                BenchSetup drawn = _benches.UnitBench(unit, units, rng.Next, previous);
                _lastUnit = unit.Id;
                _lastSeed = seed;
                _lastSetup = drawn;
                return drawn;
            }
            IReadOnlyList<ArmourEntry> armour = _rosters.Armour();
            for (int i = 0; i < armour.Count; i++) if (armour[i].Id == id) return _benches.ArmourBench(armour[i]);
            IReadOnlyList<WeaponEntry> weapons = _rosters.Weapons();
            for (int i = 0; i < weapons.Count; i++) if (weapons[i].Id == id) return _benches.WeaponBench(weapons[i]);
            throw new ArgumentException("no roster entry '" + id + "' to bench (a unit's, an armour set's or a weapon's id)");
        }

        private void Made(GameContent content)
        {
            if (ReferenceEquals(content, _content)) return;
            _rosters = new Rosters(content.T, content.Cost, content.Roster, content.Custom, content.Factions);
            _benches = new Benches(_rosters, content.Places);
            _content = content;
            _lastUnit = null;
            _lastSetup = null;
        }
    }

    /// <summary>
    /// The tutorial's two parts by the entry's `key`: 'yard' (or none: main.js enterTutorialSteps, the trainee against his partner in the yard's
    /// place, game 'tutorial') and 'battle' (enterBattleTutorialSteps: battletutorial.js tutorialBattle fought as a custom battle, game 'level').
    /// </summary>
    public sealed class TutorialRules : IGameModeRules
    {
        public const string Yard = "yard", Battle = "battle";

        public GameMatch Match(GameEntry entry, GameContent content, double seed)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            switch (entry.Key ?? Yard)
            {
                case Yard: case TutorialGuide.Basics: case TutorialGuide.Arms:
                {
                    var match = new GameMatch { Place = YardSpec.Place };
                    match.Red.Add(YardSpec.Trainee(content.T));
                    match.Blue.Add(YardSpec.Partner(content.T));
                    return match;
                }
                case Battle:
                    return new GameMatch { Battle = BattleTutorialFns.TutorialBattle(content.Custom) };
                default:
                    throw new ArgumentException("no tutorial part '" + entry.Key + "' (yard, basics, arms, battle)");
            }
        }

        public string Ended(World world) => null;
    }
}
