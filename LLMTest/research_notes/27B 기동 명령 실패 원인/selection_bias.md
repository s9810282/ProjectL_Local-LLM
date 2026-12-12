# LLM 객관식 결정의 선택지 순서(위치·선택) 편향과 모델 크기

조사일 2026-12-12. 출처는 모두 줄마다 링크로 달았다. arXiv 초록 페이지만 읽은 것과 본문(HTML)까지 읽은 것을 구분해 적었다. 동료 심사 학회·저널에 실린 것은 학회명을, 그렇지 않은 것은 "프리프린트"라고 적었다.

용어: 이 노트에서 "선택 편향(selection bias)"은 내용과 무관하게 특정 자리·특정 기호(A/B/C…)를 더 고르는 성향, "흔들림률(Fluctuation Rate, FR)"은 정순과 역순으로 물었을 때 답이 달라진 문항 비율이다. 우리 실험의 "두 순서에서 첫 명령이 같은 비율"은 1 − FR에 해당한다.

## 1. 주요 논문과 측정 결과 (무엇을 쟀고, 숫자는 얼마인가)

### Takeaway
선택 순서를 바꾸면 답이 바뀌는 현상은 2021년 이후 GPT-2/3부터 GPT-4·Claude·Gemini·Llama-405B까지 시험된 모든 모델에서 재현되었다. 정답이 있는 객관식에서도 순서만 바꿔 정확도가 13~75%p 흔들리고, 정순/역순 두 번 물으면 Llama-2-70B는 MMLU 문항의 약 42~55%에서 답이 바뀐다.

### Cited Findings
- **Zheng et al., "Large Language Models Are Not Robust Multiple Choice Selectors" (ICLR 2024 Spotlight)**: 20개 모델(llama 7B/13B/30B/65B, llama-2와 llama-2-chat 각 7B/13B/70B, vicuna-v1.3 7B/13B/33B, vicuna-v1.5 7B/13B, falcon·falcon-inst 각 7B/40B, gpt-3.5-turbo-0613)을 MMLU·ARC(4지선다)·CommonsenseQA(5지선다)로 시험 — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4), [arXiv abs](https://arxiv.org/abs/2309.03882)
  - 편향 척도는 선택지 ID별 재현율의 표준편차(RStd). 0-shot MMLU 기본 프롬프트 RStd: llama-7B 18.5, llama-30B 8.5, llama-65B 8.3, llama-2-chat-7B 13.5, gpt-3.5-turbo 5.5 — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4)
  - 모델마다 선호 ID가 있다: llama-30B는 여러 벤치마크에서 A/B를, gpt-3.5-turbo는 C/B를 더 고른다. 다만 선호 순위는 과제·영역에 따라 그대로 유지되지 않을 수 있다("may not strictly persist across tasks or domains") — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4)
  - 5-shot 예시는 편향을 줄이기도 하지만 바꾸기도 한다: gpt-3.5-turbo MMLU RStd 5.5(0-shot) → 3.8(5-shot); llama-30B는 0-shot에서 C를 피하다가 5-shot에서는 C로 쏠린다 — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4)
- **Pezeshkpour & Hruschka, "Large Language Models Sensitivity to The Order of Options in Multiple-Choice Questions" (Findings of NAACL 2024, pp. 2006–2017)** — [ACL Anthology](https://aclanthology.org/2024.findings-naacl.130/)
  - 선택지 순서만 바꿔도 벤치마크에 따라 성능 차가 약 13%~75% 난다(few-shot에서도) — [arXiv abs](https://arxiv.org/abs/2308.11483). 출판본 PDF는 13%~85%로 적었다는 검색 요약이 있으나 PDF 본문을 직접 추출하지 못해 확인하지 못했다(아래 Gaps).
  - 시험 모델은 GPT-4와 InstructGPT(세 번째 모델은 블로그에서 이름 없음). 5개 객관식 벤치마크(이름이 확인된 것은 CSQA). GPT-4는 정확도 90% 이상인데도 순서 차가 13.1% — [Megagon Labs 블로그](https://megagon.ai/order-matters-llm-sensitiv-mult-choice-tsks/)
  - 유사 예시를 고른 few-shot도 차이를 없애지 못하고, 예시를 늘린다고 반드시 줄지도 않는다 — [Megagon Labs 블로그](https://megagon.ai/order-matters-llm-sensitiv-mult-choice-tsks/)
- **Wei et al., "Unveiling Selection Biases: Exploring Order and Token Sensitivity in Large Language Models" (Findings of ACL 2024)**: PaLM 2, Gemini Pro, gpt-3.5-turbo-1106, LLaMA-2-Chat 7B/13B/70B; ARC-Challenge, HellaSwag, MMLU, Winogrande(2지), MathQA(5지), OpenBookQA — [arXiv HTML](https://arxiv.org/html/2406.03009)
  - 우리 실험과 같은 설계(정순 대 역순)로 FR을 쟀다. 기호만 뒤집기(token), 내용 순서만 뒤집기(order), 둘 다(both)를 나눠 측정 — [arXiv HTML](https://arxiv.org/html/2406.03009)
  - MMLU FR: LLaMA-2-70B 약 42~55%, 상용 모델 약 16~32% — [arXiv HTML](https://arxiv.org/html/2406.03009)
  - 상용 모델은 18개 경우 중 17개에서 기호보다 내용 순서에 더 민감했고(예외는 PaLM 2의 Winogrande), 둘을 함께 바꿀 때 효과가 가장 큰 경우가 18개 중 11개 — [arXiv HTML](https://arxiv.org/html/2406.03009)
- **Zhao et al., "Calibrate Before Use" (ICML 2021)**: GPT-2·GPT-3 few-shot에서 프롬프트 형식·예시·예시 순서에 따라 정확도가 "near chance to near state-of-the-art"까지 흔들림. 프롬프트 끝 가까이 놓인 답을 고르는 recency 경향과 사전학습에서 흔한 답을 고르는 경향을 보고 — [arXiv abs](https://arxiv.org/abs/2102.09690)
- **Wang et al., "Large Language Models are not Fair Evaluators" (ACL 2024, pp. 9440–9450)**: ChatGPT를 심판으로 쓸 때 응답 순서만 바꿔 Vicuna-13B가 ChatGPT를 80개 질의 중 66개에서 이기게 만들 수 있었다 — [ACL Anthology](https://aclanthology.org/2024.acl-long.511/), [arXiv abs](https://arxiv.org/abs/2305.17926)
- **Liu et al., "Lost in the Middle" (TACL)**: 다문서 QA·키-값 검색에서 관련 정보가 입력의 처음이나 끝에 있을 때 성능이 가장 높고 가운데에서 크게 떨어지는 U자형; 명시적 장문맥 모델에서도 나타남 — [arXiv abs](https://arxiv.org/abs/2307.03172)
- **Tang et al., "Found in the Middle: Permutation Self-Consistency" (NAACL 2024)**: 목록형 순위 매기기에서 위치 편향을 확인, 목록을 섞어 여러 번 묻고 중심 순위로 모으는 방법 제안(이득은 5절) — [arXiv abs](https://arxiv.org/abs/2310.07712)
- **"Judging the Judges: A Systematic Study of Position Bias in LLM-as-a-Judge" (arXiv 2406.07791, 프리프린트 v9)**: 판정 모델 15개(o1-mini, GPT-4o, GPT-4-Turbo, GPT-4, GPT-3.5-Turbo, Claude-3.5-Sonnet, Claude-3-Opus/Sonnet/Haiku, Gemini-1.5-Pro/1.0-Pro/1.5-Flash, Llama-3.3-70B, Llama-3.1-405B, Llama-3.1-8B), MTBench·DevBench 22개 과제, 답안 생성 모델 약 40개, 평가 15만 건 이상 — [arXiv HTML v9](https://arxiv.org/html/2406.07791v9)
  - 쌍 비교 위치 일관성(PC, 순서를 바꿔도 같은 승자를 고른 비율) MTBench: GPT-4 0.82, Claude-3.5-Sonnet 0.82, Llama-3.3-70B 0.80, Llama-3.1-405B 0.77, GPT-4o 0.76, o1-mini 0.76, GPT-3.5-Turbo 0.70, Llama-3.1-8B 0.69, Gemini-1.5-Pro 0.62, Claude-3-Haiku 0.57 — [arXiv HTML v9](https://arxiv.org/html/2406.07791v9)
  - 반복 안정성은 유능한 판정 모델에서 0.85 이상, 가장 유능한 것은 0.95 이상 → 위치 편향은 "random chance"가 아니라 체계적이다 — [arXiv HTML v9](https://arxiv.org/html/2406.07791v9)
- **Dominguez-Olmedo, Hardt, Mendler-Dünner, "Questioning the Survey Responses of Large Language Models" (NeurIPS 2024)**: 43개 모델에 미국 인구조사(ACS) 설문을 물었더니 응답이 순서·기호 편향(예: "A" 표기 답 선호)에 좌우되었다 — [arXiv abs](https://arxiv.org/abs/2306.07951)
- **Hou et al., "Large Language Models are Zero-Shot Rankers for Recommender Systems" (ECIR 2024)**: 추천 후보 순위 매기기에서 LLM이 프롬프트 속 항목 위치와 인기도에 치우친다 — [arXiv abs](https://arxiv.org/abs/2305.08845)
- **Wang et al., "Assessing Judging Bias in Large Reasoning Models" (arXiv 2504.09946, 프리프린트)**: DeepSeek-R1·OpenAI-o1 같은 추론 모델도 판정에서 "notable position bias"를 보이며 뒤쪽 위치를 선호 — [arXiv abs](https://arxiv.org/abs/2504.09946)

### Inferences
- 우리 실험의 일치율 42%(4B)·30%(9B)·38%(27B)를 FR로 바꾸면 58%·70%·62%다. 정답이 있는 4지선다 MMLU에서 LLaMA-2-70B가 42~55%였으니([Wei et al.](https://arxiv.org/html/2406.03009)), 정답이 없고 선택지가 7~9개인 우리 과제에서 이 정도 값이 나오는 것은 문헌과 어긋나지 않는다.
- 문헌의 숫자는 대부분 "정답 있는 4~5지선다"에서 나왔다. 우리 과제(정답 없음, 7~9개, 1~3개 고르기)는 문헌 조건보다 편향이 드러나기 쉬운 쪽에 있다(근거는 2·4절).

### Gaps
- Pezeshkpour 논문의 모델별·벤치마크별 정확한 최소/최대 정확도 표는 PDF 텍스트를 추출하지 못해 확인하지 못했다(arXiv 초록 13~75%, 검색 요약상 출판본 13~85%로 서로 다름).
- Wang et al.(Fair Evaluators)의 충돌률과 보정 이득 수치는 본문을 읽지 못했다.
- Lost in the Middle의 구체적 수치와 시험 모델 크기, Calibrate Before Use의 GPT-3 크기별 결과는 초록 페이지만 읽어 확인하지 못했다.
- "Judging the Judges"의 저자명은 이번에 읽은 페이지에서 확인하지 않았다.

## 2. 원인: 기호(ID 토큰) 사전확률인가, 내용의 자리(처음·끝)인가, 모델의 불확실성인가

### Takeaway
세 가지가 함께 작동한다. (1) 정답 기호(A/B/C/D) 토큰에 대한 사전확률이 큰 원인이라는 결과(Zheng)와 (2) 상용 모델은 기호보다 내용 순서에 더 민감하다는 결과(Wei)가 공존한다. (3) 어느 쪽이든 편향이 실제로 답을 뒤집는 것은 모델이 상위 2~3개 후보 사이에서 확신이 없을 때다 — 이 점은 세 갈래 연구가 같은 방향으로 보고한다.

### Cited Findings
- **기호 토큰 편향(Zheng)**: 저자들은 선택 편향의 주원인을 "token bias"로 본다 — 모델이 "a priori assigns more probabilistic mass to specific option ID tokens (e.g., A/B/C/D)" — [arXiv abs](https://arxiv.org/abs/2309.03882)
  - 근거 실험: ID만 섞으면 RStd는 거의 그대로(gpt-3.5-turbo MMLU 5.5 → 5.1, 정확도 67.2 → 63.9). ID를 아예 없애면 RStd가 크게 준다(5.5 → 1.0) 대신 정확도가 대체로 떨어진다(MMLU에서 모델 평균 약 −2.1점). a/b/c/d, 1/2/3/4, (A)… 같은 다른 기호로 바꿔도 RStd가 눈에 띄게 줄지 않음 — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4)
  - 결론: 토큰 편향은 "one primary intrinsic cause"이고, 위치 편향도 있으나 불규칙하며 모델·과제에 따라 다르다 — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4)
- **내용 순서 편향(Wei)**: 상용 모델은 18개 중 17개 경우에서 기호 뒤집기보다 내용 순서 뒤집기에 더 민감했다 — [arXiv HTML](https://arxiv.org/html/2406.03009)
- **처음·끝 자리(위치) 효과**: GPT-2/3는 프롬프트 끝 근처의 답을 고르는 recency 경향 — [Calibrate Before Use](https://arxiv.org/abs/2102.09690). 긴 입력에서는 처음·끝이 유리하고 가운데가 불리한 U자형 — [Lost in the Middle](https://arxiv.org/abs/2307.03172). 판정 과제에서는 모델마다 방향이 다르다: MTBench에서 대부분 recency 쪽, GPT-4o는 primacy 쪽(PF −0.12), DevBench에서 Claude-3-Haiku는 강한 recency(PF 0.75) — [Judging the Judges](https://arxiv.org/html/2406.07791v9). 추론 모델(R1, o1)은 뒤쪽 위치 선호 — [arXiv 2504.09946](https://arxiv.org/abs/2504.09946)
- **불확실성(Pezeshkpour의 정확한 발견)**: 순서 민감성은 모델이 "uncertain about the prediction between the top-2/3 choices"일 때 나타나며, 위치 편향이 질문에 따라 상위 후보 중 하나를 밀어준다고 가설 — [arXiv abs](https://arxiv.org/abs/2308.11483)
  - 근거 방법: 순서 민감도(gap)가 오답률과 강하게 상관(GPT-4·InstructGPT, 그림 3); 로그확률과 모델 자기추정 확신도로 뒷받침. 상위 후보만 남기고 원래 순서를 유지하면 성능이 거의 변하지 않음 — [Megagon Labs 블로그](https://megagon.ai/order-matters-llm-sensitiv-mult-choice-tsks/)
  - 배치 규칙: 상위 2개 후보를 첫 자리와 마지막 자리에 두면 편향이 커지고, 서로 붙여 두면 줄어든다 — [arXiv abs](https://arxiv.org/abs/2308.11483), [Megagon Labs 블로그](https://megagon.ai/order-matters-llm-sensitiv-mult-choice-tsks/)
- **불확실성(Zheng 쪽 증거)**: PriDe로 편향을 걷어냈을 때 답이 바뀐 문항은 대개 원래 예측의 확신도가 낮았다 — 불확실한 예측일수록 ID 사전확률에 더 휘둘린다 — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4)
- **불확실성(판정 쪽 증거)**: 위치 편향은 두 답안의 품질 차에 "strongly affected"되며, 품질 차가 클수록 PC가 오르고 비슷한 수준(근소한 차)일수록 일관성이 떨어진다. 프롬프트 길이의 영향은 약하다 — [arXiv abs](https://arxiv.org/abs/2406.07791), [arXiv HTML v9](https://arxiv.org/html/2406.07791v9)
- RuozhiBench(2지선다, 좋은 답/나쁜 답 순서를 바꿔 측정)의 저자들도 대부분 모델이 좋은 답이 먼저 올 때 약간 더 잘하는 것을 "uncertainty in their decision-making process"의 신호로 해석 — [arXiv HTML](https://arxiv.org/html/2502.13125) (프리프린트)

### Inferences
- 우리 enum은 A/B/C 같은 기호 없이 명령 문자열을 그대로 나열한다. Zheng의 "기호 토큰 편향"은 그대로 적용되지 않고, ID를 없앤 조건에서 남는 "불규칙한 위치 편향"과 Wei의 "내용 순서 편향" 쪽이 우리 상황에 가깝다. 다만 enum 문자열의 첫 토큰(예: "regroup"과 "withdraw")에 대한 사전확률이 기호 편향과 같은 구실을 할 가능성은 있다 — 이 부분을 직접 다룬 연구는 찾지 못했다(Gaps).
- 27B가 "본부가 위협받는" 판에서만 두 순서가 일치한다는 관찰은 "품질 차가 클수록 일관(Judging the Judges)", "상위 2~3개 사이에서 불확실할 때 흔들림(Pezeshkpour)", "확신 낮은 예측이 사전확률에 휘둘림(Zheng)"과 같은 모양이다. 즉 지시문이 명령별 사용 조건을 일부러 비워 둔 것이 모델을 상시 "근소한 차" 상태에 두고, 그 빈자리를 위치 편향이 채우는 것으로 해석할 수 있다.
- 온도 0·시드 고정이므로 두 순서 사이의 뒤집힘은 표본 잡음이 아니라 결정적 편향이다. 판정 연구의 높은 반복 안정성(0.85~0.95 이상)과 같은 결론이다([Judging the Judges](https://arxiv.org/html/2406.07791v9)).

### Gaps
- JSON 스키마 enum(제약 디코딩)에서 enum 정의 순서와 프롬프트 속 나열 순서가 각각 선택에 미치는 영향을 따로 잰 연구는 찾지 못했다.
- Pezeshkpour의 "상위 2~3개 사이 불확실" 판정에 쓴 정확한 비율(몇 % 문항이 그 조건이었는지)은 PDF 본문을 읽지 못해 확인하지 못했다.

## 3. 모델 크기·지시 조정과 편향 (30B~70B 이상, 최신 모델, Qwen)

### Takeaway
크기를 키우면 아주 작은 모델(≤3B)의 극단적 쏠림은 줄지만, 7B 이상에서는 크기와 편향 사이에 단조로운 관계가 없다. 70B·405B·GPT-4급·추론 모델에서도 위치 편향이 체계적으로 남아 있으며, 여러 논문이 "같은 계열 안에서도 일관된 패턴이 없다"고 명시한다.

### Cited Findings
- Zheng: "we do not observe consistent patterns of selection bias within the same model family"; 편향은 "varies with model families and sizes". llama 계열 RStd는 7B 18.5 → 30B 8.5 → 65B 8.3, gpt-3.5-turbo 5.5 — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4)
- Wei: LLaMA-2 7B/13B/70B 사이의 민감도 추세가 일관되지 않음. MMLU FR은 LLaMA-2-70B 약 42~55%로 상용 모델(약 16~32%)보다 훨씬 높음. 70B에서만 과제 난이도와 민감도의 예상된 관계가 보임 — [arXiv HTML](https://arxiv.org/html/2406.03009)
- Judging the Judges: 크기·최신성과 깨끗한 추세 없음. Llama-3.3-70B(PC 0.80)가 Llama-3.1-405B(0.77)보다 일관적, GPT-4(0.82)가 더 새로운 GPT-4o(0.76)·GPT-4-Turbo(0.75)보다 일관적. 효과는 판정 모델·과제에 따라 다름 — [arXiv HTML v9](https://arxiv.org/html/2406.07791v9)
- Pezeshkpour: GPT-4의 순서 차(13.1%)는 다른 모델보다 "significantly smaller"하지만 사라지지 않음 — [Megagon Labs 블로그](https://megagon.ai/order-matters-llm-sensitiv-mult-choice-tsks/). 저자들은 크기에 따른 견고성을 보려고 모델을 골랐다고 적었다(검색 요약 인용) — [arXiv PDF](https://arxiv.org/pdf/2308.11483)
- Dominguez-Olmedo: 순서를 무작위화하면 응답이 균등 무작위 쪽으로 가는 경향이 "irrespective of model size or pre-training data" — [arXiv abs](https://arxiv.org/abs/2306.07951)
- **Qwen 관련 유일한 크기별 자료(RuozhiBench-MC, 2지선다, 좋은 답 먼저/나쁜 답 먼저 정확도 차)**: Qwen2.5-0.5B 100.00(좋은 답 먼저 100%, 나쁜 답 먼저 0% → 항상 첫 자리 선택), 3B 15.30, 7B −4.38, 32B 4.64, 72B 0.41. 같은 표 Llama-3.1-8B 12.71, Llama-3.1-70B 6.82, GPT-4o 9.33, Mixtral-8x22B 3.07. 논문은 크기와 편향의 관계에 대한 결론을 내리지 않음 — [arXiv HTML](https://arxiv.org/html/2502.13125) (프리프린트)
- 지시 조정·few-shot: 5-shot은 편향을 줄이기도 하지만 방향을 바꾸기도 함(llama-30B가 C 회피 → C 선호) — [Zheng, arXiv HTML v4](https://arxiv.org/html/2309.03882v4). llama-2-chat-7B RStd 13.5로 지시 조정이 편향을 없애지 않음 — [같은 곳](https://arxiv.org/html/2309.03882v4)
- 추론 모델: R1·o1 판정에서도 위치 편향(뒤쪽 선호)이 남음 — [arXiv 2504.09946](https://arxiv.org/abs/2504.09946) (프리프린트). Judging the Judges에서 o1-mini PC는 MTBench 0.76, DevBench 0.84로 최상위권이 아님 — [arXiv HTML v9](https://arxiv.org/html/2406.07791v9)

### Inferences
- 우리 결과(4B 42% → 9B 30% → 27B 38%로 크기와 무관하게 흔들림, 27B는 첫 자리 고착이 덜하지만 여전히 뒤집힘)는 문헌의 일반 모양과 같다: 아주 작은 모델의 "항상 첫 자리" 같은 극단적 쏠림은 크기로 줄지만, 그 뒤 남는 편향은 크기로 사라지지 않는다. "모델이 작아서"라는 설명은 문헌이 지지하지 않는다.
- RuozhiBench는 2지선다·정답 있는 과제라 72B의 작은 편향(0.41)이 7~9지·정답 없는 과제로 옮겨 온다고 볼 근거는 없다. 오히려 정답이 없는 과제에서는 큰 모델도 편향이 남는다는 설문 연구(Dominguez-Olmedo) 쪽이 우리에 가깝다.

### Gaps
- Qwen3 / Qwen3.5 계열(특히 사고 모드 켬/끔)의 선택지 순서 편향을 크기별로 잰 연구는 찾지 못했다.
- 같은 계열에서 크기만 바꾸고 7개 이상 선택지로 순서 편향을 잰 연구는 찾지 못했다.
- 양자화(Q4_K_M 등)가 위치 편향을 키우는지에 대한 자료는 찾지 못했다(이번 조사 범위에서 검색하지 않음).

## 4. 정답이 없는 과제(선호·판정·추천·결정)와 선택지 개수

### Takeaway
정답이 없거나 후보 간 차이가 근소할수록 순서 편향이 결정을 좌우한다. 설문(정답 없음)에서는 순서를 섞으면 응답이 균등 무작위로 수렴했고, 판정에서는 품질 차가 작을수록 일관성이 떨어졌다. 후보가 늘면 일관성이 더 떨어진다는 직접 증거는 판정 연구의 3후보 실험 정도이고, 선택지 개수를 체계적으로 바꾼 연구는 찾지 못했다.

### Cited Findings
- 설문(정답 없음): 43개 모델의 응답이 순서·기호 편향에 좌우되며, 순서를 무작위화해 이 편향을 조정하면 모델 크기와 무관하게 응답이 균등 무작위 쪽으로 간다 — 즉 내용 근거의 선호가 거의 없었다 — [arXiv abs](https://arxiv.org/abs/2306.07951) (NeurIPS 2024)
- 판정(LLM-as-judge): 품질 차가 클수록 위치 일관성이 높고, 근소한 차일수록 비일관 — [arXiv HTML v9](https://arxiv.org/html/2406.07791v9). 응답 순서만 바꿔 Vicuna-13B가 80개 중 66개에서 ChatGPT를 이김 — [ACL Anthology](https://aclanthology.org/2024.acl-long.511/)
- 추론 모델 판정: 선호(preference) 데이터셋과 사실(fact) 데이터셋에서 편향 양상이 다르고, LRM은 사실 관련 데이터셋에서만 LLM보다 견고 — [arXiv 2504.09946](https://arxiv.org/abs/2504.09946) (프리프린트)
- 추천(후보 순위): 프롬프트 속 항목 위치·인기도 편향 — [arXiv abs](https://arxiv.org/abs/2305.08845) (ECIR 2024)
- 선택지 개수:
  - 쌍 비교 → 3후보 목록형으로 가면 PC가 떨어짐: MTBench 3후보 PC는 GPT-4o 0.68, Claude-3.5-Sonnet 0.67, Gemini-1.5-Pro 0.55, GPT-3.5-Turbo 0.34(쌍 비교에서는 각각 0.76, 0.82, 0.62, 0.70). 유능한 모델일수록 목록형에서 일관성을 더 잘 유지 — [arXiv HTML v9](https://arxiv.org/html/2406.07791v9)
  - Zheng은 선택지 수에 따른 편향을 직접 비교하지 않았다(4지 MMLU·ARC, 5지 CSQA; 2·3지 실험에서도 ID 제거가 편향을 줄임) — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4)
  - Wei도 선택지 수를 체계적으로 시험하지 않고, 2지(Winogrande)와 5지(MathQA)에서 보정 방법의 효과가 달랐던 점을 근거로 개수가 선호 모양에 영향을 줄 수 있다고 추측만 함 — [arXiv HTML](https://arxiv.org/html/2406.03009)
  - 긴 목록·긴 입력에서는 가운데 위치가 불리(U자형) — [Lost in the Middle](https://arxiv.org/abs/2307.03172); 목록형 순위 매기기에서도 위치 편향 — [Found in the Middle](https://arxiv.org/abs/2310.07712)
- 두 순서만 비교하는 FR의 한계: 정순/역순 두 순열만 보는 FR은 전체 순열 편향을 다 잡지 못할 수 있다고 지적하고, 순열 전반의 비일관성을 재는 라벨 없는 지표(PBM)를 제안 — [arXiv 2511.21709](https://arxiv.org/abs/2511.21709) (IJCNLP-AACL 2026 채택 표기; 이 지적은 검색 요약에서 확인, 본문 미확인)

### Inferences
- 우리 과제는 (a) 정답 없음, (b) 지시문이 명령별 사용 조건을 일부러 비움, (c) 선택지 7~9개로 문헌에서 편향이 커지는 조건이 모두 겹친다. 문헌에 따르면 이 조건에서 두 순서 일치율이 낮은 것은 "모델이 판을 못 읽는다"기보다 "판이 선택을 정하지 못하는 자리에서 위치 편향이 결정을 대신한다"는 해석이 더 자연스럽다.
- 설문 연구의 "순서 무작위화 후 균등 분포" 결과를 우리에게 옮기면, 순서를 섞어 모은 분포가 판마다 거의 균등하게 나오는지(내용 선호 없음), 아니면 특정 명령에 몰리는지(약하지만 내용 선호 있음)를 보는 것이 "모델이 판에서 무엇을 읽었는가"를 가르는 측정이 될 수 있다.
- 정순/역순 두 번만으로는 "첫 자리 선호"와 "두 번째 자리 선호"가 뒤섞여 보인다. 순환 순열(n개) 같은 더 많은 순열로 재면 위치별 선호 곡선을 직접 얻을 수 있다(Zheng의 Cyclic Permutation 방식, 5절).

### Gaps
- 선택지 개수(예: 4 → 8 → 12)만 바꿔 같은 모델의 순서 편향 변화를 잰 연구는 찾지 못했다.
- "여러 개(1~3개) 고르기" 형식의 위치 편향을 다룬 연구는 찾지 못했다.
- 게임·계획·전술 결정처럼 정답 없는 행동 선택에서 선택지 순서 편향을 잰 연구는 찾지 못했다.

## 5. 완화 방법과 이득·비용

### Takeaway
확실히 효과가 있는 것은 "순서를 여러 번 바꿔 묻고 모으기"(비용 ×순열 수)와 "선택지별 확률로 사전 편향을 빼기"(PriDe·보정, 로그확률 필요, 비용 약 ×1.15 수준)다. 단순 지시("순서에 치우치지 마라"), CoT, 추론 모델은 편향을 믿을 만하게 없애지 못했다. 다만 어느 방법도 "판이 선택을 정하지 못하는" 근본 원인을 고치지는 않으며, 정답 없는 과제에서 순서를 섞어 모으면 모델의 실제 선호가 약하다는 것이 드러날 뿐일 수 있다.

### Cited Findings
- **순열 다수결/순환 순열**
  - Pezeshkpour: 무작위 재배열 10회 다수결 + MEC(예측 전 근거 설명)로 모델·벤치마크에 걸쳐 최대 8%p 향상. MEC의 효과는 다수결과 달라 객관식 적합성에 의문이 있다고 저자가 적음 — [Megagon Labs 블로그](https://megagon.ai/order-matters-llm-sensitiv-mult-choice-tsks/), [arXiv abs](https://arxiv.org/abs/2308.11483)
  - Zheng의 Cyclic Permutation(n개 순환 순열, 비용 ×n; 전체 n! 순열은 "prohibitively expensive"): 20개 모델 평균, 0-shot MMLU에서 RStd −8.7, 정확도 +4.9, 비용 ×4 — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4)
  - Permutation Self-Consistency(목록을 섞어 여러 번 순위 매긴 뒤 모든 결과와 거리가 가장 가까운 중심 순위로 집계): 정렬·패시지 재순위 5개 데이터셋에서 GPT-3.5 최대 7~18%, LLaMA-2-70B 최대 8~16% 향상 — [arXiv abs](https://arxiv.org/abs/2310.07712) (NAACL 2024). 필요한 순열 수는 초록에 없음
  - Balanced Position Calibration(여러 응답 순서 결과를 모아 최종 점수 결정), Multiple Evidence Calibration(채점 전 근거 여러 개 생성), 균형 위치 다양성 엔트로피로 어려운 사례만 사람에게 넘기는 Human-in-the-loop — 인간 판단과의 일치가 좋아졌다고 보고 — [arXiv abs](https://arxiv.org/abs/2305.17926), [ACL Anthology](https://aclanthology.org/2024.acl-long.511/)
  - 비용 절감판: 질문-문맥 KV 캐시를 묶어 다수결 비용을 줄이는 BaQCKV — [arXiv 2511.21709](https://arxiv.org/abs/2511.21709)
- **사전확률 제거(PriDe, 라벨 불필요·추론 시점)**: 시험 표본 일부(α)에서 내용 순열로 ID 사전확률을 추정해 나머지에 적용. 0-shot MMLU 20개 모델 평균 — PriDe(5%): RStd −7.6, 정확도 +1.2, 비용 ×1.15; PriDe(40%): 비용 ×2.2; PriDe(80%): RStd −9.1, 정확도 +4.1. gpt-3.5-turbo 예: RStd 5.5 → 2.8, 정확도 67.2 → 68.0. 한 영역에서 추정한 사전확률이 다른 MMLU·ARC 영역에 "reasonable transferability"를 보이나 영역 차가 크면 약간 저하 → 영역이 바뀌면 재추정 권장 — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4)
- **선택지별 확률 보정(확률 접근 가능할 때)**
  - Contextual calibration: "N/A" 같은 내용 없는 입력으로 각 답의 편향을 추정해 그 입력에서 균등 예측이 되도록 보정. GPT-3·GPT-2 평균 정확도 최대 30.0%p(절대) 향상, 프롬프트 선택에 따른 분산 감소 — [arXiv abs](https://arxiv.org/abs/2102.09690) (ICML 2021)
  - Wei(gpt-3.5 로그확률 사용): 확률 가중(정순·역순 두 요청) both 조건 +2.3(ARC) ~ +4.6(Winogrande)점; 확률 보정(검증 표본 약 200개로 분포 추정 후 요청 1회) +0.1(ARC) ~ +9.6(MathQA)점. 로그확률 없이 두 번 묻는 블랙박스 방법은 효과가 들쭉날쭉(PaLM 2 Winogrande −5.8) — [arXiv HTML](https://arxiv.org/html/2406.03009)
  - SCOPE: 내용 없는(null) 프롬프트로 모델의 위치 편향 분포를 먼저 재고, 그 편향을 상쇄하도록 선택지를 배치 — [arXiv HTML](https://arxiv.org/html/2507.18182v1) (프리프린트, 검색 요약만 확인)
- **ID 기호 제거**: RStd는 크게 주지만(gpt-3.5 MMLU 5.5 → 1.0) 정확도가 대체로 떨어짐(평균 약 −2.1점) — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4)
- **프롬프트만으로는 부족**: gpt-3.5-turbo 0-shot에서 RStd/정확도 — 기본 5.5/67.2(MMLU), 3.3/84.3(ARC); 편향 제거 지시 6.1/66.3, 3.9/84.2(오히려 악화); CoT 4.5/66.8, 3.4/84.5. 저자 결론: "cannot be addressed by simple prompt engineering" — [arXiv HTML v4](https://arxiv.org/html/2309.03882v4)
- **추론 추가·두 단계 프롬프트(2026 프리프린트)**: 두 단계 프롬프트는 GPT의 MMLU에서 흔들림률과 RStd를 모두 줄이고 정확도는 유의하게 바뀌지 않음. Llama에 추론을 붙이면 RStd는 크게 주지만 흔들림률은 통계적으로 차이 없음 → 집계 지표(RStd)와 문항별 지표(흔들림률)가 따로 움직이므로 둘 다 보고하라고 권고. 선택지를 숨기고 먼저 답을 생성한 뒤 맞추는 방식은 흔들림률 0이지만 정확도 손실 — [arXiv 2608.11947](https://arxiv.org/abs/2608.11947) (프리프린트; 모델 크기는 초록에 없음)
- **추론 모델·프롬프트 처방(판정)**: 전용 시스템 프롬프트 최대 19%(선호)/14%(사실) 편향 감소, 인컨텍스트 학습 선호 과제 최대 27% 개선(사실 과제는 들쭉날쭉), 자기성찰 최대 10%/16% — [arXiv 2504.09946](https://arxiv.org/abs/2504.09946) (프리프린트; 기준값 미공개)
- **훈련으로 고치기**: 순열 묶음 안에서 평균 보상 대비 이점과 순열 간 일관성 보상을 쓰는 PA-GRPO가 7개 벤치마크에서 선택 편향을 크게 줄이면서 성능 유지; 기존 추론 시점 방법은 비싸고 추론을 해칠 수 있다고 지적 — [arXiv 2603.21016](https://arxiv.org/abs/2603.21016) (ACL 2026 채택 표기). 순열 비일관성 지표로 라벨 없이 LoRA 미세조정 — [arXiv 2511.21709](https://arxiv.org/abs/2511.21709)

### Inferences
- 우리 설정(llama.cpp 계열 로컬 실행, JSON 스키마 enum)에서 바로 쓸 수 있는 것은 (a) 순열 k개 다수결(비용 ×k, 정순/역순 2개만이면 동점 처리 규칙이 필요)과 (b) 선택지별 로그확률 채점(enum 문자열이 여러 토큰이므로 문자열 전체 우도를 합산해야 함)이다. (b)는 "후보 간 확률 차가 얼마나 근소한가"를 직접 보여 주므로, 판이 선택을 정하지 못하는지 진단하는 도구로도 쓸 수 있다.
- CoT나 사고 모드 켜기는 문헌상 순서 편향의 해결책으로 믿기 어렵다(Zheng의 CoT 결과, 추론 모델의 잔존 편향, Llama 추론 추가 후 흔들림률 불변).
- 문헌 전체에서 가장 일관된 신호는 "후보 간 품질 차가 클수록 편향이 덜 작동한다"는 것이다. 우리 과제에서는 지시문이나 판 요약이 명령 선택 근거를 더 분명히 주면(=품질 차를 키우면) 일치율이 오를 것으로 예상할 수 있지만, 그것은 연구 설계(지시문이 사용 조건을 비워 둠)를 바꾸는 결정이므로 측정 전에 따로 정해야 한다.
- 정답 없는 과제에서 순열을 모아 다수결하면 "편향 없는 결정"이 아니라 "편향을 평균한 결정"이 된다. 설문 연구처럼 모은 분포가 균등에 가까우면, 그 결정은 사실상 무작위 선택과 다르지 않다는 점을 함께 보고해야 한다.

### Gaps
- Permutation Self-Consistency의 순열 수·비용, Fair Evaluators의 보정별 정량 이득은 본문을 읽지 못해 확인하지 못했다.
- 사고 모드(thinking) 켬/끔이 같은 모델의 선택지 순서 편향에 주는 영향을 같은 조건에서 비교한 연구는 찾지 못했다(추론 모델과 일반 모델을 비교한 판정 연구만 있음).
- BiasPrompting(선택지마다 "정답이라면"의 근거를 생성), APriCoT 등 CoT 변형은 검색 요약만 보고 본문을 확인하지 않아 수치를 싣지 않았다([검색 결과 중 BiasPrompting](https://arxiv.org/html/2511.20086)).
- PriDe가 기호(ID) 없이 문자열을 그대로 나열하는 enum 형식에도 그대로 옮겨지는지 검증한 연구는 찾지 못했다(PriDe는 ID 토큰 사전확률을 전제로 함).
