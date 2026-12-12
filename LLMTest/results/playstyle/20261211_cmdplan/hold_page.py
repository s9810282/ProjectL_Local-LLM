"""MT-a의 둘째 눈 점검 페이지: 자리 지키기를 "대열 좁히기"로 고친 것. 문서 docs/2026-12-11-commander-multi-turn-plan-design.md §12.3.

첫 페이지(mta_page.py)와 같은 판 · 같은 그림이고 열만 다르다: 기준, 앞의 제자리, 새 대열 좁히기.

사용(LLMTest에서): python results/playstyle/20261211_cmdplan/hold_page.py <판 기록 폴더 이름> <출력 HTML>
"""
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))

import mta_page  # noqa: E402

mta_page.COLUMNS = (("기준", "계획 없음. 유닛마다 지금 판만 보고 고른다", "tac"),
                    ("새 것: 대열 좁히기", "대열 좁히기 → 메인 → 메인 → 메인", "tac:plan:fix:hold-P1"),
                    ("앞의 것: 제자리", "제자리 → 메인 → 메인 → 메인", "tac:plan:fix:wait-P1"))
mta_page.TITLE = "대열 좁히기 눈 점검"
mta_page.STEP_TEXT = {"wait": "제자리", "hold": "대열 좁히기"}
mta_page.HEADER = """<header class="gutter top">
  <h1>자리 지키기를 대열 좁히기로</h1>
  <p class="lead">앞 점검에서 자리 지키기가 너무 제자리라고 하셔서 고쳤습니다. <strong>앞줄은 더 나가지 않고 버티고, 뒤와 옆의 유닛이 그쪽으로 붙습니다.</strong> 상대에게서 멀어지는 이동은 하지 않습니다. 판과 씨앗은 앞 점검과 같습니다.</p>
  <ol class="ask">
    <li><b>적 턴 1에서 유닛들이 서로 모이는 것이 보입니까</b><span>가운데 열(새 것)의 첫 그림입니다. 오른쪽 열(앞의 것)과 견줘 주세요.</span></li>
    <li><b>모인 뒤 적 턴 2부터 메인으로 가는 것이 한 흐름으로 보입니까</b><span>한 턴 모으고 들어가는 두 턴짜리 전술로 읽히는지 봐 주세요.</span></li>
    <li><b>기준과 다르게 보입니까</b><span>기준도 첫 턴에 움직입니다. 기준은 앞으로 나가고, 새 것은 앞줄에서 멈추고 모입니다.</span></li>
  </ol>
  <ul class="how">
    <li>그림은 적 턴이 끝난 모습입니다. 빨간 화살표는 그 턴의 이동, 점선은 공격입니다. 아래 목록의 줄에 마우스를 올리거나 누르면 그 행동만 남습니다.</li>
    <li>대열 좁히기를 하는 턴에도 그 자리에서 칠 수 있으면 칩니다.</li>
    <li>승패는 이 점검의 물음이 아닙니다.</li>
  </ul>
"""

if __name__ == "__main__":
    mta_page.main()
