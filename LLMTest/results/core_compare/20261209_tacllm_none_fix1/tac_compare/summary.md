# Core 새 룰 대 시뮬레이터 `tac` (20261209_tacllm_none_fix1, TacticalLlmReckless, 기믹 읽기 켬)

- **V3 같음 비율(main): 821/821 = 100.00%** (선 98%) → 넘음
- 처음 적어 둔 묶음(하붑 영역이 있는 줄도 main)으로는 1152/1179 = 97.71% → 못 넘음. 12-08 사용자 결정(Q-F6)에 따라 하붑 영역이 있는 줄 358개(같음 331)를 outside로 센다. 위의 main은 그 줄을 뺀 값이다
- V4 지금 게임 AI로 넘긴 결정: 0 (선 0)
- 시뮬레이터가 읽지 않는 것이 낀 줄(outside): 741개 중 같음 635
- 그 가운데 기믹 예보가 걸린 줄(게임 쪽 판만 기믹을 읽는다. 설계 §12): 271개 중 같음 221
- 줄 전체: 1456/1562 = 93.21%

| 묶음 | same | endpoint | aim | kind | actor | core_ends | sim_ends | error | 같음 비율 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| main | 821 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| outside | 635 | 50 | 0 | 7 | 12 | 6 | 2 | 29 | 85.7% |
| fallback | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0.0% |
| main · 각본 Advance | 306 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · 각본 Fight | 222 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · 각본 Hold | 293 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · Core 행동 attack | 315 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · Core 행동 end | 108 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · Core 행동 move | 398 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · P20 | 84 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · P21 | 84 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · P22 | 73 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · P23 | 102 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · P24 | 104 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · P25 | 89 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · P26 | 78 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · P29 | 69 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · P30 | 66 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| main · P32 | 72 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |

## 고른 후보의 기록 (두 쪽이 같은 유닛의 결정을 낸 줄)

- 견준 줄 1351개: 고른 후보가 다른 줄 101, 룰의 선택이 다른 줄 102, 후보 수가 다른 줄 223, 이기는 수 표시가 다른 줄 1, 고른 길(how)이 다른 줄 0
- 가만히 있은 유닛이 다른 줄: 13

| 칸 | 고른 후보 | 룰의 선택 |
|---|---:|---:|
| cell | 57 | 57 |
| move | 7 | 7 |
| aim | 18 | 20 |
| attack | 10 | 10 |
| total | 83 | 84 |
| terms.gain | 17 | 18 |
| terms.will | 10 | 10 |
| terms.next | 29 | 29 |
| terms.loss | 31 | 31 |
| terms.together | 14 | 14 |
| terms.advance | 24 | 24 |
| terms.place | 1 | 1 |
| facts.hits | 17 | 18 |
| facts.reach | 19 | 19 |
| facts.lost | 31 | 31 |
| facts.lethal | 11 | 11 |
| facts.shared | 12 | 12 |
| facts.strikeNext | 10 | 10 |
| missing | 0 | 0 |

## Core의 턴 상태 관리

- 전투의 첫 줄(빈 상태, 대치 수 0): 45번 견줘 다름 0
- 같은 턴의 다음 줄: 1255번 견줘 다름 3
- 새 턴의 첫 줄(대치 수 포함): 156번 견줘 다름 0
  - done: 같은 턴 1, 새 턴 0
  - pending: 같은 턴 3, 새 턴 0

## 처음 정한 main 묶음을 하붑(모래폭풍) 영역으로 가른 것

게임은 하붑 영역 안팎을 가로지르는 칸 조준을 거절한다. 시뮬레이터는 하붑 기믹을 돌리지 않는다. 이 표는 12-08에 결과를 본 뒤에 더했고, 같은 날 사용자 결정(Q-F6)으로 영역이 있는 줄을 outside로 세게 되었다. 처음 적어 둔 묶음의 V3 값은 마지막 줄(합)이다.

| 그 줄의 판에 하붑 영역이 | same | endpoint | aim | kind | actor | core_ends | sim_ends | error | 같음 비율 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 있음 → outside(Q-F6) | 331 | 9 | 0 | 4 | 2 | 0 | 2 | 10 | 92.5% |
| 없음 → main | 821 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 100.0% |
| 합(처음 정한 main) | 1152 | 9 | 0 | 4 | 2 | 0 | 2 | 10 | 97.7% |

## LLM 고르는 층 (성격 reckless, 묻는 길 없음(Core는 묻지 않고 룰의 선택을 둔다. 시뮬레이터도 묻지 않게 했다))

- **U2 화면 글자(main): 457/457 = 100.00% (선 98%, 기대 100%) → 넘음**
- 화면 글자, 줄 전체: 867/991 = 87.49%
- U3 고르는 층의 줄(main): 821줄 가운데 다른 줄 0
- 이 폴더는 U1 · U2용이다. U3은 가짜 묻는 길로 내보낸 폴더에서 본다.

| Core가 정한 길 | 결정 수 |
|---|---:|
| single | 306 |
| skip:no_oracle | 694 |
| skip:win | 39 |

## 결정 시간 (V6, ms)

| 묶음 | 줄 | 재는 것 | 평균 | 중앙 | 95% | 최대 | 16ms 넘는 줄 |
|---|---:|---|---:|---:|---:|---:|---:|
| 전체 | 1562 | 결정 전체 | 48.7 | 27.1 | 190.7 | 411.2 | 1042 |
| 전체 | 1562 | 한 번 멈출 때까지 가장 긴 구간 | 45.3 | 24.7 | 182.5 | 351.9 | 1003 |
| how = continued | 383 | 결정 전체 | 20.6 | 5.5 | 105.6 | 264.4 | 68 |
| how = continued | 383 | 한 번 멈출 때까지 가장 긴 구간 | 18.1 | 3.1 | 103.1 | 250.2 | 68 |
| how = end | 169 | 결정 전체 | 25.1 | 2.8 | 173.0 | 307.6 | 25 |
| how = end | 169 | 한 번 멈출 때까지 가장 긴 구간 | 23.7 | 2.8 | 162.6 | 304.4 | 23 |
| how = rule | 1010 | 결정 전체 | 63.4 | 33.1 | 208.2 | 411.2 | 949 |
| how = rule | 1010 | 한 번 멈출 때까지 가장 긴 구간 | 59.3 | 30.4 | 198.2 | 351.9 | 912 |

- 가장 오래 걸린 결정: Combat_LD_P30/Hold/r2#8 411.2ms(구간 4개)
- 결정 하나의 구간 수: 평균 3.0

## 판을 옮기며 남긴 메모(줄 수)

- 시뮬레이터에 없는 환경 MovingPlatformFact: 110

## 오류

- Combat_LD_P21/Hold/r6#2: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P22/Hold/r6#3: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P22/Hold/r6#5: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P22/Advance/r4#7: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P27/Hold/r1#6: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P27/Hold/r3#1: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P27/Hold/r4#9: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P28/Hold/r2#7: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P28/Hold/r4#6: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P29/Advance/r1#8: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P29/Advance/r3#1: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P29/Fight/r1#8: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P29/Fight/r3#1: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P29/Fight/r3#3: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P29/Fight/r4#1: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P30/Hold/r3#9: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P31/Hold/r2#1: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P31/Advance/r2#1: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P32/Hold/r1#4: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P32/Advance/r3#2: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P32/Advance/r3#6: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P33/Hold/r4#10: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P33/Advance/r1#6: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P33/Fight/r1#6: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P33/Fight/r2#4: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P34/Hold/r3#3: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P34/Advance/r3#1: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P34/Advance/r3#3: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
- Combat_LD_P34/Advance/r3#4: RuntimeError: 묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다
