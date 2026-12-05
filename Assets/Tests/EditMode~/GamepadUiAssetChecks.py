from pathlib import Path
import re, subprocess
R=Path(__file__).resolve().parents[3]
def parse(s):
    rows=list(re.finditer(r'^--- !u!\d+ &(-?\d+).*?(?=^--- !u!|\Z)',s,re.M|re.S))
    assert len(rows)==len(set(m.group(1) for m in rows)), 'duplicate file IDs'
    return {m.group(1):m.group(0) for m in rows}
paths=['Assets/Project/PrefabsR/Option.prefab','Assets/Project/PrefabsR/CompoundRecipeSlot.prefab','Assets/Project/Scenes/YDM/Battle.unity','Assets/Project/Scenes/YDM/Lobby.unity']
def missing(b):
    return {(k,m.group(1)) for k,s in b.items() for m in re.finditer(r'\{fileID: (-?\d+)\}',s) if m.group(1)!='0' and m.group(1) not in b}
for path in paths:
    b=parse((R/path).read_text(encoding='utf-8-sig'))
    old=parse(subprocess.check_output(['git','-c','safe.directory=C:/Users/yundo/Desktop/RELIC','show','HEAD:'+path],cwd=R).decode('utf-8-sig'))
    assert not missing(b)-missing(old), (path,missing(b)-missing(old))
    for k,s in b.items():
        if not s.startswith('--- !u!224'): continue
        for child in re.findall(r'^  - \{fileID: (-?\d+)\}',s,re.M):
            if child in b and b[child].startswith('--- !u!224'):
                if f'm_Father: {{fileID: {k}}}' not in b[child]:
                    assert k in old and child in old and old[k] == s and old[child] == b[child], (path,k,child)
    print('PASS references and hierarchy:',path)
b=parse((R/paths[0]).read_text(encoding='utf-8-sig'))
option=next(s for s in b.values() if '  keyboardDeviceButton:' in s)
for f in ['keyboardDeviceButton','gamepadDeviceButton']:
    button=re.search(fr'{f}: \{{fileID: (\d+)',option).group(1)
    assert 'guid: 4e29b1a8efbd4b44bb3f3716e73f07ff' in b[button]
    go=re.search(r'm_GameObject: \{fileID: (\d+)',b[button]).group(1)
    rt=next(k for k in re.findall(r'component: \{fileID: (\d+)',b[go]) if b[k].startswith('--- !u!224'))
    row=re.search(r'm_Father: \{fileID: (\d+)',b[rt]).group(1)
    assert 'm_Father: {fileID: 911192099997426279}' in b[row]
assert '891200004' not in option and '891200024' not in option
b=parse((R/paths[2]).read_text(encoding='utf-8-sig')); scope=b['880123400000000016']
region_block=re.search(r'  regions:\n(.*?)  explicitTargets:',scope,re.S).group(1)
assert re.findall(r'fileID: (\d+)',region_block)==['1890924614','1104021719','1890924614']
assert '  consumables: {fileID: 2101000093}' in b['880123400000000015']
assert 'secondaryButton: {fileID: 312355722}' in scope and 'primaryButton: {fileID: 27158999}' in scope
b=parse((R/paths[1]).read_text(encoding='utf-8-sig'))
assert sum('guid: a240583bf83025c43a355cb3ebc8e5a4' in s for s in b.values())==4
print('PASS controller row, battle bindings/regions, matching recipe selection art')
