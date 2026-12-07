# 유물 효과 데이터와 실행 로직 보완

## 범위와 데이터
- Effect 기존 186개는 다른 시트, C# 코드, 직렬화된 에셋 참조를 대조하여 모두 보존했다. 삭제 가능한 미사용 효과는 0개다.
- E_Spawn_Spider_Egg와 E_Spider_Web를 등록한다. 기존 코드 실행 경로는 유지한다.
- 빈 Relic 23개를 연결한다. 철갑 유충은 조건 4와 방어도 3을 독립된 효과 파라미터로 보존하여 새 유물 효과 정의는 24개다. Effect 총 212개.
- 원본 엑셀의 다른 셀 값, 기존 스타일 ID, 시트 구성 및 ZIP 부속 파일을 보존한다. 런타임 CSV에도 같은 변경을 반영한다.

## 실행 설계
- 기존 BattleEquipmentEffectService를 partial로 확장하고 새 유물 구현은 BattleRelicEffectService.cs에 모은다.
- 슬롯은 표시상 1~5, 내부 인덱스 0~4다. 홀수/짝수 조건은 이동을 제외한 기억 예약을 턴 실행 직전에 검사한다.
- 사슬낫은 3번 슬롯의 첫 기억의 효과 묶음을 원래 순서대로 추가 적용한다. 이동과 지형 피해도 포함한다. 추가 적용의 명중/처치 결과는 별도로 계산한 뒤 원래 결과에 병합해 후처리 효과가 이전 명중을 중복 계산하지 않게 한다. 비용과 기억 사용 이벤트는 중복 발생시키지 않는다.
- 실제 사용한 슬롯, 같은 슬롯의 아군 기억 사용 횟수, 실제 피해 여부, HP 손실, 첫 방어도 획득 및 다음 턴 방어도를 CharacterRuntimeData에 저장한다. 네트워크의 기존 캐릭터 스냅샷 직렬화에 포함된다.
- 부서진 나침반은 같은 캐릭터의 이동과 기억이 한 슬롯에 섞이는 예약을 양방향으로 거절한다.
- 아군 동일 슬롯 방어도는 실제 기억 실행을 기준으로, 먼저 사용한 아군에게도 빠짐없이 지급한다. 편자는 파티의 실제 사용 슬롯 합집합이 5개일 때 발동한다.
- 각 기억은 자기 비용만 차감하고 다른 예약 비용은 유지한다. 소모 조건은 실제 차감량을 기준으로 하며 카르마 내부 반 칸 단위는 한 번만 환산한다.
- 휴식 고정 회복은 장착자에게 적용하고 기존 파티 퍼센트 회복은 유지한다. 모든 피해 감소는 일반/관통/상태/지형 피해의 실제 적용 지점에 한 번 적용한다. HP 소모 비용은 피해 감소 대상이 아니다.
- 보석함은 사용 가능한 빈 유물 칸을 채운다. 소모품 칸과 잠긴 칸, 보석함 자신, 장착 중인 중복 후보를 제외하고 ID 순서로 정렬한 후보에서 BattleRandom으로 선택한다. 일반 장착, 보상 장착, 장비 교환 경로에서 공통 서비스를 호출한다.

## 유물 연결
- Relic_P_010 사슬낫: `E_Slot3_First_Memory_Repeat`
- Relic_P_011 저주의 송곳니: `E_Slot3_Debuff_Value_Delta`
- Relic_P_015 부서진 나침반: `E_Free_Move_Exclusive_Memory_Slot`
- Relic_P_016 갈라진 사발: `E_Alone_Slot_Damage_Delta`
- Relic_P_019 단안경: `E_Odd_Memory_Slots_Empty_Next_Smite`
- Relic_P_020 망원경: `E_Even_Memory_Slots_Empty_Next_Boost`
- Relic_P_021 초승달 브로치: `E_Odd_Slot_Buff_Mana_Delta`
- Relic_P_022 보름달 펜던트: `E_Even_Slot_Damage_Mana_Delta`
- Relic_P_023 편자: `E_All_Slots_Memory_Party_Charge`
- Relic_P_024 책갈피: `E_Previous_Turn_Memory_Slot_Value_Delta`
- Relic_P_025 맞물린 고리: `E_Ally_Same_Slot_Memory_Armor`
- Relic_P_028 서약의 팔찌: `E_Battle_Start_Karma_Half`
- Relic_P_042 신수의 뿔: `E_No_Damage_Dealt_Next_Armor`
- Relic_P_049 흉터 난 뿔: `E_HP_Lost_Next_Armor`
- Relic_P_050 핏빛 양초: `E_Memory_HP_Cost_All_Enemy_Damage`
- Relic_P_064 수호의 족쇄: `E_End_Turn_Remaining_Mana_Armor`
- Relic_P_067 블럭집: `E_Rest_Heal_Flat`
- Relic_P_071 쇠사슬 조끼: `E_All_Damage_Flat_Reduction`
- Relic_P_072 철갑 유충: `E_Memory_Resource_Armor_Threshold;E_Memory_Resource_Armor_Amount`
- Relic_P_073 수비대 깃발: `E_First_Memory_Armor_Multiplier`
- Relic_P_074 뾰족한 갈고리: `E_Memory_Minimum_Damage`
- Relic_P_075 보석함: `E_Equip_Fill_Empty_Relic_Slots`
- Relic_P_076 흑철 염주: `E_Karma_Cost_Armor_Multiplier`

## 검증
- Unity 6000.0.68f1의 기존 응답 파일과 Roslyn 컴파일러를 사용한 전체 Assembly-CSharp 컴파일 통과. 에디터 실행 및 batchmode는 사용하지 않음.
- 새 경계 조건 테스트, 추가 효과의 결과 격리 테스트와 기존 SpecialDamageRelicModifierTests를 Mono에서 실행: 64개 통과, 실패 0개.
- 전체 시트의 EffectIds 참조 누락 0개, 중복 효과ID 0개, Relic 빈 효과ID 0개. Effect와 Relic의 XLSX/CSV 값 일치.
- 원본의 일부 스타일 레코드에 XML 네임스페이스가 혼재해 일반 openpyxl 스타일 로더와 공통 수식 검증 스크립트가 읽지 못한다. 기존 스타일을 수정하지 않고 XML 및 읽기 전용 값 비교로 원본 보존과 변경 셀을 검증했다.
- Unity 플레이 모드의 실제 전투, UI 연출 및 멀티플레이 왕복 동기화는 미검증이다.
- 커밋, Push, PR, 브랜치 변경 없음.
