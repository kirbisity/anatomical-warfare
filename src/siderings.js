// Side rings (Battle Mode only): a thin crisp ring with a faint glow round each man's feet, in his side's colour (the HUD's
// red and blue): ours blue and theirs red whichever corner the player took (the user's rule, 2026-11-30: emblems.js sideHue),
// by corner in a battle only watched; so friend and foe can be told apart in a crowd. Off by default; the HUD's small
// toggle beside the sound button turns them on, and the choice is remembered.
// Cheap at any size of battle: one instanced quad a man, pooled to the fighter count, the ring drawn in its fragment shader.

/* global THREE */

import { P } from './body.js';
import { hslOf } from './armythemes.js';
import { GENERAL_MARK } from './generalmark.js';
import { sideHue } from './emblems.js';
import { onLangChange, t } from './i18n.js';

export const SIDE_RINGS = {
  on: false,
  storageKey: 'anatomical-warfare.sideRings.v1',
  // m over the floor (clear of its z-fighting), and how fast a ring fades in or out (per s).
  lift: 0.03,
  fade: 3,
  // The quad's half size and the ring's radius and line half-width (m): the ring about shoulder width.
  half: 0.5,
  radius: 0.34,
  line: 0.012,
  // How far (m) the ring is drawn nearer the eye, along its own ray (the same place on screen): enough to win over the grass
  // and the mud's clods round his feet, not enough to show through a man or a bank in front of it.
  pull: 0.35,
  // A man down still has his ring, fainter: he is still in the fight, but the eye goes first to the men standing.
  down: 0.6,
  // The lightness a side's colour is lifted to at least, to glow on a dark field.
  lightest: 0.58,
  // Under the open air's tone curve a full colour washes to white: drawn at this share of it, it keeps its hue.
  gain: 0.7,
};

/** Whether the rings belong in this fight at all: Battle Mode only (a set battle or the custom battle), not a story scene. */
export function ringsBelong(world, { filming = false } = {}) {
  return Boolean(world?.battleMode) && !world.stage && !filming;
}

/**
 * How strongly a man's ring is drawn (0 none, 1 full). None when he is out, hidden in an ambush (the ring would give the
 * ambush away), dormant or fled; fainter while he is down.
 */
export function ringStrength(fighter) {
  if (!fighter || fighter.state === 'out' || fighter.hidden || fighter.dormant || fighter.fled) return 0;
  return fighter.state === 'up' ? 1 : SIDE_RINGS.down;
}

/**
 * A side's ring colour as hex: the HUD's red or blue (generalmark.js GENERAL_MARK). With a side played (`us`, its corner)
 * ours is blue and theirs red, whichever corner the player took; with none (a battle watched), each its own corner's.
 */
export function ringHex(corner, us = null) {
  return GENERAL_MARK.colour[sideHue(corner, us)];
}

/** The remembered choice (false when nothing is stored, or storage is absent or blocked, as in a private window). */
export function loadRingsOn(storage = globalThis.localStorage) {
  try {
    return storage?.getItem(SIDE_RINGS.storageKey) === '1';
  } catch {
    return false;
  }
}

/** Remembers the choice; a blocked storage just forgets it. */
export function saveRingsOn(on, storage = globalThis.localStorage) {
  try {
    storage?.setItem(SIDE_RINGS.storageKey, on ? '1' : '0');
  } catch {
    // (Nothing to do: the toggle still works for this visit.)
  }
}

const RING_VERTEX = /* glsl */ `
attribute float ringAlpha;
varying vec2 vSpot;
varying vec3 vColour;
varying float vAlpha;
uniform float uHalf;
uniform float uPull;
void main() {
  vSpot = (uv * 2.0 - 1.0) * uHalf;
  vColour = instanceColor;
  vAlpha = ringAlpha;
  // Pulled toward the eye along its own ray (the same place on screen): it wins the depth test over the mud's clods and the
  // grass round his feet, a man or a bank in front of it still hides it.
  vec4 seen = viewMatrix * modelMatrix * instanceMatrix * vec4(position, 1.0);
  float far = length(seen.xyz);
  seen.xyz *= max(0.05, far - uPull) / far;
  gl_Position = projectionMatrix * seen;
}`;

const RING_FRAGMENT = /* glsl */ `
varying vec2 vSpot; varying vec3 vColour; varying float vAlpha;
uniform float uRadius;
uniform float uLine;
void main() {
  float r = length(vSpot);
  float d = abs(r - uRadius);
  // (Anti-aliased by the screen size of a pixel, so the line stays crisp near and far.)
  float aa = fwidth(r) * 1.2;
  float line = 1.0 - smoothstep(uLine - aa, uLine + aa, d);
  float glow = exp(-d * d / (0.04 * 0.04)) * 0.3;
  float alpha = max(line * 0.9, glow) * vAlpha;
  if (alpha < 0.003) discard;
  gl_FragColor = vec4(mix(vColour, vec3(1.0), line * 0.12), alpha);
}`;

/** A side's colour lifted to glow: its hue kept, saturated, its lightness SIDE_RINGS.lightest. */
function glowColour(hex) {
  const { hue, sat } = hslOf(hex);
  return new THREE.Color().setHSL(hue / 360, Math.max(sat, 0.9), SIDE_RINGS.lightest).multiplyScalar(SIDE_RINGS.gain);
}

/** The rings, in the view's scene: `update(world, { shown, floor, dt })` each frame. */
export function createSideRings(view) {
  const geometry = new THREE.PlaneGeometry(2 * SIDE_RINGS.half, 2 * SIDE_RINGS.half);
  geometry.rotateX(-Math.PI / 2);
  const material = new THREE.ShaderMaterial({
    uniforms: { uHalf: { value: SIDE_RINGS.half }, uPull: { value: SIDE_RINGS.pull }, uRadius: { value: SIDE_RINGS.radius }, uLine: { value: SIDE_RINGS.line } },
    extensions: { derivatives: true },
    vertexShader: RING_VERTEX,
    fragmentShader: RING_FRAGMENT,
    transparent: true,
    depthWrite: false,
    polygonOffset: true,
    polygonOffsetFactor: -2,
    polygonOffsetUnits: -2,
  });
  // (By the colour drawn, not the corner: sideHue picks which, ours blue and theirs red.)
  const colours = { red: glowColour(GENERAL_MARK.colour.red), blue: glowColour(GENERAL_MARK.colour.blue) };
  const matrix = new THREE.Matrix4();
  let mesh = null;
  let alphas = [];
  let worldSeen = null;

  // The pool: grown (never shrunk) to the battle's fighter count, so a big battle costs one draw call.
  const build = (count) => {
    if (mesh) {
      view.scene.remove(mesh);
      mesh.geometry.dispose();
    }
    const capacity = Math.max(64, count);
    const instanced = geometry.clone();
    instanced.setAttribute('ringAlpha', new THREE.InstancedBufferAttribute(new Float32Array(capacity), 1));
    mesh = new THREE.InstancedMesh(instanced, material, capacity);
    mesh.instanceColor = new THREE.InstancedBufferAttribute(new Float32Array(capacity * 3), 3);
    mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
    mesh.frustumCulled = false;
    mesh.renderOrder = 2;
    mesh.name = 'side-rings';
    mesh.count = 0;
    view.scene.add(mesh);
    alphas = new Array(capacity).fill(0);
  };

  return {
    /** `shown`: the rings are on and belong in this fight; `floor(x, z, y)` the drawn floor's height; `dt` the frame's s; `us` the corner played (null: watched). */
    update(world, { shown, floor, dt, us = null }) {
      if (!shown || !world) {
        if (mesh) mesh.visible = false;
        worldSeen = null;
        return;
      }
      const fighters = world.fighters;
      if (!mesh || fighters.length > mesh.instanceMatrix.count) build(fighters.length);
      // (A new fight, or the rings just turned on: each starts at his own strength, not faded in from the last fight's.)
      const fresh = world !== worldSeen;
      worldSeen = world;
      mesh.visible = true;
      const alpha = mesh.geometry.getAttribute('ringAlpha');
      const step = Math.min(1, SIDE_RINGS.fade * Math.max(dt, 1 / 60));
      for (let index = 0; index < fighters.length; index += 1) {
        const fighter = fighters[index];
        const target = ringStrength(fighter);
        alphas[index] = fresh ? target : alphas[index] + (target - alphas[index]) * step;
        const x = fighter.x[P.pelvis * 3];
        const y = fighter.x[P.pelvis * 3 + 1];
        const z = fighter.x[P.pelvis * 3 + 2];
        matrix.makeRotationY(fighter.yaw ?? 0).setPosition(x, floor(x, z, y) + SIDE_RINGS.lift, z);
        mesh.setMatrixAt(index, matrix);
        mesh.setColorAt(index, colours[sideHue(fighter.corner, us)]);
        alpha.array[index] = alphas[index];
      }
      mesh.count = fighters.length;
      mesh.instanceMatrix.needsUpdate = true;
      mesh.instanceColor.needsUpdate = true;
      alpha.needsUpdate = true;
    },
  };
}

// A line icon: a small figure standing in a ring.
const RING_ICON = '<svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"><circle cx="12" cy="5" r="2.2"/><path d="M12 8v7M8.5 11h7M12 15l-2.5 3.5M12 15l2.5 3.5"/><ellipse cx="12" cy="19.5" rx="8" ry="2.6"/></svg>';

/** The HUD's small toggle, by the sound button; `show(visible)` each frame (Battle Mode only). Loads and saves the choice. */
export function installRingToggle(parent, { storage = globalThis.localStorage } = {}) {
  SIDE_RINGS.on = loadRingsOn(storage);
  const button = document.createElement('button');
  button.type = 'button';
  button.id = 'rings-toggle';
  button.className = 'rings-toggle';
  button.hidden = true;
  button.innerHTML = RING_ICON;
  const draw = () => {
    button.setAttribute('aria-pressed', String(SIDE_RINGS.on));
    button.title = t(SIDE_RINGS.on ? 'fight.rings.hide' : 'fight.rings.show');
    button.setAttribute('aria-label', button.title);
  };
  button.addEventListener('click', (press) => {
    // (Not a tap on the fight under it.)
    press.stopPropagation();
    SIDE_RINGS.on = !SIDE_RINGS.on;
    saveRingsOn(SIDE_RINGS.on, storage);
    draw();
  });
  onLangChange(draw);
  draw();
  parent.append(button);
  return {
    button,
    show(visible) {
      if (button.hidden === !visible) return;
      button.hidden = !visible;
    },
  };
}
