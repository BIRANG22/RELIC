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
    assert.equal(new Set(cells).size, 35);
    const root = board.match(/boardRoot: \{fileID: (\d+)/)[1];
    const rootBlock = sceneBlocks.get(root);
    const rootGo = rootBlock.match(/m_GameObject: \{fileID: (\d+)/)[1];
    assert.ok(sceneBlocks.get(rootGo).includes('m_IsActive: 1'), 'Plane grid is authored active');
    const manager = sceneBlocks.get('124704205');
    assert.ok(manager.includes('boardPresentation:'));
    const oldCells = [...manager.split('  cells:')[1].split('  execution')[0].matchAll(/fileID: (\d+)/g)].map(m => m[1]);
    assert.equal(oldCells.length, 35);
    for (const id of oldCells) assert.equal(sceneBlocks.get(id), original.get(id), 'Legacy cell was changed: ' + id);
    assert.equal(sceneBlocks.get('124704206'), original.get('124704206').replace('m_Enabled: 1', 'm_Enabled: 0'), 'Legacy warp settings must be retained while disabled');
    assert.ok(board.includes('eventRoom: {fileID: 1268787443}'));
    const legacyStates = [...board.split('  legacyCellActiveStates:')[1].split('  planeCells:')[0].matchAll(/active: ([01])/g)].map(m => m[1]);
    assert.equal(legacyStates.length, 35);
    for (let i = 0; i < oldCells.length; i++) {
        const go = original.get(oldCells[i]).match(/m_GameObject: \{fileID: (\d+)/)[1];
        assert.equal(legacyStates[i], original.get(go).match(/m_IsActive: ([01])/)[1]);
    }
    assert.ok(sceneBlocks.get('930000000000000003').includes('boardPresentation: {fileID: 880141400003}'));
    assert.ok(sceneBlocks.get('930000000000000004').includes('boardPresentation: {fileID: 880141400003}'));
    assert.ok(sceneBlocks.get('1610817906').includes('m_LocalEulerAnglesHint: {x: 45, y: 0, z: 0}'));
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
    console.log(`${scene}: 35 plane cells, original grid/warp preserved, explicit spawner/camera/background bindings OK`);
}
const folder = 'Assets/Project/PrefabsR/Battle/BackGround/';
for (const file of fs.readdirSync(folder).filter(f => /^St1_.*\.prefab$/.test(f))) {
    const path = folder + file;
    const current = blocks(read(path));
    const original = blocks(cp.execFileSync('git', ['show', 'HEAD:' + path], { encoding: 'utf8', maxBuffer: 32 * 1024 * 1024 }).replace(/\r\n/g, '\n'));
    for (const [id, block] of original)
        if (block.startsWith('--- !u!212 ')) assert.equal(current.get(id).replace('m_Enabled: 0', 'm_Enabled: 1'), block.replace('m_Enabled: 0', 'm_Enabled: 1'), 'Original background renderer settings changed');
    const presenter = [...current.values()].find(b => b.includes('  floors:\n'));
    assert.ok(presenter, 'Missing floor presenter');
    assert.ok(presenter.includes('hasAuthoredLegacyPose: 1')); 
    const floors = [...presenter.matchAll(/legacyRenderer: \{fileID: (\d+)\}\n    plane: \{fileID: (\d+)\}/g)];
    assert.ok(floors.length > 0);
    for (const floor of floors) {
        const renderer = current.get(floor[1]);
        const go = current.get(renderer.match(/m_GameObject: \{fileID: (\d+)/)[1]);
        assert.ok(!/m_Name: background\n/i.test(go), 'Background layer must remain upright');
        assert.ok(current.has(floor[2]));
        assert.ok(renderer.includes('m_Enabled: 0'));
        const planeGo = current.get(current.get(floor[2]).match(/m_GameObject: \{fileID: (\d+)/)[1]);
        assert.ok(planeGo.includes(go.includes('m_IsActive: 1') ? 'm_IsActive: 1' : 'm_IsActive: 0'));
        assert.ok(current.get(floor[2]).includes('m_LocalRotation: {x: -0.38268343, y: 0, z: 0, w: 0.92387953}'));
    }
    for (const [id, block] of current) {
        if (!id.startsWith('8801415')) continue;
        for (const match of block.matchAll(/\{fileID: (\d+)\}/g))
            assert.ok(match[1] === '0' || current.has(match[1]), `Missing prefab local reference ${match[1]}`);
    }
    console.log(`${file}: ${floors.length} authored planes, original sprite layers preserved`);
}
