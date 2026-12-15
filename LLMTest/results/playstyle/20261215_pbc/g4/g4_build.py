"""PB-c의 이름을 가린 눈 점검 페이지(G4)를 만든다. 고르는 법과 가리는 것은 설계 §10.7(G4 덧붙임)에 판을 읽기 전에 적은 그대로다.

  남은 L에서 넷까지 고른다(G3의 가장 큰 무리를 번호 순서로, 모자라면 나머지를 번호 순서로).
  판: 상대 plan8:c1, 씨앗 151, 스테이지 번호 순서로 각본이 끝까지 간 첫 판. 없으면 시작된 첫 판, 그것도 없으면 멈춘다.
  설명: 조건과 명령을 아래의 같은 틀로 옮긴다. 틀린 설명 셋은 함께 고른 각본 → 남은 L → 싼 체를 지난 L의 번호 순서로,
        명령의 차례가 이미 넣은 것과 같은 각본은 건너뛴다. 난수 씨앗 20261218로 섞는다.
그림을 그리는 자료는 PB-a 페이지의 코드(20261215_pba/page_build.py)를 그대로 불러 만든다.

사용(LLMTest에서): python results/playstyle/20261215_pbc/g4/g4_build.py <도장>
  이 폴더에 g4_data.json, index.html(자료를 안에 넣은 것), publish/(게시용 두 파일), g4_key.txt(정답)를 쓴다.
"""
import json
from pathlib import Path
import random
import sys

HERE = Path(__file__).resolve().parent
PBC, PBB, PBA = HERE.parent, HERE.parents[1] / "20261215_pbb", HERE.parents[1] / "20261215_pba"
sys.path[:0] = [str(Path.cwd()), str(PBA), str(PBC), str(PBB)]
sys.stdout.reconfigure(encoding="utf-8")

import page_build as page  # noqa: E402
from verdict import apart, largest_group, read  # noqa: E402
from itertools import combinations  # noqa: E402

page.SEED = 151
NEED, OPTIONS, RNG = 4, 4, 20261218
ORDER = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}
# 사실 → (말, 세는 낱말). 비교는 이상 · 이하 · 그대로다
FACT = {"unitsThatCanAct": ("행동할 수 있는 적", "기"), "canAttack": ("이번 턴에 칠 수 있는 적", "기"), "frontToRear": ("적의 앞과 뒤가 벌어진 걸음", ""),
        "inPlayersReach": ("플레이어가 닿는 적", "기"), "canStepOutOfReach": ("한 번에 빠져나올 수 있는 적", "기"),
        "playersThatCanReachHeadquarters": ("본진에 닿는 플레이어", "기"), "distance": ("양쪽의 가장 가까운 걸음", ""), "round": ("라운드", ""),
        "ownUnits": ("살아 있는 적", "기"), "playerUnits": ("살아 있는 플레이어", "기"), "ownHpPercent": ("적 체력", "%"), "playerHpPercent": ("플레이어 체력", "%")}
SIGN = {">=": " 이상", "<=": " 이하", "==": ""}


def say(book: dict) -> list:
    """각본마다 [조건의 글, [명령의 이름…]]. 각본의 번호나 LLM의 글은 넣지 않는다."""
    return [[", ".join(f"{FACT[n][0]} {v}{FACT[n][1]}{SIGN[s]}" for n, s, v in play["when"]),
             [ORDER[step["order"]] for step in play["plan"]]] for play in book["plays"]]


def shape(book: dict) -> str:
    return json.dumps([[step["order"] for step in play["plan"]] for play in book["plays"]])


def pick_battle(stamp: str, name: str):
    found = []
    for folder in sorted(page.SIM.glob(f"{stamp}_{name}_g*")):
        for path in (folder / "battles").glob(f"*__{page.PLAYER.replace(':', '-')}__{page.SEED}.json"):
            play = read(path)["record"]["planner"]["enemy"]["play"]
            if play["started"]:
                found.append((play["done"] == 0, path.name, folder, path))
    if not found:
        raise SystemExit(f"시작된 판이 없습니다: {name}")
    late, _, folder, path = min(found, key=lambda item: item[:2])
    return folder, path, not late


def main() -> None:
    stamp = sys.argv[1]
    cheap, main_l, line = read(PBC / "cheap_l.json"), read(PBC / "main_l.json"), read(PBB / "line.json")["metrics"]
    books = {name: read(PBC / "llm" / f"{name}.json") for name in cheap}
    left = sorted(name for name, found in main_l.items() if found["all"])
    far = {frozenset(pair) for pair in combinations(left, 2) if len(apart(main_l[pair[0]], main_l[pair[1]], line)) >= 2}
    first = sorted(largest_group(left, far))
    picked = sorted((first + [name for name in left if name not in first])[:NEED])
    pool = picked + [n for n in left if n not in picked] + [n for n in sorted(cheap) if cheap[n]["pass"] and n not in left]
    rng, boards, key = random.Random(RNG), [], []
    for number, name in enumerate(picked, 1):
        options, shapes = [name], {shape(books[name])}
        for other in pool:
            if len(options) == OPTIONS:
                break
            if shape(books[other]) not in shapes:
                options.append(other)
                shapes.add(shape(books[other]))
        rng.shuffle(options)
        folder, path, whole = pick_battle(stamp, name)
        battle = page.battle(folder, path)
        plays = books[name]["plays"]
        boards.append({"options": [say(books[o]) for o in options], "answer": options.index(name), "name": name, "aim": books[name]["aim"],
                       "wins": main_l[name]["wins"], "battle": battle})
        letter = "가나다라"[options.index(name)]
        key.append(f"{number}번 판: {name} = {letter} · 선택지 {' '.join(options)} · {battle['stage']} {battle['outcome']} {battle['rounds']}라운드"
                   f" · 끝까지 감 {whole} · 명령 {' '.join((t['order'] or '-').replace(' ', '') for t in battle['turns'])}")
        assert len(plays) == len(say(books[name]))
    print(f"남은 L {len(left)}: {' '.join(left)}\n서로 다른 가장 큰 무리 {len(first)}: {' '.join(first)}\n고른 것 {' '.join(picked)}")
    print("\n".join(key))
    text = json.dumps(boards, ensure_ascii=False, separators=(",", ":")) + "\n"
    assert "</" not in text and "<!--" not in text
    template = (HERE / "g4_template.html").read_bytes().decode("utf-8")
    assert template.count("__DATA__") == 1 and "\r" not in template
    (HERE / "publish").mkdir(exist_ok=True)
    (HERE / "g4_key.txt").write_bytes(("\n".join(key) + "\n").encode("utf-8"))
    (HERE / "g4_data.json").write_bytes(text.encode("utf-8"))
    (HERE / "index.html").write_bytes(template.replace("__DATA__", text).encode("utf-8"))
    (HERE / "publish" / "index.html").write_bytes(template.replace("__DATA__", "").encode("utf-8"))
    (HERE / "publish" / "g4_data.json").write_bytes(text.encode("utf-8"))


if __name__ == "__main__":
    main()
