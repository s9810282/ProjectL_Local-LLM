# 게임 속 LLM의 지연·성능·하드웨어 예산 — 논문과 기술 보고 조사

조사일: 2026-12-15. 표기 규칙:
- **[심사]**: 동료 심사를 거친 학회·학술지. **[프리프린트]**: arXiv 등 심사 전 원고. **[업계]**: 회사 블로그·문서(심사 없음).
- **[요약만]**: 검색 엔진 요약에서만 확인했고 원문을 직접 열어 보지 못한 항목. 숫자를 인용할 때 주의한다.
- 숫자는 가능한 한 측정한 모델·하드웨어와 함께 적었다. 원문에 하드웨어가 없으면 "하드웨어 미기재"라고 적었다.

## 질문 1. LLM과 게임 개관 논문(서베이)은 계산 비용·지연·로컬 배치를 어떤 미해결 문제로 보는가

### Takeaway
두 개관 논문(IEEE Transactions on Games 2024, 2026) 모두 지연을 게임 LLM의 핵심 미해결 문제로 꼽는다. 2026년 매핑 연구에서는 42편 가운데 32편이 실시간성을 걱정하면서도 지연 숫자를 실제로 잰 논문은 7편뿐이었고, 로컬 모델을 쓴 논문은 4편, 비용을 정량화한 논문은 0편이었다.

### Cited Findings
- **Gallotta et al., "Large Language Models and Games: A Survey and Roadmap"** — IEEE Transactions on Games 2024 [심사], DOI 10.1109/TG.2024.3461510, arXiv v5(2024-12-09). — [arXiv](https://arxiv.org/abs/2402.18659v5)
  - 제V절(Limitations)에서 비용을 주류 적용을 막는 한계로 든다. 소비자 하드웨어에서 AAA 게임과 LLM을 동시에 돌리는 것은 계산 요구량 때문에 불가능하다고 쓴다. 클라우드 질의 비용은 반복적으로 들고 미리 추정하기 어렵다고 쓴다. — [arXiv HTML v5](https://arxiv.org/html/2402.18659v5)
  - 같은 절에서 게임은 응답성이 결정적인 분야이고, 어텐션 구조 때문에 응답 시간이 길어 LLM의 실시간 적용은 아직 타당하지 않다고 결론짓는다. 디자인 도구 사례에서 이른바 "실시간" 응답이 약 30초에서 1분 넘게 걸린다고 적는다. — [arXiv HTML v5](https://arxiv.org/html/2402.18659v5)
  - 제VI절(윤리)에서 로컬 모델은 대화가 앱 밖으로 나가지 않는 장점이 있고, 양자화는 VRAM에 올릴 크기를 줄이지만 보통 성능 손실을 낸다고 정리한다. 이 개관은 게임용 지연 수치를 따로 재지 않았고, 기기 내 추론 속도도 보고하지 않는다. — [arXiv HTML v5](https://arxiv.org/html/2402.18659v5)
- **Mian, Bradbury, Guéhéneuc, Petrillo, Politowski, "LLM-based NPCs in Video Games: A Systematic Mapping Study"** — arXiv 2611.05427(2026-11-02), IEEE Transactions on Games 게재 승인 표기(DOI 10.1109/TG.2026.3733302) [심사 승인, 현재 프리프린트로 공개]. 2022-01~2026-02 문헌, 377편 선별 → 42편 분석. — [arXiv HTML](https://arxiv.org/html/2611.05427)
  - 42편 중 32편이 실시간 가능성을 걱정하지만, 지연을 숫자로 보고한 논문은 7편뿐이다. — [arXiv HTML](https://arxiv.org/html/2611.05427)
  - 보고된 클라우드 최상위 모델 응답 시간: GROMIT(GPT-4o, 방탈출) 약 2.6초 ~ Player-Driven Emergence(GPT-4, 게임 루프) 15초. Immersive Tailoring(GPT-4o-mini)은 맞춤 상호작용 7.3초, 표준 5.2초. 대화가 아닌 수치로는 행동 트리 생성 147초, LARM 구현체 추론 580ms가 있다. — [arXiv HTML](https://arxiv.org/html/2611.05427)
  - 완화책 집계: 더 작은 모델로 바꿈 14/42, 로컬 배치 4/42(예: Unity 게임 "Killer on Board"가 로컬 Hermes 3 3B 사용), LoRA 미세조정 12/42(LLaMA-2/3, RWKV). 비용을 정량화한 논문은 없다. — [arXiv HTML](https://arxiv.org/html/2611.05427)
  - 미해결 문제별 언급 수(42편 중): 평가 타당성 33, 환각 26, 실시간 지연 24, 통제 대 창발 23, 세션 간 개인화 22, 장기 기억 19. 상용화 장벽 6가지 중 첫째가 지연이고, Unity·Unreal 어느 쪽에도 표준 LLM 통합 계층이 없다고 지적한다. — [arXiv HTML](https://arxiv.org/html/2611.05427)

### Inferences
- 개관 논문들이 말하는 "지연 문제"는 대부분 클라우드 대형 모델의 대화 지연이다. 로컬 소형 모델로 턴제 게임의 적 AI를 돌린 연구는 매핑 연구의 42편 안에서도 드물다(로컬 4편). 본 프로젝트의 측정(RTX 3060에서 4B 요청당 2~4초)은 이 분야에서 아직 드문 "로컬 실측" 자료에 해당한다.
- 개관 수준에서는 "소비자 하드웨어에서 큰 게임과 LLM 동시 실행 불가"라는 판단이 2024년 기준으로 남아 있다. 다만 이는 AAA 게임 전제이고, 가벼운 턴제 게임에는 그대로 옮길 수 없다(질문 2의 VRAM·GPU 공유 자료 참고).

### Gaps
- 2025~2026년에 나온 다른 게임-LLM 개관(예: 게임 에이전트 개관)은 이번 조사에서 원문을 확인하지 못했다.
- Gallotta 개관 HTML의 뒤쪽 약 46,000자는 읽지 못했다(도구가 앞 100,000자만 읽음). 지연 관련 추가 서술이 있을 수 있다.

## 질문 2. 게임 엔진 안에서 로컬 LLM의 지연·프레임 영향을 소비자 하드웨어로 잰 연구, 그리고 실시간 예산을 맞추려 소형 모델을 쓴 연구

### Takeaway
게임 엔진 안 로컬 LLM의 "응답 지연"을 잰 논문은 몇 편 있다(1B는 요청당 약 0.7~2초, 3B는 10~15초, 7B는 약 5.5초, 모두 하드웨어·런타임이 다름). 그러나 프레임 시간 영향을 직접 잰 게임 연구는 거의 없고, 대신 시스템 논문들이 원인을 보여 준다. GPU는 렌더링과 LLM 커널을 시분할로 돌리므로 프리필(prefill)처럼 GPU를 꽉 채우는 구간에서 게임 FPS가 무너질 수 있다. VRAM이 모자라 게임 자산이 시스템 RAM으로 밀려나면 프레임 시간이 크게 오른다. 상용 사례는 0.5B~2B급 양자화 모델을 "게임이 쓰고 남은 VRAM"에 넣는 방식이다.

### Cited Findings
**엔진 안 로컬 LLM 지연 측정**
- **Munk, Valdivia, Burelli, "High-quality generation of dynamic game content via small language models: A proof of concept"** — FDG '26(2026-08, 코펜하겐) [심사], arXiv 2601.23206v2. Llama 3.2-1B LoRA 미세조정 모델(DefameLM), GGUF, llama.cpp 기반 SDK, 모든 층 GPU 적재. 하드웨어: Ryzen 9 7950X + RTX 3070 8GB. — [arXiv HTML](https://arxiv.org/html/2601.23206)
  - 모델 크기: 16비트 2.48GB, 8비트 1.32GB, 4비트 808MB. 저자들의 기준(2GB 이하)을 16비트는 넘는다. — [arXiv HTML](https://arxiv.org/html/2601.23206)
  - 중앙값: 모델 적재 4비트 1145ms / 8비트 1397ms / 16비트 1782ms. 한 번 생성 전체 678 / 994 / 2784ms. 토큰당 3.6 / 5.1 / 16ms. — [arXiv HTML](https://arxiv.org/html/2601.23206)
  - 성공할 때까지 재시도한 시간(50 프롬프트 × 100 표본): 4비트 중앙값 2.1초(P95 3.4초, 최대 5.1초), 8비트 2.5초(P95 3.9초), 16비트 4.8초(P95 7.5초, 최대 15초). — [arXiv HTML](https://arxiv.org/html/2601.23206)
  - 품질(GPT-4o 판정): 8비트 94.2%, 16비트 92.5%(유의차 없음, p=0.41), 4비트 78%. 저자 결론은 8비트가 실용 선택이라는 것이다. 지연은 짧은 대사·컷신 같은 미리 짠 장면 뒤에 숨기고, 그때 모델을 올리고 내리자고 제안한다. 품질 판정을 로컬에서 하는 것을 남은 핵심 장벽으로 든다. 원문 안에 8비트 추정치가 3.6초와 3.5초로 어긋나게 적혀 있다. — [arXiv HTML](https://arxiv.org/html/2601.23206)
- **Molino, Chia, Bianchi, Chen, Szerlip(Studio Atelico), "GARP: Real-Time Generative Agents on Local Hardware in a Game Engine"** — arXiv 2611.11064v1(2026-11-08) [프리프린트]. Godot 4.6 + Rust GDExtension, Llama 3.2 3B Instruct Q4_K_M, all-MiniLM-L6-v2 임베딩. 측정 하드웨어는 Apple M1 Max(RTX 2060급 PC는 목표로만 언급, 처리량은 재지 않았다고 명시). — [arXiv HTML](https://arxiv.org/html/2611.11064)
  - 3B 모델이 생성 한 번에 약 13초. 스트리밍(SSE, 백그라운드 스레드)으로 첫 토큰은 약 200ms에 오지만 전체 응답은 10~15초. 행동 선택 시 선택지 50개 이상이면 약 20초, 3~8개로 걸러 주면 약 8초. — [arXiv HTML](https://arxiv.org/html/2611.11064)
  - 에이전트 1명이 모의 하루에 채팅 호출 약 130회 + 임베딩 80회. 10명을 13초씩 순차 처리하면 약 4.7시간이 걸린다고 추산한다. — [arXiv HTML](https://arxiv.org/html/2611.11064)
  - 프레임레이트·프레임 시간·VRAM 사용량은 재지 않았다고 한계에 적었다. — [arXiv HTML](https://arxiv.org/html/2611.11064)
- **Braas, Esterle, "Fixed-Persona SLMs with Modular Memory: Scalable NPC Dialogue on Consumer Hardware"** — arXiv 2511.10277(2025-11-13) [프리프린트]. 하드웨어: i7-8700K, RAM 32GB, RTX 2070 Super 8GB. 런타임은 PyTorch/Transformers(llama.cpp 아님). — [arXiv HTML](https://arxiv.org/html/2511.10277v1)
  - 평균 응답 지연: DistilGPT-2 약 0.8초(VRAM 약 130MB), TinyLlama-1.1B 1.91초(VRAM 약 807MB), Mistral-7B 5.49초(첫 토큰 0.11초, VRAM 약 4.2GB), AutoGPTQ 양자화 Mistral-7B 34.58초(첫 토큰 0.70초). — [arXiv HTML](https://arxiv.org/html/2511.10277v1)
  - 저자 결론: 1.1B는 2초 미만이라 가리기 없이 쓸 수 있는 "균형안", 7B는 글자를 조금씩 찍어 보여 주기·TTS로 지연을 가리면 중요 NPC에 쓸 만함, 양자화판은 지연 때문에 실시간에 부적합. 프레임레이트는 재지 않았다. — [arXiv HTML](https://arxiv.org/html/2511.10277v1)

**GPU 공유와 프레임 영향(시스템 논문)**
- **Chen et al., HeteroInfer, "Characterizing Mobile SoC for Accelerating Heterogeneous LLM Inference"** — SOSP '25(2025-10, 서울) [심사]. Snapdragon 8 Gen 3, Llama-8B, 프롬프트 256토큰, 게임은 League of Legends: Wild Rift(기본 그래픽). — [arXiv HTML](https://arxiv.org/html/2501.14794v2)
  - LLM을 GPU에만 돌리면 프리필 동안 게임 FPS가 0으로 떨어지고, 디코딩 동안은 46 FPS로 유지됐다. 원인은 LLM의 OpenCL 커널이 GPU 제출 큐를 꽉 채워 렌더링이 프레임 예산 안에 끝나지 못하기 때문이라고 설명한다. 디코딩은 GPU 부하가 가벼워 하락이 작다. — [arXiv HTML](https://arxiv.org/html/2501.14794v2)
  - 일을 NPU와 나눠 GPU에는 작은 몫만 보내는 방식(Hetero-tensor)은 FPS에 영향이 없었고, 대가로 프리필 2.2%, 디코딩 17.7% 느려졌다. — [arXiv HTML](https://arxiv.org/html/2501.14794v2)
- **Ukarande, Shekhar, Blackstein, Rangan(NVIDIA), "Efficient, VRAM-Constrained xLM Inference on Clients"** — MLSys 2026 [심사], arXiv 2604.26334. llama.cpp 위에 구현. — [arXiv HTML](https://arxiv.org/html/2604.26334); [MLSys 2026](https://mlsys.org/virtual/2026/oral/3802)
  - 동시 실행 실험: Qwen3-30B-A3B q4(디스크 16.4GB)와 Cyberpunk 2077(DX12)을 12GB VRAM GPU(1080p)와 RTX 5070 Ti 16GB(4K)에서 함께 돌렸다. LLM에 VRAM을 많이 줄수록 게임 자산이 VRAM에 다 못 들어가 시스템 RAM으로 넘치고, 그러면 게임 프레임 시간이 오르며, 느린 그래픽 호출의 선점이 나빠 LLM도 GPU 시간을 못 받아 초당 토큰이 떨어진다. 둘이 VRAM은 나눠 쓰지만 GPU 연산은 시분할이라 커널이 동시에 돌지 않는다고 명시한다. FPS와 TPS가 모두 높은 VRAM 예산의 "최적점"이 있다고 보고한다. 구체 프레임 시간 수치는 그림에만 있고 본문에는 없다. — [arXiv HTML](https://arxiv.org/html/2604.26334)
  - 일반 성과(RTX 5090 32GB): 첫 토큰 평균 2배(최대 6.7배), 초당 토큰 평균 3.7배(최대 30배) 빨라짐. 한 VLM의 VRAM 요구를 최대 10배(20GB → 2GB) 줄임. 출력은 양자화·가지치기 없이 동일하다고 주장. — [arXiv HTML](https://arxiv.org/html/2604.26334)
- **OSDI '26 논문(SERENO로 요약됨)** [심사][요약만] — 백그라운드 LLM 추론이 전경 앱 25개의 끊김(jank) 비율을 합계 153% 늘렸지만, LLM 쪽 프리필·디코딩 처리량은 1.01%·1.64%만 줄었다는 "비대칭 간섭" 보고. 모바일 기기로 보이나 원문 미확인. — [USENIX OSDI '26 PDF](https://www.usenix.org/system/files/osdi26-xin.pdf)

**상용·업계 사례(소형 모델 크기와 VRAM 예산)**
- **NVIDIA 개발자 블로그, "How Krafton Built PUBG Ally..."**(2026-06-25) [업계]. 언어 모델은 Mistral-NeMo-Minitron-2B(2B)를 클라이언트용으로 더 양자화해, PUBG가 쓰고 남은 VRAM에 넣어 전체 VRAM 8GB GPU에서도 돈다고 한다. 구조는 System 1(행동 트리: 이동·조준·즉각 전투를 게임 틱마다, 언어 모델을 기다리지 않음) / System 2(언어 모델: 플레이어 의도·협동·대사, 플레이어 음성이나 게임 사건이 있을 때만 호출). 지연·FPS 수치는 공개하지 않았다. — [NVIDIA Developer Blog](https://developer.nvidia.com/blog/how-krafton-built-pubg-ally-a-co-playable-character-powered-by-nvidia-ace/)
  - 같은 회사의 GeForce 뉴스는 Ally 모델을 Mistral-Nemo-Minitron-8B-128k-instruct라고 적어 개발자 블로그(2B)와 어긋난다 [요약만]. — [GeForce News](https://www.nvidia.com/en-au/geforce/news/nvidia-ace-autonomous-ai-companions-pubg-naraka-bladepoint/)
  - inZOI의 Smart Zoi는 Mistral NeMo Minitron 약 0.5B, GeForce RTX에서만 GPU 가속 [요약만]. — [GeForce News](https://www.nvidia.com/en-us/geforce/news/nvidia-ace-naraka-bladepoint-inzoi-launch-this-month.md)
- **NVIDIA ACE for Games 페이지** [업계]. 기기 내 언어 모델로 Nemotron 3 Nano 9B·4B, Qwen 3.5 Instruct 4B, Nemotron 3.5 Bolt(E4B 표기)를 나열한다. In-Game Inferencing(IGI) SDK는 여러 AI 모델 추론을 복잡한 그래픽 작업 사이에 스케줄링한다고 설명하고, 프로세스 내 C++ 실행과 "CUDA in Graphics" 경로를 제공한다. 지연·VRAM 수치는 없다. — [NVIDIA ACE for Games](https://developer.nvidia.com/ace-for-games)
- **Meta 개발자 문서, Unity Inference Engine** [업계][요약만]. 모델 일부를 프레임마다 나눠 실행해 프레임레이트를 지키는 "Split Over Frames" 옵션과 LLM 채팅용 "Steps Per Frame" 조절을 설명한다. 측정 수치는 없다. — [Meta for Developers](https://developers.meta.com/vr/documentation/unity/unity-ai-unity-inference-engine/)

### Inferences
- 본 프로젝트의 상황(RTX 3060 12GB, 4B/9B 4비트 GGUF, llama.cpp)과 가장 가까운 실측은 FDG '26 논문(RTX 3070 8GB, llama.cpp, GGUF)이다. 1B 4비트 모델 적재만 약 1.1초가 걸렸으므로, 5.7GB짜리 9B의 적재가 한 프레임에 몰리면 긴 멈춤이 생기는 것은 예상 범위다. 논문들은 적재를 컷신·로딩 화면처럼 미리 정한 구간에 두라고 권한다(FDG '26).
- 프레임 저하의 원인은 두 갈래로 나눠 볼 수 있다. (1) GPU 시분할: 렌더링과 LLM 커널이 번갈아 도므로, 특히 프리필(긴 프롬프트를 한꺼번에 처리하는 구간)에 프레임이 밀린다(HeteroInfer). (2) VRAM 부족: 게임과 LLM의 합이 VRAM을 넘으면 게임 자산이 시스템 RAM으로 넘치며 프레임 시간이 크게 오른다(NVIDIA MLSys '26). 12GB에서 9B Q4(약 5.7GB)+KV 캐시+가벼운 턴제 게임이면 (2)는 피할 수 있을 가능성이 높고, 남는 문제는 (1)이다. 이는 문헌을 본 프로젝트에 옮긴 추론이며 직접 잰 것이 아니다.
- (1)에 대한 문헌상 처방은 GPU에 보내는 일을 잘게 나누거나 줄이는 것이다. 프롬프트를 짧게 해 프리필을 줄이기, 일부 층을 CPU로 돌리기(HeteroInfer·MLSys의 CPU-GPU 혼합 방식), 엔진 쪽에서 프레임마다 조금씩 실행하기(Unity Inference Engine의 Split Over Frames) 등이 해당한다.
- 상용 사례의 모델 크기(0.5B~2B, 8GB GPU에서 게임과 공존)와 NVIDIA ACE 목록(4B·9B)을 함께 보면, 2026년 현재 업계가 "게임과 같은 GPU에서 도는 모델"로 보는 범위는 대략 0.5B~9B이고, 실제 출시 사례는 2B 이하에 몰려 있다.
- 4비트 양자화의 품질 손실은 작은 모델일수록 크게 나올 수 있다(FDG '26의 1B: 4비트 78% 대 8비트 94%). 9B 대신 4B를 8비트로 쓰는 선택지와 비교할 근거가 된다(추론).

### Gaps
- 게임 엔진(Unity/Unreal) 안에서 로컬 LLM이 프레임 시간을 얼마나 늘리는지 직접 잰 동료 심사 논문은 찾지 못했다. GARP·Fixed-Persona·FDG '26 모두 프레임레이트를 재지 않았다.
- NVIDIA MLSys '26의 Cyberpunk 동시 실행 프레임 시간 수치는 그림에만 있어 숫자로 옮기지 못했다.
- 데스크톱 GPU(예: RTX 3060)에서 LLM 프리필이 렌더링 프레임 시간에 주는 영향을 잰 공개 측정은 찾지 못했다. HeteroInfer는 모바일 SoC 자료다.
- 블로그(Daily AI World)가 2B Q4는 30~48fps, 8B Q4는 8~10fps라는 수치를 냈지만 측정 방법이 불분명하고 2차 자료라 근거에서 뺐다.
- PUBG Ally 모델 크기(2B 대 8B)는 같은 회사 자료끼리 어긋난다.
- 콘솔에서 게임과 LLM을 함께 돌린 측정 자료는 찾지 못했다.

## 질문 3. 플레이어는 NPC·에이전트의 응답 지연을 어디까지 참는가

### Takeaway
대화형 가상 에이전트 연구(CUI '25, 54명)는 4초를 넘는 지연이 경험을 해친다고 결론짓고, 자연스러운 "생각하는 몸짓·말" 채우기가 4초·6.5초 조건에서 체감 응답 시간을 개선했다. 게임 대화 연구들은 평균 약 3.5초는 크게 거슬리지 않았다는 보고와, 첫 토큰 지연보다 토큰 생성 속도가 평가를 더 갈랐다는 보고를 낸다. 턴제 게임에서 "적 턴을 몇 초 기다릴 수 있는가"를 잰 사용자 연구는 찾지 못했다.

### Cited Findings
- **Maslych et al., "Mitigating Response Delays in Free-Form Conversations with LLM-powered Intelligent Virtual Agents"** — CUI '25(ACM Conversational User Interfaces, 2025-07) [심사], arXiv 2507.22352. VR, 참가자 54명, 피험자 내 설계. 지연 1.5초 / 4.0초 / 6.5초 × 채우기(없음 / 인공: 처리 중 아이콘·소리 / 자연: 생각하는 몸짓·말). 에이전트는 Llama 3.1 8B + Whisper + Edge-TTS. — [arXiv HTML](https://arxiv.org/html/2507.22352v1)
  - 지연은 체감 응답 시간을 크게 나쁘게 했다(ηp² = 0.422, 모든 쌍 비교 유의). 몰입·인상·유능함·재상호작용 의향·불편감에도 작은 효과가 있었다. — [arXiv HTML](https://arxiv.org/html/2507.22352v1)
  - 자연 채우기는 4.0초(p<0.01)와 6.5초(p<0.0001)에서 체감 응답 시간을 개선했지만 다른 인식 항목은 개선하지 못했다. 인공 채우기(아이콘·소리)는 채우기 없음과 차이가 없었다. 54명 중 35명(64.81%)이 앞으로 쓸 방식으로 자연 채우기를 1위로 꼽았다. — [arXiv HTML](https://arxiv.org/html/2507.22352v1)
  - 결론: 4초를 넘는 지연은 경험 품질을 떨어뜨리므로 4초 미만을 목표로 하라고 권한다. — [arXiv HTML](https://arxiv.org/html/2507.22352v1)
  - 이 논문이 인용한 선행 기준: 응답이 약 2초를 넘으면 부자연스럽고 4초 넘는 침묵은 대화 흐름을 깬다(Miller, 1968). 사람 사이 말차례 간격은 평균 1초 미만(Heldner & Edlund 2010; Stivers et al. 2009). 4.5~5초 기다림은 부정 응답으로 읽힌다(Porcheron et al. 2018). 웹 브라우저에서는 12초를 넘으면 만족도가 급락한다(Hoxmeier & DiCesare 2000). — [arXiv HTML](https://arxiv.org/html/2507.22352v1)
- **Roso, Vlahović, Markuš, Sužnjević, "Exploring Conversations with AI NPCs: The Impact of Token Latency on QoE and Player Experience in a Text-Based Game"** — QoMEX 2024 [심사]. 텍스트 판타지 RPG에서 LLM NPC와 대화, 참가자 20명. 첫 토큰 시간과 출력 토큰당 시간을 바꿔 가며 플레이어가 지연을 알아차리기 시작하는 문턱을 찾으려 했다. 결과 수치는 원문을 열지 못해 확인하지 못했다. — [IEEE Xplore](https://ieeexplore.ieee.org/document/10598251/); [Semantic Scholar API 메타데이터](https://api.semanticscholar.org/graph/v1/paper/DOI:10.1109/QOMEX61742.2024.10598251?fields=title,abstract,year,venue,authors)
- **"When NPCs take their time: Token latency effects in LLM-driven game conversations"** — Entertainment Computing(Elsevier) 2026 [심사][요약만]. RPG풍 모의 환경, 참가자 34명. 평가는 첫 지연보다 토큰 생성 속도에 따라 더 크게 갈렸고, NPC 성격도 평가에 영향을 줬다고 요약된다. 원문 접속 차단(403)으로 수치 미확인. — [ScienceDirect](https://www.sciencedirect.com/science/article/abs/pii/S1875952126001357)
- **"Beyond Pre-Defined Scripts: Player Perceptions on Generative Non-Player Character Dialogues"** — ACM IUI '26 [심사][요약만]. 텍스트 어드벤처에서 평균 응답 시간 약 3.5초였고, 참가자들은 NPC 응답성을 좋게 평가해 지연이 전체 경험에 큰 영향을 주지 않았다고 보고했다. 다만 일부 참가자는 지연에 불만을 표했다. 원문 접속 차단(403)으로 모델·하드웨어 미확인. — [ACM DL](https://dl.acm.org/doi/full/10.1145/3742413.3789221)
- **"Exploring Presence in Interactions with LLM-Driven NPCs: A Comparative Study of Speech Recognition and Dialogue Options"** — ACM VRST 2024 [심사][요약만]. 느린 NPC 응답이 흔한 불만이었고, 더 빠른 생성이나 지연 가리기가 필요하다고 정리한다. 1초 지연은 몰입을 유지한다는 Nielsen의 지침을 인용한다. — [ACM DL](https://dl.acm.org/doi/fullHtml/10.1145/3641825.3687716)
- 매핑 연구는 GPT-4 게임 루프에서 15초 지연(Player-Driven Emergence)을 보고된 최대값으로 든다. — [arXiv HTML](https://arxiv.org/html/2611.05427)

### Inferences
- 대화 연구의 문턱(약 4초)은 "말을 걸고 대답을 기다리는" 상황 기준이다. 턴제 게임에서 적 턴을 기다리는 것은 성격이 다르다. 플레이어는 적 유닛이 움직이는 연출을 보며 기다리므로, 연출 시간 뒤에 추론을 숨길 여지가 대화보다 크다. 이것은 추론이며 직접 잰 연구는 없다.
- 그래도 두 가지는 옮겨 쓸 수 있다. (1) "아무 일도 없는 화면"에서의 기다림이 4초를 넘지 않게 한다. (2) 처리 중 아이콘 같은 인공 신호는 효과가 없었고, 캐릭터다운 "생각하는" 연출만 체감을 줄였다(CUI '25). 적 지휘관의 고민 연출이나 유닛별 순차 행동 연출이 이에 해당할 수 있다.
- 본 프로젝트의 4B 한 턴 18.5~20.6초를 아무 연출 없이 기다리게 하면, 위 문헌의 어떤 문턱(2초, 4초, 4.5~5초, 12초)보다도 길다.
- 토큰 생성 속도가 첫 지연보다 평가를 더 가른다는 보고(Entertainment Computing 2026, 요약만)는 대화 화면 기준이다. 적 AI처럼 답(JSON 명령)을 화면에 찍지 않는 경우에는 전체 완료 시간이 더 중요할 것이다(추론).

### Gaps
- 턴제 전략·전술 게임에서 적 턴 대기 시간에 대한 플레이어 허용치를 잰 사용자 연구는 찾지 못했다.
- Roso et al.(QoMEX 2024)과 Entertainment Computing 2026 연구의 실제 문턱 수치는 원문을 열지 못해 확인하지 못했다.
- IUI '26 연구의 모델(클라우드/로컬)과 하드웨어를 확인하지 못했다.

## 질문 4. 전략·턴제 게임용 LLM 에이전트는 턴당 추론 시간과 하드웨어를 얼마로 보고하며, 턴을 어떻게 플레이할 만하게 유지하는가

### Takeaway
보고된 수치는 모두 클라우드 모델 기준이다. 턴제(Unciv)의 CivAgent는 LLM을 외교에만, 5턴마다, 최대 3개 기술만 쓰고 유닛 조작은 기존 규칙 AI에 맡겨 턴당 추가 시간을 약 5초로 막았다. 실시간 StarCraft II에서는 LLM을 촘촘히 부르는 방식이 호출당 10~12초, 20분 게임에 468~636회였고, 한 번에 3분짜리 행동 순서를 짜게 한 계층형 방식은 11회(총 247초)로 줄였다.

### Cited Findings
- **Wang et al., "Digital Player: Evaluating Large Language Models based Human-like Agent in Games"(CivAgent / CivSim, Unciv 기반)** — arXiv 2502.20807(2025-02) [프리프린트; 원고 주석에 NeurIPS 2024 Datasets & Benchmarks 불채택 표기]. — [arXiv HTML](https://arxiv.org/html/2502.20807v1); [arXiv 초록](https://arxiv.org/abs/2502.20807)
  - CivAgent는 기본 AI보다 턴당 약 5초의 추론 시간을 더하며, 저자들은 이를 받아들일 만하다고 본다. 턴제라 실시간 응답이 필요 없다는 점을 LLM에 맞는 조건으로 든다. — [arXiv HTML](https://arxiv.org/html/2502.20807v1)
  - 외교 기술을 쓸지 여부를 5턴마다, 최대 3개까지 결정한다. 유닛 조작은 기존 규칙 기반 방법을 그대로 둔다. 에이전트 수를 줄여 LLM 호출 비용을 크게 줄였다고 쓴다. 게임은 해당 문명 차례가 오면 HTTP로 AI 모듈에 요청한다. — [arXiv HTML](https://arxiv.org/html/2502.20807v1)
  - 전체 게임 실험의 기반 모델은 GPT-3.5-turbo. 미니게임에서는 GPT-4-1106, Gemma-7B, Mistral-7B, Llama3-8B도 썼다. 로컬 모델은 Ollama로 지원한다. 하드웨어는 본문에서 확인하지 못했다. — [arXiv HTML](https://arxiv.org/html/2502.20807v1)
- **Ma et al., "Large Language Models Play StarCraft II: Benchmarks and A Chain of Summarization Approach"(TextStarCraft II)** — NeurIPS 2024 [심사]. 관측을 한 프레임 요약과 여러 프레임 요약으로 줄여 의사결정 속도를 높이는 Chain of Summarization을 제안. 시험한 LLM 10종 중 다수가 내장 AI Lv5를 이겼고, 미세조정한 LLM은 실시간 대전에서 골드 수준 사람과 비슷했다. — [NeurIPS 2024 Proceedings](https://proceedings.neurips.cc/paper_files/paper/2024/hash/f0ebc318e2df08360b2df559e81602e5-Abstract.html); [arXiv](https://arxiv.org/abs/2312.11865)
  - HIMA 논문의 비교표에 따르면 TextStarCraft II는 호출당 12.1초, 20분 게임에 평균 636회, 총 7,695초. HEP는 호출당 10.4초, 468회, 총 4,867초(이 수치들은 HIMA 저자들이 앞선 논문에서 옮긴 값이며 같은 조건에서 다시 돌린 것이 아님). — [HIMA arXiv HTML](https://arxiv.org/html/2508.06042)
- **Ahn, Kim, Choi(서울대), "Society of Mind Meets Real-Time Strategy: A Hierarchical Multi-Agent Framework for Strategic Reasoning"(HIMA)** — arXiv 2508.06042(2025-08) [프리프린트]. 아래층은 Qwen-2 1.5B LoRA 모방학습 에이전트 3개(A6000 1장에서 추론)가 각각 3분 구간의 행동 순서를 내고, 위층의 전략 계획자(GPT-4o-mini, 클라우드)가 이를 합친다. 실패하거나 적 유닛이 10기를 넘으면 다시 계획한다. — [arXiv HTML](https://arxiv.org/html/2508.06042)
  - 이긴 20분 경기 20판 평균: 호출당 22.5초(기준선의 약 2배), 호출 11회, 총 247초. 저자들은 매 시점 행동 하나가 아니라 결정 시점마다 긴 행동 순서를 내게 한 것이 호출 수를 크게 줄였다고 설명한다. — [arXiv HTML](https://arxiv.org/html/2508.06042)
  - 승률(프로토스 대 저그, 수준당 50판): Lv5 92%, Lv7 82%, Lv8 68%, Lv10 16%. TextStarCraft II는 Lv5 55%, Lv6 8%. — [arXiv HTML](https://arxiv.org/html/2508.06042)
- **Liu et al.(BMW Archermind), "SwarmBrain: Embodied agent for real-time strategy game StarCraft II via large language models"** — arXiv 2401.17749(2024-01) [프리프린트]. LLM 층(Overmind Intelligence Matrix)은 거시 전략, 규칙 층(Swarm ReflexNet)은 유닛별 조건-반응 상태 기계. — [arXiv HTML](https://arxiv.org/html/2401.17749)
  - 게임 1분 동안 gpt-4-turbo는 약 3회, gpt-3.5-turbo는 6회, 사고 사슬을 줄이면 12회 넘게 추론할 수 있었다. gpt-4-turbo의 추론 시간이 약 2배 길었다. 공격 중 응답이 늦어 명령을 놓치는 일이 있어 속도와 정확도의 균형으로 gpt-3.5-turbo를 골랐다. 경기 시작 때 전략 수립에 10초를 기다려야 한다고 적는다. — [arXiv HTML](https://arxiv.org/html/2401.17749)
- **"Dynamic Decision-Making in Tank War Game: An LLM-Based AI Framework"** — ACM 출판(2025) [심사 여부 미확인][요약만]. LLM은 전차 배치 같은 전략 추론, 규칙 기반 모듈은 자동 공격·경로 계획을 맡는다. 경로 모듈이 한 번에 여러 행동을 내게 해 잦은 API 호출로 인한 대기를 줄였다고 한다. — [ACM DL](https://dl.acm.org/doi/10.1145/3762329.3762334)

### Inferences
- 문헌의 턴제·전략 에이전트는 모두 "LLM 호출 수 줄이기"로 턴을 유지한다. CivAgent는 호출 빈도(5턴마다)와 범위(외교만)를 줄였고, HIMA는 한 호출이 내는 행동의 양(3분 구간)을 늘렸다. 본 프로젝트의 "7유닛에 여러 요청"은 이 문헌들 기준으로 호출이 촘촘한 쪽(TextStarCraft II형)에 가깝다.
- CivAgent의 "턴당 약 5초 추가는 수용 가능"은 사용자 연구가 아니라 저자 판단이다. 그래도 턴제 게임에서 LLM이 쓸 수 있는 턴당 예산의 근거로 인용할 수 있는 거의 유일한 수치다.
- HIMA의 결과(호출 수 1/58, 승률은 오히려 상승)는 "자주 묻기"가 품질의 조건이 아니라는 근거가 된다. 다만 HIMA의 아래층은 학습된 1.5B 모델이고 위층은 클라우드 모델이라, 로컬 단일 GPU 구성과 직접 비교할 수는 없다.

### Gaps
- 로컬 소비자 GPU에서 전략·턴제 게임 LLM 에이전트의 턴당 시간을 잰 동료 심사 논문은 찾지 못했다. 보고된 수치는 모두 클라우드 API 기준이다.
- GitHub의 Unciv 취미 프로젝트 PR들이 로컬 4B(llama-server)로 턴당 29초·35초, CPU 전용에서 중앙값 156초(p90 315초)를 적었다고 검색 요약에 나왔지만, 어느 PR의 수치인지 분명하지 않고 연구 자료가 아니라서 근거에서 뺐다(참고: [NACC96/Unciv PR #6](https://github.com/NACC96/Unciv/pull/6), [PR #12](https://github.com/NACC96/Unciv/pull/12)).
- CivBench(Civilization VI, arXiv 2609.02459)가 한 턴에 게임 도구 호출 5~15회라고 한다는 요약을 봤지만 원문은 확인하지 못했다. — [alphaXiv](https://www.alphaxiv.org/abs/2609.02459)
- 워게임·보드게임에서 로컬 LLM의 턴당 시간을 잰 자료는 이번 조사에서 찾지 못했다.

## 질문 5. LLM을 드물게 부르는 계층 구조(전략은 LLM, 프레임·유닛 단위는 규칙)와 그로 줄인 비용

### Takeaway
계층 구조는 문헌과 상용 사례 모두에서 지연을 숨기는 주된 방법이다. 줄인 양이 숫자로 나온 사례는 HIMA(20분 게임 호출 636 → 11회, 총 LLM 시간 7,695초 → 247초)와 GARP(채팅 호출 31% 감소, 임베딩 호출 85% 감소)다. 극단적인 형태는 LLM이 실행 전에 행동 트리를 한 번 써 두고 실행 중에는 부르지 않는 방식(PORTAL)이다.

### Cited Findings
- **Xu et al.(Tencent), "Agents Play Thousands of 3D Video Games"(PORTAL)** — arXiv 2503.13356(2025-03) [프리프린트]. LLM이 도메인 특화 언어로 행동 트리를 생성하고, 실행은 규칙 노드와 신경망 노드를 섞은 트리가 맡는다. 온라인 추론의 지연 문제를 피해 엄격한 실시간 요구가 있는 게임에도 배치할 수 있다고 주장한다. 결정당 지연 수치는 내지 않았다. — [arXiv](https://arxiv.org/abs/2503.13356); [arXiv HTML](https://arxiv.org/html/2503.13356v1)
- **HIMA** — 결정 시점마다 3분 구간의 행동 순서를 생성해 호출 수를 636회(TextStarCraft II)·468회(HEP)에서 11회로 줄였다. 호출당 시간은 22.5초로 오히려 길어졌지만 총 LLM 시간은 247초. — [arXiv HTML](https://arxiv.org/html/2508.06042)
- **SwarmBrain** — LLM은 거시 전략, 유닛별 상태 기계가 빠른 전술 반응을 맡는다. 게임 1분에 LLM 추론은 3~12회 수준. — [arXiv HTML](https://arxiv.org/html/2401.17749)
- **CivAgent** — LLM은 외교만, 5턴마다 최대 3개 기술. 유닛 조작은 기존 규칙 AI. 턴당 추가 약 5초. — [arXiv HTML](https://arxiv.org/html/2502.20807v1)
- **PUBG Ally(Krafton/NVIDIA)** [업계] — System 1 행동 트리가 이동·조준·전투를 게임 틱마다 처리하고 언어 모델을 기다리지 않는다. System 2 언어 모델은 플레이어 음성·게임 사건이 있을 때만 돈다. — [NVIDIA Developer Blog](https://developer.nvidia.com/blog/how-krafton-built-pubg-ally-a-co-playable-character-powered-by-nvidia-ace/)
- **GARP** — 지연을 숨기는 기법 목록과 줄인 양(에이전트 10명 기준). — [arXiv HTML](https://arxiv.org/html/2611.11064)
  - 모든 LLM·임베딩 호출을 비차단 코루틴(await)으로, 스트리밍은 백그라운드 스레드로, 기억 처리는 전용 작업 스레드로 돌리고 메인 스레드는 잠금을 기다리지 않는다(try_lock).
  - 활동이 끝나기 약 20초 전에 다음 결정을 미리 시작해, 추론이 현재 활동 시간 뒤에 숨게 한다.
  - 여러 층 캐시(임베딩 LRU 1000개, 장면별 선택지 임베딩, 기억 검색 LRU 50개 등), 선택지 걸러내기, 프롬프트 압축, 호출 실패 시 무작위 대체 행동.
  - 채팅 호출 1300 → 약 900(31% 감소), 임베딩 호출 800 → 약 120(85% 감소), 선택지 수 50+ → 3~8(84% 감소). 시간 반올림으로 캐시 적중 약 20~30% 향상.
- **HIMA 외 계층형 예** [요약만] — LLM이 미리 학습된 RL 기술 정책 중 하나를 약 2Hz로 고르는 메타 제어기(arXiv 2606.20014, 손으로 짠 행동 트리와 비교). — [arXiv HTML](https://arxiv.org/html/2606.20014v1)
- **Tank War** [요약만] — LLM 전략 + 규칙 전술, 한 호출에 여러 행동을 내게 해 대기 감소. — [ACM DL](https://dl.acm.org/doi/10.1145/3762329.3762334)

### Inferences
- 문헌의 계층 구조는 세 가지 손잡이로 정리된다. (a) 호출 빈도 낮추기(CivAgent의 5턴마다, PUBG Ally의 사건 기반). (b) 한 호출이 덮는 범위 넓히기(HIMA의 3분 행동 순서, Tank War의 여러 행동 동시 출력). (c) 호출을 실행 전으로 옮기기(PORTAL의 미리 생성한 행동 트리, GARP의 미리 시작). 본 프로젝트에 옮기면 (a) 매 턴이 아니라 전황이 바뀔 때만 묻기, (b) 7유닛을 한 번의 요청으로 계획하기, (c) 플레이어 턴 동안 미리 묻기가 해당한다. 셋 다 문헌의 방식을 옮긴 제안이며 본 프로젝트에서 시험한 것은 아니다.
- (c)는 턴제에서 특히 잘 맞을 수 있다. 플레이어가 생각하는 시간이 곧 GPU가 노는 시간이기 때문이다. 다만 플레이어 행동 뒤 판이 바뀌므로, 미리 얻은 답을 받은 뒤 다시 확인하거나 규칙 AI로 보정하는 장치가 필요하다(추론).
- 계층 구조를 쓰면 프레임 문제도 함께 줄어든다. GPU가 LLM에 쓰이는 총시간과 프리필 횟수 자체가 줄기 때문이다(질문 2의 HeteroInfer와 연결한 추론).

### Gaps
- 턴제 전술 게임에서 "LLM 호출 빈도를 줄였을 때 품질이 얼마나 유지되는지"를 로컬 모델로 잰 연구는 찾지 못했다.
- PORTAL은 지연이 없다고 주장하지만 결정당 시간이나 생성 품질 대비 비용 수치를 내지 않았다.
