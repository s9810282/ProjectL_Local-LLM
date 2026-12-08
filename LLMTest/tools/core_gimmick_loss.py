"""결정 내보내기 폴더에서 적 유닛이 "전투가 아닌 일"로 잃은 체력을 센다(기믹 · 지형). 읽기만 한다.

설계 docs/2026-12-08-tac-core-port-design.md §12의 H4. 부르는 곳: `python tools/core_compare.py gimmick <dump 폴더> [...]`.

세는 법
  한 전투의 판 사진을 차례대로 늘어놓는다: 라운드마다 플레이어 행동의 앞 · 뒤(player_actions.jsonl), 그다음 적 결정 직전
  (decisions.jsonl). 이웃한 두 사진 사이에 적 유닛의 체력이 준 것을 그 사이에 있은 일의 종류로 가른다.
    enemy_move    적의 이동 결정 하나(이동 도중과 도착 칸의 효과)
    enemy_end     적 진영 종료(턴 끝 기믹). 다음 라운드에 플레이어 행동이 없으면 플레이어 턴 끝의 효과도 여기에 함께 든다
    player_end    플레이어 턴 끝(플레이어 행동 기록에는 턴 종료가 없다)
    boundary      플레이어 행동 뒤에 적 결정 줄 없이 다음 라운드로 넘어간 경계(드물다)
    enemy_attack  적의 공격 결정(제 편 맞힘 · 자폭)
    player_move · player_attack  플레이어의 이동 · 공격(전투)
  "전투가 아닌 일" = enemy_move + enemy_end + player_end + boundary.
  전투의 마지막 결정 뒤의 일은 이어지는 사진이 없어 세지 못한다.
"""

from __future__ import annotations

import json
from collections import Counter, defaultdict
from pathlib import Path

NON_COMBAT = ("enemy_move", "enemy_end", "player_end", "boundary")
ENEMY_KIND = {"Move": "enemy_move", "Attack": "enemy_attack", "EndEnemyPhase": "enemy_end"}


def enemies(units: list[dict]) -> dict[int, dict]:
    return {unit["id"]: unit for unit in units if unit["owner"] == "Enemy" and unit["area"] == "Field" and unit["hp"] > 0}


def measure(decisions: list[dict], player_actions: list[dict]) -> dict:
    """decisions = 결정 줄들, player_actions = 플레이어 행동 줄들(둘 다 내보낸 순서 그대로)."""
    players = defaultdict(lambda: defaultdict(list))
    for action in player_actions:
        players[(action["stage"], action["script"])][action["round"]].append(action)
    lines = defaultdict(lambda: defaultdict(list))
    for line in decisions:
        lines[(line["stage"], line["script"])][line["round"]].append(line)
    lost, died = Counter(), Counter()
    stage_lost, stage_died = defaultdict(int), defaultdict(int)
    unit_turns = 0
    for battle, rounds in lines.items():
        shots: list[tuple[list, str | None]] = []       # (그 사진의 유닛들, 이 사진 뒤에 있은 일)
        for number in sorted(set(rounds) | set(players[battle])):
            acts = players[battle].get(number, [])
            for act in acts:
                shots.append((act["before"]["units"], "player_" + act["kind"]))
                shots.append((act["after"]["units"], None))
            enemy_lines = sorted(rounds.get(number, []), key=lambda line: line["ordinal"])
            if shots and shots[-1][1] is None:
                shots[-1] = (shots[-1][0], "player_end" if acts else "boundary")
            for line in enemy_lines:
                kind = line["decision"]["kind"]
                shots.append((line["units"], ENEMY_KIND.get(kind, "enemy_" + kind)))
            if enemy_lines:
                unit_turns += len(enemies(enemy_lines[0]["units"]))
        for (before, what), (after, _) in zip(shots, shots[1:]):
            if what is None:
                continue
            now = {unit["id"]: unit for unit in after}
            for uid, unit in enemies(before).items():
                other = now.get(uid)
                hp = other["hp"] if other is not None and other["area"] == "Field" else 0
                drop = unit["hp"] - max(0, hp)
                if drop <= 0:
                    continue
                lost[what] += drop
                if hp <= 0:
                    died[what] += 1
                if what in NON_COMBAT:
                    stage_lost[battle[0]] += drop
                    stage_died[battle[0]] += 1 if hp <= 0 else 0
    return {"battles": len(lines), "decisions": len(decisions), "unit_turns": unit_turns, "lost": lost, "died": died,
            "stage_lost": dict(stage_lost), "stage_died": dict(stage_died)}


def non_combat(result: dict) -> tuple[int, int]:
    """(전투가 아닌 일로 잃은 체력, 쓰러진 유닛 수)."""
    return sum(result["lost"][key] for key in NON_COMBAT), sum(result["died"][key] for key in NON_COMBAT)


def run_gimmick(folders: list[Path], tools) -> int:
    """tools = core_compare 모듈(줄 읽기 도우미를 빌려 쓴다)."""
    rows, detail = [], []
    for folder in folders:
        meta = json.loads((folder / "meta.json").read_text(encoding="utf-8"))
        result = measure([json.loads(text) for text in tools.read_lines(folder, "decisions.jsonl")],
                         [json.loads(text) for text in tools.read_lines(folder, "player_actions.jsonl")])
        hp, dead = non_combat(result)
        model = meta.get("decisionModel")
        if meta.get("tacHazard") is False:
            model = f"{model}(기믹 읽기 끔)"
        rows.append(f"| {folder.name} | {model} | {result['battles']} | {result['unit_turns']} | {hp} | {dead} | "
                    f"{result['lost']['enemy_end']} | {result['lost']['enemy_move']} | "
                    f"{result['lost']['player_end'] + result['lost']['boundary']} | "
                    f"{100 * hp / max(1, result['unit_turns']):.1f} |")
        stages = " ".join(f"P{stage - 1100}:{result['stage_lost'][stage]}/{result['stage_died'][stage]}"
                          for stage in sorted(result["stage_lost"]))
        detail.append(f"- {folder.name}: 판별(체력/쓰러짐) {stages or '없음'} · 전투로 잃은 체력 {result['lost']['player_attack']}"
                      f"(쓰러짐 {result['died']['player_attack']}) · 제 편 공격으로 {result['lost']['enemy_attack']}"
                      f"(쓰러짐 {result['died']['enemy_attack']})")
    lines = ["# 적 유닛이 전투가 아닌 일로 잃은 체력", "",
             "| 폴더 | 종류 | 전투 | 적 유닛 턴 | 잃은 체력 | 쓰러진 유닛 | 적 턴 끝 | 적 이동 중 | 플레이어 턴 끝 | 유닛 턴 100개당 체력 |",
             "|---|---|---:|---:|---:|---:|---:|---:|---:|---:|", *rows, "", *detail]
    print("\n".join(lines))
    return 0
