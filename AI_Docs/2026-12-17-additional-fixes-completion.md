# 추가 결함 수정·전체 밸런스 검토 완료 기록

## 주요 수정

- **FIX-01 방어도/회복 넘침:** 공용 BattleGainRules에서 포화 합산·곱셈·비율 계산, 실제 방어도 증가량을 처리한다. 룬 여운/정화·턴 시작·카르마 조건·공동 슬롯·패시브·지형·배양조 시작 방어도 경로에 적용했다. 유물 회복 보너스, 전투 종료/지형 회복, 만피 회복→방어도 곱셈도 보호했다. 기존 일반 범위 비율 반올림은 유지하고, 비율0일 때 큰 정수를 불필요하게 float로 바꾸지 않는다. 방어도 팝업은 포화 이후 실제 증가량을 사용한다.
- **FIX-02 중독 결과:** 실제 중독 결과에 BaseAmount/RuneAmount/RelicAmount를 구분한다. 상태 상한의 남은 공간을 기본→룬→유물 순으로 할당한다. 역병의 향로·감염된 바늘·썩은 심장의 결과 Amount는 실제 전체 증가량, SourceContribution은 해당 원인 기여량이다. 독주사기의 기여에는 침투분이 섞이지 않는다. 효과 피드의 표시 중복 억제 집계는 SourceContribution을 사용한다.
- **FIX-03 요새 연출 의존:** BattleFortressService가 RuntimeId/생존/고유 특성을 검증하고 방어도10을 확정한 뒤 ID·실제 증가량 결과를 반환한다. 씬 어댑터는 모든 루크의 결과를 첫 yield 전에 계산하고 이후 결과만 연출한다. Animator 부재나 연출 중단이 이미 확정된 방어도를 취소하지 않는다.
- **CHECK-04 구원 조사:** 사망 아군도 BattleUnitFinder 검색과 그리드 점유가 유지된다. ActionRunner는 죽은 대상을 허용하고 CharacterId 정렬 후 효과별 deadTargetCounts로 기억1회당 대상 수를 제한한다. 반복 시 별도 카운터로 다음 대상을 처리한다. ReviveEffect는 HP복귀/PlayRevived/HUD갱신을 한다. 코드상 추가 누락은 확인되지 않아 불필요한 부활 정책 변경은 하지 않았다. 장면 실행은 미검증이다.

## 변경 파일

이번 요청에서 변경한 생산 파일(이전 작업의 미커밋 수정은 그대로 유지):

- `Assets/Project/Scripts/Gameplay/Runtime/Battle/BattleGainRules.cs` 및 meta — 수치/요새 명령·결과 서비스
- 같은 Runtime/Battle 아래 `BattlePoisonApplicationService.cs`, `BattleGridEffectService.cs`, `CultureTankBattleStartEffectService.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Equipment/BattleEquipmentEffectService.cs`, `BattleRelicEffectService.cs`, `BattleRelicEffectResult.cs`
- 같은 BattleRoom 아래 `Actionrunner/BattleStatusEffectService.cs`, `Effect/BattleEffectUtility.cs`, `Skill/BattlePassiveSkillService.cs`
- `Assets/Project/Scripts/BattleEffectInfoFeed.cs`

검증 파일:

- `Assets/Tests/EditMode~/BattleAdditionalFixTests.cs` 및 meta
- `Assets/Tests/EditMode~/Invoke-BattleFixChecks.ps1`
- `Assets/Tests/EditMode~/Invoke-BattleBalanceAudit.ps1` — 영혼 흡수 비용4로 정정
- `Assets/Tests/EditMode~/AuditFullBalance.cjs` 및 meta — 전체 목록/비교 산출

문서/결과:

- [설계](2026-12-17-additional-fixes-design.md), 이 보고서
- [Unity 확인표](2026-12-17-unity-manual-qa.md) — 기존76개 갱신+전체 밸런스6개 실험군
- [전체 밸런스 검토](2026-12-17-full-balance-review.md), [전체 목록](2026-12-17-full-balance-inventory.md), [비교 JSON](2026-12-17-full-balance-data.json)
- [기존 조합 보고 정정](2026-12-17-battle-balance-review.md), [시나리오 결과 JSON](2026-12-17-battle-balance-results.json)

## 검증 결과

- 관리 코드 NUnit **205개 통과**. 새7사례에 일반 범위 방어도 비율 비교3,000회, 정수 상한·실제 delta·사망 대상, 중독 기여량/상한4조건, 요새 ID·특성·사망·상한 경계를 포함한다.
- 중독7·마나6·정화4 수치 시나리오 통과. 기존100 seed×100명령 중독 상태 회귀 포함.
- 데이터·현지화·기믹 참조 **776개 통과**. 원본 GameData.xlsx 대비21셀은 이전 승인 수정 범위이며 이번 요청에서는 Excel/CSV/DB 수치를 변경하지 않았다.
- 전체 목록: 캐릭터4, 플레이어 기억81, 룬40, 패시브 유물80, 활성 유물18, 몬스터15페이즈·기억48, 침식24. 효과 참조 누락0. 파티 부분집합15개, 고정 직접 피해 성분30×몬스터15=450쌍의 산술 비교 산출.
- 런타임·에디터 어셈블리 컴파일 성공, git diff --check 공백 오류 없음. 줄바꿈 LF→CRLF 경고는 공백 오류가 아니다.

## Unity에서 직접 확인할 항목

먼저 A09(역병의 향로), A07/A08(바늘/심장), B09(여운 방어도 상한), E09(루크2명/연출 중단), C13(구원 단일·재사용·Compound 전체 부활)을 실행한다. 경계값은 별도 디버그 픽스처로 준비한다. 일반 범위에서 이전과 피해·방어도·회복·비용이 동일한지도 대조한다.

그다음 G01~G06의 전체 밸런스 실험을 진행한다. 모든 유물 순열, AI/범위/페이즈 포함 자동 플레이, 실제 승률/빌드 완성률은 이번 관리 코드 시뮬레이션으로 검증하지 못했다. 전체 목록을 조사했다는 것과 전체 조합이 균형 잡혔다고 입증했다는 것은 다르다. 구원 장면 선택/점유/연출/다음 행동, 실제 네트워크 동기화도 미검증이다.

## 멀티플레이·Git

요새는 RuntimeId 명령→상태 변경→결과로 분리했고 중독은 실제 delta와 기여량을 결과로 제공한다. UI는 표시 집계만 변경했다. 네트워크 프레임워크나 동기화 프로토콜은 추가·변경하지 않았다. 실제 다중 클라이언트 검증은 하지 않았다. 커밋/Push/PR/브랜치·worktree 변경은 수행하지 않았다.
