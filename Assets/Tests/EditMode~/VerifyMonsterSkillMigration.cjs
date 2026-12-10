// Run from the project root: node Assets/Tests/EditMode~/VerifyMonsterSkillMigration.cjs
const fs = require('node:fs');
const path = require('node:path');
const zlib = require('node:zlib');
const assert = require('node:assert/strict');
const root = process.cwd();
const read = p => fs.readFileSync(path.join(root, p), 'utf8').replace(/\r\n/g, '\n');
const walk = d => fs.readdirSync(d, {withFileTypes:true}).flatMap(e => e.isDirectory() ? walk(path.join(d,e.name)) : [path.join(d,e.name)]);
const block = (text, key, spaces) => {
    const match = new RegExp('^'+' '.repeat(spaces)+key+':[^\\n]*\\n','m').exec(text);
    if (!match) return '';
    let end = match.index + match[0].length;
    while (end < text.length) {
        let next = text.indexOf('\n',end); if (next < 0) next = text.length;
        const line = text.slice(end,next);
        if (line.trim() && line.search(/\S/) <= spaces && !line.startsWith(' '.repeat(spaces)+'- ')) break;
        end = next + 1;
    }
    return text.slice(match.index,end);
};
const scalar = (s,k,n) => s.match(new RegExp('^'+' '.repeat(n)+k+':([^\\n]*)','m'))?.[1]?.trim() ?? '';
const normalize = s => s.trim().replace(/^ +/gm,'');
const zip = fs.readFileSync('Assets/ExcelSource/GameData.xlsx');
const members = new Map();
let offset = zip.readUInt32LE(zip.lastIndexOf(Buffer.from([0x50,0x4b,0x05,0x06]))+16);
while (zip.readUInt32LE(offset)===0x02014b50) {
    const method=zip.readUInt16LE(offset+10), size=zip.readUInt32LE(offset+20), nameLength=zip.readUInt16LE(offset+28), extra=zip.readUInt16LE(offset+30), comment=zip.readUInt16LE(offset+32), local=zip.readUInt32LE(offset+42);
    const name=zip.subarray(offset+46,offset+46+nameLength).toString();
    const start=local+30+zip.readUInt16LE(local+26)+zip.readUInt16LE(local+28);
    const bytes=zip.subarray(start,start+size);
    members.set(name,(method===8?zlib.inflateRawSync(bytes):bytes).toString().replace(/(<\/?)[\w]+:/g,'$1'));
    offset+=46+nameLength+extra+comment;
}
const decode=s=>s.replace(/&lt;/g,'<').replace(/&gt;/g,'>').replace(/&quot;/g,'"').replace(/&apos;/g,"'").replace(/&amp;/g,'&');
const strings=[...members.get('xl/sharedStrings.xml').matchAll(/<si>([\s\S]*?)<\/si>/g)].map(m=>[...m[1].matchAll(/<t(?: [^>]*)?>([\s\S]*?)<\/t>/g)].map(t=>decode(t[1])).join(''));
const sheets={};
for (const sheet of members.get('xl/workbook.xml').matchAll(/<sheet name="([^"]+)"[^>]*r:id="([^"]+)"/g)) {
    const rel=[...members.get('xl/_rels/workbook.xml.rels').matchAll(/<Relationship\b[^>]+/g)].find(m=>m[0].includes('Id="'+sheet[2]+'"'));
    const target=rel[0].match(/Target="([^"]+)"/)[1];
    const xml=members.get(target.startsWith('/')?target.slice(1):'xl/'+target);
    const rows=[...xml.matchAll(/<row\b[^>]*>([\s\S]*?)<\/row>/g)].map(m=>{
        const cols={};
        for (const c of m[1].matchAll(/<c\b([^>]*?)(?:\/>|>([\s\S]*?)<\/c>)/g)) {
            const key=c[1].match(/r="([A-Z]+)/)?.[1];
            const v=(c[2]??'').match(/<v>([\s\S]*?)<\/v>/)?.[1]??'';
            cols[key]=/t="s"/.test(c[1])&&v!==''?strings[+v]:decode(v);
        }
        return cols;
    });
    rows.shift(); const headers=rows.shift();
    sheets[sheet[1]]=rows.map(r=>Object.fromEntries(Object.entries(headers).map(([k,h])=>[h.trim(),r[k]??''])));
}
const monsters=sheets.Monster.filter(r=>r.MonsterId?.startsWith('Mon_'));
const skills=new Map(sheets.MonsterSkill.filter(r=>r.SkillId?.startsWith('S_')).map(r=>[r.SkillId,r]));
const paths=new Map(walk('Assets/Project').filter(p=>p.endsWith('.prefab.meta')).map(p=>[read(p).match(/guid: (\w+)/)[1],p.slice(0,-5)]));
const owners=new Map([...read('Assets/DB/MonsterPrefabDatabase.asset').matchAll(/- monsterId: (\S+)\n    prefab: \{fileID: [^,]+, guid: (\w+)/g)].map(m=>[m[1],paths.get(m[2])]));
const entries=p=>new Map(read(p).split(/(?=^  - MonsterId:)/m).slice(1).map(s=>[scalar(s.replace(/^  - /,'    '),'MonsterId',4)+'/'+scalar(s,'SkillId',4),s]));
const animation=entries('Assets/DB/MonsterSkillAttackOverrideDatabase.asset');
const effects=entries('Assets/DB/MonsterSkillVfxDatabase.asset');
assert.equal(animation.size,effects.size);
let count=0, direct=0, moves=0, fallback=0;
for(const monster of monsters) {
    const text=read(owners.get(monster.MonsterId));
    assert.ok(text.includes('  monsterSkillVfxDatabase: {fileID: 11400000,'));
    assert.ok(text.includes('  monsterSkillAttackOverrideDatabase: {fileID: 11400000,'));
    const slots=block(text,'monsterActionPresentations',2).split(/(?=^  - monsterSkillId:)/m).slice(1);
    const idOf=s=>scalar(s.replace(/^  - /,'    '),'monsterSkillId',4);
    const usesIds=slots.some(idOf);
    let index=0;
    for(const id of Object.entries(monster).filter(([k,v])=>k.startsWith('PossSkill')&&v.startsWith('S_')).map(([,v])=>v)) {
        const skill=skills.get(id); assert.ok(skill,id);
        const move=skill.TimelineNotation==='Move'||(skill.TimelineNotation!=='Attack'&&skill.EffectIds.split(/[,;]/).includes('E_Move'));
        if(!move)index++;
        const key=monster.MonsterId+'/'+id, a=animation.get(key), v=effects.get(key);
        assert.ok(a,key); assert.ok(v,key);count++;
        const original=usesIds?slots.find(s=>idOf(s)===id):!move?slots[index-1]:null;
        if(original) {
            direct++;
            for(const field of ['prepareStateName','prepareDuration','stateName']) assert.equal(normalize(block(a,field,4)),normalize(block(original,field,4)),key+'/'+field);
            for(const field of ['prepareVfx','vfx','spawnVfxOnEachTargetGrid','projectileVfx']) assert.equal(normalize(block(v,field,4)),normalize(block(original,field,4)),key+'/'+field);
        } else if(move) {
            moves++;
            assert.equal(scalar(a,'stateName',4),scalar(text,'moveStateName',2),key);
            assert.equal(scalar(a,'prepareDuration',4),'0',key);
            assert.equal(normalize(block(v,'vfx',4)),normalize(block(text,'moveVfx',2).replace('moveVfx:','vfx:')),key);
        } else {
            fallback++;
            const source=skill.TimelineNotation==='Attack'&&index<=3?block(block(text,'playerSkillPresentations',2),'attack'+index,4):'';
            if(source) {
                for(const field of ['prepareStateName','prepareDuration','stateName']) assert.equal(normalize(block(a,field,4)),normalize(block(source,field,6)),key+'/'+field);
                for(const field of ['prepareVfx','vfx','spawnVfxOnEachTargetGrid','projectileVfx']) assert.equal(normalize(block(v,field,4)),normalize(block(source,field,6)),key+'/'+field);
            } else assert.equal(scalar(a,'stateName',4),'',key);
        }
    }
}
assert.equal(count,animation.size,'unexpected/duplicate migration rows');
console.log(JSON.stringify({result:'PASS',owners:monsters.length,connections:count,direct,moves,fallback,uniqueSkills:skills.size}));
