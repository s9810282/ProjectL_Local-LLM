# 지휘관 LLM에게 준 텍스트 — 지금까지의 정리 (2026-12-12)

- 계기(12-12 사용자): "일단 우리가 LLM에게 텍스트를 어떻게 줬는 지 정리해줘". 다음 단계로 "AI한테 주는 문장을 연구해서 해결이 되나" 보기 전에 지금까지 준 것을 한곳에 모은다.
- 범위: 느린 층(지휘관) 실험. 유닛마다 수를 고르는 층(`battle.tac.*`)은 넣지 않았다.
- 쓴 세션: 여러 턴 계획 세션. 파일은 모두 `prompts/`에 있다.

## 0 공통 — 세 덩어리로 줬다

| 덩어리 | 무엇 | 꼴 |
|---|---|---|
| 지시문(system) | 게임 규칙, 명령의 뜻, 화면 필드의 뜻, 목표, 답의 꼴 | 영어 글. 실행기가 한국어 글자를 깨뜨려 영어로 쓴다(12-11 확인) |
| 화면(user) | 지금 판을 숫자로 요약한 것 | JSON 한 줄. 좌표나 지도는 없다. 숫자는 게임이 미리 셈한 것이다 |
| 답의 꼴 | 적을 수 있는 낱말과 칸 | JSON 스키마 문법으로 묶는다. 고를 수 있는 명령만 적을 수 있다 |

- 설정: 온도 0, 씨앗 42, 생각 끔. 같은 물음에는 늘 같은 답이 나온다(순서 섞기 P0 76/76).
- 지시문마다 거의 같은 문장(모든 판에 있음): 게임 소개 세 줄, "숫자는 게임이 미리 셈했으니 믿고 다시 셈하지 마라", 화면 필드 설명, "Goal: win the battle."
- 지금까지 한 번도 준 적 없는 것: 지휘관의 성향이나 이기는 법에 대한 생각(목표는 늘 "이겨라" 한 줄), 예시(판과 그 판의 답), 좌표 · 지도.

## 1 작전 고르기 — `battle.cmd.v2.txt` (12-09 ~ 12-10, 느린 층)

| 것 | 내용 |
|---|---|
| 고를 것 | 작전 셋: aggressive(무모) · balanced(기준) · defensive(신중). 룰의 계수를 바꾼 것 |
| 화면 | `situation`(아래 §6) + `candidates`(c1 · c2 · c3과 작전 이름) |
| 요령 문장 | **있다.** "When each doctrine tends to pay off": 무모는 지금 쳐서 무언가 정해질 때, 신중은 칠 것이 적은데 서 있으면 잃을 때, 기준은 둘 다 아닐 때. "No doctrine is always right." |
| 답 | 후보마다 0 ~ 10점(목록 순서대로) + 고른 후보 + 이유 한 문장(한국어로) |
| 기억 | 없다(턴마다 따로 묻는다) |
| 결과 | 9B는 관문을 넘었다. 그러나 고른 것이 세 줄 조건문과 93.5% 같았고 승수도 고정 작전과 같았다. **요령 문장을 그대로 따른 것** |

## 2 여러 턴 계획 · 노릴 상대 — `battle.plan.v1.txt` (12-11, MT-a ~ MT-c)

| 것 | 내용 |
|---|---|
| 고를 것 | P1 ~ P4(그 상대를 노린다) · hold(대열 좁히기) |
| 화면 | `situation` + `targets`(상대마다 id · 병종 · 체력, 이번 턴에 칠 수 있는 우리 유닛 수 `canHit`, 잡을 수 있는가 `canKill`, 공격 칸까지 걸음 `steps`) + `memory`(지난 계획, 쓰러진 상대, 지난 적 턴들의 기록) + `orders`(적을 수 있는 명령 목록) |
| 요령 문장 | 없다. 대신 "계획은 너의 것이다. 아직 통하면 지켜라. 판이 깨면 바꿔라", "세 명령은 한 의도를 세 턴에 걸쳐 나타내야 한다" |
| 답 | `aim`(영어 한 문장) 먼저, 그다음 `plan`(정확히 세 명령: 이번 · 다음 · 그다음 적 턴) |
| 결과 | 두 순서 일치 87%. 그러나 지난 계획을 지킨 비율이 기억을 지운 9B와 같았다(79.6% 대 78.8%). **이번 턴의 숫자(`canKill` · `canHit`)가 답을 정해 기억이 할 일이 없었다** |

실제로 보낸 화면(본 관문, 2라운드):

```
{"situation":{"round":2, …,"objective":{"kind":"headquarters","hp":30,"maxHp":30,"threatened":true}},
 "targets":[{"id":"P1","kind":"main","hp":30,"maxHp":30,"canHit":0,"canKill":false,"steps":3},
            {"id":"P3","kind":"heavy","hp":25,"maxHp":25,"canHit":1,"canKill":false,"steps":0},
            {"id":"P4","kind":"cannon","hp":15,"maxHp":15,"canHit":3,"canKill":true,"steps":0}],
 "memory":{"plan":null,"fallen":["P2"],"log":[{"round":1,"order":"P2","ownLost":1,"hits":[{"id":"P2","hpBefore":17,"hpAfter":0}]}]},
 "orders":["P1","P3","P4","hold"]}
```

## 3 여러 턴 계획 · 기동 명령 — `battle.order.v1.txt` → `v2.txt` (12-11 ~ 12-12, MT-e · K0 ~ K3 · 순서 섞기)

| 것 | 내용 |
|---|---|
| 고를 것 | 다섯 명령: assault(돌입) · regroup N(집결) · withdraw N(후퇴) · lure(유인) · guard(본진 지키기). N은 2 · 3 · 4(행동할 수 있는 유닛 수까지)라 목록은 7 ~ 9개 |
| 명령마다 적은 것 | 하는 일, 내주는 것("You give up …"), 끝나는 때. 예: "withdraw N: Units move out of the players' reach, toward your headquarters. … You give up ground and this turn's attacks. Ends when N of your units can attack in the same turn, or after two turns." |
| 화면 | `situation` + `formation`(아래 §6) + `memory`(관문에서는 null) + `orders` 목록 |
| 요령 문장 | **일부러 뺐다**(§1에서 9B가 요령을 그대로 따랐기 때문, 명령문 문서 §0) |
| 답 | `aim` 먼저, 그다음 `plan`(명령 1 ~ 3개, 차례대로) |
| v2에서 바꾼 세 줄 | ① "목록 순서에는 뜻이 없다" ② `aim`은 "판의 무엇에 답하는 계획인지"를 적게 ③ "집결 · 후퇴 · 유인 · 본진 지키기는 스스로 끝나니 뒤에 이어 할 명령을 적어라" |
| 결과 | 두 순서 일치 9B 26 ~ 30%, 4B 42%, 27B 38%. **판 대부분에서 목록 위쪽의 명령을 골랐다**(목록 9개에서 첫 자리 79.9%) |

실제로 보낸 화면(조정용, 2라운드):

```
{"situation":{"round":2,"own":{"units":4,…,"hp":58,"maxHp":72,"lostLastRound":1},
              "player":{"units":4,…,"main":{"hp":30,"maxHp":30}},
              "thisTurn":{"canAttack":2,"canAttackMain":0,"canKill":0},
              "nextPlayerTurn":{"reachable":4,"canDie":1},"distance":3,
              "objective":{"kind":"headquarters","hp":30,"maxHp":30,"threatened":false}},
 "formation":{"unitsThatCanAct":4,"justArrived":0,"frontToRear":6,"inPlayersReach":4,"canStepOutOfReach":3,
              "sturdiest":{"kind":"heavy","hp":20,"maxHp":25,"hpIfAllPlayersHitIt":0},"playersThatCanReachHeadquarters":0},
 "memory":null,
 "orders":["assault","regroup 2","regroup 3","regroup 4","withdraw 2","withdraw 3","withdraw 4","lure","guard"]}
```

뒤집은 순서는 마지막 `orders`만 `["guard","lure","withdraw 4", … ,"assault"]`로 바뀐다. 순서 섞기는 이 목록을 한 칸씩 돌렸다.

## 4 판 먼저 읽기 — `battle.order.v2.read.txt` (12-12, K2)

- v2에 두 줄만 다르다: 답의 맨 앞에 `read`("판의 숫자가 이번 턴에 무엇을 뜻하는지 한두 문장. 아직 명령을 고르지 마라")를 쓰게 했다.
- 결과: 두 순서 일치 30.3% → 21.1%로 **나빠졌다**. 두 순서의 `read` 글이 글자까지 같은 판은 0/76이었다(읽는 단계부터 목록 순서에 끌림).

## 5 하나씩 점수 — `battle.order.score.v1.txt` · `.rev.txt` (12-12, A)

| 것 | 내용 |
|---|---|
| 고를 것 | 없다. 명령 하나(`candidate`)를 주고 0 ~ 9점을 받는다. 판마다 다섯 번 묻는다 |
| 화면 | `situation` + `formation` + `"candidate":"withdraw 3"`. 목록 · 기억 없음 |
| 지시문 | v2에서 계획 · 목록 · 기억 설명을 빼고 "후보 명령 하나를 그것만으로 매겨라(다른 명령과 견주지 마라)"를 넣었다. `.rev`는 명령 정의 다섯의 순서만 뒤집었다 |
| 답 | `score`(한 자리) 먼저, 그다음 `why`(한 문장). 점수 숫자 자리의 확률로 기대 점수를 냈다 |
| 결과 | 넘지 못함. 1위의 83%가 본진 지키기였고, **정의 순서를 뒤집자 본진 지키기 1위가 50 → 73번**으로 늘었다. 위협이 없는 판에서도 "본진을 지킨다"는 이유를 붙였다 |

## 6 화면 필드의 뜻 (지시문에 적은 그대로 옮김)

| 필드 | 뜻 | 쓴 곳 |
|---|---|---|
| `round` | 지금 라운드 | 전부 |
| `own` · `player` | 양쪽의 살아 있는 유닛 수와 병종별 수, 체력 합, 지난 라운드에 잃은 유닛. `player.main`은 상대 메인의 체력 | 전부 |
| `thisTurn` | 이번 턴에 상대를 칠 수 있는 우리 유닛 수, 메인을 칠 수 있는 수, 상대를 잡을 수 있는 수 | 전부 |
| `nextPlayerTurn` | 상대가 다음 턴에 닿는 우리 유닛 수, 그 가운데 잡힐 수 있는 수 | 전부 |
| `distance` | 가장 가까운 두 유닛 사이 걸음 | 전부 |
| `objective` | 상대가 부숴야 이기는 것(본진 등)과 체력, 다음 턴에 닿는가(`threatened`) | 전부 |
| `targets` | 상대마다 `canHit` · `canKill` · `steps` | §2만 |
| `formation` | 행동할 수 있는 유닛, 막 온 증원, 앞뒤 간격(`frontToRear`), 상대가 닿는 유닛과 벗어날 수 있는 수, 가장 튼튼한 유닛과 모두에게 맞으면 남는 체력, 본진에 닿는 상대 수 | §3 ~ §5 |
| `memory` | 지난 계획(지금 할 명령, 그다음 명령), 지난 적 턴의 기록 | §2 · §3(관문에서는 null) |

## 7 한눈에

| 판 | 고를 것 | 요령 문장 | 목록 | 기억 | 답 | 무엇이 답을 정했나 |
|---|---|---|---|---|---|---|
| cmd.v2 | 작전 셋 | 있음 | 있음(c1 ~ c3) | 없음 | 점수 + 고름 + 이유 | 요령 문장(세 줄 조건문과 93.5%) |
| plan.v1 | 노릴 상대 · hold | 없음 | 있음 | 있음 | aim + 세 명령 | 이번 턴의 숫자(`canKill` 등) |
| order.v1 · v2 | 기동 다섯 | 없음 | 있음(7 ~ 9개) | null | aim + 1 ~ 3 명령 | 목록 위쪽 자리 |
| order.v2.read | 기동 다섯 | 없음 | 있음 | null | read + aim + 명령 | 목록 위쪽 자리(더 나빠짐) |
| score.v1 · rev | 명령 하나에 점수 | 없음 | 없음 | 없음 | 점수 + 이유 | 정의 자리 + 본진 지키기 편애 |

- 정리: **요령을 주면 9B는 요령대로 하고(룰이 된다), 요령을 빼면 목록이나 정의의 자리가 답을 정했다.** 그 사이, 곧 "무엇을 해라"가 아니라 "무엇을 중요하게 여겨라"를 말로 준 판은 아직 없다.

## 8 바로잡음 — §4 (2026-12-12)

- K2("판을 먼저 읽기")는 판을 먼저 읽게 하지 못했다. ollama는 JSON 답의 칸을 알파벳 순서로 쓰게 해서, K2의 답 152개가 모두 `aim → plan → read` 순서였다(`read`가 계획 뒤). 그러니 K2의 21.1%는 "판을 먼저 읽게 하자 나빠졌다"가 아니라, 지시문 두 줄과 계획 뒤의 `read` 칸이 더해진 판의 값이다. 판을 먼저 읽게 하는 시험은 아직 하지 않았다. 다른 ollama 측정(K0 · K1 · K3, 순서 섞기, A)은 칸 이름이 이미 알파벳 순서라 영향이 없다. LlamaLib(게임의 실행기)은 지시한 순서를 지켰다(12-10 작전 고르기 답 6,272개). §4와 §7 표의 "판 먼저 읽기(더 나빠짐)"는 "판 읽기 칸을 계획 뒤에 쓴 판"으로 읽는다.
