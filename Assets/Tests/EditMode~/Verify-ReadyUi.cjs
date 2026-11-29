const fs = require('fs');
const assert = require('assert');
const cp = require('child_process');
const read = p => fs.readFileSync(p, 'utf8').replace(/\r\n/g, '\n');
function parse(text) {
  const docs = new Map();
  for (const m of text.matchAll(/^--- !u!(\d+) &(\d+)[^\n]*\n([\s\S]*?)(?=^--- !u!|$(?![\s\S]))/gm)) {
    assert(!docs.has(m[2]), `Duplicate YAML ID ${m[2]}`);
    docs.set(m[2], {type: m[1], body: m[3]});
  }
  return docs;
}
const ref = (body, field) => body.match(new RegExp('  '+field+': \\{fileID: (\\d+)'))?.[1];
const scenePath = 'Assets/Project/Scenes/YDM/Lobby.unity';
const scene = parse(read(scenePath));
const optionPath = 'Assets/Project/PrefabsR/Option.prefab';
const option = parse(read(optionPath));
let failed = 0;
function check(name, fn) { try { fn(); console.log('PASS:', name); } catch(e) { failed++; console.error('FAIL:', name, e.message); } }
check('Compound uses one vertical scroll with explicit viewport and content', () => {
  const scrolls = [...scene.values()].filter(d => d.body.includes('guid: 1aa08ab6e0800fa44ae55d278d1423e3') &&
    ['1871834536','1978836618'].includes(ref(d.body,'m_GameObject')) && d.body.includes('  m_Enabled: 1'));
  assert.equal(scrolls.length, 1);
  assert.equal(ref(scrolls[0].body,'m_Content'),'1904710973');
  assert.equal(ref(scrolls[0].body,'m_Viewport'),'1978836619');
  assert(scrolls[0].body.includes('  m_Horizontal: 0\n  m_Vertical: 1'));
});
check('Both lists fit one column inside viewport with border padding', () => {
  for (const [rect,layout] of [['927555007','927555009'],['1904710973','1904710976']]) {
    assert(scene.get(rect).body.includes('m_AnchorMin: {x: 0, y: 1}'));
    assert(scene.get(rect).body.includes('m_AnchorMax: {x: 1, y: 1}'));
    assert(scene.get(rect).body.includes('m_AnchoredPosition: {x: 0, y: 0}'));
    const grid=scene.get(layout).body;
    assert(grid.includes('m_ConstraintCount: 1'));
    assert(grid.includes('m_CellSize: {x: 80, y: 80}'));
    assert(grid.includes('m_Left: 10') && grid.includes('m_Right: 10'));
  }
});
check('Back button has active hit area and one close owner', () => {
  const hit=scene.get('532234618').body;
  assert(hit.includes('m_Enabled: 1') && hit.includes('m_RaycastTarget: 1'));
  assert.equal(ref(scene.get('677256164').body,'backButton'),'0');
  assert.equal(ref(scene.get('1175251470').body,'readyPanelBackButton'),'532234613');
  assert(scene.get('532234613').body.includes('m_Calls: []'), 'Runtime owner must not duplicate a persistent Close call');
});
check('Bag count is explicitly bound and starts empty', () => {
  assert.equal(ref(scene.get('880000002').body,'equippedCountText'),'441593970');
  assert(scene.get('441593970').body.includes('m_text: 4/0'));
});
check('Ready back hover animates a visible icon like the shared back button', () => {
  const hover=scene.get('532234612').body;
  assert.equal(ref(hover,'buttonContent'),'662029310');
  for(const field of ['hoverButtonMoveOffset','hoverButtonScale','hoverDuration']) {
    const value=body=>body.match(new RegExp('  '+field+': (.*)'))[1];
    assert.equal(value(hover),value(scene.get('469190673').body));
  }
  for(const id of ['662029311',ref(scene.get('532234613').body,'m_TargetGraphic')]) {
    const graphic=scene.get(id).body;
    assert(graphic.includes('m_Enabled: 1'));
    assert(scene.get(ref(graphic,'m_GameObject')).body.includes('m_IsActive: 1'));
  }
  assert(scene.get('532234616').body.includes('m_Enabled: 0'), 'Disable obsolete hidden-arrow hover');
});
check('Options contain every shortcut row before play', () => {
  const control=[...option.values()].find(d=>d.body.includes('  shortcutRows:'));
  assert(control, 'Missing serialized rows');
  assert.equal([...control.body.matchAll(/  - action: /g)].length,16);
  for(const field of ['keyButton','nameText','keyText'])
    for(const m of control.body.matchAll(new RegExp('    '+field+': \\{fileID: (\\d+)','g'))) assert(option.has(m[1]));
  assert(option.has(ref(control.body,'shortcutResetButton')));
});
check('Preplaced dynamic labels are protected from automatic localization', () => {
  const controller=[...option.values()].find(d=>d.body.includes('  shortcutRows:'));
  const ids=[...controller.body.matchAll(/(?:nameText|keyText|shortcutResetText): \{fileID: (\d+)/g)].map(m=>m[1]);
  for(const [docs,id] of [...ids.map(id=>[option,id]),[scene,'441593970']]) {
    const go=ref(docs.get(id).body,'m_GameObject');
    assert([...docs.values()].some(d=>ref(d.body,'m_GameObject')===go && d.body.includes('guid: a6ef87d46a1e4f88b9b4c3f947b86fe2')), 'Unprotected text '+id);
  }
});
function missing(docs) {
  const result=new Set();
  for(const[id,d]of docs) for(const m of d.body.matchAll(/\{fileID: (\d+)\}/g))
    if(m[1]!=='0'&&!docs.has(m[1]))result.add(id+':'+m[1]);
  return result;
}
for(const [p,docs] of [[scenePath,scene],[optionPath,option]]) check('No new broken references: '+p,()=>{
  const baseline=parse(cp.execFileSync('git',['show','HEAD:'+p],{encoding:'utf8',maxBuffer:24*1024*1024}).replace(/\r\n/g,'\n'));
  const old=missing(baseline);
  assert.deepEqual([...missing(docs)].filter(x=>!old.has(x)),[]);
});
process.exitCode=failed?1:0;
