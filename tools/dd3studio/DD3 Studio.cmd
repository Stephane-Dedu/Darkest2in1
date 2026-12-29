@echo off
setlocal
cd /d "%~dp0"
if not defined DD3_TRIPO set "DD3_TRIPO=D:\DD3-Models\Tripo"
"%DD3_TRIPO%\venv\Scripts\python.exe" -B -u studio.py --open %*
if errorlevel 1 pause
