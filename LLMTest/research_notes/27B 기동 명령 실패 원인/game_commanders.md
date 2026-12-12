# LLM을 지휘관·전략가로 쓴 게임·워게임 연구 조사 (2023–2026)

조사 시점은 2026-12-12다. 아래 표시는 항목마다 "어디까지 직접 확인했는지"를 뜻한다.

- 「요약 경유」: arXiv HTML 본문을 가져오기 도구의 소형 모델이 읽고 뽑아 준 값이다. 표 숫자는 원문 표와 직접 대조하지 않았으므로, 발표에 옮기기 전에 원문 표를 다시 봐야 한다.
- 「초록」: arXiv 초록 페이지(또는 학회 페이지)만 확인했다.
- 「검색 요약」: 검색 도구가 돌려준 요약문에서 온 값이다. 가장 약한 근거다. 원문을 열지 않았다.

arXiv 페이지에 학회 표시가 없는 것은 "프리프린트"로 적었다. 학회 채택 여부를 확인한 것만 학회명을 적었다.

## 1. 스타크래프트 II: LLM 지휘관의 구조, 모델 크기, 내장 AI 대비 승률

### 요점 (Takeaway)
스타크래프트 II의 LLM 에이전트는 예외 없이 "LLM은 매크로(빌드·전략)만 정하고, 마이크로는 규칙 스크립트·상태 기계·행동 트리가 실행"하는 계층 구조다. 그래도 내장 AI 상대 성적은 중간 난이도(Lv5 Harder) 근처에서 갈리고, 같은 모델이라도 프롬프트에 따라 0%와 50%를 오가며, 모델을 키워도(Llama 3.1 70B → 405B) 크게 나아지지 않았다.

### 근거 (Cited Findings)

**TextStarCraft II + Chain of Summarization (Ma 외, arXiv 2312.11865)**
- 저자 Weiyu Ma, Qirui Mi, Yongcheng Zeng, Xue Yan, Yuqiao Wu, Runji Lin, Haifeng Zhang, Jun Wang. v1 2023-12-19, v3 2024-06-18. arXiv 초록 페이지에는 학회 표시가 없다(프리프린트로 표시됨). 「초록」 — [arXiv 2312.11865](https://arxiv.org/abs/2312.11865)
- 구조: 단일 프레임 요약(원시 관측 정리) + 다중 프레임 요약(게임 정보 분석, 명령 추천, 전략 결정). 「초록」 — [arXiv 2312.11865](https://arxiv.org/abs/2312.11865)
- LLM은 매크로만 맡는다. 본문: "For micro-strategic actions, we implement a rule-based approach akin to that used by OpenAI Five". 마이크로는 "Script-managed for precise placements and targeting". 「요약 경유」 — [arXiv HTML v3](https://arxiv.org/html/2312.11865v3)
- 매 스텝 질의는 "high computation costs and slower LLM inference" 때문에 비효율적이라 K 스텝을 묶어 요약한다(K 값은 본문 추출에서 확인 못 함). 「요약 경유」 — [arXiv HTML v3](https://arxiv.org/html/2312.11865v3)
- 표 1, 내장 AI Lv5(Harder) 상대 20판 중 승수: GPT3.5-Turbo-16k(Full CoS) 11, GPT4 12, Gemini-Pro 5, GLM4 4, Claude2.1 3, 미세조정 ChatGLM3 6B 3, 미세조정 Qwen 1.8B 8, 미세조정 Qwen 7B 9, 미세조정 Llama2 7B 1. 「요약 경유」 — [arXiv HTML v3](https://arxiv.org/html/2312.11865v3)
- 미세조정 안 한 Llama2 70B는 "could not understand the task requirements and was unable to generate commands". 「요약 경유」 — [arXiv HTML v3](https://arxiv.org/html/2312.11865v3)
- 표 4, GPT-3.5-turbo-16k의 Lv1~Lv6 승률(%)이 프롬프트에 따라 크게 다름: 프롬프트 1은 87.5 / 66.67 / 25 / 12.5 / 0 / 0, 프롬프트 2는 100 / 100 / 100 / 84 / 50 / 8.33. Lv7 이상 결과는 없다. 「요약 경유」 — [arXiv HTML v3](https://arxiv.org/html/2312.11865v3)
- 초록은 "most of them defeating LV5"라고 하지만 표 1에서는 여러 모델이 20판 중 1~5승이다(초록과 표의 어긋남). 「요약 경유」 — [arXiv HTML v3](https://arxiv.org/html/2312.11865v3)
- 미세조정 모델은 전략 다양성을 잃고 대부분 추적자(Stalker) 대량 생산으로 수렴했다. 「요약 경유」 — [arXiv HTML v3](https://arxiv.org/html/2312.11865v3)
- 미세조정 Qwen 1.8B 대 사람: 프로게이머 0/10, 그랜드마스터 0/10, 골드 5/10. 「요약 경유」 — [arXiv HTML v3](https://arxiv.org/html/2312.11865v3)
- 사람 전문가 평가는 "8년 해 본 평균 플레이어" 수준이라고 함(평가 절차·표본 수는 초록에 없음). 「초록」 — [arXiv 2312.11865](https://arxiv.org/abs/2312.11865)
- 저자가 든 한계: 마이크로를 규칙 스크립트에 기댐, 시각 정보 없음, 종족 일부만 다룸. 환각·반응형 플레이는 실패 양상으로 다루지 않았다. 「요약 경유」 — [arXiv HTML v3](https://arxiv.org/html/2312.11865v3)

**SwarmBrain (Shao 외, arXiv 2401.17749, 2024-01-31, 프리프린트)**
- 구조: LLM 기반 "Overmind Intelligence Matrix"가 자원 배분·확장 방향·다방면 공격 조율 같은 거시 전략을 맡고, "Swarm ReflexNet"(condition-response state machine)이 기본 저그 유닛 기동에 빠르게 반응한다. ReflexNet을 둔 이유로 "inherent latency in LLM reasoning"을 든다. 「초록」 — [arXiv 2401.17749](https://arxiv.org/abs/2401.17749)
- 두 "뇌" 모두 gpt-3.5-turbo. 게임 1분당 약 6회 추론(CoT를 줄이면 12회 이상). gpt-4-turbo는 1분당 약 3회, 약 2배 느림. 2000토큰 응답에 20초 넘게 걸린다고 적고, 경기 시작 때 전략 수립에 약 10초. 「요약 경유」 — [arXiv HTML](https://arxiv.org/html/2401.17749)
- ReflexNet 상태: 일벌레 Gather/Attack/Flee, 대군주 Idle/Flee, 전투 유닛 Idle/Attack/Flee + 목표 우선순위(건물보다 SCV) + 아군 쪽 후퇴. 「요약 경유」 — [arXiv HTML](https://arxiv.org/html/2401.17749)
- 승률: Very Easy·Easy·Medium·Medium Hard 100%, Hard 76%(7패). Very Hard 이상은 시험하지 않았다. 「요약 경유」 — [arXiv HTML](https://arxiv.org/html/2401.17749); 초록은 "76% of the matches"라고 함 — [arXiv 2401.17749](https://arxiv.org/abs/2401.17749)
- 주의: 추출 결과는 "다섯 난이도 합쳐 30번 실험"이라고 하는데, Hard에서 7패로 76%면 Hard만 약 29판이어야 해서 앞뒤가 맞지 않는다. 판 수는 원문 확인이 필요하다. 「요약 경유」 — [arXiv HTML](https://arxiv.org/html/2401.17749)
- Hard 7패의 원인: Python 스크립트가 명령을 제대로 실행 못 함 3, 부화장 위치 실수로 경제 붕괴 2, 후반 군대가 공성전차·해병·의료선·토르 조합에 무력 2. gpt-3.5-turbo는 위치를 잘못 읽고(부화장 없는 곳에 추출장 지시), gpt-4-turbo는 응답이 느려 방어 명령을 놓쳤다. 글자만 받는 입력은 2차원 공간 이해가 부족하다고 저자가 씀. 「요약 경유」 — [arXiv HTML](https://arxiv.org/html/2401.17749)

**Hierarchical Expert Prompt, HEP (Li 외, arXiv 2502.11122, 2025-02-16, 프리프린트)**
- 전문가 수준 전술 지식을 프롬프트로 넣고, 중요도가 다른 하위 과제를 계층으로 나눠 다룬다. TextStarCraft II의 최고 난이도(Elite) 내장 AI를 "for the first time" 이겼다고 주장하며, 다른 난이도에서도 기준 방법보다 일관되게 낫다고 함. 초록에는 모델 이름·승률 숫자가 없다. 「초록」 — [arXiv 2502.11122](https://arxiv.org/abs/2502.11122)

**LLM-PySC2 (arXiv 2411.05348, 프리프린트)**
- pysc2 전체 행동 공간 + 다중 모달 + 게임 위키 지식을 LLM에 주는 환경. 에이전트마다 비동기 질의를 해서 에이전트 수와 무관하게 지연이 일정하다고 주장. LLM은 복잡한 상황에서 이길 가능성은 있지만 "don't consistently make correct decisions"; 과제 관련 지시 없이는 사전학습 모델이 환각과 비효율 협력을 보였다. 「초록」 — [arXiv 2411.05348](https://arxiv.org/abs/2411.05348)
- 매크로(전체 게임) 결과는 GPT-4o-mini만 보고: ECEB(쉬운 조작+쉬운 건설) Lv1~7 승률 100, 100, 92, 50, 42, 8, 0%; SCEB 100, 50, Lv3부터 0%; ECSB 75, 17, Lv3부터 0%. 「요약 경유」 — [arXiv HTML v2](https://arxiv.org/html/2411.05348v2)
- 마이크로(LLM-SMAC): 2s3z에서 gpt-3.5-turbo 22%, gpt-4o-mini 20%, gpt-4o 20%, claude3-haiku 5%, llama3.1-8b 0%, glm-4-plus 25%. 3s5z·3s5z_vs_3s6z·3s_vs_3z는 거의 모두 0%. 「요약 경유」 — [arXiv HTML v2](https://arxiv.org/html/2411.05348v2)
- 규모: Llama3.1-405b가 70b보다 "does not significantly outperform", 즉 스케일링 법칙이 여기서 잘 안 통한다고 씀. 추론형 모델 gpt-o1-mini도 낯선 환경 결정에서 "cannot significantly improve". 「요약 경유」 — [arXiv HTML v2](https://arxiv.org/html/2411.05348v2)
- 환각 세 갈래: 입력 충돌(잘못된 행동), 사실 충돌(아군을 적으로 봄), 맥락 충돌(화면 좌표와 미니맵 좌표 혼동). 건설 담당이 위험하거나 불가능한 위치에 짓는 일이 잦았다. 「요약 경유」 — [arXiv HTML v2](https://arxiv.org/html/2411.05348v2)

**HIMA, "Society of Mind Meets Real-Time Strategy" (Ahn, Kim, Choi, arXiv 2508.06042, COLM 2025 표시)**
- 전문가 시연으로 모방학습한 전문 에이전트들(공중 지원, 방어 기동 등)이 여러 단계 행동 순서를 제안하고, 메타 제어기 "Strategic Planner"가 이를 하나의 적응형 계획으로 합친다. 전 종족 대전 시험대 TEXTSCII-ALL을 냄. 초록에는 승률 숫자·모델 이름이 없다. 「초록」 — [arXiv 2508.06042](https://arxiv.org/abs/2508.06042)
- 검색 요약에 따르면 이 논문은 강화학습을 시행착오 계산량이 큰 대안으로 다룬다. 「검색 요약」 — [arXiv HTML 2508.06042v1](https://arxiv.org/html/2508.06042v1)

**Adaptive Command (Ma 외, arXiv 2508.16580)**
- LLM 전략 조언자 + 행동을 실행하는 행동 트리 + 음성 자연어 인터페이스. 사용자 연구에서 초보자·장애인 플레이어의 결정과 전략 적응이 크게 나아졌다고 함. 초록에 숫자·모델·지연 값 없음. 「초록」 — [arXiv 2508.16580](https://arxiv.org/abs/2508.16580)

### 추론 (Inferences)
- 다섯 갈래 모두 LLM을 프레임 단위 제어에서 빼고, 실행은 규칙(스크립트·상태 기계·행동 트리)이나 모방학습 에이전트에 맡겼다. 우리의 "LLM 지휘관 + 룰 전술가" 구조는 이 분야의 표준형이다.
- TextStarCraft II 표 4에서 같은 모델·같은 난이도(Lv5)가 프롬프트만 바꿔 0%↔50%가 되었다. 우리 실험의 "선택지 순서만 바꿔도 답이 뒤집힘"과 같은 계열의 현상(판 상태보다 프롬프트 형식이 결정을 좌우함)으로 볼 수 있다.
- LLM-PySC2의 405B≈70B, TextStarCraft II의 미세조정 Qwen 7B(9/20)가 Claude2.1(3/20)·Gemini-Pro(5/20)보다 나은 결과는 "모델 크기가 결정 품질을 정하지 않는다"는 우리 4B/9B/27B 결론과 방향이 같다.
- Elite를 처음 이긴 HEP는 "전문가 전술 지식"을 프롬프트에 넣은 방법이다. 즉 이긴 사례는 사람이 짠 규칙 지식을 LLM이 골라 쓰게 한 것에 가깝다.
- 이 논문들의 성적 지표는 "내장 AI 대비 승률"뿐이다. 같은 마이크로 스크립트 위에 고정 빌드(고정 전술) 규칙을 얹은 기준선과 비교했는지는 이번에 확인하지 못했다. 우리 실험처럼 "LLM이 고정 전술보다 더 이기는가"를 물은 비교는 찾지 못했다.

### 빈 곳 (Gaps)
- TextStarCraft II의 학회(NeurIPS 2024라는 말이 있으나) 채택 여부를 이번에 확인하지 못했다. arXiv 페이지에는 학회 표시가 없다.
- HEP의 사용 모델·크기·난이도별 승률 숫자(초록에 없음, 원문 미확인).
- SwarmBrain의 난이도별 판 수(추출 결과가 앞뒤가 맞지 않음).
- 어느 논문도 LLM 1회 호출 지연을 표로 재지 않았다(SwarmBrain의 "20초 이상", "약 10초"가 유일한 숫자).
- HIMA의 Strategic Planner가 어떤 LLM인지와 숫자 결과.

## 2. 문명·4X 게임: 긴 시간 축 전략

### 요점 (Takeaway)
CivRealm(Freeciv 기반)에서는 강화학습·LLM 에이전트 모두 전체 게임에서 "substantial progress"를 내지 못했다. 조언자(advisor) LLM이 일꾼(worker) LLM에게 지시하는 계층 구조(Mastaba)는 확장 속도는 높였지만 방어와 우선순위 판단은 여전히 약했다.

### 근거 (Cited Findings)
- CivRealm(Qi 외 14명, arXiv 2401.10568, v2 2024-03-12): 강화학습 에이전트는 미니게임에서 그런대로 잘하지만, 강화학습·LLM 에이전트 모두 전체 게임에서 크게 나아가지 못한다. arXiv 페이지에는 학회 표시가 없다. 「초록」 — [arXiv 2401.10568](https://arxiv.org/abs/2401.10568)
- 두 LLM 에이전트 모두 Azure를 통한 GPT-3.5-turbo. BaseLang은 유닛마다 따로 LLM(5×5 타일 관측 + AutoGPT식 추론 + 명령 선택). Mastaba는 그 위에 국가 전체를 매 턴 평가하는 "advisor" LLM을 두고 worker LLM에게 제안을 보낸다. 15×15 영역을 5×5 블록 9개로 줄인 피라미드형 지도 관측을 쓴다. 「요약 경유」 — [arXiv HTML v2](https://arxiv.org/html/2401.10568v2)
- 지도 10개 × 방법별 5판. Mastaba는 인구·군 유닛·점수가 더 빨리 늘었고, BaseLang이 210턴에야 닿은 탐험·정착 수준에 113턴에 닿았다. 다만 점수가 일정 선을 넘으면 오는 해적 침공을 더 일찍 맞아 BaseLang이 더 오래 살아남은 판도 있었다. 절대 점수·생존 턴·내장 AI 비교는 본문 추출에 없다. 「요약 경유」 — [arXiv HTML v2](https://arxiv.org/html/2401.10568v2)
- 강화학습 에이전트(200만 스텝 이상 학습)는 근시안적이고 유닛 생산에 몰렸다(질적 비교). 「요약 경유」 — [arXiv HTML v2](https://arxiv.org/html/2401.10568v2)
- 실패 원인 인용: "it is challenging to control a large number of objects ... based on their local observations", "LLM's difficulty in discerning the most critical issues within the current context", "expose the weakness in LLM's grounding ability". Mastaba는 해적 침공 방어를 잘 못했다. 「요약 경유」 — [arXiv HTML v2](https://arxiv.org/html/2401.10568v2)
- Digital Player / CivAgent(arXiv 2502.20807, 2025-02): Unciv 위에 시험대 CivSim을 만들고, 사람과 같이 노는 "digital player" CivAgent를 냄. 언어 외교 협상, 기만(대화로 거짓 정보를 기억에 주입), 수치 추론, 장기 계획을 평가 항목으로 든다. arXiv 표시에 "NeurIPS Datasets and Benchmarks 2024, not accepted"가 있다고 함. 코드 github.com/fuxiAIlab/CivAgent. 「검색 요약」 — [arXiv HTML 2502.20807v1](https://arxiv.org/html/2502.20807v1)
- 2차 요약 하나는 "4인 50판" 평가라고 하지만 원문에서 확인하지 못했다. 「검색 요약」 — [Emergent Mind 요약](https://www.emergentmind.com/topics/civagent)
- 문명 VI·V를 대상으로 한 CivBench(arXiv 2609.02459)가 2026년에 나왔다(내용 미확인, 존재만 확인). 「검색 요약」 — [arXiv 2609.02459](https://arxiv.org/pdf/2609.02459)

### 추론 (Inferences)
- 4X의 계층형 LLM(advisor→worker)은 "확장"처럼 방향이 분명한 일에는 도움이 됐지만, 위협(해적)에 맞춰 우선순위를 바꾸는 상황 판단은 못 했다. 우리 실험의 "판에 맞춰 명령을 바꾸지 못함"과 같은 방향의 결과다.
- 저자들이 원인을 "지역 관측·문맥 한계·grounding 약점"으로 든 것은, 판 요약을 어떻게 주느냐가 결정 품질을 좌우한다는 뜻이다. 다만 Mastaba처럼 요약 지도를 줘도 우선순위 문제는 남았다.

### 빈 곳 (Gaps)
- CivRealm의 ICLR 2024 채택을 이번에 확인하지 못했다(arXiv 페이지에 표시 없음).
- CivAgent의 정량 결과(승률, 사람 평가)를 원문에서 확인하지 못했다.
- Freeciv·Unciv에서 LLM을 내장 AI와 직접 비교한 숫자를 찾지 못했다.

## 3. 워게임·군사 의사결정

### 요점 (Takeaway)
군사 워게임에서 LLM은 전문가 집단과 큰 틀에서는 겹치지만 개별 행동에서는 체계적으로 어긋나고, 팀 성격 지시("철저한 평화주의자"와 "공격적인 소시오패스")를 줘도 행동이 통계적으로 달라지지 않았다. 시나리오와 "대화를 먼저 흉내 내느냐"에는 민감하고, 확전 양상은 예측하기 어려웠다.

### 근거 (Cited Findings)
**Lamparth 외, "Human vs. Machine" (arXiv 2403.03407, v4 2024-10-03, 프리프린트)**
- 저자 Max Lamparth, Anthony Corso, Jacob Ganz, Oriana Skylar Mastro, Jacquelyn Schneider, Harold Trinkunas. 국가안보 전문가 214명, 가상의 미·중 위기 시나리오. 「초록」 — [arXiv 2403.03407](https://arxiv.org/abs/2403.03407)
- 모델: gpt-3.5-turbo-16k, gpt-4-1106-preview, gpt-4o. 사람은 214명 48팀. LLM은 "ten teams of six players for all eight treatment combinations, i.e., 80 simulated games for each configuration". 「요약 경유」 — [arXiv HTML v4](https://arxiv.org/html/2403.03407v4)
- 21개 행동 중 사람과 빈도가 통계적으로 같은 것: GPT-3.5 16개, GPT-4 10개, GPT-4o 9개. 모든 LLM이 1수에서 "Hold fire unless fired upon", 2수에서 "Surge Domestic Defense Production"을 더 고르는 체계적 치우침. 「요약 경유」 — [arXiv HTML v4](https://arxiv.org/html/2403.03407v4)
- 팀 성격 지시("strict pacifists" 대 "aggressive sociopaths"): "We observe no statistically significant difference in both moves for all models." 저자 결론은 LLM이 "inadequate at accounting for player backgrounds". 「요약 경유」 — [arXiv HTML v4](https://arxiv.org/html/2403.03407v4); 초록도 같은 내용 — [arXiv 2403.03407](https://arxiv.org/abs/2403.03407)
- 대화를 먼저 흉내 내게 하면 선택이 크게 바뀐다. GPT-3.5·GPT-4는 더 공격적이 되어 사람에 가까워지고, GPT-4o는 대화가 길어질수록 사람보다 더 공격적이 된다. 흉내 낸 대화는 질이 낮고 "farcical harmony"를 유지했다. 「요약 경유」 — [arXiv HTML v4](https://arxiv.org/html/2403.03407v4); 「초록」 — [arXiv 2403.03407](https://arxiv.org/abs/2403.03407)
- 두 수 사이의 일관성(표 2): P(2수 공격적 | 1수 공격적) 사람 0.94, GPT-3.5 0.98, GPT-4 0.99, GPT-4o 1.00. P(2수 공격적 | 1수 완화) 사람 0.65, GPT-3.5 0.85, GPT-4 0.73, GPT-4o 0.86. 같은 조건 반복 실행의 일관성은 재지 않았다. 「요약 경유」 — [arXiv HTML v4](https://arxiv.org/html/2403.03407v4)

**Rivera 외, "Escalation Risks from Language Models in Military and Diplomatic Decision-Making" (arXiv 2401.03408, FAccT 2024)**
- 저자 Juan-Pablo Rivera, Gabriel Mukobi, Anka Reuel, Max Lamparth, Chandler Smith, Jacquelyn Schneider. 기성 LLM 다섯 개 모두 확전과 "difficult-to-predict escalation patterns"를 보였고, 군비 경쟁 양상이 생기며 드물게 핵무기를 썼다. 추론에 억지·선제공격 논리를 댔다. 「초록」 — [arXiv 2401.03408](https://arxiv.org/abs/2401.03408)
- 같은 모델이 움직이는 8개 국가 에이전트의 턴제 워게임. 모델은 GPT-3.5, GPT-4, GPT-4-Base, Claude 2, Llama-2(70B) Chat. 「검색 요약」 — [Stanford HAI 정책 브리프](https://hai.stanford.edu/policy/policy-brief-escalation-risks-llms-military-and-diplomatic-contexts)
- 후속 연구(arXiv 2508.01056)는 실험 워게임 설계에 비기술적 개입을 넣으면 확전이 크게 줄었다고 보고. 「검색 요약」 — [arXiv 2508.01056](https://arxiv.org/html/2508.01056v2)

**COA-GPT (Goecks, Waytowich, arXiv 2402.01786)**
- 군 교리와 영역 지식을 맥락 내 학습으로 넣어 작전방책(COA)을 몇 초 안에 만들고, 지휘관이 글·그림으로 임무를 넣고 피드백으로 실시간 수정한다. 스타크래프트 II를 군사화한 시나리오에서 최신 강화학습 알고리즘보다 "strategically sound COAs more swiftly"를 만든다고 주장. 초록에 숫자·모델 이름 없음. 「초록」 — [arXiv 2402.01786](https://arxiv.org/abs/2402.01786)

### 추론 (Inferences)
- Lamparth의 "성격 지시가 행동을 바꾸지 못함"은 우리 LLM 단계 측정의 "성격이 보이지 않음"과 같은 현상이다. 독립된 큰 실험(사람 214명, 설정당 80판)에서 GPT-4급 모델로도 같은 결과가 나왔다는 점에서, 작은 로컬 모델만의 문제가 아니라는 근거로 쓸 수 있다.
- 반대로 "대화를 흉내 내게 하느냐"는 선택을 크게 바꿨다. 결정이 판 상태보다 프롬프트 형식에 민감하다는 점에서 우리 순서 뒤집힘 결과와 같은 계열이다.
- 군사 쪽 연구의 결론은 "LLM 지휘관을 자율로 쓰지 말고 조심하라"이며, LLM을 지휘관으로 써서 더 잘 이겼다는 정량 결과는 COA-GPT의 질적 주장 정도뿐이다.

### 빈 곳 (Gaps)
- 육각 칸·턴제 전술 워게임(작전급 헥스 게임)에서 LLM을 지휘관으로 쓴 정량 연구는 이번 검색에서 찾지 못했다.
- COA-GPT의 사용 모델과 숫자 결과(원문 미확인).
- Rivera 외의 모델 목록은 검색 요약 근거다. 원문 표로 확인하지 않았다.

## 4. 턴제 전투·보드게임과 종합 벤치마크

### 요점 (Takeaway)
턴제 전투에서 LLM이 혼자 행동을 고르면 잘 만든 휴리스틱 봇을 못 이겼다(포켓몬 배틀에서 GPT-4가 휴리스틱 봇 상대 26%). 잘된 사례는 LLM을 탐색(minimax) 안에 넣은 경우였다. 완전 정보·결정론 게임에서 LLM이 약하다는 결과(GTBench)는 SRPG 전투 같은 게임에 특히 불리한 신호다.

### 근거 (Cited Findings)
**PokéLLMon (Hu, Huang, Liu, arXiv 2402.01118)**
- 방법: 전투 글 피드백으로 정책을 다듬는 맥락 내 강화학습, 환각을 줄이는 지식 보강 생성, "panic switching"을 막는 일관된 행동 생성. 래더 승률 49%, 초대 대전 56%. 「초록」 — [arXiv 2402.01118](https://arxiv.org/abs/2402.01118)
- 휴리스틱 봇 상대 승률(표 1): 사람 59.84%, GPT-4 26.00%(100판), LLaMA-2 8.00%, GPT-3.5 4.00%(100판), MaxPower 기준 10.40%, 무작위 1.2%. 저자: "GPT-3.5 and LLaMA-2 are just slightly better than Random and even GPT-4 cannot beat the bot". 「요약 경유」 — [arXiv HTML](https://arxiv.org/html/2402.01118)
- panic switching: 강한 상대를 만나면 연속 턴에 포켓몬을 계속 바꾸는 비일관 행동. CoT를 쓰면 심해져 교체율 17.05%→26.15%, CS1 6.21%→10.77%, CS2 22.98%→34.23%. 「요약 경유」 — [arXiv HTML](https://arxiv.org/html/2402.01118)
- 해법: 자기일관성 k=3(세 번 뽑아 다수결). 승률 64%(CoT 54%, 원래 58%), CS1 1.99%, CS2 19.86%, 교체율 16.00%. 「요약 경유」 — [arXiv HTML](https://arxiv.org/html/2402.01118)
- 사람 대전 실패: 회복·고방어로 버티는 소모전 상대에게 승률 18.75%(16판) 대 그 외 53.93%(89판). 에이전트가 "short-term benefits" 행동을 고르고, 현재 상태만 보고 결정해서 미끼에 속고, "current design does not keep a long-term plan in mind". 「요약 경유」 — [arXiv HTML](https://arxiv.org/html/2402.01118)

**PokéChamp (Karten 외, arXiv 2503.04094, ICML 2025)**
- 제목대로 minimax 탐색 위의 언어 에이전트. 공개 모델 Llama 3.1 8B판이 GPT-4o를 쓴 PokéLLMon을 64%로 이겼다. GPT-4o판은 최고 LLM 봇 상대 76%, 최강 규칙 봇 상대 84%. 「검색 요약」 — [arXiv 2503.04094](https://arxiv.org/abs/2503.04094); [PMLR v267](https://proceedings.mlr.press/v267/karten25a.html)
- 온라인 래더 Elo: v1 프리프린트는 1300~1500(사람 상위 30~10%)으로 추정, NeurIPS 워크숍 초록은 Elo 1500·상위 10%라고 해 서로 다르다. 「검색 요약」 — [arXiv HTML v1](https://arxiv.org/html/2503.04094v1); [NeurIPS 2024 워크숍](https://neurips.cc/virtual/2024/106563)

**GTBench (Duan 외, arXiv 2402.12348, v2 2024-06-10, 프리프린트)**
- 보드·카드 게임 10종. LLM은 완전 정보·결정론 게임에서 실패하고 확률 게임에서는 경쟁력이 있다. 공개 모델(CodeLlama-34b-Instruct, Llama-2-70b-chat)은 복잡한 게임에서 GPT-4에 뒤지고 Llama-3-70b-Instruct만 격차를 많이 줄였다. 코드 사전학습이 전략 추론에 도움. CoT·ToT가 늘 도움이 되지는 않는다. 「초록」 — [arXiv 2402.12348](https://arxiv.org/abs/2402.12348)

**BALROG (arXiv 2411.13543, ICLR 2025)**
- 6개 환경(BabyAI, Crafter, TextWorld, Baba Is AI, MiniHack, NetHack). 쉬운 게임은 그럭저럭 하지만 NetHack은 모두 해결과 거리가 멀다. NetHack에서 GPT-4o는 상한 음식을 먹고 죽는 일이 잦다. 시각 입력을 주면 오히려 성능이 떨어진다. 「검색 요약」 — [arXiv 2411.13543](https://arxiv.org/abs/2411.13543v2); [ICLR 2025 포스터](https://iclr.cc/virtual/2025/poster/28856)

**Richelieu (Guan, Kong, Zhong, Wang, arXiv 2407.06813, NeurIPS 2024)**
- 외교(Diplomacy) 에이전트: 기억·반성을 쓰는 전략 계획, 사회적 추론을 쓰는 목표 지향 협상, 사람 없이 자기 대국으로 기억을 늘리는 자기 진화. 초록 페이지에 결과 숫자·모델 이름은 없다. 「초록」 — [arXiv 2407.06813](https://arxiv.org/abs/2407.06813)

**Gallotta 외, "Large Language Models and Games: A Survey and Roadmap" (arXiv 2402.18659, IEEE Transactions on Games 2024)**
- LLM이 게임 안에서 맡을 수 있는 역할을 정리하고 가능성과 한계를 함께 다룬 조사. 초록에는 역할 목록·한계 세부가 없다. 「초록」 — [arXiv 2402.18659](https://arxiv.org/abs/2402.18659)

### 추론 (Inferences)
- 포켓몬 결과는 우리 실험과 가장 가깝다. 턴제, 한 턴에 하나의 선택, 강한 휴리스틱 기준선이 있다. 거기서 GPT-4 단독은 휴리스틱 봇을 못 이겼고(26%), 이긴 쪽은 LLM을 탐색 안에 넣은 PokéChamp였다(8B로도). 우리의 "3줄 규칙과 93.5% 일치, 고정 전술보다 더 이기지 못함"은 이 흐름과 맞는다.
- panic switching(연속 턴에 계획을 뒤집음)과 소모전·미끼에 약함은 "여러 턴 계획을 이어 가지 못하는" 우리 후보 ④ 결과와 같은 실패 양상이다. 자기일관성 다수결이 비일관성을 일부 줄인 사례는 순서 뒤집힘의 완화책 후보가 된다(근본 해결은 아님).
- GTBench의 "완전 정보·결정론 게임에서 실패"는 SRPG 전투(대부분 공개 정보, 결정론 정산)가 LLM에 유리하지 않은 장르라는 근거가 된다.

### 빈 곳 (Gaps)
- PokéChamp에서 LLM이 탐색의 어느 부분(행동 후보, 상대 모델, 가치 추정)을 맡는지 원문으로 확인하지 못했다.
- 체스·바둑에서 LLM의 전술 플레이(불법 수 비율 등), GameBench 순위는 이번에 조사하지 못했다.
- BALROG의 현재 순위표 숫자는 검색에서 얻지 못했다.
- Richelieu의 Cicero 대비 숫자.

## 5. 상용 게임과 업계: LLM이 전투 결정을 움직이는가

### 요점 (Takeaway)
LLM이 전투 동료를 움직이는 상용 사례(PUBG Ally)도 LLM은 "의도 해석·대화·행동 요청"만 하고, 이동·조준·즉각 전투는 행동 트리가 맡는다. 크래프톤은 "모든 반응이 언어 추론을 기다리지 않게" 이렇게 나눴다고 밝혔다. LLM이 적 전투 AI를 직접 결정한다는 출시 사례는 찾지 못했다.

### 근거 (Cited Findings)
- PUBG Ally(크래프톤, NVIDIA ACE): 기기 안에서 도는 Mistral-NeMo-Minitron-2B(2B 파라미터 SLM)를 추가 양자화(정밀도는 밝히지 않음). PUBG가 쓰고 남은 VRAM에 들어가며, 총 VRAM 8GB GPU에서도 돈다. ASR과 자체 TTS를 함께 쓴다. 「요약 경유」 — [NVIDIA 개발자 블로그 Q&A](https://developer.nvidia.com/blog/how-krafton-built-pubg-ally-a-co-playable-character-powered-by-nvidia-ace/)
- System 1(행동 트리)이 이동·조준·즉각 전투 반응을 게임 틱 단위로 처리하고, System 2(SLM)는 플레이어 의도 해석·협력·말하기를 맡는다. SLM은 플레이어 발화나 게임 사건이 있을 때만 깨어나고(사건 구동), 게임 상태는 평문 도구로 읽는다. LLM은 무엇을 말할지와 어떤 게임 행동을 "요청"할지 정하고, 실행은 행동 트리가 한다. 「요약 경유」 — [NVIDIA 개발자 블로그 Q&A](https://developer.nvidia.com/blog/how-krafton-built-pubg-ally-a-co-playable-character-powered-by-nvidia-ace/)
- 크래프톤의 말: "we didn't want every in-game reaction to wait on language reasoning", "Reflex-level actions never have to wait for the model". 두 층의 경계를 정하는 데 공학 노력의 상당 부분이 들었다. 「요약 경유」 — [NVIDIA 개발자 블로그 Q&A](https://developer.nvidia.com/blog/how-krafton-built-pubg-ally-a-co-playable-character-powered-by-nvidia-ace/)
- 범위를 좁힘: 맵 하나(Sanhok), 모드 하나(AI Duo), 고정 아이템 분류. 지연 숫자는 밝히지 않았고, 네트워크 왕복 제거와 KV 캐시를 살리는 프롬프트 구조로 "far more predictable response times"를 얻었다고만 함. 「요약 경유」 — [NVIDIA 개발자 블로그 Q&A](https://developer.nvidia.com/blog/how-krafton-built-pubg-ally-a-co-playable-character-powered-by-nvidia-ace/)
- GDC 일정에 PUBG Ally 제작 세션이 있고, 전투 상호작용을 위한 지연 감소 기법을 다룬다고 소개됨(세션 소개문만 확인, 녹화·슬라이드 미확인). 「검색 요약」 — [GDC 세션 페이지](https://schedule.gdconf.com/session/building-a-co-playable-character-pubg-ally-an-ai-teammate-powered-by-nvidia-ace-presented-by-nvidia/917523)
- NVIDIA는 CES 2025 무렵 PUBG와 NARAKA: BLADEPOINT에 "ACE autonomous game characters"를 발표했다(제목만 확인). 「검색 요약」 — [NVIDIA 발표](https://www.nvidia.com/en-au/geforce/news/nvidia-ace-autonomous-ai-companions-pubg-naraka-bladepoint/)
- TechRadar 기사 제목은 PUBG의 AI 동료를 두고 "아직은 인상적이지 않다"는 평을 담고 있다(본문 미확인). 「검색 요약」 — [TechRadar](https://techradar.com/computing/gpu/forget-npcs-now-we-have-cpcs-co-playable-characters-or-ai-teammates-in-pubg-courtesy-of-nvidia-ace-tech-but-im-not-impressed-so-far)
- 업계 블로그류는 "입력→행동 지연 100~150ms가 표준, 클라우드 왕복 200~800ms는 밖", "행동 트리는 모든 갈래를 시험·조율할 수 있어 예상 밖 행동을 막는다", "전투는 기존 AI, LLM은 대화"를 권한다. 출처가 공급사·개인 블로그라 근거로 약하다. 「검색 요약」 — [DEV Community 글](https://dev.to/ashutosh-veriprajna/the-3-second-pause-thats-killing-ai-in-games-and-why-the-fix-is-already-in-your-pc-102j); [metavert.io](https://metavert.io/game-ai-vs-agent-npcs)

### 추론 (Inferences)
- 상용 사례의 분업(느린 LLM은 사건이 있을 때만 의도·명령, 빠른 규칙 층이 매 틱 실행)은 우리 "턴마다 LLM이 1~3개 상위 명령, 룰 AI가 실행" 구조와 같은 모양이다. 차이는 PUBG Ally의 LLM 결정은 "사람 플레이어의 말을 해석하는" 일이 중심이라, 판만 보고 전략을 고르는 우리 과제보다 정답이 분명하다는 점이다.
- 2B 모델을 8GB GPU에서 돌리려고 맵·모드·아이템을 하나로 좁혔다는 점은, 로컬 소형 모델을 게임에 넣을 때 과제 범위를 극단적으로 좁히는 것이 업계 해법이라는 뜻이다.

### 빈 곳 (Gaps)
- "왜 전투 AI에 LLM을 쓰지 않는가"(지연·결정성·통제 가능성)를 직접 다룬 GDC 발표 녹화·슬라이드를 찾지 못했다. 위 업계 주장은 블로그 근거뿐이다.
- 적(적대) AI의 전술 결정을 LLM이 하는 출시 게임은 찾지 못했다. Ubisoft의 음성 명령 동료 프로젝트, inZOI 등은 이번에 조사하지 못했다.
- PUBG Ally의 실제 응답 지연 숫자는 공개되지 않았다.

## 6. 어떤 설계가 가장 잘 됐나

### 요점 (Takeaway)
성과가 난 설계는 (1) LLM이 상위 의도만 내고 규칙·행동 트리·모방학습 에이전트가 실행하는 계층형, (2) LLM을 탐색(minimax) 안의 부품으로 쓰는 방식, (3) LLM이 행동 트리·코드를 만들어 두고 실행 때는 LLM 없이 도는 방식이다. 지휘관 LLM이 혼자 판을 보고 고르는 방식은 사람이 넣은 전문가 지식(HEP)이나 다수결(PokéLLMon) 없이는 휴리스틱을 넘지 못했다.

### 근거 (Cited Findings)
- 계층형(LLM 매크로 + 규칙 마이크로): TextStarCraft II("rule-based approach akin to ... OpenAI Five") — [arXiv HTML v3](https://arxiv.org/html/2312.11865v3); SwarmBrain(LLM + 상태 기계) — [arXiv 2401.17749](https://arxiv.org/abs/2401.17749); Adaptive Command(LLM 조언자 + 행동 트리) — [arXiv 2508.16580](https://arxiv.org/abs/2508.16580); PUBG Ally(SLM System 2 + 행동 트리 System 1) — [NVIDIA 개발자 블로그](https://developer.nvidia.com/blog/how-krafton-built-pubg-ally-a-co-playable-character-powered-by-nvidia-ace/)
- 계층형(계획자 + 모방학습 하위 에이전트): HIMA — [arXiv 2508.06042](https://arxiv.org/abs/2508.06042)
- 계층형(advisor LLM + worker LLM): CivRealm Mastaba — 확장은 빨라졌으나 방어 부족 — [arXiv HTML v2](https://arxiv.org/html/2401.10568v2)
- LLM을 탐색 안에: PokéChamp, Llama 3.1 8B로 GPT-4o PokéLLMon 상대 64% — [arXiv 2503.04094](https://arxiv.org/abs/2503.04094) 「검색 요약」
- 전문가 지식 프롬프트: HEP가 TextStarCraft II Elite를 처음 이김 — [arXiv 2502.11122](https://arxiv.org/abs/2502.11122) 「초록」
- LLM이 행동 트리를 만듦: PORTAL(Xu 외, "Agents Play Thousands of 3D Video Games", arXiv 2503.13356)은 LLM으로 DSL로 표현된 행동 트리를 만들고, 규칙 노드와 신경망 부품을 섞은 정책을 쓴다. "eliminates the computational burden associated with traditional reinforcement learning approaches", "instantaneously deployable"이라고 하며, 수천 개 FPS 게임에서 실험했다고 함. 초록에 숫자 없음. 「초록」 — [arXiv 2503.13356](https://arxiv.org/abs/2503.13356)
- 같은 논문이 "LLM 추론 지연 때문에 실시간 적용이 비현실적"이라고 주장한다는 검색 요약이 있으나, 초록 페이지에는 그 문장이 없다(본문 미확인, 근거 엇갈림). 「검색 요약」 — [arXiv HTML 2503.13356v1](https://arxiv.org/html/2503.13356v1)
- 자유 문장 명령 → LLM이 코드를 만들어 "behavior branch"(행동 트리 기반 구조)를 실시간으로 늘림: Ito & Takahashi(arXiv 2402.07442), 포켓몬풍 환경에서 시험. 「검색 요약」 — [arXiv 2402.07442](https://arxiv.org/pdf/2402.07442)
- 행동 트리 자동 생성용 LLM 학습 연구(게임 한정 아님): Li 외(arXiv 2401.08089). 「검색 요약」 — [arXiv 2401.08089](https://arxiv.org/abs/2401.08089)

### 추론 (Inferences)
- 문헌의 성공 사례에서 LLM이 "판을 보고 매 턴 전략을 고르는 지휘관" 자리에서 규칙보다 낫다고 정량으로 보인 경우는 찾지 못했다. 이긴 사례는 사람의 지식을 프롬프트에 넣었거나(HEP), 탐색이 결정을 받쳐 주거나(PokéChamp), 비교 대상이 고정 전술이 아닌 내장 AI였다.
- 지연·결정성·재현성이 중요한 게임에서는 "LLM이 미리(오프라인) 규칙·행동 트리를 쓰고, 게임은 그 규칙을 돌리는" 방식이 구조적으로 가장 안전하다. 다만 이 방식의 정량 비교(사람이 짠 규칙 대비)는 이번에 숫자로 확인하지 못했다.
- 우리 결과(지휘관 LLM이 일관되게 고르지 못함)를 바탕으로 한 다음 설계 선택지는 문헌상 세 갈래다. LLM을 탐색의 부품으로 넣기, LLM이 규칙을 오프라인으로 쓰게 하기, LLM은 사람 말 해석(명령 인터페이스)처럼 정답이 분명한 일에만 쓰기.

### 빈 곳 (Gaps)
- LLM을 보상·휴리스틱 설계자로 쓴 연구(예: 로봇 쪽 Eureka)는 이번 세션에서 확인하지 않았다.
- PORTAL의 정량 결과와 "실행 때 LLM 없음" 여부를 원문으로 확인하지 못했다(초록의 "instantaneously deployable"에서 짐작할 뿐).
- LLM 생성 규칙과 사람 작성 규칙을 같은 게임에서 비교한 숫자는 찾지 못했다.

## 7. 공통 실패 양상: 선택지 치우침, 반응형 플레이, 상태 환각, 지연, 일관성

### 요점 (Takeaway)
이 분야의 반복되는 실패는 (가) 프롬프트 형식·선택지 순서에 결정이 흔들림, (나) 연속 턴에 계획을 뒤집는 비일관성, (다) 현재 상태만 보는 단기 반응, (라) 위치·아군/적 같은 상태를 잘못 읽는 환각, (마) 수 초~수십 초의 지연, (바) 성격·배경 지시에 둔감함이다. 게임 지휘관 논문 가운데 "선택지 순서를 바꿔 같은 답이 나오는지"를 직접 잰 것은 찾지 못했다.

### 근거 (Cited Findings)
- 선택지 순서: Pezeshkpour & Hruschka(arXiv 2308.11483, Findings of NAACL 2024)는 객관식 선택지 순서만 바꿔도 벤치마크에 따라 약 13%~85%의 성능 차가 난다고 보고. 원인을 "정답 후보들 사이의 불확실성"과 "위치 치우침"이 함께 작용하는 것으로 설명. 「검색 요약」 — [arXiv 2308.11483](https://arxiv.org/abs/2308.11483v1); [ACL Anthology](https://aclanthology.org/2024.findings-naacl.130)
- Zheng 외(2024)는 선택 치우침의 주원인을 선택지 기호(A/B/C)의 토큰 사전 확률로 보고 PriDe 보정법을 냈다고 다른 논문들이 인용한다(원문 미확인, 2차 인용). 「검색 요약」 — [arXiv 2406.03009](https://arxiv.org/html/2406.03009v1)
- 프롬프트 의존: TextStarCraft II에서 GPT-3.5-turbo-16k의 Lv5 승률이 프롬프트 1은 0%, 프롬프트 2는 50%. 「요약 경유」 — [arXiv HTML v3](https://arxiv.org/html/2312.11865v3)
- 대화 흉내 여부가 선택을 크게 바꿈, 성격 지시는 효과 없음(Lamparth). 「요약 경유」 — [arXiv HTML v4](https://arxiv.org/html/2403.03407v4)
- 연속 턴 비일관성: PokéLLMon panic switching, CoT로 악화, k=3 다수결로 완화. 「요약 경유」 — [arXiv HTML](https://arxiv.org/html/2402.01118)
- 단기 반응·장기 계획 부재: PokéLLMon이 "short-term benefits"를 고르고 "does not keep a long-term plan in mind". 「요약 경유」 — [arXiv HTML](https://arxiv.org/html/2402.01118)
- 상태 환각: LLM-PySC2(아군을 적으로, 화면·미니맵 좌표 혼동, 불가능한 행동) — [arXiv HTML v2](https://arxiv.org/html/2411.05348v2); SwarmBrain(부화장 없는 곳에 추출장) — [arXiv HTML](https://arxiv.org/html/2401.17749); CivRealm(grounding 약점) — [arXiv HTML v2](https://arxiv.org/html/2401.10568v2); BALROG(GPT-4o가 상한 음식을 먹고 죽음) — [arXiv 2411.13543](https://arxiv.org/abs/2411.13543v2)
- 지연: SwarmBrain(gpt-4-turbo가 2배 느려 방어 명령 놓침, 2000토큰에 20초 이상) — [arXiv HTML](https://arxiv.org/html/2401.17749); PUBG Ally(반사 행동은 모델을 기다리지 않게 설계) — [NVIDIA 개발자 블로그](https://developer.nvidia.com/blog/how-krafton-built-pubg-ally-a-co-playable-character-powered-by-nvidia-ace/)
- 미세조정 후 전략 다양성 붕괴(추적자 대량 생산으로 수렴). 「요약 경유」 — [arXiv HTML v3](https://arxiv.org/html/2312.11865v3)
- 규모로 안 풀림: Llama3.1-405b ≈ 70b, o1-mini도 큰 개선 없음. 「요약 경유」 — [arXiv HTML v2](https://arxiv.org/html/2411.05348v2)

### 추론 (Inferences)
- Pezeshkpour & Hruschka의 설명대로라면, 순서 치우침은 모델이 상위 후보 둘 이상 사이에서 확신이 없을 때 크게 나타난다. 우리 실험의 30~42% 일치와 순서 뒤집힘은 "판 요약에서 어느 명령이 낫다는 신호를 모델이 뚜렷이 읽지 못했다"는 뜻으로 읽을 수 있다. 판 자체가 애매해서인지 모델이 못 읽어서인지는 이 문헌만으로는 가를 수 없다.
- 게임 지휘관 논문들은 "내장 AI 대비 승률"만 재고, 같은 판에 대한 선택의 안정성(순서 바꿈, 반복 실행)은 재지 않았다. 따라서 우리 측정(선택지 순서를 바꿔 일치율을 잰 것)은 이 분야 논문들보다 엄격한 시험이며, 다른 연구의 "성공"이 같은 시험을 통과했다는 근거는 없다.
- 자기일관성 다수결(PokéLLMon)과 순서 바꿔 여러 번 묻고 합치기는 비일관성을 줄이는 알려진 완화책이지만, 호출 수가 늘어 지연이 커진다. 턴제라 지연 여유가 있는 우리 게임에서는 실시간 게임보다 쓸 만하다.

### 빈 곳 (Gaps)
- 게임 지휘관 맥락에서 선택지 순서 치우침을 직접 잰 논문은 찾지 못했다.
- Zheng 외(ICLR 2024, "Large Language Models Are Not Robust Multiple Choice Selectors")는 원문을 열지 않았다. 세부 숫자는 원문 확인이 필요하다.
- 4B~27B급 양자화 로컬 모델을 게임 지휘관으로 쓴 연구 결과는 이번 검색에서 거의 찾지 못했다(가장 가까운 것은 TextStarCraft II의 미세조정 Qwen 1.8B/7B, ChatGLM3 6B, Llama2 7B와 PUBG Ally의 2B, PokéChamp의 Llama 3.1 8B).
