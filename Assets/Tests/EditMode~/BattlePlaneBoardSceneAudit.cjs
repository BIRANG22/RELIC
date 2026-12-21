// Run from repository root: node Assets/Tests/EditMode~/BattlePlaneBoardSceneAudit.cjs
const fs = require('fs');
const cp = require('child_process');
const assert = require('assert/strict');
const read = p => fs.readFileSync(p, 'utf8').replace(/\r\n/g, '\n');
function blocks(s) {
    const matches = [...s.matchAll(/^--- !u!(\d+) &(\d+)[\s\S]*?(?=^--- !u!|$(?![\s\S]))/gm)];
    const result = new Map(matches.map(m => [m[2], m[0]]));
    assert.equal(result.size, matches.length, 'Duplicate Unity fileID');
    return result;
}
const boardGuid = read('Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Grid/BattleBoardPresentation.cs.meta').match(/guid: (\w+)/)[1];
for (const scene of ['Battle', 'DebugBattle']) {
    const path = `Assets/Project/Scenes/YDM/${scene}.unity`;
    const sceneBlocks = blocks(read(path));
    const original = blocks(cp.execFileSync('git', ['show', 'HEAD:' + path], { encoding: 'utf8', maxBuffer: 32 * 1024 * 1024 }).replace(/\r\n/g, '\n'));
    const board = [...sceneBlocks.values()].find(b => b.includes('guid: ' + boardGuid));
    assert.ok(board.includes('usePlaneBoard: 1'));
    const cells = [...board.split('  planeCells:')[1].split('  cellSize:')[0].matchAll(/fileID: (\d+)/g)].map(m => m[1]);
    assert.equal(cells.length, 35);
    assert.equal(new Set(cells).size, 35);
    const root = board.match(/boardRoot: \{fileID: (\d+)/)[1];
    const rootBlock = sceneBlocks.get(root);
    const rootGo = rootBlock.match(/m_GameObject: \{fileID: (\d+)/)[1];
    assert.ok(sceneBlocks.get(rootGo).includes('m_IsActive: 1'), 'Plane grid is authored active');
    const manager = sceneBlocks.get('124704205');
    assert.ok(manager.includes('boardPresentation: {fileID: 880141400003}'));
    const debug = scene === 'DebugBattle';
    const pitch = debug ? 45 : 35;
    const eventId = debug ? '1268787443' : '190348321';
    assert.ok(board.includes(`eventRoom: {fileID: ${eventId}}`));
    assert.ok(sceneBlocks.has(eventId));
    assert.ok(board.includes(`cameraPitch: ${pitch}\n`));
    assert.ok([...sceneBlocks.values()].some(b => b.includes('  playWorldVfx: 1\n')));
    assert.ok(!read(path).includes('worldVfxLayerName:'));
    const oldCells = [...manager.split('  cells:')[1].split('  execution')[0].matchAll(/fileID: (\d+)/g)].map(m => m[1]);
    assert.equal(oldCells.length, debug ? 35 : 0);
    if (debug) {
        assert.equal(new Set(oldCells).size, 35);
        assert.ok(board.includes('legacyWarp: {fileID: 124704206}'));
        assert.ok(sceneBlocks.get('124704206').includes('m_Enabled: 0'));
        assert.equal(sceneBlocks.get('124704206'), original.get('124704206'));
        const states = board.split('  legacyCellActiveStates:')[1].split('  planeCells:')[0];
        assert.equal(states.match(/active: 1/g)?.length, 35);
        for (const id of oldCells)
            assert.equal(sceneBlocks.get(id), original.get(id), 'Legacy cell changed: ' + id);
    } else {
        assert.ok(manager.includes('cells: []'));
        assert.ok(board.includes('legacyCellActiveStates: []'));
        assert.ok(board.includes('legacyWarp: {fileID: 0}'));
        assert.ok(!sceneBlocks.has('124704206'));
    }
    assert.ok(sceneBlocks.get('930000000000000003').includes('boardPresentation: {fileID: 880141400003}'));
    assert.ok(sceneBlocks.get('930000000000000004').includes('boardPresentation: {fileID: 880141400003}'));
    assert.ok(sceneBlocks.get('1610817906').includes(`m_LocalEulerAnglesHint: {x: ${pitch}, y: 0, z: 0}`));
    assert.ok(sceneBlocks.get('1610817908').includes('scenePoseUsesBoardFrame: 1'));
    for (const id of oldCells) {
        const go = sceneBlocks.get(id).match(/m_GameObject: \{fileID: (\d+)/)[1];
        assert.ok(sceneBlocks.get(go).includes('m_IsActive: 0'));
    }
    for (const id of cells) {
        const cell = sceneBlocks.get(id);
        assert.ok(cell, 'Missing cell component');
        const go = sceneBlocks.get(cell.match(/m_GameObject: \{fileID: (\d+)/)[1]);
        const ids = [...go.matchAll(/component: \{fileID: (\d+)/g)].map(m => m[1]);
        assert.ok(ids.some(id => sceneBlocks.get(id).startsWith('--- !u!64 ')), 'Missing MeshCollider');
        const pose = ids.map(id => sceneBlocks.get(id)).find(b => b.startsWith('--- !u!4 '));
        assert.ok(pose.includes(`m_Father: {fileID: ${root}}`));
        assert.ok(pose.includes('m_LocalScale: {x: 0.18, y: 1, z: 0.09}'));
    }
    for (const [id, block] of sceneBlocks) {
        if (!id.startsWith('8801414')) continue;
        for (const match of block.matchAll(/\{fileID: (\d+)\}/g))
            assert.ok(match[1] === '0' || sceneBlocks.has(match[1]), `Missing local reference ${match[1]}`);
    }
    for (const id of ['625636569', '834641892'])
        assert.ok(sceneBlocks.get(id).includes('gridManager: {fileID: 124704205}'));
    assert.ok(sceneBlocks.get('1610817908').includes('boardPresentation:'));
    assert.ok(sceneBlocks.get('796714481').includes('boardPresentation:'));
    console.log(`${scene}: 35 plane cells, ${oldCells.length} legacy cells, ${pitch} degrees, direct VFX, explicit spawner/camera/background bindings OK`);
}
const folder = 'Assets/Project/PrefabsR/Battle/BackGround/';
const stages = fs.readdirSync(folder).filter(f => /^St1_.*\.prefab$/.test(f));
assert.ok(stages.length >= 5);
for (const file of stages) {
    const path = folder + file;
    const current = blocks(read(path));
    const original = blocks(cp.execFileSync('git', ['show', 'HEAD:' + path], { encoding: 'utf8', maxBuffer: 32 * 1024 * 1024 }).replace(/\r\n/g, '\n'));
    for (const [id, block] of original)
        if (block.startsWith('--- !u!212 ')) assert.equal(current.get(id).replace('m_Enabled: 0', 'm_Enabled: 1'), block.replace('m_Enabled: 0', 'm_Enabled: 1'), 'Original background renderer settings changed');

    // Floors are authored directly on the sprite or its parent transform.
    const floorName = file === 'St1_02.prefab' ? 'St1_B_03' : 'ground';
    const activeTransforms = name => [...current.values()]
        .filter(go => go.startsWith('--- !u!1 ') && go.includes('  m_Name: ' + name + '\n') && go.includes('m_IsActive: 1'))
        .map(go => current.get(go.match(/component: \{fileID: (\d+)/)[1]));
    const floors = activeTransforms(floorName).filter(t =>
        /m_LocalRotation: \{x: 0\.7071068, y: -?0, z: -?0, w: 0\.7071068\}/.test(t));
    assert.ok(floors.length, file + ': missing active 90-degree floor');
    const backgrounds = activeTransforms('background');
    assert.ok(backgrounds.length && backgrounds.every(t => t.includes('m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}')),
        file + ': missing upright background');
    for (const floor of floors) {
        const go = current.get(floor.match(/m_GameObject: \{fileID: (\d+)/)[1]);
        const components = [...go.matchAll(/component: \{fileID: (\d+)/g)].map(m => current.get(m[1]));
        assert.ok(components.some(c => c.startsWith('--- !u!212 ') && c.includes('m_Enabled: 1') &&
            /m_Sprite: \{fileID: -?[1-9]/.test(c)), file + ': missing floor sprite');
    }
    console.log(file + ': active floor and upright background verified');
}
