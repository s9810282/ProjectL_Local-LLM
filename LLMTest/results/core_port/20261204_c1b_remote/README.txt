C-1b 게임 쪽 연결 확인 (2026-12-03~04). 설계: LLMTest/docs/2026-12-03-planner-out-of-process-design.md §12.2

remotecheck_*.txt   게임이 쓰는 연결 코드(PlannerRemote.TryPlan)를 측정 도구 안에서 부른 여섯 가지 상황:
                    normal(판 9개 모두 바깥), wrongpath(프로그램 경로 틀림), fingerprint(소스 지문 다름),
                    timeout(시간 상한 200ms), kill(셋째 판 도중 프로그램을 죽임), cancel(첫 판을 150ms 뒤에 취소).
                    여섯 모두 계획이 기록과 같다. 실패 넷은 "꺼짐"이 되고 그 자리에서 계산했다.
unity_editor_short_planner_host.log
                    Unity 에디터 배치(1130·1133 x Hold x 2라운드)에서 바깥 계획을 켠 실행의 로그. 계획 4개가 바깥에서 세워졌다.
player_p22_*        Unity Mono 개발 빌드(P22)에서 바깥 계획을 켠 실행 한 번(12-04 00:20). done.txt(콘솔 줄·프레임), cpu.txt,
                    planner_host.log, 그 빌드가 받은 계획(board_NN.txt). 계획 넷은 12-03의 게임 안 계산 기록
                    (../20261203_c0b_boards/p22)과 같다. 이 실행은 판 내보내기도 함께 켜서 "준비 시작부터 결정까지"에 그 시간이 들어 있다.
exit_test.txt       게임을 강제로 끝낸 뒤 남는 프로세스를 바깥 계획 끔(exit_off_kill)·켬(exit_on_kill)으로 견준 기록.
                    둘 다 게임 프로세스가 스레드 하나를 남긴 채 사라지지 않았다. 바깥 계획 때문이 아니다.
전체 내보내기(15판, 결정 1,195줄)는 ../../core_compare/20261204_c1b_remote_gimmicks_on 에 있다.
