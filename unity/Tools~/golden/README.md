# Golden harness (copy this for each core slice)

1. `<module>.mjs` imports the JS with `load('src/...')` (a private function: `privateFunction(path, name)`, the source's own text), runs it on fixed inputs and calls `writeGolden('<module>', { group: [...] })` -> `Assets/Hacs/Sim/Tests/Golden/<module>.json` (data-file shape; read it in C# with `SimFiles.Golden`).
2. Every expectation is computed by the JS in that script. Inputs are the only typed values: edge cases (0, -0, NaN, +-Infinity, halves, 2^52/2^53 limits, empty, unicode, ties) and a fixed-seed spread.
3. Every double is written with `f64(x)`: `"<JS text> <float64 bits hex>"`. The C# test `SimFiles.Bits(node)` checks the text parses to the bits on that runtime, and the test compares `BitConverter` bits of its result (`SimFiles.Canonical`, one value for all NaNs). Integers and strings compare exactly.
4. Where a transcendental makes bits unattainable, compare relative 1e-12 (or looser, stated in the test and in the report), still reading the expectation from the golden file.
5. Run `node unity/Tools~/golden/<module>.mjs` twice: `git diff --exit-code` on the JSON must be empty (no dates, no random, no machine paths). `--check` (honoured by `writeGolden`) writes nothing and ends on "<module>.json: up to date", or "OUT OF DATE: <file>" and exit 1; the gate runs every golden script whose text says `--check`, so name it in the script's head comment.
6. The C# test class loads the file once (`static readonly DataNode Golden = SimFiles.Golden("<module>")`) and has one `[Test]` per group, with the entry's path in every assertion message.
7. The same tests run in `dotnet test unity/dotnet-sim` and Unity EditMode (Mono): both must pass.
8. A new golden is in the slice's commit, with its `.mjs`; regenerating it for a changed source is a reviewed diff.
