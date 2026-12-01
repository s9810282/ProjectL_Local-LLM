# Core 판 계획 AI 대 시뮬레이터 계획 AI (plan4:i0.25:v1:b1 · 본부 가치를 Core 정의로 맞춤)

- 턴 계획 172개(Core 계획 시간 합 973초, 평균 5.7초)
- 계획 전체가 같음(행동·순서까지): 65 (37.8%)
- 유닛마다 한 일이 같음(순서 무시): 66 (38.4%)
- 첫 행동이 같음: 128 (74.4%)
- 공격(누가 어디를)이 같음: 156 (90.7%)
- 행동한 유닛 순서가 같음: 141 (82.0%)
- 시작 판의 빠른 V와 항이 모두 같음: 156 (90.7%)
- 다시 매김이 빠른 V 1등을 뒤집은 계획: Core 35, 시뮬레이터 43
- (참고) 시뮬레이터 계획을 예측 씨앗만 바꿔 다시 세웠을 때: 전체 같음 99.4%, 유닛마다 같음 99.4%, 첫 행동 같음 100.0%

## 계획이 다른 107개를 시뮬레이터 식으로 값 매기면

Core의 계획을 (Core의 경로 그대로) 시뮬레이터 엔진으로 돌린 끝 판을, 시뮬레이터 계획 AI가 계획을 고를 때 쓰는 값(한 턴 더 본 깊은 값 − 행동 규칙 벌점)으로 매겨 시뮬레이터가 고른 계획의 값과 견준다.

| 분류 | 수 | 다른 계획 중 |
|---|---:|---:|
| 끝 판이 같음(행동 순서나 경로만 다름) | 1 | 0.9% |
| 깊은 값이 같음(값이 같은 다른 자리) | 49 | 45.8% |
| 시뮬레이터 식으로도 Core 계획이 더 좋음(시뮬레이터 탐색이 못 찾은 계획) | 25 | 23.4% |
| 시뮬레이터 식으로 Core 계획이 조금 낮음(35점 미만 = 공격력 7 유닛의 체력 5 미만) | 18 | 16.8% |
| 시뮬레이터 식으로 Core 계획이 뚜렷이 낮음(35점 이상) | 12 | 11.2% |
| 시뮬레이터 엔진이 Core 계획의 행동을 거절 | 2 | 1.9% |

값 차이(Core 계획 − 시뮬레이터 계획, 시뮬레이터 식): 가운데 값 0.0, 가장 낮음 -204.8(P30/Hold/r2#1), 가장 높음 999999725.0(P20/Fight/r2#1)

## 시작 판 값에서 다른 항

| 항 | 다른 계획 수 | 가장 큰 차이(자리, Core, 시뮬레이터) |
|---|---:|---|
| assets | 0 |  |
| opponentAssets | 0 |  |
| risk | 14 | P22/Fight/r6#1: 820.53 / 250.00 |
| opportunity | 2 | P31/Fight/r3#1: 562.00 / 389.00 |
| stepPenalty | 1 | P24/Fight/r5#1: 20.00 / 70.00 |
| goal | 0 |  |
| total | 16 | P22/Fight/r6#1: 2011.73 / 2297.00 |

## 예상 피해(위험·기회 항의 재료)

계획 172개의 시작 판에서 공격자마다·대상마다 닿는 비율과 예상 피해를 견줬다. 다른 건이 하나라도 있는 판 40개.

| 공격자 | 대상 | 다른 것 | 건수 | 예(자리: Core / 시뮬레이터, 대상 상태) |
|---|---|---|---:|---|
| Unit_ShotGun | Unit_UndeadHeavy | damage | 11 | P22/Fight/r2#1: 5 / 6, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Akimbo | Unit_UndeadHeavy | damage | 8 | P22/Fight/r2#1: 8 / 10, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_ShotGun | Unit_Demon | damage | 4 | P23/Fight/r2#1: 6 / 7, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Ballista | Unit_UndeadHeavy | damage | 4 | P23/Fight/r2#1: 13 / 16, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_ShotGun | Unit_Demon | reach | 3 | P21/Hold/r4#1: 100 / None, ({}, 0) |
| Unit_Akimbo | Unit_Demon | damage | 3 | P23/Fight/r2#1: 9 / 11, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Ballista | Unit_Demon | damage | 3 | P23/Fight/r2#1: 14 / 18, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_ShotGun | Unit_UndeadCannon | reach | 3 | P25/Advance/r4#1: 100 / None, ({}, 0) |
| Unit_Cowboy | Unit_UndeadHeavy | damage | 3 | P26/Fight/r1#1: 7 / 9, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Cowboy | Unit_Demon | reach | 2 | P20/Hold/r1#1: 100 / None, ({}, 0) |
| Unit_Cowboy | Unit_UndeadHeavy | reach | 2 | P20/Hold/r1#1: 100 / None, ({}, 0) |
| Unit_Akimbo | Unit_Gravekeeper | reach | 2 | P20/Advance/r2#1: 100 / None, ({}, 0) |
| Unit_Akimbo | Unit_UndeadCannon | damage | 2 | P22/Fight/r6#1: 9 / 11, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_ShotGun | Unit_UndeadCannon | damage | 2 | P22/Fight/r6#1: 5 / 6, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_Akimbo | Unit_Demon | reach | 2 | P24/Advance/r2#1: 100 / None, ({}, 0) |
| Unit_Ballista | Unit_UndeadCannon | reach | 2 | P25/Fight/r3#1: 70 / None, ({}, 0) |
| Unit_Cowboy | Unit_UndeadCannon | reach | 2 | P31/Advance/r1#1: 100 / None, ({}, 0) |
| Unit_Akimbo | Structure_Headquarters | reach | 1 | P22/Fight/r6#1: 100 / None,  |
| Unit_ShotGun | Structure_Headquarters | reach | 1 | P22/Fight/r6#1: 100 / None,  |
| Unit_UndeadCannon | Unit_Ballista | reach | 1 | P24/Hold/r3#1: 50 / None, ({}, 0) |
| Unit_UndeadCannon | Unit_Cowboy | reach | 1 | P24/Hold/r3#1: 50 / None, ({}, 0) |
| Unit_Cowboy | Unit_Demon | damage | 1 | P24/Fight/r1#1: 12 / 15, ({'mark': 1, 'mark_pct': 30}, 0) |
| Unit_ShotGun | Unit_Demon_SoloAction | damage | 1 | P24/Fight/r2#1: 6 / 7, ({'mark': 1, 'mark_pct': 30}, 7) |
| Unit_Ballista | Unit_Demon_SoloAction | damage | 1 | P24/Fight/r2#1: 14 / 18, ({'mark': 1, 'mark_pct': 30}, 7) |
| Unit_ShotGun | Unit_UndeadCannon_ArmorBreaker | reach | 1 | P24/Fight/r4#1: 100 / None, ({}, 0) |
| Unit_UndeadCannon | Unit_Akimbo | reach | 1 | P24/Fight/r5#1: 50 / None, ({}, 0) |
| Unit_ShotGun | Unit_Gravekeeper | reach | 1 | P25/Advance/r2#1: 100 / None, ({}, 0) |
| Unit_Cowboy | Unit_Gravekeeper | reach | 1 | P25/Advance/r2#1: 100 / None, ({}, 0) |
| Unit_ShotGun | Unit_UndeadHeavy | reach | 1 | P25/Fight/r2#1: 100 / None, ({}, 0) |
| Unit_ShotGun | Unit_UndeadRider_Disarm | reach | 1 | P25/Fight/r5#1: 100 / None, ({}, 0) |

### 평가 차이가 계획 차이로 이어지나

시작 판의 예상 피해가 어떻게 다른가로 판을 나눠, 시작 값(빠른 V)이 같은 판 수와 계획 전체가 같은 판 수를 센다.

| 시작 판의 예상 피해 | 판 | 시작 값 같음 | 계획 전체 같음 |
|---|---:|---:|---:|
| 모두 같음 | 132 | 132 | 54 |
| 예상 피해만 다름(표식 증폭) | 14 | 12 | 2 |
| 닿는 비율만 다름(도달 표) | 23 | 12 | 7 |
| 둘 다 다름 | 3 | 0 | 2 |

## 판별

| 판 | 계획 | 전체 같음 | 유닛마다 같음 | 첫 행동 같음 | 시작 값 같음 |
|---|---:|---:|---:|---:|---:|
| P20 | 10 | 4 | 4 | 7 | 9 |
| P21 | 14 | 8 | 8 | 9 | 14 |
| P22 | 16 | 5 | 5 | 11 | 15 |
| P23 | 9 | 1 | 1 | 6 | 8 |
| P24 | 13 | 4 | 4 | 11 | 10 |
| P25 | 14 | 7 | 7 | 11 | 11 |
| P26 | 8 | 6 | 6 | 7 | 7 |
| P27 | 8 | 3 | 4 | 6 | 7 |
| P28 | 9 | 4 | 4 | 8 | 9 |
| P29 | 11 | 3 | 3 | 9 | 10 |
| P30 | 11 | 4 | 4 | 7 | 11 |
| P31 | 13 | 4 | 4 | 10 | 9 |
| P32 | 10 | 2 | 2 | 8 | 10 |
| P33 | 13 | 4 | 4 | 10 | 13 |
| P34 | 13 | 6 | 6 | 8 | 13 |
