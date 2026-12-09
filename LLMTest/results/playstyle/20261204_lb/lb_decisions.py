"""결정 단위의 성격 지표(LLM 단계 계획 TP-19)와 허용 범위의 통계(TP-14). 결정 기록(decisions.jsonl)만 읽는다.

- 범위 통계: 결정 가운데 화면 후보가 둘 이상인 비율, 그 안에서 위협(맞을 피해)이 갈리는 비율, 걸음이 갈리는 비율.
- C1 = 위협이 갈리는 결정에서 "고른 후보의 위협이 목록에서 가장 낮았던" 비율.
- C2 = 걸음이 갈리는 결정에서 "고른 후보의 공격 칸까지 걸음이 가장 적었던(가장 많이 다가간)" 비율.
- 견주기: (판, 상대) 묶음마다 두 설정의 값의 차이의 부호. 묶음째 부호 뒤집기 정확 검정(sim.outcome_compare.flip_p).
- 같은 판은 하나로 센다: (판, 상대) 안에서 결정 기록이 글자까지 같은 전투는 씨앗이 가장 작은 것만 남긴다.

사용(LLMTest에서):
  python results/playstyle/20261204_lb/lb_decisions.py stats <측정 접두> [...]
  python results/playstyle/20261204_lb/lb_decisions.py compare <높아야 할 쪽 접두> <낮아야 할 쪽 접두> <C1|C2>
  python results/playstyle/20261204_lb/lb_decisions.py halves <측정 접두> <씨앗> <씨앗>      (지표 점검: 한 설정을 씨앗으로 둘로)
측정 접두 = results/sim 아래 폴더 이름에서 `_g<번호>` 앞까지. 한 접두에는 적 설정 하나만 있어야 한다.
"""
from collections import defaultdict
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

from sim.outcome_compare import flip_p  # noqa: E402

SIM = Path("results/sim")
METRICS = {"C1": "threat", "C2": "steps"}


def load(prefix: str, sim: Path = SIM) -> dict:
    """{(판, 상대, 씨앗): [결정 줄…]}. 접두에 맞는 폴더가 하나도 없거나 적 설정이 둘 이상이면 멈춘다."""
    battles = defaultdict(list)
    folders = [f for f in sorted(sim.glob(prefix + "*")) if f.is_dir() and (f / "decisions.jsonl").exists()]
    if not folders:
        raise SystemExit(f"결정 기록이 없습니다: {prefix}")
    enemies = set()
    for folder in folders:
        for line in (folder / "decisions.jsonl").read_text(encoding="utf-8").splitlines():
            row = json.loads(line)
            enemies.add(row["enemy"])
            battles[(row["stage"], row["player"], row["seed"])].append(row)
    if len(enemies) != 1:
        raise SystemExit(f"{prefix}: 적 설정이 하나여야 합니다({sorted(enemies)})")
    return dict(battles)


def distinct(battles: dict) -> dict:
    """(판, 상대) 안에서 결정 기록이 같은 전투는 씨앗이 가장 작은 것만 남긴다."""
    seen, kept = set(), {}
    for key in sorted(battles):
        text = json.dumps([{k: v for k, v in row.items() if k != "seed"} for row in battles[key]], sort_keys=True)
        mark = (key[0], key[1], text)
        if mark not in seen:
            seen.add(mark)
            kept[key] = battles[key]
    return kept


def values(row: dict, field: str) -> list:
    return [c[field] for c in row["listed"] if c[field] is not None]


def differs(row: dict, field: str) -> bool:
    """목록에 후보가 둘 이상이고 그 값이 서로 다른 결정인가. 걸음을 모르는 후보(None)가 섞인 결정은 세지 않는다."""
    found = values(row, field)
    return len(row["listed"]) >= 2 and len(found) == len(row["listed"]) and len(set(found)) >= 2


def lowest(row: dict, field: str) -> bool:
    """고른 후보의 값이 목록에서 가장 낮았나."""
    return row["listed"][row["picked"]][field] == min(values(row, field))


def count(rows: list, field: str) -> tuple[int, int]:
    """(가장 낮은 것을 고른 결정 수, 그 값이 갈리는 결정 수)."""
    target = [row for row in rows if differs(row, field)]
    return sum(lowest(row, field) for row in target), len(target)


def share(rows: list, field: str) -> float | None:
    hit, total = count(rows, field)
    return hit / total if total else None


def clusters(battles: dict, seeds=None) -> dict:
    """{(판, 상대): 결정 줄…}. seeds를 주면 그 씨앗의 전투만."""
    out = defaultdict(list)
    for (stage, player, seed), rows in battles.items():
        if seeds is None or seed in seeds:
            out[(stage, player)].extend(rows)
    return out


def compare(high: dict, low: dict, field: str) -> dict:
    """묶음마다 high의 값 − low의 값의 부호. 값이 없는 묶음(그 값이 갈리는 결정이 없음)은 뺀다."""
    signs, skipped = [], 0
    for key in sorted(set(high) | set(low)):
        a, b = share(high.get(key, []), field), share(low.get(key, []), field)
        if a is None or b is None:
            skipped += 1
            continue
        signs.append(1 if a - b > 1e-12 else -1 if a - b < -1e-12 else 0)
    return {"up": signs.count(1), "down": signs.count(-1), "same": signs.count(0), "skipped": skipped,
            "p": flip_p(signs) if signs else 1.0}


def stats(battles: dict) -> dict:
    rows = [row for key in sorted(battles) for row in battles[key]]
    multi = [row for row in rows if len(row["listed"]) >= 2]
    how = defaultdict(int)
    for row in rows:
        how[row["how"]] += 1
    c1, c2 = count(rows, "threat"), count(rows, "steps")
    return {"battles": len(battles), "decisions": len(rows), "multi": len(multi),
            "threat_differs": c1[1], "steps_differs": c2[1], "C1": c1, "C2": c2,
            "dies_listed": sum(any(c["dies"] for c in row["listed"]) for row in rows),
            "dies_picked": sum(row["listed"][row["picked"]]["dies"] for row in rows),
            "same_as_rule": sum(row["picked"] == row["rule"] for row in multi), "how": dict(how)}


def ratio(hit: int, total: int) -> str:
    return f"{hit}/{total}" + (f" = {hit / total:.3f}" if total else "")


def stats_text(prefix: str, battles: dict) -> str:
    own = distinct(battles)
    s = stats(own)
    return (f"- {prefix}: 전투 {len(battles)}(같은 판을 하나로 세면 {s['battles']}) · 결정 {s['decisions']} · "
            f"후보 둘 이상 {ratio(s['multi'], s['decisions'])} · 위협이 갈림 {ratio(s['threat_differs'], s['decisions'])} · "
            f"걸음이 갈림 {ratio(s['steps_differs'], s['decisions'])}\n"
            f"  - C1 위협이 가장 낮은 후보를 고름 {ratio(*s['C1'])} · C2 가장 많이 다가가는 후보를 고름 {ratio(*s['C2'])} · "
            f"후보 둘 이상에서 룰과 같은 선택 {ratio(s['same_as_rule'], s['multi'])}\n"
            f"  - 다음 플레이어 턴에 잡힐 수 있는 후보가 목록에 있던 결정 {s['dies_listed']}, 그런 후보를 고른 결정 {s['dies_picked']} · "
            f"고른 길 {s['how']}")


def compare_text(label: str, result: dict) -> str:
    return (f"- {label}: 묶음 높음 {result['up']} / 낮음 {result['down']} / 같음 {result['same']}"
            f"(값이 없어 뺀 묶음 {result['skipped']}) · 묶음째 p {result['p']:.4f}")


def main(argv: list[str]) -> int:
    sys.stdout.reconfigure(encoding="utf-8")
    mode = argv[0] if argv else ""
    if mode == "stats" and len(argv) >= 2:
        for prefix in argv[1:]:
            print(stats_text(prefix, load(prefix)))
        return 0
    if mode == "compare" and len(argv) == 4 and argv[3] in METRICS:
        high, low = distinct(load(argv[1])), distinct(load(argv[2]))
        field = METRICS[argv[3]]
        for prefix, battles in ((argv[1], high), (argv[2], low)):
            print(f"- {prefix}: {argv[3]} {ratio(*count([r for k in sorted(battles) for r in battles[k]], field))}")
        print(compare_text(f"{argv[3]}: {argv[1]} − {argv[2]}", compare(clusters(high), clusters(low), field)))
        return 0
    if mode == "halves" and len(argv) == 4:
        battles = distinct(load(argv[1]))
        a, b = clusters(battles, {int(argv[2])}), clusters(battles, {int(argv[3])})
        for name, field in METRICS.items():
            for seed, half in ((argv[2], a), (argv[3], b)):
                print(f"- 씨앗 {seed}: {name} {ratio(*count([r for k in sorted(half) for r in half[k]], field))}")
            print(compare_text(f"{name}: 씨앗 {argv[2]} − 씨앗 {argv[3]}", compare(a, b, field)))
        return 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
