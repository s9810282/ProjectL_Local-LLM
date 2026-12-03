# Local LLM — Claude 작업 안내

졸업작품 ProjectL(Unity 6000.0.73f1)을 복사한 연구 저장소다. 여기서는 **턴제 전투 적 AI 연구**(룰 기반 대 로컬 LLM, 개인 R&D 과목)만 한다.

- 게임 본체 작업(전투 View 등)은 팀 저장소 Project_L에서 한다. 그 작업의 지침과 기록은 그쪽 `CLAUDE.md`에 있다.
- 이 파일은 2026-12-02에 연구용으로 다시 썼다. 그 전 판(Project_L의 View 작업 지침 사본)은 git 이력에 있다(`git show 14e65c024:CLAUDE.md`).
- ProjectL 본체를 Project_L에 맞춰 갱신할 때 이 파일은 덮어쓰지 않는다.

## 먼저 읽기

- [인계 문서](LLMTest/docs/2026-10-29-llm-enemy-ai-handoff.md)가 지금 상태·남은 일·결정 대기의 원본이다. 새 세션은 §0부터 읽는다.
- 설계·계획 문서는 `LLMTest/docs/`에 날짜순으로 있다. 진행 중인 계획은 "실행 기록" 절이 가장 최신이다.
- 턴 계획 AI의 게임 Core 판은 [`LLMTest/core_port/README.md`](LLMTest/core_port/README.md)에 있다.

## 작업 방식

- 사용자에게 보이는 글은 모두 한국어로 쓴다. 작업 중 짧은 진행 알림도 같다.
- 큰 작업은 설계 → Task 계획 → Phase 단위 구현 순서로 한다. Phase가 끝나면 멈추고 보고한다.
- 설계나 계획과 다른 결정이 필요하면 구현하지 말고 먼저 묻는다. "진행해"는 계획에 적힌 범위만 해당한다.
- 과정을 설명한다. 사용자가 단계마다 무엇을 왜 했는지 이해하고 직접 발표할 수 있어야 한다.
- 커밋과 push는 사용자가 지시할 때만 한다. `TestResult.xml`은 커밋하지 않는다.
- 주간업무보고서 docx는 덮어쓰지 않는다.
- 판 그림처럼 눈으로 봐야 하는 것은 글자 그림 대신 아티팩트 페이지로 보인다.

## 고칠 수 있는 범위

| 대상 | 규칙 |
|---|---|
| `LLMTest/` | 고친다 |
| `Assets/ResearchEnemyPlanner/`와 기존 게임 파일의 연결 줄 | 고친다. 연결 줄 목록은 `LLMTest/core_port/hooks.patch`다 |
| 적 AI 코드(Core `Application/Combat/EnemyAi/` 포함) | 고친다. 바꾼 것은 매번 보고한다 |
| 게임 전체가 쓰는 Core 규칙 함수(정산 `CombatCommandCalculator`, 피해 식 `CombatDamageCalculator`, 공격 범위 `CombatAttackQueries` 등) | 고치기 전에 묻는다 |
| 그 밖의 ProjectL 본체(View·Framework·GlobalSystem·DB 에셋·씬) | 고치지 않는다 |

- Missing Script 에셋과 참조 없는 에셋은 지우지 않는다. 보이면 보고한다.

## 측정과 결과

- 측정을 돌릴 때는 PC 전체 CPU 사용량을 90% 아래로 유지한다. 코어를 묶고 우선순위를 낮추고 10초마다 사용량을 기록한다. 90%를 넘은 표본이 있으면 보고한다.
- 결과 폴더는 덮어쓰지 않는다. 기대값과 판정 선은 결과를 보기 전에 적고, 본 뒤에 고치지 않는다.
- 문서와 결과 파일은 LF로 쓴다. Windows에서는 `write_bytes`로 쓴다.
- 측정 규칙의 원본은 인계 문서 §4다.

## 검증

- 시험: 저장소 루트에서 `python -m unittest discover -s LLMTest/tests`. 지금 통과 건수는 인계 문서 §0에 있다.
- 시뮬레이터나 측정 도구를 바꾸면 옛 출력이 그대로 다시 나오는지 확인한다.
- C#을 바꾸면 `LLMTest/core_port`의 하네스 빌드나 결정 내보내기 실행으로 컴파일을 확인한다(방법은 그 폴더의 README). Unity 에디터 재생 확인은 사용자가 한다. 확인하지 못한 것은 보고에 적는다.

## C#을 고칠 때

- Core(`CoreSystem/CoreCaculator/`의 Contracts·Domain·Application)는 Unity를 참조하지 않는다.
- Allman 중괄호, 공백 4칸, 클래스는 `sealed` 기본, 접근자 명시. 주석과 XML doc은 한국어로 쓴다.
- 기존 오타 식별자는 그대로 둔다(`CoreCaculator` 등).
- `.cs`를 만들거나 옮길 때 `.meta`를 함께 다룬다.
