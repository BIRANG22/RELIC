# 유물 효과 ID 정리

## 승인 범위와 설계

GameData.xlsx의 Relic 및 Effect 시트만 변경한다. 신규 17개 유물에 효과 ID를 연결하고, 의미가 바뀐 기존 6개 유물의 ID와 정의를 교체한다. 변경 전 정의 6개와 폐기 유물 전용 정의 7개는 현재 엑셀의 다른 시트 및 직렬화 에셋에서 참조하지 않음을 확인했다.

- 기존 ID 교체: 책갈피, 서약의 팔찌, 활력의 지팡이, 독주사기, 톱니 단검, 까마귀의 깃.
- 폐기 전용 정의: 저주의 송곳니, 단안경, 망원경, 초승달 브로치, 보름달 펜던트, 철갑 유충의 조건 및 획득량.
- 의미가 다른 공용 효과는 재사용하지 않는다. 예를 들어 첫 이동 비용 감소와 첫 이동 비용 면제, 기억 중독 부여량 증가와 모든 중독 부여량 증가는 구분한다.
- 순백의 깃털은 회복량 3과 체력 조건 50%를 두 효과 항목으로 연결하여 기존 `3;50`의 의미를 보존한다. 횟수계수는 `1;1`로 맞춘다.
- 바람의 깃털은 비용 면제 활성값 1을 사용한다. 비용 0을 감소량으로 해석하지 않는다.
- 기존 6개 정의 행을 교체하고, 폐기 7개 정의 행과 뒤쪽 빈 행에 신규 정의를 배치한다. 유물 ID, 행 위치, 이름, 설명, 레어도와 가격은 유지한다.
- 상태효과가 아닌 유물 규칙 정의는 기존 방식대로 Neutral / EndTurn 0 / Trigger 0 / Mark 0으로 등록한다.

## 구현 및 검증 계획

1. 현재 파일을 기준으로 보존 사본을 확보한다.
2. Relic의 EffectIds와 필요한 계수만 변경하고 Effect의 정의 및 툴팁을 작성한다.
3. XLSX 패키지의 지정된 셀만 수정하여 다른 시트와 원본 서식을 보존한다. 이전 작업에서 artifact-tool의 테마 가져오기가 실패했으므로 같은 XML 보존 방식을 사용한다.
4. 전체 시트의 효과 참조, 정의 중복, 유물의 빈 효과 ID, 계수 연결과 설명 토큰을 검증한다.
5. 저장 후 다시 열어 검증하고, 변경된 시트 외 패키지 항목의 바이트 일치를 확인한다.

## 경계

이번 승인은 엑셀 데이터 정리에 한정된다. 전투 코드, 기존 코드의 이전 ID 상수, 런타임 CSV 및 Localization.xlsx는 변경하지 않는다. 신규 ID의 실행 코드 연결 및 전투 동작 검증은 별도 작업이다. 공용 효과와 이번 교체에 무관한 미사용 후보는 유지한다. Unity 에디터 제어 및 batchmode 실행을 하지 않는다.

## 반영한 ID

| 유물 | 이전 ID | 반영 ID |
| --- | --- | --- |
| 책갈피 | `E_Previous_Turn_Memory_Slot_Value_Delta` | `E_Previous_Turn_Memory_Slot_Damage_Delta` |
| 서약의 팔찌 | `E_Battle_Start_Karma_Half` | `E_Battle_Start_Karma_Recovery` |
| 활력의 지팡이 | `E_High_HP_Buff_Cost_Delta` | `E_High_HP_First_Memory_Per_Turn_Cost_Delta` |
| 독주사기 | `E_Damage_Poisoned_Fixed` | `E_Poison_Apply_Value_Delta` |
| 톱니 단검 | `E_Damage_Bleeding_Fixed` | `E_Knockback_Bleeding_Enemy_Bleed` |
| 까마귀의 깃 | `E_Ally_Buff_Charge` | `E_Heal_Other_Ally_Mana_Recovery` |
| 고독한 검 | `(신규)` | `E_Slot1_Only_Self_Memory_Damage_Delta` |
| 결속의 문장 | `(신규)` | `E_All_Allies_Same_Slot_Memory_Party_Armor` |
| 바람의 깃털 | `(신규)` | `E_First_Move_Cost_Zero` |
| 웅크린 날개 | `(신규)` | `E_No_Move_Previous_Turn_Swift` |
| 무거운 추 | `(신규)` | `E_Knockback_Enemy_Vulnerable` |
| 자석 팔찌 | `(신규)` | `E_Grab_Enemy_Armor` |
| 순백의 깃털 | `(신규)` | `E_Low_HP_Ally_Memory_Heal_Delta;E_Ally_Heal_HP_Threshold_Percent` |
| 치유의 종 | `(신규)` | `E_HP_Lost_This_Turn_Ally_Heal_Delta` |
| 썩은 심장 | `(신규)` | `E_Kill_Poisoned_All_Enemy_Poison` |
| 피에 굶주린 송곳니 | `(신규)` | `E_Kill_Bleeding_Heal` |
| 균열의 송곳 | `(신규)` | `E_First_Memory_Vulnerable_Multiplier` |
| 저주받은 방패 | `(신규)` | `E_Weakened_Enemy_Damage_Reduction` |
| 광전사의 가면 | `(신규)` | `E_Smite_Consumed_Armor` |
| 푸른 수정 | `(신규)` | `E_End_Turn_Has_Boost_Mana_Recovery` |
| 공명석 | `(신규)` | `E_First_Ally_Boost_Per_Turn_Value_Delta` |
| 공명의 팔찌 | `(신규)` | `E_First_Ally_Boost_Threshold_Per_Turn_Charge` |
| 영혼 수집기 | `(신규)` | `E_Kill_Enemy_Mana_Recovery` |

## 검증 결과

- 신규 유물 연결 17개, 기존 유물 ID 교체 6개. 신규 정의 24개와 기존 정의 제거 13개를 반영해 Effect 정의는 212개에서 223개가 되었다.
- 신규 효과 참조 누락 0개, 중복 효과 ID 0개, 80개 유물의 빈 효과 ID 0개. Relic 및 Effect 시트의 누락 참조는 없다.
- 기존에 Monster!Q10에서 참조하는 E_Targeting 정의가 없는 문제 1건은 원본과 동일하게 유지했다. 이번 유물 작업과 무관하므로 수정하지 않았다.
- 유물별 효과/수치/횟수 계수 배열의 대응, 설명 토큰 인덱스 및 숫자 형식을 검증했다.
- Relic 및 Effect 시트 XML 외 모든 XLSX 패키지 항목은 바이트 단위로 동일하다. 기존 서식과 수정 범위 외 셀 값을 보존했다.
- 저장된 XLSX 재열기 검증 통과. Excel 화면 렌더링 및 Unity 실행 검증은 수행하지 않았다.
- 코드와 런타임 CSV는 변경하지 않았으며 신규 ID는 실행 코드 연결 전까지 게임 동작을 보장하지 않는다.
- 멀티플레이 구조 변경 없음. 커밋/Push/PR 미수행.
