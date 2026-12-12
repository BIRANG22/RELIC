# 유물 런타임 통합

## 승인 범위

신규 17개 및 변경된 6개 유물의 실행 효과, 런타임 CSV, 현지화 엑셀/언어 테이블을 갱신한다. 신규 17개 중 기존 아이콘이 연결된 13개는 연결만 비우고 이미지 파일은 유지한다. 077~080의 빈 아이콘은 그대로 둔다.

## 구현 설계

- 기존 BattleEquipmentEffectService와 공통 효과 실행 경로에 연결한다. 효과 파라미터는 Relic/Effect DB 값을 사용한다.
- 조건 상태는 CharacterRuntimeData와 MonsterRuntimeData에 보관한다. 전투 시작과 턴 시작에 각 수명에 맞게 초기화한다. 기존 캐릭터/몬스터 스냅샷 직렬화를 이용하고 새 네트워크 프레임워크는 추가하지 않는다.
- 균열의 송곳의 '처음'은 전투당 최초 성공한 기억 취약 부여다. 공명석/공명의 팔찌는 턴당 각각 최초 성공 및 최초 기준 충족을 기록한다. 공명의 팔찌는 공명석을 포함한 실제 증폭 부여량으로 판정한다.
- 결속의 문장은 생존 파티원 모두가 같은 슬롯에서 기억을 실제 실행했을 때, 소유자별 슬롯당 한 번 발동한다. 이동 예약은 기억 사용에 포함하지 않는다.
- 넉백/그랩은 논리 그리드가 실제 변경된 경우만 발동한다. 이동하지 않은 턴은 강제 이동을 포함한 실제 그리드 변경으로 판단한다.
- 회복 유물은 실제 생명력 회복 성공 여부로 판정한다. 순백의 깃털은 기억의 직접 회복, 치유의 종은 해당 소유자가 제공하는 회복에 적용한다. 까마귀의 깃은 다른 아군의 실제 회복에 발동한다.
- 지속 피해와 재생은 SourceCharacterId로 마지막 부여자를 기록한다. 기존 단일 상태 스택과 감소 규칙을 유지하며, 여러 캐릭터가 같은 상태를 중첩했다면 마지막 부여자에게 지속 피해 처치/재생의 소유권을 부여한다. 적 처치는 RuntimeId 기준 한 번만 보상하여 연타/추가 피해/후처리의 중복 보상을 방지한다.
- 상태 변화가 확정된 뒤 기존 BattleRelicEffectEvents로 표시한다. UI/VFX 완료 여부는 결과를 결정하지 않는다.
- 현지화는 수정한 유물의 이름/효과와 신규 효과 정의를 한국어 및 기존 5개 외국어 열에 반영하고 기존 키 ID를 유지한다.

## 검증 계획

데이터와 YAML 참조 검증, 전체 C# 컴파일, 승인된 테스트 폴더의 경계/중복 발동 회귀 테스트를 수행한다. Unity 에디터 직접 제어 및 batchmode는 사용하지 않는다. 실제 씬 표시/플레이/멀티 왕복은 미검증 항목으로 보고한다.

## 구현 결과

- 신규 17개와 변경 6개 유물의 조건 및 발동을 기존 장비 효과 서비스에 연결했다. 슬롯 조건, 턴당/전투당 최초 발동, 실제 강제 이동, 체력 조건 회복, 상태 부여 보정, 강타 소모, 턴 종료 증폭, 처치 보상을 반영했다.
- `CharacterRuntimeData`에 턴별/전투별 이력, `MonsterRuntimeData`에 처치 보상 귀속 ID, `StatusEffectRuntimeData`에 상태 부여자 ID를 추가했다. 기존 JSON 스냅샷에 포함되는 공개 필드다.
- 처치 보상 계산은 런타임 데이터 목록으로 처리한다. 씬의 몬스터 목록을 수집하고 결과를 표시하는 부분은 `BattleEffectUtility` 어댑터에 두었다. 결과에 영향을 주는 랜덤은 추가하지 않았다.
- `GameDataRuntime.csv`를 원본 엑셀에서 다시 생성했다. 유물 80개, 효과 223개이며 이전 효과 ID 13개는 활성 정의와 유물 참조에서 제거했다.
- 현지화 94개 키를 한국어·영어·중국어 간체/번체·일본어·스페인어에 반영했다. 새 키 56개를 추가하고 기존 키 ID는 유지했다. 엑셀의 키 ID는 긴 정수의 정밀도 손실을 막도록 문자열로 저장했다. 기존 미사용 번역 키는 기존 동기화 정책에 따라 보존했다.
- 신규 유물 중 기존 이미지가 연결되었던 `004, 006, 008, 009, 011, 019, 020, 021, 022, 056, 057, 061, 072`의 아이콘 연결만 해제했다. `077~080`의 미등록 상태와 나머지 유물의 아이콘 및 원본 이미지 파일은 유지했다.

## 변경 파일

- 데이터: `Assets/ExcelSource/Localization.xlsx`, `Assets/Resources/Data/GameDataRuntime.csv`, `Assets/Language/Text Shared Data.asset`, `Assets/Language/Text_{ko,en,zh-Hans,zh-Hant,ja,es}.asset`, `Assets/DB/RelicIconDatabase.asset`. `GameData.xlsx`에는 앞서 승인된 이름/효과/계수/레어도/가격 변경이 포함되어 있다.
- 전투: `BattleRelicEffectService.cs`, `BattleEquipmentEffectService.cs`, `BattleEffectBase.cs`, `BattleEffectUtility.cs`, `BattleDamageModifierUtility.cs`, `BattleStatusEffectService.cs`, `BattlePassiveSkillService.cs`, `BattleCharacter.cs` 및 상태·회복·강제 이동 효과 어댑터.
- 런타임 상태: `CharacterRuntimeData.cs`, `MonsterRuntimeData.cs`, `StatusEffectRuntimeData.cs`.
- 테스트: `Assets/Tests/EditMode~/RelicDataIntegrationTests.cs`, `Assets/Tests/EditMode~/BattleRelicBugRegressionTests.cs`.
- 설계/검증: 이 문서 및 앞서 작성한 `Relic_Data_Update_20261212.md`, `Relic_Effect_ID_Update_20261212.md`, `Relic_Price_Update_20261212.md`.

## 검증 결과와 한계

- MSBuild로 `Assembly-CSharp.csproj`, `Assembly-CSharp-Editor.csproj` 컴파일 성공.
- 실제 컴파일 산출물과 Unity 관리 DLL을 참조하는 독립 NUnit 회귀 테스트 126개 통과. 체력 경계, 고독한 검 피해 디스패치, 파티 슬롯 조건, 처치 중복 방지, 공명의 팔찌 기준/보상 분리, 상태 스택 소유권 등을 포함한다.
- 엑셀/CSV의 Relic·Effect 전체 행 일치, 모든 유물의 효과 참조/레어도/양수 가격, 폐기 효과 정의 제거를 검증했다.
- 현지화의 기존 키 ID 보존, 새 키 56개, 6개 언어의 계수 토큰 일치, 한국어 원문 일치, ID 중복 없음, 변경 대상 이외의 Localization.xlsx ZIP 내부 파일 보존을 검증했다.
- 아이콘 연결 13개 해제와 기존 빈 항목·다른 아이콘 유지, `git diff --check` 통과.
- Unity 에디터의 실제 임포트·UI 표시·플레이 중 효과 연출, 언어별 원어민 감수, 멀티플레이 송수신은 검증하지 않았다. 독립 테스트는 Unity PlayMode 통합 테스트를 대체하지 않는다.
- 멀티플레이는 기존 스냅샷 경로를 유지하며 상태 이력 필드만 확장했다. 커밋·Push·PR은 수행하지 않았다.
