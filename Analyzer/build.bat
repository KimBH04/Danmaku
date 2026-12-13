@echo off
rem Build analyzer into a single exe: dist\EventAnalyzer.exe
rem --collect-all tkinterdnd2 bundles the tkdnd native library (needed for drag and drop)
cd /d "%~dp0"
python -m pip install -r requirements.txt || exit /b 1
python -m PyInstaller --noconfirm --clean --onefile --windowed --name EventAnalyzer --collect-all tkinterdnd2 analyzer.py
