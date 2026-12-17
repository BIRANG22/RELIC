// Read-only data audit: no Unity or battle engine emulation. Writes review artifacts only.
const fs=require('fs'),assert=require('assert');
const {csvRows}=require('./VerifyBattleAuditData.cjs');
const rows=csvRows(fs.readFileSync('Assets/Resources/Data/GameDataRuntime.csv','utf8'));
const sections={};let section,header;
const keys=['CharacterId','MonsterId','SkillId','RuneId','FragmentId','CompoundId','DifficultyId','EffectId'];
for(const row of rows){if(row[0]?.startsWith('# ')){section=row[0].slice(2);header=null;sections[section]=[];continue;}
 if(keys.includes(row[0])){header=row.map(x=>x.trim());continue;}
 if(header&&row[0]&&row[1]&&row[0]!==header[0])sections[section].push(Object.fromEntries(header.map((h,i)=>[h,row[i]||''])));
}
const chars=sections.Character.filter(x=>+x.MaxHP>0),skills=sections.SkillMaster,monsters=sections.Monster.filter(x=>+x.HP>0),runes=sections.Rune,relics=sections.Relic,compounds=sections.Compound;
const effects=new Set(sections.Effect.map(x=>x.EffectId));
const vals=s=>s.split(';');
const entries=s=>vals(s.EffectIds||'').map((id,i)=>({id,value:vals(s.ValueRate||'')[i]||'',count:vals(s.CountRate||'')[i]||'1'}));
const warnings=[];
for(const [group,list] of Object.entries({skills,monsterSkills:sections.MonsterSkill,runes,relics,compounds}))for(const s of list)for(const e of entries(s))if(e.id&&!effects.has(e.id))warnings.push(`${group}:${s.SkillId||s.RuneId||s.FragmentId||s.CompoundId}:${e.id}`);
const parties=[];for(let mask=1;mask<(1<<chars.length);mask++){const members=chars.filter((_,i)=>mask&(1<<i));parties.push({ids:members.map(x=>x.CharacterId),names:members.map(x=>x.Name),hp:members.reduce((s,x)=>s+(+x.MaxHP),0),mana:members.reduce((s,x)=>s+(+x.MaxCost),0),regen:members.reduce((s,x)=>s+(+x.CostRecovery),0)});}
// Only unconditional literal Strike/Pierce components, never treat X/conditional damage as zero.
const direct=skills.flatMap(s=>entries(s).filter(e=>['E_Strike','E_Pierce'].includes(e.id)&&/^\d+$/.test(e.value)&&/^\d+$/.test(e.count)).map(e=>({skill:s.SkillId,name:s.Name,char:s.CharacterID,resource:s.ReferenceResource,cost:+s.ResourceCostValue,entry:+s.Entry,range:s.RangeId,effect:e.id,damage:+e.value*+e.count,perHit:+e.value,hits:+e.count,shard:Math.max(0,+e.value-2)*(+e.count+1)})));
const matchups=[];for(const s of direct)for(const m of monsters){const d=s.effect==='E_Pierce'?s.damage:Math.max(0,s.damage-(+m.Armor));matchups.push({skill:s.skill,monster:m.MonsterId,phase:m.Phase,hp:+m.HP,armor:+m.Armor,firstUseDamage:d,hpFraction:d/(+m.HP)});}
assert.equal(parties.length,Math.pow(2,chars.length)-1);
assert.equal(skills.find(x=>x.SkillId==='S_Core_306').ResourceCostValue,'4');
assert.equal(skills.find(x=>x.SkillId==='S_Core_306').Entry,'2');
const output={scope:'Full data inventory, all character subsets, literal direct-damage component comparison. No complete combat, legal loadout enumeration, AI, range occupancy or win-rate simulation.',counts:{characters:chars.length,skills:skills.length,monsterPhases:monsters.length,monsterSkills:sections.MonsterSkill.length,runes:runes.length,relics:relics.length,compounds:compounds.length,erosion:sections.Erosion.length,partySubsets:parties.length,directComponents:direct.length,matchups:matchups.length},warnings,characters:chars,parties,directComponents:direct,matchups};
fs.writeFileSync('AI_Docs/2026-12-17-full-balance-data.json',JSON.stringify(output,null,2)+'\n');
const clean=x=>String(x??'').replace(/\|/g,'/').replace(/\r?\n/g,' ');
const table=(head,data)=>'| '+head.join(' | ')+' |\n|'+head.map(()=> '---').join('|')+'|\n'+data.map(r=>'| '+r.map(clean).join(' | ')+' |').join('\n')+'\n';
let md='# 전체 밸런스 데이터 목록과 비교\n\n자동 생성: AuditFullBalance.cjs. 변경된 데이터만이 아니라 현재 CSV 전체 유효 행을 대상으로 한다. 빈 예약 캐릭터 Char_05/06은 제외한다. 아래 비용은 ResourceCostValue, 점유는 Entry다. 장비 효과·몬스터 특성·상태·범위·AI·침식 적용 전 비교이므로 강약 순위나 승률이 아니다. 실제 적중 위치와 방어도 회복/소모에 따라 결과가 달라진다.\n\n';
md+='## 검사 규모\n\n'+table(['분류','개수'],Object.entries(output.counts))+'\n';
md+='## 캐릭터와 모든 부분집합\n\n파티 크기별 비교다. 실제 허용 파티 크기는 게임의 편성 제한을 따르며 부분집합 모두가 출전 가능하다는 의미는 아니다. 패시브/장비 보정 전 합계다.\n\n'+table(['구성','HP 합','마나 합','회복 합'],parties.map(x=>[x.names.join('+'),x.hp,x.mana,x.regen]));
md+='\n## 전체 플레이어 기억\n\n'+table(['ID','이름','캐릭터','자원','비용','점유','범위','효과:수치×횟수'],skills.map(s=>[s.SkillId,s.Name,s.CharacterID,s.ReferenceResource,s.ResourceCostValue,s.Entry,s.RangeId,entries(s).map(e=>`${e.id}:${e.value}×${e.count}`).join('; ')]));
md+='\n## 고정 직접 피해 성분 비교\n\n다른 효과, 취약/약화, 패시브, 범위 명중 수, 반격, 반복/성장 제외. 파편 열은 타당-2/추가1타만 적용한 산술 모델이며 엔진 전체 검증이 아니다. X나 조건부 피해는 위 기억 목록에서 별도 검토한다.\n\n'+table(['기억','직접 피해','파편 적용','차이','기본 비용','자원','점유'],direct.map(s=>[s.name,s.damage,s.shard,s.shard-s.damage,s.cost,s.resource,s.entry]));
md+='\n## 전체 룬\n\n'+table(['ID','이름','대상','효과:수치×횟수','설명'],runes.map(s=>[s.RuneId,s.Name,s.TargetCharacterId,entries(s).map(e=>`${e.id}:${e.value}×${e.count}`).join('; '),s.EffectDesc]));
md+='\n## 전체 패시브 유물\n\n'+table(['ID','이름','희귀도','효과:수치×횟수','설명'],relics.map(s=>[s.FragmentId,s.Name,s.Rarity,entries(s).map(e=>`${e.id}:${e.value}×${e.count}`).join('; '),s.EffectDesc]));
md+='\n## 전체 활성 유물\n\n'+table(['ID','이름','효과','수치','설명'],compounds.map(s=>[s.CompoundId,s.Name,s.EffectIds,s.ValueRate,s.EffectDesc]));
md+='\n## 전체 몬스터/페이즈\n\n'+table(['ID','페이즈','이름','등급','HP','방어도','기억','특성'],monsters.map(s=>[s.MonsterId,s.Phase,s.Name,s.Grade,s.HP,s.Armor,[1,2,3,4,5].map(i=>s['PossSkillId0'+i]).filter(Boolean).join(';'),[1,2,3].map(i=>s['Characteristic0'+i]).filter(Boolean).join(';') ]));
md+='\n## 전체 몬스터 기억\n\n'+table(['ID','이름','점유','범위','효과:수치×횟수'],sections.MonsterSkill.map(s=>[s.SkillId,s.Name,s.TimelineEntryCost,s.RangeId,entries(s).map(e=>`${e.id}:${e.value}×${e.count}`).join('; ')]));
md+='\n## 침식 조건\n\n'+table(['ID','이름','효과','수치','설명'],sections.Erosion.map(s=>[s.DifficultyId,s.ErosionName,s.EffectType,s.EffectValue,s.Description]));
md+='\n## 참조 검사\n\n'+(warnings.length?warnings.join('\n'):'목록에 기재된 효과 ID의 Effect 데이터 참조 누락 없음.')+'\n\n수치 조정 없음. JSON에는 고정 직접 피해 성분×전체 몬스터 페이즈의 첫 사용 HP 대비 피해 참고값을 담았다. 지속 피해·특성·페이즈·반격을 생략한 값이므로 실제 처치 턴으로 해석하지 않는다.\n';
fs.writeFileSync('AI_Docs/2026-12-17-full-balance-inventory.md',md);
console.log(JSON.stringify(output.counts));console.log('Effect reference warnings:',warnings.length);
