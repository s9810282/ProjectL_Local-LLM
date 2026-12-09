"""물음 받기 모드 확인(LLM 단계 계획 §7.3): 시뮬레이터가 쓰는 길(sim/llm_policy.py의 LlamaLibRunner → 확인 프로그램 serve)로
오늘 낮의 고정 상황 요청 44개를 다시 물어, LlamaLib 직접 확인(§7.2)에서 받은 답과 글자까지 같은지 본다.
견주는 답: results/llm_baseline/20261204_llamalib_probe/R_basic_file.tinyblas_nocache_noreason.jsonl(tinyBLAS·캐시 끔·이유 없음).
사용(LLMTest에서): python results/llm_baseline/20261204_lba_serve/serve_check.py [되풀이 횟수=2]"""
import json
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")
from sim.llm_policy import LlamaLibRunner  # noqa: E402

HERE = Path(__file__).resolve().parent
REQUESTS = Path("results/llm_compare/20261204T080144.026916Z/requests")
OLD = Path("results/llm_baseline/20261204_llamalib_probe/R_basic_file.tinyblas_nocache_noreason.jsonl")


def main():
    repeat = int(sys.argv[1]) if len(sys.argv) > 1 else 2
    old = {}
    for line in OLD.read_text(encoding="utf-8").splitlines():
        row = json.loads(line)
        if row["round"] == 0:
            old[row["file"]] = row["response"]
    runner = LlamaLibRunner()
    rows = []
    for round_ in range(repeat):
        for path in sorted(REQUESTS.glob("*.json"), key=lambda p: p.name.encode()):
            body = json.loads(path.read_text(encoding="utf-8"))
            schema = body["format"]
            schema["properties"].pop("reason")
            schema["required"] = ["scores", "choice"]
            reply = runner.ask(body["messages"][0]["content"], body["messages"][1]["content"], schema)
            rows.append({"file": path.name, "round": round_, **reply})
    runner.close()
    (HERE / "R_basic_file.serve.jsonl").write_bytes(
        "".join(json.dumps(r, ensure_ascii=False) + "\n" for r in rows).encode("utf-8"))
    first = {r["file"]: r for r in rows if r["round"] == 0}
    failed = [r for r in rows if not r["ok"]]
    same_old = sum(first[f].get("content") == old.get(f) for f in first)
    again = [r for r in rows if r["round"] > 0]
    same_again = sum(r.get("content") == first[r["file"]].get("content") for r in again)
    ms = [r["ms"] for r in rows if r["ok"]]
    print(f"요청 {len(rows)} · 실패 {len(failed)} · 모델 올림 {runner.load_ms} ms")
    print(f"직접 확인(§7.2)의 답과 글자까지 같음 {same_old}/{len(first)}")
    print(f"다시 물어 글자까지 같음 {same_again}/{len(again)}")
    print(f"요청 지연 중앙 {round(statistics.median(ms))} ms, 최대 {max(ms)} ms")
    print(f"실행기 {runner.identity}")
    return 0 if not failed and same_old == len(first) and same_again == len(again) else 1


raise SystemExit(main())
