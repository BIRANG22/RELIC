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
        public float SkillLoopDuration = 2f;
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
            SoundCues.Clear(); SkillLoopDuration = 2f; PrepareVfx.Clear(); ActionVfx.Clear(); ActionClip = null; PrepareClip = null; PrepareDuration = 0;
            if (Record == null) return;
            if (Record.SourceMissing) Issues.Add("원본 ID 없음: 기존 DB 설정은 보존됩니다.");
            if (Record.Kind == SkillKind.Character)
                ArraySection("스킬 아이콘", Db<SkillIconDatabase>("skillIconDatabase", "Assets/DB/SkillIconDatabase.asset"), "entries", "SkillId", Record.Id);
            else
            {
                var iconDb = Db<MonsterSkillIconDatabase>("monsterSkillIconDatabase", "Assets/DB/MonsterSkillIconDatabase.asset");
                if (!string.IsNullOrWhiteSpace(Record.IconKey))
                    ArraySection("몬스터 아이콘 (공유 키)", iconDb, "entries", "iconId", Record.IconKey, true);
                Trace.Add("몬스터 아이콘: 엑셀 공유 키 > UI 기본 이미지. 엑셀 키는 수정하지 않습니다.");
            }

            PreviewPrefab = FindPrefab(Owner, Record.Kind);
            var animator = PreviewPrefab != null ? PreviewPrefab.GetComponentInChildren<BattleUnitAnimator>(true) : null;
            ResolvePresentation(null, animator);
            if (animator == null) Trace.Add("미리보기 모델 없음. DB 연결은 모델 없이 편집할 수 있습니다.");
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
            SerializedObject so = animator != null ? new SerializedObject(animator) : null;
            if (Record.Kind == SkillKind.Character)
            {
                Object vfxDb = so?.FindProperty("skillVfxDatabase")?.objectReferenceValue ?? Db<SkillVfxDatabase>("skillVfxDatabase", "Assets/DB/SkillVfxDatabase.asset");
                var section = ArraySection("스킬 VFX·투사체·대상 효과", vfxDb, "entries", "SkillId", Record.Id);
                if (section?.PropertyPath != null)
                {
                    using var edit = section.Serialized;
                    var vfx = edit.FindProperty(section.PropertyPath).FindPropertyRelative("Vfx").FindPropertyRelative("prefab").objectReferenceValue as GameObject;
                    if (vfx != null) ActionVfx.Add(vfx);
                }
                Object animationDb = so?.FindProperty("skillAttackOverrideDatabase")?.objectReferenceValue ?? Db<SkillAttackOverrideDatabase>("skillAttackOverrideDatabase", "Assets/DB/SkillAttackOverrideDatabase.asset");
                string slot = ResolvePlayerOverride(animationDb);
                if (animator != null && Record.Player != null)
                {
                    if (Record.Player.Category == Category.Move)
                    {
                        ResolveClip(animator, so.FindProperty("moveStateName").stringValue, false);
                        var move = so.FindProperty("moveVfx"); Collect(move);
                        var prefab = move.FindPropertyRelative("prefab").objectReferenceValue as GameObject;
                        if (prefab != null) ActionVfx.Add(prefab);
                    }
                    else if (Record.Player.Category != Category.Passive)
                    {
                        slot ??= Record.Player.SkillType == SkillType.Buff ? "power" : Record.Player.SkillType == SkillType.Debuff ? "skill" : "attack1";
                        ReadPresentation(animator, so.FindProperty("playerSkillPresentations." + slot));
                    }
                }
            }
            else
            {
                Object animationDb = so?.FindProperty("monsterSkillAttackOverrideDatabase")?.objectReferenceValue ?? Db<MonsterSkillAttackOverrideDatabase>("monsterSkillAttackOverrideDatabase", "Assets/DB/MonsterSkillAttackOverrideDatabase.asset");
                Object vfxDb = so?.FindProperty("monsterSkillVfxDatabase")?.objectReferenceValue ?? Db<MonsterSkillVfxDatabase>("monsterSkillVfxDatabase", "Assets/DB/MonsterSkillVfxDatabase.asset");
                var animation = MonsterSection("몬스터 스킬 애니메이션", animationDb);
                var effects = MonsterSection("몬스터 스킬 VFX·투사체·대상 효과", vfxDb);
                if (animation?.PropertyPath != null)
                {
                    using var edit = animation.Serialized;
                    var entry = edit.FindProperty(animation.PropertyPath);
                    PrepareDuration = entry.FindPropertyRelative("prepareDuration").floatValue;
                    if (animator != null)
                    {
                        ResolveClip(animator, entry.FindPropertyRelative("stateName").stringValue, false);
                        ResolveClip(animator, entry.FindPropertyRelative("prepareStateName").stringValue, true);
                    }
                }
                if (effects?.PropertyPath != null)
                {
                    using var edit = effects.Serialized;
                    ReadEffects(edit.FindProperty(effects.PropertyPath));
                }
                if (animator != null && (animation?.PropertyPath == null || effects?.PropertyPath == null))
                    ReadLegacyMonsterPreview(animator, so, animation?.PropertyPath == null, effects?.PropertyPath == null);
                Trace.Add("몬스터 연출: 대상 전용 DB > 스킬 공용 DB. 미등록 항목만 기존 프리팹 설정으로 호환합니다.");
            }
            so?.Dispose();
        }

        void ReadLegacyMonsterPreview(BattleUnitAnimator animator, SerializedObject so, bool animation, bool effects)
        {
            var slots = so.FindProperty("monsterActionPresentations");
            bool usesIds = Enumerable.Range(0, slots.arraySize).Any(i => !string.IsNullOrWhiteSpace(slots.GetArrayElementAtIndex(i).FindPropertyRelative("monsterSkillId").stringValue));
            int slot = Catalog.MonsterSlot(Owner, Record.Id);
            var entry = usesIds ? SkillEditorProperties.Find(slots, "monsterSkillId", Record.Id)
                : slot > 0 && slot <= slots.arraySize ? slots.GetArrayElementAtIndex(slot - 1) : null;
            if (entry == null && SkillEditorCatalog.IsMove(Record.Monster))
            {
                if (animation) ResolveClip(animator, so.FindProperty("moveStateName").stringValue, false);
                if (effects)
                {
                    var move = so.FindProperty("moveVfx"); Collect(move);
                    var prefab = move.FindPropertyRelative("prefab").objectReferenceValue as GameObject;
                    if (prefab != null) ActionVfx.Add(prefab);
                }
                return;
            }
            if (entry == null && Record.Monster?.TimelineNotation == TimelineActionType.Attack && slot >= 1 && slot <= 3)
                entry = so.FindProperty("playerSkillPresentations.attack" + slot);
            if (entry == null) return;
            if (animation)
            {
                ResolveClip(animator, entry.FindPropertyRelative("stateName").stringValue, false);
                ResolveClip(animator, entry.FindPropertyRelative("prepareStateName").stringValue, true);
                PrepareDuration = entry.FindPropertyRelative("prepareDuration").floatValue;
            }
            if (effects) ReadEffects(entry);
        }

        SkillEditSection MonsterSection(string title, Object source)
        {
            if (source == null) { Issues.Add(title + ": DB가 연결되지 않았습니다."); return null; }
            var doc = Workspace.Open(source);
            using var so = new SerializedObject(doc.Draft);
            var list = so.FindProperty("entries");
            SerializedProperty specific = null, shared = null;
            for (int i = 0; i < list.arraySize; i++)
            {
                var entry = list.GetArrayElementAtIndex(i);
                if (!MonsterSkillPresentationLookup.Same(entry.FindPropertyRelative("SkillId").stringValue, Record.Id)) continue;
                string id = entry.FindPropertyRelative("MonsterId").stringValue;
                if (string.IsNullOrWhiteSpace(id)) shared ??= entry;
                else if (MonsterSkillPresentationLookup.Same(id, Owner)) specific ??= entry;
            }
            var selected = specific ?? shared;
            string sharedPath = shared?.propertyPath;
            var section = new SkillEditSection { Title = title, Document = doc, Target = doc.Draft,
                PropertyPath = selected?.propertyPath, Shared = specific == null && shared != null,
                Explanation = doc.Path + " / 대상 전용 > 스킬 공용 (MonsterId가 비어 있으면 공용)" };
            section.LockedFields.Add("SkillId");
            section.Add = () =>
            {
                Undo.RecordObject(doc.Draft, "몬스터 스킬 DB 연결 추가");
                using var edit = new SerializedObject(doc.Draft);
                var entries = edit.FindProperty("entries");
                for (int i = 0; i < entries.arraySize; i++)
                {
                    var candidate = entries.GetArrayElementAtIndex(i);
                    if (MonsterSkillPresentationLookup.Same(candidate.FindPropertyRelative("SkillId").stringValue, Record.Id) &&
                        MonsterSkillPresentationLookup.Same(candidate.FindPropertyRelative("MonsterId").stringValue, Owner ?? "")) return;
                }
                var entry = SkillEditorProperties.Append(entries); SkillEditorProperties.Defaults(entry);
                if (sharedPath != null)
                {
                    using var sharedSource = new SerializedObject(doc.Draft);
                    var original = sharedSource.FindProperty(sharedPath);
                    CopyFields(original, entry);
                }
                entry.FindPropertyRelative("MonsterId").stringValue = Owner ?? "";
                entry.FindPropertyRelative("SkillId").stringValue = Record.Id;
                edit.ApplyModifiedProperties(); doc.Mark(title + " 추가: " + Owner + "/" + Record.Id);
            };
            if (selected != null)
            {
                string propertyPath = selected.propertyPath;
                section.Remove = () =>
                {
                    Undo.RecordObject(doc.Draft, "몬스터 스킬 DB 연결 해제");
                    using var edit = new SerializedObject(doc.Draft);
                    int index = int.Parse(propertyPath.Split('[').Last().TrimEnd(']'));
                    edit.FindProperty("entries").DeleteArrayElementAtIndex(index);
                    edit.ApplyModifiedProperties(); doc.Mark(title + " 해제: " + Record.Id);
                };
                Collect(selected);
            }
            Sections.Add(section);
            return section;
        }

        static void CopyFields(SerializedProperty source, SerializedProperty destination)
        {
            var iterator = source.Copy(); var end = source.GetEndProperty();
            while (iterator.NextVisible(true) && !SerializedProperty.EqualContents(iterator, end))
            {
                string suffix = iterator.propertyPath.Substring(source.propertyPath.Length + 1);
                var target = destination.FindPropertyRelative(suffix);
                if (target != null && iterator.propertyType != SerializedPropertyType.Generic) target.boxedValue = iterator.boxedValue;
            }
        }

        void ReadEffects(SerializedProperty property)
        {
            Collect(property);
            var ready = property.FindPropertyRelative("prepareVfx")?.FindPropertyRelative("prefab")?.objectReferenceValue as GameObject;
            var action = property.FindPropertyRelative("vfx")?.FindPropertyRelative("prefab")?.objectReferenceValue as GameObject;
            if (ready != null) PrepareVfx.Add(ready);
            if (action != null) ActionVfx.Add(action);
        }

        void ReadPresentation(BattleUnitAnimator animator, SerializedProperty property)
        {
            if (property == null) return;
            ResolveClip(animator, property.FindPropertyRelative("stateName").stringValue, false);
            ResolveClip(animator, property.FindPropertyRelative("prepareStateName").stringValue, true);
            PrepareDuration = property.FindPropertyRelative("prepareDuration").floatValue;
            ReadEffects(property);
        }

        public string[] AnimationStates()
        {
            var unit = PreviewPrefab != null ? PreviewPrefab.GetComponentInChildren<BattleUnitAnimator>(true) : null;
            if (unit == null) return Array.Empty<string>();
            using var so = new SerializedObject(unit);
            var animator = so.FindProperty("animator").objectReferenceValue as Animator ?? unit.GetComponentInChildren<Animator>(true);
            var runtime = animator != null ? animator.runtimeAnimatorController : null;
            var controller = (runtime is AnimatorOverrideController overrides ? overrides.runtimeAnimatorController : runtime) as AnimatorController;
            return controller == null ? Array.Empty<string>() : controller.layers.SelectMany(l => States(l.stateMachine)).Select(s => s.name).Distinct().OrderBy(s => s).ToArray();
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
                SkillLoopDuration = entry.FindPropertyRelative("loopDuration").floatValue;
                var cues = entry.FindPropertyRelative("cues");
                for (int i = 0; i < cues.arraySize; i++)
                {
                    var cue = cues.GetArrayElementAtIndex(i);
                    SoundCues.Add(ReadCue(cue, PrepareDuration));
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
                if (match != null)
                {
                    Collect(match);
                    var cues = match.FindPropertyRelative("cues");
                    for (int i = 0; i < cues.arraySize; i++)
                    {
                        var cue = cues.GetArrayElementAtIndex(i);
                        if (ActionVfx.Contains(prefab) || PrepareVfx.Contains(prefab))
                            SoundCues.Add(ReadCue(cue, PrepareVfx.Contains(prefab) ? 0 : PrepareDuration));
                    }
                }

            }
        }

        // 미리보기에서 게임과 같은 설정으로 재생할 수 있도록 큐 설정을 모두 읽습니다.
        static VfxSoundCue ReadCue(SerializedProperty cue, float delayOffset) => new VfxSoundCue
        {
            clip = cue.FindPropertyRelative("clip").objectReferenceValue as AudioClip,
            delay = cue.FindPropertyRelative("delay").floatValue + delayOffset,
            volume = cue.FindPropertyRelative("volume").floatValue,
            pitch = cue.FindPropertyRelative("pitch").floatValue,
            loop = cue.FindPropertyRelative("loop").boolValue,
            playOncePerAction = cue.FindPropertyRelative("playOncePerAction").boolValue,
            useRandomPitch = cue.FindPropertyRelative("useRandomPitch").boolValue,
            randomPitchMin = cue.FindPropertyRelative("randomPitchMin").floatValue,
            randomPitchMax = cue.FindPropertyRelative("randomPitchMax").floatValue
        };

        public List<string> Validate()
        {
            var result = Workspace.Conflicts();
            foreach (var doc in Workspace.Changed)
            {
                if (!doc.IsPrefab && !doc.IsScene) ValidateKeys(doc, result);
                if (doc.Draft is MonsterSkillAttackOverrideDatabase) ValidateMonsterStates(doc, result);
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

        void ValidateMonsterStates(SkillEditDocument doc, List<string> issues)
        {
            using var so = new SerializedObject(doc.Draft);
            var entries = so.FindProperty("entries");
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                string id = entry.FindPropertyRelative("SkillId").stringValue;
                string monsterId = entry.FindPropertyRelative("MonsterId").stringValue;
                var owners = string.IsNullOrWhiteSpace(monsterId)
                    ? Catalog.Monsters.Where(m => m.GetPossibleSkillIds().Contains(id)).Select(m => m.MonsterId).ToArray()
                    : new[] { monsterId };
                foreach (string field in new[] { "stateName", "prepareStateName" })
                {
                    var state = entry.FindPropertyRelative(field);
                    if (string.IsNullOrWhiteSpace(state.stringValue)) continue;
                    if (doc.OriginalFields.TryGetValue(state.propertyPath, out string previous) && previous == state.stringValue) continue;
                    foreach (string actorId in owners)
                    {
                        var prefab = FindPrefab(actorId, SkillKind.Monster);
                        if (prefab == null) continue;
                        var checker = new SkillEditorResolver { PreviewPrefab = prefab };
                        var states = checker.AnimationStates();
                        if (states.Length > 0 && !states.Contains(state.stringValue))
                            issues.Add(id + " / " + actorId + ": Animator State 없음: " + state.stringValue);
                    }
                }
                if (entry.FindPropertyRelative("prepareDuration").floatValue < 0)
                    issues.Add(id + ": 준비 시간은 0 이상이어야 합니다.");
            }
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
                    if ((doc.Draft is MonsterSkillAttackOverrideDatabase || doc.Draft is MonsterSkillVfxDatabase) && string.IsNullOrWhiteSpace(key))
                        issues.Add(doc.Path + ": 스킬 ID가 비어 있습니다.");
                    if (doc.Draft is MonsterSkillAttackOverrideDatabase || doc.Draft is MonsterSkillVfxDatabase)
                        key = entry.FindPropertyRelative("MonsterId").stringValue.Trim().ToUpperInvariant() + ":" + key?.ToUpperInvariant();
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
