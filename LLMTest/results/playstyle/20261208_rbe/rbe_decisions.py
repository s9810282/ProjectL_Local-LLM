"""RB-e의 성격 지표 도구(설계 docs/2026-12-08-tac-llm-layer-design.md §5.5의 C1~C5). 고르는 층의 결정 기록(tac_pick.jsonl)만 읽는다.

**본 측정(검증용 씨앗 24 · 25)의 기록에는 사용자의 눈 점검을 받은 뒤에만 돌린다.**
읽는 법은 설계 §5.5에 재기 전에 적은 것 그대로다:
  C1  위험이 갈리는 결정(범위 안 묶음의 canDie · 어림 손실이 둘 이상의 값)에서 위험이 가장 낮은 묶음을 고른 비율. 신중 − 무모.
  C2  앞섬이 갈리는 결정(지금 치는지, 다음으로 공격 칸까지의 걸음)에서 가장 앞서는 묶음을 고른 비율. 무모 − 신중.
      넘음 = 판 · 상대 묶음째로 기대한 쪽이 더 많고 부호 검정 p < 0.05이며, 모은 값의 차이가 지표 점검 ②의 흔들림의 세 배 이상.
  C3  같은 값을 룰 성격(계수로 준 성격)에. C4 채택률. C5 룰과 다른 수를 둔 결정(전체 · 판당 · 병종별).
  지표 점검  ① 룰 무모와 룰 신중이 C1 · C2에서 벌어지는가. ② 범위 안 무작위를 씨앗 둘로 나눈 차이(흔들림).

사용(LLMTest에서):
  python results/playstyle/20261208_rbe/rbe_decisions.py rand=<접두> rreck=<접두> rcaut=<접두> lreck=<접두> lcaut=<접두>
    rand = 범위 안 무작위, rreck · rcaut = 룰 무모 · 룰 신중, lreck · lcaut = LLM 무모 · LLM 신중. 접두_g* 폴더를 모두 읽는다.
"""
from collections import Counter, defaultdict
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.outcome_compare import sign_p  # noqa: E402

SIM = Path("results/sim")
ALPHA, WOBBLE_TIMES = 0.05, 3
LABEL = {"rand": "범위 안 무작위", "rreck": "룰 무모", "rcaut": "룰 신중", "lreck": "LLM 무모", "lcaut": "LLM 신중"}
KINDS = (("cannon", "포병"), ("heavy", "중장"), ("rider", "기병"), ("main", "메인 직군"))


def danger(group: dict) -> tuple:
    return (group["canDie"], group["lost"])


def forward(group: dict) -> tuple:
    return (group["hits"] == 0, group["steps"] is None, group["steps"] or 0)


METRICS = {"C1": danger, "C2": forward}


def load(prefix: str) -> list[dict]:
    folders = sorted(p for p in SIM.glob(prefix + "_g*") if p.is_dir())
    if not folders:
        raise SystemExit(f"결과 폴더가 없습니다: results/sim/{prefix}_g*")
    rows = []
    for folder in folders:
        path = folder / "tac_pick.jsonl"
        if not path.exists():
            raise SystemExit(f"기록이 없습니다: {path}")
        rows.extend(json.loads(line) for line in path.read_text(encoding="utf-8").splitlines())
    return rows


def split(rows: list[dict], value) -> list[tuple[dict, bool]]:
    """그 사실이 갈리는 결정과, 가장 낮은(= 가장 덜 위험한 / 가장 앞서는) 묶음을 골랐는지."""
    found = []
    for row in rows:
        values = [value(g) for g in row["groups"]]
        if len(set(values)) >= 2:
            found.append((row, values[row["picked"]] == min(values)))
    return found


def rate(found: list) -> float | None:
    return sum(hit for _, hit in found) / len(found) if found else None


def fmt(value, digits=3) -> str:
    return "—" if value is None else f"{value:.{digits}f}"


def by_bundle(found: list, key=lambda row: (row["stage"], row["player"])) -> dict:
    groups = defaultdict(list)
    for row, hit in found:
        groups[key(row)].append((row, hit))
    return {k: rate(v) for k, v in groups.items()}


def compare(high: list, low: list, value, key=lambda row: (row["stage"], row["player"])) -> tuple:
    """(high의 모은 값, low의 모은 값, high가 더 높은 묶음, 더 낮은 묶음, 같은 묶음, 부호 검정 p)."""
    a, b = split(high, value), split(low, value)
    ra, rb = by_bundle(a, key), by_bundle(b, key)
    up = down = same = 0
    for bundle in set(ra) & set(rb):
        up += ra[bundle] > rb[bundle] + 1e-12
        down += ra[bundle] < rb[bundle] - 1e-12
        same += abs(ra[bundle] - rb[bundle]) <= 1e-12
    return rate(a), rate(b), up, down, same, sign_p(up, down)


def main() -> None:
    runs = {}
    for item in sys.argv[1:]:
        name, prefix = item.split("=", 1)
        runs[name] = load(prefix)
    missing = [name for name in LABEL if name not in runs]
    if missing:
        raise SystemExit(f"이름이 모자랍니다: {missing}")
    seeds = sorted({row["seed"] for row in runs["rand"]})
    print(f"# RB-e 성격 지표 — 씨앗 {seeds}")
    print("\n| 설정 | 고르는 자리의 결정 | 묶음이 둘 이상 | 위험이 갈리는 결정 | 앞섬이 갈리는 결정 |\n|---|---|---|---|---|")
    for name, rows in runs.items():
        multi = sum(len(r["groups"]) >= 2 for r in rows)
        print(f"| {LABEL[name]} | {len(rows)} | {multi} ({multi / len(rows):.3f}) | {len(split(rows, danger))} | {len(split(rows, forward))} |")

    print("\n## 지표 점검\n")
    wobble = {}
    for metric, value in METRICS.items():
        first = split([r for r in runs["rand"] if r["seed"] == seeds[0]], value)
        second = split([r for r in runs["rand"] if r["seed"] == seeds[-1]], value)
        wobble[metric] = abs(rate(first) - rate(second))
        a, b, up, down, same, p = compare([r for r in runs["rand"] if r["seed"] == seeds[0]],
                                          [r for r in runs["rand"] if r["seed"] == seeds[-1]], value)
        print(f"- ② {metric} 범위 안 무작위의 씨앗 {seeds[0]} 대 {seeds[-1]}: {fmt(a)} 대 {fmt(b)} → 흔들림 {wobble[metric]:.3f} "
              f"(묶음 {up} 대 {down}, 같음 {same}, p {p:.3f}). 선에 쓰는 값은 그 세 배 {WOBBLE_TIMES * wobble[metric]:.3f}")
    print(f"- 범위 안 무작위의 모은 값: C1 {fmt(rate(split(runs['rand'], danger)))} · C2 {fmt(rate(split(runs['rand'], forward)))}")

    verdict = {}
    print("\n## C1 · C2 (말로 준 성격)과 C3 (계수로 준 성격)\n")
    print("| 지표 | 짝 | 높아야 하는 쪽 | 낮아야 하는 쪽 | 차이 | 묶음(높음 대 낮음, 같음) | p | 판 단위(높음 대 낮음) | 선 |")
    print("|---|---|---|---|---|---|---|---|---|")
    for metric, value, order in (("C1", danger, ("caut", "reck")), ("C2", forward, ("reck", "caut"))):
        for kind, tag in (("l", "LLM"), ("r", "룰")):
            high, low = runs[kind + order[0]], runs[kind + order[1]]
            a, b, up, down, same, p = compare(high, low, value)
            _, _, bu, bd, _, bp = compare(high, low, value, key=lambda row: (row["stage"], row["player"], row["seed"]))
            ok = up > down and p < ALPHA and (a - b) >= WOBBLE_TIMES * wobble[metric]
            verdict[(metric, kind)] = ok
            print(f"| {metric} | {tag} {'신중' if order[0] == 'caut' else '무모'} − {tag} {'무모' if order[1] == 'reck' else '신중'} | {fmt(a)} | {fmt(b)} | "
                  f"{a - b:+.3f} | {up} 대 {down}, {same} | {p:.4f} | {bu} 대 {bd} (p {bp:.4f}) | {'넘음' if ok else '못 넘음'} |")
    print(f"\n- 지표 점검 ①(룰 무모와 룰 신중이 벌어지는가): C1 {'예' if verdict[('C1', 'r')] else '아니오'}, C2 {'예' if verdict[('C2', 'r')] else '아니오'}")
    print(f"- **C1 {'넘음' if verdict[('C1', 'l')] else '못 넘음'}, C2 {'넘음' if verdict[('C2', 'l')] else '못 넘음'}** (말로 준 성격)")

    print("\n## C4 채택률과 C5 룰과 다른 수\n")
    print("| 설정 | 물은 결정 | 채택 · 불일치 · 오류 | 채택률 | 룰과 다른 수(고르는 자리의 결정 가운데) | 판당 | " + " | ".join(label for _, label in KINDS) + " |")
    print("|---|---|---|---|---|---|" + "---|" * len(KINDS))
    for name, rows in runs.items():
        multi = [r for r in rows if len(r["groups"]) >= 2]
        how = Counter(r["how"] for r in multi)
        differ = sum(r["picked"] != r["rule"] for r in rows)
        battles = len({(r["stage"], r["player"], r["seed"]) for r in rows})
        kinds = []
        for kind, _ in KINDS:
            mine = [r for r in rows if r["category"] == kind]
            kinds.append(f"{sum(r['picked'] != r['rule'] for r in mine) / len(mine):.3f}" if mine else "—")
        llm = name in ("lreck", "lcaut")
        counts = f"{how['adopted']} · {how['disagree']} · {how['error']}" if llm else "—"
        adoption = f"{how['adopted'] / len(multi):.3f}" if llm and multi else "—"
        print(f"| {LABEL[name]} | {len(multi)} | {counts} | {adoption} | {differ}/{len(rows)} = {differ / len(rows):.3f} | "
              f"{differ / battles:.1f} | " + " | ".join(kinds) + " |")
    pairs = [("lreck", "lcaut"), ("rreck", "rcaut")]
    print("\n**두 성격이 같은 판에서 서로 다른 수를 둔 정도**(판마다 룰과 다른 수의 개수. 보고)\n")
    for a, b in pairs:
        per = lambda rows: Counter((r["stage"], r["player"], r["seed"]) for r in rows if r["picked"] != r["rule"])
        ca, cb = per(runs[a]), per(runs[b])
        battles = {(r["stage"], r["player"], r["seed"]) for r in runs[a]} | {(r["stage"], r["player"], r["seed"]) for r in runs[b]}
        none = sum(ca[k] == 0 and cb[k] == 0 for k in battles)
        print(f"- {LABEL[a]} · {LABEL[b]}: 판 {len(battles)}개 가운데 둘 다 룰과 한 수도 다르지 않은 판 {none}개")
    print(f"\n- **미리 적은 읽는 법으로(눈 점검 E는 따로 받는다): C1이나 C2 가운데 하나 이상 넘음 = {'예' if verdict[('C1', 'l')] or verdict[('C2', 'l')] else '아니오'}**")


if __name__ == "__main__":
    main()
