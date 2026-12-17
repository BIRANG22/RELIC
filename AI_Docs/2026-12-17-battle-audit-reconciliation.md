# 최초 목록 재대조와 추가 검증 설계

후속 조합 조사에서 방어도 누적 상한 미처리 등 추가 문제가 발견되었으며, [추가 수정 보고](2026-12-17-additional-fixes-completion.md)에서 수정·검증 상태를 갱신했다. 아래 완료 표현은 당시 대조·검증 범위이며 모든 경로의 무결함을 뜻하지 않는다. 최신 상태는 [추가 결함·밸런스 보고](2026-12-17-battle-balance-review.md)와 [Unity 직접 검증 및 전체 밸런스 실험](2026-12-17-unity-manual-qa.md)를 함께 확인한다.

대화 원본(최초 프로그래머 작업 목록, 전체 확정 목록, 잔여 목록)을 다시 읽어 현재 구현과 대조했다. 최초 목록의 휴식방 추첨 서비스 분리, 이벤트 UI 상태 변경 분리, 저장 버전 제한/맵 변환 회귀, 기존 검증 실행기의 실패 무시 제거, 배포용 DebugBattle 진입 제한이 누락되어 있었다. 사용자 승인 범위에서 이 작업을 추가 수행한다.

휴식방은 후보 전체를 먼저 검증한 뒤 seed 기반 서비스로 추첨한다. 이벤트 상태 변경은 명령과 캐릭터 ID가 포함된 결과를 반환하는 공용 서비스로 통합한다. 저장은 지원 버전만 허용하고 기존 맵 변환을 테스트한다. 일반 빌드 목록에서 DebugBattle을 제외하고 진입 함수에도 제한을 둔다. 검증 실행기는 설치/컴파일 참조를 검색하고 선택 실행 대상을 표시하며 테스트 실패를 오류로 처리한다.

전투 시뮬레이션은 실제 런타임 서비스의 실행 가능한 관리 코드와 별도 정책 테스트로 진행한다. Unity 플레이 모드/씬/렌더링을 실행한 것으로 보고하지 않는다.

## 최종 대조 결과

최초 대화 원문은 [원본 목록](2026-12-17-battle-audit-original-scope.md)에 보존했다. 이전 완료 보고는 아래 기반 항목까지 완료한 것으로 보기에는 부족했다. 이번에 누락을 보완했으며, 원본 목록에 대한 구현 미반영 항목은 현재 대조 범위에서 남지 않았다. 다만 Unity 실제 플레이 및 화면 검증까지 완료했다는 뜻은 아니다.

| 최초/확정 항목 | 현재 반영 및 검증 |
|---|---|
| 휴식방 보상 추첨 분리 | RestMeditationRewardService로 후보·가중 추첨 이동. 세 후보 풀을 먼저 검증해 실패 시 난수 미소비. 순서가 다른 입력/100 seed 재현 테스트 실행 |
| 랜덤 시작·종료·복원 | BattleRandomState 저장/복원, 명시 seed/명령 없는 새 탐사 초기화, 탐사 포기 시 초기화. 연출 RNG 분리. 스냅샷 재현 및 범위 검사 실행 |
| 테스트 실행 체계 | 프로젝트 Unity 버전과 Bee 응답 파일 탐색. 실행 fixture 명시. KNOWN FAILURE 무시 제거, 실패 이름·인자 출력 후 실패 종료. 구형 도감/명중 성장 기대값을 데이터 기준으로 수정 |
| 저장 버전·맵 호환 | 지원 버전 1만 허용. 과거 맵 ID 경계·이미 변환된 ID·잘못된 ID·변환 멱등성과 파일 백업 복구 테스트 실행 |
| 이벤트 UI 상태 변경 | HP/최대 HP/최대 코스트/회복량을 EventPartyStatCommand → 상태 변경 → CharacterId 포함 결과로 분리. 기존 이벤트 실행 서비스도 동일 경로 사용 |
| 배포 디버그 정책 | DebugBattle 기본 빌드 목록 비활성화. TitleDebugBattleLauncher 및 개발 입력에 에디터/개발 빌드 제한. 개발 빌드에 DebugBattle을 넣으려면 빌드 목록에서 명시적으로 포함해야 함 |
| 광휘 | 증폭·강타만 대상. 실제 효과 판정/인접/자기 제외 경로 확인, 이름 필터 회귀 실행 |
| 침투·여운 | 일반/유물 중독을 BattlePoisonApplicationService로 통합. 룬→유물, 부여별 추가, 재귀 없음, 실제 증가량 결과. 반복·배증·상한·사망·잘못된 대상 ID 테스트 실행 |
| 정화 | 회복 전 75%와 실제 자기 회복량. 직접 회복/재생/흡혈/처치 회복 경로 대조, 경계/0 회복 규칙 실행 검증 |
| 연무·단일 생존 적 | 실제 공격 타격 수와 생존 적 수 전달. 조건 동시 충족 및 단일 조건 회귀 실행 |
| 기세 | 방어도 초기화 전에 판정하도록 연결. 규칙 테스트 및 호출 순서 코드 확인 |
| 날카로운 파편·섬광 | 특수 피해의 계산 계수와 추가 타격 분리. 피해/횟수 규칙 실행 검증 |
| 흑요석 반지 | 특수 피해의 계산식 유지, 방어도 무시 문맥 전달. 이번에 특수 피해 설명의 관통 미리보기도 보완 |
| 마력 수정·사슬낫 | 전체 기억 반복. 지원 기억도 대상 A 반복 후 B가 아니라 전체 대상 한 번씩 실행 후 재사용. 반복 실행 결과 분리·취합 경로 확인 |
| 온정 | 재생 출처 전달/기존 출처 보존. 상태 중첩 경로 확인 |
| 극의·절개 | 전체 타격 이후 추가 관통+출혈. 이번에 마지막 재사용까지 끝난 시점에만 극의 처리하도록 보완 |
| 영혼흡수 | 서로 다른 대상+총 적중. 3명×2타=9 및 마나 상한 실행 검증 |
| 탄력·가시·지속 피해·충돌 처치/수확 | 주체·명령·결과 전달 및 공통 보상. 처치 ID 중복 방지 테스트 실행. 몬스터 유발 충돌을 포함한 사망 정리 콜백 보완 |
| 일반 이동·넉백·그랩 | 칸별 출혈, 사망 시 이후 칸·지형 처리 중단. 강제 이동도 일반 이동과 동일하게 위치 변경→출혈→생존 시 지형 순서로 통일 |
| 몬스터 이동 | 이동 경로를 대각선으로 생략하지 않고 기존 축 순서의 모든 칸을 처리하도록 수정. 2×3 이동의 5칸 경로 테스트 실행 |
| 몬스터 도약·순간 재배치 | 아라벨라 도약/라이칸 추적의 착지 누락을 연결. 녹턴과 함께 지나가는 중간 지형이 없는 즉시 재배치는 실제 착지 1회 출혈로 통일, 제자리면 없음. 이는 칸별 보행/넉백·그랩과 구분한 적용 정책임 |
| 시전자·대상 사망 | 효과 진입 차단과 재사용·후처리 중단. 마지막 타격에서 죽은 시전자의 탄력 후처리도 중단 |
| 상태·회복·자원 수치 상한 | 중첩/배증/방어도/마나 회복/스킬 성장/유물 곱셈·합산 넘침 방지. 상한 경계 실행 검증 |
| 장막·두꺼운 가죽 | 지속 피해 제외 유지, 원본·6개 언어 설명 동기화 |
| 바로우 | E_Resistance 데이터 통일 및 피격 도주 요청 해제. 데이터 대조 통과 |
| Mon_03/04 및 기타 초기 특성 | 데이터 기준 특성 초기화, 임의 Ember 제거. Characteristic03도 로딩·도감 표시 연결 |
| 아라벨라 2페이즈 | 강습·얽힘·거미줄 데이터 일치, 기믹 DB 연계 |
| 모르트 | 막힌 첫 후보 뒤쪽 탐색, 런타임 부활 기록 및 AI 상태, DB 대기 턴 소비. 코드/컴파일 검증 |
| 기믹 DB·워크벤치 | 엘리트/보스 18개 항목, 실제 프리팹 연결. 몬스터/스킬/효과 ID 드롭다운과 잘못된 참조 검증 추가. 소스 프리팹 설정 편집 유지 |
| 데이터·현지화 | 원본 엑셀 전체 셀 변경 21개가 승인 목록과 일치. 원본/CSV/6개 언어/프리팹 참조 776 검사 통과. Unity가 저장한 여러 줄·16진 이스케이프 YAML 지원 |
| 멀티플레이 경계 | 명령/실제 상태 결과/ID·RNG 스냅샷 중심으로 보완. 네트워크 프레임워크 미추가. 기존 씬 어댑터는 남음 |

## 실행한 검증과 시뮬레이션

- 런타임 Assembly-CSharp, 에디터 Assembly-CSharp-Editor 및 선택 회귀 테스트 컴파일 성공.
- Invoke-BattleFixChecks.ps1: **198개 관리 코드 NUnit 사례 실행 통과**. Unity 대역으로 재구현한 전투 엔진이 아니라 컴파일한 프로젝트 어셈블리의 실행 가능한 서비스/규칙을 직접 호출한다.
- 이 중 상태 시뮬레이션: **100개 seed × 100회 = 10,000회 중독 부여 명령**을 독립 기대 모델과 대조. 반복 부여·배증·실제 증가량·상한·사망·착지 경로·처치 중복·영혼흡수 사례도 실행.
- RunBattleAuditValidation.ps1: 순수 규칙 단언 **1,020개 통과**(1,000개는 난수 정수 범위 반복 검사).
- VerifyBattleAuditData.cjs: **776개** 데이터·현지화·기믹 참조 검사 통과.
- CompareBattleWorkbook.cjs Library/BattleAuditValidation/original.xlsx: 수정 전 원본 대비 **21개 셀 변경 전부 승인 범위**.
- git diff --check: 공백 오류 없음.

## 검증하지 못한 범위

- **Unity 플레이 모드 시뮬레이션은 실행하지 않았다.** AGENTS.md의 에디터 직접 제어 및 batchmode 금지에 따라 실행 가능한 관리 코드 상태 시뮬레이션까지 수행했다.
- 실제 씬 전투의 전체 장비 조합, 물리/점유와 애니메이션 타이밍, 보스 페이즈 전환, 몬스터 부활 배치 및 HUD/VFX는 실제 플레이 미검증이다.
- 워크벤치 실제 클릭·Undo·취소·저장·충돌 처리도 에디터 화면 미검증이다.
- 상태 시뮬레이션은 전체 게임 엔진/전체 캐릭터 조합의 자동 플레이가 아니다. 특히 여운 방어도는 중독 서비스의 실제 결과를 소비하는 규칙을 검사했으며 씬의 장착 DB·표시까지 통합 실행한 것은 아니다.
- 저장 정책은 기존 방 입장 체크포인트를 유지한다. 임의의 전투 중간 턴 저장 기능이나 완전한 네트워크 재현 시스템을 추가한 것은 아니다.

## 재현 명령

~~~powershell
& Assets/Tests/EditMode~/Invoke-BattleFixChecks.ps1
& Assets/Tests/EditMode~/RunBattleAuditValidation.ps1
node Assets/Tests/EditMode~/VerifyBattleAuditData.cjs
node Assets/Tests/EditMode~/CompareBattleWorkbook.cjs Library/BattleAuditValidation/original.xlsx
. Assets/Tests/EditMode~/BattleValidationEnvironment.ps1
$editorResponse = Compile-BattleAssembly -Editor $true
~~~

원본 비교의 original.xlsx는 이 작업 시작 전 보관한 로컬 검증 산출물이다. 다른 환경에서는 비교할 수정 전 GameData.xlsx 경로를 전달한다. 테스트 실행은 전체 Unity Test Runner 대신 위에 명시된 fixture/관리 코드 범위를 대상으로 한다.

커밋/Push/PR/브랜치 변경은 에이전트가 수행하지 않았다. 작업 중 외부에서 기존 변경이 현재 HEAD에 반영된 것을 확인했으며, 이후 수정과 검증은 그 현재 상태 위에서 계속했다.

## 이번 재대조에서 변경한 주요 파일

- 휴식 보상: Assets/Project/Scripts/Gameplay/Data/Skill/RestMeditationRewardService.cs, Gameplay/Scene/Battle/RestRoom/RestRoomController.cs
- 이벤트: Assets/Project/Scripts/Gameplay/Scene/Battle/EventRoom/EventPartyStatService.cs, EventRoomController.cs, EventChoiceExecutionService.cs
- 저장·진입: Assets/Project/Scripts/Core/SaveSystem.cs, Gameplay/Scene/Lobby/LobbyBattleEntryService.cs, Gameplay/Data/Runtime/BattleRuntimeData.cs, Debug/TitleDebugBattleLauncher.cs, ProjectSettings/EditorBuildSettings.asset
- 상태·수치: Assets/Project/Scripts/Gameplay/Runtime/Battle/BattlePoisonApplicationService.cs, BattleMovementStepRules.cs, Gameplay/Data/Runtime/MonsterRuntimeData.cs, SkillRuntimeStore.cs
- 전투 실행: Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Actionrunner/BattleActionRunner.cs, BattleStatusEffectService.cs, MonsterSkillEffectService.cs, BattleRoomLoader.cs
- 효과·장비: BattleRoom/Effect/BattleEffectContext.cs, BattleEffectUtility.cs, Effects/Move/KnockbackEffect.cs, GrabEffect.cs, Effects/Special/NewSkillPostEffects.cs, BattleRoom/Equipment/BattleEquipmentEffectService.cs, BattleRelicEffectService.cs, RelicEffectRules.cs, Assets/Project/Scripts/CrashEffect.cs
- 미리보기·워크벤치: Assets/Project/Scripts/BattlePlayerSkillPreviewCalculator.cs, Assets/Project/Editor/SkillWorkbench/SkillWorkbenchMonsterMechanics.cs
- 테스트: Assets/Tests/EditMode~/BattleAuditFoundationTests.cs, BattleAuditSimulationTests.cs, BattleValidationEnvironment.ps1, Invoke-BattleFixChecks.ps1, RunBattleAuditValidation.ps1, NewSkillEffectRulesTests.cs, RecordMonsterDiscoveryTests.cs, VerifyBattleAuditData.cjs, CompareBattleWorkbook.cjs, BattleAuditLocalizationExpected.json
- 문서: AI_Docs/2026-12-17-battle-audit-original-scope.md, 2026-12-17-battle-audit-reconciliation.md, 2026-12-17-battle-audit-remediation-plan.md

위 목록은 현재 git diff만이 아니라 이번 재대조에서 수정한 전체 범위다. 일부는 작업 중 외부에서 현재 HEAD에 반영되었다. 새 소스/검증 파일에는 해당 meta도 포함된다.
