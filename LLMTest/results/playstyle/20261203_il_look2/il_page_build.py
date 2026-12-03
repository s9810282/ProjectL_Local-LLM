"""의도 층 실증 그림 페이지를 만든다: 판 그림 자료(il_page_data.py의 출력) + 판정 요약 → 틀(il_page_template.html)의 __DATA__.
판정 요약의 숫자는 판정 도구(sim.playstyle_compare.judge_prototype)에서 바로 읽는다(손으로 옮기지 않는다).
사용(LLMTest에서): python results/playstyle/20261203_il_look2/il_page_build.py <판 그림 JSON> <출력 HTML>
"""
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

from sim.playstyle_compare import broken, distinct_keys, judge_prototype, load, pooled  # noqa: E402

HERE = Path(__file__).resolve().parent
P = Path("results/playstyle")
RUNS = (("모으기 최대 2턴(씨앗 0~7)", "20261202_ev_base", "20261202_ev_j1u1", "20261203_il_rush"),
        ("모으기 최대 1턴(씨앗 8~15)", "20261202_ev_base8", "20261202_ev_j1u18", "20261203_il2_rushe1"))


def value(rows, name):
    return pooled([rows[k] for k in distinct_keys(list(rows), rows)], name)


def win(rows):
    return broken(rows, distinct_keys(list(rows), rows))[2]


def missed(items):
    return ", ".join(f"{label} {v:.3f}" for label, v in items)


def lines(label, base, weights, rush):
    """한 측정의 판정 요약 줄: P1·P3·P4·P2·세기의 (넘었나, 값 글)."""
    result = judge_prototype(base, rush)
    p1, p3, p4 = result["p1"], result["p3"], result["p4"]
    toward, away, _, p = p1["clusters"]
    parts = [f"적이 한 번도 공격하지 않은 판 {p4['never']}"]
    for item in p4["lines"]:
        name = {"D2": "제자리", "D6": "공격 없는 왕복"}[item["name"]]
        parts.append(f"{name} {item['value']:.3f}" + (f"(못 미친 판: {missed(item['missed'])})" if item["missed"] else ""))
    return result, {
        "P1": (p1["ok"], f"{label}: 기준 {value(base, 'B7'):.3f} → {p1['new']['value']:.3f} · 묶음 {toward} 대 {away}"
                         f"(p {'< 0.001' if p < 0.001 else format(p, '.3f')}) · {p1['new']['met']}/{p1['new']['total']}판"),
        "P3": (result["p3_ok"], f"{label}: " + " · ".join(f"{i['value']:.3f}({i['met']}/{i['total']}판)" for i in p3)),
        "P4": (p4["ok"], f"{label}: " + " · ".join(parts)),
        "P2": (None, f"{label}: " + " · ".join(f"{i['name']} 기준 {value(base, i['name']):.3f} → {i['value']:.3f}"
                                               f"({'성격 쪽' if i['toward'] else '뚜렷하지 않음'})" for i in result["p2"])),
        "세기": (None, f"{label}: 기준 {win(base):.3f} · 가중치 {win(weights):.3f} · 의도 층 {win(rush):.3f}"),
    }


measured = [lines(label, load(P / b_), load(P / w_), load(P / r_)) for label, b_, w_, r_ in RUNS]
RULES = {"P1": ("P1 때를 맞추나", "돌입 파도 B7이 기준보다 묶음째로 오르고, 전체 0.60 이상, 15판 중 12판 이상"),
         "P3": ("P3 돌입 중에는 자연스러운가", "돌입 턴만 센 값: 칠 수 있는데 안 침 0.35 이하, 칠 수 없을 때 접근 0.75 이상(판 모두)"),
         "P4": ("P4 멈추지 않나", "제자리 0.10 미만, 공격 없는 왕복 0.25 이하(판 모두), 시간 초과 0.10 이하, 적이 한 번도 공격하지 않은 판 0"),
         "P2": ("P2 모이나", "뭉침 B1(작을수록 뭉침), 홀로 앞섬 B2(작을수록 좋음)"),
         "세기": ("세기", "적 승률(같은 판은 하나로)")}
verdict = []
for key, (label, rule) in RULES.items():
    oks = [m[1][key][0] for m in measured]
    if oks[0] is None:
        mark, state = "보고만", "info"
    elif all(oks):
        mark, state = "두 번 모두 넘음", "pass"
    elif not any(oks):
        mark, state = "두 번 모두 걸림", "fail"
    else:
        mark, state = "한 번만 넘음", "fail"
    verdict.append({"label": label, "mark": mark, "state": state, "rule": rule,
                    "value": measured[0][1][key][1], "value2": measured[1][1][key][1]})
proven = [m[0]["proven"] for m in measured]
overall = ("판정: " + ("실증됨." if all(proven) else "두 번 모두 아님." if not any(proven) else "한 번만 실증됨.")
           + " 실증됨 = P1 + P3 + P4입니다. 때는 맞췄지만(P1·P3), 모으는 턴에 치지 않는 동안 플레이어가 먼저 끝낸 판이 있어 P4에 걸렸습니다.")
stages = json.loads(Path(sys.argv[1]).read_bytes().decode("utf-8"))
data = json.dumps({"overall": overall, "verdict": verdict, "stages": stages}, ensure_ascii=False, separators=(",", ":"))
assert "</script" not in data
template = (HERE / "il_page_template.html").read_bytes().decode("utf-8")
assert template.count("__DATA__") == 1
Path(sys.argv[2]).write_bytes(template.replace("__DATA__", data).encode("utf-8"))
sys.stdout.reconfigure(encoding="utf-8")
print(overall)
for item in verdict:
    print(" ", item["label"], "|", item["mark"], "|", item["value"], "||", item["value2"])
print("바이트", Path(sys.argv[2]).stat().st_size)
