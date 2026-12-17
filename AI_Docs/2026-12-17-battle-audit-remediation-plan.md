추가 재대조 결과: [최초 목록 대조·누락 보완·시뮬레이션 보고서](2026-12-17-battle-audit-reconciliation.md)를 최신 결과로 확인한다. 이 보고서 이후 기반 작업 누락과 추가 전투 예외를 보완했다.

# 전투 감사 수정 및 검증 결과 (2026-12-17)

## 주요 구현

| 범위 | 반영 내용 |
|---|---|
| 광휘·여운·침투·정화 | 증폭/강타만 광휘 적용, 실제 중독 증가량으로 여운 방어도 지급, 유물 중독에도 침투 적용, 반복 부여마다 추가하되 재귀 방지, 회복 전 75% 조건과 실제 자기 회복량으로 정화 계산 |
| 다단·단일 적·영혼흡수 | 타격 횟수와 피해 계수 분리, 살아 있는 적 수 기준, 서로 다른 적중 대상 수+총 적중 수(3명×2타=9 회복) |
| 룬·유물 조합 | 기세를 방어도 초기화 전에 처리, 추가타를 특수 피해에도 반영, 흑요석 반지의 방어도 무시를 피해 문맥에 전달, 마력 수정의 기억 전체 추가 실행, 온기의 재생 출처 보존 |
| 후속 피해·처치 | 최후의 관통을 공격 종료 후 처리, 관통 출혈 연계, 탄력/가시/상태 피해/충돌의 처치 출처 및 보상 경로 통합, 결과의 처치 중복 집계 방지 |
| 이동·사망 | 일반 이동과 넉백·그랩의 칸별 출혈, 이동 중 사망 시 중단 및 후속 충돌 차단, 죽은 시전자/대상 효과 차단(죽은 대상 허용 효과 예외), 장막·두꺼운 가죽의 지속 피해 제외 유지 |
| 수치 경계 | 상태 중첩·반복량·주요 특수 피해·회복의 정수 넘침 방지, 회복 불가/실제 회복 0 처리 |
| 몬스터 | 바로우 E_Resistance 통일 및 도주 요청 소모, 아라벨라 2페이즈 E_WebCreation 데이터 추가, Mon_03/04의 데이터 밖 Ember 자동 부여 제거, 모르트의 막힌 부활 후보 뒤쪽 탐색 |
| 기믹 관리 | 18개 기믹/특성/연출 연결을 MonsterMechanicDatabase에 등록. 워크벤치 몬스터의 특수기믹·특성 탭에서 조회·수정, 원본 프리팹 설정 편집과 기존 저장/취소/충돌 검사 연결 |
| 런타임 상태 | 모르트 AI 판단/유골/부활 상태를 런타임 데이터로 이동, 방 로드 시 초기화 |
| 랜덤·저장·디버그 | seed 및 RNG 내부 상태 저장/복원, 결과 랜덤 BattleRandom 사용, 카드 뒷면 VFX는 연출 랜덤으로 분리, 배포 빌드 디버그 입력 진입 차단 |
| 데이터·번역 | GameData.xlsx와 런타임 CSV 동기화, Localization.xlsx 및 6개 언어 테이블의 관련 17개 키 반영 |

## 검증 결과

- Unity 설치의 Roslyn과 프로젝트 참조로 런타임 Assembly-CSharp 및 에디터 Assembly-CSharp-Editor 독립 컴파일 성공.
- BattleAuditRegressionTests 및 기존 RuneEffectRulesTests 컴파일 성공. 기존 테스트의 존재하지 않는 피해 ID와 두 조건 동시 충족 기대값 수정.
- RunBattleAuditValidation.ps1 실행: 1,020개 단언 통과. 이 중 1,000개는 RNG 정수 범위 반복 검사이며 1,020개 장비 조합을 플레이했다는 의미가 아니다. 실제 순수 규칙 소스와 최소 Unity 의존성 대역을 사용한다.
- VerifyBattleAuditData.cjs 실행: 776개 데이터/현지화/기믹 검사 통과. 게임 원본 셀·CSV, 번역 원본·6개 언어 테이블, 기믹 ID/몬스터/효과/스킬 참조, 에셋 GUID/프리팹 오브젝트/노출 필드 대조 포함.
- 검증 기대값은 Assets/Tests/EditMode~/ 내 JSON으로 보관하여 임시 Library 패치 파일 의존 제거.
- git diff --check 통과. 줄바꿈 정규화 안내만 있으며 공백 오류 없음.

## 검증하지 못한 항목 및 적용 범위

- Unity 에디터 직접 제어와 batchmode를 사용하지 않았다. Unity Test Runner 실행, 실제 전투 재생, 애니메이션/카메라/VFX 타이밍 및 HUD 표시는 미검증.
- 워크벤치 화면에서 실제 저장·취소·Undo·외부 변경 충돌의 사용자 조작은 미검증. 코드 컴파일과 YAML 참조만 확인했다.
- 모든 캐릭터·룬·유물의 전체 조합을 게임 내에서 실행한 것은 아니다. 강제 이동 중 사망, 상태 처치 연쇄, 다단/추가 실행, 보스 페이즈 전환은 실제 플레이 통합 확인이 필요하다.
- 저장은 기존 방 입장 체크포인트 구조를 유지한다. RNG 상태를 보존하지만 임의의 전투 중간 턴 저장/이어하기 기능을 새로 구현한 것은 아니다. 구버전 저장의 RNG 상태가 없으면 새 상태로 초기화한다.
- 기믹 DB는 기존 코드 기믹의 목록·참조 및 프리팹 설정 관리 역할을 한다. 모르트 부활 대기 턴은 DB 값을 실제 사용한다. 모든 AI 알고리즘을 데이터만으로 재작성하는 범용 기믹 실행기는 도입하지 않았다.
- 기존 Scene 어댑터와 일부 UI의 보상 후보 구성은 유지된다. 프로젝트 전체의 UI/전투 의존성을 제거하거나 네트워크 동기화를 완성한 상태는 아니다.

## 멀티플레이 영향

RNG 스냅샷, RuntimeId 기반 처치 중복 방지, 명령 실행 결과 및 런타임 상태 소유권을 보완했다. 기존 씬 어댑터를 통한 표시/대상 조회 경로는 남아 있으며 실제 네트워크 동기화·동일 명령 재현 통합 시험은 수행하지 않았다. 네트워크 프레임워크는 추가하지 않았다.

## 재검증

프로젝트 루트에서 다음을 실행한다.

~~~powershell
& Assets/Tests/EditMode~/RunBattleAuditValidation.ps1
node Assets/Tests/EditMode~/VerifyBattleAuditData.cjs
~~~

독립 프로젝트 컴파일 응답 파일은 Library/BattleAuditValidation/runtime.rsp, editor.rsp, tests.rsp에 생성했다. 이는 현재 Unity 참조 경로를 이용한 로컬 검증 산출물이다.

커밋/Push/PR/브랜치 변경/worktree 생성은 수행하지 않았다.

## 변경한 파일

- `AI_Docs/2026-12-17-battle-audit-remediation-design.md`
- `AI_Docs/2026-12-17-battle-audit-remediation-plan.md`
- `Assets/DB/MonsterMechanicDatabase.asset`
- `Assets/DB/MonsterMechanicDatabase.asset.meta`
- `Assets/ExcelSource/GameData.xlsx`
- `Assets/ExcelSource/Localization.xlsx`
- `Assets/Language/Text_en.asset`
- `Assets/Language/Text_es.asset`
- `Assets/Language/Text_ja.asset`
- `Assets/Language/Text_ko.asset`
- `Assets/Language/Text_zh-Hans.asset`
- `Assets/Language/Text_zh-Hant.asset`
- `Assets/Project/Editor/SkillWorkbench/SkillWorkbenchMonsterMechanics.cs`
- `Assets/Project/Editor/SkillWorkbench/SkillWorkbenchMonsterMechanics.cs.meta`
- `Assets/Project/Editor/SkillWorkbench/SkillWorkbenchWindow.cs`
- `Assets/Project/Scenes/YDM/Bootstrap.unity`
- `Assets/Project/Scenes/YDM/DebugBattle.unity`
- `Assets/Project/Scripts/BarrowAI.cs`
- `Assets/Project/Scripts/BattleRewardSkillPanelUI.cs`
- `Assets/Project/Scripts/Core/SaveSystem.cs`
- `Assets/Project/Scripts/CrashEffect.cs`
- `Assets/Project/Scripts/Debug/AnimationKeyTester.cs`
- `Assets/Project/Scripts/Debug/BattleDebugKillAllMonsters.cs`
- `Assets/Project/Scripts/Debug/BattleEffectDebugWindow.cs`
- `Assets/Project/Scripts/Debug/BattleUnitAnimatorDebugInput.cs`
- `Assets/Project/Scripts/Debug/RuntimeDataDebugKey.cs`
- `Assets/Project/Scripts/Debug/TestVfxWorkbench.cs`
- `Assets/Project/Scripts/Gameplay/Data/Database/MonsterMechanicDatabase.cs`
- `Assets/Project/Scripts/Gameplay/Data/Database/MonsterMechanicDatabase.cs.meta`
- `Assets/Project/Scripts/Gameplay/Data/DataManager.cs`
- `Assets/Project/Scripts/Gameplay/Data/Monster/MonsterMasterData.cs`
- `Assets/Project/Scripts/Gameplay/Data/Runtime/BattleRuntimeData.cs`
- `Assets/Project/Scripts/Gameplay/Data/Runtime/MonsterMechanicRuntimeState.cs`
- `Assets/Project/Scripts/Gameplay/Data/Runtime/MonsterMechanicRuntimeState.cs.meta`
- `Assets/Project/Scripts/Gameplay/Data/Runtime/MonsterRuntimeData.cs`
- `Assets/Project/Scripts/Gameplay/Data/Runtime/StatusEffectRuntimeData.cs`
- `Assets/Project/Scripts/Gameplay/Data/Skill/SkillRewardRoller.cs`
- `Assets/Project/Scripts/Gameplay/Runtime/Battle/BattleRandom.cs`
- `Assets/Project/Scripts/Gameplay/Runtime/Battle/BattleWardReactionService.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Actionrunner/BattleActionRunner.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Actionrunner/BattleStatusEffectService.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/BattleRoomLoader.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/BattleTurnExecutor.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Effect/BattleEffectBase.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Effect/BattleEffectContext.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Effect/BattleEffectUtility.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Effect/Effects/Damage/PierceEffect.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Effect/Effects/Damage/StrikeEffect.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Effect/Effects/Move/GrabEffect.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Effect/Effects/Move/KnockbackEffect.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Effect/Effects/Special/NewSkillPostEffects.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Effect/NewSkillEffectRules.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Effect/SkillExecutionResult.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Equipment/BattleEquipmentEffectService.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Equipment/BattleRelicEffectService.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Equipment/RuneEffectRules.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/RestRoom/RestRoomController.cs`
- `Assets/Project/Scripts/Gameplay/Scene/Battle/StartRoom/RelicChoiceAreaUI.cs`
- `Assets/Project/Scripts/MortAI.cs`
- `Assets/Project/Scripts/MortNecromancyTracker.cs`
- `Assets/Project/Scripts/RecordPanelUI.cs`
- `Assets/Resources/Data/GameDataRuntime.csv`
- `Assets/Tests/EditMode~/BattleAuditDataExpected.json`
- `Assets/Tests/EditMode~/BattleAuditLocalizationExpected.json`
- `Assets/Tests/EditMode~/BattleAuditRegressionTests.cs`
- `Assets/Tests/EditMode~/BattleAuditRegressionTests.cs.meta`
- `Assets/Tests/EditMode~/BattleAuditStandalone.cs`
- `Assets/Tests/EditMode~/BattleAuditStandalone.cs.meta`
- `Assets/Tests/EditMode~/RunBattleAuditValidation.ps1`
- `Assets/Tests/EditMode~/RunBattleAuditValidation.ps1.meta`
- `Assets/Tests/EditMode~/RuneEffectRulesTests.cs`
- `Assets/Tests/EditMode~/VerifyBattleAuditData.cjs`
- `Assets/Tests/EditMode~/VerifyBattleAuditData.cjs.meta`
