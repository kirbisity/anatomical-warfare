// Golden data for JsMath.Pow's special cases (C3a follow-up): node unity/Tools~/golden/jspow.mjs
// ECMA-262 Number::exponentiate differs from C99 pow (System.Math.Pow) for a NaN exponent (1 ** NaN is NaN) and for a base of +-1 with an infinite exponent
// ((+-1) ** +-Infinity is NaN); the rest of its special cases (NaN base, +-0 and +-Infinity bases, odd/even/fractional exponents) agree. Every pair of a grid
// of bases and exponents is run through V8's `**` and `Math.pow`, which must agree with each other, and written as bits.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, writeGolden } from './run.mjs';

const bases = [0, -0, 1, -1, 2, -2, 0.5, -0.5, 3, -3, Infinity, -Infinity, NaN, 1e300, -1e300, 5e-324, -5e-324, 1 + Number.EPSILON, 1 - Number.EPSILON / 2];
const exponents = [0, -0, 1, -1, 2, -2, 3, -3, 0.5, -0.5, 1.5, -1.5, 1e-300, 1e300, -1e300, 2 ** 53, 2 ** 53 + 2, 2 ** 52 + 1, 2 ** 31, 1001, -1001, Infinity, -Infinity, NaN];

const cases = [];
for (const base of bases) {
  for (const exponent of exponents) {
    const power = base ** exponent;
    if (!Object.is(power, Math.pow(base, exponent))) throw new Error(`** and Math.pow differ at ${base}, ${exponent}`);
    cases.push({ base: f64(base), exponent: f64(exponent), result: f64(power) });
  }
}
writeGolden('jspow', { cases });
