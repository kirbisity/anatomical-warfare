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
