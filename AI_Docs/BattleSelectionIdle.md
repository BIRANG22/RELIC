# 전투 캐릭터 선택 모션 복구

전투 프리팹 A~D의 playBattleReadyAnimationOnSelect 값이 꺼져 있어 선택 시 재생 함수가 즉시 종료된다.

1. 네 프리팹에서 이 설정만 활성화한다.
2. 기존 BattleCharacter의 선택 시 battle_ready, 해제 시 Idle 재생 흐름을 유지한다.
3. 각 캐릭터의 컨트롤러와 두 상태의 클립 참조, 프리팹 변경 범위를 확인한다. 전투 판정과 동기화에는 영향이 없다.
