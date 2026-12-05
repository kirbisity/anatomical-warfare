// How every generator writes its output (slice E1): in the line endings the file already has in the working tree (a checkout with
// core.autocrlf has CRLF, one without has LF; a new file takes LF), so a clean rerun leaves git clean; and `--check`, which writes nothing and
// fails when the committed file differs from what the generator makes, line endings aside. Node 22.

import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname } from 'node:path';

export const CHECK = process.argv.includes('--check');

const lf = (text) => text.replace(/\r\n/g, '\n');

function current(file) {
  try {
    return readFileSync(file, 'utf8');
  } catch {
    return null;
  }
}

/**
 * Writes `content` (LF) to `file` in the file's own line endings; under --check, writes nothing and returns false where the file differs
 * (or is missing), printing why. Returns true when the file is (or now is) up to date.
 */
export function writeGeneratedFile(file, content, { generator, label = file } = {}) {
  content = lf(content);
  const before = current(file);
  if (CHECK) {
    if (before === null || lf(before) !== content) {
      console.error(`${generator} --check: ${label} is out of date (run node unity/Tools~/${generator})`);
      return false;
    }
    return true;
  }
  const crlf = before !== null && before.includes('\r\n');
  const text = crlf ? content.replace(/\n/g, '\r\n') : content;
  if (before === text) return true;
  mkdirSync(dirname(file), { recursive: true });
  writeFileSync(file, text, 'utf8');
  return true;
}
