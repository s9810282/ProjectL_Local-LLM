"""작업 폴더에서 바뀌어 있는 파일(추적되는 것)의 해시를 적거나, 적어 둔 것과 견준다.
배치 빌드가 새로 고쳐 쓴 무관한 파일만 되돌리려고 쓴다(이미 바뀌어 있던 파일은 건드리지 않는다).
사용: python tree_state.py save <파일> | python tree_state.py compare <파일>"""
import hashlib
import json
import subprocess
import sys
from pathlib import Path


def state():
    names = subprocess.run(["git", "-c", "core.quotepath=off", "diff", "--name-only", "-z"], capture_output=True).stdout.decode("utf-8").split("\0")
    found = {}
    for name in filter(None, names):
        path = Path(name)
        found[name] = hashlib.sha256(path.read_bytes()).hexdigest() if path.is_file() else "없음"
    return found


mode, file = sys.argv[1], Path(sys.argv[2])
now = state()
if mode == "save":
    file.write_bytes((json.dumps(now, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))
    print(f"바뀌어 있는 파일 {len(now)}개를 적었다")
    for name in now:
        print("  ", name)
else:
    before = json.loads(file.read_text(encoding="utf-8"))
    print("새로 바뀐 파일:", [name for name in now if name not in before] or "없음")
    print("더 바뀐 파일(이미 바뀌어 있던 것):", [name for name in now if name in before and now[name] != before[name]] or "없음")
    print("되돌아간 파일:", [name for name in before if name not in now] or "없음")
