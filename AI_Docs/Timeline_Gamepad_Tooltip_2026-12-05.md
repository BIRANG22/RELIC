# 타임라인 패드 선택 설명

TimelineOrderClickTarget.cs에서 패드 포커스의 PointerEnter/Exit를 내부 TimelineSkillIconHoverUI에 전달한다. 마우스와 동일한 설명 팝업, 범위 미리보기, 소유 캐릭터 강조를 사용한다. 선택 이동 또는 행동 오브젝트 비활성 시 해제한다. 실제 마우스 이벤트에는 중복 전달하지 않는다.

검증: 게임/Editor 빌드 성공. 실제 패드 플레이 미검증. 전투/멀티플레이 상태 변경 없음. 커밋/Push/PR 미수행.
