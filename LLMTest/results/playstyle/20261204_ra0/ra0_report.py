"""가름 실험 RA-0의 값(G1~G5). 설계 docs/2026-12-04-rule-ai-improvement-design.md §4.4. 저장된 기록만 읽는다.

**사용자의 눈 점검(E)을 받은 뒤에만 돌린다**(§4.3). 선과 읽는 법은 설계에 재기 전에 적은 것을 그대로 쓴다.
사용(LLMTest에서): python results/playstyle/20261204_ra0/ra0_report.py <측정 접두(예: 20261204T…Z_ra0)>
"""
import json
from collections import Counter, defaultdict
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.outcome_compare import compare as outcome, flip_p, load as load_outcome  # noqa: E402
from sim.playstyle_compare import distinct_keys, load, pooled  # noqa: E402

SIM, STYLE = Path("results/sim"), Path("results/playstyle")
PREFIX = sys.argv[1]
# (구조, 이름, 기록 무늬, 재집계 폴더)
GAME_BASE = ("복제", "기준", "20261202T000516Z_ms_game", "20261202_ev_game")
PLAN_BASE = ("계획", "기준", "20261202T000516Z_ms_i025vb", "20261202_ev_base")
VARIANTS = [
    (GAME_BASE, ("복제", "무모", f"{PREFIX}_gt0", "20261204_ra0_gt0")),
    (GAME_BASE, ("복제", "신중", f"{PREFIX}_gt60", "20261204_ra0_gt60")),
    (GAME_BASE, ("복제", "유닛 종류 줄", f"{PREFIX}_groles", "20261204_ra0_groles")),
    (PLAN_BASE, ("계획", "무모", f"{PREFIX}_pf0", "20261204_ra0_pf0")),
    (PLAN_BASE, ("계획", "신중", f"{PREFIX}_pf15", "20261204_ra0_pf15")),
]
RATIO_HIGH, RATIO_LOW = 1.5, 2 / 3      # G1의 선(설계 §4.4)
CLUSTER_P = 0.05                         # 묶음째로 움직였다 = 그쪽 묶음이 더 많고 p < 0.05(성격 세팅 계획 TP-10과 같은 방법)


def records(prefix):
    out = {}
    for folder in sorted(SIM.glob(prefix + "_g*")):
        if folder.is_dir():
            for path in (folder / "battles").glob("*.json"):
                stage, _, player, seed = path.stem.split("__")
                out[(stage, player, int(seed))] = json.loads(path.read_text(encoding="utf-8"))
    return out


def first_turns(data):
    """(플레이어 첫 턴의 사건, 첫 적 턴의 사건)."""
    player, enemy, where = [], [], None
    for entry in data["actions"][-1]["log"]:
        if entry["type"] == "turn_begin":
            if entry["side"] == "player" and entry["round"] == 1:
                where = player
            elif entry["side"] == "enemy" and entry["round"] == 1:
                where = enemy
            else:
                break
            continue
        if where is not None:
            where.append(entry)
    return player, enemy


def unit_summary(segment):
    """유닛마다 그 턴의 결정: (도착 칸, (조준, 맞은 유닛들))."""
    out = {}
    for entry in segment:
        if entry["type"] == "move" and entry.get("path"):
            _, attack = out.get(entry["uid"], (None, None))
            out[entry["uid"]] = (tuple(entry["path"][-1]), attack)
        elif entry["type"] in ("attack", "self_destruct"):
            end, _ = out.get(entry["uid"], (None, None))
            targets = tuple(sorted(h["target"] for h in entry.get("hits", []) if h.get("kind", "unit") == "unit"))
            out[entry["uid"]] = (end, (tuple(entry.get("aim") or ()), targets))
    return out


def first_turn_difference(base, new):
    """첫 적 턴의 유닛 결정이 기준과 다른 비율. 플레이어 첫 턴이 같은 판만 센다(시작 판이 같아야 견줄 수 있다)."""
    same_start = [k for k in base if first_turns(base[k])[0] == first_turns(new[k])[0]]
    whole = units = differ = 0
    for key in same_start:
        a, b = unit_summary(first_turns(base[key])[1]), unit_summary(first_turns(new[key])[1])
        whole += a != b
        for uid in set(a) | set(b):
            units += 1
            differ += a.get(uid, (None, None)) != b.get(uid, (None, None))
    return len(same_start), whole, differ, units


def raw_clusters(base, new, keys, name):
    """(판, 상대) 묶음마다 모은 값이 기준보다 오른 묶음 수, 내린 묶음 수, 같은 묶음 수, 부호 뒤집기 정확 검정 p."""
    groups = defaultdict(list)
    for k in keys:
        groups[(k[0], k[2])].append(k)
    signs = []
    for ks in groups.values():
        a, b = pooled([base[k] for k in ks], name), pooled([new[k] for k in ks], name)
        if a is None or b is None:
            continue
        signs.append(1 if b - a > 1e-12 else -1 if b - a < -1e-12 else 0)
    return signs.count(1), signs.count(-1), signs.count(0), flip_p(signs)


def moved(cluster, want):
    """묶음째로 want(+1 오름, −1 내림) 쪽으로 움직였나."""
    up, down, _, p = cluster
    return (up > down if want > 0 else down > up) and p < CLUSTER_P


def metric_line(base, new, name, want=None):
    shared = sorted(set(base) & set(new))
    pair, own_b, own_n = distinct_keys(shared, base, new), distinct_keys(list(base), base), distinct_keys(list(new), new)
    a, b = pooled([base[k] for k in own_b], name), pooled([new[k] for k in own_n], name)
    cluster = raw_clusters(base, new, pair, name)
    up, down, same, p = cluster
    mark = "" if want is None else ("  → 예상 쪽으로 움직임" if moved(cluster, want) else "  → 예상 반대쪽으로 움직임" if moved(cluster, -want) else "  → 묶음째로 움직이지 않음")
    return cluster, f"{name} {a:.4f} → {b:.4f} · 묶음 오름 {up}/내림 {down}/같음 {same} (p {p:.4f}){mark}"


def main():
    data = {spec[2]: records(spec[2]) for spec in {GAME_BASE, PLAN_BASE} | {v for _, v in VARIANTS}}
    style = {spec[3]: load(STYLE / spec[3]) for spec in {GAME_BASE, PLAN_BASE} | {v for _, v in VARIANTS}}
    for prefix, rows in data.items():
        assert len(rows) == 360, (prefix, len(rows))

    print("## G1 첫 적 턴의 유닛 결정이 자기 기준과 다른 비율")
    share = {}
    for base, new in VARIANTS:
        n, whole, differ, units = first_turn_difference(data[base[2]], data[new[2]])
        share[(new[0], new[1])] = differ / units
        print(f"- {new[0]} {new[1]}: 시작 판이 같은 판 {n}/360 · 턴 전체가 다름 {whole}/{n} = {whole / n:.3f} · 유닛 결정이 다름 {differ}/{units} = {differ / units:.3f}")
    ratios = {}
    for kind in ("무모", "신중"):
        a, b = share[("복제", kind)], share[("계획", kind)]
        ratios[kind] = a / b if b else float("inf")
        print(f"- {kind}: 복제 {a:.3f} ÷ 계획 {b:.3f} = {ratios[kind]:.2f}배")
    if all(r >= RATIO_HIGH for r in ratios.values()):
        reading = "유닛별 점수에서 계수가 더 잘 듣는다"
    elif all(r <= RATIO_LOW for r in ratios.values()):
        reading = "계획 AI에서 계수가 더 잘 듣는다(반대)"
    else:
        reading = "가를 수 없다"
    print(f"- **읽기(선 1.5배 이상 / 3분의 2 이하, 무모와 신중 둘 다): {reading}**")

    print("\n## G2 태도 지표가 기준에서 묶음째로 움직였나")
    print("예상 방향(설계 §4.4): 무모는 노출 C2↑·잃은 적 C1t↑, 신중은 그 반대. D3(칠 수 없을 때 접근)과 B5(교전 뒤 후퇴)는 함께 싣는다.")
    shown = {}
    for base, new in VARIANTS:
        if new[1] == "유닛 종류 줄":
            continue
        want = 1 if new[1] == "무모" else -1
        print(f"- {new[0]} {new[1]}")
        ok = []
        for name in ("C2", "C1t"):
            cluster, text = metric_line(style[base[3]], style[new[3]], name, want)
            ok.append(moved(cluster, want))
            print(f"  - {text}")
        for name in ("D3", "B5"):
            print(f"  - {metric_line(style[base[3]], style[new[3]], name)[1]}")
        shown[(new[0], new[1])] = ok
    for kind in ("복제", "계획"):
        both = all(all(shown[(kind, k)]) for k in ("무모", "신중"))
        some = any(any(shown[(kind, k)]) for k in ("무모", "신중"))
        print(f"- **{kind}: {'태도가 지표에 드러난다(무모·신중 모두 C2·C1t가 예상 쪽)' if both else '일부만 예상 쪽으로 움직였다' if some else '드러나지 않는다'}**"
              f" — 무모 C2·C1t {shown[(kind, '무모')]}, 신중 C2·C1t {shown[(kind, '신중')]}")

    print("\n## G3 유닛 종류 줄(game:roles)의 역할 지표")
    base, new = VARIANTS[2]
    results = []
    for name, want in (("A11", 1), ("A12", -1), ("A5", 1)):
        cluster, text = metric_line(style[base[3]], style[new[3]], name, want)
        results.append(moved(cluster, want))
        print(f"- {text}")
    print(f"- **읽기: {'유닛 종류 줄이 역할을 움직인다' if all(results) else '일부만 움직였다' if any(results) else '역할 지표가 묶음째로 움직이지 않았다'}** (A11↑ {results[0]}, A12↓ {results[1]}, A5↑ {results[2]})")

    print("\n## G4 세기: 변형이 자기 기준보다 뚜렷이 약한가(승패 묶음 비교, 나아짐 = 새 쪽이 적에게 낫다)")
    for base, new in VARIANTS:
        b, _ = load_outcome([base[2] + "_g*"])
        n, _ = load_outcome([new[2] + "_g*"])
        res = outcome(b, n)
        wins = lambda rows: Counter(r["record"]["outcome"] for r in rows.values())
        wb, wn = wins(data[base[2]]), wins(data[new[2]])
        weaker = res["verdict"] != "판정 못함" and res["cluster_worse"] > res["cluster_better"]
        stronger = res["verdict"] != "판정 못함" and res["cluster_better"] > res["cluster_worse"]
        print(f"- {new[0]} {new[1]}: 적 승 {wb['enemy_win']} → {wn['enemy_win']} / 360 · 시간 초과 {wb['timeout']} → {wn['timeout']} · "
              f"판정 {res['verdict']} — 묶음 {res['cluster_better']} 대 {res['cluster_worse']}(묶음 {res['clusters']}개), 묶음째 p {res['cluster_p']:.4f}, "
              f"판 하나 뺌 최대 p {'-' if res['loo_p'] is None else format(res['loo_p'], '.4f')}"
              f" → **{'뚜렷이 약하다(하한에 걸림)' if weaker else '뚜렷이 세다' if stronger else '뚜렷이 약하지 않다'}**")

    print("\n## G5 제 편 맞힘·추락 D5")
    for spec in (GAME_BASE, *(v for b, v in VARIANTS if b is GAME_BASE), PLAN_BASE, *(v for b, v in VARIANTS if b is PLAN_BASE)):
        rows = style[spec[3]]
        keys = distinct_keys(list(rows), rows)
        ff = sum(x["record"]["friendly_fire"].get("enemy", 0) for x in data[spec[2]].values())
        print(f"- {spec[0]} {spec[1]}: D5 {pooled([rows[k] for k in keys], 'D5'):.4f} · 적이 제 편에 준 피해 합 {ff}")


main()
