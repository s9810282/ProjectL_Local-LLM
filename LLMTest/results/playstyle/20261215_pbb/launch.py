"""거르는 체의 판을 띄운다(측정 규칙: 논리 코어 10개 · BelowNormal · PC 전체 CPU를 10초마다 기록).

띄우는 법과 CPU를 재는 법은 results/playstyle/20261203_il3/il_launch.py의 것이다. 다른 점은 셋이다: 씨앗과 묶음을 체에 맞췄고,
끝난 묶음(battles.csv가 있는 폴더)은 건너뛰고, 각본 파일을 주어진 폴더에서 읽는다(run_books.py).

  cheap  싼 체: 이름마다 묶음 하나(g0) = 스테이지 15 × 상대 셋 × 첫 씨앗 하나 = 45판
  main   본 체: 이름마다 묶음 다섯(g1 ~ g5) = 스테이지 셋씩 × 상대 셋 × 나머지 씨앗 일곱. g0과 합쳐 360판
이름은 각본 파일의 이름이다. tac(기준 룰)과 game(복제)은 각본이 아니라 그 정책이다.

사용(LLMTest에서): python results/playstyle/20261215_pbb/launch.py cheap|main <도장> --books <폴더> [--books <폴더>] --first-seed 143 --log <이름> [--max 5] 이름…
결과 폴더: results/sim/<도장>_<이름>_g<묶음>
"""
import argparse
import ctypes
from datetime import datetime
import importlib.util
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import time

HERE = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location("il_launch", HERE.parent / "20261203_il3" / "il_launch.py")
il = importlib.util.module_from_spec(spec)
spec.loader.exec_module(il)

SIM = Path("results/sim")
STAGES = [f"Combat_LD_P{n}" for n in range(20, 35)]
PLAYERS = "rush,plan8:c1,plan8:r0:c1"
POLICIES = ("tac", "game")
SEEDS = 8
PAUSE_ABOVE, RESUME_BELOW = 84.0, 68.0      # 다른 프로그램이 바빠지면 내 판을 하나씩 멈추고, 한가해지면 하나씩 잇는다(2026-12-15 12:30)
ntdll = ctypes.windll.ntdll


def hold(process, stop: bool) -> None:
    """판을 두는 프로세스를 멈추거나 잇는다. 계산만 늦어지고 두는 수는 같다."""
    (ntdll.NtSuspendProcess if stop else ntdll.NtResumeProcess)(ctypes.c_void_p(int(process._handle)))


def jobs_for(step: str, stamp: str, names: list[str], books: list[Path], first: int) -> list[tuple[str, list[str]]]:
    parts = [(0, STAGES, first, 1)] if step == "cheap" else \
        [(k, group, first + 1, SEEDS - 1) for k, group in enumerate(il.GROUPS, 1)]
    found = []
    for name in names:
        home = next((folder for folder in books if (folder / f"{name}.json").exists()), None)
        if home is None and name not in POLICIES:
            raise SystemExit(f"각본 파일이 없습니다: {name}")
        for number, stages, start, count in parts:
            folder = f"{stamp}_{name}_g{number}"
            if (SIM / folder / "battles.csv").exists():
                continue                                        # 끝난 묶음
            if (SIM / folder).exists():
                shutil.rmtree(SIM / folder)                     # 이 도구가 만들다 끊긴 묶음. 처음부터 다시 둔다
            found.append((folder, [
                sys.executable, str(HERE / "run_books.py"), str(home or books[0]), "--stages", *stages, "--player", PLAYERS,
                "--enemy", name if name in POLICIES else f"tac:play:{name}", "--seeds", str(count), "--seed-start", str(start),
                "--log", "--out", str(SIM / folder)]))
    return found


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("step", choices=("cheap", "main"))
    parser.add_argument("stamp")
    parser.add_argument("names", nargs="+")
    parser.add_argument("--books", type=Path, action="append", required=True)
    parser.add_argument("--first-seed", type=int, required=True)
    parser.add_argument("--log", required=True, help="이 실행의 기록 이름(launch_<이름>.json, cpu_<이름>.tsv)")
    parser.add_argument("--logs", type=Path, default=HERE, help="기록을 둘 폴더(PB-c는 제 폴더에 둔다)")
    parser.add_argument("--max", type=int, default=5, help="처음에는 8이었다. 다른 프로그램과 겹쳐 90%%를 넘어 줄였다(2026-12-15 12:10)")
    parser.add_argument("--start-below", type=float, default=60.0)
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    cpu_path = args.logs / f"cpu_{args.log}.tsv"
    if cpu_path.exists():
        raise SystemExit(f"기록이 이미 있습니다: {cpu_path}")
    me = il.kernel.GetCurrentProcess()
    if not il.kernel.SetProcessAffinityMask(me, il.MASK) or not il.kernel.SetPriorityClass(me, il.BELOW_NORMAL):
        raise SystemExit("코어 묶기 · 우선순위 낮추기에 실패했습니다")
    queue = jobs_for(args.step, args.stamp, args.names, args.books, args.first_seed)
    total = len(queue)
    print(f"{args.step}: 묶음 {total}개, 한 번에 {args.max}개", flush=True)
    running, codes, samples = [], {}, []
    paused, pauses, high, low = [], 0, 0, 0
    started = last_sample = time.time()
    idle, whole = il.system_times()
    gate_idle, gate_whole = idle, whole
    time.sleep(1)
    with cpu_path.open("w", encoding="utf-8", newline="\n") as log:
        log.write("time\tcpu_percent\trunning\n")
        while queue or running:
            now_idle, now_whole = il.system_times()
            recent = 100.0 * (1 - (now_idle - gate_idle) / max(1, now_whole - gate_whole))
            gate_idle, gate_whole = now_idle, now_whole
            high, low = high + 1 if recent > PAUSE_ABOVE else 0, low + 1 if recent < RESUME_BELOW else 0
            awake = [entry for entry in running if entry[0] not in paused]
            if high >= 2 and len(awake) > 1:
                hold(awake[-1][1], True)
                paused.append(awake[-1][0])
                pauses += 1
            elif low >= 3 and paused:
                hold(next(entry[1] for entry in running if entry[0] == paused[-1]), False)
                paused.pop()
                low = 0
            if queue and not paused and len(running) < args.max and (recent < args.start_below or not running):
                folder, command = queue.pop(0)
                err = open(SIM / f"{folder}.err", "w", encoding="utf-8")
                running.append((folder, subprocess.Popen(
                    command, stdout=subprocess.DEVNULL, stderr=err, creationflags=subprocess.BELOW_NORMAL_PRIORITY_CLASS,
                    env={**os.environ, "PYTHONIOENCODING": "utf-8"}), err))
            time.sleep(1)
            for entry in list(running):
                folder, process, err = entry
                if process.poll() is not None:
                    err.close()
                    codes[folder] = process.returncode
                    running.remove(entry)
                    if process.returncode == 0 and (SIM / f"{folder}.err").stat().st_size == 0:
                        (SIM / f"{folder}.err").unlink()        # 오류 출력이 없으면 빈 파일을 남기지 않는다
                    if process.returncode or len(codes) % 10 == 0 or len(codes) == total:
                        print(f"{len(codes)}/{total} {folder}: {process.returncode} ({time.time() - started:.0f}초)", flush=True)
            if time.time() - last_sample >= 10:
                now_idle, now_whole = il.system_times()
                used = 100.0 * (1 - (now_idle - idle) / max(1, now_whole - whole))
                idle, whole, last_sample = now_idle, now_whole, time.time()
                samples.append(used)
                log.write(f"{datetime.now().strftime('%H:%M:%S')}\t{used:.1f}\t{len(running) - len(paused)}\n")
                log.flush()
    summary = {"step": args.step, "stamp": args.stamp, "names": args.names, "jobs": total, "failed": sorted(k for k, v in codes.items() if v),
               "seconds": round(time.time() - started), "cpu_samples": len(samples),
               "cpu_max": round(max(samples), 1) if samples else None, "cpu_mean": round(sum(samples) / len(samples), 1) if samples else None,
               "cpu_over_90": sum(s > 90.0 for s in samples), "pauses": pauses}
    (args.logs / f"launch_{args.log}.json").write_bytes((json.dumps(summary, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))
    print(json.dumps({k: v for k, v in summary.items() if k != "names"}, ensure_ascii=False), flush=True)
    return 1 if summary["failed"] else 0


if __name__ == "__main__":
    raise SystemExit(main())
