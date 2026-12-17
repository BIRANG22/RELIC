using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Relic.Gameplay.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using AssetDatabase = UnityEditor.AssetDatabase;

namespace Relic.Editor.SkillWorkbench
{
    public sealed partial class SkillWorkbenchWindow : EditorWindow
    {
        SkillEditorCatalog catalog;
        SkillEditorTransaction workspace;
        SkillEditorResolver resolver;
        SkillEditorPreview preview;
        SkillRecord selected;
        DataManager context;
        SoundDatabase sound;
        string query = "";
        int kind;
        string gradeFilter = "전체", ownerFilter = "전체";
        double nextSourceCheck;
        long sourceStamp;
        int tab;
        string owner;
        string error;
        Vector2 listScroll, detailScroll;
        readonly Dictionary<string, bool> folds = new();
        readonly List<string> validation = new();
        readonly List<string> audit = new();
        List<string> codeReferences;
        List<string> assetReferences;
        bool rebuild;
        bool reloadLocked;
        Vector2 previewScroll;
        bool showPreviewPanel = true;
        float previewWidth = 420f;
        bool draggingPreviewSplitter;
        const string PreviewPanelPrefKey = "Relic.SkillWorkbench.ShowPreviewPanel";
        const string PreviewWidthPrefKey = "Relic.SkillWorkbench.PreviewWidth";
        const float PreviewMinWidth = 300f, PreviewMaxWidth = 900f;

        [MenuItem("Tools/Relic/Skill Workbench")]
        public static void Open() => GetWindow<SkillWorkbenchWindow>("스킬 통합 편집기");

        void OnEnable()
        {
            minSize = new Vector2(1300, 700);
            showPreviewPanel = EditorPrefs.GetBool(PreviewPanelPrefKey, true);
            previewWidth = Mathf.Clamp(EditorPrefs.GetFloat(PreviewWidthPrefKey, 420f), PreviewMinWidth, PreviewMaxWidth);
            workspace = new SkillEditorTransaction();
            preview = new SkillEditorPreview();
            sound = AssetDatabase.LoadAssetAtPath<SoundDatabase>("Assets/DB/SoundDatabase.asset");
            Undo.undoRedoPerformed += OnUndo;
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            saveChangesMessage = "스킬 편집본이 저장되지 않았습니다. 저장하거나 변경을 취소하세요.";
            LoadCatalog();
        }
        void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndo; EditorApplication.update -= Tick;
            AssemblyReloadEvents.beforeAssemblyReload -= BeforeReload;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            preview?.Dispose(); workspace?.Dispose();
            if (reloadLocked) { reloadLocked = false; EditorApplication.UnlockReloadAssemblies(); }
        }
        void BeforeReload()
        {
            if (workspace?.HasChanges == true)
                Debug.LogWarning("[Skill Workbench] 스크립트 재컴파일로 임시 편집본이 해제됩니다. 원본 에셋은 수정되지 않았습니다.");
        }
        void PlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                if (workspace?.HasChanges == true)
                {
                    EditorApplication.isPlaying = false;
                    error = "스킬 편집 내용을 저장하거나 취소한 뒤 재생 모드를 시작하세요.";
                    return;
                }
                preview?.Dispose(); preview = null;
                workspace?.Dispose(); resolver = null;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                preview ??= new SkillEditorPreview();
                Resolve();
            }
        }
        void OnUndo()
        {
            if (workspace != null) foreach (var doc in workspace.Documents) doc.RefreshDirty();
            rebuild = true; Repaint();
        }
        void Tick()
        {
            if (rebuild) { rebuild = false; Resolve(); }
            if (!EditorApplication.isPlayingOrWillChangePlaymode && EditorApplication.timeSinceStartup >= nextSourceCheck)
            {
                nextSourceCheck = EditorApplication.timeSinceStartup + 1;
                try
                {
                    long stamp = File.GetLastWriteTimeUtc(SkillEditorCatalog.SourcePath).Ticks;
                    if (stamp != sourceStamp) Refresh();
                }
                catch (IOException) { /* Excel may still be saving. Retry without discarding drafts. */ }
            }
            hasUnsavedChanges = workspace?.HasChanges == true;
            if (hasUnsavedChanges && !reloadLocked) { reloadLocked = true; EditorApplication.LockReloadAssemblies(); }
            else if (!hasUnsavedChanges && reloadLocked) { reloadLocked = false; EditorApplication.UnlockReloadAssemblies(); }
            if (preview?.Playing == true) Repaint();
        }
        public override void SaveChanges()
        {
            if (Save()) base.SaveChanges();
        }
        public override void DiscardChanges()
        {
            workspace?.Dispose(); hasUnsavedChanges = false; base.DiscardChanges();
        }
        void LoadCatalog()
        {
            try { var next = new SkillEditorCatalog(); next.Load(); catalog = next; sourceStamp = File.GetLastWriteTimeUtc(SkillEditorCatalog.SourcePath).Ticks; error = null; }
            catch (Exception ex) { error = ex.Message; }
        }
        void Select(SkillRecord record)
        {
            selected = record; owner = catalog.Owners(record).FirstOrDefault() ?? "";
            detailScroll = Vector2.zero; codeReferences = null; assetReferences = null;
            Resolve();
            AutoPreview();
        }
        void Resolve()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (selected == null || workspace == null) return;
            try
            {
                resolver = new SkillEditorResolver { Catalog = catalog, Workspace = workspace, Record = selected, Owner = owner, Context = context, SoundSource = sound };
                resolver.Resolve(); error = null;
            }
            catch (Exception ex) { error = ex.Message; Debug.LogException(ex); }
        }

        void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("스킬 통합 편집기는 편집 모드에서 사용합니다. 재생 중에는 원본과 프리뷰 객체를 수정하지 않습니다.", MessageType.Info);
                return;
            }
            preview ??= new SkillEditorPreview();
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("엑셀 읽기 전용", GUILayout.Width(110));
                query = GUILayout.TextField(query, GUI.skin.FindStyle("ToolbarSearchTextField") ?? EditorStyles.toolbarTextField, GUILayout.MinWidth(120));
                int nextKind = EditorGUILayout.Popup(kind, new[] { "전체", "캐릭터", "몬스터" }, EditorStyles.toolbarPopup, GUILayout.Width(85));
                if (nextKind != kind) { kind = nextKind; gradeFilter = ownerFilter = "전체"; }
                if (GUILayout.Button("목록 새로고침", EditorStyles.toolbarButton, GUILayout.Width(100))) Refresh();
                bool nextShowPreview = GUILayout.Toggle(showPreviewPanel, "미리보기 패널", EditorStyles.toolbarButton, GUILayout.Width(90));
                if (nextShowPreview != showPreviewPanel) { showPreviewPanel = nextShowPreview; EditorPrefs.SetBool(PreviewPanelPrefKey, showPreviewPanel); }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("변경 검토", EditorStyles.toolbarButton)) tab = 3;
                using (new EditorGUI.DisabledScope(!workspace.HasChanges || EditorApplication.isPlayingOrWillChangePlaymode))
                    if (GUILayout.Button("검증 후 저장", EditorStyles.toolbarButton)) Save();
                using (new EditorGUI.DisabledScope(!workspace.HasChanges))
                    if (GUILayout.Button("변경 취소", EditorStyles.toolbarButton) && EditorUtility.DisplayDialog("변경 취소", "모든 임시 편집을 취소할까요? 원본은 유지됩니다.", "취소하기", "계속 편집"))
                    { workspace.Dispose(); hasUnsavedChanges = false; Refresh(); Resolve(); }
            }
            DrawFilters();
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (catalog == null) return;
            if (kind == 2)
            {
                bool nextMechanics = GUILayout.Toolbar(showMechanics ? 1 : 0, new[] { "몬스터 스킬", "특수 기믹·특성" }) == 1;
                if (nextMechanics != showMechanics) { showMechanics = nextMechanics; tab = 0; }
                if (showMechanics)
                {
                    if (tab == 3) { DrawChanges(); if (GUILayout.Button("기믹으로 돌아가기")) tab = 0; }
                    else DrawMonsterMechanics();
                    return;
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawList();
                using (new EditorGUILayout.VerticalScope())
                {
                    if (selected == null) EditorGUILayout.HelpBox("왼쪽에서 스킬을 선택하세요. 조회만으로 DB 항목을 만들지 않습니다.", MessageType.Info);
                    else DrawDetails();
                }
                // 미리보기를 연결·편집 칸과 함께 볼 수 있도록 오른쪽에 따로 둡니다.
                if (showPreviewPanel && selected != null)
                {
                    DrawPreviewSplitter();
                    using (new EditorGUILayout.VerticalScope(GUILayout.Width(previewWidth)))
                    {
                        EditorGUILayout.LabelField("미리보기", EditorStyles.boldLabel);
                        using (var scroll = new EditorGUILayout.ScrollViewScope(previewScroll))
                        {
                            previewScroll = scroll.scrollPosition;
                            DrawPreview();
                        }
                    }
                }
            }
            EditorGUILayout.LabelField("스킬 " + catalog.Skills.Count + "개  |  변경 파일 " + workspace.Changed.Count() + "개  |  " + SkillEditorCatalog.SourcePath, EditorStyles.miniLabel);
        }

        void Refresh()
        {
            string key = selected?.Key;
            string previousOwner = owner;
            var previous = catalog;
            LoadCatalog();
            if (catalog == previous) return;
            // Preserve removed IDs still being edited, and never dispose the transaction here.
            if (previous != null)
                foreach (var old in previous.Skills.Where(s => !catalog.Skills.Any(n => n.Key == s.Key)))
                { old.SourceMissing = true; catalog.Skills.Add(old); }
            selected = catalog.Skills.FirstOrDefault(s => s.Key == key);
            if (selected != null)
            {
                owner = string.IsNullOrEmpty(previousOwner) && selected.Kind == SkillKind.Monster ? "" : catalog.Owners(selected).Contains(previousOwner) ? previousOwner : catalog.Owners(selected).FirstOrDefault() ?? "";
                Resolve();
            }
            Repaint();
        }

        void DrawFilters()
        {
            if (catalog == null) return;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (kind == 2)
                {
                    string[] grades = { "전체", "보스", "엘리트", "노말", "미분류" };
                    int next = EditorGUILayout.Popup("중분류", Mathf.Max(0, Array.IndexOf(grades, gradeFilter)), grades, GUILayout.Width(260));
                    if (grades[next] != gradeFilter) { gradeFilter = grades[next]; ownerFilter = "전체"; }
                }
                if (kind != 0)
                {
                    var ids = new List<string> { "전체", "미연결" };
                    if (kind == 1) { ids.Add("공용"); ids.AddRange(catalog.Characters.Select(c => c.CharacterId)); }
                    else ids.AddRange(catalog.Monsters.Where(m => gradeFilter == "전체" || SkillEditorCatalog.GradeName(m.Grade) == gradeFilter).Select(m => m.MonsterId));
                    ids = ids.Distinct().ToList();
                    var labels = ids.Select(id => ids.IndexOf(id) < (kind == 1 ? 3 : 2) ? id : catalog.OwnerName(kind == 1 ? SkillKind.Character : SkillKind.Monster, id) + " (" + id + ")").ToArray();
                    ownerFilter = ids[EditorGUILayout.Popup("소분류", Mathf.Max(0, ids.IndexOf(ownerFilter)), labels, GUILayout.Width(360))];
                }
            }
        }

        bool Visible(SkillRecord skill)
        {
            if (kind == 1 && skill.Kind != SkillKind.Character || kind == 2 && skill.Kind != SkillKind.Monster) return false;
            var owners = catalog.Owners(skill);
            if (kind == 2 && gradeFilter != "전체" && !catalog.Monsters.Any(m => owners.Contains(m.MonsterId) && SkillEditorCatalog.GradeName(m.Grade) == gradeFilter)) return false;
            if (kind != 0 && ownerFilter != "전체")
            {
                if (ownerFilter == "미연결") { if (owners.Length > 0) return false; }
                else if (ownerFilter == "공용") { if (!string.Equals(skill.Player?.CharacterId, "ALL", StringComparison.OrdinalIgnoreCase)) return false; }
                else if (!owners.Contains(ownerFilter)) return false;
            }
            string search = skill.Id + " " + skill.Name + " " + string.Join(" ", owners.Select(id => id + " " + catalog.OwnerName(skill.Kind, id)));
            return string.IsNullOrWhiteSpace(query) || search.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        Sprite ListIcon(SkillRecord skill)
        {
            if (skill.Kind == SkillKind.Character)
            {
                var db = context != null ? context.SkillIconDatabase : AssetDatabase.LoadAssetAtPath<SkillIconDatabase>("Assets/DB/SkillIconDatabase.asset");
                if (db == null) return null;
                using var so = new SerializedObject(workspace.Current(db));
                return SkillEditorProperties.Find(so.FindProperty("entries"), "SkillId", skill.Id)?.FindPropertyRelative("Icon")?.objectReferenceValue as Sprite;
            }
            var monsterDb = context != null ? context.MonsterSkillIconDatabase : AssetDatabase.LoadAssetAtPath<MonsterSkillIconDatabase>("Assets/DB/MonsterSkillIconDatabase.asset");
            if (monsterDb == null) return null;
            using var edit = new SerializedObject(workspace.Current(monsterDb));
            var sprite = SkillEditorProperties.Find(edit.FindProperty("skillOverrides"), "skillId", skill.Id)?.FindPropertyRelative("sprite")?.objectReferenceValue as Sprite;
            return sprite != null ? sprite : SkillEditorProperties.Find(edit.FindProperty("entries"), "iconId", skill.IconKey)?.FindPropertyRelative("sprite")?.objectReferenceValue as Sprite;
        }

        void DrawList()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(340)))
            using (var scroll = new EditorGUILayout.ScrollViewScope(listScroll))
            {
                listScroll = scroll.scrollPosition;
                foreach (var skill in catalog.Skills.Where(Visible))
                {
                    var ids = catalog.Owners(skill);
                    string names = string.Join(", ", ids.Select(id => catalog.OwnerName(skill.Kind, id)).Distinct());
                    string classification = skill.Kind == SkillKind.Character ? "캐릭터 / " + (skill.Player?.CharacterId == "ALL" ? "공용" : names) :
                        "몬스터 / " + string.Join(", ", catalog.Monsters.Where(m => ids.Contains(m.MonsterId)).Select(m => SkillEditorCatalog.GradeName(m.Grade)).Distinct()) + " / " + names;
                    if (ids.Length == 0) classification = (skill.Kind == SkillKind.Character ? "캐릭터" : "몬스터") + " / 미연결";
                    Rect rect = GUILayoutUtility.GetRect(320, 64, GUILayout.ExpandWidth(true));
                    var style = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(62, 4, 4, 4), fontSize = 11,
                        fontStyle = selected?.Key == skill.Key ? FontStyle.Bold : FontStyle.Normal };
                    string label = classification + "\n" + skill.Id + " / " + skill.Name + (skill.SourceMissing ? " [원본 ID 없음]" : !skill.HasDatabaseConnection ? " [DB 미연결]" : "");
                    if (GUI.Button(rect, label, style))
                    {
                        Select(skill);
                        if (ids.Contains(ownerFilter)) { owner = ownerFilter; Resolve(); AutoPreview(); }
                    }
                    var icon = ListIcon(skill);
                    var iconRect = new Rect(rect.x + 5, rect.y + 7, 50, 50);
                    if (icon != null)
                    {
                        var texture = AssetPreview.GetAssetPreview(icon) ?? AssetPreview.GetMiniThumbnail(icon);
                        if (texture != null) GUI.DrawTexture(iconRect, texture, ScaleMode.ScaleToFit);
                    }
                    else GUI.Label(iconRect, "아이콘\n미설정", EditorStyles.centeredGreyMiniLabel);
                }
            }
        }

        void DrawDetails()
        {
            EditorGUILayout.LabelField(selected.Id + "  " + selected.Name, EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                string[] owners = catalog.Owners(selected);
                if (selected.Kind == SkillKind.Monster) owners = new[] { "" }.Concat(owners).ToArray();
                if (owners.Length > 0)
                {
                    int current = Mathf.Max(0, Array.IndexOf(owners, owner));
                    int next = EditorGUILayout.Popup("사용 대상 / 페이즈", current, owners.Select(id => string.IsNullOrEmpty(id) ? "공용 설정" : catalog.OwnerName(selected.Kind, id) + " (" + id + ")").ToArray());
                    if (next != current) { owner = owners[next]; Resolve(); AutoPreview(); }
                }
                else EditorGUILayout.LabelField("엑셀의 사용 대상 연결 없음");
            }
            var newContext = EditorGUILayout.ObjectField("기준 DataManager", context, typeof(DataManager), true) as DataManager;
            var newSound = EditorGUILayout.ObjectField("기준 Sound DB", sound, typeof(SoundDatabase), false) as SoundDatabase;
            if (newContext != context || newSound != sound)
            { context = newContext; sound = newSound; Resolve(); }
            EditorGUILayout.LabelField("스킬 ID별 DB 연결 편집 · 엑셀은 목록과 분류 조회에만 사용", EditorStyles.wordWrappedMiniLabel);
            if (showPreviewPanel)
            {
                // 미리보기는 오른쪽 패널에 있으므로 탭에서는 뺍니다. (내부 탭 번호 0·2·3은 그대로 사용)
                if (tab == 1) tab = 0;
                int[] tabMap = { 0, 2, 3 };
                int shownTab = Mathf.Max(0, Array.IndexOf(tabMap, tab));
                tab = tabMap[GUILayout.Toolbar(shownTab, new[] { "연결·편집", "원본·적용 경로", "변경·검증" })];
            }
            else tab = GUILayout.Toolbar(tab, new[] { "연결·편집", "미리보기", "원본·적용 경로", "변경·검증" });
            using (var scroll = new EditorGUILayout.ScrollViewScope(detailScroll))
            {
                detailScroll = scroll.scrollPosition;
                switch (tab)
                {
                    case 0: DrawSections(); break;
                    case 1: DrawPreview(); break;
                    case 2: DrawReferences(); break;
                    case 3: DrawChanges(); break;
                }
            }
        }

        void DrawSections()
        {
            if (resolver == null) return;
            foreach (var issue in resolver.Issues) EditorGUILayout.HelpBox(issue, MessageType.Warning);
            foreach (var section in resolver.Sections.ToArray())
            {
                string key = section.Document.Path + "/" + section.PropertyPath + "/" + section.Title;
                if (!folds.ContainsKey(key)) folds[key] = section.Title.StartsWith("스킬") || section.Title.Contains("행동 연출") || section.PropertyPath == null;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    folds[key] = EditorGUILayout.Foldout(folds[key], section.Title + (section.PropertyPath == null ? " · 미설정" : "") + (section.Shared ? " · 공유" : ""), true);
                    if (!folds[key]) continue;
                    EditorGUILayout.LabelField(section.Explanation, EditorStyles.wordWrappedMiniLabel);
                    if (section.Shared) EditorGUILayout.LabelField("공유 원본을 수정합니다. 원본·적용 경로 탭에서 사용처를 확인하세요.", EditorStyles.wordWrappedMiniLabel);
                    if (section.PropertyPath == null)
                    {
                        if (section.Add != null && GUILayout.Button("설정 추가")) Execute(section.Add);
                        continue;
                    }
                    using (var so = section.Serialized)
                    {
                        so.Update();
                        var property = so.FindProperty(section.PropertyPath);
                        if (property == null) { rebuild = true; continue; }
                        EditorGUI.BeginChangeCheck();
                        DrawProperty(property, section.LockedFields);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(section.Target, "스킬 설정 수정");
                            so.ApplyModifiedProperties();
                            section.Document.Touch(section.PropertyPath);
                            section.Document.Mark(selected.Key + " / " + section.Title);
                            hasUnsavedChanges = workspace.HasChanges;
                            selected.HasDatabaseConnection = true;
                            rebuild = true;
                        }
                    }
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("원본 위치")) EditorGUIUtility.PingObject(section.Document.Original);
                        if (section.Shared && section.Title.StartsWith("몬스터 스킬") && !string.IsNullOrEmpty(owner) && GUILayout.Button("현재 몬스터 전용 설정 추가")) Execute(section.Add);
                        if (section.Shared && section.Title == "스킬 애니메이션 Override" && GUILayout.Button("현재 캐릭터 전용 설정 추가")) Execute(section.Add);
                        if (section.Remove != null && GUILayout.Button("연결 해제") && EditorUtility.DisplayDialog("연결 해제", section.Shared ? "공유 항목입니다. 이 항목을 사용하는 다른 스킬도 영향을 받습니다." : "이 연결을 해제할까요?", "해제", "취소")) Execute(section.Remove);
                    }
                }
            }
        }

        void DrawProperty(SerializedProperty property, HashSet<string> locked)
        {
            if (property.propertyType != SerializedPropertyType.Generic || property.isArray)
            {
                using (new EditorGUI.DisabledScope(locked.Contains(property.name))) DrawField(property);
                return;
            }
            var iterator = property.Copy(); var end = property.GetEndProperty(); bool enter = true;
            while (iterator.NextVisible(enter) && !SerializedProperty.EqualContents(iterator, end))
            {
                using (new EditorGUI.DisabledScope(locked.Contains(iterator.name))) DrawField(iterator);
                enter = false;
            }
        }

        void DrawField(SerializedProperty property)
        {
            if (property.propertyType == SerializedPropertyType.String && property.name == "MonsterId")
            {
                var ids = new[] { "" }.Concat(catalog.Monsters.Select(m => m.MonsterId)).Distinct().ToList();
                if (!ids.Contains(property.stringValue)) ids.Add(property.stringValue);
                int current = ids.IndexOf(property.stringValue);
                int next = EditorGUILayout.Popup("적용 대상", Mathf.Max(0, current), ids.Select(id => id.Length == 0 ? "모든 몬스터 (공용)" : catalog.OwnerName(SkillKind.Monster, id) + " (" + id + ")").ToArray());
                if (next != current) property.stringValue = ids[next];
                return;
            }
            if (property.propertyType == SerializedPropertyType.String && (property.name == "stateName" || property.name == "prepareStateName"))
            {
                var states = resolver?.AnimationStates() ?? Array.Empty<string>();
                if (states.Length == 0) { EditorGUILayout.PropertyField(property); return; }
                var options = new[] { "" }.Concat(states).ToList();
                if (!options.Contains(property.stringValue)) options.Add(property.stringValue);
                int current = options.IndexOf(property.stringValue);
                int next = EditorGUILayout.Popup(property.displayName, Mathf.Max(0, current), options.Select(s => string.IsNullOrEmpty(s) ? "미설정" : s).ToArray());
                if (next != current) property.stringValue = options[next];
                return;
            }
            bool array = property.isArray && property.propertyType != SerializedPropertyType.String;
            int size = array ? property.arraySize : 0;
            EditorGUILayout.PropertyField(property, true);
            if (array && property.arraySize > size)
                for (int i = size; i < property.arraySize; i++)
                {
                    var entry = property.GetArrayElementAtIndex(i);
                    SkillEditorProperties.Reset(entry); SkillEditorProperties.Defaults(entry);
                    var once = entry.propertyType == SerializedPropertyType.Generic ? entry.FindPropertyRelative("playOncePerAction") : null;
                    if (once != null) once.boolValue = true;
                }
        }

        void Execute(Action action)
        {
            try { action?.Invoke(); if (selected != null) selected.HasDatabaseConnection = true; hasUnsavedChanges = workspace.HasChanges; rebuild = true; GUI.FocusControl(null); }
            catch (Exception ex) { error = ex.Message; }
        }

        // 미리보기 패널이 켜져 있으면, 스킬(또는 사용 대상)을 고르는 즉시 준비 + 행동 연출을 불러와 재생합니다.
        void AutoPreview()
        {
            if (!showPreviewPanel || resolver == null || preview == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { preview.Load(resolver); preview.Playing = true; }
            catch (Exception ex) { error = ex.Message; Debug.LogException(ex); }
        }

        // 상세 칸과 미리보기 패널 사이의 경계입니다. 드래그해서 미리보기 폭을 바꿉니다.
        void DrawPreviewSplitter()
        {
            Rect rect = GUILayoutUtility.GetRect(6, 6, GUILayout.Width(6), GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(new Rect(rect.x + 2, rect.y, 1, rect.height), new Color(0f, 0f, 0f, 0.35f));
            EditorGUIUtility.AddCursorRect(rect, MouseCursor.ResizeHorizontal);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
            {
                draggingPreviewSplitter = true;
                e.Use();
            }
            else if (draggingPreviewSplitter && e.type == EventType.MouseDrag)
            {
                float max = Mathf.Max(PreviewMinWidth, Mathf.Min(PreviewMaxWidth, position.width - 340f - 300f));
                previewWidth = Mathf.Clamp(previewWidth - e.delta.x, PreviewMinWidth, max);
                e.Use();
                Repaint();
            }
            else if (draggingPreviewSplitter && e.rawType == EventType.MouseUp)
            {
                draggingPreviewSplitter = false;
                EditorPrefs.SetFloat(PreviewWidthPrefKey, previewWidth);
                e.Use();
            }
        }

        void DrawPreview()
        {
            if (resolver == null) return;
            EditorGUILayout.HelpBox("격리된 연출 미리보기입니다. 게임 스크립트·전투 판정은 실행하지 않습니다. 투사체 이동·대상 배치·렌더링 Override는 게임 실행과 다를 수 있습니다.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("준비 + 행동 미리보기")) { Resolve(); preview.Load(resolver); preview.Playing = true; }
                if (GUILayout.Button(preview.Playing ? "일시정지" : "재생")) preview.Playing = !preview.Playing;
                if (GUILayout.Button("처음")) { preview.Time = 0; preview.Playing = false; SkillEditorPreview.StopAudio(); }
                preview.Loop = GUILayout.Toggle(preview.Loop, "반복");
            }
            preview.Speed = EditorGUILayout.Slider("재생 속도", preview.Speed, .1f, 3);
            preview.Time = EditorGUILayout.Slider("시간", preview.Time, 0, preview.Duration);
            preview.Zoom = EditorGUILayout.Slider("화면 크기", preview.Zoom, .5f, 25);
            preview.Draw(GUILayoutUtility.GetRect(200, 330, GUILayout.ExpandWidth(true)));
            EditorGUILayout.LabelField(preview.Label ?? "", EditorStyles.miniLabel);
            foreach (var sprite in resolver.Sprites)
            {
                EditorGUILayout.ObjectField(sprite, typeof(Sprite), false);
                Rect rect = GUILayoutUtility.GetRect(90, 90);
                var texture = AssetPreview.GetAssetPreview(sprite) ?? AssetPreview.GetMiniThumbnail(sprite);
                if (texture != null) GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit);
            }
            foreach (var clip in resolver.Clips)
                if (GUILayout.Button("애니메이션 ▶ " + clip.name)) { preview.Load(resolver, clip); preview.Playing = true; }
            foreach (var vfx in resolver.Vfx.Distinct())
                if (GUILayout.Button("VFX ▶ " + vfx.name)) { preview.Load(resolver, null, vfx); preview.Playing = true; }
            EditorGUILayout.LabelField("음원 미리 듣기는 원본 클립입니다. 큐의 피치·볼륨·공간 설정은 게임 재생에서 적용됩니다.", EditorStyles.wordWrappedMiniLabel);
            foreach (var clip in resolver.Audio.Distinct())
                if (GUILayout.Button("사운드 ▶ " + clip.name) && !SkillEditorPreview.PlayAudio(clip)) error = "이 Unity 버전에서 오디오 미리보기를 사용할 수 없습니다.";
            if (GUILayout.Button("사운드 정지")) SkillEditorPreview.StopAudio();
        }

        void DrawReferences()
        {
            EditorGUILayout.LabelField(selected.Key + " / DB 적용 경로", EditorStyles.boldLabel);
            if (resolver != null) foreach (string trace in resolver.Trace) EditorGUILayout.HelpBox(trace, MessageType.None);
            if (GUILayout.Button("코드·씬 Override·에셋 사용처 조사")) ScanReferences();
            if (assetReferences != null) foreach (string reference in assetReferences) EditorGUILayout.SelectableLabel(reference, EditorStyles.wordWrappedMiniLabel, GUILayout.Height(34));
            if (codeReferences != null) foreach (string reference in codeReferences) EditorGUILayout.SelectableLabel(reference, EditorStyles.wordWrappedMiniLabel, GUILayout.Height(34));
            EditorGUILayout.HelpBox("다른 도구/Inspector의 변경은 저장 시 충돌 검사합니다. 코드·현지화·세이브 값은 여기서 자동 수정하지 않습니다.", MessageType.Info);
        }

        void ScanReferences()
        {
            codeReferences = new List<string>(); assetReferences = new List<string>();
            try
            {
                foreach (string path in Directory.EnumerateFiles("Assets/Project", "*.cs", SearchOption.AllDirectories))
                {
                    int line = 0;
                    foreach (string text in File.ReadLines(path))
                    {
                        line++;
                        if (text.Contains("\"" + selected.Id + "\"")) codeReferences.Add(path + ":" + line + "  " + text.Trim());
                    }
                }
                var targets = resolver.Sections.Select(s => s.Document.Path).Distinct().ToHashSet();
                foreach (string guid in AssetDatabase.FindAssets("t:Prefab t:Scene", new[] { "Assets/Project" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (targets.Contains(path)) continue;
                    var matches = AssetDatabase.GetDependencies(path, true).Where(targets.Contains).ToArray();
                    if (matches.Length > 0) assetReferences.Add(path + " → " + string.Join(", ", matches.Select(Path.GetFileName)));
                    if (path.EndsWith(".unity"))
                        foreach (string line in File.ReadLines(path).Where(l => l.Contains("propertyPath:") && (l.Contains("playerSkillPresentations") || l.Contains("monsterActionPresentations"))))
                            assetReferences.Add(path + " / 씬 Override: " + line.Trim());
                }
            }
            catch (Exception ex) { error = ex.Message; }
        }

        void DrawChanges()
        {
            if (GUILayout.Button("검증")) Validate();
            if (GUILayout.Button("전체 스킬 연결 검사")) AuditAll();
            foreach (string issue in validation) EditorGUILayout.HelpBox(issue, MessageType.Error);
            foreach (string issue in catalog.Issues) EditorGUILayout.HelpBox(issue, MessageType.Warning);
            foreach (string issue in audit) EditorGUILayout.LabelField(issue, EditorStyles.wordWrappedMiniLabel);
            foreach (var doc in workspace.Changed)
            {
                EditorGUILayout.LabelField(doc.Path, EditorStyles.boldLabel);
                foreach (string change in doc.Changes) EditorGUILayout.LabelField(change, EditorStyles.wordWrappedLabel);
                foreach (string change in doc.Diff())
                    EditorGUILayout.SelectableLabel(change, EditorStyles.wordWrappedMiniLabel, GUILayout.Height(42));
            }
            if (!workspace.HasChanges) EditorGUILayout.HelpBox("저장할 변경이 없습니다.", MessageType.Info);
        }

        void AuditAll()
        {
            audit.Clear();
            using var scanWorkspace = new SkillEditorTransaction();
            int checkedCount = 0;
            try
            {
                foreach (var skill in catalog.Skills)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("전체 스킬 연결 검사", skill.Id, (float)checkedCount / catalog.Skills.Count))
                    { audit.Add("사용자가 검사를 중단했습니다."); break; }
                    var owners = catalog.Owners(skill);
                    if (owners.Length == 0) audit.Add(skill.Key + ": 엑셀 사용 대상 없음");
                    foreach (string actor in owners)
                    {
                        var scan = new SkillEditorResolver { Catalog = catalog, Workspace = scanWorkspace, Record = skill, Owner = actor, Context = context, SoundSource = sound };
                        try
                        {
                            scan.Resolve();
                            foreach (string issue in scan.Issues) audit.Add(skill.Key + " / " + actor + ": " + issue);
                            var icon = scan.Sections.FirstOrDefault(s => s.Title == "스킬 아이콘" ||
                                s.Title == "몬스터 스킬 전용 아이콘" && s.PropertyPath != null &&
                                s.Serialized.FindProperty(s.PropertyPath).FindPropertyRelative("sprite").objectReferenceValue != null)
                                ?? scan.Sections.FirstOrDefault(s => s.Title == "몬스터 아이콘 (공유 키)");
                            if (icon == null || icon.PropertyPath == null) audit.Add(skill.Key + ": 아이콘 미설정");
                        }
                        catch (Exception ex) { audit.Add(skill.Key + " / " + actor + ": " + ex.Message); }
                    }
                    checkedCount++;
                }
                audit.Insert(0, "저장된 원본 기준 검사: " + checkedCount + "/" + catalog.Skills.Count + "개. 임시 편집본과 게임 실행 결과는 별도 검증 대상입니다.");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        void Validate()
        {
            validation.Clear();
            ValidateMonsterMechanics();
            if (catalog.Skills.GroupBy(s => s.Key).Any(g => g.Count() > 1))
                validation.Add("엑셀에 중복 스킬 ID가 있습니다. 원본을 정리한 뒤 새로고침하세요.");
            if (SkillEditorCatalog.Hash(SkillEditorCatalog.SourcePath) != catalog.SourceHash) Refresh();
            if (resolver != null) validation.AddRange(resolver.Validate());
            else validation.AddRange(workspace.Conflicts());
        }

        bool Save()
        {
            if (!workspace.HasChanges) return true;
            try
            {
                Validate(); tab = 3;
                if (validation.Count > 0) { error = "검증 오류를 해결한 뒤 저장하세요."; return false; }
                string summary = string.Join("\n", workspace.Changed.Select(d => d.Path + "\n  " + string.Join(", ", d.Changes)));
                if (!EditorUtility.DisplayDialog("스킬 설정 저장", "다음 원본에 반영합니다. 공유 항목은 다른 스킬에도 적용됩니다.\n\n" + summary, "저장", "계속 편집")) return false;
                preview.Playing = false;
                workspace.Save(); hasUnsavedChanges = false; Refresh(); Resolve(); error = null; return true;
            }
            catch (Exception ex) { error = ex.ToString(); return false; }
        }
    }
}
