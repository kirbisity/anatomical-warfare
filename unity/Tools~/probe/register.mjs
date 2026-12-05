// `node --import ./unity/Tools~/probe/register.mjs script.mjs`, or `import './probe/register.mjs'` before the source's first import
// (dynamic imports after it): installs the probe hooks (hooks.mjs) for every module loaded from then on.

import { register } from 'node:module';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

export const repoRoot = join(dirname(fileURLToPath(import.meta.url)), '..', '..', '..');

register('./hooks.mjs', import.meta.url, { data: { repoRoot } });
