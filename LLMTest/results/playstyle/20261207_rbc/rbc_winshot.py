"""D5 진단 2: 이기는 수(상대 메인을 쓰러뜨리는 공격)를 둘 때 제 편도 맞히는가, 맞히지 않고 이기는 수가 따로 있었는가.

저장된 판 가운데 적이 이긴 판만 같은 정책으로 다시 돌리면서, 이기는 수가 후보에 있던 결정마다 센다.
  고른 수가 제 편을 맞힘 / 그때 제 편을 맞히지 않는 이기는 수가 있었음 / 없었음

사용(LLMTest에서): python results/playstyle/20261207_rbc/rbc_winshot.py <적 이름> <접두> [...]
  접두 = results/sim 아래 폴더 이름의 앞부분(접두_g* 폴더의 battles.csv에서 적이 이긴 판을 읽는다).
"""
import csv
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim import tac_ai  # noqa: E402
from sim.assets import GameAssets  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.rules import resolve_attack  # noqa: E402
from sim.run import run_battle  # noqa: E402

FOUND: list = []
WHERE: dict = {}


def ally_hits(state, unit, option):
    world = state if option.path is None else tac_ai._relocated(state, unit, option.cell)
    me = world.units[unit.uid]
    plan = resolve_attack(world, me, option.attack.aim)
    return [world.units[h.target].defn.name for h in plan.hits if h.kind == "unit" and world.units[h.target].side is unit.side]


def spy(original):
    def decide(self, state, unit, reaches, keep):
        chosen = original(self, state, unit, reaches, keep)
        if chosen.win:
            context = tac_ai._Context(self, state, unit, reaches)
            wins = [o for o in self.options(context) if o.win]
            clean = [o for o in wins if not ally_hits(state, unit, o)]
            FOUND.append({**WHERE, "round": state.round, "unit": unit.defn.name, "hit": ally_hits(state, unit, chosen),
                          "wins": len(wins), "clean": len(clean),
                          "clean_moves": sum(o.path is not None for o in clean)})
        return chosen
    return decide


def main():
    enemy_name, *prefixes = sys.argv[1:]
    tac_ai.TacPolicy._decide = spy(tac_ai.TacPolicy._decide)
    assets = GameAssets()
    battles = 0
    for prefix in prefixes:
        for folder in sorted(Path("results/sim").glob(prefix + "_g*")):
            if not folder.is_dir():
                continue
            with (folder / "battles.csv").open(encoding="utf-8-sig", newline="") as handle:
                for row in csv.DictReader(handle):
                    if row["outcome"] != "enemy_win":
                        continue
                    player = row["player"].removeprefix("player-")
                    WHERE.update(stage=row["stage"], player=player, seed=int(row["seed"]))
                    record, _ = run_battle(assets.stage(row["stage"]), assets, make_player_policy(player),
                                           make_enemy_policy(enemy_name), int(row["seed"]))
                    assert record.outcome == "enemy_win", (row["stage"], player, row["seed"], record.outcome)
                    battles += 1
    dirty = [f for f in FOUND if f["hit"]]
    avoidable = [f for f in dirty if f["clean"]]
    print(f"# 이기는 수와 제 편 맞힘 — {enemy_name}, 적이 이긴 {battles}판, 이기는 수를 둔 결정 {len(FOUND)}개")
    print(f"- 고른 이기는 수가 제 편도 맞힘: {len(dirty)}개")
    print(f"- 그 가운데 제 편을 맞히지 않는 이기는 수가 따로 있던 것: {len(avoidable)}개, 없던 것: {len(dirty) - len(avoidable)}개")
    for f in dirty:
        print(f"  {f['stage']} {f['player']} 씨앗 {f['seed']} {f['round']}라운드 {f['unit']} → 제 편 {f['hit']} · 이기는 수 {f['wins']}개 "
              f"가운데 제 편을 안 맞히는 것 {f['clean']}개(이동이 드는 것 {f['clean_moves']}개)")


if __name__ == "__main__":
    main()
