# 스킬 통합 편집기

## 승인된 범위
- 엑셀에서 등록한 캐릭터·몬스터 스킬을 하나의 Unity EditorWindow에서 관리한다.
- GameData.xlsx와 GameDataRuntime.csv는 읽기 전용이다. 툴에는 스킬 생성/삭제 및 엑셀 임포트 기능이 없다.
- 메뉴: Tools > Relic > Skill Workbench.
- 현재 데이터의 기준은 캐릭터 81개, 몬스터 48개다. 개수는 하드코딩하지 않는다.

## 구성
- SkillEditorCatalog: 원본 엑셀/CSV 대조, 종류+ID 식별, 사용 대상, 이동 제외 몬스터 연출 슬롯 계산.
- SkillEditorResolver: 실행 환경의 DB와 프리팹을 찾아 편집 영역·최종 연출·공유 출처를 구성한다.
- SkillEditorTransaction: ScriptableObject 복제본 및 격리된 프리팹 콘텐츠 편집, 파일/메모리 충돌 검사, 개별 저장과 복구.
- SkillEditorPreview: 게임 MonoBehaviour를 제거한 별도 프리뷰 장면에서 클립 샘플링 및 파티클 시뮬레이션.
- SkillWorkbenchWindow: 목록, 편집, 미리보기, 참조, 변경 검토를 제공한다.

## 저장 원칙
조회만으로 원본 데이터를 생성/수정하지 않는다. 추가/해제/수정은 임시 편집본에 쌓인다.
저장 가능한 대상은 Assets 내부의 .asset 및 .prefab이며 ExcelSource와 Resources/Data는 제외한다.
씬 Override는 사용처 조사에서 표시하며, 저장된 씬의 BattleUnitAnimator를 명시적으로 선택하면 해당 연출 속성을 편집할 수 있다.
씬은 미저장 변경이 없을 때만 열며 격리된 복제본에서 편집한 속성만 원본에 반영한다. 같은 씬의 다른 객체는 저장/취소 후 편집한다.
코드/현지화/세이브는 출처 조회 대상이다.
원본이 다른 Inspector에서 미저장 상태이거나 디스크에서 바뀐 경우 저장을 거부한다.
저장 전 원본을 Library/SkillWorkbenchRecovery에 복사한다. 예외가 발생하면 원본 바이트로 복원한다.
정상 저장 후에는 complete 파일이 생성된다. 중단된 저장은 paths.txt와 번호별 backup으로 복구할 수 있다.
편집 변경이 있는 동안 assembly reload를 지연하고, 저장/취소/종료 시 해제한다.
커밋, Push, PR 및 기존 데이터 일괄 정리는 이 구현에 포함하지 않는다.

## 적용 경로
- 캐릭터: 로컬 DB 참조 > 선택한 DataManager의 DB > 기본 경로(환경을 선택하지 않았을 때).
- 애니메이션: 이동 특수 처리, 캐릭터별 Override, 공통 Override, 유형별 기본 슬롯. 반복 슬롯도 편집할 수 있다.
- 몬스터: ID 지정이 하나라도 있으면 ID 방식. 그렇지 않으면 이동을 제외한 순서 방식.
- 순서 기반 프리팹을 편집할 때 monsterSkillId를 임의로 채우지 않는다. 기존 다른 연출을 끊는 부분 전환을 방지한다.
- 공유 프리팹/아이콘 키/VFX 사운드를 바꾸면 모든 사용처에 영향을 준다는 것을 표시한다.
- 몬스터 아이콘: 새 skillOverrides 목록의 스킬별 이미지가 있으면 우선 적용하고 기존 공유 키로 fallback한다.
- 사운드: 기존 VFX 큐와 DBAudioSource를 유지하며 SoundDatabase.skillSfxList를 추가한다.
  키는 Character:<ID> 또는 Monster:<ID>. 기존 큐에 추가 재생되며 비어 있으면 기존 결과와 같다.
  캐릭터 다단 공격은 playOncePerAction을 따르고 독립 루프는 loopDuration 후 정지한다.
- 패시브는 효과 적용 완료 후 CharacterId/SkillId 이벤트를 발행하고 BattleUnitAnimator가 연출을 재생한다. 효과 결과는 변경하지 않는다.

## 작업 흐름
1. 엑셀을 직접 수정하고 기존 도구로 런타임 CSV를 갱신한다.
2. 편집기에서 목록 새로고침 후 스킬과 사용 캐릭터/몬스터를 선택한다.
3. 필요하면 기준 씬의 DataManager와 Sound DB를 지정한다. 씬별 연출은 선택한 스킬 소유자의 BattleUnitAnimator를 씬 연출 Override에 지정한다.
4. 미설정 항목을 추가하거나 연결/값을 변경한다. 공통 슬롯은 공유 영향이 있다.
5. 이미지, 개별 음원, 애니메이션, VFX 및 준비+행동 조합을 미리본다.
6. 원본/코드/씬 Override 사용처를 조회하고 변경 내용을 검토한다.
7. 검증 후 변경된 원본만 저장한다. 취소하면 원본에 반영하지 않는다.

## 미리보기와 검증 경계
게임 판정, AI, 네트워크, 실제 피해 계산은 프리뷰에서 실행하지 않는다.
준비/행동의 클립과 VFX는 함께 미리보지만 실제 타깃 배치, 투사체 궤적, 카메라/렌더링 Override,
BlendTree 혼합 및 특수 코드의 정확한 재현은 전투 실행 검증 대상이다.
오디오 원본 미리 듣기는 Unity Editor AudioUtil을 사용한다. 피치/볼륨/공간 설정의 실제 적용은 게임 재생에서 검증한다.
기존 데이터의 누락/오래된 ID를 자동 보정하지 않는다.

## 검증 계획
- Unity의 실제 C# 참조 및 컴파일러로 runtime/editor 어셈블리 컴파일.
- 독립 Mono harness로 실제 catalog 구현을 실행: 엑셀/CSV 읽기 전용 해시, 129개 로딩, 종류별 식별, 슬롯 계산, 저장 경계.
- Assets/Tests/EditMode~/SkillWorkbenchTests.cs: 배열 추가 시 기존 값 복제 방지, 편집 취소, 독립 사운드 키, 아이콘 fallback 등.
- Unity batchmode 및 에디터 원격 제어는 사용하지 않는다. 창 렌더링, 실제 Audio/VFX 재생, 저장/Undo Unity 실행 검증은 별도 확인 대상이다.

## 멀티플레이
전투 결과와 Command/State/Result 흐름을 변경하지 않는다. 새 런타임 동작은 아이콘 조회, 독립 사운드 및 패시브 결과 이벤트에 따른 연출이다.
