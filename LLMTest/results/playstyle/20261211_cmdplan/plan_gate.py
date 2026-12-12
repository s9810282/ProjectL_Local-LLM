"""MT-b 관문의 도구. 설계와 판정 선 docs/2026-12-11-commander-multi-turn-plan-design.md §7, 세는 법 §12.4(값을 보기 전에 적음).

  answers <접두>       답이 쓸 만한가(J0)와 요청 수 · 지연. 조정용 판을 볼 때 쓴다. 승패는 찍지 않는다
  ask none <접두>      같은 판에 기억을 지우고 다시 묻는다   → <접두>_none.jsonl
  ask swap <접두>      같은 판에 다른 계획을 끼우고 묻는다   → <접두>_swap.jsonl
  report <접두>        J0~J4, J6, Q

접두 = results/sim 아래 판 기록 폴더 이름의 앞부분(접두와 접두_g* 폴더를 읽는다). 물은 답은 이 폴더에 둔다.
사용(LLMTest에서): LLM_RUNNER_CONFIG=config/llm_runner.9b.json python results/playstyle/20261211_cmdplan/plan_gate.py <명령> …
"""
from collections import Counter, defaultdict
import copy
import csv
import hashlib
import json
import math
from pathlib import Path
import statistics
import sys
import time

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_plan import HOLD, PlanAsker, rule_plan  # noqa: E402

HERE = Path("results/playstyle/20261211_cmdplan")
SIM = Path("results/sim")
KO = {"P1": "메인 노리기", "P2": "기병 노리기", "P3": "중장 노리기", "P4": "포병 노리기", HOLD: "대열 좁히기"}


def folders(prefix: str) -> list[Path]:
    found = [SIM / prefix] if (SIM / prefix).is_dir() else sorted(p for p in SIM.glob(prefix + "_g*") if p.is_dir())
    if not found:
        raise SystemExit(f"판 기록이 없습니다: results/sim/{prefix}")
    return found


def jsonl(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def battles(prefix: str) -> dict[tuple, list[dict]]:
    """(스테이지, 상대, 씨앗) → 적 턴의 줄(차례로)."""
    found = defaultdict(list)
    for folder in folders(prefix):
        for row in jsonl(folder / "tac_plan.jsonl"):
            found[(row["stage"], row["player"], row["seed"])].append(row)
    return {key: sorted(rows, key=lambda r: r["turn"]) for key, rows in sorted(found.items())}


def ident(row: dict) -> str:
    return f"{row['stage']}|{row['player']}|{row['seed']}|{row['round']}"


def pct(part: float, whole: float) -> str:
    return f"{part}/{whole} = {part / whole:.1%}" if whole else "0/0"


def rate(part: float, whole: float) -> float | None:
    return part / whole if whole else None


def sign_p(a: int, b: int) -> float:
    n = a + b
    return min(1.0, 2 * sum(math.comb(n, i) for i in range(min(a, b) + 1)) / 2 ** n) if n else 1.0


def mark(ok: bool | None) -> str:
    return "가를 수 없음" if ok is None else "**넘음**" if ok else "**못 넘음**"


# ---------------------------------------------------------------- 다시 묻기
def swapped(row: dict) -> dict | None:
    """예고가 있는 턴의 기억에서 계획만 다른 상대로 바꾼 것. 바꿀 상대가 없으면 None.
    상대는 판마다 정해진 난수로 고른다: 절반은 이번 턴에 칠 수 없는 상대, 절반은 칠 수 있는 상대를 먼저 찾는다."""
    others = [t for t in row["targets"] if t["id"] != row["forecast"]]
    if not others:
        return None
    number = int(hashlib.sha256(("swap|" + ident(row)).encode("utf-8")).hexdigest()[:12], 16)
    wanted = [t for t in others if (t["canHit"] > 0) == bool(number % 2)] or others
    chosen = wanted[(number // 2) % len(wanted)]["id"]
    memory = copy.deepcopy(row["memory"])
    memory["plan"]["thisTurn"] = chosen
    if memory["plan"]["nextTurn"] is not None:
        memory["plan"]["nextTurn"] = chosen
    return memory


def valid_forecast(row: dict) -> bool:
    """예고가 있고 아직 끝나지 않았다(노리던 상대가 살아 있거나 대열 좁히기)."""
    return row["forecast"] == HOLD or row["forecast"] in {t["id"] for t in row["targets"]}


def ask(kind: str, prefix: str) -> None:
    out = HERE / f"{prefix}_{kind}.jsonl"
    if out.exists():
        raise SystemExit(f"이미 있습니다(덮어쓰지 않는다): {out}")
    rows = [row for turns in battles(prefix).values() for row in turns]
    asker = PlanAsker()
    started, sent, cached, errors = time.time(), 0, 0, 0
    lines = []
    for index, row in enumerate(rows, 1):
        if kind == "none":
            memory = None
        else:
            memory = swapped(row) if row["forecast"] is not None and valid_forecast(row) else None
            if memory is None:
                continue
        plan, how, answers = asker.both(row["situation"], row["targets"], memory)
        sent += sum(not a["cached"] for a in answers)
        cached += sum(a["cached"] for a in answers)
        errors += sum(bool(a["error"]) for a in answers)
        lines.append({"key": ident(row), "stage": row["stage"], "player": row["player"], "seed": row["seed"], "round": row["round"],
                      "plan": plan, "how": how, "step": plan[0] if plan else None,
                      "swapped": memory["plan"]["thisTurn"] if memory else None,
                      "picks": [a["plan"] for a in answers], "aims": [a["aim"] for a in answers], "ms": [a["wallMs"] for a in answers]})
        if index % 50 == 0:
            print(f"{index}/{len(rows)}턴, 보낸 요청 {sent}, {time.time() - started:.0f}초", flush=True)
    out.write_bytes("".join(json.dumps(line, ensure_ascii=False) + "\n" for line in lines).encode("utf-8"))
    print(f"{kind}: 적 턴 {len(lines)}개 · 요청 {sent + cached}(보낸 것 {sent} · 저장한 답 {cached}) · 못 읽은 답 {errors} · "
          f"{time.time() - started:.0f}초 · 지시문 {asker.prompt} SHA256 {asker.system_sha256[:12]} · 모델 {asker.runner.identity['model'][:19]}")


# ---------------------------------------------------------------- 답이 쓸 만한가
def answers(prefix: str, found: dict) -> dict:
    rows = [row for turns in found.values() for row in turns]
    asks = [item for folder in folders(prefix) for item in jsonl(folder / "tac_plan_requests.jsonl")]
    how = Counter(row["how"] for row in rows)
    steps = Counter(row["step"] for row in rows if row["how"] == "adopted")
    bad = sum(bool(item["error"]) for item in asks)
    sent = [item["wallMs"] for item in asks if not item["cached"] and item["wallMs"] is not None]
    adopted = [row for row in rows if row["how"] == "adopted"]
    two = [row for row in adopted if len(row["plan"]) >= 2]
    mixed = [row for row in two if len(set(row["plan"])) >= 2]
    print(f"## 답이 쓸 만한가 (판 {len(found)}개, 적 턴 {len(rows)}개)\n")
    print(f"- 요청 {len(asks)}개(보낸 것 {len(sent)}), 지연 가운데값 {statistics.median(sent) if sent else 0:.0f}ms, 못 읽은 답 {pct(bad, len(asks))}")
    print(f"- 이번 턴의 명령이 두 순서에서 같음: {pct(how['adopted'], len(rows))} (갈림 {how['disagree']}, 오류 {how['error']})")
    print("- 채택된 명령: " + ", ".join(f"{KO[k]} {v}" for k, v in steps.most_common()))
    top = max(steps.values(), default=0)
    print(f"- 가장 많은 명령의 몫: {pct(top, len(adopted))}")
    print(f"- 함께 말한 계획의 길이: " + ", ".join(f"{n}턴 {c}" for n, c in sorted(Counter(len(r['plan']) for r in adopted).items())))
    print(f"- 두 턴 넘는 계획 {pct(len(two), len(adopted))}, 그 가운데 서로 다른 명령이 섞인 것 {pct(len(mixed), len(two))}")
    shapes = Counter(" → ".join(row["plan"]) for row in two)
    print("- 많이 나온 계획: " + ", ".join(f"{text} ({count})" for text, count in shapes.most_common(8)) + "\n")
    j0 = bad <= 0.01 * len(asks) and how["adopted"] >= 0.7 * len(rows) and top <= 0.9 * len(adopted)
    j1 = len(two) >= 0.5 * len(adopted) and len(mixed) >= 0.2 * len(two)
    return {"J0": j0, "J1": j1, "adopted": adopted}


# ---------------------------------------------------------------- 판정
def broken(row: dict, before: dict | None) -> bool:
    """판이 깬 예고인가(설계 §7.2, 세는 법 §12.4)."""
    targets = {t["id"]: t for t in row["targets"]}
    main = next((t for t in row["targets"] if t["kind"] == "main"), None)
    main_before = next((t for t in before["targets"] if t["kind"] == "main"), None) if before else None
    opened = bool(main and main_before and main["canHit"] > 0 and main_before["canHit"] == 0)
    if row["forecast"] == HOLD:
        return opened or row["situation"]["thisTurn"]["canAttack"] * 2 > row["situation"]["own"]["units"]
    mine = targets[row["forecast"]]
    lost = mine["canHit"] == 0 and any(t["canHit"] > 0 for t in row["targets"])
    return lost or (opened and mine["kind"] != "main")


def natural(prefix: str, found: dict) -> dict:
    """D1 · D2 · D3을 대열 좁히기를 명령한 턴을 빼고 센다. 시간 초과와 적 승도 함께."""
    from sim.main_focus import initial_state, same_log
    from sim.playstyle import battle_metrics, replay_steps
    total, outcome, same = Counter(), Counter(), 0
    for folder in folders(prefix):
        for path in sorted((folder / "battles").glob("*.json")):
            data = json.loads(path.read_text(encoding="utf-8"))
            record = data["record"]
            initial = initial_state(record)
            turns, steps, final = replay_steps(initial, data["actions"][:-1])
            same += same_log(final, data["actions"][-1]["log"])
            outcome[record["outcome"]] += 1
            key = (record["stage"], record["player"].removeprefix("player-"), record["seed"])
            held = {row["round"] for row in found.get(key, []) if row["step"] == HOLD}
            kept = [(t, s) for t, s in zip(turns, steps) if t.round not in held]
            if not kept:
                continue
            values = battle_metrics(initial, [t for t, _ in kept], [s for _, s in kept], record, final)
            for name in ("D1", "D2", "D3"):
                total[name + "_num"] += values[name + "_num"]
                total[name + "_den"] += values[name + "_den"]
    return {"outcome": outcome, "same": same, **{name: rate(total[name + "_num"], total[name + "_den"]) for name in ("D1", "D2", "D3")}}


def report(prefix: str) -> None:
    found = battles(prefix)
    base = answers(prefix, found)
    none = {line["key"]: line for line in jsonl(HERE / f"{prefix}_none.jsonl")}
    swap = {line["key"]: line for line in jsonl(HERE / f"{prefix}_swap.jsonl")}

    kept, strict, where = Counter(), Counter(), {}
    cells = defaultdict(Counter)              # 멀쩡한 · 깨진 → 지킴
    twin, twin_strict, higher, lower = Counter(), Counter(), 0, 0
    split = Counter()                          # 예고와 기억 없는 답이 다른 턴에서 어느 쪽을 골랐나
    switches = Counter()
    for key, turns in found.items():
        mine, other = Counter(), Counter()
        previous = None
        for row in turns:
            before = turns[row["turn"] - 1] if row["turn"] else None
            alone = none[ident(row)]
            if row["forecast"] is not None and valid_forecast(row):
                state = "broken" if broken(row, before) else "intact"
                where[ident(row)] = state
                strict["all"] += 1
                strict["kept"] += row["step"] == row["forecast"]
                if row["how"] == "adopted":
                    hit = row["step"] == row["forecast"]
                    kept["all"] += 1
                    kept["kept"] += hit
                    mine["all"] += 1
                    mine["kept"] += hit
                    cells[state]["all"] += 1
                    cells[state]["kept"] += hit
                    if alone["step"] is not None and alone["step"] != row["forecast"]:
                        split["all"] += 1
                        split["plan"] += hit
                        split["alone"] += row["step"] == alone["step"]
            if before is not None:
                said = none[ident(before)]["plan"]
                said = said[1] if len(said) > 1 else None
                if said is not None and (said == HOLD or said in {t["id"] for t in row["targets"]}):
                    twin_strict["all"] += 1
                    twin_strict["kept"] += alone["step"] == said
                    if alone["how"] == "adopted":
                        twin["all"] += 1
                        twin["kept"] += alone["step"] == said
                        other["all"] += 1
                        other["kept"] += alone["step"] == said
            if row["how"] == "adopted":
                if previous is not None and row["step"] != previous:
                    switches["all"] += 1
                    switches["said"] += row["forecast"] == row["step"]
                previous = row["step"]
        if mine["all"] and other["all"]:
            a, b = mine["kept"] / mine["all"], other["kept"] / other["all"]
            higher += a > b
            lower += a < b

    mine, alone = rate(kept["kept"], kept["all"]), rate(twin["kept"], twin["all"])
    p = sign_p(higher, lower)
    print("## 이어지는가 (J2)\n")
    print(f"- 지킴(두 순서가 같은 턴 가운데): 기억 있는 9B {pct(kept['kept'], kept['all'])} · 기억을 지운 9B {pct(twin['kept'], twin['all'])}")
    print(f"- 갈린 턴을 안 지킨 것으로 세면: {pct(strict['kept'], strict['all'])} · {pct(twin_strict['kept'], twin_strict['all'])}")
    print(f"- 판마다 견줌: 기억 있는 쪽이 높은 판 {higher}, 낮은 판 {lower}, 부호 검정 p {p:.4f}")
    print(f"- 예고와 '기억을 지운 답'이 다른 턴 {split['all']}개: 예고 쪽 {pct(split['plan'], split['all'])}, 기억을 지운 답 쪽 {pct(split['alone'], split['all'])}")
    print(f"- 명령이 앞 턴과 바뀐 턴 {switches['all']}개 가운데 계획이 미리 적어 둔 것 {pct(switches['said'], switches['all'])}\n")
    j2 = mine is not None and alone is not None and mine >= 0.7 and mine - alone >= 0.10 and higher > lower and p < 0.05

    print("## 까닭이 있을 때 바꾸는가 (J3)\n")
    good, bad = cells["intact"], cells["broken"]
    print(f"- 멀쩡한 예고의 지킴 {pct(good['kept'], good['all'])} · 판이 깬 예고의 지킴 {pct(bad['kept'], bad['all'])}\n")
    j3 = None if min(good["all"], bad["all"]) < 20 else good["kept"] / good["all"] - bad["kept"] / bad["all"] >= 0.15

    print("## 따라 읽기가 아닌가 (J4) — 다른 계획을 끼운 물음\n")
    rows = {ident(row): row for turns in found.values() for row in turns}
    follow = defaultdict(Counter)
    for key, line in swap.items():
        row = rows[key]
        target = next(t for t in row["targets"] if t["id"] == line["swapped"])
        some = any(t["canHit"] > 0 for t in row["targets"])
        kind = "can" if target["canHit"] > 0 else "cannot" if some else "nobody"
        follow[kind]["turns"] += 1
        if line["how"] == "adopted":
            follow[kind]["all"] += 1
            follow[kind]["follow"] += line["step"] == line["swapped"]
            follow[kind]["stay"] += line["step"] == row["step"]
    for kind, text in (("cannot", "이번 턴에 칠 수 없는 상대로 바꿈(다른 상대는 칠 수 있음)"), ("can", "이번 턴에 칠 수 있는 상대로 바꿈"),
                       ("nobody", "칠 수 있는 상대가 아무도 없는 턴")):
        item = follow[kind]
        print(f"- {text}: 적 턴 {item['turns']}, 두 순서가 같은 턴 {item['all']}, 끼운 계획을 따라감 {pct(item['follow'], item['all'])}, "
              f"원래 답 그대로 {pct(item['stay'], item['all'])}")
    cannot = follow["cannot"]
    j4 = None if cannot["all"] < 20 else cannot["follow"] / cannot["all"] <= 0.5

    print("\n## 조건문으로 되는가 (J6)\n")
    agree, total, agree_none = 0, 0, Counter()
    for turns in found.values():
        held = None
        for row in turns:
            plan = rule_plan(row["situation"], row["targets"], held)
            held = plan[0] if plan[0] != HOLD else held
            if row["how"] == "adopted":
                total += 1
                agree += plan[0] == row["step"]
            alone = none[ident(row)]
            if alone["how"] == "adopted":
                agree_none["all"] += 1
                agree_none["same"] += plan[0] == alone["step"]
    print(f"- 같은 판에서 조건문과 명령이 같음 {pct(agree, total)} (기억을 지운 9B는 {pct(agree_none['same'], agree_none['all'])})")
    print("- 읽기: " + ("조건문으로 쓸 수 있다(85% 이상)" if total and agree / total >= 0.85 else "내가 쓴 조건문으로는 다 적히지 않는다(85%보다 낮음)") + "\n")

    value = natural(prefix, found)
    count = sum(value["outcome"].values())
    print("## 망가지지 않았나 (Q)\n")
    print(f"- 다시 돌린 기록이 같음 {value['same']}/{count}")
    print(f"- D1 {value['D1']:.3f}(0.15 이하) · D2 {value['D2']:.3f}(0.10 미만) · D3 {value['D3']:.3f}(0.75 이상), 대열 좁히기 턴은 뺀 값")
    print(f"- 시간 초과 {value['outcome']['timeout']}/{count} · 적 승 {value['outcome']['enemy_win']}/{count}(판정 아님)\n")
    q = value["D1"] <= 0.15 and value["D2"] < 0.10 and value["D3"] >= 0.75 and value["outcome"]["timeout"] <= 0.10 * count

    print("## 판정\n\n| # | 결과 |\n|---|---|")
    for name, ok in (("J0 답이 쓸 만한가", base["J0"]), ("J1 계획이 서는가", base["J1"]), ("J2 이어지는가", j2),
                     ("J3 까닭이 있을 때 바꾸는가", j3), ("J4 따라 읽기가 아닌가", j4), ("Q 망가지지 않았나", q)):
        print(f"| {name} | {mark(ok)} |")
    print("\nJ5(보이는가)는 사용자의 눈 점검이다.")


def wins(prefixes: list[str]) -> None:
    """곁 값: 설정마다 적 승. 판정 아님."""
    for prefix in prefixes:
        rows = []
        for folder in folders(prefix):
            with (folder / "battles.csv").open(encoding="utf-8-sig", newline="") as handle:
                rows += list(csv.DictReader(handle))
        for enemy in sorted({row["enemy"] for row in rows}):
            mine = [row["outcome"] for row in rows if row["enemy"] == enemy]
            print(f"{enemy}: 적 승 {mine.count('enemy_win')}/{len(mine)}, 시간 초과 {mine.count('timeout')}")


def main() -> None:
    command, *rest = sys.argv[1:]
    if command == "answers":
        answers(rest[0], battles(rest[0]))
    elif command == "ask" and rest[0] in ("none", "swap"):
        ask(rest[0], rest[1])
    elif command == "report":
        report(rest[0])
    elif command == "wins":
        wins(rest)
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main()
