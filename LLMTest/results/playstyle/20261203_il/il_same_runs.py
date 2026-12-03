"""다시 돌린 판이 옛 기록과 같은지 맞대 본다(의도 층 실증 계획 검증 1).

행동 기록·사건 기록(actions 전체)과 판 기록(record)을 견준다. 시간 칸(seconds, 계획 AI의 seconds·deep_seconds)은 뺀다.
사용: python il_same_runs.py <새 폴더 무늬> <옛 폴더 무늬>    (둘 다 results/sim 아래 glob)
"""
import json
from pathlib import Path
import sys

ROOT = Path("D:/Unity 6000.0.73f1/Local LLM/LLMTest/results/sim")


def strip(record: dict) -> dict:
    record = json.loads(json.dumps(record))
    record.pop("seconds", None)
    for side in record.get("planner", {}).values():
        side.pop("seconds", None)
        side.pop("deep_seconds", None)
    return record


def files(pattern: str) -> dict:
    return {path.name: path for folder in sorted(ROOT.glob(pattern)) if folder.is_dir()
            for path in (folder / "battles").glob("*.json")}


def main() -> int:
    new, old = files(sys.argv[1]), files(sys.argv[2])
    same = 0
    different = []
    missing = []
    for name, path in sorted(new.items()):
        if name not in old:
            missing.append(name)
            continue
        a = json.loads(path.read_text(encoding="utf-8"))
        b = json.loads(old[name].read_text(encoding="utf-8"))
        if a["actions"] == b["actions"] and strip(a["record"]) == strip(b["record"]):
            same += 1
        else:
            what = "행동·사건" if a["actions"] != b["actions"] else "판 기록"
            different.append(f"{name} ({what})")
    print(f"새 판 {len(new)}: 옛 기록과 같음 {same}, 다름 {len(different)}, 옛 기록 없음 {len(missing)}")
    for line in different + missing:
        print("  ", line)
    return 0 if same == len(new) and new else 1


if __name__ == "__main__":
    raise SystemExit(main())
