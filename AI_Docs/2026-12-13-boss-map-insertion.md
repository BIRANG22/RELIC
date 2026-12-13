# 보스 전투방 삽입 및 맵 ID 이동

## 승인된 설계
- Map 시트의 Map_14 다음에 새 Map_15를 삽입한다. 기존 Map_15~Map_30은 Map_16~Map_31로 이동한다.
- 새 Map_15는 Boss_Battle2, Boss, Battlemap_15, EventId 0, Stage1, SpawnWeight 1, BattleGroup 0으로 설정한다.
- BattleMap 시트의 Battlemap_14 다음에 Battlemap_15를 삽입하고 Mon_13_1 한 마리를 연결한다.
- 점유 칸은 27/-1/-1/-1이며 보상 확률은 기존 Battlemap_14와 동일하다. 설명은 몬스터 이름을 사용한다.
- 기존 맵의 의미를 보존하도록 엑셀 Tutorial 시트, 런타임 CSV, DB, 템플릿, 씬, 스크립트의 해당 ID 참조를 한 번에 치환한다.

## 구현 계획
1. 원본의 셀 값/타입/서식과 ID 참조를 기록한다.
2. 두 시트에 행을 삽입하고 ID 및 참조를 갱신한다.
3. 런타임 CSV와 직접 참조를 같은 ID 매핑으로 갱신한다.
4. Map_01~Map_31의 연속성, 보스 스폰 연결, 기존 행과 참조의 의미 보존, 관련 없는 데이터 및 서식 보존을 검증한다.

## 멀티플레이 경계
전투 계산 구조나 랜덤 처리에는 변경이 없다. 데이터 ID가 바뀌므로 기존 ID가 담긴 저장 데이터나 다른 데이터 버전과의 연결은 자동 호환되지 않는다. 저장 데이터 마이그레이션은 이번 범위에 포함하지 않는다.

## 검증 범위
엑셀 및 CSV 데이터, 코드와 YAML 정적 검증을 수행한다. Unity 에디터 직접 제어와 batchmode 테스트는 수행하지 않는다.

## 검증 결과
- 회귀 검사 5개 통과: 맵 순서/기존 방 의미, 보스 스폰 연결, 엑셀-CSV 일치, 튜토리얼 대사 연결, 진입 상수 연결.
- 기존 엑셀 셀 18,184개의 값(승인된 ID 이동 반영), 자료형, 서식 일치 확인.
- 엑셀 내부에서는 Map/BattleMap/Tutorial 시트와 계산 설정만 변경되었다. 나머지 ZIP 구성요소는 바이트 단위로 동일하다.
- CSV를 제외한 19개 파일의 ID 참조 72개를 이동했으며, 해당 ID 외의 모든 바이트가 유지됨을 확인했다.
- 스프레드시트 수식 검사 및 17개 시트 XML 구조 검사, git diff --check 통과.
- MSBuild로 의존 프로젝트를 포함한 Assembly-CSharp 컴파일 통과. 최초 의존 프로젝트 제외 시에는 Discord DLL 부재로 실패하여 의존 프로젝트 포함 빌드로 검증했다.
- Unity 실행 및 에디터 화면, Excel 화면은 검증하지 않았다. 엑셀 시각화 도구는 원본 테마를 가져오는 단계에서 실패했다.
- 수동 맵 템플릿의 보스 지정은 기존 Map_14를 유지한다. 이번 추가는 Map_15의 전투 데이터 등록이며 템플릿의 보스 선택 변경은 포함하지 않는다.
- 커밋/Push/PR 및 브랜치 작업은 수행하지 않았다.

## 변경 파일
- Assets/ExcelSource/GameData.xlsx
- Assets/Resources/Data/GameDataRuntime.csv
- Assets/Project/Data/MapVisual/Map Visual Database.asset
- Assets/Project/Data/MapTemplates/Manual Battle Map Template.asset
- Assets/Project/Data/MapTemplates/Test Manual Battle Map Template Demo.asset
- Assets/Project/Scenes/YDM/Battle.unity
- Assets/Project/Scenes/YDM/DebugBattle.unity
- Assets/Battle_CurrentRecovery_2026-10-26.unity
- Assets/Project/Scripts/BattleRewardRelicPanelUI.cs
- Assets/Project/Scripts/BattleRewardSkillPanelUI.cs
- Assets/Project/Scripts/TutorialBattleEntrySetup.cs
- Assets/Project/Scripts/TutorialBattleSequence.cs
- Assets/Project/Scripts/TutorialFocusGuideRunner.cs
- Assets/Project/Scripts/UI/Title/StartModeButton.cs
- Assets/Project/Scripts/Gameplay/Scene/Battle/BattleMapPanel.cs
- Assets/Project/Scripts/Gameplay/Scene/Battle/BattleSceneController.cs
- Assets/Project/Scripts/Gameplay/Scene/Battle/EventRoom/EventRoomController.cs
- Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/BattleRoomLoader.cs
- Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Reward/BattleResultChecker.cs
- Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Reward/BattleRewardResolver.cs
- Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/TimeLine/BattleMonsterTurnPlanner.cs
- Assets/Tests/EditMode~/BossMapInsertionDataTests.py
- AI_Docs/2026-12-13-boss-map-insertion.md
