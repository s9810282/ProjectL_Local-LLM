"""명령 하나를 측정 규칙대로 돌린다: 코어 10개(0x3FF)·BelowNormal(자식이 물려받음), PC 전체 CPU를 10초마다 기록.
사용: python il_bound.py <CPU 기록 파일> <명령...>   (명령의 작업 폴더는 지금 폴더)"""
import ctypes, json, subprocess, sys, threading, time
from datetime import datetime
from pathlib import Path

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
    return value(idle), value(kern) + value(user)


def main():
    log_path, command = Path(sys.argv[1]), sys.argv[2:]
    me = kernel.GetCurrentProcess()
    if not kernel.SetProcessAffinityMask(me, 0x3FF) or not kernel.SetPriorityClass(me, 0x00004000):
        raise SystemExit("코어 묶기·우선순위 낮추기에 실패했습니다")
    samples, stop = [], threading.Event()

    def sample():
        last_idle, last_total = system_times()
        with log_path.open("w", encoding="utf-8", newline="\n") as log:
            log.write("time\tcpu_percent\n")
            while not stop.wait(10):
                idle, total = system_times()
                used = 100.0 * (1 - (idle - last_idle) / max(1, total - last_total))
                last_idle, last_total = idle, total
                samples.append(used)
                log.write(f"{datetime.now().strftime('%H:%M:%S')}\t{used:.1f}\n")
                log.flush()

    thread = threading.Thread(target=sample, daemon=True)
    thread.start()
    started = time.time()
    code = subprocess.call(command, creationflags=subprocess.BELOW_NORMAL_PRIORITY_CLASS)
    stop.set()
    thread.join()
    summary = {"seconds": round(time.time() - started), "cpu_samples": len(samples),
               "cpu_max": round(max(samples), 1) if samples else None,
               "cpu_mean": round(sum(samples) / len(samples), 1) if samples else None,
               "cpu_over_90": sum(1 for s in samples if s > 90.0)}
    print(json.dumps(summary, ensure_ascii=False), flush=True)
    return code


if __name__ == "__main__":
    raise SystemExit(main())
