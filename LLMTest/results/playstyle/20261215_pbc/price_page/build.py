"""다름의 값(설계 §6의 함께 보고할 것)을 보이는 페이지를 만든다. price.py를 먼저 돌린다.
사용(LLMTest에서): python results/playstyle/20261215_pbc/price_page/build.py  → price_page/index.html
"""
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
PBC = HERE.parent
PBB = PBC.parent / "20261215_pbb"
sys.path[:0] = [str(Path.cwd()), str(PBC / "g4")]
sys.stdout.reconfigure(encoding="utf-8")
from g4_build import ORDER, say  # noqa: E402

BOOKS = {"L": PBC / "llm", "R": PBC / "rand", "S": PBC / "seen", "H": Path("config/playbooks")}
HAND = {"guard_base": "본진 지키기", "guard_or_lure": "지키거나 유인", "lure_assault": "유인 뒤 돌입", "regroup_assault": "집결 뒤 돌입", "withdraw_regroup": "후퇴 · 집결 · 돌입"}
# LLM의 글을 옮긴 것(원문은 llm/<이름>.json의 aim)
AIMS = {"l01": "고지를 지켜 상대가 빠른 유닛을 낭비하게 만들고, 무거운 유닛으로 주인공을 깎은 뒤 마지막에 돌입한다",
        "l34": "수의 우세로 상대의 약한 포병을 우리 무거운 유닛 뒤에 가두고, 나아가는 대신 지키느라 턴을 쓰게 만든다(뒤는 글자 수에서 잘림)",
        "l36": "판의 중앙을 잡아 상대의 대형을 가르고, 불리한 자리로 몬 뒤 모두 돌입한다"}


def read(path) -> dict:
    return json.loads(Path(path).read_text(encoding="utf-8"))


def main() -> None:
    points = []
    for row in read(PBC / "price.json"):
        book = read(BOOKS[row["group"]] / f"{row['name']}.json")
        points.append({"g": row["group"], "name": row["name"], "label": HAND.get(row["name"], row["name"]), "say": say(book),
                       **{k: row[k] for k in ("wins", "timeouts", "apart", "D1", "D2", "D3", "failed", "orders")}})
    stages = []
    have = [g for g in "LRS" if any(p["g"] == g for p in points)]
    cheap = {g: read(PBC / f"cheap_{g.lower()}.json") for g in have}
    last = {g: read(PBC / f"main_{g.lower()}.json") for g in have}
    last = {g: [f for n, f in found.items() if n not in ("tac", "game")] for g, found in last.items()}
    for title, count in (("각본을 받음", lambda g: 40), ("문법 검사를 지남", lambda g: len(cheap[g])),
                         ("실제로 시작되고 끝까지 감(F3)", lambda g: sum(f["pass"] for f in cheap[g].values())),
                         ("기준 룰과 다르게 둠(F2)", lambda g: sum(f["f2"] for f in last[g])), ("승패와 움직임의 품질을 지킴(F1)", lambda g: sum(f["f1"] for f in last[g]))):
        stages.append([title, {g: count(g) for g in have}])
    aims = []
    for name, text in AIMS.items():
        orders = next(p for p in points if p["name"] == name)["orders"]
        whole = sum(orders.values())
        aims.append([name, text, ", ".join(f"{ORDER[k]} {v / whole:.0%}" for k, v in sorted(orders.items(), key=lambda item: -item[1]) if v / whole >= 0.005)])
    state = ("'무작위 · 실제 값'은 명령은 무작위로 뽑고 조건의 수만 판에 실제로 나온 값에서 뽑은 각본 40개입니다. 참고이고 판정에는 쓰지 않았습니다. 이것도 모두 지난 각본은 0개입니다." if "S" in have else
             "참고 무리 하나(조건의 수를 판에 실제로 나온 값에서 뽑은 무작위 40개)는 아직 돌고 있어 이 그림에 없습니다.")
    data = {"points": points, "stages": stages, "aims": aims, "tac": 182, "game": {"wins": 156}, "state": state}
    text = (HERE / "template.html").read_text(encoding="utf-8").replace("/*DATA*/null", json.dumps(data, ensure_ascii=False, separators=(",", ":")).replace("</", "<\\/"))
    (HERE / "index.html").write_bytes(text.encode("utf-8"))
    print(len(points), "점", {g: sum(p["g"] == g for p in points) for g in "LRSH"}, len(text.encode("utf-8")), "바이트")


if __name__ == "__main__":
    main()
