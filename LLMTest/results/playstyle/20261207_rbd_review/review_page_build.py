"""까닭 없는 움직임 검토의 그림 페이지를 만든다: 그림 자료(review_page_data.py의 출력)를 틀(review_page_template.html)의 __DATA__에 넣는다.
results/playstyle/20261207_rbd/rbd_page_build.py를 복사했다. 사용: python <이 파일> <그림 자료 JSON> <출력 HTML>"""
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
data = Path(sys.argv[1]).read_bytes().decode("utf-8")
assert "</script" not in data
template = (HERE / "review_page_template.html").read_bytes().decode("utf-8")
assert template.count("__DATA__") == 1
Path(sys.argv[2]).write_bytes(template.replace("__DATA__", data).encode("utf-8"))
print(Path(sys.argv[2]).stat().st_size)
