다른 프로세스 설계 §14 C-2b — 게임 쪽 연결(미리 띄우기) 확인 기록 (2026-12-04 16:22~16:24, 게임을 띄우지 않음)
기대값: expect.txt(돌리기 전에 적음). 설계: LLMTest/docs/2026-12-03-planner-out-of-process-design.md §14.

측정 도구 모드 remotecheck가 게임이 쓰는 것과 같은 연결 코드(PlannerRemote)를 도구 안에서 불렀다.
판은 12-03 빌드가 내보낸 9개(P22 4, P30 3, P57 2). 계획 프로그램은 이번에 개발 빌드 조건으로 빌드한 것이고, 빌드가 그 옆 warm 폴더에
진짜 판 셋(planner_host/warm)을 복사했다. 코어 10개에 묶여 돌아 계획 프로그램의 일꾼은 4명이었다.

경우	파일	결과
1 normal (미리 띄우기를 부르지 않음 = 지금 동작)	remotecheck_1_normal.txt	9개 모두 바깥에서 계획, 결정·셈 같음, 상태 줄에 warmed 없음, 문제 0. 첫 판 2770ms
2 prestart (Prestart()를 부르고 "데움" 알림을 기다린 뒤 맡김)	remotecheck_2_prestart.txt	warmed 3/3 (5991ms), 9개 모두 바깥, 결정·셈 같음, 문제 0. 첫 판 669ms(경우 1의 24%)
3 prestartearly (부르자마자 첫 판을 맡김)	remotecheck_3_prestartearly.txt	데우기가 0.22초 만에 그만둠(warmed 0/3 interrupted), 9개 결정·셈 같음, 문제 0. 첫 판 2524ms
4 prestart + -researchPlannerPrestart off	remotecheck_4_prestart_off.txt	Prestart()가 아무 일도 하지 않음(2초 뒤 on (not started)), 그 뒤는 경우 1과 같음(첫 판 2553ms), 문제 0
5 prestartearly + 없는 warm 폴더	remotecheck_5_nowarmfolder.txt	로그에 "warm folder not found", 프로그램은 --warm 없이 뜸, 9개 결정·셈 같음. 도구는 "데움 알림 없음"을 PROBLEM 1로 적음(예상한 것)
6 --check-warm	check_warm.txt	진짜 판 폴더: ok 셋, 종료 값 0. 깨진 파일이 든 폴더: 그 파일을 PROBLEM으로 적고 종료 값 1. 없는 폴더: 종료 값 1

- 여섯 경우 모두 기대값대로다. 받은 계획 45개(9판 x 5경우)의 결정이 12-03 빌드의 계획과 같다.
- *_host.log는 연결 코드가 적은 로그다. 경우 2: "warm folder …", "hello …", "prestart startMs 162", "warmed 3 of 3 ms 5991", 이어서 요청마다 한 줄.
- CPU: 경우마다 표본 2개, 90% 넘음 0, 최대 38%.
- 시간은 한 번씩 잰 것이고 판정에 쓰지 않는다(판정 선 M3~M5는 게임 빌드에서 잰다, C-2c).

Unity 쪽 컴파일과 결정 확인은 에디터 결정 내보내기로 했다: results/core_compare/20261204_c2b_remote_gimmicks_on (그 폴더의 same_vs_mcb.txt).
