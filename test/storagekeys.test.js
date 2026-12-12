import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { migrateStorageKeys, STORAGE_KEYS } from '../src/storagekeys.js';
import { FIGHTER_KIND, SETUP_KIND, isFighterKind, isSetupKind } from '../src/filekinds.js';
import { fighterFile, normaliseInputs } from '../src/body.js';

function fakeStorage(start = {}) {
  const map = new Map(Object.entries(start));
  return {
    map,
    get length() { return map.size; },
    key: (i) => [...map.keys()][i] ?? null,
    getItem: (k) => (map.has(k) ? map.get(k) : null),
    setItem: (k, v) => { map.set(k, String(v)); },
  };
}
const oldOf = (key) => `gladiator${key.slice('anatomical-warfare'.length)}`;

test('there are seventeen keys, all under the new name', () => {
  assert.equal(STORAGE_KEYS.length, 17);
  assert.equal(new Set(STORAGE_KEYS).size, 17);
  for (const key of STORAGE_KEYS) assert.ok(key.startsWith('anatomical-warfare.'), key);
});

test('every key the source spells is listed, and no old one is left in src', () => {
  const found = new Set();
  const walk = (dir) => {
    for (const entry of readdirSync(dir, { withFileTypes: true })) {
      const path = join(dir, entry.name);
      if (entry.isDirectory()) walk(path);
      else if (/\.js$/.test(entry.name) && entry.name !== 'storagekeys.js') {
        const text = readFileSync(path, 'utf8');
        for (const m of text.matchAll(/['"`](anatomical-warfare\.[A-Za-z0-9.]+)['"`]/g)) found.add(m[1]);
        assert.ok(!/['"]gladiator\.[a-zA-Z]/.test(text), `${path} names an old key`);
      }
    }
  };
  walk('src');
  for (const key of found) assert.ok(STORAGE_KEYS.includes(key), `${key} is not listed`);
  for (const key of STORAGE_KEYS) assert.ok(found.has(key), `${key} is listed but nothing uses it`);
});

test('an old value is copied to the new key and the old one stays', () => {
  const storage = fakeStorage(Object.fromEntries(STORAGE_KEYS.map((key, i) => [oldOf(key), `v${i}`])));
  assert.equal(migrateStorageKeys(storage), 17);
  STORAGE_KEYS.forEach((key, i) => {
    assert.equal(storage.getItem(key), `v${i}`);
    assert.equal(storage.getItem(oldOf(key)), `v${i}`);
  });
});

test('a value already under the new key is never overwritten', () => {
  const storage = fakeStorage({ 'gladiator.lang': 'en', 'anatomical-warfare.lang': 'zh', 'gladiator.quality': 'low' });
  assert.equal(migrateStorageKeys(storage), 1);
  assert.equal(storage.getItem('anatomical-warfare.lang'), 'zh');
  assert.equal(storage.getItem('anatomical-warfare.quality'), 'low');
});

test('it runs twice harmlessly', () => {
  const storage = fakeStorage({ 'gladiator.lang': 'zh' });
  assert.equal(migrateStorageKeys(storage), 1);
  const after = [...storage.map];
  assert.equal(migrateStorageKeys(storage), 0);
  assert.deepEqual([...storage.map], after);
});

test('the Last Stand board and squad, kept by mode, come across too', () => {
  const storage = fakeStorage({ 'gladiator/laststand-board/samurai': '[1]', 'gladiator/laststand-squad/knight': '[2]' });
  assert.equal(migrateStorageKeys(storage), 2);
  assert.equal(storage.getItem('anatomical-warfare/laststand-board/samurai'), '[1]');
  assert.equal(storage.getItem('anatomical-warfare/laststand-squad/knight'), '[2]');
});

test('a storage that throws, or none, is shrugged off', () => {
  const broken = { get length() { throw new Error('no'); }, key() {}, getItem() { throw new Error('no'); }, setItem() {} };
  assert.equal(migrateStorageKeys(broken), 0);
  assert.equal(migrateStorageKeys(undefined), 0);
});

test('files are written under the new kind and read under all three', () => {
  assert.equal(fighterFile(normaliseInputs({})).kind, FIGHTER_KIND);
  assert.equal(FIGHTER_KIND, 'anatomical-warfare/fighter');
  assert.equal(SETUP_KIND, 'anatomical-warfare/setup');
  for (const kind of ['anatomical-warfare/fighter', 'gladiator/fighter', 'boxer-simulator/fighter']) assert.ok(isFighterKind(kind), kind);
  for (const kind of ['anatomical-warfare/setup', 'gladiator/setup', 'boxer-simulator/setup']) assert.ok(isSetupKind(kind), kind);
  assert.ok(!isFighterKind('gladiator/setup') && !isSetupKind('gladiator/fighter') && !isFighterKind(undefined));
});
