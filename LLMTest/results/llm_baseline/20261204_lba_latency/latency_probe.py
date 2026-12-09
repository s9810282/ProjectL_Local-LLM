"""요청 하나의 시간이 어디에 드는지 잰다(LLM 단계 계획 §7.3 뒤, 사용자 물음 "요청 하나가 3.3초면 너무 길다").
실제 LLM 판(results/sim/20261204T102921Z_lba_smoke_llm)의 요청 가운데 서로 다른 열 개를 골라,
GPU 방식(tinyBLAS / cuBLAS) × 프롬프트 캐시(끔 / 켬)와 Ollama에 두 번씩 다시 묻는다.
답은 저장한 답(results/llm_cache)에 넣지 않는다. 재는 설정을 바꾸는 것이 아니라 내역을 보는 것이다.
사용(LLMTest에서): python results/llm_baseline/20261204_lba_latency/latency_probe.py"""
import json
from pathlib import Path
import statistics
import subprocess
import sys

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path.cwd() / "tools"))
sys.stdout.reconfigure(encoding="utf-8")
from sim.llm_policy import PROMPTS, LlamaLibRunner, answer_schema, load_runner_config, read_answer  # noqa: E402
import run_ollama_test as ollama  # noqa: E402

HERE = Path(__file__).resolve().parent
SOURCE = Path("results/sim/20261204T102921Z_lba_smoke_llm/llm_requests.jsonl")
CUBLAS = "core_port/llm_probe/artifacts/cublas/bin/LlmProbe/release_win-x64/ProjectL.LlmProbe.exe"


def gpu():
    out = subprocess.run(["nvidia-smi", "--query-gpu=utilization.gpu,memory.used", "--format=csv,noheader"],
                         capture_output=True, text=True).stdout.strip()
    return out


def pick():
    rows = [json.loads(line) for line in SOURCE.read_text(encoding="utf-8").splitlines()]
    seen, band, free = set(), [], []
    for row in rows:
        mark = (row["prompt"], row["user"])
        if mark in seen:
            continue
        seen.add(mark)
        (free if row["enemy"] == "enemy-llm" else band).append(row)
    chosen = band[:8] + free[:2]
    return [{"prompt": r["prompt"], "user": r["user"], "aliases": list(r["aliases"]), "floor": r["enemy"] != "enemy-llm"}
            for r in chosen]


def main():
    requests = pick()
    systems = {r["prompt"]: (PROMPTS / r["prompt"]).read_text(encoding="utf-8") for r in requests}
    base = load_runner_config()
    variants = [("tinyblas·캐시 끔(확정한 설정)", dict(base)), ("tinyblas·캐시 켬", dict(base, cachePrompt=True)),
                ("cublas·캐시 끔", dict(base, exe=CUBLAS, backend="cublas")),
                ("cublas·캐시 켬", dict(base, exe=CUBLAS, backend="cublas", cachePrompt=True))]
    rows = []
    for label, config in variants:
        runner = LlamaLibRunner(config)
        before = gpu()
        runner.ask(systems[requests[0]["prompt"]], requests[0]["user"], answer_schema(requests[0]["aliases"]))   # 모델 올리기
        for round_ in range(2):
            for index, request in enumerate(requests):
                reply = runner.ask(systems[request["prompt"]], request["user"], answer_schema(request["aliases"]))
                choice = read_answer(reply.get("content"), request["aliases"])[1] if reply["ok"] else None
                rows.append({"variant": label, "round": round_, "index": index, "floor": request["floor"],
                             "gpuBefore": before, "choice": choice, **reply})
        runner.close()
    before = gpu()
    for round_ in range(3):                # 첫 바퀴는 모델 올리기라 뺀다
        for index, request in enumerate(requests):
            body = {"model": ollama.DEFAULT_MODEL, "stream": False, "think": False,
                    "messages": [{"role": "system", "content": systems[request["prompt"]]},
                                 {"role": "user", "content": request["user"]}],
                    "format": answer_schema(request["aliases"]), "options": ollama.OPTIONS}
            response, wall, error = ollama.send(body)
            if round_ == 0:
                continue
            content = (response or {}).get("message", {}).get("content")
            rows.append({"variant": "Ollama 0.40.18", "round": round_ - 1, "index": index, "floor": request["floor"],
                         "gpuBefore": before, "ok": response is not None, "error": error, "content": content,
                         "choice": read_answer(content, request["aliases"])[1] if content else None, "ms": wall,
                         "promptMs": round((response or {}).get("prompt_eval_duration", 0) / 1e6),
                         "predictedMs": round((response or {}).get("eval_duration", 0) / 1e6),
                         "tokensEvaluated": (response or {}).get("prompt_eval_count"),
                         "tokensPredicted": (response or {}).get("eval_count")})
    (HERE / "latency.jsonl").write_bytes("".join(json.dumps(r, ensure_ascii=False) + "\n" for r in rows).encode("utf-8"))

    first = {r["index"]: r["choice"] for r in rows if r["variant"] == variants[0][0] and r["round"] == 0}
    med = lambda values: round(statistics.median(v for v in values if v is not None))
    print(f"요청 {len(requests)}개(바닥 있는 화면 8, 바닥 없는 화면 2) × 두 번. 화면 글자 수 중앙 {med(len(r['user']) for r in requests)}")
    for label in [v[0] for v in variants] + ["Ollama 0.40.18"]:
        mine = [r for r in rows if r["variant"] == label]
        ok = [r for r in mine if r["ok"]]
        band = [r for r in ok if r["floor"]]
        again = sum(a["content"] == b["content"] for a in mine for b in mine
                    if a["round"] == 0 and b["round"] == 1 and a["index"] == b["index"])
        same = sum(r["choice"] == first[r["index"]] for r in mine if r["round"] == 0)
        print(f"- {label}: 실패 {len(mine) - len(ok)} · 지연 중앙 {med(r['ms'] for r in ok)} ms"
              f"(바닥 있는 화면 {med(r['ms'] for r in band)}, 바닥 없는 화면 {med(r['ms'] for r in ok if not r['floor'])}) · "
              f"입력 읽기 {med(r['promptMs'] for r in ok)} ms / 답 쓰기 {med(r['predictedMs'] for r in ok)} ms · "
              f"입력 토큰 {med(r['tokensEvaluated'] for r in ok)} · 출력 토큰 {med(r['tokensPredicted'] for r in ok)} · "
              f"다시 물어 글자까지 같음 {again}/{len(requests)} · 확정한 설정과 같은 선택 {same}/{len(requests)} · "
              f"시작 때 GPU {mine[0]['gpuBefore']}")


main()
