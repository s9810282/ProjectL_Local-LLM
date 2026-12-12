"""MT-a 어휘 눈 점검 페이지를 만든다. 문서 docs/2026-12-11-commander-multi-turn-plan-design.md §8 · §12.2.

판 그림의 자료 꼴과 그리는 코드는 RB-e 페이지의 것(results/playstyle/20261208_rbe/)을 그대로 읽어 쓴다.
판 P22 · P24 · P30 · P34 × 상대 plan8:c1 × 씨앗 139, 처음 네 적 턴(그림을 보기 전에 정함). 열은 기준과 정해 둔 계획 둘이다.

사용(LLMTest에서): python results/playstyle/20261211_cmdplan/mta_page.py <판 기록 폴더 이름> <출력 HTML>
"""
import importlib.util
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim import look  # noqa: E402

RBE = Path("results/playstyle/20261208_rbe")
spec = importlib.util.spec_from_file_location("rbe_page_data", RBE / "rbe_page_data.py")
rbe = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rbe)

STAGES, PLAYER, SEED, TURNS = ("P22", "P24", "P30", "P34"), "plan8:c1", 139, 4
KIND = {"main": ("MAIN", "메인"), "rider": ("RIDER", "기병"), "heavy": ("HEAVY", "중장"), "cannon": ("CANNON", "포병")}
TITLE = "정해 둔 계획 눈 점검"
STEP_TEXT = {"wait": "자리 지키기"}        # 상대를 노리지 않는 명령
COLUMNS = (("기준", "계획 없음. 유닛마다 지금 판만 보고 고른다", "tac"),
           ("계획 가", "포병 → 포병 → 메인 → 메인", "tac:plan:fix:P4-P4-P1"),
           ("계획 나", "자리 지키기 → 메인 → 메인 → 메인", "tac:plan:fix:wait-P1"))


def orders(folder: Path) -> dict:
    """(스테이지, 적 이름, 라운드) → 그 턴의 명령(그림에 적을 꼴)."""
    found = {}
    for line in (folder / "tac_plan.jsonl").read_text(encoding="utf-8").splitlines():
        row = json.loads(line)
        step = row["step"]
        kinds = {item["id"]: item["kind"] for item in row["targets"]}
        order = {"wait": True, "text": STEP_TEXT[step]} if step in STEP_TEXT else None
        if step is not None and step not in STEP_TEXT:
            cat, name = KIND[kinds[step]]
            order = {"wait": False, "text": f"{name} 노리기", "cat": cat}
        found[(row["stage"], row["enemy"].removeprefix("enemy-"), row["round"])] = order
    return found


def collect(folder: Path) -> list[dict]:
    ordered = orders(folder)
    data = []
    for short in STAGES:
        stage, first, made = "Combat_LD_" + short, None, []
        for label, sub, enemy in COLUMNS:
            path = folder / "battles" / f"{stage}__{enemy.replace(':', '-')}__{PLAYER.replace(':', '-')}__{SEED}.json"
            record, turns = look.enemy_turns(path, TURNS)
            first = first or turns[0][1]
            if rbe.board(turns[0][1]) != rbe.board(first):
                raise SystemExit(f"{short} {label}: 첫 적 턴 시작 판이 다릅니다")
            rows = []
            for round_, start, end, segment in turns:
                order = ordered.get((stage, enemy, round_))
                if order and not order["wait"]:
                    order = {**order, "id": next(u.uid for u in start.units.values()
                                                 if u.side.value == "player" and u.defn.category.name == order["cat"])}
                rows.append({"round": round_, **rbe.board(end), "actions": rbe.actions(start, segment), "order": order})
            made.append({"label": label, "sub": sub, "enemy": enemy, "outcome": record["outcome"], "rounds": record["rounds"], "turns": rows})
        definition = first.board.stage
        data.append({"stage": short, "player": PLAYER, "seed": SEED, "w": definition.width, "h": definition.height,
                     "terrain": [[p.cell[0], p.cell[1], p.terrain.kind.name] for p in definition.terrain],
                     "first": rbe.board(first), "groups": [{"columns": made}]})
    return data


def swap(text: str, old: str, new: str) -> str:
    assert text.count(old) == 1, (text.count(old), old[:80])
    return text.replace(old, new)


def between(text: str, start: str, end: str, new: str) -> str:
    """start부터 end 앞까지를 new로 바꾼다."""
    assert text.count(start) == 1, start
    head, rest = text.split(start, 1)
    assert end in rest, end
    return head + new + rest[rest.index(end):]


HEADER = """<header class="gutter top">
  <h1>정해 둔 계획이 판에서 보이는가</h1>
  <p class="lead">적 편에게 여러 턴짜리 계획을 미리 정해 주고 그대로 두게 했습니다. LLM은 쓰지 않았습니다. <strong>이 명령들이 눈에 보이지 않으면, LLM이 계획을 잘 이어 가도 보일 수 없습니다.</strong> 그래서 LLM에게 묻기 전에 먼저 봅니다.</p>
  <ol class="ask">
    <li><b>계획 가: 포병을 먼저 노리다가 셋째 적 턴부터 메인으로 가는 것이 보입니까</b><span>노리는 유닛에 노란 테두리를 둘렀습니다. 칠 수 없는 턴에는 그쪽으로 다가가는지를 봐 주세요.</span></li>
    <li><b>계획 나: 첫 적 턴에 자리를 지키고 둘째 적 턴부터 메인으로 가는 것이 보입니까</b><span>후퇴나 멍하니 선 것처럼 보이면 그렇게 말씀해 주세요.</span></li>
    <li><b>기준과 다르게 보입니까</b><span>기준은 계획 없이 유닛마다 고릅니다. 기준도 여러 턴 전술처럼 보이는 판이 있으면 어느 판인지 알려 주세요.</span></li>
  </ol>
  <ul class="how">
    <li>그림은 적 턴이 끝난 모습입니다. 빨간 화살표는 그 턴의 이동, 점선은 공격입니다. 아래 목록의 줄에 마우스를 올리거나 누르면 그 행동만 남습니다.</li>
    <li>"노리기"는 그 상대를 칠 수 있는 유닛은 모두 치고, 못 치는 유닛은 그쪽으로 간다는 뜻입니다. 못 치는 유닛이 다른 상대를 칠 수 있으면 칩니다.</li>
    <li>네 판과 두 계획은 그림을 보기 전에 정했습니다. 세 열은 같은 판에서 출발합니다. 승패는 이 점검의 물음이 아닙니다.</li>
  </ul>
"""


def main() -> None:
    folder, out = Path("results/sim") / sys.argv[1], Path(sys.argv[2])
    data = collect(folder)
    page = (RBE / "rbe_page_template.html").read_bytes().decode("utf-8")
    page = between(page, "<title>", "<link rel", f"""<title>{TITLE}</title>
<meta name="claude:search" content="턴제 전투 시뮬레이터에서 적 편에게 여러 턴짜리 계획을 정해 주고 둔 판을, 계획이 없는 판과 나란히 그린 눈 점검 페이지입니다. 스테이지 넷의 처음 네 적 턴을 격자 판 위의 이동 화살표와 공격 점선으로 보이고, 턴마다의 명령과 노리는 유닛을 표시합니다.">
""")
    page = between(page, "/* 배치: ", ":root{", "/* 배치: 맨 위에 눈으로 볼 질문 셋. 그 아래 스테이지마다 구역 하나, 구역 안에 세 열(기준 · 계획 가 · 계획 나)이 나란히 서고 열마다 적 턴 1~4 그림이 놓인다. */\n")
    page = between(page, '<header class="gutter top">', '  <ul class="legend"', HEADER)
    page = swap(page, '<li class="sep" aria-hidden="true"></li>\n    <li><svg class="board" viewBox="0 0 10 10" width="18" height="18"><rect class="wall"',
                '<li><svg class="board" viewBox="0 0 12 12" width="24" height="24"><g class="unit p"><rect class="body" x="2.4" y="2.4" width="7.2" height="7.2" rx="1.4"/></g><circle class="main-ring" cx="6" cy="6" r="5.2"/></svg>이번 턴에 노리는 유닛</li>\n'
                '    <li class="sep" aria-hidden="true"></li>\n    <li><svg class="board" viewBox="0 0 10 10" width="18" height="18"><rect class="wall"')
    page = between(page, "  function phaseLine(phase) {", "  function chip(", """  function orderLine(order) {
    const line = el('p', { class: 'phase' });
    if (!order) line.append(el('span', { text: '명령 없음' }));
    else line.append(el('span', { text: '이번 턴의 명령' }), el('span', { class: 'pill ' + (order.wait ? 'gather' : 'rush'), text: order.text }));
    return line;
  }

""")
    page = swap(page, "svg = drawBoard(stage, turn, turn.actions, `${stage.stage} ${group.name} ${column.label} 적 턴 ${index + 1} 끝`, null);",
                "order = turn.order, svg = drawBoard(stage, turn, turn.actions, `${stage.stage} ${column.label} 적 턴 ${index + 1} 끝`, order && !order.wait ? { phase: 'rush', main: { id: order.id } } : null);")
    page = swap(page, "el('span', { text: `${turn.round}라운드 끝` })), svg),", "el('span', { text: `${turn.round}라운드 끝` })), orderLine(order), svg),")
    page = swap(page, "        el('header', { class: 'group-head' }, el('h3', { text: group.name }), el('p', { text: group.note })), cols));", "        cols));")
    page = swap(page, "        stage.note ? el('p', { class: 'picked', text: stage.note }) : null),\n", "        null),\n")
    text = json.dumps({"stages": data}, ensure_ascii=False, separators=(",", ":"))
    assert "</script" not in text
    out.write_bytes(swap(page, "__DATA__", text).encode("utf-8"))
    for stage in data:
        print(stage["stage"], [(c["label"], c["outcome"], c["rounds"], [t["order"] and t["order"]["text"] for t in c["turns"]]) for c in stage["groups"][0]["columns"]])
    print("바이트", out.stat().st_size)


if __name__ == "__main__":
    main()
