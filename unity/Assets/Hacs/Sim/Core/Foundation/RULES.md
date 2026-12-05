# Rules for Hacs.Sim code (checked by Tests/ArchitectureTests.cs)

- Numbers are `double`. Single precision only where the source has a Float32Array, in a name ending `F32`.
- `Math.Round`, `.Sort(`, `System.Random`, `DateTime.Now`, `Guid.NewGuid`, `Stopwatch`, `GetHashCode`, `UnityEngine` are banned: use `Js.Round`, `Js.StableSort`, `Rng`.
- The transcendentals (sin, cos, atan2, exp, log, pow, sqrt, hypot...) are called through `JsMath` only. `Js.Max`/`Js.Min`/`Js.Sign` have JS's NaN and -0 results.
- `Dictionary`, `HashSet` and friends are banned (their order is not JS's): use `OrderedMap` / `OrderedSet`, which enumerate live as a JS Map/Set does.
- `foreach` is banned outside Foundation. A JS `for...of` over an array re-reads its length each turn, so an element added or removed in the loop changes
  what is visited: port it as `for (int i = 0; i < list.Count; i++)`, which is exact. Where the loop is over an `OrderedMap`/`OrderedSet` (live too) or
  nothing in the loop can change the collection, `foreach` is allowed on a line marked `// js-for-of`.
- No mutable static state. Config tables and caches live on `World`.
- An absent optional number is `double?` (null), never 0 or NaN. `x || d` is `Js.Or`, `x ?? d` is `Js.Coalesce`.
- Outside Foundation also banned (their results differ from JS in NaN, -0 or rounding, or they hide an order): `Math.Max/Min/Sign` (use `Js.Max/Min/Sign`),
  `Convert.ToInt32/ToInt64` (half-even rounding), `double.Parse`/`TryParse` (use `Js.ParseNumber`), LINQ `.Max(`/`.Min(`/`.OrderBy(`/`.ThenBy(`,
  `ToDictionary`, `ToHashSet`, `Hashtable`, `IDictionary<`, any `Random`, `Math.Asinh/Acosh/Atanh`, and number `.ToString(` (use `Js.ToFixed`; if the sim ever needs
  JS's Number#toString, add `Js.NumberToString` with goldens first).
- `x | 0` ports as `Js.ToInt32(x)` and `x >>> 0` as `Js.ToUint32(x)`. A bare `(int)` cast of a double is not scanned (not detectable): where the source truncates,
  write `(int)Math.Truncate(x)` only if it is known to be in range; if it can be NaN, Infinity or out of range, it is `Js.ToInt32`.
- The exemptions are exact paths: `Foundation/JsMath.cs` may call System.Math's transcendentals, `Foundation/OrderedMap.cs` and `OrderedSet.cs` may use `Dictionary`,
  the `Foundation` folder directly under Core may use the banned .NET calls it replaces and `foreach`.
- No manual `GetEnumerator()` or `IEnumerator<>` outside Foundation: an enumerator that is never disposed keeps an `OrderedMap` from compacting. `foreach` disposes. While any enumerator is open the map never compacts (JS keeps iterating whatever is deleted or added), so growth is bounded by the loop's own work.
- Config tables (`Cfg*` classes, `world.Tables.Config`) are written only on a `Config.Clone()` made for the purpose (a test's change, a fight's switches, `Tables.Perturbed`), before it goes into a `Tables` (`With`): never on a `Tables`' own `Config`, never during a fight. `Tables` has no setter (checked).
- `Tables.Ballistics` / `Tables.BallGun` are shared by every `Tables.With` and are writable only by tests before a fight (as the JS globals BALLISTICS / BALL_GUN), like the `Cfg*` rule above.
- Modules reach engine state through narrow seam interfaces named after the JS fields (see Core/Moves.cs), never by declaring members on Fighter/World/BodyModel (`Fighter`, `World`, `EngineState` are declared only under `Core/Engine/`, `BodyModel` only in `Core/Body/BodyModel*.cs`).
