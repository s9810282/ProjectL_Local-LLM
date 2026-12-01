"""Unity를 띄우지 않고 어셈블리 몇 개를 차례로 컴파일만 해 본다(오류 확인용, 결과 DLL은 쓰지 않는다).

Unity가 만든 <이름>.csproj에서 소스 목록·참조·정의 기호를 읽는다. 앞에서 컴파일한 어셈블리는 뒤 어셈블리의 참조로 쓰고,
컴파일하지 않은 프로젝트 참조는 Library/ScriptAssemblies의 DLL을 쓴다. 그래서 고친 어셈블리부터 순서대로 적는다.

사용(저장소 루트에서):
    python LLMTest/core_port/compile_check.py ProjectL.Core.Application ProjectL.Tests.CoreIntegration
    python LLMTest/core_port/compile_check.py ProjectL.Core.Contracts ProjectL.Core.Domain ProjectL.Core.Application \
        ProjectL.Systems ProjectL.Tests.CoreIntegration --add ProjectL.Core.Application=Assets/ResearchEnemyPlanner/PlannerHazards.cs

--add 어셈블리=파일: csproj에 아직 없는 새 파일을 그 어셈블리에 더한다(Unity가 csproj를 다시 만들기 전).
--out 폴더: 결과를 둘 곳(기본은 임시 폴더).
csproj는 Unity 에디터가 만든다. 없거나 낡았으면 에디터에서 한 번 열어 다시 만든다.
"""
from __future__ import annotations

import argparse
import re
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CSC_GLOB = "sdk/*/Roslyn/bincore/csc.dll"


def find_csc() -> Path:
    for base in (Path(r"C:\Program Files\dotnet"), Path("/usr/share/dotnet"), Path("/usr/local/share/dotnet")):
        found = sorted(base.glob(CSC_GLOB))
        if found:
            return found[-1]
    raise SystemExit("dotnet SDK의 csc.dll을 찾지 못했습니다.")


def compile_one(name: str, built: dict, extra: list, out: Path, csc: Path) -> tuple[int, list]:
    text = (ROOT / f"{name}.csproj").read_text(encoding="utf-8-sig")
    sources = [str(ROOT / s.replace("\\", "/")) for s in re.findall(r'<Compile Include="(.*?)"', text)]
    present = {Path(s).resolve() for s in sources}
    sources += [str(p) for p in extra if p.resolve() not in present]
    refs = re.findall(r"<HintPath>(.*?)</HintPath>", text)
    for project in re.findall(r'<ProjectReference Include="(.*?)\.csproj"', text):
        refs.append(str(built.get(project, ROOT / "Library" / "ScriptAssemblies" / f"{project}.dll")))
    defines = re.search(r"<DefineConstants>(.*?)</DefineConstants>", text).group(1)
    language = re.search(r"<LangVersion>(.*?)</LangVersion>", text)
    target = out / f"{name}.dll"
    lines = ["-nologo", "-nostdlib+", "-noconfig", f"-langversion:{language.group(1) if language else '9.0'}", "-target:library",
             "-debug-", "-nowarn:0169,0649,0414,1701,1702", f'-out:"{target}"', f"-define:{defines}"]
    if "<AllowUnsafeBlocks>True" in text or "<AllowUnsafeBlocks>true" in text:
        lines.append("-unsafe+")
    lines += [f'-r:"{r}"' for r in refs]
    lines += [f'"{s}"' for s in sources]
    rsp = out / f"{name}.rsp"
    rsp.write_text("\n".join(lines), encoding="utf-8")
    result = subprocess.run(["dotnet", str(csc), f"@{rsp}"], capture_output=True, text=True, encoding="utf-8", errors="replace")
    errors = [line for line in (result.stdout + result.stderr).splitlines() if ": error " in line]
    if result.returncode == 0:
        built[name] = target
    return result.returncode, errors


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("assemblies", nargs="+")
    parser.add_argument("--add", action="append", default=[], metavar="어셈블리=파일")
    parser.add_argument("--out")
    args = parser.parse_args()
    extras: dict = {}
    for item in args.add:
        name, _, path = item.partition("=")
        extras.setdefault(name, []).append(ROOT / path)
    out = Path(args.out) if args.out else Path(tempfile.mkdtemp(prefix="compile_check_"))
    out.mkdir(parents=True, exist_ok=True)
    csc = find_csc()
    built: dict = {}
    failed = False
    for name in args.assemblies:
        code, errors = compile_one(name, built, extras.get(name, []), out, csc)
        print(f"{name}: {'OK' if code == 0 else 'FAIL'} (errors {len(errors)})")
        for line in errors[:30]:
            print("  " + (line[-360:] if len(line) > 360 else line))
        if code != 0:
            failed = True
            break
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
