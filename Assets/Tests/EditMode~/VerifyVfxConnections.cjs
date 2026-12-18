// Run from the repository root. --audit also checks project VFX prefab dependencies.
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const read = p => fs.readFileSync(p, 'utf8').replace(/\r\n/g, '\n');
const walk = p => !fs.existsSync(p) ? [] : fs.readdirSync(p, {withFileTypes:true})
    .flatMap(e => e.isDirectory() ? walk(path.join(p,e.name)) : [path.join(p,e.name)]);
const entries = p => new Map(read(p).split(/(?=^  - MonsterId:)/m).slice(1)
    .map(s => [s.match(/MonsterId: (\S+)/)[1]+'/'+s.match(/SkillId: (\S+)/)[1],s]));
const effects = entries('Assets/DB/MonsterSkillVfxDatabase.asset');
const animations = entries('Assets/DB/MonsterSkillAttackOverrideDatabase.asset');
const scalar = (s,k) => s.match(new RegExp('^    '+k+':(.*)$','m'))?.[1].trim();
const block = (s,k) => s.match(new RegExp('^    '+k+':\\n(?:^      .*\\n)*','m'))?.[0];
const assetFiles = walk('Assets');
const meta = new Map();
for (const p of [...assetFiles,...walk('Packages'),...walk('Library/PackageCache')]) {
    if (!p.endsWith('.meta')) continue;
    const guid = read(p).match(/^guid: (\w+)/m)?.[1];
    if (guid) meta.set(guid,p.slice(0,-5));
}
const ownerText = read('Assets/DB/MonsterPrefabDatabase.asset');
const owners = new Map([...ownerText.matchAll(/- monsterId: (\S+)\n    prefab: \{fileID: [^,]+, guid: (\w+)/g)]
    .map(m=>[m[1],meta.get(m[2])]));
let states = 0;
for (const [key,a] of animations) {
    assert.ok(effects.has(key),key+' missing VFX entry');
    const prefab = read(owners.get(key.split('/')[0]));
    const controller = meta.get(prefab.match(/m_Controller: \{fileID: [^,]+, guid: (\w+)/)[1]);
    const names = new Set([...read(controller).matchAll(/^  m_Name: (.*)$/gm)].map(m=>m[1]));
    for (const field of ['stateName','prepareStateName']) {
        const state = scalar(a,field);
        if (state) { assert.ok(names.has(state),key+' missing state '+state); states++; }
    }
}
// The reserved skill ID must agree with the animation represented by each legacy slot.
const arabella = read(owners.get('Mon_12_1'));
for (const [id,state] of Object.entries({35:'AttackAction2',36:'AttackAction1',37:'AttackAction4',38:'AttackAction3',40:'AttackAction5_b_2',41:'AttackAction4_b'})) {
    const slot = arabella.split(/(?=^  - monsterSkillId:)/m).find(s=>s.startsWith('  - monsterSkillId: S_Monster_'+id+'\n'));
    assert.ok(slot,'Arabella slot '+id);
    assert.equal(scalar(slot,'stateName'),state);
}
for (const owner of ['Mon_12_1','Mon_12_2']) assert.equal(scalar(effects.get(owner+'/S_Monster_35'),'spawnVfxOnEachTargetGrid'),'1');
assert.equal(block(effects.get('Mon_13_2/S_Monster_43'),'vfx'),block(effects.get('Mon_13_1/S_Monster_43'),'vfx'));
const curse=effects.get('Mon_11/S_Monster_33');
assert.match(curse,/impactPrefab: \{fileID: [^,]+, guid: 6d53261516369fd4bada4d255d96e421/);
const ai=read('Assets/Project/Scripts/MortAI.cs');
assert.match(ai,/BloodCurseSkillId = "S_Monster_33"/);
const csv=read('Assets/Resources/Data/GameDataRuntime.csv');
for (const [file,bindings] of [
    ['Assets/Project/Scripts/MortAI.cs',{MoveSkillId:'이동',WraithRushSkillId:'망령쇄도',SpiritExplosionSkillId:'혼령폭발',BloodCurseSkillId:'피의저주'}],
    ['Assets/Project/Scripts/Gameplay/Monster/Ai/NocturnAI.cs',{MoveSkillId:'이동',PortalSkillId:'그림자걸음',ThrustSkillId:'심연 찌르기',SlashSkillId:'어둠 가르기',PullSkillId:'그림자 소용돌이'}],
    ['Assets/Project/Scripts/Gameplay/Monster/Ai/ArabellaAI.cs',{MoveSkillId:'이동',PhaseTwoMoveSkillId:'이동',PositionPressureSkillId:'사냥 표식',MeleeAttackSkillId:'사방 찢기',BarrierSkillId:'거미줄 갑주',SpawnEggSkillId:'고치 심기',LeapSkillId:'사냥 강습',PoisonVolleySkillId:'맹독 세례'}]
]) {
    const code=read(file);
    for (const [constant,name] of Object.entries(bindings)) {
        const id=code.match(new RegExp('\\b'+constant+' = "(S_Monster_\\d+)"'))?.[1];
        assert.ok(id,file+' '+constant);
        assert.ok(csv.split('\n').some(line=>line.startsWith(id+','+name+',')),file+' '+constant+' disagrees with CSV');
    }
}
for (const file of ['Assets/DB/SkillVfxDatabase.asset','Assets/DB/MonsterSkillVfxDatabase.asset','Assets/DB/StatusVfxDatabase.asset'])
    for (const match of read(file).matchAll(/guid: ([a-f0-9]{32})/g))
        assert.ok(meta.has(match[1]),file+' missing GUID '+match[1]);
const summary={result:'PASS',monsterEntries:effects.size,animationStates:states};
if (process.argv.includes('--audit')) {
    const missing=[];
    const prefabs=assetFiles.filter(p=>p.replaceAll('\\','/').startsWith('Assets/Project/Art/VFX/')&&p.endsWith('.prefab'));
    for (const p of prefabs) {
        const text=read(p);
        const unresolved=[...text.matchAll(/guid: ([a-f0-9]{32})/g)]
            .filter(m=>!/^0{16}/.test(m[1])&&!meta.has(m[1]));
        if (unresolved.length) missing.push({path:p.replaceAll('\\','/'),references:unresolved.map(m=>({guid:m[1],line:text.slice(0,m.index).split('\n').length}))});
    }
    summary.resourceAudit={prefabs:prefabs.length,affectedPrefabs:missing.length,
        unresolvedGuids:new Set(missing.flatMap(p=>p.references.map(r=>r.guid))).size,missing};
    // Audit findings are not proof of visible corruption; do not silently replace them.
}
console.log(JSON.stringify(summary,null,2));
