# 몬스터 스킬 연출 이전

- 등록된 대상 15개, 고유 프리팹 12개, 대상/스킬 연결 51개.
- 기존 monsterActionPresentations 씬/프리팹 프로퍼티 Override 없음.
- 기존 슬롯 데이터는 호환과 비교를 위해 보존.
- Mon_13 계열도 현재 MonsterPrefabDatabase의 Arabella 연결을 그대로 사용하며 임의로 교체하지 않음.

| 대상 | 스킬 | 기존 경로 |
|---|---|---|
| Mon_01 | S_Monster_01 | move |
| Mon_01 | S_Monster_02 | slot 1 |
| Mon_02 | S_Monster_03 | move |
| Mon_02 | S_Monster_04 | slot 1 |
| Mon_03 | S_Monster_05 | move |
| Mon_03 | S_Monster_06 | slot 1 |
| Mon_03 | S_Monster_07 | slot 2 |
| Mon_04 | S_Monster_08 | move |
| Mon_04 | S_Monster_09 | slot 1 |
| Mon_04 | S_Monster_10 | slot 2 |
| Mon_05 | S_Monster_11 | move |
| Mon_05 | S_Monster_12 | slot 1 |
| Mon_06 | S_Monster_13 | move |
| Mon_06 | S_Monster_14 | slot 1 |
| Mon_07 | S_Monster_15 | move |
| Mon_07 | S_Monster_16 | slot 1 |
| Mon_07 | S_Monster_17 | slot 2 |
| Mon_08 | S_Monster_18 | move |
| Mon_08 | S_Monster_19 | slot 1 |
| Mon_08 | S_Monster_20 | slot 2 |
| Mon_09 | S_Monster_21 | move |
| Mon_09 | S_Monster_22 | slot 1 |
| Mon_09 | S_Monster_23 | slot 2 |
| Mon_09 | S_Monster_24 | slot 3 |
| Mon_10 | S_Monster_25 | move |
| Mon_10 | S_Monster_26 | move |
| Mon_10 | S_Monster_27 | slot 1 |
| Mon_10 | S_Monster_28 | slot 2 |
| Mon_10 | S_Monster_29 | slot 3 |
| Mon_11 | S_Monster_30 | move |
| Mon_11 | S_Monster_31 | slot 1 |
| Mon_11 | S_Monster_32 | slot 2 |
| Mon_11 | S_Monster_33 | slot 3 |
| Mon_12_1 | S_Monster_34 | ID |
| Mon_12_1 | S_Monster_35 | ID |
| Mon_12_1 | S_Monster_36 | ID |
| Mon_12_1 | S_Monster_37 | ID |
| Mon_12_1 | S_Monster_38 | fallback |
| Mon_12_2 | S_Monster_39 | ID |
| Mon_12_2 | S_Monster_35 | ID |
| Mon_12_2 | S_Monster_36 | ID |
| Mon_12_2 | S_Monster_40 | ID |
| Mon_12_2 | S_Monster_41 | fallback |
| Mon_13_1 | S_Monster_42 | move |
| Mon_13_1 | S_Monster_43 | fallback |
| Mon_13_1 | S_Monster_44 | fallback |
| Mon_13_1 | S_Monster_45 | fallback |
| Mon_13_2 | S_Monster_46 | move |
| Mon_13_2 | S_Monster_43 | fallback |
| Mon_13_2 | S_Monster_47 | fallback |
| Mon_13_2 | S_Monster_48 | fallback |

## 기존 대체 경로
- Mon_12_1/S_Monster_38: 기존 fallback 유지
- Mon_12_2/S_Monster_41: 기존 fallback 유지
- Mon_13_1/S_Monster_43: 기존 fallback 유지
- Mon_13_1/S_Monster_44: 기존 fallback 유지
- Mon_13_1/S_Monster_45: 기존 fallback 유지
- Mon_13_2/S_Monster_43: 기존 fallback 유지
- Mon_13_2/S_Monster_47: 기존 fallback 유지
- Mon_13_2/S_Monster_48: 기존 fallback 유지
