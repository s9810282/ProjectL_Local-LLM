"""보기 순서를 섞어 다시 묻기 — 설계 docs/2026-12-12-commander-order-shuffle.md.

판마다 정해진 순서 목록을 한 칸씩 돌린 회전 n가지로 묻는다(명령 하나하나가 모든 자리에 한 번씩 놓인다). 새 판은 두지 않는다.
모델은 ollama로 부른다(results/playstyle/20261212_sizecheck/size_gate.py의 ask_one). 판 하나를 다 물을 때마다 출력에 한 줄씩 덧붙인다.

  ask <boards> <출력> <ollama 모델> <지시문 파일> [--threads N] [--limit K]
  report <출력> <K0 · K3처럼 두 순서로 물은 답(size_gate.py 출력)>

사용(LLMTest에서): python results/playstyle/20261212_shuffle/shuffle_gate.py …
"""
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path
import statistics
import sys
import time

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path.cwd() / "results/playstyle/20261212_sizecheck"))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_cmd import PROMPTS  # noqa: E402
from sim.tac_order import WORDS, orders_for, plan_schema, read_plan, word  # noqa: E402
from size_gate import ask_one  # noqa: E402

KO = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}


def jsonl(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def pct(part: int, whole: int) -> str:
    return f"{part}/{whole} = {part / whole:.1%}" if whole else "0/0"


def rotations(listed: list[str]) -> list[list[str]]:
    return [listed[r:] + listed[:r] for r in range(len(listed))]


def screen(row: dict, orders: list[str]) -> str:
    """sim.tac_order.render와 같은 글자(기억 없음). 회전 0은 render(…, "fwd")와 글자까지 같다."""
    return json.dumps({"situation": row["situation"], "formation": row["formation"], "memory": None, "orders": orders},
                      ensure_ascii=False, separators=(",", ":"))


def ask(path: Path, out: Path, model: str, prompt_file: str, threads: int | None, limit: int | None) -> None:
    if out.exists():
        raise SystemExit(f"이미 있습니다(덮어쓰지 않는다): {out}")
    raw = (PROMPTS / prompt_file).read_bytes()
    system, sha = raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
    rows = jsonl(path)[:limit] if limit else jsonl(path)
    total, done, started = sum(len(orders_for(r["formation"])) for r in rows), 0, time.time()
    with out.open("ab") as sink:
        for row in rows:
            answers = []
            for turn, orders in enumerate(rotations(orders_for(row["formation"]))):
                reply = ask_one(model, system, screen(row, orders), plan_schema(orders), 200, threads)
                plan, aim, kind = None, "", "" if reply["ok"] else reply.get("kind", "request")
                if not kind:
                    plan, aim, kind = read_plan(reply["content"], orders)
                answer = {"rotation": turn, "orders": orders, "plan": plan, "aim": aim, "error": kind, "ms": reply.get("wallMs"),
                          "content": reply.get("content"), "tokensEvaluated": reply.get("tokensEvaluated"),
                          "tokensPredicted": reply.get("tokensPredicted")}
                if not reply["ok"]:
                    answer["detail"] = reply.get("error")
                answers.append(answer)
                done += 1
            line = {**row, "runner": "ollama", "model": model, "threads": threads, "prompt": prompt_file, "promptSha256": sha,
                    "answers": answers}
            sink.write((json.dumps(line, ensure_ascii=False) + "\n").encode("utf-8"))
            sink.flush()
            print(f"{done}/{total}, {time.time() - started:.0f}초", flush=True)
    print(f"모델 {model} · 지시문 {prompt_file} SHA256 {sha[:12]} · {time.time() - started:.0f}초")


def share(row: dict) -> tuple[float, str, int]:
    """(쏠림 s, 가장 많은 낱말, 읽은 답 수)."""
    firsts = Counter(word(a["plan"][0]) for a in row["answers"] if a["plan"])
    n = sum(firsts.values())
    top, count = firsts.most_common(1)[0] if firsts else ("", 0)
    return (count / n if n else 0.0), top, n


def position_only(row: dict) -> float:
    """늘 첫 자리만 고른다면 나올 쏠림(기준선)."""
    listed = orders_for(row["formation"])
    firsts = Counter(word(o) for o in listed)
    return firsts.most_common(1)[0][1] / len(listed)


def report(path: Path, pair_path: Path) -> None:
    rows = jsonl(path)
    pair = {(r["stage"], r["player"], r["seed"], r["round"]): r for r in jsonl(pair_path)}
    asks = [a for r in rows for a in r["answers"]]
    bad = sum(bool(a["error"]) for a in asks)
    sent = [a["ms"] for a in asks if a["ms"] is not None]
    print(f"# 보기 순서를 섞어 다시 묻기 — {path.name}\n")
    print(f"상황판 {len(rows)}개, 요청 {len(asks)}개, 못 읽은 답 {pct(bad, len(asks))}, 지연 가운데값 {statistics.median(sent) if sent else 0:.0f}ms. "
          f"두 순서 답: {pair_path.name}\n")

    same_first = same_plan = 0
    for r in rows:
        key = (r["stage"], r["player"], r["seed"], r["round"])
        zero, fwd = r["answers"][0]["plan"], pair[key]["answers"][0]["plan"]
        same_first += bool(zero and fwd and word(zero[0]) == word(fwd[0]))
        same_plan += zero == fwd
    p0 = same_first >= len(rows) - 1
    print("## P0 결정성 — 회전 0과 두 순서 물음의 정해진 순서\n")
    print(f"- 첫 명령이 같은 판 {pct(same_first, len(rows))}, 계획 전체가 같은 판 {pct(same_plan, len(rows))}. 선 {len(rows) - 1}/{len(rows)} 이상: **{'넘음' if p0 else '못 넘음'}**\n")

    groups = defaultdict(list)
    for r in rows:
        key = (r["stage"], r["player"], r["seed"], r["round"])
        groups[pair[key]["how"]].append(share(r)[0])
    agreed, split = groups["adopted"], groups["disagree"]
    gap = (statistics.mean(agreed) - statistics.mean(split)) if agreed and split else 0.0
    verdict = "넘음 — 갈린 판은 선호가 약한 판이다" if gap >= 0.15 else "못 넘음 — 이 주장으로 설명되지 않는다" if gap < 0.05 else "가를 수 없음"
    print("## P1 두 순서에서 갈린 판은 선호가 약한가\n")
    print("| 두 순서 물음에서 | 판 | 쏠림 s 평균 | 가운데값 |\n|---|---|---|---|")
    for name, values in (("같았던 판", agreed), ("갈린 판", split)):
        if values:
            print(f"| {name} | {len(values)} | {statistics.mean(values):.3f} | {statistics.median(values):.3f} |")
    print(f"\n- 차이 {gap:.3f}(선 0.15 이상): **{verdict}**\n")

    shares = [share(r)[0] for r in rows]
    weak = sum(s <= 0.5 for s in shares)
    print("## P2 굳은 선호가 없는 판(s ≤ 0.5)의 몫\n")
    print(f"- {pct(weak, len(rows))}. 선 {len(rows) // 2}개 이상: **{'넘음 — 판 대부분에서 굳은 선호가 없다' if weak >= len(rows) // 2 else '못 넘음 — 대부분의 판에 선호가 있다'}**")
    bins = Counter(min(int(s * 10), 9) for s in shares)
    print("- 쏠림 s의 나눔: " + ", ".join(f"{b / 10:.1f}~{(b + 1) / 10:.1f} {bins[b]}" for b in range(10) if bins[b]))
    print(f"- 늘 첫 자리만 고른다면 나올 쏠림의 평균(기준선) {statistics.mean(position_only(r) for r in rows):.3f}, 실제 평균 {statistics.mean(shares):.3f}\n")

    print("## 곁 값 — 자리 곡선(고른 첫 명령이 목록의 몇 번째였나, 목록 길이별)\n")
    by_len = defaultdict(Counter)
    for r in rows:
        for a in r["answers"]:
            if a["plan"]:
                by_len[len(a["orders"])][a["orders"].index(a["plan"][0]) + 1] += 1
    for n in sorted(by_len, reverse=True):
        total = sum(by_len[n].values())
        print(f"- 목록 {n}개(기대 {1 / n:.1%}씩): " + ", ".join(f"{p}번째 {by_len[n][p] / total:.1%}" for p in range(1, n + 1)) + f" (답 {total})")
    print()

    print("## 곁 값 — 다수결 명령이 판의 사정에 따라 갈리는가\n")
    print("| 판의 사정 | 판 | " + " | ".join(KO[w] for w in WORDS) + " | s 평균 |\n|---|---|" + "---|" * (len(WORDS) + 1))
    cond = defaultdict(list)
    for r in rows:
        hq = r["formation"]["playersThatCanReachHeadquarters"]
        cond["본진에 닿는 상대: 있음" if hq else "본진에 닿는 상대: 없음"].append(r)
        cond["메인을 칠 수 있다" if r["situation"]["thisTurn"]["canAttackMain"] else "메인을 칠 수 없다"].append(r)
    for name in sorted(cond):
        mine = cond[name]
        tops = Counter(share(r)[1] for r in mine)
        print(f"| {name} | {len(mine)} | " + " | ".join(str(tops[w]) for w in WORDS) + f" | {statistics.mean(share(r)[0] for r in mine):.3f} |")
    print()
    print("## 곁 값 — 모든 회전의 첫 명령\n")
    allfirst = Counter(word(a["plan"][0]) for a in asks if a["plan"])
    print("- " + ", ".join(f"{KO[w]} {allfirst[w]}" for w in WORDS))


def main() -> None:
    args = sys.argv[1:]
    if len(args) >= 5 and args[0] == "ask":
        flags = args[5:]
        threads = int(flags[flags.index("--threads") + 1]) if "--threads" in flags else None
        limit = int(flags[flags.index("--limit") + 1]) if "--limit" in flags else None
        ask(Path(args[1]), Path(args[2]), args[3], args[4], threads, limit)
    elif len(args) == 3 and args[0] == "report":
        report(Path(args[1]), Path(args[2]))
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main()
