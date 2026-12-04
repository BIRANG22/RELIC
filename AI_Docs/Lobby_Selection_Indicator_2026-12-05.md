# 탐사 현재 조작 대상 아이콘

사용자 정정: 편성 여부를 표시하는 아이콘이 아니다. 마우스 호버, 패드 포커스, 그리드 배치 중인 캐릭터, 유물 장착 대상 캐릭터를 표시한다.

- CharacterSelect/CharBtn_0~5/Char/icon_action 배치를 유지한다.
- CharBtn의 편성 선택 상태에서 아이콘을 켜던 연결을 제거했다.
- CharPick에서 현재 조작 대상 하나만 켠다. 그리드 선택/드래그 중이면 SpawnGridPanel의 대상 CharacterId를 우선 사용한다. 그 외에는 패드 EventSystem 포커스 또는 마우스 최상단 UI 레이캐스트의 소유 CharBtn을 사용한다.
- 유물 슬롯 등 캐릭터의 자식을 가리켜도 부모 CharBtn으로 귀속한다. 대상 밖으로 벗어나거나 패널이 닫히면 아이콘을 끈다.
- SpawnGridPanel 연결은 탐사 CharPick에 명시적으로 직렬화했다. 전투/멀티플레이 상태 변경 없이 기존 상태만 읽는다.
- 변경 파일: CharBtn.cs, CharPick.cs, SpawnGridPanel.cs, Lobby.unity.
- 검증: 게임 및 Editor 빌드 성공, 여섯 아이콘 경로와 배치 패널 참조, 편성 상태 활성화 제거 정적 검사 통과. 실제 Unity 플레이의 마우스·패드·유물 장착·그리드 선택은 미검증.
- 커밋/Push/PR 미수행.
