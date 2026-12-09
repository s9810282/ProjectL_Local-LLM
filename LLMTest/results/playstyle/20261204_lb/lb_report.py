"""LLM 단계 본 측정의 값(설계 docs/2026-12-04-llm-unit-choice-design.md §4.4의 Q1~Q5, C1~C5). 저장된 기록만 읽는다.

**사용자의 눈 점검(E)을 받은 뒤에만 본 측정 기록에 돌린다**(계획 §0, TP-20). 선과 읽는 법은 설계에 재기 전에 적은 것 그대로다.
사용(LLMTest에서):
  python results/playstyle/20261204_lb/lb_report.py <이름>=<측정 접두>[,<성격 지표 재집계 폴더>] ...
이름: base(복제), rand(범위 안 무작위), t0·t60(룰 무모·신중), reckless·cautious(LLM 무모·신중), pickrand·llm(바닥 없는 무작위·LLM).
  측정 접두 = results/sim 아래 폴더 이름에서 `_g<번호>` 앞까지. 재집계 폴더 = results/playstyle 아래 이름(python -m sim.playstyle의 출력).
  주지 않은 이름의 줄은 건너뛴다.
"""
from collections import Counter
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")

import lb_decisions as dec  # noqa: E402
from sim.outcome_compare import compare as outcome, load as load_outcome  # noqa: E402
from sim.playstyle_compare import NATURAL, absolute, distinct_keys, load as load_style, meets, pooled  # noqa: E402

SIM, STYLE = Path("results/sim"), Path("results/playstyle")
# 자연스러움 선을 읽는 법: 판을 모두 모은 전체 값이 선 안인가(2026-12-04 사용자 결정 Q-F3 = A, 본 측정 전에 확정).
# "모든 스테이지에서"로 읽으면 복제 자신이 선 밖이라(12-02 기록 360판에서도, 계획 §7.3 발견 3) 선으로 쓸 수 없다.
# 스테이지별 값은 복제와 나란히 보고만 한다.
NATURAL_READING = "전체 값"
LABEL = {"base": "복제", "rand": "범위 안 무작위", "t0": "룰 무모", "t60": "룰 신중", "reckless": "LLM 무모",
         "cautious": "LLM 신중", "pickrand": "무작위(바닥 없음)", "llm": "LLM(바닥 없음)"}
P_LINE = 0.05                   # 묶음째로 움직였다 = 그쪽 묶음이 더 많고 p < 0.05
ERROR_LINE, TIMEOUT_LINE = 0.01, 0.10


def records(prefix):
    out = {}
    for folder in sorted(SIM.glob(prefix + "_g*")):
        if folder.is_dir():
            for path in (folder / "battles").glob("*.json"):
                stage, _, player, seed = path.stem.split("__")
                out[(stage, player, int(seed))] = json.loads(path.read_text(encoding="utf-8"))["record"]
    return out


def strength(base_prefix, new_prefix):
    """승패 묶음 비교(나아짐 = 새 쪽이 적에게 낫다). (글, 뚜렷이 약한가)."""
    b, _ = load_outcome([base_prefix + "_g*"])
    n, _ = load_outcome([new_prefix + "_g*"])
    res = outcome(b, n)
    judged = res["verdict"] != "판정 못함"
    weaker = judged and res["cluster_worse"] > res["cluster_better"]
    stronger = judged and res["cluster_better"] > res["cluster_worse"]
    loo = "-" if res["loo_p"] is None else format(res["loo_p"], ".4f")
    text = (f"판정 {res['verdict']} — 묶음 {res['cluster_better']} 대 {res['cluster_worse']}(묶음 {res['clusters']}개), "
            f"묶음째 p {res['cluster_p']:.4f}, 판 하나 뺌 최대 p {loo} → "
            f"**{'뚜렷이 약하다' if weaker else '뚜렷이 세다' if stronger else '뚜렷이 약하지 않다'}**")
    return text, weaker


def num(value, digits=4):
    return "-" if value is None else format(value, f".{digits}f")


def wins(rows):
    count = Counter(r["outcome"] for r in rows.values())
    return f"적 승 {count['enemy_win']} · 플레이어 승 {count['player_win']} · 시간 초과 {count['timeout']} / {len(rows)}"


def moved(result):
    return result["up"] > result["down"] and result["p"] < P_LINE


def character(high, low, field):
    return dec.compare(dec.clusters(dec.distinct(high)), dec.clusters(dec.distinct(low)), field)


def flat(battles):
    own = dec.distinct(battles)
    return [row for key in sorted(own) for row in own[key]]


def main():
    given = {}
    for item in sys.argv[1:]:
        name, _, value = item.partition("=")
        prefix, _, style = value.partition(",")
        if name not in LABEL or not prefix:
            raise SystemExit(__doc__)
        given[name] = (prefix, style or None)
    if "base" not in given:
        raise SystemExit("base(복제의 측정 접두)가 있어야 합니다")
    data = {name: records(prefix) for name, (prefix, _) in given.items()}
    style = {name: load_style(STYLE / folder) for name, (_, folder) in given.items() if folder}
    # 기준(복제)은 새 설정들이 잰 씨앗의 판만 쓴다(12-02 기록은 씨앗 0~7이고 본 측정은 0·1이다).
    seeds = {key[2] for name, rows in data.items() if name != "base" for key in rows}
    if seeds:
        data["base"] = {key: row for key, row in data["base"].items() if key[2] in seeds}
        if "base" in style:
            style["base"] = {key: row for key, row in style["base"].items() if key[1] in seeds}
    decisions = {name: dec.load(prefix) for name, (prefix, _) in given.items()
                 if name != "base" and list(SIM.glob(prefix + "_g*/decisions.jsonl"))}
    for name, rows in data.items():
        print(f"- {LABEL[name]} ({given[name][0]}): {wins(rows)}")
    llm = [name for name in ("reckless", "cautious") if name in given]

    print("\n## Q1 승패: 성격 LLM 설정이 복제보다 뚜렷이 약한가")
    q1 = {}
    for name in llm:
        text, weaker = strength(given["base"][0], given[name][0])
        q1[name] = not weaker
        print(f"- {LABEL[name]}: {text}")

    print("\n## Q2 자연스러움: 칠 수 있는데 안 침 D1 ≤ 0.15, 제자리 D2 < 0.10, 칠 수 없을 때 접근 D3 ≥ 0.75")
    print("읽는 법 둘을 나란히 낸다: 전체 값(판을 모은 값)이 선 안인가 / 스테이지마다 모은 값이 모두 선 안인가.")
    print(f"판정에 쓰는 읽는 법: {NATURAL_READING}(Q-F3). 스테이지별 값은 보고만 한다.")
    q2 = {}
    for name in [n for n in LABEL if n in style]:
        rows = style[name]
        keys = distinct_keys(list(rows), rows)          # 같은 판은 하나로
        parts, whole, every = [], True, True
        for metric, line, strict in NATURAL:
            if line is None:
                continue
            overall = pooled([rows[k] for k in keys], metric)
            met = absolute(rows, keys, metric, line, strict)
            whole &= overall is not None and meets(overall, metric, line, strict)
            every &= met[0] == met[1]
            missed = ", ".join(f"{label} {num(value, 3)}" for label, value in met[2]) or "없음"
            parts.append(f"{metric} 전체 {num(overall, 3)} · 스테이지 {met[0]}/{met[1]}(못 미친 곳: {missed})")
        q2[name] = {"전체 값": whole, "스테이지 모두": every}
        print(f"- {LABEL[name]}: {' / '.join(parts)} → 전체 값 **{'선 안' if whole else '선 밖'}**, "
              f"스테이지 모두 **{'선 안' if every else '선 밖'}**")

    print("\n## Q3 끝까지 두나: 형식 오류·응답 없음으로 복귀한 요청 1% 이하, 시간 초과 판 10% 이하")
    q3 = {}
    for name in [n for n in ("reckless", "cautious", "llm") if n in given]:
        summaries = [r["planner"].get("enemy", {}) for r in data[name].values()]
        asked = sum(s.get("requests", 0) + s.get("cached", 0) for s in summaries)
        errors = Counter()
        for s in summaries:
            errors.update(s.get("errors", {}))
        failed = sum(errors.values())
        timeout = sum(r["outcome"] == "timeout" for r in data[name].values())
        ok = (asked == 0 or failed / asked <= ERROR_LINE) and timeout / len(data[name]) <= TIMEOUT_LINE
        q3[name] = ok
        print(f"- {LABEL[name]}: 요청 {asked}(보낸 것 {sum(s.get('requests', 0) for s in summaries)}, 저장한 답 "
              f"{sum(s.get('cached', 0) for s in summaries)}) · 못 읽은 답 {failed} {dict(errors)}"
              f"{f' = {failed / asked:.4f}' if asked else ''} · 시간 초과 판 {timeout}/{len(data[name])} = "
              f"{timeout / len(data[name]):.3f} → **{'넘음' if ok else '못 넘음'}** · "
              f"LLM 시간 합 {sum(s.get('llm_seconds', 0) for s in summaries):.0f}초")
    if llm:
        for reading in ([NATURAL_READING] if NATURAL_READING else ["전체 값", "스테이지 모두"]):
            kept = all(q1.get(n) and q2.get(n, {}).get(reading) and q3.get(n) for n in llm) and len(llm) == 2
            print(f"- **품질이 지켜진다(성격 LLM 설정 둘이 모두 Q1·Q2·Q3을 넘는다, 자연스러움의 읽는 법: {reading}): "
                  f"{'예' if kept else '아니오'}** — "
                  + ", ".join(f"{LABEL[n]} Q1 {q1.get(n)} Q2 {q2.get(n, {}).get(reading)} Q3 {q3.get(n)}" for n in llm))

    print("\n## Q4 바닥 없는 LLM: 얼마나 떨어지나, 판단을 하고 있나")
    if "llm" in given:
        print(f"- 복제와 견줌: {strength(given['base'][0], given['llm'][0])[0]}")
        if "pickrand" in given:
            print(f"- 무작위(바닥 없음)와 견줌: {strength(given['pickrand'][0], given['llm'][0])[0]}")
    if "pickrand" in given:
        print(f"- 무작위(바닥 없음)를 복제와 견줌: {strength(given['base'][0], given['pickrand'][0])[0]}")
    if "rand" in given:
        print(f"- 범위 안 무작위를 복제와 견줌: {strength(given['base'][0], given['rand'][0])[0]}")

    print("\n## Q5 제 편 맞힘·추락 D5")
    for name in [n for n in LABEL if n in style]:
        rows = style[name]
        keys = distinct_keys(list(rows), rows)
        friendly = sum(r["friendly_fire"].get("enemy", 0) for r in data[name].values())
        print(f"- {LABEL[name]}: D5 {num(pooled([rows[k] for k in keys], 'D5'))} · 적이 제 편에 준 피해 합 {friendly}")

    print("\n## C1·C2 결정 단위의 성격(값은 고른 비율, 견주기는 묶음째)")
    for name in [n for n in LABEL if n in decisions]:
        rows = flat(decisions[name])
        print(f"- {LABEL[name]}: C1 위협이 가장 낮은 후보를 고름 {dec.ratio(*dec.count(rows, 'threat'))} · "
              f"C2 가장 많이 다가가는 후보를 고름 {dec.ratio(*dec.count(rows, 'steps'))}")
    shown = {}
    for title, low_risk, high_risk in (("말로 준 성격(LLM)", "cautious", "reckless"), ("계수로 준 성격(룰, C3)", "t60", "t0")):
        if low_risk in decisions and high_risk in decisions:
            c1 = character(decisions[low_risk], decisions[high_risk], "threat")
            c2 = character(decisions[high_risk], decisions[low_risk], "steps")
            shown[title] = (moved(c1), moved(c2))
            print(dec.compare_text(f"{title} C1: 신중 − 무모", c1) + f" → **{'넘음' if moved(c1) else '못 넘음'}**")
            print(dec.compare_text(f"{title} C2: 무모 − 신중", c2) + f" → **{'넘음' if moved(c2) else '못 넘음'}**")
    if "rand" in decisions:
        seeds = sorted({key[2] for key in decisions["rand"]})
        if len(seeds) >= 2:
            own = dec.distinct(decisions["rand"])
            a, b = dec.clusters(own, {seeds[0]}), dec.clusters(own, {seeds[1]})
            for metric, field in dec.METRICS.items():
                print(dec.compare_text(f"지표 점검 — 범위 안 무작위를 씨앗 {seeds[0]} 대 {seeds[1]}로 나눈 {metric}"
                                       "(차이가 없어야 한다)", dec.compare(a, b, field)))
    if "말로 준 성격(LLM)" in shown:
        print(f"- **도구로 본 것: C1이나 C2 가운데 하나 이상이 넘음 = {any(shown['말로 준 성격(LLM)'])}.** "
              "\"말로 준 성격이 드러난다\"는 눈 점검(E)에서 다르게 보이고 이것이 참일 때다.")

    print("\n## C4 채택률(두 순서의 답이 같아 LLM의 선택을 둔 비율)")
    for name in llm:
        how = Counter()
        for rows in decisions.get(name, {}).values():
            how.update(row["how"] for row in rows)
        asked = how["adopted"] + how["disagree"] + how["error"]
        not_max = sum(r["planner"].get("enemy", {}).get("choiceNotMax", 0) for r in data[name].values())
        print(f"- {LABEL[name]}: 물은 결정 {asked} · 채택 {dec.ratio(how['adopted'], asked)} · 두 순서가 달라 룰 "
              f"{how['disagree']} · 못 읽어 룰 {how['error']} · 묻지 않은 결정(후보 하나) {how['single']} · "
              f"고른 후보가 자기 최고점이 아닌 답 {not_max}")

    print("\n## C5 전투 단위(보고): 노출 C2, 칠 수 없을 때 접근 D3, 교전 뒤 후퇴 B5")
    for name in [n for n in LABEL if n in style]:
        rows = style[name]
        keys = distinct_keys(list(rows), rows)
        print(f"- {LABEL[name]}: " + " · ".join(f"{m} {num(pooled([rows[k] for k in keys], m))}" for m in ("C2", "D3", "B5")))


main()
