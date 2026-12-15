"""룰 AI 정리(docs/2026-12-15-rule-ai-results.md)의 지표와 스테이지별 승수를 저장된 기록에서 다시 센다. 새 판은 두지 않는다.

지표: D1 칠 수 있는데 안 침, D2 제자리, D3 칠 수 없을 때 다가감, K1 한 공격에 둘 이상 함께 맞음, K2 포병이 합으로 잡힐 수 있는 칸에서 턴을 마침.
앞의 측정에서 세어 둔 중간 파일(values/)을 같은 함수(20261215_pbb/sieve.py의 value)로 읽는다. 결과를 본 뒤의 셈이라 참고다.
사용(LLMTest에서): python results/overview/20261215_recount/rule_detail.py  → rule_detail.txt
"""
from collections import defaultdict
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
STYLE = Path("results/playstyle")
sys.path[:0] = [str(Path.cwd()), str(STYLE / "20261215_pbb"), str(HERE)]
sys.stdout.reconfigure(encoding="utf-8")
import sieve  # noqa: E402
from recount import SETS  # noqa: E402
from sim.outcome_compare import load  # noqa: E402

RUNS = [("0~7", "20261207_rbd", "20261202T000516Z_ms_game", "20261207T101937Z_rbd_tac"), ("8~15", "20261207_rbi", "20261207T125058Z_rbi_game", "20261207T172515Z_rbi_tac"),
        ("26~33", "20261210_cmd9bm", "20261210T121300Z_cmd9bm_game", "20261210T121300Z_cmd9bm_tac"),
        ("143~150", "20261215_pbb", "20261215T024458Z_pbb_game", "20261215T024458Z_pbb_tac"), ("151~158", "20261215_pbc", "20261215T045841Z_pbc_game", "20261215T045841Z_pbc_tac")]


def main() -> None:
    lines = ["[지표] 복제 → 새 룰, 묶음마다 360판"]
    for seeds, folder, game, tac in RUNS:
        data = STYLE / folder / "values"
        if not (data / "k_tac.csv").exists() or not (data / "k_game.csv").exists():
            lines.append(f"씨앗 {seeds}: 세어 둔 지표가 없음")
            continue
        found = {}
        for name, pattern in (("game", game), ("tac", tac)):
            run = sieve.rb.Run(name, pattern, data, None)
            assert len(run.outcome) == 360 and run.same["same"] == 360, (seeds, name)
            found[name] = {m: sieve.value(run, m) for m in ("D1", "D2", "D3", "K1", "K2")}
        lines.append(f"씨앗 {seeds}: " + ", ".join(f"{m} {found['game'][m]:.3f} → {found['tac'][m]:.3f}" for m in found["tac"])
                     + f" | 배수 K1 {found['tac']['K1'] / found['game']['K1']:.2f}, K2 {found['tac']['K2'] / found['game']['K2']:.2f}")
    count, split, rounds = defaultdict(lambda: [0, 0, 0]), defaultdict(lambda: [0, 0]), defaultdict(lambda: [0, 0])
    for _, base, rule in SETS:
        for place, pattern in ((0, base), (1, rule)):
            for (stage, _, player), row in load([pattern])[0].items():
                count[stage][place] += row["outcome"] == "enemy_win"
                count[stage][2] += place
                split[stage, player][place] += row["outcome"] == "enemy_win"
                rounds[stage][place] += int(row["rounds"])
    lines.append("\n[스테이지별 적 승] 복제 → 새 룰, 다섯 묶음(스테이지마다 120판)")
    for stage, (a, b, n) in sorted(count.items()):
        assert n == 120
        text = f"{stage.replace('Combat_LD_', '')}: {a} → {b}"
        if b < a:
            text += " | " + ", ".join(f"{player.removeprefix('player-')} {x} → {y}" for (s, player), (x, y) in sorted(split.items()) if s == stage) + f" (상대마다 40판) | 평균 라운드 {rounds[stage][0] / n:.1f} → {rounds[stage][1] / n:.1f}"
        lines.append(text)
    (HERE / "rule_detail.txt").write_bytes(("\n".join(lines) + "\n").encode("utf-8"))
    print("\n".join(lines))


if __name__ == "__main__":
    main()
