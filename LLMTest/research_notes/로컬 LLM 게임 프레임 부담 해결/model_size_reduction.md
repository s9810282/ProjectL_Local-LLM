# 9B급 로컬 LLM(4비트 GGUF)의 메모리·계산량 줄이기 — 좁은 게임 결정 과제에서 품질 지키기

조사일: 2026-12-15. 대상: Qwen3.5 4B Q4_K_M(2.7 GB), Qwen3.5 9B Q4_K_M(5.7 GB, 실행 중 VRAM 약 7.9 GB), llama.cpp(LLM for Unity), 온도 0, JSON 스키마 제한 출력, 답 약 90토큰, 프롬프트 수천 토큰, 다섯 기동 명령 중 하나 고르기.
표기: 날짜가 2026년 이전인 자료는 [날짜]를 붙였다. "추정"이라고 적은 숫자는 이 노트에서 계산한 것이고 출처의 측정값이 아니다.

## 1. 4비트 아래 양자화(Q3_K, IQ3_XXS, IQ2, imatrix, QAT 공개판, Qwen 공식 양자화판): 비트별 품질 손실, 작은 모델이 더 잃는가, Qwen3/Qwen3.5 자료

### Takeaway
4비트(Q4_K_M)까지는 손실이 작지만 3비트부터 손실이 급해지고, 10B 아래 모델과 Qwen3 계열이 더 민감하다는 자료가 여럿이다. 9B를 Q3로 내리면 파일이 대략 1~2 GB 줄지만(추정), "맨 위 토큰이 원본과 같은 비율"이 Q4_K_M에서도 이미 약 92%(Llama-3-8B 기준)이므로, 선호가 약한 판의 선택이 더 자주 뒤집힐 가능성이 높다.

### Cited Findings
- llama.cpp 공식 perplexity 문서, Llama-3-8B, AMD EPYC 7742 + RTX 4090(CUDA), Wikitext-2. 크기(GiB) / PPL / FP16 대비 평균 KLD: f16 14.97 / 6.233 / 0.00055; q8_0 7.96 / 6.234 / 0.00136; q6_K 6.14 / 6.253 / 0.00545; q5_K_M 5.33 / 6.289 / 0.0108; q4_K_M(imatrix 없음) 4.58 / 6.407 / 0.0313; q4_K_M(imatrix WT 10m) 4.58 / 6.383 / 0.0282; q3_K_M 3.74 / 6.888 / 0.102; iq3_XXS(imatrix) 3.05 / 7.458 / 0.184; q2_K 2.96 / 9.752 / 0.445; iq2_XXS(imatrix) 2.24 / 14.09 / 0.812; iq1_S 1.88 / 63.2 / 2.29 — [llama.cpp tools/perplexity README](https://raw.githubusercontent.com/ggml-org/llama.cpp/HEAD/tools/perplexity/README.md)
- 같은 문서의 "Same top p"(양자화판과 FP16의 맨 위 토큰이 같은 비율): Llama 3 8B q8_0 97.67%, q6_K 96.03%, q4_K_M 91.90%, q2_K 71.14%. Llama 2 7B는 q4_K_M 94.67%, q2_K 85.58%로, 더 많이 학습된 Llama 3이 같은 형식에서 더 많이 흔들린다 — [llama.cpp tools/perplexity README](https://raw.githubusercontent.com/ggml-org/llama.cpp/HEAD/tools/perplexity/README.md)
- 같은 문서: KLD 0은 원본과 같은 분포, 수치는 다른 프로젝트와 직접 비교할 수 없다. imatrix용 Wikitext 토큰 양을 늘려도 일관된 이득은 없었다 — [llama.cpp tools/perplexity README](https://raw.githubusercontent.com/ggml-org/llama.cpp/HEAD/tools/perplexity/README.md)
- Llama-3.1-8B-Instruct GGUF 평가(arXiv 2601.14277, Intel Xeon CPU): 평균 점수(F16 69.47) 대비 Q8_0 손실 약 0.09%, Q6_K 0.35%, Q5_K_M 0.16%, Q4_K_M 0.46%, Q3_K_M 2.02%. 크기 F16 15317 MiB → Q4_K_M 4685 MiB → Q3_K_M 3825 MiB. GSM8K는 F16 77.63, Q4_K_M 77.41, Q3_K_M 73.16. 저자 결론: "3비트에서 손실이 급해진다", 4~5비트 K-quant를 기본으로 권함, 비트 수만이 아니라 형식 설계도 중요(Q5_K_S가 PPL은 비슷한데 GSM8K에서 벌어짐) — [arXiv 2601.14277](https://arxiv.org/html/2601.14277v1)
- Qwen3 양자화 실증 연구(arXiv 2505.02214, 2025-05)[2025]: per-channel 양자화 MMLU(5-shot), FP16 → AWQ 4비트 / AWQ 3비트: 4B 69.7 → 66.0 / 43.9, 8B 74.7 → 71.9 / 52.2, 14B 78.5 → 76.3 / 67.1, 32B 81.2 → 79.9 / 70.0. 4비트 하락(AWQ/GPTQ): 4B −3.7/−3.9, 8B −2.8/−3.1, 14B −2.2/−2.6, 32B −1.3/−2.1. 3비트 AWQ 하락: 4B −25.8, 8B −22.5, 14B −11.4, 32B −11.2. 2비트는 모든 크기가 MMLU 약 24~25(무작위 수준) — [arXiv 2505.02214](https://arxiv.org/html/2505.02214v1)
- 같은 논문의 저자 진술: "Qwen3는 3비트 이하 양자화에서 더 뚜렷한 성능 저하를 보인다"(LLaMA3 대비), 원인으로 사전학습이 더 철저해 파라미터 여유(redundancy)가 적은 점을 든다. 큰 파라미터 공간이 양자화 잡음을 더 잘 견딘다고 적는다. 단, 본문 수치(8B 4비트 69.3, 0.6B 약 10% 하락)가 표 2와 맞지 않는 곳이 있다. 이 논문의 방법은 RTN/GPTQ/AWQ이고 GGUF K-quant가 아니다 — [arXiv 2505.02214](https://arxiv.org/html/2505.02214v1)
- 저널판: Visual Intelligence 2026, vol. 4, article 11 — [SciOpen](https://www.sciopen.com/article/10.1007/s44267-026-00114-4)
- Unsloth Qwen3.5 GGUF 벤치마크(2026, 표의 모델은 그림 설명상 35B-A3B로 보임, Wiki가 아닌 긴 채팅·도구호출 imatrix): Unsloth 판 평균 KLD / 크기 — Q4_K_XL 0.0137 / 19.17 GB, Q4_K_M 0.0192 / 18.49 GB, Q3_K_M 0.0324 / 15.54 GB, IQ3_XXS 0.0501 / 13.12 GB, Q2_K_XL 0.097 / 12.04 GB, IQ2_XXS 0.1846 / 9.09 GB. 같은 형식이라도 제작자별 차이가 큼(bartowski IQ3_XXS 0.0851, IQ2_XXS 0.3457) — [Unsloth Qwen3.5 GGUF benchmarks](https://unsloth.ai/docs/models/qwen3.5/gguf-benchmarks)
- 같은 페이지: 하이브리드 구조에서 attn_* 텐서가 특히 민감하므로 높은 정밀도로 두는 것이 좋고, ssm_out(선형 어텐션/Mamba 계열 층)은 크게 양자화하면 KLD가 "급격히" 늘지만 디스크 절약은 작다. imatrix는 낮은 비트에서 특히 KLD·PPL을 줄인다. I-quant(IQ 계열)는 추론이 약 5~10% 느리다(같은 페이지의 tg128: q4_k 90.38 tok/s, iq3_xxs 85.68 tok/s). PPL/KLD는 보정 데이터에 크게 좌우되어 실제 과제 점수와 어긋날 수 있다(MiniMax 예: KLD·PPL이 나쁜 IQ2_XXS가 IQ3_S보다 LiveCodeBench·MMLU Pro에서 앞섬) — [Unsloth Qwen3.5 GGUF benchmarks](https://unsloth.ai/docs/models/qwen3.5/gguf-benchmarks)
- Kaitchup(Benjamin Marie, 2026-03-10), llama.cpp로 Qwen3.5 9B·27B·35B·397B GGUF 평가, GH200: 결론 "Q2는 피하라", Q3는 메모리가 강제할 때만("Q3도 늘 충분하지는 않다"), "Q4는 전반적으로 매우 안전". 397B가 다른 크기보다 훨씬 강건. 크기별 표본 수가 달라 크기 간 비교는 불가하다고 저자가 밝힘. 정확한 수치는 그림에만 있어 확인하지 못함 — [The Kaitchup: Summary of Qwen3.5 GGUF evaluations](https://kaitchup.substack.com/p/summary-of-qwen35-gguf-evaluations)
- Gemma 3 QAT(Google, 2025-04-18)[2025]: Q4_0으로 양자화할 때 PPL 하락을 54% 줄였다(llama.cpp perplexity 평가). 약 5,000 스텝, 비양자화 체크포인트의 확률을 목표로 학습. 가중치 메모리 BF16 → int4: 27B 54 → 14.1 GB, 12B 24 → 6.6 GB, 4B 8 → 2.6 GB, 1B 2 → 0.5 GB(가중치만, KV 캐시 별도). Q4_0 GGUF 공개 — [Google Developers Blog](https://developers.googleblog.com/en/gemma-3-quantized-aware-trained-state-of-the-art-ai-to-consumer-gpus/)
- 위 54% 수치는 Google 자체 평가이며 갱신된 벤치마크 결과는 내지 않았다는 보도 — [The Decoder](https://the-decoder.com/?p=22999)
- Gemma 4 QAT(2026-06-05): 모든 모델에 Q4_0 QAT 체크포인트, E2B/E4B용 모바일 형식은 토큰 생성 부분을 2비트로 하고 핵심 층은 높은 정밀도로 둠, E2B 약 1 GB. QAT가 PTQ보다 품질이 높다고만 하고 수치는 없음. MTP QAT 체크포인트도 언급 — [Google blog: QAT for Gemma 4](https://blog.google/innovation-and-ai/technology/developers-tools/quantization-aware-training-gemma-4/)
- 2~3비트 QAT를 Qwen3-0.6B·Qwen3-4B에 적용한 체계적 연구가 있다(내용은 읽지 않음) — [arXiv 2601.14888](https://arxiv.org/pdf/2601.14888)

### Inferences
- 크기 추정: llama.cpp 표의 Llama-3-8B 비율(Q4_K_M 4.58 GiB 대비 Q3_K_M 0.82배, IQ3_XXS 0.67배, Q2_K 0.65배, IQ2_XXS 0.49배)을 9B 5.7 GB에 그대로 대면 Q3_K_M 약 4.7 GB, IQ3_XXS 약 3.8 GB, IQ2_XXS 약 2.8 GB다. 다만 Qwen3.5-9B는 어휘 248,320개 × 은닉 4096이고 입력 임베딩과 출력층이 묶여 있지 않아(`tie_word_embeddings: false`) 두 행렬만 약 20.3억 파라미터다([config.json](https://huggingface.co/Qwen/Qwen3.5-9B/raw/main/config.json)). 이 부분은 낮은 비트 형식에서도 보통 더 높은 정밀도로 남으므로 실제 절약은 위 추정보다 작을 수 있다.
- 이 과제는 온도 0에서 명령 이름 토큰 하나의 argmax가 결정을 정한다. 그래서 PPL보다 "Same top p"와 KLD가 더 가까운 지표다. Llama-3-8B에서 Q4_K_M도 토큰의 약 8%가 FP16과 argmax가 다르고, Q3_K_M은 KLD가 Q4_K_M의 약 3배, IQ3_XXS는 약 6배다. 이 프로젝트가 이미 본 "갈린 판은 선호가 약한 판"이라는 성질과 겹치면, 비트를 내릴수록 순서 편향과 섞인 근소한 선택이 더 많이 바뀔 것으로 본다.
- 같은 메모리 예산이라면 "작은 모델 4비트"가 "큰 모델 3비트"보다 낫다는 신호가 있다: Qwen3 표에서 4B AWQ 4비트 MMLU 66.0이 8B AWQ 3비트 52.2보다 훨씬 높다(방법은 GGUF가 아님).
- Qwen3.5에 대한 Google식 QAT 공개판은 찾지 못했다. QAT 이득을 쓰려면 Gemma 계열로 바꿔야 하므로 모델 성향이 바뀌고 재측정이 필요하다.
- 하이브리드 구조 권고(attn_*, ssm_out을 높게 유지)를 따르는 Unsloth "UD" 판이나 imatrix 판이 같은 크기의 일반 판보다 유리할 수 있으나, 보정 데이터가 이 과제(JSON 판 읽기)와 다르면 이득이 그대로 오지 않을 수 있다.

### Gaps
- Qwen3.5-9B·4B의 형식별 KLD·정확도 표를 글자로 공개한 자료를 찾지 못했다(Kaitchup은 그림과 유료 부분, Unsloth 표는 35B-A3B로 보임).
- Qwen 공식 양자화 공개판(Qwen 자체 GGUF/AWQ/GPTQ)이 Qwen3.5 9B·4B에 있는지, 그 품질 수치는 확인하지 못했다.
- 양자화가 선택지 순서 편향(selection bias)을 키우는지 줄이는지 직접 잰 연구는 찾지 못했다(일반적인 위치 편향 연구만 있음: [arXiv 2511.21709](https://arxiv.org/pdf/2511.21709), [SCOPE arXiv 2507.18182](https://arxiv.org/html/2507.18182v1)).

## 2. KV 캐시 메모리: 7.9 GB 중 컨텍스트/KV 몫, 짧은 컨텍스트, KV 양자화(q8_0/q4_0), flash attention

### Takeaway
Qwen3.5-9B는 32층 중 8층만 전체 어텐션(KV 헤드 4개 × 차원 256)이고 나머지 24층은 고정 크기 상태를 쓰는 Gated DeltaNet이라, f16 KV 캐시가 토큰당 약 32 KiB(추정)로 작다. 컨텍스트가 수천~8K이면 KV는 0.1~0.3 GB 수준이라, 5.7 GB 파일과 7.9 GB 실행 메모리의 차이(약 2.2 GB) 대부분은 KV가 아닐 가능성이 높다. 컨텍스트를 아주 크게 잡지 않았다면 KV 양자화로 얻는 것은 작다.

### Cited Findings
- Qwen3.5-9B 구조: 32층, 8 × (3 × (Gated DeltaNet → FFN) → 1 × (Gated Attention → FFN)). Gated DeltaNet: V 헤드 32, QK 헤드 16, 헤드 차원 128. Gated Attention: Q 헤드 16, KV 헤드 4, 헤드 차원 256. 기본 컨텍스트 262,144, 확장 1,010,000 — [Hugging Face Qwen/Qwen3.5-9B 모델 카드](https://huggingface.co/Qwen/Qwen3.5-9B)
- config.json: vocab_size 248320, hidden_size 4096, full_attention_interval 4(전체 어텐션은 4·8·…·32층), num_key_value_heads 4, head_dim 256, linear_num_value_heads 32, linear_key/value_head_dim 128, linear_conv_kernel_dim 4, intermediate_size 12288, tie_word_embeddings false, max_position_embeddings 262144, mtp_num_hidden_layers 1, 시각 인코더 depth 27·hidden 1152 — [config.json](https://huggingface.co/Qwen/Qwen3.5-9B/raw/main/config.json)
- llama.cpp 이슈 #21385(사용자 1명, RTX 3060 12GB, Qwen3.5-9B): KV q4_0과 f16의 출력이 토큰 단위로 같았다(BLEU 1.000, n=50). 생성 속도 f16 48.2 → q4_0 47.0 tok/s(−2.4%, 짧은 대화), 긴 대화 −0.1%. 작성자는 전체 어텐션 층이 적어서라고 설명. q4_0으로 128K, f16으로 32K를 비교했다고 적음. 메인테이너 답 없이 "not planned"로 닫힘 — [llama.cpp issue #21385](https://github.com/ggml-org/llama.cpp/issues/21385)
- 같은 이슈의 반대 자료: 다른 사용자가 Qwen3.6-35B-A3B(Q4_K_M, RTX 3090)에서 KV q4_0/q4_0의 궤적 지표가 q8_0/q8_0 기준 100 대비 65.70, 기준 궤적을 지킨 실행이 53%였다고 보고 — [llama.cpp issue #21385](https://github.com/ggml-org/llama.cpp/issues/21385)
- 커뮤니티 글(일화성): KV q8_0은 캐시를 약 절반으로 줄이고 대부분 모델에서 PPL 변화가 약 0.1% 아래, K·V 모두 q4_0은 실제 저하가 보여 K와 V를 다르게 섞는 쪽이 실용적이라고 함 — [DEV Community: KV cache quantization on Qwen 3.5](https://dev.to/kenimo49/kv-cache-quantization-i-stretched-qwen-35bs-context-8x-on-12gb-vram-2o8j)
- FlashAttention은 어텐션 계산을 빠르게 하지만 KV 캐시 자체를 줄이지는 않는다는 설명 — [DEV Community: KV cache quantization on Qwen 3.5](https://dev.to/kenimo49/kv-cache-quantization-i-stretched-qwen-35bs-context-8x-on-12gb-vram-2o8j)
- Gemma 3 QAT 글: 표의 VRAM은 가중치만이고, 실행에는 컨텍스트 길이에 따른 KV 캐시 VRAM이 더 든다 — [Google Developers Blog](https://developers.googleblog.com/en/gemma-3-quantized-aware-trained-state-of-the-art-ai-to-consumer-gpus/)

### Inferences
- KV 크기 계산(config 기준, 추정): 전체 어텐션 8층 × K·V 2 × KV 헤드 4 × 256 × 2바이트(f16) = 토큰당 32 KiB. 4,096 토큰 128 MiB, 8,192 토큰 256 MiB, 32,768 토큰 1 GiB, 262,144 토큰(모델 기본값 전체) 8 GiB. q8_0(32값당 34바이트)이면 약 17 KiB/토큰, q4_0(32값당 18바이트)이면 약 9 KiB/토큰.
- Gated DeltaNet 상태(추정): 24층 × V 헤드 32 × 128 × 128 × 4바이트(f32로 가정) ≈ 48 MiB, 컨텍스트와 무관한 고정값. 합성곱 상태는 수 MB.
- 따라서 컨텍스트가 8K 이하라면 7.9 GB − 5.7 GB ≈ 2.2 GB의 대부분은 KV가 아니라 (a) llama.cpp 계산 버퍼(어휘가 248K로 커서 로짓 버퍼가 큼 — 예: 마이크로배치 512 × 248,320 × 4바이트 ≈ 485 MiB, 실제 예약 방식은 확인 안 함), (b) CUDA 컨텍스트·드라이버 몫, (c) 시각 인코더(mmproj)를 함께 올렸다면 그 무게일 것으로 본다. 반대로 LLM for Unity가 컨텍스트를 수만 토큰으로 잡았다면 KV가 GB 단위가 된다. 실제 내역은 llama.cpp 시작 로그의 KV 버퍼·재귀 상태 버퍼·계산 버퍼 줄을 읽으면 나뉜다.
- 이 과제에 필요한 컨텍스트는 "프롬프트 수천 + 답 90토큰"이므로, 컨텍스트를 그 길이(예: 4K~8K)로 맞추는 것이 가장 싸고 품질 위험이 없는 절약이다. KV 양자화는 이 모델에서 절약이 수십~백여 MiB에 그치고, 위 이슈처럼 Qwen3.5-9B에서는 출력이 같았다는 보고가 있지만 표본이 작다.
- 계산 버퍼는 마이크로배치 크기(n_ubatch)와 어휘 크기에 비례하므로, 마이크로배치를 줄이면 VRAM이 줄고 프롬프트 처리 속도가 내려가는 맞교환이 있을 것이다(이 노트에서 측정 자료는 찾지 못함).

### Gaps
- 7.9 GB의 실제 내역(KV·재귀 상태·계산 버퍼·mmproj)을 밝힌 자료는 없다. 프로젝트 로그로 직접 확인해야 한다.
- LLM for Unity의 기본 컨텍스트 크기와 n_ubatch 값은 확인하지 못했다.
- llama.cpp에서 V 캐시 양자화와 flash attention의 의존 관계, flash attention이 하이브리드(Gated DeltaNet) 모델에서 주는 메모리 이득을 다룬 1차 자료를 이번에 확인하지 못했다.
- Kaitchup의 Qwen3.5 KV 캐시 절은 유료라 읽지 못했다.

## 3. 같은 과제에 더 작은 모델: Qwen3/Qwen3.5 1.7B~4B, Gemma 3 4B, Phi-4-mini, Llama 3.2 3B, NVIDIA Nemotron/Minitron

### Takeaway
Qwen3.5 안에서는 4B가 9B에 가장 가깝고(독립 지수 27 대 32) 2B는 크게 처진다(16). NVIDIA ACE도 게임 기기 내 실행용으로 Qwen3.5 4B Q4_K_M과 Nemotron 3 Nano 4B/9B를 내놓고 있다. 다만 일반 벤치마크 차이가 이 좁은 결정 과제의 차이를 예측하지는 못하므로, 프로젝트의 4B·9B 실측이 기준이다.

### Cited Findings
- Qwen3.5 소형 시리즈: 2026-03-02 공개, 0.8B·2B·4B·9B 밀집 모델, Apache 2.0, 262K 컨텍스트. Artificial Analysis Intelligence Index(추론 모드): 9B 32, 4B 27, 2B 16, 0.8B 9. 9B·4B가 10B 미만 모델 중 각 크기에서 최고. AA-Omniscience 환각률 4B·9B 80~82%. 지수 측정에 쓴 출력 토큰: 9B 약 2.6억, 4B 약 2.4억, 2B 약 3.9억 — [Artificial Analysis: Qwen3.5 small models](https://artificialanalysis.ai/articles/qwen3-5-small-models)
- Qwen3(2025) FP16 MMLU 5-shot: 1.7B 60.0, 4B 69.7, 8B 74.7, 14B 78.5 — [arXiv 2505.02214](https://arxiv.org/html/2505.02214v1)
- NVIDIA ACE 게임용 페이지(날짜 표시 없음, 2026-12 열람): 기기 내 언어 모델로 Nemotron 3 Nano 9B·4B(9B는 Q4_K_M GGUF, "VRAM 사용량 최소"라고만 함), Qwen 3.5 Instruct 4B(Q4_K_M GGUF), Nemotron 3.5 Bolt(파일명상 E4B, 4 GB, Q4_K_M)를 나열. 게임 사례로 PUBG 동료 캐릭터, MIR5의 플레이어 전술을 배우는 보스, inZOI 에이전트 등. NVIGI 플러그인이 그래픽 작업과 AI 추론을 함께 스케줄한다고 하나 세부·VRAM 예산·프레임 영향 수치는 없음 — [NVIDIA ACE for Games](https://developer.nvidia.com/ace-for-games)
- Nemotron-4 4B Instruct(2024-08 Gamescom)[2024]: Nemotron-4 15B에서 증류, 가지치기·증류·INT4 양자화로 기기 내 추론에 최적화, Mecha BREAK에서 첫 시연 — [NVIDIA Blog](https://blogs.nvidia.com/blog/ai-decoded-gamescom-ace-nemotron-instruct), [NVIDIA Technical Blog](https://developer.nvidia.com/blog/deploy-the-first-on-device-small-language-model-for-improved-game-character-roleplay)
- 같은 모델이 VRAM 2 GB만 쓴다는 2차 보도(한 NPC에만 적용된 개념 증명 수준이라고 평) — [Tom's Hardware](https://tomshardware.com/tech-industry/artificial-intelligence/nvidias-first-ai-npc-debuts-in-mecha-break-minitron-4b-model-only-requires-2gb-of-vram)
- Minitron(가지치기 + 증류)[2024]: 처음부터 학습할 때보다 학습 토큰을 최대 40배 덜 쓰고, 처음부터 학습한 같은 크기보다 MMLU가 최대 16% 높다 — [arXiv 2407.14679](https://arxiv.org/html/2407.14679v1)
- Llama-3.1-Minitron-4B[2024]: 교사(Llama 3.1 8B) 대비 평균 속도 향상 깊이 가지치기판 2.7배, 너비 가지치기판 1.8배. MMLU(5-shot)는 깊이판 약 61.2, 너비판 약 59.9, 교사 69.4로 읽히나 표 텍스트가 평탄화되어 열 정렬 확인이 필요 — [arXiv 2408.11796](https://arxiv.org/html/2408.11796v3), [NVIDIA Technical Blog: prune and distill Llama 3.1 8B](https://developer.nvidia.com/blog/how-to-prune-and-distill-llama-3-1-8b-to-an-nvidia-llama-3-1-minitron-4b-model)
- Gemma 3 4B QAT int4 가중치 2.6 GB — [Google Developers Blog](https://developers.googleblog.com/en/gemma-3-quantized-aware-trained-state-of-the-art-ai-to-consumer-gpus/)

### Inferences
- 9B를 대신할 후보로는 같은 계열·같은 토크나이저·같은 프롬프트를 그대로 쓸 수 있는 Qwen3.5 4B가 가장 싸게 시험할 수 있다(이미 프로젝트에 있음). 일반 지수에서 4B는 9B의 약 84%(27/32), 2B는 50%다.
- Minitron 계열 수치(가지치기 4B가 교사 8B보다 MMLU 약 8~9점 낮음)는 "8B → 4B로 줄이면 일반 능력이 꽤 빠진다"는 점에서 Qwen3 4B 대 8B 차(5점)와 비슷한 크기다.
- NVIDIA가 게임용 기기 내 모델로 4B Q4_K_M급을 기본으로 내세우는 점은, 게임과 GPU를 나눠 쓰는 상황에서 업계가 잡는 크기 선이 4B 근처라는 정황이다(정확한 VRAM 예산은 공개 안 됨).

### Gaps
- Phi-4-mini, Llama 3.2 3B, Gemma 3 4B를 Qwen3.5 4B·9B와 같은 조건에서 비교한 결정·추론 벤치마크는 이번에 찾지 않았다/찾지 못했다.
- Nemotron 3 Nano 4B/9B, Nemotron 3.5 Bolt의 모델 카드 수치(파라미터, VRAM, 벤치마크)는 확인하지 못했다.
- 일반 벤치마크와 "다섯 명령 중 하나 고르기" 품질의 관계를 보인 자료는 없다.

## 4. 과제 전용 미세조정·증류(LoRA/QLoRA, 큰 모델이나 규칙 엔진이 붙인 정답): 작은 모델이 큰 범용 모델을 따라잡거나 넘는가, 게임·구조화 결정 사례, 비용과 데이터 양

### Takeaway
좁은 과제에서는 LoRA로 조정한 4~8B 모델이 범용 대형 모델과 같거나 앞선다는 자료가 꾸준히 있고, 1만 건대의 기록된 결정으로 8B가 0.91 일치, 4B가 0.86 일치를 낸 2026년 사례가 이 과제와 가장 닮았다. 선택지 순서 편향을 LoRA로 줄이는 연구도 있다. 게임 결정에서 "작은 조정 모델이 큰 모델을 이겼다"는 깔끔한 대조 실험은 찾지 못했다.

### Cited Findings
- "Iterate on an LLM, Serve on an SLM"(arXiv 2610.14576, NeurIPS 2026): 프런티어 모델로 프롬프트를 다듬어 실제 운영 결정을 기록한 뒤 그 기록으로 작은 모델을 SFT. 재택돌봄 일정의 예/아니오 안전 결정. LoRA Qwen3-8B를 기록 결정 11.6k건으로 학습해 기록과 0.913 일치, 교사 모델(GPT-5.4-nano)이 같은 입력을 다시 돌렸을 때 자기 일치는 0.727. 조정한 Qwen3-4B는 0.863. 조정 안 한 8B는 23%가 형식 오류. 작은 모델의 중앙값 지연이 약 2.5배 낮음. 학습률 1e-4 고정, 약 3회 반복(총 약 10억 토큰이라는 2차 요약이 있으나 원문 확인 안 함). 주의: 지표는 "기록과의 일치"이지 정답률이 아님 — [arXiv 2610.14576](https://arxiv.org/pdf/2610.14576), [NeurIPS 2026](https://neurips.cc/virtual/2026/160045)
- LoRA Land(Predibase, 2024-04)[2024]: 10개 기반 모델 × 31개 과제 = 310개 모델. 4비트 LoRA 조정 모델이 기반 모델보다 평균 34점, GPT-4보다 평균 10점 높음. Mistral-7B·Zephyr-7B가 가장 좋음. A100 80GB 한 장에 LoRA 25개를 함께 서빙. 판매사 자체 보고서이고 자체 과제·프롬프트 기준 — [arXiv 2405.00732](https://arxiv.org/abs/2405.00732)
- 선택 편향 정량화·완화: 순열 기반 편향 지표와 옮겨 쓸 수 있는 LoRA 미세조정으로 MCQ 선택 편향을 줄이는 방법 제안, 순열 다수결은 효과적이나 계산이 비쌈 — [arXiv 2511.21709](https://arxiv.org/pdf/2511.21709)
- 게임 사례: SC-Phi2는 Phi-2를 LoRA(파라미터 약 4%)로 스타크래프트 II 거시 운영에 맞춰 GPU 한 장으로 학습 — [arXiv 2409.18989](https://www.arxiv.org/pdf/2409.18989). SmallPlan은 GPT-4o 교사로 작은 모델을 LoRA SFT해 경로 계획 — [arXiv 2505.00831](https://arxiv.org/pdf/2505.00831). 게임 코드 월드모델 생성을 Qwen2.5-3B에 SFT+GRPO로 증류(같은 벤치마크에서 GPT-4o 66.7%; 작은 모델이 넘었는지는 확인 못함) — [arXiv 2605.24375](https://arxiv.org/pdf/2605.24375)
- 도구 호출에서 조정한 작은 모델이 ToolBench 통과율 77.55%로 ChatGPT-CoT 26.00%를 넘었다는 보고 — [arXiv 2512.15943](https://arxiv.org/pdf/2512.15943v2)
- 작은 모델의 이점은 일반적 우위가 아니라 과제 전용 학습에서 온다는 해설 — [O'Reilly Radar: When smaller models win](https://www.oreilly.com/radar/when-smaller-models-win/)

### Inferences
- 이 프로젝트에는 정답을 붙일 원천이 이미 둘 있다: 규칙 AI(결정적, 값쌈)와 9B/27B LLM. 규칙 AI 정답으로 학습하면 작은 모델은 사실상 규칙 AI를 흉내 내게 되어 "LLM만의 성격"이라는 연구 목적과 부딪힐 수 있다. 큰 LLM 정답으로 학습하면 큰 모델의 순서 편향까지 물려받을 수 있으므로, 학습 데이터에서 선택지 순서를 섞어(같은 판의 여러 순열에 같은 정답) 편향을 지우는 방식이 위 2511.21709의 방향과 맞는다.
- 결정 하나당 출력이 90토큰이고 형식이 고정이라 SFT 신호가 분명하다. 2610.14576의 규모(1만 건대)가 하나의 기준점이 된다.
- 조정한 4B가 9B를 대신하면 파일 2.7 GB로 약 3 GB를 줄일 수 있다. LoRA 어댑터를 따로 싣는 방식(기반 모델 + 어댑터)과 병합 후 GGUF로 바꾸는 방식 중 어느 쪽을 LLM for Unity가 지원하는지는 확인이 필요하다.

### Gaps
- Qwen3.5(Gated DeltaNet 하이브리드)에서 QLoRA 학습의 실제 VRAM·시간·도구 지원(예: 소비자 GPU 한 장) 수치를 확인하지 못했다.
- 게임 전술 결정에서 "조정한 작은 모델 대 범용 큰 모델"을 같은 판으로 비교한 1차 자료는 찾지 못했다.
- 이 과제에 필요한 최소 예제 수는 자료가 없다(과제마다 다름).

## 5. 가지치기(구조적 가지치기, Minitron)와 작은 초안 모델로 하는 추측 디코딩: 소비자 GPU에서의 메모리·속도 맞교환

### Takeaway
구조적 가지치기는 증류 재학습이 따라와야 품질이 돌아오므로 학생 프로젝트가 직접 하기는 무겁고, 이미 가지치기된 공개판(Nemotron/Minitron)을 쓰는 것이 현실적이다. 추측 디코딩은 초안 모델만큼 메모리를 더 쓰고 생성 단계만 빠르게 하므로 "크기 줄이기" 목표와 반대이며, 8 GB GPU 실험에서는 모든 설정이 기준보다 느렸다는 보고가 있다.

### Cited Findings
- Minitron: 처음부터 학습 대비 학습 토큰 최대 40배 절감, 같은 크기 처음부터 학습 대비 MMLU 최대 16% 향상(가지치기 후 증류 재학습이 필요한 방식) — [arXiv 2407.14679](https://arxiv.org/html/2407.14679v1)
- Llama-3.1-Minitron-4B: 교사 8B 대비 깊이판 2.7배, 너비판 1.8배 평균 속도 향상 — [arXiv 2408.11796](https://arxiv.org/html/2408.11796v3)
- 8 GB RTX 4060 노트북에서 Qwen3.5-27B 추측 디코딩: 초안 0.8B·4B·9B 모두 기준보다 느림. "큰 초안은 GPU 층을 굶기고, 작은 초안은 수락률을 굶긴다" — [DEV Community: speculative decoding on RTX 4060 8GB](https://dev.to/plasmon_imp/i-tried-speculative-decoding-on-rtx-4060-8gb-every-config-was-slower-than-baseline-1133)
- 16 GB RTX 4080에서 llama.cpp 내장 MTP 초안은 Qwen 3.6 27B(밀집)에는 이득, 35B MoE에는 손해 — [DEV Community: Qwen 3.6 MTP vs standard on 16GB](https://dev.to/rosgluk/qwen-36-27b-and-35b-mtp-vs-standard-on-16gb-gpu-42jd)
- 초안 4B를 0.6B로 바꿔 OOM을 없앤 사례 — [DEV Community](https://dev.to/niclydon/i-fixed-my-llm-oom-crashes-by-shrinking-the-draft-model-speculative-decoding-on-real-hardware-1afb)
- 초안과 본 모델은 같은 계열이어야 함 — [Micro Center](https://www.microcenter.com/site/mc-news/article/speculative-decoding-local-ai.aspx?storeid=045)
- 오프로딩 기반 SubSpec: 8 GB VRAM 제한에서 Qwen2.5 7B MT-Bench 9.1배 속도 향상(학술, 일반 llama.cpp 설정과 다름) — [arXiv 2509.18344](https://arxiv.org/pdf/2509.18344v1)
- llama.cpp 추측 디코딩 문서 — [llama.cpp docs/speculative.md](https://raw.githubusercontent.com/ggml-org/llama.cpp/master/docs/speculative.md)
- Qwen3.5-9B config에 MTP 층 1개(mtp_num_hidden_layers 1)가 있다 — [config.json](https://huggingface.co/Qwen/Qwen3.5-9B/raw/main/config.json)

### Inferences
- 이 과제의 답은 약 90토큰이라 생성 단계 비중이 작고 프롬프트(수천 토큰) 처리 비중이 크다. 추측 디코딩은 프롬프트 처리를 줄이지 않으므로 이득 상한이 낮다.
- 별도 초안 모델 대신 모델 내장 MTP 층을 쓰면 추가 메모리가 작지만, LLM for Unity에 들어 있는 llama.cpp 판이 Qwen3.5 MTP 초안과 JSON 문법 제한을 함께 지원하는지는 별도 확인이 필요하다.
- 온도 0 + 추측 디코딩은 원칙적으로 같은 출력을 내야 하지만, GPU 배치 크기 차이로 수치가 미세하게 달라질 수 있어 결정 재현성 확인이 필요하다(1차 자료로 확인 안 함).

### Gaps
- 프롬프트 처리 위주 짧은 출력 과제에서의 추측 디코딩 이득 수치는 찾지 못했다.
- llama.cpp에서 문법(grammar) 제한과 추측 디코딩을 함께 쓸 때의 동작·속도 자료는 찾지 못했다.
- Qwen3.5 계열을 가지치기한 공개판은 찾지 못했다.

## 6. 제한 디코딩(JSON 스키마/문법)과 양자화 품질의 상호작용

### Takeaway
양자화 비트와 제한 디코딩의 상호작용을 따로 잰 연구는 찾지 못했다. 관련 연구는 "제한 디코딩은 형식 오류를 없애지만 작은 모델의 의미 오류(틀린 내용)는 남긴다"는 쪽이므로, 양자화 손실도 깨진 JSON이 아니라 바뀐 선택으로 나타날 것으로 본다.

### Cited Findings
- 제한 디코딩은 작은 LLM의 구조적 실패를 없애지만 규모에 따른 의미 격차는 남는다(1B + 제한 대 3B 비제한 비교) — [arXiv 2609.23742](https://arxiv.org/pdf/2609.23742)
- 제한 때문에 작은 모델이 스키마는 통과하지만 틀린 답을 내는 "constraint tax"를 측정 — [arXiv 2605.26128](https://arxiv.org/pdf/2605.26128)
- 작은 모델일수록 잘못된 출력이 잦고 제한 디코딩 형식(토큰 선택)에 더 민감하다는 보고. 양자화는 지나가듯 언급만 함 — [Lost in Space, arXiv 2502.14969](https://arxiv.org/pdf/2502.14969)
- 제한 디코딩이 약한 모델의 안전망 역할을 한다는 벤치마크 — [arXiv 2603.03306](https://arxiv.org/pdf/2603.03306)
- 조정 안 한 Qwen3-8B는 23%가 형식 오류였다(제한 디코딩 없이) — [arXiv 2610.14576](https://arxiv.org/pdf/2610.14576)

### Inferences
- JSON 스키마가 다섯 명령 이름만 허용하면, 양자화로 확률이 흔들려도 출력은 늘 유효하다. 그래서 낮은 비트의 손실은 "유효하지만 다른 명령"으로 조용히 나타나고, 형식 오류율로는 보이지 않는다. 비트를 내릴 때는 BF16 또는 Q8_0 판을 기준으로 같은 판 묶음에서 선택 일치율(그리고 선택지 순서를 섞은 판에서의 일치율)을 재야 손실이 보인다.
- 스키마의 필드 순서(예: 이유를 먼저 쓰고 명령을 나중에 고르게 하는지)가 결정 토큰 앞의 문맥을 바꾸므로, 양자화 비교 때는 스키마를 고정해야 한다.

### Gaps
- 같은 모델의 Q8/Q4/Q3 판에서 JSON 제한 출력의 정답률을 비교한 1차 자료는 찾지 못했다.
- 양자화가 선택지 순서 편향을 바꾸는지에 대한 자료도 없다(1번 Gaps 참고).
