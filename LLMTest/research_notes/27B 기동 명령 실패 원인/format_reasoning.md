# 출력 형식 제한·thinking 끄기·greedy 디코딩·모델 크기·양자화가 LLM 판단의 품질과 일관성에 미치는 영향

조사일 2026-12-12. 표기 규칙: [프리프린트]는 동료 심사를 거치지 않은 arXiv 글, [블로그]는 공학 블로그·실무 글, [검색 요약만]은 본문을 열지 못하고 검색 결과 요약으로만 본 것이다. 숫자는 원문 그대로 옮겼다.

## 질문 1. JSON 스키마·문법 제약 디코딩은 판단 품질을 해치는가 — Tam et al. 2024와 반박·후속 연구

### Takeaway
Tam et al.(2024)은 JSON 강제가 추론 과제 점수를 크게 깎는다고 보고했지만, 반박(.txt)과 2026년 후속 연구는 그 하락의 대부분이 "제약 디코딩 자체"가 아니라 "프롬프트가 달라진 것과 답을 추론보다 먼저 쓰게 한 것" 때문이라고 본다. 같은 프롬프트에서는 제약 디코딩이 같거나 낫다는 결과가 Qwen3.5(2B~27B, thinking 끔, temperature 0)에서도 나왔다. 다만 작은 모델에서 "답만 담는" 엄격한 스키마는 유효성은 100%로 올리고 정답률은 떨어뜨린다.

### Cited Findings
- **Tam et al., "Let Me Speak Freely?"** [프리프린트, arXiv 2408.02442v3]. 모델: GPT-3.5-Turbo, Claude-3-Haiku, Gemini-1.5-Flash, LLaMA-3-8B-Instruct, Gemma-2-9B-IT, 추가로 GPT-4o-mini. 제한 단계: JSON-mode(제약 디코딩), FRI(형식 지시문), NL-to-Format(자유롭게 답한 뒤 형식 변환). 점수는 프롬프트 9가지 변형의 평균과 표준편차다 — [arXiv 2408.02442](https://arxiv.org/html/2408.02442v3)
- 같은 논문, GSM8K에 스키마를 넣었을 때: Claude-3-Haiku 86.51(텍스트) → 23.44(JSON, SD 22.9), GPT-3.5-Turbo 75.99 → 49.25(JSON)·45.06(XML), LLaMA-3-8B 75.13 → 48.90(JSON)·46.08(YAML). 스키마를 빼면 Claude-3-Haiku JSON 86.99(SD 0.2)로 회복 — [arXiv 2408.02442](https://arxiv.org/html/2408.02442v3)
- 같은 논문, Last Letter 0-shot: GPT-3.5-Turbo 56.7(텍스트) → 25.2(JSON, SD 29.1)·22.3(XML), LLaMA-3-8B 70.1 → 28.0(JSON) — [arXiv 2408.02442](https://arxiv.org/html/2408.02442v3)
- 같은 논문, GPT-4o-mini: GSM8K NL 94.57, FRI 87.17, JSON-mode 86.95, JSON-schema 91.71. Last Letter NL 83.11, FRI 84.73, JSON-mode 76.00, JSON-schema 86.07. 추론 3과제 중 2개에서 NL이 JSON-schema보다 높았다 — [arXiv 2408.02442](https://arxiv.org/html/2408.02442v3)
- 같은 논문, 분류 과제에서는 JSON이 오히려 올렸다: DDXPlus Gemini-1.5-Flash 41.6 → 60.3, Claude-3-Haiku 33.8 → 52.0, GPT-3.5-Turbo 44.1 → 55.5. Sports GPT-3.5-Turbo 67.2(SD 26.8) → 80.0(SD 3.3). 반대로 Task280은 Claude-3-Haiku 61.1 → 49.5, LLaMA-3-8B 65.28 → 39.46으로 떨어졌다. 저자들은 JSON-mode가 답 공간을 좁혀 선택 오류를 줄인다고 해석하고, 효과가 과제에 따라 다르다고 결론 — [arXiv 2408.02442](https://arxiv.org/html/2408.02442v3)
- 같은 논문, 프롬프트 민감도: 스키마 제약 출력이 프롬프트 문구에 훨씬 민감했다(Claude-3-Haiku JSON SD 22.9, GPT-3.5-Turbo JSON SD 12.0 대 텍스트 SD 0.8). 파싱 실패는 주원인이 아니었다(LLaMA Last Letter JSON 파싱 오류 0.148%인데 격차 38.15점) — [arXiv 2408.02442](https://arxiv.org/html/2408.02442v3)
- **.txt(dottxt) 반박, Will Kurt, "Say What You Mean"** [블로그, 페이지에 날짜 표시 없음]. 지적한 결함: (1) 정답 추출을 claude-3-haiku "AI 파서"로 함, (2) 구조화/비구조화 조건의 프롬프트가 서로 달랐음, (3) JSON-mode 프롬프트에 JSON·스키마 설명이 없었음, (4) JSON-mode(파인튜닝 방식, 보장 없음)와 구조화 생성(문법 제약)을 같은 것으로 취급 — [dottxt blog](https://blog.dottxt.ai/say-what-you-mean.html)
- 같은 글, LLaMA-3-8B-Instruct 재실험(비구조화 → 구조화): GSM8K 0.77 → 0.78, Last Letter 0.73 → 0.77, Shuffled Objects 0.41 → 0.44. Last Letter 파서 비교: 엄격 정규식 0.35, AI 파서 0.57, 유연 정규식 0.61. 같은 JSON 프롬프트에서 JSON 비구조화 0.73, JSON 구조화 0.77. 권고: 모델의 instruct 형식 사용, 목표 구조와 같은 예시 제시, 프롬프트에 정확한 스키마 포함, 스키마에서 reasoning을 answer 앞에 둠(순서 단독 효과는 따로 시험하지 않음) — [dottxt blog](https://blog.dottxt.ai/say-what-you-mean.html)
- **Nguyen et al., "Constrained Decoding: Harmful or Beneficial? Revisiting Its Impact on LLM Performance"** [프리프린트, arXiv 2610.35328v1, 2026-10-26]. 모델 11개: Qwen3-1.7B/4B/8B, **Qwen3.5-2B/4B/9B/27B**, Llama3-8B, Gemma2-9B, SmolLM3-3B(+추출기 Qwen3-32B). 기본 설정은 temperature 0(greedy), **thinking 끔**, 추론 최대 600토큰, seed 1. 제약 디코딩은 Litelines(outlines-core 기반) — [arXiv 2610.35328](https://arxiv.org/html/2610.35328v1)
- 같은 논문의 결론: 같은 프롬프트·같은 출력 형식에서 비교하면 제약 디코딩은 비제약과 같거나 낫다. 기존에 보고된 하락은 "prompt-level constraint rather than constrained decoding itself"에서 온다. 답 유효성 제약(VC, 틀린 형식의 답을 마스킹)이 가장 일관되게 이득("up to 17.4%"), 형식 제약(FC)만은 이득이 작다. 예외는 추론 경로를 강제하는 제약(RC)으로, "Let's think step by step" 강제 시작이 Qwen3.5-4B의 AIME 2026을 6.6% 떨어뜨렸다 — [arXiv 2610.35328](https://arxiv.org/html/2610.35328v1)
- 같은 논문, Qwen3.5 숫자(LastLetter, Table 7·9): Qwen3.5-9B JSON 비제약 23.1 ± 16.4 → JSON+FC 86.7 ± 0.5 → JSON+FC+VC 88.9 ± 0.3. 자유 추론 후 형식을 씌우는 InWriting은 87.6 ± 0.9(비제약) → 92.8 ± 0.9(+FC+VC). Qwen3.5-27B는 JSON 비제약 90.4 ± 2.2 → JSON+FC+VC 93.3 ± 0.5, InWriting+FC+VC 95.7 ± 0.3 — [arXiv 2610.35328](https://arxiv.org/html/2610.35328v1)
- 같은 논문, LastLetter-Extended(Table 8): Qwen3.5-9B JSON 비제약 41.3 ± 29.0, JSON+FC+VC 62.7 ± 5.8, InWriting+FC+VC 70.5 ± 1.4. Qwen3.5-27B JSON 비제약 69.3 ± 15.1, JSON+FC+VC 81.1 ± 1.4, InWriting+FC+VC 83.9 ± 1.4. GSM8K(Table 6) Qwen3.5-9B JSON 비제약 91.2 ± 1.5, JSON+FC+VC 91.9 ± 0.4, InWriting+FC+VC 93.9 ± 0.3 — [arXiv 2610.35328](https://arxiv.org/html/2610.35328v1)
- 같은 논문, Table 5(LastLetter, shot 수별)에서 Qwen3.5-9B의 "JSON +FC+VC"가 77 ± 27(0-shot), 81.3 ± 27.3(1-shot), 82.1 ± 26.2(4-shot)로 표준편차가 매우 크다. 같은 표 NL(자유 형식) 85.9 ± 1.2, NL-to-Format+FC+VC 89.9 ± 0.5. (Table 7의 88.9 ± 0.3과 설정이 다른 것으로 보이나, 차이의 이유는 본문에서 확인하지 못함) — [arXiv 2610.35328](https://arxiv.org/html/2610.35328v1)
- **Ray, "The Constraint Tax"** [프리프린트, arXiv 2605.26128, 2026-05-20]. 3B 이하 소형 모델(Qwen2.5-0.5B/1.5B, SmolLM2-1.7B, 경계 확인 Qwen2.5-3B). 프롬프트로만 JSON 요청: 유효 61.5%, 정답 19.7%. 답만 담는 엄격 스키마 디코딩: 유효 100.0%, 정답 11.0%, "유효하지만 틀린" 비율 88.9%. Qwen2.5-3B 정답 39.0% → 23.7%. 달력 도구호출 과제(Qwen2.5-1.5B) 실행 가능 91.5% → 48.0%. 저자 문장: "Parser retries help invalid JSON; they do not fix wrong valid answers." — [arXiv 2605.26128](https://arxiv.org/html/2605.26128)
- **Banerjee et al., "CRANE: Reasoning with constrained LLM generation"** (ICML 2025). 최종 답만 허용하는 매우 좁은 문법으로 출력을 제한하면 추론 능력이 줄어든다는 이론 결과, 문법에 추론용 규칙을 더하면 추론을 보존할 수 있다는 제안. GSM-symbolic·FOLIO에서 기존 방법 대비 "up to 10% points" 향상 — [arXiv 2502.09061](https://arxiv.org/abs/2502.09061)
- [검색 요약만] "Draft-Conditioned Constrained Decoding"(arXiv 2603.03305)은 추론 위주 과제에서 제약 디코딩이 의미적 정답률을 자주 낮춘다고 보고하고 초안 후 제약 방식을 제안 — [arXiv 2603.03305](https://arxiv.org/pdf/2603.03305)
- [검색 요약만] "Thinking Before Constraining"(arXiv 2601.07525)은 제약을 너무 일찍 걸면 추론이 끊긴다고 보고 트리거 토큰으로 제약을 늦추는 방식을 제안 — [arXiv 2601.07525](https://arxiv.org/pdf/2601.07525)
- [검색 요약만] arXiv 2609.23742는 제약 디코딩이 소형 모델의 구조 실패는 없애지만 모델 크기에 따라 달라지는 "의미 격차"가 남는다고 보고. arXiv 2604.14862는 스키마 키 이름 자체가 지시문처럼 작동한다고 보고 — [arXiv 2609.23742](https://arxiv.org/pdf/2609.23742); [arXiv 2604.14862](https://arxiv.org/pdf/2604.14862)

### Inferences
- 문헌의 큰 그림은 "문법 제약 디코딩 자체가 판단을 망친다"가 아니라 "무엇을 먼저 쓰게 하느냐, 프롬프트가 같으냐"가 결과를 좌우한다는 것이다. 우리 설정(응답이 JSON으로 시작, aim 한 문장 → plan 열거형)은 Nguyen et al.의 "JSON + FC + VC"와 가장 가깝고, 그 조건에서 Qwen3.5-9B·27B 모두 높은 점수를 냈다. 따라서 문법 제약 자체를 원인으로 지목할 근거는 약하다.
- 다만 Nguyen et al.의 과제(LastLetter, GSM8K)는 정답이 하나로 정해진 계산 과제다. 우리 과제(여러 기동 중 하나 고르기)는 Tam et al.의 "분류" 쪽에 가깝고, 거기서는 JSON이 오히려 도움이 된 경우가 많았다. 즉 형식 제약은 우리 문제의 주원인 후보 순위가 낮다.
- Qwen3.5-9B의 JSON 조건 표준편차(±16~±29)는 같은 모델이 JSON 프롬프트 문구에 따라 크게 흔들릴 수 있음을 보여 준다. 이것은 우리 9B가 선택지 순서라는 작은 변화에도 답이 바뀌는 현상과 같은 계열의 "프롬프트 민감성"으로 볼 수 있다.

### Gaps
- Tam et al.의 학회 게재 여부(EMNLP 2024 Industry Track이라는 기억이 있으나)를 이번에 확인하지 못했다. dottxt 글의 게시 날짜도 페이지에 없었다.
- Nguyen et al.의 Table 5와 Table 7 사이 수치 차이의 설정 차이, AIME 2026의 Qwen3.5 행은 읽은 범위에서 확인하지 못했다.
- 2603.03305, 2601.07525, 2609.23742, 2604.14862는 검색 요약만 보았고 숫자를 확인하지 못했다.
- 열거형(enum) 선택 과제, 즉 정답이 하나가 아닌 "판단" 과제에서 제약 디코딩을 직접 시험한 연구는 찾지 못했다.

## 질문 2. JSON 안에서 추론 필드를 답 앞에 두면 도움이 되는가 (필드 순서, 짧은 CoT 필드)

### Takeaway
답 필드를 추론보다 먼저 쓰게 하면 정답률이 크게 떨어진다는 증거는 일관되고 강하다(특히 작은 모델). 추론 필드를 앞에 두면 자유 형식과 같거나 높아진다는 결과가 많지만, 그 증거는 대부분 수학·논리처럼 단계 계산이 필요한 과제에서 나왔다. "JSON 안의 추론"은 "자유롭게 추론한 뒤 형식을 씌우는 것"보다 대체로 낮고, Qwen 계열에서는 추론이 길어질수록 위치 편향이 커진다는 보고도 있어, 짧은 추론 필드가 판단 과제에서 반드시 도움이 된다고 볼 근거는 약하다.

### Cited Findings
- Tam et al.: GPT-3.5-Turbo JSON-mode 응답의 100%가 "answer" 키를 "reason" 키보다 먼저 썼고, 저자들은 이것을 Last Letter 하락의 주원인으로 지목했다 — [arXiv 2408.02442](https://arxiv.org/html/2408.02442v3)
- **Kumar et al., "Structure Tax: How Structured Output affects LLMs Performance"** [프리프린트, arXiv 2610.12056v1, 2026-10-08, PayPal]. 모델: GPT-4o, Gemini-Flash-2.0, Claude-Sonnet-4.5, Llama-3.1-8B, Gemma3-4B. 과제: GSM8K, MMLU, LogicBench, Spider. JSON·XML 각각 답 먼저(A,R)/추론 먼저(R,A), 자유 형식 기준. 프롬프트로만 구조 지정(제약 디코딩 아님), temperature 0, 5회 평균 — [arXiv 2610.12056](https://arxiv.org/html/2610.12056v1)
- 같은 논문, 답 먼저의 하락: GSM8K Llama-3.1-8B 79.98(자유) → 10.98(XML A,R), GPT-4o 88.78 → 55.34(JSON A,R). LogicBench Claude-Sonnet-4.5 87.60 → 56.60(JSON A,R) — [arXiv 2610.12056](https://arxiv.org/html/2610.12056v1)
- 같은 논문, 추론 먼저의 이득: GSM8K GPT-4o 95.60(JSON·XML R,A, 자유 88.78). MMLU Gemini-Flash-2.0 56.24(자유) → 84.26(JSON R,A). 20개 모델-과제 쌍 중 13개에서 XML 또는 JSON(R,A)이 최고 — [arXiv 2610.12056](https://arxiv.org/html/2610.12056v1)
- 같은 논문, 크기 효과: 답 먼저의 벌점은 작은 모델(Llama-3.1-8B, Gemma3-4B)에서 가장 컸고 실행 간 분산도 컸다. 최상위 모델은 순서에 민감하지만 "do not catastrophically fail" — [arXiv 2610.12056](https://arxiv.org/html/2610.12056v1)
- 같은 논문, 추론 길이: 길이와 정답률의 상관은 약하다(r = +0.04). GSM8K에서 순서와 무관하게 추론이 108~127단어였는데도 정답률은 0.92(R,A) 대 0.55(JSON A,R). 즉 "얼마나 길게"보다 "답보다 먼저인가"가 중요했다. 주의: Gemma3-4B 자유 형식은 파서 버그로 빈 추출이 있었다(MMLU 29.8%, LogicBench 45.2%) — [arXiv 2610.12056](https://arxiv.org/html/2610.12056v1)
- [검색 요약만] 같은 논문 초록: 추론 먼저 순서 안에서는 XML이 JSON보다 높고, 차이는 최대 12.2pp(LogicBench, Claude-Sonnet-4.5) — [arXiv 2610.12056](https://arxiv.org/pdf/2610.12056)
- Constraint Tax(Ray 2026)의 확장 실험(소형 공개 모델 4개): 이유+답 스키마 36.5%, 답만 스키마 26.8%, 프롬프트만 JSON 31.5%(유효성 97.8%). "먼저 추론하고 나중에 포장"(delayed constraint)이 40.7%로 가장 높고 유효성 100%. 저자는 표본이 작아 유의성 주장이 아니라 설계 근거라고 밝힘. 추론 필드 길이 제한 실험은 없음 — [arXiv 2605.26128](https://arxiv.org/html/2605.26128)
- Nguyen et al.: JSON 안의 "reason" 필드 추론은 자유 추론보다 낮을 수 있으며, 대안으로 자유 추론 뒤 제약 형식(InWriting, 추가 토큰 15개 미만)이나 NL-to-Format(두 번째 호출, 토큰 약 2배)을 제시. Qwen3.5-9B LastLetter에서 InWriting+FC+VC 92.8 대 JSON+FC+VC 88.9 — [arXiv 2610.35328](https://arxiv.org/html/2610.35328v1)
- **Sprague et al., "To CoT or not to CoT?"** (ICLR 2025): CoT의 이득은 주로 수학·논리 과제에서 나오고 다른 과제에서는 훨씬 작다. MMLU에서는 문제나 응답에 등호가 없으면 CoT 없이 답해도 정답률이 "almost identical"이다. 이득의 많은 부분은 기호 실행(계산) 개선에서 온다 — [arXiv 2409.12183](https://arxiv.org/abs/2409.12183)
- **Wang, "More Thinking, More Bias"** [프리프린트, arXiv 2605.06672]: 직접 답하기에 CoT를 더했을 때 Llama-Instruct는 위치 편향이 줄었지만(MMLU PBS 0.40 → 0.24), **Qwen-Instruct는 추론 길이를 늘리면 위치 편향이 커졌다** — [arXiv 2605.06672](https://arxiv.org/html/2605.06672v1)
- Wang et al., "Large Language Models are not Fair Evaluators": 평가 모델에게 점수 전에 근거를 여러 개 쓰게 하는 Multiple Evidence Calibration이 편향을 줄인다고 보고(초록에 수치 없음) — [arXiv 2305.17926](https://arxiv.org/abs/2305.17926)
- [블로그, 검색 요약만] 실무 사례: 추론 먼저 451/500(90.2%) 대 답 먼저 412/500(82.4%). 단일 개인 평가로 방법이 공개되지 않음 — [DEV Community](https://dev.to/ji_ai/structured-outputs-field-order-answer-first-cost-me-39-of-500-2e7h)

### Inferences
- 우리 스키마의 "aim"(짧은 문장) → "plan" 순서는 이미 "추론 먼저(R,A)" 쪽이다. 그러니 답 먼저 함정에는 빠지지 않았다.
- "판을 먼저 읽는" 300자 필드가 9B를 30% → 21%로 낮춘 것은 문헌과 모순되지 않는다. (1) 추론 먼저의 이득은 주로 단계 계산이 있는 과제에서 확인됐고(Sprague; Structure Tax의 GSM8K·LogicBench), 300자 판 요약은 계산이라기보다 서술이다. (2) JSON 안의 추론은 자유 추론보다 낮다는 보고가 있다(Nguyen). (3) Qwen 계열은 추론 텍스트가 길어질수록 위치 편향이 커질 수 있다(More Thinking, More Bias) — 우리가 재는 것이 바로 순서 뒤집기 일치율이므로 이 세 번째가 특히 관련 있다. 다만 우리 과제에서 어느 것이 실제 원인인지는 이 문헌만으로 가릴 수 없다.
- 문헌이 공통으로 권하는 대안은 "자유롭게 생각하게 한 뒤 마지막에만 문법으로 묶기"(InWriting, delayed constraint, NL-to-Format)다. 이것은 thinking 모드를 켜고 최종 답에만 문법을 거는 것과 구조가 같다.

### Gaps
- 추론 필드의 글자 수 제한(예: 300자)이 결과에 미치는 영향을 직접 잰 연구는 찾지 못했다(Constraint Tax, Structure Tax 모두 다루지 않음).
- 정답이 하나가 아닌 전략·판단 선택 과제에서 필드 순서를 시험한 연구는 찾지 못했다. 위 근거는 모두 정답이 정해진 벤치마크다.
- Structure Tax의 XML 대 JSON 12.2pp는 초록 요약만 보았다.

## 질문 3. 추론 모델·thinking 모드는 선택지 순서(위치 편향)에 더 강한가 — 찬반 증거와 Qwen3/Qwen3.5의 thinking 격차

### Takeaway
선택지 순서만 바꿔도 LLM의 답이 크게 바뀌는 것은 잘 알려진 현상이다. 추론 모델은 판단 정확도가 높고 위치 편향이 대체로 낮게 나타나지만, 편향이 사라지지는 않는다. 오히려 추론이 길어질수록 위치 편향이 커지고, 거대 모델(DeepSeek-R1 671B)에서 편향이 낮아 보이는 것은 정확도가 편향을 가리기 때문이라는 2026년 보고가 있다. Qwen3 기술 보고서의 thinking 대 non-thinking 격차는 논리 퍼즐에서 매우 크다(ZebraLogic 8B 84.8 대 26.7).

### Cited Findings
- [검색 요약만] Pezeshkpour & Hruschka(arXiv 2308.11483): 선택지 순서만 바꿔도 성능 차이가 약 13%~75%. 상위 2~3개 선택지만 남겨도 성능이 유지되어 위치 선호가 원인임을 시사 — [arXiv 2308.11483](https://huggingface.co/papers/2308.11483)
- [검색 요약만] Zheng et al., "Large Language Models Are Not Robust Multiple Choice Selectors"(arXiv 2309.03882): 특정 선택지 기호(예: "A")를 고르는 선택 편향 — [arXiv 2309.03882](https://arxiv.org/pdf/2309.03882)
- [검색 요약만] arXiv 2506.04734: GPQA Diamond의 선택지를 섞고 정답 위치를 옮기면 성능이 대부분 5pp 넘게 흔들렸고, 섞은 조건이 고정 순서보다 대체로 낮았다 — [arXiv 2506.04734](https://arxiv.org/pdf/2506.04734)
- Wang et al., "Large Language Models are not Fair Evaluators"(arXiv 2305.17926): ChatGPT를 평가자로 쓰면 응답 순서만 바꿔 Vicuna-13B가 ChatGPT를 80개 중 66개에서 이기게 만들 수 있었다. 완화책: 여러 순서의 결과를 모으는 Balanced Position Calibration, 점수 전 근거 생성(Multiple Evidence Calibration) — [arXiv 2305.17926](https://arxiv.org/abs/2305.17926)
- **Wang, "More Thinking, More Bias: Length-Driven Position Bias in Reasoning Models"** [프리프린트, arXiv 2605.06672v1, 2026-04-21]. 4지선다(MMLU, ARC-Challenge, GPQA), 선택지 4가지 순환 배치. 추론 모드 13개 설정 중 12개에서 정확도를 통제한 뒤에도 추론 길이와 위치 편향 점수(PBS)가 양의 부분상관(0.11~0.41, 모두 p < 0.05) — [arXiv 2605.06672](https://arxiv.org/html/2605.06672v1)
- 같은 논문, 길이 사분위별 PBS: R1-Qwen-7B(MMLU) 0.107 → 0.151 → 0.213 → 0.385, R1-Llama-8B 0.091 → 0.187 → 0.235 → 0.358. 추론을 중간에 자르는 실험(R1-Qwen-7B)에서 A쪽으로 답이 바뀌는 비율이 자르는 지점이 늦을수록 16% → 32% — [arXiv 2605.06672](https://arxiv.org/html/2605.06672v1)
- 같은 논문, 크기: DeepSeek-R1(671B, MMLU만)의 전체 PBS는 0.019(정확도 89.8%)로 낮지만, 가장 긴 사분위에서는 0.071. 저자들은 정확도가 편향의 "표출"을 억누를 뿐 없애지 않는다고 해석. 직접 답하기의 편향은 기반 모델마다 다른 별개 효과: Llama-Instruct 0.40/0.26/0.61, Qwen-Instruct 0.18/0.05/0.33(MMLU/ARC/GPQA). Qwen3 thinking 켬/끔 비교는 하지 않음. 권고: 추론 모델을 판정자로 쓸 때 순서 순열 평균 — [arXiv 2605.06672](https://arxiv.org/html/2605.06672v1)
- **Wang et al., "Assessing Judging Bias in Large Reasoning Models"** [프리프린트, arXiv 2504.09946]: 추론 모델(LRM)도 "notable position bias"가 있고 **뒤쪽 위치의 선택지를 선호**했다. 사실 관련 데이터에서는 일반 LLM보다 강했다. 새로 "superficial reflection bias"(추론처럼 보이는 문구에 판단이 끌림)를 보고. 완화: 전용 시스템 프롬프트로 최대 19%(선호)·14%(사실), in-context learning 최대 27%(선호, 사실 과제에서는 들쭉날쭉), self-reflection 최대 10%·16% — [arXiv 2504.09946](https://arxiv.org/abs/2504.09946)
- [검색 요약만] 같은 연구에서 DeepSeek-R1의 Emerton-DPO 정확도가 bandwagon 편향 주입 시 73% → 37% — [alphaxiv 2504.09946](https://www.alphaxiv.org/abs/2504.09946)
- **Huang et al., "Reasoning Model Is Superior LLM-Judge, Yet Suffers from Biases"** (ACL 2026 Workshop EvalEval): LRM이 판정 정확도(특히 추론 과제), 평가 지시 따르기, 적대 공격 강건성에서 앞서지만 "still exhibit strong evaluation biases". 판정 전에 평가 계획을 쓰게 하는 PlanJudge가 편향을 "significantly" 줄인다고 보고(초록에 수치 없음) — [arXiv 2601.03630](https://arxiv.org/abs/2601.03630)
- [검색 요약만] arXiv 2606.19544(MT-Bench 감사): 추론·최상위 모델은 위치 편향 비율이 체계적으로 낮지만 없애지는 못한다 — [arXiv 2606.19544](https://arxiv.org/pdf/2606.19544)
- **Qwen3 Technical Report**(Qwen Team, arXiv 2505.09388), thinking / non-thinking 점수: ZebraLogic 4B 81.0/35.2, 8B 84.8/26.7, 14B 88.5/33.0, 32B 88.8/29.2. AutoLogi 4B 87.9/76.3, 8B 89.1/76.5, 32B 87.3/78.5. AIME'25 8B 67.3/20.9, 32B 72.9/20.2. GPQA-Diamond 8B 62.0/39.3, 32B 68.4/54.6. MMLU-Redux 8B 87.5/79.5. IFEval(strict) 8B 85.0/83.0로 거의 같음 — [arXiv 2505.09388](https://arxiv.org/html/2505.09388)
- 같은 보고서: thinking·non-thinking을 한 모델에 합치는(Thinking Mode Fusion) 단계에서 thinking 성능이 조금 줄었다(32B AIME'24 83.8 → 81.9 → 81.4). 권장 샘플링: thinking temperature 0.6/top-p 0.95/top-k 20, non-thinking temperature 0.7/top-p 0.8/top-k 20/presence penalty 1.5 — [arXiv 2505.09388](https://arxiv.org/html/2505.09388)
- **Qwen3.5-9B 모델 카드**(Hugging Face): 기본이 thinking 모드이며 `"chat_template_kwargs": {"enable_thinking": False}`로 끈다. Qwen3의 `/think`·`/nothink` 소프트 스위치는 공식 지원하지 않는다. 구조는 "8 × (3 × (Gated DeltaNet → FFN) → 1 × (Gated Attention → FFN))". non-thinking(instruct) 일반 권장값 temperature 0.7, top_p 0.8, top_k 20, presence_penalty 1.5. 카드에는 thinking 대 non-thinking 비교 점수가 없다(벤치마크는 thinking 기본값만) — [Hugging Face Qwen3.5-9B](https://huggingface.co/Qwen/Qwen3.5-9B)
- [검색 요약만] Game2Real-Bench: Qwen3.5-2B thinking 끔 13.07 → 켬 19.30(+6.23) — [arXiv 2610.18834](https://arxiv.org/pdf/2610.18834)

### Inferences
- 우리 결과(순서 뒤집기 일치율 30~42%)는 "선택지 순서 민감성"이라는 잘 알려진 현상의 강한 사례다. 선택지가 7~9개로 4지선다보다 많으므로 위치 편향이 드러날 자리가 더 많다.
- thinking을 켜면 판단의 질은 올라갈 가능성이 크지만(Qwen3 ZebraLogic 격차가 특히 큼), 순서 강건성이 저절로 해결된다고 기대할 근거는 약하다. 추론이 길수록 편향이 커지고, 추론 모델은 뒤쪽 선택지를 선호한다는 보고가 있다. 따라서 thinking을 켠다면 "판단 질"과 "순서 일치율"을 따로 재야 한다.
- 문헌의 표준 완화책은 순서를 여러 가지로 바꿔 물어 결과를 모으는 것(순열 평균, Balanced Position Calibration)이다. 우리의 정·역순 두 번 묻기는 이미 그 측정의 절반을 하고 있는 셈이다.
- 27B에서도 나아지지 않은 것은 More Thinking, More Bias의 "크기는 편향을 없애지 않고 정확도가 가릴 뿐"이라는 해석과 맞는다. 정답이 뚜렷하지 않은(판정이 비슷한) 선택지 사이에서는 큰 모델도 위치에 기댈 수 있다.

### Gaps
- Qwen3 또는 Qwen3.5에서 thinking 켬/끔에 따른 선택지 순서 강건성을 직접 비교한 연구는 찾지 못했다.
- Qwen3.5의 공식 thinking/non-thinking 비교표는 모델 카드에 없었다. Qwen3.5 기술 보고서는 이번 조사에서 찾지 못했다.
- Pezeshkpour & Hruschka, Zheng et al., 2506.04734, 2606.19544는 검색 요약만 보았다.
- 선택지 7~9개짜리 열거형 판단에서 위치 편향 크기를 잰 연구는 찾지 못했다.

## 질문 4. greedy 디코딩은 불안정을 숨기는가 — self-consistency, 샘플링 대 greedy

### Takeaway
greedy(temperature 0)는 평균 점수로는 샘플링보다 대체로 높지만, 답 하나만 보면 모델이 선택지 사이에서 얼마나 망설이는지가 보이지 않는다. 여러 번 샘플링해 다수결하는 self-consistency는 greedy CoT보다 크게 좋았다. 또 "결정적" 설정에서도 실행마다 정확도가 최대 15% 흔들린다는 보고가 있다. Qwen3 모델 카드는 greedy 디코딩을 쓰지 말라고 명시한다.

### Cited Findings
- **Wang et al., "Self-Consistency Improves Chain of Thought Reasoning in Language Models"** (ICLR 2023): 여러 추론 경로를 샘플링해 다수결하면 greedy CoT보다 GSM8K +17.9%, SVAMP +11.0%, AQuA +12.2%, StrategyQA +6.4%, ARC-challenge +3.9% — [arXiv 2203.11171](https://arxiv.org/abs/2203.11171)
- **Song et al., "The Good, The Bad, and The Greedy: Evaluation of LLMs Should Not Ignore Non-Determinism"** (NAACL 2025): 대부분의 평가는 예제당 출력 하나만 본다. greedy가 대부분 벤치마크에서 샘플링(T=1.0, top-p 1.0)보다 높았고 예외는 AlpacaEval. 샘플링 분산의 영향은 수학 추론과 코드 생성에서 가장 컸다. DPO 같은 정렬이 분산을 줄였다. best-of-N에서는 7B급이 GPT-4-Turbo를 넘을 잠재력 — [arXiv 2407.10457](https://arxiv.org/abs/2407.10457); [ACL Anthology](https://aclanthology.org/2025.naacl-long.211)
- **Atil et al., "Non-Determinism of 'Deterministic' LLM Settings"** [프리프린트, arXiv 2408.04667]: 결정적이어야 할 설정에서 자연스러운 반복 실행 사이 정확도가 최대 15% 달랐고, 최고와 최저 가능 성능 차이는 최대 70%. LLM 5개, 과제 8개, 10회 실행. 어떤 모델도 모든 과제에서 정확도가 반복되지 않았고 출력 문자열은 더욱 그랬다. 지표 제안: 원출력 일치율 TARr@N, 파싱한 답 일치율 TARa@N — [arXiv 2408.04667](https://arxiv.org/abs/2408.04667)
- Qwen3-8B 모델 카드: thinking 모드 권장값 `Temperature=0.6, TopP=0.95, TopK=20, MinP=0`, non-thinking `Temperature=0.7, TopP=0.8, TopK=20, MinP=0`. "DO NOT use greedy decoding, as it can lead to performance degradation and endless repetitions." — [Hugging Face Qwen3-8B](https://huggingface.co/Qwen/Qwen3-8B)
- Qwen3.5-9B 모델 카드에는 greedy 또는 temperature 0에 대한 경고가 없고, 반복을 줄이려면 presence_penalty(0~2)를 조절하라고만 한다 — [Hugging Face Qwen3.5-9B](https://huggingface.co/Qwen/Qwen3.5-9B)
- [검색 요약만] **Dutta et al., "Accuracy is Not All You Need"** (arXiv 2407.09141): 압축(양자화) 모델의 정확도는 16비트와 0~2% 차이지만 답이 바뀌는 비율(flips)은 최대 13.6%. flip은 1위와 2위 선택지의 확률 차이(top margin)가 작은 문항에서 생긴다 — [arXiv 2407.09141](https://arxiv.org/abs/2407.09141)
- Thinking Machines 실험: temperature 0에서 같은 프롬프트로 1,000번 생성하니 서로 다른 완성문이 80개 나왔다(아래 질문 5 참고) — [Thinking Machines blog](https://thinkingmachines.ai/blog/defeating-nondeterminism-in-llm-inference/)

### Inferences
- 우리 측정은 temperature 0, 고정 seed라서 문항마다 "가장 확률 높은 답 하나"만 본다. temperature 0에서는 seed가 출력에 영향을 주지 않으므로 seed 고정은 재현성에 보탬이 되지 않는다(엔진 수치 차이는 그대로 남는다).
- 순서를 뒤집으면 답이 바뀌는 비율이 58~70%라는 것은, Dutta et al.의 표현으로 많은 문항의 top margin이 작다(1·2위 기동이 거의 비슷한 확률)는 신호로 읽을 수 있다. greedy는 이런 거의 동점인 상황을 하나로 잘라 보여 줄 뿐이다.
- 이 상황에서 쓸 만한 측정은 (a) plan 첫 토큰의 확률 차이(로그확률 margin) 기록, (b) 샘플링 N회 후 분포·다수결, (c) 순서 순열별 결과 모으기다. 모두 문헌이 권하는 방식이다(self-consistency, TARa@N, 순열 평균). 측정 방식을 바꾸는 것이므로 기대값과 판정 선은 측정 전에 적어야 한다.

### Gaps
- 열거형 판단 과제에서 greedy 대 샘플링 다수결의 순서 강건성을 비교한 연구는 찾지 못했다.
- Dutta et al.의 숫자(최대 13.6%, GSM8K 12~30%)는 검색 요약만 보았다.

## 질문 5. 4비트 양자화와 추론 엔진 차이가 temperature 0 출력에 미치는 영향

### Takeaway
temperature 0이라도 엔진·배치 크기·커널이 다르면 출력이 갈린다. 원인은 주로 "배치 불변성 부족"(배치 크기에 따라 수치 계산 순서가 바뀜)이다. 9B·27B 결정 모델 측정에서 엔진을 바꾸는 것만으로 결정의 0.25~0.67%가 바뀌었고, Q4_K_M은 BF16 대비 3.50~5.79%를 바꿨다. 평균 정확도는 거의 그대로여도 개별 결정은 수백 개가 바뀔 수 있다.

### Cited Findings
- **Blagojevich & Sunderland, "The Noise Floor of a Quantization Comparison: Engine, restart, batch and kernel drift, measured against 8-bit and 4-bit effects in two decision models"** [프리프린트, arXiv 2611.15671v1, 2026-11-11]. 대상: Cloudflare의 결정 모델 Clef-flash(9B)와 Clef(27B), 고정된 선택지 중 하나를 고르는 모델. NVIDIA GB10 한 장에서 transformers(BF16 기준), vLLM(BF16, FP8, NVFP4), llama.cpp(GGUF BF16, Q8_0, Q4_K_M). 12개 공개 과제에서 2,400건 — [arXiv 2611.15671](https://arxiv.org/html/2611.15671)
- 같은 논문, 2,400건 중 바뀐 결정(Clef-flash / Clef): llama.cpp 재시작(BF16) 0 / 0(0.00%), vLLM 재시작 BF16 0(0.00%) / 4(0.17%), vLLM 재시작 NVFP4 20(0.83%) / 22(0.92%), **BF16에서 엔진만 바꿈 6~8(0.25~0.33%) / 13~16(0.54~0.67%)**, 배치 크기 1 → 8 8(0.33%) / 15(0.62%), Gated DeltaNet 커널 교체 10(0.42%) / 14(0.58%), Q8_0 대 BF16 0.88% / 1.04%, FP8 대 BF16 2.12% / 1.62%, **Q4_K_M 대 BF16 5.79% / 3.50%**, NVFP4 대 BF16 5.79% / 5.67%. 모든 4비트 효과가 모든 비양자화 잡음보다 컸다 — [arXiv 2611.15671](https://arxiv.org/html/2611.15671)
- 같은 논문, 정확도 대 flip: 31,275문항 전체에서 Clef의 Q4_K_M은 정확도를 순 -0.02점[-0.20, +0.16] 바꿨지만 결정 436개가 나빠졌다. transformers 5.16.1은 설치된 패키지에 따라 Gated DeltaNet 구현을 말없이 골랐다. llama.cpp 재시작은 두 모델 모두 비트 단위로 같았다. 권고: 같은 엔진 안에서 양자화 비교, 재시작 반복, 실제로 돈 커널 기록, 정확도와 함께 쌍별 flip(나빠짐·좋아짐·오답→오답) 보고, 양자화 효과를 최대 비양자화 잡음에 대한 비율로 표시 — [arXiv 2611.15671](https://arxiv.org/html/2611.15671)
- **Horace He / Thinking Machines, "Defeating Nondeterminism in LLM Inference"** [블로그, 2025-09-10]: "동시성 + 부동소수점" 가설은 불완전하며, 실제 원인은 커널이 배치 크기에 따라 다른 수치를 내는 **배치 불변성 부족**이다. 서버 부하가 배치 크기를 바꾸므로 사용자 입장에서 비결정적으로 보인다. Qwen3-235B-A22B-Instruct-2507, temperature 0, 1,000회 × 1,000토큰에서 서로 다른 완성문 80개(최빈 78회), 103번째 토큰에서 처음 갈라짐("Queens, New York" 992회 대 "New York City" 8회). 배치 불변 커널(RMSNorm, matmul, attention)로 1,000개 모두 동일. 비용: matmul 약 20% 느림, Qwen3-8B 서빙 26초(기본 vLLM) → 55초(결정적, 미최적화) → 42초(개선 attention). CPU·TPU에도 해당된다고 언급 — [Thinking Machines blog](https://thinkingmachines.ai/blog/defeating-nondeterminism-in-llm-inference/)
- **Yuan et al., "Understanding and Mitigating Numerical Sources of Nondeterminism in LLM Inference"** [프리프린트, arXiv 2506.09501]: DeepSeek-R1-Distill-Qwen-7B를 BF16·greedy로 돌려도 GPU 수, GPU 종류, 평가 배치 크기 차이로 정확도가 최대 9%, 응답 길이가 최대 9,000토큰 달라졌다. 완화책 LayerCast: 가중치는 16비트로 저장하고 계산은 FP32로 — [arXiv 2506.09501](https://arxiv.org/abs/2506.09501)
- Constraint Tax(Ray 2026): SmolLM2의 정확도가 서빙 엔진에 따라 달랐다(vLLM 18.7% 대 SGLang 25.7%). Qwen 결과는 두 엔진에서 재현됐다 — [arXiv 2605.26128](https://arxiv.org/html/2605.26128)
- Atil et al.: 결정적 설정에서도 실행 간 정확도 최대 15% 차이 — [arXiv 2408.04667](https://arxiv.org/abs/2408.04667)
- [검색 요약만] vLLM은 배치 불변 모드(`VLLM_BATCH_INVARIANT=1`)를 제공하되 기본 비결정 모드보다 느릴 수 있다고 문서화 — [vLLM docs](https://docs.vllm.ai/en/stable/features/batch_invariance/)
- [검색 요약만] Dutta et al.: 양자화는 정확도 차이 0~2%인데 flip 최대 13.6%, 낮은 비트일수록 flip이 많다 — [arXiv 2407.09141](https://arxiv.org/abs/2407.09141)
- [검색 요약만, 프리프린트] 추론 모델 양자화 연구(arXiv 2606.25519 등): 일반 과제보다 추론 과제가 양자화에 더 약하고, Qwen3-30B의 INT4 하락은 대부분 4점 미만이지만 Qwen3-4B는 AIME25에서 큰 하락. 작은 모델이 더 취약 — [arXiv 2606.25519](https://arxiv.org/pdf/2606.25519)
- [검색 요약만, 프리프린트] arXiv 2608.06564: KV 캐시만 4비트로 양자화해도 결정의 3~18%가 바뀜 — [arXiv 2608.06564](https://arxiv.org/html/2608.06564)
- [검색 요약만, 뉴스·미확인] Qwen 3.5가 Ollama·LM Studio에서 깨진 출력·도구호출 실패를 보이고 llama.cpp·vLLM·SGLang에서는 정상이라는 2026년 3월 보도. 원인으로 Ollama가 presence_penalty를 지원하지 않는 점과 구조 처리 차이를 들었으나 Reddit 단일 출처 — [aiproductivity.ai](https://aiproductivity.ai/news/qwen-35-ollama-issues-llama-cpp-vllm-recommendation/)
- [검색 요약만] Ollama GitHub 이슈 #14861: 같은 모델을 돌릴 때 Ollama 자체 엔진("ollama engine")과 llama.cpp 엔진이 별개로 언급됨 — [ollama/ollama#14861](https://github.com/ollama/ollama/issues/14861)

### Inferences
- LlamaLib와 Ollama가 같은 9B GGUF로 다른 답을 내면서 일치율은 비슷했던 것은 "평균은 같아도 개별 결정은 바뀐다"(Noise Floor의 순 -0.02점에 436개 악화, Dutta의 flip)와 같은 모습이다. 두 실행기는 llama.cpp 판 버전, 커널, 배치 크기 설정, 채팅 템플릿(특히 thinking 끄는 방식), JSON 스키마를 문법으로 바꾸는 방식, 기본 샘플러 값이 다를 수 있고, Ollama는 모델에 따라 자체 엔진을 쓸 수도 있다. 어느 것이 실제 차이인지는 이번 조사로 확인하지 못했다.
- Noise Floor의 엔진 변경 flip(0.25~0.67%)은 정답이 비교적 뚜렷한 공개 과제에서 잰 값이다. 우리 판단은 순서만 바꿔도 58~70%가 바뀔 만큼 1·2위가 비슷하므로, 같은 크기의 수치 차이라도 훨씬 많은 결정을 뒤집을 것으로 예상된다(추정).
- Q4_K_M은 이 문헌에서 비양자화 잡음보다 확실히 큰 변화 요인이다(3.50~5.79%). 다만 이것도 우리 순서 불일치(58~70%)에 비하면 한 자릿수 작다. 따라서 양자화나 실행기 차이를 "순서 뒤집기 불일치"의 주원인으로 보기는 어렵고, 둘 다 "판단 여유(margin)가 작다"는 같은 근본 문제를 드러내는 다른 방식의 흔들기로 보는 것이 문헌과 맞다.
- Noise Floor의 두 모델은 Gated DeltaNet 커널을 쓰는 9B·27B로, Qwen3.5-9B·27B와 크기와 층 종류가 같다. 그러나 기반 모델이 Qwen3.5인지는 이번 조사에서 확인하지 못했다.

### Gaps
- LlamaLib와 Ollama의 출력 차이를 직접 비교한 자료는 찾지 못했다. Ollama의 기본값(컨텍스트 길이, presence_penalty 지원, JSON 스키마 → 문법 변환, Qwen3.5에 llama.cpp와 자체 엔진 중 무엇을 쓰는지)은 공식 문서로 확인하지 못했다.
- llama.cpp에서 배치 크기(n_batch, n_ubatch)·GPU 오프로드에 따른 temperature 0 비결정성을 다룬 공식 이슈·문서는 이번 검색에서 찾지 못했다(Noise Floor는 llama.cpp 재시작이 비트 단위로 같았다고만 보고).
- Q4_K_M이 Qwen3.5-4B·9B·27B 각각의 판단에 미치는 영향을 잰 공개 자료는 찾지 못했다. Dutta et al.과 추론 양자화 프리프린트들은 검색 요약만 보았다.
