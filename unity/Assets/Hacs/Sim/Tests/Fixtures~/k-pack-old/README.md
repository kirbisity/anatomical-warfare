# The old item tables (K-PACK proof (a))

Each engine item table's embedded JSON (`private const string Json` in WeaponsTables, LoadoutTables, OutfitsTables.Data,
OutfitSetsTables, PeoplesTables, HorsesTables, RobotDogsTables at 65303d99), verbatim (the C# verbatim string's `""` read as `"`),
one file per table under the pack's names. Their node paths, which the links name, start with the class's name (each class's `Root`).
ItemPackProofTests converts them to the pack's files (`Converter_...`, run once) and builds every battle from these and from the pack
side by side. Evidence only: nothing in the game reads them.
