# 데우는 판

계획 프로그램이 뜨자마자 계획을 한 번씩 돌려 보는 판이다([다른 프로세스 설계](../../../docs/2026-12-03-planner-out-of-process-design.md) §14).
막 뜬 .NET 프로세스의 첫 계획은 몇 배 느리다. 이 판으로 미리 돌려 두면 게임의 첫 적 턴이 빠르다.

| 파일 | 무엇 |
|---|---|
| `warm_01_p22.bin` | P22(자동 재생 빌드의 판 이름)의 첫 적 턴 판 |
| `warm_02_p30.bin` | P30의 첫 적 턴 판 |
| `warm_03_p57.bin` | P57의 첫 적 턴 판 |

- 2026-12-03에 Mono 개발 빌드가 실행 인자 `-researchDumpBoards`로 내보낸 판(`LLMTest/results/core_port/20261203_c0b_boards/`의 `board_01.bin`)을 복사한 것이다.
- `dotnet build`가 이 폴더의 `*.bin`을 계획 프로그램 실행 파일 옆 `warm/`으로 복사한다. 게임 쪽 연결 코드(`PlannerRemote`)는 미리 띄울 때 그 폴더를 `--warm`으로 넘긴다.
- **판은 Core 형식의 필드 이름에 묶여 있다.** 소스가 바뀌어 판의 꼴이 달라지면 계획 프로그램이 이 판을 읽지 못하고 데우기가 조용히 빠진다(계획은 정상으로 세운다. 첫 적 턴만 다시 느려진다). 읽는지 보는 법:

```bash
<ProjectL.PlannerHost.exe 경로> --check-warm <그 실행 파일 옆의 warm 폴더>
```

- 못 읽으면 다시 내보낸다: 게임 빌드를 `-researchDumpBoards <폴더>`로 돌려(`autoplay/run_player_cpu.ps1 -Extra`) 스테이지마다 나온 `board_01.bin`을 위 이름으로 복사한다.
- 다른 스테이지의 판을 더 넣어도 된다(이름순으로 최대 16개를 읽는다). 판 하나에 데우는 시간이 1.5~3초쯤 는다.
- 시험용 판으로 만드는 길(측정 도구 `warmboards`)도 있지만 P57에서 덜 데워졌다(설계 §14.10). 급할 때만 쓴다.
