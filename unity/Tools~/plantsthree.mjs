// The part of three.js (r128) that src/env/trees.js and src/env/grass.js call when they build their instance data, written out for Node (slice L3).
// Like threelite.mjs (G6), whose BufferGeometry, Float32BufferAttribute, CylinderGeometry and Vector3 are used as they are (r128's arithmetic, float32
// attributes), with what the planting builders add: Color (set and lerp, r128 has no colour management), BufferAttribute and the instanced ones,
// InstancedBufferGeometry, Group, Mesh, ShaderMaterial (its parameters kept), Vector4 and IcosahedronGeometry (r128 PolyhedronGeometry: subdivide
// by lerp, applyRadius; checked against the real three r128's own IcosahedronGeometry for details 0 to 4 when written, scratchpad only: the CDN's
// three.min.js is not in the repository). Everything else three has (textures, uniforms utilities, vectors the shaders' uniforms use) is a generic
// object that holds what it is given: the builders only store those, they never read them back.
//
// `makeThree()` returns the THREE global, `makeDocument()` a document whose canvases draw nothing (the leaf atlas's painting, which is not reproducible
// in Node: the page paints it; see the report), and `getImageData` gives zeros.

import { BufferGeometry, CylinderGeometry, Float32BufferAttribute, Vector3, installPageMath } from './threelite.mjs';

export class Color {
  constructor(hex = 0xffffff) { this.set(hex); }
  set(hex) {
    this.r = ((hex >> 16) & 255) / 255;
    this.g = ((hex >> 8) & 255) / 255;
    this.b = (hex & 255) / 255;
    return this;
  }
  lerp(color, alpha) {
    this.r += (color.r - this.r) * alpha;
    this.g += (color.g - this.g) * alpha;
    this.b += (color.b - this.b) * alpha;
    return this;
  }
}

export class BufferAttribute {
  constructor(array, itemSize) { this.array = array; this.itemSize = itemSize; this.count = array.length / itemSize; }
  getX(i) { return this.array[i * this.itemSize]; }
  getY(i) { return this.array[i * this.itemSize + 1]; }
  getZ(i) { return this.array[i * this.itemSize + 2]; }
}
export class InstancedBufferAttribute extends BufferAttribute {}

/** threelite's BufferGeometry, with the bounding sphere the page asks for (nothing here reads it). */
class Geometry extends BufferGeometry {
  computeBoundingSphere() {}
}

export class InstancedBufferGeometry extends Geometry {
  setIndex(index) {
    this.index = { array: Uint32Array.from(index.array ?? index) };
    return this;
  }
}

/** r128 PolyhedronGeometry's vertex buffer for IcosahedronGeometry(1, detail): three corners to a face, as a Float32BufferAttribute. */
export class IcosahedronGeometry extends Geometry {
  constructor(radius = 1, detail = 0) {
    super();
    const t = (1 + Math.sqrt(5)) / 2;
    const vertices = [-1, t, 0, 1, t, 0, -1, -t, 0, 1, -t, 0, 0, -1, t, 0, 1, t, 0, -1, -t, 0, 1, -t, t, 0, -1, t, 0, 1, -t, 0, -1, -t, 0, 1];
    const indices = [0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1];
    const buffer = [];
    const get = (index) => new Vector3(vertices[index * 3], vertices[index * 3 + 1], vertices[index * 3 + 2]);
    const push = (v) => buffer.push(v.x, v.y, v.z);
    const lerp = (a, b, alpha) => new Vector3(a.x + (b.x - a.x) * alpha, a.y + (b.y - a.y) * alpha, a.z + (b.z - a.z) * alpha);
    const cols = detail + 1;
    for (let i = 0; i < indices.length; i += 3) {
      const a = get(indices[i]);
      const b = get(indices[i + 1]);
      const c = get(indices[i + 2]);
      const v = [];
      for (let row = 0; row <= cols; row += 1) {
        v[row] = [];
        const aj = lerp(a, c, row / cols);
        const bj = lerp(b, c, row / cols);
        const rows = cols - row;
        for (let j = 0; j <= rows; j += 1) v[row][j] = j === 0 && row === cols ? aj : lerp(aj, bj, j / rows);
      }
      for (let row = 0; row < cols; row += 1) {
        for (let j = 0; j < 2 * (cols - row) - 1; j += 1) {
          const k = Math.floor(j / 2);
          if (j % 2 === 0) {
            push(v[row][k + 1]); push(v[row + 1][k]); push(v[row][k]);
          } else {
            push(v[row][k + 1]); push(v[row + 1][k + 1]); push(v[row + 1][k]);
          }
        }
      }
    }
    // applyRadius: normalize() then multiplyScalar(radius); normalize is divideScalar(length || 1), which is multiplyScalar(1 / length).
    for (let i = 0; i < buffer.length; i += 3) {
      const length = Math.sqrt(buffer[i] * buffer[i] + buffer[i + 1] * buffer[i + 1] + buffer[i + 2] * buffer[i + 2]) || 1;
      const inverse = 1 / length;
      buffer[i] = buffer[i] * inverse * radius;
      buffer[i + 1] = buffer[i + 1] * inverse * radius;
      buffer[i + 2] = buffer[i + 2] * inverse * radius;
    }
    this.setAttribute('position', new Float32BufferAttribute(buffer, 3));
  }
}

export class Group {
  constructor() { this.children = []; this.userData = {}; }
  add(...objects) { this.children.push(...objects); return this; }
}
export class Mesh {
  constructor(geometry, material) { this.geometry = geometry; this.material = material; this.userData = {}; }
}
export class ShaderMaterial {
  constructor(parameters = {}) { Object.assign(this, parameters); }
}
export class Vector4 {
  constructor(x = 0, y = 0, z = 0, w = 1) { this.x = x; this.y = y; this.z = z; this.w = w; }
}

/** A generic stand-in for the rest of three: holds its constructor's arguments, and any method is a no-op returning itself. */
class Held {
  constructor(...args) {
    this.args = args;
    return new Proxy(this, { get: (target, name) => (name in target || typeof name !== 'string' ? target[name] : (...rest) => { void rest; return target; }) });
  }
}

export function makeThree() {
  installPageMath();
  const known = {
    Color, BufferAttribute, InstancedBufferAttribute, InstancedBufferGeometry, BufferGeometry: Geometry, IcosahedronGeometry, CylinderGeometry, Group, Mesh, ShaderMaterial, Vector4,
    DoubleSide: 2, RGBAFormat: 1023, LinearFilter: 1006, LinearMipmapLinearFilter: 1008, RepeatWrapping: 1000,
    UniformsUtils: { clone: () => ({}) }, UniformsLib: { lights: {} },
  };
  return new Proxy(known, { get: (target, name) => (name in target ? target[name] : typeof name === 'string' ? Held : undefined) });
}

export function makeDocument() {
  return {
    createElement: () => {
      const canvas = { width: 0, height: 0 };
      const context = new Proxy({}, {
        get: (target, name) => {
          if (name === 'getImageData') return (x, y, w, h) => ({ data: new Uint8ClampedArray(w * h * 4) });
          if (name in target) return target[name];
          if (name === 'createLinearGradient' || name === 'createRadialGradient') return () => ({ addColorStop() {} });
          return () => {};
        },
        set: (target, name, value) => { target[name] = value; return true; },
      });
      canvas.getContext = () => context;
      return canvas;
    },
  };
}
