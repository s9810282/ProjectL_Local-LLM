# 로컬 LLM 추론과 실시간 렌더링이 한 PC에서 부딪히는 원리와 해결책 (GPU·CPU 경합, 스케줄링)

조사일 2026-12-15. 출처는 줄마다 링크로 달았다.

표시 규칙:
- [측정] 누군가 실제로 잰 수치. [벤더 주장] 제조사가 숫자 없이, 또는 자기 조건에서만 주장한 것. [문서] 제조사 문서의 동작·사양 설명. [일화] 포럼·게이머 보고. [로컬 코드] 이 저장소에 설치된 LLM for Unity 패키지(`Library/PackageCache/ai.undream.llm@9931a9ea4690`)를 직접 읽은 것.
- (원문) = 페이지를 열어 읽음. (검색 요약) = 검색 결과 요약만 봄, 원문 미열람.

비교 기준이 되는 우리 측정(조사 의뢰서 기준): 4B Q4_K_M 빌드, 60fps 제한에서 대기 중 거의 60fps(최장 프레임 17–69 ms, PC 전체 CPU 약 20%), 요청은 게임 밖보다 약 1.5배 느림, GPU가 프레임 제한 때문에 클럭을 낮춤. 에디터·프레임 제한 없음에서는 답이 2.2배 느리고 프레임이 끊김. 가장 큰 끊김은 모델 로딩(한 프레임 0.5–3 s, IL2CPP가 Mono보다 짧음).

## 1. GPU는 그래픽 작업과 CUDA/compute 작업을 어떻게 나눠 돌리나 (시분할·문맥 전환·HAGS·우선순위, NVIDIA CiG/ACE)

### Takeaway
서로 다른 GPU 문맥(context)은 기본적으로 시분할(time slicing)로 번갈아 돈다. 지금의 llama.cpp(LlamaLib 포함)는 게임 그래픽과 별개의 CUDA 문맥을 만들므로 게임과 GPU를 "동시에 나눠 쓰기"보다 "번갈아 쓰기"에 가깝다. NVIDIA의 해법은 CUDA 작업을 게임의 그래픽 문맥 안에 넣어 같이 돌리고 우선순위 힌트를 주는 CUDA in Graphics(CiG)다. 이를 쓰려면 게임의 D3D12 장치·그래픽 큐를 넘겨야 하고, 공식 llama.cpp에는 없어 패치가 필요하다. CiG를 켜고 끈 프레임 시간 비교는 공개된 것을 찾지 못했다.

### Cited Findings
**시분할과 문맥 전환 (CUDA 쪽 연구)**
- [측정] MPS 없이 여러 프로세스가 한 GPU를 쓰면 CUDA 스케줄러가 프로세스를 번갈아 돌리며, 한 시간 조각(slice) 동안에는 한 프로세스의 커널만 돈다. Ampere RTX 3090에서 측정한 결과 성능은 예측 가능하지만 이용률이 낮은 경우가 많았다. NVIDIA가 시분할 세부를 공개하지 않아 측정으로 역추적했다 (2021) — [arXiv 2110.00459 "Characterizing Concurrency Mechanisms for NVIDIA GPUs under Deep Learning Workloads"](https://arxiv.org/pdf/2110.00459) (검색 요약)
- [문서/연구] 시분할 아래에서는 다른 프로세스의 커널이 시간상 겹치지 않으며, MPS는 모든 클라이언트 커널을 한 공유 문맥에 넣어 시분할 전환이 일어나지 않게 한다 (2026-11 프리프린트) — [arXiv 2611.25091 "Berth"](https://arxiv.org/pdf/2611.25091) (검색 요약)
- [일화] NVIDIA 포럼에서 "DEFAULT 모드에서 다른 프로세스 커널이 겹친다"는 보고가 나왔다가 작성자가 처음 설명이 틀렸다고 정정했다 — [NVIDIA Developer Forums](https://forums.developer.nvidia.com/t/cuda-kernels-from-different-process-can-run-concurrently-same-performance-with-mps-on-and-off/60789) (검색 요약)
- [연구] 다른 프로세스의 GPU 문맥은 시분할되며, CUDA 프로세스와 그래픽 프로세스가 실시간 작업을 방해할 수 있다고 적은 논문 — [NSF PAR 10527894](https://par.nsf.gov/servlets/purl/10527894) (검색 요약. 제목·세부 미확인)

**Windows 쪽 스케줄러 (WDDM 선점, HAGS)**
- [문서] Windows 8(WDDM 1.2)부터 GPU DMA 패킷 선점을 끌 수 없고, TDR(장치 재설정) 전에 선점 요청을 반드시 보낸다. 드라이버는 선점 단위를 `D3DKMDT_PREEMPTION_CAPS`로 알리며, DMA 버퍼 중간에서 선점할 수 있는 하드웨어가 사용자 경험이 낫다. 오래 걸리고 선점이 안 되는 패킷은 TDR로 GPU가 반복 재설정될 수 있다 — [Microsoft Learn, GPU preemption](https://learn.microsoft.com/en-us/windows-hardware/drivers/display/gpu-preemption) (검색 요약)
- [문서] 하드웨어 가속 GPU 스케줄링(HAGS, 2020-06-30 발표): 예전에는 높은 우선순위 CPU 스레드가 GPU 작업을 조정했는데, HAGS는 빈번한 일(퀀텀 관리, GPU 엔진 간 문맥 전환)을 GPU의 전용 스케줄링 프로세서로 옮긴다. 우선순위와 어느 앱이 먼저인지는 여전히 Windows가 정한다. 당시 Windows 10 2004에서 선택 사항(기본 꺼짐), WDDM 2.7 드라이버 필요. 지연 개선 수치는 제시하지 않았다 — [DirectX Developer Blog](https://devblogs.microsoft.com/directx/hardware-accelerated-gpu-scheduling/) (원문)

**NVIDIA CiG / NVIGI(In-Game Inferencing SDK)**
- [문서] NVIGI는 D3D 플러그인에는 D3D async compute를, CUDA 플러그인에는 CUDA in Graphics(CiG)를 쓴다. 드라이버 인터페이스로 CUDA 대 D3D 그래픽, D3D compute 대 D3D 그래픽의 상대 우선순위를 정한다. 추론과 그래픽이 GPU에서 "병렬로 돌 수 있다"고 적었다 — [NVIGI 1.6.0 "GPU Scheduling for AI"](https://docs.nvidia.com/nvigi-sdk/1.6.0/docs/nvigi_core/docs/GpuSchedulingForAI.html) (원문)
- [문서] 지원 조합과 최소 드라이버(같은 문서): CUDA+D3D 그래픽 최적화(575.00), CUDA+Vulkan 그래픽 최적화(580.88), D3D compute+D3D 그래픽 최적화(580.88), D3D compute+Vulkan 그래픽·Vulkan compute+D3D 그래픽·Vulkan compute+Vulkan 그래픽은 "Not optimized". Vulkan 기반 스케줄링은 "향후 릴리스 예정" — [NVIGI 1.6.0](https://docs.nvidia.com/nvigi-sdk/1.6.0/docs/nvigi_core/docs/GpuSchedulingForAI.html) (원문)
- [문서] "CUDA는 Windows 10과 11에서 하드웨어 스케줄링(HAGS)이 켜져 있어야 한다", Windows 11은 기본으로 켜져 있다 — [NVIGI 1.6.0](https://docs.nvidia.com/nvigi-sdk/1.6.0/docs/nvigi_core/docs/GpuSchedulingForAI.html) (원문)
- [문서] 스케줄링 모드: `kPrioritizeGraphics`(게임 FPS 최대화 시도), `kPrioritizeCompute`(추론 지연 최소화 시도), `kBalance`. NVIGI 기본은 kBalance, 일반 CUDA 사용 시 기본은 kPrioritizeCompute. 이 모드들은 GPU 스케줄링 하드웨어에 주는 "힌트"이고 결과는 작업량·GPU 종류에 따라 다르다. `SetGpuInferenceSchedulingMode()`로 언제든 바꿀 수 있고, `evaluate()`가 띄운 커널에 적용되며 그 커널은 `evaluate()`가 돌아온 뒤에도 돌 수 있다. Vulkan 그래픽과는 모드가 지원되지 않는다 — [NVIGI 1.6.0](https://docs.nvidia.com/nvigi-sdk/1.6.0/docs/nvigi_core/docs/GpuSchedulingForAI.html) (원문)
- [문서] CUDA 제약: CiG 문맥은 compute 전용 CUDA 문맥과 호환되지 않고, 여러 CUDA 문맥은 권장하지 않으며, CUDA 가상 메모리(VMM)와 `cudaMallocAsync`는 지원되지 않는다. 연결 방법은 게임의 그래픽 큐를 `d3d12Parameters.queue`에 넣어 NVIGI 인스턴스에 체인하는 것(UE5 예시는 `GDynamicRHI`, `RHIGetCommandQueue()`로 얻음). 페이지에 GPU 세대 요구는 적혀 있지 않다 — [NVIGI 1.6.0](https://docs.nvidia.com/nvigi-sdk/1.6.0/docs/nvigi_core/docs/GpuSchedulingForAI.html) (원문)
- [문서] 시간 재는 법: AI가 GPU 실행 유닛 10%를 1 ms 쓰고 그래픽이 나머지 90%를 병렬로 쓸 때 타임스탬프 쿼리는 AI 비용을 1 ms로 잘못 보고한다. `D3D12_QUERY_TYPE_TIMESTAMP`나 CUDA 이벤트로 AI 비용을 재지 말고, AI 기능을 켜고 끄는 스위치를 두어 전체 프레임 시간 차이를 비교하라 — [NVIGI 1.6.0](https://docs.nvidia.com/nvigi-sdk/1.6.0/docs/nvigi_core/docs/GpuSchedulingForAI.html) (원문)
- [문서] "공식 llama.cpp는 게임용으로 GPU 스케줄러를 설정하지 않는다." NVIDIA가 CiG를 켜는 llama.cpp 패치를 배포: CiG 공유 메모리 한도를 지키는 커널 선택, 앱이 llama.cpp의 CUDA 스트림을 받아 CiG 우선순위를 거는 `ggml_backend_get_cuda_streams()` 추가, llama-bench에 D3D 장치로 CiG 초기화·작업 종류(우선순위) 설정 코드 추가. 요구: CUDA Toolkit 12.8(CiG 호환 cuBLAS), VS2022, `GGML_CUDA_NO_VMM=ON`, `cig_scheduler_settings.dll`. Windows 전용 — [NVIGI 1.6.0 "llama.cpp patch for enabling CIG without using IGI"](https://docs.nvidia.com/nvigi-sdk/1.6.0/docs/nvigi_core/docs/llamacpp_CIG_patch.html) (원문)
- [측정, 기준선 없음] 같은 페이지 예시: RTX 5070 12 GB, Qwen3-4B Q4_1(2.41 GiB), ngl 99, CiG 켬 상태에서 pp512 4992 t/s, tg128 150 t/s, CiG 공유 메모리 한도 84992 bytes, 커널 5615개가 "background"로 태깅됨. CiG 끈 비교나 프레임 시간은 없다. 빌드 `44dbe8c52 (9067)` — [NVIGI llama.cpp CIG patch](https://docs.nvidia.com/nvigi-sdk/1.6.0/docs/nvigi_core/docs/llamacpp_CIG_patch.html) (원문)
- [벤더 주장] NVIGI 소개 글(2025-02-20): CiG로 AI를 렌더링과 함께 돌리며 "프레임 레이트 영향을 최소화"한다고 하나 벤치마크 수치·조건은 없다. 게임은 D3D12 장치와 그래픽 큐를 `IHWICuda`의 `enableComputeInGraphics`로 넘긴다. UE5 연동만 설명하고 Unity 플러그인 언급은 없다. `vramBudgetMB` 설정은 있으나 권장값은 없다 — [NVIDIA Technical Blog](https://developer.nvidia.com/blog/bring-nvidia-ace-ai-characters-to-games-with-the-new-in-game-inference-sdk) (원문)
- [문서] NVIGI 문서판이 1.1.0, 1.3.0, 1.5.0, 1.6.0으로 이어진다(같은 "GPU Scheduling for AI" 페이지). 1.3판에도 CUDA 575.00/580.88, D3D compute 580.88, Vulkan compute "Not optimized" 표가 있다 — [NVIGI 1.3.0](https://docs.nvidia.com/nvigi-sdk/1.3.0/docs/nvigi_core/docs/GpuSchedulingForAI.html), [NVIGI 1.1.0](https://docs.nvidia.com/nvigi-sdk/1.1.0/docs/nvigi_core/docs/GpuSchedulingForAI.html) (검색 요약)

**ACE 출시 게임 사례 (inZOI)**
- [벤더 주장] NVIDIA는 inZOI와 NARAKA: BLADEPOINT에 ACE 자율 캐릭터가 들어간다고 발표 — [NVIDIA GeForce News](https://www.nvidia.com/en-us/geforce/news/nvidia-ace-naraka-bladepoint-inzoi-launch-this-month/) (검색 요약)
- [보도] inZOI의 ACE가 VRAM 약 1 GB를 쓴다는 기사 — [PC Gamer](https://www.pcgamer.com/hardware/graphics-cards/with-nvidia-ace-taking-up-1-gb-of-vram-in-inzoi-team-green-will-need-to-up-its-memory-game-if-ai-npcs-take-off-in-pc-gaming) (검색 요약, 제목 기준)
- [팬 위키, 비공식] Smart Zoi는 약 0.5B Mistral NeMo Minitron을 로컬 GPU에서 돌리고 VRAM 약 1 GB, 최소 RTX 3060 8 GB. Smart Zoi를 켜면 게임이 모든 그래픽 설정을 한 단계씩 자동으로 낮추고, 모델을 돌릴 Zoi 수를 제한할 수 있다(동시 추론 수를 줄여 GPU 사용을 줄임) — [thegameswiki inZOI Smart Zoi](https://thegameswiki.com/inzoi/wiki/smart-zoi) (검색 요약)
- [일화] RTX 4090에서도 프레임이 20fps 아래로 떨어졌다는 플레이어 보고(검증 안 됨) — [KrASIA](https://kr-asia.com/inzoi-is-what-happens-when-the-sims-meets-ai-and-the-results-are-gloriously-unstable) (검색 요약)

### Inferences
- LlamaLib 2.0.5는 공식 llama.cpp를 감싼 것이므로 CiG가 꺼져 있다고 보는 게 맞다(NVIDIA 문서의 "공식 llama.cpp는 설정하지 않음"과 LlamaLib 코드에 D3D 장치를 받는 경로가 없음에 근거). 따라서 Unity의 그래픽 문맥과 LlamaLib의 CUDA 문맥은 시분할로 번갈아 돈다고 보는 게 자연스럽다.
- 우리 측정의 해석: 60fps 제한 빌드에서는 한 프레임(16.7 ms) 중 렌더링이 끝난 남는 시간을 CUDA가 쓰므로 게임은 거의 60fps를 지키고 추론은 1.5배 느려진다. 에디터·무제한에서는 그래픽이 항상 일거리를 갖고 있어 두 문맥이 시간을 반씩 나누는 꼴이 되어 추론은 2.2배 느려지고, CUDA 조각이 도는 동안 프레임이 밀려 끊긴다. 위 시분할 연구와 맞는 그림이지만, 그래픽 대 CUDA 시분할의 조각 길이는 공개되지 않아(Gaps) 숫자로 확인할 수는 없다.
- 디코드(토큰 생성)는 메모리 대역폭에 묶인 작업이라 CiG로 동시에 돌려도 L2·VRAM 대역폭 경합은 남는다(6절 PairSight의 L2·DRAM 경합 결과에서 유추).
- Unity에서 CiG를 쓰려면 (1) Unity 그래픽 API가 D3D12(또는 Vulkan)여야 하고 (2) 네이티브 플러그인으로 Unity의 D3D12 장치·명령 큐를 얻어 (3) CiG 패치를 적용해 다시 빌드한 llama.cpp(CUDA 12.8, NO_VMM)에 넘겨야 한다. LlamaLib을 다시 빌드해야 하므로 학기 안에 하기엔 범위가 크다. 대신 NVIDIA 문서의 "AI 켬/끔 전체 프레임 시간 비교" 측정법은 지금 바로 쓸 수 있다.
- GPU가 프레임 제한으로 클럭을 내린 뒤 요청이 오면 낮은 클럭에서 시작한다. NVIDIA 제어판의 앱별 "전원 관리 모드: 최대 성능 선호" 같은 설정으로 이 손실이 줄어드는지는 시험해 볼 만한 가설이다(출처 없음, 미검증).

### Gaps
- 그래픽 문맥과 CUDA 문맥 사이 시분할 조각 길이, 전환 비용, Windows가 주는 기본 우선순위는 공개 자료를 찾지 못했다.
- CiG 켬/끔의 프레임 시간 측정(NVIDIA 자체든 제3자든)은 찾지 못했다. 패치 페이지 수치는 CiG 켠 상태 하나뿐이다.
- NVIGI 표의 "D3D Graphics"가 D3D11도 포함하는지 확인하지 못했다(예시는 모두 D3D12). Unity 6에서 이 프로젝트의 Windows 그래픽 API가 D3D11인지 D3D12인지 확인해야 한다.
- Unity 네이티브 플러그인 인터페이스로 D3D12 명령 큐를 얻는 정확한 API(IUnityGraphicsD3D12 계열)는 이번에 출처로 확인하지 않았다.
- inZOI 관련 수치는 팬 위키·기사 제목·일화 수준이다. 공식 프레임 시간 측정은 없다.

## 2. 게임 부드러움에 영향을 주는 llama.cpp 설정 (GPU 층 수, 스레드, batch/ubatch, flash attention, KV 캐시, 문맥 길이, mmap/mlock, 워밍업, 별도 프로세스·낮은 우선순위)

### Takeaway
llama.cpp에는 CPU 쪽 경합을 줄이는 손잡이(스레드 수, `--prio`, `--poll`, CPU 마스크)와 VRAM을 맞추는 손잡이(`-ngl`, `--fit`, KV 형식, 문맥 길이)가 다 있지만, LLM for Unity가 LlamaLib에 넘기는 것은 스레드 수·GPU 층 수·문맥 길이·batch 크기·flash attention·슬롯 수뿐이다. 이 손잡이들이 같이 도는 게임의 프레임 시간에 주는 영향을 잰 공개 측정은 찾지 못했다.

### Cited Findings
**llama.cpp 옵션 (llama-server README, 2026-12 master)** — 모두 [llama.cpp tools/server/README.md](https://raw.githubusercontent.com/ggml-org/llama.cpp/master/tools/server/README.md) (원문, 앞 100k자)
- [문서] `-ngl, --gpu-layers N`: "VRAM에 둘 최대 층 수, 정확한 수 또는 'auto'/'all'", 기본 auto.
- [문서] `--fit [on|off]`: 지정하지 않은 인자를 장치 메모리에 맞게 조정, 기본 on. `-fitt, --fit-target`: 장치별 남길 여유, 기본 1024(MiB).
- [문서] `-t, --threads N` 생성 스레드 수, 기본 -1. `-tb, --threads-batch N` 프롬프트 처리 스레드 수, 기본 -t와 같음.
- [문서] `--prio N`: 프로세스/스레드 우선순위 low(-1), normal(0), medium(1), high(2), realtime(3), 기본 0. `--prio-batch N`: 0–3, 기본 0.
- [문서] `--poll <0...100>`: 일을 기다릴 때의 폴링 수준(0 = 폴링 없음), 기본 50.
- [문서] `-C, --cpu-mask M`(16진 CPU 친화 마스크), `-Cr, --cpu-range lo-hi`.
- [문서] `-b, --batch-size N` 논리 최대 배치, 기본 2048. `-ub, --ubatch-size N` 물리 최대 배치, 기본 512.
- [문서] `-fa, --flash-attn [on|off|auto]` 기본 auto. `-ctk/-ctv` KV 캐시 K/V 형식, 기본 f16. `-c, --ctx-size N` 기본 0(= 모델에서 읽음).
- [문서] `-lm, --load-mode` 기본 auto, 값 `mlock`("모델을 RAM에 붙잡아 스왑·압축 방지"), `mmap`("모델을 메모리 매핑"). 이 README에는 별도의 `--mlock`, `--no-mmap` 항목이 없다.
- [문서] `--warmup, --no-warmup`: "빈 실행으로 워밍업", 기본 켜짐.
- [문서] `-dev, --device <dev1,...>` 오프로드할 장치 목록(none = 오프로드 안 함), `--list-devices`, `-mg, --main-gpu`, `-sm, --split-mode {none,layer,row,tensor}`.
- [문서] `--cache-prompt` 기본 켜짐, `--cache-reuse N`(KV 이동으로 캐시 재사용할 최소 조각, 기본 0), `-cram, --cache-ram N` 기본 8192 MiB, `--slot-save-path`(슬롯 KV 캐시 저장 경로), `POST /slots/{id}?action=save|restore`. `-np, --parallel N` 기본 -1(자동), `-kvu` 통합 KV 버퍼.
- [측정/일화] ubatch는 "한 번의 커널 실행에 GPU로 보내는 토큰 수"이고 토큰 생성이 아니라 프롬프트 처리에 관여한다는 설명들. ubatch와 UI 끊김을 직접 연결한 보고는 찾지 못했다 — [llama.cpp discussion #6328](https://github.com/ggml-org/llama.cpp/discussions/6328), [ubatch 설정 글](https://localguy-theta.vercel.app/posts/llamacpp-ubatch-size-optimization-guide/) (검색 요약)
- [일화] 8 GB GPU 하나에 모델 둘(LLM+TTS)을 올린 음성 비서에서, 문장마다 LLM이 TTS를 기다리게(직렬화) 하자 끊김이 사라졌다는 보고 — [Hugging Face Forums](https://discuss.huggingface.co/t/two-models-on-one-8-gb-gpu-making-the-llm-wait-for-the-tts-after-every-sentence-stopped-my-voice-assistant-from-stuttering/190635) (검색 요약, 제목 기준)

**LLM for Unity(LlamaLib 2.0.5)가 실제로 넘기는 것**
- [로컬 코드] `LLM`이 노출하는 값: `numThreads`(-1 = 가능한 스레드 전부), `numGPULayers`(0 = CPU만), `parallelPrompts`(-1 = 클라이언트 수로 자동), `contextSize`(0 = 모델 기본값), `batchSize`, `flashAttention` — `Runtime/LLM.cs` 104–177행
- [로컬 코드] 이 값들은 `LLMService.CreateLLM(llmlib, modelPath, numSlots, effectiveThreads, numGPULayers, flashAttention, contextSize, batchSize, embeddingsOnly, loraPaths)` 하나로 넘어간다. 이 호출에는 우선순위(`--prio`), 폴링(`--poll`), CPU 마스크, ubatch, KV 형식, 장치 선택 인자가 없다 — `Runtime/LLM.cs` 508–510행
- [로컬 코드] `numGPULayers > 0`이면 GPU 라이브러리부터 차례로 시도하고, GPU 라이브러리는 `LLMService_Supports_GPU()`가 거짓이면 건너뛰어 다음(결국 CPU) 라이브러리로 넘어간다 — `Runtime/LLM.cs` 464–465행, `Runtime/LlamaLib/LlamaLib.cs` 776–864행
- [로컬 코드] 원격 서버 모드가 있고, 시작 시 로그에 `llamalib_win-x64_server.exe {명령}` 형태의 "Deploy server command"를 찍는다(같은 설정을 별도 프로세스 서버로 띄울 때 쓰는 명령) — `Runtime/LLM.cs` 471–481, 514–522행

### Inferences
- GPU 층 수(부분 오프로드): GPU 층을 줄이면 GPU 경합을 CPU 경합으로 바꾸는 셈이다. 9B(실행 중 약 7.9 GB)는 8 GB 이하 GPU에서 게임과 같이 올라갈 수 없어 일부 층이 CPU로 가고, 그 층은 CPU 스레드로 계산되어 Unity 메인·렌더·잡 스레드와 다툰다. 12 GB인 RTX 3060에서도 9B를 올리면 게임에 남는 VRAM은 약 4 GB다.
- 스레드 수: LLM for Unity 기본 `numThreads = -1`(전부)은 CPU로 넘어간 층이 있을 때 게임 스레드와 정면으로 부딪힌다. 물리 코어 수보다 작게 묶는 것이 첫 시험 대상이다(어느 정도가 좋은지 수치 근거는 없음).
- `--poll` 기본 50은 GPU 결과를 기다리는 동안 CPU를 바쁘게 돌리는 쪽이다. 0이면 CPU 사용은 줄고 지연은 약간 늘 것으로 보인다. LlamaLib이 이 값을 바꿀 길을 열어 두었는지는 확인 못 함(Gaps).
- ubatch: 프롬프트 처리 때 GPU로 한 번에 보내는 덩어리 크기이므로, 줄이면 GPU 한 번 점유 시간이 짧아져 렌더링과 더 잘게 번갈아 돌 수 있다(6절 Heimdall의 "잘게 쪼개 선점 흉내" 원리와 같음). 대신 프롬프트 처리 처리량이 줄어든다. LLM for Unity의 `batchSize`가 n_batch인지 n_ubatch인지 둘 다인지 확인 못 함.
- 문맥 길이: `contextSize = 0`이면 모델 기본 문맥 길이를 쓰므로 모델 기본값이 크면 KV 캐시가 VRAM을 크게 먹는다. 턴제 프롬프트 길이에 맞게 명시하는 것이 게임에 VRAM을 남기는 가장 싼 방법이다. flash attention과 KV 양자화(q8_0 등)도 KV 메모리를 줄이지만, KV 형식은 LLM for Unity에서 노출되지 않았다.
- `--fit`(기본 1 GiB 여유)은 최신 llama.cpp의 기능이다. LlamaLib 2.0.5가 이 기능을 담은 llama.cpp 판인지는 확인하지 못했다. 담았더라도 "1 GiB 여유"는 LLM 혼자 쓸 때 기준이므로 게임이 쓸 VRAM은 따로 계산해야 한다.
- 별도 프로세스·낮은 우선순위: 프로세스 우선순위(`--prio low`)는 CPU 스케줄링에만 듣는다. GPU 쪽에서는 in-process LlamaLib도 이미 Unity와 다른 CUDA 문맥을 쓰므로 프로세스를 나눠도 시분할 구조는 같다(1절). 별도 프로세스의 이점은 CPU 우선순위·코어 묶기를 OS 수준에서 걸 수 있고 충돌이 게임을 죽이지 않는다는 것, 비용은 HTTP 통신과 배포 복잡도다.
- mmap/mlock·워밍업: LLM for Unity는 GGUF 로딩을 이미 백그라운드 스레드에서 하므로(4절), 로딩 끊김의 주범은 GGUF 읽기보다 메인 스레드의 DLL 적재일 가능성이 크다. llama.cpp의 빈 실행 워밍업(기본 켜짐)은 첫 요청 지연을 로딩 쪽으로 옮기는 효과가 있다.

### Gaps
- `-ngl`, `-t`, `-ub`, `-fa`, KV 형식, `--prio`, `--poll`이 같이 도는 게임의 프레임 시간에 주는 영향을 잰 공개 측정은 찾지 못했다. 직접 재야 한다(NVIDIA 문서의 켬/끔 비교법).
- LlamaLib 2.0.5가 어느 llama.cpp 커밋 기반인지, `--prio`/`--poll`/`-ub`/`-ctk`/`-dev` 같은 추가 인자를 넘기는 경로(예: 명령 문자열)가 있는지 이번에 확인하지 못했다.
- Windows에서 CUDA MPS를 쓸 수 있는지는 출처로 확인하지 않았다(위 MPS 자료는 데이터센터·Linux 맥락).

## 3. 추론을 NPU나 내장 GPU로 옮겨 외장 GPU를 비우기 (DirectML, ONNX Runtime GenAI, Windows ML, Copilot+ PC, AMD Ryzen AI, Intel NPU)

### Takeaway
2025년 9월 Windows ML이 정식 출시되어 NPU·GPU 실행 공급자(EP)를 Windows가 배포·갱신하게 되었고 DirectML은 유지 보수만 하는 단계로 넘어갔다. 다만 NPU EP는 Windows 11 24H2 이상이 필요하고, 모델은 ONNX(OGA)나 OpenVINO 형식이어야 하며, 공개된 NPU 속도는 대부분 벤더 수치다. 4B–9B급 NPU 속도는 벤더 기준 대략 초당 수십 토큰 이하이고, 독립 측정은 드물다. LlamaLib의 백엔드(cuBLAS, Vulkan, tinyBLAS, CPU)에는 NPU 경로가 없다.

### Cited Findings
**Microsoft 스택**
- [문서] Windows ML 정식 출시(2025-09-23). Windows가 ONNX Runtime과 실행 공급자 배포·유지를 앱 개발자 대신 맡는다 — [Windows Developer Blog](https://blogs.windows.com/windowsdeveloper/2025/09/23/windows-ml-is-generally-available) (검색 요약)
- [문서] Windows ML은 IHV별 NPU·GPU·CPU를 EP로 쓰며 EP는 Windows Update로 설치·갱신된다. NPU·특정 GPU용 하드웨어 최적화 EP는 Windows 11 24H2(빌드 26100) 이상이 필요하고, CPU와 DirectML GPU는 지원되는 모든 Windows 버전에서 돈다 — [Microsoft Learn, supported execution providers](https://learn.microsoft.com/en-in/windows/ai/new-windows-ml/supported-execution-providers) (검색 요약)
- [문서] DirectML은 "sustained engineering"(유지 보수) 단계. 새 기능 개발은 Windows ML로 옮겼고, 새 프로젝트는 Windows ML이 설치하는 벤더별 GPU·NPU EP를 쓰라고 권한다 — [microsoft/WindowsML GitHub](https://github.com/microsoft/WindowsML) (검색 요약)
- [문서] Foundry Local v0.7이 Windows 11에서 Intel·AMD NPU 지원을 추가했고, Windows ML로 NPU/GPU/CPU를 감지해 맞는 EP를 내려받는다 (2025-09-23) — [Microsoft Foundry Blog](https://devblogs.microsoft.com/foundry/foundry-local-meets-more-silicon/). Microsoft는 Foundry Local SDK를 정식 출시로 표기 — [Microsoft Foundry on Windows](https://developer.microsoft.com/ja-jp/windows/ai). 옛 AMD 문서는 "preview"로 적어 서로 다르다(옛 문서로 보임) (모두 검색 요약)

**AMD Ryzen AI**
- [문서] AMD의 하이브리드(OGA) 흐름은 ONNX Runtime GenAI 위에서 계산이 무거운 프리필을 NPU에, 디코드를 iGPU에 맡긴다. OGA 하이브리드 실행은 Ryzen AI 300 Strix Point·Krackan Point만 지원 — [Ryzen AI docs, OGA Flow](https://ryzenai.docs.amd.com/en/latest/hybrid_oga.html) (검색 요약)
- [벤더 주장/측정] MLPerf Client v1.0 기준 Ryzen AI 9 HX 375가 Phi-3.5에서 27 TPS 이상, Ryzen AI Max+ 395 iGPU는 최대 61 TPS. 하이브리드에서 첫 토큰 시간은 NPU가 좌우한다 — [AMD technical article](https://www.amd.com/en/developer/resources/technical-articles/2025/unlocking-peak-ai-performance-with-mlperf-client-on-ryzen-ai-.html) (검색 요약)
- [벤더 주장] Ryzen AI 1.3 문서의 CPU 대비 배수: Llama-3.1-8B 첫 토큰 4.0배, 토큰/초 9.1배; Meta-Llama-3-8B 4.4배/9.3배; Phi-3.5-mini 토큰/초 7.6배(절대값 없음) — [Ryzen AI 1.3 LLM overview](https://ryzenai.docs.amd.com/en/1.3/llm/overview.html) (검색 요약)
- [벤더 주장] AMD는 LM Studio(llama.cpp)에서 Ryzen AI 300이 Lunar Lake보다 토큰 생성이 최대 27% 빠르다고 발표 (2024) — [Tom's Hardware](https://www.tomshardware.com/pc-components/cpus/ryzen-ai-300-takes-big-wins-over-intel-in-llm-ai-performance-up-to-27-percent-faster-token-generation-than-lunar-lake-in-lm-studio), [AMD blog](https://www.amd.com/en/blogs/2024/accelerating-llama-cpp-performance-in-consumer-llm.html) (검색 요약)

**Intel NPU**
- [벤더 주장/측정] Intel은 MLPerf Client v0.6에서 NPU 전체 지원을 처음 달성했다고 발표. 다른 보도에 따르면 NPU 최고 처리량 18.55 tok/s, 첫 토큰 약 1.09 s(모델명은 요약에 없음) — [Intel Newsroom](https://newsroom.intel.com/client-computing/intel-achieves-first-only-full-npu-support-mlperf-client-v0-6-benchmark), [Jon Peddie Research](https://www.jonpeddie.com/?p=48911) (검색 요약)
- [벤더 측정] Intel 백서(2025-03)에 Lunar Lake 268V의 Phi-3-mini int4, Qwen2.5-7B int4 표(OpenVINO 2024.6/GenAI)가 있으나 추출본에서 열 이름이 깨져 NPU/iGPU, 처리량/지연 구분을 못 했다 — [Intel white paper](https://www.intel.com/content/dam/www/central-libraries/us/en/documents/2025-03/decentralizing-generative-ai-inference-on-device-white-paper.pdf) (검색 요약)
- [일화 측정] Lunar Lake급에서 OpenVINO NPU로 Qwen2.5 1.5B 약 9 tok/s, 로딩 96 s. 같은 기기 llama.cpp CPU 약 22 tok/s(단어 수에서 환산한 근사치) — [DEV Community](https://dev.to/mr1azl/i-tried-running-llms-on-intels-npu-heres-what-actually-happened-5h17) (검색 요약)

### Inferences
- 이 저장소가 있는 PC의 OS는 Windows 10 Home 19045다(세션 환경 정보). 시험 PC가 같다면 Windows ML의 NPU EP(Windows 11 24H2 이상)는 쓸 수 없다.
- 우리 모델(Qwen3.5 GGUF)을 NPU로 옮기려면 OGA(ONNX)나 OpenVINO 형식으로 바꿔야 하고, Qwen3.5 구조가 그 도구들에서 지원되는지부터 확인해야 한다. LLM for Unity·LlamaLib과는 다른 런타임을 Unity에 붙여야 하므로 학기 안에 하기엔 범위가 크다.
- NPU는 공개 수치로 보아 1.5B–8B급에서 초당 10–30토큰 수준(벤더 조건)이고, 독립 일화에서는 CPU llama.cpp보다 느렸다. 턴제 적 AI처럼 짧은 답이면 쓸 만할 수도 있으나, RTX 3060 같은 외장 GPU가 있는 데스크톱에는 NPU가 없는 CPU가 많다(Copilot+ PC는 주로 노트북).
- 내장 GPU는 llama.cpp Vulkan 백엔드로 장치를 골라(`-dev`) 쓸 수 있는 구조다. 다만 iGPU는 시스템 RAM 대역폭을 CPU(그리고 Unity의 CPU 작업)와 나눠 쓰고, 데스크톱에서는 iGPU가 꺼져 있거나 없는 경우도 있다. LlamaLib이 장치 선택을 노출하는지는 확인 못 함.

### Gaps
- Qwen3.5 4B/9B를 NPU(OGA, OpenVINO)에서 돌린 측정은 찾지 못했다.
- NPU에서 LLM을 돌리는 동안 외장 GPU의 게임 프레임 시간이 실제로 회복되는지 잰 자료는 찾지 못했다.
- Unity에서 ONNX Runtime GenAI나 Windows ML을 쓰는 공식 통합 사례는 이번에 찾지 않았다.

## 4. Unity 쪽 선택지 (Inference Engine의 프레임 나눠 돌리기, 비동기 로딩, 백그라운드 스레드, 프레임 제한, LLM for Unity의 모델 로딩)

### Takeaway
Unity Inference Engine(옛 Sentis)은 `ScheduleIterable`로 모델을 층 단위로 여러 프레임에 나눠 돌릴 수 있지만 LLM 런타임은 아니다. LLM for Unity는 모델 로딩(GGUF 읽기·문맥 생성)을 이미 `Task.Run` 백그라운드 스레드에서 하는데, 그 직전의 `CreateLib()`가 메인 스레드에서 cuBLAS 계열 DLL 약 1.23 GB를 적재하고 GPU 지원을 확인한다. 우리가 본 0.5–3 s 한 프레임 끊김은 이쪽일 가능성이 크다(코드 읽기로 세운 가설, 미측정).

### Cited Findings
**Unity Inference Engine (Sentis)**
- [문서] 모델을 한 층씩 돌리려면 worker의 `ScheduleIterable`을 쓰고, 이 메서드는 `IEnumerator`를 돌려준다 — [Sentis 2.0 manual, Split inference over multiple frames](https://docs.unity3d.com/Packages/com.unity.sentis@2.0/manual/split-inference-over-multiple-frames.html) (검색 요약)
- [문서] 2.1 API는 이를 "모델 실행을 부분으로 나눠 예약, 블로킹 없음"으로 설명 — [Sentis 2.1 Worker API](https://docs.unity3d.com/Packages/com.unity.sentis@2.1/api/Unity.Sentis.Worker.html) (검색 요약)
- [문서] 옛 안내: 한 프레임에 돌리면 끊길 수 있고, 약 10프레임에 나누면 프레임당 약 5 ms로 퍼뜨릴 수 있다는 예 — [Sentis 1.3 manual, Run a model a layer at a time](https://docs.unity3d.com/Packages/com.unity.sentis@1.3/manual/run-a-model-a-layer-at-a-time.html) (검색 요약)
- [문서] Sentis는 Inference Engine으로 이름이 바뀌어 `com.unity.ai.inference` 패키지로 옮겨졌다 — [Inference Engine 2.2 manual, Run a model](https://docs.unity3d.com/Packages/com.unity.ai.inference@2.2/manual/run-a-model.html) (검색 요약)
- [문서] Meta의 Unity Inference Engine 안내: 블로킹 방식은 프레임을 멈출 수 있고, 로딩 화면에서 워밍업 추론을 하라고 권한다 — [Meta Horizon docs](https://developers.meta.com/horizon/documentation/unity/unity-ai-unity-inference-engine/) (검색 요약)
- [일화] 모델이 여럿이면 모델마다 worker를 만들고 각각 `ScheduleIterable`을 부르라는 포럼 답 — [Unity Discussions](https://discussions.unity.com/t/how-to-use-inference-over-multiple-frames-with-multiple-models/1592160) (검색 요약)

**LLM for Unity의 로딩 구조**
- [문서] README 예시는 GameObject를 끈 채 `await llm.SetModel(...)`로 모델을 정한 뒤 켜는 비동기 방식이고, 로딩 화면용 AsyncStartup 샘플과 "Async startup support" PR(#89)이 있다 — [undreamai/LLMUnity GitHub](https://github.com/undreamai/LLMUnity) (검색 요약)
- [로컬 코드] `public async void Awake()`: 빌드에서는 `await LLMManager.Setup()` 후 `await StartServiceAsync()` — `Runtime/LLM.cs` 349–366행
- [로컬 코드] `StartServiceAsync()`는 `CreateLib()`를 동기로 부른 뒤 `await CreateServiceAsync(...)` — `Runtime/LLM.cs` 417–449행. (Unity의 `async` 메서드는 `await` 뒤 이어지는 부분이 메인 스레드로 돌아와 실행되므로 `CreateLib()`는 메인 스레드에서 돈다고 판단했다. 이 동작 자체의 출처는 이번에 달지 않았다.)
- [로컬 코드] `CreateLib()` → `new LlamaLib(useGPU)` → `LoadRuntimeLibrary()`와 `LoadLibraries(gpu)`. GPU 판(cublas)은 `cudart64_12.dll`, `cublasLt64_12.dll`, `cublas64_12.dll`을 `LoadLibrary`한 뒤 `llamalib_win-x64_cublas.dll`을 적재하고 `LLMService_Supports_GPU()`로 GPU 지원을 확인한다 — `Runtime/LLM.cs` 451–466행, `Runtime/LlamaLib/LlamaLib.cs` 693–703, 795–864행
- [로컬 코드] `Assets/StreamingAssets/LlamaLib-v2.0.5`의 Windows DLL 크기: `llamalib_win-x64_cublas.dll` 683.3 MB, `cublasLt64_12.dll` 451.6 MB, `cublas64_12.dll` 95.4 MB, `cudart64_12.dll` 0.5 MB(cuBLAS 경로 합계 약 1.23 GB). `llamalib_win-x64_tinyblas.dll` 358.2 MB, `llamalib_win-x64_vulkan.dll` 66.9 MB + `vulkan-1.dll` 1.6 MB, `llamalib_win-x64_avx2.dll` 12.9 MB, runtime 5.3 MB (2026-12-15 파일 크기 확인)
- [로컬 코드] 실제 모델 적재·문맥 생성·서비스 시작은 `await Task.Run(() => { lock (staticLock) { LLMService.CreateLLM(...); ... llmService.Start(); } })` 안, 즉 백그라운드 스레드에서 한다 — `Runtime/LLM.cs` 493–533행
- [로컬 코드] `WaitUntilReady()`는 `Task.Yield()`로 매 프레임 기다린다. `LLMAgent.Warmup()`은 `numPredict = 0`으로 시스템 프롬프트(또는 주어진 질의)만 처리해 캐시하고, `LLMClient.cachePrompt` 기본값은 true — `Runtime/LLM.cs` 542–549행, `Runtime/LLMAgent.cs` 302–335행, `Runtime/LLMClient.cs` 62행

### Inferences
- 로딩 끊김의 유력 후보는 메인 스레드의 `CreateLib()`다: 약 1.23 GB DLL 적재(디스크·OS 캐시 상태에 따라 시간이 달라지므로 0.5–3 s의 넓은 폭과도 맞음)와 `LLMService_Supports_GPU()`의 CUDA 초기화. GGUF(2.7 GB) 읽기는 백그라운드라 메인 스레드를 직접 막지 않는다. 확인 방법: `CreateLib()` 앞뒤에 Stopwatch나 Profiler 마커를 둔다.
- 고칠 길(효과는 미측정): (1) 전투 장면 전에 로딩 화면이나 시작 장면에서 LLM을 띄우고 `WaitUntilReady()` + `Warmup()`까지 끝낸다(AsyncStartup 샘플 방식). 끊김을 없애기보다 "보이지 않는 곳으로 옮기기"다. (2) `CreateLib()`까지 백그라운드 스레드로 옮긴다. Windows의 `LoadLibrary`는 메인 스레드일 필요가 없지만 로더 잠금 때문에 같은 순간 메인 스레드가 DLL을 적재하면 기다릴 수 있다. 패키지 코드 수정이므로 우리 쪽 래퍼(먼저 백그라운드에서 `new LlamaLib(true)`를 한 번 만들어 DLL을 올려 두기 등)로 할 수 있는지 먼저 본다. (3) Vulkan 판은 DLL이 약 68 MB라 적재는 짧겠지만, NVIGI 표에서 Vulkan compute+D3D 그래픽은 "Not optimized"이고 속도도 따로 재야 한다.
- 프레임 제한은 우리 측정에서 이미 효과가 보였다(60fps 제한 빌드 거의 60fps, 무제한 에디터 끊김). 1절의 시분할 해석에 따르면, 제한을 걸면 남는 GPU 시간이 추론 몫이 되므로 "적이 생각하는 동안만 프레임 제한을 30으로 낮추기" 같은 동적 조절이 추론 속도를 올릴 수 있다(가설).
- Inference Engine의 "층 단위로 프레임에 나누기"는 LLM에 그대로 쓸 수 없다(LlamaLib은 생성 중 일시정지 API가 없음). 비슷한 효과는 "생성 토큰 수 상한(numPredict)을 작게 두고 캐시된 프롬프트로 이어 가기"나 "프롬프트 처리 덩어리(ubatch)를 작게"로 흉내 낼 수 있을 것이다(가설).
- IL2CPP에서 로딩 끊김이 짧았던 까닭은 이번 조사로 설명하지 못했다(Gaps).

### Gaps
- Unity Inference Engine으로 4B급 LLM을 돌린 공식 사례·속도는 찾지 않았다/찾지 못했다.
- `CreateLib()` 각 단계(DLL 적재, CUDA 초기화)의 실제 소요 시간은 재지 않았다. 위 판단은 코드 읽기와 파일 크기에 근거한 가설이다.
- Mono 대 IL2CPP 로딩 끊김 차이의 원인.
- LLM for Unity의 AsyncStartup 샘플과 PR #89의 실제 내용은 원문을 읽지 않았다.

## 5. 턴제 게임에 맞는 운영 방식 (한가한 때만 추론, 플레이어 턴에 미리 계산, 스트리밍, 답 캐시)

### Takeaway
턴제는 "추론을 언제 돌릴지"를 게임이 정할 수 있어서 실시간 게임보다 훨씬 유리하다. 출처들이 공통으로 권하는 것은 렌더 루프가 LLM을 기다리지 않게 떼어 놓기, 무거운 GPU 일을 동시에 돌리지 않고 직렬화하기, 무거운 준비(로딩·워밍업·고정 프롬프트 처리)를 미리 하기, AI가 도는 동안 그래픽 부담을 낮추기다. 턴제 게임에서 이를 잰 자료는 찾지 못했다.

### Cited Findings
- [문서] NVIGI: 그래픽은 밀리초 단위, 사람의 듣기·생각·말하기 지연은 "수백 밀리초" 단위이며, 한 번의 AI 파이프라인 호출이 여러 그래픽 프레임에 걸친다. AI 파이프라인은 그래픽 생성과 독립으로 돌아 "프레임 레이트와 추론 지연"이라는 두 변수를 함께 최적화해야 한다 — [NVIGI 1.6.0](https://docs.nvidia.com/nvigi-sdk/1.6.0/docs/nvigi_core/docs/GpuSchedulingForAI.html) (원문)
- [일화] Jetson Orin Nano의 Qwen 제어 3D 에이전트: LLM을 매 프레임 부르지 않고, 렌더 루프는 추론이 끝나기를 기다리지 않는 구조 — [NVIDIA Developer Forums](https://forums.developer.nvidia.com/t/local-qwen-controlled-3d-agent-with-cuda-action-loop-on-jetson-orin-nano/381487) (검색 요약)
- [일화] GPU 하나에서 LLM이 TTS를 기다리도록 직렬화하자 끊김이 사라짐 — [Hugging Face Forums](https://discuss.huggingface.co/t/two-models-on-one-8-gb-gpu-making-the-llm-wait-for-the-tts-after-every-sentence-stopped-my-voice-assistant-from-stuttering/190635) (검색 요약, 제목 기준)
- [팬 위키, 비공식] inZOI는 Smart Zoi를 켜면 그래픽 설정을 한 단계씩 낮추고, 모델을 쓰는 Zoi 수를 제한하는 설정을 둔다 — [thegameswiki inZOI](https://thegameswiki.com/inzoi/wiki/smart-zoi) (검색 요약)
- [문서] llama.cpp 서버는 프롬프트 캐시(기본 켜짐), KV 이동 재사용(`--cache-reuse`), 슬롯 KV 저장·복원(`--slot-save-path`, `/slots/{id}?action=save|restore`)을 제공 — [llama.cpp server README](https://raw.githubusercontent.com/ggml-org/llama.cpp/master/tools/server/README.md) (원문)
- [로컬 코드] LLM for Unity: `Warmup()`이 생성 없이 시스템 프롬프트를 처리해 캐시, `cachePrompt` 기본 true — `Runtime/LLMAgent.cs` 302–335행, `Runtime/LLMClient.cs` 62행
- [측정, 논문] 렌더링과 DNN을 한 모바일 GPU에서 돌릴 때 DNN을 작은 실행 단위로 쪼개 우선순위로 끼워 넣으면 프레임이 12 → 30fps로 회복 (Heimdall, MobiCom 2020; 6절) — [Heimdall PDF](https://juheonyi.github.io/files/Heimdall.pdf) (검색 요약)

### Inferences
우리 게임에 바로 쓸 수 있는 순서(효과 크기는 미측정, 위 출처들의 원리에서 유추):
1. 모델 로딩은 전투 중에 하지 않는다. 시작·로딩 화면에서 LLM을 띄우고 `WaitUntilReady()`와 `Warmup()`까지 끝낸다(4절의 로딩 끊김을 화면 밖으로).
2. 규칙·유닛 능력치·출력 형식 같은 고정 프롬프트는 로딩 때 `Warmup()`으로 미리 처리해 두고, 적 턴에는 바뀐 판 상태만 덧붙여 처리량을 줄인다(`cachePrompt`).
3. 추론은 적 턴 시작 때 한 번 몰아서 돌리고, 그동안 "적이 생각 중" 연출을 보이며 그래픽 부담을 낮춘다(프레임 제한 낮추기, 무거운 효과 끄기). inZOI가 AI를 켤 때 그래픽을 한 단계 낮추는 것과 같은 발상이다.
4. 플레이어 턴 중에는 플레이어가 입력을 고민하는 동안 GPU가 놀고 있으므로 고정 부분 처리 같은 가벼운 준비를 할 수 있다. 다만 적의 실제 결정은 플레이어 행동이 끝난 판에 달려 있어 미리 다 계산하기는 어렵고, 플레이어 턴에 GPU를 쓰면 그 사이 프레임에 부담이 간다(60fps 제한 빌드에서는 영향이 작았다는 우리 측정 참고).
5. 같은 판 상태가 다시 나오면 답을 재사용한다(판 상태 해시 → 답). 샘플링을 결정적으로(온도 0 등) 두면 캐시가 의미를 갖는다.
6. 시간 제한을 두고 넘으면 룰 기반 AI로 대체한다(턴이 멈추지 않게).
7. 다른 GPU AI(음성 등)를 같은 순간에 돌리지 않고 직렬화한다.
8. 스트리밍은 적 대사처럼 보여 줄 글이 있을 때 체감 지연을 줄이지만, JSON 명령처럼 끝까지 받아야 쓰는 답에서는 이득이 작다.

### Gaps
- 턴제 게임에서 LLM 적 AI를 돌리며 프레임 시간과 턴 지연을 함께 잰 공개 자료는 찾지 못했다.
- 플레이어 턴 중 선계산(추측 실행)의 비용·이득을 잰 자료도 찾지 못했다.

## 6. 한 GPU에서 그래픽과 ML 추론을 같이 돌리는 것에 관한 학술 연구 (간섭, QoS, 프레임 시간)

### Takeaway
데스크톱 게임과 LLM을 한 소비자 GPU에서 같이 돌리며 프레임 시간을 잰 논문은 찾지 못했다. 가장 가까운 것은 모바일 AR에서 렌더링과 DNN을 같이 돌린 Heimdall(MobiCom 2020)로, 경합 때 30 → 약 12fps로 떨어진 것을 DNN을 잘게 쪼개 우선순위로 끼워 넣어 30fps로 되돌렸다. 나머지는 데이터센터의 DNN끼리 GPU 공유 연구로, 간섭 원인을 시분할·L2 캐시·DRAM 대역폭 경합으로 설명한다.

### Cited Findings
- [측정, 논문] Heimdall (Juheon Yi, Youngki Lee, MobiCom 2020, DOI 10.1145/3372224.3419192): 모바일 GPU에서 여러 DNN과 렌더링을 같이 돌릴 때 DNN끼리 경합으로 추론 지연이 59.93 → 1181 ms, 렌더링–DNN 경합으로 프레임이 30 → 약 12fps. DNN을 작은 실행 단위로 나누는 분석기와 "의사 선점(pseudo-preemptive)" GPU 조정기로 GPU·CPU에 작업을 배분해 프레임을 12 → 30fps로 올리고 최악 추론 지연을 최대 약 15배 줄임(기준: 단순 멀티스레드) — [Heimdall PDF](https://juheonyi.github.io/files/Heimdall.pdf), [Crossref](https://api.crossref.org/works/10.1145%2F3372224.3419192) (검색 요약, 초록 수준)
- [측정, 논문] MPS 없는 여러 프로세스는 시분할로 한 조각에 한 프로세스만 돌고, 이용률이 낮은 경우가 많다(RTX 3090, 2021) — [arXiv 2110.00459](https://arxiv.org/pdf/2110.00459) (검색 요약)
- [측정, 프리프린트] PairSight (2026-10): 지연이 중요한 추론과 최선노력 작업이 GPU를 나눌 때 연산자 수준 간섭을 공유 L2 캐시와 DRAM 경로 경합으로 모델링하며, 효과는 같이 도는 작업에 따라 다르다 — [arXiv 2610.23086](https://arxiv.org/pdf/2610.23086) (검색 요약)
- [측정, 논문] iGniter: GPU 한 장에 작업 5개만 같이 올려도 DNN 추론 지연이 약 35% 늘 수 있다 (2022) — [arXiv 2211.01713](https://arxiv.org/pdf/2211.01713) (검색 요약)
- [논문] Tally: 스레드 블록 수준 커널 스케줄링으로 같이 도는 딥러닝 작업 간 성능 격리 (2024) — [arXiv 2410.07381](https://arxiv.org/html/2410.07381v3) (검색 요약)
- [논문] SGDRC: 같이 도는 DNN 추론을 위해 VRAM 대역폭과 연산 유닛을 소프트웨어로 동적 관리 (2024) — [arXiv 2407.13996](https://www.arxiv.org/pdf/2407.13996) (검색 요약)
- [프리프린트] Berth: 새 선점 기능 없이 SLO를 지키는 GPU 공유. 시분할에서는 다른 프로세스 커널이 겹치지 않고 MPS는 한 문맥을 공유한다고 정리 (2026-11) — [arXiv 2611.25091](https://arxiv.org/pdf/2611.25091) (검색 요약)
- [논문] GPU 문맥은 프로세스별로 시분할되며 CUDA·그래픽 프로세스가 실시간 작업을 방해할 수 있다고 다룬 논문 — [NSF PAR 10527894](https://par.nsf.gov/servlets/purl/10527894) (검색 요약, 세부 미확인)
- [조사 논문] 가속기 기반 이종 구조의 실시간 스케줄링 조사 (2025) — [arXiv 2505.11970](https://arxiv.org/pdf/2505.11970) (검색 요약, 존재만 확인)

### Inferences
- Heimdall의 해법(추론을 잘게 쪼개 렌더링 사이에 끼워 넣기)은 NVIDIA CiG 우선순위 힌트, Unity Inference Engine의 `ScheduleIterable`과 같은 원리다. LlamaLib에서 가장 가까운 손잡이는 프롬프트 처리 덩어리(ubatch) 크기와 "언제 요청을 보낼지"를 게임이 정하는 것이다.
- PairSight·SGDRC가 보여 주듯 간섭은 연산 유닛만이 아니라 메모리 대역폭에서도 생기므로, 디코드처럼 대역폭에 묶인 LLM 작업은 CiG로 "동시에" 돌려도 렌더링을 늦출 수 있다.
- 발표에서 쓸 수 있는 한 줄 요약: "GPU는 두 프로그램의 일을 기본적으로 번갈아 처리한다. 그래서 게임이 GPU를 쉬게 해 줄 때(프레임 제한, 적 턴) LLM이 빨라지고, LLM이 GPU를 오래 잡으면 게임 프레임이 밀린다."

### Gaps
- 데스크톱 소비자 GPU에서 게임 렌더링과 LLM(또는 다른 DNN)을 같이 돌린 프레임 시간 측정 논문은 찾지 못했다.
- Heimdall은 초록 수준 수치만 확인했다(평가 세부 미확인).
- NSF PAR 10527894의 제목·저자·세부는 확인하지 못했다.
