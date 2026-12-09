"""복제의 옛 수 확인(LLM 단계 계획 §3): 새로 돌린 판의 행동 기록이 옛 기록과 글자까지 같은지 본다.
시간 칸(seconds, 계획 AI의 시간)은 빼고 견준다.
사용(LLMTest에서): python results/playstyle/20261204_lb/same_as_old.py <새 접두> <옛 접두>
  예: python results/playstyle/20261204_lb/same_as_old.py 20261204T…Z_lbav_game 20261202T000516Z_ms_game"""
import json
from pathlib import Path
import sys

sys.stdout.reconfigure(encoding="utf-8")
SIM = Path("results/sim")
TIME_KEYS = {"seconds", "deep_seconds"}


def strip(value):
    if isinstance(value, dict):
        return {k: strip(v) for k, v in value.items() if k not in TIME_KEYS}
    if isinstance(value, list):
        return [strip(v) for v in value]
    return value


def battles(prefix):
    out = {}
    for folder in sorted(SIM.glob(prefix + "_g*")):
        if folder.is_dir():
            for path in (folder / "battles").glob("*.json"):
                out[path.name] = path
    return out


def main():
    new, old = battles(sys.argv[1]), battles(sys.argv[2])
    shared = sorted(set(new) & set(old))
    different = []
    for name in shared:
        a = strip(json.loads(new[name].read_text(encoding="utf-8")))
        b = strip(json.loads(old[name].read_text(encoding="utf-8")))
        if a != b:
            different.append(name)
    print(f"새 기록 {len(new)}판 · 옛 기록과 이름이 겹치는 판 {len(shared)} · 행동 기록과 판 요약이 같은 판 {len(shared) - len(different)}/{len(shared)}")
    for name in different:
        print("  다름:", name)
    return 1 if different or not shared or len(shared) != len(new) else 0


raise SystemExit(main())
