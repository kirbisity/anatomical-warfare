// A stand-in for the browser's WebAudio graph (slice V1-audio), so that the page's own sound engine (src/audio/engine.js) runs in Node
// unchanged: every node the engine builds is a plain record of its parameters and its connections, nothing is rendered. The engine's
// decisions (which take, when, how loud, through which chain) are then read off the records (cues.mjs). Only the graph is stood in for:
// the clock is the caller's (`advance`), a source's `onended` fires once the clock has passed its stop, as the browser's does, and a
// decoded take is a buffer of the real file's length with its first loud sample where the real decode has it (HacsAudioTakes.json).

/** An AudioParam: its value and the automation laid on it, in order. */
class Param {
  constructor(value) {
    this.value = value;
    this.events = [];
  }
  setValueAtTime(value, time) {
    this.events.push(['set', value, time]);
    this.value = value;
    return this;
  }
  setTargetAtTime(value, time, constant) {
    this.events.push(['target', value, time, constant]);
    return this;
  }
  linearRampToValueAtTime(value, time) {
    this.events.push(['linear', value, time]);
    return this;
  }
  exponentialRampToValueAtTime(value, time) {
    this.events.push(['exp', value, time]);
    return this;
  }
  cancelScheduledValues(time) {
    this.events.push(['cancel', time]);
    return this;
  }
  connect() {}
}

let nextId = 1;

class Node {
  constructor(ctx, kind, params = {}) {
    this.ctx = ctx;
    this.kind = kind;
    this.id = nextId++;
    this.connections = [];
    for (const [name, value] of Object.entries(params)) this[name] = new Param(value);
  }
  connect(destination) {
    this.connections.push(destination);
    return destination;
  }
  disconnect() {}
}

class Source extends Node {
  constructor(ctx, kind, params) {
    super(ctx, kind, params);
    this.startAt = null;
    this.stopAt = Infinity;
    this.onended = null;
    this.ended = false;
  }
  start(when = 0, offset = 0) {
    this.startAt = when;
    this.offset = offset;
    this.ctx.started.push(this);
    this.ctx.onStart?.(this);
  }
  stop(when = 0) {
    this.stopAt = Math.min(this.stopAt, when);
  }
}

/** A decoded buffer: `name` the file, `length` samples at `sampleRate`; channel 0 is silent but for its first loud sample (`first`), or level at `rms` throughout (a loop). */
class Buffer {
  constructor(channels, length, sampleRate, { name = null, first = null, rms = null } = {}) {
    this.numberOfChannels = channels;
    this.length = length;
    this.sampleRate = sampleRate;
    this.duration = length / sampleRate;
    this.name = name;
    this.first = first;
    this.rms = rms;
    this.data = name ? null : Array.from({ length: channels }, () => new Float32Array(length));
  }
  getChannelData(channel) {
    if (this.data) return this.data[channel];
    // (A take's channel made when asked and not kept: the bank reads it once for its transient, a loop's once for its level.)
    const data = new Float32Array(this.length);
    if (this.rms !== null) data.fill(this.rms);
    else if (this.first !== null && this.first < this.length) data[this.first] = 1;
    return data;
  }
}

/** A context: `takes` is HacsAudioTakes.json's table (name → { length, first, rms? }) at `sampleRate`. */
export class FakeAudioContext {
  constructor({ sampleRate = 48000, takes = {}, loaded = () => {} } = {}) {
    this.sampleRate = sampleRate;
    this.currentTime = 0;
    this.state = 'suspended';
    this.onstatechange = null;
    this.started = [];
    this.takes = takes;
    this.loaded = loaded;
    this.destination = new Node(this, 'destination');
    const listener = {};
    for (const name of ['positionX', 'positionY', 'positionZ', 'forwardX', 'forwardY', 'forwardZ', 'upX', 'upY', 'upZ']) listener[name] = new Param(0);
    this.listener = listener;
  }
  resume() {
    this.state = 'running';
    return Promise.resolve();
  }
  close() {
    this.state = 'closed';
    return Promise.resolve();
  }
  createGain() { return new Node(this, 'gain', { gain: 1 }); }
  createBiquadFilter() { const node = new Node(this, 'biquad', { frequency: 350, Q: 1, gain: 0, detune: 0 }); node.type = 'lowpass'; return node; }
  createStereoPanner() { return new Node(this, 'stereo', { pan: 0 }); }
  createPanner() { return new Node(this, 'panner', { positionX: 0, positionY: 0, positionZ: 0, orientationX: 1, orientationY: 0, orientationZ: 0 }); }
  createConvolver() { const node = new Node(this, 'convolver'); node.buffer = null; node.normalize = true; return node; }
  createDelay() { return new Node(this, 'delay', { delayTime: 0 }); }
  createDynamicsCompressor() { return new Node(this, 'compressor', { threshold: -24, knee: 30, ratio: 12, attack: 0.003, release: 0.25 }); }
  createChannelMerger() { return new Node(this, 'merger'); }
  createChannelSplitter() { return new Node(this, 'splitter'); }
  createWaveShaper() { const node = new Node(this, 'shaper'); node.curve = null; return node; }
  createPeriodicWave() { return {}; }
  createBuffer(channels, length, sampleRate) { return new Buffer(channels, length, sampleRate); }
  createBufferSource() {
    const node = new Source(this, 'buffer', { playbackRate: 1, detune: 0 });
    node.buffer = null;
    node.loop = false;
    node.loopStart = 0;
    node.loopEnd = 0;
    return node;
  }
  createOscillator() { const node = new Source(this, 'oscillator', { frequency: 440, detune: 0 }); node.type = 'sine'; node.setPeriodicWave = () => {}; return node; }
  createConstantSource() { return new Source(this, 'constant', { offset: 1 }); }
  decodeAudioData(bytes) {
    // (A take fetched by name (cues.mjs fetch), else embedded bytes: a music sting, whose length is not wanted here.)
    const name = bytes?.take ?? null;
    const take = name ? this.takes[name] : null;
    if (name && !take) return Promise.reject(new Error(`no take ${name} in HacsAudioTakes.json`));
    const buffer = take ? new Buffer(take.channels ?? 1, take.length, this.sampleRate, { name, first: take.first, rms: take.rms ?? null }) : new Buffer(1, Math.round(13 * this.sampleRate), this.sampleRate, { name: 'embedded', first: 0 });
    this.loaded(name);
    return Promise.resolve(buffer);
  }
  /** The clock moved on to `time`: every source stopped by then ends, in the order of their stops (then of their starts), as the browser tells it. */
  advance(time) {
    this.currentTime = time;
    const due = this.started.filter((source) => !source.ended && source.stopAt <= time);
    due.sort((a, b) => a.stopAt - b.stopAt);
    for (const source of due) {
      source.ended = true;
      source.onended?.();
    }
    if (due.length) this.started = this.started.filter((source) => !source.ended);
  }
}

export { Buffer as FakeBuffer, Node as FakeNode, Param as FakeParam, Source as FakeSource };
