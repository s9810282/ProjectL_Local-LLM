"""S4(득실 먼저)를 게임 실행기 LlamaLib으로 묻는다 — 설계 docs/2026-12-12-commander-prompt-phrasing-design.md §10.7.

ollama로 물은 phrase_gate.py ask와 같은 판 · 같은 지시문 · 같은 화면 · 같은 답 꼴이다. 실행기만 MT-e(order_gate.py ask)와 같은 LlamaLib이다.
답은 그 캐시(sim.tac_llm.cache_path)에 쌓이니, 끊겨도 다시 돌리면 앞의 답은 캐시에서 읽는다.

  check <boards>                              화면 글자가 MT-e(sim.tac_order.render)와 같은지 본다(LLM 없음)
  ask <boards> <출력> [--limit K] [--no-cache]  두 순서로 묻는다. --no-cache는 캐시를 읽지도 쓰지도 않는다(§10.10, 12-12 더함)
  report <LlamaLib 기준선> <S4 LlamaLib> <S4 ollama 1회> <S4 ollama 2회>   §10.7의 선과 곁 값

사용(LLMTest에서): LLM_RUNNER_CONFIG=config/llm_runner.9b.json python results/playstyle/20261212_phrase/s4_llamalib.py …
"""
from collections import Counter
import hashlib
import json
from pathlib import Path
import statistics
import sys
import time

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.path.insert(0, str(Path.cwd() / "results/playstyle/20261212_sizecheck"))
sys.stdout.reconfigure(encoding="utf-8")

from phrase_gate import KO, best_line, jsonl, pct, schema, screen  # noqa: E402
from sim.tac_cmd import ORDERS, PROMPTS  # noqa: E402
from sim.tac_order import WORDS, agreed, read_plan, render, word  # noqa: E402

PROMPT = "battle.order.v2.s4.txt"
FIELDS = ["danger", "opening"]
AIM_KEY = "outline"


def screens(rows: list[dict]):
    for row in rows:
        for order in ORDERS:
            text, orders = render(row["situation"], row["formation"], None, order)
            if text != screen(row, orders):
                raise SystemExit(f"화면 글자가 MT-e와 다르다: {row.get('stage')} {row.get('round')} {order}")
            yield row, order, text, orders


def check(path: Path) -> None:
    rows = jsonl(path)
    count = sum(1 for _ in screens(rows))
    print(f"화면 글자가 MT-e(render)와 같음: {count}/{2 * len(rows)}")


def ask(path: Path, out: Path, limit: int | None, use_cache: bool = True) -> None:
    from sim.llm_policy import AnswerCache, shared_runner
    from sim.tac_llm import cache_path
    if out.exists():
        raise SystemExit(f"이미 있습니다(덮어쓰지 않는다): {out}")
    raw = (PROMPTS / PROMPT).read_bytes()
    system, sha = raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
    rows = jsonl(path)[:limit] if limit else jsonl(path)
    runner = shared_runner()
    cache = AnswerCache(cache_path(runner.identity)) if use_cache else None
    lines, answers, started = [], [], time.time()
    for row, order, text, orders in screens(rows):
        sch = schema(orders, FIELDS, AIM_KEY)
        key = AnswerCache.key(runner.identity, system, text, sch)
        saved = cache.get(key) if cache is not None else None
        reply = {"ok": True, "content": saved["content"]} if saved is not None else runner.ask(system, text, sch)
        plan, aim, kind = None, "", "" if reply["ok"] else reply.get("kind", "request")
        if not kind:
            plan, aim, kind = read_plan(reply["content"], orders)
            if not kind:
                aim = json.loads(reply["content"]).get(AIM_KEY, "")
        if not kind and saved is None and cache is not None:
            cache.put(key, reply["content"], {"ms": reply.get("ms"), "tokensEvaluated": reply.get("tokensEvaluated"),
                                              "tokensPredicted": reply.get("tokensPredicted")})
        answer = {"order": order, "orders": orders, "plan": plan, "aim": aim, "error": kind, "cached": saved is not None,
                  "ms": reply.get("wallMs"), "runnerMs": reply.get("ms"), "content": reply.get("content"),
                  "tokensPredicted": reply.get("tokensPredicted") if saved is None else saved.get("tokensPredicted"),
                  "stop": reply.get("stop")}
        if not reply["ok"]:
            answer["detail"] = reply.get("error")
        answers.append(answer)
        if len(answers) < len(ORDERS):
            continue
        plans = [a["plan"] for a in answers]
        both = agreed(*plans) if None not in plans else []
        lines.append({**row, "runner": "llamalib", "model": runner.identity["model"], "prompt": PROMPT, "promptSha256": sha,
                      "singleN": False, "fields": FIELDS, "aimKey": AIM_KEY, "answers": answers, "plan": both,
                      "how": "error" if None in plans else "adopted" if both else "disagree"})
        answers = []
        if len(lines) % 10 == 0 or len(lines) == len(rows):
            print(f"{len(lines)}/{len(rows)}, {time.time() - started:.0f}초", flush=True)
    out.write_bytes("".join(json.dumps(line, ensure_ascii=False) + "\n" for line in lines).encode("utf-8"))
    print(f"실행기 LlamaLib · 지시문 {PROMPT} SHA256 {sha[:12]} · 모델 {runner.identity['model'][-12:]} · {time.time() - started:.0f}초")


def measures(rows: list[dict]) -> dict:
    asks = [a for r in rows for a in r["answers"]]
    adopted = [r for r in rows if r["how"] == "adopted"]
    counts = Counter(word(r["plan"][0]) for r in adopted)
    top = max(counts.values(), default=0)
    hit, line = best_line(adopted)
    return {"rows": len(rows), "asks": len(asks), "bad": sum(bool(a["error"]) for a in asks), "adopted": len(adopted),
            "m1": len(adopted) / len(rows), "top": top, "topWord": counts.most_common(1)[0][0] if counts else "",
            "m2": top / len(adopted) if adopted else 0.0, "hit": hit, "line": line, "m3": hit / len(adopted) if adopted else 0.0,
            "counts": counts}


def first(answer: dict) -> str | None:
    return word(answer["plan"][0]) if answer["plan"] else None


def report(base_path: Path, lib_path: Path, ol1_path: Path, ol2_path: Path) -> None:
    named = [("기준선 v2 · LlamaLib(MT-e)", jsonl(base_path)), ("**S4 · LlamaLib**", jsonl(lib_path)),
             ("S4 · ollama 1회", jsonl(ol1_path)), ("S4 · ollama 2회", jsonl(ol2_path))]
    base = measures(named[0][1])
    lib_rows = named[1][1]
    lib = measures(lib_rows)
    print("# S4를 게임 실행기(LlamaLib)로 — 두 순서 관문\n")
    print("상황판 조정용 76개, 9B. 선(설계 §10.7): 나아짐 = M1 ≥ LlamaLib 기준선 + 15%p, 해결 = M1 ≥ 70% · M2 ≤ 90% · M3 ≤ 80%, "
          "실행기 차이 = M1이 53.5 ~ 74.1% 안인가\n")
    print("| 판 | 못 읽은 답 | M1 두 순서 일치 | M2 가장 많은 명령 | M3 한 줄 룰이 맞히는 몫 | 가장 잘 맞는 한 줄 |\n|---|---|---|---|---|---|")
    for name, rows in named:
        m = measures(rows)
        print(f"| {name} | {pct(m['bad'], m['asks'])} | {pct(m['adopted'], m['rows'])} | {pct(m['top'], m['adopted'])} ({KO.get(m['topWord'], '-')}) "
              f"| {pct(m['hit'], m['adopted'])} | {m['line']} |")
    print("\n## 판정\n")
    if lib["bad"] > 0.01 * lib["asks"]:
        print(f"- 못 읽은 답 {pct(lib['bad'], lib['asks'])}가 1%를 넘었다. **판정하지 않는다.**")
    else:
        line = base["m1"] + 0.15
        print(f"- 게임 실행기에서도 나아짐(M1 ≥ {line:.1%}): **{'넘음' if lib['m1'] >= line else '못 넘음'}** (M1 {lib['m1']:.1%})")
        solved = lib["m1"] >= 0.7 and lib["m2"] <= 0.9 and lib["m3"] <= 0.8
        print(f"- 해결(M1 ≥ 70% · M2 ≤ 90% · M3 ≤ 80%): **{'넘음' if solved else '못 넘음'}**")
        inside = 0.535 <= lib["m1"] <= 0.741
        print(f"- 실행기 차이(M1 53.5 ~ 74.1%): **{'흔들림 크기 안' if inside else '실행기에 따라 다르다'}**")
    print("\n## 곁 값(판정 아님)\n")
    fresh = [a for r in lib_rows for a in r["answers"] if not a.get("cached") and a["ms"] is not None]
    tokens = [a["tokensPredicted"] for r in lib_rows for a in r["answers"] if a.get("tokensPredicted")]
    if fresh:
        print(f"- 보낸 요청 {len(fresh)}개의 지연(벽시계) 가운데값 {statistics.median(a['ms'] for a in fresh) / 1000:.1f}초, "
              f"가장 긴 것 {max(a['ms'] for a in fresh) / 1000:.1f}초")
    base_fresh = [a["ms"] for r in named[0][1] for a in r["answers"] if a.get("ms") is not None]
    if base_fresh:
        print(f"- (견줌) 기준선 v2 · LlamaLib 지연 가운데값 {statistics.median(base_fresh) / 1000:.1f}초")
    if tokens:
        print(f"- 답 토큰 수 평균 {statistics.mean(tokens):.1f}, 가장 많은 것 {max(tokens)} (답 길이 한도 200)")
    stops = Counter(str(a.get("stop")) for r in lib_rows for a in r["answers"] if not a.get("cached"))
    print(f"- 멈춘 까닭(보낸 요청): {dict(stops)}")
    for other_name, other in named[2:]:
        by_key = {(r["stage"], r["round"], r.get("player"), r.get("seed")): r for r in other}
        same_first = same_text = total = same_how = 0
        for r in lib_rows:
            o = by_key[(r["stage"], r["round"], r.get("player"), r.get("seed"))]
            same_how += r["how"] == o["how"]
            for a, b in zip(r["answers"], o["answers"]):
                total += 1
                same_first += first(a) is not None and first(a) == first(b)
                same_text += a["content"] == b["content"]
        print(f"- {other_name}와 견줌: 같은 판 · 같은 순서의 첫 명령이 같은 답 {pct(same_first, total)}, 답 글이 같은 답 {pct(same_text, total)}, "
              f"두 순서의 일치 여부가 같은 판 {pct(same_how, len(lib_rows))}")
    danger = sum(1 for r in lib_rows if all(a["content"] for a in r["answers"])
                 and len({json.loads(a["content"]).get("danger") for a in r["answers"]}) == 1)
    print(f"- 두 순서의 위험(danger) 글이 글자까지 같은 판: {pct(danger, len(lib_rows))} (ollama 1회는 50/76)")
    for place, order in enumerate(ORDERS):
        c = Counter(first(r["answers"][place]) for r in lib_rows if r["answers"][place]["plan"])
        print(f"- {'정해진' if order == 'fwd' else '뒤집은'} 순서의 첫 명령: " + ", ".join(f"{KO[w]} {c[w]}" for w in WORDS if c[w]))
    print("- 일치한 판의 첫 명령: " + ", ".join(f"{KO[w]} {lib['counts'][w]}" for w in WORDS if lib["counts"][w]))
    print("\n## 일치한 판의 사정(LlamaLib)\n")
    from phrase_gate import CONDITIONS
    print("| 판의 사정 | 적 턴 | " + " | ".join(KO[w] for w in WORDS) + " | 갈림 |\n|---|---|" + "---|" * (len(WORDS) + 1))
    for name, cond in CONDITIONS.items():
        hit = [r for r in lib_rows if cond(r)]
        c = Counter(word(r["plan"][0]) for r in hit if r["how"] == "adopted")
        print(f"| {name} | {len(hit)} | " + " | ".join(str(c[w]) for w in WORDS) + f" | {sum(r['how'] != 'adopted' for r in hit)} |")


def main() -> None:
    args = sys.argv[1:]
    if len(args) == 2 and args[0] == "check":
        check(Path(args[1]))
    elif len(args) >= 3 and args[0] == "ask":
        flags = args[3:]
        limit = int(flags[flags.index("--limit") + 1]) if "--limit" in flags else None
        ask(Path(args[1]), Path(args[2]), limit, "--no-cache" not in flags)
    elif len(args) == 5 and args[0] == "report":
        report(Path(args[1]), Path(args[2]), Path(args[3]), Path(args[4]))
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main()
