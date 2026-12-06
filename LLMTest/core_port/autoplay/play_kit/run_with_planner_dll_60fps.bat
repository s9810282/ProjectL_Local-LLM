@echo off
rem Research repo play kit (deploy design section 22).
rem Same as run_with_planner_dll.bat, but the frame rate is capped at 60 per second (-researchFrameCap 60).
rem The project's quality settings have vsync off and the game sets no frame cap, so without this the game renders as
rem many frames as it can. This file is for comparing CPU use with and without a cap in the same build.
rem Logs go to the "logs" folder next to this file:
rem   cpu_dll60_<time>.txt   CPU use of the game process, one line per second
rem   planner_native.log     one line per enemy-turn plan made by the DLL
rem   player_dll60.log       the game's own log (frames per second every 5 s)
cd /d "%~dp0"
if not exist logs mkdir logs
rem The logger runs without a window (2026-12-06: a visible one was closed 3 s into a run and the record was lost).
start "" /min powershell -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -File "%~dp0cpu_log.ps1" -Mode dll60
start "" "%~dp0ProjectL_Research.exe" -researchPlannerNative on -researchPlannerNativeLog "%~dp0logs\planner_native.log" -researchFrameCap 60 -logFile "%~dp0logs\player_dll60.log"
