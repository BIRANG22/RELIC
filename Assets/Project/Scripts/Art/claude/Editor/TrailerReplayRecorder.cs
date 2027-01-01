using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 트레일러용 에디터 전용 도구입니다. 텍스트로 적은 조작 목록을 프레임 단위로 재생하면서 Unity Recorder로 녹화합니다.
/// 세이브 사본의 다음 방, 파티, 시드를 바꿔 원하는 방으로 바로 들어갑니다.
/// 세이브 파일, 언어, 배경음 설정은 플레이가 끝나면 원래대로 되돌립니다. 빌드에는 포함되지 않습니다.
/// </summary>
[InitializeOnLoad]
public static class TrailerReplayRecorder
{
    private const string KeyPrefix = "TrailerReplay.";
    private const string BgmKey = "BGMVolume";
    private const string SavePattern = "relic-*";
    private const int FramesPerSecond = 60;
    private const int WaitTimeoutFrames = 60 * 90;

    private static bool active;
    private static readonly System.Diagnostics.Stopwatch frameClock = new System.Diagnostics.Stopwatch();
    private static bool finishing;
    private static List<string[]> steps;
    private static int stepIndex;
    private static int waitFrames;
    private static int stepFrames;
    private static int lastFrame;
    private static int recordStartFrame;
    private static bool turnWasBusy;
    private static RecorderController recorder;
    private static readonly HashSet<int> preparedObjects = new HashSet<int>();

    // continue 단계에서 세이브에 반영할 내용
    private static string[] roomMapIds;
    private static float nextTilt;
    private static bool tiltUsed;
    private static bool hideText;
    private static string backgroundId;
    private static int? mapSeed;
    private static int karma;
    private static readonly List<KeyValuePair<string, int>> party = new List<KeyValuePair<string, int>>();
    private static readonly Dictionary<string, string[]> skills = new Dictionary<string, string[]>();

    static TrailerReplayRecorder()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    /// <summary>조작 목록을 재생하며 녹화합니다. outputPath에는 확장자를 붙이지 않습니다.</summary>
    public static void Run(string language, string stepsPath, string outputPath, int randomSeed)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("이미 플레이 중입니다.");
        if (!File.Exists(stepsPath))
            throw new FileNotFoundException(stepsPath);
        if (IsGameRunning)
            throw new InvalidOperationException("DUSTIUM 게임이 실행 중입니다. 세이브 폴더를 함께 쓰므로 게임을 끈 뒤 녹화하세요.");

        RestoreUserState();
        SessionState.SetString(KeyPrefix + "Steps", stepsPath);
        SessionState.SetString(KeyPrefix + "Output", outputPath);
        SessionState.SetInt(KeyPrefix + "Seed", randomSeed);

        string backup = outputPath + "_save_backup";
        Directory.CreateDirectory(backup);
        foreach (string file in Directory.GetFiles(Application.persistentDataPath, SavePattern))
            File.Copy(file, Path.Combine(backup, Path.GetFileName(file)), true);
        SessionState.SetString(KeyPrefix + "Backup", backup);

        // 조작 목록 옆에 save_template 폴더가 있으면 녹화하는 동안만 그 세이브로 시작합니다.
        string template = Path.Combine(Path.GetDirectoryName(stepsPath), "save_template");
        if (Directory.Exists(template))
            foreach (string file in Directory.GetFiles(template, SavePattern))
                File.Copy(file, Path.Combine(Application.persistentDataPath, Path.GetFileName(file)), true);

        string languageKey = GameLocalization.SelectedLanguagePreferenceKey;
        SessionState.SetBool(KeyPrefix + "HadLanguage", PlayerPrefs.HasKey(languageKey));
        SessionState.SetString(KeyPrefix + "OldLanguage", PlayerPrefs.GetString(languageKey, string.Empty));
        SessionState.SetBool(KeyPrefix + "HadBgm", PlayerPrefs.HasKey(BgmKey));
        SessionState.SetFloat(KeyPrefix + "OldBgm", PlayerPrefs.GetFloat(BgmKey, 0.5f));
        SessionState.SetBool(KeyPrefix + "NeedsRestore", true);
        PlayerPrefs.SetString(languageKey, language);
        PlayerPrefs.SetFloat(BgmKey, 0f);
        PlayerPrefs.Save();

        // 언어와 배경음은 relic-settings.json에서 읽습니다. 세이브와 함께 백업되고 플레이가 끝나면 복원됩니다.
        string settingsPath = Path.Combine(Application.persistentDataPath, "relic-settings.json");
        if (File.Exists(settingsPath))
        {
            var settings = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(settingsPath));
            settings[languageKey] = language;
            settings[BgmKey] = 0f;
            File.WriteAllText(settingsPath, settings.ToString());
        }

        File.WriteAllText(LogPath, $"language={language} seed={randomSeed} battleSpeed={BattlePresentationSpeedSettings.CurrentDisplayMultiplier}\n");
        SessionState.SetBool(KeyPrefix + "Active", true);
        EditorApplication.EnterPlaymode();
    }

    /// <summary>여러 판을 이어서 실행합니다. 한 줄에 "언어|조작 목록|출력 경로|난수 시드"를 적습니다.</summary>
    public static void RunQueue(string queuePath)
    {
        SessionState.SetString(KeyPrefix + "Queue", string.Join("\n", File.ReadAllLines(queuePath)));
        RunNext();
    }

    private static void RunNext()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            return;
        EditorApplication.update -= RunNext;
        string[] jobs = SessionState.GetString(KeyPrefix + "Queue", string.Empty)
            .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (jobs.Length == 0)
            return;

        SessionState.SetString(KeyPrefix + "Queue", string.Join("\n", jobs, 1, jobs.Length - 1));
        string[] job = jobs[0].Split('|');
        Run(job[0], job[1], job[2], int.Parse(job[3]));
    }

    /// <summary>세이브와 설정을 실행 전 상태로 되돌립니다. 되돌릴 것이 없으면 아무 일도 하지 않습니다.</summary>
    public static void RestoreUserState()
    {
        if (!SessionState.GetBool(KeyPrefix + "NeedsRestore", false))
            return;

        // 녹화 도중 게임이 켜졌다면 진행 중인 세이브를 덮어쓰지 않습니다. 백업 폴더는 그대로 남습니다.
        if (IsGameRunning)
            File.AppendAllText(LogPath, "SAVE NOT RESTORED: game is running\n");
        else
            foreach (string file in Directory.GetFiles(SessionState.GetString(KeyPrefix + "Backup", string.Empty)))
                File.Copy(file, Path.Combine(Application.persistentDataPath, Path.GetFileName(file)), true);

        string languageKey = GameLocalization.SelectedLanguagePreferenceKey;
        if (SessionState.GetBool(KeyPrefix + "HadLanguage", false))
            PlayerPrefs.SetString(languageKey, SessionState.GetString(KeyPrefix + "OldLanguage", string.Empty));
        else
            PlayerPrefs.DeleteKey(languageKey);
        if (SessionState.GetBool(KeyPrefix + "HadBgm", false))
            PlayerPrefs.SetFloat(BgmKey, SessionState.GetFloat(KeyPrefix + "OldBgm", 0.5f));
        else
            PlayerPrefs.DeleteKey(BgmKey);
        PlayerPrefs.Save();

        SessionState.SetBool(KeyPrefix + "NeedsRestore", false);
        SessionState.SetBool(KeyPrefix + "Active", false);
        File.AppendAllText(LogPath, "RESTORED\n");
    }

    private static bool IsGameRunning => System.Diagnostics.Process.GetProcessesByName("DUSTIUM").Length > 0;

    private static string LogPath => SessionState.GetString(KeyPrefix + "Output", string.Empty) + ".log";

    private static void Log(string message)
    {
        int recorded = recordStartFrame < 0 ? -1 : Time.frameCount - recordStartFrame;
        File.AppendAllText(LogPath, $"[frame {Time.frameCount} rec {recorded}] {message}\n");
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(KeyPrefix + "Active", false))
            Begin();
        else if (change == PlayModeStateChange.ExitingPlayMode)
            End();
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            RestoreUserState();
            EditorApplication.update += RunNext;
        }
    }

    private static void Begin()
    {
        steps = new List<string[]>();
        foreach (string line in File.ReadAllLines(SessionState.GetString(KeyPrefix + "Steps", string.Empty)))
        {
            string text = line.Split('#')[0].Trim();
            if (text.Length > 0)
                steps.Add(text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
        }

        stepIndex = waitFrames = stepFrames = 0;
        lastFrame = recordStartFrame = -1;
        turnWasBusy = finishing = false;
        nextTilt = 1f;
        tiltUsed = hideText = false;
        roomMapIds = null;
        backgroundId = null;
        mapSeed = null;
        karma = 0;
        party.Clear();
        skills.Clear();
        preparedObjects.Clear();
        Application.runInBackground = true;
        Time.captureFramerate = FramesPerSecond;
        active = true;
        InputSystem.onAfterUpdate += Tick;
    }

    private static void End()
    {
        if (!active)
            return;

        active = false;
        InputSystem.onAfterUpdate -= Tick;
        StopRecording();
        Time.captureFramerate = 0;
        Log("END");
    }

    private static void Tick()
    {
        if (!active || finishing || !Application.isPlaying || Time.frameCount == lastFrame)
            return;

        lastFrame = Time.frameCount;
        KeepRealTimeSpeed();
        try
        {
            IsolateFromRealMouse();
            FixScreenTilt();
            if (hideText)
                HideLanguageText();
            if (waitFrames > 0)
            {
                waitFrames--;
                return;
            }

            if (stepIndex >= steps.Count)
            {
                Finish("DONE");
            }
            else if (Execute(steps[stepIndex]))
            {
                Log("ok: " + string.Join(" ", steps[stepIndex]));
                stepIndex++;
                stepFrames = 0;
            }
            else if (++stepFrames > WaitTimeoutFrames)
            {
                Finish("TIMEOUT: " + string.Join(" ", steps[stepIndex]));
            }
        }
        catch (Exception exception)
        {
            Finish("ERROR: " + exception);
        }
    }

    // 한 프레임을 1/60초보다 빨리 끝내면 기다려서, 플레이 화면이 실제 속도보다 앞서가지 않게 합니다. 녹화 결과는 같습니다.
    private static void KeepRealTimeSpeed()
    {
        while (frameClock.IsRunning && frameClock.Elapsed.TotalSeconds < 1.0 / FramesPerSecond)
            System.Threading.Thread.Sleep(0);
        frameClock.Restart();
    }

    // 공격마다 무작위로 정해지는 화면 기울기 방향을 순서대로 번갈아 나오게 맞춥니다. 메모리에서만 바꿉니다.
    private static void FixScreenTilt()
    {
        BattleEffectPlaneRotation planes = BattleEffectPlaneRotation.Instance;
        if (planes == null)
            return;

        FieldInfo field = typeof(BattleEffectPlaneRotation)
            .GetField("lastAttackDirection", BindingFlags.Instance | BindingFlags.NonPublic);
        float direction = (float)field.GetValue(planes);
        if (direction == 0f)
        {
            if (tiltUsed)
                nextTilt = -nextTilt;
            tiltUsed = false;
            field.SetValue(planes, nextTilt);
        }
        else if (direction != nextTilt)
        {
            tiltUsed = true;
        }
    }

    private static void Finish(string message)
    {
        finishing = true;
        Log(message);
        EditorApplication.ExitPlaymode();
    }

    /// <summary>한 단계를 실행합니다. 아직 조건이 안 됐으면 false를 돌려주고 다음 프레임에 다시 시도합니다.</summary>
    private static bool Execute(string[] step)
    {
        switch (step[0])
        {
            // 준비: continue보다 먼저 적습니다.
            case "room": // room Map_118 (두 개를 적으면 갈림길이 됩니다)
                roomMapIds = new ArraySegment<string>(step, 1, step.Length - 1).ToArray();
                return true;
            case "background": // background St1_boss2
                backgroundId = step[1];
                return true;
            case "mapseed":
                mapSeed = int.Parse(step[1]);
                return true;
            case "party": // party Char_01 11 (캐릭터, 시작 칸 번호)
                party.Add(new KeyValuePair<string, int>(step[1], int.Parse(step[2])));
                return true;
            case "skills": // skills Char_01 S_Unique_102 S_Ability_102 ...
                skills[step[1]] = new ArraySegment<string>(step, 2, step.Length - 2).ToArray();
                return true;
            case "karma": // karma 5 (전투 시작 시 카르마)
                karma = int.Parse(step[1]);
                return true;
            case "continue":
                return ContinueFromTitle();
            case "node":
                return SelectNode(int.Parse(step[1]));

            case "frames":
                waitFrames = Mathf.Max(0, int.Parse(step[1]) - 1);
                return true;
            case "ready":
                return IsPlayerTurn();
            case "record": // record 2 (1920x1080의 2배 크기로 녹화, 생략하면 1배)
                StartRecording(step.Length > 1 ? int.Parse(step[1]) : 1);
                return true;
            case "stop":
                StopRecording();
                return true;
            case "shot":
                ScreenCapture.CaptureScreenshot(
                    SessionState.GetString(KeyPrefix + "Output", string.Empty) + "_" + step[1] + ".png");
                return true;
            case "dump":
                Dump();
                return true;

            case "char":
                Find<BattleCharacterPanelUI>().SelectPartyIndex(int.Parse(step[1]) - 1);
                return true;
            case "skill":
                Call(Find<BattleCharacterPanelUI>(), "UseSkillSlot", int.Parse(step[1]) - 1, null, 0.5f);
                return true;
            case "flip":
                Call(Find<BattleCharacterPanelUI>(), "OnFlipButtonClicked");
                return true;
            case "move":
                Call(Find<BattleCharacterPanelUI>(), "OnMoveButtonClicked");
                LogSelectableCells();
                return true;
            case "cell":
                ClickCell(int.Parse(step[1]), int.Parse(step[2]));
                return true;
            case "slot":
                Call(Find<BattleTimelineController>(), "TryMoveTimelineSlot", int.Parse(step[1]), null);
                return true;
            case "cast": // cast Char_01 S_Core_103 1 22 (캐릭터, 스킬, 타임라인 칸, 목표 칸 번호)
                ReserveSkill(step[1], step[2], int.Parse(step[3]) - 1, int.Parse(step[4]));
                return true;
            case "choice": // choice 2 (왼쪽부터 두 번째 이벤트 선택지)
                return SelectEventChoice(int.Parse(step[1]));
            case "dice":
                return RollEventDice();
            case "hovercard": // hovercard 2 (기억 보상 카드 위에 마우스를 올립니다)
                return UseRewardCard(int.Parse(step[1]), false);
            case "card": // card 2 (기억 보상 카드를 고릅니다. 빈 칸이 있으면 바로 장착됩니다)
                return UseRewardCard(int.Parse(step[1]), true);
            case "reward": // reward relic (전투 보상 목록에서 유물을 누릅니다)
                return ClickRewardSlot((BattleRewardType)Enum.Parse(typeof(BattleRewardType), step[1], true));
            case "hoverrelic": // hoverrelic 2 (유물을 장착할 캐릭터에 마우스를 올립니다)
                return UseRewardRelic(int.Parse(step[1]), false);
            case "relic": // relic 2 (두 번째 캐릭터에게 유물을 장착합니다)
                return UseRewardRelic(int.Parse(step[1]), true);
            case "ui": // 켜져 있는 UI 목록을 기록합니다.
                foreach (Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (canvas.isRootCanvas)
                        LogTree(canvas.transform, 0);
                return true;
            case "hide": // hide 이름 (플레이 중에만 숨기고 씬은 저장하지 않습니다)
                GameObject target = GameObject.Find(string.Join(" ", step, 1, step.Length - 1));
                if (target == null)
                    return false;
                target.SetActive(false);
                return true;
            case "heal":
                foreach (MonsterUnit unit in UnityEngine.Object.FindObjectsByType<MonsterUnit>(FindObjectsSortMode.None))
                    unit.RuntimeData.CurrentHP = unit.RuntimeData.MaxHP;
                foreach (BattleCharacter unit in UnityEngine.Object.FindObjectsByType<BattleCharacter>(FindObjectsSortMode.None))
                    unit.RuntimeData.CurrentHP = unit.RuntimeData.MaxHP;
                return true;
            case "monsterhp":
                foreach (MonsterUnit unit in UnityEngine.Object.FindObjectsByType<MonsterUnit>(FindObjectsSortMode.None))
                    unit.RuntimeData.CurrentHP = int.Parse(step[1]);
                return true;
            case "turn":
                turnWasBusy = false;
                Find<BattleTurnExecutor>().ExecuteTurn();
                return true;
            case "slotat": // slotat 3 (타임라인의 세 번째 슬롯을 고릅니다)
                Find<BattleTimelineController>().SelectTimelineSlotFromNetwork(int.Parse(step[1]) - 1, false, false);
                return true;
            case "cancel": // 마지막으로 예약한 행동을 취소합니다.
                Call(Find<BattleCharacterPanelUI>(), "OnCancelButtonClicked");
                return true;
            case "hovercell": // hovercell 3 3 (칸에 마우스를 올립니다)
                Call(FindCell(int.Parse(step[1]), int.Parse(step[2])), "OnMouseEnter");
                return true;
            case "path": // path 1 0 (이동 경로를 한 칸 이어 그립니다)
                Call(Find<PlayerSkillReservationController>(), "HandleGamepadMovePath",
                    new Vector2Int(int.Parse(step[1]), int.Parse(step[2])), false);
                return true;
            case "pathend": // 그린 경로로 이동을 예약합니다.
                Call(Find<PlayerSkillReservationController>(), "HandleGamepadMovePath", Vector2Int.zero, true);
                return true;
            case "monster": // monster 1 (몬스터를 눌러 정보를 봅니다)
                FindMonster(int.Parse(step[1])).SelectForInfoFromTimeline();
                return true;
            case "action": // action 2 on (타임라인에서 왼쪽부터 두 번째 몬스터 행동에 마우스를 올려 범위를 봅니다)
                Hover<BattleTimelineMonsterHoverTarget>(int.Parse(step[1]), step[2] == "on");
                return true;
            case "monsterskill": // monsterskill 2 on (몬스터 정보의 두 번째 행동에 마우스를 올려 설명을 봅니다)
                Hover<BattleHudMonsterSkillIcon>(int.Parse(step[1]), step[2] == "on");
                // 설명 창은 실제 마우스가 아이콘 위에 없으면 스스로 닫히므로, 보는 동안만 멈춰 둡니다.
                foreach (BattleHudMonsterSkillTooltip tooltip in UnityEngine.Object.FindObjectsByType<BattleHudMonsterSkillTooltip>(FindObjectsSortMode.None))
                {
                    tooltip.enabled = step[2] != "on";
                    tooltip.GetComponent<CanvasGroup>().alpha = step[2] == "on" ? 1f : 0f;
                }
                return true;
            case "status": // status 1 on (몬스터에 마우스를 올려 상태 효과 설명을 봅니다)
                Call(FindMonster(int.Parse(step[1])), step[2] == "on" ? "OnMouseEnter" : "OnMouseExit");
                Call(FindMonster(int.Parse(step[1])), step[2] == "on" ? "ShowStatusHoverTooltip" : "HideStatusHoverTooltip");
                return true;
            case "partystatus": // partystatus on (용병 전체의 상태 효과 설명을 봅니다)
                Call(Find<BattleCharacterPanelUI>(), "SetGamepadStatusPreview", step[1] == "on");
                return true;
            case "hidetext": // 언어가 드러나는 글자와 키보드 안내를 숨깁니다. 숫자는 남깁니다.
                hideText = true;
                return true;
            case "where": // 칸, 유닛, 버튼의 화면 위치를 1920x1080 기준으로 기록합니다.
                LogScreenPositions();
                return true;
            case "nextturn":
                BattleTurnExecutor executor = Find<BattleTurnExecutor>();
                turnWasBusy |= !executor.CanAcceptPlayerInput;
                return turnWasBusy && executor.CanAcceptPlayerInput;
            default:
                throw new ArgumentException("모르는 조작입니다: " + step[0]);
        }
    }

    private static bool ContinueFromTitle()
    {
        TitleContinueButton target = Find<TitleContinueButton>();
        Button button = target == null ? null : target.GetComponentInChildren<Button>();
        if (button == null || !button.isActiveAndEnabled || !button.IsInteractable() || stepFrames < 60)
            return false;

        PrepareSave();
        button.onClick.Invoke();
        return true;
    }

    /// <summary>현재 칸의 첫 번째 다음 칸을 원하는 방으로 바꾸고 파티를 교체합니다. 원본 세이브는 플레이 종료 후 복원됩니다.</summary>
    private static void PrepareSave()
    {
        if (IsGameRunning)
            throw new InvalidOperationException("DUSTIUM 게임이 실행 중이라 세이브를 바꾸지 않습니다.");
        DataManager data = DataManager.Instance;
        GameSaveData save = SaveSystem.Instance.ReadSaveData();
        if (save == null)
            throw new InvalidOperationException("이어하기 세이브가 없습니다.");

        if (mapSeed.HasValue)
        {
            save.Map.HasMapSeed = true;
            save.Map.MapSeedId = mapSeed.Value;
        }

        if (roomMapIds != null)
        {
            GeneratedMapNodeData current = save.Map.GeneratedNodes.Find(node => node.NodeIndex == save.Map.CurrentNodeIndex);
            List<GeneratedMapNodeData> nextLayer = save.Map.GeneratedNodes.FindAll(node => node.LayerIndex == current.LayerIndex + 1);
            current.NextNodeIndices.Clear();
            for (int i = 0; i < roomMapIds.Length; i++)
            {
                if (!data.MapDatabase.TryGet(roomMapIds[i], out MapData map) || map == null)
                    throw new InvalidOperationException("방을 찾지 못했습니다: " + roomMapIds[i]);
                GeneratedMapNodeData next = nextLayer[i];
                next.MapId = map.MapId;
                next.Type = map.Type;
                next.EventId = map.EventId;
                next.StageId = map.Stage;
                next.IsMapIdOverride = true;
                if (backgroundId != null)
                    next.BackgroundId = backgroundId;
                current.NextNodeIndices.Add(next.NodeIndex);
            }
        }

        if (party.Count > 0)
        {
            save.Player.InesUnlocked = true;
            save.Party.Slots.Clear();
            foreach (KeyValuePair<string, int> member in party)
            {
                save.Party.Slots.Add(new PartySlotRuntimeData
                {
                    CharacterId = member.Key,
                    SpawnGridIndex = member.Value,
                    CurrentGridIndex = member.Value
                });
                if (save.Characters.Exists(character => character.CharacterId == member.Key))
                    continue;
                if (!data.CharacterDatabase.TryGet(member.Key, out CharacterMasterData master) || master == null)
                    throw new InvalidOperationException("캐릭터를 찾지 못했습니다: " + member.Key);
                save.Characters.Add(DebugBattlePartySetup.CreateDebugRuntime(master, member.Value, data.RelicDatabase));
            }
        }

        foreach (KeyValuePair<string, string[]> entry in skills)
        {
            CharacterRuntimeData character = save.Characters.Find(item => item.CharacterId == entry.Key);
            character.UniqueSkillId = entry.Value[0];
            if (entry.Value.Length > 1)
                character.AbilitySkillId = entry.Value[1];
            for (int i = 0; i < character.EquippedSkillIds.Length; i++)
                character.EquippedSkillIds[i] = i < entry.Value.Length ? entry.Value[i] : string.Empty;
        }

        // 카르마는 0.5 단위 정수로 저장됩니다.
        if (karma > 0)
            save.Characters.ForEach(character => character.CurrentResource = karma * 2);

        File.WriteAllText(SaveSystem.Instance.SaveFilePath, JsonUtility.ToJson(save, true));
    }

    private static bool SelectNode(int order)
    {
        BattleNextNodeSelectionPanel panel = Find<BattleNextNodeSelectionPanel>();
        if (panel == null || !panel.isActiveAndEnabled || panel.IsInputLocked || stepFrames < 120)
            return false;

        var choices = new List<BattleNextNodeChoiceButton>();
        foreach (BattleNextNodeChoiceButton choice in panel.GetComponentsInChildren<BattleNextNodeChoiceButton>())
        {
            Button button = choice.GetComponentInChildren<Button>();
            if (choice.isActiveAndEnabled && button != null && button.IsInteractable())
                choices.Add(choice);
        }

        if (choices.Count < order)
            return false;
        choices.Sort((a, b) => b.transform.position.y.CompareTo(a.transform.position.y));
        // 버튼을 실제로 눌러야 깃발이 머티리얼로 사라지는 연출(NodeIconFadeController)과 클릭 소리가 같이 나옵니다.
        PressButton(choices[order - 1].GetComponentInChildren<Button>().gameObject);
        return true;
    }

    private static void LogTree(Transform node, int depth)
    {
        if (!node.gameObject.activeInHierarchy || depth > 5)
            return;
        Log(new string(' ', depth * 2) + node.name + (node.GetComponent<Button>() ? " [button]" : string.Empty));
        foreach (Transform child in node)
            LogTree(child, depth + 1);
    }

    private static bool SelectEventChoice(int order)
    {
        var slots = new List<EventChoiceSlotUI>();
        foreach (EventChoiceSlotUI slot in UnityEngine.Object.FindObjectsByType<EventChoiceSlotUI>(FindObjectsSortMode.None))
        {
            if (slot.GamepadButton != null && slot.GamepadButton.isActiveAndEnabled && slot.GamepadButton.IsInteractable())
                slots.Add(slot);
        }

        if (slots.Count < order)
            return false;
        slots.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
        slots[order - 1].InvokeShortcut();
        return true;
    }

    private static bool RollEventDice()
    {
        EventDiceRollPresenter presenter = Find<EventDiceRollPresenter>();
        Button button = presenter == null ? null : (Button)typeof(EventDiceRollPresenter)
            .GetField("rollButton", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(presenter);
        if (button == null || !button.isActiveAndEnabled || !button.IsInteractable())
            return false;
        button.onClick.Invoke();
        return true;
    }

    private static bool UseRewardCard(int order, bool select)
    {
        BattleRewardSkillPanelUI panel = Find<BattleRewardSkillPanelUI>();
        if (panel == null || !panel.isActiveAndEnabled || !panel.IsCardInteractionReady(order - 1))
            return false;
        if (select)
            Call(panel, "Select", order - 1);
        else
            panel.SetCardHovered(order - 1, true);
        return true;
    }

    private static void PressButton(GameObject target)
    {
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler);
    }

    private static bool ClickRewardSlot(BattleRewardType type)
    {
        foreach (BattleRewardSlotUI slot in UnityEngine.Object.FindObjectsByType<BattleRewardSlotUI>(FindObjectsSortMode.None))
        {
            CanvasGroup group = slot.GetComponent<CanvasGroup>();
            if (slot.Reward == null || slot.Reward.Type != type || (group != null && !group.interactable))
                continue;
            // 슬롯은 실제 마우스 위치를 확인하므로, 누른 프레임만 직접 적어 줍니다.
            typeof(BattleRewardSlotUI).GetField("validClickFrame", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(slot, Time.frameCount);
            slot.GetComponent<Button>().onClick.Invoke();
            return true;
        }

        return false;
    }

    private static bool UseRewardRelic(int order, bool equip)
    {
        BattleRewardRelicPanelUI panel = Find<BattleRewardRelicPanelUI>();
        if (panel == null || !panel.isActiveAndEnabled || typeof(BattleRewardRelicPanelUI)
                .GetField("itemIntroCoroutine", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(panel) != null)
            return false;
        if (equip)
            Call(panel, "EquipTo", order - 1);
        else
            Call(panel, "SetCharacterHover", order - 1, true);
        return true;
    }

    private static bool IsPlayerTurn()
    {
        BattleTurnExecutor executor = Find<BattleTurnExecutor>();
        return executor != null && executor.CanAcceptPlayerInput && !BattleTurnExecutor.IsWaitingForFirstTurn;
    }

    private static void ClickCell(int x, int y)
    {
        GridCell cell = FindCell(x, y);
        Call(cell, "OnMouseEnter");
        Call(cell, "OnMouseDown");
        Call(cell, "OnMouseUp");
        Call(cell, "OnMouseExit");
    }

    private static GridCell FindCell(int x, int y)
    {
        foreach (GridCell cell in UnityEngine.Object.FindObjectsByType<GridCell>(FindObjectsSortMode.None))
            if (cell.X == x && cell.Y == y)
                return cell;

        throw new InvalidOperationException($"칸을 찾지 못했습니다: {x},{y}");
    }

    private static void Hover<TTarget>(int order, bool enter) where TTarget : Component
    {
        var targets = new List<TTarget>();
        foreach (TTarget target in UnityEngine.Object.FindObjectsByType<TTarget>(FindObjectsSortMode.None))
            if (!(target is BattleTimelineMonsterHoverTarget) || !string.IsNullOrEmpty((string)target.GetType()
                    .GetField("monsterRuntimeId", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target)))
                targets.Add(target);
        targets.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
        var pointer = new PointerEventData(EventSystem.current);
        if (enter)
            ExecuteEvents.Execute(targets[order - 1].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        else
            ExecuteEvents.Execute(targets[order - 1].gameObject, pointer, ExecuteEvents.pointerExitHandler);
    }

    private static MonsterUnit FindMonster(int order)
    {
        // 블롭, 머크처럼 이름이 달라도 생성된 순서로 고릅니다.
        MonsterUnit[] units = UnityEngine.Object.FindObjectsByType<MonsterUnit>(FindObjectsSortMode.None);
        Array.Sort(units, (a, b) => string.CompareOrdinal(
            a.name.Substring(a.name.Length - 4), b.name.Substring(b.name.Length - 4)));
        return units[order - 1];
    }

    private static void HideLanguageText()
    {
        foreach (TMPro.TMP_Text label in UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
            if (label.enabled && label.text != null &&
                System.Text.RegularExpressions.Regex.IsMatch(label.text.Trim(), "[\uAC00-\uD7A3]|^(Space|TURN.*|[A-HJ-UWYZ])$"))
                label.enabled = false;
    }

    private static void LogScreenPositions()
    {
        Camera main = Camera.main;
        float scale = 1080f / Screen.height;
        string Format(Vector2 point) => $"({point.x * scale:F0},{1080f - point.y * scale:F0})";
        foreach (GridCell cell in UnityEngine.Object.FindObjectsByType<GridCell>(FindObjectsSortMode.InstanceID))
            Log($"  at cell {cell.X},{cell.Y} {Format(main.WorldToScreenPoint(cell.transform.position))}");
        foreach (MonsterUnit unit in UnityEngine.Object.FindObjectsByType<MonsterUnit>(FindObjectsSortMode.InstanceID))
            Log($"  at monster {unit.name} {Format(main.WorldToScreenPoint(unit.transform.position))}");
        foreach (Button button in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.InstanceID))
        {
            Canvas canvas = button.GetComponentInParent<Canvas>();
            if (canvas == null)
                continue;
            var rect = (RectTransform)button.transform;
            Camera camera = canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            Log($"  at button {button.transform.parent.name}/{button.name} {Format(point)}");
        }
    }

    /// <summary>장착하지 않은 스킬도 타임라인에 예약합니다. 자원은 가득 채웁니다. 스킬 연출 확인용입니다.</summary>
    private static void ReserveSkill(string characterId, string skillId, int slot, int targetGrid)
    {
        DataManager data = DataManager.Instance;
        BattleTimelineController timeline = Find<BattleTimelineController>();
        CharacterRuntimeData runtime = data.CharacterRuntimeStore.Get(characterId);
        if (!data.SkillDatabase.TryGet(skillId, out SkillMasterData skill) || runtime == null)
            throw new InvalidOperationException("스킬이나 캐릭터를 찾지 못했습니다: " + skillId);

        BattleEffectDebugTool.SetFullResources(runtime);
        bool created = DebugBattleSkillCastUtility.TryCreatePlayerSkillCommand(
            runtime, skill, Find<GridManager>(), data.RangeDatabase,
            timeline.GetPreviewGridIndexAtSlotEnd(runtime, slot), timeline.GetPreviewDirection(runtime, slot),
            targetGrid, false, out PlayerReservedCommand command, out string error);
        timeline.SelectCharacter(runtime);
        timeline.SelectTimelineSlotFromNetwork(slot, false, false);
        Log($"  cast {skill.Name}: created={created} reserved={created && timeline.ConfirmPlayerCommand(slot, command)} {error}");
    }

    private static void Dump()
    {
        BattleRandomState random = BattleRandom.Capture();
        Log($"rng={random.State} draws={random.DrawCount} time={Time.time:F3} unscaled={Time.unscaledTime:F3} " +
            $"unscaledDelta={Time.unscaledDeltaTime:F4}");
        GridCell[] cells = UnityEngine.Object.FindObjectsByType<GridCell>(FindObjectsSortMode.None);
        foreach (BattleCharacter unit in UnityEngine.Object.FindObjectsByType<BattleCharacter>(FindObjectsSortMode.InstanceID))
            Log($"  char {unit.name} {Nearest(cells, unit.transform.position)}");
        foreach (MonsterUnit unit in UnityEngine.Object.FindObjectsByType<MonsterUnit>(FindObjectsSortMode.InstanceID))
            Log($"  monster {unit.name} {Nearest(cells, unit.transform.position)}");
    }

    private static void LogSelectableCells()
    {
        var controller = Find<PlayerSkillReservationController>();
        var indices = (System.Collections.IEnumerable)typeof(PlayerSkillReservationController)
            .GetField("currentMoveSelectableIndices", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller);
        GridManager grid = Find<GridManager>();
        var text = new System.Text.StringBuilder();
        foreach (int index in indices)
            text.Append(grid.IndexToCoord(index)).Append(" ");
        Log("  selectable: " + text);
    }

    private static string Nearest(GridCell[] cells, Vector3 position)
    {
        GridCell best = null;
        foreach (GridCell cell in cells)
        {
            if (best == null || (cell.transform.position - position).sqrMagnitude <
                (best.transform.position - position).sqrMagnitude)
                best = cell;
        }

        return best == null ? "no grid" : $"cell=({best.X},{best.Y}) pos={position:F3}";
    }

    /// <summary>실제 마우스가 화면에 영향을 주지 않게 합니다. 플레이 중 메모리에서만 바뀝니다.</summary>
    private static void IsolateFromRealMouse()
    {
        foreach (Camera camera in Camera.allCameras)
            camera.eventMask = 0;

        if (Time.frameCount % 10 != 0)
            return;

        foreach (CameraMouseParallaxController parallax in
                 UnityEngine.Object.FindObjectsByType<CameraMouseParallaxController>(FindObjectsSortMode.None))
        {
            if (preparedObjects.Add(parallax.GetInstanceID()))
                typeof(CameraMouseParallaxController)
                    .GetField("enableMouseParallax", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(parallax, false);
        }

        foreach (BaseInputModule module in
                 UnityEngine.Object.FindObjectsByType<BaseInputModule>(FindObjectsSortMode.None))
            module.enabled = false;
    }

    private static void StartRecording(int scale)
    {
        if (recorder != null)
            return;

        // 카메라 흔들림이나 이펙트 회전처럼 게임 시드에 포함되지 않는 무작위 값을 맞춥니다.
        UnityEngine.Random.InitState(SessionState.GetInt(KeyPrefix + "Seed", 1));

        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "Trailer Replay";
        movie.Enabled = true;
        movie.EncoderSettings = new CoreEncoderSettings
        {
            EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.Custom,
            TargetBitRate = 60f * scale,
            Codec = CoreEncoderSettings.OutputCodec.MP4
        };
        movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920 * scale, OutputHeight = 1080 * scale };
        movie.OutputFile = SessionState.GetString(KeyPrefix + "Output", string.Empty);

        var controllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        controllerSettings.AddRecorderSettings(movie);
        controllerSettings.SetRecordModeToManual();
        controllerSettings.FrameRate = FramesPerSecond;

        recorder = new RecorderController(controllerSettings);
        recorder.PrepareRecording();
        bool started = recorder.StartRecording();
        recordStartFrame = Time.frameCount;
        Log("recording started=" + started);
    }

    private static void StopRecording()
    {
        if (recorder == null)
            return;

        Log("recording stop");
        recorder.StopRecording();
        recorder = null;
    }

    private static T Find<T>() where T : UnityEngine.Object =>
        UnityEngine.Object.FindFirstObjectByType<T>();

    private static void Call(object target, string name, params object[] arguments)
    {
        if (target == null)
            throw new InvalidOperationException("대상을 찾지 못했습니다: " + name);
        foreach (MethodInfo method in target.GetType().GetMethods(
                     BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
        {
            if (method.Name != name || method.GetParameters().Length != arguments.Length)
                continue;
            method.Invoke(target, arguments);
            return;
        }

        throw new MissingMethodException(target.GetType().Name, name);
    }
}
