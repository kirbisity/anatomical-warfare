# Census and type needs: lane B9r (the mechanisms still stopping: the robot dog, surfaceAt under a fire patch and a man, gaps.js's guards)

What B9r found the generated types cannot hold (D19). B9r edits no generated file (shape.json, *.Fields.g.cs): each need is for the census's
owner (gen-shape, regenerated from a census that records the key as the source writes it). Branch `unity-port/b9r-mechanisms`, source 515af919.

## Read wrongly: an optional key the type holds as always there

| Path | Source line | Reached through | What the C# does | What the source does |
|---|---|---|---|---|
| world.fighters[].burning.by | physics/flame.js:488 igniteMan (`if (by !== undefined) burning.by = by`), read at :586 burnOnMachine (`knockOut(world, fighter, { attacker: burning?.by ?? -1, ... })`) | Physics/Flame.cs IgniteMan (:556) and BurnOnMachine (:682) | `ManBurning.By` is a `double` (Engine/Fighter.Fields.g.cs, `[JsKeys(...,by)]`, no key mask): never set, it reads 0, so a machine set alight by a burning patch alone (flame.js:347, no `by`) that overheats is put out with `attacker: 0`, a real man's id | `by` absent: `attacker: -1`. Also the key: absent in the source until a jet or a torch lights him, always present in the C#'s snapshot |

The fix is the census's: `burning.by` optional (`[Js(Optional = true)] double? By`, or the key-logged form), then Flame.cs reads `burning?.By ?? -1`
as it already does (a `double?` makes that line the source's). No B9r test or fight reaches it: the overheat of a machine lit only by a patch.
