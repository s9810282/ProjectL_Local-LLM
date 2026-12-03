"""성격 눈으로 보기: 같은 판·같은 씨앗·같은 상대의 전투 기록을 설정마다 다시 돌려, 처음 몇 적 턴이 끝난 판을 나란히 그린다.
성격 세팅 계획 Te.2(설계 docs/2026-12-02-enemy-personas-role-and-rush-design.md PA5).

사용:
  python -m sim.look --stage Combat_LD_P26 --seed 0 --player plan8:c1 기준=<run.py 결과 폴더 무늬> A=<…> B=<…> C=<…>
      [--turns 2] [--root LLMTest/results/sim] [--md <파일>]
- 폴더 무늬는 results/sim 아래 glob(예: 20261202T022652Z_pad_j1u1_g*). 판마다 기록 파일 하나가 맞아야 한다.
- 다시 돌린 사건 기록이 저장 기록과 다르면 멈춘다(엔진이 바뀐 것).
- 그림: 적 유닛 소문자·플레이어 유닛 대문자(카테고리 글자), 적 턴마다 적 유닛의 이동(출발 → 도착)과 공격 대상을 함께 적는다.
- 이름 가리기(의도 평가 계획 EV-d, TP-12): --blind --key <답 파일> [--blind-seed N]
  판마다 설정 이름 대신 W·X·Y·Z를 무작위로 붙이고(난수 씨앗은 답 파일에), 이름과 결과 줄(승패·라운드)을 지운다.
  답 파일은 판정이 끝날 때까지 열지 않는다. 그림 끝에 판정 칸과 예/아니오 질문(설계 EV4)을 붙인다.
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path
import random
import sys

if __package__ in (None, ""):
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
    __package__ = "sim"

from .main_focus import initial_state, same_log  # noqa: E402
from .playstyle import replay_steps  # noqa: E402
from .render import STATE_LEGEND, UNIT_MARK, render_state  # noqa: E402
from .targeting import Side  # noqa: E402

RESULTS = Path(__file__).resolve().parents[1] / "results" / "sim"


def find_battle(root: Path, pattern: str, stage: str, player: str, seed: int) -> Path:
    """폴더 무늬 아래에서 그 판·상대·씨앗의 기록 파일 하나."""
    name = f"{stage}__*__{player.replace(':', '-')}__{seed}.json"
    found = sorted(path for folder in sorted(root.glob(pattern)) if folder.is_dir()
                   for path in (folder / "battles").glob(name))
    if len(found) != 1:
        raise SystemExit(f"[오류] {pattern}에서 {name} 기록이 {len(found)}개입니다(하나여야 함)")
    return found[0]


def label(unit) -> str:
    mark = UNIT_MARK.get(unit.defn.category, "?")
    return f"{mark.upper() if unit.side is Side.PLAYER else mark}{unit.uid}"


def enemy_turns(path: Path, count: int) -> tuple[dict, list]:
    """(기록, 처음 count개 적 턴 [(라운드, 턴 시작 판, 턴 끝 판, 사건)])."""
    data = json.loads(path.read_text(encoding="utf-8"))
    record, actions = data["record"], data["actions"]
    turns, _, final = replay_steps(initial_state(record), actions[:-1])
    if not same_log(final, actions[-1]["log"]):
        raise SystemExit(f"[오류] 다시 돌린 기록이 저장 기록과 다릅니다: {path}")
    return record, [(t.round, t.start, t.end, t.segment) for t in turns[:count]]


def describe(start, segment) -> list[str]:
    """적 턴의 적 유닛 행동: 이동(출발 → 도착), 공격(맞은 대상)."""
    lines = []
    for entry in segment:
        unit = start.units.get(entry.get("uid"))
        if unit is None or unit.side is not Side.ENEMY:
            continue
        if entry["type"] == "move" and entry.get("path"):
            lines.append(f"{label(unit)} {tuple(entry['path'][0])}→{tuple(entry['path'][-1])}")
        elif entry["type"] in ("attack", "self_destruct"):
            hits = [label(start.units[h["target"]]) + ("†" if h.get("killed") else "")
                    for h in entry.get("hits", []) if h.get("kind", "unit") == "unit" and h["target"] in start.units]
            lines.append(f"{label(unit)} 공격 " + (",".join(hits) or "-"))
    return lines


def side_by_side(blocks: list[list[str]], gap: int = 3) -> list[str]:
    width = [max((len(line) for line in block), default=0) for block in blocks]
    rows = max(len(block) for block in blocks)
    out = []
    for i in range(rows):
        out.append((" " * gap).join((block[i] if i < len(block) else "").ljust(width[j]) for j, block in enumerate(blocks)).rstrip())
    return out


BLIND_LETTERS = "WXYZ"
BLIND_QUESTIONS = (
    "판정(적어 주세요): 그림마다 기준 / A 역할 정적형 / B 집단 돌입형 / C 안정 운영형 중 하나(서로 다르게).",
    "그림마다 예/아니오(판정에는 쓰지 않음, 설계 EV4):",
    "- B: 첫 진입 전에 모였나? 함께 들어왔나?",
    "- A: 중장(h)이 대포(c) 앞에 있나? (별동대 :z를 켠 A일 때만) 기병(r)이 떨어진 유닛을 노리나?",
    "- C: 다친 유닛이 물러났나? 위협 칸에 혼자 서지 않았나?",
)


def collect(named: list[tuple[str, str]], stage: str, seed: int, player: str, turns: int, root: Path) -> list:
    """[(이름, 기록, 처음 turns개 적 턴)] — 설정마다 그 판·상대·씨앗의 기록을 다시 돌린 것."""
    runs = []
    for name, pattern in named:
        record, enemy = enemy_turns(find_battle(root, pattern, stage, player, seed), turns)
        runs.append((name, record, enemy))
    return runs


def blind_labels(names: list[str], rng: random.Random) -> dict:
    """이름 → 글자(W·X·Y·Z를 무작위로)."""
    if len(names) > len(BLIND_LETTERS):
        raise ValueError(f"이름 가리기는 {len(BLIND_LETTERS)}개까지입니다")
    letters = list(BLIND_LETTERS[:len(names)])
    rng.shuffle(letters)
    return dict(zip(names, letters))


def render(stage: str, seed: int, player: str, runs: list, turns: int, labels: dict | None = None) -> str:
    """판 하나의 그림. labels가 있으면 이름 대신 글자로, 글자 순으로 놓고 결과 줄을 지운다(이름 가리기)."""
    if labels is not None:
        runs = sorted(runs, key=lambda run: labels[run[0]])
    title = (lambda name: labels[name]) if labels is not None else (lambda name: name)
    lines = [f"### {stage.replace('Combat_LD_', '')} · 상대 {player} · 씨앗 {seed}", ""]
    if labels is None:
        lines += ["결과: " + ", ".join(f"{name} {record['outcome']}({record['rounds']}라운드)" for name, record, _ in runs), ""]
    first = runs[0][2][0][1] if runs[0][2] else None
    if first is not None:
        lines += ["첫 적 턴 시작 판(플레이어 첫 턴이 끝난 뒤, 설정마다 같음):", "```", *render_state(first), "```", ""]
    for index in range(turns):
        blocks = []
        for name, _, enemy in runs:
            if index >= len(enemy):
                blocks.append([title(name), "(전투 끝)"])
                continue
            round_, start, end, segment = enemy[index]
            blocks.append([f"{title(name)} · {round_}라운드 적 턴 끝", *render_state(end), *describe(start, segment)])
        lines += [f"적 턴 {index + 1}:", "```", *side_by_side(blocks), "```", ""]
    if labels is not None:
        lines += [*BLIND_QUESTIONS, "", "답: " + ", ".join(f"{letter} = " for letter in sorted(labels.values())), ""]
    return "\n".join(lines)


def look(named: list[tuple[str, str]], stage: str, seed: int, player: str, turns: int, root: Path) -> str:
    return render(stage, seed, player, collect(named, stage, seed, player, turns, root), turns)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="성격 눈으로 보기: 처음 몇 적 턴을 설정마다 나란히 그린다")
    parser.add_argument("named", nargs="+", help="이름=폴더 무늬(results/sim 아래 glob)")
    parser.add_argument("--stage", action="append", required=True)
    parser.add_argument("--seed", type=int, default=0)
    parser.add_argument("--player", default="plan8:c1")
    parser.add_argument("--turns", type=int, default=2)
    parser.add_argument("--root", type=Path, default=RESULTS)
    parser.add_argument("--md", type=Path, default=None)
    parser.add_argument("--blind", action="store_true", help="이름 가리기(답은 --key 파일에)")
    parser.add_argument("--key", type=Path, default=None, help="이름 가리기의 답 파일(판정이 끝날 때까지 열지 않음)")
    parser.add_argument("--blind-seed", type=int, default=None, help="글자 붙이기 난수 씨앗(없으면 무작위로 정해 답 파일에 적음)")
    args = parser.parse_args(argv)
    named = []
    for item in args.named:
        name, sep, pattern = item.partition("=")
        if not sep:
            raise SystemExit(f"이름=폴더 무늬 꼴이어야 합니다: {item}")
        named.append((name, pattern))
    if args.blind:
        if args.key is None:
            raise SystemExit("--blind에는 --key <답 파일>이 있어야 합니다")
        blind_seed = args.blind_seed if args.blind_seed is not None else random.SystemRandom().randrange(1_000_000)
        rng = random.Random(blind_seed)
        parts, answers = [], [f"이름 가리기 답(난수 씨앗 {blind_seed}, 상대 {args.player}, 씨앗 {args.seed})", ""]
        for stage in args.stage:
            runs = collect(named, stage, args.seed, args.player, args.turns, args.root)
            labels = blind_labels([name for name, _, _ in runs], rng)
            parts.append(render(stage, args.seed, args.player, runs, args.turns, labels))
            answers.append(f"{stage.replace('Combat_LD_', '')}: " + ", ".join(
                f"{letter} = {name}" for name, letter in sorted(labels.items(), key=lambda item: item[1])))
        args.key.write_bytes(("\n".join(answers) + "\n").encode("utf-8"))
    else:
        parts = [look(named, stage, args.seed, args.player, args.turns, args.root) for stage in args.stage]
    text = "\n".join(parts) + "\n" + STATE_LEGEND + ". † = 그 공격으로 잡음.\n"
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    print(text)
    if args.md:
        args.md.write_bytes(text.encode("utf-8"))     # Windows에서도 LF로
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
