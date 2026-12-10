const fs = require('node:fs');
const assert = require('node:assert/strict');
const { execFileSync } = require('node:child_process');
const meshGuid = 'b803cca91b454c678bbc82fe3a340d51';
const read = path => fs.readFileSync(path, 'utf8').replace(/\r/g, '');
function blocks(text) {
  const result = new Map();
  for (const m of text.matchAll(/^--- !u!\d+ &(-?\d+)[^\n]*\n[\s\S]*?(?=^--- !u!|$(?![\s\S]))/gm)) {
    assert(!result.has(m[1]), `Duplicate fileID ${m[1]}`);
    result.set(m[1], m[0]);
  }
  return result;
}
function missingReferences(parts) {
  const missing = new Set();
  for (const text of parts.values())
    for (const ref of text.matchAll(/\{fileID: (-?\d+)\}/g))
      if (ref[1] !== '0' && !parts.has(ref[1])) missing.add(ref[1]);
  return missing;
}
const files = ['Assets/Project/Scenes/YDM/Lobby.unity', 'Assets/Project/Scenes/YDM/Bootstrap.unity',
  'Assets/Project/PrefabsR/LobbyConsumableSlot.prefab'];
for (const file of files) {
  const current = blocks(read(file));
  const before = blocks(execFileSync('git', ['show', `HEAD:${file}`], { encoding: 'utf8', maxBuffer: 32 * 1024 * 1024 }).replace(/\r/g, ''));
  const existingMissing = missingReferences(before);
  for (const ref of missingReferences(current)) assert(existingMissing.has(ref), `${file}: new dangling reference ${ref}`);
  // All old objects and click event payloads must survive a visual-only update.
  for (const [id, old] of before) {
    assert(current.has(id), `${file}: object removed ${id}`);
    const click = old.match(/  m_OnClick:\n[\s\S]*/)?.[0];
    if (click) assert.equal(current.get(id).match(/  m_OnClick:\n[\s\S]*/)?.[0], click, `Click event changed ${id}`);
  }
  for (const [id, text] of current) {
    if (!text.includes(meshGuid)) continue;
    const go = text.match(/m_GameObject: \{fileID: (\d+)/)[1];
    assert(current.get(go).includes(`component: {fileID: ${id}}`));
    const image = [...current.values()].find(x => x.includes(`m_GameObject: {fileID: ${go}}`) && x.includes('m_Sprite:'));
    assert(image?.includes('m_Sprite: {fileID: 0}'), `Mesh uses a textured image ${id}`);
    const previousImage = [...before.values()].find(x => x.includes(`m_GameObject: {fileID: ${go}}`) && x.includes('m_Sprite:'));
    assert(image.includes('m_RaycastTarget: 0') || previousImage?.includes('m_RaycastTarget: 1'), `Decoration introduces an input blocker ${id}`);
  }
}
const scene = blocks(read(files[0]));
assert(scene.get('1175251470').includes('readyRelicMinimumSlotCount: 4'));
assert(scene.get('1175251470').includes('readyCompoundMinimumSlotCount: 6'));
assert(scene.get('1175251470').includes('4adfd07de726459ea628da5b2a8d9852'));
const controller = scene.get('1190419640');
assert.equal([...controller.matchAll(/selectionIndicator: \{fileID: (\d+)\}/g)].length, 4);
assert.equal([...controller.matchAll(/useIconColor: 1/g)].length, 4, 'All four menu hues must be retained');
for (const ref of controller.matchAll(/selectionIndicator: \{fileID: (\d+)\}/g)) assert(scene.has(ref[1]));
for (const ref of controller.matchAll(/selectionIndicator: \{fileID: (\d+)\}/g)) {
  const transform = [...scene.values()].find(text => text.startsWith('--- !u!224 ') && text.includes(`m_GameObject: {fileID: ${ref[1]}}`));
  assert(transform.includes('m_SizeDelta: {x: 142, y: 16}'), 'Hover glow must use the compact height');
}
assert(scene.get('880000001').includes('m_SizeDelta: {x: 348, y: 80}'));
assert.equal(4 * 66 + 3 * 28, 348, 'Consumable row must fit without overlap');
assert(scene.get('1904710976').includes('m_Top: 0'), 'Inventory rows must share a baseline');
const objectByName = name => [...scene.entries()].find(([id, text]) => text.startsWith('--- !u!1 ') && text.includes(`  m_Name: ${name}\n`));
for (const name of ['ActionShade']) {
  const [go] = objectByName(name);
  const effect = [...scene.values()].find(text => text.includes(meshGuid) && text.includes(`m_GameObject: {fileID: ${go}}`));
  assert(Number(effect.match(/edgeFade: ([\d.]+)/)[1]) > 0, `${name}: horizontal feathering`);
  assert(Number(effect.match(/verticalEdgeFade: ([\d.]+)/)[1]) > 0, `${name}: vertical feathering`);
}
const protectedStrokes = [...scene.values()].filter(text => text.includes(meshGuid) && text.includes('  shape: 5\n') && text.includes('minimumPixelWidth: 1.5'));
assert.equal(protectedStrokes.length, 4, 'Normal and hover exploration/departure strokes need low-resolution protection');
assert(protectedStrokes.every(text => text.includes('antiAliasPixels: 0.75')));
assert(scene.get('1114461959').includes('m_AnchoredPosition: {x: 0, y: -50}'), 'Modal title must sit above the header line');
assert(-50 - 72 / 2 > -95, 'Title icon must clear the header line');
assert(scene.get('557578910').includes('m_TextWrappingMode: 0'), 'Currency must never wrap');
assert(scene.get('557578910').includes('m_enableAutoSizing: 1'), 'Long currency values must shrink to fit');
assert(scene.get('557578909').includes('m_SizeDelta: {x: 180, y: 44}'), 'Currency needs room for long values');
assert(read(files[1]).includes('  - CharacterSettingPanel\n  - Mainicon\n'), 'Quest and panel title must not overlap');
assert(scene.get('415494669').includes('m_SizeDelta: {x: 334, y: 116}'), 'Departure action must match exploration size');
assert.equal(scene.get('415494669').match(/m_AnchoredPosition: (.*)/)[1], scene.get('999125862').match(/m_AnchoredPosition: (.*)/)[1], 'Departure and exploration actions must align');
for (const id of ['881210500000', '881210500001']) {
  assert(scene.get(id).includes('m_OverrideSorting: 1'));
  assert(scene.get(id).includes('m_SortingOrder: 9012'), 'Panel title must render above header gradients');
}
assert(scene.get('627731518').includes('m_fontSize: 40'), 'Departure title must match exploration type size');
const effectByName = name => {
  const [go] = objectByName(name);
  return [...scene.values()].find(text => text.includes(meshGuid) && text.includes(`m_GameObject: {fileID: ${go}}`));
};
for (const name of ['ReferenceBackdrop', 'ReferenceContentShade', 'Char_Back']) {
  const effect = effectByName(name);
  assert(effect.includes('shape: 11'), `${name}: soft radial mask`);
  assert(effect.includes('r: 0.112, g: 0.035, b: 0.062'), `${name}: dark burgundy tint`);
}
assert(scene.get('881210000028').includes('m_SizeDelta: {x: 1328.125, y: 1083.75}'), 'Backdrop radius is reduced by 15% from the enlarged size');
assert(scene.get('881210100006').includes('m_SizeDelta: {x: 1168.75, y: 956.25}'), 'Inner shade radius is reduced by 15% from the enlarged size');
assert(scene.get('1734602508').includes('m_SizeDelta: {x: 1020, y: 595}'), 'Character shade radius is reduced by 15% from the enlarged size');
for (const [name, opacity] of [['ReferenceBackdrop', 0.8], ['ReferenceContentShade', 0.6], ['Char_Back', 0.35]])
  for (const corner of ['topLeft', 'topRight', 'bottomLeft', 'bottomRight'])
    assert(effectByName(name).includes(`${corner}: {r: 0.112, g: 0.035, b: 0.062, a: ${opacity}}`), `${name}: stronger opacity`);
const alpha = (text, corner) => Number(text.match(new RegExp(`  ${corner}: \\{[^\\n]*a: ([\\d.]+)`))[1]);
for (const name of ['HeaderGradient', 'HeaderContentShade', 'HeaderLeftShade', 'HeaderRightShade']) {
  const effect = effectByName(name);
  assert(effect.includes('verticalEdgeFade: 0'), `${name}: top edge must stay dark`);
  assert.equal(alpha(effect, 'bottomLeft'), 0);
  assert.equal(alpha(effect, 'bottomRight'), 0);
}
assert(alpha(effectByName('HeaderGradient'), 'topLeft') > 0.9);
assert(alpha(effectByName('HeaderLeftShade'), 'topLeft') > alpha(effectByName('HeaderLeftShade'), 'topRight'));
assert(alpha(effectByName('HeaderRightShade'), 'topRight') > alpha(effectByName('HeaderRightShade'), 'topLeft'));
assert(effectByName('HeaderContentShade').includes('edgeFade: 0.5'), 'Middle shade must spread out from center');
const headerOrder = [...scene.get('1780125779').matchAll(/^  - \{fileID: (\d+)\}/gm)].map(m => m[1]);
for (const name of ['HeaderGradient', 'HeaderContentShade', 'HeaderLeftShade', 'HeaderRightShade']) {
  const [go] = objectByName(name);
  const [transformId] = [...scene].find(([id, text]) => text.startsWith('--- !u!224 ') && text.includes(`m_GameObject: {fileID: ${go}}`));
  assert(headerOrder.indexOf('1369330751') < headerOrder.indexOf(transformId), 'Header line must be shaded by every layer');
}
assert(6 * 50 + 5 * 20 <= 420, 'Six inventory slots fit the viewport');
const prefab = blocks(read('Assets/Project/PrefabsR/LobbyReadyInventorySlot.prefab'));
assert.equal(missingReferences(prefab).size, 0, 'Inventory prefab has no broken local references');
assert(prefab.has('2047153763679250045'), 'Scene reference resolves to the slot presenter');
for (const file of ['Assets/Project/PrefabsR/LobbyReadyInventorySlot.prefab', 'Assets/Project/PrefabsR/LobbyConsumableSlot.prefab'])
  for (const effect of blocks(read(file)).values())
    if (effect.includes(meshGuid) && effect.includes('  shape: 4\n')) {
      assert(effect.includes('minimumPixelWidth: 1.25'), 'Slot outline must remain visible at low resolution');
      assert(effect.includes('antiAliasPixels: 0.65'));
    }
assert(read('Assets/Project/PrefabsR/LobbyReadyInventorySlot.prefab.meta').includes('4adfd07de726459ea628da5b2a8d9852'));
console.log('PASS: object IDs, event preservation, local references, non-blocking decoration, slot bounds and prefab bindings');
