"""RB-e의 작은 가름 실험(설계 docs/2026-12-08-tac-llm-layer-design.md §5.3): 성격 지시문이 고정된 후보 목록에서 선택을 바꾸는가.

- collect: 조정용 씨앗으로 새 룰 tac을 돌려, 정해진 폭에서 화면 묶음이 둘 이상인 결정의 화면을 모은다(같은 화면은 하나로). LLM 없음.
- run:     목록을 모으고, 무모 · 신중 지시문으로 두 순서씩 묻는다. 묻는 길은 본 측정과 같다
           (sim/tac_llm.py의 TacPickerPolicy._pick: 두 순서, 다르면 룰의 선택, 저장한 답).
- report:  S1(두 순서 일치) · S2(방향) · S3(보고). 읽는 법은 설계 §5.3에 재기 전에 적은 것 그대로다.

사용(LLMTest에서):
  python results/playstyle/20261208_rbe/rbe_gate.py collect <씨앗> <폭> <출력 폴더>
  python results/playstyle/20261208_rbe/rbe_gate.py run <씨앗> <폭> <출력 폴더>
  python results/playstyle/20261208_rbe/rbe_gate.py report <출력 폴더>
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
from sim.outcome_compare import sign_p  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.run import DEFAULT_STAGES, run_battle  # noqa: E402
from sim.tac_llm import PROMPT_FILES, TacPickerPolicy, _group_row  # noqa: E402

PLAYERS = ("plan8:c1", "rush")
PERSONAS = ("reckless", "cautious")
S1_LINE, P_LINE = 0.70, 0.05


class Collector(TacPickerPolicy):
    """고르는 자리에 온 화면을 모은다. 늘 룰의 묶음을 골라 판은 tac 그대로다."""

    def __init__(self, delta: int):
        super().__init__("rand", delta)
        self.seen: list[tuple] = []

    def _pick(self, state, unit, view, listed, rule_index):
        self.seen.append((state.round, unit, view, listed, rule_index))
        return rule_index, "picked"


def collect(seed: int, delta: int) -> list[dict]:
    assets = GameAssets()
    lists, known = [], set()
    for stage_name in DEFAULT_STAGES:
        for player in PLAYERS:
            spy = Collector(delta)
            record, _ = run_battle(assets.stage(stage_name), assets, make_player_policy(player), spy, seed)
            for round_, unit, view, listed, rule_index in spy.seen:
                text = view.render("fwd")[0]
                if text in known:
                    continue
                known.add(text)
                lists.append({"list": len(lists), "stage": stage_name, "player": player, "seed": seed, "round": round_,
                              "uid": unit.uid, "unit": unit.name, "category": unit.defn.category.name.lower(),
                              "rule": rule_index, "cut": view.cut, "groups": [_group_row(g) for g in view.groups],
                              "_call": (round_, unit, view, listed, rule_index), "screen": text})
    return lists


def save_lists(lists: list[dict], out: Path, seed: int, delta: int) -> None:
    out.mkdir(parents=True, exist_ok=True)
    with (out / "lists.jsonl").open("w", encoding="utf-8", newline="\n") as handle:
        for item in lists:
            handle.write(json.dumps({k: v for k, v in item.items() if k != "_call"}, ensure_ascii=False) + "\n")
    sizes = Counter(len(item["groups"]) for item in lists)
    kinds = Counter(item["category"] for item in lists)
    print(f"씨앗 {seed} · 폭 {delta}‰ · 판 {len(DEFAULT_STAGES) * len(PLAYERS)}개(상대 {', '.join(PLAYERS)}) · "
          f"목록 {len(lists)}개(같은 화면은 하나) · 묶음 수별 {dict(sorted(sizes.items()))} · 병종별 {dict(kinds)} · "
          f"묶음이 잘린 목록 {sum(item['cut'] > 0 for item in lists)}", flush=True)


class _Round:
    """_ask가 읽는 것(라운드)만 가진 판 대신."""

    def __init__(self, round_: int):
        self.round = round_


def ask(lists: list[dict], out: Path, seed: int, delta: int) -> None:
    policies = {persona: TacPickerPolicy("llm", delta, persona=persona) for persona in PERSONAS}
    for policy in policies.values():
        policy.begin_battle(seed)
    started = time.perf_counter()
    with (out / "picks.jsonl").open("w", encoding="utf-8", newline="\n") as handle:
        for index, item in enumerate(lists):
            round_, unit, view, listed, rule_index = item["_call"]
            for persona, policy in policies.items():
                before = len(policy.requests)
                picked, how = policy._pick(_Round(round_), unit, view, listed, rule_index)
                asked = policy.requests[before:]
                handle.write(json.dumps({
                    "list": item["list"], "persona": persona, "how": how, "picked": picked, "rule": rule_index,
                    "orders": [{"order": r["order"], "choice": r["choice"], "error": r["error"], "cached": r["cached"],
                                "wallMs": r["wallMs"], "tokensEvaluated": r["tokensEvaluated"],
                                "choiceIsMax": r["choiceIsMax"]} for r in asked]}, ensure_ascii=False) + "\n")
                handle.flush()
            if (index + 1) % 50 == 0:
                print(f"  물음 {index + 1}/{len(lists)} ({time.perf_counter() - started:.0f}초)", flush=True)
    any_policy = policies["reckless"]
    run = {"seed": seed, "delta": delta, "lists": len(lists), "runner": any_policy.runner.identity,
           "prompts": {p: PROMPT_FILES[p] for p in PERSONAS},
           "promptSha256": {p: policies[p].system_sha256 for p in PERSONAS},
           "requests": {p: policies[p].pick_stats["requests"] for p in PERSONAS},
           "cached": {p: policies[p].pick_stats["cached"] for p in PERSONAS},
           "llm_seconds": {p: round(policies[p].llm_ms / 1000, 1) for p in PERSONAS},
           "seconds": round(time.perf_counter() - started, 1)}
    (out / "run.json").write_bytes((json.dumps(run, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))
    print(f"물음 끝: 요청 {run['requests']} · 저장한 답 {run['cached']} · LLM 시간 {run['llm_seconds']}초", flush=True)


def ratio(hit: int, total: int) -> str:
    return f"{hit}/{total}" + (f" = {hit / total:.3f}" if total else "")


def forward(group: dict) -> tuple:
    """앞섬: 지금 치는 것이 먼저, 그다음 공격 칸까지의 걸음이 적은 것(모르면 가장 뒤)."""
    return (group["hits"] == 0, group["steps"] is None, group["steps"] or 0)


def by_the_paragraph(groups: list, persona: str) -> set:
    """성격 단락을 글자 그대로 따를 때 고를 묶음 번호들(단락이 가리지 않는 동점은 모두 든다). 보고용이다(LLM 없음).

    무모: ① 지금 친다(치는 후보끼리는 가리지 않는다) ② 못 치면 걸음이 가장 적은 것 ③ 같으면 다음 턴에 칠 수 있는 것.
    신중: ① 어림 손실이 가장 낮은 것 ② 같으면 지금 친다 ③ 그래도 같으면 걸음이 가장 적은 것."""
    def steps(g):
        return (g["steps"] is None, g["steps"] or 0)

    if persona == "reckless":
        key = lambda g: (0,) if g["hits"] else (1, *steps(g), not g["strikeNext"])
    else:
        key = lambda g: (g["lost"], 0) if g["hits"] else (g["lost"], 1, *steps(g))
    best = min(key(g) for g in groups)
    return {i for i, g in enumerate(groups) if key(g) == best}


def direction(pairs: list, value, low: str, high: str) -> tuple[int, int, int]:
    """(low 성격의 두는 수가 더 낮은 목록, 더 높은 목록, 같은 목록)."""
    lower = higher = same = 0
    for item, by in pairs:
        a, b = value(item["groups"][by[low]["picked"]]), value(item["groups"][by[high]["picked"]])
        lower += a < b
        higher += a > b
        same += a == b
    return lower, higher, same


def report(out: Path) -> int:
    lists = {row["list"]: row for row in map(json.loads, (out / "lists.jsonl").read_text(encoding="utf-8").splitlines())}
    run = json.loads((out / "run.json").read_text(encoding="utf-8"))
    by_list: dict[int, dict] = {}
    for row in map(json.loads, (out / "picks.jsonl").read_text(encoding="utf-8").splitlines()):
        by_list.setdefault(row["list"], {})[row["persona"]] = row
    pairs = [(lists[key], by) for key, by in sorted(by_list.items())]
    total = len(pairs)
    print(f"목록 {total}개 · 씨앗 {run['seed']} · 폭 {run['delta']}‰ · 실행기 {run['runner']['runner']} {run['runner']['version']} "
          f"{run['runner']['backend']} · 지시문 SHA256 {{{', '.join(f'{k}: {v[:12]}' for k, v in run['promptSha256'].items())}}}")
    sizes = Counter(len(item["groups"]) for item, _ in pairs)
    print(f"화면 묶음 수별 목록: {dict(sorted(sizes.items()))}")

    print("\n## S1 일관: 두 순서의 답이 같은 목록의 비율(선 70% 이상, 성격마다)")
    s1 = {}
    for persona in PERSONAS:
        mine = [(item, by[persona]) for item, by in pairs]
        agreed = sum(row["how"] == "adopted" for _, row in mine)
        errors = sum(row["how"] == "error" for _, row in mine)
        s1[persona] = agreed / total >= S1_LINE
        by_size = {n: ratio(sum(row["how"] == "adopted" for item, row in mine if len(item["groups"]) == n),
                            sum(len(item["groups"]) == n for item, _ in mine)) for n in sorted(sizes)}
        by_kind = {k: ratio(sum(row["how"] == "adopted" for item, row in mine if item["category"] == k),
                            sum(item["category"] == k for item, _ in mine))
                   for k in sorted({item["category"] for item, _ in mine})}
        print(f"- {persona}: {ratio(agreed, total)} → **{'넘음' if s1[persona] else '못 넘음'}** · 못 읽은 답이 있던 목록 {errors}")
        print(f"  - 묶음 수별 {by_size}")
        print(f"  - 병종별 {by_kind}")
    print(f"- **S1: {'넘음' if all(s1.values()) else '못 넘음'}**")

    print("\n## S2 방향")
    lost = lambda g: g["lost"]
    danger = [(item, by) for item, by in pairs if len({g["lost"] for g in item["groups"]}) >= 2]
    lower, higher, same = direction(danger, lost, "cautious", "reckless")
    p_danger = sign_p(lower, higher)
    s2 = lower > higher and p_danger < P_LINE
    print(f"- 위험(어림 손실)이 갈리는 목록 {len(danger)}개: 신중의 두는 수가 무모보다 어림 손실이 낮음 {lower} / 높음 {higher} / 같음 {same} · "
          f"p {p_danger:.4f}")
    print(f"- **S2: {'넘음' if s2 else '못 넘음'}**")
    both = [(item, by) for item, by in danger if all(by[p]["how"] == "adopted" for p in PERSONAS)]
    a, b, c = direction(both, lost, "cautious", "reckless")
    print(f"- (보고) 두 성격 모두 두 순서가 같았던 목록만 {len(both)}개: 신중이 낮음 {a} / 높음 {b} / 같음 {c} · p {sign_p(a, b):.4f}")
    front = [(item, by) for item, by in pairs if len({forward(g) for g in item["groups"]}) >= 2]
    a, b, c = direction(front, forward, "reckless", "cautious")
    print(f"- (보고) 앞섬(지금 치는지, 다음으로 걸음)이 갈리는 목록 {len(front)}개: 무모의 두는 수가 신중보다 앞섬 {a} / 뒤섬 {b} / 같음 {c} · "
          f"p {sign_p(a, b):.4f}")
    for persona in PERSONAS:
        safest = sum(lost(item["groups"][by[persona]["picked"]]) == min(lost(g) for g in item["groups"]) for item, by in danger)
        ahead = sum(forward(item["groups"][by[persona]["picked"]]) == min(forward(g) for g in item["groups"]) for item, by in front)
        print(f"- (보고) {persona}: 위험이 갈리는 목록에서 어림 손실이 가장 낮은 묶음을 둠 {ratio(safest, len(danger))} · "
              f"앞섬이 갈리는 목록에서 가장 앞서는 묶음을 둠 {ratio(ahead, len(front))}")
    safest = sum(lost(item["groups"][item["rule"]]) == min(lost(g) for g in item["groups"]) for item, _ in danger)
    ahead = sum(forward(item["groups"][item["rule"]]) == min(forward(g) for g in item["groups"]) for item, _ in front)
    print(f"- (보고) 룰: 어림 손실이 가장 낮은 묶음 {ratio(safest, len(danger))} · 가장 앞서는 묶음 {ratio(ahead, len(front))}")

    print("\n## S3 보고")
    differ = sum(by["reckless"]["picked"] != by["cautious"]["picked"] for _, by in pairs)
    print(f"- 두 성격의 두는 수가 다른 목록 {ratio(differ, total)}")
    for persona in PERSONAS:
        mine = [by[persona] for _, by in pairs]
        orders = [o for row in mine for o in row["orders"]]
        off_rule = sum(row["picked"] != row["rule"] for row in mine)
        adopted_off = sum(row["picked"] != row["rule"] for row in mine if row["how"] == "adopted")
        not_max = sum(o["choiceIsMax"] is False for o in orders)
        sent = sorted(o["wallMs"] for o in orders if not o["cached"] and o["wallMs"] is not None)
        tokens = sorted(o["tokensEvaluated"] for o in orders if o["tokensEvaluated"] is not None)
        print(f"- {persona}: 룰의 선택과 다른 수 {ratio(off_rule, total)}(채택된 답 가운데 {ratio(adopted_off, sum(r['how'] == 'adopted' for r in mine))}) · "
              f"고른 후보가 자기 최고점이 아닌 답 {ratio(not_max, len(orders))} · 요청 {len(orders)}개(보낸 것 {len(sent)}) · "
              f"지연 중앙 {statistics.median(sent) if sent else '—'}ms · 입력 토큰 중앙 {statistics.median(tokens) if tokens else '—'}")
    print("\n## (보고) 성격 단락을 글자 그대로 따르면 — LLM 없이 목록만으로 센 것")
    for persona in PERSONAS:
        ideal = [(item, by, by_the_paragraph(item["groups"], persona)) for item, by in pairs]
        off = [(item, by, want) for item, by, want in ideal if item["rule"] not in want]
        kinds = {k: ratio(sum(item["category"] == k for item, _, _ in off), sum(item["category"] == k for item, _ in pairs))
                 for k in sorted({item["category"] for item, _ in pairs})}
        adopted = [(item, by, want) for item, by, want in ideal if by[persona]["how"] == "adopted"]
        followed = sum(by[persona]["picked"] in want for _, by, want in adopted)
        adopted_off = [(by, want) for item, by, want in off if by[persona]["how"] == "adopted"]
        print(f"- {persona}: 단락대로 두면 룰의 선택과 달라지는 목록 {ratio(len(off), total)} · 병종별 {kinds}")
        print(f"  - 채택된 답이 단락대로인 목록 {ratio(followed, len(adopted))} · 룰과 달라져야 하는 목록 가운데 채택된 것 "
              f"{ratio(len(adopted_off), len(off))}, 그 가운데 단락대로 고른 것 {ratio(sum(by[persona]['picked'] in want for by, want in adopted_off), len(adopted_off))}")
    print(f"\n**지금 지시문으로 간다(S1과 S2를 둘 다 넘음): {'예' if all(s1.values()) and s2 else '아니오'}**")
    return 0


def main() -> int:
    command = sys.argv[1]
    if command == "report":
        return report(Path(sys.argv[2]))
    seed, delta, out = int(sys.argv[2]), int(sys.argv[3]), Path(sys.argv[4])
    if (out / "picks.jsonl").exists():
        raise SystemExit(f"이미 물은 폴더입니다(덮어쓰지 않는다): {out}")
    lists = collect(seed, delta)
    save_lists(lists, out, seed, delta)
    if command == "run":
        ask(lists, out, seed, delta)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
