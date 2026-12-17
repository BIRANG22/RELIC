# 몬스터 AI 공통 규칙

- 새 몬스터의 전용 AI는 MonsterAIBase를 상속한다. 전용 AI를 등록하지 않으면 DefaultMonsterAI가 첫 보유 스킬 하나로 계획을 만든다.
- 대상 탐색은 SelectTargetByDistance를 사용한다. 대각선 포함 거리와 상하좌우 거리, 같은 줄 필터, 동점의 후보 순서 또는 BattleRandom을 선택할 수 있다.
- 기본 접근은 FindNonCollisionApproachStep을 사용한다. 주변, 같은 가로줄, 같은 가로줄의 좌우 인접 칸을 목표로 지정할 수 있다. 충돌을 시도하는 행동은 IsCharacterCollisionMoveCandidate를 사용한다.
- 후퇴는 FindRetreatMove에 스킬과 이동 칸 수를 전달한다. 랜서와 블라이트는 2칸 후퇴와 행동 순서를 공유하고 보유 스킬 1번 이동, 2번 공격, 3번 광역 효과를 사용한다.
- 공격이 움직임을 포함할 때는 해당 경로 또는 착지 칸을 검사한다. 수평 돌진의 중간 칸 검사에서는 대상 칸을 제외하여 충돌 공격을 허용한다.
- 통과 불가 여부는 IsBlocked를 사용한다. 지상 효과의 적용 및 AI 위험도는 CanAffectMonster를 사용한다. 공중 유닛과 잔여물·거미줄의 몬스터 면역을 반영한다.
- 몬스터별 스킬 연결, 타이밍, 페이즈, 충돌 시도 조건은 각 AI에 둔다. BattleMonsterTurnPlanner는 행동 계획을 받아 타임라인 슬롯을 배정한다.
