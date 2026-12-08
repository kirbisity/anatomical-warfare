// A module load hook that counts calls (slice B1b, the session corpus' coverage): nothing is written to src/. As Node loads src/control.js,
// lowstrike.js, weaponarts.js, runsteer.js and sim.js, each top-level `function name(...) {` line (every one of them is a one-line signature;
// this throws if one is not) gets `globalThis.__hacsCount?.('file:name');` after its brace, on the same line, so line numbers stay. With no
// counter set the optional call evaluates nothing: the run is the source's. Registered by count-register.mjs.

const FILES = ['control.js', 'lowstrike.js', 'weaponarts.js', 'runsteer.js', 'sim.js'];

/** The text with a counter at the top of every top-level function's body. */
export function countText(file, text) {
  const lines = text.split('\n');
  for (let i = 0; i < lines.length; i += 1) {
    const m = lines[i].match(/^(?:export )?function (\w+)\(/);
    if (!m) continue;
    if (!/\) \{\r?$/.test(lines[i])) throw new Error(`count-hooks: ${file}:${i + 1} ${m[1]}'s signature is not one line ending ") {"`);
    lines[i] = lines[i].replace(/\{(\r?)$/, `{ globalThis.__hacsCount?.('${file}:${m[1]}');$1`);
  }
  return lines.join('\n');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  const file = FILES.find((name) => url.endsWith(`/src/${name}`));
  if (!file) return result;
  const text = typeof result.source === 'string' ? result.source : new TextDecoder().decode(result.source);
  return { ...result, source: countText(file, text) };
}
