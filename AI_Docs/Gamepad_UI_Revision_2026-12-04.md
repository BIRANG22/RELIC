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

옵션의 Button_L과 Button_R은 마우스로 클릭하거나 패드 LB·RB로 눌러 Game, Graphic, Audio, Control 탭을 순환한다. 패드 모드에서는 현재 설정된 이전·다음 탭 조작 아이콘을 각 버튼 아래에 표시한다.

패드로 옵션을 열거나 탭에 들어가면 해당 탭의 첫 조작 항목에 포커스한다. 방향키는 현재 탭의 설정 안에서만 이동하며 첫 행의 위와 마지막 행의 아래에서는 포커스를 유지한다. 옵션 행의 강조 표시에는 효과음을 사용하지 않는다.

조작 탭의 패드 포커스가 설정 목록의 첫 행이나 마지막 행에 도달하면 스크롤을 각각 맨 위와 맨 아래에 맞춘다. 기본값 초기화 버튼은 방향키 탐색 대상에서 제외한다. 패드에서는 버튼 아래에 Y 아이콘을 표시한다. 현재 표시한 입력 장치의 키 배치가 기본값과 같으면 버튼을 저장 버튼과 같은 비활성 색으로 표시한다. 키 배치가 달라지면 버튼을 활성화하고 Y로 초기화 확인창을 열 수 있다.

옵션에서 패드 좌우로 설정값을 바꾸면 해당 LeftButton 또는 RightButton에 클릭 이벤트를 전달한다. 화살표는 짧게 눌렸다 원래 크기로 돌아오며 현재 설정 행의 포커스는 유지한다.

옵션의 언어, 해상도, 화면 모드, 컨트롤러는 좌우로 값을 고를 때 선택값만 표시한다. 변경값이 있으면 현재 항목에 포커스를 둔 채 패드 X(보조 버튼)를 누르거나 화면의 변경 내용 저장 버튼을 클릭해 CHECK를 연다. 확인하면 선택값을 적용하고, 확인창을 취소하면 선택값을 다시 검토할 수 있다. 변경값이 있는 상태에서 B를 누르거나 옵션 닫기 버튼을 클릭하면 CHECK에서 저장 없이 나갈지 확인한다. 예를 고르면 선택값을 버리고 옵션을 닫는다. 아니오 또는 B를 누르면 선택값과 현재 항목을 유지한다.

옵션에서 CHECK가 열리면 자체 정렬을 사용하는 하위 Canvas를 포함해 현재 옵션 화면보다 앞에 표시한다.

게임·그래픽·사운드 탭에서 패드는 Dpad_X로 설정값을 변경하며 하단에 Dpad_X 변경, B 나가기, Dpad_Y 이동을 표시한다. 조작 탭에서는 A로 키 변경을 시작하며 하단에 A 변경, B 나가기, Dpad_Y 이동을 표시한다. 저장 버튼 아래에는 X 아이콘을 표시한다.

조작 탭의 패드 키 설정 목록에는 메뉴 조작(Dpad / L_2D)과 지도 이동(R_2D)이 각각 한 행에 표시된다. 두 행은 변경할 수 없으며 선택하면 목록 아래에 경고가 표시된다.

패드 진동의 켜기·끄기 표시는 저장된 진동 설정으로 갱신하며 자동 번역 바인딩에서 제외한다.

패드 키 변경 중에는 현재 취소 버튼의 아이콘을 안내한다. 취소 버튼을 짧게 누르면 키로 지정하고 0.5초간 누르면 키 변경을 취소한다. 입력 대기 제한은 10초다.

키보드 키 변경 안내도 목록 아래에 표시한다. Backspace를 누르면 기존 키를 유지하고 키 변경을 취소한다. Delete는 일반 키로 지정할 수 있다.

컨트롤러 설정은 자동, 키보드·마우스, 패드 중에서 선택한다. 자동은 현재 메뉴 입력 장치에 따라 조작 설정 목록을 전환한다. 키보드·마우스와 패드는 해당 장치의 목록을 고정한다. 키 변경 중에는 목록을 유지하며, 선택한 컨트롤러 모드는 변경 내용 저장으로 적용한다.

옵션의 화면 밝기와 볼륨 슬라이더는 패드 좌우 입력으로 조정한다.

기록에서는 기억·파편의 Charbutton에 포커스한 동안 A 확인을 표시하고, A로 해당 목록의 첫 아이콘에 들어간다. 아이콘 목록과 몬스터 탭에는 A 확인을 사용하지 않는다.
