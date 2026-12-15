"""9B에게 작전 각본을 쓰게 하고 문법을 검사한다(PB-c의 C2 · C3). 설계 docs/2026-12-15-llm-playbook-generation-design.md §10.7.

답은 모두 answers_<이름>.jsonl에 남긴다(난수 씨앗, 온도, 날 글자, 거절의 까닭). 저장한 답만으로 뒤의 실험을 다시 돌릴 수 있다.
검사를 지난 각본은 <이름>/l01.json … 으로 쓴다. 번호는 물은 차례 그대로이고, 거절된 번호는 비어 있다.

사용(LLMTest에서): LLM_RUNNER_CONFIG=config/llm_runner.9b.json python results/playstyle/20261215_pbc/ask_books.py <이름> --first-seed 101 --count 40 [--prompt battle.playbook.v1.txt]
"""
import argparse
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import sys
import time

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.llm_policy import LlamaLibRunner, load_runner_config  # noqa: E402
from sim.play_gen import dump  # noqa: E402
from sim.tac_order import ASSAULT, COUNTED, COUNTS, GUARD, LENGTH, LURE  # noqa: E402
from sim.tac_play import COMPARE, FACTS, MAX_AIM, MAX_CONDITIONS, MAX_PLAYS, check  # noqa: E402

HERE = Path(__file__).resolve().parent
TEMPERATURE, TOKENS = 0.8, 700
USER = "Write one playbook."
ORDER = {"anyOf": [
    {"type": "object", "properties": {"order": {"type": "string", "enum": [ASSAULT, LURE, GUARD]}}, "required": ["order"],
     "additionalProperties": False},
    {"type": "object", "properties": {"order": {"type": "string", "enum": list(COUNTED)}, "ready": {"type": "integer", "enum": list(COUNTS)}},
     "required": ["order", "ready"], "additionalProperties": False}]}
CONDITION = {"type": "array", "minItems": 3, "maxItems": 3,
             "prefixItems": [{"type": "string", "enum": list(FACTS)}, {"type": "string", "enum": list(COMPARE)},
                             {"type": "integer", "minimum": 0, "maximum": 100}]}
SCHEMA = {"type": "object",
          "properties": {
              "aim": {"type": "string", "maxLength": MAX_AIM},
              "plays": {"type": "array", "minItems": 1, "maxItems": MAX_PLAYS, "items": {
                  "type": "object",
                  "properties": {"when": {"type": "array", "minItems": 1, "maxItems": MAX_CONDITIONS, "items": CONDITION},
                                 "plan": {"type": "array", "minItems": 1, "maxItems": LENGTH, "items": ORDER}},
                  "required": ["when", "plan"], "additionalProperties": False}}},
          "required": ["aim", "plays"], "additionalProperties": False}


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("name")
    parser.add_argument("--first-seed", type=int, required=True)
    parser.add_argument("--count", type=int, required=True)
    parser.add_argument("--prompt", default="battle.playbook.v1.txt")
    args = parser.parse_args()
    if "9b" not in os.environ.get("LLM_RUNNER_CONFIG", ""):
        raise SystemExit("LLM_RUNNER_CONFIG에 9B 설정을 주세요")
    path, books = HERE / f"answers_{args.name}.jsonl", HERE / args.name
    if path.exists():
        raise SystemExit(f"이미 물었습니다(덮어쓰지 않습니다): {path}")
    raw = (Path("prompts") / args.prompt).read_bytes()
    system = raw.decode("utf-8")
    runner = LlamaLibRunner(load_runner_config())
    books.mkdir()
    why, started = Counter(), time.time()
    with path.open("w", encoding="utf-8", newline="\n") as handle:
        for number in range(1, args.count + 1):
            options = {"temperature": TEMPERATURE, "seed": args.first_seed + number - 1, "n_predict": TOKENS}
            runner.config["options"] = options
            reply = runner.ask(system, USER, SCHEMA)
            refused, book = [], None
            if not reply["ok"]:
                refused = [("runner", reply.get("error", ""))]
            else:
                try:
                    book = json.loads(reply["content"])
                    refused = check(book)
                except json.JSONDecodeError as error:
                    refused = [("parse", str(error))]
            for kind in {kind for kind, _ in refused}:
                why[kind] += 1
            if not refused:
                (books / f"l{number:02d}.json").write_bytes(dump(book))
            handle.write(json.dumps({
                "number": number, "ok": not refused, "refused": refused, "content": reply.get("content"), "options": options,
                "prompt": args.prompt, "promptSha256": hashlib.sha256(raw).hexdigest(), "user": USER,
                "schemaSha256": hashlib.sha256(json.dumps(SCHEMA, sort_keys=True).encode("utf-8")).hexdigest(),
                "runner": {k: v for k, v in runner.identity.items() if k != "options"}, "ms": reply.get("ms"), "tokensEvaluated": reply.get("tokensEvaluated"),
                "tokensPredicted": reply.get("tokensPredicted"), "stop": reply.get("stop")}, ensure_ascii=False) + "\n")
            handle.flush()
            print(f"{number}/{args.count} 씨앗 {options['seed']}: {'통과' if not refused else '거절 ' + '; '.join(t for _, t in refused)[:150]} "
                  f"({reply.get('ms')}ms, {reply.get('tokensPredicted')}토큰)", flush=True)
    runner.close()
    passed = len(list(books.glob("l*.json")))
    print(f"검사 통과 {passed}/{args.count}, 거절의 까닭 {dict(why)}, {time.time() - started:.0f}초")


if __name__ == "__main__":
    main()
