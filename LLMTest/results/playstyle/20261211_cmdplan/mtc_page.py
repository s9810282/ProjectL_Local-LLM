"""MT-c 눈 점검 페이지(J5): 계획을 쓰는 9B와 기준 tac의 처음 다섯 적 턴을 이름을 가리고 나란히 그린다.

판은 재기 전에 정했다(문서 §8): P22 · P24 · P30 · P34 × 상대 plan8:c1 × 씨앗 141.
이름(가 · 나)은 스테이지마다 정해진 난수로 섞는다. 답은 <출력 폴더>/answer_key.json에만 적고 페이지에는 싣지 않는다.
명령 · 노리는 상대 · 설정 이름 · 승패도 싣지 않는다(실으면 어느 쪽인지 드러난다).

사용(LLMTest에서): python results/playstyle/20261211_cmdplan/mtc_page.py <9B 판 접두> <기준 판 접두> <출력 폴더> [씨앗]
"""
import hashlib
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))

from mta_page import PLAYER, RBE, STAGES, between, look, rbe, swap  # noqa: E402

TURNS = 5
SIDES = (("plan", "tac-plan-llm"), ("base", "tac"))

HEADER = """<header class="gutter top">
  <h1>어느 쪽이 여러 턴에 걸친 전술로 보입니까</h1>
  <p class="lead">같은 판에서 출발한 두 적 편입니다. 한쪽은 세 턴짜리 계획을 적으며 싸우고, 다른 쪽은 계획 없이 그때그때 고릅니다. <strong>어느 쪽이 계획을 쓰는 쪽인지는 가렸고, 스테이지마다 자리를 섞었습니다.</strong></p>
  <ol class="ask">
    <li><b>스테이지마다 하나를 골라 주세요</b><span>가, 나, 또는 가를 수 없음. 억지로 고르지 않으셔도 됩니다.</span></li>
    <li><b>볼 것은 적 턴 사이의 이어짐입니다</b><span>예를 들어 한 상대를 몇 턴에 걸쳐 쫓아 잡고 다음 상대로 넘어가는지. 한 턴 안에서 잘 치는지는 물음이 아닙니다.</span></li>
    <li><b>다 고르시면 위쪽 줄의 "답 복사"를 눌러 대화에 붙여 주세요</b><span>직접 적으셔도 됩니다. 예: P22 가, P24 나, P30 가를 수 없음, P34 가</span></li>
  </ol>
  <ul class="how">
    <li>그림은 적 턴이 끝난 모습입니다. 빨간 화살표는 그 턴의 이동, 점선은 공격입니다. 아래 목록의 줄에 마우스를 올리거나 누르면 그 행동만 남습니다.</li>
    <li>두 쪽이 똑같이 둔 턴이 있을 수 있습니다. 그림이 잘못된 것이 아닙니다. 그런 판은 "가를 수 없음"을 고르시면 됩니다.</li>
    <li>판 넷과 처음 다섯 적 턴은 재기 전에 정했습니다. 승패는 답에 영향을 줄 수 있어 싣지 않았습니다. 궁금하시면 답하신 뒤에 보여 드립니다.</li>
  </ul>
"""

STYLE = """
.choose{display:flex;flex-wrap:wrap;gap:8px;align-items:center}
.choose .q{font-weight:600;font-size:15px;margin-right:6px}
.choose button{min-height:44px;padding:6px 18px;border:1px solid var(--line);border-radius:8px;background:var(--surface);font-weight:600;font-size:15px;cursor:pointer}
.choose button:hover{border-color:var(--muted)}
.choose button[aria-pressed="true"]{background:var(--accent);color:var(--accent-ink);border-color:var(--accent)}
.answers{margin-left:auto;display:flex;flex-wrap:wrap;align-items:center;gap:8px;font-size:13px;color:var(--muted)}
.answers b{color:var(--ink);font-weight:600}
@media (prefers-reduced-motion: reduce)"""

SCRIPT = """  const CHOICES = ['가', '나', '가를 수 없음'];
  const picked = {};
  const summary = document.getElementById('answer-text'), copy = document.getElementById('answer-copy');
  const answerText = () => DATA.map(stage => `${stage.stage} ${picked[stage.stage] || '아직'}`).join(', ');
  const refresh = () => { summary.textContent = answerText(); };
  function chooser(stage) {
    const box = el('div', { class: 'choose', role: 'group', 'aria-label': stage.stage + ' 답' }, el('span', { class: 'q', text: stage.stage + ': 여러 턴에 걸친 전술로 보이는 쪽은' }));
    CHOICES.forEach(choice => {
      const button = el('button', { type: 'button', 'aria-pressed': 'false', text: choice });
      button.addEventListener('click', () => {
        picked[stage.stage] = picked[stage.stage] === choice ? undefined : choice;
        box.querySelectorAll('button').forEach(other => other.setAttribute('aria-pressed', String(other.textContent === picked[stage.stage])));
        refresh();
      });
      box.append(button);
    });
    return box;
  }
  copy.addEventListener('click', () => {
    navigator.clipboard.writeText(answerText()).then(() => { copy.textContent = '복사했습니다'; }, () => { copy.textContent = '복사가 막혔습니다. 글자를 직접 옮겨 주세요'; });
    setTimeout(() => { copy.textContent = '답 복사'; }, 2500);
  });

  const main = document.getElementById('stages');"""


def find(prefix: str, stage: str, enemy: str, seed: int) -> Path:
    root = look.RESULTS
    folders = [root / prefix] if (root / prefix).is_dir() else [p for p in sorted(root.glob(prefix + "_g*")) if p.is_dir()]
    name = f"{stage}__{enemy}__{PLAYER.replace(':', '-')}__{seed}.json"
    found = [folder / "battles" / name for folder in folders if (folder / "battles" / name).exists()]
    if len(found) != 1:
        raise SystemExit(f"{prefix}에서 {name} 기록이 {len(found)}개입니다(하나여야 함)")
    return found[0]


def main() -> None:
    prefixes = {"plan": sys.argv[1], "base": sys.argv[2]}
    out, seed = Path(sys.argv[3]), int(sys.argv[4]) if len(sys.argv) > 4 else 141
    data, key = [], {}
    for short in STAGES:
        stage, first, made = "Combat_LD_" + short, None, {}
        for side, enemy in SIDES:
            _, turns = look.enemy_turns(find(prefixes[side], stage, enemy, seed), TURNS)
            first = first or turns[0][1]
            if rbe.board(turns[0][1]) != rbe.board(first):
                raise SystemExit(f"{short}: 첫 적 턴 시작 판이 다릅니다")
            made[side] = [{"round": round_, **rbe.board(end), "actions": rbe.actions(start, segment)} for round_, start, end, segment in turns]
        flip = int(hashlib.sha256(f"mtc|{stage}|{seed}".encode()).hexdigest(), 16) % 2
        order = ("base", "plan") if flip else ("plan", "base")
        key[short] = dict(zip(("가", "나"), order))
        definition = first.board.stage
        data.append({"stage": short, "player": PLAYER, "seed": seed, "w": definition.width, "h": definition.height,
                     "terrain": [[p.cell[0], p.cell[1], p.terrain.kind.name] for p in definition.terrain],
                     "first": rbe.board(first),
                     "groups": [{"columns": [{"label": label, "turns": made[side]} for label, side in key[short].items()]}]})

    page = (RBE / "rbe_page_template.html").read_bytes().decode("utf-8")
    page = between(page, "<title>", "<link rel", """<title>여러 턴 전술 눈 점검</title>
<meta name="claude:search" content="턴제 전투 시뮬레이터의 두 적 AI를 이름을 가리고 나란히 그린 눈 점검 페이지입니다. 스테이지 넷의 처음 다섯 적 턴을 격자 판 위의 이동 화살표와 공격 점선으로 보이고, 어느 쪽이 여러 턴에 걸친 전술로 보이는지를 스테이지마다 골라 답을 복사합니다.">
""")
    page = between(page, "/* 배치: ", ":root{", "/* 배치: 맨 위에 물음. 그 아래 스테이지마다 구역 하나, 구역 안에 두 열(가 · 나)이 나란히 서고 열마다 적 턴 1~5 그림, 끝에 답을 고르는 단추가 놓인다. 어느 쪽이 무엇인지는 싣지 않는다. */\n")
    page = between(page, '<header class="gutter top">', '  <ul class="legend"', HEADER)
    page = swap(page, "\n@media (prefers-reduced-motion: reduce)", STYLE)
    page = swap(page, "@media (min-width:1100px){.cols{grid-template-columns:repeat(var(--n,3),minmax(0,1fr))}}", "")
    page = swap(page, "grid-row:span 9;", "grid-row:span 11;")
    page = swap(page, "const TURNS = 4;", f"const TURNS = {TURNS};")
    page = swap(page, '      <button type="button" data-cols="1" aria-pressed="false">1</button>\n    </div>\n',
                '      <button type="button" data-cols="1" aria-pressed="false">1</button>\n    </div>\n'
                '    <div class="answers"><span>답: <b id="answer-text"></b></span><button type="button" id="answer-copy">답 복사</button></div>\n')
    page = swap(page, "  const main = document.getElementById('stages');", SCRIPT)
    page = between(page, "            el('span', { class: 'col-sub', text: column.sub }),", "        for (let index = 0;", "            null));\n")
    page = swap(page, "${stage.stage} ${group.name} ${column.label} 적 턴", "${stage.stage} ${column.label} 적 턴")
    page = swap(page, "        el('header', { class: 'group-head' }, el('h3', { text: group.name }), el('p', { text: group.note })), cols));", "        cols, chooser(stage)));")
    page = swap(page, "        stage.note ? el('p', { class: 'picked', text: stage.note }) : null),\n", "        null),\n")
    page = swap(page, "    jumpButton(stage.stage, id);\n  });\n", "    jumpButton(stage.stage, id);\n  });\n  refresh();\n")
    text = json.dumps({"stages": data}, ensure_ascii=False, separators=(",", ":"))
    for word in ('"tac', "tac:", "plan:llm", "outcome", "</script"):
        assert word not in text, word
    out.mkdir(parents=True, exist_ok=False)
    (out / "index.html").write_bytes(swap(page, "__DATA__", text).encode("utf-8"))
    (out / "answer_key.json").write_bytes((json.dumps(key, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))
    print("만듦:", out, "· 턴 수", {item["stage"]: [len(c["turns"]) for c in item["groups"][0]["columns"]] for item in data})


if __name__ == "__main__":
    main()
