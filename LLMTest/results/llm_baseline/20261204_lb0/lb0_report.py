"""LB-0 고정 상황 기준선: 새 실행(Ollama 0.40.18)과 옛 실행(10-22, 11-06)을 나란히 센다.
계획 docs/2026-12-04-llm-unit-choice-plan.md §2 LB-0. 저장된 실행 기록만 읽는다.
사용(LLMTest에서): python results/llm_baseline/20261204_lb0/lb0_report.py"""
import json
import statistics
import sys
from pathlib import Path

sys.stdout.reconfigure(encoding="utf-8")
HERE = Path(__file__).resolve().parent
RUNS = Path("results/llm_compare")
# 옛 실행(인계 문서 §6.2·§6.3). F의 네 폴더는 run.json에서 지시문·순서를 읽어 가른다.
OLD = {
    ("R", "basic", "file"): "20261022T082833.618685Z", ("R", "basic", "reverse"): "20261022T090600.886300Z",
    ("R", "guide", "file"): "20261022T092351.804599Z", ("R", "guide", "reverse"): "20261022T092439.160839Z",
    ("V", "basic", "file"): "20261022T093826.669372Z", ("V", "basic", "reverse"): "20261022T093851.242391Z",
    ("V", "guide", "file"): "20261022T093910.183849Z", ("V", "guide", "reverse"): "20261022T093930.411270Z",
}
OLD_F = ["20261106T033419.254222Z", "20261106T033535.150190Z", "20261106T033555.790076Z", "20261106T033617.333243Z"]


def load(folder):
    run = json.loads((RUNS / folder / "run.json").read_text(encoding="utf-8"))
    rows = {(r["situation"], r["policy"]): r for r in run["rows"]}
    return run, rows


def variant(run):
    # 진영 턴 실행은 지시문 판이 "basic.v2"·"guide.v2"로 적혀 있다
    return run.get("promptVariant", "basic").split(".")[0], run.get("candidateOrder", {"order": "file"})["order"]


def new_runs():
    """실행 이름 → 폴더(콘솔 기록의 마지막 줄 '결과: <경로>')."""
    out = {}
    for log in sorted(HERE.glob("*.log")):
        lines = [line for line in log.read_text(encoding="utf-8", errors="replace").splitlines() if line.strip()]
        last = lines[-1] if lines else ""
        if "llm_compare" in last:
            out[log.stem] = last.replace("\\", "/").rstrip("/").split("/")[-1]
    return out


def judged(rows):
    """판단 비교에 넣는 줄: 정상 응답이고 후보가 둘 이상(R11은 후보가 하나라 빠진다)."""
    return {k: r for k, r in rows.items() if r["status"] == "ok" and r["candidates"] > 1}


def both_orders(file_rows, reverse_rows):
    a, b = judged(file_rows), judged(reverse_rows)
    keys = sorted(set(a) & set(b))
    stable = sum(a[k]["llm_choice"] == b[k]["llm_choice"] for k in keys)
    expected = sum(a[k]["match_expected"] and b[k]["match_expected"] for k in keys)
    return len(keys), stable, expected


def summary(run, rows):
    ok = [r for r in rows.values() if r["status"] == "ok"]
    errors = len(rows) - len(ok)
    not_max = sum(1 for r in ok if r["candidates"] > 1 and not r["choice_is_max"])
    wall = [r["wall_ms"] for r in ok if r.get("wall_ms")]
    return {"요청": len(rows), "형식 오류": errors, "최고점 아님": not_max,
            "지연 중앙 ms": round(statistics.median(wall)) if wall else None, "ollama": run.get("ollamaVersion")}


def main():
    old = {key: load(folder) for key, folder in OLD.items()}
    for folder in OLD_F:
        run, rows = load(folder)
        old[("F", *variant(run))] = (run, rows)
    names = new_runs()
    new = {}
    for name, folder in names.items():
        if name.endswith("_repeat"):
            continue
        fixture, prompt, order = name.split("_")
        new[(fixture, prompt, order)] = load(folder)
    print("## 실행")
    for name, folder in names.items():
        run, rows = load(folder)
        print(f"- {name}: `{folder}` {summary(run, rows)}")
    print("\n## 두 순서 모두 기대와 일치한 판단(옛 → 새)")
    for fixture in ("R", "V", "F"):
        for prompt in ("basic", "guide"):
            line = [f"- {fixture} {prompt}:"]
            for label, table in (("옛", old), ("새", new)):
                keys = [(fixture, prompt, "file"), (fixture, prompt, "reverse")]
                if all(k in table for k in keys):
                    n, stable, expected = both_orders(table[keys[0]][1], table[keys[1]][1])
                    line.append(f"{label} {expected}/{n} ({expected / n:.0%}), 두 순서 같은 선택 {stable}/{n}")
                else:
                    line.append(f"{label} 없음")
            print(" ".join(line[:1]) + " " + " · ".join(line[1:]))
    print("\n## 같은 조건(지시문·순서)에서 옛 실행과 선택이 달라진 판단")
    for key in sorted(new):
        if key not in old:
            continue
        a, b = judged(old[key][1]), judged(new[key][1])
        keys = sorted(set(a) & set(b))
        changed = [k for k in keys if a[k]["llm_choice"] != b[k]["llm_choice"]]
        print(f"- {key[0]} {key[1]} {key[2]}: {len(changed)}/{len(keys)}" + (" — " + ", ".join(f"{s} {p}" for s, p in changed) if changed else ""))
    if "R_basic_file_repeat" in names and ("R", "basic", "file") in new:
        _, first = new[("R", "basic", "file")]
        _, again = load(names["R_basic_file_repeat"])
        fields = ("llm_choice", "scores", "reason")
        same = sum(all(first[k].get(f) == again[k].get(f) for f in fields) for k in first if k in again)
        print(f"\n## 재현: R 기본판 파일 순서를 두 번 — 선택·점수·이유가 글자까지 같은 줄 {same}/{len(first)}")


main()
