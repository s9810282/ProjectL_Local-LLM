"""sim/run.py를 그대로 부르되, 각본 파일을 주어진 폴더에서 읽게 하고 룰의 결정 기록(tac_decisions.jsonl)을 남기지 않는다.

결정 기록은 판 기록보다 크고(판마다 45KB쯤) 거르는 값에 쓰지 않는다. 기록만 끄므로 두는 수는 같다(§10.6에서 확인).
사용(LLMTest에서): python results/playstyle/20261215_pbb/run_books.py <각본 폴더> <run.py의 인자…>
"""
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

from sim import run, tac_ai, tac_play  # noqa: E402

if __name__ == "__main__":
    tac_play.PLAYBOOKS = Path(sys.argv[1]).resolve()
    tac_ai.TacPolicy._record = lambda self, *args, **kwargs: None
    raise SystemExit(run.main(sys.argv[2:]))
