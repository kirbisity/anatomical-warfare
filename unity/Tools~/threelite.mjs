// The part of three.js (r128, the version index.html loads) that builds a weapon's or a shield's geometry, written out here because three.js
// is a browser global the page loads from a CDN and Node has none. Slice G6 (weapons and shields) runs the source's own builders
// (src/weaponview.js buildWeaponMesh, buildShieldMesh, src/arenaview.js buildArenaWeapon, buildArenaShield) with THREE set to this, so the
// recipes are the JS's own, and only three's geometry arithmetic is written here. Each class below follows three.js r128's source (the
// order of vertices, the winding, the normals, float32 attributes), and says so where it is a port. Not here: rendering, lights, textures
// (a canvas texture keeps the canvas' first fill colour, `userData.fill`, and nothing more), skinning, anything the builders do not call.
// A name three has that the builders did not call is a Proxy that throws if it is used while a mesh is being built (`building`).

const TAU = Math.PI * 2;
export const state = { building: false, missing: new Set() };

// ---- sin and cos, rounded as Chrome's are ------------------------------------------------------------------------------------
// Chrome's V8 takes Math.sin and Math.cos from glibc's, which round correctly in all but a rare argument. Node's V8 (22) uses fdlibm's, which is
// one ulp off in a few of every hundred (cos(-0.6853981633974483) is ...465 there, ...464 in Chrome). A position is rounded to float32 and hides
// it, but a matrix is a double and shows it: the quaternion of a turn about y by a quarter and about z by 1.9 differed in its last bit from the
// page's. `installPageMath()` replaces Math.sin and Math.cos with versions that round correctly (a Taylor series in 192-bit fixed point), so a
// build in Node gives the page's own bits. (Math.tan, atan2, ... agree on the arguments the builders use; the digest against the page checks.)
const FIX = 192n;
const FIX_ONE = 1n << FIX;
function machinArctanInverse(n) { // arctan(1/n) in fixed point
  const nn = BigInt(n * n); let term = FIX_ONE / BigInt(n); let sum = term; let k = 1n; let sign = -1n;
  while (term !== 0n) { term /= nn; k += 2n; sum += (sign * term) / k; sign = -sign; }
  return sum;
}
const FIX_PI = 4n * (4n * machinArctanInverse(5) - machinArctanInverse(239));
function exactFixed(x) { // a double as fixed point, exactly
  const view = new DataView(new ArrayBuffer(8));
  view.setFloat64(0, x);
  const bits = view.getBigUint64(0);
  const exponent = Number((bits >> 52n) & 0x7ffn);
  const mantissa = (bits & ((1n << 52n) - 1n)) | (exponent ? 1n << 52n : 0n);
  const shift = BigInt(exponent - 1075) + FIX;
  const magnitude = shift >= 0n ? mantissa << shift : mantissa >> -shift;
  return bits >> 63n ? -magnitude : magnitude;
}
function fixedToDouble(f) { // round to nearest, ties to even
  if (f === 0n) return 0;
  const negative = f < 0n;
  if (negative) f = -f;
  const length = f.toString(2).length;
  const drop = length - 53;
  let m = drop > 0 ? f >> BigInt(drop) : f << BigInt(-drop);
  if (drop > 0) {
    const half = 1n << BigInt(drop - 1);
    const rest = f & ((1n << BigInt(drop)) - 1n);
    if (rest > half || (rest === half && (m & 1n))) m += 1n;
  }
  const value = Number(m) * 2 ** (drop - Number(FIX));
  return negative ? -value : value;
}
function sinCosFixed(x) { // [sin x, cos x] as fixed point; x reduced to [-pi, pi] first
  let f = exactFixed(x);
  const turn = 2n * FIX_PI;
  f %= turn;
  if (f > FIX_PI) f -= turn; else if (f < -FIX_PI) f += turn;
  let sin = 0n, cos = 0n, term = FIX_ONE;
  for (let k = 0; term !== 0n; k += 1) {
    const phase = k % 4;
    if (phase === 0) cos += term; else if (phase === 1) sin += term; else if (phase === 2) cos -= term; else sin -= term;
    term = ((term * f) >> FIX) / BigInt(k + 1);
  }
  return [sin, cos];
}
const nodeSin = Math.sin, nodeCos = Math.cos;
function pageSin(x) { return !Number.isFinite(x) || Math.abs(x) < 1e-9 ? nodeSin(x) : fixedToDouble(sinCosFixed(x)[0]); }
function pageCos(x) { return !Number.isFinite(x) || Math.abs(x) < 1e-9 ? nodeCos(x) : fixedToDouble(sinCosFixed(x)[1]); }
export function installPageMath() { Math.sin = pageSin; Math.cos = pageCos; }
/** Put Node's own back (a tool that steps the simulation must not run it on the page's sine: the sim's parity is with Node's). */
export function restoreNodeMath() { Math.sin = nodeSin; Math.cos = nodeCos; }

// ---- Vectors ----------------------------------------------------------------------------------------------------------------

export class Vector2 {
  constructor(x = 0, y = 0) { this.x = x; this.y = y; }
  set(x, y) { this.x = x; this.y = y; return this; }
  clone() { return new Vector2(this.x, this.y); }
  equals(v) { return v.x === this.x && v.y === this.y; }
  multiplyScalar(s) { this.x *= s; this.y *= s; return this; }
  add(v) { this.x += v.x; this.y += v.y; return this; }
}

export class Vector3 {
  constructor(x = 0, y = 0, z = 0) { this.x = x; this.y = y; this.z = z; }
  set(x, y, z) { this.x = x; this.y = y; this.z = z; return this; }
  copy(v) { this.x = v.x; this.y = v.y; this.z = v.z; return this; }
  clone() { return new Vector3(this.x, this.y, this.z); }
  add(v) { this.x += v.x; this.y += v.y; this.z += v.z; return this; }
  sub(v) { this.x -= v.x; this.y -= v.y; this.z -= v.z; return this; }
  subVectors(a, b) { this.x = a.x - b.x; this.y = a.y - b.y; this.z = a.z - b.z; return this; }
  addVectors(a, b) { this.x = a.x + b.x; this.y = a.y + b.y; this.z = a.z + b.z; return this; }
  multiplyScalar(s) { this.x *= s; this.y *= s; this.z *= s; return this; }
  addScaledVector(v, s) { this.x += v.x * s; this.y += v.y * s; this.z += v.z * s; return this; }
  dot(v) { return this.x * v.x + this.y * v.y + this.z * v.z; }
  lengthSq() { return this.x * this.x + this.y * this.y + this.z * this.z; }
  length() { return Math.sqrt(this.lengthSq()); }
  normalize() { return this.divideScalar(this.length() || 1); }
  divideScalar(s) { return this.multiplyScalar(1 / s); }
  negate() { this.x = -this.x; this.y = -this.y; this.z = -this.z; return this; }
  cross(v) { return this.crossVectors(this, v); }
  crossVectors(a, b) {
    const ax = a.x, ay = a.y, az = a.z, bx = b.x, by = b.y, bz = b.z;
    this.x = ay * bz - az * by; this.y = az * bx - ax * bz; this.z = ax * by - ay * bx;
    return this;
  }
  distanceToSquared(v) { const dx = this.x - v.x, dy = this.y - v.y, dz = this.z - v.z; return dx * dx + dy * dy + dz * dz; }
  distanceTo(v) { return Math.sqrt(this.distanceToSquared(v)); }
  lerp(v, a) { this.x += (v.x - this.x) * a; this.y += (v.y - this.y) * a; this.z += (v.z - this.z) * a; return this; }
  getComponent(i) { return i === 0 ? this.x : i === 1 ? this.y : this.z; }
  toArray() { return [this.x, this.y, this.z]; }
  setFromMatrixPosition(m) { const e = m.elements; this.x = e[12]; this.y = e[13]; this.z = e[14]; return this; }
  applyMatrix4(m) {
    const x = this.x, y = this.y, z = this.z, e = m.elements;
    const w = 1 / (e[3] * x + e[7] * y + e[11] * z + e[15]);
    this.x = (e[0] * x + e[4] * y + e[8] * z + e[12]) * w;
    this.y = (e[1] * x + e[5] * y + e[9] * z + e[13]) * w;
    this.z = (e[2] * x + e[6] * y + e[10] * z + e[14]) * w;
    return this;
  }
  /** Matrix4.makeRotationAxis's use in Curve.computeFrenetFrames: the matrix applied as a direction (w 1). */
  applyQuaternion(q) {
    const x = this.x, y = this.y, z = this.z, qx = q.x, qy = q.y, qz = q.z, qw = q.w;
    const ix = qw * x + qy * z - qz * y, iy = qw * y + qz * x - qx * z, iz = qw * z + qx * y - qy * x, iw = -qx * x - qy * y - qz * z;
    this.x = ix * qw + iw * -qx + iy * -qz - iz * -qy;
    this.y = iy * qw + iw * -qy + iz * -qx - ix * -qz;
    this.z = iz * qw + iw * -qz + ix * -qy - iy * -qx;
    return this;
  }
}

export class Vector4 {
  constructor(x = 0, y = 0, z = 0, w = 1) { this.x = x; this.y = y; this.z = z; this.w = w; }
}

// (Slice G4-W2: Color is r128's own, ported from three.js r128 build/three.js: r, g and b are floats, set/setHex/setStyle/setHSL/getHex/getHSL/lerp/
// multiplyScalar ... as r128 has them, getHex truncating as r128 does. The earlier hex-only class could not run wardrobe.js's roleColors. `hex` is kept, a getter.)
const _colorKeywords = {
	'aliceblue': 0xF0F8FF,
	'antiquewhite': 0xFAEBD7,
	'aqua': 0x00FFFF,
	'aquamarine': 0x7FFFD4,
	'azure': 0xF0FFFF,
	'beige': 0xF5F5DC,
	'bisque': 0xFFE4C4,
	'black': 0x000000,
	'blanchedalmond': 0xFFEBCD,
	'blue': 0x0000FF,
	'blueviolet': 0x8A2BE2,
	'brown': 0xA52A2A,
	'burlywood': 0xDEB887,
	'cadetblue': 0x5F9EA0,
	'chartreuse': 0x7FFF00,
	'chocolate': 0xD2691E,
	'coral': 0xFF7F50,
	'cornflowerblue': 0x6495ED,
	'cornsilk': 0xFFF8DC,
	'crimson': 0xDC143C,
	'cyan': 0x00FFFF,
	'darkblue': 0x00008B,
	'darkcyan': 0x008B8B,
	'darkgoldenrod': 0xB8860B,
	'darkgray': 0xA9A9A9,
	'darkgreen': 0x006400,
	'darkgrey': 0xA9A9A9,
	'darkkhaki': 0xBDB76B,
	'darkmagenta': 0x8B008B,
	'darkolivegreen': 0x556B2F,
	'darkorange': 0xFF8C00,
	'darkorchid': 0x9932CC,
	'darkred': 0x8B0000,
	'darksalmon': 0xE9967A,
	'darkseagreen': 0x8FBC8F,
	'darkslateblue': 0x483D8B,
	'darkslategray': 0x2F4F4F,
	'darkslategrey': 0x2F4F4F,
	'darkturquoise': 0x00CED1,
	'darkviolet': 0x9400D3,
	'deeppink': 0xFF1493,
	'deepskyblue': 0x00BFFF,
	'dimgray': 0x696969,
	'dimgrey': 0x696969,
	'dodgerblue': 0x1E90FF,
	'firebrick': 0xB22222,
	'floralwhite': 0xFFFAF0,
	'forestgreen': 0x228B22,
	'fuchsia': 0xFF00FF,
	'gainsboro': 0xDCDCDC,
	'ghostwhite': 0xF8F8FF,
	'gold': 0xFFD700,
	'goldenrod': 0xDAA520,
	'gray': 0x808080,
	'green': 0x008000,
	'greenyellow': 0xADFF2F,
	'grey': 0x808080,
	'honeydew': 0xF0FFF0,
	'hotpink': 0xFF69B4,
	'indianred': 0xCD5C5C,
	'indigo': 0x4B0082,
	'ivory': 0xFFFFF0,
	'khaki': 0xF0E68C,
	'lavender': 0xE6E6FA,
	'lavenderblush': 0xFFF0F5,
	'lawngreen': 0x7CFC00,
	'lemonchiffon': 0xFFFACD,
	'lightblue': 0xADD8E6,
	'lightcoral': 0xF08080,
	'lightcyan': 0xE0FFFF,
	'lightgoldenrodyellow': 0xFAFAD2,
	'lightgray': 0xD3D3D3,
	'lightgreen': 0x90EE90,
	'lightgrey': 0xD3D3D3,
	'lightpink': 0xFFB6C1,
	'lightsalmon': 0xFFA07A,
	'lightseagreen': 0x20B2AA,
	'lightskyblue': 0x87CEFA,
	'lightslategray': 0x778899,
	'lightslategrey': 0x778899,
	'lightsteelblue': 0xB0C4DE,
	'lightyellow': 0xFFFFE0,
	'lime': 0x00FF00,
	'limegreen': 0x32CD32,
	'linen': 0xFAF0E6,
	'magenta': 0xFF00FF,
	'maroon': 0x800000,
	'mediumaquamarine': 0x66CDAA,
	'mediumblue': 0x0000CD,
	'mediumorchid': 0xBA55D3,
	'mediumpurple': 0x9370DB,
	'mediumseagreen': 0x3CB371,
	'mediumslateblue': 0x7B68EE,
	'mediumspringgreen': 0x00FA9A,
	'mediumturquoise': 0x48D1CC,
	'mediumvioletred': 0xC71585,
	'midnightblue': 0x191970,
	'mintcream': 0xF5FFFA,
	'mistyrose': 0xFFE4E1,
	'moccasin': 0xFFE4B5,
	'navajowhite': 0xFFDEAD,
	'navy': 0x000080,
	'oldlace': 0xFDF5E6,
	'olive': 0x808000,
	'olivedrab': 0x6B8E23,
	'orange': 0xFFA500,
	'orangered': 0xFF4500,
	'orchid': 0xDA70D6,
	'palegoldenrod': 0xEEE8AA,
	'palegreen': 0x98FB98,
	'paleturquoise': 0xAFEEEE,
	'palevioletred': 0xDB7093,
	'papayawhip': 0xFFEFD5,
	'peachpuff': 0xFFDAB9,
	'peru': 0xCD853F,
	'pink': 0xFFC0CB,
	'plum': 0xDDA0DD,
	'powderblue': 0xB0E0E6,
	'purple': 0x800080,
	'rebeccapurple': 0x663399,
	'red': 0xFF0000,
	'rosybrown': 0xBC8F8F,
	'royalblue': 0x4169E1,
	'saddlebrown': 0x8B4513,
	'salmon': 0xFA8072,
	'sandybrown': 0xF4A460,
	'seagreen': 0x2E8B57,
	'seashell': 0xFFF5EE,
	'sienna': 0xA0522D,
	'silver': 0xC0C0C0,
	'skyblue': 0x87CEEB,
	'slateblue': 0x6A5ACD,
	'slategray': 0x708090,
	'slategrey': 0x708090,
	'snow': 0xFFFAFA,
	'springgreen': 0x00FF7F,
	'steelblue': 0x4682B4,
	'tan': 0xD2B48C,
	'teal': 0x008080,
	'thistle': 0xD8BFD8,
	'tomato': 0xFF6347,
	'turquoise': 0x40E0D0,
	'violet': 0xEE82EE,
	'wheat': 0xF5DEB3,
	'white': 0xFFFFFF,
	'whitesmoke': 0xF5F5F5,
	'yellow': 0xFFFF00,
	'yellowgreen': 0x9ACD32
};

const clampTo = (value, min, max) => Math.max(min, Math.min(max, value));
const euclideanModulo = (n, m) => ((n % m) + m) % m;
function hue2rgb(p, q, t) {
  if (t < 0) t += 1;
  if (t > 1) t -= 1;
  if (t < 1 / 6) return p + (q - p) * 6 * t;
  if (t < 1 / 2) return q;
  if (t < 2 / 3) return p + (q - p) * 6 * (2 / 3 - t);
  return p;
}
const _hslA = { h: 0, s: 0, l: 0 };
const _hslB = { h: 0, s: 0, l: 0 };

export class Color {
  constructor(r, g, b) {
    this.isColor = true;
    this.r = 1; this.g = 1; this.b = 1;
    if (g === undefined && b === undefined) { this.set(r); return; }
    this.setRGB(r, g, b);
  }
  get hex() { return this.getHex(); }
  set(value) {
    if (value && value.isColor) this.copy(value);
    else if (typeof value === 'number') this.setHex(value);
    else if (typeof value === 'string') this.setStyle(value);
    return this;
  }
  setScalar(scalar) { this.r = scalar; this.g = scalar; this.b = scalar; return this; }
  setHex(hex) {
    hex = Math.floor(hex);
    this.r = ((hex >> 16) & 255) / 255;
    this.g = ((hex >> 8) & 255) / 255;
    this.b = (hex & 255) / 255;
    return this;
  }
  setRGB(r, g, b) { this.r = r; this.g = g; this.b = b; return this; }
  setHSL(h, s, l) {
    h = euclideanModulo(h, 1);
    s = clampTo(s, 0, 1);
    l = clampTo(l, 0, 1);
    if (s === 0) this.r = this.g = this.b = l;
    else {
      const p = l <= 0.5 ? l * (1 + s) : l + s - l * s;
      const q = 2 * l - p;
      this.r = hue2rgb(q, p, h + 1 / 3);
      this.g = hue2rgb(q, p, h);
      this.b = hue2rgb(q, p, h - 1 / 3);
    }
    return this;
  }
  setStyle(style) {
    let m;
    if ((m = /^((?:rgb|hsl)a?)\(([^\)]*)\)/.exec(style))) {
      let color;
      const name = m[1];
      const components = m[2];
      switch (name) {
        case 'rgb':
        case 'rgba':
          if ((color = /^\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*(?:,\s*(\d*\.?\d+)\s*)?$/.exec(components))) {
            this.r = Math.min(255, parseInt(color[1], 10)) / 255;
            this.g = Math.min(255, parseInt(color[2], 10)) / 255;
            this.b = Math.min(255, parseInt(color[3], 10)) / 255;
            return this;
          }
          if ((color = /^\s*(\d+)\%\s*,\s*(\d+)\%\s*,\s*(\d+)\%\s*(?:,\s*(\d*\.?\d+)\s*)?$/.exec(components))) {
            this.r = Math.min(100, parseInt(color[1], 10)) / 100;
            this.g = Math.min(100, parseInt(color[2], 10)) / 100;
            this.b = Math.min(100, parseInt(color[3], 10)) / 100;
            return this;
          }
          break;
        case 'hsl':
        case 'hsla':
          if ((color = /^\s*(\d*\.?\d+)\s*,\s*(\d+)\%\s*,\s*(\d+)\%\s*(?:,\s*(\d*\.?\d+)\s*)?$/.exec(components))) {
            const h = parseFloat(color[1]) / 360;
            const s = parseInt(color[2], 10) / 100;
            const l = parseInt(color[3], 10) / 100;
            return this.setHSL(h, s, l);
          }
          break;
        default:
      }
    } else if ((m = /^\#([A-Fa-f\d]+)$/.exec(style))) {
      const hex = m[1];
      const size = hex.length;
      if (size === 3) {
        this.r = parseInt(hex.charAt(0) + hex.charAt(0), 16) / 255;
        this.g = parseInt(hex.charAt(1) + hex.charAt(1), 16) / 255;
        this.b = parseInt(hex.charAt(2) + hex.charAt(2), 16) / 255;
        return this;
      }
      if (size === 6) {
        this.r = parseInt(hex.charAt(0) + hex.charAt(1), 16) / 255;
        this.g = parseInt(hex.charAt(2) + hex.charAt(3), 16) / 255;
        this.b = parseInt(hex.charAt(4) + hex.charAt(5), 16) / 255;
        return this;
      }
    }
    if (style && style.length > 0) return this.setColorName(style);
    return this;
  }
  setColorName(style) {
    const hex = _colorKeywords[style.toLowerCase()];
    if (hex !== undefined) this.setHex(hex);
    return this;
  }
  clone() { return new this.constructor(this.r, this.g, this.b); }
  copy(color) { this.r = color.r; this.g = color.g; this.b = color.b; return this; }
  getHex() { return ((this.r * 255) << 16) ^ ((this.g * 255) << 8) ^ ((this.b * 255) << 0); }
  getHexString() { return ('000000' + this.getHex().toString(16)).slice(-6); }
  getHSL(target) {
    const r = this.r, g = this.g, b = this.b;
    const max = Math.max(r, g, b);
    const min = Math.min(r, g, b);
    let hue, saturation;
    const lightness = (min + max) / 2.0;
    if (min === max) { hue = 0; saturation = 0; }
    else {
      const delta = max - min;
      saturation = lightness <= 0.5 ? delta / (max + min) : delta / (2 - max - min);
      switch (max) {
        case r: hue = (g - b) / delta + (g < b ? 6 : 0); break;
        case g: hue = (b - r) / delta + 2; break;
        case b: hue = (r - g) / delta + 4; break;
        default:
      }
      hue /= 6;
    }
    target.h = hue; target.s = saturation; target.l = lightness;
    return target;
  }
  offsetHSL(h, s, l) {
    this.getHSL(_hslA);
    _hslA.h += h; _hslA.s += s; _hslA.l += l;
    this.setHSL(_hslA.h, _hslA.s, _hslA.l);
    return this;
  }
  add(color) { this.r += color.r; this.g += color.g; this.b += color.b; return this; }
  addScalar(s) { this.r += s; this.g += s; this.b += s; return this; }
  sub(color) { this.r = Math.max(0, this.r - color.r); this.g = Math.max(0, this.g - color.g); this.b = Math.max(0, this.b - color.b); return this; }
  multiply(color) { this.r *= color.r; this.g *= color.g; this.b *= color.b; return this; }
  multiplyScalar(s) { this.r *= s; this.g *= s; this.b *= s; return this; }
  lerp(color, alpha) {
    this.r += (color.r - this.r) * alpha;
    this.g += (color.g - this.g) * alpha;
    this.b += (color.b - this.b) * alpha;
    return this;
  }
  lerpColors(color1, color2, alpha) {
    this.r = color1.r + (color2.r - color1.r) * alpha;
    this.g = color1.g + (color2.g - color1.g) * alpha;
    this.b = color1.b + (color2.b - color1.b) * alpha;
    return this;
  }
  equals(c) { return c.r === this.r && c.g === this.g && c.b === this.b; }
  toArray(array = [], offset = 0) { array[offset] = this.r; array[offset + 1] = this.g; array[offset + 2] = this.b; return array; }
}

// ---- Quaternion, Euler, Matrix4 (r128) ----------------------------------------------------------------------------------------

export class Quaternion {
  constructor(x = 0, y = 0, z = 0, w = 1) { this._x = x; this._y = y; this._z = z; this._w = w; this._onChange = null; }
  get x() { return this._x; } set x(v) { this._x = v; this._onChange?.(); }
  get y() { return this._y; } set y(v) { this._y = v; this._onChange?.(); }
  get z() { return this._z; } set z(v) { this._z = v; this._onChange?.(); }
  get w() { return this._w; } set w(v) { this._w = v; this._onChange?.(); }
  set(x, y, z, w) { this._x = x; this._y = y; this._z = z; this._w = w; this._onChange?.(); return this; }
  setFromEuler(euler) {
    const { x, y, z } = euler;
    const c1 = Math.cos(x / 2), c2 = Math.cos(y / 2), c3 = Math.cos(z / 2), s1 = Math.sin(x / 2), s2 = Math.sin(y / 2), s3 = Math.sin(z / 2);
    // order 'XYZ' (Euler's default, the only one the builders use)
    this._x = s1 * c2 * c3 + c1 * s2 * s3;
    this._y = c1 * s2 * c3 - s1 * c2 * s3;
    this._z = c1 * c2 * s3 + s1 * s2 * c3;
    this._w = c1 * c2 * c3 - s1 * s2 * s3;
    this._onChange?.();
    return this;
  }
  setFromAxisAngle(axis, angle) {
    const half = angle / 2, s = Math.sin(half);
    this._x = axis.x * s; this._y = axis.y * s; this._z = axis.z * s; this._w = Math.cos(half);
    this._onChange?.();
    return this;
  }
  setFromUnitVectors(vFrom, vTo) {
    const EPS = 0.000001;
    let r = vFrom.dot(vTo) + 1;
    if (r < EPS) {
      r = 0;
      if (Math.abs(vFrom.x) > Math.abs(vFrom.z)) { this._x = -vFrom.y; this._y = vFrom.x; this._z = 0; this._w = r; }
      else { this._x = 0; this._y = -vFrom.z; this._z = vFrom.y; this._w = r; }
    } else {
      this._x = vFrom.y * vTo.z - vFrom.z * vTo.y;
      this._y = vFrom.z * vTo.x - vFrom.x * vTo.z;
      this._z = vFrom.x * vTo.y - vFrom.y * vTo.x;
      this._w = r;
    }
    return this.normalize();
  }
  normalize() {
    let l = Math.sqrt(this._x * this._x + this._y * this._y + this._z * this._z + this._w * this._w);
    if (l === 0) { this._x = 0; this._y = 0; this._z = 0; this._w = 1; } else { l = 1 / l; this._x *= l; this._y *= l; this._z *= l; this._w *= l; }
    this._onChange?.();
    return this;
  }
  copy(q) { this._x = q._x; this._y = q._y; this._z = q._z; this._w = q._w; this._onChange?.(); return this; }
  /** r128 multiplyQuaternions(this, q). */
  multiply(q) {
    const qax = this._x, qay = this._y, qaz = this._z, qaw = this._w, qbx = q._x, qby = q._y, qbz = q._z, qbw = q._w;
    this._x = qax * qbw + qaw * qbx + qay * qbz - qaz * qby;
    this._y = qay * qbw + qaw * qby + qaz * qbx - qax * qbz;
    this._z = qaz * qbw + qaw * qbz + qax * qby - qay * qbx;
    this._w = qaw * qbw - qax * qbx - qay * qby - qaz * qbz;
    this._onChange?.();
    return this;
  }
  setFromRotationMatrix(m) {
    const te = m.elements, m11 = te[0], m12 = te[4], m13 = te[8], m21 = te[1], m22 = te[5], m23 = te[9], m31 = te[2], m32 = te[6], m33 = te[10];
    const trace = m11 + m22 + m33;
    if (trace > 0) {
      const s = 0.5 / Math.sqrt(trace + 1.0);
      this._w = 0.25 / s; this._x = (m32 - m23) * s; this._y = (m13 - m31) * s; this._z = (m21 - m12) * s;
    } else if (m11 > m22 && m11 > m33) {
      const s = 2.0 * Math.sqrt(1.0 + m11 - m22 - m33);
      this._w = (m32 - m23) / s; this._x = 0.25 * s; this._y = (m12 + m21) / s; this._z = (m13 + m31) / s;
    } else if (m22 > m33) {
      const s = 2.0 * Math.sqrt(1.0 + m22 - m11 - m33);
      this._w = (m13 - m31) / s; this._x = (m12 + m21) / s; this._y = 0.25 * s; this._z = (m23 + m32) / s;
    } else {
      const s = 2.0 * Math.sqrt(1.0 + m33 - m11 - m22);
      this._w = (m21 - m12) / s; this._x = (m13 + m31) / s; this._y = (m23 + m32) / s; this._z = 0.25 * s;
    }
    this._onChange?.();
    return this;
  }
}

export class Euler {
  constructor(x = 0, y = 0, z = 0) { this._x = x; this._y = y; this._z = z; this._onChange = null; }
  get x() { return this._x; } set x(v) { this._x = v; this._onChange?.(); }
  get y() { return this._y; } set y(v) { this._y = v; this._onChange?.(); }
  get z() { return this._z; } set z(v) { this._z = v; this._onChange?.(); }
  set(x, y, z) { this._x = x; this._y = y; this._z = z; this._onChange?.(); return this; }
}

export class Matrix4 {
  constructor() { this.elements = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]; }
  set(n11, n12, n13, n14, n21, n22, n23, n24, n31, n32, n33, n34, n41, n42, n43, n44) {
    const te = this.elements;
    te[0] = n11; te[4] = n12; te[8] = n13; te[12] = n14;
    te[1] = n21; te[5] = n22; te[9] = n23; te[13] = n24;
    te[2] = n31; te[6] = n32; te[10] = n33; te[14] = n34;
    te[3] = n41; te[7] = n42; te[11] = n43; te[15] = n44;
    return this;
  }
  identity() { return this.set(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1); }
  copy(m) { for (let i = 0; i < 16; i += 1) this.elements[i] = m.elements[i]; return this; }
  clone() { return new Matrix4().copy(this); }
  fromArray(array, offset = 0) { for (let i = 0; i < 16; i += 1) this.elements[i] = array[i + offset]; return this; }
  makeTranslation(x, y, z) { return this.set(1, 0, 0, x, 0, 1, 0, y, 0, 0, 1, z, 0, 0, 0, 1); }
  makeRotationX(t) { const c = Math.cos(t), s = Math.sin(t); return this.set(1, 0, 0, 0, 0, c, -s, 0, 0, s, c, 0, 0, 0, 0, 1); }
  makeRotationY(t) { const c = Math.cos(t), s = Math.sin(t); return this.set(c, 0, s, 0, 0, 1, 0, 0, -s, 0, c, 0, 0, 0, 0, 1); }
  makeRotationZ(t) { const c = Math.cos(t), s = Math.sin(t); return this.set(c, -s, 0, 0, s, c, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1); }
  makeRotationAxis(axis, angle) {
    const c = Math.cos(angle), s = Math.sin(angle), t = 1 - c, x = axis.x, y = axis.y, z = axis.z, tx = t * x, ty = t * y;
    return this.set(tx * x + c, tx * y - s * z, tx * z + s * y, 0, tx * y + s * z, ty * y + c, ty * z - s * x, 0, tx * z - s * y, ty * z + s * x, t * z * z + c, 0, 0, 0, 0, 1);
  }
  makeScale(x, y, z) { return this.set(x, 0, 0, 0, 0, y, 0, 0, 0, 0, z, 0, 0, 0, 0, 1); }
  makeBasis(xAxis, yAxis, zAxis) { return this.set(xAxis.x, yAxis.x, zAxis.x, 0, xAxis.y, yAxis.y, zAxis.y, 0, xAxis.z, yAxis.z, zAxis.z, 0, 0, 0, 0, 1); }
  setPosition(x, y, z) {
    if (x.isVector3) { this.elements[12] = x.x; this.elements[13] = x.y; this.elements[14] = x.z; } else { this.elements[12] = x; this.elements[13] = y; this.elements[14] = z; }
    return this;
  }
  multiplyMatrices(a, b) {
    const ae = a.elements, be = b.elements, te = this.elements;
    const a11 = ae[0], a12 = ae[4], a13 = ae[8], a14 = ae[12], a21 = ae[1], a22 = ae[5], a23 = ae[9], a24 = ae[13];
    const a31 = ae[2], a32 = ae[6], a33 = ae[10], a34 = ae[14], a41 = ae[3], a42 = ae[7], a43 = ae[11], a44 = ae[15];
    const b11 = be[0], b12 = be[4], b13 = be[8], b14 = be[12], b21 = be[1], b22 = be[5], b23 = be[9], b24 = be[13];
    const b31 = be[2], b32 = be[6], b33 = be[10], b34 = be[14], b41 = be[3], b42 = be[7], b43 = be[11], b44 = be[15];
    te[0] = a11 * b11 + a12 * b21 + a13 * b31 + a14 * b41; te[4] = a11 * b12 + a12 * b22 + a13 * b32 + a14 * b42;
    te[8] = a11 * b13 + a12 * b23 + a13 * b33 + a14 * b43; te[12] = a11 * b14 + a12 * b24 + a13 * b34 + a14 * b44;
    te[1] = a21 * b11 + a22 * b21 + a23 * b31 + a24 * b41; te[5] = a21 * b12 + a22 * b22 + a23 * b32 + a24 * b42;
    te[9] = a21 * b13 + a22 * b23 + a23 * b33 + a24 * b43; te[13] = a21 * b14 + a22 * b24 + a23 * b34 + a24 * b44;
    te[2] = a31 * b11 + a32 * b21 + a33 * b31 + a34 * b41; te[6] = a31 * b12 + a32 * b22 + a33 * b32 + a34 * b42;
    te[10] = a31 * b13 + a32 * b23 + a33 * b33 + a34 * b43; te[14] = a31 * b14 + a32 * b24 + a33 * b34 + a34 * b44;
    te[3] = a41 * b11 + a42 * b21 + a43 * b31 + a44 * b41; te[7] = a41 * b12 + a42 * b22 + a43 * b32 + a44 * b42;
    te[11] = a41 * b13 + a42 * b23 + a43 * b33 + a44 * b43; te[15] = a41 * b14 + a42 * b24 + a43 * b34 + a44 * b44;
    return this;
  }
  multiply(m) { return this.multiplyMatrices(this, m); }
  applyMatrix4(m) { return this.multiplyMatrices(m, this); }
  compose(position, q, scale) {
    const te = this.elements;
    const x = q._x, y = q._y, z = q._z, w = q._w, x2 = x + x, y2 = y + y, z2 = z + z;
    const xx = x * x2, xy = x * y2, xz = x * z2, yy = y * y2, yz = y * z2, zz = z * z2, wx = w * x2, wy = w * y2, wz = w * z2;
    const sx = scale.x, sy = scale.y, sz = scale.z;
    te[0] = (1 - (yy + zz)) * sx; te[1] = (xy + wz) * sx; te[2] = (xz - wy) * sx; te[3] = 0;
    te[4] = (xy - wz) * sy; te[5] = (1 - (xx + zz)) * sy; te[6] = (yz + wx) * sy; te[7] = 0;
    te[8] = (xz + wy) * sz; te[9] = (yz - wx) * sz; te[10] = (1 - (xx + yy)) * sz; te[11] = 0;
    te[12] = position.x; te[13] = position.y; te[14] = position.z; te[15] = 1;
    return this;
  }
  /** r128 Matrix4.invert (the cofactor inverse). */
  invert() {
    const te = this.elements;
    const n11 = te[0], n21 = te[1], n31 = te[2], n41 = te[3], n12 = te[4], n22 = te[5], n32 = te[6], n42 = te[7];
    const n13 = te[8], n23 = te[9], n33 = te[10], n43 = te[11], n14 = te[12], n24 = te[13], n34 = te[14], n44 = te[15];
    const t11 = n23 * n34 * n42 - n24 * n33 * n42 + n24 * n32 * n43 - n22 * n34 * n43 - n23 * n32 * n44 + n22 * n33 * n44;
    const t12 = n14 * n33 * n42 - n13 * n34 * n42 - n14 * n32 * n43 + n12 * n34 * n43 + n13 * n32 * n44 - n12 * n33 * n44;
    const t13 = n13 * n24 * n42 - n14 * n23 * n42 + n14 * n22 * n43 - n12 * n24 * n43 - n13 * n22 * n44 + n12 * n23 * n44;
    const t14 = n14 * n23 * n32 - n13 * n24 * n32 - n14 * n22 * n33 + n12 * n24 * n33 + n13 * n22 * n34 - n12 * n23 * n34;
    const det = n11 * t11 + n21 * t12 + n31 * t13 + n41 * t14;
    if (det === 0) return this.set(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    const d = 1 / det;
    te[0] = t11 * d;
    te[1] = (n24 * n33 * n41 - n23 * n34 * n41 - n24 * n31 * n43 + n21 * n34 * n43 + n23 * n31 * n44 - n21 * n33 * n44) * d;
    te[2] = (n22 * n34 * n41 - n24 * n32 * n41 + n24 * n31 * n42 - n21 * n34 * n42 - n22 * n31 * n44 + n21 * n32 * n44) * d;
    te[3] = (n23 * n32 * n41 - n22 * n33 * n41 - n23 * n31 * n42 + n21 * n33 * n42 + n22 * n31 * n43 - n21 * n32 * n43) * d;
    te[4] = t12 * d;
    te[5] = (n13 * n34 * n41 - n14 * n33 * n41 + n14 * n31 * n43 - n11 * n34 * n43 - n13 * n31 * n44 + n11 * n33 * n44) * d;
    te[6] = (n14 * n32 * n41 - n12 * n34 * n41 - n14 * n31 * n42 + n11 * n34 * n42 + n12 * n31 * n44 - n11 * n32 * n44) * d;
    te[7] = (n12 * n33 * n41 - n13 * n32 * n41 + n13 * n31 * n42 - n11 * n33 * n42 - n12 * n31 * n43 + n11 * n32 * n43) * d;
    te[8] = t13 * d;
    te[9] = (n14 * n23 * n41 - n13 * n24 * n41 - n14 * n21 * n43 + n11 * n24 * n43 + n13 * n21 * n44 - n11 * n23 * n44) * d;
    te[10] = (n12 * n24 * n41 - n14 * n22 * n41 + n14 * n21 * n42 - n11 * n24 * n42 - n12 * n21 * n44 + n11 * n22 * n44) * d;
    te[11] = (n13 * n22 * n41 - n12 * n23 * n41 - n13 * n21 * n42 + n11 * n23 * n42 + n12 * n21 * n43 - n11 * n22 * n43) * d;
    te[12] = t14 * d;
    te[13] = (n13 * n24 * n31 - n14 * n23 * n31 + n14 * n21 * n33 - n11 * n24 * n33 - n13 * n21 * n34 + n11 * n23 * n34) * d;
    te[14] = (n14 * n22 * n31 - n12 * n24 * n31 - n14 * n21 * n32 + n11 * n24 * n32 + n12 * n21 * n34 - n11 * n22 * n34) * d;
    te[15] = (n12 * n23 * n31 - n13 * n22 * n31 + n13 * n21 * n32 - n11 * n23 * n32 - n12 * n21 * n33 + n11 * n22 * n33) * d;
    return this;
  }
  determinant() {
    const te = this.elements;
    const n11 = te[0], n12 = te[4], n13 = te[8], n14 = te[12], n21 = te[1], n22 = te[5], n23 = te[9], n24 = te[13];
    const n31 = te[2], n32 = te[6], n33 = te[10], n34 = te[14], n41 = te[3], n42 = te[7], n43 = te[11], n44 = te[15];
    return n41 * (+n14 * n23 * n32 - n13 * n24 * n32 - n14 * n22 * n33 + n12 * n24 * n33 + n13 * n22 * n34 - n12 * n23 * n34)
      + n42 * (+n11 * n23 * n34 - n11 * n24 * n33 + n14 * n21 * n33 - n13 * n21 * n34 + n13 * n24 * n31 - n14 * n23 * n31)
      + n43 * (+n11 * n24 * n32 - n11 * n22 * n34 - n14 * n21 * n32 + n12 * n21 * n34 + n14 * n22 * n31 - n12 * n24 * n31)
      + n44 * (-n13 * n22 * n31 - n11 * n23 * n32 + n11 * n22 * n33 + n13 * n21 * n32 - n12 * n21 * n33 + n12 * n23 * n31);
  }
}

/** Matrix3.getNormalMatrix(Matrix4): the inverse transpose of the upper 3x3, as a flat array [m00 m01 m02 m10 ...] (row major here). */
function normalMatrixOf(m4) {
  const e = m4.elements;
  const a = e[0], b = e[4], c = e[8], d = e[1], f = e[5], g = e[9], h = e[2], i = e[6], j = e[10];
  const det = a * (f * j - g * i) - b * (d * j - g * h) + c * (d * i - f * h);
  if (det === 0) return [1, 0, 0, 0, 1, 0, 0, 0, 1];
  const inv = 1 / det;
  // inverse (row major), then transposed
  const m = [(f * j - g * i) * inv, (c * i - b * j) * inv, (b * g - c * f) * inv, (g * h - d * j) * inv, (a * j - c * h) * inv, (c * d - a * g) * inv, (d * i - f * h) * inv, (b * h - a * i) * inv, (a * f - b * d) * inv];
  return [m[0], m[3], m[6], m[1], m[4], m[7], m[2], m[5], m[8]];
}

// ---- BufferGeometry -------------------------------------------------------------------------------------------------------------

export class Float32BufferAttribute {
  constructor(array, itemSize) {
    this.array = Float32Array.from(array);
    this.itemSize = itemSize;
    this.count = this.array.length / itemSize;
  }
  getX(i) { return this.array[i * this.itemSize]; }
  getY(i) { return this.array[i * this.itemSize + 1]; }
  getZ(i) { return this.array[i * this.itemSize + 2]; }
  setXYZ(i, x, y, z) { const k = i * this.itemSize; this.array[k] = x; this.array[k + 1] = y; this.array[k + 2] = z; return this; }
  setZ(i, z) { this.array[i * this.itemSize + 2] = z; return this; }
  setXY(i, x, y) { const k = i * this.itemSize; this.array[k] = x; this.array[k + 1] = y; return this; }
}

const indexOf = (array) => ({ array, get count() { return array.length; }, getX: (i) => array[i] });
export class BufferGeometry {
  constructor() { this.attributes = {}; this.index = null; this.groups = []; this.userData = {}; }
  setAttribute(name, attribute) { this.attributes[name] = attribute; return this; }
  getAttribute(name) { return this.attributes[name]; }
  // (r128 BufferAttribute's index as headtuck.js reads it: `index.count`, `index.getX(i)`)
  setIndex(index) { this.index = indexOf(Uint32Array.from(index)); return this; }
  addGroup(start, count, materialIndex = 0) { this.groups.push({ start, count, materialIndex }); }
  setFromPoints(points) {
    const position = [];
    for (const p of points) position.push(p.x, p.y, p.z ?? 0);
    return this.setAttribute('position', new Float32BufferAttribute(position, 3));
  }
  dispose() {}
  applyMatrix4(matrix) {
    const position = this.attributes.position;
    const v = new Vector3();
    for (let i = 0; i < position.count; i += 1) { v.set(position.getX(i), position.getY(i), position.getZ(i)).applyMatrix4(matrix); position.setXYZ(i, v.x, v.y, v.z); }
    const normal = this.attributes.normal;
    if (normal) {
      const n = normalMatrixOf(matrix);
      for (let i = 0; i < normal.count; i += 1) {
        const x = normal.getX(i), y = normal.getY(i), z = normal.getZ(i);
        const nx = n[0] * x + n[1] * y + n[2] * z, ny = n[3] * x + n[4] * y + n[5] * z, nz = n[6] * x + n[7] * y + n[8] * z;
        const l = Math.sqrt(nx * nx + ny * ny + nz * nz) || 1;
        normal.setXYZ(i, nx / l, ny / l, nz / l);
      }
    }
    return this;
  }
  translate(x, y, z) { return this.applyMatrix4(new Matrix4().makeTranslation(x, y, z)); }
  rotateX(a) { return this.applyMatrix4(new Matrix4().makeRotationX(a)); }
  rotateY(a) { return this.applyMatrix4(new Matrix4().makeRotationY(a)); }
  rotateZ(a) { return this.applyMatrix4(new Matrix4().makeRotationZ(a)); }
  scale(x, y, z) { return this.applyMatrix4(new Matrix4().makeScale(x, y, z)); }
  /** r128 BufferGeometry.computeVertexNormals: each face's cross product (unnormalised: area weighted) added to its corners, then normalised. */
  computeVertexNormals() {
    const position = this.attributes.position;
    const normals = new Float32Array(position.count * 3);
    const pA = new Vector3(), pB = new Vector3(), pC = new Vector3(), cb = new Vector3(), ab = new Vector3();
    const add = (a, b, c) => {
      pA.set(position.getX(a), position.getY(a), position.getZ(a));
      pB.set(position.getX(b), position.getY(b), position.getZ(b));
      pC.set(position.getX(c), position.getY(c), position.getZ(c));
      cb.subVectors(pC, pB);
      ab.subVectors(pA, pB);
      cb.cross(ab);
      for (const k of [a, b, c]) { normals[k * 3] += cb.x; normals[k * 3 + 1] += cb.y; normals[k * 3 + 2] += cb.z; }
    };
    if (this.index) for (let i = 0; i < this.index.array.length; i += 3) add(this.index.array[i], this.index.array[i + 1], this.index.array[i + 2]);
    else for (let i = 0; i < position.count; i += 3) add(i, i + 1, i + 2);
    for (let i = 0; i < normals.length; i += 3) {
      const x = normals[i], y = normals[i + 1], z = normals[i + 2];
      const l = 1 / (Math.sqrt(x * x + y * y + z * z) || 1);
      normals[i] = x * l; normals[i + 1] = y * l; normals[i + 2] = z * l;
    }
    this.attributes.normal = new Float32BufferAttribute(normals, 3);
  }
  toNonIndexed() {
    if (!this.index) return this;
    const out = new BufferGeometry();
    for (const [name, attribute] of Object.entries(this.attributes)) {
      const size = attribute.itemSize;
      const array = [];
      for (const at of this.index.array) for (let k = 0; k < size; k += 1) array.push(attribute.array[at * size + k]);
      out.setAttribute(name, new Float32BufferAttribute(array, size));
    }
    for (const g of this.groups) out.addGroup(g.start, g.count, g.materialIndex);
    return out;
  }
}

function indexed(vertices, normals, uvs, indices) {
  const geometry = new BufferGeometry();
  geometry.setIndex(indices);
  geometry.setAttribute('position', new Float32BufferAttribute(vertices, 3));
  geometry.setAttribute('normal', new Float32BufferAttribute(normals, 3));
  geometry.setAttribute('uv', new Float32BufferAttribute(uvs, 2));
  return geometry;
}

// ---- The geometries (r128) ----------------------------------------------------------------------------------------------------------

export class BoxGeometry extends BufferGeometry {
  constructor(width = 1, height = 1, depth = 1, widthSegments = 1, heightSegments = 1, depthSegments = 1) {
    super();
    const indices = [], vertices = [], normals = [], uvs = [];
    let numberOfVertices = 0, groupStart = 0, plane = 0;
    const groups = [];
    const buildPlane = (u, v, w, udir, vdir, pw, ph, pd, gridX, gridY) => {
      const segmentWidth = pw / gridX, segmentHeight = ph / gridY, widthHalf = pw / 2, heightHalf = ph / 2, depthHalf = pd / 2;
      const gridX1 = gridX + 1, gridY1 = gridY + 1;
      let vertexCounter = 0;
      const vector = { x: 0, y: 0, z: 0 };
      for (let iy = 0; iy < gridY1; iy += 1) {
        const y = iy * segmentHeight - heightHalf;
        for (let ix = 0; ix < gridX1; ix += 1) {
          const x = ix * segmentWidth - widthHalf;
          vector[u] = x * udir; vector[v] = y * vdir; vector[w] = depthHalf;
          vertices.push(vector.x, vector.y, vector.z);
          vector[u] = 0; vector[v] = 0; vector[w] = pd > 0 ? 1 : -1;
          normals.push(vector.x, vector.y, vector.z);
          uvs.push(ix / gridX, 1 - iy / gridY);
          vertexCounter += 1;
        }
      }
      for (let iy = 0; iy < gridY; iy += 1) {
        for (let ix = 0; ix < gridX; ix += 1) {
          const a = numberOfVertices + ix + gridX1 * iy, b = numberOfVertices + ix + gridX1 * (iy + 1);
          const c = numberOfVertices + (ix + 1) + gridX1 * (iy + 1), d = numberOfVertices + (ix + 1) + gridX1 * iy;
          indices.push(a, b, d, b, c, d);
        }
      }
      numberOfVertices += vertexCounter;
      // (r128: a group of the side's triangles, the material index the side's: 0 +x, 1 -x, 2 +y, 3 -y, 4 +z, 5 -z)
      groups.push({ start: groupStart, count: gridX * gridY * 6, materialIndex: plane });
      groupStart += gridX * gridY * 6;
      plane += 1;
    };
    buildPlane('z', 'y', 'x', -1, -1, depth, height, width, depthSegments, heightSegments);
    buildPlane('z', 'y', 'x', 1, -1, depth, height, -width, depthSegments, heightSegments);
    buildPlane('x', 'z', 'y', 1, 1, width, depth, height, widthSegments, depthSegments);
    buildPlane('x', 'z', 'y', 1, -1, width, depth, -height, widthSegments, depthSegments);
    buildPlane('x', 'y', 'z', 1, -1, width, height, depth, widthSegments, heightSegments);
    buildPlane('x', 'y', 'z', -1, -1, width, height, -depth, widthSegments, heightSegments);
    Object.assign(this, indexed(vertices, normals, uvs, indices));
    this.groups = groups;
  }
}

export class CylinderGeometry extends BufferGeometry {
  constructor(radiusTop = 1, radiusBottom = 1, height = 1, radialSegments = 8, heightSegments = 1, openEnded = false, thetaStart = 0, thetaLength = TAU) {
    super();
    radialSegments = Math.floor(radialSegments);
    heightSegments = Math.floor(heightSegments);
    const indices = [], vertices = [], normals = [], uvs = [];
    let index = 0;
    const indexArray = [];
    const halfHeight = height / 2;
    const slope = (radiusBottom - radiusTop) / height;
    for (let y = 0; y <= heightSegments; y += 1) {
      const indexRow = [];
      const v = y / heightSegments;
      const radius = v * (radiusBottom - radiusTop) + radiusTop;
      for (let x = 0; x <= radialSegments; x += 1) {
        const u = x / radialSegments;
        const theta = u * thetaLength + thetaStart;
        const sinTheta = Math.sin(theta), cosTheta = Math.cos(theta);
        vertices.push(radius * sinTheta, -v * height + halfHeight, radius * cosTheta);
        const normal = new Vector3(sinTheta, slope, cosTheta).normalize();
        normals.push(normal.x, normal.y, normal.z);
        uvs.push(u, 1 - v);
        indexRow.push(index);
        index += 1;
      }
      indexArray.push(indexRow);
    }
    for (let x = 0; x < radialSegments; x += 1) {
      for (let y = 0; y < heightSegments; y += 1) {
        const a = indexArray[y][x], b = indexArray[y + 1][x], c = indexArray[y + 1][x + 1], d = indexArray[y][x + 1];
        indices.push(a, b, d, b, c, d);
      }
    }
    const groups = [{ start: 0, count: radialSegments * heightSegments * 6, materialIndex: 0 }];
    let groupStart = radialSegments * heightSegments * 6;
    const cap = (top) => {
      groups.push({ start: groupStart, count: radialSegments * 3, materialIndex: top ? 1 : 2 });
      groupStart += radialSegments * 3;
      const centerIndexStart = index;
      const radius = top ? radiusTop : radiusBottom;
      const sign = top ? 1 : -1;
      for (let x = 1; x <= radialSegments; x += 1) { vertices.push(0, halfHeight * sign, 0); normals.push(0, sign, 0); uvs.push(0.5, 0.5); index += 1; }
      const centerIndexEnd = index;
      for (let x = 0; x <= radialSegments; x += 1) {
        const u = x / radialSegments;
        const theta = u * thetaLength + thetaStart;
        const cosTheta = Math.cos(theta), sinTheta = Math.sin(theta);
        vertices.push(radius * sinTheta, halfHeight * sign, radius * cosTheta);
        normals.push(0, sign, 0);
        uvs.push(cosTheta * 0.5 + 0.5, sinTheta * 0.5 * sign + 0.5);
        index += 1;
      }
      for (let x = 0; x < radialSegments; x += 1) {
        const c = centerIndexStart + x, i = centerIndexEnd + x;
        if (top) indices.push(i, i + 1, c); else indices.push(i + 1, i, c);
      }
    };
    if (!openEnded) {
      if (radiusTop > 0) cap(true);
      if (radiusBottom > 0) cap(false);
    }
    Object.assign(this, indexed(vertices, normals, uvs, indices));
    this.groups = groups;
  }
}

export class ConeGeometry extends CylinderGeometry {
  constructor(radius = 1, height = 1, radialSegments = 8, heightSegments = 1, openEnded = false, thetaStart = 0, thetaLength = TAU) {
    super(0, radius, height, radialSegments, heightSegments, openEnded, thetaStart, thetaLength);
  }
}

export class SphereGeometry extends BufferGeometry {
  constructor(radius = 1, widthSegments = 8, heightSegments = 6, phiStart = 0, phiLength = TAU, thetaStart = 0, thetaLength = Math.PI) {
    super();
    widthSegments = Math.max(3, Math.floor(widthSegments));
    heightSegments = Math.max(2, Math.floor(heightSegments));
    const thetaEnd = Math.min(thetaStart + thetaLength, Math.PI);
    let index = 0;
    const grid = [], indices = [], vertices = [], normals = [], uvs = [];
    for (let iy = 0; iy <= heightSegments; iy += 1) {
      const verticesRow = [];
      const v = iy / heightSegments;
      let uOffset = 0;
      if (iy === 0 && thetaStart === 0) uOffset = 0.5 / widthSegments;
      else if (iy === heightSegments && thetaEnd === Math.PI) uOffset = -0.5 / widthSegments;
      for (let ix = 0; ix <= widthSegments; ix += 1) {
        const u = ix / widthSegments;
        const x = -radius * Math.cos(phiStart + u * phiLength) * Math.sin(thetaStart + v * thetaLength);
        const y = radius * Math.cos(thetaStart + v * thetaLength);
        const z = radius * Math.sin(phiStart + u * phiLength) * Math.sin(thetaStart + v * thetaLength);
        vertices.push(x, y, z);
        const normal = new Vector3(x, y, z).normalize();
        normals.push(normal.x, normal.y, normal.z);
        uvs.push(u + uOffset, 1 - v);
        verticesRow.push(index);
        index += 1;
      }
      grid.push(verticesRow);
    }
    for (let iy = 0; iy < heightSegments; iy += 1) {
      for (let ix = 0; ix < widthSegments; ix += 1) {
        const a = grid[iy][ix + 1], b = grid[iy][ix], c = grid[iy + 1][ix], d = grid[iy + 1][ix + 1];
        if (iy !== 0 || thetaStart > 0) indices.push(a, b, d);
        if (iy !== heightSegments - 1 || thetaEnd < Math.PI) indices.push(b, c, d);
      }
    }
    Object.assign(this, indexed(vertices, normals, uvs, indices));
  }
}

export class TorusGeometry extends BufferGeometry {
  constructor(radius = 1, tube = 0.4, radialSegments = 8, tubularSegments = 6, arc = TAU) {
    super();
    radialSegments = Math.floor(radialSegments);
    tubularSegments = Math.floor(tubularSegments);
    const indices = [], vertices = [], normals = [], uvs = [];
    for (let j = 0; j <= radialSegments; j += 1) {
      for (let i = 0; i <= tubularSegments; i += 1) {
        const u = (i / tubularSegments) * arc, v = (j / radialSegments) * TAU;
        const x = (radius + tube * Math.cos(v)) * Math.cos(u), y = (radius + tube * Math.cos(v)) * Math.sin(u), z = tube * Math.sin(v);
        vertices.push(x, y, z);
        const normal = new Vector3(x - radius * Math.cos(u), y - radius * Math.sin(u), z).normalize();
        normals.push(normal.x, normal.y, normal.z);
        uvs.push(i / tubularSegments, j / radialSegments);
      }
    }
    for (let j = 1; j <= radialSegments; j += 1) {
      for (let i = 1; i <= tubularSegments; i += 1) {
        const a = (tubularSegments + 1) * j + i - 1, b = (tubularSegments + 1) * (j - 1) + i - 1, c = (tubularSegments + 1) * (j - 1) + i, d = (tubularSegments + 1) * j + i;
        indices.push(a, b, d, b, c, d);
      }
    }
    Object.assign(this, indexed(vertices, normals, uvs, indices));
  }
}

export class LatheGeometry extends BufferGeometry {
  constructor(points, segments = 12, phiStart = 0, phiLength = TAU) {
    super();
    segments = Math.floor(segments);
    phiLength = Math.min(Math.max(phiLength, 0), TAU);
    // r128: the vertices, then indices (a, b, d) and (b, c, d), normals by computeVertexNormals, and the seam's pair of normals averaged
    const indices = [], vertices = [], uvs = [];
    const inverseSegments = 1.0 / segments;
    for (let i = 0; i <= segments; i += 1) {
      const phi = phiStart + i * inverseSegments * phiLength;
      const sin = Math.sin(phi), cos = Math.cos(phi);
      for (let j = 0; j <= points.length - 1; j += 1) {
        vertices.push(points[j].x * sin, points[j].y, points[j].x * cos);
        uvs.push(i / segments, j / (points.length - 1));
      }
    }
    for (let i = 0; i < segments; i += 1) {
      for (let j = 0; j < points.length - 1; j += 1) {
        const base = j + i * points.length;
        const a = base, b = base + points.length, c = base + points.length + 1, d = base + 1;
        indices.push(a, b, d);
        indices.push(b, c, d);
      }
    }
    this.setIndex(indices);
    this.setAttribute('position', new Float32BufferAttribute(vertices, 3));
    this.setAttribute('uv', new Float32BufferAttribute(uvs, 2));
    this.computeVertexNormals();
    if (phiLength === TAU) {
      const normals = this.attributes.normal.array;
      const n1 = new Vector3(), n2 = new Vector3(), n = new Vector3();
      const base = segments * points.length * 3;
      for (let i = 0, j = 0; i < points.length; i += 1, j += 3) {
        n1.x = normals[j]; n1.y = normals[j + 1]; n1.z = normals[j + 2];
        n2.x = normals[base + j]; n2.y = normals[base + j + 1]; n2.z = normals[base + j + 2];
        n.addVectors(n1, n2).normalize();
        normals[j] = normals[base + j] = n.x;
        normals[j + 1] = normals[base + j + 1] = n.y;
        normals[j + 2] = normals[base + j + 2] = n.z;
      }
    }
  }
}

export class PlaneGeometry extends BufferGeometry {
  constructor(width = 1, height = 1, widthSegments = 1, heightSegments = 1) {
    super();
    const widthHalf = width / 2, heightHalf = height / 2;
    const gridX = Math.floor(widthSegments), gridY = Math.floor(heightSegments), gridX1 = gridX + 1, gridY1 = gridY + 1;
    const segmentWidth = width / gridX, segmentHeight = height / gridY;
    const indices = [], vertices = [], normals = [], uvs = [];
    for (let iy = 0; iy < gridY1; iy += 1) {
      const y = iy * segmentHeight - heightHalf;
      for (let ix = 0; ix < gridX1; ix += 1) {
        vertices.push(ix * segmentWidth - widthHalf, -y, 0);
        normals.push(0, 0, 1);
        uvs.push(ix / gridX, 1 - iy / gridY);
      }
    }
    for (let iy = 0; iy < gridY; iy += 1) {
      for (let ix = 0; ix < gridX; ix += 1) {
        const a = ix + gridX1 * iy, b = ix + gridX1 * (iy + 1), c = ix + 1 + gridX1 * (iy + 1), d = ix + 1 + gridX1 * iy;
        indices.push(a, b, d, b, c, d);
      }
    }
    Object.assign(this, indexed(vertices, normals, uvs, indices));
  }
}

export class RingGeometry extends BufferGeometry {
  constructor(innerRadius = 0.5, outerRadius = 1, thetaSegments = 8, phiSegments = 1, thetaStart = 0, thetaLength = TAU) {
    super();
    thetaSegments = Math.max(3, thetaSegments);
    phiSegments = Math.max(1, phiSegments);
    const indices = [], vertices = [], normals = [], uvs = [];
    let radius = innerRadius;
    const radiusStep = (outerRadius - innerRadius) / phiSegments;
    for (let j = 0; j <= phiSegments; j += 1) {
      for (let i = 0; i <= thetaSegments; i += 1) {
        const segment = thetaStart + (i / thetaSegments) * thetaLength;
        const x = radius * Math.cos(segment), y = radius * Math.sin(segment);
        vertices.push(x, y, 0);
        normals.push(0, 0, 1);
        uvs.push((x / outerRadius + 1) / 2, (y / outerRadius + 1) / 2);
      }
      radius += radiusStep;
    }
    for (let j = 0; j < phiSegments; j += 1) {
      const thetaSegmentLevel = j * (thetaSegments + 1);
      for (let i = 0; i < thetaSegments; i += 1) {
        const segment = i + thetaSegmentLevel;
        const a = segment, b = segment + thetaSegments + 1, c = segment + thetaSegments + 2, d = segment + 1;
        indices.push(a, b, d, b, c, d);
      }
    }
    Object.assign(this, indexed(vertices, normals, uvs, indices));
  }
}

// ---- Curves (r128 Curve, CatmullRomCurve3, QuadraticBezierCurve3), TubeGeometry -------------------------------------------------------------

class Curve {
  constructor() { this.arcLengthDivisions = 200; this.cacheArcLengths = null; }
  getPointAt(u) { return this.getPoint(this.getUtoTmapping(u)); }
  getTangent(t) {
    const delta = 0.0001;
    let t1 = t - delta, t2 = t + delta;
    if (t1 < 0) t1 = 0;
    if (t2 > 1) t2 = 1;
    return this.getPoint(t2).sub(this.getPoint(t1)).normalize();
  }
  getTangentAt(u) { return this.getTangent(this.getUtoTmapping(u)); }
  getLengths(divisions = this.arcLengthDivisions) {
    if (this.cacheArcLengths && this.cacheArcLengths.length === divisions + 1) return this.cacheArcLengths;
    const cache = [0];
    let last = this.getPoint(0), sum = 0;
    for (let p = 1; p <= divisions; p += 1) {
      const current = this.getPoint(p / divisions);
      sum += current.distanceTo(last);
      cache.push(sum);
      last = current;
    }
    this.cacheArcLengths = cache;
    return cache;
  }
  getUtoTmapping(u) {
    const arcLengths = this.getLengths();
    let i = 0;
    const il = arcLengths.length;
    const targetArcLength = u * arcLengths[il - 1];
    let low = 0, high = il - 1;
    while (low <= high) {
      i = Math.floor(low + (high - low) / 2);
      const comparison = arcLengths[i] - targetArcLength;
      if (comparison < 0) low = i + 1;
      else if (comparison > 0) high = i - 1;
      else { high = i; break; }
    }
    i = high;
    if (arcLengths[i] === targetArcLength) return i / (il - 1);
    const lengthBefore = arcLengths[i], lengthAfter = arcLengths[i + 1];
    const segmentLength = lengthAfter - lengthBefore;
    const segmentFraction = (targetArcLength - lengthBefore) / segmentLength;
    return (i + segmentFraction) / (il - 1);
  }
  computeFrenetFrames(segments, closed) {
    const normal = new Vector3();
    const tangents = [], normals = [], binormals = [];
    const vec = new Vector3(), mat = new Matrix4();
    for (let i = 0; i <= segments; i += 1) tangents[i] = this.getTangentAt(i / segments).normalize();
    normals[0] = new Vector3();
    binormals[0] = new Vector3();
    let min = Number.MAX_VALUE;
    const tx = Math.abs(tangents[0].x), ty = Math.abs(tangents[0].y), tz = Math.abs(tangents[0].z);
    if (tx <= min) { min = tx; normal.set(1, 0, 0); }
    if (ty <= min) { min = ty; normal.set(0, 1, 0); }
    if (tz <= min) normal.set(0, 0, 1);
    vec.crossVectors(tangents[0], normal).normalize();
    normals[0].crossVectors(tangents[0], vec);
    binormals[0].crossVectors(tangents[0], normals[0]);
    for (let i = 1; i <= segments; i += 1) {
      normals[i] = normals[i - 1].clone();
      binormals[i] = binormals[i - 1].clone();
      vec.crossVectors(tangents[i - 1], tangents[i]);
      if (vec.length() > Number.EPSILON) {
        vec.normalize();
        const theta = Math.acos(Math.min(Math.max(tangents[i - 1].dot(tangents[i]), -1), 1));
        normals[i].applyMatrix4(mat.makeRotationAxis(vec, theta));
      }
      binormals[i].crossVectors(tangents[i], normals[i]);
    }
    // a closed curve: twist the normals a little so the first and last are the same
    if (closed === true) {
      let theta = Math.acos(Math.min(Math.max(normals[0].dot(normals[segments]), -1), 1));
      theta /= segments;
      if (tangents[0].dot(vec.crossVectors(normals[0], normals[segments])) > 0) theta = -theta;
      for (let i = 1; i <= segments; i += 1) {
        normals[i].applyMatrix4(mat.makeRotationAxis(tangents[i], theta * i));
        binormals[i].crossVectors(tangents[i], normals[i]);
      }
    }
    return { tangents, normals, binormals };
  }
}

export class CatmullRomCurve3 extends Curve {
  constructor(points = [], closed = false) { super(); this.points = points; this.closed = closed; }
  getPoint(t) {
    const points = this.points, l = points.length;
    const p = (l - (this.closed ? 0 : 1)) * t;
    let intPoint = Math.floor(p), weight = p - intPoint;
    if (this.closed) intPoint += intPoint > 0 ? 0 : (Math.floor(Math.abs(intPoint) / l) + 1) * l;
    else if (weight === 0 && intPoint === l - 1) { intPoint = l - 2; weight = 1; }
    const tmp = new Vector3();
    let p0;
    if (this.closed || intPoint > 0) p0 = points[(intPoint - 1) % l]; else { tmp.subVectors(points[0], points[1]).add(points[0]); p0 = tmp.clone(); }
    const p1 = points[intPoint % l], p2 = points[(intPoint + 1) % l];
    let p3;
    if (this.closed || intPoint + 2 < l) p3 = points[(intPoint + 2) % l]; else { tmp.subVectors(points[l - 1], points[l - 2]).add(points[l - 1]); p3 = tmp.clone(); }
    // centripetal (the default curveType)
    const pow = 0.25;
    let dt0 = Math.pow(p0.distanceToSquared(p1), pow), dt1 = Math.pow(p1.distanceToSquared(p2), pow), dt2 = Math.pow(p2.distanceToSquared(p3), pow);
    if (dt1 < 1e-4) dt1 = 1.0;
    if (dt0 < 1e-4) dt0 = dt1;
    if (dt2 < 1e-4) dt2 = dt1;
    const axis = (x0, x1, x2, x3) => {
      let t1 = (x1 - x0) / dt0 - (x2 - x0) / (dt0 + dt1) + (x2 - x1) / dt1;
      let t2 = (x2 - x1) / dt1 - (x3 - x1) / (dt1 + dt2) + (x3 - x2) / dt2;
      t1 *= dt1; t2 *= dt1;
      // CubicPoly.init(x1, x2, t1, t2), calc(weight)
      const c0 = x1, c1 = t1, c2 = -3 * x1 + 3 * x2 - 2 * t1 - t2, c3 = 2 * x1 - 2 * x2 + t1 + t2;
      const w2 = weight * weight, w3 = w2 * weight;
      return c0 + c1 * weight + c2 * w2 + c3 * w3;
    };
    return new Vector3(axis(p0.x, p1.x, p2.x, p3.x), axis(p0.y, p1.y, p2.y, p3.y), axis(p0.z, p1.z, p2.z, p3.z));
  }
}

export class QuadraticBezierCurve3 extends Curve {
  constructor(v0, v1, v2) { super(); this.v0 = v0; this.v1 = v1; this.v2 = v2; }
  getPoint(t) {
    const q = (p0, p1, p2) => { const k = 1 - t; return k * k * p0 + 2 * (1 - t) * t * p1 + t * t * p2; };
    return new Vector3(q(this.v0.x, this.v1.x, this.v2.x), q(this.v0.y, this.v1.y, this.v2.y), q(this.v0.z, this.v1.z, this.v2.z));
  }
}

export class TubeGeometry extends BufferGeometry {
  constructor(path, tubularSegments = 64, radius = 1, radialSegments = 8, closed = false) {
    super();
    const frames = path.computeFrenetFrames(tubularSegments, closed);
    const vertices = [], normals = [], uvs = [], indices = [];
    const generateSegment = (i) => {
      const P = path.getPointAt(i / tubularSegments);
      const N = frames.normals[i], B = frames.binormals[i];
      for (let j = 0; j <= radialSegments; j += 1) {
        const v = (j / radialSegments) * TAU, sin = Math.sin(v), cos = -Math.cos(v);
        const normal = new Vector3(cos * N.x + sin * B.x, cos * N.y + sin * B.y, cos * N.z + sin * B.z).normalize();
        normals.push(normal.x, normal.y, normal.z);
        vertices.push(P.x + radius * normal.x, P.y + radius * normal.y, P.z + radius * normal.z);
      }
    };
    for (let i = 0; i < tubularSegments; i += 1) generateSegment(i);
    generateSegment(closed === false ? tubularSegments : 0);
    for (let i = 0; i <= tubularSegments; i += 1) for (let j = 0; j <= radialSegments; j += 1) uvs.push(i / tubularSegments, j / radialSegments);
    for (let j = 1; j <= tubularSegments; j += 1) {
      for (let i = 1; i <= radialSegments; i += 1) {
        const a = (radialSegments + 1) * (j - 1) + (i - 1), b = (radialSegments + 1) * j + (i - 1), c = (radialSegments + 1) * j + i, d = (radialSegments + 1) * (j - 1) + i;
        indices.push(a, b, d, b, c, d);
      }
    }
    Object.assign(this, indexed(vertices, normals, uvs, indices));
  }
}

// ---- Shapes: Shape, ShapeUtils, earcut 2.2 (as r128 embeds it), ExtrudeGeometry, ShapeGeometry -----------------------------------------------

export class Shape {
  constructor(points) {
    this.points = [];
    this.closed = false;
    if (points) { points.forEach((p, i) => (i === 0 ? this.moveTo(p.x, p.y) : this.lineTo(p.x, p.y))); }
  }
  moveTo(x, y) { this.points = [new Vector2(x, y)]; return this; }
  lineTo(x, y) { this.points.push(new Vector2(x, y)); return this; }
  /** Path.absarc: an EllipseCurve of one radius, joined to where the path is by a line; its points are made at extraction (curveSegments x 2 of them). */
  absarc(x, y, radius, startAngle, endAngle, clockwise) { this.points.push({ arc: { x, y, radius, startAngle, endAngle, clockwise } }); return this; }
  closePath() {
    // CurvePath.closePath: a line back to the start if the end is not there (extractPoints keeps that last point; removeDupEndPts drops it)
    const first = this.points[0], last = this.points[this.points.length - 1];
    if (first.arc || last.arc) throw new Error('threelite: closePath after an arc is not written out');
    if (!first.equals(last)) this.points.push(first.clone());
    return this;
  }
  /** CurvePath.getPoints(divisions) on lines and arcs: the vertices in order, a vertex equal to the one before it dropped. */
  extractPoints(divisions = 12) {
    const points = [];
    let last = null;
    const push = (p) => { if (last && last.equals(p)) return; points.push(p); last = p; };
    for (const item of this.points) {
      if (!item.arc) { push(item.clone()); continue; }
      // EllipseCurve.getPoint(t), rotation 0, over divisions * 2 steps (CurvePath.getPoints)
      const { x, y, radius, startAngle, endAngle, clockwise } = item.arc;
      const twoPi = Math.PI * 2;
      let deltaAngle = endAngle - startAngle;
      const samePoints = Math.abs(deltaAngle) < Number.EPSILON;
      while (deltaAngle < 0) deltaAngle += twoPi;
      while (deltaAngle > twoPi) deltaAngle -= twoPi;
      if (deltaAngle < Number.EPSILON) deltaAngle = samePoints ? 0 : twoPi;
      if (clockwise === true && !samePoints) deltaAngle = deltaAngle === twoPi ? -twoPi : deltaAngle - twoPi;
      const steps = divisions * 2;
      for (let d = 0; d <= steps; d += 1) {
        const angle = startAngle + (d / steps) * deltaAngle;
        push(new Vector2(x + radius * Math.cos(angle), y + radius * Math.sin(angle)));
      }
    }
    return { shape: points, holes: [] };
  }
}

const ShapeUtils = {
  area(contour) {
    const n = contour.length;
    let a = 0;
    for (let p = n - 1, q = 0; q < n; p = q, q += 1) a += contour[p].x * contour[q].y - contour[q].x * contour[p].y;
    return a * 0.5;
  },
  isClockWise(pts) { return ShapeUtils.area(pts) < 0; },
  triangulateShape(contour, holes) {
    if (holes.length) throw new Error('threelite: holes in a shape are not supported');
    const removeDupEndPts = (points) => { const l = points.length; if (l > 2 && points[l - 1].equals(points[0])) points.pop(); };
    removeDupEndPts(contour);
    const data = [];
    for (const p of contour) data.push(p.x, p.y);
    const triangles = earcut(data, null, 2);
    const faces = [];
    for (let i = 0; i < triangles.length; i += 3) faces.push(triangles.slice(i, i + 3));
    return faces;
  },
};

function earcut(data, holeIndices, dim) {
  if (data.length > 80 * dim) throw new Error('threelite: earcut here has no z-order hash (a shape of more than 80 points)');
  const outerNode = linkedList(data, 0, data.length, dim, true);
  const triangles = [];
  if (!outerNode || outerNode.next === outerNode.prev) return triangles;
  earcutLinked(outerNode, triangles, dim);
  return triangles;
}

function linkedList(data, start, end, dim, clockwise) {
  let last;
  const signed = (() => { let sum = 0; for (let i = start, j = end - dim; i < end; i += dim) { sum += (data[j] - data[i]) * (data[i + 1] + data[j + 1]); j = i; } return sum; })();
  if (clockwise === signed > 0) for (let i = start; i < end; i += dim) last = insertNode(i, data[i], data[i + 1], last);
  else for (let i = end - dim; i >= start; i -= dim) last = insertNode(i, data[i], data[i + 1], last);
  if (last && equals(last, last.next)) { removeNode(last); last = last.next; }
  return last;
}

function filterPoints(start, end) {
  if (!start) return start;
  if (!end) end = start;
  let p = start, again;
  do {
    again = false;
    if (!p.steiner && (equals(p, p.next) || area(p.prev, p, p.next) === 0)) {
      removeNode(p);
      p = end = p.prev;
      if (p === p.next) break;
      again = true;
    } else p = p.next;
  } while (again || p !== end);
  return end;
}

function earcutLinked(ear, triangles, dim, pass) {
  if (!ear) return;
  let stop = ear, prev, next;
  while (ear.prev !== ear.next) {
    prev = ear.prev;
    next = ear.next;
    if (isEar(ear)) {
      triangles.push(prev.i / dim, ear.i / dim, next.i / dim);
      removeNode(ear);
      ear = next.next;
      stop = next.next;
      continue;
    }
    ear = next;
    if (ear === stop) {
      if (!pass) earcutLinked(filterPoints(ear), triangles, dim, 1);
      else if (pass === 1) { ear = cureLocalIntersections(filterPoints(ear), triangles, dim); earcutLinked(ear, triangles, dim, 2); }
      else if (pass === 2) splitEarcut(ear, triangles, dim);
      break;
    }
  }
}

function isEar(ear) {
  const a = ear.prev, b = ear, c = ear.next;
  if (area(a, b, c) >= 0) return false;
  let p = ear.next.next;
  while (p !== ear.prev) {
    if (pointInTriangle(a.x, a.y, b.x, b.y, c.x, c.y, p.x, p.y) && area(p.prev, p, p.next) >= 0) return false;
    p = p.next;
  }
  return true;
}

function cureLocalIntersections(start, triangles, dim) {
  let p = start;
  do {
    const a = p.prev, b = p.next.next;
    if (!equals(a, b) && intersects(a, p, p.next, b) && locallyInside(a, b) && locallyInside(b, a)) {
      triangles.push(a.i / dim, p.i / dim, b.i / dim);
      removeNode(p);
      removeNode(p.next);
      p = start = b;
    }
    p = p.next;
  } while (p !== start);
  return filterPoints(p);
}

function splitEarcut(start, triangles, dim) {
  let a = start;
  do {
    let b = a.next.next;
    while (b !== a.prev) {
      if (a.i !== b.i && isValidDiagonal(a, b)) {
        let c = splitPolygon(a, b);
        a = filterPoints(a, a.next);
        c = filterPoints(c, c.next);
        earcutLinked(a, triangles, dim);
        earcutLinked(c, triangles, dim);
        return;
      }
      b = b.next;
    }
    a = a.next;
  } while (a !== start);
}

const area = (p, q, r) => (q.y - p.y) * (r.x - q.x) - (q.x - p.x) * (r.y - q.y);
const pointInTriangle = (ax, ay, bx, by, cx, cy, px, py) => (cx - px) * (ay - py) - (ax - px) * (cy - py) >= 0 && (ax - px) * (by - py) - (bx - px) * (ay - py) >= 0 && (bx - px) * (cy - py) - (cx - px) * (by - py) >= 0;
const isValidDiagonal = (a, b) => a.next.i !== b.i && a.prev.i !== b.i && !intersectsPolygon(a, b)
  && ((locallyInside(a, b) && locallyInside(b, a) && middleInside(a, b) && (area(a.prev, a, b.prev) || area(a, b.prev, b))) || (equals(a, b) && area(a.prev, a, a.next) > 0 && area(b.prev, b, b.next) > 0));
const sign = (n) => (n > 0 ? 1 : n < 0 ? -1 : 0);
const onSegment = (p, q, r) => q.x <= Math.max(p.x, r.x) && q.x >= Math.min(p.x, r.x) && q.y <= Math.max(p.y, r.y) && q.y >= Math.min(p.y, r.y);
function intersects(p1, q1, p2, q2) {
  const o1 = sign(area(p1, q1, p2)), o2 = sign(area(p1, q1, q2)), o3 = sign(area(p2, q2, p1)), o4 = sign(area(p2, q2, q1));
  if (o1 !== o2 && o3 !== o4) return true;
  if (o1 === 0 && onSegment(p1, p2, q1)) return true;
  if (o2 === 0 && onSegment(p1, q2, q1)) return true;
  if (o3 === 0 && onSegment(p2, p1, q2)) return true;
  if (o4 === 0 && onSegment(p2, q1, q2)) return true;
  return false;
}
function intersectsPolygon(a, b) {
  let p = a;
  do {
    if (p.i !== a.i && p.next.i !== a.i && p.i !== b.i && p.next.i !== b.i && intersects(p, p.next, a, b)) return true;
    p = p.next;
  } while (p !== a);
  return false;
}
const locallyInside = (a, b) => (area(a.prev, a, a.next) < 0 ? area(a, b, a.next) >= 0 && area(a, a.prev, b) >= 0 : area(a, b, a.prev) < 0 || area(a, a.next, b) < 0);
function middleInside(a, b) {
  let p = a, inside = false;
  const px = (a.x + b.x) / 2, py = (a.y + b.y) / 2;
  do {
    if (p.y > py !== p.next.y > py && p.next.y !== p.y && px < ((p.next.x - p.x) * (py - p.y)) / (p.next.y - p.y) + p.x) inside = !inside;
    p = p.next;
  } while (p !== a);
  return inside;
}
function splitPolygon(a, b) {
  const a2 = new EarNode(a.i, a.x, a.y), b2 = new EarNode(b.i, b.x, b.y), an = a.next, bp = b.prev;
  a.next = b; b.prev = a;
  a2.next = an; an.prev = a2;
  b2.next = a2; a2.prev = b2;
  bp.next = b2; b2.prev = bp;
  return b2;
}
function insertNode(i, x, y, last) {
  const p = new EarNode(i, x, y);
  if (!last) { p.prev = p; p.next = p; } else { p.next = last.next; p.prev = last; last.next.prev = p; last.next = p; }
  return p;
}
function removeNode(p) { p.next.prev = p.prev; p.prev.next = p.next; }
function EarNode(i, x, y) { this.i = i; this.x = x; this.y = y; this.prev = null; this.next = null; this.steiner = false; }
const equals = (p1, p2) => p1.x === p2.x && p1.y === p2.y;

/** r128 ExtrudeGeometry without bevel (what flatPiece asks for): non-indexed, lids then walls, flat normals. */
export class ExtrudeGeometry extends BufferGeometry {
  constructor(shape, options = {}) {
    super();
    if (options.extrudePath) throw new Error('threelite: extrusion along a path is not written out');
    const curveSegments = options.curveSegments !== undefined ? options.curveSegments : 12;
    const steps = options.steps !== undefined ? options.steps : 1;
    const depth = options.depth !== undefined ? options.depth : 100;
    let bevelEnabled = options.bevelEnabled !== undefined ? options.bevelEnabled : true;
    let bevelThickness = options.bevelThickness !== undefined ? options.bevelThickness : 6;
    let bevelSize = options.bevelSize !== undefined ? options.bevelSize : bevelThickness - 2;
    let bevelOffset = options.bevelOffset !== undefined ? options.bevelOffset : 0;
    let bevelSegments = options.bevelSegments !== undefined ? options.bevelSegments : 3;
    if (!bevelEnabled) { bevelSegments = 0; bevelThickness = 0; bevelSize = 0; bevelOffset = 0; }
    const placeholder = [];
    const verticesArray = [];
    const shapePoints = shape.extractPoints(curveSegments);
    let vertices = shapePoints.shape;
    const reverse = !ShapeUtils.isClockWise(vertices);
    if (reverse) vertices = vertices.reverse();
    const faces = ShapeUtils.triangulateShape(vertices, []);
    const contour = vertices;
    const vlen = vertices.length, flen = faces.length;
    const scalePt2 = (pt, vec, size) => vec.clone().multiplyScalar(size).add(pt);
    // r128 getBevelVec: the corner's shift for one unit of bevel
    const getBevelVec = (inPt, inPrev, inNext) => {
      let vTransX, vTransY, shrinkBy;
      const vPrevX = inPt.x - inPrev.x, vPrevY = inPt.y - inPrev.y;
      const vNextX = inNext.x - inPt.x, vNextY = inNext.y - inPt.y;
      const vPrevLenSq = vPrevX * vPrevX + vPrevY * vPrevY;
      const collinear0 = vPrevX * vNextY - vPrevY * vNextX;
      if (Math.abs(collinear0) > Number.EPSILON) {
        const vPrevLen = Math.sqrt(vPrevLenSq);
        const vNextLen = Math.sqrt(vNextX * vNextX + vNextY * vNextY);
        const ptPrevShiftX = inPrev.x - vPrevY / vPrevLen, ptPrevShiftY = inPrev.y + vPrevX / vPrevLen;
        const ptNextShiftX = inNext.x - vNextY / vNextLen, ptNextShiftY = inNext.y + vNextX / vNextLen;
        const sf = ((ptNextShiftX - ptPrevShiftX) * vNextY - (ptNextShiftY - ptPrevShiftY) * vNextX) / (vPrevX * vNextY - vPrevY * vNextX);
        vTransX = ptPrevShiftX + vPrevX * sf - inPt.x;
        vTransY = ptPrevShiftY + vPrevY * sf - inPt.y;
        const vTransLenSq = vTransX * vTransX + vTransY * vTransY;
        if (vTransLenSq <= 2) return new Vector2(vTransX, vTransY);
        shrinkBy = Math.sqrt(vTransLenSq / 2);
      } else {
        let directionEq = false;
        if (vPrevX > Number.EPSILON) { if (vNextX > Number.EPSILON) directionEq = true; }
        else if (vPrevX < -Number.EPSILON) { if (vNextX < -Number.EPSILON) directionEq = true; }
        else if (Math.sign(vPrevY) === Math.sign(vNextY)) directionEq = true;
        if (directionEq) { vTransX = -vPrevY; vTransY = vPrevX; shrinkBy = Math.sqrt(vPrevLenSq); }
        else { vTransX = vPrevX; vTransY = vPrevY; shrinkBy = Math.sqrt(vPrevLenSq / 2); }
      }
      return new Vector2(vTransX / shrinkBy, vTransY / shrinkBy);
    };
    const contourMovements = [];
    for (let i = 0, il = contour.length, j = il - 1, k = i + 1; i < il; i += 1, j += 1, k += 1) {
      if (j === il) j = 0;
      if (k === il) k = 0;
      contourMovements[i] = getBevelVec(contour[i], contour[j], contour[k]);
    }
    const verticesMovements = contourMovements.concat();
    const v = (x, y, z) => { placeholder.push(x); placeholder.push(y); placeholder.push(z); };
    for (let b = 0; b < bevelSegments; b += 1) {
      const t = b / bevelSegments;
      const z = bevelThickness * Math.cos((t * Math.PI) / 2);
      const bs = bevelSize * Math.sin((t * Math.PI) / 2) + bevelOffset;
      for (let i = 0, il = contour.length; i < il; i += 1) { const vert = scalePt2(contour[i], contourMovements[i], bs); v(vert.x, vert.y, -z); }
    }
    const bsAll = bevelSize + bevelOffset;
    for (let i = 0; i < vlen; i += 1) { const vert = bevelEnabled ? scalePt2(vertices[i], verticesMovements[i], bsAll) : vertices[i]; v(vert.x, vert.y, 0); }
    for (let s = 1; s <= steps; s += 1) {
      for (let i = 0; i < vlen; i += 1) { const vert = bevelEnabled ? scalePt2(vertices[i], verticesMovements[i], bsAll) : vertices[i]; v(vert.x, vert.y, (depth / steps) * s); }
    }
    for (let b = bevelSegments - 1; b >= 0; b -= 1) {
      const t = b / bevelSegments;
      const z = bevelThickness * Math.cos((t * Math.PI) / 2);
      const bs = bevelSize * Math.sin((t * Math.PI) / 2) + bevelOffset;
      for (let i = 0, il = contour.length; i < il; i += 1) { const vert = scalePt2(contour[i], contourMovements[i], bs); v(vert.x, vert.y, depth + z); }
    }
    const addVertex = (index) => { verticesArray.push(placeholder[index * 3], placeholder[index * 3 + 1], placeholder[index * 3 + 2]); };
    const f3 = (a, b, c) => { addVertex(a); addVertex(b); addVertex(c); };
    const f4 = (a, b, c, d) => { addVertex(a); addVertex(b); addVertex(d); addVertex(b); addVertex(c); addVertex(d); };
    let start = verticesArray.length / 3;
    if (bevelEnabled) {
      let layer = 0, offset = vlen * layer;
      for (let i = 0; i < flen; i += 1) { const face = faces[i]; f3(face[2] + offset, face[1] + offset, face[0] + offset); }
      layer = steps + bevelSegments * 2;
      offset = vlen * layer;
      for (let i = 0; i < flen; i += 1) { const face = faces[i]; f3(face[0] + offset, face[1] + offset, face[2] + offset); }
    } else {
      for (let i = 0; i < flen; i += 1) { const face = faces[i]; f3(face[2], face[1], face[0]); }
      for (let i = 0; i < flen; i += 1) { const face = faces[i]; f3(face[0] + vlen * steps, face[1] + vlen * steps, face[2] + vlen * steps); }
    }
    this.addGroup(start, verticesArray.length / 3 - start, 0);
    start = verticesArray.length / 3;
    let i = contour.length;
    while (--i >= 0) {
      const j = i;
      let k = i - 1;
      if (k < 0) k = contour.length - 1;
      for (let s = 0, sl = steps + bevelSegments * 2; s < sl; s += 1) {
        const slen1 = vlen * s, slen2 = vlen * (s + 1);
        f4(j + slen1, k + slen1, k + slen2, j + slen2);
      }
    }
    this.addGroup(start, verticesArray.length / 3 - start, 1);
    this.setAttribute('position', new Float32BufferAttribute(verticesArray, 3));
    this.computeVertexNormals();
  }
}

export class ShapeGeometry extends BufferGeometry {
  constructor(shape) {
    super();
    let shapeVertices = shape.extractPoints().shape;
    if (ShapeUtils.isClockWise(shapeVertices) === false) shapeVertices = shapeVertices.reverse();
    const faces = ShapeUtils.triangulateShape(shapeVertices, []);
    const vertices = [], normals = [], uvs = [], indices = [];
    for (const p of shapeVertices) { vertices.push(p.x, p.y, 0); normals.push(0, 0, 1); uvs.push(p.x, p.y); }
    for (const f of faces) indices.push(f[0], f[1], f[2]);
    Object.assign(this, indexed(vertices, normals, uvs, indices));
  }
}

// ---- The scene graph ------------------------------------------------------------------------------------------------------------------

export class Object3D {
  constructor() {
    this.isObject3D = true;
    this.parent = null;
    this.children = [];
    this.position = new Vector3();
    this.rotation = new Euler();
    this.quaternion = new Quaternion();
    this.scale = new Vector3(1, 1, 1);
    this.rotation._onChange = () => { this.quaternion._onChange = null; this.quaternion.setFromEuler(this.rotation); this.quaternion._onChange = this._quaternionChanged; };
    this._quaternionChanged = () => { /* the builders read a rotation they set, never one a quaternion made */ };
    this.quaternion._onChange = this._quaternionChanged;
    this.matrix = new Matrix4();
    this.matrixWorld = new Matrix4();
    this.matrixAutoUpdate = true;
    this.visible = true;
    this.userData = {};
  }
  add(...objects) { for (const o of objects) { o.parent = this; this.children.push(o); } return this; }
  remove(...objects) { for (const o of objects) { const at = this.children.indexOf(o); if (at >= 0) { this.children.splice(at, 1); o.parent = null; } } return this; }
  updateMatrix() { this.matrix.compose(this.position, this.quaternion, this.scale); }
  updateMatrixWorld() {
    if (this.matrixAutoUpdate) this.updateMatrix();
    this.matrixWorld.multiplyMatrices(this.parent ? this.parent.matrixWorld : new Matrix4(), this.matrix);
    for (const c of this.children) c.updateMatrixWorld();
  }
  /** r128 Object3D.lookAt for a mesh with no parent (the one case the builders have): Matrix4.lookAt(target, position, up) to the quaternion. */
  lookAt(target) {
    if (this.parent) throw new Error('threelite: lookAt of an object already in a group is not written out');
    const z = new Vector3().subVectors(target, this.position);
    // (Matrix4.lookAt(eye = target, target = position, up): z = eye - target)
    if (z.lengthSq() === 0) z.z = 1;
    z.normalize();
    const up = new Vector3(0, 1, 0);
    const x = new Vector3().crossVectors(up, z);
    if (x.lengthSq() === 0) {
      if (Math.abs(up.z) === 1) z.x += 0.0001; else z.z += 0.0001;
      z.normalize();
      x.crossVectors(up, z);
    }
    x.normalize();
    const y = new Vector3().crossVectors(z, x);
    const m = new Matrix4();
    m.elements[0] = x.x; m.elements[4] = y.x; m.elements[8] = z.x;
    m.elements[1] = x.y; m.elements[5] = y.y; m.elements[9] = z.y;
    m.elements[2] = x.z; m.elements[6] = y.z; m.elements[10] = z.z;
    this.quaternion.setFromRotationMatrix(m);
  }
  rotateX(angle) { this.quaternion.multiply(new Quaternion().setFromAxisAngle(new Vector3(1, 0, 0), angle)); return this; }
  traverse(callback) { callback(this); for (const c of this.children) c.traverse(callback); }
  traverseVisible(callback) { if (!this.visible) return; callback(this); for (const c of this.children) c.traverseVisible(callback); }
}

export class Group extends Object3D { constructor() { super(); this.isGroup = true; } }

export class Mesh extends Object3D {
  constructor(geometry = new BufferGeometry(), material = new Material()) { super(); this.isMesh = true; this.geometry = geometry; this.material = material; }
  /** Mesh.clone: the geometry and material shared, the transform copied (the gun's magazine in a reload). */
  clone() {
    const copy = new Mesh(this.geometry, this.material);
    copy.position.copy(this.position);
    copy.quaternion.copy(this.quaternion);
    copy.scale.copy(this.scale);
    copy.visible = this.visible;
    copy.userData = { ...this.userData };
    return copy;
  }
}

export class InstancedMesh extends Mesh {
  constructor(geometry, material, count) {
    super(geometry, material);
    this.isInstancedMesh = true;
    this.count = count;
    const identity = new Matrix4().elements;
    // (r128: a Float32Array of 16 a instance; what is set is rounded to float32)
    this.instanceMatrix = { array: new Float32Array(count * 16) };
    for (let i = 0; i < count; i += 1) this.instanceMatrix.array.set(identity, i * 16);
  }
  setMatrixAt(index, matrix) { this.instanceMatrix.array.set(matrix.elements, index * 16); }
}

export class Line extends Object3D {
  constructor(geometry, material) { super(); this.isLine = true; this.geometry = geometry; this.material = material; }
}

export class Box3 {
  constructor() { this.min = new Vector3(Infinity, Infinity, Infinity); this.max = new Vector3(-Infinity, -Infinity, -Infinity); }
}

// ---- Materials and textures (what the viewer needs of them: colour, roughness, metalness, sides, the canvas' first fill) -------------------------

export const FrontSide = 0, BackSide = 1, DoubleSide = 2;

export class Material {
  constructor(parameters = {}) {
    this.isMaterial = true;
    this.color = new Color(parameters.color ?? 0xffffff);
    this.roughness = parameters.roughness ?? 1;
    this.metalness = parameters.metalness ?? 0;
    this.side = parameters.side ?? FrontSide;
    this.map = parameters.map ?? null;
    // (the maps a material is given: wardrobe/detailtex.js wearTile leaves a material with a normal map alone, as it is a sheet's)
    this.normalMap = parameters.normalMap ?? null;
    this.roughnessMap = parameters.roughnessMap ?? null;
    this.metalnessMap = parameters.metalnessMap ?? null;
    this.vertexColors = Boolean(parameters.vertexColors);
    this.visible = parameters.visible ?? true;
    this.transparent = Boolean(parameters.transparent);
    this.opacity = parameters.opacity ?? 1;
    this.userData = {};
    this.kind = this.constructor.name;
  }
  clone() { const c = new this.constructor({}); Object.assign(c, this); c.color = new Color(this.color.hex); c.userData = { ...this.userData }; return c; }
  dispose() {}
}
export class MeshStandardMaterial extends Material { constructor(p = {}) { super(p); this.isMeshStandardMaterial = true; } }
export class MeshToonMaterial extends Material { constructor(p = {}) { super(p); this.isMeshToonMaterial = true; this.roughness = 1; this.metalness = 0; } }
export class MeshBasicMaterial extends Material { constructor(p = {}) { super(p); this.isMeshBasicMaterial = true; } }
export class LineBasicMaterial extends Material { constructor(p = {}) { super(p); this.isLineBasicMaterial = true; } }
export class CanvasTexture { constructor(canvas) { this.isTexture = true; this.image = canvas; this.userData = { fill: canvas?.firstFill ?? null }; } }
export class DataTexture { constructor() { this.isTexture = true; } }

/** `document.createElement('canvas')`: a canvas that remembers the first colour it was filled with, and draws nothing. */
export function makeDocument() {
  return {
    createElement: () => {
      const canvas = { width: 0, height: 0, firstFill: null };
      const ctx = new Proxy({}, {
        get: (target, name) => {
          if (name in target) return target[name];
          if (name === 'createLinearGradient' || name === 'createRadialGradient') return () => ({ addColorStop() {} });
          // (G4-W2b: a canvas's pixels, read back by chinahelmview.js chinaNormalCanvas: nothing is drawn here, so every pixel is transparent black)
          if (name === 'getImageData' || name === 'createImageData') return (w, h) => ({ width: w, height: h, data: new Uint8ClampedArray(w * h * 4) });
          if (name === 'measureText') return () => ({ width: 0 });
          return () => {};
        },
        set: (target, name, value) => { target[name] = value; return true; },
      });
      canvas.getContext = () => new Proxy(ctx, {
        get: (target, name) => {
          if (name === 'fillRect' || name === 'fill' || name === 'fillText') return (...args) => { void args; if (canvas.firstFill === null && typeof ctx.fillStyle === 'string') canvas.firstFill = ctx.fillStyle; };
          return ctx[name];
        },
        set: (target, name, value) => { ctx[name] = value; return true; },
      });
      return canvas;
    },
  };
}

/** The THREE global for the builders: the classes above, anything else a Proxy that throws if built with while `state.building`. */
export function makeThree() {
  installPageMath();
  const known = {
    Vector2, Vector3, Vector4, Color, Quaternion, Euler, Matrix4, Float32BufferAttribute, BufferAttribute: Float32BufferAttribute, BufferGeometry, BoxGeometry, CylinderGeometry, ConeGeometry,
    SphereGeometry, TorusGeometry, LatheGeometry, PlaneGeometry, RingGeometry, CatmullRomCurve3, QuadraticBezierCurve3, TubeGeometry, Shape, ExtrudeGeometry,
    ShapeGeometry, Object3D, Group, Mesh, InstancedMesh, Line, Box3, Material, MeshStandardMaterial, MeshToonMaterial, MeshBasicMaterial, LineBasicMaterial,
    CanvasTexture, DataTexture, FrontSide, BackSide, DoubleSide,
    ...W2_CLASSES,
  };
  return new Proxy(known, {
    get(target, name) {
      if (name in target) return target[name];
      if (typeof name !== 'string') return undefined;
      state.missing.add(name);
      const Dummy = class { constructor() { if (state.building) throw new Error(`threelite: THREE.${name} is not written out`); } };
      return new Proxy(Dummy, { get: (t, k) => (k in t ? t[k] : (typeof k === 'string' && /^[A-Z_]+$/.test(k) ? 0 : () => {})) });
    },
  });
}

// ============================================================================================================================================
// G4-W1 (lofted armour): three.js r128's Color, written out from its source (three.js r128 `class Color`, build/three.js :6530-6927).
// The page's dress code (wardrobe.js roleColors) builds Colors from hex numbers and CSS text and moves them with multiplyScalar, lerp and clone;
// the Color above keeps its hex only, which G6's builders needed. This one holds r, g, b as doubles as three does, and is a separate class
// (R128Color) so G6's digests are not touched; the lead merges it with G5a's Color additions (getHSL, setHSL, lerp, getHexString,
// multiplyScalar), which are the same r128 code. Test vectors: unity/Tools~/golden/threelite-w1.mjs -> Tests/Golden/threelite-w1.json.
// ============================================================================================================================================
export class R128Color {
  constructor(r, g, b) {
    if (g === undefined && b === undefined) return this.set(r);
    return this.setRGB(r, g, b);
  }
  set(value) {
    if (value && value.isColor) this.copy(value);
    else if (typeof value === 'number') this.setHex(value);
    else if (typeof value === 'string') this.setStyle(value);
    return this;
  }
  setScalar(scalar) { this.r = scalar; this.g = scalar; this.b = scalar; return this; }
  setHex(hex) {
    hex = Math.floor(hex);
    this.r = (hex >> 16 & 255) / 255;
    this.g = (hex >> 8 & 255) / 255;
    this.b = (hex & 255) / 255;
    return this;
  }
  setRGB(r, g, b) { this.r = r; this.g = g; this.b = b; return this; }
  // (r128 setStyle: rgb() text, #rgb and #rrggbb; hsl() and a colour keyword are not written out: the dress code names none.)
  setStyle(style) {
    let m;
    if ((m = /^((?:rgb|hsl)a?)\(([^\)]*)\)/.exec(style))) {
      const components = m[2];
      let color;
      if (m[1] === 'rgb' || m[1] === 'rgba') {
        if ((color = /^\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*(?:,\s*(\d*\.?\d+)\s*)?$/.exec(components))) {
          this.r = Math.min(255, parseInt(color[1], 10)) / 255;
          this.g = Math.min(255, parseInt(color[2], 10)) / 255;
          this.b = Math.min(255, parseInt(color[3], 10)) / 255;
          return this;
        }
        if ((color = /^\s*(\d+)\%\s*,\s*(\d+)\%\s*,\s*(\d+)\%\s*(?:,\s*(\d*\.?\d+)\s*)?$/.exec(components))) {
          this.r = Math.min(100, parseInt(color[1], 10)) / 100;
          this.g = Math.min(100, parseInt(color[2], 10)) / 100;
          this.b = Math.min(100, parseInt(color[3], 10)) / 100;
          return this;
        }
      }
    } else if ((m = /^\#([A-Fa-f\d]+)$/.exec(style))) {
      const hex = m[1];
      if (hex.length === 3) {
        this.r = parseInt(hex.charAt(0) + hex.charAt(0), 16) / 255;
        this.g = parseInt(hex.charAt(1) + hex.charAt(1), 16) / 255;
        this.b = parseInt(hex.charAt(2) + hex.charAt(2), 16) / 255;
        return this;
      }
      if (hex.length === 6) {
        this.r = parseInt(hex.charAt(0) + hex.charAt(1), 16) / 255;
        this.g = parseInt(hex.charAt(2) + hex.charAt(3), 16) / 255;
        this.b = parseInt(hex.charAt(4) + hex.charAt(5), 16) / 255;
        return this;
      }
    }
    if (style && style.length > 0) throw new Error(`threelite R128Color: the colour ${style} is not written out`);
    return this;
  }
  clone() { return new this.constructor(this.r, this.g, this.b); }
  copy(color) { this.r = color.r; this.g = color.g; this.b = color.b; return this; }
  getHex() { return this.r * 255 << 16 ^ this.g * 255 << 8 ^ this.b * 255 << 0; }
  getHexString() { return (`000000${this.getHex().toString(16)}`).slice(-6); }
  multiplyScalar(s) { this.r *= s; this.g *= s; this.b *= s; return this; }
  lerp(color, alpha) {
    this.r += (color.r - this.r) * alpha;
    this.g += (color.g - this.g) * alpha;
    this.b += (color.b - this.b) * alpha;
    return this;
  }
  equals(c) { return c.r === this.r && c.g === this.g && c.b === this.b; }
}
R128Color.prototype.isColor = true;
R128Color.prototype.r = 1;
R128Color.prototype.g = 1;
R128Color.prototype.b = 1;

// ==== SLICE G4-W2 (helmets and rigid worn pieces): what wardrobe.js's helmet, plume, crest and sheath builders call, ported from three.js r128's source =========
// Everything below is r128's own (build/three.js), written out as the earlier sections are; Tests/Golden/threelite-w2.json holds test vectors for it.

const W2_CLASSES = {};

Vector3.prototype.setScalar = function setScalar(scalar) { this.x = scalar; this.y = scalar; this.z = scalar; return this; };

Box3.prototype.isBox3 = true;
Box3.prototype.setFromBufferAttribute = function setFromBufferAttribute(attribute) {
  let minX = +Infinity, minY = +Infinity, minZ = +Infinity, maxX = -Infinity, maxY = -Infinity, maxZ = -Infinity;
  for (let i = 0, l = attribute.count; i < l; i += 1) {
    const x = attribute.getX(i), y = attribute.getY(i), z = attribute.getZ(i);
    if (x < minX) minX = x;
    if (y < minY) minY = y;
    if (z < minZ) minZ = z;
    if (x > maxX) maxX = x;
    if (y > maxY) maxY = y;
    if (z > maxZ) maxZ = z;
  }
  this.min.set(minX, minY, minZ);
  this.max.set(maxX, maxY, maxZ);
  return this;
};
Box3.prototype.makeEmpty = function makeEmpty() { this.min.x = this.min.y = this.min.z = +Infinity; this.max.x = this.max.y = this.max.z = -Infinity; return this; };
BufferGeometry.prototype.boundingBox = null;
BufferGeometry.prototype.computeBoundingBox = function computeBoundingBox() {
  if (this.boundingBox === null) this.boundingBox = new Box3();
  const position = this.attributes.position;
  if (position !== undefined) this.boundingBox.setFromBufferAttribute(position);
  else this.boundingBox.makeEmpty();
};

// r128 Texture (what the helmet sheets' loader makes: a canvas first, the decoded image when it arrives), enough to be held by a material.
export class Texture {
  constructor(image) {
    this.isTexture = true;
    this.image = image;
    this.userData = {};
    this.anisotropy = 1;
    this.needsUpdate = false;
  }
}
W2_CLASSES.Texture = Texture;

// ==== SLICE G4-W2b (every helmet the pilots wear; headfit.js fitHeadgear): more of r128, written out from its source ================================

Float32BufferAttribute.prototype.setX = function setX(index, x) { this.array[index * this.itemSize] = x; return this; };
Float32BufferAttribute.prototype.setY = function setY(index, y) { this.array[index * this.itemSize + 1] = y; return this; };

// r128 Object3D.translateOnAxis / translateX / translateY / translateZ (the axis turned by the object's quaternion, the position moved along it)
Object3D.prototype.translateOnAxis = function translateOnAxis(axis, distance) {
  const v = new Vector3().copy(axis).applyQuaternion(this.quaternion);
  this.position.add(v.multiplyScalar(distance));
  return this;
};
Object3D.prototype.translateX = function translateX(distance) { return this.translateOnAxis(new Vector3(1, 0, 0), distance); };
Object3D.prototype.translateY = function translateY(distance) { return this.translateOnAxis(new Vector3(0, 1, 0), distance); };
Object3D.prototype.translateZ = function translateZ(distance) { return this.translateOnAxis(new Vector3(0, 0, 1), distance); };

// r128 Texture's wrap and repeat, held by a canvas texture too
for (const Class of [CanvasTexture, Texture]) {
  Object.defineProperty(Class.prototype, 'repeat', { get() { return (this._repeat ??= new Vector2(1, 1)); }, configurable: true });
}

// r128 CircleGeometry(radius, segments, thetaStart, thetaLength): a fan from the centre, +z normals
export class CircleGeometry extends BufferGeometry {
  constructor(radius = 1, segments = 8, thetaStart = 0, thetaLength = TAU) {
    super();
    segments = Math.max(3, segments);
    const indices = [], vertices = [], normals = [], uvs = [];
    vertices.push(0, 0, 0);
    normals.push(0, 0, 1);
    uvs.push(0.5, 0.5);
    for (let s = 0, i = 3; s <= segments; s += 1, i += 3) {
      const segment = thetaStart + (s / segments) * thetaLength;
      vertices.push(radius * Math.cos(segment), radius * Math.sin(segment), 0);
      normals.push(0, 0, 1);
      uvs.push((vertices[i] / radius + 1) / 2, (vertices[i + 1] / radius + 1) / 2);
    }
    for (let i = 1; i <= segments; i += 1) indices.push(i, i + 1, 0);
    Object.assign(this, indexed(vertices, normals, uvs, indices));
  }
}
W2_CLASSES.CircleGeometry = CircleGeometry;

// r128 Object3D.lookAt for a mesh in a group whose own world matrix has no turn or scale (the hood's ear holes: the group is the headgear's, still at rest while it is built):
// the world position is the parent chain's matrices times the position, and the turn into the parent's frame is the identity. Any other parent is not written out.
const plainLookAt = Object3D.prototype.lookAt;
Object3D.prototype.lookAt = function lookAt(target) {
  if (!this.parent) return plainLookAt.call(this, target);
  const chain = [];
  for (let node = this.parent; node; node = node.parent) chain.unshift(node);
  const world = new Matrix4();
  for (const node of chain) {
    node.updateMatrix();
    world.multiply(node.matrix);
  }
  const e = world.elements;
  const identityTurn = e[0] === 1 && e[5] === 1 && e[10] === 1 && e[1] === 0 && e[2] === 0 && e[4] === 0 && e[6] === 0 && e[8] === 0 && e[9] === 0;
  if (!identityTurn) throw new Error('threelite: lookAt of an object in a turned or scaled group is not written out');
  // (the target and the position in the world: the group's own offset added to the position)
  const own = this.position.clone();
  this.position.set(own.x + e[12], own.y + e[13], own.z + e[14]);
  plainLookAt.call({ ...this, parent: null, position: this.position, quaternion: this.quaternion }, target);
  this.position.copy(own);
  return this;
};

// r128 Matrix3 (column-major elements as three has them): getNormalMatrix is setFromMatrix4, invert, transpose, as r128 writes them; and what headfit.js and headtuck.js call on it
export class Matrix3 {
  constructor() { this.isMatrix3 = true; this.elements = [1, 0, 0, 0, 1, 0, 0, 0, 1]; }
  set(n11, n12, n13, n21, n22, n23, n31, n32, n33) {
    const te = this.elements;
    te[0] = n11; te[1] = n21; te[2] = n31;
    te[3] = n12; te[4] = n22; te[5] = n32;
    te[6] = n13; te[7] = n23; te[8] = n33;
    return this;
  }
  setFromMatrix4(m) {
    const me = m.elements;
    return this.set(me[0], me[4], me[8], me[1], me[5], me[9], me[2], me[6], me[10]);
  }
  invert() {
    const te = this.elements;
    const n11 = te[0], n21 = te[1], n31 = te[2], n12 = te[3], n22 = te[4], n32 = te[5], n13 = te[6], n23 = te[7], n33 = te[8];
    const t11 = n33 * n22 - n32 * n23;
    const t12 = n32 * n13 - n33 * n12;
    const t13 = n23 * n12 - n22 * n13;
    const det = n11 * t11 + n21 * t12 + n31 * t13;
    if (det === 0) return this.set(0, 0, 0, 0, 0, 0, 0, 0, 0);
    const detInv = 1 / det;
    te[0] = t11 * detInv;
    te[1] = (n31 * n23 - n33 * n21) * detInv;
    te[2] = (n32 * n21 - n31 * n22) * detInv;
    te[3] = t12 * detInv;
    te[4] = (n33 * n11 - n31 * n13) * detInv;
    te[5] = (n31 * n12 - n32 * n11) * detInv;
    te[6] = t13 * detInv;
    te[7] = (n21 * n13 - n23 * n11) * detInv;
    te[8] = (n22 * n11 - n21 * n12) * detInv;
    return this;
  }
  transpose() {
    const m = this.elements;
    let tmp = m[1]; m[1] = m[3]; m[3] = tmp;
    tmp = m[2]; m[2] = m[6]; m[6] = tmp;
    tmp = m[5]; m[5] = m[7]; m[7] = tmp;
    return this;
  }
  getNormalMatrix(matrix4) { return this.setFromMatrix4(matrix4).invert().transpose(); }
}
W2_CLASSES.Matrix3 = Matrix3;

Vector3.prototype.applyMatrix3 = function applyMatrix3(m) {
  const x = this.x, y = this.y, z = this.z;
  const e = m.elements;
  this.x = e[0] * x + e[3] * y + e[6] * z;
  this.y = e[1] * x + e[4] * y + e[7] * z;
  this.z = e[2] * x + e[5] * y + e[8] * z;
  return this;
};
Vector3.prototype.fromBufferAttribute = function fromBufferAttribute(attribute, index) {
  this.x = attribute.getX(index);
  this.y = attribute.getY(index);
  this.z = attribute.getZ(index);
  return this;
};

// r128 Object3D.updateWorldMatrix(updateParents, updateChildren)
Object3D.prototype.updateWorldMatrix = function updateWorldMatrix(updateParents, updateChildren) {
  const parent = this.parent;
  if (updateParents === true && parent !== null) parent.updateWorldMatrix(true, false);
  if (this.matrixAutoUpdate) this.updateMatrix();
  if (this.parent === null) this.matrixWorld.copy(this.matrix);
  else this.matrixWorld.multiplyMatrices(this.parent.matrixWorld, this.matrix);
  if (updateChildren === true) for (const child of this.children) child.updateWorldMatrix(false, true);
};

// r128 BufferGeometry.clone (attributes' arrays copied, the index and the groups), and a bounding sphere nothing here reads
BufferGeometry.prototype.clone = function clone() {
  const copy = new BufferGeometry();
  for (const name of Object.keys(this.attributes)) {
    const a = this.attributes[name];
    copy.attributes[name] = new Float32BufferAttribute(a.array, a.itemSize);
  }
  if (this.index) copy.index = indexOf(this.index.array.slice());
  copy.groups = this.groups.map((g) => ({ ...g }));
  return copy;
};
BufferGeometry.prototype.computeBoundingSphere = function computeBoundingSphere() {};

// ============================================================================================================================================
// G9e (the crowd template: the page's own bake of a man, unity/Tools~/crowdtemplate.mjs): what face.js buildHead, wardrobe.js buildHand and buildFootwear and
// crowdview.js bakePieces call that the sections above did not have, written from three.js r128's source (build/three.js): Path.quadraticCurveTo and
// absellipse (a Shape's curves, extracted as CurvePath.getPoints does), ShapeGeometry's curveSegments, Raycaster.intersectObject on a Mesh (Mesh.raycast,
// checkIntersection, Ray.intersectTriangle, Triangle.getNormal), Sphere, MeshLambertMaterial and Uint16BufferAttribute. The shapes' arithmetic is the
// source's own; what only decides a draw (frustum, shadows, bounding volumes) is not here.
// ============================================================================================================================================

/** r128 Path.quadraticCurveTo: a QuadraticBezierCurve from where the path is; its points are made at extraction (CurvePath.getPoints). */
Shape.prototype.quadraticCurveTo = function quadraticCurveTo(cx, cy, x, y) {
  const last = this.points[this.points.length - 1];
  const from = last.arc ? arcPoint(last.arc, 1) : last.quad ? new Vector2(last.quad.x, last.quad.y) : last;
  this.points.push({ quad: { from: from.clone(), cx, cy, x, y } });
  return this;
};
/** r128 Path.absellipse(x, y, xRadius, yRadius, startAngle, endAngle, clockwise, rotation) with no rotation; a first curve of the path is not joined by a line. */
Shape.prototype.absellipse = function absellipse(x, y, xRadius, yRadius, startAngle, endAngle, clockwise, rotation = 0) {
  if (rotation !== 0) throw new Error('threelite: a rotated ellipse is not written out');
  if (this.points.length > 0) throw new Error('threelite: an ellipse after other segments of a path is not written out');
  this.points.push({ arc: { x, y, radius: xRadius, yRadius, startAngle, endAngle, clockwise } });
  return this;
};
/** r128 EllipseCurve.getPoint(t) (no rotation). */
function arcPoint(arc, t) {
  const { x, y, startAngle, endAngle, clockwise } = arc;
  const xRadius = arc.radius, yRadius = arc.yRadius ?? arc.radius;
  const twoPi = Math.PI * 2;
  let deltaAngle = endAngle - startAngle;
  const samePoints = Math.abs(deltaAngle) < Number.EPSILON;
  while (deltaAngle < 0) deltaAngle += twoPi;
  while (deltaAngle > twoPi) deltaAngle -= twoPi;
  if (deltaAngle < Number.EPSILON) deltaAngle = samePoints ? 0 : twoPi;
  if (clockwise === true && !samePoints) deltaAngle = deltaAngle === twoPi ? -twoPi : deltaAngle - twoPi;
  const angle = startAngle + t * deltaAngle;
  return new Vector2(x + xRadius * Math.cos(angle), y + yRadius * Math.sin(angle));
}
/** r128 QuadraticBezierCurve.getPoint(t). */
function quadPoint(quad, t) {
  const bezier = (p0, p1, p2) => (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
  return new Vector2(bezier(quad.from.x, quad.cx, quad.x), bezier(quad.from.y, quad.cy, quad.y));
}
/** r128 CurvePath.getPoints(divisions) over the lines, ellipses and quadratic curves of a path: a point equal to the one before is dropped. */
Shape.prototype.extractPoints = function extractPoints(divisions = 12) {
  const points = [];
  let last = null;
  const push = (p) => { if (last && last.equals(p)) return; points.push(p); last = p; };
  for (const item of this.points) {
    if (item.arc) {
      const steps = divisions * 2;
      for (let d = 0; d <= steps; d += 1) push(arcPoint(item.arc, d / steps));
    } else if (item.quad) {
      for (let d = 0; d <= divisions; d += 1) push(quadPoint(item.quad, d / divisions));
    } else push(item.clone());
  }
  return { shape: points, holes: [] };
};
/** r128 ShapeGeometry(shape, curveSegments = 12), one shape (the older class above always took 12). */
class ShapeGeometryCurves extends BufferGeometry {
  constructor(shape, curveSegments = 12) {
    super();
    let shapeVertices = shape.extractPoints(curveSegments).shape;
    if (ShapeUtils.isClockWise(shapeVertices) === false) shapeVertices = shapeVertices.reverse();
    const faces = ShapeUtils.triangulateShape(shapeVertices, []);
    const vertices = [], normals = [], uvs = [], indices = [];
    for (const p of shapeVertices) { vertices.push(p.x, p.y, 0); normals.push(0, 0, 1); uvs.push(p.x, p.y); }
    for (const f of faces) indices.push(f[0], f[1], f[2]);
    Object.assign(this, indexed(vertices, normals, uvs, indices));
  }
}
W2_CLASSES.ShapeGeometry = ShapeGeometryCurves;

export class MeshLambertMaterial extends Material { constructor(p = {}) { super(p); this.isMeshLambertMaterial = true; this.roughness = 1; this.metalness = 0; } }
W2_CLASSES.MeshLambertMaterial = MeshLambertMaterial;
export class Uint16BufferAttribute {
  constructor(array, itemSize) { this.array = Uint16Array.from(array); this.itemSize = itemSize; this.count = this.array.length / itemSize; }
  getX(i) { return this.array[i * this.itemSize]; }
}
W2_CLASSES.Uint16BufferAttribute = Uint16BufferAttribute;
export class Sphere {
  constructor(center = new Vector3(), radius = -1) { this.center = center; this.radius = radius; }
  copy(s) { this.center.copy(s.center); this.radius = s.radius; return this; }
}
W2_CLASSES.Sphere = Sphere;

/** r128 Raycaster (near 0, far Infinity) with Mesh.raycast's triangle test: `intersectObject(object)` sorted by distance; the bounding sphere and box culls are not run (they only skip work). */
export class Raycaster {
  constructor() { this.ray = { origin: new Vector3(), direction: new Vector3(0, 0, -1) }; this.near = 0; this.far = Infinity; }
  set(origin, direction) { this.ray.origin.copy(origin); this.ray.direction.copy(direction); }
  intersectObject(object, recursive = false) {
    const hits = [];
    const visit = (o) => {
      if (o.isMesh) meshRaycast(o, this, hits);
      if (recursive) for (const child of o.children) visit(child);
    };
    visit(object);
    return hits.sort((a, b) => a.distance - b.distance);
  }
}
W2_CLASSES.Raycaster = Raycaster;
function meshRaycast(mesh, raycaster, hits) {
  const geometry = mesh.geometry;
  const position = geometry.attributes.position;
  if (!position) return;
  // Mesh.raycast: the ray in the mesh's own space (the origin by the inverse of matrixWorld, the direction by its rotation part, normalised: transformDirection)
  const inverse = new Matrix4().copy(mesh.matrixWorld).invert();
  const origin = raycaster.ray.origin.clone().applyMatrix4(inverse);
  const e = inverse.elements;
  const d = raycaster.ray.direction;
  const direction = new Vector3(e[0] * d.x + e[4] * d.y + e[8] * d.z, e[1] * d.x + e[5] * d.y + e[9] * d.z, e[2] * d.x + e[6] * d.y + e[10] * d.z).normalize();
  const side = mesh.material.side ?? FrontSide;
  const pA = new Vector3(), pB = new Vector3(), pC = new Vector3();
  const edge1 = new Vector3(), edge2 = new Vector3(), normal = new Vector3(), diff = new Vector3(), cross = new Vector3();
  // Ray.intersectTriangle(a, b, c, backfaceCulling): the point, or null
  const intersectTriangle = (a, b, c, backfaceCulling) => {
    edge1.subVectors(b, a);
    edge2.subVectors(c, a);
    normal.crossVectors(edge1, edge2);
    let DdN = direction.dot(normal);
    let sign;
    if (DdN > 0) {
      if (backfaceCulling) return null;
      sign = 1;
    } else if (DdN < 0) {
      sign = -1;
      DdN = -DdN;
    } else return null;
    diff.subVectors(origin, a);
    const DdQxE2 = sign * direction.dot(cross.crossVectors(diff, edge2));
    if (DdQxE2 < 0) return null;
    const DdE1xQ = sign * direction.dot(edge1.cross(diff));
    if (DdE1xQ < 0) return null;
    if (DdQxE2 + DdE1xQ > DdN) return null;
    const QdN = -sign * diff.dot(normal);
    if (QdN < 0) return null;
    // Ray.at(t)
    return direction.clone().multiplyScalar(QdN / DdN).add(origin);
  };
  const triangle = (a, b, c) => {
    pA.set(position.getX(a), position.getY(a), position.getZ(a));
    pB.set(position.getX(b), position.getY(b), position.getZ(b));
    pC.set(position.getX(c), position.getY(c), position.getZ(c));
    const point = side === BackSide ? intersectTriangle(pC, pB, pA, true) : intersectTriangle(pA, pB, pC, side !== DoubleSide);
    if (point === null) return;
    const world = point.clone().applyMatrix4(mesh.matrixWorld);
    const distance = raycaster.ray.origin.distanceTo(world);
    if (distance < raycaster.near || distance > raycaster.far) return;
    // Triangle.getNormal(a, b, c)
    const faceNormal = new Vector3().subVectors(pC, pB).cross(new Vector3().subVectors(pA, pB));
    const lengthSq = faceNormal.lengthSq();
    if (lengthSq > 0) faceNormal.multiplyScalar(1 / Math.sqrt(lengthSq)); else faceNormal.set(0, 0, 0);
    hits.push({ distance, point: world, object: mesh, face: { a, b, c, normal: faceNormal, materialIndex: 0 } });
  };
  if (geometry.index) {
    const index = geometry.index.array;
    for (let i = 0; i < index.length; i += 3) triangle(index[i], index[i + 1], index[i + 2]);
  } else for (let i = 0; i < position.count; i += 3) triangle(i, i + 1, i + 2);
}

/** r128 Matrix4.decompose(position, quaternion, scale). */
Matrix4.prototype.decompose = function decompose(position, quaternion, scale) {
  const te = this.elements;
  let sx = new Vector3(te[0], te[1], te[2]).length();
  const sy = new Vector3(te[4], te[5], te[6]).length();
  const sz = new Vector3(te[8], te[9], te[10]).length();
  const det = this.determinant();
  if (det < 0) sx = -sx;
  position.x = te[12];
  position.y = te[13];
  position.z = te[14];
  const m1 = new Matrix4().copy(this);
  const invSX = 1 / sx, invSY = 1 / sy, invSZ = 1 / sz;
  m1.elements[0] *= invSX; m1.elements[1] *= invSX; m1.elements[2] *= invSX;
  m1.elements[4] *= invSY; m1.elements[5] *= invSY; m1.elements[6] *= invSY;
  m1.elements[8] *= invSZ; m1.elements[9] *= invSZ; m1.elements[10] *= invSZ;
  quaternion.setFromRotationMatrix(m1);
  scale.x = sx;
  scale.y = sy;
  scale.z = sz;
  return this;
};

/** r128 Matrix4.scale(v): the columns multiplied by the scale (a matrix times a scale on its right). */
Matrix4.prototype.scale = function scale(v) {
  const te = this.elements;
  const x = v.x, y = v.y, z = v.z;
  te[0] *= x; te[4] *= y; te[8] *= z;
  te[1] *= x; te[5] *= y; te[9] *= z;
  te[2] *= x; te[6] *= y; te[10] *= z;
  te[3] *= x; te[7] *= y; te[11] *= z;
  return this;
};

/** r128 Color.fromBufferAttribute(attribute, index) (a normalized attribute is not met here). */
Color.prototype.fromBufferAttribute = function fromBufferAttribute(attribute, index) {
  this.r = attribute.getX(index);
  this.g = attribute.getY(index);
  this.b = attribute.getZ(index);
  return this;
};

// (r128 marks its vectors `isVector3`: Matrix4.setPosition(vector) tells a vector from a number by it.)
Vector3.prototype.isVector3 = true;
