# 스킬 ID별 DB 연결 편집기

2026-12-10 승인 설계를 반영한 현재 동작. 상세 계획은 [개편 설계](2026-12-10-skill-workbench-db-design.md), 기존 연출 대응은 [이전 기록](2026-12-10-monster-skill-migration.md)을 참고한다.

## 목록
- 메뉴: Tools > Relic > Skill Workbench.
- GameData.xlsx는 읽기 전용. 캐릭터/몬스터 스킬 ID, 이름, 소유자, 분류 및 기존 연출 경로에 필요한 메타데이터만 사용한다. 전투 수치/효과 공식은 스킬 로더로 파싱하지 않는다. CSV 비교/불일치 검사는 하지 않는다.
- 엑셀 저장 시 1초 간격 변경 확인 후 목록을 다시 읽는다. 읽기 실패 시 이전 목록과 임시 편집을 유지하고 재시도한다. 수동 새로고침도 편집본을 폐기하지 않는다.
- 캐릭터 → 캐릭터 이름, 몬스터 → 보스/엘리트/노말 → 몬스터 이름으로 필터링한다. 전체/공용/미연결도 제공한다.
- 목록에 아이콘, 분류, ID와 이름을 함께 표시한다. 신규 ID는 DB 미연결 표시, DB에 남은 삭제 ID는 원본 ID 없음 표시. 기존 연결을 자동 삭제하지 않는다.

## 편집
- 캐릭터: SkillIconDatabase, SkillVfxDatabase, SkillAttackOverrideDatabase.
- 몬스터: MonsterSkillIconDatabase, MonsterSkillVfxDatabase, MonsterSkillAttackOverrideDatabase.
- 선택 스킬의 범위 아이콘과 독립 사운드 DB 항목을 편집한다.
- StatusVfxDatabase, 캐릭터/몬스터 프리팹 DB, 공통 연출, 씬 Override, 개별 VFX 사운드 나열은 편집 영역에서 제거했다. 기존 게임 에셋과 사운드 연결은 보존한다.
- DB/프리팹의 기준 환경은 기존 로컬 참조 > DataManager > 기본 DB 순서를 따른다. 프리팹은 미리보기 모델/기존 애니메이션 해석에만 사용한다.
- 추가/해제/수정은 임시 ScriptableObject 편집본에 쌓는다. 검증 후 저장/변경 취소/Undo 및 기존 충돌 검사·복구 경로를 유지한다.

## 몬스터 DB
- 애니메이션 DB: SkillId, 선택 MonsterId, 준비/실행 State, 준비 시간.
- VFX DB: 동일 키, 준비/실행 VFX, 대상 타일 재생 여부, 투사체/피격 효과 설정.
- MonsterId가 비어 있으면 공용. 전용 > 공용 순서로 조회한다. 공유 설정을 복제하여 현재 대상 전용 설정을 만들 수 있다.
- 인스펙터에는 스킬 ID/몬스터 ID/Animator State 드롭다운을 제공한다. 모델이 없는 공용 State는 문자열 입력도 가능하다.
- 기존 15개 몬스터·페이즈의 51개 연결을 전용 항목으로 이전했다. 프리팹 12개와 Bootstrap/DebugBattle의 DataManager에 DB를 명시적으로 연결했다.
- DB 항목이 없는 경우만 기존 설정으로 호환한다. DB에서 명시적으로 비운 값은 옛 연출로 되돌리지 않는다. 기존 슬롯 데이터는 이전 비교와 호환을 위해 보존한다.

## 미리보기 및 멀티플레이 경계
준비/행동 애니메이션과 VFX를 기존 격리 프리뷰에서 함께 확인한다. 게임 스크립트와 전투 판정은 실행하지 않는다. 실제 투사체 이동/대상 배치, 렌더링 Override, BlendTree, 소리의 공간/피치/볼륨 및 실제 페이즈 재생은 Unity 실행 검증 대상이다.
전투 상태, Command/Result, 랜덤, 동기화 프로토콜은 변경하지 않는다. MonsterId/SkillId를 이용해 연출 설정만 조회한다.
