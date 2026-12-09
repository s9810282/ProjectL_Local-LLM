"""재는 설정을 cuBLAS · 캐시 끔으로 바꾼 뒤의 확인(LLM 단계 계획 §7.3, Q-F4 = A).
시뮬레이터가 쓰는 길(sim/llm_policy.py의 LlamaLibRunner, 설정 파일 그대로)로 고정 상황 요청 44개를 두 번 묻는다.
- 같은 입력에 같은 답이 나오는가(글자, 점수와 선택)
- 이유 문장을 빼도 점수와 선택이 같은가: §7.2에서 cuBLAS · 캐시 끔으로 이유까지 받은 답과 견준다
- tinyBLAS(앞의 설정)와 고른 후보가 얼마나 같은가
사용(LLMTest에서): python results/llm_baseline/20261204_lba_serve_cublas/serve_check.py"""
import json
from pathlib import Path
import re
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")
from sim.llm_policy import LlamaLibRunner  # noqa: E402

HERE = Path(__file__).resolve().parent
REQUESTS = Path("results/llm_compare/20261204T080144.026916Z/requests")
PROBE = Path("results/llm_baseline/20261204_llamalib_probe")
CHOICE = re.compile(r'"choice"\s*:\s*"(c\d+)"')
SCORES = re.compile(r'"scores"\s*:\s*\[([^\]]*)\]')


def parts(text):
    """(점수, 고른 후보). 이유 문장이 잘려 JSON이 깨진 답도 읽는다."""
    scores, choice = SCORES.search(text or ""), CHOICE.search(text or "")
    return (scores.group(1).replace(" ", "") if scores else None, choice.group(1) if choice else None)


def old(name):
    out = {}
    for line in (PROBE / name).read_text(encoding="utf-8").splitlines():
        row = json.loads(line)
        if row["round"] == 0:
            out[row["file"]] = row["response"]
    return out


def main():
    runner = LlamaLibRunner()
    assert runner.identity["backend"] == "cublas" and runner.identity["cachePrompt"] is False, runner.identity
    rows = []
    for round_ in range(2):
        for path in sorted(REQUESTS.glob("*.json"), key=lambda p: p.name.encode()):
            body = json.loads(path.read_text(encoding="utf-8"))
            schema = body["format"]
            schema["properties"].pop("reason")
            schema["required"] = ["scores", "choice"]
            reply = runner.ask(body["messages"][0]["content"], body["messages"][1]["content"], schema)
            rows.append({"file": path.name, "round": round_, **reply})
    runner.close()
    (HERE / "R_basic_file.serve_cublas.jsonl").write_bytes(
        "".join(json.dumps(r, ensure_ascii=False) + "\n" for r in rows).encode("utf-8"))
    first = {r["file"]: r for r in rows if r["round"] == 0}
    again = {r["file"]: r for r in rows if r["round"] == 1}
    failed = [r for r in rows if not r["ok"]]
    with_reason, tiny = old("R_basic_file.cublas_nocache.jsonl"), old("R_basic_file.tinyblas_nocache_noreason.jsonl")
    n = len(first)
    print(f"요청 {len(rows)} · 실패 {len(failed)} · 모델 올림 {runner.load_ms} ms · 실행기 {runner.identity}")
    print(f"다시 물어 글자까지 같음 {sum(first[f].get('content') == again[f].get('content') for f in first)}/{n} · "
          f"점수와 선택이 같음 {sum(parts(first[f].get('content')) == parts(again[f].get('content')) for f in first)}/{n}")
    print(f"이유까지 받은 답(§7.2 cuBLAS · 캐시 끔)과 점수·선택이 같음 "
          f"{sum(parts(first[f].get('content')) == parts(with_reason.get(f)) for f in first)}/{n}, 선택만 "
          f"{sum(parts(first[f].get('content'))[1] == parts(with_reason.get(f))[1] for f in first)}/{n}")
    print(f"tinyBLAS · 캐시 끔 · 이유 없음(앞의 설정)과 선택이 같음 "
          f"{sum(parts(first[f].get('content'))[1] == parts(tiny.get(f))[1] for f in first)}/{n}")
    ms = [r["ms"] for r in rows if r["ok"]]
    print(f"요청 지연 중앙 {round(statistics.median(ms))} ms, 최대 {max(ms)} ms · 입력 읽기 중앙 "
          f"{round(statistics.median(r['promptMs'] for r in rows if r['ok']))} ms · 답 쓰기 중앙 "
          f"{round(statistics.median(r['predictedMs'] for r in rows if r['ok']))} ms")
    return 1 if failed else 0


raise SystemExit(main())
