"""MT-e 싼 관문의 도구: 새 판을 두지 않고, 저장된 적 턴의 판에 기동 명령으로 물어만 본다. 선과 예상은 명령문 문서 §8.

  boards <판 기록 접두> <출력>       저장된 적 턴마다 화면에 쓸 사실을 만든다(LLM 없음). 접두는 여러 턴 계획의 판(tac_plan.jsonl이 있는 것)
  show <boards 파일> <스테이지> <라운드>   화면 하나를 그대로 찍는다(LLM 없음)
  ask <boards 파일> <출력> [지시문]   두 순서로 묻는다(기억 없음). 지시문을 안 주면 battle.order.v1.txt(12-12에 v2를 고를 수 있게 더함)
  report <ask의 출력>               선 C0~C3과 곁 값

사용(LLMTest에서): LLM_RUNNER_CONFIG=config/llm_runner.9b.json python results/playstyle/20261211_cmdplan/order_gate.py <명령> …
"""
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path
import statistics
import sys
import time

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.main_focus import initial_state  # noqa: E402
from sim.playstyle import replay_steps  # noqa: E402
from sim.tac_ai import TacPolicy  # noqa: E402
from sim.tac_cmd import ORDERS, PROMPTS  # noqa: E402
from sim.tac_order import PROMPT_FILE, WORDS, agreed, facts, plan_schema, read_plan, render, word  # noqa: E402

SIM = Path("results/sim")
KO = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}


def jsonl(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def write(path: Path, rows: list[dict]) -> None:
    if path.exists():
        raise SystemExit(f"이미 있습니다(덮어쓰지 않는다): {path}")
    path.write_bytes("".join(json.dumps(row, ensure_ascii=False) + "\n" for row in rows).encode("utf-8"))


def pct(part: int, whole: int) -> str:
    return f"{part}/{whole} = {part / whole:.1%}" if whole else "0/0"


def boards(prefix: str, out: Path) -> None:
    folders = [SIM / prefix] if (SIM / prefix).is_dir() else sorted(p for p in SIM.glob(prefix + "_g*") if p.is_dir())
    rows = []
    for folder in folders:
        saved = {(r["stage"], r["player"], r["seed"], r["round"]): r for r in jsonl(folder / "tac_plan.jsonl")}
        for path in sorted((folder / "battles").glob("*.json")):
            data = json.loads(path.read_text(encoding="utf-8"))
            record = data["record"]
            turns, _, _ = replay_steps(initial_state(record), data["actions"][:-1])
            policy = TacPolicy()
            for turn in turns:
                key = (record["stage"], record["player"].removeprefix("player-"), record["seed"], turn.round)
                found = facts(policy, turn.start)
                view = saved[key]["situation"]
                if view["nextPlayerTurn"]["reachable"] > found["inPlayersReach"] + found["justArrived"]:
                    raise SystemExit(f"사실이 어긋난다: {key}")
                rows.append({"stage": key[0], "player": key[1], "seed": key[2], "round": key[3], "situation": view, "formation": found})
    write(out, rows)
    print(f"적 턴 {len(rows)}개 · 서로 다른 화면 {len({render(r['situation'], r['formation'], None)[0] for r in rows})}개 → {out}")


def show(path: Path, stage: str, round_: int) -> None:
    row = next(r for r in jsonl(path) if r["stage"].endswith(stage) and r["round"] == round_)
    print(json.dumps(json.loads(render(row["situation"], row["formation"], None)[0]), ensure_ascii=False, indent=1))


def ask(path: Path, out: Path, prompt_file: str = PROMPT_FILE) -> None:
    from sim.llm_policy import AnswerCache, shared_runner
    from sim.tac_llm import cache_path
    raw = (PROMPTS / prompt_file).read_bytes()
    system, sha = raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
    runner = shared_runner()
    cache = AnswerCache(cache_path(runner.identity))
    rows, lines, started = jsonl(path), [], time.time()
    for index, row in enumerate(rows, 1):
        answers = []
        for order in ORDERS:
            text, orders = render(row["situation"], row["formation"], None, order)
            schema = plan_schema(orders)
            key = AnswerCache.key(runner.identity, system, text, schema)
            saved = cache.get(key)
            reply = {"ok": True, "content": saved["content"]} if saved is not None else runner.ask(system, text, schema)
            plan, aim, kind = None, "", "" if reply["ok"] else reply.get("kind", "request")
            if not kind:
                plan, aim, kind = read_plan(reply["content"], orders)
            if not kind and saved is None:
                cache.put(key, reply["content"], {"ms": reply.get("ms"), "tokensEvaluated": reply.get("tokensEvaluated"),
                                                  "tokensPredicted": reply.get("tokensPredicted")})
            answers.append({"order": order, "plan": plan, "aim": aim, "error": kind, "ms": reply.get("wallMs"), "content": reply.get("content"),
                            **({"detail": reply.get("error")} if not reply["ok"] else {})})
        plans = [a["plan"] for a in answers]
        both = agreed(*plans) if None not in plans else []
        lines.append({**row, "prompt": prompt_file, "promptSha256": sha, "answers": answers, "plan": both,
                      "how": "error" if None in plans else "adopted" if both else "disagree"})
        if index % 50 == 0:
            print(f"{index}/{len(rows)}, {time.time() - started:.0f}초", flush=True)
    write(out, lines)
    print(f"지시문 {prompt_file} SHA256 {sha[:12]} · 모델 {runner.identity['model'][:19]} · {time.time() - started:.0f}초")


def report(path: Path) -> None:
    rows = jsonl(path)
    asks = [a for r in rows for a in r["answers"]]
    adopted = [r for r in rows if r["how"] == "adopted"]
    first = Counter(word(r["plan"][0]) for r in adopted)
    top = max(first.values(), default=0)
    mixed = [r for r in adopted if len(r["plan"]) >= 2]
    bad = sum(bool(a["error"]) for a in asks)
    sent = [a["ms"] for a in asks if a["ms"] is not None]
    how = Counter(r["how"] for r in rows)
    lines = (("C0 못 읽은 답", pct(bad, len(asks)), "1% 이하", bad <= 0.01 * len(asks)),
             ("C1 첫 명령이 두 순서에서 같음", pct(len(adopted), len(rows)), "70% 이상", len(adopted) >= 0.7 * len(rows)),
             ("C2 가장 많은 명령의 몫", pct(top, len(adopted)), "90% 이하", top <= 0.9 * len(adopted)),
             ("C3 둘 이상의 명령으로 된 계획", pct(len(mixed), len(adopted)), "20% 이상", len(mixed) >= 0.2 * len(adopted)))
    print(f"## 싼 관문 (적 턴 {len(rows)}개, 요청 {len(asks)}개, 보낸 요청의 지연 가운데값 {statistics.median(sent) if sent else 0:.0f}ms)\n")
    print("| 선 | 값 | 기준 | |\n|---|---|---|---|")
    for name, value, rule, ok in lines:
        print(f"| {name} | {value} | {rule} | {'넘음' if ok else '**못 넘음**'} |")
    print(f"\n**관문: {'넘음' if all(ok for *_, ok in lines) else '못 넘음'}** (갈림 {how['disagree']}, 오류 {how['error']})\n")
    print("## 곁 값 (판정 아님)\n")
    print("- 첫 명령: " + ", ".join(f"{KO[name]} {first[name]}" for name in WORDS))
    print("- 많이 나온 계획: " + ", ".join(f"{' → '.join(KO[word(s)] + s[len(word(s)):] for s in plan)} ({n})"
                                    for plan, n in Counter(tuple(r["plan"]) for r in adopted).most_common(10)))
    for place, name in enumerate(ORDERS):
        single = Counter(word(r["answers"][place]["plan"][0]) for r in rows if r["answers"][place]["plan"])
        print(f"- {'정해진' if name == 'fwd' else '뒤집은'} 순서의 첫 명령: " + ", ".join(f"{KO[w]} {single[w]}" for w in WORDS))
    print("\n| 판의 사정 | 적 턴 | " + " | ".join(KO[name] for name in WORDS) + " | 갈림 |\n|---|---|" + "---|" * (len(WORDS) + 1))
    groups = defaultdict(list)
    for r in rows:
        can, units = r["situation"]["thisTurn"]["canAttack"], r["formation"]["unitsThatCanAct"]
        groups["칠 수 있는 유닛: 아무도 없음" if can == 0 else "칠 수 있는 유닛: 모두" if can >= units else "칠 수 있는 유닛: 일부"].append(r)
        if r["situation"]["thisTurn"]["canAttackMain"]:
            groups["메인을 칠 수 있다"].append(r)
        if r["formation"]["playersThatCanReachHeadquarters"]:
            groups["본진에 닿는 상대가 있다"].append(r)
        if r["formation"]["frontToRear"] >= 4:
            groups["앞뒤로 네 걸음 넘게 벌어졌다"].append(r)
    for name, mine in sorted(groups.items()):
        count = Counter(word(r["plan"][0]) if r["plan"] else "갈림" for r in mine)
        print(f"| {name} | {len(mine)} | " + " | ".join(str(count[w]) for w in (*WORDS, "갈림")) + " |")


def main() -> None:
    command, *rest = sys.argv[1:]
    if command == "boards":
        boards(rest[0], Path(rest[1]))
    elif command == "show":
        show(Path(rest[0]), rest[1], int(rest[2]))
    elif command == "ask":
        ask(Path(rest[0]), Path(rest[1]), *rest[2:3])
    elif command == "report":
        report(Path(rest[0]))
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main()
