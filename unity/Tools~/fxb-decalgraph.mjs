// Slice FX-B: the blood's URP decal shader graph (unity/Assets/Hacs/Viewer/Showcase/Fx/Blood/BloodDecal.shadergraph), made from URP's own
// Decal.shadergraph as the installed editor ships it (Base Map, Normal Map, Normal Blend) with one change: the decal also writes metallic,
// occlusion and smoothness (affectsMAOS) from a second map, "Mask Map" (R metallic, G occlusion, B smoothness, A how much of them), so wet blood
// is glossy and dries matt. Angle fade on. Node 22; the ids added are fixed, so the file is the same each run.
//
//   node unity/Tools~/fxb-decalgraph.mjs           writes the graph
//   node unity/Tools~/fxb-decalgraph.mjs --check   builds it again and compares (ignoring line endings; exit 1 if it differs)

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const SOURCE = 'C:/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Data/Resources/PackageManager/BuiltInPackages/com.unity.render-pipelines.universal/Shaders/Decal.shadergraph';
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Showcase', 'Fx', 'Blood', 'BloodDecal.shadergraph');

const text = readFileSync(SOURCE, 'utf8').replace(/\r\n/g, '\n');
const objects = text.split(/\n\n(?=\{)/).map((part) => JSON.parse(part));
const byId = new Map(objects.map((o) => [o.m_ObjectId, o]));
const graph = objects[0];
let next = 0;
const id = () => `fb${(++next).toString(16).padStart(30, '0')}`;
const clone = (o) => JSON.parse(JSON.stringify(o));
const add = (o) => { objects.push(o); byId.set(o.m_ObjectId, o); return o; };

// The mask map: a property, a node for it, a sampler of it (cloned from the base map's)
const baseProperty = objects.find((o) => o.m_Name === 'Base Map' && o.m_Type.endsWith('Texture2DShaderProperty'));
const mask = add(Object.assign(clone(baseProperty), { m_ObjectId: id(), m_Name: 'Mask Map', m_RefNameGeneratedByDisplayName: 'Mask Map', m_DefaultReferenceName: 'Mask_Map', m_Guid: { m_GuidSerialized: '6a0f3b1e-5c1d-4b7e-9d0a-fb0000000001' } }));
graph.m_Properties.push({ m_Id: mask.m_ObjectId });
objects.find((o) => o.m_Type.endsWith('CategoryData')).m_ChildObjectList.push({ m_Id: mask.m_ObjectId });
const baseNode = objects.find((o) => o.m_Type.endsWith('PropertyNode') && o.m_Property.m_Id === baseProperty.m_ObjectId);
const maskSlot = add(Object.assign(clone(byId.get(baseNode.m_Slots[0].m_Id)), { m_ObjectId: id(), m_DisplayName: 'Mask Map' }));
const maskNode = add(Object.assign(clone(baseNode), { m_ObjectId: id(), m_Slots: [{ m_Id: maskSlot.m_ObjectId }], m_Property: { m_Id: mask.m_ObjectId } }));
maskNode.m_DrawState.m_Position.y += 420;
const baseSampler = byId.get(graph.m_Edges.find((e) => e.m_OutputSlot.m_Node.m_Id === baseNode.m_ObjectId).m_InputSlot.m_Node.m_Id);
const sampler = add(clone(baseSampler));
sampler.m_ObjectId = id();
sampler.m_DrawState.m_Position.y += 420;
sampler.m_Slots = baseSampler.m_Slots.map((slot) => {
  const copy = add(Object.assign(clone(byId.get(slot.m_Id)), { m_ObjectId: id() }));
  return { m_Id: copy.m_ObjectId };
});
graph.m_Nodes.push({ m_Id: maskNode.m_ObjectId }, { m_Id: sampler.m_ObjectId });
const edge = (from, fromSlot, to, toSlot) => graph.m_Edges.push({ m_OutputSlot: { m_Node: { m_Id: from }, m_SlotId: fromSlot }, m_InputSlot: { m_Node: { m_Id: to }, m_SlotId: toSlot } });
edge(maskNode.m_ObjectId, 0, sampler.m_ObjectId, 1);

// The four blocks the decal's MAOS writes, each fed by a channel of the mask (the sampler's slots 4 R, 5 G, 6 B, 7 A)
const template = byId.get(graph.m_FragmentContext.m_Blocks.map((b) => byId.get(b.m_Id)).find((b) => b.m_SerializedDescriptor === 'SurfaceDescription.NormalAlpha').m_ObjectId);
for (const [name, display, channel, value] of [['Metallic', 'Metallic', 4, 0], ['Occlusion', 'Ambient Occlusion', 5, 1], ['Smoothness', 'Smoothness', 6, 0.5], ['MAOSAlpha', 'MAOS Alpha', 7, 1]]) {
  const slot = add(Object.assign(clone(byId.get(template.m_Slots[0].m_Id)), { m_ObjectId: id(), m_DisplayName: display, m_ShaderOutputName: name, m_Value: value, m_DefaultValue: value }));
  const block = add(Object.assign(clone(template), { m_ObjectId: id(), m_Name: `SurfaceDescription.${name}`, m_SerializedDescriptor: `SurfaceDescription.${name}`, m_Slots: [{ m_Id: slot.m_ObjectId }] }));
  graph.m_FragmentContext.m_Blocks.push({ m_Id: block.m_ObjectId });
  // (a block is a node of the graph as well as of its context)
  graph.m_Nodes.push({ m_Id: block.m_ObjectId });
  edge(sampler.m_ObjectId, channel, block.m_ObjectId, 0);
}
const sub = objects.find((o) => o.m_Type.endsWith('UniversalDecalSubTarget'));
sub.m_DecalData.affectsMAOS = true;
sub.m_DecalData.angleFade = true;

const out = objects.map((o) => JSON.stringify(o, null, 4)).join('\n\n') + '\n';
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === out;
  console.log(same ? 'BloodDecal.shadergraph: the same' : 'BloodDecal.shadergraph: DIFFERENT or missing');
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, out);
console.log(`wrote ${OUT}`);
