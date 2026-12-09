"""RB-m1의 연기 확인(설계 docs/2026-12-09-tac-llm-commander-design.md): 실행기를 띄워, 진짜 판의 상황판에 답이 형식대로 오는지 본다.

측정이 아니다. 승패는 읽지 않는다. 판 P22 x 상대 rush x 씨앗 135 한 판을 LLM 지휘관으로 돌린다. 저장한 답은 쓰지도 남기지도 않는다.

사용(LLMTest에서): python results/playstyle/20261209_rbm/m1_smoke.py <출력 폴더(없는 폴더)>
"""
from collections import Counter
import json
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.assets import GameAssets  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.run import run_battle  # noqa: E402
from sim.tac_cmd import commander_from_name  # noqa: E402

STAGE, PLAYER, SEED = "Combat_LD_P22", "rush", 135


def main() -> None:
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=False)
    assets = GameAssets()
    policy = commander_from_name("tac:cmd:llm", cache=None)
    policy.attach_run(out, STAGE, PLAYER)
    record, _ = run_battle(assets.stage(STAGE), assets, make_player_policy(PLAYER), policy, SEED)
    stats = policy.battle_summary()["cmd"]
    turns = [json.loads(line) for line in (out / "tac_cmd.jsonl").read_text(encoding="utf-8").splitlines()]
    asks = [json.loads(line) for line in (out / "tac_cmd_requests.jsonl").read_text(encoding="utf-8").splitlines()]
    waits = sorted(row["wallMs"] for row in asks if row["wallMs"] is not None)
    tokens = sorted(row["tokensEvaluated"] for row in asks if row["tokensEvaluated"] is not None)
    print(f"{policy.name}: 판이 끝남({record.rounds}라운드, 이상 표시 {len(record.anomalies)}), 적 턴 {stats['turns']}")
    print(f"  요청 {stats['requests']}개, 못 읽은 답 {sum(stats['errors'].values())}({stats['errors']}), "
          f"채택 {stats['adopted']} · 두 순서 불일치 {stats['disagree']} · 오류 {stats['error']}")
    print(f"  고른 작전 {dict(Counter(row['doctrine'] for row in turns))}, 턴 사이에 바꾼 횟수 {stats['switches']}")
    print(f"  요청 지연 중앙 {statistics.median(waits):.0f}ms · 최대 {waits[-1]}ms, 입력 토큰 중앙 {statistics.median(tokens):.0f} · 최대 {tokens[-1]}")
    print(f"  화면 글자 길이 {len(asks[0]['user'])}, 첫 화면: {asks[0]['user']}")
    print(f"  첫 답: {asks[0]['content']}")
    print(f"  실행기 {policy.runner.identity['runner']} {policy.runner.identity['version']} {policy.runner.identity['backend']}, "
          f"모델을 올린 시간 {policy.runner.load_ms}ms")


if __name__ == "__main__":
    main()
