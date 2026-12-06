@echo off
rem Research repo play kit (deploy design section 22).
rem Starts the game the way a player would (from the title/lobby) WITHOUT the planner DLL:
rem the enemy turn is planned inside the game (slow in an IL2CPP build: several seconds per enemy turn).
rem Logs go to the "logs" folder next to this file:
rem   cpu_ingame_<time>.txt  CPU use of the game process, one line per second
rem   player_ingame.log      the game's own log (frames per second every 5 s)
cd /d "%~dp0"
if not exist logs mkdir logs
rem The logger runs without a window (2026-12-06: a visible one was closed 3 s into a run and the record was lost).
start "" /min powershell -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -File "%~dp0cpu_log.ps1" -Mode ingame
start "" "%~dp0ProjectL_Research.exe" -researchFrameInfo -logFile "%~dp0logs\player_ingame.log"
