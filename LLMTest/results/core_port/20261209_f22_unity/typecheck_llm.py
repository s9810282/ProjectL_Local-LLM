"""Assets/ResearchEnemyLlm의 두 어셈블리를 Unity 없이 형 검사한다(한 번 쓰는 확인 스크립트. Unity의 컴파일이 아니다).
  본체        UnityEngine · UnityEditor · Unity.InputSystem(Unity가 만들어 둔 것) · 방금 빌드한 Core에 대고, 에디터 조건과 빌드 조건 둘 다.
  패키지 쪽   패키지가 없어 진짜 형이 없다. 패키지 v3.0.3 · LlamaLib v2.0.5의 소스에서 읽은 시그니처로 만든 흉내(stub)에 대고 본다.
인자: 저장소 루트, 하네스 빌드 폴더(…/bin), 임시 폴더."""
import subprocess
import sys
from pathlib import Path

root, built, temp = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3])
unity = Path("C:/Program Files/Unity/Hub/Editor/6000.0.73f1/Editor/Data")
csc = Path("C:/Program Files/dotnet/sdk/8.0.303/Roslyn/bincore/csc.dll")
out = temp / "typecheck_llm"
out.mkdir(parents=True, exist_ok=True)
core = [built / "Application" / "debug" / "ProjectL.Core.Application.dll", built / "Contracts" / "debug" / "ProjectL.Core.Contracts.dll",
        built / "Domain" / "debug" / "ProjectL.Core.Domain.dll"]
engine = sorted((unity / "Managed" / "UnityEngine").glob("*.dll"))
standard = [unity / "NetStandard" / "ref" / "2.1.0" / "netstandard.dll"]
standard += sorted((unity / "NetStandard" / "compat" / "2.1.0" / "shims" / "netstandard").glob("*.dll"))
standard += sorted((unity / "NetStandard" / "compat" / "2.1.0" / "shims" / "netfx").glob("*.dll"))
input_system = root / "Library" / "ScriptAssemblies" / "Unity.InputSystem.dll"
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
        print("   ", line[-260:])
    return done.returncode == 0


ok = True
editor_refs = engine + standard + core + [input_system]
ok &= run("ProjectL.Research.Llm", "UNITY_EDITOR;UNITY_6000_0_OR_NEWER;DEBUG;TRACE", editor_refs, main_sources)
main_dll = out / "ProjectL.Research.Llm.dll"
player_refs = [ref for ref in editor_refs if not ref.name.startswith("UnityEditor")]
ok &= run("ProjectL.Research.Llm.player", "UNITY_6000_0_OR_NEWER;UNITY_STANDALONE_WIN", player_refs, main_sources)
stub = temp / "typecheck_llm" / "PackageStub.cs"
stub.write_text('''// 패키지 v3.0.3(LLMUnity)과 LlamaLib v2.0.5의 소스에서 읽은 공개 시그니처의 흉내. 형 검사에만 쓴다.
using System;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace UndreamAI.LlamaLib
{
    public class LlamaLib { public delegate void CharArrayCallback(string text); }
    public abstract class LLM : IDisposable
    {
        public void SetCompletionParameters(JObject parameters = null) { }
        public void SetGrammar(string grammar) { }
        public void Dispose() { }
    }
    public abstract class LLMLocal : LLM { }
    public abstract class LLMProvider : LLMLocal { public bool Start() => true; }
    public class LLMService : LLMProvider { }
    public class LLMAgent : LLMLocal
    {
        public LLMAgent(LLMLocal _llm, string _systemPrompt = "") { }
        public string SystemPrompt { get; set; }
        public string Chat(string userPrompt, bool addToHistory = true, LlamaLib.CharArrayCallback callback = null,
            bool returnResponseJson = false, bool debugPrompt = false) => "";
        public Task<string> ChatAsync(string userPrompt, bool addToHistory = true, LlamaLib.CharArrayCallback callback = null,
            bool returnResponseJson = false, bool debugPrompt = false) => Task.FromResult("");
    }
}
namespace LLMUnity
{
    public class LLMUnitySetup { public static string LlamaLibVersion = "v2.0.5"; }
    public class LLM : UnityEngine.MonoBehaviour
    {
        public string model { get; set; }
        public int numGPULayers { get; set; }
        public int contextSize { get; set; }
        public bool dontDestroyOnLoad = true;
        public bool started { get; private set; }
        public bool failed { get; private set; }
        public UndreamAI.LlamaLib.LLMService llmService { get; private set; }
    }
}
''', encoding="utf-8")
ok &= run("undream.llmunity.Runtime", "UNITY_6000_0_OR_NEWER", engine + standard + [newtonsoft], [stub])
ok &= run("ProjectL.Research.Llm.LlmUnity", "UNITY_EDITOR;UNITY_6000_0_OR_NEWER;RESEARCH_LLM_UNITY",
          engine + standard + [newtonsoft, main_dll, out / "undream.llmunity.Runtime.dll"], package_sources)
print("모두 통과" if ok else "실패가 있다")
sys.exit(0 if ok else 1)
