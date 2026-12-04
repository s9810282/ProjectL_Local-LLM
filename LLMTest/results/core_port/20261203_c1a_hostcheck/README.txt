C-1a 계획 프로그램과 통로 확인 (2026-12-03). 설계: LLMTest/docs/2026-12-03-planner-out-of-process-design.md §12.1
측정 도구 모드 hostcheck가 계획 프로그램(LLMTest/core_port/planner_host)을 자식 프로세스로 띄워, 확인 단계의 판 9개
(../20261203_c0b_boards)를 표준 입출력으로 두 번씩 보내고 받은 계획을 견준 기록이다.

hostcheck_w4.txt      일꾼 수를 주지 않음. 측정 규칙대로 논리 코어 10개에 묶여 있어서 프로그램이 4명으로 정했다.
hostcheck_w6.txt      --workers 6
hostcheck_dev_w6.txt  --workers 6, 측정 도구와 계획 프로그램을 개발 빌드 조건(-p:ResearchDevelopment=true)으로 빌드.
                      소스 지문이 Unity 에디터의 지문(1746:1c103f52b557512a)과 같다.
*_cpu.txt             그 실행 동안의 PC 전체 CPU 사용량(10초마다).

세 실행 모두: 계획 18개(판 9개 x 2번)가 Unity 빌드가 세운 계획과 같음, 틀린 본문·취소·죽임·줄 닫기 시험 통과, 문제 0.
측정 동안 다른 프로그램들이 CPU의 약 30~40%를 쓰고 있었다. 시간 값은 그 조건의 것이다.
