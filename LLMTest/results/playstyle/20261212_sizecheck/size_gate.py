"""9B의 한계인가 — 기동 명령의 싼 관문(MT-e)을 모델 크기와 묻는 꼴을 바꿔 다시 묻는다(설계 docs/2026-12-12-commander-model-size-check.md).

새 판을 두지 않는다. MT-e의 상황판(order_boards_*.jsonl)에 두 순서로 묻고, 출력은 order_gate.py ask와 같은 꼴이라
order_gate.py report와 order_side.py를 그대로 쓴다. 모델은 ollama로 부른다(모든 모델을 같은 실행기로 견주려고).

  ask <boards> <출력> <ollama 모델> <지시문 파일> [--read] [--threads N] [--limit K]

  --read     답 앞에 판을 읽는 칸("read")을 둔다(지시문도 그것을 말하는 판을 준다)
  --threads  ollama가 CPU에서 쓰는 스레드 수(모델이 GPU에 다 올라가지 않을 때 CPU 사용량을 묶는다)
  --limit    앞의 K개만 묻는다(연기 확인용)

사용(LLMTest에서): python results/playstyle/20261212_sizecheck/size_gate.py ask …
"""
import hashlib
import json
from pathlib import Path
import sys
import time
import urllib.request

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path.cwd() / "results/playstyle/20261211_cmdplan"))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_cmd import ORDERS, PROMPTS  # noqa: E402
from sim.tac_order import agreed, plan_schema, read_plan, render  # noqa: E402

URL = "http://localhost:11434/api/chat"
READ_LENGTH = 300


def jsonl(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def schema_for(orders: list[str], read: bool) -> dict:
    schema = plan_schema(orders)
    if not read:
        return schema
    return {"type": "object",
            "properties": {"read": {"type": "string", "maxLength": READ_LENGTH}, **schema["properties"]},
            "required": ["read", *schema["required"]]}


def ask_one(model: str, system: str, text: str, schema: dict, predict: int, threads: int | None) -> dict:
    options = {"temperature": 0, "seed": 42, "num_predict": predict, "num_ctx": 8192}
    if threads:
        options["num_thread"] = threads
    body = {"model": model, "stream": False, "think": False, "format": schema, "keep_alive": "30m", "options": options,
            "messages": [{"role": "system", "content": system}, {"role": "user", "content": text}]}
    started = time.time()
    request = urllib.request.Request(URL, data=json.dumps(body).encode("utf-8"), headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=900) as response:
            data = json.loads(response.read().decode("utf-8"))
    except Exception as error:  # noqa: BLE001 — 어떤 실패든 이 요청 하나의 오류로 남긴다
        return {"ok": False, "kind": "request", "error": repr(error), "wallMs": round((time.time() - started) * 1000)}
    return {"ok": True, "content": data.get("message", {}).get("content", ""), "wallMs": round((time.time() - started) * 1000),
            "tokensEvaluated": data.get("prompt_eval_count"), "tokensPredicted": data.get("eval_count"),
            "doneReason": data.get("done_reason")}


def ask(path: Path, out: Path, model: str, prompt_file: str, read: bool, threads: int | None, limit: int | None) -> None:
    if out.exists():
        raise SystemExit(f"이미 있습니다(덮어쓰지 않는다): {out}")
    raw = (PROMPTS / prompt_file).read_bytes()
    system, sha = raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
    rows = jsonl(path)[:limit] if limit else jsonl(path)
    predict = 400 if read else 200
    lines, started = [], time.time()
    for index, row in enumerate(rows, 1):
        answers = []
        for order in ORDERS:
            text, orders = render(row["situation"], row["formation"], None, order)
            reply = ask_one(model, system, text, schema_for(orders, read), predict, threads)
            plan, aim, kind = None, "", "" if reply["ok"] else reply.get("kind", "request")
            if not kind:
                plan, aim, kind = read_plan(reply["content"], orders)
            answer = {"order": order, "plan": plan, "aim": aim, "error": kind, "ms": reply.get("wallMs"),
                      "content": reply.get("content"), "tokensEvaluated": reply.get("tokensEvaluated"),
                      "tokensPredicted": reply.get("tokensPredicted"), "doneReason": reply.get("doneReason")}
            if not reply["ok"]:
                answer["detail"] = reply.get("error")
            if read and reply["ok"] and not kind:
                answer["read"] = json.loads(reply["content"]).get("read", "")
            answers.append(answer)
        plans = [a["plan"] for a in answers]
        both = agreed(*plans) if None not in plans else []
        lines.append({**row, "runner": "ollama", "model": model, "read": read, "threads": threads, "prompt": prompt_file,
                      "promptSha256": sha, "answers": answers, "plan": both,
                      "how": "error" if None in plans else "adopted" if both else "disagree"})
        if index % 10 == 0 or index == len(rows):
            print(f"{index}/{len(rows)}, {time.time() - started:.0f}초", flush=True)
    out.write_bytes("".join(json.dumps(line, ensure_ascii=False) + "\n" for line in lines).encode("utf-8"))
    print(f"모델 {model} · 지시문 {prompt_file} SHA256 {sha[:12]} · read {read} · {time.time() - started:.0f}초")


def main() -> None:
    args = sys.argv[1:]
    if len(args) < 5 or args[0] != "ask":
        raise SystemExit(__doc__)
    flags = args[5:]
    threads = int(flags[flags.index("--threads") + 1]) if "--threads" in flags else None
    limit = int(flags[flags.index("--limit") + 1]) if "--limit" in flags else None
    ask(Path(args[1]), Path(args[2]), args[3], args[4], "--read" in flags, threads, limit)


if __name__ == "__main__":
    main()
