# 플레이어 기기에서 언어 모델을 직접 돌리는 게임·공식 데모(2023~2026-12)와 성능·메모리 처리

조사일 2026-12-15. 표기 규칙:
- [로컬] 플레이어 PC·콘솔에서 추론, [클라우드] 서버에서 추론
- [발표] 회사·개발사 주장, [측정] 제3자가 잰 값
- [스니펫] 검색 요약에서만 확인하고 원문은 열지 못함. 보고서에 쓸 때 확인 수준을 낮춰 적을 것

---

## Q1. NVIDIA ACE 온디바이스 모델을 쓰는 타이틀·데모, 정확한 모델과 VRAM, 렌더링과 동시 추론(CUDA in Graphics)에 대한 NVIDIA 설명

### Takeaway
출시되었거나 베타를 연 ACE 게임은 모두 0.5B~4B급 소형 모델을 INT4/Q4 수준으로 줄여 VRAM 약 1~2GB에 맞췄다(2026-10에 나온 Nemotron 3.5 Bolt E4B가 "4GB"급). 렌더링과 동시 실행은 NVIDIA가 NVIGI SDK의 CUDA in Graphics(CiG)·D3D12 async compute와 우선순위 모드로 다룬다. 그러나 공개된 fps 측정치는 없고, Vulkan 조합과 게임 장치와 따로 만든 CUDA 컨텍스트는 최적화 대상에서 빠진다.

### Cited Findings

**타이틀별**
- **inZOI "Smart Zoi"** (KRAFTON, 얼리 액세스 2025-03-28 00:00 UTC, 실험 설정): [로컬] NVIDIA 발표문 표현은 "on-device NVIDIA ACE Small Language Model"이다. 크기는 ".5B billion parameter Mistral NeMo Minitron"이라고 적혀 있어 문구 자체가 모순이고 0.5B인지 분명하지 않다. GeForce RTX에서만 GPU 가속한다. 모델은 Zoi의 행동과 생각, 그리고 하루 끝 일정 조정을 정한다. 플레이어는 생각을 실시간으로 보고 자유 문장으로 유도할 수 있다. 지연은 "low latency"라고만 하고 수치는 없다. [발표] — [NVIDIA GeForce News, 2025-03-13](https://www.nvidia.com/en-us/geforce/news/nvidia-ace-naraka-bladepoint-inzoi-launch-this-month/)
- inZOI VRAM: PC Gamer 기사 제목은 "ACE가 inZOI에서 VRAM 1GB를 차지한다"이다. 본문을 받지 못해 공식 값인지 잰 값인지 모른다. — [PC Gamer](https://www.pcgamer.com/hardware/graphics-cards/with-nvidia-ace-taking-up-1-gb-of-vram-in-inzoi-team-green-will-need-to-up-its-memory-game-if-ai-npcs-take-off-in-pc-gaming)
- inZOI Smart Zoi 사양: 최소 RTX 3060/RTX 4060(8GB), 권장 RTX 5070/RTX 4070 SUPER(12GB) [스니펫] — [TweakTown](https://www.tweaktown.com/news/104210/the-sims-like-inzoi-lets-you-read-thoughts-of-its-nvdia-ace-ai-characters/index.html). 서드파티 가이드는 Smart Zoi가 기본 게임 위에 VRAM 약 1GB를 더 쓴다고 하고, 최소 RTX 3060 8GB + RAM 12GB로 적었다 [스니펫, 정확한 출처 페이지 미확인] — [gaming-st 가이드(일본어)](https://gaming-st.com/pc-games/inzoi-heavy-settings-guide/)
- Gamepressure(2025-03-27): 복잡한 상황에는 최신 세대 CPU와 RTX 5000 또는 상위 4000 GPU가 필요하다고 했다. Smart Zoi는 자원을 아끼려고 끌 수 있는 실험 기능이다. 공식 사양은 이미지로만 실려 있다. — [Gamepressure](https://www.gamepressure.com/newsroom/inzoi-implements-experimental-feature-called-smart-zoi-you-must-h/ze7c04)
- inZOI 플레이어 보고 [스니펫, 각 스레드는 열지 못함]:
  - Smart Zoi를 켜면 그래픽 설정이 Low로 내려간다.
  - 게임 속 밤 11시 이후 일기 쓰기·수면 루틴 때 성능이 떨어진다.
  - 적용 범위(Applied Range)를 가족이나 활성 Zoi로 줄이면 렉이 준다.
  - 저사양에서는 끄라고 권한다.
  - AMD GPU에서는 쓸 수 없다.
  - 출처: [Steam 토론 1](https://steamcommunity.com/app/2456740/discussions/0/599648576856951407), [Steam 토론 2](https://steamcommunity.com/app/2456740/discussions/0/599648576856949017), [Game8](https://game8.co/games/inZOI/archives/503385), [Game8 최소사양 안내](https://game8.co/games/inZOI/archives/504226)
- **NARAKA: BLADEPOINT MOBILE PC VERSION AI 팀원** (NetEase, 2025-03-27 추가): [로컬] "on-device, NVIDIA ACE-powered"라고만 했다. 모델·VRAM은 공개하지 않았다. 함께 싸우고, 요청한 아이템을 찾고, 장비를 바꾸고, 스킬 해금을 제안한다. [발표] — [NVIDIA GeForce News, 2025-03-13](https://www.nvidia.com/en-us/geforce/news/nvidia-ace-naraka-bladepoint-inzoi-launch-this-month/)
- **PUBG Ally** (KRAFTON): [발표] — [NVIDIA Technical Blog Q&A, 2026-06-25](https://developer.nvidia.com/blog/how-krafton-built-pubg-ally-a-co-playable-character-powered-by-nvidia-ace/)
  - 모델: [로컬] Mistral-NeMo-Minitron-2B를 클라이언트용으로 더 양자화했다(비트 수 미공개). 큰 teacher 모델에서 증류했다.
  - VRAM: PUBG가 쓰고 남은 VRAM 안에 들어가게 했고, 총 VRAM 8GB GPU에서도 돈다고 한다.
  - 구조: System 1은 행동 트리로 이동·조준·즉각 전투를 게임 틱 속도로 처리한다. System 2는 SLM으로 플레이어 의도 해석·협동·말 생성을 맡는다. SLM은 게임 행동을 행동 트리에 넘긴다.
  - 게임 상태는 관찰 도구가 엔진 데이터를 평문으로 돌려준다.
  - 클라우드 LLM은 네트워크와 추론 지연 때문에 너무 느렸다. 로컬은 응답 시간이 훨씬 예측 가능했다고 한다.
  - 중복 계산을 줄이려고 KV 캐시에 맞춘 프롬프트 구조를 썼다.
  - ASR은 NVIDIA ASR, TTS는 사내 모델이다. 기억은 매치 간 장기 기억과 매치 내 단기 기억으로 나뉜다.
  - 공개 베타는 6/17~6/30 Arcade Mode, Sanhok 맵 AI Duo였다.
  - fps·지연 ms·CiG는 언급이 없다.
- 상충: NVIDIA의 2026-10-27 글은 PUBG AI 팀원 공개 베타가 "1세대 Nemotron SLM"을 썼다고 적었다. KRAFTON Q&A의 Minitron-2B를 1세대 Nemotron 계열로 부른 것으로 보이지만 명시는 없다. — [NVIDIA Technical Blog, 2026-10-27](https://developer.nvidia.com/blog/nvidia-rtx-spark-powers-neural-rendering-and-ai-characters-in-games/)
- **Mecha BREAK** (Amazing Seasun Games, Gamescom 2024 데모): [발표] — [NVIDIA Technical Blog, 2024-08-20](https://developer.nvidia.com/blog/deploy-the-first-on-device-small-language-model-for-improved-game-character-roleplay)
  - 모델: [로컬] Nemotron-4 4B Instruct. Nemotron-4 15B에서 증류·가지치기하고 INT4로 양자화했으며 VRAM은 "약 2GB"다.
  - 로컬에서 Whisper ASR과 Audio2Face-3D도 돌린다. 음성은 [클라우드] ElevenLabs다.
  - 정비공 NPC가 기체 선택·외형·출격 준비를 돕는다.
  - 렌더링과의 동시 실행은 언급이 없다.
  - Tom's Hardware는 이 모델을 "Minitron 4B, 2GB VRAM"이라 불러 이름이 다르다. NPC 하나에만 적용된 개념 증명이라고 평했다. — [Tom's Hardware](https://tomshardware.com/tech-industry/artificial-intelligence/nvidias-first-ai-npc-debuts-in-mecha-break-minitron-4b-model-only-requires-2gb-of-vram)
- **Total War: PHARAOH AI advisor** (Creative Assembly, CES 2026 발표, 2026 플레이테스트 예정): [로컬] "작은 온디바이스 언어 모델"에 1,200개 넘는 게임 데이터 테이블을 RAG로 붙였다. 궁정 행동이나 반란 진압용 건설을 추천하는 조언형이고, 유닛을 직접 조종하지는 않는다. 모델명은 공개하지 않았다. — [NVIDIA ACE for Games](https://developer.nvidia.com/ace-for-games), [NVIDIA Game Agent SDK 글, 2026-06-16](https://developer.nvidia.com/blog/build-on-device-ai-companions-with-the-nvidia-ace-game-agent-sdk-and-unreal-engine-5-plugins/). CA는 다른 Total War 도입이나 생성형 콘텐츠 제작 계획이 없다고 했다 [스니펫] — [Wccftech](https://wccftech.com/total-war-pharaoh-is-getting-in-game-advisor-powered-by-nvidia-ace/). CA 원문 [creative-assembly.com/node/29766](https://creative-assembly.com/node/29766)은 429 오류로 열지 못했다.
- **Dead Meat** (Meaning Machine, 심문 추리): 초기 판은 [클라우드] LLM이었고 비용·지연·상시 온라인이 문제였다. 그래서 NVIDIA와 함께 자사 대사 데이터로 튜닝한 작은 [로컬] 모델로 옮겼다. 출력이 가끔 일관되지 않거나 서사 루프에 갇혔다. 모델명·VRAM·지연은 없다. — [AI Casebook, 2026-03-03](https://costar-foresight-lab.github.io/ai-casebook/case-studies/posts/dead-meat/index.html). GDC 2025 세션 제목은 "Bringing AI NPCs to Life On-Device With NVIDIA ACE Small Language Models in Dead Meat"다 — [GDC 2025 영상 색인](https://www.letsplayindex.com/video/gdc-2025-bringing-ai-npcs-to-life-on-device-with-nvidia-F_Tpfn1LxEA). "Minitron SLM을 파인튜닝했다"는 말은 검색 요약에만 있었다 [스니펫].
- **Aniimo**: 2세대 Nemotron SLM으로 펫이 플레이어 음성에 반응한다. 2027년 초 출시 예정이다. [발표] — [NVIDIA, 2026-10-27](https://developer.nvidia.com/blog/nvidia-rtx-spark-powers-neural-rendering-and-ai-characters-in-games/)
- **Black Vultures: Prey of Greed**: "Viper" AI가 ACE 음성 모델과 "ACE small language model"로 추론한다. 세부는 없다. — [NVIDIA, 2025-03-13](https://www.nvidia.com/en-us/geforce/news/nvidia-ace-naraka-bladepoint-inzoi-launch-this-month/)
- ACE 페이지는 Streamlabs/Inworld, PUBG Co-Player, MIR5, inZOI, Dead Meat을 나열하지만, 온디바이스라고 명시한 것은 PHARAOH advisor 하나다. — [NVIDIA ACE for Games](https://developer.nvidia.com/ace-for-games)

**NVIDIA 게임용 모델 목록**
- NVIGI(In-Game Inferencing) SDK 발표(2025-02-20) — [NVIDIA](https://developer.nvidia.com/blog/bring-nvidia-ace-ai-characters-to-games-with-the-new-in-game-inference-sdk)
  - LLM 목록: Mistral-7B-Instruct, Llama-3.2-3B-Instruct, Nemotron-Mini-4B-Instruct, Mistral-NeMo-Minitron 2B/4B/8B-128k-Instruct, Nemovision-4B-Instruct.
  - 백엔드: GGML(llama.cpp·whisper.cpp), ONNX Runtime/DirectML, CUDA, TensorRT, CPU 대체, D3D12(CiG).
  - 샘플 코드에 `vramBudgetMB` 설정이 있다. 벤치마크·VRAM·fps 수치는 없다.
  - 게임의 D3D12 디바이스와 그래픽 큐를 받아 렌더링과 병렬로 돌리며 "프레임 영향 최소화"를 주장한다(측정 없음).
- ACE for Games 현재 페이지(날짜 없음): Nemotron 3.5 Bolt E4B(파일명 `nvidia-nemotron-3.5-bolt-e4b-4gb-q4_k_m`), Nemotron 3 Nano 9B(`nemotron-nano-9b-v2-q4_k_m.gguf`), Nemotron 3 Nano 4B, "Qwen 3.5 Instruct 4B"(파일명은 `qwen3-4b-q4_k_m.gguf`로 표기가 엇갈림). 다중 벤더 GPU·CPU를 지원한다고 하고, VRAM은 "minimal"이라고만 한다. — [NVIDIA ACE for Games](https://developer.nvidia.com/ace-for-games)
- "ACE가 Qwen3-8B 온디바이스 배포를 지원한다" [스니펫] — [NVIDIA developer blog](https://developer.nvidia.com/blog/?p=118679)
- ACE Game Agent SDK와 UE5 플러그인(2026-06-16): SLM은 Qwen 3.5 4B(로컬 GGUF), ASR은 nemo-conformer-ctc-120m, TTS는 Chatterbox Turbo 350M이다. 함수 호출과 여러 단계 도구 사용을 지원한다. VRAM·지연·스케줄링 언급은 없다. — [NVIDIA, 2026-06-16](https://developer.nvidia.com/blog/build-on-device-ai-companions-with-the-nvidia-ace-game-agent-sdk-and-unreal-engine-5-plugins/)
- Nemotron 3.5 Bolt E4B 4GB(2026-10-27): [발표] — [NVIDIA, 2026-10-27](https://developer.nvidia.com/blog/nvidia-rtx-spark-powers-neural-rendering-and-ai-characters-in-games/)
  - IGI SDK로 배포한다.
  - "메모리 GB당 지능·속도"를 목표로 그래픽 렌더링과 로컬 음성 모델에 여유를 남기게 설계했다고 한다.
  - 차트상 Gemma 4 26B의 VRAM 일부만 쓴다.
  - 이전 모델보다 평균 품질이 약 40% 높고 출력 토큰은 최대 약 80% 적다.
  - 64k 컨텍스트, 여러 차례 도구 사용, 추론 강도 설정을 지원한다.
  - 매개변수 수와 실측 VRAM·속도는 공개하지 않았다.
- Nemotron 3 Nano 4B(2026-03, 하이브리드, "VRAM scaling", thinking budget) [스니펫] — [Hugging Face 블로그](https://huggingface.co/blog/nvidia/nemotron-3-nano-4b)

**렌더링과 동시 추론(NVIDIA 문서)**
- NVIGI "GPU Scheduling for AI"(1.6.0) — [NVIDIA docs](https://docs.nvidia.com/nvigi-sdk/1.6.0/docs/nvigi_core/docs/GpuSchedulingForAI.html)
  - 게임은 GPU를 그래픽에 맞춰 튜닝하므로 프레임 영향을 줄이려면 스케줄러 설정이 필수라고 한다.
  - D3D12 플러그인(ASR, GPT)은 D3D async compute를, CUDA 플러그인(ASR, Embed, GPT, TTS 등)은 CiG를 쓴다.
  - 조합별 지원표:

    | 플러그인 연산 API | 게임 그래픽 API | 상태 | 필요 드라이버 |
    |---|---|---|---|
    | CUDA | D3D | 최적화 | 575.00 |
    | CUDA | Vulkan | 최적화 | 580.88 |
    | D3D compute | D3D | 최적화 | 580.88 |
    | D3D compute | Vulkan | 비최적화 | — |
    | Vulkan compute | D3D 또는 Vulkan | 비최적화 | — |

  - CUDA 스케줄링에는 Windows의 하드웨어 가속 GPU 스케줄링(HAGS)이 필요하다. Windows 11은 기본으로 켜져 있다.
  - 모드는 `kPrioritizeGraphics`(fps 우선), `kPrioritizeCompute`(AI 지연 우선, 일반 CUDA의 기본), `kBalance`(NVIGI 기본) 셋이다. 모두 하드웨어 힌트일 뿐이고 `SetGpuInferenceSchedulingMode()`로 언제든 바꿀 수 있다.
  - 권장 사항:
    - AI 기능 켜기/끄기 토글을 두고 총 프레임 시간을 비교하라. GPU 타이밍 쿼리는 AI 비용을 잘못 보여 준다(예: GPU 10%를 1ms 쓴 AI도 1ms로 잡힌다).
    - 게임 장면마다 모드를 바꿔라. 퀘스트 사이 대화에는 compute 우선, 게임플레이에는 graphics 우선이 예시다.
    - 게임의 D3D12 디바이스와 그래픽 큐를 넘겨라.
    - CUDA 컨텍스트를 여러 개 두지 마라. CUDA VMM과 `cudaMallocAsync`는 지원하지 않는다.
  - 측정 수치는 없다.
- TensorRT-RTX "Simultaneous Compute and Graphics": 낮은 우선순위 compute 큐에서는 공유 메모리가 48KiB로 제한되고 Blackwell도 같다. 그래픽이 가벼우면 Blackwell 이상은 84K까지 쓴다. Turing(compute capability 7.5) 이하는 지원하지 않는다. CiG 컨텍스트는 compute 전용 CUDA 컨텍스트와 호환되지 않는다. [스니펫] — [NVIDIA docs](https://docs.nvidia.com/deeplearning/tensorrt-rtx/1.4/inference-library/compute-graphics.html)
- ACE 페이지의 "Inference Alongside Graphics" 항목도 NVIGI가 무거운 그래픽 작업 사이에 추론을 스케줄한다고만 하고 수치는 없다. — [NVIDIA ACE for Games](https://developer.nvidia.com/ace-for-games)

### Inferences
- 출시·베타 ACE 게임의 LLM VRAM 예산은 약 1~2GB이고 최신 모델도 "4GB"급이다. 9B Q4_K_M(사용자 환경에서 약 7.9GB)의 약 1/2~1/8에 해당한다.
- NVIDIA 자신도 게임용 기본 SLM을 4B급(Qwen 3.5 4B, Nemotron 4B, Bolt E4B)으로 잡았다. 9B(Nemotron Nano 9B)와 8B(Qwen3-8B, Minitron 8B)는 카탈로그에만 있고 출시 게임 적용 사례는 공개되지 않았다.
- 사용자의 LlamaLib cuBLAS 백엔드는 게임의 D3D 디바이스를 받지 않고 따로 만든 compute 전용 CUDA 컨텍스트로 돌 가능성이 높다. 그렇다면 CiG나 우선순위 모드를 쓸 수 없고 드라이버 시분할에 맡겨진다. 또 NVIDIA 표 기준으로 Vulkan compute(LlamaLib Vulkan 백엔드)는 모든 그래픽 API와 비최적화 조합이다. 이는 추정이며 LlamaLib 코드는 확인하지 않았다.
- NVIDIA가 권하는 "장면별 우선순위 전환"은 턴제에 잘 맞는다. 적 턴처럼 화면이 정적인 구간에 추론을 몰고, 그동안 연출을 가볍게 하는 식이다.
- PUBG Ally의 행동 트리(System 1)와 SLM(System 2) 분리, KV 캐시에 맞춘 고정 접두부 프롬프트는 "규칙 AI가 실행하고 LLM이 지휘하는" 설계와 같은 계열이다.

### Gaps
- inZOI 공식 사양표(이미지), 모델 크기(0.5B인지 다른 크기인지), PC Gamer 1GB 수치의 근거는 본문을 확보하지 못했다.
- PUBG Ally의 양자화 비트, 실제 VRAM MB, 응답 지연 ms, fps 영향은 공개되지 않았다.
- Mecha BREAK 정식 출시판(2025)에 ACE NPC가 실제로 들어갔는지는 확인하지 못했다.
- PHARAOH advisor, NARAKA AI 팀원, Dead Meat의 모델명·VRAM은 공개되지 않았다.
- NVIDIA나 제3자가 CiG on/off로 잰 fps 수치는 찾지 못했다.
- 모델 로딩 때의 한 프레임 멈춤(히치)을 어떻게 피했는지 밝힌 ACE 게임 문서는 찾지 못했다.

---

## Q2. llama.cpp / LLM for Unity 같은 도구로 로컬 모델을 돌리는 인디·상업 게임, 그리고 모델 크기 선택 이유

### Takeaway
LLMUnity README는 Steam·itch.io·Meta 등에 나온 22개 프로젝트를 나열하지만, 대부분 모델·VRAM을 공개하지 않는다. 수치가 확인된 사례는 셋이다. Verbal Verdict(최소 RTX 2060), AI People(로컬 LLM에 VRAM 8GB 예약, 최소 12GB), Arm 모바일 데모(SmolLM2-360M, 388MB, CPU 실행)다. 크기를 고른 이유로 공개된 것은 대체로 "GPU는 그래픽이 쓰니 작게 하거나 CPU로 돌린다"는 것이다.

### Cited Findings
- LLMUnity README가 나열한 "LLM for Unity 사용 게임·프로젝트": Verbal Verdict(Steam), I, Chatbot: AISYLUM(Epic), Nameless Souls of the Void, Murder in Aisle 4, Finicky Food Delivery AI, AI Emotional Girlfriend(itch.io), Case Closed(Steam), MaiMai AI Agent System, Claria Chat(Android), Endless Casual Drive(Steam), Dating App Simulator(Steam), Virtual Reality Mock Interview, Velesio AI server, Dungeon Chat(Meta Quest), Tomonaka Desk, Digital Humans(Steam), CakeMix, HeyWaifu, Love and Lie(Steam), Psycho Simulator(Steam), False Flame(Steam), CielChan(Steam) — [undreamai/LLMUnity README](https://github.com/undreamai/LLMUnity)
- LLMUnity README의 지침 — [undreamai/LLMUnity](https://github.com/undreamai/LLMUnity)
  - 모바일은 1~2B "Tiny" 모델을 권하고 더 큰 모델은 보통 모바일에서 돌지 않는다고 한다.
  - 내장 모델은 Q4_K_M이고 예시는 Qwen3-4B-Q4_K_M이다.
  - `numGPULayers`로 GPU 오프로드 층 수를 정한다.
  - `Warmup`으로 시작 때 프롬프트를 처리해 첫 응답 시간을 줄인다.
  - 다른 기계에서 처리하는 원격 서버 빌드도 고를 수 있다.
  - PC용 권장 크기는 따로 없다.
- **Verbal Verdict** (Savanna Developments, Steam 얼리 액세스 2024-03-23) — [Steam 상점](https://store.steampowered.com/app/2778780/Verbal_Verdict/)
  - 상점 페이지는 이 게임이 처리 능력을 많이 쓰는 로컬 LLM을 돌린다고 밝힌다. 모델명·크기는 없다.
  - 최소 사양: Ryzen 5 3600, RTX 2060, RAM 8GB, 저장공간 8GB.
  - 권장 사양: Ryzen 5 5600X, RTX 2060 SUPER, RAM 8GB.
  - VRAM은 적혀 있지 않고 커뮤니티 가이드를 보라고 한다. 마지막 개발자 업데이트는 2년도 더 전이다.
  - 개발사의 LLMUnity 포크가 있다: [Savanna-Developments/LLMUnity](https://github.com/Savanna-Developments/LLMUnity)
- **AI People** (GoodAI, Update 0.3.0a, 2024-12-05) — [GoodAI](https://goodai.com/ai-people-now-with-local-llm)
  - 기본은 [클라우드](크레딧 차감)이고, 이 업데이트로 [로컬] LLM 옵션이 생겼다.
  - 최소 VRAM 12GB를 LLM 8GB, 로컬 음성 인식 1~2GB, 나머지는 게임으로 나눈다.
  - 모델명·양자화는 공개하지 않았다.
  - 로컬 TTS는 아직 없어서 TTS를 끄면 텍스트로만 답한다.
  - 요구 사양 최적화는 예정이라고 했다. 지연·fps 수치는 없다.
- **Arm "Space Bartender"** (2025-10-31) — [Arm 블로그](https://developer.arm.com/community/arm-community-blogs/b/mobile-graphics-and-gaming-blog/posts/space-bartender-using-llms-in-unreal-nne-on-mobile-cpu)
  - 모델: SmolLM2-360M을 LoRA로 튜닝하고 INT4 ONNX로 줄였다(1.45GB → 388MB).
  - 실행: Unreal NNE + ONNX Runtime 1.22 + KleidiAI.
  - CPU에서 돌린 이유: GPU가 그래픽 파이프라인으로 꽉 차 있어서 모바일 CPU에서 돌려야 한다고 했다.
  - 속도(KleidiAI 있음 대 없음): prefill 565 대 249 tok/s, decode 45 대 44 tok/s. 응답 지연이 약 절반으로 줄었다.
  - Whisper ASR을 쓰고, Sentence Transformer로 응답을 게임 행동에 매핑한다.
  - fps 영향은 보고하지 않았다.
- Arm "First Contact": Gemma 기반 모델을 엔진 밖 Android 네이티브 층에서 돌리고, 엔진은 결과 텍스트만 받는다. [스니펫] — [Arm 블로그](https://developer.arm.com/community/arm-community-blogs/b/mobile-graphics-and-gaming-blog/posts/first-contact-a-mobile-architecture-for-llm_2d00_powered-game-characters)
- Unreal 커뮤니티 플러그인(2026) [스니펫]: llama.cpp 기반 Runtime Local LLM, GGUF를 쓰는 MagiForge ChatLLM, Volley Studios Local Multimodal LLM(UE 5.8.1) — [Runtime Local LLM](https://forums.unrealengine.com/t/runtime-local-llm-llama-cpp/2718296), [MagiForge](https://forums.unrealengine.com/t/magiforge-chatllm-on-device-llm-runtime/2725843), [Volley Studios](https://forums.unrealengine.com/t/volley-studios-local-multimodal-llm/2746330)
- Warrior Quest(Steam 데모): 로컬 LLM은 NPC 대화에만 쓰고 게임 규칙은 결정적이다 [스니펫, 저신뢰 출처] — [0dev 기사](https://0dev.duckdns.org/en/posts/developer-releases-warrior-quest-demo-combining-local-llms-with-deterministic-rpg-mechanics)
- 인디 심문 게임에 로컬 LLM을 넣은 사례 토론 [스니펫, 미열람] — [Hugging Face 포럼](https://discuss.huggingface.co/t/embedding-a-local-llm-directly-into-an-indie-interrogation-game/176074)
- Dead Meat는 Q1 참조(클라우드에서 소형 로컬로 옮겼고 루프 문제가 있었다).

### Inferences
- 수치가 공개된 사례는 두 갈래다. 모델을 작게(4B 이하) 하거나, 큰 VRAM을 최소 사양으로 요구한다. AI People의 "LLM 8GB" 예약은 7~9B Q4급 모델과 맞는 크기다(모델명이 없으니 추정). 그 대가로 최소 사양이 12GB다. 사용자 9B 구성(약 7.9GB, 12GB 카드에서 게임 몫 약 4GB)과 거의 같은 분할이다.
- Verbal Verdict의 최소 RTX 2060(6GB)은 약 3~4B 이하 모델을 뜻할 가능성이 높다(추정).
- Arm과 Unity Inference Engine 쪽 데모는 모두 1B 미만 모델에 워밍업과 CPU 실행을 쓴다. "로딩 중 워밍업"이 공개된 유일한 로딩 대책이다(Q3의 Meta 문서와 LLMUnity `Warmup`).

### Gaps
- LLMUnity 22개 타이틀 대부분의 모델명·크기·VRAM·fps는 각 상점 페이지와 가이드를 열지 못해 모른다.
- Verbal Verdict 커뮤니티 가이드(모델·VRAM)는 확인하지 못했다.
- 인디 게임이 모델 로드 히치를 어떻게 처리했는지(로딩 화면, 비동기 로드, 상주) 다룬 문서·포스트모템은 찾지 못했다.
- "Dead Meat by Meaning Machine"이라는 이름으로는 직접 검색 결과가 없었다. Meaning Machine 사례 문서로만 확인했다.

---

## Q3. AMD·Intel·Microsoft·Sony·Ubisoft(NEO NPC)·Inworld·Convai·Unity의 비슷한 시도

### Takeaway
GPU에서 로컬 LLM NPC를 돌려 실제 게임에 넣은 곳은 사실상 NVIDIA 생태계뿐이다. 다른 곳은 이렇다:
- Intel: 도우미를 NPU로 옮겨 iGPU 프레임을 지키는 데모
- AMD: NPU용 범용 LLM 도구와 모더레이션 데모
- Ubisoft·Sony·Inworld: 클라우드 LLM 중심이고, 온디바이스는 "다음 단계"
- Unity: Inference Engine(구 Sentis)으로 소형(약 3.8B 이하) 모델 경로만 제공

### Cited Findings
- **Intel**: Core Ultra 200HX에서 게임 속 AI 도우미 데모를 보였다(Black Myth: Wukong). 내장 GPU와 도우미를 함께 돌려 94 FPS가 나왔다고 한다. 도우미 작업을 GPU에서 NPU로 옮기면 성능이 좋아지는 것도 시연했다. [Intel 데모를 언론이 전달, 스니펫, TechSpot 원문은 403] — [TechSpot](https://www.techspot.com/news/107358-intel-shows-off-game-ai-assistant-running-core.html), [Windows Central](https://www.windowscentral.com/hardware/laptops/intel-ai-assistant-core-ultra-h-hx)
- **AMD**:
  - GAIA(2025-03-21): Ryzen AI의 NPU와 iGPU에서 로컬 LLM을 돌리는 오픈소스 도구(Lemonade SDK) [스니펫] — [TechPowerUp](https://techpowerup.com/334491/amd-introduces-gaia-an-open-source-project-that-runs-local-llms-on-ryzen-ai-npus)
  - CtrlVox: Ryzen AI NPU에서 음성·채팅을 실시간으로 모더레이션한다. Unreal Fest Chicago 2026에서 "Vicious Mockery" 게임으로 시연했다. LLM NPC는 아니다. [스니펫] — [AMD 블로그 2026](https://www.amd.com/en/blogs/2026/amd-ryzen-ai-powers-on-device-voice-chat-moderation.html)
  - AMD의 LLM NPC 게임 데모는 찾지 못했다.
- **Ubisoft NEO NPC** (GDC 2024): Inworld Character Engine/LLM과 NVIDIA Audio2Face를 썼다. — [Ubisoft 보도자료 PDF](https://staticctf.ubisoft.com/8aefmxkxpxwl/Mw2s4KjssknqHHh1VIf8V/720296810ecc3deae51778a219732c7f/PRESS_RELEASE_GDC_UbisoftUnveilsNEONPC_190324.pdf). Tom's Hardware는 당시 TTS는 NPU로 될 수 있어도 LLM 응답은 클라우드가 필요해 보인다는 외부 의견을 냈다. — [Tom's Hardware](https://www.tomshardware.com/video-games/ubisoft-nvidia-and-inworld-ai-partnership-to-produce-neo-npc-game-characters-with-ai-backed-responses)
- **Ubisoft Teammates** (2025-11-21 공개): — [Computer Weekly](https://www.computerweekly.com/news/366642940/In-video-games-of-the-future-your-AI-teammates-will-actually-listen), [Ubisoft News](https://news.ubisoft.com/en-us/article/3mWlITIuWuu0MoVuR6o8ps/ubisoft-reveals-teammates--an-ai-experiment-to-change-the-game)
  - 구성: ASR은 Parakeet-tdt-v3, LLM은 [클라우드] Gemini 2.5 Flash Lite, TTS는 ElevenLabs Flash v2.
  - API 게이트웨이가 클라우드 실행과 완전 온디바이스 실행을 모두 지원하게 설계되었다.
  - Ubisoft 임원은 온디바이스 이전이 다음 단계라고 했다. [스니펫]
- **Inworld**: Computex 2024에서 NVIDIA와 Audio2Face와 Riva ASR만 로컬로 옮겼다. 음성 합성은 Inworld 클라우드였다. [스니펫] — [Wccftech](https://wccftech.com/inworld-and-nvidia-demonstrate-on-device-ai-character-behavior/). 비용이 크게 내려가 콘솔에서도 로컬로 돌 것이라는 전망은 기사 제목에만 있다. — [Wccftech](https://wccftech.com/inworld-reckons-costs-are-going-to-go-down-a-lot-and-its-gen-ai-npc-tech-will-run-locally-even-on-consoles/)
- **Convai**: 로컬 LLM 근거를 찾지 못했다. 비교 블로그는 SDK에 언어 모델·ASR·TTS·립싱크가 묶여 있다고만 한다(저신뢰). — [tech-insider](https://tech-insider.org/inworld-ai-vs-convai-vs-nvidia-ace-2026/)
- **Sony** Aloy 프로토타입(2025-03 유출) [스니펫] — [TechRadar](https://www.techradar.com/gaming/playstation/future-playstation-games-could-have-ai-powered-characters-if-this-leaked-prototype-of-aloy-is-anything-to-go-by), [Engadget](https://www.engadget.com/ai/sony-demos-an-ai-powered-playstation-character-133052902.html), [PC Gamer](https://pcgamer.com/software/ai/creepy-ghastly-rancid-viewers-react-to-leaked-video-of-sonys-ai-powered-aloy)
  - 구성: GPT-4와 Llama 3가 결정·대화를, Whisper가 음성 인식을, Sony Emotional Voice Synthesis가 음성을 맡는다.
  - PC에서 돌았고, PS5 실험에서는 오버헤드가 적었다는 보도가 있다.
  - 출시 계획은 없고 반응은 부정적이었다.
- **Microsoft**: Inworld와 손잡았다는 언급만 찾았다 [스니펫]. 온디바이스 게임 LLM 근거는 없다.
- **Unity Inference Engine(구 Sentis)** — [Meta 개발자 문서](https://developers.meta.com/horizon/documentation/unity/unity-ai-unity-inference-engine/)
  - Meta 문서에 따르면 CPU·GPU 백엔드로 ONNX/.sentis 모델을 돌린다.
  - 지원하는 SLM: SmolLM 135M/360M, Qwen 0.5B, Phi-2, Phi-3.
  - 양자화는 None/Float16/Uint8 중에서 고른다.
  - 첫 실행 때 수 초의 일회성 지연이 있으니 로딩 중에 워밍업 추론을 하라고 권한다.
- Unity는 Sentis를 서드파티 모델을 들여와 돌리는 틀로 소개하고, 자체 모델은 없다. [스니펫] — [Unity Sentis 제품 페이지](https://unity.com/cn/products/sentis)
- Hugging Face ML for Games 강좌의 Sentis 로봇 NPC는 텍스트를 생성하지 않는다. 문장 유사도로 플레이어 입력을 행동에 매핑한다(Sentis 1.3.0 기준). — [Hugging Face](https://huggingface.co/learn/ml-games-course/en/unit1/make-demo)

### Inferences
- Intel과 Arm 사례의 방향은 "GPU를 렌더링에 양보하고 추론은 다른 장치(NPU/CPU)로"다. 사용자 테스트 PC(RTX 3060 데스크톱)에는 NPU가 없으니, 남은 길은 CPU 경로나 GPU 공유뿐이다.
- Unity Inference Engine 경로는 지원 모델 상한이 낮아(Phi-3급) 9B 문제의 해결책이 되지 못한다.
- 큰 회사들(Ubisoft, Sony)은 품질 때문에 아직 클라우드 LLM을 쓰고 온디바이스는 로드맵에 올려 두었다. 로컬 대형 모델을 실제로 출하한 사례는 없다.

### Gaps
- Intel 데모의 모델명과 GPU 대 NPU fps 비교 원문은 403·본문 누락으로 확보하지 못했다.
- Microsoft(Copilot for Gaming 등)의 온디바이스 LLM 근거는 찾지 못했다.
- Sony 프로토타입은 GPT-4(클라우드)를 써서, 어느 부분이 로컬인지 불명이다.
- Convai·Inworld의 2025~2026 공식 문서는 확인하지 않았다. 더 새로운 로컬 옵션이 있을 수 있다.

---

## Q4. 7B를 넘는 모델을 로컬로 출하한 사례, 공개 사양, 리뷰·플레이어 성능 보고

### Takeaway
확인한 출시 게임 가운데 7B를 넘는 모델을 기본으로 로컬 출하한 사례는 찾지 못했다. 가장 가까운 것은 셋이다:
- AI People 로컬 모드: LLM에 VRAM 8GB를 예약하고 최소 12GB를 요구한다. 모델명은 없다.
- NVIDIA 카탈로그의 Nemotron Nano 9B Q4_K_M, Qwen3-8B, Minitron 8B: 게임 적용 사례는 공개되지 않았다.
- SkyrimNET 같은 모드

상용 타이틀은 2B~4B(VRAM 1~2GB)에 머문다. inZOI는 그 정도 크기로도 "높은 사양이 필요한 실험 기능"이라는 평을 받았고, 그래픽 설정이 내려간다는 플레이어 보고가 있었다.

### Cited Findings
- AI People 로컬 모드: 최소 VRAM 12GB, 그중 LLM 8GB. [발표] — [GoodAI, 2024-12-05](https://goodai.com/ai-people-now-with-local-llm)
- NVIDIA ACE 카탈로그의 7B 이상 모델 — 적용 게임은 명시되지 않았다:
  - Nemotron 3 Nano 9B Q4_K_M GGUF — [NVIDIA ACE for Games](https://developer.nvidia.com/ace-for-games)
  - NVIGI가 지원하는 Mistral-7B-Instruct, Mistral-NeMo-Minitron 8B — [NVIDIA, 2025-02-20](https://developer.nvidia.com/blog/bring-nvidia-ace-ai-characters-to-games-with-the-new-in-game-inference-sdk)
  - Qwen3-8B 지원 [스니펫] — [NVIDIA](https://developer.nvidia.com/blog/?p=118679)
- NVIDIA의 최신 게임용 모델(Bolt E4B "4GB")은 그래픽과 음성 모델에 여유를 남기는 것을 설계 목표로 내세우고, Gemma 4 26B보다 VRAM을 훨씬 적게 쓴다고 비교한다. — [NVIDIA, 2026-10-27](https://developer.nvidia.com/blog/nvidia-rtx-spark-powers-neural-rendering-and-ai-characters-in-games/)
- SkyrimNET(MinLL의 Skyrim 모드): 클라우드와 로컬 추론을 모두 지원하고 여러 모델을 쓸 수 있다. NVIDIA가 Bolt 시험장으로 추천했다. — [NVIDIA, 2026-10-27](https://developer.nvidia.com/blog/nvidia-rtx-spark-powers-neural-rendering-and-ai-characters-in-games/)
- 상용 출시·베타 모델 크기 정리:

  | 타이틀 | 모델 | 크기 | VRAM·사양 | 상태 | 출처 |
  |---|---|---|---|---|---|
  | inZOI | Minitron | "0.5B"(표기 모호) | 약 1GB | 출시 | [NVIDIA](https://www.nvidia.com/en-us/geforce/news/nvidia-ace-naraka-bladepoint-inzoi-launch-this-month/), [PC Gamer](https://www.pcgamer.com/hardware/graphics-cards/with-nvidia-ace-taking-up-1-gb-of-vram-in-inzoi-team-green-will-need-to-up-its-memory-game-if-ai-npcs-take-off-in-pc-gaming) |
  | PUBG Ally | Minitron | 2B | 총 8GB GPU에서 동작 | 베타 | [NVIDIA](https://developer.nvidia.com/blog/how-krafton-built-pubg-ally-a-co-playable-character-powered-by-nvidia-ace/) |
  | Mecha BREAK | Nemotron-4 | 4B INT4 | 약 2GB | 데모 | [NVIDIA](https://developer.nvidia.com/blog/deploy-the-first-on-device-small-language-model-for-improved-game-character-roleplay) |

- inZOI 성능 평: Gamepressure는 RTX 5000이나 상위 4000을 언급하며 "실험 기능"이라고 했다. [발표·언론] — [Gamepressure](https://www.gamepressure.com/newsroom/inzoi-implements-experimental-feature-called-smart-zoi-you-must-h/ze7c04). 플레이어들은 설정 하락과 밤 시간대 성능 저하를 보고했다 [스니펫] — [Steam 토론](https://steamcommunity.com/app/2456740/discussions/0/599648576856951407), [Game8](https://game8.co/games/inZOI/archives/503385). 일본어 가이드는 4K High에서 게임 전체 VRAM이 최대 11~12GB에 이른다고 했다 [스니펫] — [gaming-st](https://gaming-st.com/pc-games/inzoi-heavy-settings-guide/)
- 연구 벤치마크 ROAR는 지연표에 Qwen-3.5 9B와 Gemma-4 E4B를 넣었다. 중앙값은 약 65~100ms이고, 큰 API 모델은 약 1.5~3.2s다. 하드웨어는 확인하지 못했다. [스니펫] — [arXiv 2610.24282](https://arxiv.org/pdf/2610.24282)

### Inferences
- 9B(약 7.9GB)는 업계 출하 범위의 2~8배다. 출하 사례 중 그 크기를 받아들인 것은 "LLM 전용 8GB + 최소 12GB"를 사양으로 건 AI People뿐이다. 그 경우도 기본값은 클라우드이고 로컬은 선택이다.
- 상용 게임이 큰 모델을 피하는 이유로 공개된 것은 모두 VRAM 여유다. "게임이 남긴 VRAM에 맞춰 양자화"(PUBG), "그래픽 렌더링 여유"(Bolt)가 그 예다. 그러니 9B의 프레임 문제는 VRAM 경합과 GPU 시분할이 원인일 가능성이 높다.
- 어떤 게임도 7B 이상 로컬 실행의 fps를 공개하지 않았다. 9B 실측은 이 연구가 직접 재는 것 말고는 비교할 기준이 없다.

### Gaps
- 7B 이상 로컬 게임 실행의 fps·프레임 시간 측정치는 어디서도 찾지 못했다.
- AI People 로컬 모드의 모델명, 출시 뒤 플레이어 성능 반응은 확인하지 못했다.
- inZOI Smart Zoi의 공식 fps 영향 수치는 없다. 제3자 벤치마크(GameGPU 등)가 Smart Zoi를 켜고 쟀는지도 확인하지 못했다. — [GameGPU inZOI 벤치마크(미열람)](https://en.gamegpu.com/test-gpu/rts-strategii/inzoi-test-gpu-cpu)

---

## Q5. 로컬 LLM을 대사가 아니라 적 AI·전술 결정에 쓰는 게임

### Takeaway
출시된 상용 게임에서 로컬 LLM이 적의 전술을 직접 정하는 사례는 찾지 못했다. 게임 행동을 정하는 가장 가까운 사례는 셋이다:
- 아군 PUBG Ally: SLM이 의도를 행동으로 바꾸고 행동 트리가 실행한다.
- NARAKA AI 팀원
- 조언형 PHARAOH advisor

연구 쪽(Vox Deorum)은 지연·비용 때문에 LLM에게 상위 전략만 맡기고 전술은 기존 AI에 맡기는 계층 구조를 택한다.

### Cited Findings
- PUBG Ally: SLM이 게임 행동을 행동 트리에 넘기고, 이동·조준·즉각 전투는 행동 트리가 게임 틱으로 처리한다(아군이며 적이 아님). — [NVIDIA, 2026-06-25](https://developer.nvidia.com/blog/how-krafton-built-pubg-ally-a-co-playable-character-powered-by-nvidia-ace/)
- NARAKA AI 팀원은 함께 싸우며 "making plays"를 하고, inZOI Smart Zoi는 행동과 일정을 정한다(생활 시뮬레이션). — [NVIDIA, 2025-03-13](https://www.nvidia.com/en-us/geforce/news/nvidia-ace-naraka-bladepoint-inzoi-launch-this-month/)
- PHARAOH advisor는 전략 게임에서 플레이어에게 조언만 하고 AI 세력을 조종하지는 않는다. — [NVIDIA ACE for Games](https://developer.nvidia.com/ace-for-games)
- Vox Deorum (arXiv 2512.18564, 2025-12-21) — [arXiv](https://arxiv.org/abs/2512.18564)
  - Civilization V에서 LLM은 거시 전략을, Vox Populi 알고리즘 AI는 전술 실행을 맡는다.
  - 오픈소스 LLM 2개를 써서 2,327판을 두었고, 경쟁력 있는 결과와 서로 다른 플레이 스타일이 나왔다.
  - 계층으로 나눈 이유로 긴 호흡의 복잡성과 LLM의 지연·비용을 들었다.
  - 로컬 실행인지는 초록에 없다.
- STAR 벤치마크: 추론형 모델은 턴제에서 잘하지만, 실시간에서는 추론 지연 때문에 빠른 지시형 모델에 진다. [스니펫] — [arXiv 2603.09337](https://arxiv.org/html/2603.09337v1)
- LLM NPC 체계적 매핑 연구: 지연을 가장 큰 실무 장벽으로 꼽았다. 사용자 연구 대부분은 턴제나 텍스트 전용이라 지연을 견딘다고 봤다. 작은 모델은 지연을 줄이지만 일관성을 일부 잃는다고 했다. [스니펫] — [arXiv 2611.05427](https://arxiv.org/pdf/2611.05427)
- Street Fighter 연구: 프롬프트를 잘 짠 소형 로컬 LLM은 충분히 빠르면 효과적인 기술을 고른다. [스니펫] — [arXiv 2505.19481](https://arxiv.org/pdf/2505.19481)
- Battle vs LLM(itch.io): 플레이어가 지시문을 쓰면 LLM이 게임 중에 전술을 바꾼다. 로컬인지는 모른다. [스니펫] — [itch.io](https://elrok.itch.io/battle-vs-llm)
- AI Roguelite(Steam): AI가 실시간으로 게임 메커닉 결정을 내린다. 실행 방식은 모른다. [스니펫] — [Steam](https://store.steampowered.com/app/1889620/AI_Roguelit)

### Inferences
- 로컬 LLM이 적 전술을 맡는 턴제 상용 게임은 비어 있는 영역이다. 지연을 견딜 수 있는 턴제 구조가 이 용도에 유리하다는 점은 매핑 연구와 STAR가 뒷받침한다.
- 업계 사례(PUBG Ally)와 연구 사례(Vox Deorum)는 공통으로 "LLM은 상위 의도·전략, 규칙/알고리즘 AI는 실행"으로 나눈다. 이렇게 나누면 LLM 호출 수와 토큰이 줄어 작은 모델이나 낮은 호출 빈도로도 버티기 쉽다.

### Gaps
- 게임플레이 결정을 내리는 SLM의 fps·지연 측정치는 어느 게임도 공개하지 않았다.
- Battle vs LLM과 AI Roguelite의 실행 방식(로컬 여부, 모델)은 확인하지 못했다.
- Vox Deorum의 모델명, 턴당 지연·비용은 본문을 열지 못해 모른다.
