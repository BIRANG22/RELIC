# 탐사 보고 침식도 슬롯

1. Battle과 DebugBattle의 탐사 보고에 LobbyErosionLevel을 별도 연결한다. 획득 아이템은 StorageSlotUI를 유지한다.
2. 로비와 탐사 보고 모두 Icon과 Text를 채운다. Text는 침식 단계에 따라 I, II, III로 표시하며 미선택은 비운다. 기존 그리드와 최대 12칸, 이름 툴팁, 미선택 안내를 유지한다.
3. 두 씬의 프리팹 참조와 아이콘 구조를 검증하고 변경된 테스트 및 스크립트를 컴파일한다.
