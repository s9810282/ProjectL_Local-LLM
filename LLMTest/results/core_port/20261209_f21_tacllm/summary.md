# RB-f2.1(Core 쪽) 확인 출력 — 2026-12-09

설계와 실행 기록: `LLMTest/docs/2026-12-09-tac-llm-unity-design.md` §9.2. 모두 Unity 밖의 하네스(.NET 8, Debug)에서 돌렸다.
결정 내보내기(U1~U3)는 여기에 없다(돌리지 않았다).

| 파일 | 무엇 |
|---|---|
| `tac_before.txt` · `tac_after.txt` | 고치기 전 · 뒤 빌드의 `tac N5,N6,N8,A8,R8,X8,T8,H8,G16,W8,U8,MIX,TER,STL 1,7 <기록> 3`. 시간 칸만 다르다 |
| `tacllm.txt` | 고친 뒤 빌드의 `tacllm <같은 판> 1,7 <기록> 3` |
| `tacllm_rail_hazard_off.txt` | `RESEARCH_TAC_HAZARD=0`으로 `tacllm R8,X8 1,7 <기록> 3` |
| `sim_compare_tacllm.txt` · `sim_compare_tac.txt` · `sim_compare_rail_hazard_off.txt` | `python LLMTest/tools/core_tac_harness.py <기록>`의 출력 |
| `dump_typecheck.txt` | 내보내기 시험 어셈블리의 형 검사(Unity의 컴파일이 아니다) |
| `compare_tool_plumbing_not_core.txt` | 12-08의 `Tactical` 폴더에 시뮬레이터가 만든 `picks`를 붙인 흉내 폴더로 돌린 `core_compare.py tac`. 도구가 도는지만 본 것이다 |
| `unittest.txt` | `python -m unittest discover -s LLMTest/tests` |
| `final_run.txt` · `final_run.sh` | 위를 차례로 돌린 스크립트와 그 출력 |
| `cpu/` | 실행마다 10초 간격의 PC 전체 CPU(코어 10개 · 낮은 우선순위로 묶음) |

기록 파일(결정 직전 판 + Core의 결정 기록, JSONL)은 크기 때문에 두지 않았다. 같은 명령으로 다시 만들 수 있다(결정이 결정적이다). SHA256:

| 기록 | SHA256 |
|---|---|
| 고치기 전 `tac` 2,151줄 | `3cc403b5648dcc04bc3a4c5b6357a04be077f6aff4c2b304c709f2e66a80fcd8` |
| 고친 뒤 `tac` 2,151줄 | `3cc403b5648dcc04bc3a4c5b6357a04be077f6aff4c2b304c709f2e66a80fcd8` |
| `tacllm` 8,342줄 | `0ec26f74806eb8e440e3f0ecbd7e4d5989b77a0bd51ee0f07af860ccde992fa6` |
| `tacllm` 기차 판, 기믹 읽기 끔 1,296줄 | `c04b75338ce6844cb1a526774ca5b6fe0943d655a9a4480cfc2392aac8062165` |

- `tacllm`의 기록은 다시 만들면 시간 초과로 끝난 요청의 `ms` 칸(Core가 잰 기다린 시간)만 다르다. 이 날 두 번 돌린 기록은 8,342줄 가운데 8,269줄이 글자까지 같고 73줄은 그 칸만 달랐다(그 밖이 다른 줄 0). 그래서 위의 `tacllm` SHA256 둘은 다시 만든 파일과 같지 않을 수 있다.
- CPU: 90%를 넘은 표본은 `cpu/cpu_final_synth.tsv`의 14:08:40 90.6% 하나다. 부모 세션이 따로 본 90.3%(13시 40~50분대)는 이 폴더의 기록에는 없다.

## 덧붙임: 화면의 유닛 이름 표를 넣은 뒤 (같은 날, 설계 문서 §9.4)

결정 내보내기에서 화면이 유닛 이름 하나 때문에 갈려 `TacScreen.NameOf`를 넣었다. 그 뒤 하네스를 다시 돌린 출력이다.

| 파일 | 무엇 |
|---|---|
| `fix1_tac.txt` | `tac` 모드. 결정 기록 2,151줄이 고치기 전과 바이트까지 같다 |
| `fix1_tacllm.txt` | `tacllm` 모드. 글자 확인에 유닛 이름 27개가 더해졌다. 기록 8,342줄은 이름 표를 넣기 전과 시간 초과의 `ms` 칸 78줄만 다르다 |
| `fix1_unittest.txt` | 전체 시험 649건 통과(건너뜀 1) |
| `fix1_run.txt` · `fix1_run.sh` · `cpu/fix1_cpu_*.tsv` | 차례로 돌린 스크립트와 출력, CPU 기록(최대 30.2%) |
