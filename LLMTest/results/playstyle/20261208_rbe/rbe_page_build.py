"""RB-e 그림 페이지를 만든다: 판 그림 자료(rbe_page_data.py의 출력)를 틀(rbe_page_template.html)의 __DATA__에 넣는다.
판정은 싣지 않는다. 사용: python <이 파일> <판 그림 JSON> <출력 HTML>"""
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
data = Path(sys.argv[1]).read_bytes().decode("utf-8")
assert "</script" not in data
template = (HERE / "rbe_page_template.html").read_bytes().decode("utf-8")
assert template.count("__DATA__") == 1
Path(sys.argv[2]).write_bytes(template.replace("__DATA__", data).encode("utf-8"))
print(Path(sys.argv[2]).stat().st_size)
