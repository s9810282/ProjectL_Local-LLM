# Core 판 계획 AI 대 시뮬레이터 계획 AI (plan4:g1:l1:i0.25:v1:b1 · 본부 가치를 Core 정의로 맞춤)

- 턴 계획 165개(Core 계획 시간 합 831초, 평균 5.0초)
- 계획 전체가 같음(행동·순서까지): 57 (34.5%)
- 유닛마다 한 일이 같음(순서 무시): 61 (37.0%)
- 첫 행동이 같음: 130 (78.8%)
- 공격(누가 어디를)이 같음: 148 (89.7%)
- 행동한 유닛 순서가 같음: 133 (80.6%)
- 시작 판의 빠른 V와 항이 모두 같음: 146 (88.5%)
- 다시 매김이 빠른 V 1등을 뒤집은 계획: Core 54, 시뮬레이터 52
- (참고) 시뮬레이터 계획을 예측 씨앗만 바꿔 다시 세웠을 때: 전체 같음 97.6%, 유닛마다 같음 97.6%, 첫 행동 같음 100.0%

## 계획이 다른 108개를 시뮬레이터 식으로 값 매기면

Core의 계획을 (Core의 경로 그대로) 시뮬레이터 엔진으로 돌린 끝 판을, 시뮬레이터 계획 AI가 계획을 고를 때 쓰는 값(한 턴 더 본 깊은 값 − 행동 규칙 벌점)으로 매겨 시뮬레이터가 고른 계획의 값과 견준다.

| 분류 | 수 | 다른 계획 중 |
|---|---:|---:|
| 끝 판이 같음(행동 순서나 경로만 다름) | 4 | 3.7% |
| 깊은 값이 같음(값이 같은 다른 자리) | 32 | 29.6% |
| 시뮬레이터 식으로도 Core 계획이 더 좋음(시뮬레이터 탐색이 못 찾은 계획) | 23 | 21.3% |
| 시뮬레이터 식으로 Core 계획이 조금 낮음(35점 미만 = 공격력 7 유닛의 체력 5 미만) | 15 | 13.9% |
| 시뮬레이터 식으로 Core 계획이 뚜렷이 낮음(35점 이상) | 32 | 29.6% |
| 시뮬레이터 엔진이 Core 계획의 행동을 거절 | 2 | 1.9% |

값 차이(Core 계획 − 시뮬레이터 계획, 시뮬레이터 식): 가운데 값 0.0, 가장 낮음 -999997449.5(P30/Advance/r2#1), 가장 높음 999999925.0(P20/Fight/r2#1)

## 시작 판 값에서 다른 항

| 항 | 다른 계획 수 | 가장 큰 차이(자리, Core, 시뮬레이터) |
|---|---:|---|
| assets | 0 |  |
| opponentAssets | 0 |  |
| risk | 17 | P22/Fight/r5#1: 704.93 / 0.00 |
| opportunity | 3 | P31/Fight/r3#1: 562.00 / 389.00 |
| stepPenalty | 0 |  |
| goal | 2 | P24/Fight/r3#1: 0.00 / -45.00 |
| total | 19 | P22/Fight/r5#1: 1649.03 / 2001.50 |

## 예상 피해(위험·기회 항의 재료)

계획 165개의 시작 판에서 공격자마다·대상마다 닿는 비율과 예상 피해를 견줬다. 다른 건이 하나라도 있는 판 40개.

| 공격자 | 대상 | 다른 것 | 건수 | 예(자리: Core / 시뮬레이터, 대상 상태) |
|---|---|---|---:|---|
| Unit_ShotGun | Unit_UndeadHeavy | damage | 8 | P22/Fight/r2#1: 5 / 6, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Akimbo | Unit_UndeadHeavy | damage | 7 | P22/Fight/r2#1: 8 / 10, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Ballista | Unit_UndeadHeavy | damage | 7 | P22/Fight/r2#1: 8 / 10, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_ShotGun | Unit_UndeadCannon | reach | 5 | P20/Fight/r2#1: 100 / None, ({}, 0) |
| Unit_ShotGun | Unit_Demon | damage | 5 | P21/Fight/r4#1: 6 / 7, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_ShotGun | Unit_Demon | reach | 4 | P21/Hold/r4#1: 100 / None, ({}, 0) |
| Unit_Akimbo | Unit_Demon | damage | 4 | P21/Fight/r4#1: 9 / 11, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Akimbo | Unit_Gravekeeper | reach | 3 | P20/Advance/r2#1: 100 / None, ({}, 0) |
| Unit_Ballista | Unit_Demon | damage | 3 | P21/Fight/r4#1: 14 / 18, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_ShotGun | Structure_Headquarters | reach | 3 | P22/Fight/r2#1: 100 / None,  |
| Unit_Cowboy | Unit_UndeadHeavy | damage | 3 | P26/Fight/r1#1: 7 / 9, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Cowboy | Unit_Demon | reach | 2 | P20/Hold/r1#1: 100 / None, ({}, 0) |
| Unit_Cowboy | Unit_UndeadHeavy | reach | 2 | P20/Hold/r1#1: 100 / None, ({}, 0) |
| Unit_Akimbo | Unit_UndeadCannon | reach | 2 | P24/Hold/r5#1: 100 / None, ({}, 0) |
| Unit_Akimbo | Unit_Demon | reach | 2 | P24/Advance/r2#1: 100 / None, ({}, 0) |
| Unit_ShotGun | Unit_UndeadHeavy | reach | 2 | P25/Fight/r2#1: 100 / None, ({}, 0) |
| Unit_Cowboy | Unit_UndeadCannon | reach | 2 | P31/Advance/r1#1: 100 / None, ({}, 0) |
| Unit_Akimbo | Structure_Headquarters | reach | 1 | P22/Fight/r5#1: 100 / None,  |
| Unit_UndeadCannon | Unit_Ballista | reach | 1 | P24/Hold/r3#1: 50 / None, ({}, 0) |
| Unit_UndeadCannon | Unit_Cowboy | reach | 1 | P24/Hold/r3#1: 50 / None, ({}, 0) |
| Unit_Cowboy | Unit_Demon | damage | 1 | P24/Fight/r1#1: 12 / 15, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_ShotGun | Unit_Demon_SoloAction | reach | 1 | P24/Fight/r3#1: 100 / None, ({}, 7) |
| Unit_UndeadCannon | Unit_Akimbo | reach | 1 | P24/Fight/r3#1: 50 / None, ({}, 0) |
| Unit_ShotGun | Unit_UndeadCannon | damage | 1 | P24/Fight/r4#1: 5 / 6, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Ballista | Unit_UndeadCannon | damage | 1 | P24/Fight/r4#1: 9 / 11, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Ballista | Unit_UndeadCannon | reach | 1 | P25/Fight/r3#1: 70 / None, ({}, 0) |
| Unit_Cowboy | Unit_Gravekeeper | reach | 1 | P27/Advance/r2#1: 100 / None, ({}, 0) |
| Unit_Akimbo | Unit_UndeadCannon_ArmorBreaker | reach | 1 | P28/Fight/r4#1: 100 / None, ({}, 0) |
| Unit_UndeadHeavy | Unit_Akimbo | reach | 1 | P31/Fight/r3#1: 100 / None, ({}, 0) |
| Unit_UndeadHeavy | Unit_Cowboy | reach | 1 | P31/Fight/r3#1: 100 / None, ({'moved': 1}, 0) |

### 평가 차이가 계획 차이로 이어지나

시작 판의 예상 피해가 어떻게 다른가로 판을 나눠, 시작 값(빠른 V)이 같은 판 수와 계획 전체가 같은 판 수를 센다.

| 시작 판의 예상 피해 | 판 | 시작 값 같음 | 계획 전체 같음 |
|---|---:|---:|---:|
| 모두 같음 | 125 | 125 | 45 |
| 예상 피해만 다름(표식 증폭) | 9 | 7 | 3 |
| 닿는 비율만 다름(도달 표) | 27 | 14 | 9 |
| 둘 다 다름 | 4 | 0 | 0 |

## 판별

| 판 | 계획 | 전체 같음 | 유닛마다 같음 | 첫 행동 같음 | 시작 값 같음 |
|---|---:|---:|---:|---:|---:|
| P20 | 10 | 8 | 8 | 8 | 9 |
| P21 | 14 | 7 | 7 | 12 | 14 |
| P22 | 15 | 5 | 5 | 11 | 12 |
| P23 | 8 | 5 | 5 | 6 | 7 |
| P24 | 13 | 2 | 2 | 10 | 10 |
| P25 | 12 | 6 | 8 | 10 | 10 |
| P26 | 7 | 6 | 6 | 7 | 6 |
| P27 | 8 | 1 | 1 | 6 | 7 |
| P28 | 11 | 4 | 4 | 9 | 11 |
| P29 | 11 | 2 | 3 | 9 | 10 |
| P30 | 9 | 1 | 1 | 5 | 9 |
| P31 | 12 | 2 | 3 | 10 | 8 |
| P32 | 10 | 2 | 2 | 8 | 10 |
| P33 | 13 | 4 | 4 | 11 | 11 |
| P34 | 12 | 2 | 2 | 8 | 12 |
