"""LlamaLib 확인(계획 TP-21): 오늘 Ollama에 보낸 요청을 LlamaLib에 그대로 다시 물은 결과를 센다.
- 재현: 같은 요청을 두 번 물어 답 글자가 같은가, 고른 후보가 같은가
- Ollama와의 일치: 고른 후보가 같은가, 기대 판단과의 일치는 어떻게 달라지는가
- 지연
사용(LLMTest에서): python results/llm_baseline/20261204_llamalib_probe/probe_report.py [변형 ...]
변형 = 출력 파일 이름의 가운데 토막(tinyblas, tinyblas_nocache, cublas, cublas_nocache). 없으면 있는 것 모두."""
import json
import re
import statistics
import sys
from pathlib import Path

sys.stdout.reconfigure(encoding="utf-8")
HERE = Path(__file__).resolve().parent
RUNS = Path("results/llm_compare")
SOURCE = {"F_basic_file": "20261204T080911.093542Z", "F_guide_file": "20261204T081013.566646Z",
          "R_basic_file": "20261204T080144.026916Z", "R_guide_file": "20261204T080541.954348Z"}
CHOICE = re.compile(r'"choice"\s*:\s*"(c\d+)"')


def pick(text):
    """답에서 고른 후보만 꺼낸다. 이유 문장이 잘려 JSON이 깨져도 읽는다."""
    found = CHOICE.search(text)
    return found.group(1) if found else None


def report(name, variant):
    path = HERE / f"{name}.{variant}.jsonl"
    if not path.exists():
        return
    rows = [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]
    first = {r["file"]: r for r in rows if r["round"] == 0}
    second = {r["file"]: r for r in rows if r["round"] == 1}
    run = json.loads((RUNS / SOURCE[name] / "run.json").read_text(encoding="utf-8"))
    by_file = {f"{r['situation']}.{r['policy']}.json": r for r in run["rows"]}
    both = [f for f in first if f in second]
    same_text = sum(first[f]["response"] == second[f]["response"] for f in both)
    same_pick = sum(pick(first[f]["response"]) == pick(second[f]["response"]) for f in both)
    broken = no_choice = same_choice = judged = llama_expected = ollama_expected = 0
    for f, r in first.items():
        row = by_file[f]
        try:
            json.loads(r["response"])
        except json.JSONDecodeError:
            broken += 1
        alias = pick(r["response"])
        if alias is None:
            no_choice += 1
            continue
        if row["candidates"] <= 1:
            continue
        judged += 1
        # 별칭 → 원래 ID(실행 기록의 점수 칸 "c1:원래ID=점수 …"에서)
        names = {part.split(":")[0]: part.split(":")[1].rsplit("=", 1)[0] for part in row["scores"].split()}
        choice = names.get(alias)
        expected = row["expected"] if isinstance(row["expected"], list) else [row["expected"]]
        same_choice += choice == row["llm_choice"]
        llama_expected += choice in expected
        ollama_expected += bool(row["match_expected"])
    ms1 = [r["ms"] for r in first.values()]
    ms2 = [r["ms"] for r in second.values()]
    wall = [r["wall_ms"] for r in run["rows"] if r.get("wall_ms")]
    print(f"- {name} · {variant}: 요청 {len(first)} · JSON이 깨진 답 {broken}(선택을 못 읽은 답 {no_choice}) · "
          f"두 번 물어 글자까지 같음 {same_text}/{len(both)}, 고른 후보가 같음 {same_pick}/{len(both)} · "
          f"Ollama와 같은 선택 {same_choice}/{judged} · 기대와 일치 LlamaLib {llama_expected}/{judged} 대 Ollama {ollama_expected}/{judged} · "
          f"지연 중앙 ms {round(statistics.median(ms1))} / {round(statistics.median(ms2)) if ms2 else '-'} (Ollama {round(statistics.median(wall))})")


def main():
    variants = sys.argv[1:] or sorted({p.name.split(".")[1] for p in HERE.glob("*_file.*.jsonl") if not p.name.startswith("invalid")})
    for variant in variants:
        for name in SOURCE:
            report(name, variant)


main()
