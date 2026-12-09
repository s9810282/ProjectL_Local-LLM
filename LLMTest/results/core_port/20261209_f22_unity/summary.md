# RB-f2.2(Unity 쪽 코드) 확인 출력 — 2026-12-09

설계와 실행 기록: `LLMTest/docs/2026-12-09-tac-llm-unity-design.md` §9.5. LLM for Unity 패키지는 설치하지 않은 상태다.

| 파일 | 무엇 |
|---|---|
| `typecheck.txt` · `typecheck_llm.py` | `Assets/ResearchEnemyLlm`의 두 어셈블리를 Unity 없이 형 검사한 출력과 그 스크립트. 본체는 진짜 UnityEngine · Core에 대고(에디터 조건 · 빌드 조건), 패키지 쪽은 패키지 v3.0.3 · LlamaLib v2.0.5의 소스에서 읽은 시그니처의 흉내에 대고 봤다. **패키지 쪽은 진짜 형에 대고 본 것이 아니다** |
| `tac.txt` | 하네스 `tac` 모드(Core에 `TacOracle.Decided`를 더한 뒤). 결정 기록 2,151줄이 RB-f2.1을 시작하기 전과 바이트까지 같다 |
| `tacllm.txt` | 하네스 `tacllm` 모드. 결정을 받는 자리가 고르는 층의 줄마다 한 번 불리는지(6,177번), 받는 쪽이 예외를 내도 결정이 그대로인지(56실행)를 더 본다. 기록 8,342줄은 더하기 전과 시간 초과의 `ms` 칸 71줄만 다르다 |
| `unittest.txt` | 전체 시험 649건 통과(건너뜀 1) |
| `run.txt` · `run.sh` · `cpu/` | 차례로 돌린 스크립트와 출력, CPU 기록(최대 49.4%) |

Unity 배치 컴파일(오류 0, 본체 어셈블리만 만들어짐)과 스테이지 하나의 결정 견줌(71/71줄)은
`LLMTest/results/core_compare/20261209_tacllm_mixed_f22check/`에 있다.
