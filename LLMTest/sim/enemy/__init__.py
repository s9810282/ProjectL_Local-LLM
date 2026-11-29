"""적 정책. 이름으로 만든다: make_enemy_policy("greedy")."""

from __future__ import annotations

from ..game_ai import GameAIPolicy
from ..planner import planner_from_name
from ..targeting import Side
from .greedy import GreedyEnemyPolicy

ENEMY_POLICIES = {
    "greedy": GreedyEnemyPolicy,
    "game": lambda: GameAIPolicy("asset"),            # 지금 게임 AI(20649fe65), 조정 에셋 값. 손잡이는 game_from_name
    "game-default": lambda: GameAIPolicy("codeDefault"),
}


def game_from_name(name: str) -> GameAIPolicy:
    """game[:g0][:s0], game-default[:g0][:s0]. g0 = 정밀 평가 막기(P2) 끔, s0 = 자폭 위치 항(P1) 끔
    (게임 AI 복제 갱신 설계 docs/2026-11-29-game-ai-replica-update-design.md). game:g0:s0 = 2026-11-29 전 복제."""
    base, *options = name.split(":")
    profiles = {"game": "asset", "game-default": "codeDefault"}
    if base not in profiles or len(set(options)) != len(options) or any(o not in ("g0", "s0") for o in options):
        raise ValueError(f"모르는 게임 AI 이름: {name} (game[:g0][:s0], game-default[:g0][:s0])")
    return GameAIPolicy(profiles[base], precise_gate="g0" not in options, self_destruct="s0" not in options)


def make_enemy_policy(name: str):
    """greedy, game[:g0][:s0], game-default, plan{K}[:f겁][:o기회][:r다시 매김][:d빔 다양성](턴 계획 AI, 예: plan4:f0.8:o0.3, plan4:r0, plan4:d1)."""
    if name in ENEMY_POLICIES:
        return ENEMY_POLICIES[name]()
    if name.split(":")[0] in ("game", "game-default"):
        return game_from_name(name)
    if name.startswith("plan"):
        return planner_from_name(Side.ENEMY, name)
    raise ValueError(f"모르는 적 정책: {name} (있는 것: {', '.join(ENEMY_POLICIES)}, game:g0·game:s0, plan1·plan4·plan8)")
