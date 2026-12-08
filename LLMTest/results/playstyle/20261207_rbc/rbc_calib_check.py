"""c1의 표적 보정을 맞춘 방법 점검(진단. 값을 고치지 않는다).

c1은 병종마다 (실제로 잃은 체력 몫의 평균) ÷ (어림의 평균)을 **모든** 유닛에서 냈다. 닿는 상대가 없던 유닛(어림 0)도
플레이어가 턴 안에서 길을 열거나 처치 연쇄로 맞기 때문에, 그 몫이 닿는 칸의 보정으로 넘어가 보정이 부풀 수 있다.
c1과 같은 판(초기값의 tac, 씨앗 113)을 다시 돌려, 닿는 상대가 있던 유닛만으로 낸 비율과 나란히 본다.

사용(LLMTest에서): python results/playstyle/20261207_rbc/rbc_calib_check.py
"""
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")

from sim import tac_ai  # noqa: E402
from sim.assets import Category, GameAssets  # noqa: E402
from sim.run import DEFAULT_STAGES  # noqa: E402
import rbc_calib  # noqa: E402

# c1을 돌릴 때의 값(계획 TP-16의 초기값)
tac_ai.TARGET_BIAS = {Category.CANNON: 180, Category.RIDER: 125, Category.HEAVY: 70, Category.MAIN: 70}
tac_ai.KILL_CHANCE, tac_ai.KILL_CHANCE_LOW, tac_ai.TOGETHER_CHANCE = 50, 5, 50
tac_ai.BASE_ROW = {"loss": 100, "next_turn": 50, "together": 100, "step": 100, "main_target": 150, "hq_threat": 130}


def main():
    assets = GameAssets()
    samples = []
    for stage in DEFAULT_STAGES:
        for player in ("rush", "plan8:c1"):
            samples += rbc_calib.play(assets.stage(stage), assets, "tac", player, 113)
    print(f"# c1과 같은 판(초기값의 tac, 씨앗 113, 30판), 적 턴 끝의 적 유닛 {len(samples)}개")
    print("\n| 병종 | 유닛 | 닿는 상대가 있던 유닛 | 모든 유닛: 실제 ÷ 어림(c1의 방법) | 닿는 유닛만: 실제 ÷ 어림 | 닿지 않던 유닛이 잃은 체력 몫 |")
    print("|---|---|---|---|---|---|")
    for category, label in rbc_calib.KINDS.items():
        rows = [s for s in samples if s["kind"] is category]
        hit = [s for s in rows if s["reach"] > 0]
        free = [s for s in rows if s["reach"] == 0]
        whole = statistics.fmean(r["actual"] for r in rows) / statistics.fmean(r["raw"] for r in rows)
        near = statistics.fmean(r["actual"] for r in hit) / statistics.fmean(r["raw"] for r in hit) if hit else float("nan")
        away = statistics.fmean(r["actual"] for r in free) if free else float("nan")
        print(f"| {label} | {len(rows)} | {len(hit)} | {whole:.2f} | {near:.2f} | {away:.3f} |")


if __name__ == "__main__":
    main()
