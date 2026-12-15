"""가장 아깝게 떨어진 LLM 각본 셋(걸린 선이 하나뿐인 l03, l28, l35)의 판 그림. 사용자가 보겠다고 한 참고이고 판정(G4)이 아니다.

판 고르는 법(그림을 보기 전에 정함, 2026-12-15 18:55): 상대 plan8:c1, 판정용 씨앗 151, 스테이지 번호 순서로 각본이 끝까지 간 첫 두 판.
상대와 씨앗은 G4의 규칙(설계 §10.7), 두 판씩은 G0 페이지의 규칙이다. 둘이 안 되면 시작된 판으로 채운다.
판을 다시 돌려 그리는 코드와 화면 틀은 G0 페이지(20261215_pba)의 것을 불러 쓰고, 글만 바꾼다.

사용(LLMTest에서): python results/playstyle/20261215_pbc/near_page/build.py
  이 폴더에 index.html(자료를 안에 넣은 것), publish/(게시용 두 파일), picked.txt를 쓴다.
"""
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
PBC, PBA = HERE.parent, HERE.parents[1] / "20261215_pba"
sys.path[:0] = [str(Path.cwd()), str(PBA)]
sys.stdout.reconfigure(encoding="utf-8")

import page_build as page  # noqa: E402

page.SEED = 151
NAMES = ("l03", "l28", "l35")
# LLM이 영어로 적은 aim을 옮긴 것. 원문도 함께 싣는다
SAID = {"l03": "가운데 길목을 차지해 플레이어를 한곳으로 몰아넣고, 안전을 내주는 대신 전장을 쥐어 상대 중장을 잡는다.",
        "l28": "상대가 우리 앞줄을 치느라 턴을 쓰게 해 전진을 늦추고, 그동안 뒤의 유닛이 대열을 가다듬어 결정적인 반격에 나선다.",
        "l35": "상대의 약한 포병을 앞줄로 끌어내 우리 중장 앞에 세우고, 함께 쏘아 무너뜨린다. (원문은 글자 수에서 잘림)"}
# overlap.txt에서: 360판 가운데 기준 룰과 적의 수가 모두 같은 판
SAME = {"l03": 172, "l28": 95, "l35": 135}
MORE = {"l28": " 아래의 P22 판은 l03의 P22 판과 한 수도 다르지 않습니다. 적은 말은 달라도 둔 것은 같은 판입니다."}
WHY = {"D1": ("칠 수 있는데 안 친 비율", "선은 0.15까지"), "D3": ("칠 수 없을 때 다가간 비율", "선은 0.75부터")}


def read(path) -> dict:
    return json.loads(Path(path).read_text(encoding="utf-8"))


def template() -> str:
    text = (PBA / "page_template.html").read_bytes().decode("utf-8")

    def swap(start: str, end: str, new: str) -> None:
        nonlocal text
        assert text.count(start) == 1, start
        a = text.index(start)
        b = text.index(end, a) + len(end)
        text = text[:a] + new + text[b:]

    swap("<title>손", "</title>", "<title>아깝게 떨어진 각본 셋</title>")
    swap('<meta name="claude:search"', '">', '<meta name="claude:search" content="턴제 전투 시뮬레이터에서 적 편이 LLM이 쓴 작전 각본을 둔 판을 적 턴마다 그린 참고 페이지입니다. '
         '체에서 선 하나에만 걸려 떨어진 각본 셋을 두 판씩 격자 판 그림으로 옆으로 넘겨 보며, LLM이 적은 노리는 바와 턴마다 둔 명령, 이동 화살표, 공격 점선을 나란히 봅니다.">')
    swap("<h1>", "</h1>", "<h1>가장 아깝게 떨어진 LLM 각본 셋</h1>")
    swap('<p class="lead">', "</p>", '<p class="lead">9B가 쓴 각본 40개는 모두 체에서 떨어졌습니다. 이 셋은 그 가운데 <strong>걸린 선이 하나뿐인 것</strong>입니다. '
         '각본마다 두 판을 보고, <strong>LLM이 적은 노리는 바가 움직임에서 읽히는지</strong> 봐 주세요. 명령마다 이렇게 둡니다.</p>')
    swap('<div class="notes">', "</div>", """<div class="notes">
    <p>그림은 적 턴이 끝난 모습입니다. 판은 그림을 보기 전에 정한 법으로 골랐습니다: 상대 plan8:c1, 씨앗 151, 스테이지를 번호 순서로 보아 각본이 끝까지 간 첫 두 판. 잘 보이는 판을 고른 것이 아닙니다.</p>
    <p>이것은 참고이고 판정이 아닙니다. 남은 각본이 없어 눈 점검(G4)은 "재지 못함"으로 적었고, 여기서 주시는 답으로 그것을 바꾸지 않습니다.</p>
    <p>"기준 룰"이라고 적힌 턴은 맞는 각본이 없어 원래의 룰이 둔 턴입니다. 메인 직군을 잡을 수 있으면 어느 명령이든 그 수를 둡니다.</p>
  </div>""")
    swap('    <li><span class="pill guard">', "</li>\n", "")  # 이 셋은 본진 지키기를 쓰지 않는다
    swap("  const FACT = {", "};", "  const FACT = { canAttack: '칠 수 있는 유닛', unitsThatCanAct: '행동할 수 있는 유닛', frontToRear: '앞뒤로 벌어진 걸음', inPlayersReach: '상대가 닿는 유닛', "
         "canStepOutOfReach: '한 번에 빠져나올 수 있는 유닛', playersThatCanReachHeadquarters: '본진에 닿는 상대', distance: '양쪽의 가장 가까운 걸음', round: '라운드', "
         "ownUnits: '살아 있는 우리 유닛', playerUnits: '살아 있는 상대', ownHpPercent: '우리 체력 %', playerHpPercent: '상대 체력 %' };")
    swap("  const TITLE = {", "};", "  const TITLE = {};")
    swap("  const ASK = {", "};", "  const ASK = {};")
    old = '<p class="ask">${esc(ASK[d.book] || \'\')}</p>'
    assert text.count(old) == 1
    text = text.replace(old, '<p class="ask">LLM이 적은 노리는 바: ${esc(d.said)}</p><p class="notes" lang="en">${esc(d.aim)}</p><p class="notes">${esc(d.result)}</p>')
    assert "fetch('pba_data.json')" in text
    text = text.replace("fetch('pba_data.json')", "fetch('near_data.json')")
    assert text.count("__DATA__") == 1 and "\r" not in text
    return text


def main() -> None:
    stamp, found_main = (PBC / "stamp.txt").read_text(encoding="utf-8").strip(), read(PBC / "main_l.json")
    records, lines = [], []
    for name in NAMES:
        book, value = page.load_book(PBC / "llm" / f"{name}.json"), found_main[name]
        assert len(value["f1_failed"]) == 1, "걸린 선이 하나가 아니다"
        found = []
        for folder in sorted(page.SIM.glob(f"{stamp}_{name}_g*")):
            for path in (folder / "battles").glob(f"*__{page.PLAYER.replace(':', '-')}__{page.SEED}.json"):
                play = read(path)["record"]["planner"]["enemy"]["play"]
                if play["started"]:
                    found.append((play["done"] == 0, path.name, folder, path))
        picked = sorted(sorted(found, key=lambda item: item[:2])[:2], key=lambda item: item[1])
        battles = []
        for _, _, folder, path in picked:
            fight, stage = page.battle(folder, path), read(path)["record"]["stage"]
            rows = [json.loads(line) for line in (folder / "tac_play.jsonl").read_text(encoding="utf-8").splitlines()]
            facts = {row["round"]: row["facts"] for row in rows if (row["stage"], row["player"], row["seed"]) == (stage, page.PLAYER, page.SEED)}
            for turn in fight["turns"]:
                turn["facts"] = {**facts[turn["round"]], "round": turn["round"]}
            battles.append(fight)
        line = value["f1_failed"][0]
        records.append({"book": name, "aim": book["aim"], "said": SAID[name],
                        "result": f"360판에서 적이 {value['wins']}번 이겼습니다(복제 156번, 기준 룰 182번). 걸린 선은 \"{WHY[line][0]}\" {value['natural'][line]:.3f}이고 {WHY[line][1]}입니다. 360판 가운데 {SAME[name]}판은 기준 룰과 한 수도 다르지 않습니다." + MORE.get(name, ""),
                        "plays": [{"when": play["when"], "plan": [page.order_text(step) for step in play["plan"]]} for play in book["plays"]], "battles": battles})
        lines.append(f"{name}: " + " | ".join(f"{b['stage']} {b['outcome']} {b['rounds']}라운드 · 명령 " + " ".join((t["order"] or "-").replace(" ", "") for t in b["turns"]) for b in battles)
                     + f" (시작된 판 {len(found)}/15, 끝까지 간 판 {sum(not item[0] for item in found)})")
    print("\n".join(lines))
    text = json.dumps(records, ensure_ascii=False, separators=(",", ":")) + "\n"
    assert "</" not in text and "<!--" not in text
    html, publish = template(), HERE / "publish"
    publish.mkdir(exist_ok=True)
    (HERE / "picked.txt").write_bytes(("\n".join(lines) + "\n").encode("utf-8"))
    (HERE / "index.html").write_bytes(html.replace("__DATA__", text).encode("utf-8"))
    (publish / "index.html").write_bytes(html.replace("__DATA__", "").encode("utf-8"))
    (publish / "near_data.json").write_bytes(text.encode("utf-8"))
    print("바이트", (HERE / "index.html").stat().st_size)


if __name__ == "__main__":
    main()
