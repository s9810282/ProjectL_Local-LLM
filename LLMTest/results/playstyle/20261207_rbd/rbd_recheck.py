"""RB-d의 d2: 본 측정 기록 확인과 재집계(계획 docs/2026-12-06-rule-ai-rebuild-plan.md).

설정마다 성격 지표 재집계(sim.playstyle)와 새 값 셈(rb_metrics.py count)을 값 도구 rb_report.py가 읽는 자리(<자료 폴더>/ps_<이름>,
k_<이름>.csv)에 만든다. 이미 있으면 다시 만들지 않는다. **값은 찍지 않는다.** 찍는 것은 판 수, 다시 돌린 기록이 저장 기록과
같은 판 수, 종료 상태뿐이다(값 도구는 사용자의 눈 점검 뒤에 돌린다).

사용(LLMTest에서): python results/playstyle/20261207_rbd/rbd_recheck.py <자료 폴더> <이름>=<접두> [...]
"""
import csv
import json
import os
from pathlib import Path
import subprocess
import sys

sys.stdout.reconfigure(encoding="utf-8")
RBA = Path("results/playstyle/20261206_rba/rb_metrics.py")
ENV = {**os.environ, "PYTHONIOENCODING": "utf-8"}


def main():
    data = Path(sys.argv[1])
    data.mkdir(parents=True, exist_ok=True)
    for item in sys.argv[2:]:
        name, prefix = item.split("=", 1)
        folders = sorted(p for p in Path("results/sim").glob(prefix + "_g*") if p.is_dir())
        if not folders:
            raise SystemExit(f"결과 폴더가 없습니다: results/sim/{prefix}_g*")
        style = data / f"ps_{name}"
        if not (style / "battles.csv").exists():
            subprocess.run([sys.executable, "-m", "sim.playstyle", *map(str, folders), "--jobs", "4", "--out", str(style)],
                           check=True, env=ENV, stdout=subprocess.DEVNULL)
        counted = data / f"k_{name}.csv"
        if not counted.exists():
            subprocess.run([sys.executable, str(RBA), "count", prefix, "--out", str(counted), "--jobs", "4"],
                           check=True, env=ENV, stdout=subprocess.DEVNULL)
        same = json.loads((style / "run.json").read_text(encoding="utf-8"))
        with counted.open(encoding="utf-8-sig", newline="") as handle:
            rows = list(csv.DictReader(handle))
        battles = sum(len(list((folder / "battles").glob("*.json"))) for folder in folders)
        print(f"{name}: 판 기록 {battles}개 · 성격 지표 재집계에서 다시 돌린 기록이 같음 {same['same']}/{same['battles']} · "
              f"새 값 셈에서 같음 {sum(int(r['replay_same']) for r in rows)}/{len(rows)}", flush=True)


if __name__ == "__main__":
    main()
