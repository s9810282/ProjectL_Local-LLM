"""Assets/ResearchEnemyLlm의 두 어셈블리를 Unity 밖에서 형 검사한다(RB-f2.3, 2026-12-11. Unity의 컴파일이 아니다).
  본체        UnityEngine · UnityEditor · Unity.InputSystem · Core(모두 Unity가 만들어 둔 Library/ScriptAssemblies의 것)에 대고, 에디터 조건과 빌드 조건 둘 다.
  패키지 쪽   방금 검사하며 만든 본체와, Unity가 만들어 둔 진짜 패키지 어셈블리(undream.llmunity.Runtime.dll)에 대고 조건 셋.
결과 DLL은 임시 폴더에 두고 쓰지 않는다. 인자: 저장소 루트, 임시 폴더."""
import subprocess
import sys
from pathlib import Path

root, temp = Path(sys.argv[1]), Path(sys.argv[2])
unity = Path("C:/Program Files/Unity/Hub/Editor/6000.0.73f1/Editor/Data")
csc = sorted(Path("C:/Program Files/dotnet/sdk").glob("*/Roslyn/bincore/csc.dll"))[-1]
out = temp / "typecheck_all"
out.mkdir(parents=True, exist_ok=True)
engine = sorted((unity / "Managed" / "UnityEngine").glob("*.dll"))
standard = [unity / "NetStandard" / "ref" / "2.1.0" / "netstandard.dll"]
standard += sorted((unity / "NetStandard" / "compat" / "2.1.0" / "shims" / "netstandard").glob("*.dll"))
standard += sorted((unity / "NetStandard" / "compat" / "2.1.0" / "shims" / "netfx").glob("*.dll"))
assemblies = root / "Library" / "ScriptAssemblies"
core = [assemblies / f"ProjectL.Core.{name}.dll" for name in ("Application", "Contracts", "Domain")]
input_system = assemblies / "Unity.InputSystem.dll"
package = assemblies / "undream.llmunity.Runtime.dll"
newtonsoft = next((root / "Library" / "PackageCache").glob("com.unity.nuget.newtonsoft-json@*/Runtime/Newtonsoft.Json.dll"))
folder = root / "Assets" / "ResearchEnemyLlm"
main_sources = sorted(folder.glob("*.cs"))
package_sources = sorted((folder / "LlmUnity").glob("*.cs"))
common = ["-nologo", "-target:library", "-nostdlib+", "-noconfig", "-langversion:9.0", "-nowarn:CS1701,CS1702,CS0436"]


def run(name: str, defines: str, references: list, sources: list) -> bool:
    lines = common + [f"-define:{defines}", f'-out:"{out / (name + ".dll")}"']
    lines += [f'-r:"{ref}"' for ref in references] + [f'"{source}"' for source in sources]
    response = out / (name + ".rsp")
    response.write_text("\n".join(lines) + "\n", encoding="utf-8")
    done = subprocess.run(["dotnet", str(csc), f"@{response}"], capture_output=True, text=True, encoding="utf-8", errors="replace")
    text = [line for line in (done.stdout + done.stderr).splitlines() if line.strip()]
    errors = [line for line in text if ": error " in line]
    warnings = [line for line in text if ": warning " in line]
    print(f"{name}: 소스 {len(sources)}, 종료 값 {done.returncode}, 오류 {len(errors)}, 경고 {len(warnings)}")
    for line in (errors + warnings)[:20]:
        print("   ", line[-300:])
    return done.returncode == 0


ok = True
editor_refs = engine + standard + core + [input_system]
player_refs = [ref for ref in editor_refs if not ref.name.startswith("UnityEditor")]
ok &= run("ProjectL.Research.Llm", "UNITY_EDITOR;UNITY_EDITOR_WIN;UNITY_6000_0_OR_NEWER;DEBUG;TRACE", editor_refs, main_sources)
ok &= run("ProjectL.Research.Llm.player", "UNITY_STANDALONE;UNITY_STANDALONE_WIN;UNITY_6000_0_OR_NEWER", player_refs, main_sources)
main_editor, main_player = out / "ProjectL.Research.Llm.dll", out / "ProjectL.Research.Llm.player.dll"
package_refs = engine + standard + [newtonsoft, package]
package_player = [ref for ref in package_refs if not ref.name.startswith("UnityEditor")]
ok &= run("LlmUnity.editor", "UNITY_EDITOR;UNITY_EDITOR_WIN;UNITY_6000_0_OR_NEWER;RESEARCH_LLM_UNITY;DEBUG;TRACE", package_refs + [main_editor], package_sources)
ok &= run("LlmUnity.player", "UNITY_STANDALONE;UNITY_STANDALONE_WIN;UNITY_6000_0_OR_NEWER;RESEARCH_LLM_UNITY", package_player + [main_player], package_sources)
print("모두 통과" if ok else "실패가 있다")
sys.exit(0 if ok else 1)
