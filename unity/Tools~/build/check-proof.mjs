// The player's proof, checked (slice LS7): node check-proof.mjs <proof dir> [fight]
// The player build, started with -hacsProof <dir>, watched a duel from the menu to its banner and left the bout's recording (recording.json: the sidecar's
// record of the bout, with the world's hash every 60 steps). This checks the world's hash at the replay's length against the replay's own (replay.mjs: the hash
// of the recorded fight), the pins being duel-colosseum 1140 steps eef58a47 and duel-sengoku 900 steps 7bb1a04c.
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

const PINS = { 'duel-colosseum': { step: 1140, hash: 'eef58a47' }, 'duel-sengoku': { step: 900, hash: '7bb1a04c' }, 'battle-pyongyang': { step: 3600, hash: 'aa5fdf00' }, 'battle-pyongyang-walls': { step: 3600, hash: 'WALLS_HASH' } };
const [dir, fight = 'duel-colosseum'] = process.argv.slice(2);
if (!dir) { console.error('usage: node check-proof.mjs <proof dir> [duel-colosseum|duel-sengoku]'); process.exit(2); }
const pin = PINS[fight];
const recording = JSON.parse(readFileSync(join(dir, 'recording.json'), 'utf8'));
let steps = 0;
let found = null;
const hashes = [];
for (const entry of recording.stream) {
  if (entry.s) steps += 1;
  else if (entry.h) { hashes.push(`${steps}:${entry.h}`); if (steps === pin.step) found = entry.h; }
}
console.log(`recording: ${recording.steps} steps, last hash ${recording.hash}, ${hashes.length} hashes on the way`);
console.log(`hash at step ${pin.step}: ${found}; the replay's ${pin.hash}: ${found === pin.hash ? 'EQUAL' : 'DIFFERENT'}`);
process.exit(found === pin.hash ? 0 : 1);
