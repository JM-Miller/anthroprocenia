@echo off
setlocal
python "%~dp0tools\prepare-audio.py" %*
set "result=%errorlevel%"
if not "%result%"=="0" (
    echo Audio conversion failed. Read the error above.
    echo If imageio_ffmpeg is missing, run: python -m pip install -r "%~dp0tools\requirements-audio.txt"
)
exit /b %result%
