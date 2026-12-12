// The tables of src/pose.js as typed C# (slice C6a): node unity/Tools~/gen-pose.mjs [--check] -> Core/Body/PoseTables.g.cs.
// POSE is read from Sim/Data/pose.json; `vec` (functions) is ported by hand as V3 (Core/Body/V3.cs). The rules are gen-tables-lib.mjs's.

import { generateModule } from '../gen-tables-lib.mjs';

await generateModule({
  generator: 'gen-pose.mjs',
  module: 'src/pose.js',
  moduleClass: 'PoseTables',
  namespace: 'Hacs.Sim',
  out: 'Body/PoseTables.g.cs',
  dataFile: 'pose.json',
  summary: 'The tables of src/pose.js (immutable after Load).',
  skip: ['vec'],
});
