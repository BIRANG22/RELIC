# 전체 밸런스 데이터 목록과 비교

자동 생성: AuditFullBalance.cjs. 변경된 데이터만이 아니라 현재 CSV 전체 유효 행을 대상으로 한다. 빈 예약 캐릭터 Char_05/06은 제외한다. 아래 비용은 ResourceCostValue, 점유는 Entry다. 장비 효과·몬스터 특성·상태·범위·AI·침식 적용 전 비교이므로 강약 순위나 승률이 아니다. 실제 적중 위치와 방어도 회복/소모에 따라 결과가 달라진다.

## 검사 규모

| 분류 | 개수 |
|---|---|
| characters | 4 |
| skills | 81 |
| monsterPhases | 15 |
| monsterSkills | 48 |
| runes | 40 |
| relics | 80 |
| compounds | 18 |
| erosion | 24 |
| partySubsets | 15 |
| directComponents | 30 |
| matchups | 450 |

## 캐릭터와 모든 부분집합

파티 크기별 비교다. 실제 허용 파티 크기는 게임의 편성 제한을 따르며 부분집합 모두가 출전 가능하다는 의미는 아니다. 패시브/장비 보정 전 합계다.

| 구성 | HP 합 | 마나 합 | 회복 합 |
|---|---|---|---|
| 힐트 | 96 | 10 | 4 |
| 카야 | 85 | 12 | 4 |
| 힐트+카야 | 181 | 22 | 8 |
| 헤이즈 | 77 | 14 | 4 |
| 힐트+헤이즈 | 173 | 24 | 8 |
| 카야+헤이즈 | 162 | 26 | 8 |
| 힐트+카야+헤이즈 | 258 | 36 | 12 |
| 이네스 | 90 | 11 | 4 |
| 힐트+이네스 | 186 | 21 | 8 |
| 카야+이네스 | 175 | 23 | 8 |
| 힐트+카야+이네스 | 271 | 33 | 12 |
| 헤이즈+이네스 | 167 | 25 | 8 |
| 힐트+헤이즈+이네스 | 263 | 35 | 12 |
| 카야+헤이즈+이네스 | 252 | 37 | 12 |
| 힐트+카야+헤이즈+이네스 | 348 | 47 | 16 |

## 전체 플레이어 기억

| ID | 이름 | 캐릭터 | 자원 | 비용 | 점유 | 범위 | 효과:수치×횟수 |
|---|---|---|---|---|---|---|---|
| S_Move_1 | 이동 | ALL | Cost | 1 | 1 | Range_Move | E_Move:0×1 |
| S_Passive_101 | 용린 | Char_01 | Ulti | 0 | 0 | Range_Self | E_Armor:4×1 |
| S_Passive_102 | 용혈 | Char_01 | Ulti | 0 | 0 | Range_Self | E_Lifesteal:1×1; E_Passive_Lose_HP:3×1 |
| S_Passive_201 | 기세 | Char_02 | Ulti | 0 | 0 | Range_Self | E_Elasticity:2×1 |
| S_Passive_202 | 예리 | Char_02 | Ulti | 0 | 0 | Range_All | E_Bleed:3×1 |
| S_Passive_301 | 순환 | Char_03 | Ulti | 0 | 0 | Range_Party | E_Charge:1×1 |
| S_Passive_302 | 독기 | Char_03 | Ulti | 0 | 0 | Range_All | E_Poison:3×1 |
| S_Passive_401 | 서약 | Char_04 | Ulti | 0 | 0 | Range_Party | E_Armor:2×1 |
| S_Passive_402 | 열망 | Char_04 | Ulti | 0 | 0 | Range_All | E_Vulnerable:2×1 |
| S_Unique_101 | 용의 가호 | Char_01 | Ulti | 3 | 2 | Range_Party | E_Armor:12×1 |
| S_Unique_102 | 피의 참격 | Char_01 | Ulti | 4 | 3 | Range_16 | E_MissingHPStrike:50×1 |
| S_Unique_103 | 거센 포효 | Char_01 | Ulti | 2 | 3 | Range_13 | E_Strike:15×1; E_Knockback:1×1 |
| S_Unique_201 | 질풍난무 | Char_02 | Ulti | 4 | 3 | Range_13 | E_Strike:5×4 |
| S_Unique_202 | 달그림자 | Char_02 | Ulti | 3 | 2 | Range_06 | E_Pierce:21×1 |
| S_Unique_203 | 절단 | Char_02 | Ulti | 3 | 3 | Range_16 | E_Strike:18×1; E_Bleed:2×1 |
| S_Unique_301 | 활성화 | Char_03 | Ulti | 3 | 3 | Range_Party | E_Grit:1×1; E_Charge:2×1 |
| S_Unique_302 | 맹독화 | Char_03 | Ulti | 2 | 1 | Range_25 | E_Poison:6×1 |
| S_Unique_303 | 무력화 | Char_03 | Ulti | 3 | 2 | Range_23 | E_Strike:16×1; E_Weaken:1×1 |
| S_Unique_401 | 은총 | Char_04 | Ulti | 3 | 3 | Range_Party | E_Heal:3×1 |
| S_Unique_402 | 처형 | Char_04 | Ulti | 4 | 3 | Range_23 | E_Strike:20×1; E_Vulnerable:2×1 |
| S_Unique_403 | 성역 | Char_04 | Ulti | 3 | 2 | Range_Party | E_Armor:8×1; E_Ward:2×1 |
| S_Ability_101 | 반월베기 | Char_01 | Cost | 3 | 2 | Range_15 | E_Strike:8×1 |
| S_Ability_102 | 휘두르기 | Char_01 | Cost | 5 | 2 | Range_18 | E_Strike:13×1 |
| S_Ability_103 | 지면강타 | Char_01 | Cost | 3 | 2 | Range_16 | E_Strike:9×1; E_Knockback:1×1 |
| S_Ability_201 | 제2식 연무 | Char_02 | Cost | 3 | 2 | Range_11 | E_Strike:3×2 |
| S_Ability_202 | 제1식 백야 | Char_02 | Cost | 4 | 2 | Range_04 | E_Pierce:10×1 |
| S_Ability_203 | 제5식 낙화 | Char_02 | Cost | 3 | 2 | Range_10 | E_Strike:7×1; E_Bleed:1×1 |
| S_Ability_301 | 루멘 | Char_03 | Cost | 4 | 2 | Range_b_04 | E_Boost:1×1 |
| S_Ability_302 | 베놈 | Char_03 | Cost | 5 | 2 | Range_23 | E_Poison:4×1 |
| S_Ability_303 | 펄스 | Char_03 | Cost | 3 | 2 | Range_04 | E_Strike:8×1 |
| S_Ability_401 | 자비 | Char_04 | Cost | 5 | 2 | Range_b_09 | E_Cure:3×1 |
| S_Ability_402 | 응징 | Char_04 | Cost | 3 | 2 | Range_12 | E_Strike:7×1; E_Vulnerable:1×1 |
| S_Ability_403 | 비호 | Char_04 | Cost | 3 | 2 | Range_b_04 | E_Armor:5×1 |
| S_Core_101 | 수호의 기운 | Char_01 | Cost | 3 | 2 | Range_b_02 | E_Armor:6×1 |
| S_Core_102 | 피의 갑주 | Char_01 | Hp | 5 | 1 | Range_Self | E_Armor:12×1 |
| S_Core_103 | 꼬리 쓸기 | Char_01 | Cost | 2 | 1 | Range_10 | E_Strike:4×1; E_Knockback:1×1 |
| S_Core_104 | 갑주 파쇄 | Char_01 | Cost | 3 | 2 | Range_11 | E_Strike:6×1; E_Vulnerable:2×1 |
| S_Core_105 | 가시 갑옷 | Char_01 | Cost | 3 | 2 | Range_Self | E_Ward:3×1 |
| S_Core_106 | 전투의 기세 | Char_01 | Cost | 5 | 1 | Range_b_01 | E_Smite:2×1 |
| S_Core_107 | 압도 | Char_01 | Cost | 3 | 2 | Range_20 | E_Strike:6×1; E_Weaken:1×1 |
| S_Core_108 | 생명의 가호 | Char_01 | Ulti | 1 | 2 | Range_b_04 | E_Armor:4×1; E_Cure:2×1 |
| S_Core_109 | 무모한 일격 | Char_01 | Cost | 4 | 2 | Range_02 | E_Strike:16×1; E_MissSelfDamage:8×1 |
| S_Core_110 | 갈증 | Char_01 | Hp | 4 | 2 | Range_Self | E_Lifesteal:2×1; E_Boost:2×1 |
| S_Core_111 | 철갑 돌진 | Char_01 | Ulti | 2 | 2 | Range_05 | E_Rush:1×1; E_ArmorStrike:1×1 |
| S_Core_112 | 핏빛 수확 | Char_01 | Cost | 5 | 3 | Range_10 | E_Strike:6×1; E_ValueUpOnKill:2×1 |
| S_Core_201 | 간파 | Char_02 | Cost | 4 | 1 | Range_Self | E_Blindside:2×1 |
| S_Core_202 | 비상검 | Char_02 | Cost | 3 | 2 | Range_15 | E_Move:1×1; E_Strike:9×1 |
| S_Core_203 | 비연검 | Char_02 | Cost | 3 | 2 | Range_16 | E_Strike:9×1; E_Move:-1×1 |
| S_Core_204 | 전투감각 | Char_02 | Ulti | 1 | 1 | Range_Self | E_Boost:2×1 |
| S_Core_205 | 절명 | Char_02 | Cost | 4 | 2 | Range_08 | E_Bleed:4×1; E_Weaken:1×1 |
| S_Core_206 | 일섬 | Char_02 | Cost | 2 | 1 | Range_09 | E_Strike:4×1 |
| S_Core_207 | 급소베기 | Char_02 | Cost | 3 | 2 | Range_14 | E_Strike:7×1; E_Fatigue:1×1 |
| S_Core_208 | 폭풍쇄도 | Char_02 | Cost | X | 3 | Range_05 | E_Pierce:X×3 |
| S_Core_209 | 혈맥쐐기 | Char_02 | Cost | 2 | 2 | Range_03 | E_Pierce:8×1; E_Bleed:2×1 |
| S_Core_210 | 혈화만개 | Char_02 | Cost | 3 | 2 | Range_12 | E_DamageUpIfBleeding:10×1 |
| S_Core_211 | 환영검무 | Char_02 | Ulti | 3 | 2 | Range_16 | E_StrikeCountByBuff:4×1 |
| S_Core_212 | 공단참 | Char_02 | Cost | 4 | 2 | Range_11 | E_Pierce:7×1; E_ValueUpOnHit:2×1 |
| S_Core_301 | 등불의 광휘 | Char_03 | Cost | 5 | 2 | Range_b_04 | E_Smite:1×1 |
| S_Core_302 | 마나 스파크 | Char_03 | Cost | 4 | 1 | Range_b_07 | E_Charge:3×1 |
| S_Core_303 | 날카로운 섬광 | Char_03 | Cost | 3 | 2 | Range_23 | E_Strike:9×1 |
| S_Core_304 | 마비독 | Char_03 | Cost | 4 | 2 | Range_24 | E_Poison:4×1; E_Weaken:1×1 |
| S_Core_305 | 짙은 그림자 | Char_03 | Ulti | 1 | 2 | Range_22 | E_Fatigue:3×1; E_Vulnerable:1×1 |
| S_Core_306 | 영혼 흡수 | Char_03 | Cost | 4 | 2 | Range_24 | E_Strike:8×1; E_RestoreManaPerHitTarget:1×1 |
| S_Core_307 | 마력 공명 | Char_03 | Ulti | 2 | 1 | Range_b_09 | E_Focus:1×1 |
| S_Core_308 | 암흑 섬광 | Char_03 | Cost | 4 | 2 | Range_13 | E_Strike:10×1; E_Weaken:1×1 |
| S_Core_309 | 독성증식 | Char_03 | Cost | 6 | 3 | Range_12 | E_PoisonEqualTargetPoison:1×1 |
| S_Core_310 | 니아의 불꽃 | Char_03 | Ulti | 2 | 2 | Range_06 | E_Bondage:1×1 |
| S_Core_311 | 니아의 속삭임 | Char_03 | Cost | 9 | 3 | Range_Party | E_Swift:2×1 |
| S_Core_312 | 극성맹독 | Char_03 | Cost | 5 | 2 | Range_24 | E_Poison:4×1; E_TriggerPoison:1×1 |
| S_Core_401 | 희생 | Char_04 | Hp | 4 | 2 | Range_b_07 | E_Armor:5×1; E_Cure:2×1 |
| S_Core_402 | 죄의 무게 | Char_04 | Cost | 3 | 2 | Range_08 | E_Strike:9×1 |
| S_Core_403 | 고결한 의지 | Char_04 | Cost | 3 | 1 | Range_b_02 | E_Armor:4×1; E_Ward:1×1 |
| S_Core_404 | 신의 숨결 | Char_04 | Cost | 4 | 2 | Range_Self | E_Karma:1×1; E_Cure:3×1 |
| S_Core_405 | 제네시스 | Char_04 | Ulti | X | 3 | Range_21 | E_RandomStrike:9×X |
| S_Core_406 | 파멸의 선고 | Char_04 | Cost | 4 | 2 | Range_22 | E_Vulnerable:3×1 |
| S_Core_407 | 고통의 계시 | Char_04 | Cost | 4 | 2 | Range_15 | E_Strike:10×1; E_Vulnerable:1×1; E_Bleed:1×1 |
| S_Core_408 | 심판 집행 | Char_04 | Ulti | 3 | 3 | Range_All | E_RemoveArmor:1×1 |
| S_Core_409 | 결속 | Char_04 | Cost | 5 | 2 | Range_Party | E_Bond:1×1 |
| S_Core_410 | 가중처벌 | Char_04 | Cost | 4 | 2 | Range_13 | E_StrikeByVulnerable:6×1 |
| S_Core_411 | 인과율 | Char_04 | Cost | 8 | 2 | Range_12 | E_DebuffDouble:2×1 |
| S_Core_412 | 구원 | Char_04 | Ulti | 5 | 3 | Range_b_09 | E_Revive:10×1 |

## 고정 직접 피해 성분 비교

다른 효과, 취약/약화, 패시브, 범위 명중 수, 반격, 반복/성장 제외. 파편 열은 타당-2/추가1타만 적용한 산술 모델이며 엔진 전체 검증이 아니다. X나 조건부 피해는 위 기억 목록에서 별도 검토한다.

| 기억 | 직접 피해 | 파편 적용 | 차이 | 기본 비용 | 자원 | 점유 |
|---|---|---|---|---|---|---|
| 거센 포효 | 15 | 26 | 11 | 2 | Ulti | 3 |
| 질풍난무 | 20 | 15 | -5 | 4 | Ulti | 3 |
| 달그림자 | 21 | 38 | 17 | 3 | Ulti | 2 |
| 절단 | 18 | 32 | 14 | 3 | Ulti | 3 |
| 무력화 | 16 | 28 | 12 | 3 | Ulti | 2 |
| 처형 | 20 | 36 | 16 | 4 | Ulti | 3 |
| 반월베기 | 8 | 12 | 4 | 3 | Cost | 2 |
| 휘두르기 | 13 | 22 | 9 | 5 | Cost | 2 |
| 지면강타 | 9 | 14 | 5 | 3 | Cost | 2 |
| 제2식 연무 | 6 | 3 | -3 | 3 | Cost | 2 |
| 제1식 백야 | 10 | 16 | 6 | 4 | Cost | 2 |
| 제5식 낙화 | 7 | 10 | 3 | 3 | Cost | 2 |
| 펄스 | 8 | 12 | 4 | 3 | Cost | 2 |
| 응징 | 7 | 10 | 3 | 3 | Cost | 2 |
| 꼬리 쓸기 | 4 | 4 | 0 | 2 | Cost | 1 |
| 갑주 파쇄 | 6 | 8 | 2 | 3 | Cost | 2 |
| 압도 | 6 | 8 | 2 | 3 | Cost | 2 |
| 무모한 일격 | 16 | 28 | 12 | 4 | Cost | 2 |
| 핏빛 수확 | 6 | 8 | 2 | 5 | Cost | 3 |
| 비상검 | 9 | 14 | 5 | 3 | Cost | 2 |
| 비연검 | 9 | 14 | 5 | 3 | Cost | 2 |
| 일섬 | 4 | 4 | 0 | 2 | Cost | 1 |
| 급소베기 | 7 | 10 | 3 | 3 | Cost | 2 |
| 혈맥쐐기 | 8 | 12 | 4 | 2 | Cost | 2 |
| 공단참 | 7 | 10 | 3 | 4 | Cost | 2 |
| 날카로운 섬광 | 9 | 14 | 5 | 3 | Cost | 2 |
| 영혼 흡수 | 8 | 12 | 4 | 4 | Cost | 2 |
| 암흑 섬광 | 10 | 16 | 6 | 4 | Cost | 2 |
| 죄의 무게 | 9 | 14 | 5 | 3 | Cost | 2 |
| 고통의 계시 | 10 | 16 | 6 | 4 | Cost | 2 |

## 전체 룬

| ID | 이름 | 대상 | 효과:수치×횟수 | 설명 |
|---|---|---|---|---|
| Rune_51 | 투혼 | Char_01 | E_Rune_Low_HP_Damage_Percent:30×1 | 생명력이 50% 이하일 때 주는 피해량이 {ValueRate1}% 증가한다. |
| Rune_52 | 기세 | Char_01 | E_Rune_Armor10_Smite:10×1 | 턴 종료 시 {E_Armor}가 {ValueRate1} 이상이면 {E_Smite}를 1 얻는다. |
| Rune_53 | 수호 | Char_01 | E_Rune_Turn1_Ward:1×1 | 첫 턴 시작 시 {E_Barrier}을 {ValueRate1} 얻는다. |
| Rune_54 | 충만 | Char_01 | E_Overheal_To_Armor:1×1 | 생명력이 최대일 때 회복하면, 회복할 양만큼 {E_Armor}를 얻는다. |
| Rune_55 | 격진 | Char_01 | E_Rune_Turn_Start_Lose_HP_Boost:1×1 | 턴 시작 시 생명력을 3 잃고 {E_Boost}을 {ValueRate1} 얻는다. |
| Rune_56 | 쾌검 | Char_02 | E_Rune_Single_Target_Damage_Delta:1×1 | 생존한 적이 하나뿐이면 공격 피해량이 {ValueRate1} 증가한다. |
| Rune_57 | 연무 | Char_02 | E_Rune_Multi_Hit_Damage_Delta:1×3 | 공격 횟수가 3회 이상인 기억의 피해량이 {ValueRate1} 증가한다. |
| Rune_58 | 섬광 | Char_02 | E_Rune_First_Registered_Skill_Attack_Count:1×1 | 매 턴 처음 예약한 공격의 횟수가 {ValueRate1}회 증가한다. |
| Rune_59 | 극의 | Char_02 | E_Rune_Consecutive_Attack_Final_Pierce:1×1 | 공격을 연속으로 예약하면, 마지막 공격 후 연속 예약한 공격 수만큼 {E_Pierce}를 준다. |
| Rune_60 | 절개 | Char_02 | E_Rune_Pierce_Hit_Bleed:2×1 | {E_Pierce} 적중 시 대상에게 {E_Bleed}을 {ValueRate1} 부여한다. |
| Rune_61 | 해방 | Char_03 | E_Rune_Zero_Mana_Next_First_Skill_Free:1×1 | 턴 종료 시 마나가 0이면 다음 턴 첫 예약 기억의 마나 소모량이 0이 된다. |
| Rune_62 | 광휘 | Char_03 | E_Rune_Adjacent_Ally_Buff_Delta:1×1 | 인접한 아군에게 부여하는 {E_Boost} 또는 {E_Smite}의 수치가 {ValueRate1} 증가한다. |
| Rune_63 | 위축 | Char_03 | E_Turn_Start_All_Enemy_Weaken:1×1 | 첫 턴 시작 시 모든 적에게 {E_Weaken}을 {ValueRate1} 부여한다. |
| Rune_64 | 여운 | Char_03 | E_Rune_Status_Apply_Armor:1×1 | {E_Poison}을 부여하면 실제 부여한 수치만큼 {E_Armor}를 얻는다. 침투와 유물로 추가한 수치도 포함한다. |
| Rune_65 | 침투 | Char_03 | E_Rune_Debuff_Apply_Poison:1×1 | 기억이나 유물로 적에게 {E_Poison}을 부여할 때마다 {E_Poison}을 {ValueRate1} 추가로 부여한다. 이 추가분은 침투를 다시 발동시키지 않는다. |
| Rune_66 | 헌신 | Char_04 | E_Rune_Max_Unique_Resource_All_Enemy_Vulnerable:1×1 | 카르마가 최대치에 도달하면 모든 적에게 {E_Vulnerable}을 {ValueRate1} 부여한다. |
| Rune_67 | 정화 | Char_04 | E_Rune_High_HP_Heal_Remove_First_Debuff:1×1 | 생명력 75% 이상에서 스스로 생명력을 회복하면, 실제 회복한 수치만큼 {E_Armor}를 얻는다. |
| Rune_68 | 온정 | Char_04 | E_Rune_Turn_Start_Adjacent_Ally_Heal:1×1 | 턴 시작 시 인접한 아군에게 {E_Heal}을 {ValueRate1} 부여한다. |
| Rune_69 | 수확 | Char_04 | E_Rune_Kill_Unique_Resource:1×1 | 처치한 적 하나당 카르마를 {ValueRate1} 회복한다. |
| Rune_70 | 심판 | Char_04 | E_Rune_Vulnerable_Bonus_Percent:75×1 | 취약 상태의 적을 공격할 때, {E_Vulnerable}의 피해 증가율이 {ValueRate1}%로 바뀐다. |
| Rune_01 | 불안정한 원천 | All | E_Max_HP:-3×1; E_Max_Cost:1×1 | 최대 생명력이 {ValueRate1} 감소하고 최대 마나가 {ValueRate2} 증가한다. |
| Rune_02 | 메마른 고동 | All | E_Max_HP:-5×1; E_Cost_Recovery_Delta:1×1 | 최대 생명력이 {ValueRate1} 감소하고 마나 재생량이 {ValueRate2} 증가한다. |
| Rune_03 | 굳어진 육신 | All | E_Max_Cost:-1×1; E_Max_HP:4×1 | 최대 마나가 {ValueRate1} 감소하고 최대 생명력이 {ValueRate2} 증가한다. |
| Rune_04 | 잃어버린 숨결 | All | E_Max_HP:-15×1; E_Battle_End_Heal:3×1 | 최대 생명력이 {ValueRate1} 감소한다. 전투 종료 시 생명력을 {ValueRate2} 회복한다. |
| Rune_05 | 뒤틀린 격류 | All | E_Max_Cost:-3×1; E_Cost_Recovery_Delta:2×1 | 최대 마나가 {ValueRate1} 감소하고 마나 재생량이 {ValueRate2} 증가한다. |
| Rune_06 | 넘치는 생명 | All | E_Max_HP:6×1 | 최대 생명력이 {ValueRate1} 증가한다. |
| Rune_07 | 깊어진 그릇 | All | E_Max_Cost:1×1 | 최대 마나가 {ValueRate1} 증가한다. |
| Rune_08 | 끊임없는 순환 | All | E_Cost_Recovery_Delta:1×1 | 마나 재생량이 {ValueRate1} 증가한다. |
| Rune_09 | 완전한 균형 | All | E_Max_HP:1×1; E_Max_Cost:×1; E_Cost_Recovery_Delta:×1 | 최대 생명력, 최대 마나, 마나 재생량이 각각 {ValueRate1} 증가한다. |
| Rune_10 | 가벼운 발걸음 | All | E_First_Move_Cost_Delta:-1×1 | 첫 이동의 마나 소모량이 {ValueRate1} 감소한다. |
| Rune_11 | 강렬한 파동 | All | E_Attack_Value_Delta:1×1 | 기억으로 주는 피해량이 {ValueRate1} 증가한다. |
| Rune_12 | 온전한 회복 | All | E_Heal_Value_Delta:1×1 | 기억의 생명력 회복량이 {ValueRate1} 증가한다. |
| Rune_13 | 굳건한 방벽 | All | E_Skill_Armor_Value_Delta:2×1 | 기억으로 부여하는 {E_Armor}가 {ValueRate1} 증가한다. |
| Rune_14 | 짙은 독기 | All | E_Poison_Value_Delta:1×1 | 기억으로 부여하는 {E_Poison}이 {ValueRate1} 증가한다. |
| Rune_15 | 선명한 혈흔 | All | E_Bleed_Value_Delta:1×1 | 기억으로 부여하는 {E_Bleed}이 {ValueRate1} 증가한다. |
| Rune_16 | 날렵한 움직임 | All | E_Turn_Start_Swift:1×1 | 전투 시작 시 {E_Swift}을 {ValueRate1} 얻는다. |
| Rune_17 | 거센 일격 | All | E_Turn_Start_Smite:1×1 | 전투 시작 시 {E_Smite}를 {ValueRate1} 얻는다. |
| Rune_18 | 솟구치는 힘 | All | E_Turn_Start_Boost:1×1 | 전투 시작 시 {E_Boost}을 {ValueRate1} 얻는다. |
| Rune_19 | 풍성한 결실 | All | E_Battle_Reward_Currency_Percent:5×1 | 전투에서 얻는 더스티움이 {ValueRate1}% 증가한다. |
| Rune_20 | 끈질긴 생명 | All | E_Battle_End_Heal:1×1 | 전투 종료 시 생명력을 {ValueRate1} 회복한다. |

## 전체 패시브 유물

| ID | 이름 | 희귀도 | 효과:수치×횟수 | 설명 |
|---|---|---|---|---|
| Relic_P_001 | 생명의 뿌리 | Common | E_Max_HP:5×1 | 최대 생명력이 {ValueRate1} 증가한다. |
| Relic_P_002 | 에테르 조각 | Common | E_Max_Cost:2×1 | 최대 마나가 {ValueRate1} 증가한다. |
| Relic_P_003 | 은빛 태엽 | Common | E_Cost_Recovery_Delta:1×1 | 마나 재생량이 {ValueRate1} 증가한다. |
| Relic_P_004 | 고독한 검 | Common | E_Slot1_Only_Self_Memory_Damage_Delta:2×1 | 1번 슬롯에 자신의 기억만 예약되어 있다면 그 기억의 피해량이 {ValueRate1} 증가한다. |
| Relic_P_005 | 날카로운 파편 | Unique | E_Attack_Value_Delta:-2×1; E_Attack_Count_Delta:1×1 | 기억의 피해량이 {ValueRate1} 감소하는 대신, 피해를 {CountRate2}회 더 준다. |
| Relic_P_006 | 결속의 문장 | Epic | E_All_Allies_Same_Slot_Memory_Party_Armor:4×1 | 모든 아군이 같은 슬롯에서 기억을 사용하면 모든 아군이 {E_Armor}를 {ValueRate1} 얻는다. |
| Relic_P_007 | 날개 브로치 | Epic | E_Slot1_First_Skill_Cost_Delta:-1×1 | 1번 슬롯에 예약한 첫 번째 기억의 마나 소모량이 {ValueRate1} 감소한다. |
| Relic_P_008 | 바람의 깃털 | Epic | E_First_Move_Cost_Zero:1×1 | 매 턴 첫 이동에 마나를 소모하지 않는다. |
| Relic_P_009 | 종이비행기 | Common | E_No_Move_Previous_Turn_Swift:1×1 | 한 턴 동안 이동하지 않으면 다음 턴에 {E_Swift}을 {ValueRate1} 얻는다. |
| Relic_P_010 | 사슬낫 | Epic | E_Slot3_First_Memory_Repeat:1×1 | 3번 슬롯에 예약한 첫 번째 기억을 {CountRate1}회 더 사용한다. |
| Relic_P_011 | 저울추 | Rare | E_Knockback_Enemy_Vulnerable:1×1 | 적을 {E_Knockback}시키면 해당 적에게 {E_Vulnerable}을 {ValueRate1} 부여한다. |
| Relic_P_012 | 굳은 모래시계 | Epic | E_Slot5_Skill_Cost_Delta:-1×1 | 5번 슬롯에 예약한 기억의 마나 소모량이 {ValueRate1} 감소한다. |
| Relic_P_013 | 도살자의 칼 | Common | E_Slot5_Attack_Value_Delta:2×1 | 5번 슬롯에 예약한 기억의 피해량이 {ValueRate1} 증가한다. |
| Relic_P_014 | 흑요석 반지 | Rare | E_Slot5_Attack_Pierce:1×1 | 5번 슬롯에서 사용한 기억의 피해는 {E_Pierce}로 적용된다. |
| Relic_P_015 | 부서진 나침반 | Rare | E_Free_Move_Exclusive_Memory_Slot:1×1 | 이동에 마나를 소모하지 않는 대신, 같은 슬롯에 이동과 기억을 함께 예약할 수 없다. |
| Relic_P_016 | 갈라진 사발 | Common | E_Alone_Slot_Damage_Delta:1×1 | 다른 아군의 예약이 없는 슬롯에서는 기억의 피해량이 {ValueRate1} 증가한다. |
| Relic_P_017 | 어깨 보호대 | Common | E_Turn_Start_Armor_Per_Used_Slot:2×1 | 턴 실행 시 자신이 기억을 예약한 슬롯마다 {E_Armor}를 {ValueRate1} 얻는다. |
| Relic_P_018 | 단단한 투구 | Common | E_Turn_Start_Armor_Per_Empty_Slot:2×1 | 턴 실행 시 자신이 기억을 예약하지 않은 슬롯마다 {E_Armor}를 {ValueRate1} 얻는다. |
| Relic_P_019 | 자석 팔찌 | Rare | E_Grab_Enemy_Armor:3×1 | 적을 {E_Grab}하면 {E_Armor}를 {ValueRate1} 얻는다. |
| Relic_P_020 | 순백의 왕관 | Rare | E_Low_HP_Ally_Memory_Heal_Delta:3×1; E_Ally_Heal_HP_Threshold_Percent:50×1 | 생명력이 {ValueRate2}% 이하인 아군에게 사용하는 기억의 생명력 회복량이 {ValueRate1} 증가한다. |
| Relic_P_021 | 은빛 종 | Rare | E_HP_Lost_This_Turn_Ally_Heal_Delta:2×1 | 이번 턴에 생명력이 감소한 아군을 회복시키면 생명력 회복량이 {ValueRate1} 증가한다. |
| Relic_P_022 | 썩은 심장 | Epic | E_Kill_Poisoned_All_Enemy_Poison:2×1 | {E_Poison} 상태인 적을 처치하면 모든 적에게 {E_Poison}을 {ValueRate1} 부여한다. |
| Relic_P_023 | 편자 | Common | E_All_Slots_Memory_Party_Charge:1×1 | 모든 슬롯에서 아군이 기억을 사용하면, 턴 종료 시 모든 아군이 {E_Charge}을 {ValueRate1} 얻는다. |
| Relic_P_024 | 책갈피 | Epic | E_Previous_Turn_Memory_Slot_Damage_Delta:1×1 | 지난 턴에 자신이 사용한 슬롯에 다시 예약한 기억의 피해량이 {ValueRate1} 증가한다. |
| Relic_P_025 | 맞물린 고리 | Common | E_Ally_Same_Slot_Memory_Armor:2×1 | 아군과 같은 슬롯에서 기억을 사용하면 {E_Armor}를 {ValueRate1} 얻는다. |
| Relic_P_026 | 부서진 칼날 | Epic | E_Turn_Start_Boost_If_One_Attack_Command:3×1 | 턴 실행 시 자신이 예약한 기억이 하나뿐이면 그 기억의 피해량이 {ValueRate1} 증가한다. |
| Relic_P_027 | 삼지창 | Epic | E_Turn_Start_Boost_If_Attack_Command_Count_At_Least:1×3 | 턴 실행 시 자신이 예약한 기억이 {CountRate1}개 이상이면 모든 기억의 피해량이 {ValueRate1} 증가한다. |
| Relic_P_028 | 서약의 팔찌 | Unique | E_Battle_Start_Karma_Recovery:1×1 | 전투 시작 시 카르마를 {ValueRate1} 회복한다. |
| Relic_P_029 | 선각자의 부적 | Common | E_Turn_Start_All_Enemy_Vulnerable:1×1; E_Turn_Start_All_Enemy_Weaken:×1 | 전투 시작 시 모든 적에게 {E_Vulnerable}과 {E_Weaken}을 {ValueRate1}씩 부여한다. |
| Relic_P_030 | 역병의 향로 | Common | E_Turn_Start_All_Enemy_Poison:1×1; E_Turn_Start_All_Enemy_Bleed:×1 | 전투 시작 시 모든 적에게 {E_Poison}과 {E_Bleed}을 {ValueRate1}씩 부여한다. |
| Relic_P_031 | 회중시계 | Common | E_Turn_Start_Armor:10×2 | {CountRate1}턴 시작 시 {E_Armor}를 {ValueRate1} 얻는다. |
| Relic_P_032 | 촛대 | Common | E_Turn_Start_Cost_Recovery:1×2; E_Turn_Start_Unique_Resource_Recovery:1×2 | {CountRate1}턴 시작 시 마나와 카르마를 {ValueRate1}씩 회복한다. |
| Relic_P_033 | 막대자석 | Rare | E_Turn_Start_Swift:2×3; E_Turn_Start_Boost:2×3 | {CountRate1}턴 시작 시 {E_Swift}과 {E_Boost}을 {ValueRate1}씩 얻는다. |
| Relic_P_034 | 박쥐 인형 | Rare | E_Turn_Start_Lifesteal:2×3; E_Turn_Start_Smite:2×3 | {CountRate1}턴 시작 시 {E_Lifesteal}과 {E_Smite}를 {ValueRate1}씩 얻는다. |
| Relic_P_035 | 강철 닻 | Epic | E_Forced_Move_Immune:1×1 | {E_Knockback}과 {E_Grab}을 무시한다. |
| Relic_P_036 | 심연의 비늘 | Unique | E_Crash_Damage_Immune:1×1 | 충돌 피해를 받지 않는다. |
| Relic_P_037 | 무쇠 장화 | Unique | E_Grid_Effect_Immune:1×1 | 장애물 효과를 받지 않는다. |
| Relic_P_038 | 날이 선 톱 | Epic | E_Collision_Target_Damage_Delta:2×1 | 자신과 충돌한 상대는 그 충돌로 피해를 {ValueRate1} 더 받는다. |
| Relic_P_039 | 축전지 | Rare | E_Collision_Charge:1×1 | 충돌 시 마나를 {ValueRate1} 회복한다. |
| Relic_P_040 | 녹빛 주전자 | Epic | E_Overheal_To_Armor:1×1 | 생명력이 최대일 때 회복 효과를 받으면, 회복할 양만큼 {E_Armor}를 얻는다. |
| Relic_P_041 | 단단한 얼음 | Epic | E_No_Damage_Previous_Turn_Smite:1×1 | 피해를 받지 않고 턴을 마치면 다음 턴에 {E_Smite}를 {ValueRate1} 얻는다. |
| Relic_P_042 | 신수의 뿔 | Epic | E_No_Damage_Dealt_Next_Armor:6×1 | 피해를 주지 않고 턴을 마치면 다음 턴에 {E_Armor}를 {ValueRate1} 얻는다. |
| Relic_P_043 | 피의 잔 | Rare | E_Healing_Blocked:1×1; E_Armor_Gain_Percent:50×1 | 생명력을 회복할 수 없는 대신, {E_Armor} 획득량이 {ValueRate2}% 증가한다. |
| Relic_P_044 | 낡은 허리띠 | Epic | E_Low_HP_Skill_Cost_Delta:-1×1 | 생명력이 30% 이하일 때, 기억의 마나 소모량이 {ValueRate1} 감소한다. |
| Relic_P_045 | 피 묻은 발톱 | Rare | E_Low_HP_Attack_Value_Delta:1×1 | 생명력이 30% 이하일 때, 주는 피해량이 {ValueRate1} 증가한다. |
| Relic_P_046 | 두꺼운 가죽 | Epic | E_Low_HP_Damage_Reduction_Percent:50×1 | 생명력이 30% 이하일 때, 공격으로 받는 피해량이 {ValueRate1}% 감소한다. 중독·출혈 등 지속 피해에는 적용되지 않는다. |
| Relic_P_047 | 잘 익은 배 | Rare | E_High_HP_Cost_Recovery_Delta:1×1 | 생명력이 90% 이상일 때, 마나 재생량이 {ValueRate1} 증가한다. |
| Relic_P_048 | 활력의 지팡이 | Epic | E_High_HP_First_Memory_Per_Turn_Cost_Delta:-1×1 | 생명력이 90% 이상일 때, 매 턴 처음 사용하는 기억의 마나 소모량이 {ValueRate1} 감소한다. |
| Relic_P_049 | 흉터 난 뿔 | Rare | E_HP_Lost_Next_Armor:5×1 | 이번 턴에 생명력을 잃었다면 다음 턴에 {E_Armor}를 {ValueRate1} 얻는다. |
| Relic_P_050 | 핏빛 양초 | Epic | E_Memory_HP_Cost_All_Enemy_Damage:3×1 | 기억을 사용해 생명력을 소모하면 모든 적에게 {ValueRate1}의 피해를 준다. |
| Relic_P_051 | 독주사기 | Rare | E_Poison_Apply_Value_Delta:1×1 | {E_Poison}을 부여할 때, {E_Poison}을 {ValueRate1} 추가로 부여한다. |
| Relic_P_052 | 톱니 단검 | Rare | E_Knockback_Bleeding_Enemy_Bleed:1×1 | {E_Bleed} 상태인 적을 {E_Knockback}시키면 {E_Bleed}을 {ValueRate1} 부여한다. |
| Relic_P_053 | 금이 간 완갑 | Rare | E_Damage_Vulnerable_Armor:2×1 | {E_Vulnerable} 상태인 적에게 피해를 주면 {E_Armor}를 {ValueRate1} 얻는다. |
| Relic_P_054 | 무거운 방패 | Rare | E_Damage_Weakened_Armor:2×1 | {E_Weaken} 상태인 적에게 피해를 주면 {E_Armor}를 {ValueRate1} 얻는다. |
| Relic_P_055 | 감염된 바늘 | Rare | E_Damage_Non_Poisoned_Apply_Poison:3×1 | 중독되지 않은 적에게 피해를 주면 {E_Poison}을 {ValueRate1} 부여한다. |
| Relic_P_056 | 피에 굶주린 송곳니 | Rare | E_Kill_Bleeding_Heal:3×1 | {E_Bleed} 상태인 적을 처치하면 생명력을 {ValueRate1} 회복한다. |
| Relic_P_057 | 균열의 송곳 | Epic | E_First_Memory_Vulnerable_Multiplier:2×1 | 기억을 통해 처음으로 부여하는 {E_Vulnerable}을 {ValueRate1}배로 부여한다. |
| Relic_P_058 | 까마귀의 깃 | Epic | E_Heal_Other_Ally_Mana_Recovery:1×1 | 다른 아군의 생명력을 회복시키면 마나를 {ValueRate1} 회복한다. |
| Relic_P_059 | 빛나는 수정구 | Rare | E_UniqueResource_Overflow_To_Cost:1×1 | 카르마가 최대일 때, 카르마를 회복할 때마다 마나를 {ValueRate1} 회복한다. |
| Relic_P_060 | 비단 초커 | Unique | E_UniqueResource_Max_Skill_Cost_Delta:-1×1 | 카르마가 최대일 때, 기억의 마나 소모량이 {ValueRate1} 감소한다. |
| Relic_P_061 | 저주받은 방패 | Rare | E_Weakened_Enemy_Damage_Reduction:1×1 | {E_Weaken} 상태인 적에게 받는 피해량이 {ValueRate1} 감소한다. |
| Relic_P_062 | 마력 수정 | Unique | E_Unique_Skill_Count_Delta:1×1 | 카르마를 소모하는 기억을 {CountRate1}회 더 사용한다. |
| Relic_P_063 | 부싯돌 | Unique | E_Once_Battle_End_Turn_Zero_Cost_Charge:3×1 | 마나가 0인 채로 턴을 마치면, 마나를 {ValueRate1} 추가로 회복한다. |
| Relic_P_064 | 수호의 족쇄 | Epic | E_End_Turn_Remaining_Mana_Armor:1×1 | 턴 종료 시 보유 마나와 같은 양의 {E_Armor}를 얻는다. |
| Relic_P_065 | 불발탄 | Epic | E_Once_Battle_Attack_Miss_Charge:1×1 | 기억이 적중하지 않으면 마나를 {ValueRate1} 회복한다. |
| Relic_P_066 | 처형인의 안경 | Unique | E_Once_Battle_Full_HP_Target_Damage_Percent:2×1 | 생명력이 최대인 적에게 주는 피해량이 {ValueRate1}배가 된다. |
| Relic_P_067 | 블록집 | Common | E_Rest_Heal_Flat:15×1 | 휴식 시 생명력을 {ValueRate1} 추가로 회복한다. |
| Relic_P_068 | 상인의 금인장 | Common | E_Shop_Price_Discount_Percent:30×1 | 상점 물품 가격이 {ValueRate1}% 감소한다. |
| Relic_P_069 | 구슬 주머니 | Common | E_Battle_Reward_Currency_Percent:25×1 | 전투 보상으로 얻는 더스티움이 {ValueRate1}% 증가한다. |
| Relic_P_070 | 야전 붕대 | Common | E_Battle_End_Heal:2×1 | 전투 종료 시 생명력을 {ValueRate1} 회복한다. |
| Relic_P_071 | 쇠사슬 조끼 | Common | E_All_Damage_Flat_Reduction:1×1 | 받는 모든 피해가 {ValueRate1} 감소한다. |
| Relic_P_072 | 광전사의 가면 | Rare | E_Smite_Consumed_Armor:3×1 | {E_Smite}를 소모하면 {E_Armor}를 {ValueRate1} 얻는다. |
| Relic_P_073 | 수비대 깃발 | Unique | E_First_Memory_Armor_Multiplier:2×1 | 매 턴 기억을 사용해 처음 얻는 {E_Armor}가 {ValueRate1}배가 된다. |
| Relic_P_074 | 뾰족한 갈고리 | Unique | E_Memory_Minimum_Damage:4×1 | 기억의 피해량이 {ValueRate1} 미만이면, 피해량을 {ValueRate1}로 변경한다. |
| Relic_P_075 | 보석함 | Epic | E_Equip_Fill_Empty_Relic_Slots:1×1 | 장착 후 비어 있는 유물 칸을 무작위 유물로 채운다. |
| Relic_P_076 | 흑철 염주 | Rare | E_Karma_Cost_Armor_Multiplier:2×1 | 카르마를 소모할 때, 소모량의 {ValueRate1}배만큼 {E_Armor}를 얻는다. |
| Relic_P_077 | 물결무늬 깃펜 | Rare | E_End_Turn_Has_Boost_Mana_Recovery:1×1 | 턴 종료 시, {E_Boost}을 보유하고 있다면 마나를 {ValueRate1} 회복한다. |
| Relic_P_078 | 초승달 브로치 | Epic | E_First_Ally_Boost_Per_Turn_Value_Delta:2×1 | 매 턴 처음으로 다른 아군에게 {E_Boost}을 부여할 때, {E_Boost}을 {ValueRate1} 추가로 부여한다. |
| Relic_P_079 | 보름달 팬던트 | Epic | E_First_Ally_Boost_Threshold_Per_Turn_Charge:1×2 | 매 턴 처음으로 다른 아군에게 {E_Boost}을 {CountRate1} 이상 부여하면, {E_Charge}을 {ValueRate1} 추가로 부여한다. |
| Relic_P_080 | 망자의 관 | Unique | E_Kill_Enemy_Mana_Recovery:3×1 | 적을 처치하면 마나를 {ValueRate1} 회복한다. |

## 전체 활성 유물

| ID | 이름 | 효과 | 수치 | 설명 |
|---|---|---|---|---|
| Compound_01 | 맑은 물병 | E_Cure | 10 | 모든 아군의 생명력을 {ValueRate1} 회복한다. |
| Compound_02 | 단단한 가루 | E_Armor | 15 | 모든 아군에게 {E_Armor} {ValueRate1}를 부여한다. |
| Compound_03 | 마력 플라스크 | E_Mana | 5 | 모든 아군의 마나를 {ValueRate1} 회복한다. |
| Compound_04 | 응축 에테르 | E_Karma | 2 | 모든 아군의 카르마를 {ValueRate1} 회복한다. |
| Compound_05 | 푸른 결정 | E_Boost | 2 | 모든 아군에게 {E_Boost} {ValueRate1}를 부여한다. |
| Compound_06 | 폭발성 분말 | E_Smite | 2 | 모든 아군에게 {E_Smite} {ValueRate1}를 부여한다. |
| Compound_07 | 신경 자극제 | E_Blindside | 2 | 모든 아군에게 {E_Blindside} {ValueRate1}를 부여한다. |
| Compound_08 | 탄성 캡슐 | E_Elasticity | 3 | 모든 아군에게 {E_Elasticity} {ValueRate1}을 부여한다. |
| Compound_09 | 붉은 혈청 | E_Lifesteal | 3 | 모든 아군에게 {E_Lifesteal} {ValueRate1}을 부여한다. |
| Compound_10 | 가시 포자 | E_Ward | 3 | 모든 아군에게 {E_Ward} {ValueRate1}을 부여한다. |
| Compound_11 | 검붉은 알약 | E_Grit | 2 | 모든 아군에게 {E_Grit} {ValueRate1}를 부여한다. |
| Compound_12 | 각성제 | E_Swift | 2 | 모든 아군에게 {E_Swift} {ValueRate1}를 부여한다. |
| Compound_13 | 아드레날린 | E_Strength | 1 | 모든 아군에게 {E_Strength} {ValueRate1}을 부여한다. |
| Compound_14 | 경화제 앰플 | E_Hardening | 1 | 모든 아군에게 {E_Hardening} {ValueRate1}을 부여한다. |
| Compound_15 | 중화제 | E_RemoveFirstDebuff | 1 | 모든 아군이 보유한 첫 번째 디버프 {ValueRate1}종을 제거한다. |
| Compound_16 | 백색 정수 | E_Invulnerable | 1 | 모든 아군에게 {E_Invulnerable} {ValueRate1}을 부여한다. |
| Compound_17 | 보호막 젤 | E_ReduceErosion | 30 | 침식도를 {ValueRate1} 감소시킨다. |
| Compound_18 | 생명의 씨앗 | E_Revive | 30 | 전투불능 상태인 모든 아군을 최대 생명력의 {ValueRate1}%로 부활시킨다. |

## 전체 몬스터/페이즈

| ID | 페이즈 | 이름 | 등급 | HP | 방어도 | 기억 | 특성 |
|---|---|---|---|---|---|---|---|
| Mon_01 | 0 | 머크 | Common | 46 | 0 | S_Monster_01;S_Monster_02 | E_Split |
| Mon_02 | 0 | 블롭 | Common | 20 | 0 | S_Monster_03;S_Monster_04 | E_Trail |
| Mon_03 | 0 | 랜서 | Common | 38 | 0 | S_Monster_05;S_Monster_06;S_Monster_07 |  |
| Mon_04 | 0 | 블라이트 | Common | 38 | 0 | S_Monster_08;S_Monster_09;S_Monster_10 |  |
| Mon_05 | 0 | 베스파 | Common | 50 | 0 | S_Monster_11;S_Monster_12 | E_DoubleMove |
| Mon_06 | 0 | 신더 | Common | 32 | 20 | S_Monster_13;S_Monster_14 | E_Explode |
| Mon_07 | 0 | 드라우그 | Common | 66 | 0 | S_Monster_15;S_Monster_16;S_Monster_17 | E_Counter |
| Mon_08 | 0 | 바로우 | Common | 58 | 0 | S_Monster_18;S_Monster_19;S_Monster_20 | E_Resistance |
| Mon_09 | 0 | 루크 | Elite | 90 | 0 | S_Monster_21;S_Monster_22;S_Monster_23;S_Monster_24 | E_Fortress |
| Mon_10 | 0 | 녹턴 | Elite | 96 | 0 | S_Monster_25;S_Monster_26;S_Monster_27;S_Monster_28;S_Monster_29 | E_Ambush |
| Mon_11 | 0 | 모르트 | Elite | 78 | 0 | S_Monster_30;S_Monster_31;S_Monster_32;S_Monster_33 | E_Necromancy |
| Mon_12_1 | 1 | 아라벨라 | Boss | 112 | 0 | S_Monster_34;S_Monster_35;S_Monster_36;S_Monster_37;S_Monster_38 | E_WebCreation |
| Mon_12_2 | 2 | 각성 아라벨라 | Boss | 86 | 0 | S_Monster_39;S_Monster_35;S_Monster_36;S_Monster_40;S_Monster_41 | E_Raid;E_Entanglement;E_WebCreation |
| Mon_13_1 | 1 | 라이칸 | Boss | 108 | 0 | S_Monster_42;S_Monster_43;S_Monster_44;S_Monster_45 | E_Wild;E_Trace |
| Mon_13_2 | 2 | 야수 라이칸 | Boss | 75 | 0 | S_Monster_46;S_Monster_43;S_Monster_47;S_Monster_48 | E_Wild;E_Frenzy |

## 전체 몬스터 기억

| ID | 이름 | 점유 | 범위 | 효과:수치×횟수 |
|---|---|---|---|---|
| S_Monster_01 | 이동 | 1 | Range_18 | E_Move:0×1 |
| S_Monster_02 | 점액투척 | 1 | Range_m_01 | E_Strike:7×1 |
| S_Monster_03 | 이동 | 1 | Range_17 | E_Move:0×1 |
| S_Monster_04 | 덮치기 | 1 | Range_01 | E_Strike:5×1 |
| S_Monster_05 | 이동 | 1 | Range_19 | E_Move:0×1 |
| S_Monster_06 | 화염폭발 | 1 | Range_20 | E_Strike:10×1 |
| S_Monster_07 | 원한의 불꽃 | 1 | Range_All | E_Grudge:1×1 |
| S_Monster_08 | 이동 | 1 | Range_19 | E_Move:0×1 |
| S_Monster_09 | 침식폭발 | 1 | Range_20 | E_Strike:10×1 |
| S_Monster_10 | 침식확산 | 1 | Range_All | E_Corrosion:1×1 |
| S_Monster_11 | 이동 | 1 | Range_19 | E_Move:0×1 |
| S_Monster_12 | 들이받기 | 1 | Range_06 | E_Strike:12×1; E_Knockback:1×1 |
| S_Monster_13 | 이동 | 1 | Range_18 | E_Move:0×1 |
| S_Monster_14 | 대폭발 | 2 | Range_21 | E_Strike:18×1 |
| S_Monster_15 | 이동 | 1 | Range_18 | E_Move:0×1 |
| S_Monster_16 | 횡베기 | 1 | Range_10 | E_Strike:9×1 |
| S_Monster_17 | 내려찍기 | 1 | Range_02 | E_Strike:4×1 |
| S_Monster_18 | 이동 | 1 | Range_19 | E_Move:0×1 |
| S_Monster_19 | 직사 | 1 | Range_06 | E_Strike:8×1 |
| S_Monster_20 | 곡사 | 1 | Range_m_02 | E_Strike:5×2 |
| S_Monster_21 | 이동 | 1 | Range_18 | E_Move:0×1 |
| S_Monster_22 | 방패돌진 | 1 | Range_06 | E_Strike:14×1; E_Knockback:6×1 |
| S_Monster_23 | 방패강타 | 1 | Range_16 | E_Strike:10×1; E_Knockback:1×1 |
| S_Monster_24 | 대지진 | 1 | Range_All | E_Strike:4×1 |
| S_Monster_25 | 이동 | 1 | Range_18 | E_Move:0×1 |
| S_Monster_26 | 그림자걸음 | 1 | Range_All | E_Move:0×1 |
| S_Monster_27 | 심연 찌르기 | 1 | Range_03 | E_Pierce:7×1 |
| S_Monster_28 | 어둠 가르기 | 1 | Range_15 | E_Strike:10×1 |
| S_Monster_29 | 그림자 소용돌이 | 1 | Range_13 | E_Strike:2×1; E_Grab:1×1 |
| S_Monster_30 | 이동 | 1 | Range_19 | E_Move:0×1 |
| S_Monster_31 | 망령쇄도 | 1 | Range_06 | E_Pierce:9×1 |
| S_Monster_32 | 혼령폭발 | 1 | Range_m_02 | E_Strike:12×1 |
| S_Monster_33 | 피의저주 | 1 | Range_m_01 | E_Bleed:3×1 |
| S_Monster_34 | 이동 | 1 | Range_19 | E_Move:0×1 |
| S_Monster_35 | 사냥 표식 | 1 | Range_m_01 | E_Strike:6×1 |
| S_Monster_36 | 사방 찢기 | 1 | Range_18 | E_Strike:10×1 |
| S_Monster_37 | 거미줄 갑주 | 1 | Range_Self | E_Barrier:1×1 |
| S_Monster_38 | 고치 심기 | 2 | Range_m_01 | E_Spawn_Spider_Egg:1×1 |
| S_Monster_39 | 이동 | 1 | Range_18 | E_Move:0×1 |
| S_Monster_40 | 사냥 강습 | 1 | Range_18 | E_Strike:15×1; E_Knockback:1×1 |
| S_Monster_41 | 맹독 세례 | 1 | Range_13 | E_Strike:3×1; E_Poison:3×1 |
| S_Monster_42 | 이동 | 1 | Range_18 | E_Move:0×1 |
| S_Monster_43 | 핏빛 송곳니 | 2 | Range_11 | E_Strike:4×1; E_Bleed:2×1 |
| S_Monster_44 | 파고드는 발톱 | 1 | Range_16 | E_Move:1×1; E_Strike:10×1; E_Bleed:1×1 |
| S_Monster_45 | 갈퀴의 잔영 | 1 | Range_14 | E_Strike:6×2; :×1 |
| S_Monster_46 | 이동 | 1 | Range_19 | E_Move:0×1 |
| S_Monster_47 | 맹진 | 1 | Range_06 | E_Strike:12×1 |
| S_Monster_48 | 전율의 포효 | 1 | Range_21 | E_Weaken:2×1 |

## 침식 조건

| ID | 이름 | 효과 | 수치 | 설명 |
|---|---|---|---|---|
| Erosion_01_01 | 강인한 변이체 | MonsterMaxHPPercent | 10 | 변이체의 최대 생명력이 10% 증가한다. |
| Erosion_01_02 | 흉포한 변이체 | MonsterDamagePercent | 25 | 변이체가 주는 피해가 25% 증가한다. |
| Erosion_01_03 | 쇠약한 육체 | PartyMaxHPPercent | -5 | 모든 캐릭터의 최대 생명력이 5% 감소한다. |
| Erosion_01_04 | 불길한 징후 | PeriodicRandomDebuffTurns | 5 | 5턴마다 파티에 무작위 디버프 1개를 부여한다. |
| Erosion_01_05 | 메마른 보급 | ShopPricePercent | 15 | 상점 가격이 15% 증가한다. |
| Erosion_01_06 | 뒤틀린 운명 |  |  | 난이도 없음 |
| Erosion_01_07 | 휴식방 제거 | RemoveRestRoom | 1 | 보스방 진입 전 휴식방이 제거된다. |
| Erosion_01_08 | 시야 제한 | MapVisionLimit | 1 | 지도에서 다음 방의 종류를 확인할 수 없다. |
| Erosion_02_01 | 강인한 변이체 | MonsterMaxHPPercent | 20 | 변이체의 최대 생명력이 20% 증가한다. |
| Erosion_02_02 | 흉포한 변이체 | MonsterDamagePercent | 50 | 변이체가 주는 피해가 50% 증가한다. |
| Erosion_02_03 | 쇠약한 육체 | PartyMaxHPPercent | -10 | 모든 캐릭터의 최대 생명력이 10% 감소한다. |
| Erosion_02_04 | 불길한 징후 |  |  | 난이도 없음 |
| Erosion_02_05 | 메마른 보급 | ShopPricePercent | 30 | 상점 가격이 30% 증가한다. |
| Erosion_02_06 | 뒤틀린 운명 | DiceDifficultyAdd | 1 | 주사위 판정 난이도가 1 증가한다. |
| Erosion_02_07 | 레어도 감소 | RarityChanceReduction | 1 | 높은 레어도의 등장 확률이 감소한다. |
| Erosion_02_08 | 연성제 제한 | CompoundUseLimit | 1 | 연성제를 사용할 수 없다. |
| Erosion_03_01 | 강인한 변이체 | MonsterMaxHPPercent | 30 | 변이체의 최대 생명력이 30% 증가한다. |
| Erosion_03_02 | 흉포한 변이체 |  |  | 난이도 없음 |
| Erosion_03_03 | 쇠약한 육체 | PartyMaxHPPercent | -15 | 모든 캐릭터의 최대 생명력이 15% 감소한다. |
| Erosion_03_04 | 불길한 징후 | PeriodicRandomDebuffTurns | 3 | 3턴마다 파티에 무작위 디버프 1개를 부여한다. |
| Erosion_03_05 | 메마른 보급 |  |  | 난이도 없음 |
| Erosion_03_06 | 뒤틀린 운명 | DiceDifficultyAdd | 2 | 주사위 판정 난이도가 2 증가한다. |
| Erosion_03_07 | 유물 슬롯 잠금 | LockLastRelicSlot | 1 | 캐릭터의 마지막 유물 슬롯이 잠긴다. |
| Erosion_03_08 | 무거운 발걸음 | MoveFinalManaCostAdd | 1 | 이동 시 최종 마나 소모량이 1 증가한다. |

## 참조 검사

목록에 기재된 효과 ID의 Effect 데이터 참조 누락 없음.

수치 조정 없음. JSON에는 고정 직접 피해 성분×전체 몬스터 페이즈의 첫 사용 HP 대비 피해 참고값을 담았다. 지속 피해·특성·페이즈·반격을 생략한 값이므로 실제 처치 턴으로 해석하지 않는다.
