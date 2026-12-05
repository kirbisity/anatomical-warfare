# C7 slice review brief (fresh, read-only; Sonnet)

You review one C7 physics slice of the HACS JS-to-C# Unity port. The slice followed
`C:\Users\zyn_z\AppData\Local\Temp\claude\s\949629695169\scratchpad\C7-COMMON.md`.

- Work in a scratch worktree or clone under `C:\Users\zyn_z\AppData\Local\Temp\claude\s\949629695169\scratchpad\<slice>-review\`.
- Commit nothing. Leave the folder in place: deleting it may be denied.
- Tools are not on PATH in bash: dotnet `"/c/Program Files/dotnet/dotnet.exe"`, node `"/c/Program Files/nodejs/node.exe"`.

Most of a C7 slice can't be proved by phase parity yet, because its phases reach other slices' placeholders. Your reading is the main check on whether the port is faithful, and earlier reviews found real defects that way. One was a float-order change in an accumulation: `(w ?? 0) + a + b + c` ported as `w + (a + b + c)`.

## Pass 1: is it faithful to the source?
- Read the slice's central functions line by line against the JS. Your brief names them; add any others you think are risky. Check:
  - operation and float order, especially accumulations and compound expressions;
  - loop order, and iteration over Set/Map, including deletion during iteration;
  - every rng draw, in the same place and the same number of times;
  - early returns;
  - truthiness of `||`, `??` and `!x` on NaN, -0, 0 and '';
  - undefined vs null.
- Every placeholder throws NotPortedException; none returns a made-up value.
- Constants that stand in for census keys the census lacks (read as absent or false) must match what the codec loads today. Say whether each one needs a tripwire test.
- Run the slice's phase-parity tests and goldens yourself.
- Mutate one line in a function that has an executable check, and confirm a test fails.
- Say which functions have no executable check at all.

## Pass 2: standards
- `dotnet test unity/dotnet-sim` (it runs the scans). Check for banned APIs.
- Per-substep allocation the source doesn't make: LINQ, closures, boxing, `foreach` over OrderedSet/OrderedMap (a yield iterator).
- Stepping.cs: only the slice's own stub lines changed.
- `git diff --stat <base>..<head>`: no generated `*.g.cs`, gen-*.mjs, shape.json, owned.mjs, jskinds.mjs, codec, stepdump, probe/*, PARITY.md or ENGINE-DESIGN.md edits. If existing tests changed, confirm they are type swaps only.
- Fixture and golden sizes.
- Judge each proposed deviation: honest or not, and why.

## Trial merge onto the pilot SHA your brief gives
- Is it textually clean? Does it compile?
- Run dotnet-sim on the result.

## Verdict
MERGE, MERGE-WITH-FOLLOWUPS or BLOCK. List findings as file:line, the defect and the fix. Keep the whole report under 40 lines.
