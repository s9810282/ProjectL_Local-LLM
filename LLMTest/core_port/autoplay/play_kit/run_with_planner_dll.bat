@echo off
rem Research repo play kit (deploy design section 22).
rem Starts the game the way a player would (from the title/lobby) with the planner DLL turned on.
rem The DLL is found by name in ProjectL_Research_Data\Plugins\x86_64.
rem Logs go to the "logs" folder next to this file:
rem   cpu_dll_<time>.txt     CPU use of the game process, one line per second
rem   planner_native.log     one line per enemy-turn plan made by the DLL
rem   player_dll.log         the game's own log (frames per second every 5 s)
cd /d "%~dp0"
if not exist logs mkdir logs
rem The logger runs without a window (2026-12-06: a visible one was closed 3 s into a run and the record was lost).
start "" /min powershell -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -File "%~dp0cpu_log.ps1" -Mode dll
start "" "%~dp0ProjectL_Research.exe" -researchPlannerNative on -researchPlannerNativeLog "%~dp0logs\planner_native.log" -researchFrameInfo -logFile "%~dp0logs\player_dll.log"
