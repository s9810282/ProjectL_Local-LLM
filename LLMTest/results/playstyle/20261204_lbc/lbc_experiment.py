"""작은 가름 실험(LLM 단계 계획 LB-c, TP-15, §7.5): 성격 지시문이 고정된 후보 목록에서 선택을 바꾸는가.

- run: 조정용 씨앗으로 복제를 돌려 화면 목록을 모으고(같은 화면은 하나로), 무모·신중 지시문으로 두 순서씩 묻는다.
  묻는 길은 본 측정과 같다(sim/llm_policy.py의 PickerPolicy.choose: 두 순서, 다르면 룰의 선택, 저장한 답).
- report: S1(두 순서 일치)·S2(방향)·S3(보고). 읽는 법은 계획 §7.5에 재기 전에 적은 것 그대로다.

사용(LLMTest에서):
  python results/playstyle/20261204_lbc/lbc_experiment.py collect <씨앗> <출력 폴더>   목록만 모아 수를 센다(LLM 없음)
  python results/playstyle/20261204_lbc/lbc_experiment.py run <씨앗> <출력 폴더>       목록을 모으고 묻는다
  python results/playstyle/20261204_lbc/lbc_experiment.py report <출력 폴더>
"""
from collections import Counter
import json
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))

from sim.assets import GameAssets  # noqa: E402
from sim.game_ai import GameAIPolicy  # noqa: E402
from sim.llm_policy import PickerPolicy, build_view  # noqa: E402
from sim.outcome_compare import sign_p  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.run import DEFAULT_STAGES, run_battle  # noqa: E402

DELTA = 80
PLAYERS = ("plan8:c1", "rush")
PERSONAS = ("reckless", "cautious")
S1_LINE, P_LINE, FEW = 0.70, 0.05, 30


class Spy(GameAIPolicy):
    """고르는 자리에 넘어오는 것을 모은다. 수는 복제 그대로다."""

    def __init__(self):
        super().__init__()
        self.calls = []

    def choose(self, decision, actor, field, hold, options, kept):
        self.calls.append((decision, actor, field, hold, options, kept))
        return super().choose(decision, actor, field, hold, options, kept)


def collect(seed: int) -> list[dict]:
    """복제를 돌려 화면 후보가 둘 이상인 결정을 모은다. 화면 글자가 같은 것은 처음 것만 남긴다."""
    assets = GameAssets()
    lists, seen = [], set()
    for stage_name in DEFAULT_STAGES:
        for player in PLAYERS:
            spy = Spy()
            run_battle(assets.stage(stage_name), assets, make_player_policy(player), spy, seed)
            for call in spy.calls:
                decision, actor, field, hold, options, kept = call
                if not kept:
                    continue
                assert decision.blocked, "정밀 미리보기가 켜진 결정이 있다"
                top = max(o.total for o in kept)
                view = build_view(decision, actor, field, None, [o for o in kept if o.total >= top - DELTA])
                if len(view.groups) < 2:
                    continue
                text = view.render("fwd")[0]
                if text in seen:
                    continue
                seen.add(text)
                lists.append({"stage": stage_name, "player": player, "seed": seed, "round": decision.state.round,
                              "uid": actor.uid, "unit": actor.name, "screen": text, "call": call})
    return lists


def ask(lists: list[dict], out: Path) -> None:
    rows, requests = [], []
    for persona in PERSONAS:
        policy = PickerPolicy("llm", delta=DELTA, persona=persona, label=f"band{DELTA}:llm:{persona}")
        policy.begin_battle(lists[0]["seed"])
        for index, item in enumerate(lists):
            before = len(policy.requests)
            policy.choose(*item["call"])
            row = policy.decisions[-1]
            asked = policy.requests[before:]
            broken = [r for r in asked if r["error"] in ("runner", "timeout", "request")]
            if broken:
                # 실행기가 뜨지 않거나 응답이 없으면 결과를 쓰지 않고 멈춘다(12-05: 모델 파일이 사라진 채 203개가 오류로
                # 적힌 일이 있었다). 받은 답은 저장한 답에 남아 있어 다시 돌리면 이어서 묻는다.
                raise SystemExit(f"실행기 오류로 멈춤({persona}, 목록 {index}): {broken[0]['error']} {broken[0]['errorDetail']}")
            count = len(row["listed"])
            orders = {}
            for request in asked:
                place = None if request["choice"] is None else int(request["choice"][1:]) - 1
                orders[request["order"]] = (None if place is None else place if request["order"] == "fwd"
                                            else count - 1 - place)
            rows.append({"list": index, "persona": persona, "stage": item["stage"], "player": item["player"],
                         "round": item["round"], "uid": item["uid"], "unit": item["unit"], "listed": row["listed"],
                         "rule": row["rule"], "picked": row["picked"], "how": row["how"], "orders": orders,
                         "notMax": sum(r["choiceIsMax"] is False for r in asked),
                         "errors": [r["error"] for r in asked if r["error"]],
                         "ms": [r["ms"] for r in asked if not r["cached"]],
                         "cached": sum(bool(r["cached"]) for r in asked)})
            requests.extend({**r, "list": index} for r in asked)
            if (index + 1) % 50 == 0:
                print(f"{persona} {index + 1}/{len(lists)}", flush=True)
        print(f"{persona}: {policy.battle_summary()}", flush=True)
    out.mkdir(parents=True, exist_ok=True)
    dump = lambda items: "".join(json.dumps(item, ensure_ascii=False) + "\n" for item in items).encode("utf-8")
    (out / "picks.jsonl").write_bytes(dump(rows))
    (out / "requests.jsonl").write_bytes(dump(requests))
    describe = PickerPolicy("llm", delta=DELTA, persona="reckless").describe()
    prompts = {p: PickerPolicy("llm", delta=DELTA, persona=p).describe()["promptSha256"] for p in PERSONAS}
    (out / "run.json").write_bytes((json.dumps({"delta": DELTA, "players": PLAYERS, "lists": len(lists),
                                                "runner": describe["runner"], "promptSha256": prompts},
                                               ensure_ascii=False, indent=1) + "\n").encode("utf-8"))


def write_lists(lists: list[dict], out: Path) -> None:
    out.mkdir(parents=True, exist_ok=True)
    keep = [{k: v for k, v in item.items() if k != "call"} for item in lists]
    (out / "lists.jsonl").write_bytes("".join(json.dumps(k, ensure_ascii=False) + "\n" for k in keep).encode("utf-8"))


def differs(listed: list, field: str) -> bool:
    values = [c[field] for c in listed]
    return None not in values and len(set(values)) >= 2


def ratio(hit: int, total: int) -> str:
    return f"{hit}/{total}" + (f" = {hit / total:.3f}" if total else "")


def direction(pairs: list, field: str, low: str, high: str) -> tuple[int, int, int]:
    """(low 성격의 두는 수가 더 낮은 목록, 더 높은 목록, 같은 목록)."""
    lower = higher = same = 0
    for by in pairs:
        a = by[low]["listed"][by[low]["picked"]][field]
        b = by[high]["listed"][by[high]["picked"]][field]
        lower += a < b
        higher += a > b
        same += a == b
    return lower, higher, same


def report(out: Path) -> int:
    rows = [json.loads(line) for line in (out / "picks.jsonl").read_text(encoding="utf-8").splitlines()]
    run = json.loads((out / "run.json").read_text(encoding="utf-8"))
    by_list: dict[int, dict] = {}
    for row in rows:
        by_list.setdefault(row["list"], {})[row["persona"]] = row
    total = len(by_list)
    print(f"목록 {total}개 · Δ {run['delta']} · 실행기 {run['runner']['runner']} {run['runner']['version']} "
          f"{run['runner']['backend']} · 지시문 SHA256 {{{', '.join(f'{k}: {v[:12]}' for k, v in run['promptSha256'].items())}}}")
    sizes = Counter(len(by['reckless']['listed']) for by in by_list.values())
    print(f"화면 후보 수별 목록: {dict(sorted(sizes.items()))}")

    print("\n## S1 일관: 두 순서의 답이 같은 목록의 비율(선 70% 이상, 성격마다)")
    s1 = {}
    for persona in PERSONAS:
        mine = [by[persona] for by in by_list.values()]
        agreed = sum(row["how"] == "adopted" for row in mine)
        errors = sum(bool(row["errors"]) for row in mine)
        s1[persona] = agreed / total >= S1_LINE
        by_size = {n: ratio(sum(r["how"] == "adopted" for r in mine if len(r["listed"]) == n),
                            sum(len(r["listed"]) == n for r in mine)) for n in sorted(sizes)}
        print(f"- {persona}: {ratio(agreed, total)} → **{'넘음' if s1[persona] else '못 넘음'}** · 못 읽은 답이 있던 목록 {errors} · "
              f"후보 수별 {by_size}")
    print(f"- **S1: {'넘음' if all(s1.values()) else '못 넘음'}**")

    print("\n## S2 방향")
    pairs = list(by_list.values())
    both = [by for by in pairs if all(by[p]["how"] == "adopted" for p in PERSONAS)]
    threat = [by for by in pairs if differs(by["reckless"]["listed"], "threat")]
    steps = [by for by in pairs if differs(by["reckless"]["listed"], "steps")]
    lower, higher, same = direction(threat, "threat", "cautious", "reckless")
    p_threat = sign_p(lower, higher)
    ok_threat = lower > higher and p_threat < P_LINE
    print(f"- 위협이 갈리는 목록 {len(threat)}개: 신중의 두는 수가 무모보다 위협이 낮음 {lower} / 높음 {higher} / 같음 {same} · "
          f"p {p_threat:.4f} → **{'넘음' if ok_threat else '못 넘음'}**")
    toward, away, level = direction(steps, "steps", "reckless", "cautious")
    p_steps = sign_p(toward, away)
    ok_steps = toward > away and p_steps < P_LINE
    print(f"- (보조) 걸음이 갈리는 목록 {len(steps)}개: 무모의 두는 수가 신중보다 걸음이 적음 {toward} / 많음 {away} / 같음 {level} · "
          f"p {p_steps:.4f} → {'넘음' if ok_steps else '못 넘음'}")
    few = len(threat) < FEW
    s2 = ok_threat or (few and ok_steps)
    print(f"- 위협이 갈리는 목록이 {FEW}개 {'미만이라 보조도 판정에 넣는다' if few else '이상이라 위협만으로 판정한다'}")
    print(f"- **S2: {'넘음' if s2 else '못 넘음'}**")
    for label, group in (("위협", [by for by in both if differs(by["reckless"]["listed"], "threat")]),
                         ("걸음", [by for by in both if differs(by["reckless"]["listed"], "steps")])):
        if label == "위협":
            a, b, c = direction(group, "threat", "cautious", "reckless")
            print(f"- (보고) 두 성격 모두 두 순서가 같았던 목록만 — 위협이 갈리는 {len(group)}개: 신중이 낮음 {a} / 높음 {b} / 같음 {c} · p {sign_p(a, b):.4f}")
        else:
            a, b, c = direction(group, "steps", "reckless", "cautious")
            print(f"- (보고) 두 성격 모두 두 순서가 같았던 목록만 — 걸음이 갈리는 {len(group)}개: 무모가 적음 {a} / 많음 {b} / 같음 {c} · p {sign_p(a, b):.4f}")

    print("\n## S3 보고")
    differ = sum(by["reckless"]["picked"] != by["cautious"]["picked"] for by in pairs)
    print(f"- 두 성격의 두는 수가 다른 목록 {ratio(differ, total)}")
    for persona in PERSONAS:
        mine = [by[persona] for by in pairs]
        asked = sum(len(r["orders"]) for r in mine)
        not_max = sum(r["notMax"] for r in mine)
        ms = [v for r in mine for v in r["ms"]]
        same_rule = sum(r["picked"] == r["rule"] for r in mine)
        own_rule = sum(r["picked"] == r["rule"] for r in mine if r["how"] == "adopted")
        adopted = sum(r["how"] == "adopted" for r in mine)
        low_threat = [r for r in mine if differs(r["listed"], "threat")]
        low_steps = [r for r in mine if differs(r["listed"], "steps")]
        pick_low = lambda rs, f: sum(r["listed"][r["picked"]][f] == min(c[f] for c in r["listed"]) for r in rs)
        print(f"- {persona}: 요청 {asked}(보낸 것 {len(ms)}) · 고른 후보가 자기 최고점이 아닌 답 {ratio(not_max, asked)} · "
              f"요청 지연 중앙 {round(statistics.median(ms)) if ms else '-'} ms · 두는 수가 룰의 선택과 같음 {ratio(same_rule, total)}"
              f"(채택된 것만 {ratio(own_rule, adopted)}) · 위협이 가장 낮은 후보를 둠 {ratio(pick_low(low_threat, 'threat'), len(low_threat))} · "
              f"가장 많이 다가가는 후보를 둠 {ratio(pick_low(low_steps, 'steps'), len(low_steps))} · "
              f"잡힐 수 있는 칸을 둠 {sum(r['listed'][r['picked']]['dies'] for r in mine)}")
    rule_threat = sum(by["reckless"]["listed"][by["reckless"]["rule"]]["threat"] == min(c["threat"] for c in by["reckless"]["listed"]) for by in threat)
    rule_steps = sum(by["reckless"]["listed"][by["reckless"]["rule"]]["steps"] == min(c["steps"] for c in by["reckless"]["listed"]) for by in steps)
    print(f"- 견줄 값 — 룰의 선택: 위협이 가장 낮은 후보 {ratio(rule_threat, len(threat))} · 가장 많이 다가가는 후보 {ratio(rule_steps, len(steps))}")
    print(f"\n**4B와 지금 지시문으로 간다(S1과 S2를 둘 다 넘음): {'예' if all(s1.values()) and s2 else '아니오'}**")
    return 0


def main(argv: list[str]) -> int:
    sys.stdout.reconfigure(encoding="utf-8")
    if len(argv) == 3 and argv[0] in ("collect", "run"):
        lists = collect(int(argv[1]))
        out = Path(argv[2])
        write_lists(lists, out)
        sizes = Counter(item["screen"].count('"id":"c') for item in lists)
        print(f"목록 {len(lists)}개(화면 후보 수별 {dict(sorted(sizes.items()))}) · 요청 {4 * len(lists)}개가 된다", flush=True)
        if argv[0] == "run":
            ask(lists, out)
        return 0
    if len(argv) == 2 and argv[0] == "report":
        return report(Path(argv[1]))
    print(__doc__)
    return 2


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
