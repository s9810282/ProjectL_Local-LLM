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
    """game[:g0][:s0][:t{위협 회피 %}][:roles], game-default[…]. g0 = 정밀 평가 막기(P2) 끔, s0 = 자폭 위치 항(P1) 끔
    (게임 AI 복제 갱신 설계 docs/2026-11-29-game-ai-replica-update-design.md). game:g0:s0 = 2026-11-29 전 복제.
    t·roles는 가름 실험 RA-0용이다(설계 docs/2026-12-04-rule-ai-improvement-design.md §4): t{값} = 위협 회피 %를 그 값으로,
    roles = 유닛 종류 줄(포병 60·중장 0)."""
    base, *options = name.split(":")
    profiles = {"game": "asset", "game-default": "codeDefault"}
    threats = [o for o in options if o[:1] == "t" and o[1:].isdigit()]
    known = [o for o in options if o in ("g0", "s0", "roles")]
    if (base not in profiles or len(set(options)) != len(options) or len(threats) > 1
            or len(threats) + len(known) != len(options)):
        raise ValueError(f"모르는 게임 AI 이름: {name} (game[:g0][:s0][:t위협 회피 %][:roles], game-default[…])")
    return GameAIPolicy(profiles[base], precise_gate="g0" not in options, self_destruct="s0" not in options,
                        threat_percent=int(threats[0][1:]) if threats else None, roles="roles" in options)


def make_enemy_policy(name: str):
    """greedy, game[:g0][:s0], game-default, plan{K}[:f겁][:o기회][:r다시 매김][:d빔 다양성](턴 계획 AI, 예: plan4:f0.8:o0.3, plan4:r0, plan4:d1),
    band<Δ>:rand·band<Δ>:t0·band<Δ>:t60·band<Δ>:llm:reckless·band<Δ>:llm:cautious·pick:rand·llm(고르는 이, sim/llm_policy.py)."""
    if name in ENEMY_POLICIES:
        return ENEMY_POLICIES[name]()
    if name.split(":")[0] in ("game", "game-default"):
        return game_from_name(name)
    if name.startswith("plan"):
        return planner_from_name(Side.ENEMY, name)
    if name == "tac" or name.startswith("tac:"):
        # 새로 짠 룰(병종 수준, 설계 docs/2026-12-06-rule-ai-rebuild-design.md, 계획 TP-1). 다른 정책의 실행이
        # 이 코드를 읽지 않도록 여기서 가져온다. tac[:reckless|:cautious][:c0][:k0][:p0][:l·g·m·s·t<값>]
        from ..tac_ai import tac_from_name
        return tac_from_name(name)
    if name.startswith("band") or name in ("pick:rand", "llm"):
        # 룰의 바닥 안에서 고르는 이를 갈아 끼운 설정(LLM 단계, docs/2026-12-04-llm-unit-choice-plan.md TP-4).
        # LLM을 쓰지 않는 실행이 실행기 코드를 읽지 않도록 여기서 가져온다.
        from ..llm_policy import picker_from_name
        return picker_from_name(name)
    raise ValueError(f"모르는 적 정책: {name} (있는 것: {', '.join(ENEMY_POLICIES)}, game:g0·game:s0, plan1·plan4·plan8, "
                     "band<Δ>:rand·band<Δ>:t0·band<Δ>:llm:reckless, pick:rand, llm)")
