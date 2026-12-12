"""지휘관에게 주는 문장 연구 — 설계 docs/2026-12-12-commander-prompt-phrasing-design.md.

두 순서(정해진 · 뒤집은 목록)로 묻는다. 출력은 order_gate.py ask와 같은 꼴이다(줄마다 answers 둘, plan, how).
모델은 ollama로 부른다(results/playstyle/20261212_sizecheck/size_gate.py의 ask_one). 새 판은 두지 않는다.

  ask <boards> <출력> <ollama 모델> <지시문 파일> [--single-n] [--fields danger,opening] [--aim-key outline] [--limit K]
  report <기준선 출력> <이름=출력> …     M1 ~ M4(설계 §3 · §4)

  --single-n  집결 · 후퇴의 N을 판마다 하나(min(3, 행동할 수 있는 유닛 수))로 정해 목록을 줄인다(S3)
  --fields    답의 맨 앞에 더할 글 칸(160자까지, S4)
  --aim-key   aim 칸의 이름을 바꾼다(S4). ollama는 JSON 칸을 알파벳 순서로 쓰게 하므로(12-12 확인), 칸 이름의 알파벳 순서가 쓰게 할 순서와 같아야 한다

사용(LLMTest에서): python results/playstyle/20261212_phrase/phrase_gate.py …
"""
from collections import Counter
import hashlib
import json
from pathlib import Path
import sys
import time

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path.cwd() / "results/playstyle/20261212_sizecheck"))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_cmd import ORDERS, PROMPTS  # noqa: E402
from sim.tac_order import ASSAULT, GUARD, LURE, WORDS, agreed, orders_for, plan_schema, read_plan, word  # noqa: E402
from size_gate import ask_one  # noqa: E402

KO = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}
CONDITIONS = {
    "본진에 닿는 상대가 있다": lambda r: bool(r["formation"]["playersThatCanReachHeadquarters"]),
    "메인을 칠 수 있다": lambda r: r["situation"]["thisTurn"]["canAttackMain"] > 0,
    "아무도 칠 수 없다": lambda r: r["situation"]["thisTurn"]["canAttack"] == 0,
    "모두 칠 수 있다": lambda r: r["situation"]["thisTurn"]["canAttack"] >= r["formation"]["unitsThatCanAct"],
    "앞뒤로 네 걸음 넘게 벌어졌다": lambda r: r["formation"]["frontToRear"] >= 4,
    "다음 턴에 잡힐 수 있는 유닛이 있다": lambda r: r["situation"]["nextPlayerTurn"]["canDie"] > 0,
}


def jsonl(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def pct(part: int, whole: int) -> str:
    return f"{part}/{whole} = {part / whole:.1%}" if whole else "0/0"


def single_n(formation: dict) -> list[str]:
    units = formation["unitsThatCanAct"]
    found = [ASSAULT]
    if units >= 2:
        n = min(3, units)
        found += [f"regroup {n}", f"withdraw {n}", LURE]
    if formation["playersThatCanReachHeadquarters"] is not None:
        found.append(GUARD)
    return found


def screen(row: dict, orders: list[str]) -> str:
    """sim.tac_order.render와 같은 글자(기억 없음). 목록만 바꾼다."""
    return json.dumps({"situation": row["situation"], "formation": row["formation"], "memory": None, "orders": orders},
                      ensure_ascii=False, separators=(",", ":"))


def schema(orders: list[str], fields: list[str], aim_key: str = "aim") -> dict:
    base = plan_schema(orders)
    if not fields and aim_key == "aim":
        return base
    props = {**{f: {"type": "string", "maxLength": 160} for f in fields}, aim_key: base["properties"]["aim"], "plan": base["properties"]["plan"]}
    keys = list(props)
    if keys != sorted(keys):
        raise SystemExit(f"칸 이름의 알파벳 순서가 쓰게 할 순서와 다르다(ollama는 알파벳 순서로 쓴다): {keys}")
    return {"type": "object", "properties": props, "required": keys}


def ask(path: Path, out: Path, model: str, prompt_file: str, short: bool, fields: list[str], limit: int | None, aim_key: str = "aim") -> None:
    if out.exists():
        raise SystemExit(f"이미 있습니다(덮어쓰지 않는다): {out}")
    raw = (PROMPTS / prompt_file).read_bytes()
    system, sha = raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
    rows = jsonl(path)[:limit] if limit else jsonl(path)
    predict = 200 + 100 * len(fields)
    lines, started = [], time.time()
    for index, row in enumerate(rows, 1):
        answers = []
        for order in ORDERS:
            listed = single_n(row["formation"]) if short else orders_for(row["formation"])
            orders = listed[::-1] if order == "rev" else listed
            reply = ask_one(model, system, screen(row, orders), schema(orders, fields, aim_key), predict, None)
            plan, aim, kind = None, "", "" if reply["ok"] else reply.get("kind", "request")
            if not kind:
                plan, aim, kind = read_plan(reply["content"], orders)
                if not kind and aim_key != "aim":
                    aim = json.loads(reply["content"]).get(aim_key, "")
            answer = {"order": order, "orders": orders, "plan": plan, "aim": aim, "error": kind, "ms": reply.get("wallMs"),
                      "content": reply.get("content"), "tokensPredicted": reply.get("tokensPredicted")}
            if not reply["ok"]:
                answer["detail"] = reply.get("error")
            answers.append(answer)
        plans = [a["plan"] for a in answers]
        both = agreed(*plans) if None not in plans else []
        lines.append({**row, "runner": "ollama", "model": model, "prompt": prompt_file, "promptSha256": sha, "singleN": short,
                      "fields": fields, "aimKey": aim_key, "answers": answers, "plan": both,
                      "how": "error" if None in plans else "adopted" if both else "disagree"})
        if index % 10 == 0 or index == len(rows):
            print(f"{index}/{len(rows)}, {time.time() - started:.0f}초", flush=True)
    out.write_bytes("".join(json.dumps(line, ensure_ascii=False) + "\n" for line in lines).encode("utf-8"))
    print(f"모델 {model} · 지시문 {prompt_file} SHA256 {sha[:12]} · N 하나 {short} · 칸 {fields} · {time.time() - started:.0f}초")


def best_line(rows: list[dict]) -> tuple[int, str]:
    best = (0, "")
    for name, cond in CONDITIONS.items():
        for yes in WORDS:
            for no in WORDS:
                hit = sum(word(r["plan"][0]) == (yes if cond(r) else no) for r in rows)
                if hit > best[0]:
                    best = (hit, f"{name}이면 {KO[yes]}, 아니면 {KO[no]}")
    return best


def assault_share(rows: list[dict]) -> tuple[int, int]:
    firsts = [word(a["plan"][0]) for r in rows for a in r["answers"] if a["plan"]]
    return sum(f == "assault" for f in firsts), len(firsts)


def report(base_path: Path, named: list[tuple[str, Path]]) -> None:
    print("# 문장 연구 — 두 순서 관문\n")
    print("상황판 조정용 76개, 9B, ollama. 선(설계 §4): 해결 = M1 ≥ 70% · M2 ≤ 90% · M3 ≤ 80%, 나아짐 = M1 ≥ 기준선 + 15%p\n")
    print("| 판 | 못 읽은 답 | M1 두 순서 일치 | M2 가장 많은 명령 | M3 한 줄 룰이 맞히는 몫 | 가장 잘 맞는 한 줄 | 판정 |\n|---|---|---|---|---|---|---|")
    base_m1 = None
    shares = {}
    for name, path in [("기준선 K0(v2)", base_path), *named]:
        rows = jsonl(path)
        asks = [a for r in rows for a in r["answers"]]
        bad = sum(bool(a["error"]) for a in asks)
        adopted = [r for r in rows if r["how"] == "adopted"]
        m1 = len(adopted) / len(rows)
        counts = Counter(word(r["plan"][0]) for r in adopted)
        top = max(counts.values(), default=0)
        m2 = top / len(adopted) if adopted else 0.0
        hit, line = best_line(adopted)
        m3 = hit / len(adopted) if adopted else 0.0
        if base_m1 is None:
            base_m1, verdict = m1, "(기준선)"
        elif m1 >= 0.7 and m2 <= 0.9 and m3 <= 0.8:
            verdict = "**해결**"
        elif m1 >= 0.7:
            verdict = "룰이 됨"
        elif m1 >= base_m1 + 0.15:
            verdict = "나아짐"
        else:
            verdict = "변화 없음"
        shares[name] = assault_share(rows)
        print(f"| {name} | {pct(bad, len(asks))} | {pct(len(adopted), len(rows))} | {pct(top, len(adopted))} | {pct(hit, len(adopted))} | {line} | {verdict} |")
    print("\n## M4 말로 준 가치가 행동을 바꾸는가(두 순서의 답에서 돌입이 첫 명령인 몫)\n")
    for name, (a, n) in shares.items():
        print(f"- {name}: {pct(a, n)}")
    s1 = next((v for k, v in shares.items() if k.startswith("S1")), None)
    s2 = next((v for k, v in shares.items() if k.startswith("S2")), None)
    if s1 and s2:
        gap = s2[0] / s2[1] - s1[0] / s1[1]
        print(f"\n- 과감(S2) − 신중(S1) = {gap:+.1%}p. 선 20%p 이상: **{'넘음 — 말로 준 가치가 행동을 바꾼다' if gap >= 0.2 else '못 넘음'}**")
    print("\n## 곁 값 — 순서마다 첫 명령\n")
    for name, path in [("기준선 K0(v2)", base_path), *named]:
        rows = jsonl(path)
        parts = []
        for place, order in enumerate(ORDERS):
            c = Counter(word(r["answers"][place]["plan"][0]) for r in rows if r["answers"][place]["plan"])
            parts.append(f"{'정해진' if order == 'fwd' else '뒤집은'}: " + ", ".join(f"{KO[w]} {c[w]}" for w in WORDS if c[w]))
        print(f"- {name} — " + " / ".join(parts))


def main() -> None:
    args = sys.argv[1:]
    if len(args) >= 5 and args[0] == "ask":
        flags = args[5:]
        fields = flags[flags.index("--fields") + 1].split(",") if "--fields" in flags else []
        limit = int(flags[flags.index("--limit") + 1]) if "--limit" in flags else None
        aim_key = flags[flags.index("--aim-key") + 1] if "--aim-key" in flags else "aim"
        ask(Path(args[1]), Path(args[2]), args[3], args[4], "--single-n" in flags, fields, limit, aim_key)
    elif len(args) >= 2 and args[0] == "report":
        named = [(item.split("=", 1)[0], Path(item.split("=", 1)[1])) for item in args[2:]]
        report(Path(args[1]), named)
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main()
