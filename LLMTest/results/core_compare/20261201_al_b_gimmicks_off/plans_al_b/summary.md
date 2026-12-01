# Core 판 계획 AI 대 시뮬레이터 계획 AI (plan4:g1:l1:i0.25:v1:b1)

- 턴 계획 163개(Core 계획 시간 합 823초, 평균 5.0초)
- 계획 전체가 같음(행동·순서까지): 65 (39.9%)
- 유닛마다 한 일이 같음(순서 무시): 66 (40.5%)
- 첫 행동이 같음: 133 (81.6%)
- 공격(누가 어디를)이 같음: 148 (90.8%)
- 행동한 유닛 순서가 같음: 139 (85.3%)
- 시작 판의 빠른 V와 항이 모두 같음: 156 (95.7%)
- 다시 매김이 빠른 V 1등을 뒤집은 계획: Core 51, 시뮬레이터 52

## 계획이 다른 98개를 시뮬레이터 식으로 값 매기면

Core의 계획을 (Core의 경로 그대로) 시뮬레이터 엔진으로 돌린 끝 판을, 시뮬레이터 계획 AI가 계획을 고를 때 쓰는 값(한 턴 더 본 깊은 값 − 행동 규칙 벌점)으로 매겨 시뮬레이터가 고른 계획의 값과 견준다.

| 분류 | 수 | 다른 계획 중 |
|---|---:|---:|
| 끝 판이 같음(행동 순서나 경로만 다름) | 1 | 1.0% |
| 깊은 값이 같음(값이 같은 다른 자리) | 34 | 34.7% |
| 시뮬레이터 식으로도 Core 계획이 더 좋음(시뮬레이터 탐색이 못 찾은 계획) | 21 | 21.4% |
| 시뮬레이터 식으로 Core 계획이 조금 낮음(35점 미만 = 공격력 7 유닛의 체력 5 미만) | 16 | 16.3% |
| 시뮬레이터 식으로 Core 계획이 뚜렷이 낮음(35점 이상) | 24 | 24.5% |
| 시뮬레이터 엔진이 Core 계획의 행동을 거절 | 2 | 2.0% |

값 차이(Core 계획 − 시뮬레이터 계획, 시뮬레이터 식): 가운데 값 0.0, 가장 낮음 -999997449.5(P30/Advance/r2#1), 가장 높음 1000000100.0(P20/Fight/r2#1)

## 시작 판 값에서 다른 항

| 항 | 다른 계획 수 | 가장 큰 차이(자리, Core, 시뮬레이터) |
|---|---:|---|
| assets | 0 |  |
| opponentAssets | 0 |  |
| risk | 7 | P31/Advance/r1#1: 335.00 / 140.00 |
| opportunity | 1 | P31/Fight/r3#1: 562.00 / 389.00 |
| stepPenalty | 0 |  |
| goal | 1 | P31/Fight/r3#1: -63.00 / -72.00 |
| total | 7 | P31/Fight/r3#1: 1374.50 / 1244.00 |

## 예상 피해(위험·기회 항의 재료)

계획 163개의 시작 판에서 공격자마다·대상마다 닿는 비율과 예상 피해를 견줬다. 다른 건이 하나라도 있는 판 16개.

| 공격자 | 대상 | 다른 것 | 건수 | 예(자리: Core / 시뮬레이터, 대상 상태) |
|---|---|---|---:|---|
| Unit_ShotGun | Unit_UndeadHeavy | damage | 7 | P22/Fight/r2#1: 5 / 6, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_ShotGun | Unit_Demon | damage | 6 | P21/Fight/r4#1: 6 / 7, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Akimbo | Unit_UndeadHeavy | damage | 6 | P22/Fight/r2#1: 8 / 10, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Ballista | Unit_UndeadHeavy | damage | 6 | P22/Fight/r2#1: 8 / 10, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Akimbo | Unit_Demon | damage | 5 | P21/Fight/r4#1: 9 / 11, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Ballista | Unit_Demon | damage | 3 | P21/Fight/r4#1: 14 / 18, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Cowboy | Unit_UndeadHeavy | damage | 2 | P26/Fight/r1#1: 7 / 9, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Cowboy | Unit_UndeadCannon | reach | 2 | P31/Advance/r1#1: 100 / None, ({}, 0) |
| Unit_Cowboy | Unit_Demon | damage | 1 | P24/Fight/r1#1: 12 / 15, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_ShotGun | Unit_Demon_SoloAction | damage | 1 | P24/Fight/r2#1: 6 / 7, ({'mark': 1, 'mark_pct': 30}, 7) |
| Unit_Ballista | Unit_Demon_SoloAction | damage | 1 | P24/Fight/r2#1: 14 / 18, ({'mark': 1, 'mark_pct': 30}, 7) |
| Unit_ShotGun | Unit_UndeadCannon | damage | 1 | P24/Fight/r4#1: 5 / 6, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Akimbo | Unit_Gravekeeper | damage | 1 | P29/Fight/r3#1: 9 / 11, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_ShotGun | Unit_Gravekeeper | damage | 1 | P29/Fight/r3#1: 10 / 13, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Akimbo | Unit_UndeadCannon | reach | 1 | P31/Fight/r3#1: 100 / None, ({}, 0) |
| Unit_UndeadHeavy | Unit_Akimbo | reach | 1 | P31/Fight/r3#1: 100 / None, ({}, 0) |
| Unit_UndeadHeavy | Unit_Cowboy | reach | 1 | P31/Fight/r3#1: 100 / None, ({'moved': 1}, 0) |

### 평가 차이가 계획 차이로 이어지나

시작 판의 예상 피해가 어떻게 다른가로 판을 나눠, 시작 값(빠른 V)이 같은 판 수와 계획 전체가 같은 판 수를 센다.

| 시작 판의 예상 피해 | 판 | 시작 값 같음 | 계획 전체 같음 |
|---|---:|---:|---:|
| 모두 같음 | 147 | 147 | 61 |
| 예상 피해만 다름(표식 증폭) | 13 | 9 | 4 |
| 닿는 비율만 다름(도달 표) | 2 | 0 | 0 |
| 둘 다 다름 | 1 | 0 | 0 |

## 판별

| 판 | 계획 | 전체 같음 | 유닛마다 같음 | 첫 행동 같음 | 시작 값 같음 |
|---|---:|---:|---:|---:|---:|
| P20 | 10 | 8 | 8 | 8 | 10 |
| P21 | 14 | 8 | 8 | 12 | 14 |
| P22 | 14 | 5 | 5 | 11 | 13 |
| P23 | 8 | 5 | 5 | 6 | 7 |
| P24 | 13 | 3 | 3 | 12 | 12 |
| P25 | 13 | 10 | 10 | 13 | 13 |
| P26 | 7 | 6 | 6 | 7 | 6 |
| P27 | 8 | 1 | 1 | 6 | 8 |
| P28 | 10 | 5 | 5 | 10 | 10 |
| P29 | 11 | 5 | 5 | 9 | 11 |
| P30 | 9 | 1 | 1 | 5 | 9 |
| P31 | 12 | 2 | 3 | 10 | 9 |
| P32 | 10 | 1 | 1 | 8 | 10 |
| P33 | 12 | 3 | 3 | 8 | 12 |
| P34 | 12 | 2 | 2 | 8 | 12 |
