# 코드로 직접 읽을 수 있는 턴제 전술·SRPG 적 AI의 오픈소스 구현과 공식 문서

조사 기준일: 2026-12-02~03. 저장소의 마지막 활동 시기는 GitHub/GitLab API의 `pushed_at`·`last_activity_at` 값이다.

읽은 방법에 대한 주의: 소스 파일과 위키는 모두 웹에서 열어 읽었고(내려받기·실행 없음), 열람 도구가 본문을 요약해 돌려주는 방식이라 아래 수식·상수는 "원문을 요약해 옮긴 것"이다. 구현에 옮기기 전에 표시한 URL의 원문 줄을 한 번 더 대조해야 한다. 열지 못한 것은 "미확인", 검색 결과 요약으로만 본 것은 "검색 요약만"이라고 적었다.

옮겨 쓸 대상 상황(각 항목 끝 "옮겨 쓸 점"의 기준): 격자 기반·진영 턴제에서 적 여러 유닛의 한 턴 행동(이동+공격)을 평가식 가중치와 빔 탐색으로 한꺼번에 계획하는 룰 기반 AI(C#, Unity). 성향 프리셋(겁·기회·역할·돌격), 환경 기믹 위험 예측, 적 의도 표시가 있다.

## 1. Battle for Wesnoth의 기본 AI(RCA AI)는 어떻게 동작하고 어떻게 문서화되어 있나

### Takeaway
RCA AI는 "후보 행동(CA)마다 고정 점수 → 가장 높은 CA 하나를 실행 → 전부 다시 평가"를 반복하는 우선순위 루프이고, 그 안의 전투 CA만 "대상 하나에 최대 5유닛 조합"을 재귀로 만들어 수식으로 점수를 매긴다. aggression은 "내 손해 항에 곱하는 (1 − aggression)", caution은 "나쁜 자리 노출 벌점의 계수와 후퇴·집결 문턱"으로 수식에 들어가며, 이 구조와 매개변수는 공식 위키(RCA AI, AiWML, Micro AIs, Creating Custom AIs)와 소스 양쪽에서 확인된다.

### Cited Findings

#### (1) 저장소·라이선스·활동
- 저장소는 https://github.com/wesnoth/wesnoth 이고 GitHub API 기준 라이선스 GPL-2.0, 기본 브랜치 master, 마지막 push 2026-12-02, 보관(archived) 아님, 별 7,017개다 — [GitHub API](https://api.github.com/repos/wesnoth/wesnoth)
- `attack.cpp` 머리말은 GPL v2 또는 그 이후 판, 저작권 표기 "2003 - 2025"이다 — [attack.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/attack.cpp)

#### (2) AI 코드 위치
- `src/ai/default/` 에 `aspect_attacks.cpp`, `attack.cpp`, `ca.cpp`, `ca_move_to_targets.cpp`, `contexts.cpp`, `engine_cpp.cpp`, `recruitment.cpp`, `stage_rca.cpp`(각 `.hpp`)가 있다(목록이 잘렸을 수 있음) — [src/ai/default 목록](https://github.com/wesnoth/wesnoth/tree/master/src/ai/default)
- `data/ai/` 아래에 `ais`, `aliases`, `dev`, `lua`, `maps`, `micro_ais`, `scenarios`, `utils` 폴더가 있다 — [data/ai 목록](https://github.com/wesnoth/wesnoth/tree/master/data/ai)
- `data/ai/lua/` 에 Lua로 쓴 CA(`ca_retreat_injured.lua`, `ca_spread_poison.lua`, `ca_high_xp_attack.lua`, `ca_place_healers.lua`, `ca_move_to_any_enemy.lua`, `ca_grab_villages.lua`, `ca_castle_switch.lua`, `ca_village_hunt.lua` 등)와 공용 모듈(`ai_helper.lua`, `battle_calcs.lua`, `retreat.lua`), 외부 CA 예제 `extCAexample.lua` 가 있다 — [data/ai/lua 목록](https://github.com/wesnoth/wesnoth/tree/master/data/ai/lua)
- 기본 AI 정의 파일은 `data/ai/ais/ai_default_rca.cfg` 이고, `main_loop` 단계(`ai_default_rca::candidate_action_evaluation_loop`) 안에 CA 매크로를 나열한다. 매크로 본체는 `data/core/macros/ai_candidate_actions.cfg` 에 있다 — [ai_default_rca.cfg](https://raw.githubusercontent.com/wesnoth/wesnoth/master/data/ai/ais/ai_default_rca.cfg), [ai_candidate_actions.cfg](https://raw.githubusercontent.com/wesnoth/wesnoth/master/data/core/macros/ai_candidate_actions.cfg)

#### (3) 의사결정 흐름: CA 루프와 점수표
- 매 행동마다 모든 CA를 평가해 점수가 가장 높은 CA를 실행하고, 더 할 일이 없을 때까지 반복한다. 점수 0을 돌려준 CA는 건너뛴다. 점수는 대부분 고정값이다 — [RCA AI 위키](https://wiki.wesnoth.org/RCA_AI)
- 기본 구성의 CA와 점수(매크로 파일의 `max_score`): goto 200,000 / retreat_injured 192,000(Lua) / spread_poison 190,000(Lua) / recruitment 180,000 / move_leader_to_goals 140,000 / move_leader_to_keep 120,000 / high_xp_attack 100,010(Lua) / combat 100,000 / place_healers 96,000(Lua) / healing 80,000 / villages 60,000 / move_to_targets 20,000 / leader_shares_keep 10,000 / move_to_any_enemy 1,000(Lua) — [ai_candidate_actions.cfg](https://raw.githubusercontent.com/wesnoth/wesnoth/master/data/core/macros/ai_candidate_actions.cfg), [ai_default_rca.cfg](https://raw.githubusercontent.com/wesnoth/wesnoth/master/data/ai/ais/ai_default_rca.cfg)
- 매크로 파일에는 기본 목록에 들어가지 않는 CA도 정의돼 있다: recruit_rushers 196,000, castle_switch 195,000, grab_villages 191,000(기본 cfg에서는 주석 처리), retreat 40,000(C++ 옛 후퇴), village_hunt 30,000 — [ai_candidate_actions.cfg](https://raw.githubusercontent.com/wesnoth/wesnoth/master/data/core/macros/ai_candidate_actions.cfg), [ai_default_rca.cfg](https://raw.githubusercontent.com/wesnoth/wesnoth/master/data/ai/ais/ai_default_rca.cfg)
- 위키는 옛 Retreat CA(40,000)가 1.15.3에서 빠지고 Lua의 Retreat injured로 바뀌었다고 적는다 — [RCA AI 위키](https://wiki.wesnoth.org/RCA_AI)

#### (3-a) 전투 CA: 공격 조합 만들기
- `analyze_targets()` 가 공격 가능한 아군 유닛을 모으고, 적 유닛마다 인접 6칸을 대상으로 `do_attack_analysis()` 를 재귀 호출한다 — [aspect_attacks.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/aspect_attacks.cpp)
- 재귀 한 단계는 "남은 유닛 하나를 그 유닛에게 가장 좋은 인접 칸 하나에 놓기"다. 칸 선택 점수는 `rate_terrain(유닛, 칸) × 배후공격 배수(backstab 2, 아니면 1) × 지휘 보정((leadership+100)/100)` 이고, 동점이면 `취약도/포위계수 − 지원×포위계수` 가 작은 칸을 고른다(반대편 칸에 유닛이 있으면 포위계수 1.2) — [aspect_attacks.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/aspect_attacks.cpp)
- `rate_terrain` 은 `100 − 방어 수정치` 에 치유 지형 +10, 마을(아군 +5, 중립 +10, 적 +15)을 더한다 — [src/ai/default/contexts.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/contexts.cpp)
- 탐색 한계: 조합 깊이 최대 5(`max_attack_depth = 5`), 결과 1,000개 초과 시 중단(`max_positions = 1000`), slow 특성 유닛은 첫 공격자로만 허용. 부분 조합(1~5유닛)이 모두 결과에 저장된다. 시간 제한은 이 파일에 없다 — [aspect_attacks.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/aspect_attacks.cpp)
- 칸마다 `vulnerability = power_projection(칸, 적 도달표)`, `support = power_projection(칸, 아군 전체이동 도달표)` 를 누적한다 — [aspect_attacks.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/aspect_attacks.cpp)
- `power_projection(loc)` 은 loc의 인접 6칸마다 "그 칸에 올 수 있는 유닛 중 평점이 가장 높은 하나"를 고르고(같은 유닛 중복 계산 방지) 평점 합을 100,000으로 나눈다. 유닛 평점은 `floor(1000·sqrt(hp/maxhp)) × (100 − 방어 수정치) × max(피해×타수×(100+시간대 보정)) × (마을이면 3, 아니면 2) / 200` 이다 — [src/ai/contexts.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/contexts.cpp)

#### (3-b) 전투 CA: 조합 하나의 분석값과 점수식
- `attack_analysis::analyze()` 는 공격자들을 임시로 옮겨 놓고 전투를 확률 계산해 다음을 채운다: `target_value`(대상 비용 × (1 + 경험치 비율)), `chance_to_kill`, `avg_losses`(공격자 비용 × 죽을 확률의 합, 레벨업 가능성만큼 차감), `avg_damage_inflicted`, `avg_damage_taken`, `resources_used`(투입 유닛 비용 합), `terrain_quality`(공격 자리에서 맞을 확률의 비용 가중 평균. 클수록 나쁜 자리), `alternative_terrain_quality`(공격하지 않고 갈 수 있는 가장 좋은 자리의 값), `leader_threat`(대상이 아군 지도자 옆에 있음), `uses_leader` — [attack.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/attack.cpp)
- `attack_analysis::rating(aggression)` 의 계산 순서(요약해 옮김. A = aggression) — [attack.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/attack.cpp):

```
A = aggression            (leader_threat이면 1.0, 지도자가 공격에 끼면 leader_aggression)
v = chance_to_kill * target_value - avg_losses * (1 - A)
if terrain_quality > alternative_terrain_quality:
    exposure = m * resources_used * (terrain_quality - alternative_terrain_quality)
               * vulnerability / max(0.01, support)      (m = caution, 지도자 사용 시 2.0)
    v -= exposure * (1 - A)
v += ((대상이 이미 입은 피해)/3 + avg_damage_inflicted - (1 - A) * avg_damage_taken) / 10
거부(-1): vulnerability > 50 이고 vulnerability > 2*support 이고 chance_to_kill < 0.02 이고 A < 0.75 이고
          최근 공격 지점 근처가 아닐 때(포위된 경우 일부 예외)
if !leader_threat and vulnerability*terrain_quality > 0 and support != 0:
    v *= support / (vulnerability * terrain_quality)
v /= (resources_used / 2) * (1 + terrain_quality)
if leader_threat: v *= 5
```

- `combat_phase::evaluate()` 는 모든 분석에 `rating(get_aggression())` 을 매겨 최고를 고르고, 최고 점수가 0보다 클 때만 CA 점수(100,000)를 돌려준다. 분석이 30,000개를 넘으면 여러 유닛 조합을 건너뛰며 표본만 본다(`skip_num = size/30000`, 단일 유닛 공격은 항상 봄) — [ca.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/ca.cpp)
- `combat_phase::execute()` 는 최고 조합의 **첫 번째 이동+공격 하나만** 실행한다. 나머지는 CA 루프가 다시 평가하면서 이어진다 — [ca.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/ca.cpp)

#### (3-c) 이동 목표(move_to_targets)와 goals
- 대상 종류는 적 지도자, 아군 지도자를 위협하는 적, 마을, `[goal]` 로 준 사용자 목표다. 기본 가치는 적 지도자 `leader_value`(기본 3), 마을 `village_value`(기본 1)이고, 가치가 2배면 자원과 이동 거리를 2배 쓴다고 설명한다 — [RCA AI 위키](https://wiki.wesnoth.org/RCA_AI)
- `rate_target()`: 이번 턴에 닿으면 비용 0 취급, 아니면 `가치 / 경로비용`. 지원(support) 대상은 `비용 ≤ 2×이동력` 일 때 ×10, 아니면 0. 정찰 유닛은 마을에 `scout_village_targeting` 배수, 경로 주변 적이 2 이상이면 그 수로 나누고 아니면 ×100 — [ca_move_to_targets.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/ca_move_to_targets.cpp)
- `choose_move()`: 유닛 하나를 잡아 최고 대상을 찾고, `simple_targeting` 이 꺼져 있으면 다른 모든 유닛도 그 대상에 대해 평가해 더 높은 유닛으로 바꾼다 — [ca_move_to_targets.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/ca_move_to_targets.cpp)
- 위험한 경로면 무리 짓기: `무리 전력 / max(적 전력, 0.01) > 0.5 + caution` 이면 무리로 전진(`move_group`), 아니면 근처에 집결 목표(가치 4배)를 만든다 — [ca_move_to_targets.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/ca_move_to_targets.cpp), [AiWML](https://wiki.wesnoth.org/AiWML)
- `should_retreat()`: `caution × 적 투사전력 × (1 + 노출) > 아군 투사전력` 이면 그 칸으로 전진하지 않는다(caution ≤ 0이면 항상 거짓). 노출 = 그 칸의 피격률 − 갈 수 있는 최선 칸의 피격률 — [ca_move_to_targets.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/ca_move_to_targets.cpp)
- 경로 비용: 점유된 칸은 비용 4배, 정찰 유닛만 "그 칸에 닿는 적 수 + 1" 배. ZOC 항은 이 파일에 없다 — [ca_move_to_targets.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/ca_move_to_targets.cpp)
- `find_targets` 는 각 목표 가치에 다른 목표들의 `가치/거리²` 를 더해, 목표가 몰린 곳을 더 높게 본다 — [src/ai/default/contexts.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/contexts.cpp)
- `[goal]` 종류: target, target_location, protect_location, protect_unit, lua_goal. 공통 키 `value`(기본 0), `protect_radius`(기본 20). goal은 move_to_targets에만 영향을 주고 공격 판단에는 영향이 없다 — [AiWML](https://wiki.wesnoth.org/AiWML)

#### (3-d) 그 밖의 CA
- 마을 CA는 "유닛↔마을 배정" 문제로 푼다. 한 유닛만 갈 수 있는 마을·마을 하나만 갈 수 있는 유닛을 먼저 확정하고, 남은 것은 순열 전수 탐색(큰 경우 `max_options = 8` 로 제한)으로 배정한다 — [ca.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/ca.cpp)
- 치유 CA는 피해 입은 유닛을 위협이 가장 적은 치유 마을로 보내되 `최선 취약도 × 지도자 벌점(2.0) < 체력` 일 때만 간다 — [ca.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/ca.cpp)
- Lua 후퇴(`retreat.lua`)의 문턱: `min_hp = retreat_factor × (지도자면 1.5) × (100 − 현재 칸 방어율)/50 × max_hp`, 중독이면 독 피해만큼 추가, 상한은 `max(max_hp − 10, max_hp/2)`. 목적지 점수는 `기본값 + 치유량² + 적 평가 − (100 − 방어율)/10` — [retreat.lua](https://raw.githubusercontent.com/wesnoth/wesnoth/master/data/ai/lua/retreat.lua)

#### (4) 여러 유닛의 순서·조합
- 전투는 "대상 하나 × 공격자 최대 5" 조합을 탐색하지만 실행은 한 수씩이고 매번 전체를 다시 평가한다. 대상이 다른 공격들 사이의 조합(누가 어느 적을 맡을지)은 탐색하지 않는다 — [aspect_attacks.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/aspect_attacks.cpp), [ca.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/ca.cpp)
- 유닛 순서는 CA 점수 순서로 정해진다(부상자 후퇴 → 독 → 모집 → 지도자 → 전투 → 치유 → 마을 → 목표 이동) — [ai_default_rca.cfg](https://raw.githubusercontent.com/wesnoth/wesnoth/master/data/ai/ais/ai_default_rca.cfg)

#### (5) 성향·난이도 매개변수(aspects)
- `aggression`(기본 0.4): 공격 점수의 음수 항(받는 피해·유닛 가치·노출)에 `(1 − aggression)` 을 곱한다. 1이면 손해를 무시, 0이면 내 유닛을 적 유닛만큼 아낀다. 1 초과는 권하지 않는다 — [AiWML](https://wiki.wesnoth.org/AiWML)
- `caution`(기본 0.25): 전투의 나쁜 지형 노출, 지도자의 목표 이동, 무리 짓기에 쓰인다. 0이면 노출을 무시하고 후퇴하지 않는다 — [AiWML](https://wiki.wesnoth.org/AiWML)
- `leader_aggression`(기본 −4.0): 지도자가 낀 공격에만 쓰는 aggression — [AiWML](https://wiki.wesnoth.org/AiWML)
- `leader_value`(기본 3), `village_value`(기본 1), `grouping`(offensive/defensive/no), `simple_targeting`, `retreat_factor`(기본 0.25), `retreat_enemy_weight`(기본 1.0), `avoid`(가지 않을 칸 필터), `attacks`(공격에 쓸 아군·노릴 적 필터), `passive_leader`, `leader_goal`(`max_risk` 기본 1 − caution) — [AiWML](https://wiki.wesnoth.org/AiWML)
- `attack_depth`(기본 5)는 1.15.0에서 제거된 것으로 문서화돼 있다(소스에는 상수 5로 남아 있음) — [AiWML](https://wiki.wesnoth.org/AiWML), [aspect_attacks.cpp](https://raw.githubusercontent.com/wesnoth/wesnoth/master/src/ai/default/aspect_attacks.cpp)

#### (6) Micro AI와 Lua로 AI 바꾸기, 문서 위치
- Micro AI는 `[micro_ai]` 태그(`side`, `ai_type`, `action=add|change|delete`)로 켠다. 종류: Goto, Return/Stationed/Zone Guardian, Coward, Healer Support, Lurkers, Assassin, Bottleneck Defense, Hang Out, Fast AI, Messenger Escort, Patrol, Protect Unit, Recruiting, Simple Attack, 동물류(Wolves, Big Animals, Forest Animals, Herding, Hunter, Swarm) — [Micro AIs 위키](https://wiki.wesnoth.org/Micro_AIs)
- Lua CA는 `evaluation`(점수 반환, 게임 상태를 바꾸면 안 됨)과 `execution` 함수를 가진 테이블이고, `[candidate_action] engine=lua` + `location=파일경로` 로 `main_loop` 에 넣는다. 예제 Return Guardian은 99,990/100,010을 돌려줘 기본 전투 CA(100,000) 바로 아래·위에 끼운다 — [Creating Custom AIs](https://wiki.wesnoth.org/Creating_Custom_AIs)
- 기본 CA 삭제·점수 변경은 `[modify_ai]`(경로 예: `stage[main_loop].candidate_action[combat]`)로 한다 — [Creating Custom AIs](https://wiki.wesnoth.org/Creating_Custom_AIs)
- 문서 색인: RCA AI, Experimental AI, Micro AIs, Creating Custom AIs, LuaAI, AiWML, Wesnoth AI Framework, Modifying AI Components, AI Recruitment, "Why Writing A Wesnoth AI Is Hard" 등이 한 페이지에 모여 있다. FormulaAI는 더는 관리되지 않는다고 적혀 있다 — [Wesnoth AI 색인](https://wiki.wesnoth.org/Wesnoth_AI)

#### 옮겨 쓸 점(추론)
- 평가식 항 구성(잡을 확률×대상 가치 − (1−공격성)×내 손실 − 노출 벌점, 마지막에 투입 자원으로 나눔)을 빔 탐색의 잎 평가에 그대로 대응시킬 수 있다. "공격성 = 내 손해 항의 할인율", "신중함 = 노출 벌점 계수·후퇴 문턱"이라는 두 축은 겁·돌격 프리셋의 수식 정의로 바로 쓸 수 있다.
- `power_projection` 식의 "칸별 적 투사전력 지도(취약도)와 아군 지원 지도"는 기믹 위험 지도와 같은 자리에 합칠 수 있는 형태다. "계획은 조합으로, 실행은 첫 수만 하고 다시 계획"하는 방식은 빔 탐색 결과를 의도 표시에 쓸 때의 재계획 기준으로 참고할 만하다.

### Inferences
- RCA의 "고정 점수 CA 사다리"는 역할 프리셋(치유 담당·수비 담당 등)을 평가식 가중치가 아니라 "행동 종류의 우선순위"로 표현하는 대안이다. Micro AI 목록은 그대로 역할 프리셋 후보 목록(지키는 자리로 돌아오기, 겁쟁이, 치유 지원, 잠복, 병목 수비)으로 읽을 수 있다.
- 전투 조합 탐색이 "대상별 독립"이라 대상 간 유닛 배분은 탐욕적이다. 이 점이 빔 탐색으로 한꺼번에 계획하는 쪽이 개선할 수 있는 지점이다.

### Gaps
- `rating()` 의 거부 조건 중 포위(`is_surrounded`) 예외의 정확한 논리와 `attack_close` 판정은 요약으로만 보았다. 원문 줄 대조가 필요하다.
- Micro AI 위키 문서는 길어서 앞 100,000자만 읽었다. Messenger Escort, Patrol, Protect Unit, Recruiting, Simple Attack의 매개변수는 미확인이다.
- LuaAI, Wesnoth AI Framework, Experimental AI, "Why Writing A Wesnoth AI Is Hard" 문서 본문은 열지 않았다(색인에서 존재만 확인).
- `data/ai/micro_ais/` 안의 개별 파일 이름은 미확인이다(폴더 존재만 확인).

## 2. Fire Emblem 계열 공개 구현(fireemblem8u, Lex Talionis, SRPG Studio)의 AI 구조

### Takeaway
GBA Fire Emblem 8 디컴파일은 "유닛 정렬 → 유닛마다 [회복/도주 → AI1 스크립트(행동) → AI2 스크립트(이동) → 특수 아이템] 순서로 첫 성공 행동 채택"이고, 공격 점수는 8개 항에 32행짜리 계수표(유닛의 AI 설정이 행을 고름)를 곱해 합산한다. Lex Talionis는 같은 계열을 파이썬으로 다시 만든 것으로, "행동 목록(behaviour) 순서 + (무기, 이동 칸, 대상) 전수 평가 + 공격 편향(offense_bias) 가중"이라는 더 읽기 쉬운 형태다. SRPG Studio는 상용 도구라 기본 스크립트 본문은 공개 저장소로 확인하지 못했고, 공식 API 문서와 공식 플러그인 목록만 확인했다.

### Cited Findings

#### 2-1. fireemblem8u (Fire Emblem: The Sacred Stones 디컴파일)

(1) 저장소·라이선스
- https://github.com/FireEmblemUniverse/fireemblem8u — Fire Emblem: The Sacred Stones (U) 의 디스어셈블리/디컴파일이고, 빌드하려면 사용자가 가진 ROM이 필요하다. LICENSE 파일이 보이지 않는다 — [저장소 첫 화면](https://github.com/FireEmblemUniverse/fireemblem8u)
- GitHub API 기준 license 값 null, 마지막 push 2026-11-17, 보관 아님, 별 241개 — [GitHub API](https://api.github.com/repos/FireEmblemUniverse/fireemblem8u)

(2) AI 파일
- `src/` 에 `cp_0803E2F4.c`, `cp_battle.c`, `cp_data.c`, `cp_decide.c`, `cp_order.c`, `cp_perform.c`, `cp_phase.c`, `cp_script.c`, `cp_staff.c`, `cp_utility.c`, `cpextra_80407F0.c` 가 있다 — [src 목록(GitHub API)](https://api.github.com/repos/FireEmblemUniverse/fireemblem8u/contents/src?ref=master)

(3) 의사결정
- 유닛별 결정 순서는 `sDecideFuncList`: `DecideHealOrEscape` → `DecideScriptA`(AI1) → `DecideScriptB`(AI2) → `DecideSpecialItems`. 앞 단계가 행동을 정하면(`gAiDecision.actionPerformed`) 멈춘다. 결정은 `AiSetDecision(xMove, yMove, actionId, targetId, itemSlot, xTarget, yTarget)` 으로 기록한다 — [cp_decide.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_decide.c)
- 스크립트는 명령 코드 표로 해석한다. 주요 명령: 조건 분기(00), 함수 호출(01), AI 교체(02), 확률 p%로 표준 행동(05), 제자리 표준 행동(07), 특정 병종만 공격(08), 지정 좌표로 이동(0C), 특정 캐릭터에게 이동(0D), 약탈(10), 안전한 곳으로 이동(11), 적에게 이동(12), 무작위 이동(16), 도주(17), 벽 공격(18), 지정 지형으로 이동(19/1A) — [cp_script.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_script.c)
- 확률 인자는 0~99 난수와 비교해 통과해야 행동한다(예: AI1 0x01은 80%, 0x02는 50%) — [cp_script.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_script.c), [cp_data.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_data.c)
- AI1 표(21종): 사거리 안 행동 100/80/50%, 제자리 행동 100/80/50%, 아무것도 안 함, 특정 캐릭터 제외·지정, HP 50% 이하 아군 치유, 자물쇠 따기·훔친 뒤 도주 등. AI2 표(19종): 적에게 이동, 움직이지 않음, 약탈 후 추격/도주, 두 턴 안에 닿을 때만 추격, 무작위 이동, 특정 캐릭터에게 이동, 도주, 지정 지형으로 이동, 벽 공격, 지정 구역 수비, 한 턴 기다린 뒤 추격 — [cp_data.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_data.c)
- 공격 후보 열거(`AiAttemptOffensiveAction`): 무기 슬롯마다 × 적 유닛마다 → 그 무기 사거리로 대상을 칠 수 있는 칸 지도(`AiFillReversedAttackRangeMap`) → 이동 가능하고 비어 있는 칸 중 자리 점수 최고 칸(`AiSimulateBestBattleAgainstTarget`) → 전투 모의(`BattleGenerateSimulation`) → `AiComputeCombatScore`. 최고 점수 후보를 `>=` 로 갱신한다 — [cp_battle.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_battle.c)
- 자리 점수(`AiGetCombatPositionScore`) = (대상 무기가 그 칸에 닿지 않으면 +50) + 지형 보너스(회피·방어·마방) + 주변 아군 1명당 +5·적 1명당 −5 − 이동 비용 − 위험 지도 값/8 — [cp_battle.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_battle.c)
- 전투 점수(`AiComputeCombatScore`)의 항 — [cp_battle.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_battle.c):
  - 더하는 항: 준 피해(처치면 고정 50, 아니면 `(공격 − 방어) × 명중률 / 100 × 계수`, 상한 40) / 대상 저체력 `(20 − 대상 HP) × 계수` / 주변 아군(거리별 `4 − 거리` 합 × 계수, 상한 10) / 대상 병종 등급 보너스 × 계수(상한 20) / 턴 수 × 계수
  - 빼는 항: 받는 피해(같은 식, 상한 40. 대상이 무기가 없으면 오히려 +10) / 위험(자리의 위험 지도 값/8 × 계수, 상한 20) / 자기 저체력 `(20 − 자기 HP) × 계수`
  - 합이 음수면 0, 0이 아니면 ×40. 0이면 준 피해 항만 쓴다
- 계수표 `gAiCombatScoreCoefficientTable` 은 32행이고 유닛의 `ai_config` 가 행(`combatWeightTableId`)을 고른다. 예: [0] = (준 피해 2, 나머지 1) / [1] = (1,2,2,2,0,0,0,0)으로 받는 피해·위험·자기 체력을 무시 / [14] = (2,1,0,0,0,2,0,1)로 받는 피해 2배 / [4] = (1,0,0,0,2,0,0,0)으로 턴 수 강조. 행마다 병종 등급 보너스 배열이 따로 있다(특정 병종에 40~80을 주는 행 존재) — [cp_data.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_data.c), [cp_decide.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_decide.c)
- 위험 지도(`AiFillDangerMap`): 적 유닛마다 "이동+사거리"로 닿는 모든 칸에 `(유닛 힘 + 무기 위력) >> 1` 을 더한다. 진영 턴에 한 번만 만든다. `AiCheckDangerAt` 은 칸 값이 문턱 이하일 때만 통과시킨다 — [cp_0803E2F4.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_0803E2F4.c)
- 회복 모드(`AiUpdateGetUnitIsHealing`): HP%가 진입 문턱 아래로 내려가면 켜지고 이탈 문턱 이상이면 꺼진다(이력 있는 두 문턱). 문턱은 `ai_config` 의 비트로 `gAI3HealingThresholdTable` 에서 읽는다 — [cp_0803E2F4.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_0803E2F4.c)
- 먼 대상 접근(`AiTryMoveTowards`): 대상까지 거리 지도에서 값이 가장 작은 도달 가능 칸을 고르되 `AiCheckDangerAt(x, y, maxDanger)` 를 통과해야 한다. 가장 안전한 칸 찾기(`AiFindSafestReachableLocation`)는 위험 지도 값이 최소인 도달 칸이다 — [cp_utility.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_utility.c)

(4) 여러 유닛
- `BuildAiUnitList` → `SortAiUnitList`(우선값 오름차순 버블 정렬) 뒤 한 유닛씩 차례로 결정·실행한다(유닛별 탐욕). 우선값 = 이동력 + (지휘관 ID << 8) + 종류값(근접 무기만 20, 원거리 무기 40, 도둑 60, 지팡이 72, 지휘관/로드/무기 없음 87). 춤꾼은 `이동력 − 149` 로 맨 앞 — [cp_order.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_order.c)
- 유닛 사이의 협동은 탐색이 아니라 "주변 아군" 점수 항과 공용 위험 지도로만 반영된다 — [cp_battle.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_battle.c)

(5) 성향 매개변수
- 유닛 데이터의 AI1(행동 스크립트), AI2(이동 스크립트), `ai_config`(전투 계수표 행 + 회복 문턱) 세 가지다 — [cp_utility.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_utility.c), [cp_decide.c](https://raw.githubusercontent.com/FireEmblemUniverse/fireemblem8u/master/src/cp_decide.c)

(6) 문서
- FEUniverse 포럼 "[FE8] The Official AI Documentation Thread"(Crazycolorz5, 2014-09-17)가 AI1 0x00~0x14, AI2 0x00~0x12 값의 의미를 표로 정리한다(FE7 문서와 같이 읽게 돼 있음). AI3·AI4의 문턱·가중치 표는 이 글에 없다 — [FEUniverse FE8 AI 문서](https://feuniverse.us/t/fe8-the-official-ai-documentation-thread/483)

옮겨 쓸 점(추론)
- "계수표의 행 = 성향 프리셋" 구조가 그대로 쓸 만하다. 항 8개에 0~2 정수 계수만 바꿔 성격을 나누고, 항마다 상한(40·20·10)을 둬서 한 항이 판정을 지배하지 못하게 한 점을 평가식 설계에 참고한다.
- 위험 지도 "적마다 (이동+사거리) 칸에 (힘+위력)/2 누적"은 기믹 위험을 같은 격자에 더해 넣기 쉬운 형태이고, 회복 모드의 진입/이탈 두 문턱은 겁 프리셋의 도망 판정이 턴마다 뒤집히지 않게 하는 방법이다.
- 주의: 라이선스가 없고 상용 게임의 디컴파일이므로 코드는 가져오지 않고 구조·수식의 아이디어만 참고한다.

#### 2-2. Lex Talionis (lt-maker, 파이썬 Fire Emblem 엔진)

(1) 저장소·라이선스
- https://gitlab.com/rainlash/lt-maker — MIT License, 2019-08-12 생성, 커밋 6,797개 — [GitLab 프로젝트 화면](https://gitlab.com/rainlash/lt-maker)
- 마지막 활동 2026-12-02, 기본 브랜치 master — [GitLab API](https://gitlab.com/api/v4/projects/rainlash%2Flt-maker)

(2) AI 파일
- `app/engine/ai_controller.py` 에 `AIController`, `PrimaryAI`, `SecondaryAI` 가 있다 — [ai_controller.py](https://gitlab.com/rainlash/lt-maker/-/raw/master/app/engine/ai_controller.py)

(3) 의사결정
- AI 프리팹은 behaviour 목록이고, `think()` 가 상태 기계(Init → Primary → Secondary → Done)로 목록을 위에서부터 시도한다. 행동 종류: Attack, Support, Steal(→ PrimaryAI), Interact, Move_to(→ SecondaryAI), Move_away_from(→ `smart_retreat`) — [ai_controller.py](https://gitlab.com/rainlash/lt-maker/-/raw/master/app/engine/ai_controller.py)
- PrimaryAI는 (아이템, 대상, 공격 가능 칸) 조합을 전부 돌며 점수를 매긴다. 유효 대상이 10개를 넘으면 칸은 "적에게서 가장 먼 칸" 하나만 본다. 점수 초기값이 0이라 양수만 채택된다 — [ai_controller.py](https://gitlab.com/rainlash/lt-maker/-/raw/master/app/engine/ai_controller.py)
- `default_priority` 의 항: 치사율(피해/HP), 명중, 치명, 반격 피해·반격 명중(반격 불가면 ×0.3), 공격 횟수, 선제 처치(first_strike). 공격 항 = 처치 확실이면 3, 아니면 `치사율 × 명중 × 횟수` + 치명 보정. 방어 항 = `1 − 반격 피해 × 반격 명중 × (1 − first_strike)`. 거리 항 = `(이동력 − 원위치에서 거리)/이동력`, 가중 0.0001 — [ai_controller.py](https://gitlab.com/rainlash/lt-maker/-/raw/master/app/engine/ai_controller.py)
- 가중: `offense_weight = offense_bias / (offense_bias + 1)`, `defense_weight = 1 − offense_weight`. `offense_bias` 는 AI 프리팹 값이다 — [ai_controller.py](https://gitlab.com/rainlash/lt-maker/-/raw/master/app/engine/ai_controller.py)
- 범위 공격의 부수 대상은 적이면 가산, 아군이면 감산한다 — [ai_controller.py](https://gitlab.com/rainlash/lt-maker/-/raw/master/app/engine/ai_controller.py)
- SecondaryAI(이번 턴에 못 닿는 대상으로 접근): 거리 항 `1 − ln(거리)/4`(가중 60), 공격 대상이면 피해 항(15)·상태이상 항(10)·대상 약함 항(15), 지원이면 잃은 HP 비율(100). 적을 피해 가는 A* 경로를 먼저 찾고, 없으면 적을 통과하는 경로를 막힌 곳 앞까지 자른다 — [ai_controller.py](https://gitlab.com/rainlash/lt-maker/-/raw/master/app/engine/ai_controller.py)
- `view_range` 부호값: −4 제한 없음, −3 두 번 이동 범위, −2 한 번 이동 범위(공격류는 PrimaryAI만), −1 제자리 수비, 그 밖은 칸 수 — [ai_controller.py](https://gitlab.com/rainlash/lt-maker/-/raw/master/app/engine/ai_controller.py)
- 계산은 프레임당 `FRAMERATE/2` 시간까지만 쓰고 다음 프레임에 이어서 한다(시간 분할) — [ai_controller.py](https://gitlab.com/rainlash/lt-maker/-/raw/master/app/engine/ai_controller.py)

(4) 여러 유닛
- 유닛 하나씩 처리한다. AI 그룹에 속한 유닛이 대상을 찾으면 그룹을 깨워 같이 움직이게 한다(그룹이 활성화되면 view_range가 넓어짐) — [ai_controller.py](https://gitlab.com/rainlash/lt-maker/-/raw/master/app/engine/ai_controller.py)

(5) 성향 매개변수
- behaviour 목록의 순서(겹쳐 쌓기), `target`·`target_spec`(태그·병종·이름·진영 등 필터)과 `invert_targeting`, `view_range`, `condition`, `offense_bias` — [ai_controller.py](https://gitlab.com/rainlash/lt-maker/-/raw/master/app/engine/ai_controller.py)

(6) 문서
- 공식 문서(Read the Docs)의 AI Editor 쪽이 behaviour 겹쳐 쌓기를 예제로 설명한다. "특정 한 명을 미워하는" AI를 [사거리 안에 그 대상이면 공격 → 사거리 안의 다른 적 공격 → 그 대상 또는 가장 가까운 적에게 이동] 순서로 쌓는 예와, 자유 이동용 Roam AI(Move To, Move Away From, Wait, Interact) 예가 있다 — [AI Editor 문서](https://lt-maker.readthedocs.io/en/latest/source/editors/database-editors/AI-Editor.html)
- 문서 목차에 AI Groups(Level Editor 절)도 있다 — [문서 목차](https://lt-maker.readthedocs.io/en/latest/)

옮겨 쓸 점(추론)
- `offense_bias → offense_weight = b/(b+1)` 는 공격/방어 두 항의 비율을 숫자 하나로 조절하는 간단한 프리셋 매개변수다(돌격은 크게, 겁은 작게).
- "이번 턴에 닿는 후보는 전수 평가, 못 닿으면 별도 평가식으로 접근 대상 고르기"의 두 단계 분리와, 대상이 많을 때 칸 후보를 줄이는 가지치기 규칙은 빔 탐색의 후보 생성 단계에 그대로 쓸 수 있다. MIT라 코드 참고에 제약이 적다.

#### 2-3. SRPG Studio

- 공식 사이트가 "SRPG Studio Script Reference"(스크립트 API 문서)를 제공한다. `pattern` 절에 `AIPattern`, `ApproachPatternInfo`, `MovePatternInfo`, `WaitPatternInfo` 가 있다(접근형·이동형·대기형 AI 패턴에 대응하는 이름) — [공식 영어 사이트](https://srpgstudio.com/english/), [Script Reference](https://srpgstudio.com/english/api/index.html)
- 공식 플러그인 목록에 "적 AI를 커스터마이즈하는 플러그인" 분류가 있고, `ai-movepointvisible.js`, `ai-combinationselector.js`(적 AI의 일부 판정 처리 줄이기), `ai-multiplegoals.js`(이동형 적 AI에 목표 지점 여러 개), `ai-scoredisabled.js`(발동률 100% 공격 무효 스킬을 가진 유닛을 공격하지 않게), `ai-scorermovepoint`(현재 위치에서 가장 가까운 유닛을 우선 공격)가 실려 있다. 같은 쪽에 메서드 덮어쓰기(override), Script 폴더 구조, Plugin 폴더 설명 문서 링크가 있다 — [공식 Plugin 목록](https://srpgstudio.com/developer/)
- 사이트는 Steam 출시 소프트웨어라고 소개한다(라이선스 표기는 그 쪽에서 확인 못 함) — [공식 영어 사이트](https://srpgstudio.com/english/)

옮겨 쓸 점(추론)
- 플러그인 파일 이름에서 "조합 선택기(combination selector)"와 "점수기(scorer)"가 분리된 구조임을 알 수 있다. 후보 조합 생성과 점수 계산을 다른 객체로 나누는 구성은 빔 탐색 구현에서도 같은 경계로 나누기 좋다. 본문 미확인이라 세부는 참고 수준이다.

### Inferences
- FE8과 Lex Talionis 모두 "유닛별 순차 결정"이고 여러 유닛의 조합 탐색이 없다. 협동처럼 보이는 것은 정렬 순서(근접 → 원거리 → 지팡이 → 지휘관)와 주변 아군 점수 항에서 나온다. 빔 탐색으로 한꺼번에 계획하는 AI와 비교할 "유닛별 탐욕" 기준선으로 적합하다.
- FE8의 "AI1(무엇을 할지) × AI2(어떻게 움직일지) × 계수표 행(무엇을 중시할지)" 3축 분리는 성향 프리셋을 조합식으로 늘리는 방법이다.

### Gaps
- FE8의 `gAI3HealingThresholdTable` 실제 값(진입/이탈 HP%)은 읽은 파일에 없어 미확인이다. 전투 점수의 마지막 "×40" 처리와 병종 등급(`AiGetClassRank`) 정의도 원문 대조가 필요하다.
- `cp_perform.c`, `cp_phase.c`, `cp_staff.c`, `cpextra_80407F0.c` 본문은 열지 않았다.
- FE6 디컴파일 등 다른 GBA FE 디컴파일 저장소는 조사하지 않았다(미확인). FE7 AI 문서 스레드(https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348)는 검색 요약만 보았다.
- Lex Talionis에서 AI 유닛들의 행동 순서를 정하는 코드 위치, `utils.process_terms` 의 정확한 정의(가중 평균인지 합인지)는 미확인이다(`app/engine/ai_state.py`, `app/engine/utils.py` 경로는 404였다).
- SRPG Studio 기본 스크립트(점수기·조합 수집기) 본문과 그 파일 경로는 공개 웹에서 확인하지 못했다. 커뮤니티 플러그인 저장소도 AI 관련 항목을 확인하지 못했다(한 사이트는 404).

## 3. X-COM 계열과 그 밖의 공개 턴제 전술 게임 AI

### Takeaway
OpenXcom은 유닛마다 순찰·매복·전투·도주 네 모드의 "odds"를 체력·공격성·목격자 수로 곱셈 보정한 뒤 **가중 무작위 추첨**으로 모드를 고르고, 모드별로 칸 점수를 매긴다. UFO: Alien Invasion은 "도달 가능한 모든 칸 × 사격 방식"을 `SCORE_*` 상수 합으로 평가하는 가장 단순한 칸 점수형이다. Advance Wars 계열 Commander Wars는 "점령 → 사격 → 수리 → 이동 → 수송 → 생산"의 단계 파이프라인에 자금 환산 피해 점수와 수십 개의 ini 가중치를 쓰고, Tanks of Freedom은 모든 유닛의 행동을 한 풀에 모아 최고 점수 하나씩 실행한다.

### Cited Findings

#### 3-1. OpenXcom

(1) 저장소·라이선스
- https://github.com/OpenXcom/OpenXcom — GPL-3.0, 마지막 push 2026-09-28, 보관 아님, 별 2,262개 — [GitHub API](https://api.github.com/repos/OpenXcom/OpenXcom)
- `AIModule.cpp` 머리말: "Copyright 2010-2016 OpenXcom Developers", GPL v3 이상 — [AIModule.cpp(blob)](https://github.com/OpenXcom/OpenXcom/blob/master/src/Battlescape/AIModule.cpp)

(2) AI 파일
- `src/Battlescape/AIModule.cpp` — [AIModule.cpp(raw)](https://raw.githubusercontent.com/OpenXcom/OpenXcom/master/src/Battlescape/AIModule.cpp)

(3) 의사결정
- 모드는 `AI_PATROL`, `AI_AMBUSH`, `AI_COMBAT`, `AI_ESCAPE` 네 가지다. `think()` 는 모드별 조건(순찰 중 적 발견 또는 10% 확률, 목격자 3명 이상, 체력 2/3 미만 등)에서 `evaluateAIMode()` 로 다시 고른다 — [AIModule.cpp(blob)](https://github.com/OpenXcom/OpenXcom/blob/master/src/Battlescape/AIModule.cpp)
- `evaluateAIMode()` 초기값: escape 15(근접형 12, TU가 절반 넘게 남은 적대 유닛 5), ambush 12, combat 20, patrol 30(적이 보이면 15). 현재 모드는 ×1.1 — [AIModule.cpp(raw)](https://raw.githubusercontent.com/OpenXcom/OpenXcom/master/src/Battlescape/AIModule.cpp)
- 체력 보정: 1/3 미만이면 escape ×1.7, combat ×0.6, ambush ×0.75 / 2/3 미만이면 escape ×1.4, combat ×0.8, ambush ×0.8 / 만피 미만이면 escape ×1.1 — [AIModule.cpp(raw)](https://raw.githubusercontent.com/OpenXcom/OpenXcom/master/src/Battlescape/AIModule.cpp)
- 공격성 보정: 0이면 escape ×1.4, combat ×0.7 / 1이면 ambush ×1.1 / 2이면 combat ×1.4, escape ×0.7 / 그 밖은 combat × clamp(1.2 + a/10, 0.1, 2.0), escape × clamp(0.9 − a/10, 0.1, 2.0) — [AIModule.cpp(raw)](https://raw.githubusercontent.com/OpenXcom/OpenXcom/master/src/Battlescape/AIModule.cpp)
- 목격자(나를 보는 적) 수가 있으면 escape·combat을 목격자 수에 비례해 키우고, 보이는 적 수로 combat을 키운다. 최종 선택은 네 값의 합에 대한 무작위 추첨이다(최댓값 선택이 아님) — [AIModule.cpp(raw)](https://raw.githubusercontent.com/OpenXcom/OpenXcom/master/src/Battlescape/AIModule.cpp)
- 도주 칸 점수(`setupEscape`): 최대 150회 후보를 뽑아, 목표에서 멀어지는 칸당 10, 새 목격자 1명당 −10, 불 −40, 위험 칸 −100, 제자리 선호 +15. 100을 넘으면 조기 종료 — [AIModule.cpp(blob)](https://github.com/OpenXcom/OpenXcom/blob/master/src/Battlescape/AIModule.cpp)
- 매복 칸(`setupAmbush`): 대상 시야 밖이고 대상이 올 수 있는 칸. 점수 = 100 − TU 비용, 엄폐 +25, 80을 넘으면 조기 종료 — [AIModule.cpp(blob)](https://github.com/OpenXcom/OpenXcom/blob/master/src/Battlescape/AIModule.cpp)
- 사격 위치(`findFirePoint`): 점수 = 100 − 목격자 수×10 + 남는 TU + (대상 시야각 밖이면 10). 70을 넘어야 채택, 125를 넘으면 조기 종료 — [AIModule.cpp(raw)](https://raw.githubusercontent.com/OpenXcom/OpenXcom/master/src/Battlescape/AIModule.cpp)
- 사격 방식(`selectFireMethod`)은 거리 규칙이다: 4칸 미만 연사, 12칸 초과 조준, 그 밖은 속사 우선 — [AIModule.cpp(raw)](https://raw.githubusercontent.com/OpenXcom/OpenXcom/master/src/Battlescape/AIModule.cpp)
- 폭발물(`explosiveEfficacy`): 사기에서 계산한 "절박함"과 범위 안 적 수(+1씩)·아군 수(−2씩)로 효용을 계산한다 — [AIModule.cpp(raw)](https://raw.githubusercontent.com/OpenXcom/OpenXcom/master/src/Battlescape/AIModule.cpp)

(4) 여러 유닛: 유닛마다 독립으로 생각한다(이 파일에서 유닛 간 조합 탐색은 보이지 않음) — [AIModule.cpp(raw)](https://raw.githubusercontent.com/OpenXcom/OpenXcom/master/src/Battlescape/AIModule.cpp)

(5) 성향: 유닛의 aggression(0/1/2/그 이상)과 intelligence(적을 본 지 몇 턴까지 기억하는지) — [AIModule.cpp(raw)](https://raw.githubusercontent.com/OpenXcom/OpenXcom/master/src/Battlescape/AIModule.cpp)

(6) 문서: 이 AI를 설명하는 공식 위키 문서는 찾지 못했다(Gaps 참조).

옮겨 쓸 점(추론)
- "모드별 odds에 상황 보정을 곱한 뒤 추첨"은 성향 프리셋을 확률적으로 섞는 방법이다. 결정적 빔 탐색 위에 "이번 턴의 태도(공격/매복/후퇴)"를 먼저 추첨해 평가 가중치 묶음을 바꾸는 식으로 옮길 수 있다. 현재 모드 ×1.1(관성)은 의도 표시가 턴마다 흔들리지 않게 하는 장치로도 쓸 만하다.
- "목격자 수"를 칸 점수의 벌점으로 쓰는 것은 겁 프리셋의 "덜 보이는 칸 선호"로 바로 옮길 수 있다.

#### 3-2. Brutal-OXCE (OpenXcom Extended의 AI 강화 포크)

- https://github.com/Xilmi/OpenXcom — GPL-3.0, MeridianOXC/OpenXcom의 포크, 기본 브랜치 oxce-plus, 마지막 push 2026-11-15 — [GitHub API](https://api.github.com/repos/Xilmi/OpenXcom)
- 같은 경로 `src/Battlescape/AIModule.cpp` 에 `brutalThink()` 가 추가돼 있고, 유닛이 brutal이면 `think()` 가 이를 부른다 — [AIModule.cpp(oxce-plus)](https://raw.githubusercontent.com/Xilmi/OpenXcom/oxce-plus/src/Battlescape/AIModule.cpp)
- 행동 순서 조정: 자기보다 갈 수 있는 칸이 많은 AI 아군이 있으면 `BA_WAIT` 로 차례를 넘긴다(문간에 있는 아군 우선) — [AIModule.cpp(oxce-plus)](https://raw.githubusercontent.com/Xilmi/OpenXcom/oxce-plus/src/Battlescape/AIModule.cpp)
- 칸마다 여러 점수를 따로 계산한다: `attackScore`(= 남는 TU × 최고 피해, 근접 위협·불·위험 칸이면 절반), `directPeakScore`, `indirectPeakScore`, `greatCoverScore`/`goodCoverScore`/`okayCoverScore`(= 100/이동 거리 또는 100/발견 위협), `fallbackScore`(= 100/이동 거리). 아군이 뭉치는 것을 피하는 보정과 시체가 보이는 칸 회피 보정이 공통으로 곱해진다 — [AIModule.cpp(oxce-plus)](https://raw.githubusercontent.com/Xilmi/OpenXcom/oxce-plus/src/Battlescape/AIModule.cpp)
- 최종 선택은 점수 종류의 고정 우선순위다: 공격 가능 칸 → 직접 엿보기 → (돌격 모드면) 대체 칸 → 엿보기 보존 → 좋은 엄폐(상·중·하) → 대체 칸 — [AIModule.cpp(oxce-plus)](https://raw.githubusercontent.com/Xilmi/OpenXcom/oxce-plus/src/Battlescape/AIModule.cpp)
- 보이지 않는 적의 위치를 마지막 목격 칸·연기·어둠으로 추정한다. `aiCheatMode()` 값에 따라 실제 위치를 쓸지 정한다 — [AIModule.cpp(oxce-plus)](https://raw.githubusercontent.com/Xilmi/OpenXcom/oxce-plus/src/Battlescape/AIModule.cpp)
- 개발 스레드가 OpenXcom 포럼에 있다(검색 요약만) — [Brutal-OXCE 스레드](https://openxcom.org/forum/index.php/topic,10967.0.html)

옮겨 쓸 점(추론)
- "점수 종류별 최고 칸을 따로 구하고, 종류 사이에는 고정 우선순위"는 단일 가중합이 섞기 어려운 목적(공격·정찰·엄폐)을 다루는 방법이다. 빔 평가식에서 항 사이 단위가 안 맞을 때 사전식(lexicographic) 비교로 바꾸는 근거가 된다. "남는 행동력 × 최고 피해"는 기회 프리셋의 공격 칸 점수로 간단히 쓸 수 있다.

#### 3-3. UFO: Alien Invasion

(1) 저장소·라이선스
- https://github.com/ufoai/ufoai — GPL-2.0, 마지막 push 2025-03-24, 보관 아님 — [GitHub API](https://api.github.com/repos/ufoai/ufoai)
- `g_ai.cpp` 머리말: 저작권 2002–2025, GPL v2 이상 — [g_ai.cpp](https://raw.githubusercontent.com/ufoai/ufoai/master/src/game/g_ai.cpp)

(2) AI 파일: `src/game/g_ai.cpp` — [g_ai.cpp](https://raw.githubusercontent.com/ufoai/ufoai/master/src/game/g_ai.cpp)

(3) 의사결정
- `AI_PrepBestAction` 이 이동표를 만든 뒤 탐색 범위의 도달 가능한 모든 칸을 평가(전투원/민간인/공황 평가 함수 중 하나)해 최고 점수 칸을 고른다 — [g_ai.cpp](https://raw.githubusercontent.com/ufoai/ufoai/master/src/game/g_ai.cpp)
- `AI_FighterCalcActionScore`(칸 하나의 점수): 보이는 적 × 사격 방식마다 `AI_FindBestFiredef` 로 기대 피해를 구한다. 기대 피해는 10회 모의 사격 평균 × 가능한 발수이고, 대상 HP의 125%로 자른 뒤 `SCORE_DAMAGE(100)/HP` 로 환산한다. 처치 가능하면 `SCORE_KILL` +30(경계 사격 중인 대상이면 +30 더), 민간인·기절 대상은 ×0.25, 대상 HP의 10% 미만 피해는 버린다 — [g_ai.cpp](https://raw.githubusercontent.com/ufoai/ufoai/master/src/game/g_ai.cpp)
- 같은 함수의 나머지 항: 사격 TU 차감, 위험 지형 −500(`SCORE_NOSAFE_POSITION_PENALTY`), 숨을 필요가 없거나 숨을 곳을 찾으면 +60(`SCORE_HIDE`), 접근 최대 +20(`SCORE_CLOSE_IN`), 무작위 최대 +10(`SCORE_RANDOM`), 아군이 128유닛 안에 있으면 1명당 −100(`SCORE_HERDING_PENALTY`), 임무 목표 가산(50·60·25) — [g_ai.cpp](https://raw.githubusercontent.com/ufoai/ufoai/master/src/game/g_ai.cpp)
- `AI_HideNeeded`: 사기가 용감 기준 이하이거나 적 무기가 내 HP의 1/3 이상을 줄 수 있고, 적이 나를 보거나 사선이 있으면 숨어야 한다고 본다. `AI_FindHidingLocation` 은 남은 TU 안에서 적 시야·사선 밖 칸 중 TU가 가장 많이 남는 칸 — [g_ai.cpp](https://raw.githubusercontent.com/ufoai/ufoai/master/src/game/g_ai.cpp)
- 분노(rage) 상태면 숨기·뭉침 벌점을 끄고 `발수 × SCORE_RAGE(40)` 를 더한다 — [g_ai.cpp](https://raw.githubusercontent.com/ufoai/ufoai/master/src/game/g_ai.cpp)

(4) 여러 유닛: `AI_PlayerRun` 이 살아 있는 유닛을 하나씩 돌린다(유닛별 탐욕). 뭉침 벌점이 유일한 유닛 간 항이다 — [g_ai.cpp](https://raw.githubusercontent.com/ufoai/ufoai/master/src/game/g_ai.cpp)

(5) 성향: 파일 머리의 `SCORE_*` 상수 묶음과 사기 상태(용감·공황·분노)에 따른 평가 함수 교체 — [g_ai.cpp](https://raw.githubusercontent.com/ufoai/ufoai/master/src/game/g_ai.cpp)

(6) 문서: `g_ailua` 변수가 켜지면 Lua 훅(`AIL_ActorThink`, `AIL_TeamThink`)으로 넘긴다. 프로젝트 위키 "Combat AI" 문서(https://ufoai.org/wiki/Combat_AI)는 403으로 열지 못했다 — [g_ai.cpp](https://raw.githubusercontent.com/ufoai/ufoai/master/src/game/g_ai.cpp)

옮겨 쓸 점(추론)
- "칸 하나의 점수 = 최선 공격 기대값 − 행동력 비용 + 숨기 보너스 + 접근 보너스 − 뭉침 벌점 − 위험 지형 벌점" 구성은 유닛 한 명의 (이동, 공격) 후보 점수식 뼈대로 그대로 쓸 수 있다. 위험 지형 −500처럼 "절대 가지 않을 칸"을 큰 상수 벌점으로 처리하는 방식은 기믹 위험 예측을 평가식에 넣는 가장 단순한 형태다.
- 사기 상태로 평가 함수 자체를 바꾸는 것(평상/공황/분노)은 겁·돌격 프리셋 전환의 선례다.

#### 3-4. Commander Wars (Advance Wars 계열)

(1) 저장소·라이선스: https://github.com/Robosturm/Commander_Wars — GitHub API 기준 LGPL-3.0, 마지막 push 2026-11-18, 보관 아님, 별 308개. 최신 릴리스 표기는 Beta 40 — [GitHub API](https://api.github.com/repos/Robosturm/Commander_Wars), [저장소 첫 화면](https://github.com/Robosturm/Commander_Wars)

(2) AI 파일: `ai/` 에 `coreai.cpp`, `coreai_predefinedai.cpp`, `veryeasyai.cpp`, `normalai.cpp`, `proxyai.cpp`, `dummyai.cpp`, `influencefrontmap.cpp`, `islandmap.cpp`, `targetedunitpathfindingsystem.cpp`, `capturebuildingselector.cpp`, `transporterselector.cpp`, 폴더 `decisiontree`, `heavyai`, `productionSystem`, `training` 이 있다 — [ai 폴더 목록](https://github.com/Robosturm/Commander_Wars/tree/master/ai)

(3) 의사결정(`NormalAi`)
- `performActionSteps` 의 단계 순서: CO 유닛 생산 → 특수 유닛 이동 → 건물 점령 → 지원 이동 → 간접 사격 → 직접 사격 → 수리 → 보급 → 목표로 이동(직접 → 간접) → 탑승 → 수송 이동 → (한 번 더 반복) → 생산 — [normalai.cpp](https://raw.githubusercontent.com/Robosturm/Commander_Wars/master/ai/normalai.cpp)
- 공격 점수는 자금 환산 피해다. 간접 공격자면 `OwnIndirectAttackValue`(기본 2.0) 배, 처치면 `EnemyKillBonus`(2.0) 배, 대상이 간접 유닛이면 `EnemyIndirectBonus`(3.0) 배, 생산 건물 위에서 쏘면 `OwnProdctionMalus`(5000) 차감. 여기서 반격 피해(`EnemyCounterDamageMultiplier` 10, `NotAttackableDamage` 25 미만 무시)를 뺀다. `MinAttackFunds`·`MinHpDamage` 문턱을 넘어야 하고 동점은 지형 방어로 가른다 — [normalai.cpp](https://raw.githubusercontent.com/Robosturm/Commander_Wars/master/ai/normalai.cpp)
- 이동은 `TargetedUnitPathFindingSystem` 으로 목표(점령·수송·공격·수리 대상)까지 경로를 찾고, 경로 위에서 예상 피해가 `MinMovementDamage`(0.3) × 유닛 가격 이하인 칸을 고른다. 없으면 `moveToSafety` — [normalai.cpp](https://raw.githubusercontent.com/Robosturm/Commander_Wars/master/ai/normalai.cpp)

(4) 여러 유닛: 유닛 목록을 "적에게서 먼 유닛 먼저"(`sortUnitsFarFromEnemyFirst`)로 정렬하고 단계마다 유닛을 한 번씩 처리한다. 반격 피해 계산에서 여러 아군이 함께 노출되면 피해를 줄여 본다 — [normalai.cpp](https://raw.githubusercontent.com/Robosturm/Commander_Wars/master/ai/normalai.cpp)

(5) 성향: ini 파일(`normal/<설정 파일>`)에서 읽는 가중치 표. 일반(MinMovementDamage 0.3, MinSuicideDamage 0.75, OwnUnitValue 2.0 등), 이동(LockedUnitHp 4.0, NoMoveAttackHp 3.5, InfluenceUnitRange 1.75), 공격(위 항목들, InfluenceMultiplier 2.0), 수리(MinUnitHealth 3.0, MaxUnitHealth 7.0), 생산 묶음으로 나뉜다 — [normalai.cpp](https://raw.githubusercontent.com/Robosturm/Commander_Wars/master/ai/normalai.cpp)

(6) 문서: AI를 설명하는 위키·문서는 저장소 첫 화면에서 찾지 못했다 — [저장소 첫 화면](https://github.com/Robosturm/Commander_Wars)

옮겨 쓸 점(추론)
- 피해를 "자금(유닛 가치)"으로 환산해 준 피해와 받은 피해를 같은 단위로 빼는 것은 평가식 항의 단위를 맞추는 깔끔한 방법이다. 가중치를 전부 외부 설정 파일의 이름 붙은 값으로 뺀 구조는 프리셋 파일 설계의 선례다.
- "적에게서 먼 유닛 먼저 움직이기"는 앞 유닛이 길을 막는 문제를 줄이는 순서 규칙으로, 빔 탐색의 유닛 순서 휴리스틱 후보다.

#### 3-5. Tanks of Freedom

(1) 저장소·라이선스: https://github.com/w84death/Tanks-of-Freedom — README는 코드와 그래픽이 MIT(Copyright 2015 P1X), 음악은 CC BY-SA 4.0이라고 적는다. Godot 2.1용이고 더는 개발하지 않으며 후속작 저장소(P1X-in/Tanks-of-Freedom-3-D)를 안내한다. 마지막 push 2025-02-03 — [README](https://raw.githubusercontent.com/w84death/Tanks-of-Freedom/master/README.md), [GitHub API](https://api.github.com/repos/w84death/Tanks-of-Freedom)

(2) AI 파일: `scripts/ai/ai.gd`, `scripts/ai/a_star.gd`, `scripts/ai/perform.gd`, `scripts/ai/actions/collector.gd`, `scripts/ai/actions/egzekutor.gd`, `scripts/ai/actions/brains/`(`unit_brain.gd`, `soldier_brain.gd`, `tank_brain.gd`, `heli_brain.gd`, `building_brain.gd`, `hq_brain.gd` 등 11개), `scripts/ai/actions/types/`, `scripts/ai/actions/hands/` — [scripts/ai](https://github.com/w84death/Tanks-of-Freedom/tree/master/scripts/ai), [actions](https://github.com/w84death/Tanks-of-Freedom/tree/master/scripts/ai/actions), [brains](https://github.com/w84death/Tanks-of-Freedom/tree/master/scripts/ai/actions/brains)

(3) 의사결정
- `ai.gd` 는 틱마다 `collector.get_available_actions()` 로 모든 행동 후보를 모아 `score` 내림차순 정렬 후 첫 번째를 `executor.execute()` 로 실행한다. 행동이 `can_continue()` 인 동안은 같은 행동을 이어 간다 — [ai.gd](https://raw.githubusercontent.com/w84death/Tanks-of-Freedom/master/scripts/ai/ai.gd)
- `unit_brain.gd` 의 공격 점수: 기본 80, 이번에 닿으면 +10, 한 방에 죽일 수 있으면 +40, 2칸 안 아군 1명당 +20(teamwork), 4칸 안에 지킬 아군 건물이 있으면 +50(본부면 +50 더), 경로가 2보다 길면 `경로 × 5` 감점. 점령 점수: 기본 100, 이번에 닿으면 +50, 본부면 +500, 같은 거리 감점 — [unit_brain.gd](https://raw.githubusercontent.com/w84death/Tanks-of-Freedom/master/scripts/ai/actions/brains/unit_brain.gd)

(4) 여러 유닛: 유닛 구분 없이 전체 행동 풀에서 최고 점수 하나를 실행하고 다시 모으는 방식이다(전역 탐욕) — [ai.gd](https://raw.githubusercontent.com/w84death/Tanks-of-Freedom/master/scripts/ai/ai.gd)

(5) 성향: 뇌(brain) 파일의 상수(`aggression_range = 4`, 각 보너스 값). 무작위 요소는 이 파일에 없다 — [unit_brain.gd](https://raw.githubusercontent.com/w84death/Tanks-of-Freedom/master/scripts/ai/actions/brains/unit_brain.gd)

(6) 문서: README에 AI 설명은 없다 — [README](https://raw.githubusercontent.com/w84death/Tanks-of-Freedom/master/README.md)

옮겨 쓸 점(추론)
- "수집기(collector) → 점수 정렬 → 실행기(executor)" 세 조각과 유닛 종류별 brain 상속 구조는 가장 작은 유틸리티 AI 골격이다. 빔 탐색과 비교할 "전역 탐욕" 기준선으로 구현하기 쉽다. teamwork 보너스(가까운 아군 수)와 건물 보호 보너스는 역할 프리셋의 간단한 항 예시다.

#### 3-6. Unciv·Freeciv (4X, 전투 유닛 부분만)

- Unciv: https://github.com/yairm210/Unciv — MPL-2.0, 마지막 push 2026-12-02 — [GitHub API](https://api.github.com/repos/yairm210/Unciv)
- Unciv의 공격 대상 선택은 `core/src/com/unciv/logic/automation/unit/BattleHelper.kt` 에 있다. `chooseAttackTarget` 은 후보마다 점수를 매겨 최고를 고르되 30을 넘어야 공격한다. 유닛 대상 점수 = `200 − 대상 체력 + 줄 피해 + 공격 후 남는 이동력 × 5`, 민간 유닛 기본 50(위인 +150, 개척자 +60). 후보는 "내가 받을 피해 < 내 체력"이고 공격 칸에 지형 피해가 없는 것만 남긴다 — [BattleHelper.kt](https://raw.githubusercontent.com/yairm210/Unciv/master/core/src/com/unciv/logic/automation/unit/BattleHelper.kt)
- Unciv의 도시 공격 점수: 기본 100, 공성 +100, 원거리 +10, `(도시 체력 − 60)/2` 차감, 주변 2칸의 적군 1기당 −5·우군 1기당 +15. 근접 유닛은 받을 피해의 2배가 체력을 넘으면 주변 3칸 아군 수를 세어 5기 미만이면 자살 공격을 거른다 — [BattleHelper.kt](https://raw.githubusercontent.com/yairm210/Unciv/master/core/src/com/unciv/logic/automation/unit/BattleHelper.kt)
- Freeciv: https://github.com/freeciv/freeciv — GPL-2.0, 마지막 push 2026-12-02. 기본 AI는 `ai/default/` 의 `daiunit.c`, `daimilitary.c`, `daitools.c`, `daihunter.c`, `daiguard.c`, `daiferry.c` 등이다 — [GitHub API](https://api.github.com/repos/freeciv/freeciv), [ai/default 목록](https://github.com/freeciv/freeciv/tree/main/ai/default)
- Freeciv 문서 `doc/README.AI` 의 공격 욕구식: `Want = Operation_Profit × Amortization_Factor`, `Operation_Profit = Battle_Profit − Maintenance`, `Battle_Profit = 적이 잃는 생산량 × 이길 확률 − 내가 잃는 생산량 × 질 확률`. 할인은 `amortize(benefit, delay) = benefit × ((MORT−1)/MORT)^delay`, MORT = 24. 같은 문서가 "AI가 유닛을 묶어서 공격을 조율하지 않는다"를 알려진 문제로 적는다 — [README.AI](https://raw.githubusercontent.com/freeciv/freeciv/main/doc/README.AI)

옮겨 쓸 점(추론)
- Unciv의 "점수 문턱 30 미만이면 공격 안 함", "받을 피해 2배가 체력을 넘으면 주변 아군 수 확인"은 무모한 돌격을 거르는 한 줄짜리 규칙으로 쓸 수 있다. Freeciv의 `이길 확률 × 얻는 것 − 질 확률 × 잃는 것` 과 도달 지연 할인은 여러 턴 뒤에야 닿는 목표의 가치를 깎는 방법이다(접근 이동 평가에 사용).

### Inferences
- 조사한 X-COM 계열·Advance Wars 계열 구현은 모두 "유닛별(또는 전역) 탐욕 + 칸 점수"이고 한 턴의 여러 유닛 행동 조합을 탐색하지 않는다. 유닛 간 관계는 뭉침 벌점(UFO:AI), 아군 근접 보너스(Tanks of Freedom), 정렬 순서(Commander Wars), 차례 양보(Brutal-OXCE) 같은 국소 규칙으로만 다룬다.
- 성향 표현 방식은 세 갈래다: (a) 모드 확률의 곱셈 보정(OpenXcom), (b) 점수 항의 상수 묶음(UFO:AI, Tanks of Freedom, Commander Wars ini), (c) 상태에 따른 평가 함수 교체(UFO:AI의 공황·분노).

### Gaps
- OpenXcom의 `psiAction`, `selectMeleeOrRanged` 세부와 `think()` 뒷부분은 요약으로만 보았다. OpenXcom AI를 설명하는 공식 위키(UFOpaedia 등) 문서는 찾지 못했다. "OpenXcom 본가는 유지보수 상태이고 Extended가 활발하다"는 기사는 검색 요약만 보았다(https://www.gamingonlinux.com/2026/01/openxcom-extended-takes-over-from-openxcom-for-the-classic-x-com-ufo-enemy-unknown/).
- Brutal-OXCE `AIModule.cpp` 는 약 23만 자 중 앞 20만 자만 읽었다. 공격성 옵션이 점수에 들어가는 자리는 미확인이다.
- UFO:AI의 Lua AI 스크립트 파일 위치는 미확인이다. 위키 "Combat AI"는 403이었고, 검색 요약에 따르면 그 위키는 옛 파일명(`g_ai.c`)과 옛 상수 이름(`GUETE_*`)을 쓰므로 현재 소스(`SCORE_*`)와 다를 수 있다.
- Commander Wars의 `veryeasyai.cpp`(decisiontree 폴더), `heavyai`, `influencefrontmap.cpp` 본문과 `normalai.cpp` 뒷부분(약 4만 5천 자)은 읽지 않았다. 소스 머리말의 라이선스 표기도 확인하지 못했다(API 값만 확인).
- Tanks of Freedom의 `collector.gd`, `soldier_brain.gd`·`tank_brain.gd` 등 개별 brain과 건물 brain 본문은 읽지 않았다. 후속작 저장소는 열지 않았다.
- Unciv의 `UnitAutomation.kt`(유닛 행동 순서 전체)와 Freeciv `daiunit.c` 본문은 읽지 않았다.

## 4. 연구용 프레임워크에 들어 있는 룰 기반·스크립트 에이전트

### Takeaway
Stratega(C++)가 대상 상황에 가장 가깝다. 룰 기반 `CombatAgent`(턴마다 집중 공격 대상 하나를 정하고 유닛마다 공격 → 치유 → 이동), 행동 스크립트 7종(가장 가까운 적 공격, 가장 약한 적 공격, 도망 등), 그리고 휴리스틱으로 자식을 정렬해 폭 W만 남기는 `BeamSearchAgent` 가 한 저장소에 있다. Tribes의 `SimpleAgent` 는 "모든 행동에 0~5 정수 점수 → 최고 점수 묶음에서 무작위"의 전형이고, Bot Bowl의 scripted bot은 확률 문턱이 붙은 11단계 우선순위 목록, microRTS의 Rush 봇은 "가장 가까운 적 공격" 한 줄 규칙이다.

### Cited Findings

#### 4-1. Stratega (GAIGResearch)

- https://github.com/GAIGResearch/Stratega — YAML로 게임을 정의하는 전략 게임 AI 연구 프레임워크. 문서는 https://stratega.readthedocs.io/en/latest/ — [저장소 첫 화면](https://github.com/GAIGResearch/Stratega)
- GitHub API 기준 license 값 null(라이선스 미표기), 마지막 push 2025-06-10, 보관 아님, 기본 브랜치 master, 별 58개 — [GitHub API](https://api.github.com/repos/GAIGResearch/Stratega)
- 에이전트 소스 경로(`src/stratega/src/Agent/`): `DoNothingAgent.cpp`, `RandomAgent.cpp`, `OSLAAgent.cpp`, `ScriptedAgent.cpp`, `RuleBasedAgents/CombatAgent.cpp`, `RuleBasedAgents/KTKCombatAgent.cpp`, `RuleBasedAgents/PusherAgent.cpp`, `TreeSearchAgents/BFSAgent.cpp`·`DFSAgent.cpp`·`BeamSearchAgent.cpp`·`ActionAbstractionMCTSAgent.cpp`, `MCTSAgent/MCTSAgent.cpp`, `RHEAAgent/RHEAAgent.cpp`, `UnitMCTSAgent/UnitMCTSAgent.cpp`, `Heuristic/AbstractHeuristic.cpp`·`MinimizeDistanceHeuristic.cpp` — [git tree(GitHub API)](https://api.github.com/repos/GAIGResearch/Stratega/git/trees/master?recursive=1)
- 행동 스크립트(`src/stratega/src/Agent/ActionScripts/`): `AttackClosestOpponentScript.cpp`, `AttackWeakestOpponentScript.cpp`, `RunAwayFromOpponentsScript.cpp`, `RunToFriendlyUnitsScript.cpp`, `UseSpecialAbilityScript.cpp`, `RandomActionScript.cpp`, `SkipTurnScript.cpp` — [git tree(GitHub API)](https://api.github.com/repos/GAIGResearch/Stratega/git/trees/master?recursive=1)
- `CombatAgent` 의 규칙: 턴마다 적 유닛 중 `평균 공격 점수 − 평균 지원 점수` 가 가장 높은 하나를 집중 대상으로 고른다. 공격 점수는 내 유닛 가치 / (1 + 그 적을 치러 가는 데 드는 턴 수)의 평균, 지원 점수는 적 동료 가치 / (1 + 그 동료가 도우러 오는 턴 수)의 평균이다 — [CombatAgent.cpp](https://raw.githubusercontent.com/GAIGResearch/Stratega/master/src/stratega/src/Agent/RuleBasedAgents/CombatAgent.cpp)
- 같은 에이전트의 유닛별 우선순위는 공격 → 치유 → 이동이다. 공격 점수(`getAttackScore`): 즉시 처치면 `유닛 가치 × 2`, 아니면 `유닛 가치 × (1 + 1/(1 + 처치까지 턴 수))`(턴 수 상한 4, 적 치유량이 내 공격 이상이면 0). 이동(`getMoveInRange`): 집중 대상의 사거리 안으로 들어가는 칸 중 적에게 받을 수 있는 피해 합(`getPotentialDamage`)이 가장 작은 칸, 없으면 대상에 가장 가까운 칸 — [CombatAgent.cpp](https://raw.githubusercontent.com/GAIGResearch/Stratega/master/src/stratega/src/Agent/RuleBasedAgents/CombatAgent.cpp)
- `BeamSearchAgent`: 루트의 모든 합법 행동을 전개해 `heuristic->evaluateGameState()` 값으로 정렬, 상위 `PLAYER_BEAM_WIDTH` 개만 남기기를 `PLAYER_BEAM_DEPTH` 단계 반복한 뒤, 최고 노드에서 부모를 거슬러 올라가 루트의 첫 행동을 돌려준다. 기본 휴리스틱은 `AbstractHeuristic` — [BeamSearchAgent.cpp](https://raw.githubusercontent.com/GAIGResearch/Stratega/master/src/stratega/src/Agent/TreeSearchAgents/BeamSearchAgent.cpp)
- 문서(Advanced Agents)가 휴리스틱(`StateHeuristic`: `evaluateGameState` 구현), 행동 스크립트(`BaseActionScript`: `getAction` 구현, 상대 모델·포트폴리오로 사용), 예산 종류(시간·반복·순방향 모델 호출 수)를 설명한다. 튜토리얼로 "Implementing Simple AI Agents", "Implementing One Step Look Ahead" 가 있다 — [Advanced Agents](https://stratega.readthedocs.io/en/latest/tutorials/advancedAgents/index.html), [문서 목차](https://stratega.readthedocs.io/en/latest/)

옮겨 쓸 점(추론)
- `BeamSearchAgent` 는 "행동 하나씩 전개 → 상태 평가 → 상위 W개 유지"라는 같은 틀이라 구조 비교 대상으로 가장 직접적이다(단, 한 턴 안 여러 유닛 행동을 깊이로 펼치는 방식이고 기본 폭·깊이 값은 미확인).
- `CombatAgent` 의 "턴마다 집중 대상 하나 선정(내 접근 속도 − 적의 지원 속도)"은 빔 탐색 전에 대상 후보를 줄이는 사전 단계, 또는 의도 표시에 쓸 "이번 턴의 표적" 개념으로 옮길 수 있다. 행동 스크립트 7종은 겁(도망)·기회(약한 적)·돌격(가까운 적)·역할(아군 쪽으로) 프리셋의 최소 기준선 이름과 일대일로 대응한다.
- 라이선스가 표기돼 있지 않으므로 코드 복사는 피하고 구조만 참고한다.

#### 4-2. Tribes (GAIGResearch)

- https://github.com/GAIGResearch/Tribes — The Battle of Polytopia를 본뜬 턴제 전략 연구 프레임워크(Java). 논문: Perez-Liebana 외, "Tribes: A New Turn-Based Strategy Game for AI", AIIDE 2020 — [저장소 첫 화면](https://github.com/GAIGResearch/Tribes)
- GitHub API 기준 license 값 null, 마지막 push 2022-08-25(이후 활동 없음), 보관 아님, 별 111개 — [GitHub API](https://api.github.com/repos/GAIGResearch/Tribes)
- `src/players/` 에 `SimpleAgent.java`, `RandomAgent.java`, `DoNothingAgent.java`, `EndTurnAgent.java` 와 폴더 `osla`, `mc`, `mcts`, `rhea`, `oep`, `emcts`, `portfolio`, `portfolioMCTS`, `heuristics` 가 있다 — [src/players 목록](https://github.com/GAIGResearch/Tribes/tree/master/src/players)
- `SimpleAgent` 는 모든 합법 행동에 `evalAction()` 으로 정수 점수(대부분 0~5, 턴 종료 −1, 해산·파괴 −2)를 매기고 최고 점수 묶음에서 무작위로 고른다. 앞을 내다보는 모의는 없다 — [SimpleAgent.java](https://raw.githubusercontent.com/GAIGResearch/Tribes/master/src/players/SimpleAgent.java)
- 같은 파일의 유닛 규칙 예: 공격은 "내 HP ≥ 적 HP이고 내 공격 > 적 방어"면 5, 한쪽만 맞으면 1, 원거리는 "내가 닿고 적이 못 닿으면" 5. 이동은 "약한 적에게 다가가면 3, 강한 적의 사거리에서 멀어지면 4, 마을로 다가가면 5, 안개 옆이면 3". 회복은 "위협하는 적이 없으면 4, 나보다 HP 낮은 적이 닿으면 3". 점령·조사는 항상 5 — [SimpleAgent.java](https://raw.githubusercontent.com/GAIGResearch/Tribes/master/src/players/SimpleAgent.java)
- `src/players/portfolio/scripts/` 에 행동 스크립트 약 50개가 있다. 전투 관련: `AttackClosestScr`, `AttackWeakestScr`, `AttackStrongestScr`, `AttackMaxDamageScr`, `MoveOffensivelyScr`, `MoveDefensivelyScr`, `MoveToAttackRangeScr`, `MoveToCaptureScr`, `MoveToConvergeScr`, `MoveToDivergeScr` — [portfolio/scripts 목록](https://github.com/GAIGResearch/Tribes/tree/master/src/players/portfolio/scripts)

옮겨 쓸 점(추론)
- "모든 행동에 작은 정수 등급 → 최고 등급 묶음에서 무작위"는 구현이 가장 쉬운 룰 기반 기준선이다(평가식 가중치를 맞출 필요가 없음). 포트폴리오 스크립트 이름(수렴/분산 이동, 사거리 유지 이동)은 역할 프리셋의 이동 규칙 목록으로 참고한다. 2022년 이후 갱신이 없고 라이선스 표기가 없다.

#### 4-3. Bot Bowl (구 FFAI)

- https://github.com/njustesen/botbowl — Blood Bowl 봇 개발용 파이썬 프레임워크. README가 튜토리얼 문서(`docs/tutorials.md`)와 `examples` 폴더를 안내한다 — [저장소 첫 화면](https://github.com/njustesen/botbowl)
- GitHub API 기준 라이선스 "Other"(LICENSE 파일은 있음), 마지막 push 2026-03-30, 보관 아님, 별 140개 — [GitHub API](https://api.github.com/repos/njustesen/botbowl)
- `examples/` 에 `scripted_bot_example.py`, `random_bot_example.py`, `search_example.py`, `mcts_example.py`, `forward_model_example.py` 등이 있다 — [examples 목록](https://github.com/njustesen/botbowl/tree/main/examples)
- `scripted_bot_example.py` 의 `_make_plan()` 은 고정 우선순위 목록이다: ① 마크당한 넘어진 선수 일으키기 ② 공 가진 선수(득점 경로 성공 확률 ≥ 0.7이면 전진, 핸드오프 점수 ≥ 0.7, 안전 전진) ③ 안전한 블록(내가 안 넘어질 확률 > 0.94) ④ 공 줍기(경로 확률 > 0.33) ⑤ 리시버 전진 ⑥ 블리츠(점수 ≥ 1.25) ⑦ 공 주변 4칸 케이지(경로 확률 > 0.94) ⑧ 어시스트 위치로 이동 ⑨ 공 쪽으로 이동 ⑩ 위험한 블록 ⑪ 턴 종료. 계획한 행동열을 큐에 넣고, 허용되지 않게 된 행동은 버리며 꺼내 쓴다 — [scripted_bot_example.py](https://raw.githubusercontent.com/njustesen/botbowl/main/examples/scripted_bot_example.py)

옮겨 쓸 점(추론)
- "안전한 행동부터, 위험한 행동은 나중에"라는 순서 원칙과 단계마다 붙은 성공 확률 문턱은, 확률 요소(명중률·기믹 발동)가 있는 한 턴 계획에서 행동 순서를 정하는 규칙으로 옮길 수 있다. 문턱 숫자를 프리셋별로 바꾸면 겁(높은 문턱)·돌격(낮은 문턱)이 된다.

#### 4-4. microRTS (실시간이지만 스크립트 봇은 옮길 수 있음)

- https://github.com/Farama-Foundation/MicroRTS — GPL-3.0, 마지막 push 2025-08-11, 보관 아님 — [GitHub API](https://api.github.com/repos/Farama-Foundation/MicroRTS)
- `src/ai/abstraction/` 에 `WorkerRush.java`, `LightRush.java`, `HeavyRush.java`, `RangedRush.java`, `WorkerDefense.java`, `LightDefense.java`, `HeavyDefense.java`, `RangedDefense.java`, `EconomyRush.java`, `AbstractionLayerAI.java` 와 추상 행동 `Attack.java`, `Move.java`, `Harvest.java`, `Train.java`, `Build.java`, `Idle.java` 가 있다 — [src/ai/abstraction 목록](https://github.com/Farama-Foundation/MicroRTS/tree/master/src/ai/abstraction)
- `LightRush` 의 전투 규칙(`meleeUnitBehavior`)은 맨해튼 거리가 가장 가까운 적 유닛을 공격하라는 한 줄이다. 그 밖은 생산 규칙(일꾼 1명 유지, 병영에서 Light 유닛 계속 생산)이다 — [LightRush.java](https://raw.githubusercontent.com/Farama-Foundation/MicroRTS/master/src/ai/abstraction/LightRush.java)

옮겨 쓸 점(추론)
- 전투 부분은 "가장 가까운 적 공격"뿐이라 돌격 프리셋의 최저 기준선(이보다 못하면 안 되는 선)으로만 의미가 있다. Rush/Defense 짝으로 이름 붙인 스크립트 묶음은 포트폴리오 구성의 예다.

#### 4-5. TUBSTAP

- JAIST 이케다 연구실의 턴제 전략 학술 플랫폼(Advance Wars: Days of Ruin의 규칙을 단순화)이고 연구실 웹 페이지에서 내려받을 수 있다고 논문들이 적는다는 것까지만 확인했다(검색 요약만, 논문 본문·배포 페이지 미열람). 추정한 배포 페이지 주소는 404였다 — [JAIST 저장소의 관련 논문(검색 결과)](https://dspace.jaist.ac.jp/dspace/bitstream/10119/14070/1/22777.pdf)

### Inferences
- 연구용 프레임워크의 룰 기반 에이전트는 대개 탐색 에이전트의 "기준선"이나 "상대 모델·포트폴리오 재료"로 들어 있다. 룰 기반 대 다른 방식을 비교하는 연구에서 기준선 계단(무작위 → 가장 가까운 적 공격 → 정수 등급 규칙 → 집중 대상 규칙 → 빔 탐색)을 짤 때 이 구성을 그대로 따를 수 있다.
- Stratega의 스크립트 이름과 Tribes의 포트폴리오 스크립트 이름이 거의 같은 어휘(가장 가까운/약한/강한 적 공격, 공격적/수비적 이동)를 쓴다. 성향 프리셋의 최소 행동 어휘로 볼 수 있다.

### Gaps
- TUBSTAP의 배포 위치, 샘플 AI 이름과 규칙, 언어·라이선스는 전부 미확인이다.
- Stratega의 `PLAYER_BEAM_WIDTH`·`PLAYER_BEAM_DEPTH` 기본값, `AbstractHeuristic`·`MinimizeDistanceHeuristic` 의 식, 행동 스크립트 본문, `OSLAAgent`·`KTKCombatAgent` 본문은 읽지 않았다. `BeamSearchAgent` 가 상대 턴을 모의하는지는 `TreeNode::expand` 를 보지 않아 미확인이다.
- Tribes `osla`·`heuristics` 폴더와 포트폴리오 스크립트 본문은 읽지 않았다.
- Bot Bowl의 스크립트 봇 튜토리얼 문서 경로는 확인하지 못했다(`docs/scripted-bots.md` 는 404, `docs/tutorials.md` 는 README 링크로만 확인). `ProcBot` 기반 클래스 본문도 읽지 않았다.

## 5. 따라 만들기 좋은 튜토리얼·예제 코드

### Takeaway
Unity(C#)로 FFT식 전술 RPG의 AI를 처음부터 만드는 글은 The Liquid Fire의 "Tactics RPG" 연재 AI 편 3개(Intro to A.I., Part 1, Part 2, 2015년)가 가장 완결돼 있고 저장소도 공개돼 있다. 내용은 "능력 고르기(고정 패턴/무작위) → 이동 칸 × 발사 칸 × 방향 전수 평가(맞는 대상 +1, 틀린 대상 −1) → 동점 무작위"다. Godot 쪽 공개 예제 두 개는 "가장 가까운 적에게 이동, 가장 약한 적 공격" 수준의 아주 단순한 AI다.

### Cited Findings

#### 5-1. The Liquid Fire — Tactics RPG 연재(Unity, C#)

- AI 편은 세 글이다: "Tactics RPG Intro To A.I."(2015-11-30), "Tactics RPG A.I. Part 1"(2015-12-07), "Tactics RPG A.I. Part 2"(2015-12-21). 분류 페이지 첫 쪽에 Part 3은 보이지 않는다 — [Tactics RPG 분류 페이지](https://theliquidfire.com/category/projects/tactics-rpg/)
- 프로젝트 저장소는 https://github.com/theliquidfire/blogtacticsrpg 로 안내돼 있다 — [A.I. Part 1](https://theliquidfire.com/2015/12/07/tactics-rpg-a-i-part-1/)
- Intro 글의 설계 판단: minimax(알파-베타)는 실명·침묵 같은 전략을 담는 평가 함수를 만들기 어려워서, MCTS는 탐색 공간과 Unity에서의 계산 시간 때문에 택하지 않았다. 대신 FF12의 갬빗(조건 붙은 우선순위 목록)과 FF1의 순차 패턴(정해진 능력 순서 반복)에서 착안한 "단순한 규칙 AI"를 택했다. 한 턴을 이동·행동·끝 방향으로 나누면 조합이 수천 개가 된다고 적는다 — [Intro To A.I.](https://theliquidfire.com/2015/11/30/tactics-rpg-intro-to-a-i/)
- Part 1의 클래스: `PlanOfAttack`(ability, target, moveLocation, fireLocation, attackDirection), `BaseAbilityPicker`(추상) / `FixedAbilityPicker` / `RandomAbilityPicker`, `AttackPattern`(picker 목록을 순서대로 돌며 사용), `Driver`(Human/Computer, 매혹·광폭용 special 덮어쓰기 자리), `ComputerPlayer`(`Evaluate()` 가 계획을 만듦), `Targets` 열거형(None/Self/Ally/Foe/Tile)과 `Alliance.IsMatch` — [A.I. Part 1](https://theliquidfire.com/2015/12/07/tactics-rpg-a-i-part-1/)
- Part 1의 턴 통합: 전투 상태 기계의 각 상태(`CommandSelectionState`, `MoveTargetState`, `AbilityTargetState`, `ConfirmAbilityTargetState`, `EndFacingState`)가 driver가 Computer면 입력 대신 계획의 값을 써서 커서 이동·대기 연출 후 다음 상태로 넘어간다 — [A.I. Part 1](https://theliquidfire.com/2015/12/07/tactics-rpg-a-i-part-1/)
- Part 2의 평가: 능력의 사거리 성격에 따라 세 경로(`PlanPositionIndependent`, `PlanDirectionIndependent`, `PlanDirectionDependent`)로 나뉘고, 이동 칸마다 발사 칸(방향 의존이면 4방향)을 돌며 `AttackOption` 을 만든다. 점수는 범위 안의 원하는 대상 1명당 +1, 원하지 않는 대상 1명당 −1. 최고 점수(1 미만은 버림)만 남기고, 각도 점수(뒤 90, 옆 75, 앞 50)로 다시 거른 뒤 동점은 무작위 — [A.I. Part 2](https://theliquidfire.com/2015/12/21/tactics-rpg-a-i-part-2/)
- Part 2의 대체 행동: 쓸 능력이 없으면 `MoveTowardOpponent`(가장 가까운 적을 찾아 그 경로에서 갈 수 있는 가장 먼 칸으로). 턴 끝 방향은 가장 가까운 적에게 정면이 향하도록 정한다 — [A.I. Part 2](https://theliquidfire.com/2015/12/21/tactics-rpg-a-i-part-2/)
- 같은 저자가 Godot판 "Godot Tactics RPG" 연재를 진행 중이고 최신 글은 "20. Unit Factory"(2026-11-05)다(Unity판 순서상 AI 편 앞 단계) — [튜토리얼 목록](https://theliquidfire.com/tutorials/)

옮겨 쓸 점(추론)
- 대상 상황과 같은 엔진·언어(Unity, C#)라 "계획 객체(PlanOfAttack)를 먼저 만들고, 전투 상태 기계가 그 계획을 재생한다"는 통합 방식을 그대로 참고할 수 있다. 계획 객체가 따로 있으면 적 의도 표시(계획의 moveLocation·fireLocation을 미리 보여 주기)가 같은 자료에서 나온다.
- "능력 고르기(picker)와 자리·대상 고르기(evaluate)를 분리"한 구조는 역할 프리셋(어떤 능력을 어떤 순서로 쓰는지)과 평가식(어디서 누구에게 쓰는지)을 따로 조정하게 해 준다. 이 연재의 AI는 유닛 한 명의 턴만 다루므로 여러 유닛 조합은 다루지 않는다.

#### 5-2. godot-tactical-rpg (ramaureirac)

- https://github.com/ramaureirac/godot-tactical-rpg — MIT, 기본 브랜치 development, 마지막 push 2026-02-21, 별 988개, "Godot용 전술 RPG 데모" — [GitHub API](https://api.github.com/repos/ramaureirac/godot-tactical-rpg)
- 적 AI는 `data/models/world/combat/participant/opponent_service/oppnt_serv.gd`(와 `data/modules/tactics/level/participants/opponent/tactics_opponent.gd`)에 있다. 문서 폴더에는 맵 제작 튜토리얼(`docs/tutorials/how-to-create-maps/README.md`)만 있고 AI 문서는 없다 — [git tree(GitHub API)](https://api.github.com/repos/ramaureirac/godot-tactical-rpg/git/trees/development?recursive=1)
- 흐름: `choose_pawn`(행동 가능한 첫 번째 말 선택) → `chase_nearest_enemy`(가장 가까운 적의 인접 칸으로 이동, `get_nearest_target_adjacent_tile`) → `is_pawn_done_moving` → `choose_pawn_to_attack`(사거리 안에서 `get_weakest_attackable_pawn`). 점수식은 없다 — [oppnt_serv.gd](https://raw.githubusercontent.com/ramaureirac/godot-tactical-rpg/development/data/models/world/combat/participant/opponent_service/oppnt_serv.gd)

옮겨 쓸 점(추론)
- "가장 가까운 적 추격 + 가장 약한 적 공격"의 단계 상태 기계는 비교 실험의 최저 기준선으로 쓸 수 있다. 그 이상의 참고 가치는 작다.

#### 5-3. 2D Tactical RPG Demo (HopeMetal)

- Godot Asset Library 등록 정보: MIT, Godot 4.1, 저장소 https://github.com/HopeMetal/2DTacticalRPGDemo, 2D 격자 턴제 전술 RPG 데모이고 "단순한 근접 적 AI"를 포함한다고 적혀 있다. 등록 날짜 2023-12-08 — [Godot Asset Library](https://godotengine.org/asset-library/asset/2185)

옮겨 쓸 점(추론)
- 저장소 본문을 열지 않아 구조는 모른다. 설명대로라면 근접 전용 단순 AI라 기준선 이상의 참고 가치는 작을 것으로 보인다.

### Inferences
- 공개 튜토리얼·예제의 AI는 모두 유닛 한 명 단위의 단순 규칙이다. 여러 유닛의 한 턴 행동을 묶어 계획하거나 성향 프리셋·위험 예측을 다루는 따라 하기형 공개 자료는 이번 조사 범위에서 찾지 못했다. 그 부분은 1절(Wesnoth의 조합 분석)과 4절(Stratega의 빔 탐색)의 코드가 대신할 수 있는 가장 가까운 자료다.
- The Liquid Fire의 Intro 글이 "왜 탐색을 쓰지 않고 규칙을 택했는지"를 평가 함수 설계의 어려움과 계산 시간으로 설명하므로, 룰 기반 대 탐색·LLM 비교 연구의 배경 인용 자료로 쓸 수 있다.

### Gaps
- theliquidfire/blogtacticsrpg 저장소 자체(라이선스, AI 스크립트의 파일 경로, 마지막 활동)는 열지 않아 미확인이다.
- GDQuest의 전술 RPG 관련 튜토리얼에 AI 편이 있는지는 확인하지 못했다(검색 결과에는 고전 RPG 데모 godot-open-rpg만 나왔고 열지 않았다).
- 검색에 나온 설계 글 "Our take on grid-based tactics AI"(Archean Games, 2019, https://archeangames.itch.io/heralds-of-the-order/devlog/97239/our-take-on-grid-based-tactics-ai-overview)는 열지 않았다. 오픈소스 여부도 미확인이다.
- HopeMetal/2DTacticalRPGDemo 저장소의 AI 파일 경로와 규칙은 미확인이다.
