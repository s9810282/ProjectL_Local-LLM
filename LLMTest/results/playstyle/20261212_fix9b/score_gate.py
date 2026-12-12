"""A: 명령을 하나씩 따로 물어 점수 받기 — 설계 docs/2026-12-12-commander-separate-scoring.md.

판마다 쓸 수 있는 명령(돌입, 집결 N, 후퇴 N, 유인, 본진 지키기. N = min(3, 행동할 수 있는 유닛 수))을 하나씩 따로 묻는다.
화면에 명령 목록이 없으니 목록 순서의 끌림이 없다. 답은 0~9의 한 자리 점수이고, 그 자리의 확률(ollama logprobs)로 기대 점수를 낸다.
새 판은 두지 않는다. 판 하나를 다 물을 때마다 출력에 한 줄씩 덧붙인다.

  ask <boards> <출력> <ollama 모델> <지시문 파일> [--threads N] [--limit K]
  report <정의 정순 출력> <정의 역순 출력>

사용(LLMTest에서): python results/playstyle/20261212_fix9b/score_gate.py …
"""
from collections import Counter, defaultdict
import hashlib
import json
import math
from pathlib import Path
import statistics
import sys
import time
import urllib.request

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_cmd import PROMPTS  # noqa: E402
from sim.tac_order import WORDS, word  # noqa: E402

URL = "http://localhost:11434/api/chat"
DIGITS = [str(d) for d in range(10)]
KO = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}
SCHEMA = {"type": "object",
          "properties": {"score": {"type": "string", "enum": DIGITS}, "why": {"type": "string", "maxLength": 160}},
          "required": ["score", "why"]}
MARGIN = 1.0


def jsonl(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def pct(part: int, whole: int) -> str:
    return f"{part}/{whole} = {part / whole:.1%}" if whole else "0/0"


def candidates(formation: dict) -> list[str]:
    units = formation["unitsThatCanAct"]
    found = ["assault"]
    if units >= 2:
        n = min(3, units)
        found += [f"regroup {n}", f"withdraw {n}", "lure"]
    if formation["playersThatCanReachHeadquarters"] is not None:
        found.append("guard")
    return found


def screen(row: dict, order: str) -> str:
    return json.dumps({"situation": row["situation"], "formation": row["formation"], "candidate": order},
                      ensure_ascii=False, separators=(",", ":"))


def expected(logprobs: list[dict]) -> tuple[float | None, dict]:
    """점수 숫자 자리의 확률로 기대 점수. 숫자 자리 = "score" 뒤 처음 나오는 한 자리 숫자 토큰."""
    seen_key = False
    for entry in logprobs or []:
        token = entry.get("token", "")
        if "score" in token:
            seen_key = True
            continue
        if seen_key and token.strip('" ') in DIGITS:
            probs = defaultdict(float)
            for alt in entry.get("top_logprobs", []):
                t = alt.get("token", "").strip('" ')
                if t in DIGITS:
                    probs[t] += math.exp(alt["logprob"])
            mass = sum(probs.values())
            if not mass:
                return None, {}
            dist = {d: p / mass for d, p in probs.items()}
            return sum(int(d) * p for d, p in dist.items()), {"mass": round(mass, 4), **{d: round(p, 4) for d, p in sorted(dist.items())}}
    return None, {}


def ask_one(model: str, system: str, text: str, threads: int | None) -> dict:
    options = {"temperature": 0, "seed": 42, "num_predict": 80, "num_ctx": 8192}
    if threads:
        options["num_thread"] = threads
    body = {"model": model, "stream": False, "think": False, "format": SCHEMA, "keep_alive": "30m", "options": options,
            "logprobs": True, "top_logprobs": 10,
            "messages": [{"role": "system", "content": system}, {"role": "user", "content": text}]}
    started = time.time()
    request = urllib.request.Request(URL, data=json.dumps(body).encode("utf-8"), headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=900) as response:
            data = json.loads(response.read().decode("utf-8"))
    except Exception as error:  # noqa: BLE001 — 어떤 실패든 이 요청 하나의 오류로 남긴다
        return {"ok": False, "error": repr(error), "wallMs": round((time.time() - started) * 1000)}
    return {"ok": True, "content": data.get("message", {}).get("content", ""), "logprobs": data.get("logprobs"),
            "wallMs": round((time.time() - started) * 1000)}


def ask(path: Path, out: Path, model: str, prompt_file: str, threads: int | None, limit: int | None) -> None:
    if out.exists():
        raise SystemExit(f"이미 있습니다(덮어쓰지 않는다): {out}")
    raw = (PROMPTS / prompt_file).read_bytes()
    system, sha = raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
    rows = jsonl(path)[:limit] if limit else jsonl(path)
    total, done, started = sum(len(candidates(r["formation"])) for r in rows), 0, time.time()
    with out.open("ab") as sink:
        for row in rows:
            scored = []
            for order in candidates(row["formation"]):
                reply = ask_one(model, system, screen(row, order), threads)
                item = {"order": order, "ms": reply.get("wallMs"), "error": "", "score": None, "expected": None, "dist": {}, "why": ""}
                if not reply["ok"]:
                    item.update(error="request", detail=reply.get("error"))
                else:
                    try:
                        data = json.loads(reply["content"])
                        item.update(score=int(data["score"]), why=data.get("why", ""))
                    except (json.JSONDecodeError, KeyError, TypeError, ValueError):
                        item.update(error="parse", content=reply["content"])
                    value, dist = expected(reply.get("logprobs"))
                    item.update(expected=None if value is None else round(value, 4), dist=dist)
                    if value is None and not item["error"]:
                        item["error"] = "logprobs"
                scored.append(item)
                done += 1
            line = {**row, "runner": "ollama", "model": model, "threads": threads, "prompt": prompt_file, "promptSha256": sha,
                    "scored": scored}
            sink.write((json.dumps(line, ensure_ascii=False) + "\n").encode("utf-8"))
            sink.flush()
            print(f"{done}/{total}, {time.time() - started:.0f}초", flush=True)
    print(f"모델 {model} · 지시문 {prompt_file} SHA256 {sha[:12]} · {time.time() - started:.0f}초")


def key(r: dict) -> tuple:
    return (r["stage"], r["player"], r["seed"], r["round"])


def ranking(scored: list[dict]) -> list[tuple[float, str]]:
    return sorted(((s["expected"], word(s["order"])) for s in scored if s["expected"] is not None), reverse=True)


def report(fwd_path: Path, rev_path: Path) -> None:
    fwd = {key(r): r for r in jsonl(fwd_path)}
    rev = {key(r): r for r in jsonl(rev_path)}
    keys = [k for k in fwd if k in rev]
    items = [s for k in keys for s in fwd[k]["scored"] + rev[k]["scored"]]
    bad = sum(bool(s["error"]) for s in items)
    sent = [s["ms"] for s in items if s["ms"] is not None]
    print(f"# A: 명령을 하나씩 따로 물어 점수 받기 — {fwd_path.name} · {rev_path.name}\n")
    print(f"상황판 {len(keys)}개, 요청 {len(items)}개, 지연 가운데값 {statistics.median(sent) if sent else 0:.0f}ms\n")
    print("| # | 값 | 선 | |\n|---|---|---|---|")
    a0 = bad <= 0.01 * len(items)
    print(f"| A0 못 읽은 답(점수 · 확률) | {pct(bad, len(items))} | 1% 이하 | {'넘음' if a0 else '**못 넘음**'} |")
    win_f = {k: ranking(fwd[k]["scored"])[0][1] for k in keys}
    win_r = {k: ranking(rev[k]["scored"])[0][1] for k in keys}
    same = sum(win_f[k] == win_r[k] for k in keys)
    a1 = same >= 0.7 * len(keys)
    print(f"| A1 1위 명령이 정의 순서(정순 · 역순)에서 같음 | {pct(same, len(keys))} | 70% 이상 | {'넘음' if a1 else '**못 넘음**'} |")
    avg = {}
    for k in keys:
        f = {s["order"]: s["expected"] for s in fwd[k]["scored"] if s["expected"] is not None}
        r = {s["order"]: s["expected"] for s in rev[k]["scored"] if s["expected"] is not None}
        avg[k] = sorted(((statistics.mean([f[o], r[o]]), word(o)) for o in f if o in r), reverse=True)
    winners = Counter(avg[k][0][1] for k in keys)
    top = max(winners.values())
    a2 = top <= 0.9 * len(keys)
    print(f"| A2 가장 많은 1위 명령의 몫(두 판 평균 점수로) | {pct(top, len(keys))} | 90% 이하 | {'넘음' if a2 else '**못 넘음**'} |")
    clear = sum(len(avg[k]) >= 2 and avg[k][0][0] - avg[k][1][0] >= MARGIN for k in keys)
    a3 = clear >= 0.5 * len(keys)
    print(f"| A3 1 · 2위 차가 {MARGIN} 이상인 판 | {pct(clear, len(keys))} | 50% 이상 | {'넘음' if a3 else '**못 넘음**'} |")
    print(f"\n**{'모두 넘음' if all((a0, a1, a2, a3)) else '못 넘음'}**\n")

    print("## 곁 값 (판정 아님)\n")
    print("- 1위 명령(두 판 평균): " + ", ".join(f"{KO[w]} {winners[w]}" for w in WORDS))
    margins = [avg[k][0][0] - avg[k][1][0] for k in keys if len(avg[k]) >= 2]
    print(f"- 1 · 2위 차: 가운데값 {statistics.median(margins):.2f}, 평균 {statistics.mean(margins):.2f}")
    means = defaultdict(list)
    for k in keys:
        for value, w in avg[k]:
            means[w].append(value)
    print("- 명령별 평균 기대 점수: " + ", ".join(f"{KO[w]} {statistics.mean(means[w]):.2f}" for w in WORDS if means[w]))
    flat = Counter(s["score"] for s in items if s["score"] is not None)
    print("- 뽑힌 점수(한 자리)의 나눔: " + ", ".join(f"{d} {flat[d]}" for d in range(10) if flat[d]))
    print("\n| 판의 사정 | 판 | " + " | ".join(KO[w] for w in WORDS) + " | 1 · 2위 차 평균 |\n|---|---|" + "---|" * (len(WORDS) + 1))
    cond = defaultdict(list)
    for k in keys:
        r = fwd[k]
        cond["본진에 닿는 상대: 있음" if r["formation"]["playersThatCanReachHeadquarters"] else "본진에 닿는 상대: 없음"].append(k)
        cond["메인을 칠 수 있다" if r["situation"]["thisTurn"]["canAttackMain"] else "메인을 칠 수 없다"].append(k)
    for name in sorted(cond):
        mine = cond[name]
        tops = Counter(avg[k][0][1] for k in mine)
        gaps = [avg[k][0][0] - avg[k][1][0] for k in mine if len(avg[k]) >= 2]
        print(f"| {name} | {len(mine)} | " + " | ".join(str(tops[w]) for w in WORDS) + f" | {statistics.mean(gaps):.2f} |")
    shuffle_path = Path("results/playstyle/20261212_shuffle/answers_s9b.jsonl")
    if shuffle_path.exists():
        shuffle = {key(r): r for r in jsonl(shuffle_path)}
        agree, pairs = 0, []
        for k in keys:
            if k not in shuffle:
                continue
            firsts = Counter(word(a["plan"][0]) for a in shuffle[k]["answers"] if a["plan"])
            major, count = firsts.most_common(1)[0]
            agree += major == avg[k][0][1]
            if len(avg[k]) >= 2:
                pairs.append((count / sum(firsts.values()), avg[k][0][0] - avg[k][1][0]))
        print(f"\n- 순서 섞기(9B)의 다수결 명령과 같은 판: {pct(agree, len(keys))}")
        if len(pairs) > 2:
            xs, ys = zip(*pairs)
            print(f"- 순서 섞기 쏠림 s와 1 · 2위 차의 상관(피어슨): {statistics.correlation(xs, ys):.2f}")
    hq = lambda k: bool(fwd[k]["formation"]["playersThatCanReachHeadquarters"])  # noqa: E731
    r2 = sum(avg[k][0][1] == ("guard" if hq(k) else "assault") for k in keys)
    print(f"- R2(본진 위협이면 본진 지키기, 아니면 돌입)와 같은 판: {pct(r2, len(keys))}")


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
