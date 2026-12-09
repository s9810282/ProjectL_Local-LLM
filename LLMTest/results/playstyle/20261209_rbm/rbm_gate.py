"""RB-m의 가름 실험(설계 docs/2026-12-09-tac-llm-commander-design.md §5.2): LLM 지휘관이 고정된 상황판에서 일관되게, 그리고 상황에 따라 고르는가.

- collect: 조정용 씨앗으로 새 룰 tac을 돌려 적 턴마다의 상황판을 모은다(같은 글은 하나로). LLM 없음.
- run:     상황판을 모으고 지휘관 지시문으로 두 순서씩 묻는다. 묻는 길은 본 측정과 같다
           (sim/tac_cmd.py의 TacCommandPolicy._choose: 두 순서, 다르면 기준, 저장한 답).
- report:  T1(두 순서 일치 70% 이상) · T2(채택된 답 가운데 가장 많이 나온 작전이 90% 이하) · T3(보고).
           읽는 법은 설계 §5.2와 §9.3에 재기 전에 적은 것 그대로다.

사용(LLMTest에서):
  python results/playstyle/20261209_rbm/rbm_gate.py collect <씨앗> <출력 폴더>
  python results/playstyle/20261209_rbm/rbm_gate.py run <씨앗> <출력 폴더>
  python results/playstyle/20261209_rbm/rbm_gate.py report <출력 폴더>
"""
from collections import Counter
import json
from pathlib import Path
import statistics
import sys
import time

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.assets import GameAssets  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.run import DEFAULT_STAGES, run_battle  # noqa: E402
from sim.tac_cmd import DOCTRINES, PROMPT_FILE, RULES, TacCommandPolicy, load_table, render  # noqa: E402

PLAYERS = ("plan8:c1", "rush")
T1_LINE, T2_LINE = 0.70, 0.90


class Collector(TacCommandPolicy):
    """턴마다 상황판을 모은다. 늘 기준을 골라 판은 tac 그대로다."""

    def __init__(self):
        super().__init__("rand")

    def _choose(self, state, view):
        return "balanced", "rand", {}


def collect(seed: int) -> list[dict]:
    assets = GameAssets()
    table = load_table()
    found, known = [], set()
    for stage in DEFAULT_STAGES:
        for player in PLAYERS:
            spy = Collector()
            run_battle(assets.stage(stage), assets, make_player_policy(player), spy, seed)
            for row in spy.turns:
                view = row["situation"]
                text = render(view)[0]
                if text in known:
                    continue
                known.add(text)
                found.append({"list": len(found), "stage": stage, "player": player, "seed": seed, "round": row["round"],
                              "situation": view, "rules": {str(n): rule(view) for n, rule in RULES.items()},
                              "table": table.get(stage, "balanced")})
    return found


def save(found: list[dict], out: Path, seed: int) -> None:
    out.mkdir(parents=True, exist_ok=True)
    with (out / "lists.jsonl").open("w", encoding="utf-8", newline="\n") as handle:
        for item in found:
            handle.write(json.dumps(item, ensure_ascii=False) + "\n")
    print(f"씨앗 {seed} · 판 {len(DEFAULT_STAGES) * len(PLAYERS)}개(상대 {', '.join(PLAYERS)}) · 상황판 {len(found)}개(같은 글은 하나) · "
          f"라운드별 {dict(sorted(Counter(item['round'] for item in found).items()))}", flush=True)


class _Round:
    def __init__(self, number: int):
        self.round = number


def ask(found: list[dict], out: Path, seed: int) -> None:
    policy = TacCommandPolicy("llm")
    policy.begin_battle(seed)
    started = time.perf_counter()
    with (out / "picks.jsonl").open("w", encoding="utf-8", newline="\n") as handle:
        for index, item in enumerate(found):
            before = len(policy.requests)
            doctrine, how, detail = policy._choose(_Round(item["round"]), item["situation"])
            asked = policy.requests[before:]
            handle.write(json.dumps({
                "list": item["list"], "doctrine": doctrine, "how": how, "picks": detail.get("picks", []),
                "orders": [{"order": r["order"], "choice": r["choice"], "doctrine": r["doctrine"], "scores": r["scores"],
                            "error": r["error"], "cached": r["cached"], "wallMs": r["wallMs"],
                            "tokensEvaluated": r["tokensEvaluated"], "choiceIsMax": r["choiceIsMax"]} for r in asked]},
                ensure_ascii=False) + "\n")
            handle.flush()
            if (index + 1) % 50 == 0:
                print(f"  물음 {index + 1}/{len(found)} ({time.perf_counter() - started:.0f}초)", flush=True)
    run = {"seed": seed, "lists": len(found), "runner": policy.runner.identity, "prompt": PROMPT_FILE,
           "promptSha256": policy.system_sha256, "requests": policy.cmd_stats["requests"], "cached": policy.cmd_stats["cached"],
           "llm_seconds": round(policy.llm_ms / 1000, 1), "seconds": round(time.perf_counter() - started, 1)}
    (out / "run.json").write_bytes((json.dumps(run, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))
    print(f"물음 끝: 요청 {run['requests']} · 저장한 답 {run['cached']} · LLM 시간 {run['llm_seconds']}초", flush=True)


def ratio(hit: int, total: int) -> str:
    return f"{hit}/{total}" + (f" = {hit / total:.3f}" if total else "")


def report(out: Path) -> int:
    lists = {row["list"]: row for row in map(json.loads, (out / "lists.jsonl").read_text(encoding="utf-8").splitlines())}
    picks = [json.loads(line) for line in (out / "picks.jsonl").read_text(encoding="utf-8").splitlines()]
    run = json.loads((out / "run.json").read_text(encoding="utf-8"))
    total = len(picks)
    print(f"상황판 {total}개 · 씨앗 {run['seed']} · 실행기 {run['runner']['runner']} {run['runner']['version']} {run['runner']['backend']} · "
          f"지시문 {run['prompt']} SHA256 {run['promptSha256'][:12]}")

    adopted = [p for p in picks if p["how"] == "adopted"]
    errors = sum(p["how"] == "error" for p in picks)
    t1 = len(adopted) / total >= T1_LINE
    print("\n## T1 일관: 두 순서의 답이 같은 상황판의 비율(선 70% 이상)")
    print(f"- {ratio(len(adopted), total)} → **{'넘음' if t1 else '못 넘음'}** · 못 읽은 답이 있던 상황판 {errors}")
    split = Counter(tuple(p["picks"]) for p in picks if p["how"] == "disagree")
    print(f"- 갈린 상황판의 답(정해진 순서, 뒤집은 순서): {dict((' / '.join(k), v) for k, v in split.most_common())}")
    first = Counter()
    for p in picks:
        for order in p["orders"]:
            if order["choice"]:
                first["첫 후보" if order["choice"] == "c1" else "끝 후보" if order["choice"] == "c3" else "가운데"] += 1
    print(f"- 답의 자리(두 순서 모두): {dict(first)}")

    share = Counter(p["doctrine"] for p in adopted)
    top = max(share.values()) / len(adopted) if adopted else 1.0
    t2 = bool(adopted) and top <= T2_LINE
    print("\n## T2 고르는가: 채택된 답 가운데 가장 많이 나온 작전의 비율(선 90% 이하)")
    print(f"- 채택된 답 {len(adopted)}개의 작전: {dict((d, share[d]) for d in DOCTRINES)} · 가장 많은 것 {top:.3f} → **{'넘음' if t2 else '못 넘음'}**")

    print("\n## T3 보고")
    played = Counter(p["doctrine"] for p in picks)
    print(f"- 두는 작전(갈리면 기준): {dict((d, played[d]) for d in DOCTRINES)}")
    for number in sorted(RULES):
        same = sum(p["doctrine"] == lists[p["list"]]["rules"][str(number)] for p in adopted)
        rule_share = Counter(lists[p["list"]]["rules"][str(number)] for p in picks)
        print(f"- 조건문 {number}: 채택된 답과 같은 작전 {ratio(same, len(adopted))} · 조건문이 고르는 작전 {dict((d, rule_share[d]) for d in DOCTRINES)}")
    same = sum(p["doctrine"] == lists[p["list"]]["table"] for p in adopted)
    table_share = Counter(lists[p["list"]]["table"] for p in picks)
    print(f"- 스테이지 표: 채택된 답과 같은 작전 {ratio(same, len(adopted))} · 표가 고르는 작전 {dict((d, table_share[d]) for d in DOCTRINES)}")
    print("- 채택된 답의 작전마다 상황판의 평균(칠 수 있는 수 · 메인을 칠 수 있는 수 · 닿는 수 · 잡힐 수 있는 수 · 거리 · 라운드):")
    for doctrine in DOCTRINES:
        mine = [lists[p["list"]]["situation"] for p in adopted if p["doctrine"] == doctrine]
        if not mine:
            print(f"  - {doctrine}: 없음")
            continue
        mean = lambda f: statistics.mean(f(v) for v in mine)
        print(f"  - {doctrine}({len(mine)}개): {mean(lambda v: v['thisTurn']['canAttack']):.2f} · "
              f"{mean(lambda v: v['thisTurn']['canAttackMain']):.2f} · {mean(lambda v: v['nextPlayerTurn']['reachable']):.2f} · "
              f"{mean(lambda v: v['nextPlayerTurn']['canDie']):.2f} · {mean(lambda v: v['distance'] or 0):.2f} · {mean(lambda v: v['round']):.2f}")
    by_stage = {}
    for p in adopted:
        by_stage.setdefault(lists[p["list"]]["stage"][-3:], Counter())[p["doctrine"]] += 1
    print("- 스테이지별 채택된 답(무모/기준/신중): " + " ".join(
        f"{stage}:{c['aggressive']}/{c['balanced']}/{c['defensive']}" for stage, c in sorted(by_stage.items())))
    orders = [o for p in picks for o in p["orders"]]
    sent = sorted(o["wallMs"] for o in orders if not o["cached"] and o["wallMs"] is not None)
    tokens = sorted(o["tokensEvaluated"] for o in orders if o["tokensEvaluated"] is not None)
    not_max = sum(o["choiceIsMax"] is False for o in orders)
    print(f"- 요청 {len(orders)}개(보낸 것 {len(sent)}) · 지연 중앙 {statistics.median(sent) if sent else '—'}ms · "
          f"입력 토큰 중앙 {statistics.median(tokens) if tokens else '—'} · 고른 후보가 자기 최고점이 아닌 답 {ratio(not_max, len(orders))}")
    print(f"\n**지금 지시문으로 간다(T1과 T2를 둘 다 넘음): {'예' if t1 and t2 else '아니오'}**")
    return 0


def main() -> int:
    command = sys.argv[1]
    if command == "report":
        return report(Path(sys.argv[2]))
    seed, out = int(sys.argv[2]), Path(sys.argv[3])
    if (out / "picks.jsonl").exists():
        raise SystemExit(f"이미 물은 폴더입니다(덮어쓰지 않는다): {out}")
    found = collect(seed)
    save(found, out, seed)
    if command == "run":
        ask(found, out, seed)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
