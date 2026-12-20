@echo off
cd /d "%~dp0"
echo Starting Koi-Flow YouTube Local Studio...
start "" "http://localhost:4321"
node src/server.js
pause
