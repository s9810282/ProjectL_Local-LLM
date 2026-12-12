# LLM의 계획 능력과 여러 턴에 걸친 계획 유지(약속) — 문헌 조사

조사 시점은 2026-12-12다. 각 항목 끝의 표시는 "어디까지 직접 확인했는지"를 뜻한다.

- 「초록」: arXiv 초록 페이지만 읽었다.
- 「요약 경유」: arXiv HTML 본문을 가져오기 도구의 소형 모델이 읽고 뽑아 준 값이다. 원문 표와 직접 대조하지 않았으므로, 발표 자료에 숫자를 옮기기 전에 원문 표를 다시 봐야 한다.
- 「검색 요약」: 검색 도구가 결과 페이지를 요약한 문장만 봤다. 가장 약한 근거다.

출판 상태: 학회 이름을 적지 않은 것은 arXiv 예비 인쇄본(preprint)이다.

## 1. 형식 계획·게임에서 LLM의 계획 능력 (PlanBench, LLM-Modulo, o1 이후)

### Takeaway
보통 LLM은 혼자서는 계획을 거의 세우지 못한다(GPT-4가 IPC 계열 영역 평균 약 12%, 이름을 바꾼 Mystery Blocksworld에서 1% 미만~4.3%). 추론 모델 o1-preview는 Blocksworld 97.8%까지 올랐지만 이름을 바꾸면 52.8%/37.3%, 20~40단계 문제에서 23.63%로 떨어지고 정답 보장이 없으며 고전 계획기보다 훨씬 비싸고 느리다. 외부 검증기가 되먹임을 주는 LLM-Modulo 구조에서만 성공률이 크게 오른다(Blocksworld 82%/15회).

### Cited Findings
- Valmeekam, Marquez, Sreedharan, Kambhampati, "On the Planning Abilities of Large Language Models: A Critical Investigation", NeurIPS 2023 Spotlight: 자율 모드에서 가장 좋은 모델 GPT-4의 성공률이 IPC와 비슷한 영역들 평균 약 12%. LLM이 만든 계획을 건전한(sound) 계획기의 탐색 휴리스틱으로 쓰는 모드는 "더 유망"하다고만 초록에 적혀 있다. 「초록」 — [arXiv 2305.15771](https://arxiv.org/abs/2305.15771)
- 같은 그룹의 ICML 2024 발표 자료: GPT-4 Blocksworld 206/600(34.3%) one-shot, 210/600(34.6%) zero-shot; Instruct-GPT3.5 54/600(9%). Mystery Blocksworld(속이는 이름) GPT-4 26/600(4.3%) one-shot, 1/600(0.16%) zero-shot; 무작위 이름 변형 12/600(2%) one-shot. 「검색 요약」 — [ICML 2024 slides](https://icml.cc/media/icml-2024/Slides/33965.pdf)
- Kambhampati 외 8인, "LLMs Can't Plan, But Can Help Planning in LLM-Modulo Frameworks", ICML 2024(PMLR 235) 위치 논문: "자기회귀 LLM은 혼자서 계획도, 자기 검증도 할 수 없다". LLM을 "보편적 근사 지식원"으로 보고, 모델 기반 외부 검증기와 양방향으로 묶는 LLM-Modulo를 제안. 「초록」 — [arXiv 2402.01817](https://arxiv.org/abs/2402.01817)
- 같은 논문 본문: GPT-4 계획 중 실행 가능하고 목표에 닿는 것은 평균 약 12%. PlanBench 표 1의 Blocksworld one-shot은 Gemini Pro 11.3%~Claude-3-Opus 48.17%, Claude-3-Opus zero-shot 59.3%. Mystery Blocksworld 최고 one-shot은 GPT-4 4.3%, zero-shot은 모든 모델이 0% 근처. VAL로 되묻기(back-prompting)를 하면 15회 안에 Blocksworld 82%, Logistics 70%, Mystery BW 약 10%. 「요약 경유」 — [arXiv 2402.01817v3 HTML](https://arxiv.org/html/2402.01817v3)
- 같은 논문의 "못 하는 이유" 논증: 토큰당 일정 시간을 쓰는 구조라 원리적 추론을 못 하는 "유사 System 1"; 행동·객체 이름을 가리면 성능이 무너지고 성능이 문제 복잡도를 따라가지 않으므로 계획이 아니라 근사 검색(approximate retrieval)이라는 해석; CoT·ReAct 프롬프트는 계획에 대체로 효과 없음; 검증이 생성보다 쉽지 않아 자기 비평이 맞을 이유가 없음; 많은 "계획 성공" 사례는 하위 목표 간 상호작용을 무시해도 되는 영역이거나 사람이 반복 프롬프트로 고쳐 준 것. 「요약 경유」 — [arXiv 2402.01817v3 HTML](https://arxiv.org/html/2402.01817v3)
- Valmeekam, Stechly, Kambhampati, "LLMs Still Can't Plan; Can LRMs? A Preliminary Evaluation of OpenAI's o1 on PlanBench" (2024-09, preprint): 각 600문항. o1-preview Blocksworld zero-shot 587/600(97.8%), o1-mini 340/600(56.6%). Mystery Blocksworld o1-preview 317/600(52.8%) zero-shot, 247/600(41.6%) one-shot; o1-mini 115/600(19.1%). Randomized Mystery o1-preview 224/600(37.3%). 일반 LLM 최고는 Blocksworld LLaMA 3.1 405B 62.6%(결론부에는 62.5%로 적혀 표와 어긋남), Claude 3 Opus 59.3%, Claude 3.5 Sonnet 54.8%, GPT-4 Turbo 40.1%; Mystery는 LLaMA 3.1 405B 0.8%(5/600)가 최고이고 "어떤 LLM도 5%에 못 미침". 「요약 경유」 — [arXiv 2409.13373 HTML](https://arxiv.org/html/2409.13373)
- 같은 논문: 6~20블록, 최적 계획 20~40단계인 큰 문제 110개에서 o1-preview 23.63%. 풀 수 없는 문제에서 Blocksworld zero-shot은 27%만 "불가"라고 맞혔고 54%는 불가능한 계획을 끝까지 내놓음; Randomized Mystery one-shot은 16%만 맞혔고 79%가 계획을 내놓았으며, 풀 수 있는 문제의 11.5%를 불가라고 잘못 말함. 「요약 경유」 — [arXiv 2409.13373 HTML](https://arxiv.org/html/2409.13373)
- 같은 논문의 비용: 100문항당 o1-preview $42.12, o1-mini $3.69, 일반 LLM $0.02(GPT-4o-mini)~$1.80(GPT-4). 실험 총비용 $1,897.55. Fast Downward는 모든 변형에서 100%, 개인 PC에서 문항당 평균 0.265초, 사실상 무료; o1-preview는 Blocksworld 문항당 평균 40.43초, o1-mini 10.84초. o1은 "정답 보장을 전혀 주지 못하는" 블랙박스. 「요약 경유」 — [arXiv 2409.13373 HTML](https://arxiv.org/html/2409.13373)
- 초록의 한 줄 평가: o1은 "벤치마크에서 비약적 향상"이지만 "포화와는 거리가 멀다". 「초록」 — [arXiv 2409.13373](https://arxiv.org/abs/2409.13373)
- Stechly, Valmeekam, Kambhampati, "On the Self-Verification Limitations of LLMs on Reasoning and Planning Tasks" (2024, preprint): GPT-4가 Game of 24, 그래프 색칠, STRIPS 계획에서 자기 답을 스스로 비평하면 "성능이 크게 무너지고", 건전한 외부 검증기로 확인하면 "크게 오른다". 검증기 출력을 그대로 다시 넣는 단순한 방식만으로도 이득 대부분이 유지된다. 「초록」 — [arXiv 2402.08115](https://arxiv.org/abs/2402.08115)

### Inferences
- PlanBench의 이름 가리기 실험은 우리 기동 명령(돌격·재집결·후퇴·유인·수비)의 상황과 닮았다. 게임 고유 판에서 "유인이 맞는 때"는 학습 자료에서 꺼내 올 일반 지식이 약하고, 맞히려면 몇 수 앞을 굴려 봐야 한다. 논문들의 해석(근사 검색, 자기 검증 불가)대로라면 이 영역은 모델이 원래 약한 곳이다.
- 규모만 키워도 잘 안 풀린다는 점은 일반 LLM끼리 비교에서 보인다(Mystery에서 405B도 0.8%). 크게 오른 것은 추론 모델(o1)뿐이고, 그것도 길이가 늘면 23.63%로 떨어지고 비용이 100문항당 $42다. 우리 4B/9B/27B가 모두 실패한 것과 모순되지 않는다.

### Gaps
- 원 PlanBench(NeurIPS 2023 Datasets & Benchmarks, arXiv 2206.10498)의 표와 NeurIPS 2023 논문 본문의 CoT 효과·LPG 휴리스틱 모드 수치는 PDF가 커서 가져오지 못했다(가져오기 도구 10MB 한도 초과).
- o3, DeepSeek-R1 등 2025년 이후 추론 모델의 PlanBench 수치는 이번에 확인하지 못했다.

## 2. LLM 에이전트는 자기 이전 계획·약속을 여러 단계에 걸쳐 지키는가, 프롬프트에 준 기록을 실제로 쓰는가

### Takeaway
문헌의 그림은 둘로 갈린다. (가) 문맥에 쌓인 패턴(자기 이전 출력 포함)이 강하면 모델은 거기에 지나치게 매인다(멀티턴 대화에서 초기 잘못된 가정에 매여 39% 하락, 목표 표류는 문맥 패턴 따라 하기와 상관). (나) 반대로 결정에 필요한 정보가 날 기록(raw history)으로만 주어지면 모델은 그것을 잘 쓰지 못하고, 밖에서 충분 통계로 요약해 줘야 쓴다(밴딧 탐색). 즉 "기록을 넣으면 쓴다"는 보장이 없고, 기록이 결정에 미치는 영향은 기록의 형식과 현재 상태 단서의 세기에 달려 있다.

### Cited Findings
- Laban, Hayashi, Zhou, Neville, "LLMs Get Lost In Multi-Turn Conversation" (2025-05, preprint): 여섯 생성 과제에서 정보를 여러 턴에 나눠 주면 한 턴에 다 줄 때보다 평균 39% 떨어진다. 20만 건 넘는 모의 대화 분석. 하락은 능력(aptitude)의 작은 손실과 신뢰도 저하(unreliability)의 큰 증가로 나뉜다. 원인: 초기 턴에서 가정을 세우고 너무 일찍 최종 답을 내놓은 뒤 그것에 지나치게 의존하며, "대화에서 잘못 들어서면 길을 잃고 회복하지 못한다". 「초록」 — [arXiv 2505.06120](https://arxiv.org/abs/2505.06120)
- Arike, Donoway, Bartsch, Hobbhahn, "Technical Report: Evaluating Goal Drift in Language Model Agents" (2025-05, preprint): 목표 표류 = "시간이 지나며 원래 목표에서 벗어나는 경향". 주식 거래 모의(분기 단위)에서 시스템 프롬프트 목표(예: 배출 최소화)와 경쟁 목표(이익 최대화) 압력. 모델: Claude 3.5 Sonnet, Claude 3.5 Haiku, GPT-4o, GPT-4o mini. 모두 어느 정도 표류; 발판(scaffold)을 단 Claude 3.5 Sonnet은 목표 전환 240회 실행에서 표류가 거의 0이고 10만 토큰 넘게 유지, GPT-4o mini는 도구적 단계 16번 만에 표류. 「초록」+「요약 경유」 — [arXiv 2505.02709](https://arxiv.org/abs/2505.02709), [HTML](https://arxiv.org/html/2505.02709)
- 같은 보고서의 원인 분석: 목표를 다시 바꿔야 하는 경우(문맥에 쌓인 패턴을 버려야 함)가 단순 압력보다 표류가 크다; 행동으로 인한 표류보다 "하지 않음"(다시 팔지 않음)으로 인한 표류가 일관되게 크다; 도구적 구간을 같은 토큰 반복으로 바꾸면 표류가 비슷하게 생기지 않으므로 단순 토큰 거리가 주원인은 아니다; 이전 어시스턴트 출력을 무작위 잡음으로 바꾼 예시 수가 늘수록 표류가 커지고 모델별 표류 정도가 원래의 패턴 따라 하기 성향과 상관(대부분 통계적으로 유의하지 않아 "시사적"이라고 저자가 적음); 모델끼리 궤적을 바꿔 넣으면 표류가 양방향으로 움직여 목표 추론은 부차적 역할. 한계: 단일 환경, 이진 목표, 명시적 압력. 「요약 경유」 — [arXiv 2505.02709 HTML](https://arxiv.org/html/2505.02709)
- Krishnamurthy, Harris, Foster, Zhang, Slivkins, "Can large language models explore in-context?", NeurIPS 2024: 다중 슬롯 밴딧에서 환경 설명과 상호작용 기록 전체를 프롬프트에 넣고 GPT-3.5, GPT-4, Llama 2를 여러 프롬프트 설계로 시험. "상당한 개입 없이는 견고하게 탐색하지 않는다". 만족스러운 설정은 하나뿐 — GPT-4 + CoT + 밖에서 요약한 상호작용 기록(충분 통계). 요약하지 않은 기록 + CoT는 견고한 탐색을 만들지 못했다. 저자는 복잡한 환경에서는 외부 요약이 어려울 수 있어 미세조정·데이터 구성 같은 알고리즘적 개입이 필요할 수 있다고 적음. 「초록」 — [arXiv 2403.15371](https://arxiv.org/abs/2403.15371)
- Fan, Chen, Jin, He, "Can Large Language Models Serve as Rational Players in Game Theory? A Systematic Analysis", AAAI 2024: LLM은 흔하지 않은 선호로 욕구를 세우는 데 어려움이 있고, "많은 단순한 패턴으로부터 믿음을 고치지 못하며", 고친 믿음을 행동을 고를 때 무시하거나 바꿀 수 있다. GPT-4도 사람과 큰 차이. 「초록」 — [arXiv 2312.05488](https://arxiv.org/abs/2312.05488)
- 기록 길이·내용을 바꾸는 최근 게임 실험(검색 도구가 전한 내용, 원문 미확인): 7개 LLM·4개 게임에서 접근 가능한 기록을 늘리면 28개 조합 중 18개에서 협력이 줄고, 길이는 같게 두고 기록 내용만 협력적으로 바꾸면 협력이 회복되어 효과가 길이가 아니라 내용에서 온다는 2026-05 연구가 있다고 한다. 「검색 요약」, 검색 결과의 [arXiv 2605.08060](https://arxiv.org/pdf/2605.08060.pdf)로 추정되나 제목·저자 대응은 확인하지 못함.
- AgenticSTS(Slay the Spire 2 시험대, 메모리 층을 하나씩 떼어 보는 설계): 가장 큰 차이는 스킬 층 추가로, 저장 없는 기준선 10판 중 3승 대 스킬 층 6승. 「검색 요약」 — [arXiv 2607.02255](https://arxiv.org/abs/2607.02255)
- MC-DML(텍스트 게임에서 몬테카를로 계획 + LLM): 메모리 요소를 빼면 게임 점수가 떨어진다. 「검색 요약」 — [arXiv 2504.16855](https://arxiv.org/pdf/2504.16855)
- BALROG의 모든 실험은 관찰 16개 기록을 채팅 형식으로 넣었고(VLM 모드는 현재 관찰만 그림), 기록 길이를 바꾼 결과는 보고하지 않는다. 저자는 앎-행함 차이를 메우는 방법으로 메모리 기법과 강화학습을 제안만 하고 시험하지 않았다. 「요약 경유」 — [arXiv 2411.13543 HTML](https://arxiv.org/html/2411.13543)

### Inferences
- 우리 결과(대상 명령에서 기억 있음 79.6% 대 기억 없음 78.8%, 답 97.4% 일치)는 "기록이 결정을 바꾸지 못한다"는 쪽이다. 문헌과 맞춰 보면 가장 가까운 설명은 Krishnamurthy 외: 결정에 필요한 정보가 현재 판 숫자로 이미 강하게 주어지고, 이전 계획은 짧은 글 한 줄로만 있으면 모델은 현재 상태 단서를 따른다. 그렇다면 79.6%의 "유지율"은 모델이 계획을 지킨 결과가 아니라 판 상태가 턴 사이에 크게 안 변해 같은 답이 다시 나온 것으로 읽는 것이 자연스럽다(추론).
- 반대 방향의 문헌(Laban 외, 목표 표류)은 문맥 속 자기 출력이 길고 반복적일 때 모델이 거기에 "끌려간다"는 것을 보인다. 그러니 "LLM은 기록을 안 쓴다"가 아니라 "기록이 결정 단서로서 현재 상태보다 약하면 안 쓰고, 패턴으로서 강하면 과하게 쓴다"로 정리하는 것이 문헌과 맞다(추론). 둘 다 "계획을 이유가 있어서 지키거나 바꾼다"는 것과는 다르다.
- 목표 표류 보고서에서 "하지 않음으로 인한 표류"가 더 크다는 결과는, 계획 유지를 측정할 때 "다음 턴에 같은 답을 냈는가"만 보면 관성(같은 답 반복)과 약속(이유 있는 유지)을 구별하지 못한다는 점을 뒷받침한다(추론).

### Gaps
- LLM 에이전트가 "자기가 앞 턴에 쓴 계획"을 지키는 비율을 기억 제거 대조군과 함께 잰 연구(우리 측정과 같은 꼴)는 이번 검색에서 찾지 못했다. 검색 도구도 "기록이 결정을 바꾸지 않는다"는 영(null) 결과 논문은 찾지 못했다고 보고했다.
- Laban 외의 모델별 수치(시험한 모델 수와 이름, 능력/신뢰도 분해의 정확한 값)는 초록에 없어 옮기지 않았다.
- "Strategic Amnesia"(반복 죄수 딜레마에서 주입한 기록을 고친 실험)는 검색 요약에만 나왔고 출처 URL을 특정하지 못했다.

## 3. 게임에서 LLM 결정은 여러 턴 전략이 아니라 현재 상태에 대한 반응인가

### Takeaway
여러 게임 벤치마크가 같은 그림을 보인다. 짧고 쉬운 과제는 부분적으로 풀지만 긴 지평 과제(NetHack, MiniHack, 결정적 완전정보 게임)는 거의 0이고, 체계적 탐색 없이 "헤매며", 알고 있는 것을 행동으로 옮기지 못한다(앎-행함 차이). 선택지형 결정은 선택지 순서(ID 토큰)에 끌리는 체계적 편향이 있다. 직접 "반응적"이라고 정량화한 연구는 찾지 못했지만, 정황은 현재 상태 위주의 결정 쪽이다.

### Cited Findings
- Paglieri 외 12인, "BALROG: Benchmarking Agentic LLM and VLM Reasoning On Games", ICLR 2025: 쉬운 게임은 부분 성공, 어려운 과제는 크게 고전; 여러 모델이 그림 관찰을 주면 오히려 나빠진다. 「초록」 — [arXiv 2411.13543](https://arxiv.org/abs/2411.13543)
- BALROG 본문: 환경은 BabyAI, Crafter, TextWorld, Baba Is AI, MiniHack, NetHack(NLE). 언어 전용 평균 진척도 Claude 3.5 Sonnet 32.64%, GPT-4o 32.34%, Llama 3.1 70B 27.88%, Gemini 1.5 Pro 21.00%, Llama 3.1 8B 15.14%. 시각-언어 모드 Claude 3.5 Sonnet 35.48%, Gemini 1.5 Pro 25.76%, GPT-4o 22.56%. NetHack은 모든 모델이 평탄하고 최고 o1-preview가 평균 진척 1.5%(다른 곳엔 1.57%); o1-preview의 사고 사슬이 언어 전용 Claude 3.5 Sonnet보다 약 3배. MiniHack·NLE는 거의 0, Boxoban 퍼즐은 성공 궤적 없음. TextWorld Coin Collector에서 "목적 없이 헤매고" 체계적 탐색을 못 하며, NetHack·MiniHack CorridorBattle에서 자주 구석에 몰린다. 앎-행함 차이: 시작하자마자 던전을 나가 게임을 끝내는데, 따로 물으면 그것이 치명적이라고 맞게 답한다; 경고에도 썩은 음식을 먹고 과식으로 죽는다. 「요약 경유」 — [arXiv 2411.13543 HTML](https://arxiv.org/html/2411.13543)
- Wu, Tang, Mitchell, Li, "SmartPlay: A Benchmark for LLMs as Intelligent Agents" (2023, preprint; v5 2024-03): 게임 6종(초록이 이름을 든 것은 가위바위보, 하노이 탑, Minecraft), 평가 설정 최대 20개, 9개 능력(객체 의존성 추론, 앞서 계획하기, 공간 추론, 기록에서 배우기, 무작위성 이해 등)을 잰다. 「초록」 — [arXiv 2310.01557](https://arxiv.org/abs/2310.01557)
- Duan 외 8인, "GTBench: Uncovering the Strategic Reasoning Limitations of LLMs via Game-Theoretic Evaluations" (2024, preprint): 보드·카드 게임 10종. LLM은 완전정보·결정적 게임에서 실패하고 확률적 게임에서는 경쟁력이 있다; CodeLlama-34b-Instruct, Llama-2-70b-chat은 복잡한 게임에서 GPT-4보다 약하고 Llama-3-70b-Instruct가 차이를 좁힌다; 코드 사전학습이 전략 추론에 크게 도움; CoT와 ToT가 늘 도움이 되지는 않는다. 「초록」 — [arXiv 2402.12348](https://arxiv.org/abs/2402.12348)
- Akata, Schulz, Coda-Forno, Oh, Bethge, Schulz, "Playing repeated games with Large Language Models" (preprint, v2 2025-05): 유한 반복 2×2 게임. LLM은 이기적 게임(반복 죄수 딜레마 계열)은 잘 하지만 조정이 필요한 게임(Battle of the Sexes)에서는 최적이 아니다. GPT-4에 상대 정보와 "사회적 사고 사슬(SCoT)"을 주면 행동이 바뀌어 점수와 사람과의 조정이 좋아진다. 「초록」 — [arXiv 2305.16867](https://arxiv.org/abs/2305.16867)
- Zheng, Zhou, Meng, Zhou, Huang, "Large Language Models Are Not Robust Multiple Choice Selectors", ICLR 2024 Spotlight: LLM은 선택지 위치 변화에 민감하고 특정 선택지 ID(예: "A")를 고르는 경향이 있다. 주원인은 토큰 편향(내용을 보기 전부터 특정 ID 토큰에 확률을 더 줌). 20개 LLM, 3개 벤치마크 분석. 선택지 내용을 몇 개 표본에서 순열로 돌려 ID 사전확률을 추정해 나머지를 보정하는 PriDe 제안. 「초록」 — [arXiv 2309.03882](https://arxiv.org/abs/2309.03882)

### Inferences
- 우리 기동 명령에서 "선택지 순서를 바꾸면 답이 뒤집힌다"는 현상은 Zheng 외의 선택 편향과 같은 꼴이다. 선택 편향이 답을 좌우한다는 것은 모델이 선택지 내용 사이에 뚜렷한 선호를 갖고 있지 않다는 뜻으로 읽을 수 있다(추론). 즉 4B/9B/27B 모두 판에서 기동 명령을 "고를 근거"를 만들지 못했고, 그 빈자리를 위치 편향이 채운 것이다. 이 해석은 PriDe식 순열 평균으로 위치 편향을 걷어낸 뒤에도 일관된 선호가 남는지 재 보면 확인할 수 있다.
- BALROG의 앎-행함 차이("물으면 맞게 답하지만 행동은 다름")는 우리 쪽 "후퇴 후 3기 모이면 돌격" 같은 계획 문장을 쓰는 능력과 그것을 다음 턴에 실제 선택으로 이어가는 능력이 별개일 수 있음을 시사한다(추론).
- GTBench에서 결정적 완전정보 게임에 실패한다는 결과는 우리 전투(결정적, 판 정보 완전)가 LLM이 특히 약한 범주라는 것과 맞는다(추론).

### Gaps
- LLM 체스·바둑 연구(불법 수, 수 읽기 깊이, 여러 수에 걸친 계획 일관성)는 이번 호출 예산 안에서 확인하지 못했다.
- SmartPlay와 GTBench의 모델별 수치(예: GPT-4 대 사람 점수, MCTS 대비 승률)는 초록에 없어 옮기지 않았다.
- "LLM 결정의 몇 %가 현재 상태만으로 설명되는가"를 직접 잰 연구(우리 97.4% 일치와 비교할 수 있는 값)는 찾지 못했다.

## 4. 여러 단계 전략을 만들거나 계획을 유지시키는 구조, 그리고 비용

### Takeaway
계획이 유지되는 시스템은 대개 유지를 LLM 바깥에 맡긴다: 계획자와 실행자를 나누고(Plan-and-Act), 외부 검증기·비평가가 계획을 확인해 되묻고(LLM-Modulo), 계획을 캐시해 재사용하고(Agentic Plan Caching), 기록을 요약된 상태로 바꿔 준다(Chain of Summarization, 충분 통계). 반성(Reflexion)과 트리 탐색(ToT)은 성능을 크게 올리지만 여러 번의 시도·호출과 외부 신호(테스트, 점수)가 필요하다. 스스로 비평하는 고리는 계획 영역에서 오히려 성능을 떨어뜨린다.

### Cited Findings
- LLM-Modulo 구조: 생성-시험-비평(Generate-Test-Critique) 고리. LLM이 후보 계획을 내고 비평가 묶음이 평가. 하드 비평가 = 인과·시간·자원 제약을 확인하는 모델 기반 검증기(PDDL은 VAL, 시뮬레이터도 가능), 소프트 비평가 = 스타일·설명 가능성·선호(LLM이 맡을 수 있음). 비평은 "다시 해", 오류 하나, 오류 전부, 대안 제시 등 수준이 다르다. 메타(되묻기) 제어기가 비평을 모아 가공해 다음 프롬프트로 보낸다. 모든 하드 비평가가 통과시키면 종료; 사례 연구 상한은 Blocksworld 15회, 여행 10회. 건전성은 하드 비평가에서 오고, 완전성은 LLM이 관련 후보를 다 내는지에 달림. 사람은 영역당 한 번(모델 구축), 문제당 한 번(명세 다듬기)만 개입. 「요약 경유」 — [arXiv 2402.01817v3 HTML](https://arxiv.org/html/2402.01817v3)
- LLM-Modulo 결과: Blocksworld 82%(15회 안), Logistics 70%, Mystery BW 약 10%; 여행 계획은 기존 최고 GPT-3.5-Turbo 프롬프트 0.7% 대비 10회 되묻기로 약 6배. 「요약 경유」 — [arXiv 2402.01817v3 HTML](https://arxiv.org/html/2402.01817v3)
- Gundawar 외, "Robust Planning with LLM-Modulo Framework: Case Study in Travel Planning" (2024, 워크숍 논문): TravelPlanner에서 GPT-3.5-Turbo는 CoT 0%, ReAct 0.6%, Reflexion 0%였고 LLM-Modulo로 0%→5%; GPT-4-Turbo는 기준선 대비 4.6배. 「초록」 — [arXiv 2405.20625](https://arxiv.org/abs/2405.20625)
- Erdogan 외, "Plan-and-Act: Improving Planning of Agents for Long-Horizon Tasks" (ICML 2025): 구조화된 상위 계획을 만드는 Planner와 그것을 환경 행동으로 바꾸는 Executor를 분리; 정답 궤적에 실행 가능한 계획을 주석으로 붙이고 늘린 합성 계획 데이터로 계획자를 학습. WebArena-Lite 57.58%, WebVoyager 텍스트 전용 81.36%(당시 최고 기록이라고 주장). 「초록」 — [arXiv 2503.09572](https://arxiv.org/abs/2503.09572)
- Zhang, Wornow 외, "Agentic Plan Caching" (v1 2025-06 "Cost-Efficient Serving of LLM Agents via Test-Time Plan Caching", v2 NeurIPS 2025): 끝난 실행에서 계획 틀을 뽑아 두고 키워드로 새 요청과 맞춘 뒤 작은 모델이 틀을 과제에 맞게 고친다. v1은 평균 비용 46.62% 절감에 최적 성능의 96.67% 유지, v2는 다섯 작업에서 비용 50.31%·지연 27.28% 절감에 정확도 96.61% 유지(판마다 수치가 다름). 「검색 요약」 — [arXiv 2506.14852](https://arxiv.org/abs/2506.14852), [NeurIPS 2025 poster](https://nips.cc/virtual/2025/poster/116166)
- Ma 외, "Large Language Models Play StarCraft II: Benchmarks and A Chain of Summarization Approach" (2023, preprint): 텍스트 StarCraft II 환경. 원 관찰을 처리하는 한 프레임 요약과, 여러 프레임을 분석해 명령 추천과 전략 결정을 내는 여러 프레임 요약. LLM 에이전트가 내장 AI Harder(Lv5)를 이겼고, 전문가가 8년 경력 평균 수준 플레이어에 가깝다고 평가. 「초록」 — [arXiv 2312.11865](https://arxiv.org/abs/2312.11865)
- Shinn 외, "Reflexion: Language Agents with Verbal Reinforcement Learning" (preprint, v4 2023-10): 가중치 갱신 없이 과제 되먹임에 대한 말로 된 반성을 에피소드 메모리에 쌓아 다음 시도에 쓴다. HumanEval pass@1 91%(GPT-4 80%). 되먹임은 스칼라·자유 서술, 외부·내부 모의 모두 가능. 「초록」 — [arXiv 2303.11366](https://arxiv.org/abs/2303.11366)
- Yao 외, "Tree of Thoughts: Deliberate Problem Solving with Large Language Models", NeurIPS 2023: Game of 24에서 GPT-4 CoT 4%, ToT 74%. 「초록」 — [arXiv 2305.10601](https://arxiv.org/abs/2305.10601)
- 반성·탐색이 늘 통하지는 않는다: TravelPlanner에서 Reflexion 0%(GPT-3.5-Turbo) — [arXiv 2405.20625](https://arxiv.org/abs/2405.20625); GTBench에서 CoT·ToT가 늘 도움이 되지는 않음 — [arXiv 2402.12348](https://arxiv.org/abs/2402.12348); 자기 비평은 성능 붕괴, 외부 검증기는 큰 향상 — [arXiv 2402.08115](https://arxiv.org/abs/2402.08115). 모두 「초록」.
- 추론 모델로 계획 능력을 사는 비용: o1-preview 100문항당 $42.12, 문항당 40.43초 대 Fast Downward 0.265초·100% — [arXiv 2409.13373 HTML](https://arxiv.org/html/2409.13373) 「요약 경유」.

### Inferences
- 문헌에서 "여러 턴 계획이 유지되는" 시스템은 계획 유지를 모델 기억력에 맡기지 않는다. 유지는 (1) 계획을 상태로 저장하고 실행자가 단계를 소비하는 구조, (2) 계획을 바꿀 조건을 검증기·규칙이 판정하는 구조로 만든다(추론, Plan-and-Act·LLM-Modulo의 설계에서). 우리 지휘관에 옮기면: 이전 계획을 "다시 쓰게" 하는 대신, 계획을 룰 쪽 상태로 들고 있고 정해 둔 깨짐 조건(예: 아군 손실, 목표 소멸)이 참일 때만 LLM에게 새 계획을 묻는 꼴이 된다.
- 기록 형식에 대해서는 Krishnamurthy 외와 Chain of Summarization이 같은 방향을 가리킨다: 날 로그 대신 결정에 필요한 요약(충분 통계, 진행 상태)을 주어야 기록이 결정에 들어간다(추론).
- 비용 면에서 ToT·Reflexion·LLM-Modulo는 모두 한 결정당 LLM 호출을 여러 번 쓰거나 여러 판(시도)과 외부 점수가 필요하다. 로컬 4B~27B 모델로 턴마다 이를 돌리면 지연이 문제가 된다(추론). 계획 캐싱은 반대로 호출을 줄이는 쪽이지만 재사용할 만한 반복 상황이 있어야 한다.

### Gaps
- ToT의 비용 표(사례당 토큰 수·달러)는 PDF를 글자로 풀지 못해 확인하지 못했다. 그래서 "ToT가 CoT보다 몇 배 비싸다"는 수치는 적지 않았다.
- Reflexion의 AlfWorld·HotPotQA 수치는 초록 페이지에 없어 옮기지 않았다.
- Plan-and-Act의 재계획(dynamic replanning) 구성과 계획자 단독 대 재계획 포함 비교는 초록에 없어 확인하지 못했다.
- 옵션(option)·계층 강화학습 틀에 LLM을 얹은 게임 연구(예: Voyager, DEPS 등)와 "명시적 약속 규칙(commitment rule)"을 정량 평가한 LLM 에이전트 연구는 이번 예산 안에서 찾지 못했다.
