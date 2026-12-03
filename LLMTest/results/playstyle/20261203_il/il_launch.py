"""시뮬레이터 측정을 묶음째로 띄운다(의도 층 실증 계획 §0의 측정 규칙).

- 이 프로세스를 논리 코어 10개(0x3FF)에 묶고 BelowNormal로 낮춘다. 자식 프로세스는 둘 다 물려받는다.
- PC 전체 CPU 사용량을 10초마다 잰다(GetSystemTimes: 그 10초 동안의 평균). 기록 파일에 남긴다.
- 묶음마다 `python sim/run.py … --out results/sim/<UTC>_<tag>_g<k>`를 띄우고, 표준 오류는 그 폴더 이름 + `.err`에 둔다.

사용: python il_launch.py <tag>=<적 이름> [...] --players <쉼표 목록> --seeds N [--seed-start S] [--max 10] --cpu-log <파일>
"""
import argparse
import ctypes
from datetime import datetime, timezone
import json
from pathlib import Path
import subprocess
import sys
import time

ROOT = Path("D:/Unity 6000.0.73f1/Local LLM/LLMTest")
GROUPS = [[f"Combat_LD_P{n}" for n in range(start, start + 3)] for start in (20, 23, 26, 29, 32)]   # 12-02와 같은 5묶음
MASK = 0x3FF
BELOW_NORMAL = 0x00004000

kernel = ctypes.windll.kernel32
kernel.GetCurrentProcess.restype = ctypes.c_void_p
kernel.SetProcessAffinityMask.argtypes = [ctypes.c_void_p, ctypes.c_size_t]
kernel.SetPriorityClass.argtypes = [ctypes.c_void_p, ctypes.c_uint32]


class FILETIME(ctypes.Structure):
    _fields_ = [("lo", ctypes.c_uint32), ("hi", ctypes.c_uint32)]


def system_times():
    idle, kern, user = FILETIME(), FILETIME(), FILETIME()
    kernel.GetSystemTimes(ctypes.byref(idle), ctypes.byref(kern), ctypes.byref(user))
    value = lambda t: (t.hi << 32) | t.lo
    return value(idle), value(kern) + value(user)      # kernel 시간은 idle을 포함한다


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("configs", nargs="+", help="tag=적 이름")
    parser.add_argument("--players", required=True)
    parser.add_argument("--seeds", type=int, required=True)
    parser.add_argument("--seed-start", type=int, default=0)
    parser.add_argument("--max", type=int, default=10)
    parser.add_argument("--cpu-log", type=Path, required=True)
    parser.add_argument("--prefix", default="il")
    args = parser.parse_args()

    me = kernel.GetCurrentProcess()
    if not kernel.SetProcessAffinityMask(me, MASK) or not kernel.SetPriorityClass(me, BELOW_NORMAL):
        raise SystemExit("코어 묶기·우선순위 낮추기에 실패했습니다")

    stamp = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ")
    jobs = []
    for item in args.configs:
        tag, _, enemy = item.partition("=")
        for index, stages in enumerate(GROUPS, start=1):
            name = f"{stamp}_{args.prefix}_{tag}_g{index}"
            command = [sys.executable, "sim/run.py", "--stages", *stages, "--player", args.players, "--enemy", enemy,
                       "--seeds", str(args.seeds), "--seed-start", str(args.seed_start), "--log",
                       "--out", str(Path("results") / "sim" / name)]
            jobs.append((name, command))
    print(f"stamp {stamp}, 묶음 {len(jobs)}개, 한 번에 {args.max}개", flush=True)

    args.cpu_log.parent.mkdir(parents=True, exist_ok=True)
    samples = []
    queue, running, done = list(jobs), [], {}
    started = time.time()
    last_idle, last_total = system_times()
    last_sample = time.time()
    with args.cpu_log.open("w", encoding="utf-8", newline="\n") as log:
        log.write("time\tcpu_percent\trunning\n")
        while queue or running:
            while queue and len(running) < args.max:
                name, command = queue.pop(0)
                err = open(ROOT / "results" / "sim" / f"{name}.err", "w", encoding="utf-8")
                proc = subprocess.Popen(command, cwd=ROOT, stdout=subprocess.DEVNULL, stderr=err,
                                        creationflags=subprocess.BELOW_NORMAL_PRIORITY_CLASS,
                                        env={**__import__("os").environ, "PYTHONIOENCODING": "utf-8"})
                running.append((name, proc, err))
            time.sleep(1)
            for entry in list(running):
                name, proc, err = entry
                if proc.poll() is not None:
                    err.close()
                    done[name] = proc.returncode
                    running.remove(entry)
                    print(f"끝 {name}: {proc.returncode} ({time.time() - started:.0f}초)", flush=True)
            if time.time() - last_sample >= 10:
                idle, total = system_times()
                used = 100.0 * (1 - (idle - last_idle) / max(1, total - last_total))
                last_idle, last_total, last_sample = idle, total, time.time()
                samples.append(used)
                log.write(f"{datetime.now().strftime('%H:%M:%S')}\t{used:.1f}\t{len(running)}\n")
                log.flush()
    over = [s for s in samples if s > 90.0]
    summary = {"stamp": stamp, "jobs": done, "seconds": round(time.time() - started), "cpu_samples": len(samples),
               "cpu_max": round(max(samples), 1) if samples else None,
               "cpu_mean": round(sum(samples) / len(samples), 1) if samples else None, "cpu_over_90": len(over),
               "mask": hex(MASK), "priority": "BelowNormal", "max_parallel": args.max}
    args.cpu_log.with_suffix(".json").write_bytes(json.dumps(summary, ensure_ascii=False, indent=1).encode("utf-8"))
    print(json.dumps(summary, ensure_ascii=False), flush=True)
    return 0 if all(code == 0 for code in done.values()) else 1


if __name__ == "__main__":
    raise SystemExit(main())
