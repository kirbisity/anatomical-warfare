// The live sidecar's wire (slice LS1; PROTOCOL.md beside this file says every field): packets on stdio, each
//   u32 length (of what follows), u8 kind, payload (length - 1 bytes), little-endian.
// Kinds 0x01-0x7f go in (Unity to the sidecar), 0x80-0xff come out. This module is the framing and the packet kinds, shared by the sidecar
// (livesim.mjs) and its headless driver (live-check.mjs); the C# side (LS2, LiveSim) mirrors it.

import { Writer } from '../hrpl.mjs';

/** 1. LS4 added the keys form of a tick, the player and banner packets and the key map at the end of hello, all of which a reader of LS1's ignores (an unknown packet kind is skipped, a hello's tail unread): the version stays. */
export const PROTOCOL_VERSION = 1;

/** Unity to the sidecar. */
export const IN = { start: 0x01, tick: 0x02, stop: 0x03 };
/** The sidecar to Unity. */
export const OUT = { hello: 0x81, ready: 0x82, header: 0x83, table: 0x84, frame: 0x85, events: 0x86, wounds: 0x87, status: 0x88, recording: 0x89, player: 0x8a, banner: 0x8b, feel: 0x8c, look: 0x8e, error: 0x8f };
/** A table packet's table. */
export const TABLE = { weapon: 0, shield: 1, kind: 2, text: 3 };
/** tick flags. */
export const TICK_FLAG = { keyframe: 1, whole: 2 };
/** frame flags. */
export const FRAME_FLAG = { keyframe: 1 };
/** wounds flags. */
export const WOUNDS_FLAG = { start: 1 };
/** status flags. */
export const STATUS_FLAG = { cut: 1, verdict: 2 };
/** status: a fighter's flags. */
export const MAN_FLAG = { player: 1, panicked: 2, dazed: 4, reeling: 8, bleedingFast: 16 };
/** player: its flags (the follow camera's input and the HUD's), and its more flags (the buttons a key would press). */
export const PLAYER_FLAG = { down: 1, running: 2, moving: 4, locked: 8, walking: 16, crawling: 32, guard: 64, aimBody: 128 };
export const PLAYER_MORE = { art: 1, swap: 2, jump: 4, stepOut: 8, deflects: 16 };
/** status: the verdict's winner. */
export const WINNER = { none: 0, red: 1, blue: 2, draw: 3 };

const utf8 = new TextEncoder();
const fromUtf8 = new TextDecoder();

/** A packet started in `out` (its length patched by `end`): returns where it starts. */
export function begin(out, kind) {
  const at = out.at;
  out.u32(0);
  out.u8(kind);
  return at;
}

/** The packet begun at `at` closed: its length written. */
export function end(out, at) {
  out.view.setUint32(at, out.at - at - 4, true);
}

/** A whole packet of `kind` whose payload is `text` as UTF-8 (JSON, an error's text). */
export function textPacket(out, kind, text) {
  const at = begin(out, kind);
  out.bytes(utf8.encode(text));
  end(out, at);
}

/** A tick packet (the driver's, and what LS2 writes): dt, speed, realNow, flags, then the JSON of { command, orders, actions } if any. */
export function tickPacket(out, { dt, speed = 1, realNow = 0, flags = 0, json = null }) {
  const at = begin(out, IN.tick);
  out.f64(dt);
  out.f64(speed);
  out.f64(realNow);
  out.u8(flags);
  if (json) out.bytes(utf8.encode(JSON.stringify(json)));
  end(out, at);
}

/**
 * A reader of a byte stream into packets: `push(chunk)` (a Uint8Array) calls `onPacket(kind, payload)` for every whole packet in order
 * (`payload` a view valid only during the call).
 */
export function packetReader(onPacket) {
  let held = new Uint8Array(1 << 16);
  let length = 0;
  return {
    push(chunk) {
      if (length + chunk.length > held.length) {
        const next = new Uint8Array(Math.max(held.length * 2, length + chunk.length));
        next.set(held.subarray(0, length));
        held = next;
      }
      held.set(chunk, length);
      length += chunk.length;
      let at = 0;
      const view = new DataView(held.buffer, held.byteOffset);
      while (length - at >= 4) {
        const size = view.getUint32(at, true);
        if (size < 1) throw new Error(`live: a packet of length ${size}`);
        if (length - at - 4 < size) break;
        onPacket(held[at + 4], held.subarray(at + 5, at + 4 + size));
        at += 4 + size;
      }
      if (at) {
        held.copyWithin(0, at, length);
        length -= at;
      }
    },
    get pending() { return length; },
  };
}

export const textOf = (payload) => fromUtf8.decode(payload);

/** A little-endian cursor over a payload (the driver's decoding; the C# reader's twin). */
export class Cursor {
  constructor(bytes, at = 0) {
    this.bytes = bytes;
    this.view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
    this.at = at;
  }
  u8() { return this.view.getUint8(this.at++); }
  i8() { return this.view.getInt8(this.at++); }
  u16() { const v = this.view.getUint16(this.at, true); this.at += 2; return v; }
  i16() { const v = this.view.getInt16(this.at, true); this.at += 2; return v; }
  u32() { const v = this.view.getUint32(this.at, true); this.at += 4; return v; }
  i32() { const v = this.view.getInt32(this.at, true); this.at += 4; return v; }
  f32() { const v = this.view.getFloat32(this.at, true); this.at += 4; return v; }
  f64() { const v = this.view.getFloat64(this.at, true); this.at += 8; return v; }
  str() { const n = this.u8(); const s = fromUtf8.decode(this.bytes.subarray(this.at, this.at + n)); this.at += n; return s; }
  take(n) { const b = this.bytes.subarray(this.at, this.at + n); this.at += n; return b; }
  rest() { return this.take(this.bytes.length - this.at); }
  get left() { return this.bytes.length - this.at; }
}

export { Writer };
