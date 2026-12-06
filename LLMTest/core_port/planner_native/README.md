# 계획 DLL (연구 저장소 전용)

턴 계획 AI를 .NET의 NativeAOT로 미리 기계어로 만든 공유 라이브러리다. 게임이 프로세스를 띄우지 않고 함수처럼 부른다. 설계와 기록: [IL2CPP·배포 설계](../../docs/2026-12-05-planner-il2cpp-deploy-design.md) §13~§21.

- 왜 만드나: 게임 밖 계획 프로그램(`../planner_host`)은 프로세스를 띄워야 해서 IL2CPP 빌드에서 안 되고, 받는 PC에 .NET 8이 깔려 있어야 한다. DLL은 실행기가 안에 들어 있고, Unity의 Mono와 IL2CPP가 같은 방법(P/Invoke)으로 부를 수 있다.
- 계획 코드는 게임과 같은 소스 파일이다(측정 도구의 Core 프로젝트 셋을 그대로 쓴다). 이 폴더에는 내보내는 함수(`Exports.cs`)와 "남길 것" 목록(`Roots.xml`)만 있다.
- **Unity 안에서 된다(2026-12-05 D-2, 설계 §17).** Unity 에디터 배치(Mono), Mono 개발 빌드, IL2CPP 개발 빌드에서 불려 같은 계획을 냈다. IL2CPP 빌드의 적 턴 계획 시간은 세 판(P22·P30·P57) 합쳐 76.8초(게임 안 계산)에서 8.7초가 됐고, Mono 빌드에서는 게임 밖 계획 + 미리 데우기와 같다(8.9초, 데우기 없이).
- **빌드 폴더에 넣으면 게임이 이름으로 찾는다(2026-12-06 D-3, 설계 §20).** DLL을 `<빌드>/ProjectL_Research_Data/Plugins/x86_64/`에 두고 `-researchPlannerNative on`으로 켠다. IL2CPP 개발 빌드 세 판과 Mono 개발 빌드에서 계획이 DLL에서 나왔고, 경로를 인자로 줄 때와 시간이 같다.
- **출시 조건(개발 빌드 아님) IL2CPP 빌드에서도 된다(같은 날).** 지문이 출시 조건 DLL과 같고, 게임 시작 때 도는 자체 점검에서 저장된 판 9개의 계획이 기록과 같다. 다만 출시 조건 빌드에는 전투로 바로 들어가는 개발 진입이 없어 **실제 전투를 돌려 본 것은 아니다.** 그때의 빌드는 "전투로 바로" 설정이 구워져 있어 타이틀에서 오류로 멈춘다. 사람이 돌려 볼 빌드는 `autoplay/build_player.ps1 -Lobby`로 만든다(설계 §22).
- 아직 안 한 것: .NET이 없는 다른 PC에서 돌려 보기, 실행 인자 없이 켜는 법, 팀 저장소에 넣기(설계 §21).

## 빌드

```powershell
$env:PATH = "C:\Program Files (x86)\Microsoft Visual Studio\Installer;" + $env:PATH
```

```powershell
dotnet publish LLMTest/core_port/planner_native -c Release -p:ResearchDevelopment=true --artifacts-path <임시 폴더>
```

- 결과: `<임시 폴더>/publish/PlannerNative/release_win-x64/ProjectLPlannerNative.dll`.
- Visual Studio의 C++ 빌드 도구가 있어야 한다. 첫 줄(PATH)은 그 도구를 찾는 스크립트가 `vswhere.exe`를 이름만으로 부르기 때문에 필요하다. 없으면 링크 단계가 깨진다.
- 처음 빌드할 때 NuGet이 NativeAOT 컴파일러 꾸러미(약 63MB)를 받는다.
- `-p:ResearchDevelopment=true`는 Unity 에디터·개발 빌드와 소스 지문을 맞출 때 준다(계획 프로그램과 같다). **출시 조건 게임 빌드에 넣을 DLL은 이 인자 없이 만든다.** 두 조건은 지문이 다르다(2026-12-06: 개발 `1749:3dd8839c1c08a3de`, 출시 `1738:ff9fbdc8f8c757e0`. 개발용 형식 11개가 빠진다). 조건이 어긋난 DLL을 넣으면 지문이 달라 연결이 꺼지고 게임 안에서 계산한다.
- `-p:PlannerNativeBroadRoots=true`를 더하면 기본 라이브러리를 통째로 남긴다. DLL이 커지지만, `Roots.xml`의 목록이 모자랄 때 확실한 길이다.
- 컴파일에 1~6분, 메모리를 수 GB 쓴다.

## 내보내는 함수

| 함수 | 하는 일 | 돌려주는 값 |
|---|---|---|
| `planner_fingerprint(buffer, capacity)` | 소스 지문을 UTF-8로 쓴다 | 전체 바이트 수 |
| `planner_plan(board, boardLength, workers, requestId, output, outputCapacity, timesMs)` | 판 바이트를 받아 계획을 세우고 계획 바이트를 `output`에 쓴다. `timesMs`에는 시간 셋(판 되살리기, 계획, 계획을 바이트로) | 쓴 바이트 수 |
| `planner_cancel(requestId)` | 그 번호의 계획을 멈춘다(다른 스레드에서 부른다) | 0 |
| `planner_last_error(buffer, capacity)` | 이 스레드에서 마지막으로 실패한 까닭 | 전체 바이트 수 |

- 음수는 실패다: -1 오류, -2 취소됨, -3 받는 버퍼가 작음.
- **어느 함수도 예외를 밖으로 내보내지 않는다.** NativeAOT에서 잡지 못한 예외는 부른 프로세스(게임)를 Windows 시스템 오류 창("스택 기반의 버퍼 오버런" 문구)과 함께 끝낸다. 함수를 더할 때도 이 약속을 지킨다.

## 게임 쪽

`Assets/ResearchEnemyPlanner/PlannerNative.cs`가 부른다. 실행 인자 `-researchPlannerNative <DLL 경로>`가 있을 때만 켜진다. 없음·소스 지문 다름·오류·30초 넘김이면 그 실행 동안 끄고 게임 안에서 계산한다. `-researchPlannerNativeWorkers N`, `-researchPlannerNativeLog <파일>`.

- 인자 값이 `on`이면 DLL을 따로 올리지 않고 실행기가 이름(`ProjectLPlannerNative`)으로 찾는다. 빌드의 `ProjectL_Research_Data/Plugins/x86_64/`에 DLL이 있으면 된다(2026-12-06에 IL2CPP·Mono 빌드에서 확인). 빌드에 넣는 일은 `autoplay/build_player.ps1 -NativeDll <DLL 경로>`가 빌드 뒤 복사로 한다. `Assets/Plugins`에는 넣지 않았다(52MB 파일이 저장소에 들어간다).
- **걷어내기 수준이 Minimal보다 세면 `link.xml`의 Core 어셈블리 줄이 있어야 한다.** 소스 지문은 Core 어셈블리 셋의 형식과 필드를 실행 중에 세는데, 센 수준에서는 IL2CPP가 쓰지 않는 Core 형식을 걷어내 게임 쪽 지문이 달라진다(High에서 형식 1738 → 1636, 연결이 꺼짐). `link.xml`이 Core 어셈블리 셋을 통째로 남기면 High에서도 된다. 이 프로젝트의 IL2CPP 기본 수준은 Minimal이고, 거기서는 그 줄이 없어도 된다.
- 자체 점검: `-researchPlannerSelfCheck <판 폴더>`를 주면 게임이 시작할 때 `PlannerNative.SelfCheck`가 일 스레드에서 돈다(`Runtime/ResearchPlannerSelfCheck.cs`가 부른다). 저장된 판(`board_NN.bin`)을 게임 쪽 코드로 읽어 다시 바이트로 바꾸고 DLL에 맡겨, 그때의 계획 기록(`.txt`)과 견준다. 결과는 `-researchPlannerSelfCheckOut <파일>`(첫 줄 `status=ok boards=9 same=9 problems=0`). 돌리는 스크립트는 `autoplay/run_selfcheck.ps1`, 게임 밖에서 같은 함수를 부르는 것은 측정 도구의 `selfcheck` 모드다.
- **IL2CPP 빌드에는 `Assets/ResearchEnemyPlanner/link.xml`이 있어야 한다.** 게임 쪽 판 옮기기가 이름으로 찾는 기본 라이브러리 멤버를 IL2CPP가 걷어내지 않게 하는 목록이다. 없으면 DLL은 올라가고 지문도 맞지만 "판을 바이트로"에서 `NullReferenceException`이 나고 연결이 꺼진다(게임 안 계산으로 돌아간다. 2026-12-05에 실제로 그랬다).
- Unity 에디터 배치의 결정 내보내기에서 켜기: `decision_dump/run_dump.ps1 -PlannerNative <DLL 경로>`.
- 게임 빌드에서 켜기: `autoplay/run_player_cpu.ps1 … -Extra "-researchPlannerNative <DLL 경로> -researchPlannerNativeLog <파일>"`.
- 로그 줄: `hello library …`(올리고 지문이 맞았다), `plan N … callMs … libPlanMs …`(계획 하나), `disabled: …`(꺼졌다. 까닭과 예외 내용).

## 확인

```powershell
<측정 도구 exe> nativecheck LLMTest/results/core_port/20261203_c0b_boards/p22,LLMTest/results/core_port/20261203_c0b_boards/p30,LLMTest/results/core_port/20261203_c0b_boards/p57 3 -researchPlannerNative <DLL 경로> -researchPlannerNativeWorkers 6
```

측정 도구가 게임과 같은 연결 코드로 DLL을 불러, 판 9개를 세 바퀴 계획하고 12-03의 기록과 견준다. 틀린 바이트, 취소, 게임의 입구(`TryPlan`)도 본다. DLL이 죽으면 측정 도구가 시스템 오류 창과 함께 죽는다.

## 알아 둘 것

- `Roots.xml`: NativeAOT는 쓰지 않는 코드와 그 정보를 걷어낸다. 판 옮기기 코드(`PlannerBoardCodec`)는 형식의 생성자·속성·필드를 이름으로 찾으므로, 그 형식들을 남기라고 적어 둔다. Core 어셈블리 셋은 프로젝트 파일에서 통째로 남긴다. 판이나 계획에 새 컬렉션 형식이 들어가면 이 목록에 더한다.
- 값 형식을 담은 제네릭 형식(`ReadOnlyCollection<CellCoord>` 같은 것)은 Core 코드가 그 꼴을 직접 쓰고 있어야 DLL 안에 만들어진다. 게임의 다른 곳에서만 만드는 꼴이 판에 들어오면 DLL이 그 판을 읽지 못한다(오류 값이 오고 게임 안에서 계산한다).
- 지금 SDK(8.0.303)가 고르는 NativeAOT 컴파일러 8.0.7에는 알려진 취약성 경고(NU1903)가 붙어 있다. 배포에 쓰려면 SDK를 새 패치로 올린다.
- Windows 64비트 전용이다.
- `Roots.xml`과 `link.xml`은 같은 일을 서로 다른 쪽에서 한다. `Roots.xml`은 DLL을 만들 때(NativeAOT), `link.xml`은 게임을 IL2CPP로 빌드할 때 쓰인다. 판이나 계획에 새 컬렉션 형식이 들어가면 둘 다에 더한다.
- DLL이 기대는 것은 Windows 기본 DLL 다섯과 Windows 10에 들어 있는 C 실행 라이브러리뿐이다(`../../results/core_port/20261205_d2_unity/dll_dependents.txt`). .NET이 없는 PC에서 실제로 돌려 본 것은 아니다.
- DLL의 일꾼 스레드는 게임 프로세스 안에서 보통 우선순위로 돈다. 논리 코어 16개인 연구 PC에서는 기다리는 동안 33ms 넘는 프레임이 없었다. 코어가 적은 PC는 재지 않았다.
- 게임과 한 프로세스다. DLL 안에서 잡지 못하는 오류(스택 넘침 등)가 나면 게임도 함께 죽는다.
