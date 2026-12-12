"""MT-c 둘째 페이지: 가린 눈 점검의 답을 받은 뒤, 같은 판에 9B가 턴마다 적은 계획과 까닭을 붙여 다시 보인다(문서 §8, §12.6).

판과 그림은 가린 페이지와 같다. 왼쪽 열이 계획을 쓰는 9B, 오른쪽 열이 기준 tac이다.
9B의 문장은 영어로 받았고(실행기에서 한글이 깨진다) 아래 AIMS는 그것을 옮긴 것이다. 원문은 페이지에서 문장에 마우스를 올리면 보인다.

사용(LLMTest에서): python results/playstyle/20261211_cmdplan/mtc_open_page.py <9B 판 접두> <기준 판 접두> <출력 HTML>
"""
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))

from mta_page import PLAYER, RBE, STAGES, between, look, rbe, swap  # noqa: E402
from mtc_page import SIDES, STYLE, find  # noqa: E402

TURNS, SEED = 5, 141
NAME = {"P1": "메인", "P2": "기병", "P3": "중장", "P4": "포병", "hold": "대열 좁히기"}
CAT = {"P1": "MAIN", "P2": "RIDER", "P3": "HEAVY", "P4": "CANNON"}
# (스테이지, 라운드) → 두 순서의 문장을 옮긴 것. 두 답이 이번 턴부터 갈린 턴만 둘 다 싣는다
AIMS = {
    ("P22", 1): ["중장에게 거리를 좁히고, 나머지를 막아 서면서 메인에게 화력을 모을 준비를 한다."],
    ("P22", 2): ["중장을 없애 플레이어의 압박을 줄인 다음, 메인에게 화력을 모아 이긴다."],
    ("P22", 3): ["남은 플레이어 유닛을 없애, 다음 턴에 메인과 목표물을 칠 길을 연다."],
    ("P22", 4): ["기병을 없애 길을 열고, 다음 턴들에 메인에게 화력을 모은다."],
    ("P22", 5): ["다음 두 턴 안에 메인을 없애 승리를 굳힌다."],
    ("P24", 1): ["가까이 다가가 포병과 중장을 없애고, 다음 턴을 위해 전선을 굳힌다."],
    ("P24", 2): ["포병을 없애 플레이어의 전진을 막은 다음, 밀고 나가 메인을 위협하고 본진을 부순다."],
    ("P24", 3): ["체력이 적은 포병을 없애 플레이어의 화력을 줄이고, 다음 턴에 메인을 취약한 자리로 몬다."],
    ("P24", 4): ["중장에게 화력을 모아 없앤 다음, 두 턴 안에 메인으로 옮겨 이긴다.", "메인과 중장에게 다가가 싸우고, 화력을 모아 메인을 없애고 본진을 부순다."],
    ("P24", 5): ["기병을 없애 플레이어의 압박을 줄인 다음, 나아가 메인을 위협하고 본진을 부순다."],
    ("P30", 1): ["중장과 포병을 없애 플레이어의 화력을 줄인 다음, 기병을 노려 메인으로 가는 길을 연다."],
    ("P30", 2): ["기병과 포병을 없애 메인으로 가는 길을 연 다음, 메인에게 화력을 모아 이긴다.", "포병과 기병을 없애 플레이어의 화력을 줄인 다음, 중장을 노려 메인과 본진으로 가는 길을 연다."],
    ("P30", 3): ["체력이 적은 플레이어 유닛 둘을 곧바로 없애 위협을 줄이고, 다음 국면을 위해 판을 굳힌다.", "중장과 기병을 없애 길을 열고, 다음 턴들에 메인에게 화력을 모은다."],
    ("P30", 4): ["포병 둘을 앞으로 보내 거리를 좁히고, 메인이 본진에 닿기 전에 화력을 모아 없앤다."],
    ("P30", 5): ["메인이 본진에 닿기 전에, 거리를 좁혀 다음 두 턴 안에 없앤다."],
    ("P34", 1): ["가까이 다가가 기병을 없애 플레이어의 기동력과 위협을 줄인다.", "가까이 다가가 포병과 중장을 없애, 메인과 싸우기 전에 위협을 줄인다."],
    ("P34", 2): ["기병과 포병을 없애 플레이어의 위협을 줄인 다음, 메인에게 화력을 모아 이긴다."],
    ("P34", 3): ["플레이어가 본진에 닿기 전에 메인과 중장을 없애 이긴다."],
    ("P34", 4): ["플레이어가 본진에 닿기 전에 포병과 메인을 없애 이긴다."],
    ("P34", 5): ["모든 유닛을 앞으로 보내 거리를 좁히고, 플레이어가 본진에 닿기 전에 가장 큰 위협인 메인에게 화력을 모아 없앤다."],
}

HEADER = """<header class="gutter top">
  <h1>9B가 적은 계획과 실제로 둔 수</h1>
  <p class="lead">앞에서 가리고 보신 그 판입니다. 이번에는 <strong>왼쪽이 계획을 쓰는 9B, 오른쪽이 계획 없는 기준</strong>이고, 9B가 턴마다 적은 세 턴짜리 계획과 까닭을 함께 실었습니다.</p>
  <ol class="ask">
    <li><b>적힌 계획을 먼저 읽고 그림을 봐 주세요</b><span>스테이지마다 맨 위에 다섯 턴의 계획이 있습니다. 그림에서는 이번 턴에 노리는 유닛에 노란 테두리를 둘렀습니다.</span></li>
    <li><b>무슨 전략인지 알고 보니 여러 턴 전술로 보입니까</b><span>계획을 이어 가는 것으로 보이는지, 턴마다 새로 고르는 것으로 보이는지 골라 주세요.</span></li>
    <li><b>다 고르시면 "답 복사"를 눌러 대화에 붙여 주세요</b><span>유닛이 적힌 명령대로 움직이지 않는 곳이 보이면 함께 적어 주세요.</span></li>
  </ol>
  <ul class="how">
    <li>계획은 "이번 턴 → 다음 턴 → 그다음 턴"에 노릴 상대입니다. 물음표는 상대를 적는 순서를 바꿔 두 번 물었을 때 답이 갈린 칸입니다.</li>
    <li>"앞서 적어 둔 것"은 앞 턴의 계획이 이번 턴에 하기로 한 일입니다. "적어 둔 대로"면 계획이 이어진 것이고, "바꿈"이면 새로 고른 것입니다.</li>
    <li>이번 턴의 명령부터 두 답이 갈리면 그 턴은 기준 룰로 둡니다.</li>
    <li>까닭은 9B가 영어로 쓴 문장을 옮긴 것입니다. 문장에 마우스를 올리면 원문이 보입니다. "본진을 부순다"처럼 9B가 목표를 잘못 말한 곳도 그대로 옮겼습니다(본진은 적 자신의 것입니다).</li>
  </ul>
"""

MORE = STYLE.replace("\n@media (prefers-reduced-motion: reduce)", "") + """
.plans{display:flex;flex-direction:column;border-top:2px solid var(--accent)}
.plans li{display:grid;grid-template-columns:5em minmax(0,15em) minmax(0,13em) minmax(0,1fr);gap:4px 16px;padding:10px 0;border-bottom:1px solid var(--line);align-items:baseline}
.plans .when{font-weight:600}
.plans .steps{font-weight:600}
.plans .steps i{font-style:normal;font-weight:400;color:var(--muted)}
.plans .was{font-size:13.5px;color:var(--muted)}
.plans .was b{font-weight:600;color:var(--ink)}
.plans .was b.same{color:var(--accent)}
.plans .was b.new{color:var(--warn)}
.plans .why{font-size:14px;line-height:1.6}
.plans .why span{display:block}
.rest{font-size:14px;color:var(--muted)}
@media (max-width:760px){.plans li{grid-template-columns:minmax(0,1fr)}}
@media (prefers-reduced-motion: reduce)"""


def status(row: dict) -> dict:
    """앞서 적어 둔 것과 이번 턴의 명령을 견준 말."""
    said = row["forecast"]
    alive = {t["id"] for t in row["targets"]} | {"hold"}
    text = NAME.get(said) if said else None
    if said is not None and said not in alive:
        return {"said": text, "state": "그 상대가 이미 쓰러짐", "mark": ""}
    if row["step"] is None:
        return {"said": text, "state": "두 답이 갈려 기준 룰로 둠", "mark": ""}
    if said is None:
        return {"said": None, "state": "첫 턴" if row["turn"] == 0 else "적어 둔 것이 없음(앞 턴의 두 답이 갈림)", "mark": ""}
    return {"said": text, "state": "적어 둔 대로" if said == row["step"] else "바꿈", "mark": "same" if said == row["step"] else "new"}


def runs(steps: list[str | None]) -> str:
    """이어진 같은 명령을 한 번만 적는다."""
    out = []
    for step in steps:
        name = NAME[step] if step else "갈림"
        if not out or out[-1] != name:
            out.append(name)
    return " → ".join(out)


def main() -> None:
    prefixes, out = {"plan": sys.argv[1], "base": sys.argv[2]}, Path(sys.argv[3])
    data = []
    for short in STAGES:
        stage, columns, first = "Combat_LD_" + short, [], None
        folder = find(prefixes["plan"], stage, SIDES[0][1], SEED).parents[1]
        rows = [row for row in map(json.loads, (folder / "tac_plan.jsonl").read_text(encoding="utf-8").splitlines())
                if (row["stage"], row["player"], row["seed"]) == (stage, PLAYER, SEED)]
        by_round = {row["round"]: row for row in rows}
        pictures = {}
        for side, enemy in SIDES:
            record, turns = look.enemy_turns(find(prefixes[side], stage, enemy, SEED), TURNS)
            first = first or turns[0][1]
            made = []
            for round_, start, end, segment in turns:
                order = None
                row = by_round[round_] if side == "plan" else None
                if row is not None and row["step"] in CAT:
                    order = {"text": f"{NAME[row['step']]} 노리기", "id": next(
                        u.uid for u in start.units.values() if u.side.value == "player" and u.defn.category.name == CAT[row["step"]]),
                        **status(row)}
                elif row is not None:
                    order = {"text": "두 답이 갈림: 기준 룰로 둠", "id": None, "said": None, "state": "", "mark": ""}
                made.append({"round": round_, **rbe.board(end), "actions": rbe.actions(start, segment), "order": order})
            pictures[side] = [{k: v for k, v in turn.items() if k != "order"} for turn in made]
            columns.append({"label": "계획을 쓰는 9B" if side == "plan" else "기준(계획 없음)", "outcome": record["outcome"],
                            "rounds": record["rounds"], "turns": made})
        same = sum(a == b for a, b in zip(pictures["plan"], pictures["base"]))
        lead = next((i for i, (a, b) in enumerate(zip(pictures["plan"], pictures["base"])) if a != b), TURNS)
        note = ("다섯 적 턴 모두 두 쪽이 한 수도 다르지 않게 뒀습니다." if same == TURNS else
                f"처음 {lead}개 적 턴은 두 쪽이 똑같이 뒀습니다." if lead else "첫 적 턴부터 두 쪽이 다르게 뒀습니다.")
        plans = []
        for row in rows[:TURNS]:
            full = len(row["plan"])
            said = AIMS[(short, row["round"])]
            assert len(said) == (2 if row["step"] is None else 1), (short, row["round"])
            answers = [[NAME[s] for s in pick] for pick in row["picks"]] if row["step"] is None else None
            plans.append({"turn": row["turn"] + 1, "plan": [NAME[s] for s in row["plan"]] + ["?"] * (3 - full), "answers": answers,
                          **status(row), "why": said, "raw": row["aims"][:len(said)]})
        definition = first.board.stage
        data.append({"stage": short, "player": PLAYER, "seed": SEED, "w": definition.width, "h": definition.height,
                     "terrain": [[p.cell[0], p.cell[1], p.terrain.kind.name] for p in definition.terrain], "first": rbe.board(first),
                     "note": note, "plans": plans, "rest": f"적 턴 6부터 끝({rows[-1]['turn'] + 1}턴)까지의 명령: {runs([r['step'] for r in rows[TURNS:]])}" if len(rows) > TURNS else "",
                     "groups": [{"columns": columns}]})

    page = (RBE / "rbe_page_template.html").read_bytes().decode("utf-8")
    page = between(page, "<title>", "<link rel", """<title>9B가 적은 계획과 실제 수</title>
<meta name="claude:search" content="로컬 LLM 9B가 턴제 전투에서 적 턴마다 적은 세 턴짜리 계획과 까닭을, 실제로 둔 수의 판 그림과 나란히 보이는 페이지입니다. 스테이지 넷의 처음 다섯 적 턴마다 적은 계획, 앞서 적어 둔 것을 지켰는지, 노리는 유닛을 표시하고 계획 없는 기준과 견줍니다.">
""")
    page = between(page, "/* 배치: ", ":root{", "/* 배치: 맨 위에 물음. 그 아래 스테이지마다 다섯 턴의 계획 줄, 그다음 두 열(9B · 기준)의 적 턴 1~5 그림, 끝에 답을 고르는 단추. */\n")
    page = between(page, '<header class="gutter top">', '  <ul class="legend"', HEADER)
    page = swap(page, "\n@media (prefers-reduced-motion: reduce)", MORE)
    page = swap(page, "@media (min-width:1100px){.cols{grid-template-columns:repeat(var(--n,3),minmax(0,1fr))}}", "")
    page = swap(page, "grid-row:span 9;", "grid-row:span 11;")
    page = swap(page, "const TURNS = 4;", f"const TURNS = {TURNS};")
    page = swap(page, '<li class="sep" aria-hidden="true"></li>\n    <li><svg class="board" viewBox="0 0 10 10" width="18" height="18"><rect class="wall"',
                '<li><svg class="board" viewBox="0 0 12 12" width="24" height="24"><g class="unit p"><rect class="body" x="2.4" y="2.4" width="7.2" height="7.2" rx="1.4"/></g><circle class="main-ring" cx="6" cy="6" r="5.2"/></svg>이번 턴에 노리는 유닛</li>\n'
                '    <li class="sep" aria-hidden="true"></li>\n    <li><svg class="board" viewBox="0 0 10 10" width="18" height="18"><rect class="wall"')
    page = swap(page, '      <button type="button" data-cols="1" aria-pressed="false">1</button>\n    </div>\n',
                '      <button type="button" data-cols="1" aria-pressed="false">1</button>\n    </div>\n'
                '    <div class="answers"><span>답: <b id="answer-text"></b></span><button type="button" id="answer-copy">답 복사</button></div>\n')
    from mtc_page import SCRIPT
    script = swap(SCRIPT, "['가', '나', '가를 수 없음']", "['이어지는 전술', '턴마다 새로 고름', '모르겠음']")
    script = swap(script, "stage.stage + ': 여러 턴에 걸친 전술로 보이는 쪽은'", "stage.stage + ': 계획을 알고 보니'")
    script = swap(script, "  const main = document.getElementById('stages');", """  function planRows(stage) {
    const list = el('ol', { class: 'plans', 'aria-label': stage.stage + '에서 9B가 적은 계획' });
    stage.plans.forEach(row => {
      const steps = el('span', { class: 'steps' });
      if (row.answers) row.answers.forEach((answer, index) => steps.append(el('i', { text: (index ? ' / ' : '') + answer.join(' → ') })));
      else row.plan.forEach((name, index) => steps.append(index ? el('i', { text: ' → ' + name }) : name));
      const was = el('span', { class: 'was' });
      if (row.said) was.append('앞서 적어 둔 것: ' + row.said + ' · ');
      was.append(el('b', { class: row.mark, text: row.state }));
      const why = el('span', { class: 'why' });
      row.why.forEach((text, index) => why.append(el('span', { text, title: row.raw[index] })));
      list.append(el('li', {}, el('span', { class: 'when', text: '적 턴 ' + row.turn }), steps, was, why));
    });
    return el('div', {}, list, stage.rest ? el('p', { class: 'rest', text: stage.rest }) : null);
  }
  function orderLine(order) {
    const line = el('p', { class: 'phase' });
    if (!order) { line.append(el('span', { text: '명령 없음' })); return line; }
    line.append(el('span', { class: 'pill ' + (order.id == null ? 'gather' : 'rush'), text: order.text }));
    if (order.state) line.append(el('span', { text: order.state }));
    return line;
  }

  const main = document.getElementById('stages');""")
    page = swap(page, "  const main = document.getElementById('stages');", script)
    page = between(page, "            el('span', { class: 'col-sub', text: column.sub }),", "            el('span', { class: 'col-end'", "")
    page = swap(page, "svg = drawBoard(stage, turn, turn.actions, `${stage.stage} ${group.name} ${column.label} 적 턴 ${index + 1} 끝`, null);",
                "order = turn.order, svg = drawBoard(stage, turn, turn.actions, `${stage.stage} ${column.label} 적 턴 ${index + 1} 끝`, order && order.id != null ? { phase: 'rush', main: { id: order.id } } : null);")
    page = swap(page, "el('span', { text: `${turn.round}라운드 끝` })), svg),", "el('span', { text: `${turn.round}라운드 끝` })), orderLine(order), svg),")
    page = swap(page, "        el('header', { class: 'group-head' }, el('h3', { text: group.name }), el('p', { text: group.note })), cols));", "        planRows(stage), cols, chooser(stage)));")
    page = swap(page, "    jumpButton(stage.stage, id);\n  });\n", "    jumpButton(stage.stage, id);\n  });\n  refresh();\n")
    text = json.dumps({"stages": data}, ensure_ascii=False, separators=(",", ":"))
    assert "</script" not in text
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_bytes(swap(page, "__DATA__", text).encode("utf-8"))
    for item in data:
        print(item["stage"], item["note"], "|", [(p["plan"], p["state"]) for p in item["plans"]], "|", item["rest"])


if __name__ == "__main__":
    main()
