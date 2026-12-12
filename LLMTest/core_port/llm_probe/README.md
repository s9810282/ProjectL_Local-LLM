# llm_probe — 게임이 쓸 LLM 실행기(LlamaLib)를 Unity 밖에서 부르는 프로그램

LLM 단계([계획](../../docs/2026-12-04-llm-unit-choice-plan.md) TP-21, §7.2, §7.3)에서 쓴다. 게임은 LLM for Unity 패키지로 돌고, 그 패키지의 실행기가 LlamaLib 2.0.5다. 이 프로그램은 같은 라이브러리를 .NET 8에서 불러 같은 모델 파일에 묻는다. 게임 파일과 `harness/`는 건드리지 않는다.

## 하는 일

| 모드 | 하는 일 |
|---|---|
| `smoke` | 모델을 올리고 답 하나를 받는다 |
| `one <요청.json> [횟수]` | 요청 하나를 여러 번 물어 답 전체와 적용된 설정·시간 내역을 찍는다 |
| `replay <요청 폴더> <출력.jsonl> <길> [되풀이]` | Ollama 요청 본문 폴더를 그대로 다시 묻는다(§7.2의 확인에 썼다) |
| `serve` | **물음 받기.** 시뮬레이터(`sim/llm_policy.py`)가 이 모드로 띄워 놓고 묻는다 |

## 물음 받기 모드의 약속

- 표준 입력으로 요청을 한 줄에 하나씩 받는다(UTF-8 JSON): `{"id", "system", "user", "schema", "temperature", "seed", "n_predict"}`.
- 답도 한 줄에 하나씩 낸다. **답 줄은 `@@LLM `으로 시작한다.** 표시가 없는 줄은 답이 아니다.
  - 준비됨: `@@LLM {"ready": true, "loadMs": …, "ansiCodePage": 65001}`(코드 페이지는 12-12 더함)
  - 답: `@@LLM {"id", "ok": true, "content", "ms", "tokensEvaluated", "tokensPredicted", "stop", …}`
  - 실패: `@@LLM {"id", "ok": false, "error"}`
- 끝내기: `{"quit": true}` 한 줄 또는 입력 끝.
- 설정(온도·씨앗·최대 토큰)과 형식(JSON 스키마)은 에이전트에 건다. 서비스에 걸면 무시된다(§7.2).
- 프롬프트 캐시는 환경 변수 `LLM_PROBE_CACHE=0`으로 끈다. 시뮬레이터는 늘 끄고 띄운다(같은 입력에 같은 답이 나오게).

## 빌드

`LLMTest/core_port/llm_probe`에서, GPU 방식마다 따로 빌드한다:

```
dotnet build LlmProbe.csproj -c Release -r win-x64 --artifacts-path artifacts/cublas -p:LlamaLibUseCuBlas=true -p:LlamaLibUseAvx2=true
dotnet build LlmProbe.csproj -c Release -r win-x64 --artifacts-path artifacts -p:LlamaLibUseTinyblas=true -p:LlamaLibUseAvx2=true
```

| GPU 방식 | 실행 파일 | 쓰임 |
|---|---|---|
| cuBLAS | `artifacts/cublas/bin/LlmProbe/release_win-x64/ProjectL.LlmProbe.exe` | **지금 재는 설정**(2026-12-04 사용자 결정 Q-F4: cuBLAS · 프롬프트 캐시 끔) |
| tinyBLAS | `artifacts/bin/LlmProbe/release_win-x64/ProjectL.LlmProbe.exe` | 처음 확정했던 설정. 요청 하나가 2.7초로 cuBLAS(1.5초)보다 느려 바꿨다 |

- `artifacts/`는 git에 넣지 않는다.
- LlamaLib 2.0.5의 NuGet 패키지 파일은 `nuget_local/`에 둔다(GitHub 릴리스에서 받는다. git에 넣지 않는다). 실행기 본체 묶음(`LlamaLib-v2.0.5.zip`, 1.8GB)은 빌드할 때 NuGet 캐시에 받아진다.
- **방식이 다르면 답이 다르다**(§7.2). 방식을 바꾸면 `LLMTest/config/llm_runner.json`의 `exe`와 `backend`를 함께 고친다. 저장한 답은 방식마다 다른 파일에 쌓인다.
- 코드를 고치면 두 방식을 모두 다시 빌드한다.
- **글자 부호(12-12 더함).** LlamaLib의 C# 래퍼는 본체와 글을 ANSI 변환(`Marshal.PtrToStringAnsi` · `LPStr`)으로 주고받는다. .NET 8은 Windows에서 이것을 시스템 코드 페이지(이 PC는 949)로 해서 ASCII 밖 글자가 깨지고 답 JSON이 깨지기도 했다. 게임(Unity의 Mono)은 UTF-8로 한다. 그래서 `app.manifest`로 이 프로그램의 코드 페이지를 UTF-8로 둔다(준비 줄의 `ansiCodePage`가 65001이면 적용된 것). 고치기 전후의 답 견줌은 [문장 연구 설계](../../docs/2026-12-12-commander-prompt-phrasing-design.md) §10.9 · §10.10.

## 시뮬레이터 쪽 설정

`LLMTest/config/llm_runner.json`에 실행 파일, 모델 파일, GPU 방식, 요청 조건이 있다. 모델 파일은 Ollama가 받아 둔 GGUF를 그대로 가리킨다.
