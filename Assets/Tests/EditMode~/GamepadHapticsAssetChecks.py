from pathlib import Path
import re, runpy
R=Path(__file__).resolve().parents[3]
checks=runpy.run_path(str(Path(__file__).with_name('GamepadUiAssetChecks.py')))
parse=checks['parse']
b=parse((R/'Assets/Project/PrefabsR/Option.prefab').read_text(encoding='utf-8-sig'))
options=next(s for s in b.values() if '  vibrationPreviousButton:' in s)
for field in ['vibrationPreviousButton','vibrationNextButton','vibrationLabel','vibrationValue']:
    ref=re.search(fr'  {field}: \{{fileID: (\d+)',options).group(1)
    assert ref in b
    if field.endswith('Button'): assert 'guid: 4e29b1a8efbd4b44bb3f3716e73f07ff' in b[ref]
    else: assert 'guid: f4688fdb7df04437aeb418b961361dc5' in b[ref]
    go=re.search(r'm_GameObject: \{fileID: (\d+)',b[ref]).group(1)
    rt=next(k for k in re.findall(r'component: \{fileID: (\d+)',b[go]) if b[k].startswith('--- !u!224'))
    row=re.search(r'm_Father: \{fileID: (\d+)',b[rt]).group(1)
    assert 'm_Father: {fileID: 911192099997426279}' in b[row]
scene=parse((R/'Assets/Project/Scenes/YDM/Battle.unity').read_text(encoding='utf-8-sig'))
guid=re.search(r'guid: (\w+)',(R/'Assets/Project/Scripts/Input/GamepadBattleHaptics.cs.meta').read_text()).group(1)
components=[(k,s) for k,s in scene.items() if f'guid: {guid}' in s]
assert len(components)==1
k,s=components[0]
go=re.search(r'm_GameObject: \{fileID: (\d+)',s).group(1)
assert f'component: {{fileID: {k}}}' in scene[go] and 'm_IsActive: 1' in scene[go]
assert 'enemyHitDuration: 0.09' in s and 'allyHitDuration: 0.16' in s
print('PASS vibration row game-tab ownership, button/text references, unique active battle haptic component')
