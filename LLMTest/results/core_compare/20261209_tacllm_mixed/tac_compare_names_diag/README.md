# 진단: 시뮬레이터의 유닛 이름을 게임 Core의 유닛 키 이름으로 바꿔 놓고 견준 것 (2026-12-09)

**판정이 아니다.** U2 · U3의 판정은 `tac_compare/summary.md`다(선을 넘지 못했다).
이 폴더는 갈린 까닭이 유닛 이름 하나뿐인지 보려고, 견줌 도구를 돌리는 프로세스 안에서만 시뮬레이터의 유닛 정의 이름을
EntityKey 열거 이름으로 바꿔 놓고(`Unit_UndeadCannon` → `Unit_UndeadCannonCart`) 같은 폴더를 다시 견준 결과다.
시뮬레이터와 도구의 파일은 바꾸지 않았다. 기록: `LLMTest/docs/2026-12-09-tac-llm-unity-design.md` §9.3.
