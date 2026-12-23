@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0"
where py >nul 2>&1
if errorlevel 1 goto needpy
py -3 -c "import sys,numpy; assert sys.version_info >= (3,10)"
if errorlevel 1 goto needpy
set "SOURCE=%CD%"
if not exist "Hidden_Village_v78-B4.4A_Shared_Libs.zip" if exist "..\Hidden_Village_v78-B4.4A_Shared_Libs.zip" set "SOURCE=%CD%\.."
py -3 "Tools\assemble_and_compile.py" --input "%SOURCE%" --out "%CD%\HV_Assembled"
if errorlevel 1 goto failed
echo.
echo PASS. Open HiddenVillage_Unity6_URP in Unity Hub.
goto finish
:needpy
echo Python 3.10+ and NumPy are needed. Install Python with the launcher, then run py -3 -m pip install numpy
:failed
echo FAILED. Check the message above. No input archives have been changed.
pause
popd
exit /B 1
:finish
pause
popd
endlocal
