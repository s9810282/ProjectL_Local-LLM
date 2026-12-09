"""RB-g 결정 기록 페이지를 만든다: 자료(rbg_page_data.py의 출력)와 틀(rbg_page_template.html)에서 두 벌을 쓴다.
  <출력 폴더>/index.html              자료를 페이지 안에 넣은 것(파일을 바로 열어 본다)
  <출력 폴더>/publish/index.html      자료를 넣지 않은 것 + publish/rbg_data.json(게시용. 페이지가 옆의 자료 파일을 읽는다)
판정은 싣지 않는다. 사용: python <이 파일> <자료 JSON> <출력 폴더>"""
from pathlib import Path
import json
import sys

HERE = Path(__file__).resolve().parent
source, out = Path(sys.argv[1]), Path(sys.argv[2])
raw = source.read_bytes()
data = raw.decode("utf-8")
records = json.loads(data)
assert isinstance(records, list) and len(data.splitlines()) == len(records) + 2      # 기록 하나가 한 줄
assert "</" not in data and "<!--" not in data
template = (HERE / "rbg_page_template.html").read_bytes().decode("utf-8")
assert template.count("__DATA__") == 1 and "\r" not in template
(out / "index.html").write_bytes(template.replace("__DATA__", data).encode("utf-8"))
publish = out / "publish"
publish.mkdir(exist_ok=True)
(publish / "index.html").write_bytes(template.replace("__DATA__", "").encode("utf-8"))
(publish / "rbg_data.json").write_bytes(raw)
print("index.html", (out / "index.html").stat().st_size, "publish/index.html", (publish / "index.html").stat().st_size,
      "publish/rbg_data.json", (publish / "rbg_data.json").stat().st_size)
