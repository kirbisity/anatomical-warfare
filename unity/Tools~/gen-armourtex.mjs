// The armour tile and cloth atlas textures of the lofted armour (slice G4-W1c): node unity/Tools~/gen-armourtex.mjs [--check] [--all]
//   src/detailmaps-data.js (DETAIL_MAP_DATA: each armour tile's `albedo` (RGB, A the first lace mask), `normal` (RGB tangent space, OpenGL; A the
//   second mask) and `orm` (occlusion, roughness, metalness) as base64 WebP) and src/clothmaps-data.js (CLOTH_MAP_DATA: the atlas as one WebP)
//   -> Assets/Hacs/Viewer/Resources/Armour/<name>.png (+ .meta: repeat wrap, trilinear, 8x aniso; linear (not sRGB) for the normal and ORM maps),
//   plus tiles.json: each tile's `mean` colour and size (what the page's stand-in texture is made of).
// The WebP is decoded by Windows' own codec (the Microsoft WebP Image Extension) through unity/Tools~/decode-webp.ps1 (WIC, no downloads).
// `--check` decodes again and fails unless every committed file is byte-equal. Without `--all` only the tiles the duel's two men wear are made (plate,
// fluted, harnessEdge, mail, yokohagi, sugake, kozane: TILES below); `--all` makes every armour tile (the ground tiles are never made).
// A decoded pixel can differ from Chrome's in the last bit (two WebP decoders): a look difference, not a geometry one.
import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';

const root = join(import.meta.dirname, '..', '..');
const CHECK = process.argv.includes('--check');
const ALL = process.argv.includes('--all');
const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Resources', 'Armour');
const TILES = ['plate', 'fluted', 'harnessEdge', 'mail', 'yokohagi', 'sugake', 'kozane'];
// (The cloth atlas is data too: normal RG, shade B, roughness A, read linear as the page loads it.)
const LINEAR = new Set(['normal', 'orm', 'atlas']);

const { DETAIL_MAP_DATA } = await import(pathToFileURL(join(root, 'src', 'detailmaps-data.js')).href);
const { CLOTH_MAP_DATA } = await import(pathToFileURL(join(root, 'src', 'clothmaps-data.js')).href);

const names = (ALL ? Object.keys(DETAIL_MAP_DATA).filter((name) => DETAIL_MAP_DATA[name].kind === 'armour') : TILES);
const work = mkdtempSync(join(tmpdir(), 'hacs-armourtex-'));
const webp = join(work, 'in');
const png = join(work, 'out');
mkdirSync(webp);
for (const name of names) {
  const data = DETAIL_MAP_DATA[name];
  if (!data || data.kind !== 'armour') throw new Error(`no armour tile ${name}`);
  for (const map of ['albedo', 'normal', 'orm']) writeFileSync(join(webp, `tile-${name}-${map}.webp`), Buffer.from(data[map], 'base64'));
}
writeFileSync(join(webp, 'cloth-atlas.webp'), Buffer.from(CLOTH_MAP_DATA.atlas, 'base64'));
execFileSync('powershell', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', join(root, 'unity', 'Tools~', 'decode-webp.ps1'), '-From', webp, '-To', png], { stdio: 'inherit' });

/** The tiles' means and sizes, and the cloth atlas's layout (what the viewer reads beside the pictures). */
const info = {
  note: 'unity/Tools~/gen-armourtex.mjs: the armour tiles (src/detailmaps-data.js) and the cloth atlas (src/clothmaps-data.js) as the Windows WebP codec decodes them',
  tiles: Object.fromEntries(names.map((name) => [name, { size: DETAIL_MAP_DATA[name].size, mean: DETAIL_MAP_DATA[name].mean }])),
  cloth: { families: CLOTH_MAP_DATA.families, size: CLOTH_MAP_DATA.size, grid: CLOTH_MAP_DATA.grid, cell: CLOTH_MAP_DATA.cell, pad: CLOTH_MAP_DATA.pad, means: CLOTH_MAP_DATA.means },
};

// Tiles in tiles.json that this bake does not make (the MacBook's armourtex-mac.mjs adds its own) are kept as they are, after this bake's.
const tilesPath = join(OUT, 'tiles.json');
if (existsSync(tilesPath)) {
  const kept = JSON.parse(readFileSync(tilesPath, 'utf8')).tiles ?? {};
  for (const [name, tile] of Object.entries(kept)) if (!(name in info.tiles)) info.tiles[name] = tile;
}

const guid = (path) => createHash('md5').update(`hacs-armourtex/${path}`).digest('hex');
// The iPhone's override (mac/iphone, IosTextureImport): ASTC (format 48) at most 1024, as every armour texture on the phone.
const IOS = `  - serializedVersion: 4
    buildTarget: iOS
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: 48
    textureCompression: 2
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 1
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
`;
// Empty keys carry Unity's trailing space, as Unity writes them, so an import leaves the file as it is.
const meta = (name) => {
  const linear = LINEAR.has(name.split('-').at(-1)) ? 0 : 1;
  const sizeLimit = 2048;
  const platform = (target) => `  - serializedVersion: 4
    buildTarget: ${target}
    maxTextureSize: ${sizeLimit}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
`;
  return `fileFormatVersion: 2
guid: ${guid(name)}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: ${linear}
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: ${sizeLimit}
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 8
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {x: 0.5, y: 0.5}
  spritePixelsToUnits: 100
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 0
  spriteTessellationMethod: 0
  spriteTessellationDetail: -1
  spriteGeometrySubdivision: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: ${sizeLimit}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
${platform('Standalone')}${IOS}${platform('WebGL')}  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
`;
};

const files = new Map();
for (const file of readdirSync(png).sort()) {
  const name = file.replace(/\.png$/, '');
  files.set(`${name}.png`, readFileSync(join(png, file)));
  files.set(`${name}.png.meta`, Buffer.from(meta(name)));
}
files.set('tiles.json', Buffer.from(`${JSON.stringify(info)}\n`));
rmSync(work, { recursive: true, force: true });

const same = (a, b) => a.length === b.length && a.equals(b);
const norm = (name, bytes) => (name.endsWith('.meta') || name.endsWith('.json') ? Buffer.from(bytes.toString('utf8').replace(/\r\n/g, '\n')) : bytes);
if (CHECK) {
  let bad = 0;
  for (const [name, bytes] of files) {
    const path = join(OUT, name);
    if (!existsSync(path) || !same(norm(name, readFileSync(path)), norm(name, bytes))) {
      console.error(`gen-armourtex.mjs --check: ${name} is missing or differs`);
      bad += 1;
    }
  }
  console.log(bad ? `${bad} of ${files.size} files differ` : `${files.size} files up to date`);
  process.exit(bad ? 1 : 0);
}
mkdirSync(OUT, { recursive: true });
let total = 0;
for (const [name, bytes] of files) {
  writeFileSync(join(OUT, name), bytes);
  total += bytes.length;
}
console.log(`wrote ${files.size} files (${(total / 1048576).toFixed(1)} MB) to ${OUT}`);
