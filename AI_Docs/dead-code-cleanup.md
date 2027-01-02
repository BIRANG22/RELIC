# 미사용 코드 정리 설계 및 검증 계획

기존 게임 진행과 전투 판정 보존을 우선한다. 코드, 테스트, 직렬화 참조, 이벤트 이름을 대조한다. Unity 메시지와 속성 기반 진입점, 등록용 효과, 동적 호출 가능성이 있는 API는 보존한다.

1. 연결 없는 dispose 및 기본 생성 파일 정리
2. 빈 함수와 부작용 없는 호출 제거
3. 외부 호출이 없는 private 함수와 종속 함수 정리
4. 항상 즉시 사용되는 소모품의 이전 타겟팅 분기와 구형 UI 정리
5. 전투, AI, 이벤트의 미사용 구현만 제거
6. 반복 호출과 검색을 검사하고 실행 결과가 동일한 경우만 정리
7. 직렬화 필드와 씬, 프리팹 참조를 대조하고 컴파일 및 차이 검증

Unity 생성 프로젝트의 오래된 소스 경로는 Temp의 검증용 MSBuild 설정에서 제외한다. Unity 에디터와 batchmode는 사용하지 않는다.

## 정리 결과

- 기본 생성 스크립트, dispose 폴더의 6개 클래스, ActiveRelicTargetingController와 메타데이터를 제거했다. 삭제한 10개 GUID는 Assets와 ProjectSettings의 직렬화 참조 검사에서 발견되지 않았다.
- C# 전체에서 식별자가 선언에만 등장하고 Unity 이벤트 이름과 일치하지 않는 private 메서드를 Roslyn으로 추적했다. 속성, Unity 생명주기, 전처리 지시문이 있는 후보는 보수적으로 제외했다. 반복 검사에서 185개, 63개, 23개, 4개, 3개를 제거했다.
- 빈 패시브, 보상, 스킬, 룬 상세 표시 호출을 제거했다. 실제 파티 툴팁, 룬 선택, 패시브 적용 결과 이벤트, RushEffect 등록은 유지했다.
- 캐릭터 개인 유물의 GetAvailability는 항상 빈 상태였고 직접 실행은 항상 실패했다. 개인 슬롯의 비활성 표시와 경고를 유지하고 파티 소모품의 효과 판정과 사용 횟수 처리는 유지했다.
- 맵 생성기가 보관 후 재전달만 하던 호버 콜백을 제거했다. 소모품 선택 상태 조회와 네트워크 요청별 불필요한 씬 검색 2건을 정리했다. ESC 입력과 갱신 가능한 동적 UI 참조를 위한 검색은 유지했다.
- 단독 선언 필드 94개 중 직렬화 단순 값 41개를 정리했다. 씬 7개와 프리팹 7개에서 스크립트 GUID별로 대조해 값과 빈 연결 166줄만 제거했다. 신규 YAML 항목 및 유효한 오브젝트 참조 삭제는 없다.
- 참조가 불분명한 독립 컴포넌트, 인스펙터 리소스, 등록용 핸들러 및 동적 호출 가능성이 있는 코드는 보존했다. 모든 잔여 코드의 실행 불가능성을 보장하지 않는다.

## 검증 범위

- Unity 생성 csproj에는 기존 LobbyQuest 파일 4개와 이번에 삭제한 8개 경로가 남아 있으며 LobbyUnlockCinematic과 LobbyFeatureUnlockVisual이 없다. Temp/DeadCodeAudit.targets로 실제 파일 목록을 반영해 MSBuild로 런타임과 에디터를 컴파일했다. 프로젝트 생성 파일 자체는 바꾸지 않았다. 기존 어셈블리 충돌과 필드 경고가 있다.
- 빌드된 DLL과 NUnit을 사용해 독립 실행 가능한 EditMode 테스트 11개 클래스 131건을 직접 호출했다. 파티 소모품 등록 효과 검증, 거부 시 슬롯 보존 및 중복 사용 차단 3건을 포함해 모두 통과했다.
- 기존 BattleBugfixRulesTests의 MortAI.IsMoveOffsetInSkillRange와 BattleConsumableServiceTests의 ActiveRelicEffectIds.MoveToGrid 등은 변경 전 소스에도 없어 두 클래스는 컴파일하지 못했다. 해당 테스트는 수정하지 않았다.
- git diff --check 통과. Unity Test Runner, 에디터 화면, 실제 플레이, 멀티플레이 세션과 프레임 비용은 미검증이다. 네트워크 명령, 스냅샷 및 난수 규칙은 바꾸지 않았다.

## 변경 파일 목록

- M Assets/Battle_CurrentRecovery_2026-10-26.unity
- M Assets/Project/PrefabsR/Charbutton.prefab
- M Assets/Project/PrefabsR/Check.prefab
- M Assets/Project/PrefabsR/Guide.prefab
- M Assets/Project/PrefabsR/MenuPanel.prefab
- M Assets/Project/PrefabsR/Option.prefab
- M Assets/Project/PrefabsR/Record.prefab
- M Assets/Project/PrefabsR/RuneIconButtonSlot.prefab
- M Assets/Project/Scenes/YDH/Art Test Scene.unity
- M Assets/Project/Scenes/YDM/Battle.unity
- M Assets/Project/Scenes/YDM/DebugBattle.unity
- M Assets/Project/Scenes/YDM/DemoTitle.unity
- M Assets/Project/Scenes/YDM/Lobby.unity
- M Assets/Project/Scenes/YDM/Title.unity
- M Assets/Project/Scripts/Art/AnimatorEndObjectActivator.cs
- M Assets/Project/Scripts/BattleCharacterPanelUI.cs
- M Assets/Project/Scripts/BattleCharacterSkillHoverUI.cs
- M Assets/Project/Scripts/BattleErosionSelectedLevelsUI.cs
- M Assets/Project/Scripts/BattleMonsterInfoCanvasUI.cs
- M Assets/Project/Scripts/BattleMonsterInfoPanelUI.cs
- M Assets/Project/Scripts/BattlePlayerSkillPreviewCalculator.cs
- M Assets/Project/Scripts/BattleRewardSkillPanelUI.cs
- M Assets/Project/Scripts/BattleTimelineSpriteAnimationController.cs
- M Assets/Project/Scripts/CharacterStatTooltipTarget.cs
- M Assets/Project/Scripts/CompoundRecipeSlotUI.cs
- M Assets/Project/Scripts/DraugrAI.cs
- M Assets/Project/Scripts/Gameplay/Data/Effect/ActiveRelicEffectResolver.cs
- M Assets/Project/Scripts/Gameplay/Data/Loaders/ExcelWorkbookReader.cs
- M Assets/Project/Scripts/Gameplay/Data/Map/ManualBattleMapTemplate.cs
- M Assets/Project/Scripts/Gameplay/Data/Runtime/MapRuntimeStore.cs
- M Assets/Project/Scripts/Gameplay/Data/Runtime/PartyRuntimeStore.cs
- M Assets/Project/Scripts/Gameplay/Data/Skill/SkillTooltipFormatter.cs
- M Assets/Project/Scripts/Gameplay/Data/UI/RuneIconButton.cs
- M Assets/Project/Scripts/Gameplay/Monster/Ai/ArabellaAI.cs
- M Assets/Project/Scripts/Gameplay/Monster/Ai/BlobAI.cs
- M Assets/Project/Scripts/Gameplay/Monster/Ai/NocturnAI.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleMapPanel.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Actionrunner/BattleActionRunner.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Actionrunner/BattleActionSimulationService.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Actionrunner/BattleDamageService.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/BattleCameraController.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/BattleRoomLoader.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/BattleTurnExecutor.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Effect/Effects/Grid/SpawnSpiderEggEffect.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Equipment/BattleEquipmentEffectService.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Network/SteamBattleStateSynchronizer.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Relic/ActiveRelicService.cs
- D Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Relic/ActiveRelicTargetingController.cs
- D Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Relic/ActiveRelicTargetingController.cs.meta
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Relic/BattleConsumableService.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Reward/BattleResultChecker.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Reward/BattleRewardPanelUI.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Reward/ExplorationResultPanelUI.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Skill/BattlePassiveSkillService.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/TimeLine/BattleMonsterTurnPlanner.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/TimeLine/BattleTimelineController.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/TimeLine/BattleTimelineGroupUI.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/TimeLine/BattleTimelinePreviewEntry.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/TimeLine/PlayerSkillReservationController.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/info/PartyCharacterSlotListUI.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/info/SkillInventoryEquipService.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/BattleSceneController.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/EventRoom/EventChoiceExecutionService.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/EventRoom/EventDiceRollPresenter.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/EventRoom/EventRoomController.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/EventRoom/EventSkillAwakenSelectionPanelUI.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/MapViewSpawner.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/ProceduralMapGenerator.cs
- M Assets/Project/Scripts/Gameplay/Scene/Battle/RestRoom/RestRoomShopService.cs
- M Assets/Project/Scripts/Gameplay/Scene/Lobby/CharBtn.cs
- M Assets/Project/Scripts/Gameplay/Scene/Lobby/CharPick.cs
- M Assets/Project/Scripts/Gameplay/Scene/Lobby/CharacterInfoPanel.cs
- M Assets/Project/Scripts/Gameplay/Scene/Lobby/RelicShop/LobbyRelicShopPresenter.cs
- M Assets/Project/Scripts/Gameplay/Scene/Lobby/RuneSettingPanel.cs
- M Assets/Project/Scripts/Gameplay/Scene/Lobby/Setting.cs
- M Assets/Project/Scripts/Gameplay/Scene/Lobby/SkillSettingPanel.cs
- M Assets/Project/Scripts/LobbyEquipPanelUI.cs
- M Assets/Project/Scripts/LobbyInfoPanelUI.cs
- M Assets/Project/Scripts/LobbyMainPanelKeyboardInputController.cs
- M Assets/Project/Scripts/LobbyTutorialController.cs
- M Assets/Project/Scripts/MapRoomSelectionResolver.cs
- M Assets/Project/Scripts/TutorialBattleEntrySetup.cs
- M Assets/Project/Scripts/UI/Battle/Canvas/PlayerHUDSlot.cs
- M Assets/Project/Scripts/UI/Battle/Canvas/StatusEffectIcon.cs
- M Assets/Project/Scripts/UI/Battle/Canvas/UIDissolveReveal.cs
- M Assets/Project/Scripts/UI/BattleBagPanelUI.cs
- M Assets/Project/Scripts/UI/Lobby/MapChapterSelectButton.cs
- M Assets/Project/Scripts/UI/Lobby/RuneSlotButton.cs
- M Assets/Project/Scripts/UI/Lobby/SpawnGridPanel.cs
- M Assets/Project/Scripts/UI/LobbyCharacterPreviewController.cs
- M Assets/Project/Scripts/UI/LobbyPanelTransition.cs
- M Assets/Project/Scripts/UI/UIPanelButton.cs
- D Assets/Project/Scripts/dispose.meta
- D Assets/Project/Scripts/dispose/3D.meta
- D Assets/Project/Scripts/dispose/3D/UI3DClickable.cs
- D Assets/Project/Scripts/dispose/3D/UI3DClickable.cs.meta
- D Assets/Project/Scripts/dispose/3D/UI3DDraggable.cs
- D Assets/Project/Scripts/dispose/3D/UI3DDraggable.cs.meta
- D Assets/Project/Scripts/dispose/3D/UI3DInputRaycaster.cs
- D Assets/Project/Scripts/dispose/3D/UI3DInputRaycaster.cs.meta
- D Assets/Project/Scripts/dispose/3D/UI3DView.cs
- D Assets/Project/Scripts/dispose/3D/UI3DView.cs.meta
- D Assets/Project/Scripts/dispose/3D/UI3DViewRegistry.cs
- D Assets/Project/Scripts/dispose/3D/UI3DViewRegistry.cs.meta
- D Assets/Project/Scripts/dispose/FakePointLight.cs
- D Assets/Project/Scripts/dispose/FakePointLight.cs.meta
- D Assets/image.cs
- D Assets/image.cs.meta
- 추가 Assets/Tests/EditMode~/PartyConsumableAvailabilityTests.cs
- 추가 AI_Docs/dead-code-cleanup.md
- 로컬 검증용 Temp/DeadCodeAudit.targets (Git 제외)
