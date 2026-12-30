# 로비 하단 표시 순서
기본 화면은 Background 위에 Lobby_button과 ReadyButton을 둔다. 침식 선택, 유물 상점, 배양조, 캐릭터 설정에서는 ReadyButton 대신 공용 BackButton을 표시한다. Ready 이동 중에는 기존 전환 컴포넌트로 Lobby_button을 페이드하고 ReadyButton을 숨긴다. PlayButton과 Ready 전용 BackButton은 이동하는 Panel 밖에 고정하고 기존 클릭 연결을 유지한다.

## 구현 및 검증
씬의 하단 배경과 공용 뒤로가기에 독립 Canvas를 지정한다. 블러 해제 후 Ready 본문이 10000으로 돌아와도 하단 배경과 조작부가 그 위에 있고 튜토리얼 10020 아래에 있도록 한다. 장식 배경은 입력을 받지 않는다. 씬 참조와 정렬 순서, 컴파일을 확인한다.

## 정비와 탐사 버튼 전환
PlayButton을 Ready의 이동 영역에서 꺼내 ReadyButton과 같은 Canvas 좌표에 고정한다. 정비 버튼은 탐사 버튼의 입력 영역과 선, 마스크, 호버 및 클릭 연출을 사용한다. 열림이 완료되면 탐사로 교체하고 닫힘이 완료되면 정비로 돌아간다. 이동 중에는 버튼의 실행을 차단한다. 기존 탐사 조건과 패드 참조는 유지한다.

 Ready 전용 BackButton은 Ready 아래에서 Panel과 형제 관계로 배치한다. 위치는 (-850, -445)로 고정하고 기존 CanvasGroup 페이드와 전환 중 입력 잠금을 유지한다.

## 패널별 하단 버튼
ClearErosion, ExpButton, MixButton, RelicRefreshButton은 각 패널 아래에서 기존 위치 (0, -330)에 배치한다. 배경(10002) 앞에서 공용 뒤로가기와 같은 순서(10005)로 표시하고 각 Canvas에 GraphicRaycaster를 연결한다. CharacterSettingPanel의 InfoText는 (0, -445)를 유지하고 Canvas 정렬 순서 10003으로 하단 배경 앞에 표시한다.

## 공용 뒤로가기 닫기 연출
네 패널에서 공유하는 BackgroundPanel/BackButton에 CanvasGroup을 연결한다. 닫기 시작과 동시에 입력을 막고 기존 0.18초 진행률에 맞춰 버튼만 SmoothStep으로 흐리게 한다. 배경과 체인의 기존 타이밍을 유지하고 닫기 취소와 비활성화 시 버튼 투명도와 입력을 복원한다.
