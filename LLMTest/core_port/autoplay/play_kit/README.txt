ProjectL 연구용 플레이 빌드 (2026-12-06, LLMTest/docs/2026-12-05-planner-il2cpp-deploy-design.md §22)

무엇인가
- 출시 조건(개발 빌드가 아닌) IL2CPP 빌드입니다. 실제 플레이처럼 타이틀·로비에서 시작합니다.
- 계획 DLL(ProjectLPlannerNative.dll)이 ProjectL_Research_Data\Plugins\x86_64 에 들어 있습니다. 실행 인자를 줄 때만 켜집니다.
- 이 폴더의 bat 파일 셋은 실행 인자를 붙여 게임을 띄우고, 게임 프로세스의 CPU 사용률을 1초마다 logs 폴더에 적는 기록 프로그램(창 없는 PowerShell)을 함께 띄웁니다.

실행 (하나를 더블클릭)
- run_with_planner_dll.bat        계획 DLL 켬. 적 턴 계획을 DLL이 세웁니다.
- run_without_planner_dll.bat     계획 DLL 끔. 적 턴 계획을 게임 안에서 계산합니다(IL2CPP 빌드에서는 적 턴마다 몇 초씩 걸립니다).
- run_with_planner_dll_60fps.bat  계획 DLL 켬 + 프레임 상한 초당 60장. CPU 사용률이 프레임 상한에 따라 얼마나 달라지는지 견주는 용도입니다.
- ProjectL_Research.exe 를 바로 더블클릭하면 인자 없이 뜹니다(DLL 끔, 기록 없음).

끝낼 때
- 게임을 평소처럼 끝내면 CPU 기록 프로그램도 스스로 끝납니다(창이 없습니다. 12-06에 창이 보이던 판에서는 창이 닫히면서 기록이 끊긴 일이 있었습니다).
- 이 PC에서는 키보드(K68)가 꽂혀 있으면 게임이 끝날 때 멈추는 일이 있었습니다. 그러면 12-04에 한 것처럼 키보드를 뽑은 뒤 멈춘 프로세스를 끝내면 됩니다.

logs 폴더에 남는 것
- cpu_<방식>_<시각>.txt   1초마다: 시각, 게임이 PC 전체에서 쓴 CPU(%), 코어 수로 친 값, PC 전체 CPU(%), 게임 메모리(MB), 스레드 수. 끝에 중앙값·최대값.
- planner_native.log      DLL 켬일 때만. 적 턴 계획 하나에 한 줄("plan N ... callMs ..."). "hello library on ..." 줄이 있으면 DLL이 올라간 것이고, "disabled: ..."가 있으면 꺼진 것입니다.
- player_<방식>.log       게임 로그. "[ResearchFrameCap] fps N" 줄이 5초마다 그동안의 초당 프레임 수입니다.

알아 둘 것
- 이 프로젝트의 품질 설정은 수직 동기가 꺼져 있고 게임 코드에 프레임 상한이 없습니다. 그래서 60fps 파일이 아니면 게임이 낼 수 있는 만큼 프레임을 냅니다.
- 계획 DLL은 적 턴을 계획하는 동안(0.3~2초) 일꾼 6명으로 CPU를 씁니다(논리 코어 16개인 PC에서 37.5%).
- 연구 저장소의 적 AI 조정 에셋이 "턴 계획 AI"로 되어 있어, 일반 플레이의 적 턴도 턴 계획 AI가 계획합니다.
