# 턴제 전술 게임의 룰 기반 적 AI — 기법과 설계 원리 실무 문헌 (2026-12 조사)

읽는 법
- 조사 기준일은 2026-12-02~03이다. 출처 옆 연도는 그 글·발표가 나온 해다.
- "열람"은 이번 조사에서 실제로 페이지나 PDF 본문을 열어 읽었다는 뜻이다. "미열람"·"미확인"은 검색 결과나 다른 글의 인용으로만 본 것이다.
- Game AI Pro 각 장은 gameaipro.com 목차 페이지에서 장 번호·제목·저자·PDF 주소를 확인하고, PDF 본문을 글자로 뽑아 읽었다. 권별 발행 시기는 그 목차 페이지 표기를 따른다(1권 2013-09, 2권 2015-04, 3권 2017-06, Online Edition 2021-12) — [Game AI Pro 목차](http://www.gameaipro.com/). 다른 장의 참고문헌에서는 1권을 2014로 적기도 한다(인쇄본 표기 차이로 보인다).
- 각 기법 항목은 (1) 기법과 핵심 수식·절차 (2) 원전 (3) 격자 턴제 적용 (4) 한계와 대안 순서로 적고, 끝에 "옮겨 쓸 점"을 붙였다. (3)과 "옮겨 쓸 점"에서 출처가 붙지 않은 문장은 조사자의 해석이다("[해석]" 표시).
- 원문 인용은 피하고 한국어로 풀어 적었다. 수식은 원문 식을 그대로 옮겼다.

## 1. 행동 점수 매기기 — 유틸리티 AI, 가중합, 우선순위 규칙, FSM·행동 트리·GOAP·HTN의 장단점과 가중치 조정·디버깅

### Takeaway
실무 문헌은 "가능한 선택지를 모두 같은 척도(0~1)로 점수 매기고 그중 좋은 것을 고른다"는 유틸리티 방식을 선택지가 많고 정답이 하나가 아닌 전투 판단에 가장 맞는 틀로 보고, FSM·행동 트리는 "지금 어떤 맥락인가"를 정하는 겉 틀로, 계획기(GOAP·HTN)는 순서가 중요한 일에 쓰라고 한다. 가중치 조정은 공통으로 "과학보다 기예"라고 인정하며, 처방은 (a) 가중치 개수를 줄이고 조건(걸러내기)으로 바꾸기 (b) 정규화와 범위 고정 (c) 미리 만든 곡선 묶음 (d) 눈으로 보는 도구 (e) AI 대 AI 대전으로 자동 조정이다.

### Cited Findings

#### 1.1 유틸리티 이론의 기본 틀 (Utility Theory)
- (1) 기법: 모든 행동에 하나의 통일된 값(효용)을 매기고 높은 것을 고른다. 결과가 확률적이면 기대 효용 EU = Σ D_i × P_i (D는 그 결과를 바라는 정도, P는 확률, P의 합은 1)을 쓴다. 예: 명중 85%·효용 0.6인 공격은 0.51, 명중 60%·효용 0.9인 공격은 0.54라서 뒤쪽을 고른다 — [Graham, "An Introduction to Utility Theory", Game AI Pro 1권 9장, 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf)
- 점수는 시스템 전체에서 같은 척도여야 하고, 0~1 정규화가 출발점으로 권장된다. 정규화된 점수는 평균·곱·최대·최소로 쉽게 묶을 수 있다 — [Graham 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf)
- 입력값을 효용으로 바꾸는 곡선: 선형 U = x/m, 거듭제곱 U = (x/m)^k (k가 0~1이면 낮은 쪽에서 급하게 변함), 로지스틱 U = 1/(1+e^(−x)), 직접 점을 찍는 조각 선형(piecewise linear, The Sims가 쓰는 방식으로 소개) — [Graham 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf)
- 여러 요소 묶기: 요소별 점수를 평균하거나 곱한다. 요소에 가중치를 붙이면 "그 AI가 그 요소를 얼마나 신경 쓰는가"가 되어 성격을 흉내 낸다고 적는다 — [Graham 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf)
- 고르는 법: (a) 최고점(체스·전략 게임에는 이것이 맞을 수 있다고 적음) (b) 점수 비례 무작위 — 가끔 아주 어리석은 선택이 나옴 (c) 상위 N개 또는 최고점의 일정 비율(예 10%) 안에 든 것만 놓고 비례 무작위 (d) 묶음(bucket)별 우선순위를 먼저 따지고 그 안에서 고르기 — [Graham 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf)
- 관성(inertia): 점수가 비슷한 두 행동 사이를 오가는 진동을 막으려고 현재 행동에 가산점을 주거나, 쿨다운을 두거나, 현재 행동이 끝날 때까지 재결정을 미룬다 — [Graham 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf)
- 이 장의 예제는 턴제 1대1 결투다. 공격 욕구 U = max(min((1 − (hp − minDmg)/(maxDmg − minDmg)) × (1 − a) + a, 1), 0) (a는 기본 공격성), 위협 U = min(maxDmg/hp, 1), 회복 = 회복 욕구 × 위협, 도주 = 도주 욕구 × 위협. 위협 계산에 처음엔 평균 피해를 썼지만 결과가 느슨해서 최대 피해로 바꿨다고 밝히며, 곡선·식 조정은 과학보다 기예라고 적는다 — [Graham 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf)
- (2) 원전: 위 장. 이 장은 곡선 설명의 근거로 Dave Mark, "Behavioral Mathematics for Game AI"(Charles River Media/Cengage, 2009) 229~240쪽을 든다 — [Graham 2013 참고문헌](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf)
- (3) 격자 턴제 적용 [해석]: 명중·치명 확률이 있는 공격은 기대 효용으로, 처치 가능 여부는 "한 방에 죽일 수 있는가"를 0~1 구간으로 편 공격 욕구 식처럼 넣는다. 턴제는 프레임마다 재결정하지 않으므로 관성 문제는 "턴 사이 목표 바꾸기"로만 나타난다.
- (4) 한계와 대안: 곡선과 식을 정하는 일이 주관적이고 시간이 가장 많이 든다 — [Graham 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf). 유틸리티는 설정은 쉽지만 조정이 어렵고, 행동 하나가 다른 모든 행동과 함께 경쟁하므로 예측이 어렵다. 특정 순간에 꼭 나와야 하는 행동은 각본으로 덮어써야 한다 — [Dawe 외, "Behavior Selection Algorithms: An Overview", Game AI Pro 1권 4장, 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter04_Behavior_Selection_Algorithms.pdf)
- 옮겨 쓸 점 [해석]: 평가식의 각 항을 0~1로 정규화해 두면 성향 프리셋(겁·기회·역할·돌격)은 "항별 가중치 묶음"으로 깔끔하게 정의된다. 위협 항은 평균 피해가 아니라 최대 피해로 재는 쪽이 더 조심스러운 행동을 만든다는 예제의 경험을 겁 성향에 그대로 쓸 수 있다.

#### 1.2 Infinite Axis Utility System (IAUS) — 고려 요소 곱하기, 응답 곡선, 조기 탈락
- (1) 기법: 행동 하나마다 점수 평가기(DSE, decision score evaluator)를 두고, DSE는 여러 고려 요소(consideration)의 점수를 모두 곱해 행동 점수를 낸다. 고려 요소는 입력을 0~1로 정규화("bookend"라 부르는 최소·최대 경계로 자름)한 뒤 응답 곡선으로 다시 0~1 점수로 바꾼다 — [Lewis, "Choosing Effective Utility-Based Considerations", Game AI Pro 3권 13장, 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- 곱셈이라서 어느 요소든 0이면 행동 전체가 탈락한다. 0이 나오면 나머지 요소 계산을 건너뛴다(early-out). 그래서 값싼 요소를 앞에, 비싼 요소(시야 검사 등)를 뒤에 둔다 — [Lewis 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- 본문에 실린 곡선 예: 위험 지역 회피의 위험도 곡선 y = 1 − (x − 1)^4 (중간 위험을 키우고 사소한 위험은 누름), 반복 제한(runtime) y = 1 − x^6, 쿨다운 y = x^5 — [Lewis 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- 고려 요소의 세 부류: 꼭 있어야 하는 것(행동 중 끼어들지 않기, 이동 불가면 이동하지 않기 같은 스위치), 이 행동을 다른 행동과 구별하는 것(상태 플래그 등), 균형과 느낌을 잡는 것(가장 어렵다) — [Lewis 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- 곡선 고르는 기준: 증가/감소 방향, 단조인지(단조가 이해하기 쉬워 기본으로 권장, "적을 팔 길이만큼 떨어뜨려 두기"처럼 중간이 최고인 경우만 비단조), 양 끝값(극단에서 0으로 탈락시킬지 그냥 우선순위만 낮출지) — [Lewis 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- 조정 조언: 임의 곡선을 허용하면 강력하지만 다루기 어려우므로 대부분은 미리 만든 소수의 곡선 묶음에서 고르게 하고 임의 곡선은 고급 모드 뒤에 숨긴다. 직접 식을 풀기보다 입력을 슬라이더로 움직여 보는 시각 도구를 만들라고 권한다 — [Lewis 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- 점수가 비슷한 두 행동의 진동 대책: 직전 선택에 작은 가산(commitment bonus), 행동별 가중치를 곱해 총점 상한을 3이나 4로 벌리기, 반복 제한·쿨다운. 다만 이들은 진동을 없애지 않고 진동이 일어나는 지점을 옮길 뿐이며, 가장 간단한 해결은 한쪽 행동에 고려 요소를 하나 더 넣는 것이라고 적는다 — [Lewis 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- 대리 변수(proxy): 복잡한 조건(은신이 풀리기 전에 닿을 수 있는가)을 정밀 모델 대신 단순한 시간 상수로 바꿔도 차이가 거의 보이지 않았고, 보이는 경우에도 플레이어가 스스로 이유를 지어낸다고 적는다 — [Lewis 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- 설계 제약을 고려 요소로 표현한 예: 돌진 공격 DSE에 "대상 주변에 이미 아군이 충분히 있으면 점수를 낮춘다"는 영향력 지도 요소를 넣어 플레이어가 한꺼번에 몰리지 않게 했다. 체력이 낮으면 돌진을 꺼리게 했는데, 무모한 성격의 적은 체력 요소의 곡선만 뒤집으면 된다고 적는다 — [Lewis 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- (2) 원전: IAUS는 Dave Mark가 2012년부터 만든 구조로 소개된다. 공개 발표는 GDC 2013 AI Summit "Architecture Tricks: Managing Behaviors in Time, Space, and Depth"(Luke Dicken, Dino Dini, Dave Mark; Mark의 부분은 33:35부터)와 GDC 2015 AI Summit "Building a Better Centaur: AI at Massive Scale"(Mike Lewis, Dave Mark) — [gameai.com IAUS 소개](https://gameai.com/iaus.php), [GDC Vault 세션 페이지 2013](https://gdcvault.com/play/1018040/Architecture-Tricks-Managing-Behaviors), [GDC Vault 세션 페이지 2015](https://gdcvault.com/play/1021848/Building-a-Better-Centaur-AI)
- (3) 격자 턴제 적용 [해석]: 턴제에서는 "행동"이 (유닛, 이동 칸, 공격 대상) 조합이 되고, 탈락 스위치는 규칙상 불가능한 조합 걸러내기에 해당한다. 쿨다운·반복 제한은 시간 대신 턴 수로 센다.
- (4) 한계와 대안: 곱셈은 요소 수가 늘수록 점수가 낮아지는 성질이 있다. Dave Mark가 2015 발표에서 요소 수에 따른 보정(compensation factor)을 제시했다는 2차 설명을 검색으로 보았으나 해당 페이지와 발표 영상은 열지 못했다(미확인, Gaps 참조). 곱셈과 달리 가중합은 한 요소가 0이어도 탈락하지 않으므로 "절대 안 됨"은 조건으로 따로 걸러야 한다 — [Jack 2013(가중합·조건 분리)](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 옮겨 쓸 점 [해석]: 지금의 가중합 평가식에서 "금지에 가까운 큰 벌점"으로 처리하는 항(기믹 즉사 칸 등)은 가중치가 아니라 후보 생성 단계의 조건으로 옮기면 가중치 조정 범위가 줄어든다. 비싼 항(다음 턴 내다보기)은 값싼 항으로 후보를 줄인 뒤에만 계산한다.

#### 1.3 이중 유틸리티 추론 (Dual-Utility Reasoning) — 순위(rank)와 무게(weight)
- (1) 기법: 선택지마다 값 두 개를 준다. 순위는 범주를 가르는 절대 효용, 무게는 범주 안에서의 상대 효용이다. 절차는 ① 무게가 0 이하인 것 제거 ② 남은 것 중 최고 순위가 아닌 것 제거 ③ (선택) 최고 무게의 일정 비율에 못 미치는 것 제거 ④ 남은 것에서 무게 비례 무작위. 선택 확률은 P_O = U_O / Σ U_i — [Dill, "Dual-Utility Reasoning", Game AI Pro 2권 3장, 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter03_Dual-Utility_Reasoning.pdf)
- 최고점만 고르면 같은 상황에서 늘 같은 행동이라 예측 가능해지고, 비례 무작위만 쓰면 낮은 점수의 어리석은 선택이 가끔 나온다. 무게를 제곱하거나 하위를 잘라 완화할 수 있지만 균형 잡기가 어렵다고 적는다 — [Dill 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter03_Dual-Utility_Reasoning.pdf)
- 점수는 미리 고정해 두지 말고 결정 시점의 상황으로 계산해야 한다는 점을 강조한다 — [Dill 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter03_Dual-Utility_Reasoning.pdf)
- 사례: Zoo Tycoon 2에서 일상 욕구는 순위 0, 나무 위 행동은 5 안팎, 공연 각본은 98~102, 죽음은 1,000,000 — [Dill 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter03_Dual-Utility_Reasoning.pdf)
- (2) 원전: 위 장. Graham의 장은 이것을 "bucketing"이라 부르며 Dill의 2011년 I/ITSEC 논문을 근거로 든다 — [Graham 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf)
- (3) 격자 턴제 적용 [해석]: 순위는 "처치 가능 > 임무 목표 > 일반 교전 > 대기" 같은 우선순위 규칙 목록의 역할을, 무게는 그 안의 평가식 역할을 한다. 즉 우선순위 규칙과 가중합을 한 틀에 담는 방법이다.
- (4) 한계: 무작위 선택은 결정론(같은 입력에 같은 결과)과 부딪히므로 측정용 실행에서는 시드를 고정하거나 최고점 선택으로 돌려야 한다 [해석].
- 옮겨 쓸 점 [해석]: 빔 탐색 뒤 남은 상위 계획들 중 "최고 점수의 x% 안"에 든 것만 놓고 시드 고정 무작위로 고르면 예측 가능성을 조금 낮추면서 어리석은 계획은 막을 수 있다. 측정에서는 이 단계를 끄고 최고점만 쓰면 재현성이 유지된다.

#### 1.4 가중합 평가식 (Weighted Sum) — 정규화, 범위 고정, 가중치 줄이기
- (1) 기법: 각 기준이 돌려준 값을 0~1로 정규화하고 사용자가 정한 가중치(범위 제한 없음, 음수 가능)를 곱해 모두 더한다. 최고점(또는 가장 덜 나쁜 점)이 선택된다 — [Jack, "Tactical Position Selection: An Architecture and Query Language", Game AI Pro 1권 26장, 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 거리 같은 값은 "게임에서 쓸모 있는 최대 범위"(예 30 m)로 자르고 그 안에서 정규화해야 드문 상황에서 점수 균형이 무너지지 않는다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 조정 조언: 가중치를 많이 두고 계속 만지는 대신 (a) 기준을 가중치가 아니라 조건으로 쓰고 (b) 실패하면 다음 질의로 넘어가는 대체안(fallback)을 두고 (c) 질의를 맥락별로 쪼갠다. 가중치는 한두 개가 이상적이라고 적는다. 예: "왼쪽일수록 가산" 대신 "왼쪽이 아닌 칸은 무효" — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 상태 평가에도 같은 꼴이 가장 흔하다: 단순한 특징(유닛 종류별 수 등)에 가중치를 곱해 더한 선형 함수. 가중치는 손으로 맞추거나 과거 기록에서 추정한다. 유닛의 "생애 피해량" 추정이나 생산 비용(디자이너가 이미 맞춰 놓은 균형을 빌려 씀)이 특징의 예로 나온다 — [Barriga·Stanescu·Buro, "Combining Scripted Behavior with Game Tree Search…", Game AI Pro 3권 14장, 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter14_Combining_Scripted_Behavior_with_Game_Tree_Search_for_Stronger_More_Robust_Game_AI.pdf)
- 정규화의 함정: 즉시 승리 칸이 10,000점이고 나머지가 100점 미만이면 선형 정규화 뒤 나머지가 0.009 아래로 뭉개진다. 최종 숫자 범위를 적당히 유지해야 다른 항이 표현된다 — [Nieves, "Personality Reinforced Search for Mobile Strategy Games", Game AI Pro 2권 23장, 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- 탐색과 함께 쓰는 평가식은 값의 범위가 탐색의 행동 자체를 바꾼다. 비슷한 값끼리 오가기보다 차이가 뚜렷이 나게 범위를 조정하는 편이 결과가 좋았고, 패배에 −100처럼 큰 벌을 주면 탐색이 훨씬 조심스러워진다 — [Roelofs, "Pitfalls and Solutions When Using Monte Carlo Tree Search for Strategy and Tactical Games", Game AI Pro 3권 28장, 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf)
- (2) 원전: 위 장들.
- (3) 격자 턴제 적용 [해석]: 거리 정규화의 "쓸모 있는 최대 범위"는 격자에서는 이동력+사거리의 배수로 정하면 된다.
- (4) 한계: 복잡한 수식과 많은 변수의 조정은 플레이어가 알아채지 못할 수 있다(4.3 참조) — [Wetzel·Anderson, Game AI Pro 3권 4장, 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf)
- 옮겨 쓸 점 [해석]: 평가식 항이 늘어날 때마다 "이 항은 조건으로 바꿀 수 없는가"를 먼저 묻는다. 큰 상수 벌점·보상(처치, 즉사)은 다른 항을 뭉개므로 정규화 범위와 따로 관리하거나 순위(1.3)로 올린다.

#### 1.5 우선순위 규칙과 과제 배정 점수 (Priority Rules, Task Assignment)
- (1) 기법: 보이는 대상마다 과제를 만든다(적함 → 공격, 손상함 → 수리 등). 과제 종류마다 일반 우선순위(1이 가장 높음)와 상황 보정값을 주고, (과제, 유닛) 쌍의 점수를 "배정 점수 = (6 − 일반 우선순위 + 보정) / 그 유닛까지의 거리"로 계산한다. 가능한 쌍만 만들고, 점수순으로 정렬한 뒤 위에서부터 배정하되 이미 배정된 과제와 이미 바쁜 유닛은 건너뛴다 — [Ed Welch, "Designing AI Algorithms For Turn-Based Strategy Games", Game Developer(구 Gamasutra), 2007-07-27](https://www.gamedeveloper.com/design/designing-ai-algorithms-for-turn-based-strategy-games)
- 매 턴 과제를 모두 버리고 다시 만든다. 턴을 넘겨 과제를 유지하면 상황이 바뀌어 무효가 되기 쉬워서 단순함을 택했다고 적는다 — [Welch 2007](https://www.gamedeveloper.com/design/designing-ai-algorithms-for-turn-based-strategy-games)
- (2) 원전: 위 기사(가상의 4X 우주 전략 게임을 예로 든 설명). 소개 글도 같은 날짜로 남아 있다 — [Game Developer 소개 글 2007](https://www.gamedeveloper.com/pc/feature-ai-algorithms-for-turn-based-strategy-games-)
- (3) 격자 턴제 적용: 턴제 전술 게임의 실전 사례에서도 같은 꼴이 쓰인다. 목표(goal) 데이터에 활성 조건, 우선순위 범위(예 60.0~69.0을 거리로 보간), 배정 가능 유닛 수, 유닛 종류별 기본 점수를 적고, 배정 → 유닛이 그 목표로 계획 → 성공·실패 보고 → 긴급도(insistence) 갱신 후 재정렬을 반복한다 — [Siemonsmeier, "Gearing the Tactics Genre: Simultaneous AI Actions in Gears Tactics", Game AI Pro Online Edition 3장, 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- (4) 한계: 탐욕 배정은 최적을 보장하지 않고 현재 턴 너머를 보지 않는다 — [Welch 2007](https://www.gamedeveloper.com/design/designing-ai-algorithms-for-turn-based-strategy-games). 대안은 3.5의 조합 탐색.
- 옮겨 쓸 점 [해석]: 역할 성향(역할 프리셋)은 "유닛 종류별 과제 기본 점수표"로 표현할 수 있다. 빔 탐색 앞 단계에서 이런 값싼 배정 점수로 후보 (유닛, 대상) 쌍을 줄이면 탐색 폭이 줄어든다.

#### 1.6 FSM·HFSM·행동 트리·GOAP·HTN — 문헌이 말하는 장단점
- FSM: 개념이 단순하고 빨리 짤 수 있으며 그리기 쉬워 비기술 직군과 소통하기 좋다. 상태가 10~30개로 늘면 새 상태 끼워 넣기가 어렵고 오류가 나기 쉽다. HFSM은 상태 안에 상태 기계를 넣고 이력 상태로 "하던 일로 돌아가기"를 풀지만 모든 경우를 해결하지는 못한다 — [Dawe 외 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter04_Behavior_Selection_Algorithms.pdf)
- 행동 트리: 단순하고 확장하기 쉽고, 행동들이 서로를 몰라도 되어 FSM의 "모든 상태가 모든 전이를 알아야 함" 문제를 줄인다. 자식 선택을 유틸리티 방식으로 바꿀 수도 있다. 매번 뿌리부터 훑어 FSM보다 느릴 수 있고, 상태가 없어서 두 행동 사이를 반복하는 고리가 생기기 쉽다 — [Dawe 외 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter04_Behavior_Selection_Algorithms.pdf)
- 유틸리티: 선택지가 많고 정답이 하나가 아니거나 경쟁하는 입력이 많을 때(RPG의 무기·주문·대상 고르기, 전략 게임의 생산 결정) 유리하다. 상황이 흐트러져도 회복이 좋다. 대신 예측하기 어렵고 조정이 어렵다 — [Dawe 외 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter04_Behavior_Selection_Algorithms.pdf)
- GOAP: 행동의 전제조건과 효과만 적어 두면 목표에서 거꾸로 사슬을 이어 계획을 만든다. 디자이너가 예상 못 한 해법이 나오는 것이 장점이자 단점이다. 캐릭터가 통제에서 벗어나 연출을 깨뜨릴 수 있고, 원하는 행동을 직접 꽂아 넣기가 행동 트리보다 어렵다 — [Dawe 외 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter04_Behavior_Selection_Algorithms.pdf)
- HTN: 상위 과제를 방법(method)으로 쪼개 내려가는 전진 계획기. 계층 구조가 사람이 행동을 설명하는 방식과 닮아 읽기 쉽고 디자이너 통제가 강하다. 대신 디자이너가 짜 놓지 않은 계획은 나오지 않는다. 방법의 조건으로 가지를 쳐내고 부분 계획으로 비싼 계산을 실행 때로 미뤄 탐색 크기를 조절한다 — [Dawe 외 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter04_Behavior_Selection_Algorithms.pdf)
- 턴제에서 달라지는 점: 실시간 게임은 일정 간격으로 "지금 하는 일이 맞나"를 다시 판단할 수 있지만, 턴제 AI는 한 턴 안의 행동 순서를 한꺼번에 확정하고 그 순서가 플레이어의 꼼꼼한 검토를 견뎌야 한다. 플레이어가 이해하고, 똑똑하다고 여기고, 시간이 지나며 예측할 수 있는 행동이어야 한다고 적는다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 실전 조합 사례: 턴제 전술 게임에서 "목표 배정(퍼지 우선순위) → 유닛 종류별 행동 트리가 계획을 큐에 쌓음 → 남은 행동력은 기본 행동 트리로 계획" 구조를 썼다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf). 위치 선택 시스템은 행동 트리나 FSM이 맥락을 고르고 그 맥락의 유틸리티 질의가 점수를 매기는 구조를 권한다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 여러 유닛 계획에는 GOAP·HTN 같은 단일 유닛 계획기를 그대로 쓸 수 없다는 주장: 유닛들이 동시에 행동하면 상태 공간이 폭발한다(3.5의 계획 공간 계획 참조) — [van der Sterren, "Hierarchical Plan-Space Planning for Multi-unit Combat Maneuvers", Game AI Pro 1권 13장, 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter13_Hierarchical_Plan-Space_Planning_for_Multi-unit_Combat_Maneuvers.pdf)
- 옮겨 쓸 점 [해석]: 지금 구조(평가식+빔 탐색)는 문헌 분류로는 "유틸리티 + 탐색"이다. 문헌이 FSM·행동 트리에 맡기라고 하는 부분은 "맥락 고르기"(예: 기믹 발동 턴, 증원 직후, 보스 페이즈)이며, 맥락별로 가중치 묶음이나 후보 생성 규칙을 바꾸는 얇은 겉 층으로 두면 된다.

#### 1.7 가중치 조정·디버깅 권고 모음
- 판단 요소와 게임 상태를 상자와 화살표로 직접 만지는 도구를 만들라 — [Graham 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf). 슬라이더로 입력을 움직여 경쟁하는 결정들의 점수를 보는 도구가 접근성을 크게 높인다 — [Lewis 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- 특성(trait)을 하나씩 따로 시험하면 그 특성이 만드는 움직임을 이해하기 쉽다. 특성 값은 외부 파일에서 읽게 하고, 특성이 늘어 "시험-수정-반복"이 버거워지면 AI 대 AI 대전으로 검증하고 유전 알고리즘으로 자동 조정한다 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- 자동 조정의 세부: 주사위 운을 줄이려고 여러 판을 돌린다. 승패 대신 최종 상태 평가값을 적합도로 쓴다. 비교 기준을 고정하려고 한 번에 한 AI만 조정한다. 변이는 값을 통째로 바꾸지 않고 조금 올리거나 내린다. 평균 적합도는 큰 승리가 큰 패배를 가리므로 "최고와 최저의 차이가 가장 작은 승자"가 더 나은 지표였다. 이긴 개체의 가중치를 읽어 휴리스틱 자체를 재검토한다(중요하다고 믿은 특성의 가중치가 낮게 진화하면 그 휴리스틱이 문제) — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- 정적 규칙은 디자이너가 수치를 바꾸면 전부 다시 맞춰야 하지만, 게임 엔진의 모의 실행을 불러 결과를 재는 1수 탐색은 수치가 바뀌어도 고칠 것이 훨씬 적다 — [Sturtevant, "Introduction to Search for Games", Game AI Pro 2권 22장, 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter22_Introduction_to_Search_for_Games.pdf)
- 옮겨 쓸 점 [해석]: 이미 있는 시뮬레이터 대량 실행을 "가중치 한 묶음만 바꾸고 나머지는 고정"하는 방식으로 쓰고, 평균 승률뿐 아니라 최고-최저 폭(판마다의 편차)을 함께 판정 지표로 적어 두는 것이 Nieves의 권고와 맞는다.

### Inferences
- 문헌 전체를 보면 "곱하기(IAUS)"와 "더하기(가중합)"는 대립이 아니라 역할 분담이다. 곱하기는 탈락 조건과 값싼 조기 종료에 강하고, 더하기는 취향(성향) 표현과 조정에 강하다. 조건으로 거른 뒤 가중합으로 점수 매기는 Jack의 3단 구조가 둘을 합친 꼴이다.
- 우선순위 규칙 목록은 이중 유틸리티의 순위로 흡수할 수 있으므로, 별도의 if-else 사다리를 평가식 밖에 두는 것보다 "순위 + 무게" 두 값으로 통일하는 편이 시각화와 로그에도 유리하다.
- 턴제는 재결정 빈도가 낮아 진동 문제가 작지만, 대신 한 번의 결정이 길게 노출되므로 "설명 가능한 점수 내역"의 가치가 실시간보다 크다.

### Gaps
- Dave Mark, "Behavioral Mathematics for Game AI"(2009)의 목차와 본문은 열지 못했다. 다른 장의 참고문헌 인용(출판사·연도·쪽수)으로만 확인했다.
- IAUS의 보정 계수(compensation factor) 수식은 1차 출처(2015 GDC 발표 영상)를 열지 못했고, 이를 설명한다는 제3자 문서 페이지는 404였다. 수식은 적지 않았다.
- GDC 2010 "Improving AI Decision Modeling Through Utility Theory"와 GDC 2012 "Embracing the Dark Art of Mathematical Modeling in AI"(Kevin Dill, Dave Mark)는 검색 결과로 제목·발표자만 확인했고 GDC Vault 페이지(https://www.gdcvault.com/play/1012410 , https://gdcvault.com/play/1015683 )는 열지 않았다(미열람).
- Game AI Pro 3권 31장 "Behavior Decision System: Dragon Age Inquisition's Utility Scoring Architecture"(Hanlon·Watts)는 목차에서 제목·저자만 확인했고 PDF 주소가 404여서 본문은 읽지 못했다.
- Ian Millington, "AI for Games" 3판의 5장(Decision making) 절 구성은 확인하지 못했다(장 제목만 확인, 2절 Gaps 참조).
- Mat Buckland, "Programming Game AI by Example": 검색 결과에 O'Reilly 목록이 2004-09·Jones & Bartlett Learning으로 나오고 1~4장 제목 일부만 보였다. 목표 기반 행동·퍼지 논리 장의 정확한 제목은 확인하지 못했다(미확인).

## 2. 공간 추론 — 영향력 지도, 위협·위험 지도, 전술 위치 평가의 계산법과 격자 턴제에서의 쓰임

### Takeaway
공간 추론 문헌의 공통 구조는 "칸마다 값을 가진 지도 여러 장을 따로 만들어 두고(아군 위치·적 위협·위험 지대·거리), 결정할 때 필요한 것만 더하고 곱해 한 장으로 합친 뒤 최고·최저 칸을 읽는다"이다. 위치 선택은 "후보 생성 → 조건으로 거르기 → 가중합 점수" 3단으로 하고, 격자 턴제에는 로그라이크 쪽의 다중 출발점 거리 지도(Dijkstra map)가 가장 직접 옮겨진다.

### Cited Findings

#### 2.1 영향력 지도의 기본과 모듈식 전술 영향력 지도 (Modular Tactical Influence Maps)
- (1) 기법: 공간을 격자로 나누고 칸마다 값(힘, 위험, 가치 등)을 둔다. 값은 발원지에서 퍼지며 거리에 따라 줄고, 여러 발원지의 값은 더한다. 아군을 양수, 적을 음수로 넣으면 "강하게 우리 땅 ~ 약하게 우리 땅"의 지형이 나온다. 불·함정 같은 환경 위험도 같은 방식으로 넣는다 — [Dave Mark, "Modular Tactical Influence Maps", Game AI Pro 2권 30장, 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter30_Modular_Tactical_Influence_Maps.pdf)
- 감쇠 식: 선형 Influence = MaxValue − (MaxValue × Distance / MaxDistance) (식 30.1). 다항 꼴은 (Distance/MaxDistance)에 지수 2(식 30.2) 또는 4(식 30.3)를 붙인다. 지수 4는 "사거리 대부분에서 위협이 비슷하다가 끝에서만 떨어지는" 위협 지도에 쓴다. 최댓값이 발원지에 있을 필요는 없다(투석기는 사거리 고리에서 최대) — [Mark 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter30_Modular_Tactical_Influence_Maps.pdf)
- 장애물이 있으면 직선 거리 대신 시야가 닿는 칸에만 퍼뜨리거나(직사 위협), 경로 거리를 쓴다(이동 위협). 경로 거리는 발원지에서 Dijkstra 탐색으로 주변 칸 거리를 미리 구해 쓰는 것이 흔한 해법이지만 비용이 든다고 적는다 — [Mark 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter30_Modular_Tactical_Influence_Maps.pdf)
- 지도 종류: 기본 지도는 진영마다 두 장 — 근접(proximity) 지도("곧 갈 수 있는 곳", 선형 감쇠, 반경은 이동 속도)와 위협(threat) 지도("칠 수 있는 곳", 4차 감쇠, 반경은 사거리). 여기에 0~1로 정규화된 틀(template)을 미리 만들어 도장 찍듯 더하고, 강한 유닛은 틀에 배율(예 3배)을 곱해 찍는다 — [Mark 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter30_Modular_Tactical_Influence_Maps.pdf)
- 개인 관심 틀(personal interest template)과 작업 지도(working map): 결정하는 유닛 주변만 잘라 낸 작은 지도에 필요한 기본 지도를 배율과 함께 더하고, 관심 틀을 곱해 가까운 곳을 우선한다. 보조 연산은 정규화(최댓값으로 나눔: 최대 1.4인 지도에서 0.7은 0.5가 됨)와 뒤집기(1 − 값) — [Mark 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter30_Modular_Tactical_Influence_Maps.pdf)
- 조합 예(recipe): ① 광역 공격 지점 = 적 근접 지도 + (−0.5 × 아군 근접 지도) → 관심 틀 곱 → 최고 칸 ② 안전한 곳 = 적 근접(또는 위협) 지도를 뒤집기 → 관심 틀 곱 → 최고 칸 ③ 가까운 전선 = 적 위협 × 아군 위협 → 정규화 → (−0.5 × 자신을 뺀 아군 간격 지도) 더하기 → 관심 틀 곱. ③은 아군이 전선을 따라 서로 떨어져 서는 행동을 만든다 — [Mark 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter30_Modular_Tactical_Influence_Maps.pdf)
- 쓰임 세 가지: 한 칸의 상태 묻기(내 자리의 적 위협 합), 표적 정하기(최고 칸의 위치), 이동 목적지 정하기. 지도는 지시를 내리지 않고 정보만 주며, 판단은 각 유닛의 의사결정 구조가 한다. 모두가 같은 지도를 공유하므로 유닛별 중복 계산이 없고 무리 행동 비슷한 것이 나온다 — [Mark 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter30_Modular_Tactical_Influence_Maps.pdf)
- 갱신: 실시간 게임에서 1초마다 0으로 지우고 다시 찍었다. 0.5초보다 잦을 필요도, 2초보다 드물어서도 안 된다고 권한다 — [Mark 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter30_Modular_Tactical_Influence_Maps.pdf)
- (2) 원전: 위 장. 이 장이 드는 앞선 문헌은 Paul Tozour, "Influence Mapping"(Game Programming Gems 2, 2001, 287~297쪽)과 Steven Woodcock, "Recognizing Strategic Dispositions: Engaging the Enemy"(AI Game Programming Wisdom, 2002, 221~232쪽) — [Mark 2015 참고문헌](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter30_Modular_Tactical_Influence_Maps.pdf). 관련 발표 "Spatial Knowledge Representation through Modular Scalable Influence Maps"(Dave Mark, GDC 2018 AI Summit)와 "Lay of the Land: Smarter AI Through Influence Maps"(Champandard·Dill·Isla, GDC 2011)는 검색 결과로만 확인했다(미열람).
- 유틸리티와의 결합: 영향력 지도 값은 고려 요소의 입력으로 들어간다(위험 지대 회피, "대상 주변 아군 수" 제한) — [Lewis 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- (3) 격자 턴제 적용 [해석]: 턴제 격자에서는 근사 감쇠 곡선 대신 정확한 값을 쓸 수 있다. 근접 지도는 "이번 턴 이동 가능 칸"(이동력 BFS), 위협 지도는 "이동 후 공격이 닿는 칸의 예상 피해 합"으로 계산한다. 갱신 주기는 시간이 아니라 "계획 중 유닛 하나를 확정할 때마다"가 된다. 실시간 문헌의 틀 찍기 최적화는 격자가 작으면 필요 없고, 장애물 때문에 틀이 맞지 않는다는 원문의 한계가 격자 SRPG에서는 기본 상황이다.
- (4) 한계와 대안: 틀 찍기는 이동을 막는 장애물이 많으면 맞지 않아 경로 거리 계산이 필요하고 비용이 든다. 칸 크기를 조금만 줄여도 칸 수가 크게 늘어 메모리와 계산이 는다 — [Mark 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter30_Modular_Tactical_Influence_Maps.pdf)
- 옮겨 쓸 점 [해석]: 환경 기믹 위험 예측은 "위험 지도" 한 장으로 따로 두고(발동 턴까지 남은 턴 수로 값 조절), 플레이어 위협 지도·아군 간격 지도와 배율을 달리해 합치면 성향 프리셋별 배율표가 곧 "조합 예"가 된다(겁 = 위협 지도 배율 큼, 돌격 = 전선 지도 배율 큼). 지도별로 따로 저장해 두면 의사결정 시각화에서 층별로 켜고 끌 수 있다.

#### 2.2 Dijkstra 지도와 다중 출발점 거리장 (Dijkstra Maps, Distance Fields)
- (1) 기법: 목표 칸을 0, 나머지 바닥 칸을 아주 큰 수로 두고, 각 칸이 가장 낮은 이웃보다 2 이상 크면 "가장 낮은 이웃 + 1"로 고치는 훑기를 변화가 없을 때까지 반복한다. 결과는 칸마다 가장 가까운 목표까지의 걸음 수이고, 유닛은 낮은 쪽으로 굴러 내려가면 된다 — [RogueBasin, "The Incredible Power of Dijkstra Maps"(저자 표기 없음, 글쓴이가 Brogue 개발 중 만든 기법이라고 밝힘, 최종 수정 2022-09-11)](http://www.roguebasin.com/index.php/The_Incredible_Power_of_Dijkstra_Maps)
- 도망 지도: 플레이어(와 그 아군) 기준 거리 지도의 모든 값에 음수 계수(글에서는 −1.2 근처)를 곱한 뒤 다시 훑는다. 단순히 멀어지는 것이 아니라 문 같은 탈출구로 향하고, 막히면 플레이어 옆을 스쳐 달아나는 행동이 나온다. 계수 절댓값이 클수록 가까운 안전보다 먼 안전을 택하고 기둥 돌기가 늘어난다 — [RogueBasin](http://www.roguebasin.com/index.php/The_Incredible_Power_of_Dijkstra_Maps)
- 욕구 조합: 욕구 종류마다 지도 한 장(플레이어, 보물, 아군, 소리 등)을 만들고 몬스터마다 욕구별 계수(양수 = 끌림, 음수 = 회피, 0 = 무관심)를 둔다. 갈 수 있는 방향마다 "계수 × 그 방향 칸의 지도 값"의 합을 구해 가장 좋은 방향으로 간다. 지도는 목표가 바뀔 때만 다시 계산하면 된다 — [RogueBasin](http://www.roguebasin.com/index.php/The_Incredible_Power_of_Dijkstra_Maps)
- 시간 제약과 지형 위험: 용암 호수의 모든 육지 칸을 목표로 한 지도를 미리 만들어 "여기서 빠져나오는 데 몇 턴"을 재고, 부유 효과 남은 턴보다 길면 경고하거나 그 칸을 통행 불가로 본다 — [RogueBasin](http://www.roguebasin.com/index.php/The_Incredible_Power_of_Dijkstra_Maps)
- 다중 출발점 BFS: 출발점을 모두 거리 0으로 큐에 넣고 보통의 BFS를 돌리면 한 번에 "가장 가까운 출발점까지의 거리"가 나온다. 칸마다 어느 출발점에서 왔는지를 함께 저장하면 영역 나누기(보로노이 비슷한 것)가 된다. 이동 비용이 다르면 Dijkstra로 바꾼다. 출발점 종류별로 거리장을 따로 두고 나중에 min·max·합·차로 합치면 영향력 지도가 되며, 따로 두면 일부를 끄고 켜기 쉽다 — [Red Blob Games, "Distance to any"(2014-04-14 작성, 이후 갱신)](https://www.redblobgames.com/pathfinding/distance-to-any/)
- (2) 원전: 위 두 글.
- (3) 격자 턴제 적용: 이 기법은 원래 격자 턴제(로그라이크)용이라 그대로 쓴다 — [RogueBasin](http://www.roguebasin.com/index.php/The_Incredible_Power_of_Dijkstra_Maps). [해석] SRPG에서는 걸음 수를 이동력으로 나눠 "몇 턴 거리"로 바꾸면 "다음 턴에 누가 닿는가"를 바로 읽을 수 있다.
- (4) 한계: 대각 이동을 허용하면 벽 모서리를 통과하지 않도록 따로 검사해야 한다. RogueBasin 글은 원거리 유닛의 행동은 다루지 않는다 — [RogueBasin](http://www.roguebasin.com/index.php/The_Incredible_Power_of_Dijkstra_Maps)
- 옮겨 쓸 점 [해석]: 겁 성향의 후퇴 위치는 "플레이어에게서 가장 먼 칸"이 아니라 도망 지도(음수 계수 후 재훑기)로 고르면 막다른 곳에 몰리는 행동이 줄어든다. 기믹 위험은 "안전 칸까지 몇 턴"을 미리 구해 발동까지 남은 턴과 비교하는 용암 예제가 그대로 맞는다.

#### 2.3 전술 위치 평가 (Tactical Position Selection) — 생성·조건·가중치
- (1) 기법: ① 후보 점 생성(주변 엄폐 지점 수집 또는 격자 생성) ② 조건(Conditions)으로 걸러내기(최소 거리, 엄폐 방향 등, 모두 통과해야 유효) ③ 가중치(Weights)로 점수 매기기 ④ 최고점을 이동 목표로. 질의 하나에 여러 선택지를 순서대로 두어 앞의 것이 실패하면 다음 것으로 넘어간다. 본문 예제 질의의 가중치는 약한 엄폐 −10, 자신과의 거리 −1.0이다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 같은 기준어(거리 등)에 min·max를 붙이면 조건이 되고, 그냥 쓰면 가중치가 되는 질의 언어를 쓴다. 질의는 실행 중에 고쳐 다시 읽을 수 있다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 유용한 기준: "상대보다 먼저 닿을 수 있는 점만"(canReachBefore, 상대와 같은 속도라 가정하고 상대에게 더 가까운 점을 버림 — 좋은 행동에 워낙 중요해서 기본값으로 둘 만하다고 적음), 이미 다른 유닛이 향하고 있는 엄폐 지점은 고르지 않기(이때 눈에 띄는 시각 디버깅을 권함) — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 고른 점의 유지: 일단 향하기 시작한 점은 조금 덜 좋아졌다고 바꾸면 인공적으로 보인다. 그 점 하나만 생성하고 핵심 조건만 검사하는 간단한 "아직 쓸 만한가" 질의로 주기적으로 확인하고, 실패할 때만 전체 질의를 다시 돌린다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 평가 순서: 값싼 조건 먼저 → 가중치로 정렬 → 비싼 조건(시야 검사 등)은 점수 높은 것부터 하나가 통과할 때까지만. 비싼 가중치에는 이 방법이 통하지 않는다고 덧붙인다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 맥락 분리: 모든 상황을 하나의 큰 질의로 풀지 말고 행동(측면 이동, 후퇴, 엄호)과 환경별 질의로 쪼갠다. 질의가 실패하면 그 사실이 상위 틀(행동 트리·FSM)의 입력이 된다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- (2) 원전: 위 장(CryEngine의 TPS 시스템 기반). 이 장이 드는 앞선 문헌은 Straatman·Beij·van der Sterren, "Dynamic Tactical Position Evaluation"(AI Game Programming Wisdom 3, 2006, 389~403쪽) — [Jack 2013 참고문헌](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf). 관련 장으로 Zielinski "Asking the Environment Smart Questions"(1권 33장), Eric Johnson "Guide to Effective Auto-Generated Spatial Queries"(3권 26장), Eric Johnson "Taming Spatial Queries – Tips for Natural Position Selection"(Online Edition 5장)가 목차에 있다(본문 미열람) — [Game AI Pro 목차](http://www.gameaipro.com/)
- (3) 격자 턴제 적용 [해석]: 후보 생성은 "이동 가능 칸 전체"로 자명하고 칸 수가 적어 실시간 문헌의 시간 분할 최적화는 대부분 필요 없다. canReachBefore는 "플레이어 유닛이 다음 턴에 먼저 밟을 수 있는 칸은 거점 후보에서 제외"로 옮겨진다. "아직 쓸 만한가" 재검사는 턴을 넘기는 목적지(여러 턴짜리 이동)에만 해당한다.
- (4) 한계: 유닛이 각자 최선을 고르면 서로 자리를 빼앗는다(소총수가 척탄병에게 좋은 자리를 차지). 분대 단위 질의로 풀 수 있지만 행동들이 강하게 묶여 확장하기 어려워진다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 옮겨 쓸 점 [해석]: 이동 칸 평가에서 "퇴로·엄폐·사거리" 항을 가중치로만 두지 말고 성향별 조건으로 일부 바꾼다(예: 겁 성향은 "다음 턴 예상 피해가 현재 체력 이상인 칸 무효"). 평가 순서 규칙(값싼 조건 → 점수 → 비싼 검사)은 빔 탐색의 후보 확장 순서에도 그대로 쓸 수 있다.

#### 2.4 영역 분할과 길목 찾기 (Regions, Chokepoints)
- (1) 기법: 칸 단위로는 선택지가 너무 많으므로 지도를 "한 종류의 공간으로만 이루어지고 너무 크지 않은" 영역으로 나눠 그 위에서 추론한다. 타일 지도에서는 왼쪽 아래 빈 칸에서 시작해 동질적인 최대 직사각형을 키우고, 너무 크면 쪼개고, 너무 작은 조각은 이웃에 붙이는 탐욕 채우기를 썼다(2005년 기기에서 큰 지도는 20초 넘게 걸려 불러올 때만 실행) — [Dill, "Spatial Reasoning for Strategic Decision Making", Game AI Pro 2권 31장, 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter31_Spatial_Reasoning_for_Strategic_Decision_Making.pdf)
- 길목: 어떤 영역이 이웃 영역들을 그 영역으로만 이어지는 두 무리로 가르면 길목이다. 전역 검사는 비싸고 너무 엄격하므로 탐색 깊이를 제한한 국소 검사를 쓰며, 깊이는 5~10 정도가 적당하다고 적는다. 막다른 곳과 길목은 충분히 좁을 때만 의미가 있다 — [Dill 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter31_Spatial_Reasoning_for_Strategic_Decision_Making.pdf)
- 이 장은 "게임을 너무 어렵게 만들지 않으려고 공간 추론을 뺀다"는 변명에 반대한다. 균형은 적을 약하게 하거나 의도적 실수를 넣는 식으로 따로 맞출 수 있고, 적이 공간을 잘 쓰는 모습에서 플레이어가 배우는 것이 숙달의 재미라고 주장한다 — [Dill 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter31_Spatial_Reasoning_for_Strategic_Decision_Making.pdf)
- (2) 원전: 위 장(RTS Kohan II의 전략 AI 기반). 같은 저자의 "Prioritizing Actions in a Goal-Based RTS AI"(AI Game Programming Wisdom 3, 2006, 321~330쪽)가 짝이 되는 글로 인용된다 — [Dill 2015 참고문헌](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter31_Spatial_Reasoning_for_Strategic_Decision_Making.pdf)
- (3) 격자 턴제 적용 [해석]: 스테이지가 작고 손으로 만든 SRPG 맵에서는 자동 분할보다 디자이너 표시(원문도 미리 만든 맵에는 손 표시가 가장 통제가 좋다고 적음)가 맞다. 길목 표시는 길막·포위 판단의 입력이 된다.
- (4) 한계: 지형이 바뀌는 게임에서 영역을 다시 계산하는 일은 어렵다고 경고한다 — [Dill 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter31_Spatial_Reasoning_for_Strategic_Decision_Making.pdf)
- 옮겨 쓸 점 [해석]: 길막 평가 항은 "그 칸을 막으면 플레이어의 최단 경로가 몇 걸음 늘어나는가"(거리 지도 두 번 계산의 차)로 정의하면 영역 분할 없이도 길목 개념을 수치로 쓸 수 있다.

#### 2.5 교과서: Millington "AI for Games" 3판
- 서지: Ian Millington, "AI for Games, Third Edition", CRC Press, 저작권 연도 2019, 1030쪽. 장 구성은 1 Introduction, 2 Game AI, 3 Movement, 4 Pathfinding, 5 Decision making, 6 Tactical and Strategic AI, 7 Learning, 8 Board Games, 9 Execution Management, 10 World Interfacing, 11 Tools and Content Creation, 12 Designing Game AI, 13 AI-Based Game Genres — [Routledge 도서 페이지](https://www.routledge.com/AI-for-Games/Millington/p/book/9781138483972)
- 부 구성은 I AI and Games, II Techniques, III Supporting Technologies, IV Designing Game AI — [Perlego 도서 페이지](https://www.perlego.com/book/1557611/ai-for-games-third-edition-pdf)
- 6장의 절(Waypoint Tactics, Tactical Analyses, Tactical Pathfinding, Coordinated Action)은 검색 결과의 O'Reilly 목록 요약으로만 보았고 페이지는 403으로 열지 못했다(미확인).
- 옮겨 쓸 점 [해석]: 발표 자료에서 "영향력 지도·전술 분석·협동 행동·실행 관리"의 교과서 출처로 장 번호까지만 인용하고, 절 이름은 책을 직접 확인한 뒤 적는다.

### Inferences
- 실시간 문헌의 감쇠 곡선·틀·갱신 주기는 "정확한 계산이 비싸서 쓰는 근사"다. 칸 수가 수백 개 수준인 격자 턴제에서는 이동 범위·공격 범위·예상 피해를 정확히 계산해 지도에 넣을 수 있으므로, 옮길 것은 근사식이 아니라 "지도를 종류별로 따로 두고 배율로 조합한다"는 구조와 조합 예다.
- Mark의 "관심 틀 곱하기"는 턴제에서는 "이번 턴에 닿을 수 있는 칸만 남기기"라는 정확한 가림(mask)으로 바뀐다.
- 위치 평가의 3단 구조(생성·조건·가중치)와 영향력 지도 조합은 경쟁 기법이 아니다. 영향력 지도 값이 가중치 항의 입력이 된다(Lewis의 장이 실제로 그렇게 씀).

### Gaps
- Millington 3판 6장·9장의 절 구성과 본문은 확인하지 못했다(출판사 페이지에는 장 제목만 있고 O'Reilly 페이지는 403).
- Tozour(2001), Woodcock(2002), Straatman 외(2006) 원문은 열지 못했고 서지는 다른 장의 참고문헌으로 확인했다. AI Game Programming Wisdom 시리즈 목차 사이트(aiwisdom.com)는 접속 오류로 열지 못했다.
- GDC 2011 "Lay of the Land"(https://gdcvault.com/play/1014499/Lay-of-the-Land-Smarter), GDC 2018 Dave Mark 영향력 지도 발표(https://gdcvault.com/play/1025243)는 검색 결과로만 확인했다(미열람).
- 엄폐 방향·고저차·시야선(LOS)을 격자 턴제에서 점수로 만드는 구체 식을 기법 문헌 수준에서 다룬 글은 찾지 못했다(게임별 해부 조사에서 다룰 영역).
- Game AI Pro 3권 27장 "The Role of Time in Spatio-Temporal Reasoning"(Wetzel·Anderson)은 시간에 따른 위험 예측과 관련 있어 보이지만 본문을 읽지 못했다.

## 3. 여러 유닛의 협동 — 집중 공격, 대상 배정, 행동 순서, 길막·포위·진형, 분대 조정자와 탐욕 선택을 넘는 방법

### Takeaway
문헌의 룰 기반 협동 기법은 세 층으로 정리된다. (a) 유닛이 차례로 계획하되 앞 유닛의 확정 행동이 반영된 가상 세계 상태 위에서 계획하기 (b) 유닛 위의 조정자(목표 배정, 분대, 무대 감독)가 역할·자리·공격 허가를 나눠 주기 (c) 유닛별 탐욕의 한계는 "턴 전체를 유닛별 행동으로 쪼개 중요한 것부터 탐색"하거나 "규칙 묶음이 낸 소수 후보만 조합 탐색"해서 넘기. 유닛마다 약 12개 선택지에 16유닛이면 12^16 조합이라는 수치가 왜 전수 탐색이 안 되는지의 근거로 쓰인다.

### Cited Findings

#### 3.1 공유 가상 세계 상태 위의 순차 계획 (WorldState Pre-planning)
- (1) 기법: 능력(ability)마다 실제 게임 상태 대신 가상 세계 상태(체력, 위치, 상태 효과)에 결과를 모의 적용하는 기능을 둔다. 모든 적 유닛은 현재 세계 상태를 보고 결정하고, 행동을 확정한 뒤 그 결과를 세계 상태에 반영해 다음 유닛이 본다. 이렇게 해서 두 유닛이 같은 칸을 고르거나 아군이 사선에 끼어드는 문제를 계획 단계에서 막는다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 모의 적용은 "확정한 뒤"에만 한다. 확정 전에 결과를 보면 빗나갈 사격을 아예 하지 않는 AI가 되어 속임수가 되고 재미도 없다고 적는다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 계획 실패 시 그 가지가 세계 상태에 가한 변경을 되돌린다. 실행 중 예상과 다른 일이 생기면(플레이어의 경계 사격 등) 중단(interruption)을 걸어 새 세계 상태에서 전체 계획을 다시 세우며, "이번 턴에 이미 공격했음" 같은 사실은 칠판(blackboard) 변경 기록으로 관리한다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 순서로 만드는 협동: 엄폐에서 밀어내는 능력을 가진 유닛이 먼저 계획하게 우선권을 준다. 밀려난 대상은 명중률이 크게 올라 뒤에 계획하는 유닛이 득을 본다. 아군 강화는 사격 전에 일어나게 한다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 설계 교훈: 이 방식은 능력과 효과의 모의 실행이 필요하고 그 노력을 과소평가하지 말라, 세계 상태를 AI만이 아니라 모든 시스템의 기본으로 삼으라고 맺는다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- (2) 원전: 위 장(턴제 전술 게임 Gears Tactics의 사례지만 구조는 일반적).
- (3) 격자 턴제 적용: 원문이 턴제다. 격자가 없는 자유 이동이라 표본 점과 광선 검사가 많이 들었다는 점이 다르고, 격자 게임은 이 비용이 작다 [해석].
- (4) 한계: 순차 확정은 앞 유닛의 선택이 뒤 유닛의 더 좋은 조합을 막을 수 있는 탐욕이다. 원문은 계획 순서 우선권으로만 보완한다. 대안은 3.5.
- 옮겨 쓸 점 [해석]: 빔 탐색의 각 가지가 바로 "가상 세계 상태 하나"다. Gears의 원칙 중 "확률 결과를 미리 들여다보지 않는다"는 빔 탐색에도 적용해, 확률 공격은 기대값(또는 최악값)으로만 평가하고 난수 결과를 가지 안에서 굴려 보지 않는다.

#### 3.2 목표·역할 배정과 계층 조정자 (Goal Assignment, Squad/Commander, Coordinator)
- (1) 기법 — 목표 배정: 목표 인스턴스(예: 쓰러진 적마다 "처형" 목표)를 만들고, 우선순위 규칙(거리 등으로 최소~최대 사이 보간), 배정 가능 최대 유닛 수, 유닛 종류별 기본 점수(예: 한 종류 1.0, 다른 종류 0.9에 거리 가중)를 데이터로 적는다. 배정된 유닛은 그 목표용 하위 행동 트리로 계획하고 결과를 목표 시스템에 보고하며, 시스템은 긴급도를 갱신해 다시 정렬한다. 한 유닛만 맡아야 하는 일(쓰러진 아군 살리기)을 여러 유닛이 동시에 택하는 문제를 이 층이 막는다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 3층 계층: 지휘관(게임 모드를 이해하고 목표와 봇을 분대에 배정) → 분대(구성원에게 명령을 보냄, 직접 행동하지 않음) → 개인(대상·위치·무기를 스스로 고르는 자율 에이전트). 명령은 아래로, 정보(완수·실패 임박)는 위로 흐른다. 분대는 구성원을 세세히 조종하지 않는다. 분대 배정은 목표는 많고 봇은 적어 만들기 어려웠고 HTN 기반 지휘관으로 다시 표현했다고 적는다 — [Straatman 외, "Hierarchical AI for Multiplayer Bots in Killzone 3", Game AI Pro 1권 29장, 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter29_Hierarchical_AI_for_Multiplayer_Bots_in_Killzone_3.pdf)
- 분대를 독립 AI 개체로: 분대가 "지금 무엇을 이루려는가, 누가 어떤 역할인가, 어디서 하는가"를 정하고 개인은 수행 방법을 정한다. 역할은 개인 행동 계층의 정해진 자리에 끼워 넣는 하위 행동 묶음이라, 새 역할을 추가할 때 기존 행동을 고칠 필요가 없고 더 높은 우선순위 행동이 자연히 앞선다 — [Karlsson, "Squad Coordination in Days Gone", Game AI Pro Online Edition 12장, 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter12_Squad_Coordination_in_Days_Gone.pdf)
- 자신감(Confidence)으로 공세·수세 정하기: 아군 쪽 인지 전력과 적 쪽 인지 전력의 비를 임계값과 비교해 5단계(공황, 걱정, 중립, 자신, 영웅)로 바꾼다. 분대 값은 구성원 평균을 중립 쪽으로 반올림한다. 분대가 처치한 적의 전력은 아군 쪽에, 잃은 아군의 전력은 적 쪽에 더한다. 공황에 빠진 구성원의 전력은 적 쪽에 더해져 공황이 번진다. 효과는 시간이 지나며 줄어든다 — [Karlsson 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter12_Squad_Coordination_in_Days_Gone.pdf)
- (2) 원전: 위 장들. 과제-유닛 탐욕 배정의 턴제 전략판은 1.5의 Welch(2007).
- (3) 격자 턴제 적용 [해석]: 계층은 "스테이지 지휘관(목표 배정) → 조(역할·자리) → 유닛(칸·대상)"으로 옮겨진다. 자신감 값은 턴마다 한 번 계산하면 되고, 겁 성향의 후퇴 기준으로 쓸 수 있다.
- (4) 한계: 분대 단위로 묶으면 행동이 강하게 결합돼 확장이 어렵다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf). 분대 배정 규칙은 손으로 맞추기 어렵다 — [Straatman 외 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter29_Hierarchical_AI_for_Multiplayer_Bots_in_Killzone_3.pdf)
- 옮겨 쓸 점 [해석]: 성향 프리셋을 유닛 고정 값으로만 두지 말고, 전황 비(아군 전력/적 전력)로 "겁 ↔ 돌격" 사이를 옮기는 자신감 층을 얹으면 같은 유닛이 전황에 따라 다르게 보인다. 처치·손실을 전력 비에 넣는 방식은 계산이 싸고 설명하기 쉽다.

#### 3.3 공격 허가와 수용량 (Kung-Fu Circle, "Belgian AI") — 집중 공격의 상한
- (1) 기법: 대상(주로 플레이어)을 둘러싼 8칸 격자와 두 수용량을 둔다. 격자 수용량은 그 대상을 공격하러 붙을 수 있는 적의 "격자 무게" 합의 상한, 공격 수용량은 동시에 진행 중인 공격의 "공격 무게" 합의 상한이다. 본문 예: 병사 격자 무게 4, 트롤 8, 플레이어의 공격 수용량 10, 트롤의 돌진 6·곤봉 4. 유닛은 중앙의 무대 감독(stage manager)에게 자리와 공격 허가를 요청하고, 공격 직후 자리를 반납해 다른 유닛에게 차례가 돌아간다 — [Dawe, "Beyond the Kung-Fu Circle: A Flexible System for Managing NPC Attacks", Game AI Pro 1권 28장, 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter28_Beyond_the_Kung-Fu_Circle_A_Flexible_System_for_Managing_NPC_Attacks.pdf)
- 허가가 없는 유닛은 바깥 원 밖에서 빈 자리 앞에 서서 기다리는데, 이것만으로 서로를 몰라도 자연스러운 에워싸기가 나온다. 누가 공격 중인지 플레이어에게 분명해진다 — [Dawe 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter28_Beyond_the_Kung-Fu_Circle_A_Flexible_System_for_Managing_NPC_Attacks.pdf)
- 난이도: 유닛별 무게는 그대로 두고 플레이어의 두 수용량만 바꾸면 난이도가 바로 조절된다 — [Dawe 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter28_Beyond_the_Kung-Fu_Circle_A_Flexible_System_for_Managing_NPC_Attacks.pdf)
- 같은 생각의 유틸리티 표현: "대상 주변에 이미 아군이 충분하면 돌진 점수를 낮춘다" — [Lewis 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- (2) 원전: 위 장(실시간 액션 RPG Kingdoms of Amalur: Reckoning).
- (3) 격자 턴제 적용 [해석]: 실시간의 "동시에 공격 중인 수"는 턴제에서 "한 턴에 한 플레이어 유닛이 받는 공격 수·예상 피해 합"으로 바뀐다. 상한을 평가식의 벌점이나 계획의 조건으로 넣으면 "집중 공격은 하되 한 턴 즉사 몰아치기는 난이도에 따라 제한"이 된다. 격자 SRPG의 인접 4칸·8칸은 원문의 8칸 격자와 그대로 대응한다.
- (4) 한계: 수용량만으로는 같은 종류의 공격이 동시에 몰리는 것을 막지 못해(수용량이 커지는 높은 난이도와 같은 종류 적이 많은 전투에서 특히) 개체별·종류별·전역 쿨다운을 따로 두었다고 적는다 — [Dawe 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter28_Beyond_the_Kung-Fu_Circle_A_Flexible_System_for_Managing_NPC_Attacks.pdf)
- 옮겨 쓸 점 [해석]: 난이도 단계를 "수치 보정"이 아니라 "한 턴에 한 대상에게 허용하는 예상 피해 합의 상한(체력 대비 비율)"이라는 행동 규칙으로 만들 수 있고, 이 값은 시뮬레이터에서 승률과의 관계를 바로 잴 수 있다.

#### 3.4 진형과 자리 다툼 — 분대 중심, 전선·차로, 자리 예약
- 분대 중심(squad center): 분대원 평균 위치를 중심으로 두고 각자의 위치 질의가 그 근처를 택하게 한다. 가중치로 넣으면 다른 가중치와 균형을 맞춰야 하므로 "중심에서 최대 거리" 조건(후보 생성 반경)으로 넣는 편이 낫다. 앞선 구성원은 유효한 전진 지점이 없어 기다리게 되고, 뒤가 따라오면 중심이 전진해 느슨한 번갈아 전진이 저절로 나온다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 자리 다툼: 여러 유닛의 질의가 동시에(특히 여러 스레드에서) 같은 점을 고를 수 있다. 질의마다 예비 결과를 한두 개 더 돌려주는 것으로 해결한다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 전선(Frontline): 분대 무게중심에서 적 무게중심으로의 방향, 전선 폭(적의 좌우 퍼짐과 "분대원을 최소 간격으로 나란히 세운 폭" 중 큰 값), 분대가 들어가면 안 되는 중립 지대, 적 통제 지역으로 이루어진다. 전선을 구성원 수만큼의 차로(lane)로 나눠 전체 이동 거리가 최소가 되게 배정해 뭉침과 사선 겹침을 막는다. 양측이 뒤섞이면 플레이어가 누가 이기는지, AI가 무슨 의도인지 읽기 어려워진다는 것이 이 구조의 동기다 — [Karlsson 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter12_Squad_Coordination_in_Days_Gone.pdf)
- 전선 따라 벌려 서기는 영향력 지도 조합(적 위협 × 아군 위협 − 아군 간격)으로도 만들 수 있다 — [Mark 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter30_Modular_Tactical_Influence_Maps.pdf)
- (3) 격자 턴제 적용 [해석]: 차로 배정은 격자에서 "전선에 수직인 열 묶음"으로 옮겨지고, 중립 지대는 "플레이어의 다음 턴 공격 범위"로 정의할 수 있다. 자리 예약은 3.1의 가상 세계 상태가 이미 해결한다.
- (4) 한계: 길막(통로 막기)·포위를 룰 기반으로 직접 다룬 범용 기법 글은 이번에 연 문헌에 없었다(Gaps 참조).
- 옮겨 쓸 점 [해석]: 역할 성향의 후위 유닛에는 "전선 뒤 차로 유지" 조건을, 돌격 성향에는 중립 지대 진입 허용을 주면 진형이 성향 차이로 드러난다. 뒤섞임을 피하라는 Days Gone의 동기는 적 의도 표시의 가독성과도 맞닿는다.

#### 3.5 유닛별 탐욕 선택의 한계와 그것을 넘는 방법
- 문제의 크기: 한 턴에 여러 유닛에게 명령을 내리는 게임에서 유닛 행동들이 서로 영향을 주면 모든 조합을 봐야 한다. 유닛 하나가 50여 칸·무기 4개·대상 16개를 고를 수 있고, 가지치기 뒤에도 유닛당 약 12개 선택지, 16유닛이면 12^16 조합이다. 다행히 행동들은 대개 서로 크게 영향을 주지 않거나, 영향이 큰 특정 행동이 눈에 띈다 — [Roelofs 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf)
- 휴리스틱만으로는 놓치는 수: 능력 조합, 양측 약점의 맞물림, 유닛을 희생해 몇 턴 뒤 이기는 수 같은 상황 의존적인 수는 휴리스틱으로 적기가 악몽이었다고 적는다. 탐색 대상을 "흥미로워 보이는 수"로 미리 좁히면 AI가 잘린 수를 아예 보지 못해 악용당한다 — [Roelofs 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf)
- 해법 ① 계층적 확장: 턴 전체(move)를 한 번에 펼치지 않고 유닛별 명령(action) 단위로 한 층씩 펼친다. 좋은 명령 A가 확인되면 A를 포함한 조합들에 탐색이 몰린다. 단점: 초반 층에 뚜렷이 좋은 선택이 없으면 시간을 낭비하고, 탐색 공간이 작으면 오히려 손해다 — [Roelofs 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf)
- 해법 ② 확장 순서: 좋은 선택이 뚜렷한 행동 묶음을 먼저 펼친다. 사례에서는 플레이어에 가까운 유닛부터, 행동은 공격·능력 먼저 이동 나중으로 정렬했다. 뻔한 강한 공격을 놓치면 플레이어가 곧바로 AI를 멍청하다고 부르기 때문에 공격을 우선했다. 순서를 모르겠으면 선택 분포의 엔트로피로 점검하거나, 펼칠 때마다 다음 행동 묶음을 무작위로 골라 탐색이 순서를 스스로 찾게 한다(행동 사이에 순서 제약이 없을 때 효과적) — [Roelofs 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf)
- 해법 ③ 가지치기와 부분 결과: 답이 뻔한 유닛(전투에서 먼 유닛은 가까운 엄폐로 가거나 전투 쪽으로 이동)은 탐색에서 빼고 휴리스틱으로 정한다. 시간이 끝났을 때 일부 유닛의 명령만 정해졌으면 나머지는 탐색 중 평균 점수가 좋았던 행동이나 휴리스틱으로 채운다 — [Roelofs 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf)
- 해법 ④ 모의 실행의 추상화: 실제 게임 규칙 대신 "전력(체력·장비·능력)과 위치(엄폐·시야)"만 가진 단순 모델로 교전 결과를 계산한다. 트리 안에서 실제로 고르는 행동은 여전히 합법 수여야 한다 — [Roelofs 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf)
- 성과 수치: 영토 점령 게임에서 이 기법들을 넣은 탐색이 기존 최고 계층형 AI(행동 트리가 가중치를 조정하는 유틸리티 기반)를 상대로 73% 승, 15% 무를 기록했다고 적는다 — [Roelofs 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf)
- 묶음(portfolio) 방식: 전술 범주(방어, 능력 사용, 구매, 공격 배분 같은 국면)마다 여러 "부분 플레이어"(단순 규칙에서 탐색까지)가 부분 행동을 하나씩 제안하고, 범주별 제안의 모든 조합(곱집합)만 상위 탐색(알파-베타나 MCTS)이 본다. 진짜 최적은 아니지만 원래 문제는 애초에 풀 수 없는 크기였다는 논리다. 묶음에 든 제안만 고려되므로 범주 분해와 부분 플레이어의 다양성이 성패를 가른다 — [Churchill·Buro, "Hierarchical Portfolio Search in Prismata", Game AI Pro 3권 30장, 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter30_Hierarchical_Portfolio_Search_in_Prismata.pdf)
- 상태 평가는 공식 대신 "양쪽이 같은 단순 규칙으로 끝까지 두어 보고 이긴 쪽"을 쓰는 대칭 플레이아웃이 더 잘 됐다고 적는다 — [Churchill·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter30_Hierarchical_Portfolio_Search_in_Prismata.pdf)
- 각본 + 탐색: 전체 게임을 둘 수 있는 각본(결정 트리, FSM, 행동 트리)에서 몇몇 결정만 "선택 지점"으로 열어 두고 내다보기 탐색이 고르게 한다. 디자이너는 행동 범위를 통제하고, 탐색은 결과를 평가한다. 선택 지점 수는 강함·속도를 조절하는 매개변수다(적으면 빠르고 예측 가능해 초보자용, 많으면 어렵고 비쌈). 상대 모델이 부정확할수록 맞춤 대응은 위험하고, 모르는 상대에게는 상대에게도 같은 수의 선택을 열어 주는 편이 안전하다 — [Barriga·Stanescu·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter14_Combining_Scripted_Behavior_with_Game_Tree_Search_for_Stronger_More_Robust_Game_AI.pdf)
- 수 잘라내기(move chopping)와 성격: 탐색 폭을 줄이려고 각 층에서 소수의 수만 남긴다(양쪽 10수씩이면 100상태, 2수씩이면 4상태). 무작위로 자르는 대신 성격 휴리스틱(유틸리티)이 매긴 순위로 자르면 성격이 탐색에 반영된다. 공격적 성격은 비공격적 수를 잘라내므로 좋은 수를 놓칠 수 있다는 단점도 적는다 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- 순서만 다른 같은 결과 걸러내기: "A가 Z로, B가 Z로"와 그 역순은 같은 상태다. 수마다 문자열 해시를 만들어 더한 값으로 중복을 걸러낸다. XOR로 합치면 같은 값 둘이 0이 되어 거짓 일치가 날 수 있으니 주의하라고 적는다. 상태 복사 대신 되돌리기(undo) 기록을 쓰고, 탐색 전에 1수 탐색으로 평가기를 검증하고 그 결과를 수 정렬에 쓴다 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- 계획 공간 계획(plan-space planning): 상태 공간에서 행동을 하나씩 잇는 대신, 임무를 과제로 쪼개 나가는 불완전 계획들의 공간을 비용 기반 최선 우선(A*와 비슷)으로 탐색한다. 높은 수준에서 먼저 결정하고, 가장 결정적인 과제(공격)부터 구체화한 뒤 그 결과로 집결·이동을 정하는 "가운데부터" 방식이 탐색할 계획 수를 크게 줄인다. 12개 넘는 부대의 기동을 대부분 200회 미만의 주 반복으로 만들었다(구현은 Ruby, 지형 분석과 경로 탐색 포함 10~30초). 계획에 상위 과제가 남아 있어 사람이 읽는 브리핑과 실행 감시에 쓰기 좋다 — [van der Sterren 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter13_Hierarchical_Plan-Space_Planning_for_Multi-unit_Combat_Maneuvers.pdf)
- 최소한의 내다보기: 정적 규칙 대신 엔진의 모의 실행으로 각 선택의 결과를 재는 1수 탐색만으로도 정적 평가가 잡기 어려운 역학을 잡는다. 다만 당장 피해만 최대화하면 아껴야 할 자원을 낭비하므로 정적 분석과 섞어 쓴다 — [Sturtevant 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter22_Introduction_to_Search_for_Games.pdf)
- (2) 원전: 위 장들. Roelofs와 Churchill의 장은 각각 석사 논문(2015)과 AIIDE 2015 논문을 근거로 든다(학술 원문은 다른 조사 범위).
- (3) 격자 턴제 적용: Roelofs의 두 사례 중 하나와 Nieves·Churchill의 사례가 턴제다. [해석] 빔 탐색은 Roelofs의 계층적 확장을 "층마다 상위 k개만 남기는" 결정론적 형태로 볼 수 있어, 확장 순서·가지치기·부분 결과 처리 권고가 그대로 적용된다.
- (4) 한계: 계층적 확장은 유닛 순서를 잘못 잡으면 좋은 조합에 도달하지 못한다 — [Roelofs 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf). 묶음 방식은 묶음에 없는 수는 절대 두지 않는다 — [Churchill·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter30_Hierarchical_Portfolio_Search_in_Prismata.pdf)
- 옮겨 쓸 점 [해석]: (a) 빔의 유닛 확장 순서를 고정하지 말고 "플레이어에 가까운 유닛·공격 가능한 유닛 먼저"로 정렬하거나 순서를 두세 가지로 바꿔 돌려 가장 좋은 계획을 택한다. (b) 전투에서 먼 유닛은 탐색에서 빼고 규칙으로 처리해 빔 폭을 교전 유닛에 쓴다. (c) 순서만 다른 같은 결과 상태를 합산 해시로 합쳐 빔 자리를 아낀다. (d) 성향 프리셋을 "후보 자르기 기준"으로도 써서 성향이 최종 점수뿐 아니라 탐색 범위에도 드러나게 한다. (e) 시간 초과 시 미확정 유닛은 유닛별 탐욕 선택으로 채운다.

### Inferences
- "유닛별 순차 확정"(Gears)과 "유닛별 층으로 쪼갠 탐색"(Roelofs)은 같은 축 위에 있다. 빔 폭 1이 전자, 폭 무한이 전수 탐색이고, 빔 탐색은 그 사이에서 폭으로 비용을 조절하는 방법이다. 문헌은 빔 탐색을 이름으로 다루지 않지만(Gaps), 순서·가지치기·중복 제거·부분 결과에 관한 권고는 빔에 그대로 해당한다.
- 협동은 대부분 "명시적 협동 규칙"이 아니라 공유 자원(가상 세계 상태, 공격 수용량, 차로, 영향력 지도)을 통해 간접적으로 만들어진다. 유닛이 서로를 몰라도 되는 구조가 확장하기 쉽다는 것이 여러 글의 공통 경험이다.
- 다음 턴 내다보기(플레이어 응수 예측)는 Barriga·Nieves가 "상대도 같은 평가식·같은 각본을 쓴다고 가정"하는 방식으로 다룬다. 각본 플레이어가 있는 시뮬레이터라면 그 각본을 상대 모델로 쓰는 것이 문헌의 "대칭 플레이아웃"에 해당한다.

### Gaps
- 빔 탐색(beam search)을 이름으로 다루며 여러 유닛의 한 턴 계획에 쓰는 실무 글은 이번에 연 문헌에서 찾지 못했다. 관련 논의는 MCTS·알파-베타·묶음 탐색 중심이다.
- 길막(통로 막기)·포위·ZOC를 룰 기반으로 다루는 범용 기법 글을 찾지 못했다. 가까운 것은 에워싸기가 저절로 나오는 수용량 격자(3.3)와 길목 탐지(2.4)다.
- 대상 배정을 헝가리안 알고리즘 같은 최적 배정으로 푸는 실무 글은 확인하지 못했다. 연 글은 모두 정렬 후 탐욕 배정이다.
- AI Game Programming Wisdom 시리즈의 분대 전술 글들(van der Sterren의 "Squad Tactics" 등, Jeff Orkin의 협동 행동 글)은 목차 사이트 접속 실패로 제목·쪽수를 확인하지 못했다(미확인).
- Champandard·Jack·Dunstan, "Believable Tactics for Squad AI"(GDC 2011)는 Jack의 장 참고문헌으로만 확인했다(미열람).

## 4. 재미를 위한 설계 — "최적이 아니라 재미", 의도 미리 보이기, 예측 가능성과 공정함, 난이도, 성향·개성

### Takeaway
문헌의 일관된 주장은 "게임 AI의 목표는 승리 극대화가 아니라 의도한 경험을 만드는 것"이고, 플레이어는 AI의 실제 판단 수준을 거의 구별하지 못하므로(전략 인식은 사실상 0에 가깝고 무작위 AI가 재미 2위) 노력은 판단의 정교함보다 "판단이 보이게 하기"에 써야 한다는 것이다. 속임수는 실제 공정함이 아니라 플레이어가 공정하다고 느끼는가의 문제로 다루며, 난이도는 수치 보정 외에 선택지 묶음·탐색 깊이·공격 수용량 같은 행동 쪽 손잡이로도 만든다.

### Cited Findings

#### 4.1 "좋은 AI" 대 "재미있는 AI" (Soren Johnson, "Playing to Lose: AI and Civilization")
- (1) 내용: Civilization 시리즈의 AI 개발을 다룬 발표로, "좋은(good)" AI와 "재미있는(fun)" AI를 구별하고 Civ의 AI는 두 극단 사이 어딘가에 있어야 한다고 설명한다. 발표는 녹화되지 않아 저자가 원래 음성과 슬라이드로 재구성했다 — [Soren Johnson, Designer Notes 글, 2017-07-20](https://www.designer-notes.com/playing-to-lose-ai-and-civilization-gdc-2008/)
- 발표 예고 글에서 저자는 플레이어가 받아들이는 AI 속임수가 무엇인지 다루고, Civ에는 AI가 사람과 똑같은 게임을 하는 "공정한" 난이도 단계가 있을 수 없다고 주장한다. GDC 2008 강연 일시는 2008-02-21이다 — [Soren Johnson, "A Farewell to Civ", 2008-02-09](https://www.designer-notes.com/?p=74). 슬라이드는 저자 사이트에 압축 파일로 공개됐다 — [Soren Johnson, "Playing to Lose: The Slides", 2008-02-26](https://www.designer-notes.com/?p=79)
- 같은 제목의 2010-08-26 Google Tech Talk판 초록은 "AI가 사람처럼 굴어야 하나, 속여도 되나, 이겨도 되나"를 묻고 개발자가 좋은 AI와 재미있는 AI 사이에서 선택해야 한다고 적는다 — [개인 블로그의 초록 전재, 2011-03-19](https://cedricbaudry.blogspot.com/2011/03/playing-to-lose-ai-and-civilization.html)
- 아래 세부는 그 2010년 영상의 제3자 요약 페이지에서 본 것이다(자동 요약일 수 있고 원 영상·슬라이드는 직접 열지 못함): 좋은 AI는 체스처럼 규칙이 고정되고 대칭이며 성과를 객관적으로 잴 수 있고, 재미있는 AI는 비대칭(플레이어 대 환경)이고 쓸 수 있는 전술을 일부러 제한하며 성과는 주관적이다. 좋은 AI는 이기려고 두고 재미있는 AI는 사실상 지려고 둔다는 한 줄로 요약한다. 목표는 플레이어가 이기거나 적어도 왜 졌는지 이해하는 것이다 — [rosetta.to의 영상 요약](https://rosetta.to/u/googletechtalks/playing-to-lose-ai-and-civilization-soren-johnson)
- 같은 요약의 난이도·속임수 부분: 난이도는 AI를 멍청하게 만들어서가 아니라 생산 비용 보정으로 만든다(가장 쉬운 단계는 AI 비용 50% 증가, 가장 어려운 단계는 40% 감소, 중간 단계가 대략 동등). 사람은 저장 불러오기 등 AI에게 없는 수단이 있어 AI는 모든 단계에서 도움이 필요하다. 사람은 속임수를 판단하는 데 서툴러서 없는 속임수를 의심하고 있는 속임수를 놓친다 — [rosetta.to의 영상 요약](https://rosetta.to/u/googletechtalks/playing-to-lose-ai-and-civilization-soren-johnson)
- 같은 요약의 설계 사례: 플레이어가 표적 도시를 비워 AI 함대를 헛돌게 하는 악용에는 표적 갱신을 무작위 턴 간격(예 8턴이나 12턴)으로 하고 플레이어가 조작할 수 있는 일시적 정보를 무시하는 것으로 대응했다. AI는 건물·기술을 이름이 아니라 효과로 추상적으로 평가하고, 요소에 가중치를 주고 상황 보정과 무작위 잡음을 더해 결정한다. AI 성격은 XML 데이터로 정의된다 — [rosetta.to의 영상 요약](https://rosetta.to/u/googletechtalks/playing-to-lose-ai-and-civilization-soren-johnson)
- (3) 격자 턴제 적용 [해석]: 진영 턴제 SRPG의 적은 대개 비대칭(수가 많고 약한 적 대 소수의 플레이어 유닛)이라 Johnson의 구분에서는 "재미있는 AI" 쪽에 가깝다. 적 AI의 품질 지표를 승률만으로 잡으면 "좋은 AI" 기준으로 재는 셈이다.
- (4) 한계: 위 세부 수치(50%, 40%)는 1차 자료에서 직접 확인하지 못했다.
- 옮겨 쓸 점 [해석]: 시뮬레이터 측정 지표에 승률 외에 "플레이어가 진 판에서 패인이 설명 가능한가"에 해당하는 대리 지표(예: 패배 판의 결정적 턴에 의도 표시가 있었는가)를 따로 둘 근거가 된다. 플레이어가 조작할 수 있는 일시적 정보(미끼 위치 등)에 AI가 매 턴 반응하지 않게 하는 처리는 악용 방지의 구체 예다.

#### 4.2 속임수와 공정함의 인식 (Cheating, Perceived Fairness)
- (1) 내용: 플레이어는 확률 판단에 서툴고, 개발자가 공정하다고 보증해도 의심은 사라지지 않는다. 속임수에서는 인식이 곧 현실이므로 투명성이 해독제라고 주장한다 — [Soren Johnson, "Analysis: Game AI & Our Cheatin' Hearts", Game Developer, 2009-09-14](https://www.gamedeveloper.com/game-platforms/analysis-game-ai-our-cheatin-hearts)
- 대칭 게임과 비대칭 게임: 비대칭 게임에서 속임수(적이 순간이동해 측면을 잡음, 숨은 플레이어를 즉시 발견)는 그냥 나쁜 설계다. 대칭 게임에서는 AI가 경쟁하려면 숨은 도움이 필요한 경우가 많아 어떤 도움이 공정하게 느껴지는지 배워야 한다 — [Johnson 2009-09](https://www.gamedeveloper.com/game-platforms/analysis-game-ai-our-cheatin-hearts)
- 받아들여지는 것과 아닌 것(Civ 사례): 난이도에 따라 커지는 작고 점진적인 생산·기술 할인은 턴 단위로 거의 눈에 띄지 않아 받아들여진다. 전장의 안개 속 공짜 유닛이나 즉시 완성되는 불가사의처럼 플레이어의 여러 턴 노력을 한 번에 지우는 것은 받아들여지지 않는다. 사람도 할 법한 정당한 행동이라도 선두 플레이어에게 일제히 선전포고하는 것처럼 "몰아 때리기"로 보이면 불공정하게 느껴진다 — [Johnson 2009-09](https://www.gamedeveloper.com/game-platforms/analysis-game-ai-our-cheatin-hearts)
- 권고: 자동 균형 장치는 드러내 보이게 만들기, 극적인 한 번의 이점보다 작은 숨은 이점 여러 개, 플레이어에게 해가 되는 무작위 사건은 조심, 숨은 도움이 필요하면 플레이어에게 유리한 쪽으로만 적용하고 AI 쪽은 장비·능력치처럼 보이는 수단으로 조절 — [Johnson 2009-09](https://www.gamedeveloper.com/game-platforms/analysis-game-ai-our-cheatin-hearts)
- 실험 근거: 턴제 전략 실험에서 플레이어는 플레이어에게 유리하게 속이는 AI(뒤에서 주사위를 깎는 AI)를 알아채지 못했고, 속이지 않은 AI가 노골적 속임수로 지목되기도 했다 — [Wetzel·Anderson 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf)
- 정보 속임수와 확률: 탐색형 AI에서 전장의 안개를 무시하고 전체 상태를 보게 하는 것이 가장 쉽지만, AI가 기습을 계속 "맞히면" 플레이어가 의심한다. 대안은 본 적 있는 유닛의 위치를 추정하는 추론 시스템이다 — [Barriga·Stanescu·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter14_Combining_Scripted_Behavior_with_Game_Tree_Search_for_Stronger_More_Robust_Game_AI.pdf). 계획 중에 확률 결과를 미리 보고 빗나갈 공격을 피하는 것도 속임수로 본다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 무작위의 겉보기: 사람은 짧은 구간의 무작위를 무작위로 느끼지 못한다. 최근 10~20개 결과를 기억해 "이상해 보이는 패턴"을 완성하는 값을 버리고 다시 뽑는 걸러진 무작위(filtered randomness)가 제안된다. 규칙이 엄격할수록 덜 무작위가 되고 극단에서는 다음 값을 예측할 수 있게 된다는 한계도 적는다 — [Rabin·Goldblatt·Silva, "Advanced Randomness Techniques for Game AI", Game AI Pro 1권 3장, 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter03_Advanced_Randomness_Techniques_for_Game_AI.pdf)
- (3) 격자 턴제 적용 [해석]: 진영 턴제에서 가장 의심받기 쉬운 것은 "플레이어 턴에 숨겨진 정보를 AI가 아는 것"과 "명중 굴림"이다. 완전 정보·결정론 규칙이면 속임수 여지 자체가 사라진다는 점은 Prismata 장도 장점으로 든다 — [Churchill·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter30_Hierarchical_Portfolio_Search_in_Prismata.pdf)
- 옮겨 쓸 점 [해석]: 난이도 보정을 넣는다면 "한 번에 크게"가 아니라 "작게 여러 곳에", 그리고 가능하면 화면에 드러나는 수단(적 수, 장비, 표시되는 능력치)으로 한다. 한 유닛에 대한 일제 집중은 정당해도 몰아 때리기로 읽히므로 3.3의 상한과 함께 의도 표시로 미리 알린다.

#### 4.3 플레이어는 AI를 어떻게 인식하는가 (Player Perception 실험)
- (1) 내용: Heroes of Might & Magic의 전투 부분을 본뜬 턴제 전략 게임(이동을 없애 대상 선택만 남김)에서 게임 디자인 학생 12명이 AI 22종(만든 것은 51종)과 여러 판씩 두고 재미·현실감·난이도를 5점 척도로 매기고 AI의 전략을 글로 적었다. 실험은 네 번 반복됐고 보고된 것은 마지막 회차다 — [Wetzel·Anderson, "What You See Is Not What You Get: Player Perception of AI Opponents", Game AI Pro 3권 4장, 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf)
- 결과 ① 전략 인식: 다수의 플레이어가 전략을 알아맞힌 AI는 22종 중 2종뿐이었다. 완전 무작위 AI를 무작위라고 알아채지 못한 플레이어가 83%였고, 일관된 규칙을 가진 다른 AI들이 오히려 무작위라고 지목됐다 — [Wetzel·Anderson 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf)
- 결과 ② 난이도 인식: 체감 난이도는 한 종을 빼고 모두 3.0~3.6 사이에 몰렸다. 가장 많이 이긴 AI가 두 번째로 쉬운 AI로 평가됐다. 복잡한 AI가 단순한 AI보다 실제로 더 많이 이겼지만 플레이어는 차이를 느끼지 못했다 — [Wetzel·Anderson 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf)
- 결과 ③ 재미: 재미는 실제 난이도, 체감 난이도, 현실감 어느 것과도 상관이 없었다. 무작위 AI가 재미 공동 2위였고, 이름이 긴 유닛부터 치는 터무니없는 AI가 현실감 4위·재미 5위였다 — [Wetzel·Anderson 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf)
- 결과 ④ 져 주기(hustling): 앞서 있을 때 자기 주사위를 깎는 AI는 원판보다 덜 이겼고(한 쌍은 71% 대 57%, 다른 쌍은 70% 대 30%) 플레이어는 같은 난이도로 느꼈다. 유리하게 올리는 일은 하지 않았는데, AI가 평소보다 잘할 때가 못할 때보다 눈에 띄기 때문이다 — [Wetzel·Anderson 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf)
- 결과 ⑤ 사람 같은 특성: 앞선 회차에서 대상을 너무 자주 바꾸는 AI는 "컴퓨터 같다"는 평을 받아 끈기(한 대상을 끝까지)와 복수(자신을 친 유닛을 노림) 특성을 넣었지만, 이 특성을 가진 AI가 현실감에서 높게 평가되지는 않았다 — [Wetzel·Anderson 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf)
- 결과 ⑥ 지어내는 이야기: 플레이어는 없는 성격·편애·속임수를 본다. 이름 길이 AI는 "용을 싫어하는 AI"로 해석됐다(용 이름이 길어서). 저자들은 승리 최적화보다 욕구·동기·편향이 있어 보이게 하는 데 신경 써야 할지 모른다고 맺는다. 또 AI가 실제로 측면을 잡는 것보다 "측면으로 돌자"고 말하는 것을 플레이어가 더 알아준다고 적는다 — [Wetzel·Anderson 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf)
- (2) 원전: 위 장. 저자들은 표본이 작고(12명) 모든 게임에 맞는다고 주장하지 않는다고 밝힌다.
- (3) 격자 턴제 적용: 원 실험이 턴제 전략이다. 다만 이동과 공간 추론을 일부러 뺐으므로 위치 선택의 인식에 대해서는 말해 주지 않는다 [해석].
- (4) 한계: 표본 12명, 한 게임, 디자인 전공 학생.
- 옮겨 쓸 점 [해석]: 성향 프리셋 넷의 차이가 플레이어에게 읽히려면 판단 차이만으로는 부족하고 표시(의도 아이콘, 대사, 이동 모양)가 필요하다는 근거다. 시뮬레이터로 재는 "실제 난이도"와 사람이 느끼는 난이도는 따로 움직일 수 있으므로, 수천 판 측정 결과를 체감 품질의 증거로 쓰지 않도록 발표에서 구분한다.

#### 4.4 지능의 환상과 의도 보이기 (Illusion of Intelligence, Telegraphing, Tactical Clarity)
- (1) 내용: 게임 AI의 목표는 플레이어에게 설득력 있는 경험을 만드는 것 하나다. 성공 극대화가 아니라 지능이 있어 보이게 하는 것이고, 플레이어는 기꺼이 속아 주며 AI의 행동에 실제보다 복잡한 이유를 스스로 지어낸다. 반드시 피할 것은 인공 멍청함(벽에 걸어 들어감, 자신을 쏘는 플레이어를 무시)이다. 사람은 마음을 자주 바꾸지만 AI가 그러면 재평가가 아니라 고장으로 보인다. 짧은 대사(bark)로 무슨 일이 일어나는지 알려 주는 방법을 든다 — [Dill, "What Is Game AI?", Game AI Pro 1권 1장, 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter01_What_is_Game_AI.pdf)
- 환상을 파는 여섯 가지 손잡이: AI 품질을 알리기, 애니메이션과 대사로 연기하기, 로봇처럼 움직이지 않기, 존재 이유 갖기, 강한 개성 드러내기, 상황에 맞춰 감정 반응 보이기. 예: 두 적 중 하나를 고르는 판단은 순간적이고 보이지 않으므로, 공격 전에 두 적을 차례로 바라보게 하면 판단이 보인다. 감정은 내부 모의가 아니라 상황이 요구할 때 직접 보여 주면 된다(압도당하면 공포) — [Rabin, "The Illusion of Intelligence", Game AI Pro 3권 1장, 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter01_The_Illusion_of_Intelligence.pdf)
- 턴제 전술의 "전술적 명료성" 규칙 셋: ① 직접 공격으로 한 번에 둘 이상의 플레이어 유닛을 동시에 치지 않는다 ② 한 유닛의 행동은 되도록 쪼개지 않는다 ③ 상황을 크게 바꾸는 행동(밀어내기 등)은 단독으로 재생해 강조한다. 가장 좋은 적 행동도 플레이어가 그 영향을 보고 이해하지 못하면 멍청하거나 무작위로 보인다는 것이 근거다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 같은 장의 연출 기법: 계획이 끝난 뒤 재생 순서만 다시 짜는 층을 둔다. 같은 대상을 치는 행동을 묶어 동시에 재생하고(각 유닛 안의 행동 순서는 유지), 같은 지역으로의 이동을 묶는다. 극단적인 경우 적 턴 시간이 4.5배까지 줄었다. 지휘 유닛이 가리키며 "이동"을 외치는 것 같은 게임 효과 없는 연출 행동을 묶음 뒤에 덧붙여 협동하는 인상을 준다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 숨은 모델의 위험: Civilization IV에서 숨은 내부 모델이 플레이어 대신 결정하는 기능을 실험했더니 플레이어가 "컴퓨터가 재미를 다 본다"고 느껴 삭제했다. 선택은 영향이 크고 정보가 주어질 때만 흥미롭다는 원칙과 함께 소개된다 — [Soren Johnson, "Analysis: Sid Meier's Key Design Lessons", Game Developer, 2009-05-05](https://www.gamedeveloper.com/game-platforms/analysis-sid-meier-s-key-design-lessons)
- 의도 표시의 가독성(원전으로서 짧게): 적 공격을 미리 보이는 설계에서 개발자에게는 충분해 보이던 피해 표시가 다른 사람이 해 보자 "누가 무엇을 하는지" 부족했고, "플레이어가 판 위의 어떤 상황이든 파악할 수 있어야 한다"를 규칙으로 삼아 설명하기 어려운 무기를 잘라냈다고 한다 — [Alex Wawro, Into the Breach 개발자 인터뷰 기사, Game Developer, 2018-03-05](https://www.gamedeveloper.com/design/-i-into-the-breach-i-dev-on-ui-design-sacrifice-cool-ideas-for-the-sake-of-clarity-every-time-)
- 전투 가독성과 진형: 양측이 뒤섞이면 플레이어가 상황을 평가하고 AI 행동에 의미와 의도를 부여하기 어려워져 AI 인상이 나빠진다 — [Karlsson 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter12_Squad_Coordination_in_Days_Gone.pdf)
- 플레이어 주도권: 플레이어를 상대할 때는 공격적인 플레이어에게 더 수동적으로, 수동적인 플레이어에게 더 공격적으로 굴게 했다. 플레이어의 측면 기동을 종종 허용해 작은 승리를 주고 전술적 움직임을 장려한다 — [Karlsson 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter12_Squad_Coordination_in_Days_Gone.pdf)
- (3) 격자 턴제 적용 [해석]: 진영 턴제에서 의도 표시는 Rabin의 "판단 전에 바라보기"의 턴제판이다. 표시한 의도와 실제 행동이 어긋나면 Dill이 말한 "마음을 바꾸는 AI = 고장"으로 읽히므로, 의도를 표시한 뒤에는 계획을 고정하거나 바뀌는 조건을 규칙으로 드러내야 한다.
- (4) 한계: 의도를 완전히 드러내면 게임이 퍼즐에 가까워진다는 지적이 검색 결과의 2차 설명에 있었으나 원 발표("Into the Breach Design Postmortem", GDC 2019)는 열지 못했다(미열람).
- 옮겨 쓸 점 [해석]: 계획(무엇을 할지)과 재생(어떤 순서·묶음으로 보여 줄지)을 분리하는 층을 두면 빔 탐색 결과를 바꾸지 않고도 가독성 규칙 셋을 적용할 수 있다. 의도 표시는 "어느 유닛이 누구를 노리는가"까지 보여야 한다는 것이 인터뷰의 교훈이다.

#### 4.5 난이도 단계를 행동 차이로 만들기
- 선택지 묶음과 탐색 설정으로: 최상위는 부분 플레이어 12개 묶음에 3000 ms MCTS, 그 아래는 같은 묶음에 2수 알파-베타(보통 100 ms 미만), 중간은 최상위 묶음에서 무작위로 한 수, 쉬움은 중간에서 방어 구매를 약하게, 평화주의는 공격하지 않음, 최하는 완전 무작위. 난이도 쌍마다 10,000판을 돌려 단계가 설명대로 정렬되는지 확인했다 — [Churchill·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter30_Hierarchical_Portfolio_Search_in_Prismata.pdf)
- 열어 두는 선택 지점 수로: 적으면 빠르고 예측 가능해 초보자에게 맞고, 많으면 어려워지고 계산이 든다 — [Barriga·Stanescu·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter14_Combining_Scripted_Behavior_with_Game_Tree_Search_for_Stronger_More_Robust_Game_AI.pdf)
- 공격 수용량으로: 동시에 붙을 수 있는 적과 동시에 진행되는 공격의 상한을 난이도에 따라 바꾼다(3.3) — [Dawe 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter28_Beyond_the_Kung-Fu_Circle_A_Flexible_System_for_Managing_NPC_Attacks.pdf)
- 허용 행동으로: 가장 쉬운 단계에서는 AI가 플레이어에게 선전포고하지 않는다는 사례가 영상 요약에 나온다 — [rosetta.to의 영상 요약](https://rosetta.to/u/googletechtalks/playing-to-lose-ai-and-civilization-soren-johnson)
- 수치 보정으로: 4.1·4.2의 생산 비용 보정. 작고 점진적이어야 받아들여진다 — [Johnson 2009-09](https://www.gamedeveloper.com/game-platforms/analysis-game-ai-our-cheatin-hearts)
- "완벽한 플레이어를 먼저 만들고 깎아서 성격을 만든다"는 흔한 순서에 대한 반론: 무작위로 차선을 고르게 해 성격을 흉내 내는 것은 틀린 문제를 푸는 것이고, 물을 것은 "어떻게 이기나"가 아니라 "어떻게 두나"라고 주장한다 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- 옮겨 쓸 점 [해석]: 지금 구조에서 행동 쪽 난이도 손잡이는 빔 폭, 내다보기 깊이, 후보 생성 범위(성향 자르기), 한 대상 집중 상한 넷이다. 각 손잡이 값의 쌍마다 수천 판을 돌려 "단계가 의도대로 정렬되는가"를 확인하는 Prismata식 검증을 시뮬레이터로 그대로 할 수 있다.

#### 4.6 성향·개성을 가중치 프리셋으로 주기 (Personality as Weight Presets)
- (1) 기법: 놀이의 한 측면만 보는 유틸리티 함수를 특성(trait)으로 여럿 만들고(별을 향해 가기, 압정을 피하기 같은 단일 초점), 각 함수 출력을 정규화한 뒤 특성별 배율을 곱해 합친다. 배율 묶음이 곧 성격이다. 특성은 "겁쟁이", "수비수", "미치광이"처럼 한 단어로 말할 수 있는 뚜렷한 원형을 염두에 두고 만든다 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- 배율은 상대적이다(A에 5, B에 10은 A에 0.2, B에 0.4와 같다). 음수 배율로 반대 성격을 만들 수 있다. 충돌하는 특성을 모두 같은 배율로 주면 선택도 갈팡질팡해지므로 원형은 분명하고 뻔해야 한다 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- 성격을 탐색에 섞기: 성격 휴리스틱이 수 정렬과 수 자르기를 맡고, 알파-베타 탐색이 대칭적이고 단순한 상태 평가(정규화한 군 체력, 점령 칸 수, 점수, 승패)로 결과를 본다. 상대 모델로는 실제 플레이어들이 어디로 언제 움직였는지의 누적 기록(히트맵)을 쓰고 표본 수에 따라 영향력을 조절한다 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- 유틸리티 쪽 표현: 요소 가중치는 "AI가 그 요소를 얼마나 신경 쓰는가"로 성격을 흉내 낸다 — [Graham 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf). 같은 행동 틀에서 체력 고려 요소의 곡선만 뒤집으면 신중한 적이 무모한 적이 된다. 미리 만든 행동·선호 패턴을 100개 넘게 두고 조합해 새 적을 몇 분 만에 만들었다 — [Lewis 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf)
- 성격과 위험 감수: 플레이어는 놀라운 수를 원하지만 무작위는 속임수로 보일 수 있어, 지도자별 성격 데이터에 무작위성 관련 매개변수를 두고 예상 밖 결정의 이유를 주사위 내역처럼 보여 주고 싶다는 발언이 영상 요약에 있다 — [rosetta.to의 영상 요약](https://rosetta.to/u/googletechtalks/playing-to-lose-ai-and-civilization-soren-johnson)
- 성격은 플레이어가 지어내기도 한다: 성격을 넣지 않은 AI에서도 플레이어는 성격을 보았고, 그럴 때 더 즐기는 듯했다는 관찰 — [Wetzel·Anderson 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf)
- (2) 원전: Nieves의 장은 원형 개념의 근거로 Ellinger, "Artificial Personality: A Personal Approach to AI"(AI Game Programming Wisdom 4, 2008)를, 정규화의 근거로 Dave Mark, "Multi-Axial Dynamic Threshold Fuzzy Decision Algorithm"(같은 책)을 든다 — [Nieves 2015 참고문헌](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- (3) 격자 턴제 적용: Nieves의 사례(Battle of the Bulge, Drive on Moscow, Desert Fox)가 턴제 전략 보드게임형이다 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- (4) 한계: 성격으로 수를 자르면 그 성격이 싫어하는 좋은 수를 놓친다 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf). 사람 같은 특성(끈기·복수)이 현실감 평가를 올리지는 않았다 — [Wetzel·Anderson 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf)
- 옮겨 쓸 점 [해석]: 겁·기회·역할·돌격 네 프리셋은 Nieves의 "한 단어 원형" 조건에 맞는다. 프리셋끼리 가중치 벡터가 충분히 다른지(같은 판에서 다른 계획을 고르는 비율)를 시뮬레이터로 재면 "원형이 뚜렷한가"를 수치로 확인할 수 있다. 두 성향을 반반 섞은 프리셋은 갈팡질팡한다는 경고에 해당한다.

### Inferences
- Wetzel·Anderson의 결과와 Gears Tactics의 명료성 규칙을 합치면, 적 의도 표시와 의사결정 시각화는 부가 기능이 아니라 "AI 품질이 플레이어에게 전달되는 유일한 통로"에 가깝다. 판단을 정교하게 만드는 일과 판단을 보이게 하는 일 중 문헌은 후자의 수익이 더 크다고 본다.
- 예측 가능성은 문헌에서 양면으로 다뤄진다. 재미있는 AI는 플레이어가 리듬을 읽을 수 있어야 하고(Johnson, Siemonsmeier), 동시에 완전히 같은 행동의 반복은 악용과 지루함을 부른다(Barriga, Welch, Dill). 타협점으로 제시되는 것은 "상위 후보 안에서의 제한된 무작위"(Graham, Dill)와 "성격별로 다른 일관성"(Nieves, Johnson)이다.
- 속임수 논의의 기준은 "플레이어의 여러 턴 노력을 한 번에 무효로 만드는가"로 요약된다. 환경 기믹으로 플레이어 유닛이 즉사하는 상황은 AI의 속임수는 아니지만 같은 기준으로 불공정하게 느껴질 수 있어 사전 표시가 필요하다.

### Gaps
- Soren Johnson의 GDC 2008 슬라이드와 2010 Google Tech Talk 영상은 직접 열지 못했다. 4.1의 세부(비용 보정 수치, 표적 갱신 간격, 테스트 방식)는 제3자 요약 페이지(rosetta.to)에 의존하며 자동 생성 요약일 가능성이 있다. Dave Mark의 당시 필기 글(intrinsicalgorithm.com)은 404였다.
- Lars Lidén, "Artificial Stupidity: The Art of Intentional Mistakes"(AI Game Programming Wisdom 2, 2004, 41~48쪽)는 Wikipedia "Artificial stupidity" 문서의 인용으로 서지만 확인했다(Wikipedia 표기는 "The art of making intentional mistakes"). PDF(드렉셀 대학 강의 자료 사본)는 인증서 오류로 열지 못해 구체 기법 목록은 적지 않았다.
- Sid Meier의 GDC 2010 기조연설("The Psychology of Game Design")은 열지 못했다. 전투 확률 인식에 관한 그의 발언은 이번 조사에서 확인한 출처가 없다(미확인).
- "Into the Breach Design Postmortem"(Matthew Davis, GDC 2019, https://www.gdcvault.com/play/1026333 )은 검색 결과로 제목·발표자만 확인했다(미열람).
- 적 의도 표시(telegraphing)를 기법 수준에서 일반화한 글(표시 범위, 표시 후 계획 변경 규칙)은 찾지 못했다. 사례 인터뷰와 연출 규칙만 있다.
- Game AI Pro 3권 33장 "Using Your Combat AI Accuracy to Balance Difficulty"(Ocio Barriales)는 목차에서 제목만 확인했다(실시간 사격 정확도 주제, 본문 미열람).

## 5. 검증·도구 — 시각화·디버깅, 자동 플레이테스트와 AI 대 AI, 결정론·시드, 턴 계산 시간 예산

### Takeaway
문헌이 공통으로 권하는 검증 수단은 (a) 결정의 근거를 그 자리에서 눈으로 보는 시각화와 나중에 되감아 보는 기록 (b) 작고 빠른 자동 테스트 (c) AI 대 AI 대량 대전으로 강함·난이도 정렬·가중치를 재는 것이다. 계산 시간은 "언제든 멈출 수 있는 탐색 + 기존 계획 유지", "실행하면서 뒤에서 계속 계획", "첫 대기와 중간 대기에 다른 상한" 같은 방식으로 관리하며, 결정론은 나중에 끼워 넣기 어렵다고 경고한다.

### Cited Findings

#### 5.1 의사결정 시각화와 기록 (Visualization, Logging, Replay)
- 위치 선택 시스템은 평가 결과 전체를 게임 세계 위에 그림으로 표시하고 로그로 요약하는 단계를 구조에 포함한다. 유닛 사이의 간접 상호작용(이미 맡은 자리 피하기)은 눈에 잘 띄는 시각 디버깅을 권한다. 질의 언어의 낱말마다 쓸 수 있는 자리를 등록해 잘못된 질의를 읽는 단계에서 거부하고 디버그 출력을 낸다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 디자이너가 던질(그리고 플레이어도 속으로 던질) 질문은 "왜 저기가 아니라 여기로 갔나"이며, 개발자는 테스트하면서 스스로 이 질문을 해야 한다고 적는다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 턴제 전술 게임 사례: 엔진의 시각 로그 기능으로 게임 한 판 전체를 나중에 시간축에서 앞뒤로 움직이며 볼 수 있는 파일을 자동 기록하고, 모든 버그 보고에 이 파일을 첨부하게 했다. 기록 항목은 시작된 능력, 목표 배정, 유닛별 계획 결과, 난수 시드, 환경 질의 결과, 행동 트리 실행이다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- "적 턴이 멈췄다"는 보고는 병이 아니라 증상이었고(끝나지 않는 능력, 매 프레임 재계산을 부르는 콘텐츠 오류 등), 100번에 한 번 나는 문제도 플레이어 수가 늘면 많은 사람에게 일어나므로 반드시 잡아야 한다고 적는다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 되감기 기록기: 잘못된 결정이 화면에 드러났을 때는 결정 시점의 정보가 이미 사라진 뒤다. 결정론적 재실행은 이를 풀지만, 결정론이 없는 엔진에 나중에 넣기는 쉽지 않고 유지에 꼼꼼한 관리가 든다. 대안으로 매 프레임 객체별 최소 시각 정보와 디버그 정보를 고정 크기 버퍼에 기록해 두고 게임을 멈춘 뒤 앞뒤로 넘겨 보는 기록기를 제시한다 — [David Young, "Debugging AI with Instant In-Game Scrubbing", Game AI Pro 3권 6장, 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter06_Debugging_AI_with_Instant_In-Game_Scrubbing.pdf)
- 대규모 로그 분석: 게임 안 기록은 빠르고 막힘이 없어야 하므로(프레임에 영향을 주는 기록은 해롭다) 무거운 처리는 다른 프로세스·기기에서 하고, 데이터베이스에 넣어 웹 화면에서 디자이너와 개발자가 함께 본다. 이동 문제 조사, 사건의 시공간 분포 확인에 썼다 — [Matthew W. Johnson 외, "Logging Visualization in FINAL FANTASY XV", Game AI Pro 3권 3장, 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter03_Logging_Visualization_in_FINAL_FANTASY_XV.pdf)
- 조정용 도구: 1.7의 슬라이더 도구(Lewis), 상자-화살표 도구(Graham). 유전 알고리즘 조정에서는 세대별 개체 기록과 전체 순위표를 저장해 어떤 가중치가 살아남는지 읽는다. 탐색에는 "어떤 결정이 가장 많이 내려지는가"를 세는 계수기를 초기에 넣으라고 권한다 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- 계획 구조를 남기면 설명이 쉬워진다: 상위 과제와 결정이 계획 안에 남아 있어 사람이 읽는 브리핑으로 바꾸기 쉽다 — [van der Sterren 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter13_Hierarchical_Plan-Space_Planning_for_Multi-unit_Combat_Maneuvers.pdf)
- 옮겨 쓸 점 [해석]: 의사결정 시각화는 "칸별 점수 내역(항별 기여)"과 "버려진 후보와 그 이유(어느 조건에서 탈락)"를 함께 보여야 Jack의 "왜 저기가 아니라 여기인가"에 답한다. 측정 결과 폴더에 판마다 시드·유닛별 계획 결과·빔의 상위 후보를 남기는 것이 Gears의 "버그 보고에 로그 첨부"에 해당한다.

#### 5.2 자동 테스트 (Automated AI Testing)
- (1) 내용: 테스트하기 어려운 것은 테스트를 쓰지 말고 테스트하기 쉽게 만드는 방법을 먼저 찾는다. 가장 좋은 테스트는 쓰기 쉽고 어디가 틀렸는지 정확히 알려 주는 것(단위 테스트)이고, 쓰기는 쉽지만 "뭔가 깨졌다"만 알려 주는 것(연기 테스트)도 제출마다 돌리면 문제를 자주 찾는다 — [Malte Skarupke, "Automated AI Testing: Simple tests will save you time", Game AI Pro Online Edition 1장, 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter01_Automated_AI_Testing_Simple_tests_will_save_you_time.pdf)
- 기준: 테스트를 쓰고 돌리는 시간이 게임을 띄워 같은 코드를 확인하는 시간보다 짧아야 사람들이 테스트를 쓴다. 단위 테스트가 10 ms를 넘으면 고치거나 지운다 — [Skarupke 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter01_Automated_AI_Testing_Simple_tests_will_save_you_time.pdf)
- 주장: 대부분의 AI 버그는 캐릭터 둘로 재현된다. 근거로 다른 분야 연구를 든다(동시성 버그의 96%가 스레드 둘의 실행 순서로 재현, 분산 시스템 버그의 84%가 컴퓨터 둘, 98%가 셋으로 재현). 복잡해 보이는 실패도 거슬러 올라가면 따로 떼어 시험할 수 있는 단순한 원인에서 나온다 — [Skarupke 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter01_Automated_AI_Testing_Simple_tests_will_save_you_time.pdf)
- 방법: 손으로 하던 시험 맵 관찰을 자동화한다. 단계마다 "조건이 참이 될 때까지 최대 N초 기다림"을 쓰고 시간 초과를 실패로 삼는다. 명령줄 인자와 게임 안 명령 둘 다로 실행할 수 있게 한다. 테스트는 새 기능을 빨리 반복할 때와 버그를 재현할 때 두 경우에만 쓰라고 권한다. 네 명짜리 분대 행동처럼 복잡한 것은 일단 두고 옛 방식으로 디버깅한다 — [Skarupke 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter01_Automated_AI_Testing_Simple_tests_will_save_you_time.pdf)
- (3) 격자 턴제 적용 [해석]: 턴제 격자에서는 "유닛 둘 + 작은 판"의 상황 테스트가 시간 기다림 없이 즉시 끝나므로 이 방식이 실시간보다 싸다. "처치 가능한 적이 있으면 처치한다", "위험 칸에 서 있으면 벗어난다" 같은 최소 기대를 판 단위 고정 테스트로 둔다.
- 옮겨 쓸 점 [해석]: 기존 단위 시험에 "유닛 둘·셋짜리 작은 판에서 기대 행동"을 적은 상황 시험을 더하고, 측정에서 이상한 판이 나오면 그 판을 줄여 상황 시험으로 고정하는 흐름이 Skarupke의 "버그 재현용 테스트"에 해당한다.

#### 5.3 AI 대 AI 대전과 자동 플레이로 품질 재기
- 난이도 정렬 검증: 난이도 쌍마다 10,000판을 돌려 점수(승률 + 무승부율/2)를 표로 만들고 단계가 의도대로 정렬되는지 확인했다 — [Churchill·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter30_Hierarchical_Portfolio_Search_in_Prismata.pdf)
- 사람 상대 검증: 최상위 AI를 몰래 순위전에 넣어 48시간·200여 판 뒤 상위 25% 수준의 등급에 도달함을 확인했다(사람으로 의심받지 않게 클릭 간격을 무작위화). 이 구조는 20회 넘는 밸런스 패치에도 손보지 않고 버텼다고 적는다 — [Churchill·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter30_Hierarchical_Portfolio_Search_in_Prismata.pdf)
- 기존 AI 대비 측정: 새 기법을 기존 최고 AI와 붙여 승·무 비율로 보고한다(73% 승, 15% 무) — [Roelofs 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf)
- 가중치 자동 조정에서의 주의: 1.7의 항목들(여러 판, 한 번에 한 AI, 최고-최저 폭 지표). AI 대 AI 대전은 초기에 게임을 깨는 버그를 드러내는 효과도 있다 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- 야간 자동 비교: 전통적 QA 점검표는 변형이 너무 많아 통하지 않아, 밤마다 빌드의 AI 성과를 전날 빌드와 객관적 지표로 비교했고, 출시 전 1~1.5년 동안 열성 팬 약 100명이 시험했다는 설명이 영상 요약에 있다 — [rosetta.to의 영상 요약](https://rosetta.to/u/googletechtalks/playing-to-lose-ai-and-civilization-soren-johnson)
- AI 대 AI와 사람 상대는 다를 수 있다: 한 게임의 AI는 AI끼리 싸울 때와 플레이어와 싸울 때 행동이 달라(특정 행동은 플레이어 상대일 때만 나옴) 테스트에서 상대의 진영을 플레이어 진영으로 바꿔야 그 행동을 시험할 수 있었다 — [Skarupke 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter01_Automated_AI_Testing_Simple_tests_will_save_you_time.pdf)
- 강함과 재미는 별개: 실제 승률과 플레이어가 느낀 재미 사이에 상관이 없었다(4.3) — [Wetzel·Anderson 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf)
- 목차에 있으나 범위 밖이거나 미열람인 관련 장: "AI-Driven Autoplay Agents for Prelaunch Game Tuning"(Borovikov, Online Edition 10장), "Game Balancing using Genetic Algorithms to Generate Player Agents"(Manabe·Miyake, Online Edition 17장) — [Game AI Pro 목차](http://www.gameaipro.com/)
- 옮겨 쓸 점 [해석]: 각본 플레이어 상대 수천 판 측정은 문헌의 "AI 대 AI" 범주에 든다. 문헌이 권하는 보고 꼴은 (a) 기준 AI 대비 승·무·패 (b) 설정 쌍별 정렬 표 (c) 판마다의 편차다. 각본 플레이어가 사람과 다르게 반응한다는 점(Skarupke의 관찰, Wetzel의 결과)은 한계로 함께 적는다.

#### 5.4 결정론과 시드 고정 (Determinism)
- 결정론적 재실행은 디버깅을 쉽게 하지만, 결정론이 없는 엔진에 나중에 넣는 일은 쉽지 않고 실수로 깨지지 않게 꼼꼼히 관리해야 한다 — [Young 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter06_Debugging_AI_with_Instant_In-Game_Scrubbing.pdf)
- 부동소수점: 같은 기기·같은 실행 파일에서 입력을 다시 넣어 같은 결과를 얻는 것과 기기·컴파일러를 넘어 같은 결과를 얻는 것은 난이도가 다르다. 컴파일러 최적화, 명령어 집합(x87과 SSE), 외부 라이브러리가 바꾸는 FPU 모드, 초월함수 구현 차이가 결과를 바꿀 수 있고, 디버그 빌드와 릴리스 빌드 사이에서도 달라질 수 있다. 병렬 처리와 재현 가능한 결과는 대부분 양립하기 어렵다는 인용도 실려 있다. 권고는 엄격한 IEEE 754 컴파일 옵션, 시작 시 FPU 모드 고정과 매 틱 확인, 초월함수 감싸기, 빌드 설정 고정이다 — [Glenn Fiedler, "Floating Point Determinism", Gaffer On Games, 2010-02-24](https://gafferongames.com/post/floating_point_determinism/)
- 난수 시드를 기록 항목에 넣는다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 규칙이 결정론적이고 완전 정보이면 AI를 "현재 상태를 받아 행동 순서를 돌려주는" 게임 엔진과 분리된 모듈로 만들 수 있고, 수 이력이 필요 없으며, 계산을 다른 기기로 보낼 수도 있다 — [Churchill·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter30_Hierarchical_Portfolio_Search_in_Prismata.pdf)
- 탐색 구현 순서가 결과를 바꾼다: 자식 수를 늘 같은 순서로 만들면 앞쪽 수가 훨씬 많이 탐색되므로 무작위 순서나 휴리스틱 순서로 내라고 권한다 — [Roelofs 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf)
- (3) 격자 턴제 적용 [해석]: 격자 턴제 규칙은 정수 연산으로 만들 수 있어 Fiedler가 다루는 부동소수점 문제를 대부분 피할 수 있다. 남는 위험은 평가식의 실수 합산 순서, 동점 처리, 자료구조 순회 순서, 스레드 병합 순서다.
- 옮겨 쓸 점 [해석]: 별도 스레드 계산에서 재현성을 지키려면 (a) 동점 깨기 규칙을 명시하고 (b) 병렬로 낸 후보를 합칠 때 고정된 순서로 정렬하며 (c) 시간 예산이 아니라 "확장 횟수 예산"으로 탐색을 끊는 측정 모드를 둔다(시간으로 끊으면 기기 부하에 따라 결과가 달라진다). C# 쪽과 시뮬레이터 쪽 평가식을 맞출 때 실수 합산 순서 차이가 동점 판을 가를 수 있다.

#### 5.5 턴 계산 시간 예산 — 언제든 멈추기, 뒤에서 계획하기, 대기 시간 인식
- 언제든 멈출 수 있는 탐색: 깊이 우선 탐색은 끝까지 가야 답이 나오므로, 얕은 깊이에서 시작해 시간이 다할 때까지 점점 깊게 다시 탐색한다(반복 심화). 얕은 층을 반복하는 낭비는 전치표(transposition table)로 앞 반복의 정보를 재사용해 줄인다. 좋은 수를 먼저 보는 수 정렬이 가지치기 효율을 높인다 — [Barriga·Stanescu·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter14_Combining_Scripted_Behavior_with_Game_Tree_Search_for_Stronger_More_Robust_Game_AI.pdf)
- 기존 계획 유지: 각본이 게임 전체를 둘 수 있으므로 앞서 나온 답을 "유지 계획"으로 여러 프레임 동안 실행하면서, 새 탐색을 여러 프레임에 나눠 돌리고, 답이 나오면 유지 계획을 바꾼다 — [Barriga·Stanescu·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter14_Combining_Scripted_Behavior_with_Game_Tree_Search_for_Stronger_More_Robust_Game_AI.pdf)
- 실행하면서 뒤에서 계획: 가상 세계 상태 덕분에 실행 전에 결과를 알 수 있으므로, 준비된 부분 계획부터 실행하고 나머지 유닛은 뒤에서 계속 계획한다. 실험에서 얻은 세 가지: 초기 계획 시간을 늘린다고 전체 턴이 꼭 빨라지지 않는다(다른 유닛이 실행하는 동안 계획할 수 있으므로), 플레이어는 동시 행동을 좋아한다, 플레이어는 긴 멈춤을 싫어하지만 턴 시작에 AI가 잠깐 생각하는 것은 받아들인다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 대기 상한 규칙: 턴 시작의 멈춤에는 상한을, 중단 후 재계획 같은 턴 중간의 멈춤에는 훨씬 작은 상한을 둔다. 턴 시작에는 배너와 소리가 나가므로 그 뒤에 계획 시간을 더 숨길 수 있다. 시작의 몇 초는 받아들여졌지만 턴 중간은 길어야 2초쯤이어야 했다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 성능 추적: 유닛별·목표별 계획 시간, 기본 계획 시간, 목표 배정 성공·실패 수, 중단 횟수, 플레이어 대기 시간을 게임 버전·맵·플랫폼별로 원격 수집해 오프라인 도구로 분석했다. 기록 자체가 비용이므로 절대 수치는 출시용 빌드에서만 비교하고, 개발 빌드에서는 "어떤 유닛이 다른 유닛의 3배 걸린다" 같은 비율만 본다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 생각 시간의 실제 값: 턴제 전략 게임의 최상위 AI는 탐색 강도와 플레이어 대기 사이 균형으로 3000 ms를, 그 아래 단계는 100 ms 미만을 썼다 — [Churchill·Buro 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter30_Hierarchical_Portfolio_Search_in_Prismata.pdf). 탐색형 AI를 만들 때 허용 대기 시간을 먼저 정하고 1수 탐색 시간을 기준선으로 재라고 권한다 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf)
- 탐색 비용 줄이기: 상태 통째 복사 대신 되돌리기 기록, 순서만 다른 같은 상태 걸러내기, 합법 수·경로의 조회표 — [Nieves 2015](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter23_Personality_Reinforced_Search_for_Mobile_Strategy_Games.pdf). 자식 노드를 한꺼번에 만들지 말고 반복자로 하나씩 만든다 — [Roelofs 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf). 병렬화 방식에 따라 노드 잠금 위치가 달라진다는 언급도 있다 — [Roelofs 2017](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf)
- 질의 시간 분할: 위치 질의를 비동기로 돌리고 여러 프레임에 나누는 스케줄러를 구조에 둔다. 여러 스레드에서 동시에 도는 질의가 같은 자리를 고르는 문제는 예비 결과로 푼다 — [Jack 2013](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf)
- 교과서: Millington 3판 9장 제목이 "Execution Management"다(절 구성 미확인) — [Routledge 도서 페이지](https://www.routledge.com/AI-for-Games/Millington/p/book/9781138483972)
- (3) 격자 턴제 적용 [해석]: 진영 턴제에서는 플레이어 턴 동안 미리 계산할 수 있는 것(거리 지도, 위협 지도의 정적 부분)이 많고, 적 턴 시작의 "생각 중" 연출 뒤에 계산을 숨길 수 있다는 Gears의 관찰이 그대로 맞는다.
- (4) 한계: 뒤에서 계획하며 먼저 실행하면 첫 유닛이 늘 혼자 움직이게 되고, 실행 중 예상이 어긋나면 전체 재계획 비용이 든다 — [Siemonsmeier 2021](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf)
- 옮겨 쓸 점 [해석]: 별도 스레드 빔 탐색을 "빔 폭을 작게 시작해 시간이 남으면 넓혀 다시 돌리는" 반복 확장으로 만들면 언제든 멈출 수 있는 답이 항상 준비된다(가장 작은 폭의 결과가 유지 계획). 대기 시간 판정 선은 "턴 시작 몇 초, 턴 중간 2초 이하"라는 Gears의 경험값을 출발점으로 적어 두고, 측정에서는 유닛별 계획 시간의 비율을 본다.

### Inferences
- 대량 자동 대전은 문헌에서 세 가지 다른 목적으로 쓰인다: 강함 측정(Roelofs), 난이도 단계 정렬 확인(Churchill), 가중치 탐색(Nieves). 목적마다 지표가 다르므로(승률, 정렬 표, 편차) 하나의 측정으로 셋을 한꺼번에 주장하지 않는 것이 안전하다.
- 결정론은 "재현되는 측정"과 "시간으로 끊는 탐색" 사이에 긴장을 만든다. 문헌은 이 긴장을 직접 다루지 않지만, Fiedler의 병렬성 경고와 Gears의 시간 상한 운용을 함께 보면 측정 모드(횟수 예산, 단일 순서)와 실전 모드(시간 예산, 병렬)를 나누는 것이 자연스러운 귀결이다.
- 시각화 도구에 관한 글은 실시간 3D 게임 중심이고, 턴제 격자에서 "칸별 점수 내역·후보 비교"를 보여 주는 도구를 다룬 기법 글은 이번 조사에서 찾지 못했다. 격자는 2차원 표로 바로 그릴 수 있어 오히려 만들기 쉬운 영역이다.

### Gaps
- Millington 3판 9장(Execution Management)의 본문(스케줄링, 언제든 멈추는 알고리즘, 상세 수준 조절로 알려진 내용)은 확인하지 못했다.
- 턴제 게임에서 AI 계산을 백그라운드 스레드로 돌릴 때의 구체 지침(스레드 안전한 상태 복사, 취소, 주 스레드와의 결과 전달)을 다룬 실무 글은 찾지 못했다. Gears Tactics 장은 "뒤에서 계획한다"고만 적고 스레드 구조는 설명하지 않는다.
- GDC 2015 "Building a Better Centaur"에서 소개됐다는 디자이너 도구의 실제 화면과 기능은 영상을 열지 못해 확인하지 못했다(세션 개요에 도구를 보여 준다는 언급만 확인).
- 자동 플레이로 재미나 체감 난이도를 추정하는 지표(승률 외)를 룰 기반으로 다룬 실무 글은 찾지 못했다. Online Edition 10장·17장은 제목상 관련 있으나 학습·진화 기법 중심으로 보여 열지 않았다.
- AI and Games(영상 채널), GDC YouTube의 XCOM·Civilization·Total War 발표는 이번 조사에서 열지 않았다(게임별 해부 조사 범위와 겹침).
