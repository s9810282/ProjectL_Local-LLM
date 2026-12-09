"""RB-e1의 연기 확인(설계 docs/2026-12-08-tac-llm-layer-design.md e1.6): 실행기를 띄워, 진짜 판의 화면에 답이 형식대로 오는지 본다.

측정이 아니다. 승패는 읽지 않는다. 판 P22 × 상대 rush × 씨앗 123 한 판을 무모 · 신중 지시문으로 한 번씩 돌린다.
폭은 100‰로 둔다(정한 값이 아니다. 폭은 RB-e2에서 정한다). 저장한 답은 쓰지도 남기지도 않는다.

사용(LLMTest에서): python results/playstyle/20261208_rbe/e1_smoke.py <출력 폴더(없는 폴더)>
"""
import json
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.assets import GameAssets  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.run import run_battle  # noqa: E402
from sim.tac_llm import picker_from_name  # noqa: E402

STAGE, PLAYER, SEED, DELTA = "Combat_LD_P22", "rush", 123, 100


def main() -> None:
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=False)
    assets = GameAssets()
    for persona in ("reckless", "cautious"):
        policy = picker_from_name(f"tac:band{DELTA}:llm:{persona}", cache=None)
        policy.attach_run(out, STAGE, PLAYER)
        record, _ = run_battle(assets.stage(STAGE), assets, make_player_policy(PLAYER), policy, SEED)
        stats = policy.battle_summary()["picker"]
        rows = [json.loads(line) for line in (out / "tac_llm_requests.jsonl").read_text(encoding="utf-8").splitlines()]
        rows = [row for row in rows if row["enemy"] == policy.name]
        waits = sorted(row["wallMs"] for row in rows if row["wallMs"] is not None)
        sizes = sorted(len(row["aliases"]) for row in rows)
        tokens = sorted(row["tokensEvaluated"] for row in rows if row["tokensEvaluated"] is not None)
        print(f"{policy.name}: 판이 끝남({record.rounds}라운드, 이상 표시 {len(record.anomalies)}), "
              f"고르는 자리 {stats['asked']} · 이기는 수 {stats['win']} · 묶음 하나 {stats['single']} · 물은 결정 {stats['multi']}")
        print(f"  요청 {stats['requests']}개, 못 읽은 답 {sum(stats['errors'].values())}({stats['errors']}), "
              f"채택 {stats['adopted']} · 두 순서 불일치 {stats['disagree']} · 룰과 다른 수 {stats['differ']} · 묶음 잘림 {stats['cut']}")
        if waits:
            print(f"  요청 지연 중앙 {statistics.median(waits):.0f}ms · 최대 {waits[-1]}ms, 화면의 후보 수 중앙 {statistics.median(sizes):.0f} · "
                  f"최대 {sizes[-1]}, 입력 토큰 중앙 {statistics.median(tokens):.0f} · 최대 {tokens[-1]}")
            print(f"  고른 후보가 자기 최고점이 아닌 답 {stats['choiceNotMax']}, 첫 답: {rows[0]['content']}")
        runner = policy.runner
        print(f"  실행기 {runner.identity['runner']} {runner.identity['version']} {runner.identity['backend']}, 모델을 올린 시간 {runner.load_ms}ms")


if __name__ == "__main__":
    main()
