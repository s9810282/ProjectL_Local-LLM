"""S4(득실 먼저 적기)를 순서 섞기로 확인 — 설계 docs/2026-12-12-commander-prompt-phrasing-design.md §4 · §5의 3.

results/playstyle/20261212_shuffle/shuffle_gate.py와 같은 회전(정해진 목록을 한 칸씩 돌린 n가지)으로 묻되,
지시문은 battle.order.v2.s4.txt, 답의 칸은 danger · opening · outline · plan(phrase_gate.schema)이다. 판 하나마다 출력에 한 줄씩 덧붙인다.
보고는 shuffle_gate.py report <이 출력> <S4 두 순서 출력>으로 낸다.

사용(LLMTest에서): python results/playstyle/20261212_phrase/s4_shuffle.py <boards> <출력> [--limit K]
"""
import hashlib
import json
from pathlib import Path
import sys
import time

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path.cwd() / "results/playstyle/20261212_sizecheck"))
sys.path.insert(0, str(Path.cwd() / "results/playstyle/20261212_shuffle"))
sys.path.insert(0, str(Path.cwd() / "results/playstyle/20261212_phrase"))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_cmd import PROMPTS  # noqa: E402
from sim.tac_order import orders_for, read_plan  # noqa: E402
from size_gate import ask_one  # noqa: E402
from shuffle_gate import jsonl, rotations, screen  # noqa: E402
from phrase_gate import schema  # noqa: E402

MODEL = "hf.co/unsloth/Qwen3.5-9B-GGUF:Q4_K_M"
PROMPT_FILE = "battle.order.v2.s4.txt"
FIELDS = ["danger", "opening"]
AIM_KEY = "outline"


def main() -> None:
    args = sys.argv[1:]
    if len(args) < 2:
        raise SystemExit(__doc__)
    path, out = Path(args[0]), Path(args[1])
    limit = int(args[args.index("--limit") + 1]) if "--limit" in args else None
    if out.exists():
        raise SystemExit(f"이미 있습니다(덮어쓰지 않는다): {out}")
    raw = (PROMPTS / PROMPT_FILE).read_bytes()
    system, sha = raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
    rows = jsonl(path)[:limit] if limit else jsonl(path)
    total, done, started = sum(len(orders_for(r["formation"])) for r in rows), 0, time.time()
    with out.open("ab") as sink:
        for row in rows:
            answers = []
            for turn, orders in enumerate(rotations(orders_for(row["formation"]))):
                reply = ask_one(MODEL, system, screen(row, orders), schema(orders, FIELDS, AIM_KEY), 400, None)
                plan, aim, kind = None, "", "" if reply["ok"] else reply.get("kind", "request")
                if not kind:
                    plan, aim, kind = read_plan(reply["content"], orders)
                    if not kind:
                        aim = json.loads(reply["content"]).get(AIM_KEY, "")
                answer = {"rotation": turn, "orders": orders, "plan": plan, "aim": aim, "error": kind, "ms": reply.get("wallMs"),
                          "content": reply.get("content"), "tokensPredicted": reply.get("tokensPredicted")}
                if not reply["ok"]:
                    answer["detail"] = reply.get("error")
                answers.append(answer)
                done += 1
            line = {**row, "runner": "ollama", "model": MODEL, "prompt": PROMPT_FILE, "promptSha256": sha, "fields": FIELDS,
                    "aimKey": AIM_KEY, "answers": answers}
            sink.write((json.dumps(line, ensure_ascii=False) + "\n").encode("utf-8"))
            sink.flush()
            print(f"{done}/{total}, {time.time() - started:.0f}초", flush=True)
    print(f"모델 {MODEL} · 지시문 {PROMPT_FILE} SHA256 {sha[:12]} · {time.time() - started:.0f}초")


if __name__ == "__main__":
    main()
