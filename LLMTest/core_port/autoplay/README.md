# 에디터 자동 재생 (연구 저장소 전용)

열려 있는 Unity 에디터에서 사람 손 없이 "재생 → 메인 배치 → 전투 진입 → 턴 종료 → 첫 적 턴"을 돌려, 계획 AI 콘솔 줄을 파일로 받는다. 에디터가 프로젝트를 열고 있으면 배치 모드로 Unity를 따로 띄울 수 없어서 만든 것이다. 결과와 해석은 [병렬 설계](../../docs/2026-11-18-planner-background-parallel-design.md) §24.

- 에디터 쪽: `Assets/ResearchEnemyPlanner/Editor/ResearchAutoPlay.cs`(+ 어셈블리 정의). 이 폴더의 `trigger.txt`가 생기면 시작하고, 끝나면 `done.txt`에 상태·계획 줄·오류(처음 다섯 줄)를 쓴다. 트리거가 없으면 아무 일도 하지 않는다.
- 바깥쪽: `run.ps1`(트리거를 만들고 에디터 창을 앞으로 부르며 `done.txt`를 기다림), `focus.ps1`(에디터를 떠났다 돌아와 바뀐 스크립트를 다시 컴파일하게 함), `win.ps1`(창 찾기·앞으로 부르기).
- 스테이지는 `ProjectL > Play From Boot 설정`에서 고른 것을 그대로 쓴다.

저장소 루트에서:

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/autoplay/focus.ps1 -Seconds 60
```

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/autoplay/run.ps1 -Label run
```

알아 둘 것:

- **도는 동안(한 번에 약 1분) 그 PC의 마우스·키보드를 쓰면 섞인다.** 에디터 창을 5초마다 앞으로 부르고, 게임 화면에 가짜 키·클릭을 넣는다.
- 메인 배치는 덱 UI와 같은 입구로 메인 카드를 집고 필드 칸을 아래 줄 가운데부터 하나씩 눌러 본다. 놓였는지는 필드 위 유닛 수가 늘었는지로 본다(메인은 놓인 뒤에도 덱 카드로 다시 집을 수 있다).
- 코드를 바꾼 뒤에는 `focus.ps1`을 먼저 돌려 컴파일이 끝나게 한다. 재생 중에 스크립트가 바뀌면 에디터가 재생 도중 다시 컴파일해 예외가 쏟아진다.
- `done.txt`의 `lastSubmitToDecision`은 마지막으로 턴 종료를 누른 때부터 첫 결정이 준비될 때까지다. 누름이 0.5초 간격이라 그만큼의 오차가 있다.
- 게임 내부 이름(`DeckCardList`·`FieldView`·`CombatActionPanel`·`TextNoticeUI`의 private 멤버)에 기대므로, 그쪽이 바뀌면 고쳐야 한다.

## 빌드(플레이어)에서 돌리기

에디터는 관리 힙이 커서(약 850MB가 살아 있음) GC 멈춤이 실제 게임보다 훨씬 길게 나온다. 프레임 튐은 빌드에서 잰다(병렬 설계 §26).

1. 개발 빌드 만들기 — 열려 있는 에디터에서: 트리거 내용을 `build`로 준다. 출력은 저장소 밖 `%TEMP%/ProjectL_ResearchBuild/ProjectL_Research.exe`(약 1.3GB).

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/autoplay/run.ps1 -Label build -Gc build -TimeoutSeconds 1200
```

2. 빌드 실행(자동 재생 포함) — 결과는 `%TEMP%/ProjectL_ResearchRun/<이름>/done.txt`.

```bash
bash LLMTest/core_port/autoplay/run_player.sh auto1 auto
```

- 빌드 쪽 자동 재생은 `Assets/ResearchEnemyPlanner/Runtime/ResearchRuntimeAutoPlay.cs`다. 실행 인자 `-researchAutoPlay`가 있을 때만 켜진다. `-researchGc auto|manual:<ms>|disabled`로 계획 동안의 GC 방식을 고른다(에디터는 GC 방식 변경을 받지 않는다).
- 빌드에는 에디터의 Play From Boot 설정이 없으므로, 빌드할 때 `Editor/ResearchBuild.cs`가 빌드되는 Boot 씬에만 그 설정을 적용한다(씬 파일은 그대로). 그래서 **빌드는 빌드한 PC의 Play From Boot 설정(시작 Combat·스테이지)을 그대로 담는다.**
- 빌드에서는 튜토리얼이 늘 자동 시작해 조작을 막는다. 개발 빌드를 `-researchNoTutorial`로 띄우면 건너뛴다(`GameBootstrap.cs`의 연결 줄, `hooks.patch`).
- 첫 빌드 때 에디터가 "Addressables Build Report" 확인 창을 띄우고 멈춘다(설정을 켤지 묻는 창). 한 번 답하면 다시 묻지 않는다.
- 게임 창이 뜨고 가짜 키·클릭이 들어가므로, 도는 동안(한 번에 약 1분) 마우스·키보드를 쓰지 않는다.
- 긴 프레임 원인 보기(병렬 설계 §27): `bash LLMTest/core_port/autoplay/run_player.sh rounds1 auto 6` — 셋째 인자가 볼 적 턴 수다(기본 1). `done.txt`의 `spike` 줄이 8.3ms 넘은 프레임(메인 스레드에서 시간이 든 구간 위쪽), `watch` 줄이 구간별 첫 값과 그 뒤 값이다. 6번이면 약 2분 걸린다.
- 넷째 인자부터는 빌드에 그대로 넘긴다. 미리 정산 실험(병렬 설계 §28): `bash LLMTest/core_port/autoplay/run_player.sh pre_on1 auto 6 -researchPresettle`. 인자가 없으면 꺼져 있다.
- 일꾼 수 바꿔 재기(여러 코어 설계 §12.5): 넷째 인자부터 `-researchPlannerWorkers 1`처럼 준다. 빼면 게임 기본값이다(2026-12-03부터 논리 코어 6개 이상이면 2명).
- 판 내보내기([다른 프로세스 확인 단계 설계](../../docs/2026-12-03-planner-out-of-process-check-design.md) C-0b): `-researchDumpBoards <폴더>`를 주면 계획을 세울 때마다 그 폴더에 `board_NN.bin`(판)과 `board_NN.txt`(그 빌드가 세운 계획·시간)를 적는다. 측정 도구의 `boardplan`이 읽는다.
- 바깥 계획([다른 프로세스 설계](../../docs/2026-12-03-planner-out-of-process-design.md) C-1b): `-researchPlannerHost <계획 프로그램 경로>`를 주면 계획을 게임 밖 계획 프로그램(`LLMTest/core_port/planner_host`, 개발 빌드에는 `-p:ResearchDevelopment=true`로 빌드한 것)에 맡긴다. `-researchPlannerHostLog <파일>`로 요청마다 시간을 받는다. 콘솔 줄의 "일꾼 N명"은 게임 안 설정 값이라 바깥 계획일 때는 프로그램의 일꾼 수와 다르다.
- **2026-12-04 주의 — 돌리기 전에 HID 장치 점검:** `powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/autoplay/hid_probe.ps1`. HID 장치마다 Unity가 시작할 때 하는 질문(제조사 이름 등)을 3초 제한으로 던진다. `NO ANSWER`가 나오는 장치가 있으면 게임을 띄우지 않는다. 이 PC의 Corsair K68 키보드(키보드 보안 필터 드라이버가 끼어 있다)가 그런 상태가 될 때가 있고, 그때는 Unity의 HID 입력 스레드가 막혀 게임이 꺼지는 과정에서 굳는다(다른 프로세스 설계 §12.4·§12.6. 계획 AI와 무관하다). 점검 프로세스 자신도 그때는 끝나지 않는다. **키보드를 뽑았다 꽂으면** 키보드가 다시 대답하고 남은 프로세스(게임·점검)가 사라진다(2026-12-04 확인, 재부팅이 필요 없다). 자동 재생은 끝나면 게임을 스스로 끝내는데(`Application.Quit`) 그 종료가 멈춘 상태에서 강제로 끝내면(`Stop-Process -Force`) 스레드 하나를 남긴 채 끝낼 수 없는 프로세스가 된다(약 2.3GB, 재부팅해야 사라진다). `run_player_cpu.ps1`은 이제 창 닫기로 끝내고(`-End close`) 5초 뒤 남은 프로세스 수를 `end.txt`에 적는다. 측정 뒤 그 줄(`after5s game 0 …`)을 본다. 묶음 측정 앞에는 짧은 실행 하나(`-Rounds 1`)로 게임이 스스로 끝나는지 먼저 확인하고, 하나라도 남으면 게임을 더 띄우지 않는다.
- 미리 컴파일 실험(병렬 설계 §29): `bash LLMTest/core_port/autoplay/run_player.sh pw_combat auto 3 -researchPrewarm Combat`. 범위 `"*"`는 게임 어셈블리 전부, `"**"`는 엔진까지다. 결과의 `prewarm` 줄이 컴파일한 메서드 수와 든 시간이다.

### 에디터를 닫고 배치 모드로 빌드하기 (스테이지별·IL2CPP)

에디터가 프로젝트를 열고 있지 않을 때 쓴다. 스테이지마다 빌드를 따로 만들어 `%TEMP%/ProjectL_ResearchBuild_<뒷단>_<스테이지>`에 둔다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/autoplay/build_player.ps1 -Stages P22 -Backend mono
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/autoplay/build_player.ps1 -Stages P22 -Backend il2cpp
```

- 빌드가 시작할 스테이지는 이 PC의 Play From Boot 설정(레지스트리의 에디터 설정 값)이다. 스크립트가 빌드마다 그 값을 바꾸고 끝나면 원래 값으로 되돌린다. 아는 스테이지는 P22·P30·P57이다(스크립트 안의 표). 빌드 도중 끊기면(2026-12-05에 PC가 꺼졌다) 바뀐 값이 남으므로, 스크립트가 원래 값을 `%TEMP%\ProjectL_ResearchBuildLogs\boot_stage_original.txt`에 적어 두고 다음 실행에서 먼저 되돌린다.
- `-Backend il2cpp`는 Unity에 `-researchBackend il2cpp`를 넘긴다. `Editor/ResearchBuild.cs`가 그 빌드 동안만 스크립팅 뒷단을 IL2CPP로, 코드 걷기를 Minimal로 바꾸고 되돌린다(자동 재생이 게임의 비공개 멤버를 이름으로 찾아서 약하게 둔다).
- 걸리는 시간과 크기(2026-12-03, P22): Mono 106초·2.5GB, IL2CPP 576초·4.4GB.
- 빌드 결과는 로그의 `[ResearchBuild] status=` 줄이다(로그는 `%TEMP%/ProjectL_ResearchBuildLogs`).
- **빌드 뒤에 `git status`를 본다.** 배치 실행이 무관한 에셋(FMOD 목록·폰트·URP 설정)을 고쳐 쓰고, IL2CPP 빌드는 `ProjectSettings/ProjectSettings.asset`에 `Standalone: 0` 줄을 남긴다. 모두 `git checkout`으로 되돌린다.

빌드 실행은 CPU 사용량을 함께 적는 스크립트로 한다(측정 규칙: 10초마다 기록, 90% 넘은 표본 보고).

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/autoplay/run_player_cpu.ps1 -Build "$env:TEMP\ProjectL_ResearchBuild_MONO_P22" -Label mono_w2 -Extra "-researchPlannerWorkers 2"
```

- 결과는 `%TEMP%/ProjectL_ResearchRun/<이름>/`의 `done.txt`(계획 줄·프레임)와 `cpu.txt`(시각·사용량, 마지막 줄이 표본 수·90% 넘은 수·최댓값)다. 6라운드에 약 2.5분 걸린다.
- 이 PC는 성능 카운터가 고장 나 있어서 사용량을 `GetSystemTimes`로 잰다.
- 2026-12-03 결과: P22(IL2CPP·Mono, 일꾼 1·2·3·6명) `LLMTest/results/core_port/20261203_il2cpp_p22/summary.txt`, P30·P57(Mono, 일꾼 1·2·3명) `LLMTest/results/core_port/20261203_workers_p30_p57/summary.txt`. 해석은 [할당 줄이기 설계](../../docs/2026-12-02-planner-allocation-design.md) §10·§11.
- 두 스크립트는 P30·P57 측정에서 이 꼴 그대로 썼다.

### 2026-12-04에 더한 것

- `build_player.ps1`은 게임 빌드 뒤에 계획 프로그램(`LLMTest/core_port/planner_host`)도 개발 조건으로 함께 만든다. 출력은 `%TEMP%/ProjectL_ResearchPlannerHost/bin/PlannerHost/release/ProjectL.PlannerHost.exe`다.
- 미리 띄워 데우기(2026-12-04, [다른 프로세스 설계](../../docs/2026-12-03-planner-out-of-process-design.md) §14): `-researchPlannerHost`를 주면 게임이 시작할 때 계획 프로그램을 띄우고, 프로그램이 실행 파일 옆 `warm/`의 판(`planner_host/warm/`에서 빌드가 복사한다)으로 스스로 데운다. 끄려면 `-researchPlannerPrestart off`를 함께 준다(전처럼 첫 적 턴에 띄운다. 켬·끔을 견줄 때 쓴다). `build_player.ps1`은 계획 프로그램을 빌드한 뒤 그 판을 읽을 수 있는지 확인한다(`--check-warm`). `WARNING: the planner host cannot use the warm boards`가 나오면 Core의 판 형식이 바뀐 것이니 판을 다시 내보낸다(`planner_host/warm/README.md`). 게임 로그 폴더의 `planner_host.log`에 `warm folder …`, `prestart startMs …`, `warmed 3 of 3 ms …` 줄이 남는다.
- `run_player_cpu.ps1`의 새 인자: `-End close|kill`(기본 close), `-KillHostOnce`(계획 프로그램을 처음 보이면 죽이는 실패 시험). 새 출력 `end.txt`: 도는 동안 본 계획 프로그램(부모 프로세스·가장 높았던 메모리·인자), 끝난 방식, 5초 뒤 남은 프로세스 수.
- 바깥 계획을 켜고 재는 예:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/autoplay/run_player_cpu.ps1 -Build "$env:TEMP\ProjectL_ResearchBuild_MONO_P22" -Label p22_on -Extra "-researchPlannerHost $env:TEMP\ProjectL_ResearchPlannerHost\bin\PlannerHost\release\ProjectL.PlannerHost.exe -researchPlannerHostLog $env:TEMP\ProjectL_ResearchRun\p22_on\planner_host.log"
```

- 2026-12-04 결과(P22·P30·P57, 끔·켬 두 번씩): `LLMTest/results/core_port/20261204_c1c_build/summary.txt`. 둘째 적 턴부터의 계획 시간 합이 51.9초에서 6.35초가 됐다(8.2배).
- 2026-12-04 밤 결과(미리 띄워 데우기 켬·끔, P22·P30·P57): `LLMTest/results/core_port/20261204_c2c_build/summary.txt`와 `judgement.txt`. 첫 적 턴의 세 판 합이 12.95초에서 4.20초가 됐다([다른 프로세스 설계](../../docs/2026-12-03-planner-out-of-process-design.md) §14.12).
- `run_player_cpu.ps1`의 `end.txt`에 두 줄이 더 있다(2026-12-04 밤): `before …`(게임을 띄우기 전에 있던 게임·다른 프로그램의 충돌 처리기·계획 프로그램 수)와 `game start 시:분:초`(게임 프로세스 시작 시각). 게임을 띄우기 전부터 있던 충돌 처리기(다른 Unity 게임 것)는 `after5s`의 수에서 뺀다.
- **게임 빌드를 여러 번 띄우는 측정은 키보드(Corsair K68)를 뽑아 두고 한다.** 12-04 밤에 키보드를 꽂은 채 아홉 번 띄워 두 번, 게임이 뜬 직후에 키보드가 대답을 멈췄다(같은 문서 §15.1~§15.3). 뽑아 둔 여덟 번은 멈추지 않았다. 키보드가 빠졌는지는 `Get-PnpDevice -PresentOnly`로 `VID_1B1C&PID_1B3F`가 없는지 본다(HID 질문을 하지 않으므로 멈출 것이 없다).
- `end.txt`에 `game peakWorkingSetMB N`(게임 프로세스의 가장 높았던 메모리) 줄이 더 있다(2026-12-05).
- 계획 DLL 켬(2026-12-05, [IL2CPP·배포 설계](../../docs/2026-12-05-planner-il2cpp-deploy-design.md) §17): `-Extra "-researchPlannerNative <DLL 경로> -researchPlannerNativeLog <파일>"`. Mono 빌드와 IL2CPP 빌드 모두 된다. 결과: `LLMTest/results/core_port/20261205_d2_unity/summary.txt`. IL2CPP 빌드의 적 턴 계획 시간 합이 세 판에서 76.8초(게임 안 계산) → 8.7초, Mono 빌드에서는 게임 밖 계획 + 미리 데우기와 같은 8.9초.
- **DLL을 빌드 폴더에 넣기와 출시 조건 빌드(2026-12-06, 같은 설계 §19~§20).**
  - `build_player.ps1 -NativeDll <DLL 경로>`: 빌드 뒤에 DLL을 `<빌드>\ProjectL_Research_Data\Plugins\x86_64\`에 복사한다. 그러면 `-researchPlannerNative on`으로 게임이 이름으로 찾는다(IL2CPP·Mono 개발 빌드에서 확인, 경로를 줄 때와 시간이 같다). DLL은 게임과 같은 조건으로 만든 것이어야 한다: 개발 빌드에는 `-p:ResearchDevelopment=true`로, 출시 조건 빌드에는 그것 없이.
  - `build_player.ps1 -Release`: 개발 빌드가 아닌 출시 조건 빌드. 출력 폴더는 `…_IL2CPP_REL_<수준>_P22`. **이 빌드에는 게임의 개발 진입(전투로 바로)이 없어 자동 재생이 전투에 닿지 못한다.** 계획 프로그램은 만들지 않는다.
  - `build_player.ps1 -Stripping project|minimal|low|medium|high`: IL2CPP 빌드의 코드 걷기 수준. 없으면 전처럼 minimal, `project`는 프로젝트 설정 그대로. 이 프로젝트의 IL2CPP 기본값은 Minimal이다(빌드 로그의 `projectStripping=`).
  - `run_selfcheck.ps1 -Build <빌드 폴더> -Label <이름>`: 게임을 띄워 계획 DLL의 자체 점검을 돌린다. 게임이 시작할 때 저장된 판 9개(`LLMTest/results/core_port/20261203_c0b_boards`)를 게임 쪽 코드로 읽어 DLL에 맡기고 그때의 계획 기록과 견준다. 결과는 `%TEMP%\ProjectL_ResearchRun\<이름>\selfcheck.txt`(첫 줄 `status=ok boards=9 same=9 problems=0`). 10초쯤 걸리고, 끝나면 창을 닫는다. `-Library <DLL 경로>`를 주면 이름으로 찾지 않고 그 파일을 올린다.
  - 걸린 시간(P22): 출시 조건 IL2CPP 빌드 721초(Minimal), 488초(High). 결과: `LLMTest/results/core_port/20261206_d3_deploy/summary.txt`.
  - **주의(같은 날 저녁에 알게 됨):** `-Release`만 준 빌드는 이 PC의 Play From Boot 설정(전투로 바로)이 구워져 있어 시작 직후 게임이 오류로 멈춘다(출시 조건에는 개발 진입이 없다). 자체 점검은 그래도 돈다. 사람이 돌려 볼 빌드에는 아래 `-Lobby`를 함께 준다.
- **로비에서 시작하는 플레이용 빌드(2026-12-06 저녁, 같은 설계 §22).**
  - `build_player.ps1 -Backend il2cpp -Release -Stripping project -NativeDll <출시 조건 DLL> -Lobby`: Play From Boot 설정을 굽지 않고 Boot 씬에 저장된 값 그대로(로비 시작) 빌드한다. 레지스트리를 건드리지 않는다. 출력 폴더 `%TEMP%\ProjectL_ResearchBuild_IL2CPP_REL_PROJECT_LOBBY`.
  - `play_kit/`의 파일이 빌드 폴더에 복사된다. `run_with_planner_dll.bat`(DLL 켬), `run_without_planner_dll.bat`(DLL 끔), `run_with_planner_dll_60fps.bat`(DLL 켬 + 프레임 상한 60). 셋 다 게임과 함께 `cpu_log.ps1`을 띄워 게임 프로세스의 CPU를 1초마다 `logs\cpu_<방식>_<시각>.txt`에 적는다. 설명은 `README.txt`.
  - `Runtime/ResearchFrameCap.cs`: 실행 인자 `-researchFrameInfo`(게임의 프레임 설정과 5초마다의 초당 프레임 수를 게임 로그에 적는다), `-researchFrameCap N`(프레임 상한). 인자가 없으면 아무 일도 하지 않는다. 이 프로젝트의 품질 설정은 수직 동기가 꺼져 있고 게임 코드에 프레임 상한이 없다.

### LLM 고르는 층을 빌드에서 (2026-12-11)

유닛별 LLM 고르는 층을 게임 빌드에서 돌리고 재는 길이다([빌드 측정 문서](../../docs/2026-12-11-tac-llm-build-measure.md)). LLM for Unity 패키지를 설치하고(`../README.md` §1의 끝), 조정 에셋의 Decision Model이 LLM 종류여야 한다.

1. 빌드(에디터를 닫고, 저장소 루트에서):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/autoplay/build_player.ps1 -Stages P30 -Backend mono -Llm
```

- **`-Llm`이 없으면 잰 AI가 아니게 된다.** 패키지가 측정에 쓴 cuBLAS 라이브러리를 빌드에서 빼고 tinyBLAS를 싣는다. `-Llm`은 이 빌드 동안만 cuBLAS를 싣게 하고, 폴더 이름에 `_LLM`을 붙이고, 계획 프로그램은 만들지 않는다.
- 패키지는 빌드하는 동안 `Assets/StreamingAssets/LlamaLib-v2.0.5/`의 파일 일부를 저장소 루트의 `LLMUnityBuild/`로 옮겼다가 되돌린다. 스크립트가 앞뒤로 같은지 확인한다. **빌드하는 동안 에디터를 켜지 않는다.** 도중에 끊겨 `LLMUnityBuild/moved.json`이 남으면 에디터를 켜기 전에 파일부터 되돌린다.
- 걸린 시간과 크기(P30): Mono 5분 · 3.9GB, IL2CPP 14.5분 · 6.1GB. 모델 파일은 빌드에 들어가지 않는다.
- **빌드 앞에 바뀌어 있는 파일의 사본을 떠 둔다.** 위의 "모두 `git checkout`으로 되돌린다"는 빌드 앞에 그 파일들이 깨끗할 때만 맞다. 이미 고쳐 둔 파일을 배치 빌드가 더 고치면 그 방법으로는 원래 것까지 지워진다(12-11에 글꼴 파일 하나가 그랬다).

2. 게임을 한 번 띄우기(키보드를 뽑고):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/autoplay/run_player_llm.ps1 -Build "$env:TEMP\ProjectL_ResearchBuild_MONO_LLM_P30" -Out LLMTest\results\core_port\<새 폴더> -Mode auto
```

- 키보드 점검, CPU가 50% 아래가 될 때까지 기다리기, GPU 몫 기록, 게임 실행, 10초마다 CPU 기록, 5초 뒤 남은 프로세스 확인을 차례로 한다. 장치 하나라도 대답하지 않으면 게임을 띄우지 않는다. `-Out`은 없는 폴더여야 한다.
- `-Mode auto`는 자동 재생이다. 새 룰에서는 적 턴을 세지 못해 300초가 되면 스스로 끝나고 `done.txt`에 `status=timeout`이 남는다(정상이다). `-Mode play`는 사람이 플레이하고 게임을 닫을 때까지 기다린다.
- `-Llm off`는 LLM을 끈 실행, `-CloseAfterSeconds N`은 N초 뒤 창을 닫는 실행, `-Model <경로>`는 다른 모델 파일이다(없으면 `LLMTest/config/llm_runner.json`의 것).
- 결과: `llm/`(요청 · 답 · 결정), `gpu.tsv`(`gpu_process_log.ps1`이 적는 프로세스별 GPU 몫과 클록), `cpu.txt`, `end.txt`, `player.log`.
- 띄우기 전에 다른 게임이 켜져 있지 않은지 본다. 스크립트는 CPU만 보고 GPU는 보지 않는다(12-11에 다른 게임이 GPU의 49%를 쓰고 있었다).

3. 나눠 줄 빌드(exe만 띄우면 LLM이 돈다):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/autoplay/build_player.ps1 -Backend mono -Release -Lobby -Llm -ShipModel
```

- `-ShipModel`은 측정에 쓴 모델(2.7GB)과 라이선스, 사용 설명(`play_kit_llm/README.txt`)을 빌드에 넣는다. 게임은 실행 인자가 없으면 빌드 안의 모델을 찾아 타이틀에서 미리 올린다. 경로에 한글이 있어도 된다(측정 문서 §10.5). 출력은 `%TEMP%\ProjectL_ResearchBuild_MONO_REL_LLM_MODEL_LOBBY`(6.4GB, 로비에서 시작).
- 더블클릭과 같게 띄워 보기: `run_player_llm.ps1 -Build <폴더> -Out <새 폴더> -Mode play -Bare -CloseAfterSeconds 60`. 모델을 넣은 개발 빌드는 `-Mode auto -Model bundled`로 자동 재생한다.

4. 재는 실행 두 번, 실행마다 게임 밖에 다시 묻기, LLM을 끈 실행까지 묶은 것은 `results/core_port/20261211_build_llm/run_bm2.sh`다. 새로 잴 때는 새 결과 폴더에 도구를 복사하고 그 안의 폴더 이름을 바꿔 쓴다.

### HID 장치 감시 (2026-12-04)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/autoplay/hid_watch.ps1 -Out LLMTest/results/core_port/<날짜>_hid_watch
```

- 키보드가 "대답하지 않는 상태"로 넘어가는 순간을 잡으려는 것이다([다른 프로세스 설계](../../docs/2026-12-03-planner-out-of-process-design.md) §12.6). 30초마다(`-IntervalSeconds`) 작은 점검 프로그램을 돌리고, 어느 HID 장치가 대답을 멈추면 그 순간의 기록(직전 20분 동안 앞에 있던 프로그램과 새로 뜬·사라진 프로그램, 최근 시작된 프로그램, 보안 서비스·드라이버 상태, 시스템 이벤트)을 `watch.txt`에 적고 멈춘다. 최대 12시간(`-MaxHours`).
- 창 제목과 실행 인자는 적지 않는다(프로그램 이름만).
- 점검 프로그램은 처음 한 번 `%TEMP%/ProjectL_HidWatch`에 만들어 둔다.
- 대답이 끊긴 순간의 점검 프로세스 하나는 멈춘 채 남는다. 그 장치를 뽑았다 꽂으면 사라진다.
