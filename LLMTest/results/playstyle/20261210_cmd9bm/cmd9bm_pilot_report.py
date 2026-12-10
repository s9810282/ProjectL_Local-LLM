"""9B 지휘관 본 측정의 시범을 읽는다. 판당 요청 수 · 지연 · 판당 시간과 360판의 어림만 찍는다. 승패는 읽지 않는다.

사용(LLMTest에서): python results/playstyle/20261210_cmd9bm/cmd9bm_pilot_report.py <results/sim 아래의 시범 폴더> [...]
  본 측정의 묶음 폴더를 주면 그 묶음들의 같은 값을 찍는다(진행 확인용).
"""
from collections import Counter
import csv
import json
from pathlib import Path
import statistics
import sys

sys.stdout.reconfigure(encoding="utf-8")
LIMIT_HOURS = 5.0


def jsonl(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()] if path.exists() else []


def main() -> int:
    battles, seconds, turns, asks = 0, 0.0, [], []
    for folder in map(Path, sys.argv[1:]):
        with (folder / "battles.csv").open(encoding="utf-8-sig", newline="") as handle:
            rows = list(csv.DictReader(handle))
        battles += len(rows)
        seconds += sum(float(row["seconds"]) for row in rows)
        turns += jsonl(folder / "tac_cmd.jsonl")
        asks += jsonl(folder / "tac_cmd_requests.jsonl")
        run = json.loads((folder / "tac_cmd_run.json").read_text(encoding="utf-8"))
        for name, info in run.items():
            print(f"{folder.name}: {name} · 지시문 {info['prompt']} SHA256 {info['promptSha256'][:12]} · 모델 {info['runner']['model'][:19]}")
    sent = sorted(r["wallMs"] for r in asks if not r["cached"] and r["wallMs"] is not None)
    how = Counter(r["how"] for r in turns)
    errors = sum(bool(r["error"]) for r in asks)
    per_battle = seconds / battles
    print(f"판 {battles}개 · 적 턴 {len(turns)}개(판당 {len(turns) / battles:.1f}) · 요청 {len(asks)}개(판당 {len(asks) / battles:.1f}, "
          f"보낸 것 {len(sent)} · 저장한 답 {len(asks) - len(sent)}) · 못 읽은 답 · 응답 없음 {errors}")
    print(f"보낸 요청의 지연 중앙 {statistics.median(sent) if sent else '—'}ms · 두 순서가 같은 턴 {how['adopted']} · 갈린 턴 {how['disagree']} · 오류 {how['error']}")
    print(f"판당 시간 평균 {per_battle:.1f}초(판 기록의 seconds 합 {seconds:.0f}초)")
    hours = per_battle * 360 / 3600
    print(f"360판의 어림 {hours:.2f}시간(선 {LIMIT_HOURS}시간) → {'씨앗 26~33, 360판' if hours <= LIMIT_HOURS else '씨앗 26~29, 180판(설계 §5.3)'}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
