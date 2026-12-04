# 배틀 패드 수정 및 공통 확인창 통일 — 2026-12-04

## 이번 확인 결과
작업 시작 시 Desktop/RELIC의 Git 작업 공간은 clean이었으며, 앞선 대화에서 추가한 directConfirmation, 버튼 이미지 참조, 언두·슬롯 탐색 등의 코드가 현재 파일에 없었다. 현재 디스크 상태를 기준으로 앞서 승인한 수정 및 로비 후속 피드백을 다시 반영했다. 파일이 이전 상태가 된 원인은 확인하지 않았다.

## 배틀 확인창
코드상의 배틀 구매/포기/보상 확인은 UIManager.ShowConfirmDialog를 통해 Bootstrap의 Check.prefab을 사용한다. 이 공통 프리팹을 예 왼쪽 / 아니오 오른쪽으로 통일했다. 확인창의 Awake, OnEnable, Configure에서도 같은 배치와 직접 입력 설정을 재적용한다. 조이스틱으로 선택지를 옮길 필요 없이 확인(기본 ×/A)은 예, 취소(기본 ○/B)는 아니오를 실행한다. 동시 입력은 아니오 우선이다. 확인창 아이콘 위치는 앞선 요청의 위로 이동한 위치를 유지했다.

## 6~11번
6. 패드 모드에서 전투 키보드 단축키 텍스트 숨김. L2/LT를 누르고 있는 동안만 캐릭터·가방 열기 아이콘 표시. 기본 L2+□는 캐릭터, L2+△는 가방. 일반 전투 ○/B는 기존 UndoLastPlayerReservation, △/Y는 RedoLastPlayerReservation에 연결. 대상 선택 중 ○는 기존 대상 선택 취소를 유지한다. △의 턴 종료 단축키 연결은 제거하며, 화면의 턴 종료 버튼은 선택 후 확인으로 실행 가능하다.
7. 이벤트 상점과 휴식 상점 모두 △/Y 거래 종료를 기존 닫기 동작에 연결했다.
8. 설정 행의 좌우 입력이 기존 이전/다음 콜백을 즉시 호출하도록 연결했다.
9. 기억 보상은 카드 3개만 탐색하며 △/Y 넘기기를 연결했다.
10. 유물 보상은 캐릭터 3명만 탐색하며 △/Y 넘기기와 □/X 추출을 연결했다.
11. 액션 영역 LB/RB는 캐릭터 전환, 타임라인 영역 LB/RB는 타임 슬롯 전환. 방향키는 현재 타임 슬롯 내부의 칸만 탐색한다.

## 이전 후속 피드백 유지
탐사 준비 탭은 캐릭터 / 유물·물약의 두 영역이며, 유물과 물약은 같은 영역에서 좌우로 이동한다. 중간 배치·파티 탭은 없다. 기기 아이콘은 각 기기 Default PNG를 묶은 TMP sprite asset을 사용한다.

## 검증
- 게임 C# 컴파일: 통과, 오류 0.
- 에디터 C# 컴파일: 통과, 오류 0.
- 회귀 테스트 4개 코드의 별도 컴파일: 통과. 테스트 실행은 미수행.
- 수정 씬/프리팹 로컬 참조 625개 및 기기별 atlas 4개 검사: 통과.
- 공통 확인창 프리팹 참조, 6~11번의 설정/버튼/선택 범위 연결 검사: 통과.
- Unity 에디터 직접 제어·batchmode·실물 패드 플레이는 미수행. 실행 중인 인스턴스의 씬/프리팹 재로드 이후 화면 배치 및 실제 입력 확인이 남는다.
- 기존 System.Net.Http 참조 충돌 및 미할당 필드 경고는 남아 있다.

## 멀티플레이 및 저장소
전투 핵심 상태 계산·랜덤·네트워크 프로토콜 변경 없음. 언두/리두는 기존 네트워크 대응 API를 사용한다. 커밋/Push/PR 미수행.

## 변경 파일
- Assets/Project/PrefabsR/Check.prefab
- Assets/Project/PrefabsR/RestRoom/ShopPanel.prefab
- Assets/Project/Scenes/YDM/Battle.unity
- Assets/Project/Scenes/YDM/Lobby.unity
- Assets/Project/Scenes/YDM/Title.unity
- Assets/Project/Scripts/BattleCharacterPanelUI.cs
- Assets/Project/Scripts/BootstrapConfirmDialogUI.cs
- Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/TimeLine/ReserveTurnSlotUI.cs
- Assets/Project/Scripts/Gameplay/Scene/Battle/EventRoom/EventChoiceSlotUI.cs
- Assets/Project/Scripts/Gameplay/Scene/Battle/EventRoom/EventRoomController.cs
- Assets/Project/Scripts/Input/GamepadBattleNavigation.cs
- Assets/Project/Scripts/Input/GamepadControlProfile.cs
- Assets/Project/Scripts/Input/GamepadNavigationRouter.cs
- Assets/Project/Scripts/Input/GamepadNavigationScope.cs
- Assets/Project/Scripts/Input/OptionPanelUI.Gamepad.cs
- Assets/Setting/GamepadControls.asset
- Assets/Setting/InputIcons/ (4개 기기 이미지 및 TMP sprite asset)
- Assets/Tests/EditMode~/GamepadRevisionTests.cs
