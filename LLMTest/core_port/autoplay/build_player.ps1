# Research repo only: build the development player in batch mode, one build per stage. The Unity editor must be closed.
# The stage a build starts in is this PC's "Play From Boot" setting (EditorPrefs in the registry). This script sets it
# for each build and restores the original value at the end.
# Output: %TEMP%\ProjectL_ResearchBuild_<BACKEND>_<stage>\ProjectL_Research.exe   Logs: -LogDir
# After an il2cpp build Unity leaves lines in ProjectSettings/ProjectSettings.asset ("Standalone: 0"): git checkout that
# file, together with the unrelated assets a batch run rewrites (FMOD cache, fonts, URP settings).
# It also builds the planner host (LLMTest/core_port/planner_host) from the same sources with the development condition
# (-p:ResearchDevelopment=true), because these player builds are development builds: the host's source fingerprint must
# match the game's. Output: %TEMP%\ProjectL_ResearchPlannerHost\bin\PlannerHost\release\ProjectL.PlannerHost.exe
# usage: build_player.ps1 -Stages P22,P30 -Backend il2cpp
# 2026-12-06 (deploy design section 19):
#   -Release            a release-condition build (not a development build). The game's development entry is not compiled
#                       in, so autoplay cannot reach a battle: such a build is for the planner DLL self check
#                       (run_selfcheck.ps1). Output folder ..._<BACKEND>_REL_<stage>. The planner host is not built.
#   -Stripping <level>  managed stripping level of an il2cpp build: project | minimal | low | medium | high. Without it the
#                       build uses minimal, as before. The level is added to the folder name (..._REL_HIGH_<stage>).
#   -NativeDll <path>   copy this planner DLL into <build>\ProjectL_Research_Data\Plugins\x86_64 after the build, so that
#                       the game finds it by name (-researchPlannerNative on). Build the DLL with the same condition as
#                       the game: -p:ResearchDevelopment=true for development builds, without it for -Release.
#   -Lobby              (deploy design section 22) do not bake this PC's Play From Boot setting into the build: the Boot
#                       scene is built as saved, so the game starts at the title/lobby like real play. -Stages is ignored
#                       and the registry is not touched. Output folder ..._LOBBY. The play kit (LLMTest\core_port\
#                       autoplay\play_kit: run_*.bat, cpu_log.ps1, README.txt) is copied into the build folder.
#                       A -Release build needs this to be playable: without it the baked "start in a battle" setting
#                       makes a release build stop with an error right after it starts (it has no development entry).
param(
    [string[]]$Stages = @("P22"),
    [string]$Backend = "mono",    # mono | il2cpp
    [switch]$Release,
    [string]$Stripping = "",
    [string]$NativeDll = "",
    [switch]$Lobby,
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.73f1\Editor\Unity.exe",
    [string]$LogDir = (Join-Path $env:TEMP "ProjectL_ResearchBuildLogs")
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..")).Path
$key = "HKCU:\Software\Unity Technologies\Unity Editor 5.x"
$name = "ProjectL.BootOverride.DevStageDataGuid_h1547432898"
$guids = @{ P22 = "b071556d310e4d63931cec8fe3ff9d41"; P30 = "722f5d42fd524de69ea6482df8c2ce61"; P57 = "6ff6673a952244409e60720975a3bc7c" }
if ($Lobby) { $Stages = @("LOBBY") }
else { foreach ($stage in $Stages) { if (-not $guids.ContainsKey($stage)) { throw "unknown stage $stage (known: $($guids.Keys -join ', '))" } } }
New-Item -ItemType Directory -Force $LogDir | Out-Null
# If an earlier run was cut off (crash, reboot), the registry still holds a stage this script set. The value it should have
# put back is in a note file next to the logs: put it back first (2026-12-05: the PC lost power during a build).
$note = Join-Path $LogDir "boot_stage_original.txt"
if ((Test-Path $note) -and -not $Lobby) {
    $saved = "$(Get-Content $note -TotalCount 1)".Trim()
    if ($saved -match "^[0-9a-f]{32}$") {
        Set-ItemProperty -Path $key -Name $name -Value ([byte[]]([System.Text.Encoding]::UTF8.GetBytes($saved) + [byte]0)) -Type Binary
        Write-Host "an earlier run did not finish: registry stage value put back to $saved"
    }
    Remove-Item $note -Force
}
if (-not $Lobby) {
    $original = (Get-ItemProperty -Path $key -Name $name).$name
    [System.IO.File]::WriteAllText($note, [System.Text.Encoding]::UTF8.GetString([byte[]]$original).TrimEnd([char]0) + "`r`n")
}
if ($Stripping -ne "" -and @("project", "minimal", "low", "medium", "high") -notcontains $Stripping.ToLower()) { throw "unknown stripping level $Stripping" }
if ($NativeDll -ne "" -and -not (Test-Path $NativeDll)) { throw "planner DLL not found: $NativeDll" }
$tag = $Backend.ToUpper()
if ($Release) { $tag += "_REL" }
if ($Stripping -ne "") { $tag += "_" + $Stripping.ToUpper() }
$more = ""
if ($Release) { $more += " -researchRelease" }
if ($Stripping -ne "") { $more += " -researchStripping " + $Stripping.ToLower() }
if ($Lobby) { $more += " -researchBoot scene" }
try {
    foreach ($stage in $Stages) {
        if (-not $Lobby) {
            $bytes = [System.Text.Encoding]::UTF8.GetBytes($guids[$stage]) + [byte]0
            Set-ItemProperty -Path $key -Name $name -Value ([byte[]]$bytes) -Type Binary
        }
        $out = Join-Path $env:TEMP "ProjectL_ResearchBuild"
        if (Test-Path $out) { Remove-Item -Recurse -Force $out }
        $log = Join-Path $LogDir "build_${tag}_$stage.log"
        $arguments = "-batchmode -projectPath `"$root`" -executeMethod ResearchBuild.Run -researchBackend $Backend$more -quit -logFile `"$log`""
        $started = Get-Date
        $process = Start-Process -FilePath $Unity -ArgumentList $arguments -PassThru
        try { $process.PriorityClass = "BelowNormal" } catch { }
        $process.WaitForExit()
        $seconds = [int]((Get-Date) - $started).TotalSeconds
        $exe = Join-Path $out "ProjectL_Research.exe"
        $ok = Test-Path $exe
        Write-Host "stage $stage backend $Backend exit $($process.ExitCode) seconds $seconds exe $ok"
        $line = Select-String -Path $log -Pattern "\[ResearchBuild\] status" | Select-Object -Last 1
        if ($line) { Write-Host $line.Line.Substring(0, [Math]::Min(300, $line.Line.Length)) }
        if (-not $ok) { throw "build failed for $stage (see $log)" }
        $target = Join-Path $env:TEMP "ProjectL_ResearchBuild_${tag}_$stage"
        if (Test-Path $target) { Remove-Item -Recurse -Force $target }
        Move-Item $out $target
        Write-Host "moved to $target"
        if ($NativeDll -ne "") {
            $plugins = Join-Path $target "ProjectL_Research_Data\Plugins\x86_64"
            New-Item -ItemType Directory -Force $plugins | Out-Null
            Copy-Item $NativeDll (Join-Path $plugins "ProjectLPlannerNative.dll") -Force
            Write-Host "planner DLL copied into $plugins (sha256 $((Get-FileHash $NativeDll -Algorithm SHA256).Hash))"
        }
        if ($Lobby) {
            Copy-Item (Join-Path $PSScriptRoot "play_kit\*") $target -Force
            Write-Host "play kit copied into $target"
        }
    }
}
finally {
    if (-not $Lobby) {
        Set-ItemProperty -Path $key -Name $name -Value ([byte[]]$original) -Type Binary
        Remove-Item $note -Force -ErrorAction SilentlyContinue
        Write-Host "registry stage value restored"
    }
}
if ($Release) { Write-Host "release-condition build: the planner host is not built"; return }
$hostOut = Join-Path $env:TEMP "ProjectL_ResearchPlannerHost"
& dotnet build (Join-Path $root "LLMTest\core_port\planner_host") -c Release -p:ResearchDevelopment=true --artifacts-path $hostOut -nologo -v q | Select-Object -Last 3 | ForEach-Object { Write-Host $_ }
$hostExe = Join-Path $hostOut "bin\PlannerHost\release\ProjectL.PlannerHost.exe"
if (-not (Test-Path $hostExe)) { throw "planner host build failed" }
Write-Host "planner host: $hostExe"
# Warm boards (design doc section 14): the planner host project copies planner_host\warm\*.bin next to the exe, and the game
# hands that folder to the host when it starts it at game start. The boards are tied to the Core types' field names, so
# check that this build of the host can still read them. If it cannot, warm-up is skipped silently at run time and the
# first enemy turn is slow again: dump the boards again (see LLMTest\core_port\planner_host\warm\README.md).
$warm = Join-Path (Split-Path $hostExe) "warm"
& $hostExe --check-warm $warm | ForEach-Object { Write-Host "  $_" }
if ($LASTEXITCODE -ne 0) {
    Write-Host "WARNING: the planner host cannot use the warm boards in $warm (see the lines above). The first enemy turn will be slow."
} else {
    Write-Host "warm boards: readable ($warm)"
}
