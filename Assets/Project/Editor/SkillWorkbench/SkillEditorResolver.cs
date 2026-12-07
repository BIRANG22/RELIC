using System;
using System.Collections.Generic;
using System.Linq;
using Relic.Gameplay.Data;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;
using AssetDatabase = UnityEditor.AssetDatabase;

namespace Relic.Editor.SkillWorkbench
{
    public sealed class SkillEditSection
    {
        public string Title;
        public SkillEditDocument Document;
        public Object Target;
        public string PropertyPath;
        public string Explanation;
        public Action Add;
        public Action Remove;
        public bool Shared;
        public readonly HashSet<string> LockedFields = new();
        public SerializedObject Serialized => Target != null ? new SerializedObject(Target) : null;
    }

    public sealed class SkillEditorResolver
    {
        public readonly List<SkillEditSection> Sections = new();
        public readonly List<string> Issues = new();
        public readonly List<string> Trace = new();
        public readonly List<GameObject> Vfx = new();
        public readonly List<AnimationClip> Clips = new();
        public readonly List<Sprite> Sprites = new();
        public readonly List<AudioClip> Audio = new();
        public readonly List<VfxSoundCue> SoundCues = new();
        public GameObject PreviewPrefab;
        public AnimationClip ActionClip;
        public AnimationClip PrepareClip;
        public float PrepareDuration;
        public readonly List<GameObject> PrepareVfx = new();
        public readonly List<GameObject> ActionVfx = new();
        public SkillRecord Record;
        public string Owner;
        public SkillEditorCatalog Catalog;
        public SkillEditorTransaction Workspace;
        public DataManager Context;
        public SoundDatabase SoundSource;
        public BattleUnitAnimator SceneSource;

        public T Db<T>(string field, string defaultPath) where T : Object
        {
            if (Context != null)
            {
                var property = new SerializedObject(Context).FindProperty(field);
                if (property != null) return property.objectReferenceValue as T;
            }
            return AssetDatabase.LoadAssetAtPath<T>(defaultPath);
        }

        SkillEditSection ArraySection(string title, Object source, string arrayName, string key, string id, bool shared = false)
        {
            if (source == null) { Issues.Add(title + ": 실행 환경의 DB 참조가 없습니다."); return null; }
            var doc = Workspace.Open(source);
            var so = new SerializedObject(doc.Draft);
            var array = so.FindProperty(arrayName);
            if (array == null) { Issues.Add(title + ": 지원하지 않는 데이터 구조 " + arrayName); return null; }
            var entry = SkillEditorProperties.Find(array, key, id);
            var section = new SkillEditSection
            {
                Title = title, Document = doc, Target = doc.Draft,
                PropertyPath = entry?.propertyPath, Shared = shared,
                Explanation = doc.Path + " → " + arrayName + " → " + id
            };
            section.LockedFields.Add(key);
            section.Add = () =>
            {
                var edit = new SerializedObject(doc.Draft); var list = edit.FindProperty(arrayName);
                if (SkillEditorProperties.Find(list, key, id) != null) return;
                Undo.RecordObject(doc.Draft, "스킬 설정 추가");
                var added = SkillEditorProperties.Append(list); SkillEditorProperties.Defaults(added);
                added.FindPropertyRelative(key).stringValue = id;
                edit.ApplyModifiedProperties(); doc.Mark(title + " 추가: " + id);
            };
            section.Remove = () =>
            {
                var edit = new SerializedObject(doc.Draft); var list = edit.FindProperty(arrayName);
                for (int i = list.arraySize - 1; i >= 0; i--)
                    if (list.GetArrayElementAtIndex(i).FindPropertyRelative(key).stringValue == id)
                    { Undo.RecordObject(doc.Draft, "스킬 연결 해제"); list.DeleteArrayElementAtIndex(i); break; }
                edit.ApplyModifiedProperties(); doc.Mark(title + " 연결 해제: " + id);
            };
            Sections.Add(section);
            if (entry != null) Collect(entry);
            return section;
        }

        void Collect(SerializedProperty property)
        {
            foreach (var reference in SkillEditorProperties.References(property))
            {
                if (reference is Sprite sprite && !Sprites.Contains(sprite)) Sprites.Add(sprite);
                if (reference is AudioClip audio && !Audio.Contains(audio)) Audio.Add(audio);
                if (reference is AnimationClip clip && !Clips.Contains(clip)) Clips.Add(clip);
            }
            var it = property.Copy(); var end = property.GetEndProperty();
            while (it.NextVisible(true) && !SerializedProperty.EqualContents(it, end))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is GameObject prefab &&
                    (it.name == "prefab" || it.name == "missilePrefab" || it.name == "impactPrefab" || it.name == "projectilePrefab") && !Vfx.Contains(prefab))
                    Vfx.Add(prefab);
        }

        public void Resolve()
        {
            Sections.Clear(); Issues.Clear(); Trace.Clear(); Vfx.Clear(); Clips.Clear(); Sprites.Clear(); Audio.Clear();
            SoundCues.Clear(); PrepareVfx.Clear(); ActionVfx.Clear(); ActionClip = null; PrepareClip = null; PrepareDuration = 0;
            if (Record == null) return;
            if (!Record.RuntimeMatches) Issues.Add("엑셀과 런타임 데이터 불일치: 현재 게임에는 이 설정이 아직 반영되지 않았을 수 있습니다.");
            if (Record.Kind == SkillKind.Character)
                ArraySection("스킬 아이콘", Db<SkillIconDatabase>("skillIconDatabase", "Assets/DB/SkillIconDatabase.asset"), "entries", "SkillId", Record.Id);
            else
            {
                var iconDb = Db<MonsterSkillIconDatabase>("monsterSkillIconDatabase", "Assets/DB/MonsterSkillIconDatabase.asset");
                ArraySection("몬스터 스킬 전용 아이콘", iconDb, "skillOverrides", "skillId", Record.Id);
                if (!string.IsNullOrWhiteSpace(Record.IconKey))
                    ArraySection("몬스터 아이콘 (공유 키)", iconDb, "entries", "iconId", Record.IconKey, true);
                Trace.Add("몬스터 아이콘: 스킬 전용 이미지 > 엑셀 공유 키 > UI 기본 이미지. 엑셀 키는 수정하지 않습니다.");
            }

            if (!string.IsNullOrWhiteSpace(Owner))
            {
                if (Record.Kind == SkillKind.Character)
                    ArraySection("사용 캐릭터 프리팹", Db<CharacterPrefabDatabase>("characterPrefabDatabase", "Assets/DB/CharacterPrefabDB.asset"), "entries", "CharacterId", Owner, true);
                else
                    ArraySection("사용 몬스터 프리팹", Db<MonsterPrefabDatabase>("monsterPrefabDatabase", "Assets/DB/MonsterPrefabDatabase.asset"), "entries", "monsterId", Owner, true);
            }
            GameObject prefab = FindPrefab(Owner, Record.Kind);
            PreviewPrefab = prefab;
            if (SceneSource != null)
            {
                var sceneDoc = Workspace.OpenSceneComponent(SceneSource);
                PreviewPrefab = (GameObject)sceneDoc.Draft;
                Trace.Add("씬 Override 편집: " + sceneDoc.Path + " / " + SceneSource.name);
                ResolvePresentation(sceneDoc, (BattleUnitAnimator)sceneDoc.SceneDraft);
            }
            else if (prefab == null) Issues.Add("사용 대상의 전투 프리팹이 연결되지 않았습니다: " + Owner);
            else
            {
                var doc = Workspace.Open(prefab);
                var animator = ((GameObject)doc.Draft).GetComponentInChildren<BattleUnitAnimator>(true);
                if (animator == null) Issues.Add("전투 프리팹에 BattleUnitAnimator가 없습니다.");
                else ResolvePresentation(doc, animator);
            }
            if (Record.Player != null && Record.Player.Category == Category.Unique)
                ArraySection("캐릭터 컷인·이미지", Db<CharacterIconDatabase>("characterIconDatabase", "Assets/DB/CharacterIconDatabase.asset"), "entries", "CharacterId", Owner, true);
            string range = Record.Player != null ? Record.Player.RangeId : Record.Monster.RangeId;
            if (!string.IsNullOrWhiteSpace(range) && range != "0")
                ArraySection("범위 아이콘", Db<SkillRangeIconDatabase>("skillRangeIconDatabase", "Assets/DB/SkillRangeIconDatabase.asset"), "entries", "RangeId", range, true);
            ResolveSound();
            Trace.Add("엑셀은 읽기 전용. CSV·런타임 생성값을 저장하지 않습니다.");
            Trace.Add("코드 전용 AI/효과·페이즈·강화/세이브 보정은 원본 참조에서 확인합니다. 미리보기는 전투 판정을 실행하지 않습니다.");
        }

        public GameObject FindPrefab(string owner, SkillKind kind)
        {
            Object source = kind == SkillKind.Character
                ? Db<CharacterPrefabDatabase>("characterPrefabDatabase", "Assets/DB/CharacterPrefabDB.asset")
                : Db<MonsterPrefabDatabase>("monsterPrefabDatabase", "Assets/DB/MonsterPrefabDatabase.asset");
            if (source == null || string.IsNullOrWhiteSpace(owner)) return null;
            var so = new SerializedObject(Workspace.Current(source));
            var entry = SkillEditorProperties.Find(so.FindProperty("entries"), kind == SkillKind.Character ? "CharacterId" : "monsterId", owner);
            return entry?.FindPropertyRelative(kind == SkillKind.Character ? "BattlePrefab" : "prefab").objectReferenceValue as GameObject;
        }

        void ResolvePresentation(SkillEditDocument doc, BattleUnitAnimator animator)
        {
            var so = new SerializedObject(animator);
            if (Record.Kind == SkillKind.Character)
            {
                Object vfxDb = so.FindProperty("skillVfxDatabase").objectReferenceValue ?? Db<SkillVfxDatabase>("skillVfxDatabase", "Assets/DB/SkillVfxDatabase.asset");
                var vfxSection = ArraySection("스킬 VFX·투사체·대상 효과", vfxDb, "entries", "SkillId", Record.Id);
                if (vfxSection?.PropertyPath != null)
                {
                    var vfx = vfxSection.Serialized.FindProperty(vfxSection.PropertyPath).FindPropertyRelative("Vfx").FindPropertyRelative("prefab").objectReferenceValue as GameObject;
                    if (vfx != null) ActionVfx.Add(vfx);
                }
                Object overrideDb = so.FindProperty("skillAttackOverrideDatabase").objectReferenceValue ?? Db<SkillAttackOverrideDatabase>("skillAttackOverrideDatabase", "Assets/DB/SkillAttackOverrideDatabase.asset");
                string slot = ResolvePlayerOverride(overrideDb);
                if (Record.Player.Category == Category.Move)
                {
                    Trace.Add("이동 스킬은 Attack Override보다 공통 Move 연출이 우선합니다.");
                    ResolveClip(animator, so.FindProperty("moveStateName").stringValue, false);
                    AddComponentSection("공통 이동 VFX", doc, animator, "moveVfx", true);
                }
                else if (Record.Player.Category == Category.Passive)
                    Trace.Add("패시브는 효과/트리거에서 실행되므로 일반 공격 연출을 필수로 요구하지 않습니다.");
                else
                {
                    if (slot == null) slot = Record.Player.SkillType == SkillType.Buff ? "power" : Record.Player.SkillType == SkillType.Debuff ? "skill" : "attack1";
                    Trace.Add("선택된 연출 슬롯: " + slot + " (공유 프리팹 슬롯을 바꾸면 다른 스킬에도 적용)");
                    AddPresentation(doc, animator, "playerSkillPresentations." + slot, "캐릭터 행동 연출", true);
                    foreach (string other in SlotNames.Where(s => s != slot))
                        AddComponentSection("연출 슬롯 / " + other, doc, animator, "playerSkillPresentations." + other, true);
                }
            }
            else
            {
                var array = so.FindProperty("monsterActionPresentations");
                bool usesIds = Enumerable.Range(0, array.arraySize).Any(i => !string.IsNullOrWhiteSpace(array.GetArrayElementAtIndex(i).FindPropertyRelative("monsterSkillId").stringValue));
                var entry = usesIds ? SkillEditorProperties.Find(array, "monsterSkillId", Record.Id) : null;
                int slot = Catalog.MonsterSlot(Owner, Record.Id);
                if (!usesIds && slot > 0 && slot <= array.arraySize) entry = array.GetArrayElementAtIndex(slot - 1);
                Trace.Add(usesIds ? "몬스터 ID 지정 방식: 일치하는 ID가 없으면 순서 방식으로 돌아가지 않습니다." : "몬스터 순서 방식: 이동을 제외한 연출 순서 " + slot);
                if (entry != null) AddPresentation(doc, animator, entry.propertyPath, "몬스터 행동 연출", true);
                else if (SkillEditorCatalog.IsMove(Record.Monster))
                {
                    ResolveClip(animator, so.FindProperty("moveStateName").stringValue, false);
                    AddComponentSection("공통 이동 VFX", doc, animator, "moveVfx", true);
                }
                else
                {
                    Issues.Add("몬스터의 직접 연출 매핑이 없습니다. 기존 코드의 fallback과 구분해서 설정하세요.");
                    var section = new SkillEditSection { Title = "몬스터 행동 연출", Document = doc, Target = animator, Explanation = "10개 슬롯 중 비어 있는 슬롯에 연결합니다." };
                    section.Add = () =>
                    {
                        var edit = new SerializedObject(animator); var list = edit.FindProperty("monsterActionPresentations");
                        if (!usesIds && slot <= 0) throw new InvalidOperationException("엑셀 소유 관계에서 연출 슬롯을 결정할 수 없습니다.");
                        int index = usesIds ? Enumerable.Range(0, list.arraySize).Where(i => EmptyPresentation(list.GetArrayElementAtIndex(i))).DefaultIfEmpty(-1).First() : slot - 1;
                        if (index < 0 || index >= 10) throw new InvalidOperationException("사용 가능한 연출 슬롯이 없습니다.");
                        Undo.RecordObject(animator, "몬스터 연출 연결");
                        while (list.arraySize <= index) SkillEditorProperties.Append(list);
                        var added = list.GetArrayElementAtIndex(index);
                        SkillEditorProperties.Reset(added); SkillEditorProperties.Defaults(added);
                        // Preserve legacy mode: never introduce a single ID into an index-based prefab.
                        added.FindPropertyRelative("monsterSkillId").stringValue = usesIds ? Record.Id : "";
                        edit.ApplyModifiedProperties(); doc.Touch("monsterActionPresentations"); doc.Mark("몬스터 연출 추가: " + Record.Id);
                    };
                    Sections.Add(section);
                }
            }
            foreach (string common in new[] { "idleVfx", "moveVfx", "guardVfx", "hitVfx", "healVfx", "deathVfx", "phaseTransitionVfx", "phaseTwoIdleVfx", "projectileVfxRenderRoutingOverrides" })
                AddComponentSection("공통 / " + common, doc, animator, common, true);
            var statusDb = so.FindProperty("statusVfxDatabase")?.objectReferenceValue;
            if (statusDb != null)
            {
                var effects = (Record.Player?.EffectIds ?? Record.Monster?.EffectIds ?? "").Split(';');
                foreach (var effect in effects.Where(e => !string.IsNullOrWhiteSpace(e)))
                {
                    var status = new SerializedObject(Workspace.Current(statusDb));
                    string list = SkillEditorProperties.Find(status.FindProperty("buffEntries"), "EffectId", effect) != null ? "buffEntries" : "debuffEntries";
                    ArraySection("상태 효과 VFX / " + effect, statusDb, list, "EffectId", effect, true);
                }
            }
        }

        public static readonly string[] SlotNames = { "attack1", "attack2", "attack3", "power", "skill", "extra1", "extra2", "extra3", "extra4", "extra5" };
        public static bool EmptyPresentation(SerializedProperty entry) =>
            string.IsNullOrWhiteSpace(entry.FindPropertyRelative("monsterSkillId").stringValue) &&
            string.IsNullOrWhiteSpace(entry.FindPropertyRelative("stateName").stringValue) &&
            string.IsNullOrWhiteSpace(entry.FindPropertyRelative("prepareStateName").stringValue) &&
            !SkillEditorProperties.References(entry).Any();

        string ResolvePlayerOverride(Object source)
        {
            if (source == null) { Issues.Add("Attack Override DB가 연결되지 않았습니다."); return null; }
            var doc = Workspace.Open(source); var so = new SerializedObject(doc.Draft); var array = so.FindProperty("entries");
            SerializedProperty specific = null, shared = null;
            for (int i = 0; i < array.arraySize; i++)
            {
                var e = array.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("SkillId").stringValue.Trim() != Record.Id) continue;
                if (e.FindPropertyRelative("ApplyToAllCharacters").boolValue) shared ??= e;
                else if (e.FindPropertyRelative("CharacterId").stringValue.Trim() == Owner) specific ??= e;
            }
            var selected = specific ?? shared;
            var section = new SkillEditSection { Title = "스킬 애니메이션 Override", Target = doc.Draft, Document = doc,
                PropertyPath = selected?.propertyPath, Shared = specific == null && shared != null,
                Explanation = doc.Path + " / 캐릭터별 설정 > 공통 설정 > 기본 연출" };
            section.LockedFields.UnionWith(new[] { "CharacterId", "SkillId", "ApplyToAllCharacters" });
            section.Add = () =>
            {
                var edit = new SerializedObject(doc.Draft); var list = edit.FindProperty("entries");
                Undo.RecordObject(doc.Draft, "캐릭터별 Override 추가");
                var added = SkillEditorProperties.Append(list);
                added.FindPropertyRelative("CharacterId").stringValue = Owner;
                added.FindPropertyRelative("SkillId").stringValue = Record.Id;
                added.FindPropertyRelative("AttackSlot").enumValueIndex = 1;
                edit.ApplyModifiedProperties(); doc.Mark("캐릭터별 Override 추가: " + Owner + "/" + Record.Id);
            };
            if (selected != null)
            {
                string propertyPath = selected.propertyPath;
                section.Remove = () =>
                {
                    var edit = new SerializedObject(doc.Draft);
                    int index = int.Parse(propertyPath.Split('[').Last().TrimEnd(']'));
                    Undo.RecordObject(doc.Draft, "Override 연결 해제");
                    edit.FindProperty("entries").DeleteArrayElementAtIndex(index);
                    edit.ApplyModifiedProperties(); doc.Mark("Override 해제: " + Record.Id);
                };
            }
            Sections.Add(section);
            int value = selected?.FindPropertyRelative("AttackSlot").enumValueIndex ?? 0;
            return value > 0 && value <= SlotNames.Length ? SlotNames[value - 1] : null;
        }

        void AddComponentSection(string title, SkillEditDocument doc, Component target, string path, bool shared)
        {
            var so = new SerializedObject(target); var property = so.FindProperty(path);
            if (property == null) return;
            var section = new SkillEditSection { Title = title, Target = target, Document = doc, PropertyPath = path,
                Shared = shared, Explanation = doc.Path + " → " + path };
            section.LockedFields.Add("monsterSkillId");
            Sections.Add(section); Collect(property);
        }

        void AddPresentation(SkillEditDocument doc, BattleUnitAnimator animator, string path, string title, bool shared)
        {
            AddComponentSection(title, doc, animator, path, shared);
            var property = new SerializedObject(animator).FindProperty(path);
            ResolveClip(animator, property.FindPropertyRelative("stateName").stringValue, false);
            ResolveClip(animator, property.FindPropertyRelative("prepareStateName").stringValue, true);
            PrepareDuration = property.FindPropertyRelative("prepareDuration").floatValue;
            var ready = property.FindPropertyRelative("prepareVfx").FindPropertyRelative("prefab").objectReferenceValue as GameObject;
            var action = property.FindPropertyRelative("vfx").FindPropertyRelative("prefab").objectReferenceValue as GameObject;
            if (ready != null) PrepareVfx.Add(ready); if (action != null) ActionVfx.Add(action);
        }

        void ResolveClip(BattleUnitAnimator unit, string state, bool prepare)
        {
            if (string.IsNullOrWhiteSpace(state)) return;
            var so = new SerializedObject(unit);
            var animator = so.FindProperty("animator").objectReferenceValue as Animator ?? unit.GetComponentInChildren<Animator>(true);
            if (animator == null) { Issues.Add("Animator가 없습니다."); return; }
            RuntimeAnimatorController runtime = animator.runtimeAnimatorController;
            var overrides = runtime as AnimatorOverrideController;
            var controller = (overrides != null ? overrides.runtimeAnimatorController : runtime) as AnimatorController;
            if (controller == null) { Issues.Add("Animator Controller를 확인할 수 없습니다."); return; }
            var states = controller.layers.SelectMany(l => States(l.stateMachine)).ToList();
            if (Owner == "Mon_12_2")
            {
                string phase = ArabellaPhaseTransition.ResolvePhaseTwoAnimationState(state);
                if (states.Any(s => s.name == phase)) { Trace.Add(state + " → 2페이즈 " + phase); state = phase; }
            }
            var resolved = states.FirstOrDefault(s => s.name == state);
            if (resolved == null) { Issues.Add("Animator State 누락: " + state); return; }
            foreach (var clip in MotionClips(resolved.motion))
            {
                var actual = overrides != null ? overrides[clip] ?? clip : clip;
                if (!Clips.Contains(actual)) Clips.Add(actual);
                if (prepare) PrepareClip ??= actual; else ActionClip ??= actual;
            }
            Trace.Add("Animator: " + AssetDatabase.GetAssetPath(runtime) + " / " + state);
            if (resolved.motion is BlendTree) Trace.Add("BlendTree는 개별 클립으로 미리봅니다. 실제 혼합은 실행 검증이 필요합니다.");
        }

        static IEnumerable<AnimatorState> States(AnimatorStateMachine machine) => machine.states.Select(s => s.state)
            .Concat(machine.stateMachines.SelectMany(m => States(m.stateMachine)));
        static IEnumerable<AnimationClip> MotionClips(Motion motion)
        {
            if (motion is AnimationClip clip) yield return clip;
            else if (motion is BlendTree tree)
                foreach (var child in tree.children)
                    foreach (var c in MotionClips(child.motion)) yield return c;
        }

        void ResolveSound()
        {
            if (SoundSource == null) { Issues.Add("Sound DB가 연결되지 않았습니다."); return; }
            var soundDoc = Workspace.Open(SoundSource);
            var sound = new SerializedObject(soundDoc.Draft);
            var direct = ArraySection("스킬 독립 사운드", SoundSource, "skillSfxList", "key", Record.Key);
            if (direct?.PropertyPath != null)
            {
                var entry = direct.Serialized.FindProperty(direct.PropertyPath);
                var cues = entry.FindPropertyRelative("cues");
                for (int i = 0; i < cues.arraySize; i++)
                {
                    var cue = cues.GetArrayElementAtIndex(i);
                    SoundCues.Add(new VfxSoundCue { clip = cue.FindPropertyRelative("clip").objectReferenceValue as AudioClip,
                        delay = cue.FindPropertyRelative("delay").floatValue + PrepareDuration,
                        volume = cue.FindPropertyRelative("volume").floatValue, pitch = cue.FindPropertyRelative("pitch").floatValue });
                }
            }
            Trace.Add("스킬 독립 사운드는 기존 VFX 사운드에 추가 재생됩니다. 동일 음원의 중복 연결을 확인하세요.");
            var prefabs = Vfx.Distinct().ToArray();
            foreach (var prefab in prefabs)
            {
                if (prefab == null || !AssetDatabase.GetAssetPath(prefab).EndsWith(".prefab")) continue;
                SerializedProperty match = null;
                foreach (string list in new[] { "playerSkillVfxSfxList", "gridEffectVfxSfxList", "monsterSkillVfxSfxList" })
                {
                    var array = sound.FindProperty(list);
                    for (int i = 0; i < array.arraySize && match == null; i++)
                    { var e = array.GetArrayElementAtIndex(i); if (e.FindPropertyRelative("vfxPrefab").objectReferenceValue == prefab) match = e; }
                }
                var section = new SkillEditSection { Title = "VFX 사운드 / " + prefab.name, Document = soundDoc, Target = soundDoc.Draft,
                    PropertyPath = match?.propertyPath, Shared = true, Explanation = "이 VFX를 사용하는 모든 스킬에 적용: " + AssetDatabase.GetAssetPath(prefab) };
                section.LockedFields.Add("vfxPrefab");
                section.Add = () =>
                {
                    Undo.RecordObject(soundDoc.Draft, "VFX 사운드 연결");
                    var edit = new SerializedObject(soundDoc.Draft);
                    var array = edit.FindProperty(Record.Kind == SkillKind.Monster ? "monsterSkillVfxSfxList" : "playerSkillVfxSfxList");
                    var entry = SkillEditorProperties.Append(array);
                    entry.FindPropertyRelative("displayName").stringValue = Record.Id + " / " + prefab.name;
                    entry.FindPropertyRelative("vfxPrefab").objectReferenceValue = prefab;
                    var cue = SkillEditorProperties.Append(entry.FindPropertyRelative("cues")); SkillEditorProperties.Defaults(cue);
                    edit.ApplyModifiedProperties(); soundDoc.Mark("VFX 사운드 추가: " + prefab.name);
                };
                Sections.Add(section);
                if (match != null)
                {
                    Collect(match);
                    var cues = match.FindPropertyRelative("cues");
                    for (int i = 0; i < cues.arraySize; i++)
                    {
                        var cue = cues.GetArrayElementAtIndex(i);
                        if (ActionVfx.Contains(prefab) || PrepareVfx.Contains(prefab))
                            SoundCues.Add(new VfxSoundCue { clip = cue.FindPropertyRelative("clip").objectReferenceValue as AudioClip,
                                delay = cue.FindPropertyRelative("delay").floatValue + (PrepareVfx.Contains(prefab) ? 0 : PrepareDuration),
                                volume = cue.FindPropertyRelative("volume").floatValue,
                                pitch = cue.FindPropertyRelative("pitch").floatValue, loop = cue.FindPropertyRelative("loop").boolValue });
                    }
                }
                if (prefab.GetComponentsInChildren<DBAudioSource>(true).Length == 0) continue;
                var prefabDoc = Workspace.Open(prefab);
                foreach (var trigger in ((GameObject)prefabDoc.Draft).GetComponentsInChildren<DBAudioSource>(true))
                {
                    var triggerSo = new SerializedObject(trigger);
                    foreach (string field in new[] { "soundId", "volume", "playDelay", "playOnEnable", "playOnDisable", "disableSoundId" })
                        AddComponentSection("내장 사운드 트리거 / " + prefab.name + " / " + trigger.name, prefabDoc, trigger, field, true);
                    string id = triggerSo.FindProperty("soundId").stringValue;
                    var entry = SkillEditorProperties.Find(sound.FindProperty("sfxList"), "id", id);
                    ArraySection("SFX 원본 / " + id, SoundSource, entry != null ? "sfxList" : "eventSfxList", "id", id, true);
                }
            }
        }

        public List<string> Validate()
        {
            var result = Workspace.Conflicts();
            foreach (var doc in Workspace.Changed)
            {
                if (!doc.IsPrefab && !doc.IsScene) ValidateKeys(doc, result);
                IEnumerable<Object> targets = doc.Targets;
                foreach (var target in targets)
                {
                    var so = new SerializedObject(target); var iterator = so.GetIterator();
                    HashSet<string> states = null;
                    if (target is BattleUnitAnimator unit)
                    {
                        var animator = so.FindProperty("animator").objectReferenceValue as Animator ?? unit.GetComponentInChildren<Animator>(true);
                        var runtime = animator != null ? animator.runtimeAnimatorController : null;
                        var controller = (runtime is AnimatorOverrideController ov ? ov.runtimeAnimatorController : runtime) as AnimatorController;
                        if (controller != null) states = controller.layers.SelectMany(l => States(l.stateMachine)).Select(s => s.name).ToHashSet();
                    }
                    while (iterator.NextVisible(true))
                    {
                        if (states != null && (iterator.name == "stateName" || iterator.name == "prepareStateName") &&
                            !string.IsNullOrWhiteSpace(iterator.stringValue) && !states.Contains(iterator.stringValue) &&
                            !doc.OriginalFields.Any(p => p.Key.EndsWith("/" + iterator.propertyPath, StringComparison.Ordinal) && p.Value == iterator.stringValue))
                            result.Add("새로 지정한 Animator State가 없습니다: " + doc.Path + " / " + iterator.stringValue);
                        if (iterator.propertyType == SerializedPropertyType.ObjectReference && iterator.objectReferenceValue == null && iterator.objectReferenceInstanceIDValue != 0 &&
                            !doc.ExistingMissingReferences.Contains(target.GetInstanceID() + ":" + iterator.propertyPath))
                            result.Add("끊어진 참조: " + doc.Path + " / " + iterator.propertyPath);
                        if (iterator.propertyType == SerializedPropertyType.ObjectReference && iterator.objectReferenceValue != null && !EditorUtility.IsPersistent(iterator.objectReferenceValue) &&
                            (!doc.IsScene || doc.SceneProperties.Any(p => iterator.propertyPath == p || iterator.propertyPath.StartsWith(p + ".", StringComparison.Ordinal))))
                        {
                            var go = iterator.objectReferenceValue as GameObject ?? (iterator.objectReferenceValue as Component)?.gameObject;
                            if (!doc.IsPrefab || go == null || (go != doc.Draft && !go.transform.IsChildOf(((GameObject)doc.Draft).transform)))
                                result.Add("임시/씬 객체는 DB에 저장할 수 없습니다: " + doc.Path + " / " + iterator.propertyPath);
                        }
                    }
                }
            }
            return result.Distinct().ToList();
        }

        static void ValidateKeys(SkillEditDocument doc, List<string> issues)
        {
            using var so = new SerializedObject(doc.Draft);
            var iterator = so.GetIterator();
            var vfxKeys = new HashSet<int>();
            bool enter = true;
            while (iterator.NextVisible(enter))
            {
                enter = false;
                if (!iterator.isArray || iterator.propertyType == SerializedPropertyType.String) continue;
                var keys = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < iterator.arraySize; i++)
                {
                    var entry = iterator.GetArrayElementAtIndex(i);
                    if (entry.propertyType != SerializedPropertyType.Generic) continue;
                    string key = null;
                    foreach (string field in new[] { "SkillId", "skillId", "iconId", "RangeId", "CharacterId", "monsterId", "key", "id", "EffectId" })
                    {
                        var p = entry.FindPropertyRelative(field);
                        if (p == null) continue;
                        key = p.stringValue?.Trim();
                        if (field == "iconId" || field == "skillId") key = key?.ToUpperInvariant();
                        break;
                    }
                    if (doc.Draft is SkillAttackOverrideDatabase)
                        key = (entry.FindPropertyRelative("ApplyToAllCharacters").boolValue ? "*" : entry.FindPropertyRelative("CharacterId").stringValue.Trim()) + ":" + key;
                    if (key != null && (key.Length == 0 || !keys.Add(key)))
                        issues.Add(doc.Path + " / " + iterator.name + ": 비어 있거나 중복된 키 " + key);
                    var prefab = entry.FindPropertyRelative("vfxPrefab");
                    if (prefab?.objectReferenceValue != null && !vfxKeys.Add(prefab.objectReferenceValue.GetInstanceID()))
                        issues.Add(doc.Path + ": 여러 사운드 목록에 같은 VFX가 있습니다. 앞선 항목만 적용됩니다.");
                }
            }
        }
    }
}
